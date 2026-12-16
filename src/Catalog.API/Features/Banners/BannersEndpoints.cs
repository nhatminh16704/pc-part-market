using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using eShop.BuildingBlocks.Web.Rbac;
using eShop.BuildingBlocks.Web.Validation;
using eShop.Catalog.API.Common;

namespace eShop.Catalog.API.Features.Banners;

public class SaveBannerRequest
{
    public string Title { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string? MobileImageUrl { get; set; }
    public string? TargetUrl { get; set; }
    public string Placement { get; set; } = "HERO";
    public int DisplayOrder { get; set; }
    public string? Status { get; set; } = EntityStatus.Active;
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
}

public class SaveBannerValidator : AbstractValidator<SaveBannerRequest>
{
    public SaveBannerValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Banner title is required.")
            .MaximumLength(255).WithMessage("Banner title cannot exceed 255 characters.");

        RuleFor(x => x.ImageUrl)
            .NotEmpty().WithMessage("Banner imageUrl is required.")
            .MaximumLength(2048).WithMessage("Banner imageUrl cannot exceed 2048 characters.");

        RuleFor(x => x.Placement)
            .NotEmpty().WithMessage("Banner placement is required.")
            .MaximumLength(50);

        When(x => x.StartAt.HasValue && x.EndAt.HasValue, () =>
        {
            RuleFor(x => x.EndAt!.Value)
                .GreaterThanOrEqualTo(x => x.StartAt!.Value)
                .WithMessage("EndAt must be greater than or equal to StartAt.");
        });
    }
}

public static class BannersEndpoints
{
    public static IEndpointRouteBuilder MapBannersEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("api/v1/catalog").WithValidation();

        api.MapGet("/banners", GetPublicBanners)
            .WithName("ListPublicBanners")
            .WithSummary("List active storefront banners")
            .WithTags("Banners");

        var adminApi = app.MapGroup("api/v1/admin/catalog").WithValidation();

        adminApi.MapGet("/banners", GetAdminBanners)
            .RequireAuthorization(Permissions.ProductsRead)
            .WithName("ListAdminBanners")
            .WithSummary("List all banners for admin")
            .WithTags("Banners");

        adminApi.MapPost("/banners", CreateBanner)
            .RequireAuthorization(Permissions.ProductsWrite)
            .WithName("CreateBanner")
            .WithSummary("Create a new banner")
            .WithTags("Banners");

        adminApi.MapPut("/banners/{id:guid}", UpdateBanner)
            .RequireAuthorization(Permissions.ProductsWrite)
            .WithName("UpdateBanner")
            .WithSummary("Update an existing banner")
            .WithTags("Banners");

        adminApi.MapDelete("/banners/{id:guid}", DeleteBanner)
            .RequireAuthorization(Permissions.ProductsDelete)
            .WithName("DeleteBanner")
            .WithSummary("Delete a banner")
            .WithTags("Banners");

        return app;
    }

    public static async Task<Ok<List<Banner>>> GetPublicBanners(
        CatalogContext context,
        HybridCache cache,
        string? placement,
        CancellationToken cancellationToken)
    {
        var normalizedPlacement = string.IsNullOrWhiteSpace(placement)
            ? "HERO"
            : placement.Trim().ToUpperInvariant();

        var banners = await cache.GetOrCreateAsync(
            CatalogCachePolicies.BannersKey(normalizedPlacement),
            async cancel =>
            {
                var now = DateTime.UtcNow;
                return await context.Banners
                    .AsNoTracking()
                    .Where(b =>
                        b.Status == EntityStatus.Active &&
                        b.Placement == normalizedPlacement &&
                        (!b.StartAt.HasValue || b.StartAt <= now) &&
                        (!b.EndAt.HasValue || b.EndAt >= now))
                    .OrderBy(b => b.DisplayOrder)
                    .ThenByDescending(b => b.CreatedAt)
                    .ToListAsync(cancel);
            },
            options: CatalogCachePolicies.StaticMetadata,
            tags: [CatalogCachePolicies.BannersTag],
            cancellationToken: cancellationToken);

        return TypedResults.Ok(banners);
    }

    public static async Task<Ok<List<Banner>>> GetAdminBanners(
        CatalogContext context,
        CancellationToken cancellationToken)
    {
        var banners = await context.Banners
            .AsNoTracking()
            .Where(b => b.Status != EntityStatus.Deleted)
            .OrderBy(b => b.Placement)
            .ThenBy(b => b.DisplayOrder)
            .ThenByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(banners);
    }

    public static async Task<Created<Banner>> CreateBanner(
        CatalogContext context,
        HybridCache cache,
        SaveBannerRequest request,
        CancellationToken cancellationToken)
    {
        var banner = new Banner
        {
            Title = request.Title.Trim(),
            ImageUrl = request.ImageUrl.Trim(),
            MobileImageUrl = string.IsNullOrWhiteSpace(request.MobileImageUrl) ? null : request.MobileImageUrl.Trim(),
            TargetUrl = string.IsNullOrWhiteSpace(request.TargetUrl) ? null : request.TargetUrl.Trim(),
            Placement = string.IsNullOrWhiteSpace(request.Placement) ? "HERO" : request.Placement.Trim().ToUpperInvariant(),
            DisplayOrder = request.DisplayOrder,
            Status = string.IsNullOrWhiteSpace(request.Status) ? EntityStatus.Active : request.Status.Trim().ToUpperInvariant(),
            StartAt = request.StartAt,
            EndAt = request.EndAt,
        };

        context.Banners.Add(banner);
        await context.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CatalogCachePolicies.BannersTag, cancellationToken);

        return TypedResults.Created($"/api/v1/catalog/banners/{banner.Id}", banner);
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> UpdateBanner(
        CatalogContext context,
        HybridCache cache,
        Guid id,
        SaveBannerRequest request,
        CancellationToken cancellationToken)
    {
        var banner = await context.Banners
            .SingleOrDefaultAsync(b => b.Id == id && b.Status != EntityStatus.Deleted, cancellationToken);

        if (banner is null)
        {
            return TypedResults.Problem($"Banner with id '{id}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        banner.Title = request.Title.Trim();
        banner.ImageUrl = request.ImageUrl.Trim();
        banner.MobileImageUrl = string.IsNullOrWhiteSpace(request.MobileImageUrl) ? null : request.MobileImageUrl.Trim();
        banner.TargetUrl = string.IsNullOrWhiteSpace(request.TargetUrl) ? null : request.TargetUrl.Trim();
        banner.Placement = string.IsNullOrWhiteSpace(request.Placement) ? "HERO" : request.Placement.Trim().ToUpperInvariant();
        banner.DisplayOrder = request.DisplayOrder;
        banner.Status = string.IsNullOrWhiteSpace(request.Status) ? banner.Status : request.Status.Trim().ToUpperInvariant();
        banner.StartAt = request.StartAt;
        banner.EndAt = request.EndAt;
        banner.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CatalogCachePolicies.BannersTag, cancellationToken);

        return TypedResults.NoContent();
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> DeleteBanner(
        CatalogContext context,
        HybridCache cache,
        Guid id,
        CancellationToken cancellationToken)
    {
        var banner = await context.Banners
            .SingleOrDefaultAsync(b => b.Id == id && b.Status != EntityStatus.Deleted, cancellationToken);

        if (banner is null)
        {
            return TypedResults.Problem($"Banner with id '{id}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        banner.Status = EntityStatus.Deleted;
        banner.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CatalogCachePolicies.BannersTag, cancellationToken);

        return TypedResults.NoContent();
    }
}
