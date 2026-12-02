using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using eShop.Catalog.API.Common;

namespace eShop.Catalog.API.Features.Products;

public static class GetProductsHandler
{
    public static async Task<Ok<PaginatedItems<ProductListItemDto>>> GetAll(
        [AsParameters] PaginationRequest paginationRequest,
        CatalogContext context,
        HybridCache cache,
        [Description("Search term for product name")] string? name,
        [Description("Filter by brand UUID")] Guid? brandId,
        [Description("Filter by category UUID")] Guid? categoryId,
        [Description("Sort order: name_asc, name_desc, price_asc, price_desc")] string? sortBy,
        CancellationToken cancellationToken)
    {
        var pageSize = paginationRequest.PageSize;
        var pageIndex = paginationRequest.PageIndex;
        var normalizedSort = sortBy?.Trim().ToLowerInvariant() ?? "name_asc";
        var cacheKey = CatalogCachePolicies.ProductListKey(pageIndex, pageSize, brandId, categoryId, name, normalizedSort);

        var pagedData = await cache.GetOrCreateAsync(
            cacheKey,
            async cancel =>
            {
                var query = context.Products
                    .AsNoTracking()
                    .Where(p => p.Status != EntityStatus.Deleted);

                if (!string.IsNullOrWhiteSpace(name))
                {
                    query = query.Where(p => EF.Functions.ILike(p.Name, $"%{name}%"));
                }
                if (brandId.HasValue)
                {
                    query = query.Where(p => p.BrandId == brandId.Value);
                }
                if (categoryId.HasValue)
                {
                    query = query.Where(p => p.CategoryId == categoryId.Value);
                }

                var totalItems = await query.LongCountAsync(cancel);
                var orderedQuery = normalizedSort switch
                {
                    "name_desc" => query.OrderByDescending(p => p.Name),
                    "price_asc" => query
                        .OrderBy(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted).Min(v => (long?)v.Price) ?? 0)
                        .ThenBy(p => p.Name),
                    "price_desc" => query
                        .OrderByDescending(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted).Min(v => (long?)v.Price) ?? 0)
                        .ThenBy(p => p.Name),
                    _ => query.OrderBy(p => p.Name)
                };

                var itemsOnPage = await orderedQuery
                    .Skip(pageSize * pageIndex)
                    .Take(pageSize)
                    .Select(p => new ProductListItemDto(
                        p.Id,
                        p.Name,
                        p.SeoName,
                        p.Brand == null ? null : new CatalogRefDto(p.Brand.Id, p.Brand.Name, p.Brand.SeoName),
                        new CatalogRefDto(p.Category.Id, p.Category.Name, p.Category.SeoName),
                        p.Images.OrderByDescending(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault(),
                        p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => (Guid?)v.Id).FirstOrDefault(),
                        p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => v.Price).FirstOrDefault(),
                        p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price)
                            .Select(v => context.StockItems
                                .Where(s => s.VariantId == v.Id)
                                .Select(s => (int?)(s.QuantityOnHand - s.ReservedQuantity))
                                .FirstOrDefault() ?? v.Quantity)
                            .FirstOrDefault(),
                        p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => v.WarrantyMonths).FirstOrDefault(),
                        p.Specifications))
                    .ToListAsync(cancel);

                return new PaginatedItems<ProductListItemDto>(pageIndex, pageSize, totalItems, itemsOnPage);
            },
            options: CatalogCachePolicies.ProductList,
            tags: [CatalogCachePolicies.ProductsTag, CatalogCachePolicies.ProductsListTag],
            cancellationToken: cancellationToken);

        return TypedResults.Ok(pagedData);
    }

    public static async Task<Results<Ok<ProductDetailDto>, ProblemHttpResult>> ById(
        CatalogContext context,
        HybridCache cache,
        Guid id,
        CancellationToken cancellationToken)
    {
        var product = await cache.GetOrCreateAsync(
            CatalogCachePolicies.ProductKey(id),
            async cancel => await context.Products
                .AsNoTracking()
                .Where(p => p.Id == id && p.Status != EntityStatus.Deleted)
                .Select(p => new ProductDetailDto(
                    p.Id,
                    p.Name,
                    p.SeoName,
                    p.Brand == null ? null : new CatalogRefDto(p.Brand.Id, p.Brand.Name, p.Brand.SeoName),
                    new CatalogRefDto(p.Category.Id, p.Category.Name, p.Category.SeoName),
                    p.Specifications,
                    p.Description,
                    p.Variants
                        .Where(v => v.Status != EntityStatus.Deleted)
                        .OrderBy(v => v.Price)
                        .Select(v => new ProductVariantDto(
                            v.Id,
                            v.Sku,
                            v.Model,
                            v.Price,
                            context.StockItems
                                .Where(s => s.VariantId == v.Id)
                                .Select(s => (int?)(s.QuantityOnHand - s.ReservedQuantity))
                                .FirstOrDefault() ?? v.Quantity,
                            v.ImageUrl,
                            v.WarrantyMonths,
                            v.Description))
                        .ToList(),
                    p.Images
                        .OrderByDescending(i => i.IsMain)
                        .Select(i => new ProductImageDto(i.Id, i.ImageUrl, i.IsMain))
                        .ToList()))
                .SingleOrDefaultAsync(cancel),
            options: CatalogCachePolicies.ProductDetail,
            tags: [CatalogCachePolicies.ProductsTag, CatalogCachePolicies.ProductTag(id)],
            cancellationToken: cancellationToken);

        return product is null
            ? TypedResults.Problem($"Product with id '{id}' was not found.", statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(product);
    }

    public static async Task<Results<Ok<ProductDetailDto>, ProblemHttpResult>> BySeoName(
        CatalogContext context,
        HybridCache cache,
        string seoName,
        CancellationToken cancellationToken)
    {
        var normalizedSeo = seoName.Trim().ToLowerInvariant();
        var product = await cache.GetOrCreateAsync(
            CatalogCachePolicies.ProductSeoKey(normalizedSeo),
            async cancel => await context.Products
                .AsNoTracking()
                .Where(p => p.SeoName == normalizedSeo && p.Status != EntityStatus.Deleted)
                .Select(p => new ProductDetailDto(
                    p.Id,
                    p.Name,
                    p.SeoName,
                    p.Brand == null ? null : new CatalogRefDto(p.Brand.Id, p.Brand.Name, p.Brand.SeoName),
                    new CatalogRefDto(p.Category.Id, p.Category.Name, p.Category.SeoName),
                    p.Specifications,
                    p.Description,
                    p.Variants
                        .Where(v => v.Status != EntityStatus.Deleted)
                        .OrderBy(v => v.Price)
                        .Select(v => new ProductVariantDto(
                            v.Id,
                            v.Sku,
                            v.Model,
                            v.Price,
                            context.StockItems
                                .Where(s => s.VariantId == v.Id)
                                .Select(s => (int?)(s.QuantityOnHand - s.ReservedQuantity))
                                .FirstOrDefault() ?? v.Quantity,
                            v.ImageUrl,
                            v.WarrantyMonths,
                            v.Description))
                        .ToList(),
                    p.Images
                        .OrderByDescending(i => i.IsMain)
                        .Select(i => new ProductImageDto(i.Id, i.ImageUrl, i.IsMain))
                        .ToList()))
                .SingleOrDefaultAsync(cancel),
            options: CatalogCachePolicies.ProductDetail,
            tags: [CatalogCachePolicies.ProductsTag, $"product:seo:{normalizedSeo}"],
            cancellationToken: cancellationToken);

        return product is null
            ? TypedResults.Problem($"Product with seoName '{seoName}' was not found.", statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(product);
    }
}
