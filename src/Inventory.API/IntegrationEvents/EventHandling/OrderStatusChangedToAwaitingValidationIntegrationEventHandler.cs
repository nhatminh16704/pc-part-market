using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class OrderStatusChangedToAwaitingValidationIntegrationEventHandler(
    InventoryContext inventoryContext,
    ILogger<OrderStatusChangedToAwaitingValidationIntegrationEventHandler> logger) :
    IConsumer<OrderStatusChangedToAwaitingValidationIntegrationEvent>
{
    public async Task Consume(ConsumeContext<OrderStatusChangedToAwaitingValidationIntegrationEvent> context)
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
                await context.Publish(new OrderStockConfirmedIntegrationEvent(@event.OrderId), ct);
            }
            return;
        }

        var requestedItems = @event.OrderStockItems
            .GroupBy(i => i.VariantId)
            .Select(g => new { VariantId = g.Key, Units = g.Sum(x => x.Units) })
            .OrderBy(x => x.VariantId)
            .ToList();

        var now = DateTime.UtcNow;
        var tx = inventoryContext.Database.CurrentTransaction;
        const string savepointName = "before_stock_reserve";

        if (tx is not null)
        {
            await tx.CreateSavepointAsync(savepointName, ct);
        }

        var confirmedOrderStockItems = new List<ConfirmedOrderStockItem>(requestedItems.Count);
        var movements = new List<StockMovement>(requestedItems.Count);
        var allReserved = true;

        foreach (var item in requestedItems)
        {
            var affected = await inventoryContext.StockItems
                .Where(s => s.VariantId == item.VariantId && (s.QuantityOnHand - s.ReservedQuantity) >= item.Units)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(s => s.ReservedQuantity, s => s.ReservedQuantity + item.Units)
                    .SetProperty(s => s.UpdatedAt, now), ct);

            var hasStock = affected > 0;
            confirmedOrderStockItems.Add(new ConfirmedOrderStockItem(item.VariantId, hasStock));

            if (!hasStock)
            {
                allReserved = false;
            }
            else
            {
                var stock = await inventoryContext.StockItems
                    .AsNoTracking()
                    .Where(s => s.VariantId == item.VariantId)
                    .Select(s => new { s.QuantityOnHand, s.ReservedQuantity })
                    .FirstAsync(ct);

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
        }

        if (!allReserved)
        {
            if (tx is not null)
            {
                await tx.RollbackToSavepointAsync(savepointName, ct);
            }

            await context.Publish(
                new OrderStockRejectedIntegrationEvent(@event.OrderId, confirmedOrderStockItems),
                ct);
            return;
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

        await context.Publish(new OrderStockConfirmedIntegrationEvent(@event.OrderId), ct);
    }
}
