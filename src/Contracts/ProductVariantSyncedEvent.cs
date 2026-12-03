namespace eShop.Contracts;

public record ProductVariantSyncedEvent(
    Guid VariantId,
    string Sku,
    int InitialQuantity) : IntegrationEvent;

