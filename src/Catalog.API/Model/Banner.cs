namespace eShop.Catalog.API.Model;

public class Banner
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Title { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string? MobileImageUrl { get; set; }
    public string? TargetUrl { get; set; }
    public string Placement { get; set; } = "HERO";
    public int DisplayOrder { get; set; }
    public string Status { get; set; } = EntityStatus.Active;
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
