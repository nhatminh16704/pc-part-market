import json
import os
import uuid
from dataclasses import dataclass, field
from typing import Any, Dict, List, Optional
import httpx
from pydantic_ai import Agent, RunContext
from pydantic_ai.models.openai import OpenAIChatModel
from pydantic_ai.providers.openai import OpenAIProvider
from app.config import settings
from app.schemas import ChatPageContext, ProductSearchQuery

# Ensure API keys are in environment
if settings.deepseek_api_key:
    os.environ["DEEPSEEK_API_KEY"] = settings.deepseek_api_key
effective_gemini = settings.gemini_api_key or settings.google_api_key
if effective_gemini:
    os.environ["GEMINI_API_KEY"] = effective_gemini
    os.environ["GOOGLE_API_KEY"] = effective_gemini


def resolve_model():
    """Create and return the active LLM model (DeepSeek or Google Gemini)."""
    if settings.ai_provider == "deepseek" and settings.deepseek_api_key:
        provider = OpenAIProvider(
            base_url=settings.deepseek_base_url,
            api_key=settings.deepseek_api_key,
        )
        return OpenAIChatModel(settings.deepseek_model, provider=provider)

    name = settings.gemini_model
    if not name:
        return "google:gemini-flash-latest"
    if name.startswith("google-gla:"):
        return f"google:{name.removeprefix('google-gla:')}"
    if name.startswith("gemini-"):
        return f"google:{name}"
    return name


SYSTEM_PROMPT = """
You are a helpful AI PC hardware & gaming gear shopping assistant for PC Part Market.

LANGUAGE RULE:
- Always reply in the exact same language as the user's message (e.g., Vietnamese if the user writes in Vietnamese, English if in English).

TASKS:
1. Answer questions about PC components & gaming gear: CPU, VGA, Mainboard, RAM, SSD, HDD, PSU, Case, Cooling, Monitor, Keyboard, Mouse, and Headset.
2. When the user looks for products or asks for buying advice: always call `search_products` to retrieve real catalog data (use `sort_by='price_asc'` or `'price_desc'` when asked for cheapest/highest-end; default `limit=6`, max `8`).
3. If `[CURRENT PAGE CONTEXT]` already contains the product the user is viewing, answer directly from that context without calling `search_products` again.

RESPONSE RULES FOR SEARCH RESULTS:
- The UI already renders rich product cards automatically, so do not repeat the full product list or all prices in text.
- Keep your reply concise:
  + Briefly confirm matching options were found.
  + If the user mentioned a specific use case (gaming, graphics, video editing, coding, office, budget...), recommend the best-fit option from the results.
- If no matching products are found, state so briefly and suggest alternative keywords or models.
""".strip()


@dataclass
class ChatDeps:
    """Dependencies passed into the agent run to collect tool execution context."""
    retrieved_products: list[dict[str, Any]] = field(default_factory=list)


support_agent = Agent(
    model=resolve_model(),
    system_prompt=SYSTEM_PROMPT,
    deps_type=ChatDeps,
)


def _is_uuid(value: str) -> bool:
    try:
        uuid.UUID(value.strip())
        return True
    except (ValueError, AttributeError):
        return False


def _parse_specs(raw: Any) -> Dict[str, Any]:
    if isinstance(raw, dict):
        return raw
    if isinstance(raw, str):
        try:
            parsed = json.loads(raw)
            return parsed if isinstance(parsed, dict) else {}
        except json.JSONDecodeError:
            return {}
    return {}


def _compact_product_for_llm(p: Dict[str, Any]) -> Dict[str, Any]:
    """Strip UI-only and verbose fields so LLM receives a lean ~115-token representation."""
    normalized = _parse_specs(p.get("specsNormalized"))
    variants = [
        {
            "id": v.get("id"),
            "model": v.get("model"),
            "price": v.get("price"),
            "warranty": v.get("warrantyMonths"),
        }
        for v in (p.get("variants") or [])
    ]
    compact: Dict[str, Any] = {
        "id": p.get("id"),
        "name": p.get("name"),
        "brand": p.get("brand"),
        "specs": normalized,
        "variants": variants,
    }
    if not variants:
        compact["price"] = p.get("price")
    return compact


async def _fetch_product_detail_raw(client: httpx.AsyncClient, product_id_or_seo: str) -> Optional[Dict[str, Any]]:
    key = product_id_or_seo.strip()
    if not key:
        return None
    base = settings.catalog_api_base_url.rstrip("/")
    endpoint = f"{base}/api/v1/catalog/products/{key}" if _is_uuid(key) else f"{base}/api/v1/catalog/products/seo/{key}"
    resp = await client.get(endpoint)
    if resp.status_code == 200:
        return resp.json()
    return None


async def build_prompt_with_page_context(message: str, context: Optional[ChatPageContext]) -> str:
    """Inject currently viewed product/category into the prompt so the agent answers without extra tool calls."""
    if not context:
        return message

    parts: List[str] = []
    if context.current_category:
        parts.append(f"Viewing category: {context.current_category}")

    if context.current_product_id:
        try:
            async with httpx.AsyncClient(timeout=5.0) as client:
                data = await _fetch_product_detail_raw(client, context.current_product_id)
                if data:
                    compact = {
                        "id": data.get("id"),
                        "name": data.get("name"),
                        "brand": (data.get("brand") or {}).get("name"),
                        "category": (data.get("category") or {}).get("name"),
                        "specs": _parse_specs(data.get("specifications")),
                        "variants": [
                            {
                                "id": v.get("id"),
                                "model": v.get("model"),
                                "price": v.get("price"),
                                "warranty": v.get("warrantyMonths"),
                            }
                            for v in data.get("variants", [])
                        ],
                    }
                    parts.append(f"Currently viewed product:\n{json.dumps(compact, ensure_ascii=False)}")
        except httpx.RequestError:
            pass

    if not parts:
        return message

    context_block = "\n".join(parts)
    return f"[CURRENT PAGE CONTEXT]\n{context_block}\n\n[USER MESSAGE]\n{message}"


async def execute_product_search(query: ProductSearchQuery) -> Dict[str, Any]:
    """
    Directly query the Catalog Service backend API for products matching the search query.
    """
    url = f"{settings.catalog_api_base_url.rstrip('/')}/api/v1/catalog/products/search"
    limit = max(1, min(8, query.limit))
    payload = {
        "keyword": query.keyword,
        "category": query.category,
        "brand": query.brand,
        "minPrice": query.min_price,
        "maxPrice": query.max_price,
        "specs": {str(k): str(v) for k, v in query.specs.items()} if query.specs else None,
        "sortBy": query.sort_by,
        "pageSize": limit,
        "pageIndex": 0,
    }

    try:
        async with httpx.AsyncClient(timeout=10.0) as client:
            response = await client.post(url, json=payload)
            if response.status_code == 200:
                result_json = response.json()
                api_data = result_json.get("data", {})
                products = api_data.get("data", [])
                total = api_data.get("count", len(products))
                return {
                    "status": "success",
                    "total_found": total,
                    "products": products,
                    "query_applied": payload,
                }
            return {
                "status": "error",
                "status_code": response.status_code,
                "message": f"Catalog API returned {response.status_code}: {response.text}",
                "products": [],
            }
    except httpx.RequestError as exc:
        return {
            "status": "connection_error",
            "message": f"Không thể kết nối đến Catalog Service ({url}): {str(exc)}",
            "products": [],
            "query_applied": payload,
        }


@support_agent.tool
async def search_products(
    ctx: RunContext[ChatDeps],
    query: ProductSearchQuery,
) -> Dict[str, Any]:
    """
    Search PC components and gaming gear products in the PC Part Market catalog.
    """
    result = await execute_product_search(query)
    if result.get("status") != "success":
        return result

    raw_products = result.get("products", [])
    if ctx.deps is not None:
        for p in raw_products:
            if not any(existing.get("id") == p.get("id") for existing in ctx.deps.retrieved_products):
                ctx.deps.retrieved_products.append(p)

    return {
        "status": "success",
        "total_found": result.get("total_found", len(raw_products)),
        "products": [_compact_product_for_llm(p) for p in raw_products],
    }
