using eShop.Inventory.API.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace eShop.Inventory.API.Infrastructure.EntityConfigurations;

public class StockReservationItemEntityTypeConfiguration : IEntityTypeConfiguration<StockReservationItem>
{
    public void Configure(EntityTypeBuilder<StockReservationItem> builder)
    {
        builder.ToTable("stock_reservation_items", t =>
        {
            t.HasCheckConstraint("ck_stock_reservation_items_quantity", "quantity > 0");
        });

        builder.HasKey(ri => ri.Id);

        builder.Property(ri => ri.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("uuidv7()");

        builder.Property(ri => ri.ReservationId)
            .HasColumnName("reservation_id")
            .IsRequired();

        builder.Property(ri => ri.VariantId)
            .HasColumnName("variant_id")
            .IsRequired();

        builder.Property(ri => ri.Quantity)
            .HasColumnName("quantity")
            .IsRequired();

        builder.HasIndex(ri => new { ri.ReservationId, ri.VariantId })
            .IsUnique();

        builder.HasOne(ri => ri.Reservation)
            .WithMany(r => r.Items)
            .HasForeignKey(ri => ri.ReservationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
