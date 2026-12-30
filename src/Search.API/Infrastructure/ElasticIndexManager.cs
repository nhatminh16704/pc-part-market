using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Analysis;
using Elastic.Clients.Elasticsearch.IndexManagement;
using Elastic.Clients.Elasticsearch.Mapping;
using eShop.Catalog.API.Grpc;
using CatalogGrpc = eShop.Catalog.API.Grpc.Catalog;
using eShop.Search.API.Extensions;
using eShop.Search.API.Models;
using eShop.Search.API.Services;
using Microsoft.Extensions.Options;

namespace eShop.Search.API.Infrastructure;

public sealed record ReindexResult(string IndexName, string AliasName, int IndexedCount);

public sealed class ElasticIndexManager(
    ElasticsearchClient client,
    CatalogGrpc.CatalogClient catalogClient,
    SearchQueryEmbeddingService embeddingService,
    IOptions<ElasticsearchOptions> options,
    ILogger<ElasticIndexManager> logger)
{
    private const int ReindexBatchSize = 200;
    private const int CurrentSchemaVersion = 2;
    private readonly string _aliasName = options.Value.ProductAlias;

    public async Task EnsureAliasAndIndexAsync(CancellationToken cancellationToken = default)
    {
        var aliasExists = await client.Indices.ExistsAliasAsync(_aliasName, cancellationToken);
        if (!aliasExists.Exists)
        {
            logger.LogInformation("Alias '{Alias}' not found. Creating and running initial reindex (schema v{Version}).",
                _aliasName, CurrentSchemaVersion);
            await ReindexAllAsync(cancellationToken);
            return;
        }

        var currentVersion = await GetCurrentSchemaVersionAsync(cancellationToken);
        if (currentVersion < CurrentSchemaVersion)
        {
            logger.LogInformation(
                "Alias '{Alias}' schema version is v{Current} (< v{Target}). Running automatic zero-downtime reindex.",
                _aliasName, currentVersion, CurrentSchemaVersion);
            await ReindexAllAsync(cancellationToken);
            return;
        }

        logger.LogInformation("Alias '{Alias}' schema is up to date (v{Version}).", _aliasName, currentVersion);
    }

    private async Task<int> GetCurrentSchemaVersionAsync(CancellationToken cancellationToken)
    {
        var mappingResponse = await client.Indices.GetMappingAsync(m => m.Indices(_aliasName), cancellationToken);
        if (!mappingResponse.IsValidResponse)
        {
            return 0;
        }

        foreach (var (_, indexMapping) in mappingResponse.Indices)
        {
            if (indexMapping.Mappings?.Meta is { } meta &&
                meta.TryGetValue("schemaVersion", out var rawValue))
            {
                if (rawValue is int intVal) return intVal;
                if (rawValue is long longVal) return (int)longVal;
                if (int.TryParse(rawValue?.ToString(), out var parsed)) return parsed;
            }
        }

        return 0;
    }

    public async Task<ReindexResult> ReindexAllAsync(CancellationToken cancellationToken = default)
    {
        var newIndexName = BuildVersionedIndexName();
        logger.LogInformation("Starting zero-downtime reindex into '{Index}' for alias '{Alias}'.", newIndexName, _aliasName);

        await CreateProductIndexAsync(newIndexName, cancellationToken);

        // Reuse existing embeddings and inStock flags from the current alias during reindex
        var (existingEmbeddings, existingInStock) = await LoadExistingIndexStateAsync(cancellationToken);

        var totalIndexed = 0;
        var afterId = string.Empty;

        while (true)
        {
            var page = await catalogClient.ListProductSearchDocumentsAsync(
                new ListProductSearchDocumentsRequest
                {
                    AfterId = afterId,
                    PageSize = ReindexBatchSize
                },
                cancellationToken: cancellationToken);

            if (page.Items.Count > 0)
            {
                var docs = page.Items.Select(ProductSearchDocument.FromGrpc).ToList();
                var docsMissingEmbedding = new List<ProductSearchDocument>();
                foreach (var doc in docs)
                {
                    if (existingInStock.TryGetValue(doc.Id, out var inStock))
                    {
                        doc.InStock = inStock;
                    }

                    if (doc.Embedding is null && existingEmbeddings.TryGetValue(doc.Id, out var cachedVector))
                    {
                        doc.Embedding = cachedVector;
                    }
                    else if (doc.Embedding is null)
                    {
                        docsMissingEmbedding.Add(doc);
                    }
                }

                if (docsMissingEmbedding.Count > 0)
                {
                    var vectors = await embeddingService.GetDocumentEmbeddingsAsync(docsMissingEmbedding, cancellationToken);
                    for (var i = 0; i < docsMissingEmbedding.Count && i < vectors.Count; i++)
                    {
                        docsMissingEmbedding[i].Embedding = vectors[i];
                    }
                }

                var bulkResponse = await client.BulkAsync(b => b
                    .Index(newIndexName)
                    .IndexMany(docs, (desc, doc) => desc.Id(doc.Id)),
                    cancellationToken);

                if (!bulkResponse.IsValidResponse || bulkResponse.Errors)
                {
                    logger.LogWarning("Bulk index had errors while indexing batch into '{Index}': {DebugInfo}",
                        newIndexName, bulkResponse.DebugInformation);
                }

                totalIndexed += docs.Count;
            }

            if (!page.HasMore || string.IsNullOrEmpty(page.NextAfterId))
            {
                break;
            }

            afterId = page.NextAfterId;
        }

        await client.Indices.RefreshAsync(newIndexName, cancellationToken);
        await SwapAliasAtomicallyAsync(newIndexName, cancellationToken);

        logger.LogInformation("Completed reindex: {Count} documents indexed into '{Index}' and alias '{Alias}' swapped.",
            totalIndexed, newIndexName, _aliasName);

        return new ReindexResult(newIndexName, _aliasName, totalIndexed);
    }

    public async Task UpsertDocumentAsync(ProductSearchDocument doc, CancellationToken cancellationToken = default)
    {
        var response = await client.IndexAsync(doc, idx => idx
            .Index(_aliasName)
            .Id(doc.Id),
            cancellationToken);

        if (!response.IsValidResponse)
        {
            logger.LogError("Failed to upsert product '{ProductId}' into '{Alias}': {DebugInfo}",
                doc.Id, _aliasName, response.DebugInformation);
        }
    }

    public async Task DeleteDocumentAsync(string productId, CancellationToken cancellationToken = default)
    {
        var response = await client.DeleteAsync<ProductSearchDocument>(productId, d => d
            .Index(_aliasName),
            cancellationToken);

        if (!response.IsValidResponse && response.Result != Result.NotFound)
        {
            logger.LogError("Failed to delete product '{ProductId}' from '{Alias}': {DebugInfo}",
                productId, _aliasName, response.DebugInformation);
        }
    }

    public async Task PartialUpdateProductAsync(
        string productId,
        Dictionary<string, object?> fields,
        CancellationToken cancellationToken = default)
    {
        if (fields.Count == 0)
        {
            return;
        }

        var response = await client.UpdateAsync<ProductSearchDocument, Dictionary<string, object?>>(
            _aliasName,
            productId,
            u => u.Doc(fields).DocAsUpsert(false),
            cancellationToken);

        if (!response.IsValidResponse && response.Result != Result.NotFound)
        {
            logger.LogWarning("Failed to partial-update product '{ProductId}' in '{Alias}': {DebugInfo}",
                productId, _aliasName, response.DebugInformation);
        }
    }

    public async Task UpdateBrandFieldsAsync(
        string brandId,
        string brandName,
        string brandSeoName,
        CancellationToken cancellationToken = default)
    {
        var response = await client.UpdateByQueryAsync<ProductSearchDocument>(u => u
            .Indices(_aliasName)
            .Query(q => q.Term(t => t.Field(f => f.BrandId!).Value(brandId)))
            .Script(s => s
                .Source("ctx._source.brandName = params.name; ctx._source.brandSeoName = params.seoName;")
                .Params(p => p
                    .Add("name", brandName)
                    .Add("seoName", brandSeoName)))
            .Conflicts(Conflicts.Proceed),
            cancellationToken);

        if (!response.IsValidResponse)
        {
            logger.LogWarning("Failed to update brand '{BrandId}' across products: {DebugInfo}",
                brandId, response.DebugInformation);
        }
    }

    public async Task UpdateCategoryFieldsAsync(
        string categoryId,
        string categoryName,
        string categorySeoName,
        CancellationToken cancellationToken = default)
    {
        var response = await client.UpdateByQueryAsync<ProductSearchDocument>(u => u
            .Indices(_aliasName)
            .Query(q => q.Term(t => t.Field(f => f.CategoryId).Value(categoryId)))
            .Script(s => s
                .Source("ctx._source.categoryName = params.name; ctx._source.categorySeoName = params.seoName;")
                .Params(p => p
                    .Add("name", categoryName)
                    .Add("seoName", categorySeoName)))
            .Conflicts(Conflicts.Proceed),
            cancellationToken);

        if (!response.IsValidResponse)
        {
            logger.LogWarning("Failed to update category '{CategoryId}' across products: {DebugInfo}",
                categoryId, response.DebugInformation);
        }
    }

    private async Task CreateProductIndexAsync(string indexName, CancellationToken cancellationToken)
    {
        var response = await client.Indices.CreateAsync<ProductSearchDocument>(indexName, c => c
            .Settings(s => s
                .NumberOfShards(1)
                .NumberOfReplicas(0)
                .Analysis(a => a
                    .TokenFilters(tf => tf
                        .EdgeNGram("autocomplete_filter", e => e
                            .MinGram(2)
                            .MaxGram(15)))
                    .Analyzers(an => an
                        .Custom("vi_folded", ca => ca
                            .Tokenizer("standard")
                            .Filter(["lowercase", "asciifolding"]))
                        .Custom("vi_exact", ca => ca
                            .Tokenizer("standard")
                            .Filter(["lowercase"]))
                        .Custom("vi_autocomplete", ca => ca
                            .Tokenizer("standard")
                            .Filter(["lowercase", "asciifolding", "autocomplete_filter"])))))
            .Mappings(m => m
                .Meta(meta => meta.Add("schemaVersion", CurrentSchemaVersion))
                .Properties(p => p
                    .Keyword(k => k.Id)
                    .Text(t => t.Name, td => td
                        .Analyzer("vi_folded")
                        .Fields(f => f
                            .Text("exact", et => et.Analyzer("vi_exact"))
                            .Text("autocomplete", at => at
                                .Analyzer("vi_autocomplete")
                                .SearchAnalyzer("vi_folded"))
                            .Keyword("keyword")))
                    .Keyword(k => k.SeoName)
                    .Keyword(k => k.Status)
                    .Keyword(k => k.BrandId!)
                    .Keyword(k => k.BrandName!)
                    .Keyword(k => k.BrandSeoName!)
                    .Keyword(k => k.CategoryId)
                    .Keyword(k => k.CategoryName)
                    .Keyword(k => k.CategorySeoName)
                    .Keyword(k => k.MainImageUrl!, kd => kd.Index(false))
                    .Keyword(k => k.DefaultVariantId!, kd => kd.Index(false))
                    .Keyword(k => k.Skus)
                    .LongNumber(l => l.MinPrice)
                    .LongNumber(l => l.MaxPrice)
                    .IntegerNumber(i => i.WarrantyMonths)
                    .Boolean(b => b.InStock)
                    .Keyword(k => k.GpuVendor!)
                    .Flattened(fl => fl.Specifications!)
                    .Object(o => o.SpecsNormalized!, od => od.Enabled(true))
                    .Text(t => t.Description!, td => td.Analyzer("vi_folded"))
                    .Text(t => t.SearchMetadata!, td => td.Analyzer("vi_folded"))
                    .DenseVector(dv => dv.Embedding!, d => d
                        .Dims(1024)
                        .Index(true)
                        .Similarity(DenseVectorSimilarity.Cosine))
                    .Date(d => d.CreatedAt)
                    .Date(d => d.UpdatedAt))),
            cancellationToken);

        if (!response.IsValidResponse)
        {
            throw new InvalidOperationException(
                $"Failed to create Elasticsearch index '{indexName}': {response.DebugInformation}");
        }
    }

    private async Task SwapAliasAtomicallyAsync(string newIndexName, CancellationToken cancellationToken)
    {
        var existingAliases = await client.Indices.GetAliasAsync(a => a.Name(_aliasName), cancellationToken);
        var oldIndices = existingAliases.IsValidResponse
            ? existingAliases.Aliases.Keys.Select(k => k.ToString()).Where(i => i != newIndexName).ToList()
            : [];

        var actions = new List<IndexUpdateAliasesAction>();
        foreach (var oldIndex in oldIndices)
        {
            actions.Add(IndexUpdateAliasesAction.Remove(new RemoveAction { Index = oldIndex, Alias = _aliasName }));
        }
        actions.Add(IndexUpdateAliasesAction.Add(new AddAction { Index = newIndexName, Alias = _aliasName }));

        var swapResponse = await client.Indices.UpdateAliasesAsync(u => u.Actions(actions), cancellationToken);
        if (!swapResponse.IsValidResponse)
        {
            throw new InvalidOperationException(
                $"Failed to swap alias '{_aliasName}' to '{newIndexName}': {swapResponse.DebugInformation}");
        }

        foreach (var oldIndex in oldIndices)
        {
            await client.Indices.DeleteAsync(oldIndex, cancellationToken);
        }
    }

    private async Task<(Dictionary<string, float[]> Embeddings, Dictionary<string, bool> InStock)> LoadExistingIndexStateAsync(
        CancellationToken cancellationToken)
    {
        var embeddings = new Dictionary<string, float[]>(StringComparer.Ordinal);
        var inStockFlags = new Dictionary<string, bool>(StringComparer.Ordinal);
        try
        {
            var aliasExists = await client.Indices.ExistsAliasAsync(_aliasName, cancellationToken);
            if (!aliasExists.Exists)
            {
                return (embeddings, inStockFlags);
            }

            var page = await client.SearchAsync<ProductSearchDocument>(s => s
                .Index(_aliasName)
                .Size(5000)
                .Source(new Elastic.Clients.Elasticsearch.Core.Search.SourceConfig(
                    new Elastic.Clients.Elasticsearch.Core.Search.SourceFilter
                    {
                        Includes = Fields.FromStrings(["id", "embedding", "inStock"])
                    }))
                .Query(q => q.MatchAll(_ => { })),
                cancellationToken);

            if (page.IsValidResponse)
            {
                foreach (var doc in page.Documents)
                {
                    if (string.IsNullOrEmpty(doc.Id))
                    {
                        continue;
                    }

                    inStockFlags[doc.Id] = doc.InStock;
                    if (doc.Embedding is { Length: 1024 })
                    {
                        embeddings[doc.Id] = doc.Embedding;
                    }
                }
            }

            logger.LogInformation(
                "Loaded {EmbeddingCount} embeddings and {StockCount} inStock flags from alias '{Alias}' for reuse during reindex.",
                embeddings.Count, inStockFlags.Count, _aliasName);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not preload existing index state from alias '{Alias}'.", _aliasName);
        }

        return (embeddings, inStockFlags);
    }

    private string BuildVersionedIndexName() =>
        $"{_aliasName}_v{DateTime.UtcNow:yyyyMMddHHmmssfff}";
}
