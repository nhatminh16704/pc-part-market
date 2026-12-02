using System.Net.Http.Json;
using eShop.Inventory.API.Model;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.Infrastructure;

public sealed class InventoryContextSeed(
    IHttpClientFactory httpClientFactory,
    ILogger<InventoryContextSeed> logger) : IDbSeeder<InventoryContext>
{
    private static readonly int[] VariedQuantities = [0, 2, 4, 5, 8, 12, 18, 25, 35, 50];

    private sealed record VariantSyncDto(Guid VariantId, string Sku, string Status);

    public async Task SeedAsync(InventoryContext context)
    {
        if (await context.StockItems.AnyAsync())
        {
            return;
        }

        List<VariantSyncDto>? variants = null;
        var client = httpClientFactory.CreateClient("catalog-api");

        for (var attempt = 1; attempt <= 10; attempt++)
        {
            try
            {
                variants = await client.GetFromJsonAsync<List<VariantSyncDto>>("/api/v1/catalog/variants/sync");
                if (variants is { Count: > 0 })
                {
                    break;
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Attempt {Attempt}/10: waiting for catalog-api to sync initial variants...", attempt);
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        if (variants is null || variants.Count == 0)
        {
            logger.LogWarning("No variants retrieved from catalog-api for initial inventory seed.");
            return;
        }

        var now = DateTime.UtcNow;
        for (var i = 0; i < variants.Count; i++)
        {
            var v = variants[i];
            var isInactive = string.Equals(v.Status, "INACTIVE", StringComparison.OrdinalIgnoreCase);
            var qty = isInactive ? 0 : GetVariedQuantity(v.VariantId, i);

            context.StockItems.Add(new StockItem
            {
                VariantId = v.VariantId,
                Sku = v.Sku,
                QuantityOnHand = qty,
                ReservedQuantity = 0,
                MinThreshold = 5,
                UpdatedAt = now
            });

            if (qty > 0)
            {
                context.StockMovements.Add(new StockMovement
                {
                    VariantId = v.VariantId,
                    Type = StockMovementType.Inbound,
                    QuantityDelta = qty,
                    BalanceAfter = qty,
                    Note = "Initial stock seed from Catalog",
                    CreatedAt = now
                });
            }
        }

        await context.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} StockItems with varied quantities.", variants.Count);
    }

    private static int GetVariedQuantity(Guid variantId, int index)
    {
        var hash = Math.Abs(HashCode.Combine(variantId, index));
        return VariedQuantities[hash % VariedQuantities.Length];
    }
}
