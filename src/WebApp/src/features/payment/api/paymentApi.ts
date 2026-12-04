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

export const paymentApi = {
  createStripeCheckoutSession: async (orderId: number): Promise<CheckoutSessionResponse> => {
    const response = await apiClient.post<CheckoutSessionResponse>('/payments/stripe/checkout-session', {
      orderId,
    });
    return response.data;
  },

  getOrderPaymentStatus: async (orderId: number): Promise<OrderPaymentStatusResponse> => {
    const response = await apiClient.get<OrderPaymentStatusResponse>(`/payments/orders/${orderId}`);
    return response.data;
  },
};
