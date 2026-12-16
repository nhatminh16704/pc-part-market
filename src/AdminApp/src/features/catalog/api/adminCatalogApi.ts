import { apiClient } from '@/lib/axios';

export interface CatalogRef {
  id: string;
  name: string;
  seoName: string;
}

export interface ProductListItem {
  id: string;
  name: string;
  seoName: string;
  brand?: CatalogRef | null;
  category: CatalogRef;
  mainImageUrl?: string | null;
  price: number;
  warrantyMonths: number;
}

export interface PaginatedItems<T> {
  pageIndex: number;
  pageSize: number;
  count: number;
  data: T[];
}

export interface Brand {
  id: string;
  name: string;
  seoName: string;
  description?: string | null;
  imageUrl?: string | null;
  status?: string;
}

export interface Category {
  id: string;
  name: string;
  seoName: string;
  description?: string | null;
  parentId?: string | null;
  status?: string;
}

export interface SaveCategoryPayload {
  name: string;
  seoName: string;
  description?: string | null;
  parentId?: string | null;
  status?: string;
}

export interface SaveBrandPayload {
  name: string;
  seoName: string;
  description?: string | null;
  imageUrl?: string | null;
  status?: string;
}

export interface Banner {
  id: string;
  title: string;
  imageUrl: string;
  mobileImageUrl?: string | null;
  targetUrl?: string | null;
  placement: string;
  displayOrder: number;
  status: string;
  startAt?: string | null;
  endAt?: string | null;
}

export interface SaveBannerPayload {
  title: string;
  imageUrl: string;
  mobileImageUrl?: string | null;
  targetUrl?: string | null;
  placement: string;
  displayOrder: number;
  status?: string;
}

export interface CreateProductPayload {
  name: string;
  seoName: string;
  categoryId: string;
  brandId?: string | null;
  specifications?: string;
  description?: string;
  status?: string;
}

export interface UpdateProductPayload {
  name: string;
  seoName: string;
  categoryId: string;
  brandId?: string | null;
  specifications?: string;
  description?: string;
  status?: string;
}

export interface ProductVariantItem {
  id: string;
  sku: string;
  model?: string | null;
  price: number;
  imageUrl?: string | null;
  warrantyMonths: number;
  description?: string | null;
}

export interface ProductImageItem {
  id: string;
  imageUrl: string;
  isMain: boolean;
}

export interface ProductDetail {
  id: string;
  name: string;
  seoName: string;
  brand?: CatalogRef | null;
  category: CatalogRef;
  specifications?: string | null;
  description?: string | null;
  variants?: ProductVariantItem[];
  images?: ProductImageItem[];
}

export interface CreateVariantPayload {
  sku: string;
  price: number;
  initialQuantity: number;
  model?: string | null;
  imageUrl?: string | null;
  description?: string | null;
  warrantyMonths: number;
}

export interface UpdateVariantPayload {
  sku: string;
  price: number;
  model?: string | null;
  imageUrl?: string | null;
  description?: string | null;
  warrantyMonths: number;
}

export const adminCatalogApi = {
  getProducts: async (params: {
    pageIndex?: number;
    pageSize?: number;
    name?: string;
    categoryId?: string;
    brandId?: string;
  }): Promise<PaginatedItems<ProductListItem>> => {
    const response = await apiClient.get<PaginatedItems<ProductListItem>>('/catalog/products', {
      params,
    });
    return response.data;
  },

  getCategories: async (): Promise<Category[]> => {
    const response = await apiClient.get<Category[]>('/catalog/categories');
    return response.data;
  },

  getBrands: async (): Promise<Brand[]> => {
    const response = await apiClient.get<Brand[]>('/catalog/brands');
    return response.data;
  },

  createCategory: async (payload: SaveCategoryPayload): Promise<{ id: string }> => {
    const response = await apiClient.post<{ id: string }>('/admin/catalog/categories', payload);
    return response.data;
  },

  updateCategory: async (id: string, payload: SaveCategoryPayload): Promise<void> => {
    await apiClient.put(`/admin/catalog/categories/${id}`, payload);
  },

  deleteCategory: async (id: string): Promise<void> => {
    await apiClient.delete(`/admin/catalog/categories/${id}`);
  },

  createBrand: async (payload: SaveBrandPayload): Promise<{ id: string }> => {
    const response = await apiClient.post<{ id: string }>('/admin/catalog/brands', payload);
    return response.data;
  },

  updateBrand: async (id: string, payload: SaveBrandPayload): Promise<void> => {
    await apiClient.put(`/admin/catalog/brands/${id}`, payload);
  },

  deleteBrand: async (id: string): Promise<void> => {
    await apiClient.delete(`/admin/catalog/brands/${id}`);
  },

  getProductById: async (id: string): Promise<ProductDetail> => {
    const response = await apiClient.get<ProductDetail>(`/catalog/products/${id}`);
    return response.data;
  },

  createProduct: async (payload: CreateProductPayload): Promise<{ id: string }> => {
    const response = await apiClient.post<{ id: string }>('/admin/catalog/products', payload);
    return response.data;
  },

  updateProduct: async (id: string, payload: UpdateProductPayload): Promise<void> => {
    await apiClient.put(`/admin/catalog/products/${id}`, payload);
  },

  deleteProduct: async (id: string): Promise<void> => {
    await apiClient.delete(`/admin/catalog/products/${id}`);
  },

  createVariant: async (productId: string, payload: CreateVariantPayload): Promise<void> => {
    await apiClient.post(`/admin/catalog/products/${productId}/variants`, payload);
  },

  updateVariant: async (variantId: string, payload: UpdateVariantPayload): Promise<void> => {
    await apiClient.put(`/admin/catalog/variants/${variantId}`, payload);
  },

  deleteVariant: async (variantId: string): Promise<void> => {
    await apiClient.delete(`/admin/catalog/variants/${variantId}`);
  },

  addProductImageByUrl: async (
    productId: string,
    imageUrl: string,
    isMain = false,
  ): Promise<void> => {
    await apiClient.post(`/admin/catalog/products/${productId}/images`, { imageUrl, isMain });
  },

  uploadProductImage: async (productId: string, file: File, isMain = false): Promise<void> => {
    const formData = new FormData();
    formData.append('file', file);
    formData.append('isMain', String(isMain));
    await apiClient.post(`/admin/catalog/products/${productId}/images/upload`, formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
  },

  setMainProductImage: async (productId: string, imageId: string): Promise<void> => {
    await apiClient.put(`/admin/catalog/products/${productId}/images/${imageId}/main`);
  },

  deleteProductImage: async (productId: string, imageId: string): Promise<void> => {
    await apiClient.delete(`/admin/catalog/products/${productId}/images/${imageId}`);
  },

  getBanners: async (): Promise<Banner[]> => {
    const response = await apiClient.get<Banner[]>('/admin/catalog/banners');
    return response.data;
  },

  createBanner: async (payload: SaveBannerPayload): Promise<Banner> => {
    const response = await apiClient.post<Banner>('/admin/catalog/banners', payload);
    return response.data;
  },

  updateBanner: async (id: string, payload: SaveBannerPayload): Promise<void> => {
    await apiClient.put(`/admin/catalog/banners/${id}`, payload);
  },

  deleteBanner: async (id: string): Promise<void> => {
    await apiClient.delete(`/admin/catalog/banners/${id}`);
  },
};

