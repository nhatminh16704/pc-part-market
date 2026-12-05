namespace eShop.Inventory.API.Model;

public static class StockReservationStatus
{
    public const string Reserved = "RESERVED";
    public const string Committed = "COMMITTED";
    public const string Released = "RELEASED";
    public const string Expired = "EXPIRED";
}

public class StockReservation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public int OrderId { get; set; }
    public string Status { get; set; } = StockReservationStatus.Reserved;
    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<StockReservationItem> Items { get; set; } = [];
}

public class StockReservationItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ReservationId { get; set; }
    public StockReservation Reservation { get; set; } = null!;

    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
}

