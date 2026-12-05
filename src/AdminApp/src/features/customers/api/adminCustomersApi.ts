import { apiClient } from '@/lib/axios';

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
    const response = await apiClient.get<CustomerListResponse>('/customers/admin', { params });
    return response.data;
  },
};

