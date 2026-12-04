namespace eShop.Payment.API.Model;

public class WebhookEvent
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = PaymentProviders.Stripe;
    public string ProviderEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = "{}";
    public DateTime ProcessedAt { get; set; }
}

