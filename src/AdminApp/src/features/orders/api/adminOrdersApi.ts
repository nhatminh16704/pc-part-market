import { apiClient } from '@/lib/axios';

export interface AdminOrderSummary {
  orderId: number;
  orderNumber: string;
  date: string;
  status: string;
  paymentMethod: string;
  paymentStatus: string;
  receiverName: string;
  receiverPhone: string;
  shortAddress: string;
  total: number;
  totalUnits: number;
}

export interface AdminOrdersPageResult {
  items: AdminOrderSummary[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface OrderItemDto {
  productId: string;
  variantId: string;
  sku: string;
  productName: string;
  units: number;
  unitPrice: number;
  discount: number;
  pictureUrl?: string | null;
}

export interface OrderStatusHistoryDto {
  fromStatus?: string | null;
  toStatus: string;
  note?: string | null;
  changedBy: string;
  createdAt: string;
}

export interface AdminOrderDetail {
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
  orderItems: OrderItemDto[];
  statusHistories: OrderStatusHistoryDto[];
  total: number;
}

export interface CustomerOrderStats {
  totalOrders: number;
  completedOrders: number;
  cancelledOrders: number;
  totalSpent: number;
  averageOrderValue: number;
  lastOrderDate?: string | null;
}

export interface DailyRevenuePoint {
  date: string;
  label: string;
  revenue: number;
  orderCount: number;
}

export interface OrderBreakdownStats {
  totalOrders: number;
  waitingConfirmOrders: number;
  shippedOrders: number;
  deliveredOrders: number;
  cancelledOrders: number;
}

export interface AdminDashboardStats {
  totalRevenue: number;
  todayRevenue: number;
  totalOrders: number;
  waitingConfirmOrders: number;
  shippedOrders: number;
  deliveredOrders: number;
  cancelledOrders: number;
  weeklyBreakdown: OrderBreakdownStats;
  dailyRevenue: DailyRevenuePoint[];
}

export const adminOrdersApi = {
  getOrders: async (params: {
    status?: string;
    search?: string;
    customerId?: string;
    page?: number;
    pageSize?: number;
  }): Promise<AdminOrdersPageResult> => {
    const response = await apiClient.get<AdminOrdersPageResult>('/admin/orders', { params });
    return response.data;
  },

  getOrderById: async (orderId: number): Promise<AdminOrderDetail> => {
    const response = await apiClient.get<AdminOrderDetail>(`/admin/orders/${orderId}`);
    return response.data;
  },

  getCustomerOrderStats: async (customerId: string): Promise<CustomerOrderStats> => {
    const response = await apiClient.get<CustomerOrderStats>(
      `/admin/orders/customer-stats/${customerId}`
    );
    return response.data;
  },

  getDashboardStats: async (): Promise<AdminDashboardStats> => {
    const response = await apiClient.get<AdminDashboardStats>('/admin/orders/dashboard-stats');
    return response.data;
  },

  shipOrder: async (orderId: number): Promise<void> => {
    await apiClient.put(
      '/admin/orders/ship',
      { orderNumber: orderId },
      { headers: { 'x-requestid': crypto.randomUUID() } }
    );
  },

  deliverOrder: async (orderId: number): Promise<void> => {
    await apiClient.put(
      '/admin/orders/deliver',
      { orderNumber: orderId },
      { headers: { 'x-requestid': crypto.randomUUID() } }
    );
  },

  cancelOrder: async (orderId: number): Promise<void> => {
    await apiClient.put(
      '/admin/orders/cancel',
      { orderNumber: orderId },
      { headers: { 'x-requestid': crypto.randomUUID() } }
    );
  },
};

