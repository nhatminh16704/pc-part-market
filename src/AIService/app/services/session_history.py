import logging
import time
from typing import Dict, List, Optional
from urllib.parse import quote
import redis
from pydantic_ai.messages import (
    BinaryContent,
    ModelMessage,
    ModelMessagesTypeAdapter,
    ModelRequest,
    ModelResponse,
    TextPart,
    ToolCallPart,
    ToolReturnPart,
    UserPromptPart,
)
from app.config import settings

logger = logging.getLogger(__name__)

MAX_HISTORY_TURNS = 6
FULL_TOOL_TURNS = 2
SESSION_TTL_SECONDS = 30 * 60
MAX_SESSIONS = 500
_KEY_PREFIX = "chat:session:"


class _SessionEntry:
    def __init__(self, messages: List[ModelMessage], updated_at: float) -> None:
        self.messages = messages
        self.updated_at = updated_at


_SESSIONS: Dict[str, _SessionEntry] = {}
_REDIS_CLIENT: Optional[redis.Redis] = None
_REDIS_INITIALIZED = False


def _to_redis_url(raw: str) -> str:
    """Accept both standard redis:// URLs and StackExchange.Redis connection strings."""
    value = raw.strip()
    if value.startswith(("redis://", "rediss://", "unix://")):
        return value

    parts = [p.strip() for p in value.split(",") if p.strip()]
    host_port = parts[0]
    password: Optional[str] = None
    use_ssl = False
    for part in parts[1:]:
        if "=" not in part:
            continue
        k, v = part.split("=", 1)
        key = k.strip().lower()
        val = v.strip()
        if key == "password":
            password = val
        elif key == "ssl" and val.lower() == "true":
            use_ssl = True

    scheme = "rediss" if use_ssl else "redis"
    auth = f":{quote(password, safe='')}@" if password else ""
    return f"{scheme}://{auth}{host_port}/0"


def _get_redis_client() -> Optional[redis.Redis]:
    global _REDIS_CLIENT, _REDIS_INITIALIZED
    if _REDIS_INITIALIZED:
        return _REDIS_CLIENT

    _REDIS_INITIALIZED = True
    raw_url = (settings.redis_url or "").strip()
    if not raw_url:
        return None

    try:
        client = redis.Redis.from_url(
            _to_redis_url(raw_url),
            decode_responses=False,
            socket_connect_timeout=2,
            socket_timeout=2,
        )
        client.ping()
        _REDIS_CLIENT = client
        logger.info("AIService session history connected to Redis.")
    except Exception as exc:
        logger.warning("Redis unavailable for chat session history, falling back to in-memory: %s", exc)
        _REDIS_CLIENT = None
    return _REDIS_CLIENT


def _evict_expired(now: float) -> None:
    expired = [k for k, v in _SESSIONS.items() if now - v.updated_at > SESSION_TTL_SECONDS]
    for k in expired:
        _SESSIONS.pop(k, None)

    if len(_SESSIONS) > MAX_SESSIONS:
        oldest = sorted(_SESSIONS.items(), key=lambda kv: kv[1].updated_at)[: len(_SESSIONS) - MAX_SESSIONS]
        for k, _ in oldest:
            _SESSIONS.pop(k, None)


def _split_into_turns(messages: List[ModelMessage]) -> List[List[ModelMessage]]:
    turns: List[List[ModelMessage]] = []
    current: List[ModelMessage] = []
    for msg in messages:
        is_new_turn = isinstance(msg, ModelRequest) and any(isinstance(p, UserPromptPart) for p in msg.parts)
        if is_new_turn and current:
            turns.append(current)
            current = []
        current.append(msg)
    if current:
        turns.append(current)
    return turns


def _strip_tool_parts(turn: List[ModelMessage]) -> List[ModelMessage]:
    cleaned: List[ModelMessage] = []
    for msg in turn:
        if isinstance(msg, ModelRequest):
            kept_parts = [p for p in msg.parts if not isinstance(p, ToolReturnPart)]
            if kept_parts:
                cleaned.append(ModelRequest(parts=kept_parts))
        elif isinstance(msg, ModelResponse):
            kept_parts = [p for p in msg.parts if not isinstance(p, ToolCallPart) and isinstance(p, TextPart)]
            if kept_parts:
                cleaned.append(ModelResponse(parts=kept_parts, model_name=msg.model_name))
    return cleaned


def _strip_binary_content(messages: List[ModelMessage]) -> List[ModelMessage]:
    cleaned: List[ModelMessage] = []
    for msg in messages:
        if isinstance(msg, ModelRequest):
            new_parts = []
            changed = False
            for part in msg.parts:
                if isinstance(part, UserPromptPart) and isinstance(part.content, (list, tuple)):
                    replaced = []
                    part_changed = False
                    for item in part.content:
                        if isinstance(item, BinaryContent):
                            replaced.append("[User attached an image]")
                            part_changed = True
                        else:
                            replaced.append(item)
                    if part_changed:
                        new_parts.append(UserPromptPart(content=replaced, timestamp=part.timestamp))
                        changed = True
                    else:
                        new_parts.append(part)
                else:
                    new_parts.append(part)
            cleaned.append(ModelRequest(parts=new_parts) if changed else msg)
        else:
            cleaned.append(msg)
    return cleaned


def _prune_messages(messages: List[ModelMessage]) -> Optional[List[ModelMessage]]:
    turns = _split_into_turns(messages)
    if not turns:
        return None

    recent_turns = turns[-MAX_HISTORY_TURNS:]
    cutoff = max(0, len(recent_turns) - FULL_TOOL_TURNS)

    result: List[ModelMessage] = []
    for idx, turn in enumerate(recent_turns):
        if idx < cutoff:
            result.extend(_strip_tool_parts(turn))
        else:
            result.extend(turn)

    return result or None


def _load_messages(session_id: str) -> Optional[List[ModelMessage]]:
    client = _get_redis_client()
    if client is not None:
        try:
            raw = client.get(f"{_KEY_PREFIX}{session_id}")
            if raw:
                return ModelMessagesTypeAdapter.validate_json(raw)
            return None
        except Exception as exc:
            logger.warning("Failed to read session %s from Redis: %s", session_id, exc)

    now = time.time()
    _evict_expired(now)
    entry = _SESSIONS.get(session_id)
    return entry.messages if entry is not None else None


def get_pruned_history(session_id: Optional[str]) -> Optional[List[ModelMessage]]:
    if not session_id:
        return None
    messages = _load_messages(session_id)
    if not messages:
        return None
    return _prune_messages(messages)


def save_session_history(session_id: Optional[str], all_messages: List[ModelMessage]) -> None:
    if not session_id:
        return
    turns = _split_into_turns(all_messages)[-MAX_HISTORY_TURNS:]
    trimmed = _strip_binary_content([msg for turn in turns for msg in turn])

    client = _get_redis_client()
    if client is not None:
        try:
            payload = ModelMessagesTypeAdapter.dump_json(trimmed)
            client.set(f"{_KEY_PREFIX}{session_id}", payload, ex=SESSION_TTL_SECONDS)
            return
        except Exception as exc:
            logger.warning("Failed to save session %s to Redis, storing in-memory: %s", session_id, exc)

    now = time.time()
    _evict_expired(now)
    _SESSIONS[session_id] = _SessionEntry(messages=trimmed, updated_at=now)
