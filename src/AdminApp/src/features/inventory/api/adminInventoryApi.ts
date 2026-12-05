import { apiClient } from '@/lib/axios';

export interface StockItemDto {
  variantId: string;
  sku: string;
  quantityOnHand: number;
  reservedQuantity: number;
  availableQuantity: number;
  minThreshold: number;
  isLowStock: boolean;
  updatedAt: string;
  productName?: string | null;
  imageUrl?: string | null;
}

export interface PaginatedStockItems {
  pageIndex: number;
  pageSize: number;
  count: number;
  data: StockItemDto[];
}

export type StockStatusFilter = 'all' | 'in_stock' | 'low_stock' | 'out_of_stock';
export type StockSortOption = 'sku' | 'available_asc' | 'available_desc' | 'updated_desc';

export interface StockMovementDto {
  id: string;
  variantId: string;
  type: string;
  quantityDelta: number;
  balanceAfter: number;
  referenceId?: string | null;
  note?: string | null;
  createdAt: string;
}

export const adminInventoryApi = {
  getStockItems: async (params: {
    pageIndex?: number;
    pageSize?: number;
    status?: StockStatusFilter;
    search?: string;
    categoryId?: string;
    brandId?: string;
    sort?: StockSortOption;
  }): Promise<PaginatedStockItems> => {
    const response = await apiClient.get<PaginatedStockItems>('/admin/inventory', {
      params,
    });
    return response.data;
  },

  getMovements: async (variantId: string, limit = 50): Promise<StockMovementDto[]> => {
    const response = await apiClient.get<StockMovementDto[]>(
      `/admin/inventory/${variantId}/movements`,
      {
        params: { limit },
      }
    );
    return response.data;
  },

  inboundStock: async (
    variantId: string,
    payload: { quantity: number; note?: string; referenceId?: string }
  ): Promise<StockItemDto> => {
    const response = await apiClient.post<StockItemDto>(
      `/admin/inventory/${variantId}/inbound`,
      payload
    );
    return response.data;
  },

  adjustStock: async (
    variantId: string,
    payload: { newQuantityOnHand: number; minThreshold?: number; note?: string }
  ): Promise<StockItemDto> => {
    const response = await apiClient.post<StockItemDto>(
      `/admin/inventory/${variantId}/adjust`,
      payload
    );
    return response.data;
  },
};

