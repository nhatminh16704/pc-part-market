using System.Security.Cryptography;
using System.Text;
using eShop.AIService.Grpc;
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
}

