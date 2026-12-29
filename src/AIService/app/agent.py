import json
import os
import re
import uuid
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Dict, List, Literal, Optional
import httpx
from pydantic_ai import Agent, RunContext
from pydantic_ai.models.openai import (
    OpenAIResponsesModel,
    OpenAIResponsesModelSettings,
)
from pydantic_ai.providers.openai import OpenAIProvider
from app.config import settings
from app.schemas import ChatPageContext, ProductSearchQuery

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
- When search_products returns items, append `[[cards:0,2]]` at the very end of your reply with only the `idx` values worth showing (use `[[cards:all]]` for all or `[[cards:none]]` for none). Do not mention this tag in text.
- If you output `[[cards:none]]`, do not say products are "currently shown/displayed" on screen; simply say the exact item was not found and optionally suggest alternatives in words (or include their `idx` in `[[cards:...]]` if showing them as alternatives).
""".strip()


@dataclass
class ChatDeps:
    """Dependencies passed into the agent run to collect tool execution context."""
    auth_token: Optional[str] = None
    retrieved_products: list[dict[str, Any]] = field(default_factory=list)
    product_batches: list[list[dict[str, Any]]] = field(default_factory=list)
    retrieved_orders: list[dict[str, Any]] = field(default_factory=list)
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


def _normalize_specs_for_api(raw_specs: Optional[Dict[str, Any]]) -> Optional[Dict[str, str]]:
    if not raw_specs:
        return None
    normalized: Dict[str, str] = {}
    for k, v in raw_specs.items():
        if v is None:
            continue
        key = str(k).strip()
        if not key:
            continue
        if isinstance(v, dict):
            if "min" in v and v["min"] is not None:
                normalized[key] = f">={v['min']}"
            elif "gte" in v and v["gte"] is not None:
                normalized[key] = f">={v['gte']}"
            elif "gt" in v and v["gt"] is not None:
                normalized[key] = f">{v['gt']}"
            elif "max" in v and v["max"] is not None:
                normalized[key] = f"<={v['max']}"
            elif "lte" in v and v["lte"] is not None:
                normalized[key] = f"<={v['lte']}"
            elif "lt" in v and v["lt"] is not None:
                normalized[key] = f"<{v['lt']}"
        else:
            normalized[key] = str(v)
    return normalized or None


async def execute_product_search(query: ProductSearchQuery) -> Dict[str, Any]:
    """
    Query the Search Service (Elasticsearch hybrid search + filters) for matching products.
    """
    url = f"{settings.search_api_base_url.rstrip('/')}/api/v1/search/products/query"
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
        "specs": _normalize_specs_for_api(query.specs),
        "sortBy": query.sort_by,
        "pageSize": limit,
        "pageIndex": 0,
    }

    try:
        async with httpx.AsyncClient(timeout=10.0) as client:
            response = await client.post(url, json=payload)
            if response.status_code == 200:
                result_json = response.json()
                raw_items = result_json.get("data", []) if isinstance(result_json, dict) else []
                total = result_json.get("count", len(raw_items)) if isinstance(result_json, dict) else len(raw_items)

                products: List[Dict[str, Any]] = []
                for item in raw_items:
                    default_variant_id = item.get("defaultVariantId")
                    skus = item.get("skus") or []
                    variants = []
                    if default_variant_id:
                        variants.append({
                            "id": default_variant_id,
                            "sku": skus[0] if skus else "",
                            "model": None,
                            "price": item.get("price", 0),
                            "warrantyMonths": item.get("warrantyMonths", 0),
                        })

                    products.append({
                        "id": item.get("id"),
                        "name": item.get("name"),
                        "seoName": item.get("seoName"),
                        "brand": item.get("brandName"),
                        "category": item.get("categoryName"),
                        "price": item.get("price", 0),
                        "imageUrl": item.get("mainImageUrl"),
                        "specifications": item.get("specifications"),
                        "specsNormalized": item.get("specsNormalized"),
                        "variants": variants,
                    })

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


_CARD_TAG_RE = re.compile(r"\[\[cards:\s*([^\]]*?)\s*\]\]", re.IGNORECASE)


def extract_selected_cards(
    text: str,
    deps: ChatDeps,
    max_cards: int = 8,
) -> tuple[str, list[dict[str, Any]]]:
    matches = list(_CARD_TAG_RE.finditer(text))
    cleaned_text = _CARD_TAG_RE.sub("", text).rstrip()
    if not matches:
        return cleaned_text, deps.get_balanced_products(max_cards=max_cards)

    spec = matches[-1].group(1).strip().lower()
    if spec == "none":
        return cleaned_text, []
    if spec == "all" or not spec:
        return cleaned_text, deps.get_balanced_products(max_cards=max_cards)

    selected: list[dict[str, Any]] = []
    seen_idx: set[int] = set()
    for part in spec.split(","):
        token = part.strip()
        if not token.isdigit():
            continue
        idx = int(token)
        if 0 <= idx < len(deps.retrieved_products) and idx not in seen_idx:
            seen_idx.add(idx)
            selected.append(deps.retrieved_products[idx])
            if len(selected) >= max_cards:
                break

    if not selected:
        return cleaned_text, deps.get_balanced_products(max_cards=max_cards)
    return cleaned_text, selected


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

    compact_products: List[Dict[str, Any]] = []
    if ctx.deps is not None and raw_products:
        ctx.deps.product_batches.append(list(raw_products))
        for p in raw_products:
            pid = p.get("id")
            existing_idx = next(
                (i for i, existing in enumerate(ctx.deps.retrieved_products) if existing.get("id") == pid),
                None,
            )
            if existing_idx is None:
                existing_idx = len(ctx.deps.retrieved_products)
                ctx.deps.retrieved_products.append(p)
            item = _compact_product_for_llm(p)
            item["idx"] = existing_idx
            compact_products.append(item)
    else:
        compact_products = [_compact_product_for_llm(p) for p in raw_products]

    return {
        "status": "success",
        "total_found": result.get("total_found", len(raw_products)),
        "products": compact_products,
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


OrderStatusFilter = Literal[
    "AwaitingPayment",
    "StockConfirmed",
    "Paid",
    "Shipped",
    "Delivered",
    "Cancelled",
]


def _format_order_card(order: Dict[str, Any]) -> Dict[str, Any]:
    items = order.get("orderItems") or []
    first_item = items[0] if items else {}
    item_count = sum(int(i.get("units", 0) or 0) for i in items)
    return {
        "order_id": order.get("orderId"),
        "order_number": order.get("orderNumber", ""),
        "date": order.get("date"),
        "status": order.get("status", ""),
        "payment_status": order.get("paymentStatus", ""),
        "total": order.get("total", 0),
        "item_count": item_count,
        "first_item_name": first_item.get("productName", ""),
        "first_item_image": first_item.get("pictureUrl"),
    }


def _record_order_card(deps: Optional[ChatDeps], order: Dict[str, Any]) -> None:
    if deps is None:
        return
    card = _format_order_card(order)
    order_id = card.get("order_id")
    if order_id is not None and any(o.get("order_id") == order_id for o in deps.retrieved_orders):
        return
    deps.retrieved_orders.append(card)


def _compact_order_summary_for_llm(order: Dict[str, Any]) -> Dict[str, Any]:
    items = order.get("orderItems") or []
    return {
        "order_number": order.get("orderNumber", ""),
        "date": order.get("date"),
        "status": order.get("status", ""),
        "payment_method": order.get("paymentMethod", ""),
        "payment_status": order.get("paymentStatus", ""),
        "total": order.get("total", 0),
        "items": [
            {
                "name": i.get("productName", ""),
                "qty": i.get("units", 0),
                "unit_price": i.get("unitPrice", 0),
            }
            for i in items
        ],
    }


def _compact_order_detail_for_llm(order: Dict[str, Any]) -> Dict[str, Any]:
    items = order.get("orderItems") or []
    histories = order.get("statusHistories") or []
    shipping_parts = [
        p for p in [order.get("ward"), order.get("district"), order.get("province")] if p
    ]
    return {
        "order_number": order.get("orderNumber", ""),
        "date": order.get("date"),
        "status": order.get("status", ""),
        "payment_method": order.get("paymentMethod", ""),
        "payment_status": order.get("paymentStatus", ""),
        "payment_expires_at": order.get("paymentExpiresAt"),
        "total": order.get("total", 0),
        "shipping_area": ", ".join(shipping_parts) if shipping_parts else None,
        "description": order.get("description"),
        "items": [
            {
                "name": i.get("productName", ""),
                "sku": i.get("sku", ""),
                "qty": i.get("units", 0),
                "unit_price": i.get("unitPrice", 0),
                "discount": i.get("discount", 0),
            }
            for i in items
        ],
        "status_histories": [
            {
                "to_status": h.get("toStatus", ""),
                "note": h.get("note"),
                "at": h.get("createdAt"),
            }
            for h in histories
        ],
    }


@support_agent.tool
async def get_orders(
    ctx: RunContext[ChatDeps],
    order_number: Optional[str] = None,
    statuses: Optional[List[OrderStatusFilter]] = None,
) -> Dict[str, Any]:
    """
    Look up the current signed-in customer's orders.
    - Pass `order_number` when the customer asks about a specific order for full details and status history.
    - Leave `order_number` empty to get the 5 most recent orders (newest first).
    - Optionally pass one or more `statuses` to filter the list:
      - 'AwaitingPayment': stock confirmed, awaiting online payment.
      - 'StockConfirmed': COD order with stock confirmed, awaiting confirmation from the shop.
      - 'Paid': online payment succeeded, awaiting confirmation from the shop.
      - 'Shipped': confirmed by the shop, awaiting delivery.
      - 'Delivered': delivered successfully.
      - 'Cancelled': cancelled.
      When the customer asks for orders awaiting shop confirmation, pass ['StockConfirmed', 'Paid'].
    If the customer asks for full order history or spending statistics, direct them to [My Orders](/account) (in the user's language, e.g. [Đơn hàng của tôi](/account)).
    """
    token = ctx.deps.auth_token if ctx.deps is not None else None
    if not token:
        return {
            "status": "unauthenticated",
            "note": "User is not signed in. Politely ask them to log in to check their orders.",
        }

    base = settings.ordering_api_base_url.strip().rstrip("/")
    if not base:
        return {"status": "error", "note": "Ordering service URL is not configured."}

    headers = {"Authorization": f"Bearer {token}"}
    try:
        async with httpx.AsyncClient(timeout=8.0) as client:
            list_resp = await client.get(f"{base}/api/v1/orders/", headers=headers)
            if list_resp.status_code == 401:
                return {
                    "status": "unauthenticated",
                    "note": "User session expired or invalid. Politely ask them to sign in again.",
                }
            if list_resp.status_code != 200:
                return {
                    "status": "error",
                    "note": f"Could not fetch orders (HTTP {list_resp.status_code}).",
                }

            all_orders = list_resp.json()
            if not isinstance(all_orders, list):
                all_orders = []

            if order_number:
                target = order_number.strip().lower()
                owned = any(
                    str(o.get("orderNumber", "")).strip().lower() == target
                    for o in all_orders
                )
                if not owned:
                    return {
                        "status": "not_found",
                        "note": "No matching order found for this account.",
                    }

                detail_resp = await client.get(
                    f"{base}/api/v1/orders/by-number/{order_number.strip()}",
                    headers=headers,
                )
                if detail_resp.status_code != 200:
                    return {
                        "status": "not_found",
                        "note": "No matching order found for this account.",
                    }

                detail = detail_resp.json()
                _record_order_card(ctx.deps, detail)
                return {
                    "status": "success",
                    "order": _compact_order_detail_for_llm(detail),
                }

            filtered = all_orders
            if statuses:
                target_statuses = {s.lower() for s in statuses}
                filtered = [
                    o for o in all_orders
                    if str(o.get("status", "")).lower() in target_statuses
                ]

            filtered = sorted(
                filtered,
                key=lambda o: str(o.get("date") or ""),
                reverse=True,
            )
            recent = filtered[:5]
            for order in recent:
                _record_order_card(ctx.deps, order)

            result: Dict[str, Any] = {
                "status": "success",
                "total_orders": len(filtered),
                "orders": [_compact_order_summary_for_llm(o) for o in recent],
            }
            if len(filtered) == 0:
                result["note"] = "No matching orders found for this account."
            elif len(filtered) > 5:
                result["note"] = (
                    f"Showing the 5 most recent orders out of {len(filtered)}. "
                    "Direct the user to [My Orders](/account) (localized to the user's language, e.g. [Đơn hàng của tôi](/account)) for full history."
                )
            return result
    except httpx.RequestError as exc:
        return {"status": "error", "note": f"Ordering service unreachable: {exc}"}
