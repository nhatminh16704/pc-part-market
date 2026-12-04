namespace eShop.Contracts;

public record PaymentLineItem(
    string ProductName,
    long UnitAmount,
    int Quantity,
    string? ImageUrl = null);

public record OrderAwaitingPaymentEvent(
    int OrderId,
    string? OrderStatus = null,
    string? BuyerName = null,
    string? BuyerIdentityGuid = null,
    string? OrderNumber = null,
    long TotalAmount = 0,
    DateTime? PaymentExpiresAt = null,
    IReadOnlyList<PaymentLineItem>? Items = null) : IntegrationEvent;
