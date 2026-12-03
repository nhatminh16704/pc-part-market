namespace eShop.Contracts;

public record OrderPaymentSucceededEvent(int OrderId) : IntegrationEvent;

