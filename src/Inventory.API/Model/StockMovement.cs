namespace eShop.Inventory.API.Model;

public static class StockMovementType
{
    public const string Inbound = "INBOUND";
    public const string Reserve = "RESERVE";
    public const string Release = "RELEASE";
    public const string Commit = "COMMIT";
    public const string Adjustment = "ADJUSTMENT";
    public const string Return = "RETURN";
}

public class StockMovement
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid VariantId { get; set; }
    public string Type { get; set; } = string.Empty;
    public int QuantityDelta { get; set; }
    public int BalanceAfter { get; set; }
    public string? ReferenceId { get; set; }
    public string? Note { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

