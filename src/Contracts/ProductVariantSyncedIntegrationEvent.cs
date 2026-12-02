namespace eShop.Contracts;

public record ProductVariantSyncedIntegrationEvent(
    Guid VariantId,
    string Sku,
    int InitialQuantity) : IntegrationEvent;
