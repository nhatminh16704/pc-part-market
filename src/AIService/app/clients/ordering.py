import httpx
from app.config import settings


async def fetch_orders_list(
    client: httpx.AsyncClient,
    token: str,
) -> httpx.Response:
    base = settings.ordering_api_base_url.strip().rstrip("/")
    return await client.get(f"{base}/api/v1/orders/", headers={"Authorization": f"Bearer {token}"})


async def fetch_order_detail_by_number(
    client: httpx.AsyncClient,
    token: str,
    order_number: str,
) -> httpx.Response:
    base = settings.ordering_api_base_url.strip().rstrip("/")
    return await client.get(
        f"{base}/api/v1/orders/by-number/{order_number.strip()}",
        headers={"Authorization": f"Bearer {token}"},
    )
