using eShop.Inventory.API.Infrastructure.EntityConfigurations;
using eShop.Inventory.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.Infrastructure;

public class InventoryContext(DbContextOptions<InventoryContext> options) : DbContext(options)
{
    public required DbSet<StockItem> StockItems { get; set; }
    public required DbSet<StockReservation> StockReservations { get; set; }
    public required DbSet<StockReservationItem> StockReservationItems { get; set; }
    public required DbSet<StockMovement> StockMovements { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ApplyConfiguration(new StockItemEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockReservationEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockReservationItemEntityTypeConfiguration());
        builder.ApplyConfiguration(new StockMovementEntityTypeConfiguration());

        builder.AddInboxStateEntity();
        builder.AddOutboxMessageEntity();
        builder.AddOutboxStateEntity();
    }
}

