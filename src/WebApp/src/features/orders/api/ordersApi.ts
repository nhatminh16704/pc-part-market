import { apiClient } from '@/lib/axios';

export interface OrderItemSummary {
  productId: string;
  variantId: string;
  sku: string;
  productName: string;
  units: number;
  unitPrice: number;
  discount: number;
  pictureUrl?: string | null;
}

export interface OrderSummary {
  orderId: number;
  orderNumber: string;
  date: string;
  status: string;
  paymentMethod: string;
  paymentStatus: string;
  total: number;
  orderItems: OrderItemSummary[];
}

export interface OrderStatusHistoryDto {
  fromStatus?: string | null;
  toStatus: string;
  note?: string | null;
  changedBy: string;
  createdAt: string;
}

export interface OrderDetail {
  orderId: number;
  orderNumber: string;
  date: string;
  status: string;
  paymentMethod: string;
  paymentStatus: string;
  paymentExpiresAt?: string | null;
  description?: string | null;
  receiverName: string;
  receiverPhone: string;
  province: string;
  district: string;
  ward: string;
  streetAddress: string;
  postalCode?: string | null;
  orderItems: OrderItemSummary[];
  statusHistories: OrderStatusHistoryDto[];
  total: number;
}

export const ordersApi = {
  getMyOrders: async (): Promise<OrderSummary[]> => {
    const response = await apiClient.get<OrderSummary[]>('/orders');
    return response.data;
  },

  getOrderById: async (orderId: number): Promise<OrderDetail> => {
    const response = await apiClient.get<OrderDetail>(`/orders/${orderId}`);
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

