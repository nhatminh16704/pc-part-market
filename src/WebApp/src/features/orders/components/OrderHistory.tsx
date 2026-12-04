import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { CreditCard, Loader2, Package, RefreshCw, XCircle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ordersApi, type OrderSummary } from '@/features/orders/api/ordersApi';
import { paymentApi } from '@/features/payment/api/paymentApi';
import { formatVND } from '@/utils/format';

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  Pending: { label: 'Đang xử lý kho', className: 'bg-slate-100 text-slate-700' },
  AwaitingPayment: { label: 'Chờ thanh toán', className: 'bg-amber-100 text-amber-800' },
  StockConfirmed: { label: 'Đã xác nhận kho', className: 'bg-sky-100 text-sky-800' },
  Paid: { label: 'Đã thanh toán', className: 'bg-emerald-100 text-emerald-800' },
  Shipped: { label: 'Đang giao hàng', className: 'bg-indigo-100 text-indigo-800' },
  Delivered: { label: 'Đã giao', className: 'bg-emerald-100 text-emerald-800' },
  Cancelled: { label: 'Đã hủy', className: 'bg-rose-100 text-rose-700' },
};

export const OrderHistory: React.FC = () => {
  const queryClient = useQueryClient();
  const [payingOrderId, setPayingOrderId] = useState<number | null>(null);
  const [cancellingOrderId, setCancellingOrderId] = useState<number | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const { data: orders, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['orders', 'me'],
    queryFn: ordersApi.getMyOrders,
    refetchInterval: (query) => {
      const hasPending = query.state.data?.some((o) => o.status === 'Pending');
      return hasPending ? 1500 : false;
    },
  });

  const handlePay = async (order: OrderSummary) => {
    setActionError(null);
    setPayingOrderId(order.orderId);
    try {
      const { checkoutUrl } = await paymentApi.createStripeCheckoutSession(order.orderId);
      window.location.assign(checkoutUrl);
    } catch (err: any) {
      const msg = err?.response?.data;
      setActionError(typeof msg === 'string' ? msg : 'Không thể tạo phiên thanh toán Stripe.');
      setPayingOrderId(null);
    }
  };

  const handleCancel = async (orderId: number) => {
    setActionError(null);
    setCancellingOrderId(orderId);
    try {
      await ordersApi.cancelOrder(orderId);
      await queryClient.invalidateQueries({ queryKey: ['orders', 'me'] });
    } catch (err: any) {
      const msg = err?.response?.data;
      setActionError(typeof msg === 'string' ? msg : 'Không thể hủy đơn hàng.');
    } finally {
      setCancellingOrderId(null);
    }
  };

  if (isLoading) {
    return (
      <div className="bg-white border border-slate-200 rounded-2xl p-8 flex items-center justify-center">
        <Loader2 className="w-5 h-5 animate-spin text-[#ff5636] mr-2" />
        <span className="text-sm text-slate-600">Đang tải danh sách đơn hàng...</span>
      </div>
    );
  }

  return (
    <div className="bg-white border border-slate-200 rounded-2xl shadow-sm p-6">
      <div className="flex items-center justify-between gap-3 mb-5">
        <div>
          <h2 className="text-lg font-bold text-slate-900">Đơn hàng của tôi</h2>
          <p className="text-xs text-slate-500 mt-0.5">
            Theo dõi trạng thái đơn hàng và thanh toán các đơn đang chờ.
          </p>
        </div>
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => void refetch()}
          disabled={isFetching}
        >
          <RefreshCw className={`w-3.5 h-3.5 mr-1.5 ${isFetching ? 'animate-spin' : ''}`} />
          Làm mới
        </Button>
      </div>

      {actionError && (
        <div className="mb-4 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {actionError}
        </div>
      )}

      {!orders || orders.length === 0 ? (
        <div className="py-12 text-center">
          <Package className="w-10 h-10 text-slate-300 mx-auto mb-3" />
          <p className="text-sm text-slate-500 mb-4">Bạn chưa có đơn hàng nào.</p>
          <Link to="/">
            <Button className="bg-[#ff5636] hover:bg-[#e63e1c] text-white">Mua sắm ngay</Button>
          </Link>
        </div>
      ) : (
        <div className="space-y-3">
          {orders.map((order) => {
            const badge = STATUS_BADGE[order.status] ?? {
              label: order.status,
              className: 'bg-slate-100 text-slate-700',
            };
            const canPayStripe =
              order.paymentMethod === 'STRIPE' && order.status === 'AwaitingPayment';
            const canCancel =
              order.status === 'Pending' ||
              order.status === 'AwaitingPayment' ||
              order.status === 'StockConfirmed';

            return (
              <div
                key={order.orderId}
                className="border border-slate-200 rounded-xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-4 hover:border-slate-300 transition-colors"
              >
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-bold text-slate-900">
                      {order.orderNumber || `#${order.orderId}`}
                    </span>
                    <span className={`text-xs font-semibold px-2.5 py-0.5 rounded-full ${badge.className}`}>
                      {badge.label}
                    </span>
                    <span className="text-xs font-medium px-2 py-0.5 rounded bg-slate-100 text-slate-600">
                      {order.paymentMethod}
                    </span>
                  </div>
                  <div className="text-xs text-slate-500">
                    Ngày đặt: {new Date(order.date).toLocaleString('vi-VN')} • Thanh toán: {order.paymentStatus}
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2.5 sm:justify-end">
                  <span className="text-base font-extrabold text-[#ff5636] mr-2">
                    {formatVND(order.total)}
                  </span>

                  {canPayStripe && (
                    <Button
                      type="button"
                      size="sm"
                      onClick={() => void handlePay(order)}
                      disabled={payingOrderId === order.orderId}
                      className="bg-[#ff5636] hover:bg-[#e63e1c] text-white"
                    >
                      <CreditCard className="w-3.5 h-3.5 mr-1.5" />
                      {payingOrderId === order.orderId ? 'Đang chuyển...' : 'Thanh toán Stripe'}
                    </Button>
                  )}

                  {canCancel && (
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() => void handleCancel(order.orderId)}
                      disabled={cancellingOrderId === order.orderId}
                    >
                      <XCircle className="w-3.5 h-3.5 mr-1.5" />
                      {cancellingOrderId === order.orderId ? 'Đang hủy...' : 'Hủy đơn'}
                    </Button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
};

