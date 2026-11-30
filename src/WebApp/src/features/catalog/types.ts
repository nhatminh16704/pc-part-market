export interface ProductImage {
  id: string;
  imageUrl: string;
  isMain: boolean;
}

export interface ProductVariant {
  id: string;
  productId: string;
  price: number;
  quantity: number;
  sku: string;
  model?: string;
  imageUrl?: string;
  description?: string;
  warrantyMonths: number;
  barcode?: string;
  status: string;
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

export interface Product {
  id: string;
  name: string;
  seoName: string;
  brandId?: string;
  brand?: Brand;
  categoryId: string;
  category?: Category;
  specifications?: Record<string, string | number | boolean>;
  specsNormalized?: Record<string, any>;
  description?: string;
  status: string;
  variants: ProductVariant[];
  images: ProductImage[];
}

export type ProductSortBy = 'name_asc' | 'name_desc' | 'price_asc' | 'price_desc';

export interface ProductFilterParams {
  pageIndex?: number;
  pageSize?: number;
  name?: string;
  brandId?: string;
  categoryId?: string;
  sortBy?: ProductSortBy;
}
