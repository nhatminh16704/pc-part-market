using eShop.Contracts;
using eShop.Payment.API.Infrastructure;
using eShop.Payment.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Payment.API.IntegrationEvents.EventHandling;

public class OrderCancelledConsumer(
    PaymentContext db,
    ILogger<OrderCancelledConsumer> logger) : IConsumer<OrderCancelledEvent>
{
    public async Task Consume(ConsumeContext<OrderCancelledEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;

        var activePayments = await db.Payments
            .Where(p => p.OrderId == @event.OrderId &&
                        (p.Status == PaymentRecordStatus.AwaitingPayment || p.Status == PaymentRecordStatus.Pending))
            .ToListAsync(ct);

        if (activePayments.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        foreach (var payment in activePayments)
        {
            payment.Status = PaymentRecordStatus.Expired;
            payment.FailureReason = "Order cancelled.";
            payment.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Marked {Count} payment record(s) expired for cancelled order {OrderId}",
            activePayments.Count, @event.OrderId);
    }
}
