from typing import Any, Dict, List, Literal, Optional
import httpx
from pydantic_ai import RunContext
from app.config import settings
from app.deps import ChatDeps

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
