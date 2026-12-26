import base64
import binascii
import json
from typing import Any, AsyncIterator, Dict, Optional
import uuid
from fastapi import APIRouter, Header, HTTPException, status
from fastapi.responses import StreamingResponse
from pydantic_ai import Agent, BinaryContent, UsageLimits
from pydantic_ai.messages import PartDeltaEvent, PartStartEvent, TextPart, TextPartDelta
from app.config import settings
from app.schemas import ChatRequest, ChatResponse
from app.agent import support_agent, build_prompt_with_page_context, ChatDeps, extract_selected_cards
from app.services.session_history import get_pruned_history, save_session_history

router = APIRouter(prefix="/api/chat", tags=["Chat"])


def _extract_bearer_token(authorization: Optional[str]) -> Optional[str]:
    if not authorization:
        return None
    parts = authorization.strip().split(" ", 1)
    if len(parts) == 2 and parts[0].lower() == "bearer" and parts[1].strip():
        return parts[1].strip()
    return None


MAX_IMAGE_BYTES = 4 * 1024 * 1024


def _build_agent_prompt(
    enriched_prompt: str,
    image_base64: Optional[str],
    image_media_type: Optional[str],
) -> Any:
    if not image_base64:
        return enriched_prompt
    if not image_media_type:
        raise ValueError("image_media_type is required when image_base64 is provided.")

    raw = image_base64.strip()
    if "," in raw and raw.lower().startswith("data:"):
        raw = raw.split(",", 1)[1]

    try:
        image_bytes = base64.b64decode(raw, validate=True)
    except (binascii.Error, ValueError) as exc:
        raise ValueError("Invalid base64 image payload.") from exc

    if len(image_bytes) == 0:
        raise ValueError("Image payload is empty.")
    if len(image_bytes) > MAX_IMAGE_BYTES:
        raise ValueError("Image exceeds the 4 MB size limit.")

    text = enriched_prompt.strip() or "What is this image? Help me find matching products if applicable."
    return [text, BinaryContent(data=image_bytes, media_type=image_media_type)]


@router.post("", response_model=ChatResponse)
async def chat_with_agent(
    request: ChatRequest,
    authorization: Optional[str] = Header(default=None),
) -> ChatResponse:
    """
    Chat endpoint communicating with the PydanticAI Agent (OpenAI / Gemini).
    The agent autonomously decides when to invoke the `search_products` tool
    to query the Catalog API with structured schemas (keyword, category, brand, price, specs).
    """
    active_model, has_key = settings.get_active_provider_info()

    if not has_key:
        return ChatResponse(
            reply=(
                "[Placeholder] Chưa cấu hình API Key trong file .env. "
                "Vui lòng thiết lập OPENAI_API_KEY hoặc GEMINI_API_KEY để bắt đầu."
            ),
            session_id=request.session_id,
            model=active_model,
            products=[],
        )

    try:
        # Run agent with PydanticAI and ChatDeps to collect matched products
        session_id = request.session_id or str(uuid.uuid4())
        deps = ChatDeps(auth_token=_extract_bearer_token(authorization))
        history = get_pruned_history(session_id)
        enriched_prompt = await build_prompt_with_page_context(request.message, request.context)
        agent_prompt = _build_agent_prompt(
            enriched_prompt,
            request.image_base64,
            request.image_media_type,
        )
        result = await support_agent.run(
            agent_prompt,
            deps=deps,
            message_history=history,
            usage_limits=UsageLimits(request_limit=6),
        )
        save_session_history(session_id, result.all_messages())
        reply_content = getattr(result, "output", getattr(result, "data", str(result)))

        # Format products for UI cards (LLM-selected via [[cards:...]] tag or fallback round-robin, max 8)
        clean_reply, cards = extract_selected_cards(str(reply_content), deps, max_cards=8)

        return ChatResponse(
            reply=clean_reply,
            session_id=session_id,
            model=active_model,
            products=cards,
            orders=deps.retrieved_orders,
        )
    except ValueError as e:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail=str(e),
        )
    except Exception as e:
        raise HTTPException(
            status_code=status.HTTP_500_INTERNAL_SERVER_ERROR,
            detail=f"Lỗi khi tương tác với Agent: {str(e)}",
        )


class _CardTagStreamFilter:
    """Buffers potential `[[cards:...]]` tags so they never leak into streamed SSE deltas."""

    _PREFIX = "[[cards:"

    def __init__(self) -> None:
        self._buf = ""
        self.raw_text = ""

    def feed(self, chunk: str) -> str:
        self.raw_text += chunk
        self._buf += chunk
        emit = ""
        while self._buf:
            idx = self._buf.find("[")
            if idx == -1:
                emit += self._buf
                self._buf = ""
                break
            if idx > 0:
                emit += self._buf[:idx]
                self._buf = self._buf[idx:]

            end = self._buf.find("]]")
            if end != -1:
                candidate = self._buf[: end + 2]
                if not candidate.lower().startswith(self._PREFIX):
                    emit += candidate
                self._buf = self._buf[end + 2 :]
                continue

            lower_buf = self._buf.lower()
            if self._PREFIX.startswith(lower_buf) or lower_buf.startswith(self._PREFIX):
                # Could still be an incomplete [[cards:...]] tag; wait for more chunks
                break
            emit += self._buf[0]
            self._buf = self._buf[1:]
        return emit

    def flush(self) -> str:
        if not self._buf:
            return ""
        tail = self._buf
        self._buf = ""
        if tail.lower().startswith(self._PREFIX):
            return ""
        return tail


def _sse_event(event: str, payload: Dict[str, Any]) -> str:
    return f"event: {event}\ndata: {json.dumps(payload, ensure_ascii=False)}\n\n"


@router.post("/stream")
async def stream_chat_with_agent(
    request: ChatRequest,
    authorization: Optional[str] = Header(default=None),
) -> StreamingResponse:
    """
    SSE streaming chat endpoint: emits `delta` text chunks as they arrive
    and a final `done` event containing `session_id`, `model`, and balanced `products`.
    """
    active_model, has_key = settings.get_active_provider_info()
    session_id = request.session_id or str(uuid.uuid4())

    async def event_generator() -> AsyncIterator[str]:
        if not has_key:
            yield _sse_event(
                "delta",
                {"text": "[Placeholder] Chưa cấu hình API Key trong file .env."},
            )
            yield _sse_event(
                "done",
                {"session_id": session_id, "model": active_model, "products": [], "orders": []},
            )
            return

        deps = ChatDeps(auth_token=_extract_bearer_token(authorization))
        history = get_pruned_history(session_id)
        try:
            enriched_prompt = await build_prompt_with_page_context(request.message, request.context)
            agent_prompt = _build_agent_prompt(
                enriched_prompt,
                request.image_base64,
                request.image_media_type,
            )
            stream_filter = _CardTagStreamFilter()
            async with support_agent.iter(
                agent_prompt,
                deps=deps,
                message_history=history,
                usage_limits=UsageLimits(request_limit=6),
            ) as run:
                async for node in run:
                    if Agent.is_model_request_node(node):
                        async with node.stream(run.ctx) as req_stream:
                            async for ev in req_stream:
                                chunk = ""
                                if isinstance(ev, PartStartEvent) and isinstance(ev.part, TextPart) and ev.part.content:
                                    chunk = ev.part.content
                                elif isinstance(ev, PartDeltaEvent) and isinstance(ev.delta, TextPartDelta) and ev.delta.content_delta:
                                    chunk = ev.delta.content_delta
                                if chunk:
                                    safe = stream_filter.feed(chunk)
                                    if safe:
                                        yield _sse_event("delta", {"text": safe})

            tail = stream_filter.flush()
            if tail:
                yield _sse_event("delta", {"text": tail})

            save_session_history(session_id, run.all_messages())
            _, cards = extract_selected_cards(stream_filter.raw_text, deps, max_cards=8)
            yield _sse_event(
                "done",
                {
                    "session_id": session_id,
                    "model": active_model,
                    "products": cards,
                    "orders": deps.retrieved_orders,
                },
            )
        except Exception as exc:
            yield _sse_event("error", {"message": f"Lỗi khi tương tác với Agent: {exc}"})

    return StreamingResponse(
        event_generator(),
        media_type="text/event-stream",
        headers={
            "Cache-Control": "no-cache",
            "X-Accel-Buffering": "no",
        },
    )
