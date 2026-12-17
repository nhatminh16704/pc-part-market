using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class CommitStockConsumer(
    InventoryContext inventoryContext,
    ILogger<CommitStockConsumer> logger) :
    IConsumer<OrderPaidEvent>
{
    public async Task Consume(ConsumeContext<OrderPaidEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var reservation = await inventoryContext.LockReservationWithItemsAsync(@event.OrderId, ct);

        if (reservation is null || reservation.Status != StockReservationStatus.Reserved)
        {
            logger.LogInformation("No active reservation to commit for order {OrderId} (Status: {Status})",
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
                || stock.QuantityOnHand < item.Quantity
                || stock.ReservedQuantity < item.Quantity)
            {
                throw new InvalidOperationException(
                    $"Failed to commit stock for order {@event.OrderId}, variant {item.VariantId}, qty {item.Quantity}.");
            }

            stock.QuantityOnHand -= item.Quantity;
            stock.ReservedQuantity -= item.Quantity;
            stock.UpdatedAt = now;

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
