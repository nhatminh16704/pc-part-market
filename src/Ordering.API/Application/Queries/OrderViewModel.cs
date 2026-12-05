#nullable enable

namespace eShop.Ordering.API.Application.Queries;

public record Orderitem
{
    public Guid ProductId { get; init; }
    public Guid VariantId { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public int Units { get; init; }
    public long UnitPrice { get; init; }
    public long Discount { get; init; }
    public string? PictureUrl { get; init; }
}

public record OrderStatusHistoryDto(
    string? FromStatus,
    string ToStatus,
    string? Note,
    string ChangedBy,
    DateTime CreatedAt
);

public record Order
{
    public int OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Status { get; init; } = string.Empty;
    public string PaymentMethod { get; init; } = string.Empty;
    public string PaymentStatus { get; init; } = string.Empty;
    public DateTime? PaymentExpiresAt { get; init; }
    public string? Description { get; init; }
    public string ReceiverName { get; init; } = string.Empty;
    public string ReceiverPhone { get; init; } = string.Empty;
    public string Province { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Ward { get; init; } = string.Empty;
    public string StreetAddress { get; init; } = string.Empty;
    public string? PostalCode { get; init; }
    public List<Orderitem> OrderItems { get; set; } = [];
    public List<OrderStatusHistoryDto> StatusHistories { get; set; } = [];
    public long Total { get; set; }
}

public record OrderSummary
{
    public int OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Status { get; init; } = string.Empty;
    public string PaymentMethod { get; init; } = string.Empty;
    public string PaymentStatus { get; init; } = string.Empty;
    public long Total { get; init; }
    public List<Orderitem> OrderItems { get; init; } = [];
}

public record AdminOrderSummary
{
    public int OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Status { get; init; } = string.Empty;
    public string PaymentMethod { get; init; } = string.Empty;
    public string PaymentStatus { get; init; } = string.Empty;
    public string ReceiverName { get; init; } = string.Empty;
    public string ReceiverPhone { get; init; } = string.Empty;
    public string ShortAddress { get; init; } = string.Empty;
    public long Total { get; init; }
    public int TotalUnits { get; init; }
}

public record AdminOrdersPageResult(
    IReadOnlyList<AdminOrderSummary> Items,
    int TotalCount,
    int Page,
    int PageSize);

public record CustomerOrderStats(
    int TotalOrders,
    int CompletedOrders,
    int CancelledOrders,
    long TotalSpent,
    long AverageOrderValue,
    DateTime? LastOrderDate);

public record DailyRevenuePoint(
    string Date,
    string Label,
    long Revenue,
    int OrderCount);

public record OrderBreakdownStats(
    int TotalOrders,
    int WaitingConfirmOrders,
    int ShippedOrders,
    int DeliveredOrders,
    int CancelledOrders);

public record AdminDashboardStats(
    long TotalRevenue,
    long TodayRevenue,
    int TotalOrders,
    int WaitingConfirmOrders,
    int ShippedOrders,
    int DeliveredOrders,
    int CancelledOrders,
    OrderBreakdownStats WeeklyBreakdown,
    IReadOnlyList<DailyRevenuePoint> DailyRevenue);
