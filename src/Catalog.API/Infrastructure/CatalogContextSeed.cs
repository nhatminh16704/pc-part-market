using System.Text.Json;
using System.Text.Json.Serialization;
using eShop.Catalog.API.Common;
using Microsoft.Extensions.Caching.Hybrid;

namespace eShop.Catalog.API.Infrastructure;

public partial class CatalogContextSeed(
    IWebHostEnvironment env,
    IOptions<CatalogOptions> settings,
    HybridCache cache,
    ILogger<CatalogContextSeed> logger) : IDbSeeder<CatalogContext>
{
    private sealed class GearCatalogSeedRoot
    {
        [JsonPropertyName("files")]
        public List<GearFileDto> Files { get; set; } = [];

        [JsonPropertyName("brands")]
        public List<GearBrandDto> Brands { get; set; } = [];

        [JsonPropertyName("categories")]
        public List<GearCategoryDto> Categories { get; set; } = [];

        [JsonPropertyName("products")]
        public List<GearProductDto> Products { get; set; } = [];

        [JsonPropertyName("product_variants")]
        public List<GearVariantDto> ProductVariants { get; set; } = [];

        [JsonPropertyName("product_images")]
        public List<GearProductImageDto> ProductImages { get; set; } = [];
    }

    private sealed class GearFileDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("public_url")]
        public string PublicUrl { get; set; } = string.Empty;
    }

    private sealed class GearBrandDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("seo_name")]
        public string SeoName { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("image_file_id")]
        public Guid? ImageFileId { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }
    }

    private sealed class GearCategoryDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("seo_name")]
        public string SeoName { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("parent_id")]
        public Guid? ParentId { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }
    }

    private sealed class GearProductDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("seo_name")]
        public string SeoName { get; set; } = string.Empty;

        [JsonPropertyName("brand_id")]
        public Guid? BrandId { get; set; }

        [JsonPropertyName("category_id")]
        public Guid CategoryId { get; set; }

        [JsonPropertyName("specifications")]
        public JsonElement? Specifications { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("created_by")]
        public Guid CreatedBy { get; set; }
    }

    private sealed class GearVariantDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("product_id")]
        public Guid ProductId { get; set; }

        [JsonPropertyName("price")]
        public long Price { get; set; }

        [JsonPropertyName("sku")]
        public string Sku { get; set; } = string.Empty;

        [JsonPropertyName("model")]
        public string? Model { get; set; }

        [JsonPropertyName("image_file_id")]
        public Guid? ImageFileId { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("warranty_months")]
        public int WarrantyMonths { get; set; }

        [JsonPropertyName("barcode")]
        public string? Barcode { get; set; }

        [JsonPropertyName("release_at")]
        public DateOnly? ReleaseAt { get; set; }

        [JsonPropertyName("created_by")]
        public Guid CreatedBy { get; set; }
    }

    private sealed class GearProductImageDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("product_id")]
        public Guid ProductId { get; set; }

        [JsonPropertyName("image_file_id")]
        public Guid? ImageFileId { get; set; }

        [JsonPropertyName("is_main")]
        public bool IsMain { get; set; }
    }

    public async Task SeedAsync(CatalogContext context)
    {
        _ = settings.Value;
        var contentRootPath = env.ContentRootPath;

        // Workaround from https://github.com/npgsql/efcore.pg/issues/292#issuecomment-388608426
        context.Database.OpenConnection();
        ((NpgsqlConnection)context.Database.GetDbConnection()).ReloadTypes();

        if (!await context.Products.AnyAsync())
        {
            var sqlFile = ResolveSetupFile(contentRootPath, "seed_data.sql");
            if (sqlFile is not null)
            {
                logger.LogInformation("Seeding PC part catalog from {SqlFile}", sqlFile);
                var sql = await File.ReadAllTextAsync(sqlFile);
                await context.Database.ExecuteSqlRawAsync(sql);
                logger.LogInformation("Successfully seeded PC part catalog.");

                var normFile = ResolveSetupFile(contentRootPath, "specs_normalized.sql");
                if (normFile is not null)
                {
                    logger.LogInformation("Applying normalized specs from {NormFile}", normFile);
                    var normSql = await File.ReadAllTextAsync(normFile);
                    await context.Database.ExecuteSqlRawAsync(normSql);
                    logger.LogInformation("Successfully applied normalized specs.");
                }
            }
            else
            {
                logger.LogWarning("Seed data file seed_data.sql not found at {ContentRootPath}", contentRootPath);
            }
        }

        // Normalize duplicate "Amd Ryzen™ Processors" brand into "AMD"
        var amdBrand = await context.Brands.FirstOrDefaultAsync(b => b.SeoName == "amd");
        var amdRyzenBrand = await context.Brands.FirstOrDefaultAsync(b => b.SeoName == "amd-ryzentm-processors");
        if (amdBrand is not null && amdRyzenBrand is not null)
        {
            await context.Products
                .Where(p => p.BrandId == amdRyzenBrand.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.BrandId, amdBrand.Id));
            context.Brands.Remove(amdRyzenBrand);
            await context.SaveChangesAsync();
            logger.LogInformation("Normalized Amd Ryzen brand into AMD.");
        }

        // Normalize VGA board-partner brands mislabeled as AMD/Khác/MSI
        var asrockBrand = await context.Brands.FirstOrDefaultAsync(b => b.SeoName == "asrock");
        var asusBrand = await context.Brands.FirstOrDefaultAsync(b => b.SeoName == "asus");
        var vgaBrandUpdates = 0;
        if (asrockBrand is not null)
        {
            vgaBrandUpdates += await context.Products
                .Where(p => p.Category.SeoName == "vga-card-man-hinh"
                    && EF.Functions.ILike(p.Name, "%asrock%")
                    && p.BrandId != asrockBrand.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.BrandId, asrockBrand.Id));
        }
        if (asusBrand is not null)
        {
            vgaBrandUpdates += await context.Products
                .Where(p => p.Category.SeoName == "vga-card-man-hinh"
                    && EF.Functions.ILike(p.Name, "%asus%")
                    && p.BrandId != asusBrand.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.BrandId, asusBrand.Id));
        }
        if (vgaBrandUpdates > 0)
        {
            await cache.RemoveByTagAsync([CatalogCachePolicies.BrandsTag, CatalogCachePolicies.ProductsTag]);
            logger.LogInformation("Normalized {Count} VGA board-partner brand assignments.", vgaBrandUpdates);
        }

        await SeedGearCatalogAsync(context, contentRootPath);
        await SeedBannersAsync(context);
    }

    private async Task SeedBannersAsync(CatalogContext context)
    {
        if (await context.Banners.AnyAsync())
        {
            return;
        }

        context.Banners.AddRange(
            new Banner
            {
                Title = "NVIDIA GeForce RTX Ecosystem",
                ImageUrl = "https://www.nvidia.com/content/dam/en-zz/Solutions/homepage/v2/geforce/geforce-ecosystem-og-image-1200x630.jpg",
                TargetUrl = "/category/vga-card-man-hinh",
                Placement = "HERO",
                DisplayOrder = 1,
                Status = EntityStatus.Active
            },
            new Banner
            {
                Title = "AMD Ryzen 9000 Series Desktop Processors",
                ImageUrl = "https://www.amd.com/content/dam/amd/en/images/products/processors/ryzen/2613900-amd-ryzen-9000-desktop-og.jpg",
                TargetUrl = "/category/cpu-bo-vi-xu-ly",
                Placement = "HERO",
                DisplayOrder = 2,
                Status = EntityStatus.Active
            },
            new Banner
            {
                Title = "Corsair Gaming Peripherals & Gear",
                ImageUrl = "https://assets.corsair.com/image/upload/c_limit,w_3840,f_auto,q_auto/v1796570427/hp-main-gift-guide.png",
                TargetUrl = "/category/keyboard",
                Placement = "HERO",
                DisplayOrder = 3,
                Status = EntityStatus.Active
            },
            new Banner
            {
                Title = "High-Performance PC Hardware",
                ImageUrl = "https://assets.corsair.com/image/upload/f_auto/q_auto/v1690325467/akamai/content/images/corsair-social-default-image.jpg",
                TargetUrl = "/products",
                Placement = "HERO",
                DisplayOrder = 4,
                Status = EntityStatus.Active
            }
        );

        await context.SaveChangesAsync();
        await cache.RemoveByTagAsync(CatalogCachePolicies.BannersTag);
        logger.LogInformation("Seeded default homepage hero banners.");
    }

    private async Task SeedGearCatalogAsync(CatalogContext context, string contentRootPath)
    {
        var alreadySeeded = await context.Categories.CountAsync(c =>
            c.SeoName == "keyboard" || c.SeoName == "mouse" || c.SeoName == "headset") == 3
            && await context.Products.AnyAsync(p => p.Category.SeoName == "keyboard");

        if (alreadySeeded)
        {
            return;
        }

        var gearFile = ResolveSetupFile(contentRootPath, "gear_catalog_seed.json");
        if (gearFile is null)
        {
            logger.LogWarning("Gear seed file gear_catalog_seed.json not found at {ContentRootPath}", contentRootPath);
            return;
        }

        await using var stream = File.OpenRead(gearFile);
        var seed = await JsonSerializer.DeserializeAsync<GearCatalogSeedRoot>(stream);
        if (seed is null)
        {
            return;
        }

        var fileUrlMap = seed.Files
            .Where(f => !string.IsNullOrWhiteSpace(f.PublicUrl))
            .ToDictionary(f => f.Id, f => f.PublicUrl);

        // 1. Brands (reuse existing by Id or SeoName)
        var existingBrands = await context.Brands
            .AsNoTracking()
            .Select(b => new { b.Id, b.SeoName })
            .ToListAsync();
        var brandIdSet = existingBrands.Select(b => b.Id).ToHashSet();
        var brandIdBySeo = existingBrands
            .GroupBy(b => b.SeoName.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First().Id);
        var brandRemap = new Dictionary<Guid, Guid>();

        foreach (var b in seed.Brands)
        {
            var seoKey = b.SeoName.Trim().ToLowerInvariant();
            if (brandIdSet.Contains(b.Id))
            {
                brandRemap[b.Id] = b.Id;
                continue;
            }
            if (brandIdBySeo.TryGetValue(seoKey, out var existingId))
            {
                brandRemap[b.Id] = existingId;
                continue;
            }

            var imageUrl = b.ImageFileId.HasValue && fileUrlMap.TryGetValue(b.ImageFileId.Value, out var url) ? url : null;
            context.Brands.Add(new Brand
            {
                Id = b.Id,
                Name = b.Name,
                SeoName = b.SeoName,
                Description = b.Description,
                ImageUrl = imageUrl,
                Status = string.IsNullOrWhiteSpace(b.Status) ? EntityStatus.Active : b.Status
            });
            brandIdSet.Add(b.Id);
            brandIdBySeo[seoKey] = b.Id;
            brandRemap[b.Id] = b.Id;
        }

        // 2. Categories
        var existingCategories = await context.Categories
            .AsNoTracking()
            .Select(c => new { c.Id, c.SeoName })
            .ToListAsync();
        var categoryIdSet = existingCategories.Select(c => c.Id).ToHashSet();
        var categoryIdBySeo = existingCategories
            .GroupBy(c => c.SeoName.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First().Id);
        var categoryRemap = new Dictionary<Guid, Guid>();

        foreach (var c in seed.Categories)
        {
            var seoKey = c.SeoName.Trim().ToLowerInvariant();
            if (categoryIdSet.Contains(c.Id))
            {
                categoryRemap[c.Id] = c.Id;
                continue;
            }
            if (categoryIdBySeo.TryGetValue(seoKey, out var existingId))
            {
                categoryRemap[c.Id] = existingId;
                continue;
            }

            context.Categories.Add(new Category
            {
                Id = c.Id,
                Name = c.Name,
                SeoName = c.SeoName,
                Description = c.Description,
                ParentId = c.ParentId,
                Status = string.IsNullOrWhiteSpace(c.Status) ? EntityStatus.Active : c.Status
            });
            categoryIdSet.Add(c.Id);
            categoryIdBySeo[seoKey] = c.Id;
            categoryRemap[c.Id] = c.Id;
        }

        // 3. Products
        var existingProductIds = (await context.Products.AsNoTracking().Select(p => p.Id).ToListAsync()).ToHashSet();
        var existingProductSeos = (await context.Products.AsNoTracking().Select(p => p.SeoName.ToLower()).ToListAsync()).ToHashSet();
        var seededProductIds = new HashSet<Guid>();

        foreach (var p in seed.Products)
        {
            if (existingProductIds.Contains(p.Id) || existingProductSeos.Contains(p.SeoName.ToLowerInvariant()))
            {
                seededProductIds.Add(p.Id);
                continue;
            }

            var resolvedBrandId = p.BrandId.HasValue && brandRemap.TryGetValue(p.BrandId.Value, out var mappedBrand)
                ? mappedBrand
                : p.BrandId;
            var resolvedCategoryId = categoryRemap.TryGetValue(p.CategoryId, out var mappedCat)
                ? mappedCat
                : p.CategoryId;
            var specsJson = p.Specifications.HasValue && p.Specifications.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array
                ? p.Specifications.Value.GetRawText()
                : null;

            context.Products.Add(new Product
            {
                Id = p.Id,
                Name = p.Name,
                SeoName = p.SeoName,
                BrandId = resolvedBrandId,
                CategoryId = resolvedCategoryId,
                Specifications = specsJson,
                SpecsNormalized = specsJson,
                Description = p.Description,
                Status = string.IsNullOrWhiteSpace(p.Status) ? EntityStatus.Active : p.Status,
                CreatedBy = p.CreatedBy
            });
            existingProductIds.Add(p.Id);
            existingProductSeos.Add(p.SeoName.ToLowerInvariant());
            seededProductIds.Add(p.Id);
        }

        // 4. Product Variants
        var existingVariantIds = (await context.ProductVariants.AsNoTracking().Select(v => v.Id).ToListAsync()).ToHashSet();
        var existingSkus = (await context.ProductVariants.AsNoTracking().Select(v => v.Sku.ToLower()).ToListAsync()).ToHashSet();

        foreach (var v in seed.ProductVariants)
        {
            if (!seededProductIds.Contains(v.ProductId) || existingVariantIds.Contains(v.Id) || existingSkus.Contains(v.Sku.ToLowerInvariant()))
            {
                continue;
            }

            var imageUrl = v.ImageFileId.HasValue && fileUrlMap.TryGetValue(v.ImageFileId.Value, out var url) ? url : null;
            context.ProductVariants.Add(new ProductVariant
            {
                Id = v.Id,
                ProductId = v.ProductId,
                Price = v.Price,
                Sku = v.Sku,
                Model = v.Model,
                ImageUrl = imageUrl,
                Description = v.Description,
                WarrantyMonths = v.WarrantyMonths,
                Barcode = v.Barcode,
                ReleaseAt = v.ReleaseAt,
                Status = EntityStatus.Active,
                CreatedBy = v.CreatedBy
            });
            existingVariantIds.Add(v.Id);
            existingSkus.Add(v.Sku.ToLowerInvariant());
        }

        // 5. Product Images
        var existingImageIds = (await context.ProductImages.AsNoTracking().Select(i => i.Id).ToListAsync()).ToHashSet();

        foreach (var img in seed.ProductImages)
        {
            if (!seededProductIds.Contains(img.ProductId) || existingImageIds.Contains(img.Id))
            {
                continue;
            }

            if (!img.ImageFileId.HasValue || !fileUrlMap.TryGetValue(img.ImageFileId.Value, out var url))
            {
                continue;
            }

            context.ProductImages.Add(new ProductImage
            {
                Id = img.Id,
                ProductId = img.ProductId,
                ImageUrl = url,
                IsMain = img.IsMain
            });
            existingImageIds.Add(img.Id);
        }

        await context.SaveChangesAsync();
        await cache.RemoveByTagAsync([
            CatalogCachePolicies.CategoriesTag,
            CatalogCachePolicies.BrandsTag,
            CatalogCachePolicies.ProductsTag
        ]);
        logger.LogInformation("Successfully seeded gear catalog (Keyboard, Mouse, Headset): {ProductCount} products.", seed.Products.Count);
    }

    private static string? ResolveSetupFile(string contentRootPath, string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(contentRootPath, "Setup", fileName),
            Path.Combine(AppContext.BaseDirectory, "Setup", fileName),
            Path.Combine(contentRootPath, fileName)
        };

        return candidates.FirstOrDefault(File.Exists);
    }
}
