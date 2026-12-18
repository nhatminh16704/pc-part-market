using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using eShop.AIService.Grpc;
using Grpc.Core;
using Microsoft.Extensions.Caching.Hybrid;
using Pgvector;

namespace eShop.Catalog.API.Services;

public sealed class CatalogAI : ICatalogAI
{
    private const int EmbeddingDimensions = 1024;
    private static readonly TimeSpan GrpcTimeout = TimeSpan.FromSeconds(3);
    private static readonly HybridCacheEntryOptions QueryCacheOptions = new()
    {
        LocalCacheExpiration = TimeSpan.FromHours(1),
        Expiration = TimeSpan.FromHours(24)
    };

    private readonly EmbeddingService.EmbeddingServiceClient? _client;
    private readonly HybridCache _cache;
    private readonly ILogger<CatalogAI> _logger;

    public CatalogAI(
        HybridCache cache,
        ILogger<CatalogAI> logger,
        EmbeddingService.EmbeddingServiceClient? client = null)
    {
        _client = client;
        _cache = cache;
        _logger = logger;
    }

    public bool IsEnabled => _client is not null;

    public async ValueTask<Vector?> GetEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        if (_client is null || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var normalized = NormalizeQuery(text);
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        var cacheKey = $"embed:bge-m3:{ComputeSha256Hex(normalized)}";

        try
        {
            var floats = await _cache.GetOrCreateAsync(
                cacheKey,
                async ct =>
                {
                    long timestamp = Stopwatch.GetTimestamp();
                    var reply = await _client.EmbedAsync(
                        new EmbedRequest { Text = normalized },
                        deadline: DateTime.UtcNow.Add(GrpcTimeout),
                        cancellationToken: ct);

                    if (reply.Vector.Count != EmbeddingDimensions)
                    {
                        throw new InvalidOperationException(
                            $"Expected {EmbeddingDimensions}-dim embedding, got {reply.Vector.Count}.");
                    }

                    if (_logger.IsEnabled(LogLevel.Debug))
                    {
                        _logger.LogDebug(
                            "Generated embedding via gRPC in {ElapsedMs:F1}ms",
                            Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds);
                    }

                    return reply.Vector.ToArray();
                },
                QueryCacheOptions,
                cancellationToken: cancellationToken);

            return new Vector(floats);
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "Embedding gRPC call failed ({StatusCode}); falling back to keyword search.", ex.StatusCode);
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Embedding gRPC call timed out after {TimeoutSeconds}s; falling back to keyword search.", GrpcTimeout.TotalSeconds);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Embedding generation failed; falling back to keyword search.");
            return null;
        }
    }

    public ValueTask<Vector?> GetEmbeddingAsync(Product item, CancellationToken cancellationToken = default)
    {
        if (_client is null)
        {
            return ValueTask.FromResult<Vector?>(null);
        }

        return GetEmbeddingRawAsync(ProductToString(item), cancellationToken);
    }

    public async ValueTask<IReadOnlyList<Vector>?> GetEmbeddingsAsync(IEnumerable<Product> items, CancellationToken cancellationToken = default)
    {
        if (_client is null)
        {
            return null;
        }

        var texts = items.Select(ProductToString).ToList();
        if (texts.Count == 0)
        {
            return [];
        }

        try
        {
            var request = new EmbedBatchRequest();
            request.Texts.AddRange(texts);
            var reply = await _client.EmbedBatchAsync(
                request,
                deadline: DateTime.UtcNow.AddSeconds(30),
                cancellationToken: cancellationToken);

            return reply.Embeddings.Select(e => new Vector(e.Vector.ToArray())).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Batch embedding gRPC call failed.");
            return null;
        }
    }

    private async ValueTask<Vector?> GetEmbeddingRawAsync(string text, CancellationToken cancellationToken)
    {
        if (_client is null || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            var reply = await _client.EmbedAsync(
                new EmbedRequest { Text = text },
                deadline: DateTime.UtcNow.Add(GrpcTimeout),
                cancellationToken: cancellationToken);

            return reply.Vector.Count == EmbeddingDimensions
                ? new Vector(reply.Vector.ToArray())
                : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Product embedding gRPC call failed.");
            return null;
        }
    }

    private static string NormalizeQuery(string text)
    {
        var parts = text.Trim().ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts);
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ProductToString(Product item)
    {
        var sb = new StringBuilder();
        sb.Append("Sản phẩm: ").Append(item.Name.Trim());

        if (!string.IsNullOrWhiteSpace(item.Category?.Name))
        {
            sb.Append('\n').Append("Danh mục: ").Append(item.Category.Name.Trim());
        }

        if (!string.IsNullOrWhiteSpace(item.Brand?.Name) &&
            !string.Equals(item.Brand.Name.Trim(), "Khác", StringComparison.OrdinalIgnoreCase))
        {
            sb.Append('\n').Append("Thương hiệu: ").Append(item.Brand.Name.Trim());
        }

        var specsText = FormatSpecifications(item.Specifications);
        if (!string.IsNullOrEmpty(specsText))
        {
            sb.Append('\n').Append("Thông số: ").Append(specsText);
        }

        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            sb.Append('\n').Append("Mô tả: ").Append(item.Description.Trim());
        }

        return sb.ToString();
    }

    private static string FormatSpecifications(string? specsJson)
    {
        if (string.IsNullOrWhiteSpace(specsJson))
        {
            return string.Empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(specsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return string.Empty;
            }

            var pairs = new List<string>(15);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                {
                    continue;
                }

                var val = prop.Value.ToString().Trim();
                if (string.IsNullOrEmpty(val) ||
                    val.Equals("đang cập nhật", StringComparison.OrdinalIgnoreCase) ||
                    val.Equals("n/a", StringComparison.OrdinalIgnoreCase) ||
                    val == "-")
                {
                    continue;
                }

                var key = prop.Name.Trim().TrimEnd(':').Trim();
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

            return string.Join("; ", pairs);
        }
        catch
        {
            return string.Empty;
        }
    }
}
