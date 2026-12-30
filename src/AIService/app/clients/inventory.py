from typing import Dict, List, Optional
import httpx
from app.config import settings


async def fetch_variant_availability(
    client: httpx.AsyncClient,
    variant_ids: List[str],
) -> Optional[Dict[str, int]]:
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
