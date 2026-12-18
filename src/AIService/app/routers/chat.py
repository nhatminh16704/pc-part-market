from typing import Any, Dict
import uuid
from fastapi import APIRouter, HTTPException, status
from pydantic_ai import UsageLimits
from app.config import settings
from app.schemas import ChatRequest, ChatResponse, ProductSearchQuery
from app.agent import support_agent, execute_product_search, build_prompt_with_page_context, ChatDeps
from app.services.session_history import get_pruned_history, save_session_history

router = APIRouter(prefix="/api/chat", tags=["Chat"])


@router.post("", response_model=ChatResponse)
async def chat_with_agent(request: ChatRequest) -> ChatResponse:
    """
    Chat endpoint communicating with the PydanticAI Agent (DeepSeek / Gemini).
    The agent autonomously decides when to invoke the `search_products` tool
    to query the Catalog API with structured schemas (keyword, category, brand, price, specs).
    """
    active_model, has_key = settings.get_active_provider_info()

    if not has_key:
        return ChatResponse(
            reply=(
                "[Placeholder] Chưa cấu hình API Key trong file .env. "
                "Vui lòng thiết lập DEEPSEEK_API_KEY hoặc GEMINI_API_KEY để bắt đầu."
            ),
            session_id=request.session_id,
            model=active_model,
            products=[],
        )

    try:
        # Run agent with PydanticAI and ChatDeps to collect matched products
        session_id = request.session_id or str(uuid.uuid4())
        deps = ChatDeps()
        history = get_pruned_history(session_id)
        enriched_prompt = await build_prompt_with_page_context(request.message, request.context)
        result = await support_agent.run(
            enriched_prompt,
            deps=deps,
            message_history=history,
            usage_limits=UsageLimits(request_limit=3),
        )
        save_session_history(session_id, result.all_messages())
        reply_content = getattr(result, "output", getattr(result, "data", str(result)))

        # Format products for UI cards (round-robin across multi-tool search batches, max 8)
        cards = deps.get_balanced_products(max_cards=8)

        return ChatResponse(
            reply=str(reply_content),
            session_id=session_id,
            model=active_model,
            products=cards,
        )
    except Exception as e:
        raise HTTPException(
            status_code=status.HTTP_500_INTERNAL_SERVER_ERROR,
            detail=f"Lỗi khi tương tác với Agent: {str(e)}",
        )


@router.post("/search", response_model=Dict[str, Any])
async def search_catalog_products(query: ProductSearchQuery) -> Dict[str, Any]:
    """
    Directly execute product search against Catalog Service with structured schema:
    keyword, category, brand, min_price, max_price, and specs.
    """
    return await execute_product_search(query)
