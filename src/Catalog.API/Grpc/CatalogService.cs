using eShop.Catalog.API.Infrastructure;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;

namespace eShop.Catalog.API.Grpc;

public class CatalogService(CatalogContext dbContext) : Catalog.CatalogBase
{
    public override async Task<CatalogVariantResponse> GetVariantById(GetVariantByIdRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out var variantId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid Variant ID: {request.Id}"));
        }

        var variant = await dbContext.ProductVariants
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == variantId, context.CancellationToken);

        if (variant == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Variant with ID {request.Id} not found"));
        }

        return new CatalogVariantResponse
        {
            Id = variant.Id.ToString(),
            ProductId = variant.ProductId.ToString(),
            Price = variant.Price,
            Sku = variant.Sku ?? string.Empty,
            Model = variant.Model ?? string.Empty,
            ImageUrl = variant.ImageUrl ?? string.Empty
        };
    }

    public override async Task<CatalogProductResponse> GetProductById(GetProductByIdRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out var productId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid Product ID: {request.Id}"));
        }

        var product = await dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == productId, context.CancellationToken);

        if (product == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Product with ID {request.Id} not found"));
        }

        return new CatalogProductResponse
        {
            Id = product.Id.ToString(),
            Name = product.Name ?? string.Empty,
            Description = product.Description ?? string.Empty
        };
    }

    public override async Task<GetVariantsByIdsResponse> GetVariantsByIds(
        GetVariantsByIdsRequest request,
        ServerCallContext context)
    {
        var ids = request.Ids
            .Select(id => Guid.TryParse(id, out var parsed) ? parsed : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var response = new GetVariantsByIdsResponse();
        if (ids.Count == 0)
        {
            return response;
        }

        var variants = await dbContext.ProductVariants
            .AsNoTracking()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new
            {
                v.Id,
                v.ProductId,
                v.Sku,
                ProductName = v.Product.Name,
                ImageUrl = v.ImageUrl
                    ?? v.Product.Images.Where(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault()
                    ?? v.Product.Images.Select(i => i.ImageUrl).FirstOrDefault()
            })
            .ToListAsync(context.CancellationToken);

        foreach (var v in variants)
        {
            response.Items.Add(new CatalogVariantSummary
            {
                Id = v.Id.ToString(),
                ProductId = v.ProductId.ToString(),
                Sku = v.Sku ?? string.Empty,
                ProductName = v.ProductName ?? string.Empty,
                ImageUrl = v.ImageUrl ?? string.Empty
            });
        }

        return response;
    }

    public override async Task<SearchVariantIdsResponse> SearchVariantIds(
        SearchVariantIdsRequest request,
        ServerCallContext context)
    {
        var query = dbContext.ProductVariants
            .AsNoTracking()
            .Where(v => v.Status != "DELETED" && v.Product.Status != "DELETED");

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var pattern = $"%{request.Query.Trim()}%";
            query = query.Where(v =>
                EF.Functions.ILike(v.Sku, pattern) ||
                EF.Functions.ILike(v.Product.Name, pattern));
        }

        if (Guid.TryParse(request.CategoryId, out var categoryId))
        {
            query = query.Where(v => v.Product.CategoryId == categoryId);
        }

        if (Guid.TryParse(request.BrandId, out var brandId))
        {
            query = query.Where(v => v.Product.BrandId == brandId);
        }

        var ids = await query
            .Select(v => v.Id.ToString())
            .ToListAsync(context.CancellationToken);

        var response = new SearchVariantIdsResponse();
        response.Ids.AddRange(ids);
        return response;
    }

    public override async Task<ProductSearchDocumentResponse> GetProductSearchDocument(
        GetProductSearchDocumentRequest request,
        ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out var productId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid Product ID: {request.Id}"));
        }

        var doc = await BuildSearchDocumentQuery()
            .Where(p => p.Id == productId)
            .FirstOrDefaultAsync(context.CancellationToken);

        if (doc is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Product with ID {request.Id} not found"));
        }

        return MapToSearchDocumentResponse(doc);
    }

    public override async Task<ListProductSearchDocumentsResponse> ListProductSearchDocuments(
        ListProductSearchDocumentsRequest request,
        ServerCallContext context)
    {
        var pageSize = request.PageSize is > 0 and <= 500 ? request.PageSize : 100;
        var hasAfterId = Guid.TryParse(request.AfterId, out var afterId);

        var query = BuildSearchDocumentQuery();
        if (hasAfterId)
        {
            query = query.Where(p => p.Id.CompareTo(afterId) > 0);
        }

        var docs = await query
            .OrderBy(p => p.Id)
            .Take(pageSize + 1)
            .ToListAsync(context.CancellationToken);

        var hasMore = docs.Count > pageSize;
        if (hasMore)
        {
            docs.RemoveAt(docs.Count - 1);
        }

        var response = new ListProductSearchDocumentsResponse
        {
            HasMore = hasMore,
            NextAfterId = docs.Count > 0 ? docs[^1].Id.ToString() : string.Empty
        };
        response.Items.AddRange(docs.Select(MapToSearchDocumentResponse));
        return response;
    }

    private IQueryable<ProductSearchProjection> BuildSearchDocumentQuery() =>
        dbContext.Products
            .AsNoTracking()
            .Select(p => new ProductSearchProjection(
                p.Id,
                p.Name,
                p.SeoName,
                p.Status,
                p.BrandId,
                p.Brand != null ? p.Brand.Name : null,
                p.Brand != null ? p.Brand.SeoName : null,
                p.CategoryId,
                p.Category.Name,
                p.Category.SeoName,
                p.Images.OrderByDescending(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault(),
                p.Variants.Where(v => v.Status != "DELETED").OrderBy(v => v.Price).Select(v => (Guid?)v.Id).FirstOrDefault(),
                p.Variants.Where(v => v.Status != "DELETED").Select(v => v.Sku).ToList(),
                p.Variants.Where(v => v.Status != "DELETED").Min(v => (long?)v.Price) ?? 0,
                p.Variants.Where(v => v.Status != "DELETED").Max(v => (long?)v.Price) ?? 0,
                p.Variants.Where(v => v.Status != "DELETED").OrderBy(v => v.Price).Select(v => (int?)v.WarrantyMonths).FirstOrDefault() ?? 0,
                p.Specifications,
                p.Description,
                p.SearchMetadata,
                p.Embedding,
                p.CreatedAt,
                p.UpdatedAt));

    private static ProductSearchDocumentResponse MapToSearchDocumentResponse(ProductSearchProjection doc)
    {
        var response = new ProductSearchDocumentResponse
        {
            Id = doc.Id.ToString(),
            Name = doc.Name,
            SeoName = doc.SeoName,
            Status = doc.Status,
            BrandId = doc.BrandId?.ToString() ?? string.Empty,
            BrandName = doc.BrandName ?? string.Empty,
            BrandSeoName = doc.BrandSeoName ?? string.Empty,
            CategoryId = doc.CategoryId.ToString(),
            CategoryName = doc.CategoryName,
            CategorySeoName = doc.CategorySeoName,
            MainImageUrl = doc.MainImageUrl ?? string.Empty,
            DefaultVariantId = doc.DefaultVariantId?.ToString() ?? string.Empty,
            MinPrice = doc.MinPrice,
            MaxPrice = doc.MaxPrice,
            WarrantyMonths = doc.WarrantyMonths,
            GpuVendor = DetectGpuVendor(doc.Name),
            Specifications = doc.Specifications ?? string.Empty,
            Description = doc.Description ?? string.Empty,
            SearchMetadata = doc.SearchMetadata ?? string.Empty,
            CreatedAt = doc.CreatedAt.ToUniversalTime().ToString("O"),
            UpdatedAt = (doc.UpdatedAt ?? doc.CreatedAt).ToUniversalTime().ToString("O")
        };

        response.Skus.AddRange(doc.Skus.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (doc.Embedding is not null)
        {
            response.Embedding.AddRange(doc.Embedding.ToArray());
        }

        return response;
    }

    private static string DetectGpuVendor(string productName)
    {
        if (productName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("GT ", StringComparison.OrdinalIgnoreCase))
        {
            return "nvidia";
        }

        if (productName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("RX ", StringComparison.OrdinalIgnoreCase))
        {
            return "amd";
        }

        if (productName.Contains("Intel", StringComparison.OrdinalIgnoreCase) ||
            productName.Contains("Arc ", StringComparison.OrdinalIgnoreCase))
        {
            return "intel";
        }

        return string.Empty;
    }

    private sealed record ProductSearchProjection(
        Guid Id,
        string Name,
        string SeoName,
        string Status,
        Guid? BrandId,
        string? BrandName,
        string? BrandSeoName,
        Guid CategoryId,
        string CategoryName,
        string CategorySeoName,
        string? MainImageUrl,
        Guid? DefaultVariantId,
        List<string> Skus,
        long MinPrice,
        long MaxPrice,
        int WarrantyMonths,
        string? Specifications,
        string? Description,
        string? SearchMetadata,
        Pgvector.Vector? Embedding,
        DateTime CreatedAt,
        DateTime? UpdatedAt);
}
