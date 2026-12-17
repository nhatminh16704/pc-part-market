using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.Model;
using Microsoft.EntityFrameworkCore;

namespace eShop.Inventory.API.IntegrationEvents.EventHandling;

internal static class StockLockHelpers
{
    /// <summary>
    /// Acquires pessimistic row locks (FOR UPDATE) on all requested StockItems
    /// in deterministic VariantId ascending order to prevent deadlocks across concurrent orders.
    /// </summary>
    public static async Task<Dictionary<Guid, StockItem>> LockStockItemsAsync(
        this InventoryContext context,
        IEnumerable<Guid> variantIds,
        CancellationToken ct)
    {
        var ids = variantIds.Distinct().OrderBy(id => id).ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, StockItem>();
        }

        return await context.StockItems
            .FromSqlInterpolated($"SELECT * FROM stock_items WHERE variant_id = ANY({ids}) ORDER BY variant_id FOR UPDATE")
            .ToDictionaryAsync(s => s.VariantId, ct);
    }

    /// <summary>
    /// Acquires a pessimistic row lock (FOR UPDATE) on the StockReservation for an order
    /// and loads its reservation items, preventing concurrent Commit vs Release races.
    /// </summary>
    public static async Task<StockReservation?> LockReservationWithItemsAsync(
        this InventoryContext context,
        int orderId,
        CancellationToken ct)
    {
        var reservation = await context.StockReservations
            .FromSqlInterpolated($"SELECT * FROM stock_reservations WHERE order_id = {orderId} FOR UPDATE")
            .FirstOrDefaultAsync(ct);

        if (reservation is not null)
        {
            await context.Entry(reservation)
                .Collection(r => r.Items)
                .LoadAsync(ct);
        }

        return reservation;
    }
}
