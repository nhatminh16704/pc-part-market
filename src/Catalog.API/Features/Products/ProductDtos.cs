namespace eShop.Catalog.API.Features.Products;

public record CatalogRefDto(Guid Id, string Name, string SeoName);

public record ProductListItemDto(
    Guid Id,
    string Name,
    string SeoName,
    CatalogRefDto? Brand,
    CatalogRefDto Category,
    string? MainImageUrl,
    Guid? DefaultVariantId,
    long Price,
    int Quantity,
    int WarrantyMonths,
    string? Specifications);

public record ProductVariantDto(
    Guid Id,
    string Sku,
    string? Model,
    long Price,
    int Quantity,
    string? ImageUrl,
    int WarrantyMonths,
    string? Description);

public record ProductImageDto(
    Guid Id,
    string ImageUrl,
    bool IsMain);

public record ProductDetailDto(
    Guid Id,
    string Name,
    string SeoName,
    CatalogRefDto? Brand,
    CatalogRefDto Category,
    string? Specifications,
    string? Description,
    List<ProductVariantDto> Variants,
    List<ProductImageDto> Images);
