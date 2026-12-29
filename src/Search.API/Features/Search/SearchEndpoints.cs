using System.Globalization;
using System.Text;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Aggregations;
using Elastic.Clients.Elasticsearch.QueryDsl;
using eShop.BuildingBlocks.Web.Rbac;
using eShop.Search.API.Extensions;
using eShop.Search.API.Infrastructure;
using eShop.Search.API.Models;
using eShop.Search.API.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace eShop.Search.API.Features.Search;

public sealed record FacetBucketDto(string Key, long Count);

public sealed record SearchFacetsDto(
    List<FacetBucketDto> Brands,
    List<FacetBucketDto> Categories);

public sealed record SearchProductItemDto(
    string Id,
    string Name,
    string SeoName,
    string? BrandId,
    string? BrandName,
    string? BrandSeoName,
    string CategoryId,
    string CategoryName,
    string CategorySeoName,
    string? MainImageUrl,
    string? DefaultVariantId,
    long Price,
    long MaxPrice,
    int WarrantyMonths,
    string? GpuVendor,
    Dictionary<string, string>? Specifications);

public sealed record SearchProductsResponse(
    int PageIndex,
    int PageSize,
    long Count,
    List<SearchProductItemDto> Data,
    SearchFacetsDto Facets);

public sealed record AutocompleteItemDto(
    string Id,
    string Name,
    string SeoName,
    string? MainImageUrl,
    long Price);

public static class SearchEndpoints
{
    private const int HybridCandidateSize = 60;
    private const double RrfK = 60.0;
    private const double Bm25RrfWeight = 1.5;
    private const double KnnRrfWeight = 1.0;
    private const double CategoryIntentBonus = 0.10;

    private static readonly (string CategorySeoName, string[] Keywords)[] CategoryIntentRules =
    [
        ("vga-card-man-hinh", ["card man hinh", "card do hoa", "vga", "geforce", "rtx", "gtx", "radeon", "card"]),
        ("monitor-man-hinh", ["man hinh", "monitor"]),
        ("keyboard", ["ban phim", "keyboard"]),
        ("mouse", ["chuot", "mouse"]),
        ("headset", ["tai nghe", "headset", "headphone"]),
        ("cpu-bo-vi-xu-ly", ["cpu", "vi xu ly", "ryzen", "core i", "intel core"]),
        ("mainboard-bo-mach-chu", ["mainboard", "bo mach chu"]),
        ("psu-nguon-may-tinh", ["nguon may tinh", "nguon", "psu"]),
        ("tan-nhiet-cooling", ["tan nhiet", "cooling", "aio"]),
        ("case-vo-may-tinh", ["vo may tinh", "vo case", "case"]),
        ("o-cung-ssd", ["ssd", "nvme"]),
        ("o-cung-hdd", ["hdd"]),
        ("ram-bo-nho-trong", ["ram"]),
    ];

    private static readonly string[] Bm25Fields =
    [
        "skus^6",
        "name.exact^5",
        "name^4",
        "searchMetadata^3.5",
        "description^1"
    ];

    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/search").WithTags("Search");

        group.MapGet("/products", SearchProducts)
            .WithName("SearchProducts")
            .WithSummary("Hybrid search (BM25 + fuzzy + kNN/RRF), filter, and facet products from Elasticsearch");

        group.MapGet("/autocomplete", Autocomplete)
            .WithName("SearchAutocomplete")
            .WithSummary("Fast product name suggestions");

        group.MapPost("/reindex", Reindex)
            .RequireAuthorization(Permissions.ProductsWrite)
            .WithName("ReindexProducts")
            .WithSummary("Trigger zero-downtime bulk reindex from Catalog.API");

        return app;
    }

    private static async Task<Ok<SearchProductsResponse>> SearchProducts(
        ElasticsearchClient client,
        SearchQueryEmbeddingService embeddingService,
        IOptions<ElasticsearchOptions> options,
        string? q,
        Guid? brandId,
        Guid? categoryId,
        long? minPrice,
        long? maxPrice,
        string? gpuVendor,
        string? sortBy,
        int pageIndex = 0,
        int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        pageIndex = Math.Max(0, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var alias = options.Value.ProductAlias;

        var filters = BuildFilters(brandId, categoryId, minPrice, maxPrice, gpuVendor);
        var hasQuery = !string.IsNullOrWhiteSpace(q);
        var trimmedQuery = hasQuery ? q!.Trim() : string.Empty;
        var normalizedSort = sortBy?.Trim().ToLowerInvariant() ?? (hasQuery ? "relevance" : "name_asc");

        // Hybrid search (BM25 + kNN + RRF) for relevance queries
        if (hasQuery && normalizedSort == "relevance")
        {
            var embeddingTask = embeddingService.GetQueryEmbeddingAsync(trimmedQuery, cancellationToken).AsTask();
            var bm25Task = client.SearchAsync<ProductSearchDocument>(s => s
                .Index(alias)
                .From(0)
                .Size(HybridCandidateSize)
                .TrackTotalHits(new Elastic.Clients.Elasticsearch.Core.Search.TrackHits(true))
                .Query(qb => qb.Bool(b => b
                    .Filter(filters.ToArray())
                    .Must(BuildBm25Query(trimmedQuery))))
                .Aggregations(aggs => aggs
                    .Add("brands", a => a.Terms(t => t.Field(p => p.BrandName!).Size(30)))
                    .Add("categories", a => a.Terms(t => t.Field(p => p.CategoryName).Size(30)))),
                cancellationToken);

            await Task.WhenAll(embeddingTask, bm25Task);
            var queryVector = await embeddingTask;
            var bm25Response = await bm25Task;

            IReadOnlyCollection<ProductSearchDocument> knnDocs = [];
            if (queryVector is not null)
            {
                var knnResponse = await client.SearchAsync<ProductSearchDocument>(s => s
                    .Index(alias)
                    .Size(HybridCandidateSize)
                    .Knn(k => k
                        .Field(p => p.Embedding!)
                        .QueryVector(queryVector)
                        .NumCandidates(100)
                        .Filter(filters.ToArray())),
                    cancellationToken);

                if (knnResponse.IsValidResponse)
                {
                    knnDocs = knnResponse.Documents;
                }
            }

            var bm25Docs = bm25Response.IsValidResponse ? bm25Response.Documents : [];
            var fusedDocs = FuseWithRrf(bm25Docs, knnDocs, trimmedQuery);
            var totalCount = queryVector is not null
                ? Math.Max(bm25Response.IsValidResponse ? bm25Response.Total : 0, fusedDocs.Count)
                : (bm25Response.IsValidResponse ? bm25Response.Total : 0);

            var pagedItems = fusedDocs
                .Skip(pageIndex * pageSize)
                .Take(pageSize)
                .Select(MapToItemDto)
                .ToList();

            var hybridFacets = new SearchFacetsDto(
                ExtractTermsBuckets(bm25Response.IsValidResponse ? bm25Response.Aggregations : null, "brands"),
                ExtractTermsBuckets(bm25Response.IsValidResponse ? bm25Response.Aggregations : null, "categories"));

            return TypedResults.Ok(new SearchProductsResponse(
                pageIndex,
                pageSize,
                totalCount,
                pagedItems,
                hybridFacets));
        }

        // Standard filtered/sorted query
        var response = await client.SearchAsync<ProductSearchDocument>(s => s
            .Index(alias)
            .From(pageIndex * pageSize)
            .Size(pageSize)
            .TrackTotalHits(new Elastic.Clients.Elasticsearch.Core.Search.TrackHits(true))
            .Query(qb => qb.Bool(b =>
            {
                b.Filter(filters.ToArray());
                if (hasQuery)
                {
                    b.Must(BuildBm25Query(trimmedQuery));
                }
            }))
            .Sort(sort =>
            {
                switch (normalizedSort)
                {
                    case "name_desc":
                        sort.Field(p => p.Name.Suffix("keyword"), fs => fs.Order(SortOrder.Desc));
                        break;
                    case "price_asc":
                        sort.Field(p => p.MinPrice, fs => fs.Order(SortOrder.Asc));
                        break;
                    case "price_desc":
                        sort.Field(p => p.MinPrice, fs => fs.Order(SortOrder.Desc));
                        break;
                    default:
                        sort.Field(p => p.Name.Suffix("keyword"), fs => fs.Order(SortOrder.Asc));
                        break;
                }
            })
            .Aggregations(aggs => aggs
                .Add("brands", a => a.Terms(t => t.Field(p => p.BrandName!).Size(30)))
                .Add("categories", a => a.Terms(t => t.Field(p => p.CategoryName).Size(30)))),
            cancellationToken);

        if (!response.IsValidResponse)
        {
            return TypedResults.Ok(new SearchProductsResponse(
                pageIndex, pageSize, 0, [], new SearchFacetsDto([], [])));
        }

        var items = response.Documents.Select(MapToItemDto).ToList();
        var facets = new SearchFacetsDto(
            ExtractTermsBuckets(response.Aggregations, "brands"),
            ExtractTermsBuckets(response.Aggregations, "categories"));

        return TypedResults.Ok(new SearchProductsResponse(
            pageIndex,
            pageSize,
            response.Total,
            items,
            facets));
    }

    private static Action<QueryDescriptor<ProductSearchDocument>> BuildBm25Query(string trimmedQuery)
    {
        var hasModelDigits = trimmedQuery.Any(char.IsDigit);

        return m => m.Bool(b =>
        {
            if (hasModelDigits)
            {
                // Strict AND matching with no fuzziness so model numbers (e.g. 4060 vs 5060) never cross-match
                b.Must(strict => strict.MultiMatch(mm => mm
                    .Query(trimmedQuery)
                    .Fields(Bm25Fields)
                    .Type(TextQueryType.CrossFields)
                    .Operator(Operator.And)));
            }
            else
            {
                // Text queries allow exact AND match (high boost) or fuzzy fallback for typos (e.g. logtech -> logitech)
                b.Should(
                    exact => exact.MultiMatch(mm => mm
                        .Query(trimmedQuery)
                        .Fields(Bm25Fields)
                        .Type(TextQueryType.CrossFields)
                        .Operator(Operator.And)
                        .Boost(3.0f)),
                    fuzzy => fuzzy.MultiMatch(mm => mm
                        .Query(trimmedQuery)
                        .Fields(Bm25Fields)
                        .Type(TextQueryType.BestFields)
                        .Operator(Operator.And)
                        .Fuzziness(new Fuzziness("AUTO"))
                        .PrefixLength(1)
                        .Boost(0.5f)));
                b.MinimumShouldMatch(1);
            }
        });
    }

    private static List<Action<QueryDescriptor<ProductSearchDocument>>> BuildFilters(
        Guid? brandId,
        Guid? categoryId,
        long? minPrice,
        long? maxPrice,
        string? gpuVendor)
    {
        var filters = new List<Action<QueryDescriptor<ProductSearchDocument>>>
        {
            f => f.Term(t => t.Field(p => p.Status).Value("ACTIVE"))
        };

        if (brandId.HasValue)
        {
            var id = brandId.Value.ToString();
            filters.Add(f => f.Term(t => t.Field(p => p.BrandId!).Value(id)));
        }

        if (categoryId.HasValue)
        {
            var id = categoryId.Value.ToString();
            filters.Add(f => f.Term(t => t.Field(p => p.CategoryId).Value(id)));
        }

        if (minPrice.HasValue || maxPrice.HasValue)
        {
            filters.Add(f => f.Range(r => r.NumberRange(nr => nr
                .Field(p => p.MinPrice)
                .Gte(minPrice)
                .Lte(maxPrice))));
        }

        if (!string.IsNullOrWhiteSpace(gpuVendor))
        {
            var vendor = gpuVendor.Trim().ToLowerInvariant();
            filters.Add(f => f.Term(t => t.Field(p => p.GpuVendor!).Value(vendor)));
        }

        return filters;
    }

    private static List<ProductSearchDocument> FuseWithRrf(
        IReadOnlyCollection<ProductSearchDocument> bm25Docs,
        IReadOnlyCollection<ProductSearchDocument> knnDocs,
        string query)
    {
        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        var docsById = new Dictionary<string, ProductSearchDocument>(StringComparer.Ordinal);

        var rank = 1;
        foreach (var doc in bm25Docs)
        {
            docsById[doc.Id] = doc;
            scores[doc.Id] = scores.GetValueOrDefault(doc.Id) + (Bm25RrfWeight / (RrfK + rank));
            rank++;
        }

        rank = 1;
        foreach (var doc in knnDocs)
        {
            docsById.TryAdd(doc.Id, doc);
            scores[doc.Id] = scores.GetValueOrDefault(doc.Id) + (KnnRrfWeight / (RrfK + rank));
            rank++;
        }

        var intentCategorySeo = DetectCategoryIntent(query);
        if (intentCategorySeo is not null)
        {
            foreach (var id in scores.Keys.ToList())
            {
                if (docsById.TryGetValue(id, out var doc) &&
                    string.Equals(doc.CategorySeoName, intentCategorySeo, StringComparison.OrdinalIgnoreCase))
                {
                    scores[id] += CategoryIntentBonus;
                }
            }
        }

        return scores
            .OrderByDescending(kv => kv.Value)
            .Select(kv => docsById[kv.Key])
            .ToList();
    }

    private static string? DetectCategoryIntent(string searchText)
    {
        var folded = FoldVietnamese(searchText);
        if (string.IsNullOrEmpty(folded))
        {
            return null;
        }

        var padded = $" {folded} ";
        foreach (var (categorySeo, keywords) in CategoryIntentRules)
        {
            foreach (var kw in keywords)
            {
                if (padded.Contains($" {kw} ", StringComparison.Ordinal))
                {
                    return categorySeo;
                }
            }
        }

        return null;
    }

    private static string FoldVietnamese(string input)
    {
        var normalized = input.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            }
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static SearchProductItemDto MapToItemDto(ProductSearchDocument doc) => new(
        doc.Id,
        doc.Name,
        doc.SeoName,
        doc.BrandId,
        doc.BrandName,
        doc.BrandSeoName,
        doc.CategoryId,
        doc.CategoryName,
        doc.CategorySeoName,
        doc.MainImageUrl,
        doc.DefaultVariantId,
        doc.MinPrice,
        doc.MaxPrice,
        doc.WarrantyMonths,
        doc.GpuVendor,
        doc.Specifications);

    private static async Task<Ok<List<AutocompleteItemDto>>> Autocomplete(
        ElasticsearchClient client,
        IOptions<ElasticsearchOptions> options,
        string? q,
        int limit = 8,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return TypedResults.Ok<List<AutocompleteItemDto>>([]);
        }

        limit = Math.Clamp(limit, 1, 20);
        var alias = options.Value.ProductAlias;

        var response = await client.SearchAsync<ProductSearchDocument>(s => s
            .Index(alias)
            .Size(limit)
            .Query(qb => qb.Bool(b => b
                .Filter(f => f.Term(t => t.Field(p => p.Status).Value("ACTIVE")))
                .Must(m => m.Match(mt => mt
                    .Field(p => p.Name.Suffix("autocomplete"))
                    .Query(q.Trim())
                    .Operator(Operator.And))))),
            cancellationToken);

        if (!response.IsValidResponse)
        {
            return TypedResults.Ok<List<AutocompleteItemDto>>([]);
        }

        var suggestions = response.Documents.Select(doc => new AutocompleteItemDto(
            doc.Id,
            doc.Name,
            doc.SeoName,
            doc.MainImageUrl,
            doc.MinPrice)).ToList();

        return TypedResults.Ok(suggestions);
    }

    private static async Task<Ok<ReindexResult>> Reindex(
        ElasticIndexManager indexManager,
        CancellationToken cancellationToken)
    {
        var result = await indexManager.ReindexAllAsync(cancellationToken);
        return TypedResults.Ok(result);
    }

    private static List<FacetBucketDto> ExtractTermsBuckets(AggregateDictionary? aggregations, string name)
    {
        if (aggregations is null || !aggregations.TryGetValue(name, out var aggregate))
        {
            return [];
        }

        if (aggregate is StringTermsAggregate stringTerms)
        {
            return stringTerms.Buckets
                .Select(b => new FacetBucketDto(b.Key.ToString(), b.DocCount))
                .ToList();
        }

        return [];
    }
}
