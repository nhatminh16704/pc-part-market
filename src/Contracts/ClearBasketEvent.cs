namespace eShop.Contracts;

public record ClearBasketEvent(
    string UserId,
    IReadOnlyCollection<Guid>? VariantIds = null) : IntegrationEvent;

