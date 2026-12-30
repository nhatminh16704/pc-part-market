using Microsoft.AspNetCore.Http.HttpResults;
using eShop.Catalog.API.Common;
using eShop.BuildingBlocks.Web.Rbac;

namespace eShop.Catalog.API.Features.Images;

public record AddProductImageRequest(string ImageUrl, bool IsMain = false);

public static class ImagesEndpoints
{
    public static IEndpointRouteBuilder MapImagesEndpoints(this IEndpointRouteBuilder app)
    {
        var adminApi = app.MapGroup("api/v1/admin/catalog")
            .RequireAuthorization(Permissions.ProductsWrite);

        adminApi.MapPost("/products/{productId:guid}/images", AddImageByUrl)
            .WithName("AddProductImageByUrl")
            .WithSummary("Add product image by URL")
            .WithTags("Images");

        adminApi.MapPut("/products/{productId:guid}/images/{imageId:guid}/main", SetMainImage)
            .WithName("SetMainProductImage")
            .WithSummary("Set main product image")
            .WithTags("Images");

        adminApi.MapDelete("/products/{productId:guid}/images/{imageId:guid}", DeleteProductImage)
            .WithName("DeleteProductImage")
            .WithSummary("Delete product image")
            .WithTags("Images");

        return app;
    }

    private static async Task InvalidateProductCache(
        ICacheInvalidator invalidator,
        Guid productId,
        CancellationToken cancellationToken)
    {
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductTag(productId), cancellationToken);
        await invalidator.EvictKeyAsync(CatalogCachePolicies.ProductKey(productId), cancellationToken);
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductsListTag, cancellationToken);
        await invalidator.EvictTagAsync(CatalogCachePolicies.ProductsSearchTag, cancellationToken);
    }

    public static async Task<Results<Created<ProductImage>, NotFound, ValidationProblem>> AddImageByUrl(
        CatalogContext context,
        ICacheInvalidator invalidator,
        Guid productId,
        AddProductImageRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ImageUrl))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                { nameof(request.ImageUrl), ["ImageUrl is required."] }
            });
        }

        var productExists = await context.Products.AnyAsync(
            p => p.Id == productId && p.Status != EntityStatus.Deleted,
            cancellationToken);
        if (!productExists)
        {
            return TypedResults.NotFound();
        }

        var trimmedUrl = request.ImageUrl.Trim();
        if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var parsedUri)
            || (parsedUri.Scheme != Uri.UriSchemeHttp && parsedUri.Scheme != Uri.UriSchemeHttps))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                { nameof(request.ImageUrl), ["ImageUrl must be a valid HTTP or HTTPS URL."] }
            });
        }

        var duplicate = await context.ProductImages.AnyAsync(
            pi => pi.ProductId == productId && pi.ImageUrl == trimmedUrl,
            cancellationToken);
        if (duplicate)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                { nameof(request.ImageUrl), ["Image URL already exists for this product."] }
            });
        }

        var hasAnyImage = await context.ProductImages.AnyAsync(pi => pi.ProductId == productId, cancellationToken);
        var shouldBeMain = request.IsMain || !hasAnyImage;

        if (shouldBeMain)
        {
            await context.ProductImages
                .Where(pi => pi.ProductId == productId && pi.IsMain)
                .ExecuteUpdateAsync(s => s.SetProperty(pi => pi.IsMain, false), cancellationToken);
        }

        var image = new ProductImage
        {
            Id = Guid.CreateVersion7(),
            ProductId = productId,
            ImageUrl = trimmedUrl,
            IsMain = shouldBeMain,
            CreatedAt = DateTime.UtcNow
        };

        context.ProductImages.Add(image);
        await context.SaveChangesAsync(cancellationToken);
        await InvalidateProductCache(invalidator, productId, cancellationToken);

        return TypedResults.Created($"/api/v1/catalog/products/{productId}/images/{image.Id}", image);
    }

    public static async Task<Results<NoContent, NotFound>> SetMainImage(
        CatalogContext context,
        ICacheInvalidator invalidator,
        Guid productId,
        Guid imageId,
        CancellationToken cancellationToken)
    {
        var image = await context.ProductImages.SingleOrDefaultAsync(
            pi => pi.Id == imageId && pi.ProductId == productId,
            cancellationToken);
        if (image is null)
        {
            return TypedResults.NotFound();
        }

        if (!image.IsMain)
        {
            await context.ProductImages
                .Where(pi => pi.ProductId == productId && pi.IsMain)
                .ExecuteUpdateAsync(s => s.SetProperty(pi => pi.IsMain, false), cancellationToken);

            image.IsMain = true;
            await context.SaveChangesAsync(cancellationToken);
            await InvalidateProductCache(invalidator, productId, cancellationToken);
        }

        return TypedResults.NoContent();
    }

    public static async Task<Results<NoContent, NotFound>> DeleteProductImage(
        CatalogContext context,
        ICacheInvalidator invalidator,
        Guid productId,
        Guid imageId,
        CancellationToken cancellationToken)
    {
        var image = await context.ProductImages.SingleOrDefaultAsync(
            pi => pi.Id == imageId && pi.ProductId == productId,
            cancellationToken);
        if (image is null)
        {
            return TypedResults.NotFound();
        }

        var wasMain = image.IsMain;
        context.ProductImages.Remove(image);
        await context.SaveChangesAsync(cancellationToken);

        if (wasMain)
        {
            var nextImage = await context.ProductImages
                .Where(pi => pi.ProductId == productId)
                .OrderBy(pi => pi.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (nextImage is not null)
            {
                nextImage.IsMain = true;
                await context.SaveChangesAsync(cancellationToken);
            }
        }

        await InvalidateProductCache(invalidator, productId, cancellationToken);
        return TypedResults.NoContent();
    }
}
