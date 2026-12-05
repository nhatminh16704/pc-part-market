namespace eShop.BuildingBlocks.Web.Rbac;

public record PermissionDefinition(string Key, string Group, string Label);

public static class Permissions
{
    public const string DashboardView = "dashboard.view";

    public const string OrdersRead = "orders.read";
    public const string OrdersManage = "orders.manage";

    public const string ProductsRead = "products.read";
    public const string ProductsWrite = "products.write";
    public const string ProductsDelete = "products.delete";

    public const string InventoryRead = "inventory.read";
    public const string InventoryManage = "inventory.manage";

    public const string CustomersRead = "customers.read";
    public const string CustomersLock = "customers.lock";

    public const string RbacManage = "rbac.manage";

    public static readonly IReadOnlyList<PermissionDefinition> All =
    [
        new(DashboardView, "Dashboard", "Xem tổng quan & doanh thu"),
        new(OrdersRead, "Đơn hàng", "Xem danh sách & chi tiết đơn hàng"),
        new(OrdersManage, "Đơn hàng", "Xác nhận, giao hàng & hủy đơn"),
        new(ProductsRead, "Sản phẩm", "Xem danh sách & chi tiết sản phẩm"),
        new(ProductsWrite, "Sản phẩm", "Thêm mới & chỉnh sửa sản phẩm, biến thể, ảnh"),
        new(ProductsDelete, "Sản phẩm", "Xóa sản phẩm & biến thể"),
        new(InventoryRead, "Tồn kho", "Xem tồn kho & lịch sử biến động"),
        new(InventoryManage, "Tồn kho", "Nhập kho & điều chỉnh tồn kho"),
        new(CustomersRead, "Khách hàng", "Xem danh sách, chi tiết & lịch sử đơn"),
        new(CustomersLock, "Khách hàng", "Khóa / mở khóa tài khoản khách hàng"),
        new(RbacManage, "Hệ thống", "Quản lý Vai trò, Phân quyền & Nhân viên")
    ];

    private static readonly HashSet<string> KnownKeys = All
        .Select(p => p.Key)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsKnown(string permission) => KnownKeys.Contains(permission);

    public static readonly IReadOnlyList<string> AdminDefaults = All.Select(p => p.Key).ToArray();

    public static readonly IReadOnlyList<string> StaffDefaults =
    [
        DashboardView,
        OrdersRead,
        OrdersManage,
        ProductsRead,
        ProductsWrite,
        InventoryRead,
        InventoryManage,
        CustomersRead
    ];
}
