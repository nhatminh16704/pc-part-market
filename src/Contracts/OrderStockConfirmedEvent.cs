namespace eShop.Contracts;

public record OrderStockConfirmedEvent(int OrderId) : IntegrationEvent;

