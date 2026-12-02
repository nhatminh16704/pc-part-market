using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using eShop.Catalog.API.Common;

namespace eShop.Catalog.API.Features.Variants;

public class UpdateVariantRequest
{
    public long Price { get; set; }
    public int Quantity { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Model { get; set; }
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
    public int WarrantyMonths { get; set; }
    public string? Barcode { get; set; }
    public DateOnly? ReleaseAt { get; set; }
    public string? Status { get; set; } = EntityStatus.Active;
}

public class UpdateVariantValidator : AbstractValidator<UpdateVariantRequest>
{
    public UpdateVariantValidator()
    {
        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Price must be greater than or equal to 0.");

        RuleFor(x => x.Quantity)
            .GreaterThanOrEqualTo(0).WithMessage("Quantity must be greater than or equal to 0.");

        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("Variant SKU is required.")
            .MaximumLength(50).WithMessage("Variant SKU cannot exceed 50 characters.");

        RuleFor(x => x.WarrantyMonths)
            .GreaterThanOrEqualTo(0).WithMessage("Warranty months must be greater than or equal to 0.");
    }
}

public static class UpdateVariantHandler
{
    public static async Task<Results<Ok<ProductVariant>, NotFound, ValidationProblem>> Handle(
        CatalogContext context,
        ICacheInvalidator invalidator,
        Guid id,
        UpdateVariantRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await context.ProductVariants.SingleOrDefaultAsync(v => v.Id == id && v.Status != EntityStatus.Deleted, cancellationToken);
        if (existing is null)
        {
            return TypedResults.NotFound();
        }

        var skuTaken = await context.ProductVariants.AnyAsync(v => v.Id != id && v.Sku == request.Sku && v.Status != EntityStatus.Deleted, cancellationToken);
        if (skuTaken)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                { nameof(request.Sku), ["Variant SKU is already in use by another variant."] }
            });
        }

        var stockItem = await context.StockItems.SingleOrDefaultAsync(s => s.VariantId == id, cancellationToken);
        if (stockItem is not null && request.Quantity < stockItem.ReservedQuantity)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                { nameof(request.Quantity), [$"Quantity cannot be less than currently reserved stock ({stockItem.ReservedQuantity})."] }
            });
        }

        var now = DateTime.UtcNow;
        existing.Price = request.Price;
        existing.Quantity = request.Quantity;
        existing.Sku = request.Sku;
        existing.Model = request.Model;
        existing.ImageUrl = request.ImageUrl;
        existing.Description = request.Description;
        existing.WarrantyMonths = request.WarrantyMonths;
        existing.Barcode = request.Barcode;
        existing.ReleaseAt = request.ReleaseAt;
        existing.Status = string.IsNullOrWhiteSpace(request.Status) ? existing.Status : request.Status;
        existing.UpdatedAt = now;

        if (stockItem is null)
        {
            context.StockItems.Add(new StockItem
            {
                VariantId = id,
                Sku = request.Sku,
                QuantityOnHand = request.Quantity,
                ReservedQuantity = 0,
                UpdatedAt = now
            });

            if (request.Quantity > 0)
            {
                context.StockMovements.Add(new StockMovement
                {
                    VariantId = id,
                    Type = StockMovementType.Inbound,
                    QuantityDelta = request.Quantity,
                    BalanceAfter = request.Quantity,
                    Note = "Initialized stock on variant update",
                    CreatedAt = now
                });
            }
        }
        else
        {
            var delta = request.Quantity - stockItem.QuantityOnHand;
            stockItem.Sku = request.Sku;
            stockItem.QuantityOnHand = request.Quantity;
            stockItem.UpdatedAt = now;

            if (delta != 0)
            {
                context.StockMovements.Add(new StockMovement
                {
                    VariantId = id,
                    Type = StockMovementType.Adjustment,
                    QuantityDelta = delta,
                    BalanceAfter = stockItem.QuantityOnHand - stockItem.ReservedQuantity,
                    Note = "Adjusted via variant update",
                    CreatedAt = now
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        // Invalidate parent product detail, variant list, and catalog listings
        var productId = existing.ProductId;
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductTag(productId), cancellationToken);
        await invalidator.EvictKeyAsync(CatalogCachePolicies.ProductKey(productId), cancellationToken);
        await invalidator.EvictKeyAsync($"variants:product:{productId}", cancellationToken);
        await invalidator.EvictKeyAsync($"variant:{id}", cancellationToken);
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductsListTag, cancellationToken);
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductsSearchTag, cancellationToken);

        return TypedResults.Ok(existing);
    }
}
