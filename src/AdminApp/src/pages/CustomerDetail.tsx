import React, { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowLeft,
  Calendar,
  Clock,
  DollarSign,
  Eye,
  Loader2,
  Lock,
  Mail,
  Phone,
  ShoppingBag,
  TrendingUp,
  Unlock,
  User,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  adminCustomersApi,
  type UserAccountStatus,
} from '@/features/customers/api/adminCustomersApi';
import { adminOrdersApi } from '@/features/orders/api/adminOrdersApi';
import { OrderStatusBadge } from '@/features/orders/components/OrderStatusBadge';
import { formatVND } from '@/lib/format';

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  ACTIVE: { label: 'Hoạt động', className: 'bg-emerald-500 text-white' },
  LOCKED: { label: 'Đã khóa', className: 'bg-amber-500 text-white' },
  BANNED: { label: 'Bị cấm', className: 'bg-rose-500 text-white' },
};

export const CustomerDetail: React.FC = () => {
  const { customerId } = useParams<{ customerId: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [page, setPage] = useState(1);
  const pageSize = 10;
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  const {
    data: customer,
    isLoading: loadingCustomer,
    isError: customerError,
  } = useQuery({
    queryKey: ['admin', 'customers', customerId],
    queryFn: () => adminCustomersApi.getCustomerById(customerId!),
    enabled: Boolean(customerId),
  });

  const { data: ordersData, isLoading: loadingOrders } = useQuery({
    queryKey: ['admin', 'orders', 'by-customer', customerId, { page, pageSize }],
    queryFn: () =>
      adminOrdersApi.getOrders({
        customerId: customerId!,
        page,
        pageSize,
      }),
    enabled: Boolean(customerId),
  });

  const { data: stats } = useQuery({
    queryKey: ['admin', 'orders', 'customer-stats', customerId],
    queryFn: () => adminOrdersApi.getCustomerOrderStats(customerId!),
    enabled: Boolean(customerId),
  });

  const handleToggleStatus = async (nextStatus: UserAccountStatus) => {
    if (!customerId) return;
    const label = nextStatus === 'LOCKED' ? 'khóa' : 'mở khóa';
    if (!window.confirm(`Bạn có chắc muốn ${label} tài khoản này?`)) return;
    setBusy(true);
    setActionError(null);
    try {
      await adminCustomersApi.updateCustomerStatus(customerId, nextStatus);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'customers'] });
    } catch (err: any) {
      setActionError(err?.response?.data?.detail || `Không thể ${label} tài khoản.`);
    } finally {
      setBusy(false);
    }
  };

  if (loadingCustomer) {
    return (
      <div className="py-20 flex items-center justify-center">
        <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
        <span className="text-sm text-slate-500">Đang tải thông tin khách hàng...</span>
      </div>
    );
  }

  if (customerError || !customer) {
    return (
      <div className="space-y-4">
        <Link
          to="/customers"
          className="inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-[#ff5636]"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Quay lại danh sách khách hàng</span>
        </Link>
        <div className="bg-white border border-rose-200 rounded-2xl p-6 text-sm text-rose-700">
          Không tìm thấy khách hàng hoặc không thể tải dữ liệu.
        </div>
      </div>
    );
  }

  const fullName = [customer.lastName, customer.firstName].filter(Boolean).join(' ').trim();
  const statusKey = (customer.status || 'ACTIVE').toUpperCase();
  const badge = STATUS_BADGE[statusKey] ?? {
    label: statusKey,
    className: 'bg-slate-500 text-white',
  };
  const isActive = statusKey === 'ACTIVE';
  const isAdminAccount = (customer.userType || '').toUpperCase() === 'ADMIN';
  const totalPages = ordersData ? Math.max(1, Math.ceil(ordersData.totalCount / ordersData.pageSize)) : 1;

  return (
    <div className="space-y-5">
      <Link
        to="/customers"
        className="inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-[#ff5636]"
      >
        <ArrowLeft className="w-4 h-4" />
        <span>Quay lại danh sách khách hàng</span>
      </Link>

      {actionError && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {actionError}
        </div>
      )}

      <div className="bg-white border border-slate-200 rounded-2xl p-6">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="flex items-center gap-4">
            {customer.avatarUrl ? (
              <img
                src={customer.avatarUrl}
                alt={fullName || customer.email}
                className="w-16 h-16 rounded-full object-cover border border-slate-200"
              />
            ) : (
              <div className="w-16 h-16 rounded-full bg-slate-100 border border-slate-200 flex items-center justify-center">
                <User className="w-7 h-7 text-slate-400" />
              </div>
            )}
            <div className="space-y-1">
              <div className="flex flex-wrap items-center gap-2.5">
                <h1 className="text-xl font-extrabold text-slate-900">
                  {fullName || '(Chưa cập nhật tên)'}
                </h1>
                <span
                  className={`inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold ${badge.className}`}
                >
                  {badge.label}
                </span>
              </div>
              <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-slate-500">
                <span className="inline-flex items-center gap-1">
                  <Mail className="w-3.5 h-3.5" />
                  {customer.email}
                </span>
                {customer.phoneNumber && (
                  <span className="inline-flex items-center gap-1">
                    <Phone className="w-3.5 h-3.5" />
                    {customer.phoneNumber}
                  </span>
                )}
                <span className="inline-flex items-center gap-1">
                  <Calendar className="w-3.5 h-3.5" />
                  Tham gia: {new Date(customer.createdAt).toLocaleString('vi-VN')}
                </span>
              </div>
              <div className="flex flex-wrap items-center gap-4 text-xs text-slate-500 pt-0.5">
                <span>Giới tính: {customer.gender || '-'}</span>
                <span>Ngày sinh: {customer.dateOfBirth || '-'}</span>
              </div>
            </div>
          </div>

          {!isAdminAccount && (
            <div>
              {isActive ? (
                <Button
                  type="button"
                  variant="destructive"
                  size="md"
                  disabled={busy}
                  onClick={() => void handleToggleStatus('LOCKED')}
                >
                  <Lock className="w-4 h-4" />
                  <span>Khóa tài khoản</span>
                </Button>
              ) : (
                <Button
                  type="button"
                  variant="success"
                  size="md"
                  disabled={busy}
                  onClick={() => void handleToggleStatus('ACTIVE')}
                >
                  <Unlock className="w-4 h-4" />
                  <span>Mở khóa tài khoản</span>
                </Button>
              )}
            </div>
          )}
        </div>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500">Tổng chi tiêu</span>
            <div className="w-8 h-8 rounded-lg bg-orange-50 text-[#ff5636] flex items-center justify-center">
              <DollarSign className="w-4 h-4" />
            </div>
          </div>
          <div className="text-xl font-extrabold text-[#ff5636]">
            {stats ? formatVND(stats.totalSpent) : '...'}
          </div>
          <p className="text-[11px] text-slate-400">Không tính đơn đã hủy</p>
        </div>

        <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500">Tổng đơn hàng</span>
            <div className="w-8 h-8 rounded-lg bg-sky-50 text-sky-600 flex items-center justify-center">
              <ShoppingBag className="w-4 h-4" />
            </div>
          </div>
          <div className="text-xl font-extrabold text-slate-900">
            {stats ? stats.totalOrders : '...'}
          </div>
          <p className="text-[11px] text-slate-400">
            {stats ? `${stats.completedOrders} đã giao • ${stats.cancelledOrders} đã hủy` : '...'}
          </p>
        </div>

        <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500">Trung bình / đơn</span>
            <div className="w-8 h-8 rounded-lg bg-emerald-50 text-emerald-600 flex items-center justify-center">
              <TrendingUp className="w-4 h-4" />
            </div>
          </div>
          <div className="text-xl font-extrabold text-slate-900">
            {stats ? formatVND(stats.averageOrderValue) : '...'}
          </div>
          <p className="text-[11px] text-slate-400">Giá trị đơn hợp lệ trung bình</p>
        </div>

        <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500">Đơn gần nhất</span>
            <div className="w-8 h-8 rounded-lg bg-purple-50 text-purple-600 flex items-center justify-center">
              <Clock className="w-4 h-4" />
            </div>
          </div>
          <div className="text-xl font-extrabold text-slate-900">
            {stats
              ? stats.lastOrderDate
                ? new Date(stats.lastOrderDate).toLocaleDateString('vi-VN')
                : 'Chưa có'
              : '...'}
          </div>
          <p className="text-[11px] text-slate-400">
            {stats?.lastOrderDate
              ? new Date(stats.lastOrderDate).toLocaleTimeString('vi-VN')
              : 'Chưa phát sinh giao dịch'}
          </p>
        </div>
      </div>

      <div className="bg-white border border-slate-200 rounded-2xl p-6 space-y-4">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <ShoppingBag className="w-4 h-4 text-[#ff5636]" />
            <h2 className="text-base font-bold text-slate-900">
              Lịch sử đơn hàng ({ordersData?.totalCount ?? 0})
            </h2>
          </div>
        </div>

        {loadingOrders ? (
          <div className="py-12 flex items-center justify-center">
            <Loader2 className="w-5 h-5 animate-spin text-[#ff5636] mr-2" />
            <span className="text-sm text-slate-500">Đang tải lịch sử đơn hàng...</span>
          </div>
        ) : !ordersData || ordersData.items.length === 0 ? (
          <div className="py-10 text-center text-sm text-slate-500">
            Khách hàng này chưa có đơn hàng nào.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-xs text-slate-500 uppercase">
                  <th className="py-2.5 px-3 font-semibold">Mã đơn</th>
                  <th className="py-2.5 px-3 font-semibold">Địa chỉ</th>
                  <th className="py-2.5 px-3 font-semibold">Thanh toán</th>
                  <th className="py-2.5 px-3 font-semibold">Trạng thái</th>
                  <th className="py-2.5 px-3 font-semibold">Tổng tiền</th>
                  <th className="py-2.5 px-3 font-semibold">Ngày đặt</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {ordersData.items.map((o) => (
                  <tr
                    key={o.orderId}
                    onClick={() => navigate(`/orders/${o.orderId}`)}
                    className="hover:bg-slate-50 cursor-pointer transition-colors"
                  >
                    <td className="py-3 px-3 font-bold text-slate-900 whitespace-nowrap">
                      {o.orderNumber || `#${o.orderId}`}
                    </td>
                    <td
                      className="py-3 px-3 text-xs text-slate-600 max-w-[200px] truncate"
                      title={o.shortAddress}
                    >
                      {o.shortAddress || '-'}
                    </td>
                    <td className="py-3 px-3 whitespace-nowrap">
                      <span className="text-xs font-semibold px-2 py-0.5 rounded bg-slate-100 text-slate-700">
                        {o.paymentMethod}
                      </span>
                    </td>
                    <td className="py-3 px-3 whitespace-nowrap">
                      <OrderStatusBadge status={o.status} />
                    </td>
                    <td className="py-3 px-3 font-bold text-[#ff5636] whitespace-nowrap">
                      {formatVND(o.total)}
                      <div className="text-[11px] font-normal text-slate-500">
                        {o.totalUnits} sản phẩm
                      </div>
                    </td>
                    <td className="py-3 px-3 text-xs text-slate-500 whitespace-nowrap">
                      {new Date(o.date).toLocaleString('vi-VN')}
                    </td>
                    <td className="py-3 px-3 text-right whitespace-nowrap">
                      <Link
                        to={`/orders/${o.orderId}`}
                        onClick={(e) => e.stopPropagation()}
                        className="inline-flex items-center gap-1.5 h-8 px-3 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-slate-700 text-xs font-semibold shadow-xs"
                      >
                        <Eye className="w-3.5 h-3.5" />
                        <span>Xem</span>
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {ordersData && ordersData.totalCount > pageSize && (
          <div className="flex items-center justify-between pt-3 border-t border-slate-100 text-xs text-slate-600">
            <span>
              Tổng {ordersData.totalCount} đơn • Trang {page}/{totalPages}
            </span>
            <div className="flex gap-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
              >
                Trước
              </Button>
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Sau
              </Button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
};

