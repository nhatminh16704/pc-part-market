using eShop.BuildingBlocks.Web.Validation;

namespace eShop.Catalog.API.Features.Variants;

public static class VariantsEndpoints
{
    public static IEndpointRouteBuilder MapVariantsEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("api/v1/catalog").WithValidation();

        api.MapGet("/products/{productId:guid}/variants", GetVariantsHandler.ByProductId)
            .WithName("ListProductVariants")
            .WithSummary("List product variants")
            .WithDescription("Get all variants for a given product.")
            .WithTags("Variants");

        api.MapGet("/variants/sync", GetVariantsHandler.ForSync)
            .WithName("SyncVariants")
            .WithSummary("List all non-deleted variants for inventory sync")
            .WithTags("Variants");

        api.MapGet("/variants/{id:guid}", GetVariantsHandler.ById)
            .WithName("GetVariantById")
            .WithSummary("Get variant by ID")
            .WithDescription("Get a specific variant by its UUID.")
            .WithTags("Variants");

        var adminApi = app.MapGroup("api/v1/admin/catalog")
            .WithValidation()
            .RequireAuthorization("StaffOrAdmin");

        adminApi.MapPost("/products/{productId:guid}/variants", CreateVariantHandler.Handle)
            .WithName("CreateVariant")
            .WithSummary("Create product variant")
            .WithDescription("Add a new variant to a product.")
            .WithTags("Variants");

        adminApi.MapPut("/variants/{id:guid}", UpdateVariantHandler.Handle)
            .WithName("UpdateVariant")
            .WithSummary("Update variant")
            .WithDescription("Update details of a product variant.")
            .WithTags("Variants");

        adminApi.MapDelete("/variants/{id:guid}", DeleteVariantHandler.Handle)
            .WithName("DeleteVariant")
            .WithSummary("Soft-delete variant")
            .WithDescription("Mark a product variant as deleted.")
            .WithTags("Variants");

        return app;
    }
}
