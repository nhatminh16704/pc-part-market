namespace eShop.Contracts;

public record OrderCreatedEvent(
    int OrderId,
    string? OrderStatus,
    string? BuyerName,
    string? BuyerIdentityGuid,
    IEnumerable<OrderStockItem> OrderStockItems) : IntegrationEvent;
