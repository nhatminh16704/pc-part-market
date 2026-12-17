using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class ReleaseStockConsumer(
    InventoryContext inventoryContext,
    ILogger<ReleaseStockConsumer> logger) :
    IConsumer<OrderCancelledEvent>
{
    public async Task Consume(ConsumeContext<OrderCancelledEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var reservation = await inventoryContext.LockReservationWithItemsAsync(@event.OrderId, ct);

        if (reservation is null || reservation.Status != StockReservationStatus.Reserved)
        {
            logger.LogInformation("No active reservation to release for order {OrderId} (Status: {Status})",
                @event.OrderId, reservation?.Status ?? "NONE");
            return;
        }

        var orderedItems = reservation.Items
            .OrderBy(i => i.VariantId)
            .ToList();

        var stockByVariant = await inventoryContext.LockStockItemsAsync(
            orderedItems.Select(i => i.VariantId),
            ct);

        var now = DateTime.UtcNow;

        foreach (var item in orderedItems)
        {
            if (!stockByVariant.TryGetValue(item.VariantId, out var stock)
                || stock.ReservedQuantity < item.Quantity)
            {
                continue;
            }

            stock.ReservedQuantity -= item.Quantity;
            stock.UpdatedAt = now;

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
