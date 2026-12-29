using System.Security.Cryptography;
using System.Text;
using eShop.AIService.Grpc;
using eShop.Search.API.Models;
using Grpc.Core;
using Microsoft.Extensions.Caching.Hybrid;

namespace eShop.Search.API.Services;

public sealed class SearchQueryEmbeddingService(
    EmbeddingService.EmbeddingServiceClient client,
    HybridCache cache,
    ILogger<SearchQueryEmbeddingService> logger)
{
    private const int EmbeddingDimensions = 1024;
    private static readonly TimeSpan GrpcTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BatchGrpcTimeout = TimeSpan.FromSeconds(60);
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        LocalCacheExpiration = TimeSpan.FromHours(1),
        Expiration = TimeSpan.FromHours(24)
    };

    public async ValueTask<float[]?> GetQueryEmbeddingAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        var normalized = string.Join(
            ' ',
            query.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
        var cacheKey = $"search:embed:bge-m3:{hash}";

        try
        {
            return await cache.GetOrCreateAsync(
                cacheKey,
                async ct =>
                {
                    var reply = await client.EmbedAsync(
                        new EmbedRequest { Text = normalized },
                        deadline: DateTime.UtcNow.Add(GrpcTimeout),
                        cancellationToken: ct);

                    if (reply.Vector.Count != EmbeddingDimensions)
                    {
                        throw new InvalidOperationException(
                            $"Expected {EmbeddingDimensions}-dim embedding, got {reply.Vector.Count}.");
                    }

                    return reply.Vector.ToArray();
                },
                CacheOptions,
                cancellationToken: cancellationToken);
        }
        catch (RpcException ex)
        {
            logger.LogWarning("Embedding gRPC failed ({StatusCode}); falling back to BM25.", ex.StatusCode);
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Embedding gRPC timed out after {Seconds}s; falling back to BM25.", GrpcTimeout.TotalSeconds);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Embedding generation failed; falling back to BM25.");
            return null;
        }
    }

    public async ValueTask<float[]?> GetDocumentEmbeddingAsync(
        ProductSearchDocument doc,
        CancellationToken cancellationToken = default)
    {
        var text = BuildDocumentText(doc);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            var reply = await client.EmbedAsync(
                new EmbedRequest { Text = text },
                deadline: DateTime.UtcNow.Add(GrpcTimeout),
                cancellationToken: cancellationToken);

            return reply.Vector.Count == EmbeddingDimensions ? reply.Vector.ToArray() : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Document embedding failed for product '{ProductId}'.", doc.Id);
            return null;
        }
    }

    public async ValueTask<IReadOnlyList<float[]?>> GetDocumentEmbeddingsAsync(
        IReadOnlyList<ProductSearchDocument> docs,
        CancellationToken cancellationToken = default)
    {
        if (docs.Count == 0)
        {
            return [];
        }

        try
        {
            var request = new EmbedBatchRequest();
            foreach (var doc in docs)
            {
                request.Texts.Add(BuildDocumentText(doc));
            }

            var reply = await client.EmbedBatchAsync(
                request,
                deadline: DateTime.UtcNow.Add(BatchGrpcTimeout),
                cancellationToken: cancellationToken);

            return reply.Embeddings
                .Select(e => e.Vector.Count == EmbeddingDimensions ? e.Vector.ToArray() : null)
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Batch document embedding failed for {Count} products.", docs.Count);
            return docs.Select(_ => (float[]?)null).ToList();
        }
    }

    public static string BuildDocumentText(ProductSearchDocument doc)
    {
        var sb = new StringBuilder();
        sb.Append("Sản phẩm: ").Append(doc.Name.Trim());

        if (!string.IsNullOrWhiteSpace(doc.CategoryName))
        {
            sb.Append('\n').Append("Danh mục: ").Append(doc.CategoryName.Trim());
        }

        if (!string.IsNullOrWhiteSpace(doc.BrandName) &&
            !string.Equals(doc.BrandName.Trim(), "Khác", StringComparison.OrdinalIgnoreCase))
        {
            sb.Append('\n').Append("Thương hiệu: ").Append(doc.BrandName.Trim());
        }

        if (doc.Specifications is { Count: > 0 })
        {
            var pairs = new List<string>(15);
            foreach (var (rawKey, rawVal) in doc.Specifications)
            {
                var val = rawVal?.Trim();
                if (string.IsNullOrEmpty(val) ||
                    val.Equals("đang cập nhật", StringComparison.OrdinalIgnoreCase) ||
                    val.Equals("n/a", StringComparison.OrdinalIgnoreCase) ||
                    val == "-")
                {
                    continue;
                }

                var key = rawKey.Trim().TrimEnd(':').Trim();
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }

                pairs.Add($"{key}: {val}");
                if (pairs.Count >= 15)
                {
                    break;
                }
            }

            if (pairs.Count > 0)
            {
                sb.Append('\n').Append("Thông số: ").Append(string.Join("; ", pairs));
            }
        }

        if (!string.IsNullOrWhiteSpace(doc.Description))
        {
            sb.Append('\n').Append("Mô tả: ").Append(doc.Description.Trim());
        }

        return sb.ToString();
    }
}
