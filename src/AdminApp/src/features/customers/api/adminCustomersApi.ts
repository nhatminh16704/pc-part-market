import { apiClient } from '@/lib/axios';

export type UserAccountStatus = 'ACTIVE' | 'LOCKED' | 'BANNED';

export interface CustomerProfileDto {
  id: string;
  email: string;
  firstName: string | null;
  lastName: string | null;
  phoneNumber: string | null;
  avatarUrl: string | null;
  gender: string | null;
  dateOfBirth: string | null;
  createdAt: string;
  updatedAt: string | null;
  status: UserAccountStatus | string;
  userType: string;
}

export interface CustomerListResponse {
  pageIndex: number;
  pageSize: number;
  count: number;
  data: CustomerProfileDto[];
}

export const adminCustomersApi = {
  getCustomers: async (params: {
    q?: string;
    pageIndex?: number;
    pageSize?: number;
  }): Promise<CustomerListResponse> => {
    const response = await apiClient.get<CustomerListResponse>('/admin/customers', { params });
    return response.data;
  },

  getCustomerById: async (id: string): Promise<CustomerProfileDto> => {
    const response = await apiClient.get<CustomerProfileDto>(`/admin/customers/${id}`);
    return response.data;
  },

  updateCustomerStatus: async (id: string, status: UserAccountStatus): Promise<void> => {
    await apiClient.put(`/admin/customers/${id}/status`, { status });
  },
};

