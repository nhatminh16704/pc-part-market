namespace eShop.Contracts;

public record OrderPaidEvent(
    int OrderId,
    string? OrderStatus,
    string? BuyerName,
    string? BuyerIdentityGuid,
    IEnumerable<OrderStockItem> OrderStockItems) : IntegrationEvent
{
    public OrderPaidEvent(int orderId, IEnumerable<OrderStockItem> orderStockItems)
        : this(orderId, null, null, null, orderStockItems) { }

    public OrderPaidEvent(int orderId, object orderStatus, string buyerName, string buyerIdentityGuid, IEnumerable<OrderStockItem> orderStockItems)
        : this(orderId, orderStatus?.ToString(), buyerName, buyerIdentityGuid, orderStockItems) { }
}

