using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using eShop.Catalog.API.Grpc;
using eShop.Inventory.API.Grpc;
using eShop.Search.API.Extensions;
using eShop.Search.API.Infrastructure;
using eShop.Search.API.Models;
using Grpc.Core;
using Microsoft.Extensions.Options;
using CatalogGrpc = eShop.Catalog.API.Grpc.Catalog;
using InventoryGrpc = eShop.Inventory.API.Grpc.Inventory;

namespace eShop.Search.API.Services;

public sealed class CatalogCdcConsumerService(
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> kafkaOptions,
    ILogger<CatalogCdcConsumerService> logger) : BackgroundService
{
    private const string ProductsTopic = "cdc.catalog.public.products";
    private const string VariantsTopic = "cdc.catalog.public.product_variants";
    private const string ImagesTopic = "cdc.catalog.public.product_images";
    private const string BrandsTopic = "cdc.catalog.public.brands";
    private const string CategoriesTopic = "cdc.catalog.public.categories";
    private const string StockItemsTopic = "cdc.inventory.public.stock_items";
    private const string DlqTopic = "cdc.search.dlq";
    private const int MaxProcessRetries = 3;

    private static readonly string[] SubscribedTopics =
    [
        ProductsTopic,
        VariantsTopic,
        ImagesTopic,
        BrandsTopic,
        CategoriesTopic,
        StockItemsTopic
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var options = kafkaOptions.Value;
        var config = new ConsumerConfig
        {
            BootstrapServers = options.BootstrapServers,
            GroupId = options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            AllowAutoCreateTopics = true
        };

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        using var dlqProducer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = options.BootstrapServers
        }).Build();

        consumer.Subscribe(SubscribedTopics);
        logger.LogInformation("Subscribed to CDC topics: {Topics}", string.Join(", ", SubscribedTopics));

        while (!stoppingToken.IsCancellationRequested)
        {
            ConsumeResult<string, string>? result = null;
            try
            {
                result = consumer.Consume(TimeSpan.FromSeconds(1));
                if (result?.Message?.Value is null)
                {
                    continue;
                }

                await ProcessWithRetryAndDlqAsync(dlqProducer, result, stoppingToken);
                consumer.Commit(result);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (ConsumeException ex)
            {
                logger.LogWarning("Kafka consume error ({Code}): {Reason}", ex.Error.Code, ex.Error.Reason);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected Kafka consumer loop error.");
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }

        consumer.Close();
    }

    private async Task ProcessWithRetryAndDlqAsync(
        IProducer<string, string> dlqProducer,
        ConsumeResult<string, string> result,
        CancellationToken cancellationToken)
    {
        Exception? lastError = null;
        for (var attempt = 1; attempt <= MaxProcessRetries; attempt++)
        {
            try
            {
                await ProcessMessageAsync(result.Topic, result.Message.Value, cancellationToken);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
                logger.LogWarning(
                    ex,
                    "CDC message processing failed on topic '{Topic}' (attempt {Attempt}/{Max}).",
                    result.Topic, attempt, MaxProcessRetries);

                if (attempt < MaxProcessRetries)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempt - 1)), cancellationToken);
                }
            }
        }

        try
        {
            var headers = new Headers
            {
                { "source_topic", Encoding.UTF8.GetBytes(result.Topic) },
                { "error_message", Encoding.UTF8.GetBytes(lastError?.Message ?? "Unknown error") },
                { "timestamp_utc", Encoding.UTF8.GetBytes(DateTimeOffset.UtcNow.ToString("O")) }
            };

            await dlqProducer.ProduceAsync(
                DlqTopic,
                new Message<string, string>
                {
                    Key = result.Message.Key,
                    Value = result.Message.Value,
                    Headers = headers
                },
                cancellationToken);

            logger.LogError(
                lastError,
                "Moved poison CDC message from '{Topic}' partition {Partition} offset {Offset} to DLQ '{Dlq}'.",
                result.Topic, result.Partition.Value, result.Offset.Value, DlqTopic);
        }
        catch (Exception dlqEx)
        {
            logger.LogCritical(dlqEx, "Failed to publish poison CDC message to DLQ '{Dlq}'.", DlqTopic);
            throw;
        }
    }

    private async Task ProcessMessageAsync(string topic, string payload, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;
        var op = root.TryGetProperty("op", out var opEl) ? opEl.GetString() : null;
        if (string.IsNullOrEmpty(op))
        {
            return;
        }

        var hasBefore = root.TryGetProperty("before", out var before) && before.ValueKind == JsonValueKind.Object;
        var hasAfter = root.TryGetProperty("after", out var after) && after.ValueKind == JsonValueKind.Object;

        using var scope = scopeFactory.CreateScope();
        var indexManager = scope.ServiceProvider.GetRequiredService<ElasticIndexManager>();
        var catalogClient = scope.ServiceProvider.GetRequiredService<CatalogGrpc.CatalogClient>();
        var inventoryClient = scope.ServiceProvider.GetRequiredService<InventoryGrpc.InventoryClient>();
        var embeddingService = scope.ServiceProvider.GetRequiredService<SearchQueryEmbeddingService>();

        switch (topic)
        {
            case ProductsTopic:
                await HandleProductChangeAsync(op, hasBefore ? before : default, hasAfter ? after : default, indexManager, catalogClient, embeddingService, cancellationToken);
                break;

            case VariantsTopic:
            case ImagesTopic:
                await HandleChildChangeAsync(hasBefore ? before : default, hasAfter ? after : default, indexManager, catalogClient, embeddingService, cancellationToken);
                break;

            case BrandsTopic:
                if (op is "u" or "c" or "r" && hasAfter)
                {
                    var brandId = GetString(after, "id");
                    var brandName = GetString(after, "name");
                    var brandSeo = GetString(after, "seo_name");
                    if (!string.IsNullOrEmpty(brandId) && brandName is not null && brandSeo is not null)
                    {
                        await indexManager.UpdateBrandFieldsAsync(brandId, brandName, brandSeo, cancellationToken);
                    }
                }
                break;

            case CategoriesTopic:
                if (op is "u" or "c" or "r" && hasAfter)
                {
                    var categoryId = GetString(after, "id");
                    var categoryName = GetString(after, "name");
                    var categorySeo = GetString(after, "seo_name");
                    if (!string.IsNullOrEmpty(categoryId) && categoryName is not null && categorySeo is not null)
                    {
                        await indexManager.UpdateCategoryFieldsAsync(categoryId, categoryName, categorySeo, cancellationToken);
                    }
                }
                break;

            case StockItemsTopic:
                await HandleStockItemChangeAsync(op, hasBefore ? before : default, hasAfter ? after : default, indexManager, catalogClient, inventoryClient, cancellationToken);
                break;
        }
    }

    private static async Task HandleProductChangeAsync(
        string op,
        JsonElement before,
        JsonElement after,
        ElasticIndexManager indexManager,
        CatalogGrpc.CatalogClient catalogClient,
        SearchQueryEmbeddingService embeddingService,
        CancellationToken cancellationToken)
    {
        if (op == "d")
        {
            var deletedId = GetString(before, "id");
            if (!string.IsNullOrEmpty(deletedId))
            {
                await indexManager.DeleteDocumentAsync(deletedId, cancellationToken);
            }
            return;
        }

        if (after.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var productId = GetString(after, "id");
        if (string.IsNullOrEmpty(productId))
        {
            return;
        }

        var status = GetString(after, "status");
        if (string.Equals(status, "DELETED", StringComparison.OrdinalIgnoreCase))
        {
            await indexManager.DeleteDocumentAsync(productId, cancellationToken);
            return;
        }

        var brandChanged = op == "u" && before.ValueKind == JsonValueKind.Object &&
            !string.Equals(GetString(before, "brand_id"), GetString(after, "brand_id"), StringComparison.Ordinal);
        var categoryChanged = op == "u" && before.ValueKind == JsonValueKind.Object &&
            !string.Equals(GetString(before, "category_id"), GetString(after, "category_id"), StringComparison.Ordinal);

        if (op is "c" or "r" || brandChanged || categoryChanged)
        {
            await SyncFullProductFromCatalogAsync(productId, indexManager, catalogClient, embeddingService, cancellationToken);
            return;
        }

        var textChanged = before.ValueKind == JsonValueKind.Object && (
            !string.Equals(GetString(before, "name"), GetString(after, "name"), StringComparison.Ordinal) ||
            !string.Equals(GetString(before, "description"), GetString(after, "description"), StringComparison.Ordinal) ||
            !string.Equals(GetRawOrString(before, "specifications"), GetRawOrString(after, "specifications"), StringComparison.Ordinal));

        if (textChanged)
        {
            await SyncFullProductFromCatalogAsync(productId, indexManager, catalogClient, embeddingService, cancellationToken);
            return;
        }

        // Direct partial update for 1-to-1 fields on products (no gRPC round-trip)
        var updates = new Dictionary<string, object?>();
        if (GetString(after, "name") is { } name) updates["name"] = name;
        if (GetString(after, "seo_name") is { } seoName) updates["seoName"] = seoName;
        if (status is not null) updates["status"] = status;
        if (after.TryGetProperty("description", out var descEl))
        {
            updates["description"] = descEl.ValueKind == JsonValueKind.String ? descEl.GetString() : null;
        }
        if (after.TryGetProperty("search_metadata", out var metaEl))
        {
            updates["searchMetadata"] = metaEl.ValueKind == JsonValueKind.String ? metaEl.GetString() : null;
        }
        if (after.TryGetProperty("specifications", out var specsEl))
        {
            updates["specifications"] = ParseSpecifications(specsEl);
        }
        updates["updatedAt"] = DateTimeOffset.UtcNow;

        await indexManager.PartialUpdateProductAsync(productId, updates, cancellationToken);
    }

    private static async Task HandleChildChangeAsync(
        JsonElement before,
        JsonElement after,
        ElasticIndexManager indexManager,
        CatalogGrpc.CatalogClient catalogClient,
        SearchQueryEmbeddingService embeddingService,
        CancellationToken cancellationToken)
    {
        var source = after.ValueKind == JsonValueKind.Object ? after : before;
        var productId = GetString(source, "product_id");
        if (string.IsNullOrEmpty(productId))
        {
            return;
        }

        await SyncFullProductFromCatalogAsync(productId, indexManager, catalogClient, embeddingService, cancellationToken);
    }

    private static async Task SyncFullProductFromCatalogAsync(
        string productId,
        ElasticIndexManager indexManager,
        CatalogGrpc.CatalogClient catalogClient,
        SearchQueryEmbeddingService embeddingService,
        CancellationToken cancellationToken)
    {
        try
        {
            var proto = await catalogClient.GetProductSearchDocumentAsync(
                new GetProductSearchDocumentRequest { Id = productId },
                cancellationToken: cancellationToken);

            if (string.Equals(proto.Status, "DELETED", StringComparison.OrdinalIgnoreCase))
            {
                await indexManager.DeleteDocumentAsync(productId, cancellationToken);
                return;
            }

            var doc = ProductSearchDocument.FromGrpc(proto);
            doc.Embedding ??= await embeddingService.GetDocumentEmbeddingAsync(doc, cancellationToken);
            await indexManager.UpsertDocumentAsync(doc, cancellationToken);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            await indexManager.DeleteDocumentAsync(productId, cancellationToken);
        }
    }

    private static string? GetRawOrString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var prop))
        {
            return null;
        }

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Null => null,
            _ => prop.GetRawText()
        };
    }

    private async Task HandleStockItemChangeAsync(
        string op,
        JsonElement before,
        JsonElement after,
        ElasticIndexManager indexManager,
        CatalogGrpc.CatalogClient catalogClient,
        InventoryGrpc.InventoryClient inventoryClient,
        CancellationToken cancellationToken)
    {
        var source = op == "d" ? before : after;
        var variantId = GetString(source, "variant_id");
        if (string.IsNullOrEmpty(variantId))
        {
            return;
        }

        var variantIsInStock = op != "d" && IsAvailable(after);
        if (op == "u" && before.ValueKind == JsonValueKind.Object)
        {
            var wasInStock = IsAvailable(before);
            if (wasInStock == variantIsInStock)
            {
                // Skip Elastic write when stock count moves without flipping availability (e.g. 100 -> 99)
                return;
            }
        }

        try
        {
            var variant = await catalogClient.GetVariantByIdAsync(
                new GetVariantByIdRequest { Id = variantId },
                cancellationToken: cancellationToken);

            if (string.IsNullOrEmpty(variant.ProductId))
            {
                return;
            }

            // If this variant is in stock, the product is definitely in stock.
            // If it went out of stock, check sibling variants via Inventory gRPC before marking the whole product out of stock.
            var productInStock = variantIsInStock;
            if (!variantIsInStock)
            {
                var productDoc = await catalogClient.GetProductSearchDocumentAsync(
                    new GetProductSearchDocumentRequest { Id = variant.ProductId },
                    cancellationToken: cancellationToken);

                var siblingIds = productDoc.VariantIds.Where(id => !string.Equals(id, variantId, StringComparison.OrdinalIgnoreCase)).ToList();
                if (siblingIds.Count > 0)
                {
                    var req = new GetVariantAvailabilityRequest();
                    req.VariantIds.AddRange(siblingIds);
                    var availability = await inventoryClient.GetVariantAvailabilityAsync(req, cancellationToken: cancellationToken);
                    productInStock = availability.Quantities.Values.Any(q => q > 0);
                }
            }

            await indexManager.PartialUpdateProductAsync(
                variant.ProductId,
                new Dictionary<string, object?> { ["inStock"] = productInStock },
                cancellationToken);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            logger.LogDebug("Variant '{VariantId}' not found in Catalog while syncing stock flag.", variantId);
        }
    }

    private static bool IsAvailable(JsonElement stockRow)
    {
        if (stockRow.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var onHand = GetInt32(stockRow, "quantity_on_hand");
        var reserved = GetInt32(stockRow, "reserved_quantity");
        return (onHand - reserved) > 0;
    }

    private static int GetInt32(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
        {
            return 0;
        }

        return prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var value) ? value : 0;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var prop))
        {
            return null;
        }

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;
    }

    private static Dictionary<string, string>? ParseSpecifications(JsonElement specsElement)
    {
        if (specsElement.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var jsonText = specsElement.ValueKind == JsonValueKind.String
            ? specsElement.GetString()
            : specsElement.GetRawText();

        if (string.IsNullOrWhiteSpace(jsonText))
        {
            return null;
        }

        try
        {
            using var parsed = JsonDocument.Parse(jsonText);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in parsed.RootElement.EnumerateObject())
            {
                result[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString() ?? string.Empty
                    : prop.Value.GetRawText();
            }
            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

