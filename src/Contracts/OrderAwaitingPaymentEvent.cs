namespace eShop.Contracts;

public record OrderAwaitingPaymentEvent(
    int OrderId,
    string? OrderStatus = null,
    string? BuyerName = null,
    string? BuyerIdentityGuid = null,
    string? OrderNumber = null,
    long TotalAmount = 0,
    DateTime? PaymentExpiresAt = null) : IntegrationEvent
{
    public OrderAwaitingPaymentEvent(
        int orderId,
        object orderStatus,
        string buyerName,
        string buyerIdentityGuid,
        string? orderNumber = null,
        long totalAmount = 0,
        DateTime? paymentExpiresAt = null)
        : this(orderId, orderStatus?.ToString(), buyerName, buyerIdentityGuid, orderNumber, totalAmount, paymentExpiresAt) { }
}

