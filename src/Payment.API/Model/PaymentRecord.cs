namespace eShop.Payment.API.Model;

public static class PaymentProviders
{
    public const string Stripe = "STRIPE";
}

public static class PaymentRecordStatus
{
    public const string AwaitingPayment = "AwaitingPayment";
    public const string Pending = "Pending";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public const string Expired = "Expired";
    public const string Refunded = "Refunded";
}

public class PaymentRecord
{
    public Guid Id { get; set; }
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public string Provider { get; set; } = PaymentProviders.Stripe;
    public long Amount { get; set; }
    public string Currency { get; set; } = "vnd";
    public string Status { get; set; } = PaymentRecordStatus.AwaitingPayment;
    public string? CheckoutSessionId { get; set; }
    public string? PaymentIntentId { get; set; }
    public string? CheckoutUrl { get; set; }
    public string? ItemsJson { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

