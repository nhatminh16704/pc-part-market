#nullable enable

namespace eShop.Ordering.API.Application.Queries;

public class OrderQueries(OrderingContext context)
    : IOrderQueries
{
    public async Task<Order> GetOrderAsync(int id, Guid? customerId = null)
    {
        var order = await context.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems)
            .Include(o => o.StatusHistories)
            .FirstOrDefaultAsync(o => o.Id == id && (customerId == null || o.CustomerId == customerId));

        if (order is null)
            throw new KeyNotFoundException();

        return MapToOrderViewModel(order);
    }

    public async Task<Order> GetOrderByNumberAsync(string orderNumber, Guid? customerId = null)
    {
        var order = await context.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems)
            .Include(o => o.StatusHistories)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber && (customerId == null || o.CustomerId == customerId));

        if (order is null)
            throw new KeyNotFoundException();

        return MapToOrderViewModel(order);
    }

    public async Task<IEnumerable<OrderSummary>> GetOrdersFromUserAsync(Guid customerId)
    {
        return await context.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.OrderDate)
            .Select(o => new OrderSummary
            {
                OrderId = o.Id,
                OrderNumber = o.OrderNumber,
                Date = o.OrderDate,
                Status = o.OrderStatus.ToString(),
                PaymentMethod = o.PaymentMethod.ToString(),
                PaymentStatus = o.PaymentStatus.ToString(),
                Total = o.OrderItems.Sum(oi => (oi.UnitPrice * oi.Units) - oi.Discount),
                OrderItems = o.OrderItems.Select(oi => new Orderitem
                {
                    ProductId = oi.ProductId,
                    VariantId = oi.VariantId,
                    Sku = oi.Sku,
                    ProductName = oi.ProductName,
                    Units = oi.Units,
                    UnitPrice = oi.UnitPrice,
                    Discount = oi.Discount,
                    PictureUrl = oi.PictureUrl
                }).ToList()
            })
            .ToListAsync();
    }

    public async Task<AdminOrdersPageResult> GetAdminOrdersAsync(string? status, string? search, int page = 1, int pageSize = 20, Guid? customerId = null)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = context.Orders.AsNoTracking();

        if (customerId.HasValue)
        {
            query = query.Where(o => o.CustomerId == customerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (string.Equals(status, "WaitingConfirm", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(o =>
                    o.OrderStatus == OrderStatus.StockConfirmed ||
                    o.OrderStatus == OrderStatus.Paid);
            }
            else if (Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsedStatus))
            {
                query = query.Where(o => o.OrderStatus == parsedStatus);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(o =>
                EF.Functions.ILike(o.OrderNumber, $"%{term}%") ||
                EF.Functions.ILike(o.Address.ReceiverName, $"%{term}%") ||
                EF.Functions.ILike(o.Address.ReceiverPhone, $"%{term}%"));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(o => o.OrderDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new AdminOrderSummary
            {
                OrderId = o.Id,
                OrderNumber = o.OrderNumber,
                Date = o.OrderDate,
                Status = o.OrderStatus.ToString(),
                PaymentMethod = o.PaymentMethod.ToString(),
                PaymentStatus = o.PaymentStatus.ToString(),
                ReceiverName = o.Address.ReceiverName,
                ReceiverPhone = o.Address.ReceiverPhone,
                ShortAddress = o.Address.District + ", " + o.Address.Province,
                Total = o.OrderItems.Sum(oi => (oi.UnitPrice * oi.Units) - oi.Discount),
                TotalUnits = o.OrderItems.Sum(oi => oi.Units)
            })
            .ToListAsync();

        return new AdminOrdersPageResult(items, totalCount, page, pageSize);
    }

    public async Task<CustomerOrderStats> GetCustomerOrderStatsAsync(Guid customerId)
    {
        var orders = await context.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId)
            .Select(o => new
            {
                OrderStatus = o.OrderStatus.ToString(),
                o.OrderDate,
                Total = o.OrderItems.Sum(oi => (oi.UnitPrice * oi.Units) - oi.Discount)
            })
            .ToListAsync();

        var totalOrders = orders.Count;
        var completedOrders = orders.Count(o =>
            string.Equals(o.OrderStatus, nameof(OrderStatus.Delivered), StringComparison.OrdinalIgnoreCase));
        var cancelledOrders = orders.Count(o =>
            string.Equals(o.OrderStatus, nameof(OrderStatus.Cancelled), StringComparison.OrdinalIgnoreCase));
        var validOrders = orders.Where(o =>
            !string.Equals(o.OrderStatus, nameof(OrderStatus.Cancelled), StringComparison.OrdinalIgnoreCase)).ToList();
        var totalSpent = validOrders.Sum(o => o.Total);
        var averageOrderValue = validOrders.Count > 0 ? totalSpent / validOrders.Count : 0L;
        var lastOrderDate = orders.Count > 0 ? orders.Max(o => o.OrderDate) : (DateTime?)null;

        return new CustomerOrderStats(
            totalOrders,
            completedOrders,
            cancelledOrders,
            totalSpent,
            averageOrderValue,
            lastOrderDate);
    }

    public async Task<AdminDashboardStats> GetAdminDashboardStatsAsync()
    {
        var orders = await context.Orders
            .AsNoTracking()
            .Select(o => new
            {
                OrderStatus = o.OrderStatus.ToString(),
                o.OrderDate,
                Total = o.OrderItems.Sum(oi => (oi.UnitPrice * oi.Units) - oi.Discount)
            })
            .ToListAsync();

        var totalOrders = orders.Count;
        var waitingConfirmOrders = orders.Count(o =>
            string.Equals(o.OrderStatus, nameof(OrderStatus.StockConfirmed), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(o.OrderStatus, nameof(OrderStatus.Paid), StringComparison.OrdinalIgnoreCase));
        var shippedOrders = orders.Count(o =>
            string.Equals(o.OrderStatus, nameof(OrderStatus.Shipped), StringComparison.OrdinalIgnoreCase));
        var deliveredOrders = orders.Count(o =>
            string.Equals(o.OrderStatus, nameof(OrderStatus.Delivered), StringComparison.OrdinalIgnoreCase));
        var cancelledOrders = orders.Count(o =>
            string.Equals(o.OrderStatus, nameof(OrderStatus.Cancelled), StringComparison.OrdinalIgnoreCase));

        var validOrders = orders
            .Where(o => !string.Equals(o.OrderStatus, nameof(OrderStatus.Cancelled), StringComparison.OrdinalIgnoreCase))
            .ToList();

        var totalRevenue = validOrders.Sum(o => o.Total);

        var vnTzOffset = TimeSpan.FromHours(7);
        var todayLocal = DateTime.UtcNow.Add(vnTzOffset).Date;
        var weekStart = todayLocal.AddDays(-6);
        var todayRevenue = validOrders
            .Where(o => o.OrderDate.Add(vnTzOffset).Date == todayLocal)
            .Sum(o => o.Total);

        var weekOrders = orders
            .Where(o => o.OrderDate.Add(vnTzOffset).Date >= weekStart)
            .ToList();

        var weeklyBreakdown = new OrderBreakdownStats(
            weekOrders.Count,
            weekOrders.Count(o =>
                string.Equals(o.OrderStatus, nameof(OrderStatus.StockConfirmed), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(o.OrderStatus, nameof(OrderStatus.Paid), StringComparison.OrdinalIgnoreCase)),
            weekOrders.Count(o =>
                string.Equals(o.OrderStatus, nameof(OrderStatus.Shipped), StringComparison.OrdinalIgnoreCase)),
            weekOrders.Count(o =>
                string.Equals(o.OrderStatus, nameof(OrderStatus.Delivered), StringComparison.OrdinalIgnoreCase)),
            weekOrders.Count(o =>
                string.Equals(o.OrderStatus, nameof(OrderStatus.Cancelled), StringComparison.OrdinalIgnoreCase)));

        var dailyPoints = new List<DailyRevenuePoint>();
        for (int i = 6; i >= 0; i--)
        {
            var day = todayLocal.AddDays(-i);
            var dayOrders = validOrders.Where(o => o.OrderDate.Add(vnTzOffset).Date == day).ToList();
            dailyPoints.Add(new DailyRevenuePoint(
                day.ToString("yyyy-MM-dd"),
                day.ToString("dd/MM"),
                dayOrders.Sum(o => o.Total),
                dayOrders.Count));
        }

        return new AdminDashboardStats(
            totalRevenue,
            todayRevenue,
            totalOrders,
            waitingConfirmOrders,
            shippedOrders,
            deliveredOrders,
            cancelledOrders,
            weeklyBreakdown,
            dailyPoints);
    }

    private static Order MapToOrderViewModel(Domain.AggregatesModel.OrderAggregate.Order order)
    {
        return new Order
        {
            OrderId = order.Id,
            OrderNumber = order.OrderNumber,
            Date = order.OrderDate,
            Description = order.Description,
            Status = order.OrderStatus.ToString(),
            PaymentMethod = order.PaymentMethod.ToString(),
            PaymentStatus = order.PaymentStatus.ToString(),
            PaymentExpiresAt = order.PaymentExpiresAt,
            ReceiverName = order.Address.ReceiverName,
            ReceiverPhone = order.Address.ReceiverPhone,
            Province = order.Address.Province,
            District = order.Address.District,
            Ward = order.Address.Ward,
            StreetAddress = order.Address.StreetAddress,
            PostalCode = order.Address.PostalCode,
            Total = order.GetTotal(),
            OrderItems = order.OrderItems.Select(oi => new Orderitem
            {
                ProductId = oi.ProductId,
                VariantId = oi.VariantId,
                Sku = oi.Sku,
                ProductName = oi.ProductName,
                Units = oi.Units,
                UnitPrice = oi.UnitPrice,
                Discount = oi.Discount,
                PictureUrl = oi.PictureUrl
            }).ToList(),
            StatusHistories = order.StatusHistories
                .OrderBy(h => h.CreatedAt)
                .Select(h => new OrderStatusHistoryDto(
                    h.FromStatus?.ToString(),
                    h.ToStatus.ToString(),
                    h.Note,
                    h.ChangedBy,
                    h.CreatedAt))
                .ToList()
        };
    }
}
