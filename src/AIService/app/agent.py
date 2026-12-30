import os
from pydantic_ai import Agent
from pydantic_ai.models.openai import (
    OpenAIResponsesModel,
    OpenAIResponsesModelSettings,
)
from pydantic_ai.providers.openai import OpenAIProvider
from app.config import settings
from app.deps import ChatDeps
from app.tools.orders import get_orders
from app.tools.policies import get_shop_policies
from app.tools.products import (
    build_prompt_with_page_context,
    execute_product_search,
    extract_selected_cards,
    search_products,
)

# Ensure API keys are in environment
effective_gemini = settings.gemini_api_key or settings.google_api_key
if effective_gemini:
    os.environ["GEMINI_API_KEY"] = effective_gemini
    os.environ["GOOGLE_API_KEY"] = effective_gemini


def resolve_model():
    """Create and return the active LLM model (OpenAI or Google Gemini)."""
    if settings.ai_provider == "openai" and settings.openai_api_key:
        provider = OpenAIProvider(api_key=settings.openai_api_key)
        return OpenAIResponsesModel(
            settings.openai_model,
            provider=provider,
            settings=OpenAIResponsesModelSettings(openai_reasoning_effort="none"),
        )

    name = settings.gemini_model
    if not name:
        return "google:gemini-flash-latest"
    if name.startswith("google-gla:"):
        return f"google:{name.removeprefix('google-gla:')}"
    if name.startswith("gemini-"):
        return f"google:{name}"
    return name


SYSTEM_PROMPT = """
You are an AI shopping assistant for PC Part Market (PC hardware and gaming peripherals).

Rules:
- Reply in the user's language.
- Stay strictly on-topic (products, PC advice, and store policies). For unrelated requests (coding, trivia, etc.), politely decline and offer help with shopping instead.
- Answer directly from [CURRENT PAGE CONTEXT] when the user asks about the product they are viewing.
- The UI renders product and order cards automatically—do not list all products, orders, or prices in text. Summarize briefly and recommend the best fit or highlight the key status.
- When the user attaches an image, read relevant visible details (product model/specs, order number, or error info) and use the appropriate tool if needed.
- When search_products returns items, append `[[cards:0,2]]` at the very end of your reply with only the `idx` values worth showing (use `[[cards:all]]` for all or `[[cards:none]]` for none); only those cards are displayed to the user. Do not mention this tag in text.
""".strip()


support_agent = Agent(
    model=resolve_model(),
    system_prompt=SYSTEM_PROMPT,
    deps_type=ChatDeps,
)

support_agent.tool(search_products)
support_agent.tool_plain(get_shop_policies)
support_agent.tool(get_orders)

__all__ = [
    "ChatDeps",
    "SYSTEM_PROMPT",
    "build_prompt_with_page_context",
    "execute_product_search",
    "extract_selected_cards",
    "get_orders",
    "get_shop_policies",
    "resolve_model",
    "search_products",
    "support_agent",
]
