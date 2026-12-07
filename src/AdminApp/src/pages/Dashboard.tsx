import React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import {
  AlertTriangle,
  ArrowRight,
  Boxes,
  DollarSign,
  Package,
  Plus,
  ShoppingBag,
  Sparkles,
  Users,
} from 'lucide-react';
import { adminOrdersApi } from '@/features/orders/api/adminOrdersApi';
import { adminCatalogApi } from '@/features/catalog/api/adminCatalogApi';
import { adminInventoryApi } from '@/features/inventory/api/adminInventoryApi';
import { adminCustomersApi } from '@/features/customers/api/adminCustomersApi';
import { OrderStatusBadge } from '@/features/orders/components/OrderStatusBadge';
import { formatVND } from '@/lib/format';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

export const Dashboard: React.FC = () => {
  const navigate = useNavigate();
  const user = useAuthStore((s) => s.user);
  const canReadOrders = hasPermission(user, 'orders.read');
  const canReadProducts = hasPermission(user, 'products.read');
  const canReadInventory = hasPermission(user, 'inventory.read');
  const canReadCustomers = hasPermission(user, 'customers.read');

  const { data: stats } = useQuery({
    queryKey: ['admin', 'dashboard', 'order-stats'],
    queryFn: adminOrdersApi.getDashboardStats,
  });

  const { data: recentOrders } = useQuery({
    queryKey: ['admin', 'dashboard', 'recent-orders'],
    queryFn: () => adminOrdersApi.getOrders({ page: 1, pageSize: 6 }),
    enabled: canReadOrders,
  });

  const { data: products } = useQuery({
    queryKey: ['admin', 'dashboard', 'products'],
    queryFn: () => adminCatalogApi.getProducts({ pageIndex: 0, pageSize: 1 }),
    enabled: canReadProducts,
  });

  const { data: lowStock } = useQuery({
    queryKey: ['admin', 'dashboard', 'low-stock'],
    queryFn: () =>
      adminInventoryApi.getStockItems({
        status: 'low_stock',
        pageIndex: 0,
        pageSize: 6,
        sort: 'available_asc',
      }),
    enabled: canReadInventory,
  });

  const { data: outOfStock } = useQuery({
    queryKey: ['admin', 'dashboard', 'out-of-stock'],
    queryFn: () =>
      adminInventoryApi.getStockItems({
        status: 'out_of_stock',
        pageIndex: 0,
        pageSize: 1,
      }),
    enabled: canReadInventory,
  });

  const { data: customers } = useQuery({
    queryKey: ['admin', 'dashboard', 'customers'],
    queryFn: () => adminCustomersApi.getCustomers({ pageIndex: 0, pageSize: 1 }),
    enabled: canReadCustomers,
  });

  const dailyRevenue = stats?.dailyRevenue ?? [];
  const maxDailyRevenue = Math.max(1, ...dailyRevenue.map((d) => d.revenue));

  const weekly = stats?.weeklyBreakdown;
  const statusSegments = [
    {
      label: 'Đã giao',
      count: weekly?.deliveredOrders ?? 0,
      color: '#10b981',
      dotClass: 'bg-emerald-500',
    },
    {
      label: 'Đang giao',
      count: weekly?.shippedOrders ?? 0,
      color: '#6366f1',
      dotClass: 'bg-indigo-500',
    },
    {
      label: 'Chờ xác nhận',
      count: weekly?.waitingConfirmOrders ?? 0,
      color: '#f59e0b',
      dotClass: 'bg-amber-500',
    },
    {
      label: 'Đã hủy',
      count: weekly?.cancelledOrders ?? 0,
      color: '#f43f5e',
      dotClass: 'bg-rose-500',
    },
  ];
  const segmentTotal = statusSegments.reduce((acc, s) => acc + s.count, 0);
  const radius = 52;
  const circumference = 2 * Math.PI * radius;

  return (
    <div className="space-y-6">
      {/* Top Row: Welcome Banner + 4 KPI Cards (Modernize eCommerce style) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
        <div className="lg:col-span-5 relative overflow-hidden rounded-2xl bg-gradient-to-br from-slate-900 via-slate-800 to-slate-900 text-white p-6 flex flex-col justify-between shadow-sm">
          <div className="space-y-2 relative z-10">
            <div className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-white/10 text-[11px] font-semibold text-orange-300">
              <Sparkles className="w-3.5 h-3.5" />
              <span>PC Part Market Backoffice</span>
            </div>
            <h1 className="text-xl font-extrabold tracking-tight">
              Chào mừng trở lại, {user?.userName || 'Admin'}!
            </h1>
            <p className="text-xs text-slate-300 leading-relaxed">
              Hôm nay hệ thống ghi nhận doanh thu{' '}
              <span className="font-bold text-white">
                {stats ? formatVND(stats.todayRevenue) : '...'}
              </span>{' '}
              và có{' '}
              <span className="font-bold text-amber-300">
                {stats ? stats.waitingConfirmOrders : '...'} đơn
              </span>{' '}
              đang chờ xác nhận.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2.5 pt-5 relative z-10">
            <Link
              to="/orders"
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-[#ff5636] hover:bg-[#e63e1c] text-white text-xs font-bold transition-colors"
            >
              <ShoppingBag className="w-3.5 h-3.5" />
              <span>Xử lý đơn hàng</span>
            </Link>
            <Link
              to="/products/new"
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-white/10 hover:bg-white/20 text-white text-xs font-semibold transition-colors"
            >
              <Plus className="w-3.5 h-3.5" />
              <span>Thêm sản phẩm</span>
            </Link>
          </div>

          <div className="absolute -right-8 -bottom-8 w-40 h-40 rounded-full bg-[#ff5636]/20 blur-2xl pointer-events-none" />
        </div>

        <div className="lg:col-span-7 grid grid-cols-1 sm:grid-cols-2 gap-4">
          <Link
            to="/orders"
            className="bg-white border border-slate-200 rounded-2xl p-5 hover:border-[#ff5636]/40 hover:shadow-sm transition-all flex items-center justify-between"
          >
            <div className="space-y-1">
              <div className="text-xs font-semibold text-slate-500">Tổng doanh thu</div>
              <div className="text-2xl font-extrabold text-[#ff5636]">
                {stats ? formatVND(stats.totalRevenue) : '...'}
              </div>
              <div className="text-[11px] text-slate-400">Không tính đơn đã hủy</div>
            </div>
            <div className="w-11 h-11 rounded-2xl bg-orange-50 text-[#ff5636] flex items-center justify-center shrink-0">
              <DollarSign className="w-5 h-5" />
            </div>
          </Link>

          <Link
            to="/orders"
            className="bg-white border border-slate-200 rounded-2xl p-5 hover:border-sky-300 hover:shadow-sm transition-all flex items-center justify-between"
          >
            <div className="space-y-1">
              <div className="text-xs font-semibold text-slate-500">Tổng đơn hàng</div>
              <div className="text-2xl font-extrabold text-slate-900">
                {stats ? stats.totalOrders : '...'}
              </div>
              <div className="text-[11px] text-amber-600 font-medium">
                {stats ? `${stats.waitingConfirmOrders} đơn chờ xác nhận` : '...'}
              </div>
            </div>
            <div className="w-11 h-11 rounded-2xl bg-sky-50 text-sky-600 flex items-center justify-center shrink-0">
              <ShoppingBag className="w-5 h-5" />
            </div>
          </Link>

          <Link
            to="/products"
            className="bg-white border border-slate-200 rounded-2xl p-5 hover:border-emerald-300 hover:shadow-sm transition-all flex items-center justify-between"
          >
            <div className="space-y-1">
              <div className="text-xs font-semibold text-slate-500">Sản phẩm</div>
              <div className="text-2xl font-extrabold text-slate-900">
                {products?.count ?? '...'}
              </div>
              <div className="text-[11px] text-slate-400">
                {lowStock ? `${lowStock.count} SKU sắp hết hàng` : 'Đang kinh doanh'}
              </div>
            </div>
            <div className="w-11 h-11 rounded-2xl bg-emerald-50 text-emerald-600 flex items-center justify-center shrink-0">
              <Package className="w-5 h-5" />
            </div>
          </Link>

          <Link
            to="/customers"
            className="bg-white border border-slate-200 rounded-2xl p-5 hover:border-purple-300 hover:shadow-sm transition-all flex items-center justify-between"
          >
            <div className="space-y-1">
              <div className="text-xs font-semibold text-slate-500">Khách hàng</div>
              <div className="text-2xl font-extrabold text-slate-900">
                {customers?.count ?? '...'}
              </div>
              <div className="text-[11px] text-slate-400">Tài khoản đã đăng ký</div>
            </div>
            <div className="w-11 h-11 rounded-2xl bg-purple-50 text-purple-600 flex items-center justify-center shrink-0">
              <Users className="w-5 h-5" />
            </div>
          </Link>
        </div>
      </div>

      {/* Middle Row: Revenue 7-day Bar Chart + Order Status Donut */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
        <div className="lg:col-span-8 bg-white border border-slate-200 rounded-2xl p-6 flex flex-col justify-between space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h2 className="text-base font-bold text-slate-900">Doanh thu 7 ngày gần nhất</h2>
              <p className="text-xs text-slate-500 mt-0.5">
                Tổng hợp giá trị đơn hàng hợp lệ theo ngày
              </p>
            </div>
            <div className="text-right">
              <div className="text-xs text-slate-400">7 ngày qua</div>
              <div className="text-base font-extrabold text-slate-900">
                {formatVND(dailyRevenue.reduce((sum, d) => sum + d.revenue, 0))}
              </div>
            </div>
          </div>

          <div className="h-56 flex items-end justify-between gap-3 pt-6 border-b border-slate-100 pb-2">
            {dailyRevenue.length === 0 ? (
              <div className="w-full h-full flex items-center justify-center text-xs text-slate-400">
                Đang tải biểu đồ doanh thu...
              </div>
            ) : (
              dailyRevenue.map((day, idx) => {
                const pct = Math.max(4, Math.round((day.revenue / maxDailyRevenue) * 100));
                const isToday = idx === dailyRevenue.length - 1;
                return (
                  <div
                    key={day.date}
                    className="flex-1 h-full flex flex-col items-center justify-end group relative"
                  >
                    <div className="opacity-0 group-hover:opacity-100 transition-opacity pointer-events-none absolute -top-2 z-10 bg-slate-900 text-white text-[11px] rounded-lg px-2.5 py-1.5 whitespace-nowrap shadow-lg">
                      <div className="font-bold">{formatVND(day.revenue)}</div>
                      <div className="text-slate-300">{day.orderCount} đơn hàng</div>
                    </div>
                    <div className="w-full max-w-[42px] flex-1 flex items-end">
                      <div
                        style={{ height: `${day.revenue > 0 ? pct : 3}%` }}
                        className={`w-full rounded-t-xl transition-all duration-300 ${
                          day.revenue === 0
                            ? 'bg-slate-100'
                            : isToday
                              ? 'bg-[#ff5636] group-hover:bg-[#e63e1c]'
                              : 'bg-sky-500/85 group-hover:bg-[#ff5636]'
                        }`}
                      />
                    </div>
                  </div>
                );
              })
            )}
          </div>

          <div className="flex items-center justify-between gap-3 px-1">
            {dailyRevenue.map((day, idx) => (
              <div
                key={day.date}
                className={`flex-1 text-center text-[11px] font-medium ${
                  idx === dailyRevenue.length - 1 ? 'text-[#ff5636] font-bold' : 'text-slate-500'
                }`}
              >
                {day.label}
              </div>
            ))}
          </div>
        </div>

        <div className="lg:col-span-4 bg-white border border-slate-200 rounded-2xl p-6 flex flex-col justify-between space-y-5">
          <div>
            <h2 className="text-base font-bold text-slate-900">Phân bổ đơn hàng</h2>
            <p className="text-xs text-slate-500 mt-0.5">Tỷ lệ xử lý trong 7 ngày qua</p>
          </div>

          <div className="flex items-center justify-center py-2">
            <div className="relative w-36 h-36 flex items-center justify-center">
              <svg className="w-36 h-36 -rotate-90" viewBox="0 0 132 132">
                <circle
                  cx="66"
                  cy="66"
                  r={radius}
                  fill="none"
                  stroke="#f1f5f9"
                  strokeWidth="16"
                />
                {segmentTotal > 0 &&
                  statusSegments.reduce<{ offset: number; nodes: React.ReactNode[] }>(
                    (acc, seg) => {
                      const len = (seg.count / segmentTotal) * circumference;
                      if (len > 0) {
                        acc.nodes.push(
                          <circle
                            key={seg.label}
                            cx="66"
                            cy="66"
                            r={radius}
                            fill="none"
                            stroke={seg.color}
                            strokeWidth="16"
                            strokeDasharray={`${len} ${circumference - len}`}
                            strokeDashoffset={-acc.offset}
                          />
                        );
                      }
                      acc.offset += len;
                      return acc;
                    },
                    { offset: 0, nodes: [] }
                  ).nodes}
              </svg>
              <div className="absolute inset-0 flex flex-col items-center justify-center text-center">
                <div className="text-2xl font-extrabold text-slate-900">
                  {weekly ? weekly.totalOrders : '...'}
                </div>
                <div className="text-[11px] text-slate-400">7 ngày qua</div>
              </div>
            </div>
          </div>

          <div className="space-y-2.5">
            {statusSegments.map((seg) => {
              const pct = segmentTotal > 0 ? Math.round((seg.count / segmentTotal) * 100) : 0;
              return (
                <div key={seg.label} className="flex items-center justify-between text-xs">
                  <div className="flex items-center gap-2">
                    <span className={`w-2.5 h-2.5 rounded-full ${seg.dotClass}`} />
                    <span className="font-medium text-slate-700">{seg.label}</span>
                  </div>
                  <div className="text-slate-600 font-semibold">
                    {seg.count}{' '}
                    <span className="text-slate-400 font-normal">({pct}%)</span>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      </div>

      {/* Bottom Row: Recent Orders + Inventory Alerts */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
        <div className="lg:col-span-7 bg-white border border-slate-200 rounded-2xl p-6 space-y-4">
          <div className="flex items-center justify-between">
            <div>
              <h2 className="text-base font-bold text-slate-900">Đơn hàng gần đây</h2>
              <p className="text-xs text-slate-500 mt-0.5">6 đơn hàng mới nhất trên hệ thống</p>
            </div>
            <Link
              to="/orders"
              className="inline-flex items-center gap-1 text-xs font-semibold text-[#ff5636] hover:underline"
            >
              <span>Xem tất cả</span>
              <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          {!recentOrders || recentOrders.items.length === 0 ? (
            <div className="py-8 text-center text-xs text-slate-400">
              Chưa có đơn hàng nào.
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse text-xs">
                <thead>
                  <tr className="border-b border-slate-200 text-slate-500 uppercase">
                    <th className="py-2 px-2 font-semibold">Mã đơn</th>
                    <th className="py-2 px-2 font-semibold">Khách hàng</th>
                    <th className="py-2 px-2 font-semibold">Trạng thái</th>
                    <th className="py-2 px-2 font-semibold text-right">Tổng tiền</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {recentOrders.items.map((o) => (
                    <tr
                      key={o.orderId}
                      onClick={() => navigate(`/orders/${o.orderId}`)}
                      className="hover:bg-slate-50 cursor-pointer transition-colors"
                    >
                      <td className="py-2.5 px-2 font-bold text-slate-900 whitespace-nowrap">
                        {o.orderNumber || `#${o.orderId}`}
                      </td>
                      <td className="py-2.5 px-2 text-slate-700">
                        <div className="font-medium truncate max-w-[160px]">{o.receiverName}</div>
                        <div className="text-[11px] text-slate-400">{o.paymentMethod}</div>
                      </td>
                      <td className="py-2.5 px-2 whitespace-nowrap">
                        <OrderStatusBadge status={o.status} />
                      </td>
                      <td className="py-2.5 px-2 text-right font-bold text-[#ff5636] whitespace-nowrap">
                        {formatVND(o.total)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>

        <div className="lg:col-span-5 bg-white border border-slate-200 rounded-2xl p-6 space-y-4">
          <div className="flex items-center justify-between gap-2">
            <div>
              <h2 className="text-base font-bold text-slate-900">Cảnh báo tồn kho</h2>
              <p className="text-xs text-slate-500 mt-0.5">
                {outOfStock ? `${outOfStock.count} hết hàng` : '...'} •{' '}
                {lowStock ? `${lowStock.count} sắp hết` : '...'}
              </p>
            </div>
            <Link
              to="/inventory"
              className="inline-flex items-center gap-1 text-xs font-semibold text-[#ff5636] hover:underline"
            >
              <span>Quản lý kho</span>
              <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          {!lowStock || lowStock.data.length === 0 ? (
            <div className="py-8 flex flex-col items-center justify-center gap-2 text-xs text-slate-400">
              <Boxes className="w-6 h-6 text-emerald-500" />
              <span>Không có SKU nào dưới ngưỡng cảnh báo.</span>
            </div>
          ) : (
            <div className="divide-y divide-slate-100">
              {lowStock.data.map((item) => (
                <div key={item.variantId} className="py-2.5 flex items-center justify-between gap-3">
                  <div className="flex items-center gap-2.5 min-w-0">
                    {item.imageUrl ? (
                      <img
                        src={item.imageUrl}
                        alt={item.productName || item.sku}
                        className="w-9 h-9 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
                      />
                    ) : (
                      <div className="w-9 h-9 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
                        <Package className="w-4 h-4 text-slate-400" />
                      </div>
                    )}
                    <div className="min-w-0">
                      <div className="text-xs font-semibold text-slate-900 truncate">
                        {item.productName || item.sku}
                      </div>
                      <div className="text-[11px] text-slate-400 truncate">SKU: {item.sku}</div>
                    </div>
                  </div>
                  <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-amber-500 text-white shrink-0">
                    <AlertTriangle className="w-3 h-3" />
                    <span>Còn {item.availableQuantity}</span>
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
