namespace eShop.Ordering.API.Infrastructure.Services;

public sealed class ExpiredPaymentCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<ExpiredPaymentCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CancelExpiredStripeOrdersAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Error while cancelling expired STRIPE orders.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task CancelExpiredStripeOrdersAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrderingContext>();

        var strategy = context.Database.CreateExecutionStrategy();
        var cancelledCount = 0;

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await context.BeginTransactionAsync();

            var expiredOrders = await context.Orders
                .FromSqlRaw("""
                    SELECT * FROM ordering.orders
                    WHERE "OrderStatus" = 'AwaitingPayment'
                      AND "PaymentMethod" = 'STRIPE'
                      AND "PaymentExpiresAt" IS NOT NULL
                      AND "PaymentExpiresAt" <= now()
                    ORDER BY "PaymentExpiresAt"
                    LIMIT 50
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(cancellationToken);

            if (expiredOrders.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                return;
            }

            foreach (var order in expiredOrders)
            {
                order.SetCancelledStatus("Payment session expired.", "SYSTEM");
            }

            await context.SaveEntitiesAsync(cancellationToken);
            await context.CommitTransactionAsync(transaction);
            cancelledCount = expiredOrders.Count;
        });

        if (cancelledCount > 0)
        {
            logger.LogInformation("Cancelled {Count} expired STRIPE orders.", cancelledCount);
        }
    }
}

