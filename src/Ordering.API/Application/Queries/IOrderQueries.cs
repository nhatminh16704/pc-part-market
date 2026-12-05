#nullable enable

namespace eShop.Ordering.API.Application.Queries;

public interface IOrderQueries
{
    Task<Order> GetOrderAsync(int id);

    Task<Order> GetOrderByNumberAsync(string orderNumber);

    Task<IEnumerable<OrderSummary>> GetOrdersFromUserAsync(Guid customerId);

    Task<AdminOrdersPageResult> GetAdminOrdersAsync(string? status, string? search, int page = 1, int pageSize = 20, Guid? customerId = null);

    Task<CustomerOrderStats> GetCustomerOrderStatsAsync(Guid customerId);

    Task<AdminDashboardStats> GetAdminDashboardStatsAsync();
}
