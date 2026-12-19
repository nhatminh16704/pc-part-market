import json
import os
import uuid
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Dict, List, Literal, Optional
import httpx
from pydantic_ai import Agent, RunContext
from pydantic_ai.models.openai import (
    OpenAIChatModel,
    OpenAIResponsesModel,
    OpenAIResponsesModelSettings,
)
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
    """Create and return the active LLM model (DeepSeek, OpenAI, or Google Gemini)."""
    if settings.ai_provider == "deepseek" and settings.deepseek_api_key:
        provider = OpenAIProvider(
            base_url=settings.deepseek_base_url,
            api_key=settings.deepseek_api_key,
        )
        return OpenAIChatModel(settings.deepseek_model, provider=provider)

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
- The UI renders product cards automatically—do not list all products or prices in text. Summarize briefly and recommend the best fit for the user's use case or budget.
""".strip()


@dataclass
class ChatDeps:
    """Dependencies passed into the agent run to collect tool execution context."""
    retrieved_products: list[dict[str, Any]] = field(default_factory=list)
    product_batches: list[list[dict[str, Any]]] = field(default_factory=list)
    empty_search_count: int = 0

    def get_balanced_products(self, max_cards: int = 8) -> list[dict[str, Any]]:
        if len(self.product_batches) <= 1:
            return self.retrieved_products[:max_cards]

        balanced: list[dict[str, Any]] = []
        seen_ids: set[Any] = set()
        max_len = max((len(b) for b in self.product_batches), default=0)

        for idx in range(max_len):
            for batch in self.product_batches:
                if idx >= len(batch):
                    continue
                item = batch[idx]
                pid = item.get("id")
                if pid is not None and pid in seen_ids:
                    continue
                if pid is not None:
                    seen_ids.add(pid)
                balanced.append(item)
                if len(balanced) >= max_cards:
                    return balanced

        return balanced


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
    variants = []
    for v in (p.get("variants") or []):
        item: Dict[str, Any] = {
            "id": v.get("id"),
            "model": v.get("model"),
            "price": v.get("price"),
            "warranty": v.get("warrantyMonths"),
        }
        if v.get("stock") is not None:
            item["stock"] = v.get("stock")
        variants.append(item)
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


CATEGORY_TYPE_TO_SEO: Dict[str, str] = {
    "vga": "vga-card-man-hinh",
    "cpu": "cpu-bo-vi-xu-ly",
    "mainboard": "mainboard-bo-mach-chu",
    "ram": "ram-bo-nho-trong",
    "ssd": "o-cung-ssd",
    "hdd": "o-cung-hdd",
    "psu": "psu-nguon-may-tinh",
    "case": "case-vo-may-tinh",
    "cooler": "tan-nhiet-cooling",
    "monitor": "monitor-man-hinh",
    "keyboard": "keyboard",
    "mouse": "mouse",
    "headset": "headset",
}


async def _fetch_variant_availability(client: httpx.AsyncClient, variant_ids: List[str]) -> Optional[Dict[str, int]]:
    base = settings.inventory_api_base_url.strip().rstrip("/")
    if not base or not variant_ids:
        return None
    try:
        resp = await client.post(
            f"{base}/api/v1/inventory/availability",
            json={"variantIds": variant_ids},
            timeout=2.5,
        )
        if resp.status_code == 200:
            data = resp.json()
            if isinstance(data, dict):
                return {str(k).lower(): int(v) for k, v in data.items()}
    except Exception:
        pass
    return None


async def execute_product_search(query: ProductSearchQuery) -> Dict[str, Any]:
    """
    Directly query the Catalog Service backend API for products matching the search query.
    """
    url = f"{settings.catalog_api_base_url.rstrip('/')}/api/v1/catalog/products/search"
    limit = max(1, min(8, query.limit))

    keyword = query.keyword.strip() if query.keyword else None
    brand = query.brand.strip() if query.brand else None
    category = CATEGORY_TYPE_TO_SEO.get(query.category, query.category) if query.category else None

    # Guard: AMD/NVIDIA are GPU chipmakers, not AIB card brands; move them into keyword for VGA queries.
    if query.category == "vga" and brand and brand.lower() in {"amd", "nvidia"}:
        if not keyword or brand.lower() not in keyword.lower():
            keyword = f"{keyword} {brand}".strip() if keyword else brand
        brand = None

    payload = {
        "keyword": keyword,
        "category": category,
        "brand": brand,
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
                raw_data = result_json.get("data", []) if isinstance(result_json, dict) else result_json
                if isinstance(raw_data, dict):
                    products = raw_data.get("data", [])
                    total = raw_data.get("count", len(products))
                elif isinstance(raw_data, list):
                    products = raw_data
                    total = result_json.get("count", len(products)) if isinstance(result_json, dict) else len(products)
                else:
                    products = []
                    total = 0

                variant_ids = [
                    str(v["id"])
                    for p in products
                    for v in (p.get("variants") or [])
                    if v.get("id")
                ]
                availability = await _fetch_variant_availability(client, variant_ids)
                if availability is not None:
                    for p in products:
                        total_stock = 0
                        for v in (p.get("variants") or []):
                            vid = str(v.get("id", "")).lower()
                            qty = availability.get(vid, 0)
                            v["stock"] = qty
                            total_stock += qty
                        p["quantity"] = total_stock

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
    Search PC components and gaming gear in the catalog.
    Call immediately whenever product category or intent is clear instead of asking follow-up questions first;
    only ask before searching if product type is unknown or a full PC build lacks budget/use-case.
    Re-call for a specific product when checking live stock.
    If no products match, you may retry ONCE with relaxed criteria; if still empty, stop and report clearly.
    """
    if ctx.deps is not None and ctx.deps.empty_search_count >= 2:
        return {
            "status": "blocked",
            "total_found": 0,
            "products": [],
            "note": "Search retry limit reached. Stop searching and answer the user directly.",
        }

    result = await execute_product_search(query)
    if result.get("status") != "success":
        return result

    raw_products = result.get("products", [])
    if not raw_products and ctx.deps is not None:
        ctx.deps.empty_search_count += 1
        note = (
            "No exact match. You may call search_products ONCE more with relaxed criteria (broader keyword or budget) to suggest alternatives."
            if ctx.deps.empty_search_count == 1
            else "Still no products matched. Stop searching immediately, inform the user clearly, and do NOT call search_products again."
        )
        return {
            "status": "empty",
            "total_found": 0,
            "products": [],
            "note": note,
        }

    if ctx.deps is not None and raw_products:
        ctx.deps.product_batches.append(list(raw_products))
        for p in raw_products:
            if not any(existing.get("id") == p.get("id") for existing in ctx.deps.retrieved_products):
                ctx.deps.retrieved_products.append(p)

    return {
        "status": "success",
        "total_found": result.get("total_found", len(raw_products)),
        "products": [_compact_product_for_llm(p) for p in raw_products],
    }


PolicyTopic = Literal[
    "shipping",
    "warranty",
    "return_refund",
    "payment",
    "order_cancellation",
    "installment",
    "vat_invoice",
    "support_contact",
]
_POLICIES_PATH = Path(__file__).resolve().parent / "data" / "shop_policies.json"
_POLICIES_CACHE: Optional[Dict[str, Any]] = None


def _load_shop_policies() -> Dict[str, Any]:
    global _POLICIES_CACHE
    if _POLICIES_CACHE is None:
        with _POLICIES_PATH.open("r", encoding="utf-8") as f:
            _POLICIES_CACHE = json.load(f)
    return _POLICIES_CACHE


@support_agent.tool_plain
def get_shop_policies(topic: PolicyTopic) -> Dict[str, Any]:
    """
    Call for official store policies by topic:
    'shipping', 'warranty', 'return_refund', 'payment', 'order_cancellation',
    'installment', 'vat_invoice', or 'support_contact'.
    """
    policies = _load_shop_policies()
    entry = policies.get(topic)
    if entry is None:
        return {"status": "not_found", "available_topics": list(policies.keys())}
    return {"status": "success", "topic": topic, **entry}
