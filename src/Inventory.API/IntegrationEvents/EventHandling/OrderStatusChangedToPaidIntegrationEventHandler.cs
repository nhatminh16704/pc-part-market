using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class OrderStatusChangedToPaidIntegrationEventHandler(
    InventoryContext inventoryContext,
    ILogger<OrderStatusChangedToPaidIntegrationEventHandler> logger) :
    IConsumer<OrderStatusChangedToPaidIntegrationEvent>
{
    public async Task Consume(ConsumeContext<OrderStatusChangedToPaidIntegrationEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var reservation = await inventoryContext.StockReservations
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.OrderId == @event.OrderId, ct);

        if (reservation is null || reservation.Status != StockReservationStatus.Reserved)
        {
            logger.LogInformation("No active reservation to commit for order {OrderId} (Status: {Status})",
                @event.OrderId, reservation?.Status ?? "NONE");
            return;
        }

        var now = DateTime.UtcNow;

        foreach (var item in reservation.Items.OrderBy(i => i.VariantId))
        {
            var affected = await inventoryContext.StockItems
                .Where(s => s.VariantId == item.VariantId
                    && s.QuantityOnHand >= item.Quantity
                    && s.ReservedQuantity >= item.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(s => s.QuantityOnHand, s => s.QuantityOnHand - item.Quantity)
                    .SetProperty(s => s.ReservedQuantity, s => s.ReservedQuantity - item.Quantity)
                    .SetProperty(s => s.UpdatedAt, now), ct);

            if (affected == 0)
            {
                throw new InvalidOperationException(
                    $"Failed to commit stock for order {@event.OrderId}, variant {item.VariantId}, qty {item.Quantity}.");
            }

            var stock = await inventoryContext.StockItems
                .AsNoTracking()
                .Where(s => s.VariantId == item.VariantId)
                .Select(s => new { s.QuantityOnHand })
                .FirstAsync(ct);

            inventoryContext.StockMovements.Add(new StockMovement
            {
                VariantId = item.VariantId,
                Type = StockMovementType.Commit,
                QuantityDelta = -item.Quantity,
                BalanceAfter = stock.QuantityOnHand,
                ReferenceId = @event.OrderId.ToString(),
                Note = $"Committed stock for paid order {@event.OrderId}",
                CreatedAt = now
            });
        }

        reservation.Status = StockReservationStatus.Committed;
        reservation.UpdatedAt = now;

        await inventoryContext.SaveChangesAsync(ct);
    }
}
