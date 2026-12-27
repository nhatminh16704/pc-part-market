import logging
from typing import List, Optional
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
_KEY_PREFIX = "chat:session:"

_REDIS_CLIENT: Optional[redis.Redis] = None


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


def _get_redis_client() -> redis.Redis:
    global _REDIS_CLIENT
    if _REDIS_CLIENT is not None:
        return _REDIS_CLIENT

    raw_url = (settings.redis_url or "").strip()
    if not raw_url:
        raise RuntimeError("REDIS_URL is not configured for chat session history.")

    _REDIS_CLIENT = redis.Redis.from_url(
        _to_redis_url(raw_url),
        decode_responses=False,
        socket_connect_timeout=2,
        socket_timeout=2,
    )
    return _REDIS_CLIENT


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


def get_pruned_history(session_id: Optional[str]) -> Optional[List[ModelMessage]]:
    if not session_id:
        return None
    raw = _get_redis_client().get(f"{_KEY_PREFIX}{session_id}")
    if not raw:
        return None
    messages = ModelMessagesTypeAdapter.validate_json(raw)
    return _prune_messages(messages)


def save_session_history(session_id: Optional[str], all_messages: List[ModelMessage]) -> None:
    if not session_id:
        return
    turns = _split_into_turns(all_messages)[-MAX_HISTORY_TURNS:]
    trimmed = _strip_binary_content([msg for turn in turns for msg in turn])
    payload = ModelMessagesTypeAdapter.dump_json(trimmed)
    _get_redis_client().set(f"{_KEY_PREFIX}{session_id}", payload, ex=SESSION_TTL_SECONDS)
