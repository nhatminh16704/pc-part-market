using eShop.Contracts;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

public class ProductVariantSyncedIntegrationEventHandler(
    InventoryContext inventoryContext,
    ILogger<ProductVariantSyncedIntegrationEventHandler> logger) :
    IConsumer<ProductVariantSyncedIntegrationEvent>
{
    public async Task Consume(ConsumeContext<ProductVariantSyncedIntegrationEvent> context)
    {
        var @event = context.Message;
        var ct = context.CancellationToken;
        var now = DateTime.UtcNow;

        var stockItem = await inventoryContext.StockItems
            .SingleOrDefaultAsync(s => s.VariantId == @event.VariantId, ct);

        if (stockItem is null)
        {
            var qty = Math.Max(0, @event.InitialQuantity);
            inventoryContext.StockItems.Add(new StockItem
            {
                VariantId = @event.VariantId,
                Sku = @event.Sku,
                QuantityOnHand = qty,
                ReservedQuantity = 0,
                UpdatedAt = now
            });

            if (qty > 0)
            {
                inventoryContext.StockMovements.Add(new StockMovement
                {
                    VariantId = @event.VariantId,
                    Type = StockMovementType.Inbound,
                    QuantityDelta = qty,
                    BalanceAfter = qty,
                    Note = "Initial stock synced from Catalog",
                    CreatedAt = now
                });
            }

            logger.LogInformation("Created StockItem for variant {VariantId} ({Sku}) with qty {Qty}",
                @event.VariantId, @event.Sku, qty);
        }
        else if (stockItem.Sku != @event.Sku)
        {
            stockItem.Sku = @event.Sku;
            stockItem.UpdatedAt = now;
        }

        await inventoryContext.SaveChangesAsync(ct);
    }
}
