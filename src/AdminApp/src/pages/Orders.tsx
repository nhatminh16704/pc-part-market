import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Eye, Loader2, RefreshCw, Search, Truck } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminOrdersApi, type AdminOrderSummary } from '@/features/orders/api/adminOrdersApi';
import { OrderStatusBadge } from '@/features/orders/components/OrderStatusBadge';
import { formatVND } from '@/lib/format';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

const STATUS_TABS = [
  { value: '', label: 'Tất cả' },
  { value: 'WaitingConfirm', label: 'Chờ xác nhận' },
  { value: 'AwaitingPayment', label: 'Chờ thanh toán' },
  { value: 'Shipped', label: 'Chờ giao hàng' },
  { value: 'Delivered', label: 'Đã giao' },
  { value: 'Cancelled', label: 'Đã hủy' },
];

export const Orders: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const canManageOrders = hasPermission(user, 'orders.manage');

  const [status, setStatus] = useState('WaitingConfirm');
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [busyOrderId, setBusyOrderId] = useState<number | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const pageSize = 20;

  const { data, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'orders', { status, search, page, pageSize }],
    queryFn: () =>
      adminOrdersApi.getOrders({
        status: status || undefined,
        search: search || undefined,
        page,
        pageSize,
      }),
  });

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault();
    setPage(1);
    setSearch(searchInput.trim());
  };

  const canShip = (o: AdminOrderSummary) =>
    o.status === 'Paid' || (o.paymentMethod === 'COD' && o.status === 'StockConfirmed');

  const canDeliver = (o: AdminOrderSummary) => o.status === 'Shipped';

  const runAction = async (
    e: React.MouseEvent,
    orderId: number,
    fn: (id: number) => Promise<void>
  ) => {
    e.stopPropagation();
    setActionError(null);
    setBusyOrderId(orderId);
    try {
      await fn(orderId);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'orders'] });
    } catch (err: any) {
      const msg = err?.response?.data?.detail || err?.response?.data || 'Thao tác thất bại.';
      setActionError(typeof msg === 'string' ? msg : 'Thao tác thất bại.');
    } finally {
      setBusyOrderId(null);
    }
  };

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-900">Quản lý Đơn hàng</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Theo dõi tất cả đơn hàng và cập nhật trạng thái giao hàng.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void refetch()}
          disabled={isFetching}
          className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-slate-200 bg-white text-xs font-semibold text-slate-700 hover:bg-slate-50 cursor-pointer"
        >
          <RefreshCw className={`w-3.5 h-3.5 ${isFetching ? 'animate-spin' : ''}`} />
          <span>Làm mới</span>
        </button>
      </div>

      <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="inline-flex flex-wrap gap-1 bg-slate-100 p-1 rounded-xl">
            {STATUS_TABS.map((t) => (
              <button
                key={t.value || 'ALL'}
                type="button"
                onClick={() => {
                  setStatus(t.value);
                  setPage(1);
                }}
                className={`px-3 py-1.5 rounded-lg text-xs font-semibold transition-all cursor-pointer ${
                  status === t.value
                    ? 'bg-white text-[#ff5636] shadow-sm'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                {t.label}
              </button>
            ))}
          </div>

          <form onSubmit={handleSearch} className="flex items-center gap-2">
            <div className="relative">
              <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Mã đơn, tên, SĐT..."
                className="h-9 pl-9 pr-3 rounded-xl border border-slate-200 text-xs w-56 focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
              />
            </div>
            <button
              type="submit"
              className="h-9 px-3 rounded-xl bg-slate-900 text-white text-xs font-semibold hover:bg-slate-800 cursor-pointer"
            >
              Tìm
            </button>
          </form>
        </div>

        {actionError && (
          <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-2.5 text-xs text-rose-700">
            {actionError}
          </div>
        )}

        {isLoading ? (
          <div className="py-16 flex items-center justify-center">
            <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
            <span className="text-sm text-slate-500">Đang tải đơn hàng...</span>
          </div>
        ) : !data || data.items.length === 0 ? (
          <div className="py-12 text-center text-sm text-slate-500">
            Không tìm thấy đơn hàng nào.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-xs text-slate-500 uppercase">
                  <th className="py-2.5 px-3 font-semibold">Mã đơn</th>
                  <th className="py-2.5 px-3 font-semibold">Khách hàng</th>
                  <th className="py-2.5 px-3 font-semibold">Địa chỉ</th>
                  <th className="py-2.5 px-3 font-semibold">Thanh toán</th>
                  <th className="py-2.5 px-3 font-semibold">Trạng thái</th>
                  <th className="py-2.5 px-3 font-semibold">Tổng tiền</th>
                  <th className="py-2.5 px-3 font-semibold">Ngày đặt</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {data.items.map((o) => (
                  <tr
                    key={o.orderId}
                    onClick={() => navigate(`/orders/${o.orderId}`)}
                    className="hover:bg-slate-50 cursor-pointer transition-colors"
                  >
                    <td className="py-3 px-3 font-bold text-slate-900 whitespace-nowrap">
                      {o.orderNumber || `#${o.orderId}`}
                    </td>
                    <td className="py-3 px-3">
                      <div className="font-medium text-slate-800">{o.receiverName}</div>
                      <div className="text-xs text-slate-500">{o.receiverPhone}</div>
                    </td>
                    <td className="py-3 px-3 text-xs text-slate-600 max-w-[180px] truncate" title={o.shortAddress}>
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
                      <div className="inline-flex items-center justify-end gap-2">
                        {canManageOrders && canShip(o) && (
                          <Button
                            type="button"
                            variant="default"
                            size="sm"
                            disabled={busyOrderId === o.orderId}
                            onClick={(e) => void runAction(e, o.orderId, adminOrdersApi.shipOrder)}
                          >
                            <Truck className="w-3.5 h-3.5" />
                            <span>Xác nhận đơn</span>
                          </Button>
                        )}
                        {canManageOrders && canDeliver(o) && (
                          <Button
                            type="button"
                            variant="success"
                            size="sm"
                            disabled={busyOrderId === o.orderId}
                            onClick={(e) => void runAction(e, o.orderId, adminOrdersApi.deliverOrder)}
                          >
                            <CheckCircle2 className="w-3.5 h-3.5" />
                            <span>Đã giao</span>
                          </Button>
                        )}
                        <Link
                          to={`/orders/${o.orderId}`}
                          onClick={(e) => e.stopPropagation()}
                          className="inline-flex items-center gap-1.5 h-8 px-3 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-slate-700 text-xs font-semibold shadow-xs"
                        >
                          <Eye className="w-3.5 h-3.5" />
                          <span>Xem</span>
                        </Link>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {data && data.totalCount > pageSize && (
          <div className="flex items-center justify-between pt-3 border-t border-slate-100 text-xs text-slate-600">
            <span>
              Tổng {data.totalCount} đơn • Trang {page}/{totalPages}
            </span>
            <div className="flex gap-2">
              <button
                type="button"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
                className="px-3 py-1.5 rounded-lg border border-slate-200 disabled:opacity-50 hover:bg-slate-50 cursor-pointer"
              >
                Trước
              </button>
              <button
                type="button"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="px-3 py-1.5 rounded-lg border border-slate-200 disabled:opacity-50 hover:bg-slate-50 cursor-pointer"
              >
                Sau
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
};

