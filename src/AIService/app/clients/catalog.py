import json
from typing import Any, Dict, Optional
import grpc
import httpx
from app.config import settings
from app.grpc_gen import catalog_pb2, catalog_pb2_grpc


def _normalize_grpc_target(url_or_host: str) -> str:
    target = url_or_host.strip()
    for prefix in ("http://", "https://"):
        if target.startswith(prefix):
            target = target[len(prefix):]
    return target.rstrip("/")


async def fetch_product_detail(
    client: httpx.AsyncClient,
    product_id_or_seo: str,
    is_uuid: bool,
) -> Optional[Dict[str, Any]]:
    key = product_id_or_seo.strip()
    if not key:
        return None

    if is_uuid:
        target = _normalize_grpc_target(settings.catalog_grpc_url)
        try:
            async with grpc.aio.insecure_channel(target) as channel:
                stub = catalog_pb2_grpc.CatalogStub(channel)
                doc = await stub.GetProductSearchDocument(
                    catalog_pb2.GetProductSearchDocumentRequest(id=key),
                    timeout=5.0,
                )

            specs = doc.specifications
            if isinstance(specs, str) and specs:
                try:
                    specs = json.loads(specs)
                except json.JSONDecodeError:
                    specs = {}

            return {
                "id": doc.id,
                "name": doc.name,
                "brand": {"name": doc.brand_name} if doc.brand_name else None,
                "category": {"name": doc.category_name} if doc.category_name else None,
                "specifications": specs,
                "variants": [
                    {
                        "id": doc.default_variant_id,
                        "model": None,
                        "price": doc.min_price,
                        "warrantyMonths": doc.warranty_months,
                    }
                ] if doc.default_variant_id else [],
            }
        except grpc.aio.AioRpcError:
            return None

    base = settings.catalog_api_base_url.rstrip("/")
    resp = await client.get(f"{base}/api/v1/catalog/products/seo/{key}")
    if resp.status_code == 200:
        return resp.json()
    return None
