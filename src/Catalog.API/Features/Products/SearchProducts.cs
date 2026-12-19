using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using eShop.Catalog.API.Common;
using eShop.Catalog.API.Services;

namespace eShop.Catalog.API.Features.Products;

public static class SearchProductsHandler
{
    public static async Task<Ok<PaginatedItems<ProductSearchItemDto>>> Handle(
        CatalogContext context,
        HybridCache cache,
        ICatalogAI catalogAI,
        ProductSearchRequest req,
        CancellationToken cancellationToken)
    {
        var pageSize = req.PageSize <= 0 ? 10 : req.PageSize;
        var pageIndex = req.PageIndex < 0 ? 0 : req.PageIndex;

        var hasExplicitSort = !string.IsNullOrWhiteSpace(req.SortBy);
        var normalizedSort = req.SortBy?.Trim().ToLowerInvariant() ?? (string.IsNullOrWhiteSpace(req.Keyword) ? "name_asc" : "relevance");
        var specsKey = req.Specs != null && req.Specs.Count > 0
            ? string.Join(";", req.Specs.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"))
            : "none";
        var cacheKey = $"search:p{pageIndex}:s{pageSize}:kw:{req.Keyword?.Trim().ToLowerInvariant() ?? "all"}:cat:{req.Category?.Trim().ToLowerInvariant() ?? "all"}:b:{req.Brand?.Trim().ToLowerInvariant() ?? "all"}:min:{req.MinPrice}:max:{req.MaxPrice}:sort:{normalizedSort}:specs:{specsKey}";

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

                if (!string.IsNullOrWhiteSpace(req.Category))
                {
                    var cat = req.Category.Trim();
                    if (Guid.TryParse(cat, out var catId))
                    {
                        query = query.Where(p => p.CategoryId == catId);
                    }
                    else
                    {
                        query = query.Where(p =>
                            EF.Functions.ILike(p.Category.Name, $"%{cat}%") ||
                            EF.Functions.ILike(p.Category.SeoName, $"%{cat}%"));
                    }
                }

                if (!string.IsNullOrWhiteSpace(req.Brand))
                {
                    var b = req.Brand.Trim();
                    if (Guid.TryParse(b, out var brandId))
                    {
                        query = query.Where(p => p.BrandId == brandId);
                    }
                    else
                    {
                        query = query.Where(p => p.Brand != null && (
                            EF.Functions.ILike(p.Brand.Name, $"%{b}%") ||
                            EF.Functions.ILike(p.Brand.SeoName, $"%{b}%")));
                    }
                }

                if (req.MinPrice.HasValue)
                {
                    query = query.Where(p => p.Variants.Any(v => v.Status != EntityStatus.Deleted && v.Price >= req.MinPrice.Value));
                }

                if (req.MaxPrice.HasValue)
                {
                    query = query.Where(p => p.Variants.Any(v => v.Status != EntityStatus.Deleted && v.Price <= req.MaxPrice.Value));
                }

                if (req.Specs != null && req.Specs.Count > 0)
                {
                    foreach (var kvp in req.Specs)
                    {
                        var specKey = kvp.Key?.Trim();
                        var specVal = kvp.Value?.Trim();
                        if (string.IsNullOrWhiteSpace(specKey) || string.IsNullOrWhiteSpace(specVal)) continue;

                        if (TryParseNumericComparison(specVal, out var sqlOp, out var numVal)
                            && System.Text.RegularExpressions.Regex.IsMatch(specKey, "^[a-zA-Z0-9_]+$"))
                        {
                            var sql =
                                "SELECT id AS \"Value\" FROM products " +
                                "WHERE status = 'ACTIVE' " +
                                "AND specs_normalized IS NOT NULL " +
                                "AND (specs_normalized->>{0}) ~ '^-?[0-9]+(\\.[0-9]+)?$' " +
                                $"AND (specs_normalized->>{{0}})::numeric {sqlOp} {{1}}";

                            var matchedIds = await context.Database
                                .SqlQueryRaw<Guid>(sql, specKey, numVal)
                                .ToListAsync(cancel);

                            if (matchedIds.Count == 0)
                            {
                                return new PaginatedItems<ProductSearchItemDto>(pageIndex, pageSize, 0, []);
                            }

                            query = query.Where(p => matchedIds.Contains(p.Id));
                        }
                        else if (int.TryParse(specVal, out var intVal))
                        {
                            var jsonNum = $"{{\"{specKey}\":{intVal}}}";
                            query = query.Where(p =>
                                (p.SpecsNormalized != null && EF.Functions.JsonContains(p.SpecsNormalized, jsonNum)) ||
                                (p.SpecsNormalized == null && EF.Functions.ILike(p.Name, $"%{specVal}%")));
                        }
                        else if (bool.TryParse(specVal, out var boolVal))
                        {
                            var jsonBool = $"{{\"{specKey}\":{(boolVal ? "true" : "false")}}}";
                            query = query.Where(p =>
                                (p.SpecsNormalized != null && EF.Functions.JsonContains(p.SpecsNormalized, jsonBool)) ||
                                (p.SpecsNormalized == null && EF.Functions.ILike(p.Name, $"%{specVal}%")));
                        }
                        else
                        {
                            var jsonStr = $"{{\"{specKey}\":\"{specVal}\"}}";
                            query = query.Where(p =>
                                (p.SpecsNormalized != null && EF.Functions.JsonContains(p.SpecsNormalized, jsonStr)) ||
                                (p.SpecsNormalized == null && (EF.Functions.ILike(p.Name, $"%{specVal}%") || (p.Description != null && EF.Functions.ILike(p.Description, $"%{specVal}%")))));
                        }
                    }
                }

                long totalItems;
                List<Product> products;

                if (!string.IsNullOrWhiteSpace(req.Keyword))
                {
                    var rankedIds = await ProductHybridSearch.SearchIdsAsync(context, catalogAI, query, req.Keyword, cancel);
                    totalItems = rankedIds.Count;
                    if (totalItems == 0)
                    {
                        return new PaginatedItems<ProductSearchItemDto>(pageIndex, pageSize, 0, []);
                    }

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

                        products = await orderedMatched
                            .Skip(pageSize * pageIndex)
                            .Take(pageSize)
                            .ToListAsync(cancel);
                    }
                    else
                    {
                        var pageIds = rankedIds.Skip(pageSize * pageIndex).Take(pageSize).ToList();
                        var rawProducts = await query
                            .Where(p => pageIds.Contains(p.Id))
                            .ToListAsync(cancel);
                        var rankMap = pageIds.Select((id, idx) => (id, idx)).ToDictionary(x => x.id, x => x.idx);
                        products = rawProducts.OrderBy(p => rankMap.GetValueOrDefault(p.Id, int.MaxValue)).ToList();
                    }
                }
                else
                {
                    totalItems = await query.LongCountAsync(cancel);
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

                    products = await orderedQuery
                        .Skip(pageSize * pageIndex)
                        .Take(pageSize)
                        .ToListAsync(cancel);
                }

                var items = products.Select(p =>
                {
                    var orderedVariants = p.Variants.OrderBy(v => v.Price).ToList();
                    var primaryVariant = orderedVariants.FirstOrDefault();
                    var primaryImage = p.Images.OrderByDescending(i => i.IsMain).FirstOrDefault()?.ImageUrl
                        ?? primaryVariant?.ImageUrl;

                    return new ProductSearchItemDto
                    {
                        Id = p.Id,
                        Name = p.Name,
                        SeoName = p.SeoName,
                        Brand = p.Brand?.Name,
                        Category = p.Category?.Name,
                        Price = primaryVariant?.Price ?? 0,
                        ImageUrl = primaryImage,
                        Specifications = p.Specifications,
                        SpecsNormalized = p.SpecsNormalized,
                        Description = p.Description,
                        Status = p.Status,
                        Variants = orderedVariants
                            .Select(v => new ProductSearchVariantDto(v.Id, v.Sku, v.Model, v.Price, v.WarrantyMonths))
                            .ToList()
                    };
                }).ToList();

                return new PaginatedItems<ProductSearchItemDto>(pageIndex, pageSize, totalItems, items);
            },
            options: CatalogCachePolicies.ProductList,
            tags: [CatalogCachePolicies.ProductsTag, CatalogCachePolicies.ProductsSearchTag],
            cancellationToken: cancellationToken);

        return TypedResults.Ok(pagedData);
    }

    private static bool TryParseNumericComparison(string rawValue, out string sqlOp, out decimal number)
    {
        sqlOp = string.Empty;
        number = 0;

        string[] prefixes = [">=", "<=", ">", "<"];
        foreach (var prefix in prefixes)
        {
            if (rawValue.StartsWith(prefix, StringComparison.Ordinal))
            {
                var numPart = rawValue[prefix.Length..].Trim();
                if (decimal.TryParse(
                        numPart,
                        System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out number))
                {
                    sqlOp = prefix;
                    return true;
                }
                return false;
            }
        }

        return false;
    }
}
