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

        var product = await dbContext.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == productId, context.CancellationToken);

        if (product is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Product with ID {request.Id} not found"));
        }

        return MapToSearchDocumentResponse(product);
    }

    public override async Task<ProductSearchDocumentResponse> GetProductSearchDocumentBySeo(
        GetProductSearchDocumentBySeoRequest request,
        ServerCallContext context)
    {
        var normalizedSeo = request.SeoName?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalizedSeo))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "seo_name is required."));
        }

        var product = await dbContext.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.SeoName == normalizedSeo && p.Status != "DELETED", context.CancellationToken);

        if (product is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Product with seoName '{request.SeoName}' not found"));
        }

        return MapToSearchDocumentResponse(product);
    }

    public override async Task<ListProductSearchDocumentsResponse> ListProductSearchDocuments(
        ListProductSearchDocumentsRequest request,
        ServerCallContext context)
    {
        var pageSize = request.PageSize is > 0 and <= 500 ? request.PageSize : 100;
        var hasAfterId = Guid.TryParse(request.AfterId, out var afterId);

        var query = dbContext.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .AsQueryable();

        if (hasAfterId)
        {
            query = query.Where(p => p.Id.CompareTo(afterId) > 0);
        }

        var products = await query
            .OrderBy(p => p.Id)
            .Take(pageSize + 1)
            .ToListAsync(context.CancellationToken);

        var hasMore = products.Count > pageSize;
        if (hasMore)
        {
            products.RemoveAt(products.Count - 1);
        }

        var response = new ListProductSearchDocumentsResponse
        {
            HasMore = hasMore,
            NextAfterId = products.Count > 0 ? products[^1].Id.ToString() : string.Empty
        };
        response.Items.AddRange(products.Select(MapToSearchDocumentResponse));
        return response;
    }

    private static ProductSearchDocumentResponse MapToSearchDocumentResponse(Model.Product product)
    {
        var activeVariants = product.Variants
            .Where(v => v.Status != "DELETED")
            .OrderBy(v => v.Price)
            .ToList();

        var defaultVariant = activeVariants.FirstOrDefault();
        var mainImageUrl = product.Images
            .OrderByDescending(i => i.IsMain)
            .Select(i => i.ImageUrl)
            .FirstOrDefault();

        var response = new ProductSearchDocumentResponse
        {
            Id = product.Id.ToString(),
            Name = product.Name,
            SeoName = product.SeoName,
            Status = product.Status,
            BrandId = product.BrandId?.ToString() ?? string.Empty,
            BrandName = product.Brand?.Name ?? string.Empty,
            BrandSeoName = product.Brand?.SeoName ?? string.Empty,
            CategoryId = product.CategoryId.ToString(),
            CategoryName = product.Category?.Name ?? string.Empty,
            CategorySeoName = product.Category?.SeoName ?? string.Empty,
            MainImageUrl = mainImageUrl ?? string.Empty,
            DefaultVariantId = defaultVariant?.Id.ToString() ?? string.Empty,
            MinPrice = defaultVariant?.Price ?? 0,
            MaxPrice = activeVariants.Count > 0 ? activeVariants[^1].Price : 0,
            WarrantyMonths = defaultVariant?.WarrantyMonths ?? 0,
            GpuVendor = DetectGpuVendor(product.Name),
            Specifications = product.Specifications ?? string.Empty,
            SpecsNormalized = product.SpecsNormalized ?? string.Empty,
            Description = product.Description ?? string.Empty,
            SearchMetadata = product.SearchMetadata ?? string.Empty,
            CreatedAt = product.CreatedAt.ToUniversalTime().ToString("O"),
            UpdatedAt = (product.UpdatedAt ?? product.CreatedAt).ToUniversalTime().ToString("O")
        };

        response.Skus.AddRange(activeVariants
            .Select(v => v.Sku)
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        response.VariantIds.AddRange(activeVariants.Select(v => v.Id.ToString()));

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
}
