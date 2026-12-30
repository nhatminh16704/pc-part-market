from typing import Any, Dict
import httpx
from app.config import settings


async def post_structured_search(
    client: httpx.AsyncClient,
    payload: Dict[str, Any],
) -> httpx.Response:
    url = f"{settings.search_api_base_url.rstrip('/')}/api/v1/search/products/query"
    return await client.post(url, json=payload)
