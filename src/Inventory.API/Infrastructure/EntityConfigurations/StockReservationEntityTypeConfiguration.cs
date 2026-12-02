using eShop.Inventory.API.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace eShop.Inventory.API.Infrastructure.EntityConfigurations;

public class StockReservationEntityTypeConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.ToTable("stock_reservations", t =>
        {
            t.HasCheckConstraint("ck_stock_reservations_status", "status IN ('RESERVED', 'COMMITTED', 'RELEASED', 'EXPIRED')");
        });

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("uuidv7()");

        builder.Property(r => r.OrderId)
            .HasColumnName("order_id")
            .IsRequired();

        builder.Property(r => r.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .HasDefaultValue(StockReservationStatus.Reserved)
            .IsRequired();

        builder.Property(r => r.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(r => r.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(r => r.UpdatedAt)
            .HasColumnName("updated_at");

        builder.HasIndex(r => r.OrderId)
            .IsUnique();

        builder.HasIndex(r => new { r.Status, r.ExpiresAt });
    }
}
