import React, { useEffect, useState } from 'react';
import { Link, Navigate, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowLeft,
  CheckCircle2,
  Clock,
  CreditCard,
  Loader2,
  MapPin,
  Package,
  XCircle,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/features/auth/hooks/useAuth';
import { ordersApi } from '@/features/orders/api/ordersApi';
import { OrderStatusBadge } from '@/features/orders/components/OrderStatusBadge';
import { PaymentCountdown } from '@/features/orders/components/PaymentCountdown';
import { paymentApi } from '@/features/payment/api/paymentApi';
import { formatVND } from '@/utils/format';

const HISTORY_STATUS_LABEL: Record<string, string> = {
  Pending: 'Đã tạo đơn hàng',
  StockConfirmed: 'Đã xác nhận tồn kho',
  AwaitingPayment: 'Chờ thanh toán',
  Paid: 'Đã thanh toán',
  Shipped: 'Chờ giao hàng',
  Delivered: 'Đã giao thành công',
  Cancelled: 'Đã hủy đơn',
};

const HISTORY_NOTE_MAP: Record<string, string> = {
  'Order created.': 'Đơn hàng đã được tạo.',
  'All the items were confirmed with available stock.': 'Tất cả sản phẩm đã được xác nhận còn hàng.',
  'Stock confirmed, awaiting payment.': 'Đã giữ hàng, đang chờ thanh toán.',
  'Payment confirmed.': 'Thanh toán đã được xác nhận.',
  'Payment failed.': 'Thanh toán thất bại.',
  'Payment session expired.': 'Hết thời hạn thanh toán.',
  'The order was shipped.': 'Đơn hàng đã được bàn giao vận chuyển.',
  'The order was delivered.': 'Đơn hàng đã được giao thành công.',
  'The order was cancelled.': 'Đơn hàng đã bị hủy.',
};

const formatHistoryNote = (note?: string | null): string | null => {
  if (!note) return null;
  if (HISTORY_NOTE_MAP[note]) return HISTORY_NOTE_MAP[note];
  if (note.startsWith("The product items don't have stock:")) {
    return note.replace("The product items don't have stock:", 'Sản phẩm không đủ tồn kho:');
  }
  return note;
};

export const OrderDetail: React.FC = () => {
  const { isAuthenticated, isLoading: isAuthLoading } = useAuth();
  const location = useLocation();
  const { orderId } = useParams<{ orderId: string }>();
  const [searchParams] = useSearchParams();
  const paymentParam = searchParams.get('payment');
  const queryClient = useQueryClient();

  const numericOrderId = Number(orderId);
  const [redirecting, setRedirecting] = useState(false);
  const [cancelling, setCancelling] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [webhookPollCount, setWebhookPollCount] = useState(0);

  const {
    data: order,
    isLoading,
    isError,
    refetch,
  } = useQuery({
    queryKey: ['orders', 'detail', numericOrderId],
    queryFn: () => ordersApi.getOrderById(numericOrderId),
    enabled: !isAuthLoading && isAuthenticated && Number.isInteger(numericOrderId) && numericOrderId > 0,
  });

  useEffect(() => {
    if (!order) return;
    const shouldPoll =
      (order.status === 'Pending' ||
        (paymentParam === 'success' && order.status === 'AwaitingPayment')) &&
      webhookPollCount < 12;

    if (!shouldPoll) return;

    const timer = window.setTimeout(() => {
      setWebhookPollCount((c) => c + 1);
      void refetch();
    }, 1500);

    return () => window.clearTimeout(timer);
  }, [order, paymentParam, webhookPollCount, refetch]);

  if (isAuthLoading) {
    return (
      <div className="max-w-3xl mx-auto px-6 py-20 text-center">
        <Loader2 className="w-8 h-8 animate-spin text-[#ff5636] mx-auto mb-3" />
        <p className="text-sm text-slate-600">Đang xác thực phiên đăng nhập...</p>
      </div>
    );
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: `${location.pathname}${location.search}` }} replace />;
  }

  if (!Number.isInteger(numericOrderId) || numericOrderId <= 0) {
    return (
      <div className="max-w-3xl mx-auto px-6 py-16 text-center">
        <p className="text-slate-600 mb-4">Mã đơn hàng không hợp lệ.</p>
        <Link to="/account">
          <Button variant="outline">Quay lại đơn hàng của tôi</Button>
        </Link>
      </div>
    );
  }

  if (isLoading) {
    return (
      <div className="max-w-4xl mx-auto px-6 py-20 text-center">
        <Loader2 className="w-8 h-8 animate-spin text-[#ff5636] mx-auto mb-3" />
        <p className="text-sm text-slate-600">Đang tải chi tiết đơn hàng...</p>
      </div>
    );
  }

  if (isError || !order) {
    return (
      <div className="max-w-3xl mx-auto px-6 py-16 text-center">
        <p className="text-slate-700 font-semibold mb-4">Không tìm thấy đơn hàng.</p>
        <Link to="/account">
          <Button variant="outline">Quay lại đơn hàng của tôi</Button>
        </Link>
      </div>
    );
  }

  const canPayStripe = order.paymentMethod === 'STRIPE' && order.status === 'AwaitingPayment';
  const canCancel =
    order.status === 'Pending' ||
    order.status === 'AwaitingPayment' ||
    order.status === 'StockConfirmed';

  const handlePayWithStripe = async () => {
    setActionError(null);
    setRedirecting(true);
    try {
      const { checkoutUrl } = await paymentApi.createStripeCheckoutSession(order.orderId);
      window.location.assign(checkoutUrl);
    } catch (err: any) {
      const msg = err?.response?.data;
      setActionError(typeof msg === 'string' ? msg : 'Không thể mở trang thanh toán.');
      setRedirecting(false);
    }
  };

  const handleCancel = async () => {
    setActionError(null);
    setCancelling(true);
    try {
      await ordersApi.cancelOrder(order.orderId);
      await queryClient.invalidateQueries({ queryKey: ['orders'] });
      await refetch();
    } catch (err: any) {
      const msg = err?.response?.data;
      setActionError(typeof msg === 'string' ? msg : 'Không thể hủy đơn hàng.');
    } finally {
      setCancelling(false);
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
    <div className="max-w-4xl mx-auto px-6 py-8 space-y-6">
      <div className="flex items-center justify-between gap-4">
        <Link
          to="/account"
          className="inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-[#ff5636]"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Quay lại đơn hàng của tôi</span>
        </Link>
      </div>

      {paymentParam === 'success' && order.status === 'Paid' && (
        <div className="rounded-2xl border border-emerald-200 bg-emerald-50 p-4 flex items-center gap-3 text-emerald-800">
          <CheckCircle2 className="w-5 h-5 shrink-0" />
          <div className="text-sm font-medium">
            Thanh toán thành công! Đơn hàng của bạn đã được xác nhận.
          </div>
        </div>
      )}

      {paymentParam === 'success' && order.status === 'AwaitingPayment' && (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-4 flex items-center gap-3 text-amber-800">
          <Clock className="w-5 h-5 shrink-0" />
          <div className="text-sm font-medium">
            Đang chờ xác nhận thanh toán...
          </div>
        </div>
      )}

      {paymentParam === 'cancelled' && order.status === 'AwaitingPayment' && (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800">
          Bạn đã hủy thanh toán. Đơn hàng vẫn đang chờ thanh toán — bạn có thể thanh toán lại bên dưới.
        </div>
      )}

      {actionError && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {actionError}
        </div>
      )}

      <div className="bg-white border border-slate-200 rounded-2xl shadow-sm p-6 space-y-6">
        <div className="flex flex-wrap items-start justify-between gap-4 pb-5 border-b border-slate-100">
          <div className="space-y-1">
            <div className="flex flex-wrap items-center gap-2.5">
              <h1 className="text-xl font-extrabold text-slate-900">
                {order.orderNumber || `Đơn hàng #${order.orderId}`}
              </h1>
              <OrderStatusBadge status={order.status} />
              {canPayStripe && order.paymentExpiresAt && (
                <PaymentCountdown expiresAt={order.paymentExpiresAt} />
              )}
            </div>
            <p className="text-xs text-slate-500">
              Ngày đặt: {new Date(order.date).toLocaleString('vi-VN')} • Phương thức: {order.paymentMethod} • Thanh toán: {order.paymentStatus}
            </p>
            {order.description && (
              <p className="text-xs text-slate-600">{order.description}</p>
            )}
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {canPayStripe && (
              <Button
                type="button"
                onClick={() => void handlePayWithStripe()}
                disabled={redirecting}
                className="bg-[#ff5636] hover:bg-[#e63e1c] text-white"
              >
                <CreditCard className="w-4 h-4 mr-1.5" />
                {redirecting ? 'Đang chuyển đến trang thanh toán...' : 'Thanh toán'}
              </Button>
            )}
            {canCancel && (
              <Button
                type="button"
                variant="outline"
                onClick={() => void handleCancel()}
                disabled={cancelling}
              >
                <XCircle className="w-4 h-4 mr-1.5" />
                {cancelling ? 'Đang hủy...' : 'Hủy đơn'}
              </Button>
            )}
          </div>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div className="bg-slate-50 border border-slate-200/80 rounded-xl p-4 space-y-1.5">
            <div className="flex items-center gap-2 text-sm font-bold text-slate-900 mb-2">
              <MapPin className="w-4 h-4 text-[#ff5636]" />
              <span>Địa chỉ nhận hàng</span>
            </div>
            <p className="text-sm font-semibold text-slate-800">{order.receiverName}</p>
            <p className="text-xs text-slate-600">{order.receiverPhone}</p>
            <p className="text-xs text-slate-600 leading-relaxed">{fullAddress}</p>
          </div>

          <div className="bg-slate-50 border border-slate-200/80 rounded-xl p-4 flex flex-col justify-between">
            <div className="text-sm font-bold text-slate-900 mb-2">Tổng thanh toán</div>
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
          <h2 className="text-sm font-bold text-slate-900 mb-3">Sản phẩm trong đơn</h2>
          <div className="divide-y divide-slate-100 border border-slate-200 rounded-xl px-4">
            {order.orderItems.map((item) => (
              <div key={item.variantId} className="flex items-center gap-3.5 py-3">
                {item.pictureUrl ? (
                  <img
                    src={item.pictureUrl}
                    alt={item.productName}
                    className="w-14 h-14 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
                  />
                ) : (
                  <div className="w-14 h-14 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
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
              {order.statusHistories.map((h, idx) => {
                const statusLabel = HISTORY_STATUS_LABEL[h.toStatus] ?? h.toStatus;
                const noteText = formatHistoryNote(h.note);
                return (
                  <div key={`${h.toStatus}-${idx}`} className="relative">
                    <span className="w-2.5 h-2.5 rounded-full bg-[#ff5636] absolute -left-[21px] top-1.5" />
                    <div className="flex flex-wrap items-center gap-2 text-xs">
                      <span className="font-bold text-slate-800">{statusLabel}</span>
                      <span className="text-slate-400">•</span>
                      <span className="text-slate-500">{new Date(h.createdAt).toLocaleString('vi-VN')}</span>
                    </div>
                    {noteText && <p className="text-xs text-slate-600 mt-0.5">{noteText}</p>}
                  </div>
                );
              })}
            </div>
          </div>
        )}
      </div>
    </div>
  );
};

