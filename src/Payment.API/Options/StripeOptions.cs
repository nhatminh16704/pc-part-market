namespace eShop.Payment.API.Options;

public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    public string SecretKey { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string Currency { get; set; } = "vnd";
    public string SuccessUrl { get; set; } = "http://localhost:5173/orders/{ORDER_ID}?payment=success";
    public string CancelUrl { get; set; } = "http://localhost:5173/orders/{ORDER_ID}?payment=cancelled";
}

