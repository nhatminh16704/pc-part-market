using eShop.Catalog.API.Services;

namespace eShop.Catalog.API.Features.Products;

public static class ProductHybridSearch
{
    private const int DefaultCandidateLimit = 60;
    private const int Bm25RawLimit = 120;
    private const double RrfK = 60.0;

    public static async Task<IReadOnlyList<Guid>> SearchIdsAsync(
        CatalogContext context,
        ICatalogAI catalogAI,
        IQueryable<Product> filteredQuery,
        string searchText,
        CancellationToken cancellationToken = default)
    {
        var trimmed = searchText.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return [];
        }

        var allowedIds = (await filteredQuery.Select(p => p.Id).ToListAsync(cancellationToken)).ToHashSet();
        if (allowedIds.Count == 0)
        {
            return [];
        }

        // 1. BM25 (ParadeDB pg_search) Top-K index scan, then intersect with hard-filtered allowedIds
        var bm25RawIds = await context.Database
            .SqlQueryRaw<Guid>(
                """
                SELECT id AS "Value"
                FROM products
                WHERE name &&& ({0}::pdb.boost(4))
                   OR search_metadata &&& ({0}::pdb.boost(2.5))
                   OR name ||| ({0}::pdb.boost(2))
                   OR search_metadata ||| ({0}::pdb.boost(1.5))
                   OR description &&& {0}
                ORDER BY pdb.score(id) DESC
                LIMIT 120
                """,
                trimmed)
            .ToListAsync(cancellationToken);

        var bm25Ids = bm25RawIds
            .Where(allowedIds.Contains)
            .Take(DefaultCandidateLimit)
            .ToList();

        // 2. Trigram (pg_trgm) supplement when BM25 has few hits (catches typos / missing spaces like "logtech", "rtx4060")
        List<Guid> trigramIds = [];
        if (bm25Ids.Count < 15)
        {
            var allowedArray = allowedIds.ToArray();
            trigramIds = await context.Database
                .SqlQueryRaw<Guid>(
                    """
                    SELECT id AS "Value"
                    FROM products
                    WHERE id = ANY({0})
                      AND similarity(unaccent(lower(name)), unaccent(lower({1}))) >= 0.22
                    ORDER BY similarity(unaccent(lower(name)), unaccent(lower({1}))) DESC
                    LIMIT 40
                    """,
                    allowedArray,
                    trimmed)
                .ToListAsync(cancellationToken);
        }

        // 3. Vector search (pgvector + BAAI/bge-m3 via cached gRPC client; null if AIService is unavailable)
        // Cast explicitly to ::public.vector because ParadeDB pg_search also defines pdb.vector.
        List<Guid> vectorIds = [];
        var queryVector = await catalogAI.GetEmbeddingAsync(trimmed, cancellationToken);
        if (queryVector is not null)
        {
            var vectorLiteral = queryVector.ToString();
            var allowedArray = allowedIds.ToArray();
            var vectorHits = await context.Database
                .SqlQueryRaw<VectorHit>(
                    """
                    SELECT id AS "Id", (embedding <=> {0}::public.vector) AS "Distance"
                    FROM products
                    WHERE id = ANY({1})
                      AND embedding IS NOT NULL
                    ORDER BY embedding <=> {0}::public.vector
                    LIMIT 60
                    """,
                    vectorLiteral,
                    allowedArray)
                .ToListAsync(cancellationToken);

            var maxDistance = bm25Ids.Count > 0 || trigramIds.Count > 0 ? 0.65 : 0.72;
            vectorIds = vectorHits
                .Where(x => x.Distance <= maxDistance)
                .Select(x => x.Id)
                .ToList();
        }

        // 4. Reciprocal Rank Fusion (RRF)
        var scores = new Dictionary<Guid, double>();
        AddRrfScores(scores, bm25Ids, weight: 1.2);
        AddRrfScores(scores, trigramIds, weight: 0.8);
        AddRrfScores(scores, vectorIds, weight: 1.0);

        return scores
            .OrderByDescending(kv => kv.Value)
            .Select(kv => kv.Key)
            .ToList();
    }

    private static void AddRrfScores(Dictionary<Guid, double> scores, IReadOnlyList<Guid> rankedIds, double weight)
    {
        for (int i = 0; i < rankedIds.Count; i++)
        {
            var id = rankedIds[i];
            var contribution = weight / (RrfK + (i + 1));
            scores[id] = scores.TryGetValue(id, out var existing)
                ? existing + contribution
                : contribution;
        }
    }

    public static string BuildSearchMetadata(string? categoryName, string? brandName)
    {
        var parts = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(categoryName))
        {
            parts.Add(categoryName.Trim());
        }
        if (!string.IsNullOrWhiteSpace(brandName) &&
            !string.Equals(brandName.Trim(), "Khác", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add(brandName.Trim());
        }
        return string.Join(' ', parts);
    }

    private sealed record VectorHit(Guid Id, double Distance);
}

