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
    List<string> Skus,
    long Price,
    long MaxPrice,
    int WarrantyMonths,
    bool InStock,
    string? GpuVendor,
    Dictionary<string, string>? Specifications,
    Dictionary<string, object>? SpecsNormalized);

public sealed record SearchProductsQueryRequest(
    string? Keyword = null,
    string? Category = null,
    string? Brand = null,
    Guid? BrandId = null,
    Guid? CategoryId = null,
    long? MinPrice = null,
    long? MaxPrice = null,
    string? GpuVendor = null,
    bool? InStock = null,
    Dictionary<string, string>? Specs = null,
    string? SortBy = null,
    int PageIndex = 0,
    int PageSize = 12);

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

        group.MapPost("/products/query", SearchProductsStructured)
            .WithName("SearchProductsStructured")
            .WithSummary("Structured hybrid search supporting category/brand seoName and normalized spec filters");

        group.MapGet("/autocomplete", Autocomplete)
            .WithName("SearchAutocomplete")
            .WithSummary("Fast product name suggestions");

        group.MapPost("/reindex", Reindex)
            .RequireAuthorization(Permissions.ProductsWrite)
            .WithName("ReindexProducts")
            .WithSummary("Trigger zero-downtime bulk reindex from Catalog.API");

        return app;
    }

    private static Task<Ok<SearchProductsResponse>> SearchProducts(
        ElasticsearchClient client,
        SearchQueryEmbeddingService embeddingService,
        IOptions<ElasticsearchOptions> options,
        string? q,
        string? category,
        string? brand,
        Guid? brandId,
        Guid? categoryId,
        long? minPrice,
        long? maxPrice,
        string? gpuVendor,
        bool? inStock,
        string? sortBy,
        int pageIndex = 0,
        int pageSize = 12,
        CancellationToken cancellationToken = default) =>
        ExecuteSearchAsync(
            client,
            embeddingService,
            options,
            new SearchProductsQueryRequest(
                Keyword: q,
                Category: category,
                Brand: brand,
                BrandId: brandId,
                CategoryId: categoryId,
                MinPrice: minPrice,
                MaxPrice: maxPrice,
                GpuVendor: gpuVendor,
                InStock: inStock,
                SortBy: sortBy,
                PageIndex: pageIndex,
                PageSize: pageSize),
            cancellationToken);

    private static Task<Ok<SearchProductsResponse>> SearchProductsStructured(
        ElasticsearchClient client,
        SearchQueryEmbeddingService embeddingService,
        IOptions<ElasticsearchOptions> options,
        SearchProductsQueryRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteSearchAsync(client, embeddingService, options, request, cancellationToken);

    internal static async Task<Ok<SearchProductsResponse>> ExecuteSearchAsync(
        ElasticsearchClient client,
        SearchQueryEmbeddingService embeddingService,
        IOptions<ElasticsearchOptions> options,
        SearchProductsQueryRequest request,
        CancellationToken cancellationToken)
    {
        var pageIndex = Math.Max(0, request.PageIndex);
        var pageSize = Math.Clamp(request.PageSize <= 0 ? 12 : request.PageSize, 1, 100);
        var alias = options.Value.ProductAlias;

        var filters = BuildFilters(request);
        var hasQuery = !string.IsNullOrWhiteSpace(request.Keyword);
        var trimmedQuery = hasQuery ? request.Keyword!.Trim() : string.Empty;
        var normalizedSort = request.SortBy?.Trim().ToLowerInvariant() ?? (hasQuery ? "relevance" : "name_asc");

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
            var fusedDocs = FuseWithRrf(bm25Docs, knnDocs);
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

    private static List<Action<QueryDescriptor<ProductSearchDocument>>> BuildFilters(SearchProductsQueryRequest request)
    {
        var filters = new List<Action<QueryDescriptor<ProductSearchDocument>>>
        {
            f => f.Term(t => t.Field(p => p.Status).Value("ACTIVE"))
        };

        if (request.BrandId.HasValue)
        {
            var id = request.BrandId.Value.ToString();
            filters.Add(f => f.Term(t => t.Field(p => p.BrandId!).Value(id)));
        }
        else if (!string.IsNullOrWhiteSpace(request.Brand))
        {
            var b = request.Brand.Trim();
            if (Guid.TryParse(b, out var parsedBrandId))
            {
                var id = parsedBrandId.ToString();
                filters.Add(f => f.Term(t => t.Field(p => p.BrandId!).Value(id)));
            }
            else
            {
                var lower = b.ToLowerInvariant();
                filters.Add(f => f.Bool(bb => bb
                    .Should(
                        s => s.Term(t => t.Field(p => p.BrandSeoName!).Value(lower)),
                        s => s.Term(t => t.Field(p => p.BrandName!).Value(b).CaseInsensitive(true)))
                    .MinimumShouldMatch(1)));
            }
        }

        if (request.CategoryId.HasValue)
        {
            var id = request.CategoryId.Value.ToString();
            filters.Add(f => f.Term(t => t.Field(p => p.CategoryId).Value(id)));
        }
        else if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var c = request.Category.Trim();
            if (Guid.TryParse(c, out var parsedCategoryId))
            {
                var id = parsedCategoryId.ToString();
                filters.Add(f => f.Term(t => t.Field(p => p.CategoryId).Value(id)));
            }
            else
            {
                var lower = c.ToLowerInvariant();
                filters.Add(f => f.Bool(bb => bb
                    .Should(
                        s => s.Term(t => t.Field(p => p.CategorySeoName).Value(lower)),
                        s => s.Term(t => t.Field(p => p.CategoryName).Value(c).CaseInsensitive(true)))
                    .MinimumShouldMatch(1)));
            }
        }

        if (request.MinPrice.HasValue || request.MaxPrice.HasValue)
        {
            filters.Add(f => f.Range(r => r.NumberRange(nr => nr
                .Field(p => p.MinPrice)
                .Gte(request.MinPrice)
                .Lte(request.MaxPrice))));
        }

        if (!string.IsNullOrWhiteSpace(request.GpuVendor))
        {
            var vendor = request.GpuVendor.Trim().ToLowerInvariant();
            filters.Add(f => f.Term(t => t.Field(p => p.GpuVendor!).Value(vendor)));
        }

        if (request.InStock.HasValue)
        {
            var inStock = request.InStock.Value;
            filters.Add(f => f.Term(t => t.Field(p => p.InStock).Value(inStock)));
        }

        if (request.Specs is { Count: > 0 })
        {
            foreach (var (rawKey, rawVal) in request.Specs)
            {
                var key = rawKey?.Trim();
                var val = rawVal?.Trim();
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val))
                {
                    continue;
                }

                var fieldPath = new Field($"specsNormalized.{key}");
                if (TryParseNumericComparison(val, out var op, out var num))
                {
                    filters.Add(f => f.Range(r => r.NumberRange(nr =>
                    {
                        nr.Field(fieldPath);
                        switch (op)
                        {
                            case ">=": nr.Gte(num); break;
                            case "<=": nr.Lte(num); break;
                            case ">": nr.Gt(num); break;
                            case "<": nr.Lt(num); break;
                        }
                    })));
                }
                else if (double.TryParse(val, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var exactNum))
                {
                    filters.Add(f => f.Term(t => t.Field(fieldPath).Value(exactNum)));
                }
                else if (bool.TryParse(val, out var boolVal))
                {
                    filters.Add(f => f.Term(t => t.Field(fieldPath).Value(boolVal)));
                }
                else
                {
                    var keywordField = new Field($"specsNormalized.{key}.keyword");
                    filters.Add(f => f.Term(t => t.Field(keywordField).Value(val).CaseInsensitive(true)));
                }
            }
        }

        return filters;
    }

    private static bool TryParseNumericComparison(string rawValue, out string op, out double number)
    {
        op = string.Empty;
        number = 0;

        string[] prefixes = [">=", "<=", ">", "<"];
        foreach (var prefix in prefixes)
        {
            if (rawValue.StartsWith(prefix, StringComparison.Ordinal))
            {
                var numPart = rawValue[prefix.Length..].Trim();
                if (double.TryParse(
                        numPart,
                        System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out number))
                {
                    op = prefix;
                    return true;
                }
                return false;
            }
        }

        return false;
    }

    private static List<ProductSearchDocument> FuseWithRrf(
        IReadOnlyCollection<ProductSearchDocument> bm25Docs,
        IReadOnlyCollection<ProductSearchDocument> knnDocs)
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

        return scores
            .OrderByDescending(kv => kv.Value)
            .Select(kv => docsById[kv.Key])
            .ToList();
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
        doc.Skus,
        doc.MinPrice,
        doc.MaxPrice,
        doc.WarrantyMonths,
        doc.InStock,
        doc.GpuVendor,
        doc.Specifications,
        doc.SpecsNormalized);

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
