export interface CatalogRef {
  id: string;
  name: string;
  seoName: string;
}

export interface ProductImage {
  id: string;
  imageUrl: string;
  isMain: boolean;
}

export interface ProductVariant {
  id: string;
  sku: string;
  model?: string;
  price: number;
  imageUrl?: string;
  warrantyMonths: number;
  description?: string;
}

export interface Brand {
  id: string;
  name: string;
  seoName: string;
  description?: string;
  imageUrl?: string;
  status: string;
}

export interface Category {
  id: string;
  name: string;
  seoName: string;
  description?: string;
  parentId?: string;
  status: string;
}

export interface ProductListItem {
  id: string;
  name: string;
  seoName: string;
  brand?: CatalogRef | null;
  category: CatalogRef;
  mainImageUrl?: string | null;
  defaultVariantId?: string | null;
  price: number;
  warrantyMonths: number;
  specifications?: Record<string, string | number | boolean> | string;
}

export interface Product {
  id: string;
  name: string;
  seoName: string;
  brand?: CatalogRef | null;
  category?: CatalogRef;
  specifications?: Record<string, string | number | boolean> | string;
  description?: string;
  variants: ProductVariant[];
  images: ProductImage[];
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
}

export type ProductSortBy = '' | 'name_asc' | 'name_desc' | 'price_asc' | 'price_desc';

export type GpuVendorFilter = '' | 'nvidia' | 'amd' | 'intel';

export interface ProductFilterParams {
  pageIndex?: number;
  pageSize?: number;
  name?: string;
  brandId?: string;
  categoryId?: string;
  sortBy?: ProductSortBy;
  minPrice?: number;
  maxPrice?: number;
  gpuVendor?: GpuVendorFilter;
}
