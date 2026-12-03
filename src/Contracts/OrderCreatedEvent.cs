namespace eShop.Contracts;

public record OrderCreatedEvent(
    int OrderId,
    string? OrderStatus,
    string? BuyerName,
    string? BuyerIdentityGuid,
    IEnumerable<OrderStockItem> OrderStockItems) : IntegrationEvent
{
    public OrderCreatedEvent(int orderId, IEnumerable<OrderStockItem> orderStockItems)
        : this(orderId, null, null, null, orderStockItems) { }

    public OrderCreatedEvent(int orderId, object orderStatus, string buyerName, string buyerIdentityGuid, IEnumerable<OrderStockItem> orderStockItems)
        : this(orderId, orderStatus?.ToString(), buyerName, buyerIdentityGuid, orderStockItems) { }
}

