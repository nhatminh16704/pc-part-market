using eShop.BuildingBlocks.Web.Validation;
using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using eShop.BuildingBlocks.Web.Rbac;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.Features.Inventory;

public record StockItemDto(
    Guid VariantId,
    string Sku,
    int QuantityOnHand,
    int ReservedQuantity,
    int AvailableQuantity,
    int MinThreshold,
    bool IsLowStock,
    DateTime UpdatedAt,
    string? ProductName = null,
    string? ImageUrl = null);

public record PaginatedStockItemsDto(
    int PageIndex,
    int PageSize,
    long Count,
    List<StockItemDto> Data);

public record InboundStockRequest(
    int Quantity,
    string? Sku = null,
    string? ReferenceId = null,
    string? Note = null);

public record AdjustStockRequest(
    int NewQuantityOnHand,
    int? MinThreshold = null,
    string? Sku = null,
    string? Note = null);

public record AvailabilityRequest(List<Guid> VariantIds);

public class InboundStockValidator : AbstractValidator<InboundStockRequest>
{
    public InboundStockValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("Inbound quantity must be greater than 0.");
        RuleFor(x => x.Sku).MaximumLength(100);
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
        RuleFor(x => x.Sku).MaximumLength(100);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("api/v1/inventory")
            .WithTags("Inventory")
            .WithValidation();

        api.MapPost("/availability", GetAvailability)
            .WithName("GetVariantAvailability")
            .WithSummary("Get live available quantities for a batch of variants");

        var adminApi = app.MapGroup("api/v1/admin/inventory")
            .WithTags("Inventory")
            .WithValidation();

        adminApi.MapGet("/", GetStockItems)
            .RequireAuthorization(Permissions.InventoryRead)
            .WithName("ListInventory")
            .WithSummary("List inventory stock items");

        adminApi.MapGet("/{variantId:guid}/movements", GetStockMovements)
            .RequireAuthorization(Permissions.InventoryRead)
            .WithName("ListStockMovements")
            .WithSummary("List stock movement audit logs for a variant");

        adminApi.MapPost("/{variantId:guid}/inbound", InboundStock)
            .RequireAuthorization(Permissions.InventoryManage)
            .WithName("InboundStock")
            .WithSummary("Add inbound stock for a variant");

        adminApi.MapPost("/{variantId:guid}/adjust", AdjustStock)
            .RequireAuthorization(Permissions.InventoryManage)
            .WithName("AdjustStock")
            .WithSummary("Adjust quantity on hand or min threshold for a variant");

        return app;
    }

    private static async Task<Ok<PaginatedStockItemsDto>> GetStockItems(
        InventoryContext context,
        eShop.Catalog.API.Grpc.Catalog.CatalogClient catalogClient,
        int pageIndex = 0,
        int pageSize = 20,
        string? status = null,
        string? search = null,
        Guid? categoryId = null,
        Guid? brandId = null,
        string? sort = null,
        bool lowStockOnly = false,
        CancellationToken cancellationToken = default)
    {
        pageIndex = Math.Max(0, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = context.StockItems.AsNoTracking();

        var effectiveStatus = status?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(effectiveStatus) && lowStockOnly)
        {
            effectiveStatus = "low_stock";
        }

        query = effectiveStatus switch
        {
            "out_of_stock" => query.Where(s => (s.QuantityOnHand - s.ReservedQuantity) <= 0),
            "low_stock" => query.Where(s =>
                (s.QuantityOnHand - s.ReservedQuantity) > 0 &&
                (s.QuantityOnHand - s.ReservedQuantity) <= s.MinThreshold),
            "in_stock" => query.Where(s => (s.QuantityOnHand - s.ReservedQuantity) > s.MinThreshold),
            _ => query
        };

        var hasCatalogFilter = !string.IsNullOrWhiteSpace(search) || categoryId.HasValue || brandId.HasValue;
        if (hasCatalogFilter)
        {
            try
            {
                var searchReq = new eShop.Catalog.API.Grpc.SearchVariantIdsRequest
                {
                    Query = search?.Trim() ?? string.Empty,
                    CategoryId = categoryId?.ToString() ?? string.Empty,
                    BrandId = brandId?.ToString() ?? string.Empty,
                };

                var searchRes = await catalogClient.SearchVariantIdsAsync(
                    searchReq,
                    deadline: DateTime.UtcNow.AddSeconds(5),
                    cancellationToken: cancellationToken);

                var matchedIds = searchRes.Ids
                    .Select(id => Guid.TryParse(id, out var parsed) ? parsed : Guid.Empty)
                    .Where(id => id != Guid.Empty)
                    .ToHashSet();

                if (!string.IsNullOrWhiteSpace(search) && !categoryId.HasValue && !brandId.HasValue)
                {
                    var pattern = $"%{search.Trim()}%";
                    query = query.Where(s =>
                        matchedIds.Contains(s.VariantId) ||
                        EF.Functions.ILike(s.Sku, pattern));
                }
                else
                {
                    query = query.Where(s => matchedIds.Contains(s.VariantId));
                }
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(search))
                {
                    var pattern = $"%{search.Trim()}%";
                    query = query.Where(s => EF.Functions.ILike(s.Sku, pattern));
                }
            }
        }

        var totalCount = await query.LongCountAsync(cancellationToken);

        query = sort?.Trim().ToLowerInvariant() switch
        {
            "available_asc" => query.OrderBy(s => s.QuantityOnHand - s.ReservedQuantity).ThenBy(s => s.Sku),
            "available_desc" => query.OrderByDescending(s => s.QuantityOnHand - s.ReservedQuantity).ThenBy(s => s.Sku),
            "updated_desc" => query.OrderByDescending(s => s.UpdatedAt).ThenBy(s => s.Sku),
            _ => query.OrderBy(s => s.Sku)
        };

        var rawItems = await query
            .Skip(pageIndex * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.VariantId,
                s.Sku,
                s.QuantityOnHand,
                s.ReservedQuantity,
                AvailableQuantity = s.QuantityOnHand - s.ReservedQuantity,
                s.MinThreshold,
                IsLowStock = (s.QuantityOnHand - s.ReservedQuantity) <= s.MinThreshold,
                s.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        var catalogInfoByVariantId = new Dictionary<string, eShop.Catalog.API.Grpc.CatalogVariantSummary>();
        if (rawItems.Count > 0)
        {
            try
            {
                var grpcRequest = new eShop.Catalog.API.Grpc.GetVariantsByIdsRequest();
                grpcRequest.Ids.AddRange(rawItems.Select(x => x.VariantId.ToString()));

                var grpcResponse = await catalogClient.GetVariantsByIdsAsync(
                    grpcRequest,
                    deadline: DateTime.UtcNow.AddSeconds(5),
                    cancellationToken: cancellationToken);

                foreach (var item in grpcResponse.Items)
                {
                    catalogInfoByVariantId[item.Id] = item;
                }
            }
            catch
            {
                // Fallback gracefully if catalog-api gRPC is temporarily unavailable
            }
        }

        var items = rawItems
            .Select(s =>
            {
                catalogInfoByVariantId.TryGetValue(s.VariantId.ToString(), out var info);
                return new StockItemDto(
                    s.VariantId,
                    s.Sku,
                    s.QuantityOnHand,
                    s.ReservedQuantity,
                    s.AvailableQuantity,
                    s.MinThreshold,
                    s.IsLowStock,
                    s.UpdatedAt,
                    string.IsNullOrWhiteSpace(info?.ProductName) ? null : info.ProductName,
                    string.IsNullOrWhiteSpace(info?.ImageUrl) ? null : info.ImageUrl);
            })
            .ToList();

        return TypedResults.Ok(new PaginatedStockItemsDto(pageIndex, pageSize, totalCount, items));
    }

    private static async Task<Ok<Dictionary<Guid, int>>> GetAvailability(
        InventoryContext context,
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
        InventoryContext context,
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

    private static async Task<Ok<StockItemDto>> InboundStock(
        InventoryContext context,
        Guid variantId,
        InboundStockRequest request,
        CancellationToken cancellationToken)
    {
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
                    Sku = string.IsNullOrWhiteSpace(request.Sku) ? variantId.ToString("N")[..8] : request.Sku.Trim(),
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

        return TypedResults.Ok(dto);
    }

    private static async Task<Results<Ok<StockItemDto>, ValidationProblem>> AdjustStock(
        InventoryContext context,
        Guid variantId,
        AdjustStockRequest request,
        CancellationToken cancellationToken)
    {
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
                Sku = string.IsNullOrWhiteSpace(request.Sku) ? variantId.ToString("N")[..8] : request.Sku.Trim(),
                QuantityOnHand = request.NewQuantityOnHand,
                ReservedQuantity = 0,
                MinThreshold = request.MinThreshold ?? 5,
                UpdatedAt = now
            };
            context.StockItems.Add(stockItem);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(request.Sku))
            {
                stockItem.Sku = request.Sku.Trim();
            }
            stockItem.QuantityOnHand = request.NewQuantityOnHand;
            if (request.MinThreshold.HasValue)
            {
                stockItem.MinThreshold = request.MinThreshold.Value;
            }
            stockItem.UpdatedAt = now;
        }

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
}

