import json
from typing import Any, Dict, List
import grpc
from app.config import settings
from app.grpc_gen import search_pb2, search_pb2_grpc


def _normalize_grpc_target(url_or_host: str) -> str:
    target = url_or_host.strip()
    for prefix in ("http://", "https://"):
        if target.startswith(prefix):
            target = target[len(prefix):]
    return target.rstrip("/")


async def search_products_grpc(
    keyword: str | None,
    category: str | None,
    brand: str | None,
    min_price: int | None,
    max_price: int | None,
    specs: Dict[str, str] | None,
    sort_by: str | None,
    page_index: int = 0,
    page_size: int = 12,
    timeout_seconds: float = 10.0,
) -> Dict[str, Any]:
    target = _normalize_grpc_target(settings.search_grpc_url)
    request = search_pb2.SearchProductsRequest(
        keyword=keyword or "",
        category=category or "",
        brand=brand or "",
        min_price=min_price or 0,
        has_min_price=min_price is not None,
        max_price=max_price or 0,
        has_max_price=max_price is not None,
        specs=specs or {},
        sort_by=sort_by or "",
        page_index=page_index,
        page_size=page_size,
    )

    try:
        async with grpc.aio.insecure_channel(target) as channel:
            stub = search_pb2_grpc.SearchStub(channel)
            response = await stub.SearchProducts(request, timeout=timeout_seconds)

        products: List[Dict[str, Any]] = []
        for item in response.items:
            variants = []
            if item.default_variant_id:
                variants.append({
                    "id": item.default_variant_id,
                    "sku": item.skus[0] if item.skus else "",
                    "model": None,
                    "price": item.price,
                    "warrantyMonths": item.warranty_months,
                })

            specs_obj = None
            if item.specifications_json:
                try:
                    specs_obj = json.loads(item.specifications_json)
                except json.JSONDecodeError:
                    specs_obj = None

            specs_norm = None
            if item.specs_normalized_json:
                try:
                    specs_norm = json.loads(item.specs_normalized_json)
                except json.JSONDecodeError:
                    specs_norm = None

            products.append({
                "id": item.id,
                "name": item.name,
                "seoName": item.seo_name,
                "brand": item.brand_name or None,
                "category": item.category_name,
                "price": item.price,
                "inStock": bool(item.in_stock),
                "imageUrl": item.main_image_url or None,
                "specifications": specs_obj,
                "specsNormalized": specs_norm,
                "variants": variants,
            })

        return {
            "status": "success",
            "total_found": response.count,
            "products": products,
        }
    except grpc.aio.AioRpcError as exc:
        return {
            "status": "connection_error",
            "message": f"Không thể kết nối đến Search gRPC ({target}): {exc.code().name} - {exc.details()}",
            "products": [],
        }
