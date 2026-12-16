import { useQuery } from '@tanstack/react-query';
import { catalogApi } from '../api/catalogApi';
import type { ProductFilterParams } from '../types';

export const useProducts = (params: ProductFilterParams = {}) => {
  return useQuery({
    queryKey: ['products', params],
    queryFn: () => catalogApi.getProducts(params),
  });
};

export const useBrands = (categoryId?: string) => {
  return useQuery({
    queryKey: ['brands', categoryId ?? 'all'],
    queryFn: () => catalogApi.getBrands(categoryId),
  });
};

export const useCategories = () => {
  return useQuery({
    queryKey: ['categories'],
    queryFn: () => catalogApi.getCategories(),
  });
};

export const useBanners = (placement = 'HERO') => {
  return useQuery({
    queryKey: ['banners', placement],
    queryFn: () => catalogApi.getBanners(placement),
  });
};

export const useProduct = (id: string | undefined) => {
  return useQuery({
    queryKey: ['product', id],
    queryFn: () => (id ? catalogApi.getProductById(id) : null),
    enabled: Boolean(id),
  });
};

export const useProductBySeo = (seoName: string | undefined) => {
  return useQuery({
    queryKey: ['product-seo', seoName],
    queryFn: () => (seoName ? catalogApi.getProductBySeoName(seoName) : null),
    enabled: Boolean(seoName),
  });
};

export const useVariantAvailability = (variantIds: string[]) => {
  return useQuery({
    queryKey: ['variant-availability', ...variantIds],
    queryFn: () => catalogApi.getVariantAvailability(variantIds),
    enabled: variantIds.length > 0,
    staleTime: 0,
  });
};
