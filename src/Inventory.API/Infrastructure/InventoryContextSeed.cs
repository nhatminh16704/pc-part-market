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
        var now = DateTime.UtcNow;

        if (await context.StockItems.AnyAsync())
        {
            var hasAnyMovements = await context.StockMovements.AnyAsync();
            var allZero = !hasAnyMovements && await context.StockItems.AllAsync(s => s.QuantityOnHand == 0 && s.ReservedQuantity == 0);
            if (allZero)
            {
                var existingItems = await context.StockItems.OrderBy(s => s.VariantId).ToListAsync();
                for (var i = 0; i < existingItems.Count; i++)
                {
                    var item = existingItems[i];
                    var qty = GetVariedQuantity(item.VariantId, i);
                    item.QuantityOnHand = qty;
                    item.UpdatedAt = now;

                    if (qty > 0)
                    {
                        context.StockMovements.Add(new StockMovement
                        {
                            VariantId = item.VariantId,
                            Type = StockMovementType.Inbound,
                            QuantityDelta = qty,
                            BalanceAfter = qty,
                            Note = "Initial varied stock seed",
                            CreatedAt = now
                        });
                    }
                }

                await context.SaveChangesAsync();
                logger.LogInformation("Populated {Count} existing StockItems with varied quantities.", existingItems.Count);
            }

            // Sync any newly added catalog variants (e.g., gear catalog seed) that do not have StockItems yet
            try
            {
                var syncClient = httpClientFactory.CreateClient("catalog-api");
                var allVariants = await syncClient.GetFromJsonAsync<List<VariantSyncDto>>("/api/v1/catalog/variants/sync");
                if (allVariants is { Count: > 0 })
                {
                    var existingIds = (await context.StockItems.AsNoTracking().Select(s => s.VariantId).ToListAsync()).ToHashSet();
                    var missing = allVariants.Where(v => !existingIds.Contains(v.VariantId)).ToList();
                    if (missing.Count > 0)
                    {
                        for (var i = 0; i < missing.Count; i++)
                        {
                            var v = missing[i];
                            var qty = GetVariedQuantity(v.VariantId, i);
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
                                    Note = "Initial stock seed for new catalog variants",
                                    CreatedAt = now
                                });
                            }
                        }

                        await context.SaveChangesAsync();
                        logger.LogInformation("Synced {Count} missing StockItems from Catalog.", missing.Count);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Skipped syncing missing variants from catalog-api during startup.");
            }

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

        for (var i = 0; i < variants.Count; i++)
        {
            var v = variants[i];
            var qty = GetVariedQuantity(v.VariantId, i);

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
