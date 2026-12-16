import React from 'react';
import { useNavigate } from 'react-router-dom';
import { Hero } from '@/features/catalog/components/Hero';
import { BrandBar } from '@/features/catalog/components/BrandBar';
import { CategorySliderSection } from '@/features/catalog/components/CategorySliderSection';
import { useBrands, useCategories } from '@/features/catalog/hooks/useCatalog';

export const Home: React.FC = () => {
  const navigate = useNavigate();
  const { data: categories = [], isLoading: categoriesLoading } = useCategories();
  const { data: brands = [] } = useBrands();

  return (
    <div className="w-full min-w-0 max-w-full pb-14">
      {/* TTGShop-style Category Sidebar + Hero Banner Carousel + Policy Strip */}
      <Hero categories={categories} />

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
        categories.map((category) => (
          <CategorySliderSection key={category.id} category={category} />
        ))
      )}
    </div>
  );
};
