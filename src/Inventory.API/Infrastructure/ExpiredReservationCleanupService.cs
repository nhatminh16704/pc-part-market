using eShop.Inventory.API.Model;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.Infrastructure;

public sealed class ExpiredReservationCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<ExpiredReservationCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReleaseExpiredReservationsAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Error while releasing expired stock reservations.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ReleaseExpiredReservationsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryContext>();

        var now = DateTime.UtcNow;
        var expiredReservations = await context.StockReservations
            .Include(r => r.Items)
            .Where(r => r.Status == StockReservationStatus.Reserved
                && r.ExpiresAt != null
                && r.ExpiresAt <= now)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (expiredReservations.Count == 0)
        {
            return;
        }

        var strategy = context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);

            foreach (var reservation in expiredReservations)
            {
                foreach (var item in reservation.Items.OrderBy(i => i.VariantId))
                {
                    await context.StockItems
                        .Where(s => s.VariantId == item.VariantId && s.ReservedQuantity >= item.Quantity)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(s => s.ReservedQuantity, s => s.ReservedQuantity - item.Quantity)
                            .SetProperty(s => s.UpdatedAt, now), cancellationToken);

                    var stock = await context.StockItems
                        .AsNoTracking()
                        .Where(s => s.VariantId == item.VariantId)
                        .Select(s => new { s.QuantityOnHand, s.ReservedQuantity })
                        .FirstOrDefaultAsync(cancellationToken);

                    if (stock is not null)
                    {
                        context.StockMovements.Add(new StockMovement
                        {
                            VariantId = item.VariantId,
                            Type = StockMovementType.Release,
                            QuantityDelta = item.Quantity,
                            BalanceAfter = stock.QuantityOnHand - stock.ReservedQuantity,
                            ReferenceId = reservation.OrderId.ToString(),
                            Note = $"Expired reservation for order {reservation.OrderId}",
                            CreatedAt = now
                        });
                    }
                }

                reservation.Status = StockReservationStatus.Expired;
                reservation.UpdatedAt = now;
            }

            await context.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        });

        logger.LogInformation("Released {Count} expired stock reservations.", expiredReservations.Count);
    }
}
