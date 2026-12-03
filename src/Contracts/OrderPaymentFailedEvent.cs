namespace eShop.Contracts;

public record OrderPaymentFailedEvent(int OrderId) : IntegrationEvent;

