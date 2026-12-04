import React, { useEffect, useState } from 'react';
import { Link, Navigate, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { AlertCircle, CheckCircle2, Clock, CreditCard, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/features/auth/hooks/useAuth';
import { paymentApi, type OrderPaymentStatusResponse } from '@/features/payment/api/paymentApi';
import { formatVND } from '@/utils/format';

export const OrderResult: React.FC = () => {
  const { isAuthenticated, isLoading: isAuthLoading } = useAuth();
  const location = useLocation();
  const { orderId } = useParams<{ orderId: string }>();
  const [searchParams] = useSearchParams();
  const paymentParam = searchParams.get('payment');

  const numericOrderId = Number(orderId);
  const [payment, setPayment] = useState<OrderPaymentStatusResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [redirecting, setRedirecting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (isAuthLoading || !isAuthenticated) {
      return;
    }

    if (!Number.isInteger(numericOrderId) || numericOrderId <= 0) {
      setError('Mã đơn hàng không hợp lệ.');
      setLoading(false);
      return;
    }

    let cancelled = false;
    let pollTimer: number | undefined;

    const fetchStatus = async (attempt = 1) => {
      try {
        const data = await paymentApi.getOrderPaymentStatus(numericOrderId);
        if (cancelled) return;
        setPayment(data);
        setLoading(false);

        const isWaitingWebhook =
          paymentParam === 'success' &&
          (data.status === 'Pending' || data.status === 'AwaitingPayment') &&
          attempt < 10;

        if (isWaitingWebhook) {
          pollTimer = window.setTimeout(() => void fetchStatus(attempt + 1), 1500);
        }
      } catch (err: any) {
        if (cancelled) return;
        setError(err?.response?.data || 'Không tìm thấy thông tin thanh toán cho đơn hàng này.');
        setLoading(false);
      }
    };

    void fetchStatus();

    return () => {
      cancelled = true;
      if (pollTimer) window.clearTimeout(pollTimer);
    };
  }, [isAuthLoading, isAuthenticated, numericOrderId, paymentParam]);

  if (isAuthLoading) {
    return (
      <div className="max-w-xl mx-auto px-6 py-20 text-center">
        <Loader2 className="w-10 h-10 animate-spin text-[#ff5636] mx-auto mb-4" />
        <p className="text-sm text-slate-600">Đang xác thực phiên đăng nhập...</p>
      </div>
    );
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: `${location.pathname}${location.search}` }} replace />;
  }

  const handlePayWithStripe = async () => {
    setRedirecting(true);
    setError(null);
    try {
      const { checkoutUrl } = await paymentApi.createStripeCheckoutSession(numericOrderId);
      window.location.assign(checkoutUrl);
    } catch (err: any) {
      setError(err?.response?.data || 'Không thể mở trang thanh toán Stripe.');
      setRedirecting(false);
    }
  };

  if (loading) {
    return (
      <div className="max-w-xl mx-auto px-6 py-20 text-center">
        <Loader2 className="w-10 h-10 animate-spin text-[#ff5636] mx-auto mb-4" />
        <p className="text-sm text-slate-600">Đang kiểm tra trạng thái thanh toán...</p>
      </div>
    );
  }

  const isSucceeded = payment?.status === 'Succeeded';
  const isExpiredOrFailed = payment?.status === 'Expired' || payment?.status === 'Failed' || payment?.status === 'Refunded';
  const canPay = payment && (payment.status === 'AwaitingPayment' || payment.status === 'Pending');

  return (
    <div className="max-w-2xl mx-auto px-6 py-16">
      <div className="bg-white border border-slate-200 rounded-2xl p-8 text-center shadow-sm">
        {isSucceeded ? (
          <>
            <div className="w-16 h-16 rounded-full bg-emerald-50 text-emerald-600 flex items-center justify-center mx-auto mb-4">
              <CheckCircle2 className="w-9 h-9" />
            </div>
            <h1 className="text-2xl font-extrabold text-slate-900 mb-2">Thanh toán thành công!</h1>
            <p className="text-sm text-slate-600 mb-6">
              Cảm ơn bạn! Giao dịch cho đơn hàng đã được xác nhận.
            </p>
          </>
        ) : isExpiredOrFailed ? (
          <>
            <div className="w-16 h-16 rounded-full bg-rose-50 text-rose-600 flex items-center justify-center mx-auto mb-4">
              <AlertCircle className="w-9 h-9" />
            </div>
            <h1 className="text-2xl font-extrabold text-slate-900 mb-2">Thanh toán không hoàn tất</h1>
            <p className="text-sm text-slate-600 mb-6">
              Phiên thanh toán đã hết hạn hoặc bị hủy.
            </p>
          </>
        ) : (
          <>
            <div className="w-16 h-16 rounded-full bg-amber-50 text-amber-600 flex items-center justify-center mx-auto mb-4">
              <Clock className="w-9 h-9" />
            </div>
            <h1 className="text-2xl font-extrabold text-slate-900 mb-2">
              {paymentParam === 'success' ? 'Đang xác nhận thanh toán...' : 'Chờ thanh toán'}
            </h1>
            <p className="text-sm text-slate-600 mb-6">
              {paymentParam === 'success'
                ? 'Hệ thống đang chờ webhook xác nhận từ Stripe. Vui lòng đợi trong giây lát.'
                : 'Đơn hàng đang chờ bạn hoàn tất thanh toán qua Stripe.'}
            </p>
          </>
        )}

        {error && (
          <div className="mb-6 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
            {String(error)}
          </div>
        )}

        {payment && (
          <div className="bg-slate-50 border border-slate-200 rounded-xl p-4 mb-6 text-sm space-y-1.5">
            <div className="flex justify-between">
              <span className="text-slate-500">Mã đơn hàng:</span>
              <span className="font-bold text-slate-900">{payment.orderNumber || `#${payment.orderId}`}</span>
            </div>
            <div className="flex justify-between">
              <span className="text-slate-500">Số tiền:</span>
              <span className="font-bold text-slate-900">{formatVND(payment.amount)}</span>
            </div>
            <div className="flex justify-between">
              <span className="text-slate-500">Trạng thái:</span>
              <span className="font-semibold text-slate-800">{payment.status}</span>
            </div>
          </div>
        )}

        <div className="flex flex-col sm:flex-row gap-3 justify-center">
          {canPay && (
            <Button
              onClick={() => void handlePayWithStripe()}
              disabled={redirecting}
              className="bg-[#ff5636] hover:bg-[#e63e1c] text-white"
            >
              <CreditCard className="w-4 h-4 mr-2" />
              {redirecting ? 'Đang chuyển sang Stripe...' : 'Thanh toán qua Stripe'}
            </Button>
          )}
          <Link to="/account?tab=orders">
            <Button variant="outline" className="w-full sm:w-auto">
              Xem đơn hàng của tôi
            </Button>
          </Link>
          <Link to="/">
            <Button variant="ghost" className="w-full sm:w-auto">
              Về trang chủ
            </Button>
          </Link>
        </div>
      </div>
    </div>
  );
};

