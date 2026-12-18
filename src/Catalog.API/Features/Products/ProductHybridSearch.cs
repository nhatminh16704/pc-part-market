using System.Globalization;
using System.Text;
using eShop.Catalog.API.Services;

namespace eShop.Catalog.API.Features.Products;

public static class ProductHybridSearch
{
    private const int DefaultCandidateLimit = 60;
    private const double RrfK = 60.0;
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

        var allowedProducts = await filteredQuery
            .Select(p => new { p.Id, CategorySeo = p.Category.SeoName })
            .ToListAsync(cancellationToken);

        if (allowedProducts.Count == 0)
        {
            return [];
        }

        var allowedIds = allowedProducts.Select(p => p.Id).ToHashSet();
        var categoryById = allowedProducts.ToDictionary(p => p.Id, p => p.CategorySeo);
        var intentCategorySeo = DetectCategoryIntent(trimmed);

        // 1. Strict BM25 (all tokens must match inside name, search_metadata, or description)
        var bm25StrictRawIds = await context.Database
            .SqlQueryRaw<Guid>(
                """
                SELECT id AS "Value"
                FROM products
                WHERE name &&& ({0}::pdb.boost(4))
                   OR search_metadata &&& ({0}::pdb.boost(2.5))
                   OR description &&& {0}
                ORDER BY pdb.score(id) DESC
                LIMIT 120
                """,
                trimmed)
            .ToListAsync(cancellationToken);

        var bm25StrictIds = bm25StrictRawIds
            .Where(allowedIds.Contains)
            .Take(DefaultCandidateLimit)
            .ToList();

        // 1b. Relaxed BM25 (OR tokens) only as fallback when strict BM25 returns few matches
        List<Guid> bm25RelaxedIds = [];
        if (bm25StrictIds.Count < 10)
        {
            var bm25RelaxedRawIds = await context.Database
                .SqlQueryRaw<Guid>(
                    """
                    SELECT id AS "Value"
                    FROM products
                    WHERE name ||| ({0}::pdb.boost(2))
                       OR search_metadata ||| ({0}::pdb.boost(1.5))
                    ORDER BY pdb.score(id) DESC
                    LIMIT 60
                    """,
                    trimmed)
                .ToListAsync(cancellationToken);

            var strictSet = bm25StrictIds.ToHashSet();
            bm25RelaxedIds = bm25RelaxedRawIds
                .Where(id => allowedIds.Contains(id) && !strictSet.Contains(id))
                .Take(DefaultCandidateLimit)
                .ToList();
        }

        // 2. Trigram (pg_trgm) supplement when strict BM25 has few hits (catches typos like "logtech", "rtx4060")
        List<Guid> trigramIds = [];
        if (bm25StrictIds.Count < 15)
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

            var maxDistance = bm25StrictIds.Count > 0 || trigramIds.Count > 0 ? 0.65 : 0.72;
            vectorIds = vectorHits
                .Where(x => x.Distance <= maxDistance)
                .Select(x => x.Id)
                .ToList();
        }

        // 4. Reciprocal Rank Fusion (RRF) + Category Intent Bonus
        var scores = new Dictionary<Guid, double>();
        AddRrfScores(scores, bm25StrictIds, weight: 1.5);
        AddRrfScores(scores, bm25RelaxedIds, weight: 0.4);
        AddRrfScores(scores, trigramIds, weight: 0.8);
        AddRrfScores(scores, vectorIds, weight: 1.0);

        if (intentCategorySeo is not null)
        {
            foreach (var id in scores.Keys.ToList())
            {
                if (categoryById.TryGetValue(id, out var seo) &&
                    string.Equals(seo, intentCategorySeo, StringComparison.OrdinalIgnoreCase))
                {
                    scores[id] += CategoryIntentBonus;
                }
            }
        }

        return scores
            .OrderByDescending(kv => kv.Value)
            .Select(kv => kv.Key)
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
