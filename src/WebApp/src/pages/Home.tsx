import React, { useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import { Hero } from '@/features/catalog/components/Hero';
import { BrandBar } from '@/features/catalog/components/BrandBar';
import { CategorySliderSection } from '@/features/catalog/components/CategorySliderSection';
import { useBrands, useCategories } from '@/features/catalog/hooks/useCatalog';

// Priority order: popular core PC parts & newly seeded gaming gear first
const CATEGORY_PRIORITY: string[] = [
  'vga-card-man-hinh',
  'cpu-bo-vi-xu-ly',
  'mainboard-bo-mach-chu',
  'ram-bo-nho-trong',
  'o-cung-ssd',
  'keyboard',
  'mouse',
  'headset',
  'monitor-man-hinh',
  'psu-nguon-may-tinh',
  'tan-nhiet-cooling',
  'case-vo-may-tinh',
  'o-cung-hdd',
];

export const Home: React.FC = () => {
  const navigate = useNavigate();
  const { data: categories = [], isLoading: categoriesLoading } = useCategories();
  const { data: brands = [] } = useBrands();

  const orderedCategories = useMemo(() => {
    return [...categories].sort((a, b) => {
      const idxA = CATEGORY_PRIORITY.indexOf(a.seoName.toLowerCase());
      const idxB = CATEGORY_PRIORITY.indexOf(b.seoName.toLowerCase());
      if (idxA !== -1 && idxB !== -1) return idxA - idxB;
      if (idxA !== -1) return -1;
      if (idxB !== -1) return 1;
      return a.name.localeCompare(b.name, 'vi');
    });
  }, [categories]);

  return (
    <div className="w-full min-w-0 max-w-full pb-14">
      {/* TTGShop-style Category Sidebar + Hero Banner Carousel + Policy Strip */}
      <Hero categories={orderedCategories} />

      {/* Featured Brands */}
      {brands.length > 0 && (
        <BrandBar
          brands={brands}
          selectedBrand={null}
          onSelectBrand={(brandId) => {
            if (brandId) {
              navigate(`/products?brandId=${encodeURIComponent(brandId)}`);
            }
          }}
        />
      )}

      {/* Category Product Sliders */}
      {categoriesLoading ? (
        <div className="container-custom mt-8 space-y-6">
          {Array.from({ length: 3 }).map((_, idx) => (
            <div
              key={idx}
              className="bg-white border border-slate-200 rounded-2xl p-5 h-72 animate-pulse"
            />
          ))}
        </div>
      ) : (
        orderedCategories.map((category) => (
          <CategorySliderSection key={category.id} category={category} />
        ))
      )}
    </div>
  );
};
