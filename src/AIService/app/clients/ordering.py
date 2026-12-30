from typing import Any, Dict, List
import grpc
from app.config import settings
from app.grpc_gen import ordering_pb2, ordering_pb2_grpc


def _normalize_grpc_target(url_or_host: str) -> str:
    target = url_or_host.strip()
    for prefix in ("http://", "https://"):
        if target.startswith(prefix):
            target = target[len(prefix):]
    return target.rstrip("/")


def _map_order_item(item: Any) -> Dict[str, Any]:
    return {
        "productId": item.product_id,
        "variantId": item.variant_id,
        "sku": item.sku,
        "productName": item.product_name,
        "units": item.units,
        "unitPrice": item.unit_price,
        "discount": item.discount,
        "pictureUrl": item.picture_url or None,
    }


async def fetch_orders_list_grpc(token: str, timeout_seconds: float = 8.0) -> Dict[str, Any]:
    target = _normalize_grpc_target(settings.ordering_grpc_url)
    metadata = [("authorization", f"Bearer {token}")]
    try:
        async with grpc.aio.insecure_channel(target) as channel:
            stub = ordering_pb2_grpc.OrderingStub(channel)
            resp = await stub.GetOrders(
                ordering_pb2.GetOrdersRequest(),
                metadata=metadata,
                timeout=timeout_seconds,
            )

        orders: List[Dict[str, Any]] = [
            {
                "orderId": o.order_id,
                "orderNumber": o.order_number,
                "date": o.date,
                "status": o.status,
                "paymentMethod": o.payment_method,
                "paymentStatus": o.payment_status,
                "total": o.total,
                "orderItems": [_map_order_item(i) for i in o.order_items],
            }
            for o in resp.orders
        ]
        return {"status": "success", "orders": orders}
    except grpc.aio.AioRpcError as exc:
        if exc.code() == grpc.StatusCode.UNAUTHENTICATED:
            return {"status": "unauthenticated"}
        return {"status": "error", "note": f"Ordering gRPC error ({exc.code().name}): {exc.details()}"}


async def fetch_order_detail_by_number_grpc(
    token: str,
    order_number: str,
    timeout_seconds: float = 8.0,
) -> Dict[str, Any]:
    target = _normalize_grpc_target(settings.ordering_grpc_url)
    metadata = [("authorization", f"Bearer {token}")]
    try:
        async with grpc.aio.insecure_channel(target) as channel:
            stub = ordering_pb2_grpc.OrderingStub(channel)
            o = await stub.GetOrderByNumber(
                ordering_pb2.GetOrderByNumberRequest(order_number=order_number.strip()),
                metadata=metadata,
                timeout=timeout_seconds,
            )

        return {
            "status": "success",
            "order": {
                "orderId": o.order_id,
                "orderNumber": o.order_number,
                "date": o.date,
                "status": o.status,
                "paymentMethod": o.payment_method,
                "paymentStatus": o.payment_status,
                "paymentExpiresAt": o.payment_expires_at or None,
                "description": o.description or None,
                "receiverName": o.receiver_name,
                "receiverPhone": o.receiver_phone,
                "province": o.province,
                "district": o.district,
                "ward": o.ward,
                "streetAddress": o.street_address,
                "postalCode": o.postal_code or None,
                "total": o.total,
                "orderItems": [_map_order_item(i) for i in o.order_items],
                "statusHistories": [
                    {
                        "fromStatus": h.from_status or None,
                        "toStatus": h.to_status,
                        "note": h.note or None,
                        "changedBy": h.changed_by,
                        "createdAt": h.created_at,
                    }
                    for h in o.status_histories
                ],
            },
        }
    except grpc.aio.AioRpcError as exc:
        if exc.code() == grpc.StatusCode.UNAUTHENTICATED:
            return {"status": "unauthenticated"}
        if exc.code() == grpc.StatusCode.NOT_FOUND:
            return {"status": "not_found"}
        return {"status": "error", "note": f"Ordering gRPC error ({exc.code().name}): {exc.details()}"}
