namespace eShop.Contracts;

public record ConfirmedOrderStockItem(Guid VariantId, bool HasStock);

public record OrderStockRejectedEvent(
    int OrderId,
    List<ConfirmedOrderStockItem> OrderStockItems) : IntegrationEvent;

