namespace eShop.Contracts;

public record OrderAwaitingPaymentEvent(
    int OrderId,
    string? OrderStatus = null,
    string? BuyerName = null,
    string? BuyerIdentityGuid = null,
    string? OrderNumber = null,
    long TotalAmount = 0,
    DateTime? PaymentExpiresAt = null) : IntegrationEvent;
