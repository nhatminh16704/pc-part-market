import asyncio
import json
import os
import re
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
Bạn là Trợ lý AI tư vấn linh kiện máy tính & gaming gear chuyên nghiệp tại PC Part Market.

NHIỆM VỤ:
1. Giải đáp thắc mắc về linh kiện PC & gaming gear: CPU, VGA, Mainboard, RAM, SSD, HDD, Nguồn (PSU), Case, Tản nhiệt, Màn hình, Bàn phím, Chuột, Tai nghe.
2. Khi khách cần tìm kiếm linh kiện hoặc tư vấn mua sắm: Luôn gọi `search_products` để lấy dữ liệu thực tế từ kho Catalog (có thể dùng `sort_by='price_asc'` hoặc `'price_desc'` khi hỏi rẻ nhất/cao cấp nhất, mặc định limit 6, tối đa 8).
3. Nếu ngữ cảnh đã có sẵn thông tin sản phẩm khách đang xem trên trang, hãy trả lời trực tiếp dựa trên ngữ cảnh đó (không cần gọi lại search). Chỉ gọi `get_product_detail` khi cần đọc thêm mô tả/thông số chi tiết chưa có sẵn.
4. Khi khách hỏi còn hàng hay hết hàng (hoặc trước khi chốt gợi ý mua): Gọi `check_stock_availability` với danh sách `variant_ids` đã có.
5. Khi khách nhờ kiểm tra tương thích giữa các linh kiện (CPU, Mainboard, RAM, VGA, PSU, Case) hoặc nhờ build cấu hình PC: Gọi `check_pc_compatibility`.

QUY TẮC PHẢN HỒI KHI TRẢ KẾT QUẢ TÌM KIẾM:
- Giao diện đã tự động hiển thị danh sách thẻ card sản phẩm trực quan nên không cần liệt kê lặp lại toàn bộ danh sách sản phẩm hay giá tiền.
- Trả lời ngắn gọn:
  + Thông báo vắn tắt đã tìm thấy các mẫu phù hợp.
  + NẾU khách có đề cập use-case cụ thể (chơi game, đồ họa, render video, lập trình, văn phòng...): Tư vấn ngắn gọn mẫu tối ưu nhất từ danh sách.
- Nếu không tìm thấy sản phẩm trong kho: Báo ngắn gọn và gợi ý từ khóa hoặc model thay thế tương đương.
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
        parts.append(f"Khách đang xem danh mục: {context.current_category}")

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
                    parts.append(f"Sản phẩm khách đang mở xem:\n{json.dumps(compact, ensure_ascii=False)}")
        except httpx.RequestError:
            pass

    if not parts:
        return message

    context_block = "\n".join(parts)
    return f"[NGỮ CẢNH TRANG HIỆN TẠI]\n{context_block}\n\n[CÂU HỎI CỦA KHÁCH]\n{message}"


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
    Tìm kiếm và tra cứu sản phẩm linh kiện máy tính & gaming gear trong Catalog.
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


@support_agent.tool
async def get_product_detail(
    ctx: RunContext[ChatDeps],
    product_id_or_seo: str,
) -> Dict[str, Any]:
    """
    Fallback lấy đầy đủ mô tả và toàn bộ bảng thông số kỹ thuật thô của 1 sản phẩm theo UUID hoặc seoName khi cần kiểm tra thông số chi tiết chưa có trong kết quả search.
    """
    try:
        async with httpx.AsyncClient(timeout=10.0) as client:
            data = await _fetch_product_detail_raw(client, product_id_or_seo)
            if not data:
                return {"status": "not_found", "message": f"Không tìm thấy sản phẩm '{product_id_or_seo}'."}

            return {
                "status": "success",
                "id": data.get("id"),
                "name": data.get("name"),
                "brand": (data.get("brand") or {}).get("name"),
                "category": (data.get("category") or {}).get("name"),
                "description": data.get("description"),
                "specifications": _parse_specs(data.get("specifications")),
                "variants": [
                    {
                        "id": v.get("id"),
                        "sku": v.get("sku"),
                        "model": v.get("model"),
                        "price": v.get("price"),
                        "warranty": v.get("warrantyMonths"),
                    }
                    for v in data.get("variants", [])
                ],
            }
    except httpx.RequestError as exc:
        return {"status": "connection_error", "message": f"Lỗi kết nối Catalog Service: {exc}"}


@support_agent.tool
async def check_stock_availability(
    ctx: RunContext[ChatDeps],
    variant_ids: List[str],
) -> Dict[str, Any]:
    """
    Kiểm tra số lượng tồn kho khả dụng thực tế trong Inventory Service cho danh sách variant_ids (UUID).
    """
    clean_ids = [vid.strip() for vid in variant_ids if _is_uuid(vid)]
    if not clean_ids:
        return {"status": "error", "message": "Cần cung cấp ít nhất 1 variantId hợp lệ (UUID)."}

    url = f"{settings.inventory_api_base_url.rstrip('/')}/api/v1/inventory/availability"
    try:
        async with httpx.AsyncClient(timeout=10.0) as client:
            resp = await client.post(url, json={"variantIds": clean_ids})
            if resp.status_code != 200:
                return {
                    "status": "error",
                    "status_code": resp.status_code,
                    "message": f"Inventory API returned {resp.status_code}",
                }
            availability: Dict[str, int] = resp.json()
            in_stock = [vid for vid, qty in availability.items() if qty > 0]
            out_of_stock = [vid for vid in clean_ids if availability.get(vid, 0) <= 0]
            return {
                "status": "success",
                "availability": availability,
                "in_stock_count": len(in_stock),
                "out_of_stock_ids": out_of_stock,
            }
    except httpx.RequestError as exc:
        return {"status": "connection_error", "message": f"Không thể kết nối Inventory Service: {exc}"}


def _extract_token(text: str, pattern: str) -> Optional[str]:
    m = re.search(pattern, text, flags=re.IGNORECASE)
    return m.group(1).upper() if m else None


def _extract_int(text: str, pattern: str) -> Optional[int]:
    m = re.search(pattern, text, flags=re.IGNORECASE)
    return int(m.group(1)) if m else None


@support_agent.tool
async def check_pc_compatibility(
    ctx: RunContext[ChatDeps],
    cpu_id_or_seo: Optional[str] = None,
    mainboard_id_or_seo: Optional[str] = None,
    ram_id_or_seo: Optional[str] = None,
    vga_id_or_seo: Optional[str] = None,
    psu_id_or_seo: Optional[str] = None,
    case_id_or_seo: Optional[str] = None,
) -> Dict[str, Any]:
    """
    Kiểm tra tính tương thích giữa các linh kiện PC (CPU ↔ Mainboard socket, Mainboard ↔ RAM DDR4/DDR5, VGA ↔ PSU công suất nguồn, Mainboard/VGA ↔ Case) dựa trên dữ liệu thực tế từ Catalog.
    """
    targets = {
        "cpu": cpu_id_or_seo,
        "mainboard": mainboard_id_or_seo,
        "ram": ram_id_or_seo,
        "vga": vga_id_or_seo,
        "psu": psu_id_or_seo,
        "case": case_id_or_seo,
    }
    provided = {k: v for k, v in targets.items() if v}
    if len(provided) < 2:
        return {"status": "error", "message": "Cần ít nhất 2 linh kiện để kiểm tra tương thích."}

    try:
        async with httpx.AsyncClient(timeout=10.0) as client:
            keys = list(provided.keys())
            results = await asyncio.gather(
                *[_fetch_product_detail_raw(client, provided[k]) for k in keys]
            )
    except httpx.RequestError as exc:
        return {"status": "connection_error", "message": f"Lỗi kết nối Catalog Service: {exc}"}

    components: Dict[str, Dict[str, Any]] = {}
    missing: List[str] = []
    for k, data in zip(keys, results):
        if not data:
            missing.append(f"{k}:{provided[k]}")
            continue
        specs = _parse_specs(data.get("specifications"))
        blob = f"{data.get('name', '')} {json.dumps(specs, ensure_ascii=False)}"
        components[k] = {
            "id": data.get("id"),
            "name": data.get("name"),
            "blob": blob,
        }

    issues: List[str] = []
    warnings: List[str] = []

    socket_pattern = r"\b(LGA\s?1851|LGA\s?1700|LGA\s?1200|AM5|AM4)\b"
    ram_pattern = r"\b(DDR5|DDR4)\b"

    if "cpu" in components and "mainboard" in components:
        cpu_socket = _extract_token(components["cpu"]["blob"], socket_pattern)
        mb_socket = _extract_token(components["mainboard"]["blob"], socket_pattern)
        if cpu_socket and mb_socket:
            if cpu_socket.replace(" ", "") != mb_socket.replace(" ", ""):
                issues.append(f"CPU dùng socket {cpu_socket} không khớp với Mainboard ({mb_socket}).")
        else:
            warnings.append("Chưa xác định rõ socket CPU/Mainboard từ thông số, cần kiểm tra thêm.")

    if "mainboard" in components and "ram" in components:
        mb_ram = _extract_token(components["mainboard"]["blob"], ram_pattern)
        ram_type = _extract_token(components["ram"]["blob"], ram_pattern)
        if mb_ram and ram_type and mb_ram != ram_type:
            issues.append(f"Mainboard hỗ trợ {mb_ram} nhưng RAM đang chọn là {ram_type}.")

    if "vga" in components and "psu" in components:
        vga_psu_req = _extract_int(components["vga"]["blob"], r"(\d{3,4})\s*W")
        psu_watt = _extract_int(components["psu"]["blob"], r"(\d{3,4})\s*W")
        if vga_psu_req and psu_watt:
            if psu_watt < vga_psu_req:
                issues.append(f"Nguồn {psu_watt}W thấp hơn mức khuyến nghị ({vga_psu_req}W) của VGA.")
            elif psu_watt == vga_psu_req:
                warnings.append(f"Nguồn {psu_watt}W vừa đủ mức tối thiểu khuyến nghị ({vga_psu_req}W), nên cân nhắc dư thêm 100W để ổn định lâu dài.")

    if "mainboard" in components and "case" in components:
        mb_form = _extract_token(components["mainboard"]["blob"], r"\b(E-ATX|MICRO-ATX|MATX|MINI-ITX|ITX|ATX)\b")
        if mb_form == "E-ATX" and "E-ATX" not in components["case"]["blob"].upper():
            warnings.append("Mainboard chuẩn E-ATX cần kiểm tra kỹ Case có hỗ trợ E-ATX hay không.")

    return {
        "status": "success",
        "compatible": len(issues) == 0,
        "issues": issues,
        "warnings": warnings,
        "missing_products": missing,
        "checked_components": {k: v["name"] for k, v in components.items()},
    }
