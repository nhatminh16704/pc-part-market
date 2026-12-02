namespace eShop.Catalog.API.Model;

public class StockItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;

    public string Sku { get; set; } = string.Empty;
    public int QuantityOnHand { get; set; }
    public int ReservedQuantity { get; set; }
    public int MinThreshold { get; set; } = 5;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int AvailableQuantity => QuantityOnHand - ReservedQuantity;
}
