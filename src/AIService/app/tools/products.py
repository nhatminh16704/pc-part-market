import json
import re
import uuid
from typing import Any, Dict, List, Optional
import httpx
from pydantic_ai import RunContext
from app.config import settings
from app.deps import ChatDeps
from app.schemas import ChatPageContext, ProductSearchQuery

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

_CARD_TAG_RE = re.compile(r"\[\[cards:\s*([^\]]*?)\s*\]\]", re.IGNORECASE)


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
                "message": f"Search API returned {response.status_code}: {response.text}",
                "products": [],
            }
    except httpx.RequestError as exc:
        return {
            "status": "connection_error",
            "message": f"Không thể kết nối đến Search Service ({url}): {str(exc)}",
            "products": [],
            "query_applied": payload,
        }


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
