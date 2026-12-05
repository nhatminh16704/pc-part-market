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
}
