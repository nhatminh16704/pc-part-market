using Pgvector;

namespace eShop.Catalog.API.Services;

public interface ICatalogAI
{
    /// <summary>Gets whether the AI embedding client is configured.</summary>
    bool IsEnabled { get; }

    /// <summary>Gets a cached embedding vector for the specified search text.</summary>
    ValueTask<Vector?> GetEmbeddingAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>Gets an embedding vector for the specified product.</summary>
    ValueTask<Vector?> GetEmbeddingAsync(Product item, CancellationToken cancellationToken = default);

    /// <summary>Gets embedding vectors for the specified products.</summary>
    ValueTask<IReadOnlyList<Vector>?> GetEmbeddingsAsync(IEnumerable<Product> items, CancellationToken cancellationToken = default);
}
