import { apiClient } from '@/lib/axios';

export interface CheckoutSessionResponse {
  checkoutUrl: string;
  expiresAt: string | null;
}

export interface OrderPaymentStatusResponse {
  orderId: number;
  orderNumber: string;
  status: 'AwaitingPayment' | 'Pending' | 'Succeeded' | 'Failed' | 'Expired' | 'Refunded' | string;
  amount: number;
  currency: string;
  checkoutUrl: string | null;
  expiresAt: string | null;
  paidAt: string | null;
}

const delay = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

export const paymentApi = {
  createStripeCheckoutSession: async (orderId: number): Promise<CheckoutSessionResponse> => {
    const response = await apiClient.post<CheckoutSessionResponse>('/payments/stripe/checkout-session', {
      orderId,
    });
    return response.data;
  },

  createStripeCheckoutSessionWithRetry: async (
    orderId: number,
    maxAttempts = 25,
    intervalMs = 800
  ): Promise<CheckoutSessionResponse> => {
    for (let attempt = 1; attempt <= maxAttempts; attempt++) {
      try {
        return await paymentApi.createStripeCheckoutSession(orderId);
      } catch (err: any) {
        const status = err?.response?.status;
        if (status === 404 && attempt < maxAttempts) {
          await delay(intervalMs);
          continue;
        }
        throw err;
      }
    }
    throw new Error('Không thể khởi tạo phiên thanh toán Stripe. Vui lòng thử lại.');
  },

  getOrderPaymentStatus: async (orderId: number): Promise<OrderPaymentStatusResponse> => {
    const response = await apiClient.get<OrderPaymentStatusResponse>(`/payments/orders/${orderId}`);
    return response.data;
  },
};

