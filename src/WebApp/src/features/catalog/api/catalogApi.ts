import { apiClient } from '@/lib/axios';
import type { PaginatedItems } from '@/types/api';
import type { Banner, Brand, Category, Product, ProductFilterParams, ProductListItem } from '../types';

interface SearchProductItemDto {
  id: string;
  name: string;
  seoName: string;
  brandId?: string | null;
  brandName?: string | null;
  brandSeoName?: string | null;
  categoryId: string;
  categoryName: string;
  categorySeoName: string;
  mainImageUrl?: string | null;
  defaultVariantId?: string | null;
  price: number;
  maxPrice: number;
  warrantyMonths: number;
  gpuVendor?: string | null;
  specifications?: Record<string, string> | null;
}

interface SearchProductsResponse {
  pageIndex: number;
  pageSize: number;
  count: number;
  data: SearchProductItemDto[];
}

export interface AutocompleteItem {
  id: string;
  name: string;
  seoName: string;
  mainImageUrl?: string | null;
  price: number;
}

export const catalogApi = {
  getProducts: async (params: ProductFilterParams = {}): Promise<PaginatedItems<ProductListItem>> => {
    const queryParams: Record<string, string | number> = {
      pageIndex: params.pageIndex ?? 0,
      pageSize: params.pageSize ?? 12,
    };

    if (params.name?.trim()) queryParams.name = params.name.trim();
    if (params.brandId) queryParams.brandId = params.brandId;
    if (params.categoryId) queryParams.categoryId = params.categoryId;
    if (params.sortBy) queryParams.sortBy = params.sortBy;
    if (params.minPrice !== undefined) queryParams.minPrice = params.minPrice;
    if (params.maxPrice !== undefined) queryParams.maxPrice = params.maxPrice;
    if (params.gpuVendor) queryParams.gpuVendor = params.gpuVendor;

    // Primary: query Search.API (Elasticsearch)
    try {
      const searchParams: Record<string, string | number> = {
        ...queryParams,
      };
      if (params.name?.trim()) {
        searchParams.q = params.name.trim();
        delete searchParams.name;
      }

      const res = await apiClient.get<SearchProductsResponse>('/search/products', { params: searchParams });
      return {
        pageIndex: res.data.pageIndex,
        pageSize: res.data.pageSize,
        count: res.data.count,
        data: res.data.data.map((item) => ({
          id: item.id,
          name: item.name,
          seoName: item.seoName,
          brand: item.brandId && item.brandName && item.brandSeoName
            ? { id: item.brandId, name: item.brandName, seoName: item.brandSeoName }
            : null,
          category: {
            id: item.categoryId,
            name: item.categoryName,
            seoName: item.categorySeoName,
          },
          mainImageUrl: item.mainImageUrl ?? null,
          defaultVariantId: item.defaultVariantId ?? null,
          price: item.price,
          warrantyMonths: item.warrantyMonths,
          specifications: item.specifications ?? undefined,
        })),
      };
    } catch (searchErr) {
      console.warn('Search API unavailable, falling back to catalog API:', searchErr);
    }

    // Fallback: Catalog.API
    try {
      const res = await apiClient.get<PaginatedItems<ProductListItem>>('/catalog/products', { params: queryParams });
      return res.data;
    } catch (err) {
      console.warn('API error fetching products, using mock fallback:', err);
      return getFallbackProducts();
    }
  },

  getAutocomplete: async (q: string, limit = 6): Promise<AutocompleteItem[]> => {
    const trimmed = q.trim();
    if (trimmed.length < 2) return [];
    try {
      const res = await apiClient.get<AutocompleteItem[]>('/search/autocomplete', {
        params: { q: trimmed, limit },
      });
      return Array.isArray(res.data) ? res.data : [];
    } catch {
      return [];
    }
  },

  getProductById: async (id: string): Promise<Product | null> => {
    try {
      const res = await apiClient.get<Product>(`/catalog/products/${id}`);
      return res.data;
    } catch (err) {
      console.warn(`API error fetching product ${id}:`, err);
      return null;
    }
  },

  getProductBySeoName: async (seoName: string): Promise<Product | null> => {
    try {
      const res = await apiClient.get<Product>(`/catalog/products/seo/${seoName}`);
      return res.data;
    } catch (err) {
      console.warn(`API error fetching product seo ${seoName}:`, err);
      return null;
    }
  },

  getVariantAvailability: async (variantIds: string[]): Promise<Record<string, number>> => {
    if (variantIds.length === 0) return {};
    try {
      const res = await apiClient.post<Record<string, number>>(
        '/inventory/availability',
        { variantIds }
      );
      return res.data;
    } catch (err) {
      console.warn('API error fetching variant availability:', err);
      return {};
    }
  },

  getBrands: async (categoryId?: string): Promise<Brand[]> => {
    try {
      const res = await apiClient.get<Brand[]>('/catalog/brands', {
        params: categoryId ? { categoryId } : undefined,
      });
      return res.data;
    } catch (err) {
      console.warn('API error fetching brands, using mock fallback:', err);
      return [
        { id: '1', name: 'ASUS', seoName: 'asus', status: 'ACTIVE' },
        { id: '2', name: 'MSI', seoName: 'msi', status: 'ACTIVE' },
        { id: '3', name: 'GIGABYTE', seoName: 'gigabyte', status: 'ACTIVE' },
        { id: '4', name: 'Colorful', seoName: 'colorful', status: 'ACTIVE' },
        { id: '5', name: 'ZOTAC', seoName: 'zotac', status: 'ACTIVE' },
        { id: '6', name: 'ASRock', seoName: 'asrock', status: 'ACTIVE' },
      ];
    }
  },

  getCategories: async (): Promise<Category[]> => {
    try {
      const res = await apiClient.get<Category[]>('/catalog/categories');
      return res.data;
    } catch (err) {
      console.warn('API error fetching categories, using mock fallback:', err);
      return [
        { id: 'cat-vga', name: 'Card Màn Hình (VGA)', seoName: 'vga', status: 'ACTIVE' },
        { id: 'cat-cpu', name: 'Bộ Vi Xử Lý (CPU)', seoName: 'cpu', status: 'ACTIVE' },
        { id: 'cat-main', name: 'Bo Mạch Chủ (Mainboard)', seoName: 'mainboard', status: 'ACTIVE' },
        { id: 'cat-ram', name: 'Bộ Nhớ Trong (RAM)', seoName: 'ram', status: 'ACTIVE' },
        { id: 'cat-ssd', name: 'Ổ Cứng SSD/HDD', seoName: 'storage', status: 'ACTIVE' },
        { id: 'cat-psu', name: 'Nguồn Máy Tính (PSU)', seoName: 'psu', status: 'ACTIVE' },
        { id: 'cat-cooler', name: 'Tản Nhiệt PC', seoName: 'cooling', status: 'ACTIVE' },
        { id: 'cat-case', name: 'Vỏ Case', seoName: 'case', status: 'ACTIVE' },
      ];
    }
  },

  getBanners: async (placement = 'HERO'): Promise<Banner[]> => {
    try {
      const res = await apiClient.get<Banner[]>('/catalog/banners', {
        params: { placement },
      });
      return res.data;
    } catch (err) {
      console.warn('API error fetching banners, using fallback:', err);
      return [];
    }
  },
};

const getFallbackProducts = (): PaginatedItems<ProductListItem> => {
  const dummy: ProductListItem[] = [
    {
      id: 'demo-1',
      name: 'VGA ASUS ROG Strix GeForce RTX 4090 OC Edition 24GB GDDR6X',
      seoName: 'asus-rog-strix-rtx-4090-oc-24gb',
      brand: { id: '1', name: 'ASUS', seoName: 'asus' },
      category: { id: 'cat-vga', name: 'Card Màn Hình (VGA)', seoName: 'vga' },
      mainImageUrl: 'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?auto=format&fit=crop&w=800&q=80',
      defaultVariantId: 'var-1',
      price: 52990000,
      warrantyMonths: 36,
      specifications: { 'Bộ nhớ': '24GB GDDR6X', 'Bus': '384-bit', 'Xung nhịp': '2640 MHz', 'Cổng': 'HDMI 2.1a x 2, DP 1.4a x 3' },
    },
    {
      id: 'demo-2',
      name: 'CPU Intel Core i9-14900KS (Up to 6.2GHz | 24 Nhân 32 Luồng | 36MB Cache)',
      seoName: 'intel-core-i9-14900ks',
      brand: { id: '7', name: 'Intel', seoName: 'intel' },
      category: { id: 'cat-cpu', name: 'Bộ Vi Xử Lý (CPU)', seoName: 'cpu' },
      mainImageUrl: 'https://images.unsplash.com/photo-1555680202-c86f0e12f086?auto=format&fit=crop&w=800&q=80',
      defaultVariantId: 'var-2',
      price: 17490000,
      warrantyMonths: 36,
      specifications: { 'Số nhân': '24 (8P + 16E)', 'Số luồng': '32', 'Tần số Turbo': '6.2 GHz', 'TDP': '150W - 253W' },
    },
  ];

  return {
    pageIndex: 0,
    pageSize: 12,
    count: dummy.length,
    data: dummy,
  };
};
