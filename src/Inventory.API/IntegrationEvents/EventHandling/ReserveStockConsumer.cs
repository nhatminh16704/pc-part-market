using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class ReserveStockConsumer(
    InventoryContext inventoryContext,
    ILogger<ReserveStockConsumer> logger) :
    IConsumer<OrderCreatedEvent>
{
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var existingReservation = await inventoryContext.StockReservations
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrderId == @event.OrderId, ct);

        if (existingReservation is not null)
        {
            var alreadyConfirmed = existingReservation.Status is StockReservationStatus.Reserved or StockReservationStatus.Committed;
            if (alreadyConfirmed)
            {
                await context.Publish(new OrderStockConfirmedEvent(@event.OrderId), ct);
            }
            return;
        }

        var requestedItems = @event.OrderStockItems
            .GroupBy(i => i.VariantId)
            .Select(g => new { VariantId = g.Key, Units = g.Sum(x => x.Units) })
            .OrderBy(x => x.VariantId)
            .ToList();

        // Lock all requested StockItems in 1 deterministic query (ORDER BY variant_id FOR UPDATE)
        var stockByVariant = await inventoryContext.LockStockItemsAsync(
            requestedItems.Select(i => i.VariantId),
            ct);

        var confirmedOrderStockItems = new List<ConfirmedOrderStockItem>(requestedItems.Count);
        var allAvailable = true;

        foreach (var item in requestedItems)
        {
            var hasStock = stockByVariant.TryGetValue(item.VariantId, out var stock)
                && (stock.QuantityOnHand - stock.ReservedQuantity) >= item.Units;

            confirmedOrderStockItems.Add(new ConfirmedOrderStockItem(item.VariantId, hasStock));
            if (!hasStock)
            {
                allAvailable = false;
            }
        }

        if (!allAvailable)
        {
            // No writes occurred on stock_items, so no savepoint or dead tuples are created
            await context.Publish(
                new OrderStockRejectedEvent(@event.OrderId, confirmedOrderStockItems),
                ct);
            return;
        }

        var now = DateTime.UtcNow;
        var movements = new List<StockMovement>(requestedItems.Count);

        foreach (var item in requestedItems)
        {
            var stock = stockByVariant[item.VariantId];
            stock.ReservedQuantity += item.Units;
            stock.UpdatedAt = now;

            movements.Add(new StockMovement
            {
                VariantId = item.VariantId,
                Type = StockMovementType.Reserve,
                QuantityDelta = -item.Units,
                BalanceAfter = stock.QuantityOnHand - stock.ReservedQuantity,
                ReferenceId = @event.OrderId.ToString(),
                Note = $"Reserved for order {@event.OrderId}",
                CreatedAt = now
            });
        }

        var reservation = new StockReservation
        {
            OrderId = @event.OrderId,
            Status = StockReservationStatus.Reserved,
            CreatedAt = now,
            Items = requestedItems.Select(i => new StockReservationItem
            {
                VariantId = i.VariantId,
                Quantity = i.Units
            }).ToList()
        };

        inventoryContext.StockReservations.Add(reservation);
        inventoryContext.StockMovements.AddRange(movements);

        await context.Publish(new OrderStockConfirmedEvent(@event.OrderId), ct);
    }
}
