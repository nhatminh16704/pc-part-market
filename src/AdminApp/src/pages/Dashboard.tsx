import React from 'react';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, Boxes, Package, ShoppingBag, Users } from 'lucide-react';
import { Link } from 'react-router-dom';
import { adminOrdersApi } from '@/features/orders/api/adminOrdersApi';
import { adminCatalogApi } from '@/features/catalog/api/adminCatalogApi';
import { adminInventoryApi } from '@/features/inventory/api/adminInventoryApi';
import { adminCustomersApi } from '@/features/customers/api/adminCustomersApi';

export const Dashboard: React.FC = () => {
  const { data: waitingOrders } = useQuery({
    queryKey: ['admin', 'dashboard', 'waiting-orders'],
    queryFn: () => adminOrdersApi.getOrders({ status: 'WaitingConfirm', page: 1, pageSize: 1 }),
  });

  const { data: products } = useQuery({
    queryKey: ['admin', 'dashboard', 'products'],
    queryFn: () => adminCatalogApi.getProducts({ pageIndex: 0, pageSize: 1 }),
  });

  const { data: lowStock } = useQuery({
    queryKey: ['admin', 'dashboard', 'low-stock'],
    queryFn: () =>
      adminInventoryApi.getStockItems({
        status: 'low_stock',
        pageIndex: 0,
        pageSize: 1,
      }),
  });

  const { data: customers } = useQuery({
    queryKey: ['admin', 'dashboard', 'customers'],
    queryFn: () => adminCustomersApi.getCustomers({ pageIndex: 0, pageSize: 1 }),
  });

  const STATS = [
    {
      to: '/orders',
      title: 'Đơn chờ xác nhận',
      value: waitingOrders?.totalCount ?? '...',
      desc: 'Đơn COD & đã thanh toán chờ duyệt giao',
      icon: ShoppingBag,
      color: 'bg-sky-50 text-sky-600',
    },
    {
      to: '/products',
      title: 'Sản phẩm',
      value: products?.count ?? '...',
      desc: 'Tổng số sản phẩm đang kinh doanh',
      icon: Package,
      color: 'bg-orange-50 text-[#ff5636]',
    },
    {
      to: '/inventory',
      title: 'SKU sắp hết hàng',
      value: lowStock?.count ?? '...',
      desc: 'Số SKU dưới ngưỡng cảnh báo tồn kho',
      icon: AlertTriangle,
      color: 'bg-amber-50 text-amber-600',
    },
    {
      to: '/customers',
      title: 'Khách hàng',
      value: customers?.count ?? '...',
      desc: 'Tổng số tài khoản khách hàng',
      icon: Users,
      color: 'bg-emerald-50 text-emerald-600',
    },
  ];

  const MODULES = [
    { to: '/orders', title: 'Quản lý Đơn hàng', desc: 'Duyệt đơn, giao hàng và hủy đơn.', icon: ShoppingBag },
    { to: '/products', title: 'Quản lý Sản phẩm', desc: 'Xem, lọc, thêm và xóa sản phẩm.', icon: Package },
    { to: '/inventory', title: 'Quản lý Tồn kho', desc: 'Nhập kho, điều chỉnh tồn và lịch sử.', icon: Boxes },
    { to: '/customers', title: 'Quản lý Khách hàng', desc: 'Tra cứu thông tin khách hàng.', icon: Users },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-extrabold text-slate-900">Tổng quan quản trị</h1>
        <p className="text-sm text-slate-500 mt-1">
          Số liệu hoạt động hiện tại của toàn hệ thống PC Part Market.
        </p>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {STATS.map(({ to, title, value, desc, icon: Icon, color }) => (
          <Link
            key={to}
            to={to}
            className="bg-white border border-slate-200 rounded-2xl p-5 hover:border-[#ff5636]/50 hover:shadow-sm transition-all space-y-3"
          >
            <div className="flex items-center justify-between">
              <span className="text-xs font-semibold text-slate-500">{title}</span>
              <div className={`w-9 h-9 rounded-xl flex items-center justify-center ${color}`}>
                <Icon className="w-4 h-4" />
              </div>
            </div>
            <div className="text-3xl font-extrabold text-slate-900">{value}</div>
            <p className="text-xs text-slate-500">{desc}</p>
          </Link>
        ))}
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {MODULES.map(({ to, title, desc, icon: Icon }) => (
          <Link
            key={to}
            to={to}
            className="bg-white border border-slate-200 rounded-2xl p-4 hover:border-slate-300 transition-all flex items-start gap-3"
          >
            <div className="w-9 h-9 rounded-xl bg-slate-100 text-slate-700 flex items-center justify-center shrink-0">
              <Icon className="w-4 h-4" />
            </div>
            <div>
              <h2 className="text-sm font-bold text-slate-900">{title}</h2>
              <p className="text-xs text-slate-500 mt-0.5">{desc}</p>
            </div>
          </Link>
        ))}
      </div>
    </div>
  );
};
