namespace eShop.Catalog.API.Infrastructure.EntityConfigurations;

public class StockItemEntityTypeConfiguration : IEntityTypeConfiguration<StockItem>
{
    public void Configure(EntityTypeBuilder<StockItem> builder)
    {
        builder.ToTable("stock_items", t =>
        {
            t.HasCheckConstraint("ck_stock_items_quantity_on_hand", "quantity_on_hand >= 0");
            t.HasCheckConstraint("ck_stock_items_reserved_quantity", "reserved_quantity >= 0");
            t.HasCheckConstraint("ck_stock_items_available", "quantity_on_hand >= reserved_quantity");
            t.HasCheckConstraint("ck_stock_items_min_threshold", "min_threshold >= 0");
        });

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("uuidv7()");

        builder.Property(s => s.VariantId)
            .HasColumnName("variant_id")
            .IsRequired();

        builder.Property(s => s.Sku)
            .HasColumnName("sku")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.QuantityOnHand)
            .HasColumnName("quantity_on_hand")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(s => s.ReservedQuantity)
            .HasColumnName("reserved_quantity")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(s => s.MinThreshold)
            .HasColumnName("min_threshold")
            .HasDefaultValue(5)
            .IsRequired();

        builder.Property(s => s.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Ignore(s => s.AvailableQuantity);

        builder.HasIndex(s => s.VariantId)
            .IsUnique();

        builder.HasOne(s => s.Variant)
            .WithOne()
            .HasForeignKey<StockItem>(s => s.VariantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
