namespace eShop.Contracts;

public record ProductPriceChangedEvent(
    int ProductId,
    decimal NewPrice,
    decimal OldPrice) : IntegrationEvent;

