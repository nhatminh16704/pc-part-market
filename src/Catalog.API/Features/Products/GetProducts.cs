using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using eShop.Catalog.API.Common;
using eShop.Catalog.API.Services;

namespace eShop.Catalog.API.Features.Products;

public static class GetProductsHandler
{
    public static async Task<Ok<PaginatedItems<ProductListItemDto>>> GetAll(
        [AsParameters] PaginationRequest paginationRequest,
        CatalogContext context,
        HybridCache cache,
        ICatalogAI catalogAI,
        [Description("Search term for product name")] string? name,
        [Description("Filter by brand UUID")] Guid? brandId,
        [Description("Filter by category UUID")] Guid? categoryId,
        [Description("Sort order: name_asc, name_desc, price_asc, price_desc")] string? sortBy,
        [Description("Minimum variant price")] long? minPrice,
        [Description("Maximum variant price")] long? maxPrice,
        [Description("Filter VGA by GPU vendor: nvidia, amd, intel")] string? gpuVendor,
        CancellationToken cancellationToken)
    {
        var pageSize = paginationRequest.PageSize;
        var pageIndex = paginationRequest.PageIndex;
        var hasExplicitSort = !string.IsNullOrWhiteSpace(sortBy);
        var normalizedSort = sortBy?.Trim().ToLowerInvariant() ?? (string.IsNullOrWhiteSpace(name) ? "name_asc" : "relevance");
        var cacheKey = CatalogCachePolicies.ProductListKey(pageIndex, pageSize, brandId, categoryId, name, normalizedSort, minPrice, maxPrice, gpuVendor);

        var pagedData = await cache.GetOrCreateAsync(
            cacheKey,
            async cancel =>
            {
                var query = context.Products
                    .AsNoTracking()
                    .Where(p => p.Status != EntityStatus.Deleted);

                if (brandId.HasValue)
                {
                    query = query.Where(p => p.BrandId == brandId.Value);
                }
                if (categoryId.HasValue)
                {
                    query = query.Where(p => p.CategoryId == categoryId.Value);
                }
                if (minPrice.HasValue)
                {
                    query = query.Where(p => p.Variants.Any(v => v.Status != EntityStatus.Deleted && v.Price >= minPrice.Value));
                }
                if (maxPrice.HasValue)
                {
                    query = query.Where(p => p.Variants.Any(v => v.Status != EntityStatus.Deleted && v.Price <= maxPrice.Value));
                }
                if (!string.IsNullOrWhiteSpace(gpuVendor))
                {
                    var gv = gpuVendor.Trim().ToLowerInvariant();
                    if (gv == "nvidia")
                    {
                        query = query.Where(p =>
                            EF.Functions.ILike(p.Name, "%NVIDIA%") ||
                            EF.Functions.ILike(p.Name, "%GeForce%") ||
                            EF.Functions.ILike(p.Name, "%RTX%") ||
                            EF.Functions.ILike(p.Name, "%GTX%") ||
                            EF.Functions.ILike(p.Name, "%GT %"));
                    }
                    else if (gv == "amd")
                    {
                        query = query.Where(p =>
                            EF.Functions.ILike(p.Name, "%AMD%") ||
                            EF.Functions.ILike(p.Name, "%Radeon%") ||
                            EF.Functions.ILike(p.Name, "%RX %"));
                    }
                    else if (gv == "intel")
                    {
                        query = query.Where(p =>
                            EF.Functions.ILike(p.Name, "%Intel%") ||
                            EF.Functions.ILike(p.Name, "%Arc %"));
                    }
                }

                if (!string.IsNullOrWhiteSpace(name))
                {
                    var rankedIds = await ProductHybridSearch.SearchIdsAsync(context, catalogAI, query, name, cancel);
                    long hybridTotal = rankedIds.Count;
                    if (hybridTotal == 0)
                    {
                        return new PaginatedItems<ProductListItemDto>(pageIndex, pageSize, 0, []);
                    }

                    List<ProductListItemDto> hybridItems;
                    if (hasExplicitSort && normalizedSort != "relevance")
                    {
                        var matchedQuery = query.Where(p => rankedIds.Contains(p.Id));
                        var orderedMatched = normalizedSort switch
                        {
                            "name_desc" => matchedQuery.OrderByDescending(p => p.Name),
                            "price_asc" => matchedQuery
                                .OrderBy(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted).Min(v => (long?)v.Price) ?? 0)
                                .ThenBy(p => p.Name),
                            "price_desc" => matchedQuery
                                .OrderByDescending(p => p.Variants.Where(v => v.Status != EntityStatus.Deleted).Min(v => (long?)v.Price) ?? 0)
                                .ThenBy(p => p.Name),
                            _ => matchedQuery.OrderBy(p => p.Name)
                        };

                        hybridItems = await orderedMatched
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
                                p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => v.WarrantyMonths).FirstOrDefault(),
                                p.Specifications))
                            .ToListAsync(cancel);
                    }
                    else
                    {
                        var pageIds = rankedIds.Skip(pageSize * pageIndex).Take(pageSize).ToList();
                        var rawItems = await query
                            .Where(p => pageIds.Contains(p.Id))
                            .Select(p => new ProductListItemDto(
                                p.Id,
                                p.Name,
                                p.SeoName,
                                p.Brand == null ? null : new CatalogRefDto(p.Brand.Id, p.Brand.Name, p.Brand.SeoName),
                                new CatalogRefDto(p.Category.Id, p.Category.Name, p.Category.SeoName),
                                p.Images.OrderByDescending(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault(),
                                p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => (Guid?)v.Id).FirstOrDefault(),
                                p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => v.Price).FirstOrDefault(),
                                p.Variants.Where(v => v.Status != EntityStatus.Deleted).OrderBy(v => v.Price).Select(v => v.WarrantyMonths).FirstOrDefault(),
                                p.Specifications))
                            .ToListAsync(cancel);

                        var rankMap = pageIds.Select((id, idx) => (id, idx)).ToDictionary(x => x.id, x => x.idx);
                        hybridItems = rawItems.OrderBy(item => rankMap.GetValueOrDefault(item.Id, int.MaxValue)).ToList();
                    }

                    return new PaginatedItems<ProductListItemDto>(pageIndex, pageSize, hybridTotal, hybridItems);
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
