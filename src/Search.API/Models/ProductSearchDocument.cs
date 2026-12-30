using System.Text.Json;
using System.Text.Json.Serialization;
using eShop.Catalog.API.Grpc;

namespace eShop.Search.API.Models;

public sealed class ProductSearchDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("seoName")]
    public string SeoName { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = "ACTIVE";

    [JsonPropertyName("brandId")]
    public string? BrandId { get; set; }

    [JsonPropertyName("brandName")]
    public string? BrandName { get; set; }

    [JsonPropertyName("brandSeoName")]
    public string? BrandSeoName { get; set; }

    [JsonPropertyName("categoryId")]
    public string CategoryId { get; set; } = string.Empty;

    [JsonPropertyName("categoryName")]
    public string CategoryName { get; set; } = string.Empty;

    [JsonPropertyName("categorySeoName")]
    public string CategorySeoName { get; set; } = string.Empty;

    [JsonPropertyName("mainImageUrl")]
    public string? MainImageUrl { get; set; }

    [JsonPropertyName("defaultVariantId")]
    public string? DefaultVariantId { get; set; }

    [JsonPropertyName("skus")]
    public List<string> Skus { get; set; } = [];

    [JsonPropertyName("minPrice")]
    public long MinPrice { get; set; }

    [JsonPropertyName("maxPrice")]
    public long MaxPrice { get; set; }

    [JsonPropertyName("warrantyMonths")]
    public int WarrantyMonths { get; set; }

    [JsonPropertyName("inStock")]
    public bool InStock { get; set; } = true;

    [JsonPropertyName("gpuVendor")]
    public string? GpuVendor { get; set; }

    [JsonPropertyName("specifications")]
    public Dictionary<string, string>? Specifications { get; set; }

    [JsonPropertyName("specsNormalized")]
    public Dictionary<string, object>? SpecsNormalized { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("searchMetadata")]
    public string? SearchMetadata { get; set; }

    [JsonPropertyName("embedding")]
    public float[]? Embedding { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; set; }

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; set; }

    public static ProductSearchDocument FromGrpc(ProductSearchDocumentResponse proto)
    {
        Dictionary<string, string>? specs = null;
        if (!string.IsNullOrWhiteSpace(proto.Specifications))
        {
            try
            {
                using var doc = JsonDocument.Parse(proto.Specifications);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    specs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        specs[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                            ? prop.Value.GetString() ?? string.Empty
                            : prop.Value.GetRawText();
                    }
                }
            }
            catch (JsonException)
            {
                specs = null;
            }
        }

        return new ProductSearchDocument
        {
            Id = proto.Id,
            Name = proto.Name,
            SeoName = proto.SeoName,
            Status = proto.Status,
            BrandId = string.IsNullOrWhiteSpace(proto.BrandId) ? null : proto.BrandId,
            BrandName = string.IsNullOrWhiteSpace(proto.BrandName) ? null : proto.BrandName,
            BrandSeoName = string.IsNullOrWhiteSpace(proto.BrandSeoName) ? null : proto.BrandSeoName,
            CategoryId = proto.CategoryId,
            CategoryName = proto.CategoryName,
            CategorySeoName = proto.CategorySeoName,
            MainImageUrl = string.IsNullOrWhiteSpace(proto.MainImageUrl) ? null : proto.MainImageUrl,
            DefaultVariantId = string.IsNullOrWhiteSpace(proto.DefaultVariantId) ? null : proto.DefaultVariantId,
            Skus = [.. proto.Skus],
            MinPrice = proto.MinPrice,
            MaxPrice = proto.MaxPrice,
            WarrantyMonths = proto.WarrantyMonths,
            GpuVendor = string.IsNullOrWhiteSpace(proto.GpuVendor) ? null : proto.GpuVendor,
            Specifications = specs,
            SpecsNormalized = ParseNormalizedSpecs(proto.SpecsNormalized),
            Description = string.IsNullOrWhiteSpace(proto.Description) ? null : proto.Description,
            SearchMetadata = string.IsNullOrWhiteSpace(proto.SearchMetadata) ? null : proto.SearchMetadata,
            CreatedAt = DateTimeOffset.TryParse(proto.CreatedAt, out var created) ? created : DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.TryParse(proto.UpdatedAt, out var updated) ? updated : DateTimeOffset.UtcNow
        };
    }

    public static Dictionary<string, object>? ParseNormalizedSpecs(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                object? val = prop.Value.ValueKind switch
                {
                    JsonValueKind.Number => prop.Value.TryGetInt64(out var l) ? l : prop.Value.GetDouble(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.String => prop.Value.GetString(),
                    _ => null
                };

                if (val is not null)
                {
                    result[prop.Name] = val;
                }
            }

            return result.Count > 0 ? result : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

