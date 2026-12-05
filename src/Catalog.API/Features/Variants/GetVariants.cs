using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using eShop.Catalog.API.Common;

namespace eShop.Catalog.API.Features.Variants;

public record VariantSyncDto(
    Guid VariantId,
    string Sku,
    string Status,
    string? ProductName = null,
    string? ImageUrl = null);

public static class GetVariantsHandler
{
    public static async Task<Ok<List<ProductVariant>>> ByProductId(
        CatalogContext context,
        HybridCache cache,
        Guid productId,
        CancellationToken cancellationToken)
    {
        var variants = await cache.GetOrCreateAsync(
            $"variants:product:{productId}",
            async cancel => await context.ProductVariants
                .AsNoTracking()
                .Where(v => v.ProductId == productId && v.Status != EntityStatus.Deleted)
                .ToListAsync(cancel),
            options: CatalogCachePolicies.ProductDetail,
            tags: [CatalogCachePolicies.ProductsTag, CatalogCachePolicies.ProductTag(productId)],
            cancellationToken: cancellationToken);

        return TypedResults.Ok(variants);
    }

    public static async Task<Results<Ok<ProductVariant>, NotFound>> ById(
        CatalogContext context,
        HybridCache cache,
        Guid id,
        CancellationToken cancellationToken)
    {
        var variant = await cache.GetOrCreateAsync(
            $"variant:{id}",
            async cancel => await context.ProductVariants
                .AsNoTracking()
                .SingleOrDefaultAsync(v => v.Id == id && v.Status != EntityStatus.Deleted, cancel),
            options: CatalogCachePolicies.ProductDetail,
            tags: [CatalogCachePolicies.ProductsTag],
            cancellationToken: cancellationToken);

        return variant is null ? TypedResults.NotFound() : TypedResults.Ok(variant);
    }

    public static async Task<Ok<List<VariantSyncDto>>> ForSync(
        CatalogContext context,
        CancellationToken cancellationToken)
    {
        var variants = await context.ProductVariants
            .AsNoTracking()
            .Where(v => v.Status != EntityStatus.Deleted)
            .OrderBy(v => v.Id)
            .Select(v => new VariantSyncDto(
                v.Id,
                v.Sku,
                v.Status,
                v.Product.Name,
                v.ImageUrl
                    ?? v.Product.Images.Where(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault()
                    ?? v.Product.Images.Select(i => i.ImageUrl).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(variants);
    }
}
