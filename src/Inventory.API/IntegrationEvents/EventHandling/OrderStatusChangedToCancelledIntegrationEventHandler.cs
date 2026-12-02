using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class OrderStatusChangedToCancelledIntegrationEventHandler(
    InventoryContext inventoryContext,
    ILogger<OrderStatusChangedToCancelledIntegrationEventHandler> logger) :
    IConsumer<OrderStatusChangedToCancelledIntegrationEvent>
{
    public async Task Consume(ConsumeContext<OrderStatusChangedToCancelledIntegrationEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var reservation = await inventoryContext.StockReservations
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.OrderId == @event.OrderId, ct);

        if (reservation is null || reservation.Status != StockReservationStatus.Reserved)
        {
            logger.LogInformation("No active reservation to release for order {OrderId} (Status: {Status})",
                @event.OrderId, reservation?.Status ?? "NONE");
            return;
        }

        var now = DateTime.UtcNow;

        foreach (var item in reservation.Items.OrderBy(i => i.VariantId))
        {
            await inventoryContext.StockItems
                .Where(s => s.VariantId == item.VariantId && s.ReservedQuantity >= item.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(s => s.ReservedQuantity, s => s.ReservedQuantity - item.Quantity)
                    .SetProperty(s => s.UpdatedAt, now), ct);

            var stock = await inventoryContext.StockItems
                .AsNoTracking()
                .Where(s => s.VariantId == item.VariantId)
                .Select(s => new { s.QuantityOnHand, s.ReservedQuantity })
                .FirstAsync(ct);

            inventoryContext.StockMovements.Add(new StockMovement
            {
                VariantId = item.VariantId,
                Type = StockMovementType.Release,
                QuantityDelta = item.Quantity,
                BalanceAfter = stock.QuantityOnHand - stock.ReservedQuantity,
                ReferenceId = @event.OrderId.ToString(),
                Note = $"Released reservation for cancelled order {@event.OrderId}",
                CreatedAt = now
            });
        }

        reservation.Status = StockReservationStatus.Released;
        reservation.UpdatedAt = now;

        await inventoryContext.SaveChangesAsync(ct);
    }
}
