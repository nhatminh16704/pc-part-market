namespace eShop.Contracts;

public record OrderCancelledEvent(
    int OrderId,
    string? OrderStatus = null,
    string? BuyerName = null,
    string? BuyerIdentityGuid = null) : IntegrationEvent
{
    public OrderCancelledEvent(int orderId, object orderStatus, string buyerName, string buyerIdentityGuid)
        : this(orderId, orderStatus?.ToString(), buyerName, buyerIdentityGuid) { }
}

