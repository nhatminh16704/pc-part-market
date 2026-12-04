using eShop.Payment.API.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace eShop.Payment.API.Infrastructure;

public class PaymentContext(DbContextOptions<PaymentContext> options) : DbContext(options)
{
    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("payment");

        modelBuilder.Entity<PaymentRecord>(entity =>
        {
            entity.ToTable("payments");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.OrderNumber).HasMaxLength(32).IsRequired();
            entity.Property(e => e.Provider).HasMaxLength(32).IsRequired();
            entity.Property(e => e.Currency).HasMaxLength(10).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(32).IsRequired();
            entity.Property(e => e.CheckoutSessionId).HasMaxLength(255);
            entity.Property(e => e.PaymentIntentId).HasMaxLength(255);
            entity.Property(e => e.CheckoutUrl).HasMaxLength(2048);
            entity.Property(e => e.ItemsJson).HasColumnType("jsonb");
            entity.Property(e => e.FailureReason).HasMaxLength(500);

            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.CheckoutSessionId).IsUnique();
            entity.HasIndex(e => e.PaymentIntentId).IsUnique();
        });

        modelBuilder.Entity<WebhookEvent>(entity =>
        {
            entity.ToTable("webhook_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Provider).HasMaxLength(32).IsRequired();
            entity.Property(e => e.ProviderEventId).HasMaxLength(255).IsRequired();
            entity.Property(e => e.EventType).HasMaxLength(128).IsRequired();
            entity.Property(e => e.Payload).HasColumnType("jsonb").IsRequired();

            entity.HasIndex(e => new { e.Provider, e.ProviderEventId }).IsUnique();
        });

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}

