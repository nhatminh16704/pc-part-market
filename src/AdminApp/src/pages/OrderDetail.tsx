import React, { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, CheckCircle2, Loader2, MapPin, Package, Truck, XCircle } from 'lucide-react';
import { adminOrdersApi } from '@/features/orders/api/adminOrdersApi';
import { OrderStatusBadge } from '@/features/orders/components/OrderStatusBadge';
import { formatVND } from '@/lib/format';

export const OrderDetail: React.FC = () => {
  const { orderId } = useParams<{ orderId: string }>();
  const numericOrderId = Number(orderId);
  const queryClient = useQueryClient();

  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  const { data: order, isLoading, isError, refetch } = useQuery({
    queryKey: ['admin', 'orders', 'detail', numericOrderId],
    queryFn: () => adminOrdersApi.getOrderById(numericOrderId),
    enabled: Number.isInteger(numericOrderId) && numericOrderId > 0,
  });

  if (isLoading) {
    return (
      <div className="py-20 flex items-center justify-center">
        <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
        <span className="text-sm text-slate-600">Đang tải chi tiết đơn hàng...</span>
      </div>
    );
  }

  if (isError || !order) {
    return (
      <div className="bg-white border border-slate-200 rounded-2xl p-8 text-center">
        <p className="text-sm font-semibold text-slate-700 mb-3">Không tìm thấy đơn hàng.</p>
        <Link to="/orders" className="text-xs font-semibold text-[#ff5636] hover:underline">
          Quay lại danh sách đơn hàng
        </Link>
      </div>
    );
  }

  const canShip =
    order.status === 'Paid' ||
    (order.paymentMethod === 'COD' && order.status === 'StockConfirmed');
  const canDeliver = order.status === 'Shipped';
  const canCancel =
    order.status === 'Pending' ||
    order.status === 'AwaitingPayment' ||
    order.status === 'StockConfirmed';

  const runAction = async (fn: (id: number) => Promise<void>) => {
    setActionError(null);
    setBusy(true);
    try {
      await fn(order.orderId);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'orders'] });
      await refetch();
    } catch (err: any) {
      const msg = err?.response?.data?.detail || err?.response?.data || 'Thao tác thất bại.';
      setActionError(typeof msg === 'string' ? msg : 'Thao tác thất bại.');
    } finally {
      setBusy(false);
    }
  };

  const fullAddress = [
    order.streetAddress,
    order.ward,
    order.district,
    order.province,
    order.postalCode,
  ]
    .filter(Boolean)
    .join(', ');

  return (
    <div className="space-y-5 max-w-5xl">
      <Link
        to="/orders"
        className="inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-[#ff5636]"
      >
        <ArrowLeft className="w-4 h-4" />
        <span>Quay lại danh sách đơn hàng</span>
      </Link>

      {actionError && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {actionError}
        </div>
      )}

      <div className="bg-white border border-slate-200 rounded-2xl p-6 space-y-6">
        <div className="flex flex-wrap items-start justify-between gap-4 pb-5 border-b border-slate-100">
          <div className="space-y-1">
            <div className="flex flex-wrap items-center gap-2.5">
              <h1 className="text-xl font-extrabold text-slate-900">
                {order.orderNumber || `Đơn hàng #${order.orderId}`}
              </h1>
              <OrderStatusBadge status={order.status} />
            </div>
            <p className="text-xs text-slate-500">
              Ngày đặt: {new Date(order.date).toLocaleString('vi-VN')} • Phương thức: {order.paymentMethod} • Thanh toán: {order.paymentStatus}
            </p>
            {order.description && <p className="text-xs text-slate-600">{order.description}</p>}
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {canShip && (
              <button
                type="button"
                disabled={busy}
                onClick={() => void runAction(adminOrdersApi.shipOrder)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-indigo-600 hover:bg-indigo-700 text-white text-xs font-semibold disabled:opacity-50 cursor-pointer"
              >
                <Truck className="w-4 h-4" />
                <span>Xác nhận giao hàng</span>
              </button>
            )}
            {canDeliver && (
              <button
                type="button"
                disabled={busy}
                onClick={() => void runAction(adminOrdersApi.deliverOrder)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-semibold disabled:opacity-50 cursor-pointer"
              >
                <CheckCircle2 className="w-4 h-4" />
                <span>Xác nhận đã giao</span>
              </button>
            )}
            {canCancel && (
              <button
                type="button"
                disabled={busy}
                onClick={() => void runAction(adminOrdersApi.cancelOrder)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl border border-rose-200 bg-rose-50 hover:bg-rose-100 text-rose-700 text-xs font-semibold disabled:opacity-50 cursor-pointer"
              >
                <XCircle className="w-4 h-4" />
                <span>Hủy đơn</span>
              </button>
            )}
          </div>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-5">
          <div className="bg-slate-50 border border-slate-200/80 rounded-xl p-4 space-y-1">
            <div className="flex items-center gap-1.5 text-sm font-bold text-slate-900 mb-2">
              <MapPin className="w-4 h-4 text-[#ff5636]" />
              <span>Thông tin giao hàng</span>
            </div>
            <p className="text-sm font-semibold text-slate-800">{order.receiverName}</p>
            <p className="text-xs text-slate-600">{order.receiverPhone}</p>
            <p className="text-xs text-slate-600 leading-relaxed">{fullAddress}</p>
          </div>

          <div className="bg-slate-50 border border-slate-200/80 rounded-xl p-4 flex flex-col justify-between">
            <div className="text-sm font-bold text-slate-900 mb-2">Tổng giá trị đơn</div>
            <div className="space-y-1 text-sm">
              <div className="flex justify-between text-slate-600">
                <span>Số lượng sản phẩm</span>
                <span>{order.orderItems.reduce((sum, i) => sum + i.units, 0)}</span>
              </div>
              <div className="flex justify-between items-baseline pt-2 border-t border-slate-200">
                <span className="font-semibold text-slate-800">Tổng cộng</span>
                <span className="text-xl font-extrabold text-[#ff5636]">{formatVND(order.total)}</span>
              </div>
            </div>
          </div>
        </div>

        <div>
          <h2 className="text-sm font-bold text-slate-900 mb-3">Danh sách sản phẩm</h2>
          <div className="divide-y divide-slate-100 border border-slate-200 rounded-xl px-4">
            {order.orderItems.map((item) => (
              <div key={item.variantId} className="flex items-center gap-3 py-3">
                {item.pictureUrl ? (
                  <img
                    src={item.pictureUrl}
                    alt={item.productName}
                    className="w-12 h-12 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
                  />
                ) : (
                  <div className="w-12 h-12 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
                    <Package className="w-5 h-5 text-slate-400" />
                  </div>
                )}
                <div className="min-w-0 flex-1">
                  <p className="text-sm font-semibold text-slate-900">{item.productName}</p>
                  <p className="text-xs text-slate-500">
                    SKU: {item.sku} • Đơn giá: {formatVND(item.unitPrice)} • SL: x{item.units}
                  </p>
                </div>
                <div className="text-sm font-bold text-slate-900 shrink-0">
                  {formatVND(item.unitPrice * item.units - item.discount)}
                </div>
              </div>
            ))}
          </div>
        </div>

        {order.statusHistories.length > 0 && (
          <div>
            <h2 className="text-sm font-bold text-slate-900 mb-3">Lịch sử trạng thái</h2>
            <div className="space-y-2.5 border-l-2 border-slate-200 pl-4 ml-1.5">
              {order.statusHistories.map((h, idx) => (
                <div key={`${h.toStatus}-${idx}`} className="relative">
                  <span className="w-2.5 h-2.5 rounded-full bg-[#ff5636] absolute -left-[21px] top-1.5" />
                  <div className="flex flex-wrap items-center gap-2 text-xs">
                    <span className="font-bold text-slate-800">{h.toStatus}</span>
                    <span className="text-slate-400">•</span>
                    <span className="text-slate-500">{new Date(h.createdAt).toLocaleString('vi-VN')}</span>
                    <span className="text-slate-400">•</span>
                    <span className="text-slate-500">by {h.changedBy}</span>
                  </div>
                  {h.note && <p className="text-xs text-slate-600 mt-0.5">{h.note}</p>}
                </div>
              ))}
            </div>
          </div>
        )}
      </div>
    </div>
  );
};
