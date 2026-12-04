using System.Text.Json;
using eShop.Contracts;
using eShop.Payment.API.Infrastructure;
using eShop.Payment.API.Model;
using eShop.Payment.API.Options;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace eShop.Payment.API.IntegrationEvents.EventHandling;

public class OrderAwaitingPaymentConsumer(
    PaymentContext db,
    IOptions<StripeOptions> stripeOptions,
    ILogger<OrderAwaitingPaymentConsumer> logger) : IConsumer<OrderAwaitingPaymentEvent>
{
    public async Task Consume(ConsumeContext<OrderAwaitingPaymentEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;

        var exists = await db.Payments.AnyAsync(p => p.OrderId == @event.OrderId, ct);
        if (exists)
        {
            return;
        }

        if (!Guid.TryParse(@event.BuyerIdentityGuid, out var customerId))
        {
            logger.LogWarning("Invalid BuyerIdentityGuid {BuyerIdentityGuid} for Order {OrderId}",
                @event.BuyerIdentityGuid, @event.OrderId);
            return;
        }

        var now = DateTime.UtcNow;
        db.Payments.Add(new PaymentRecord
        {
            Id = Guid.NewGuid(),
            OrderId = @event.OrderId,
            OrderNumber = @event.OrderNumber ?? string.Empty,
            CustomerId = customerId,
            Provider = PaymentProviders.Stripe,
            Amount = @event.TotalAmount,
            Currency = stripeOptions.Value.Currency,
            Status = PaymentRecordStatus.AwaitingPayment,
            ItemsJson = @event.Items is { Count: > 0 } ? JsonSerializer.Serialize(@event.Items) : null,
            ExpiresAt = @event.PaymentExpiresAt,
            CreatedAt = now,
            UpdatedAt = now
        });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Initialized payment record for order {OrderId} ({OrderNumber})",
            @event.OrderId, @event.OrderNumber);
    }
}

