using eShop.Inventory.API.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace eShop.Inventory.API.Infrastructure.EntityConfigurations;

public class StockMovementEntityTypeConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements", t =>
        {
            t.HasCheckConstraint("ck_stock_movements_type", "type IN ('INBOUND', 'RESERVE', 'RELEASE', 'COMMIT', 'ADJUSTMENT', 'RETURN')");
        });

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("uuidv7()");

        builder.Property(m => m.VariantId)
            .HasColumnName("variant_id")
            .IsRequired();

        builder.Property(m => m.Type)
            .HasColumnName("type")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(m => m.QuantityDelta)
            .HasColumnName("quantity_delta")
            .IsRequired();

        builder.Property(m => m.BalanceAfter)
            .HasColumnName("balance_after")
            .IsRequired();

        builder.Property(m => m.ReferenceId)
            .HasColumnName("reference_id")
            .HasMaxLength(100);

        builder.Property(m => m.Note)
            .HasColumnName("note")
            .HasMaxLength(500);

        builder.Property(m => m.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(m => m.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.HasIndex(m => new { m.VariantId, m.CreatedAt });
        builder.HasIndex(m => m.ReferenceId);
    }
}
