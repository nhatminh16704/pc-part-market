using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using eShop.Catalog.API.Common;

namespace eShop.Catalog.API.Features.Products;

public static class GetProductsHandler
{
    public static async Task<Ok<PaginatedItems<Product>>> GetAll(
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
                    .Include(p => p.Brand)
                    .Include(p => p.Category)
                    .Include(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted))
                    .Include(p => p.Images)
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
                    .ToListAsync(cancel);

                return new PaginatedItems<Product>(pageIndex, pageSize, totalItems, itemsOnPage);
            },
            options: CatalogCachePolicies.ProductList,
            tags: [CatalogCachePolicies.ProductsTag, CatalogCachePolicies.ProductsListTag],
            cancellationToken: cancellationToken);

        return TypedResults.Ok(pagedData);
    }

    public static async Task<Results<Ok<Product>, ProblemHttpResult>> ById(
        CatalogContext context,
        HybridCache cache,
        Guid id,
        CancellationToken cancellationToken)
    {
        var product = await cache.GetOrCreateAsync(
            CatalogCachePolicies.ProductKey(id),
            async cancel => await context.Products
                .AsNoTracking()
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted))
                .Include(p => p.Images)
                .SingleOrDefaultAsync(p => p.Id == id && p.Status != EntityStatus.Deleted, cancel),
            options: CatalogCachePolicies.ProductDetail,
            tags: [CatalogCachePolicies.ProductsTag, CatalogCachePolicies.ProductTag(id)],
            cancellationToken: cancellationToken);

        return product is null
            ? TypedResults.Problem($"Product with id '{id}' was not found.", statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(product);
    }

    public static async Task<Results<Ok<Product>, ProblemHttpResult>> BySeoName(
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
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted))
                .Include(p => p.Images)
                .SingleOrDefaultAsync(p => p.SeoName == normalizedSeo && p.Status != EntityStatus.Deleted, cancel),
            options: CatalogCachePolicies.ProductDetail,
            tags: [CatalogCachePolicies.ProductsTag, $"product:seo:{normalizedSeo}"],
            cancellationToken: cancellationToken);

        return product is null
            ? TypedResults.Problem($"Product with seoName '{seoName}' was not found.", statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(product);
    }
}
