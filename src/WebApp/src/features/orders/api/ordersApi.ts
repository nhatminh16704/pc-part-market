import { apiClient } from '@/lib/axios';

export interface OrderSummary {
  orderId: number;
  orderNumber: string;
  date: string;
  status: string;
  paymentMethod: string;
  paymentStatus: string;
  total: number;
}

export const ordersApi = {
  getMyOrders: async (): Promise<OrderSummary[]> => {
    const response = await apiClient.get<OrderSummary[]>('/orders');
    return response.data;
  },

  cancelOrder: async (orderId: number): Promise<void> => {
    await apiClient.put(
      '/orders/cancel',
      { orderNumber: orderId },
      { headers: { 'x-requestid': crypto.randomUUID() } }
    );
  },
};
