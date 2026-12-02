namespace eShop.Catalog.API.Infrastructure;

public class CatalogContext : DbContext
{
    public CatalogContext(DbContextOptions<CatalogContext> options, IConfiguration configuration) : base(options)
    {
    }

    public required DbSet<Brand> Brands { get; set; }
    public required DbSet<Category> Categories { get; set; }
    public required DbSet<Product> Products { get; set; }
    public required DbSet<ProductVariant> ProductVariants { get; set; }
    public required DbSet<ProductImage> ProductImages { get; set; }
    public required DbSet<StockItem> StockItems { get; set; }
    public required DbSet<StockReservation> StockReservations { get; set; }
    public required DbSet<StockReservationItem> StockReservationItems { get; set; }
    public required DbSet<StockMovement> StockMovements { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ApplyConfiguration(new BrandEntityTypeConfiguration());
        builder.ApplyConfiguration(new CategoryEntityTypeConfiguration());
        builder.ApplyConfiguration(new ProductEntityTypeConfiguration());
        builder.ApplyConfiguration(new ProductVariantEntityTypeConfiguration());
        builder.ApplyConfiguration(new ProductImageEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockItemEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockReservationEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockReservationItemEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockMovementEntityTypeConfiguration());

        // Add MassTransit outbox tables to this context
        builder.AddInboxStateEntity();
        builder.AddOutboxMessageEntity();
        builder.AddOutboxStateEntity();
    }
}
