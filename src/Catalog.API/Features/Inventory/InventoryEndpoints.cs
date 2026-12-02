using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using eShop.BuildingBlocks.Web.Validation;
using eShop.Catalog.API.Common;

namespace eShop.Catalog.API.Features.Inventory;

public record StockItemDto(
    Guid VariantId,
    string Sku,
    int QuantityOnHand,
    int ReservedQuantity,
    int AvailableQuantity,
    int MinThreshold,
    bool IsLowStock,
    DateTime UpdatedAt);

public record InboundStockRequest(
    int Quantity,
    string? ReferenceId = null,
    string? Note = null);

public record AdjustStockRequest(
    int NewQuantityOnHand,
    int? MinThreshold = null,
    string? Note = null);

public record AvailabilityRequest(List<Guid> VariantIds);

public class InboundStockValidator : AbstractValidator<InboundStockRequest>
{
    public InboundStockValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("Inbound quantity must be greater than 0.");
        RuleFor(x => x.ReferenceId).MaximumLength(100);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class AdjustStockValidator : AbstractValidator<AdjustStockRequest>
{
    public AdjustStockValidator()
    {
        RuleFor(x => x.NewQuantityOnHand).GreaterThanOrEqualTo(0).WithMessage("QuantityOnHand cannot be negative.");
        RuleFor(x => x.MinThreshold).GreaterThanOrEqualTo(0).When(x => x.MinThreshold.HasValue);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("api/v1/catalog/inventory")
            .WithTags("Inventory")
            .WithValidation();

        api.MapGet("/", GetStockItems)
            .WithName("ListInventory")
            .WithSummary("List inventory stock items");

        api.MapPost("/availability", GetAvailability)
            .WithName("GetVariantAvailability")
            .WithSummary("Get live available quantities for a batch of variants");

        api.MapGet("/{variantId:guid}/movements", GetStockMovements)
            .WithName("ListStockMovements")
            .WithSummary("List stock movement audit logs for a variant");

        api.MapPost("/{variantId:guid}/inbound", InboundStock)
            .WithName("InboundStock")
            .WithSummary("Add inbound stock for a variant");

        api.MapPost("/{variantId:guid}/adjust", AdjustStock)
            .WithName("AdjustStock")
            .WithSummary("Adjust quantity on hand or min threshold for a variant");

        return app;
    }

    private static async Task<Ok<List<StockItemDto>>> GetStockItems(
        CatalogContext context,
        bool lowStockOnly = false,
        CancellationToken cancellationToken = default)
    {
        var query = context.StockItems.AsNoTracking();

        if (lowStockOnly)
        {
            query = query.Where(s => (s.QuantityOnHand - s.ReservedQuantity) <= s.MinThreshold);
        }

        var items = await query
            .OrderBy(s => s.Sku)
            .Select(s => new StockItemDto(
                s.VariantId,
                s.Sku,
                s.QuantityOnHand,
                s.ReservedQuantity,
                s.QuantityOnHand - s.ReservedQuantity,
                s.MinThreshold,
                (s.QuantityOnHand - s.ReservedQuantity) <= s.MinThreshold,
                s.UpdatedAt))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(items);
    }

    private static async Task<Ok<Dictionary<Guid, int>>> GetAvailability(
        CatalogContext context,
        AvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        var ids = request.VariantIds?
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList() ?? [];

        if (ids.Count == 0)
        {
            return TypedResults.Ok(new Dictionary<Guid, int>());
        }

        var availability = await context.StockItems
            .AsNoTracking()
            .Where(s => ids.Contains(s.VariantId))
            .ToDictionaryAsync(
                s => s.VariantId,
                s => Math.Max(0, s.QuantityOnHand - s.ReservedQuantity),
                cancellationToken);

        return TypedResults.Ok(availability);
    }

    private static async Task<Ok<List<StockMovement>>> GetStockMovements(
        CatalogContext context,
        Guid variantId,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var clampedLimit = Math.Clamp(limit, 1, 200);

        var movements = await context.StockMovements
            .AsNoTracking()
            .Where(m => m.VariantId == variantId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(clampedLimit)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(movements);
    }

    private static async Task<Results<Ok<StockItemDto>, NotFound>> InboundStock(
        CatalogContext context,
        ICacheInvalidator invalidator,
        Guid variantId,
        InboundStockRequest request,
        CancellationToken cancellationToken)
    {
        var variant = await context.ProductVariants
            .SingleOrDefaultAsync(v => v.Id == variantId && v.Status != EntityStatus.Deleted, cancellationToken);
        if (variant is null)
        {
            return TypedResults.NotFound();
        }

        var now = DateTime.UtcNow;
        var strategy = context.Database.CreateExecutionStrategy();

        var dto = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);

            var stockItem = await context.StockItems.SingleOrDefaultAsync(s => s.VariantId == variantId, cancellationToken);
            if (stockItem is null)
            {
                stockItem = new StockItem
                {
                    VariantId = variantId,
                    Sku = variant.Sku,
                    QuantityOnHand = request.Quantity,
                    ReservedQuantity = 0,
                    UpdatedAt = now
                };
                context.StockItems.Add(stockItem);
            }
            else
            {
                await context.StockItems
                    .Where(s => s.VariantId == variantId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(s => s.QuantityOnHand, s => s.QuantityOnHand + request.Quantity)
                        .SetProperty(s => s.UpdatedAt, now), cancellationToken);

                await context.Entry(stockItem).ReloadAsync(cancellationToken);
            }

            variant.Quantity = stockItem.AvailableQuantity;
            variant.UpdatedAt = now;

            context.StockMovements.Add(new StockMovement
            {
                VariantId = variantId,
                Type = StockMovementType.Inbound,
                QuantityDelta = request.Quantity,
                BalanceAfter = stockItem.AvailableQuantity,
                ReferenceId = request.ReferenceId,
                Note = request.Note ?? "Inbound stock",
                CreatedAt = now
            });

            await context.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new StockItemDto(
                stockItem.VariantId,
                stockItem.Sku,
                stockItem.QuantityOnHand,
                stockItem.ReservedQuantity,
                stockItem.AvailableQuantity,
                stockItem.MinThreshold,
                stockItem.AvailableQuantity <= stockItem.MinThreshold,
                stockItem.UpdatedAt);
        });

        await EvictVariantCachesAsync(invalidator, variant.ProductId, variantId, cancellationToken);
        return TypedResults.Ok(dto);
    }

    private static async Task<Results<Ok<StockItemDto>, NotFound, ValidationProblem>> AdjustStock(
        CatalogContext context,
        ICacheInvalidator invalidator,
        Guid variantId,
        AdjustStockRequest request,
        CancellationToken cancellationToken)
    {
        var variant = await context.ProductVariants
            .SingleOrDefaultAsync(v => v.Id == variantId && v.Status != EntityStatus.Deleted, cancellationToken);
        if (variant is null)
        {
            return TypedResults.NotFound();
        }

        var stockItem = await context.StockItems.SingleOrDefaultAsync(s => s.VariantId == variantId, cancellationToken);
        var reserved = stockItem?.ReservedQuantity ?? 0;

        if (request.NewQuantityOnHand < reserved)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                { nameof(request.NewQuantityOnHand), [$"QuantityOnHand cannot be less than reserved stock ({reserved})."] }
            });
        }

        var now = DateTime.UtcNow;
        var previousOnHand = stockItem?.QuantityOnHand ?? 0;
        var delta = request.NewQuantityOnHand - previousOnHand;

        if (stockItem is null)
        {
            stockItem = new StockItem
            {
                VariantId = variantId,
                Sku = variant.Sku,
                QuantityOnHand = request.NewQuantityOnHand,
                ReservedQuantity = 0,
                MinThreshold = request.MinThreshold ?? 5,
                UpdatedAt = now
            };
            context.StockItems.Add(stockItem);
        }
        else
        {
            stockItem.QuantityOnHand = request.NewQuantityOnHand;
            if (request.MinThreshold.HasValue)
            {
                stockItem.MinThreshold = request.MinThreshold.Value;
            }
            stockItem.UpdatedAt = now;
        }

        variant.Quantity = stockItem.AvailableQuantity;
        variant.UpdatedAt = now;

        if (delta != 0)
        {
            context.StockMovements.Add(new StockMovement
            {
                VariantId = variantId,
                Type = StockMovementType.Adjustment,
                QuantityDelta = delta,
                BalanceAfter = stockItem.AvailableQuantity,
                Note = request.Note ?? "Manual inventory adjustment",
                CreatedAt = now
            });
        }

        await context.SaveChangesAsync(cancellationToken);
        await EvictVariantCachesAsync(invalidator, variant.ProductId, variantId, cancellationToken);

        return TypedResults.Ok(new StockItemDto(
            stockItem.VariantId,
            stockItem.Sku,
            stockItem.QuantityOnHand,
            stockItem.ReservedQuantity,
            stockItem.AvailableQuantity,
            stockItem.MinThreshold,
            stockItem.AvailableQuantity <= stockItem.MinThreshold,
            stockItem.UpdatedAt));
    }

    private static async Task EvictVariantCachesAsync(
        ICacheInvalidator invalidator,
        Guid productId,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductTag(productId), cancellationToken);
        await invalidator.EvictKeyAsync(CatalogCachePolicies.ProductKey(productId), cancellationToken);
        await invalidator.EvictKeyAsync($"variants:product:{productId}", cancellationToken);
        await invalidator.EvictKeyAsync($"variant:{variantId}", cancellationToken);
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductsListTag, cancellationToken);
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductsSearchTag, cancellationToken);
    }
}

