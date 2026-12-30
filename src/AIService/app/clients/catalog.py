from typing import Any, Dict, Optional
import httpx
from app.config import settings


async def fetch_product_detail(
    client: httpx.AsyncClient,
    product_id_or_seo: str,
    is_uuid: bool,
) -> Optional[Dict[str, Any]]:
    key = product_id_or_seo.strip()
    if not key:
        return None
    base = settings.catalog_api_base_url.rstrip("/")
    endpoint = (
        f"{base}/api/v1/catalog/products/{key}"
        if is_uuid
        else f"{base}/api/v1/catalog/products/seo/{key}"
    )
    resp = await client.get(endpoint)
    if resp.status_code == 200:
        return resp.json()
    return None
