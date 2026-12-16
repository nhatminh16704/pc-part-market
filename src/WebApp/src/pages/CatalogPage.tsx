import React, { useEffect, useMemo, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import {
  ChevronLeft,
  ChevronRight,
  Home as HomeIcon,
  RotateCcw,
  Search,
  SlidersHorizontal,
  X,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ProductCard } from '@/features/catalog/components/ProductCard';
import { useBrands, useCategories, useProducts } from '@/features/catalog/hooks/useCatalog';
import type { GpuVendorFilter, ProductSortBy } from '@/features/catalog/types';
import { formatVND } from '@/utils/format';

interface PricePreset {
  label: string;
  min?: number;
  max?: number;
}

const PRICE_PRESETS: PricePreset[] = [
  { label: 'Dưới 2 triệu', max: 2_000_000 },
  { label: '2 - 5 triệu', min: 2_000_000, max: 5_000_000 },
  { label: '5 - 10 triệu', min: 5_000_000, max: 10_000_000 },
  { label: '10 - 20 triệu', min: 10_000_000, max: 20_000_000 },
  { label: 'Trên 20 triệu', min: 20_000_000 },
];

const SORT_OPTIONS: { value: ProductSortBy; label: string }[] = [
  { value: '', label: 'Tên A → Z' },
  { value: 'name_desc', label: 'Tên Z → A' },
  { value: 'price_asc', label: 'Giá thấp → cao' },
  { value: 'price_desc', label: 'Giá cao → thấp' },
];

const GPU_VENDORS: { value: Exclude<GpuVendorFilter, ''>; label: string }[] = [
  { value: 'nvidia', label: 'NVIDIA (GeForce / RTX / GTX)' },
  { value: 'amd', label: 'AMD (Radeon / RX)' },
  { value: 'intel', label: 'Intel Arc' },
];

export const CatalogPage: React.FC = () => {
  const { seoName } = useParams<{ seoName?: string }>();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const [mobileFiltersOpen, setMobileFiltersOpen] = useState(false);

  const { data: categories = [] } = useCategories();

  // Resolve active category either from /category/:seoName or ?category=...
  const categoryParam = searchParams.get('category') ?? '';
  const activeCategory = useMemo(() => {
    const target = (seoName ?? categoryParam).trim().toLowerCase();
    if (!target) return undefined;
    return categories.find(
      (c) => c.seoName.toLowerCase() === target || c.id.toLowerCase() === target,
    );
  }, [categories, seoName, categoryParam]);

  const keyword = searchParams.get('q') ?? '';
  const brandId = searchParams.get('brandId') ?? '';
  const gpuVendor = (searchParams.get('gpuVendor') ?? '') as GpuVendorFilter;
  const sortBy = (searchParams.get('sortBy') ?? '') as ProductSortBy;
  const minPriceParam = searchParams.get('minPrice');
  const maxPriceParam = searchParams.get('maxPrice');
  const minPrice = minPriceParam ? Number(minPriceParam) : undefined;
  const maxPrice = maxPriceParam ? Number(maxPriceParam) : undefined;
  const pageIndex = Math.max(0, Number(searchParams.get('page') ?? '0') || 0);
  const pageSize = 12;

  const [keywordInput, setKeywordInput] = useState(keyword);
  const [minInput, setMinInput] = useState(minPriceParam ?? '');
  const [maxInput, setMaxInput] = useState(maxPriceParam ?? '');

  useEffect(() => {
    setKeywordInput(keyword);
  }, [keyword]);

  useEffect(() => {
    setMinInput(minPriceParam ?? '');
    setMaxInput(maxPriceParam ?? '');
  }, [minPriceParam, maxPriceParam]);

  const { data: brands = [] } = useBrands(activeCategory?.id);
  const visibleBrands = useMemo(() => {
    const isVga = Boolean(activeCategory?.seoName.toLowerCase().includes('vga'));
    if (!isVga) return brands;
    return brands.filter((b) => !['amd', 'nvidia'].includes(b.seoName.toLowerCase()));
  }, [brands, activeCategory]);

  const { data: productsData, isLoading, isFetching } = useProducts({
    pageIndex,
    pageSize,
    name: keyword || undefined,
    categoryId: activeCategory?.id,
    brandId: brandId || undefined,
    gpuVendor: gpuVendor || undefined,
    sortBy: sortBy || undefined,
    minPrice: Number.isFinite(minPrice) ? minPrice : undefined,
    maxPrice: Number.isFinite(maxPrice) ? maxPrice : undefined,
  });

  const products = productsData?.data ?? [];
  const totalCount = productsData?.count ?? 0;
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));
  const activeBrand = brands.find((b) => b.id === brandId);

  const updateParams = (mutator: (next: URLSearchParams) => void, resetPage = true) => {
    const next = new URLSearchParams(searchParams);
    mutator(next);
    if (resetPage) next.delete('page');
    setSearchParams(next);
  };

  const handleCategorySelect = (catSeo?: string) => {
    const next = new URLSearchParams(searchParams);
    next.delete('category');
    next.delete('brandId');
    next.delete('page');
    const qs = next.toString();
    if (catSeo) {
      navigate(`/category/${catSeo}${qs ? `?${qs}` : ''}`);
    } else {
      navigate(`/products${qs ? `?${qs}` : ''}`);
    }
    setMobileFiltersOpen(false);
  };

  const handleKeywordSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    updateParams((next) => {
      const trimmed = keywordInput.trim();
      if (trimmed) next.set('q', trimmed);
      else next.delete('q');
    });
  };

  const handleApplyCustomPrice = (e: React.FormEvent) => {
    e.preventDefault();
    updateParams((next) => {
      const minVal = minInput.trim();
      const maxVal = maxInput.trim();
      if (minVal && Number(minVal) >= 0) next.set('minPrice', minVal);
      else next.delete('minPrice');
      if (maxVal && Number(maxVal) >= 0) next.set('maxPrice', maxVal);
      else next.delete('maxPrice');
    });
  };

  const handleSelectPricePreset = (preset: PricePreset) => {
    const isSame = minPrice === preset.min && maxPrice === preset.max;
    updateParams((next) => {
      if (isSame) {
        next.delete('minPrice');
        next.delete('maxPrice');
      } else {
        if (preset.min !== undefined) next.set('minPrice', String(preset.min));
        else next.delete('minPrice');
        if (preset.max !== undefined) next.set('maxPrice', String(preset.max));
        else next.delete('maxPrice');
      }
    });
  };

  const handleClearAll = () => {
    setKeywordInput('');
    setMinInput('');
    setMaxInput('');
    if (seoName) {
      navigate(`/category/${seoName}`);
    } else {
      navigate('/products');
    }
  };

  const hasActiveFilters = Boolean(
    keyword || brandId || gpuVendor || minPrice !== undefined || maxPrice !== undefined || sortBy,
  );
  const isVgaCategory = Boolean(activeCategory?.seoName.toLowerCase().includes('vga') || gpuVendor);

  const pageTitle = activeCategory
    ? activeCategory.name
    : keyword
      ? `Tìm kiếm: "${keyword}"`
      : 'Tất Cả Linh Kiện PC';

  const FilterSidebarContent = (
    <div className="space-y-5">
      {/* Keyword Search inside Filter */}
      <div>
        <h3 className="text-xs font-extrabold uppercase tracking-wider text-slate-900 mb-2.5">
          Tìm kiếm nhanh
        </h3>
        <form onSubmit={handleKeywordSubmit} className="relative">
          <input
            type="text"
            value={keywordInput}
            onChange={(e) => setKeywordInput(e.target.value)}
            placeholder="Nhập tên linh kiện..."
            className="w-full h-9 pl-3 pr-9 rounded-lg border border-slate-200 bg-slate-50 text-sm focus:bg-white focus:border-[#ff5636] focus:outline-none"
          />
          <button
            type="submit"
            aria-label="Tìm kiếm"
            className="absolute right-1.5 top-1/2 -translate-y-1/2 w-6 h-6 rounded-md bg-[#ff5636] text-white flex items-center justify-center cursor-pointer"
          >
            <Search className="w-3.5 h-3.5" />
          </button>
        </form>
      </div>

      {/* Category Filter */}
      <div className="pt-4 border-t border-slate-100">
        <h3 className="text-xs font-extrabold uppercase tracking-wider text-slate-900 mb-2.5">
          Danh mục sản phẩm
        </h3>
        <div className="space-y-1 max-h-64 overflow-y-auto pr-1">
          <button
            type="button"
            onClick={() => handleCategorySelect(undefined)}
            className={`w-full text-left px-3 py-1.5 rounded-lg text-sm transition-colors cursor-pointer ${
              !activeCategory
                ? 'bg-orange-50 text-[#ff5636] font-bold'
                : 'text-slate-700 hover:bg-slate-100'
            }`}
          >
            Tất cả danh mục
          </button>
          {categories.map((cat) => {
            const isSelected = activeCategory?.id === cat.id;
            return (
              <button
                key={cat.id}
                type="button"
                onClick={() => handleCategorySelect(cat.seoName)}
                className={`w-full text-left px-3 py-1.5 rounded-lg text-sm transition-colors cursor-pointer ${
                  isSelected
                    ? 'bg-orange-50 text-[#ff5636] font-bold'
                    : 'text-slate-700 hover:bg-slate-100'
                }`}
              >
                {cat.name}
              </button>
            );
          })}
        </div>
      </div>

      {/* GPU Chipset Filter (for VGA) */}
      {isVgaCategory && (
        <div className="pt-4 border-t border-slate-100">
          <h3 className="text-xs font-extrabold uppercase tracking-wider text-slate-900 mb-2.5">
            Chip đồ họa (GPU)
          </h3>
          <div className="space-y-1.5">
            {GPU_VENDORS.map((gv) => {
              const isSelected = gpuVendor === gv.value;
              return (
                <button
                  key={gv.value}
                  type="button"
                  onClick={() =>
                    updateParams((next) => {
                      if (isSelected) next.delete('gpuVendor');
                      else next.set('gpuVendor', gv.value);
                    })
                  }
                  className={`w-full text-left px-3 py-1.5 rounded-lg text-xs font-semibold border transition-all cursor-pointer ${
                    isSelected
                      ? 'bg-[#ff5636] text-white border-[#ff5636] shadow-xs'
                      : 'bg-slate-50 text-slate-700 border-slate-200 hover:border-[#ff5636]/50 hover:text-[#ff5636]'
                  }`}
                >
                  {gv.label}
                </button>
              );
            })}
          </div>
        </div>
      )}

      {/* Brand Filter */}
      {visibleBrands.length > 0 && (
        <div className="pt-4 border-t border-slate-100">
          <h3 className="text-xs font-extrabold uppercase tracking-wider text-slate-900 mb-2.5">
            Thương hiệu
          </h3>
          <div className="flex flex-wrap gap-1.5">
            {visibleBrands.map((b) => {
              const isSelected = brandId === b.id;
              return (
                <button
                  key={b.id}
                  type="button"
                  onClick={() =>
                    updateParams((next) => {
                      if (isSelected) next.delete('brandId');
                      else next.set('brandId', b.id);
                    })
                  }
                  className={`px-2.5 py-1 rounded-lg text-xs font-semibold border transition-all cursor-pointer ${
                    isSelected
                      ? 'bg-[#ff5636] text-white border-[#ff5636] shadow-xs'
                      : 'bg-slate-50 text-slate-700 border-slate-200 hover:border-[#ff5636]/50 hover:text-[#ff5636]'
                  }`}
                >
                  {b.name}
                </button>
              );
            })}
          </div>
        </div>
      )}

      {/* Price Filter */}
      <div className="pt-4 border-t border-slate-100">
        <h3 className="text-xs font-extrabold uppercase tracking-wider text-slate-900 mb-2.5">
          Khoảng giá
        </h3>
        <div className="space-y-1.5 mb-3">
          {PRICE_PRESETS.map((preset) => {
            const isSelected = minPrice === preset.min && maxPrice === preset.max;
            return (
              <button
                key={preset.label}
                type="button"
                onClick={() => handleSelectPricePreset(preset)}
                className={`w-full text-left px-3 py-1.5 rounded-lg text-xs font-medium border transition-colors cursor-pointer ${
                  isSelected
                    ? 'bg-orange-50 text-[#ff5636] border-[#ff5636] font-bold'
                    : 'bg-white text-slate-700 border-slate-200 hover:border-slate-300 hover:bg-slate-50'
                }`}
              >
                {preset.label}
              </button>
            );
          })}
        </div>

        <form onSubmit={handleApplyCustomPrice} className="space-y-2">
          <div className="grid grid-cols-2 gap-2">
            <input
              type="number"
              min={0}
              step={100000}
              value={minInput}
              onChange={(e) => setMinInput(e.target.value)}
              placeholder="Từ (đ)"
              className="w-full h-8 px-2.5 rounded-lg border border-slate-200 text-xs focus:border-[#ff5636] focus:outline-none"
            />
            <input
              type="number"
              min={0}
              step={100000}
              value={maxInput}
              onChange={(e) => setMaxInput(e.target.value)}
              placeholder="Đến (đ)"
              className="w-full h-8 px-2.5 rounded-lg border border-slate-200 text-xs focus:border-[#ff5636] focus:outline-none"
            />
          </div>
          <Button type="submit" variant="outline" size="sm" className="w-full h-8 text-xs font-semibold">
            Áp dụng khoảng giá
          </Button>
        </form>
      </div>
    </div>
  );

  return (
    <div className="container-custom py-6 pb-14 min-w-0">
      {/* Breadcrumb */}
      <nav className="flex items-center gap-2 text-xs text-slate-500 mb-4 flex-wrap">
        <Link to="/" className="inline-flex items-center gap-1 hover:text-[#ff5636] transition-colors">
          <HomeIcon className="w-3.5 h-3.5" />
          <span>Trang chủ</span>
        </Link>
        <span>/</span>
        {activeCategory ? (
          <>
            <Link to="/products" className="hover:text-[#ff5636] transition-colors">
              Sản phẩm
            </Link>
            <span>/</span>
            <span className="font-semibold text-slate-900">{activeCategory.name}</span>
          </>
        ) : (
          <span className="font-semibold text-slate-900">Tìm kiếm & Lọc sản phẩm</span>
        )}
      </nav>

      {/* Category Header Banner */}
      <div className="bg-white border border-slate-200 rounded-2xl p-5 mb-5 shadow-sm flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 className="text-2xl sm:text-3xl font-black text-slate-900 tracking-tight">
            {pageTitle}
          </h1>
          <p className="text-sm text-slate-500 mt-1">
            {activeCategory?.description ||
              `Tìm thấy ${totalCount} sản phẩm chính hãng phù hợp với tiêu chí của bạn.`}
          </p>
        </div>
        <div className="flex items-center gap-2">
          <span className="inline-flex items-center px-3 py-1 rounded-full bg-orange-50 text-[#ff5636] text-xs font-bold border border-orange-200">
            {totalCount} sản phẩm
          </span>
          {hasActiveFilters && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleClearAll}
              className="text-xs gap-1.5"
            >
              <RotateCcw className="w-3.5 h-3.5" />
              Xóa bộ lọc
            </Button>
          )}
        </div>
      </div>

      {/* Active Filter Chips */}
      {hasActiveFilters && (
        <div className="flex flex-wrap items-center gap-2 mb-4">
          <span className="text-xs font-semibold text-slate-500">Đang lọc:</span>
          {keyword && (
            <button
              type="button"
              onClick={() => updateParams((n) => n.delete('q'))}
              className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-white border border-slate-200 text-xs font-medium text-slate-700 hover:border-[#ff5636] cursor-pointer"
            >
              Từ khóa: <strong>{keyword}</strong>
              <X className="w-3 h-3 text-slate-400" />
            </button>
          )}
          {activeBrand && (
            <button
              type="button"
              onClick={() => updateParams((n) => n.delete('brandId'))}
              className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-white border border-slate-200 text-xs font-medium text-slate-700 hover:border-[#ff5636] cursor-pointer"
            >
              Hãng: <strong>{activeBrand.name}</strong>
              <X className="w-3 h-3 text-slate-400" />
            </button>
          )}
          {gpuVendor && (
            <button
              type="button"
              onClick={() => updateParams((n) => n.delete('gpuVendor'))}
              className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-white border border-slate-200 text-xs font-medium text-slate-700 hover:border-[#ff5636] cursor-pointer"
            >
              Chip GPU: <strong className="uppercase">{gpuVendor}</strong>
              <X className="w-3 h-3 text-slate-400" />
            </button>
          )}
          {(minPrice !== undefined || maxPrice !== undefined) && (
            <button
              type="button"
              onClick={() =>
                updateParams((n) => {
                  n.delete('minPrice');
                  n.delete('maxPrice');
                })
              }
              className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-white border border-slate-200 text-xs font-medium text-slate-700 hover:border-[#ff5636] cursor-pointer"
            >
              Giá:{' '}
              <strong>
                {minPrice !== undefined ? formatVND(minPrice) : '0đ'} -{' '}
                {maxPrice !== undefined ? formatVND(maxPrice) : 'Trở lên'}
              </strong>
              <X className="w-3 h-3 text-slate-400" />
            </button>
          )}
        </div>
      )}

      {/* Main 2-column Layout */}
      <div className="flex flex-col lg:flex-row gap-5 items-start">
        {/* Desktop Sidebar */}
        <aside className="hidden lg:block w-64 shrink-0 bg-white border border-slate-200 rounded-2xl p-4 shadow-sm sticky top-32">
          {FilterSidebarContent}
        </aside>

        {/* Mobile Filter Drawer */}
        {mobileFiltersOpen && (
          <div className="fixed inset-0 z-50 lg:hidden flex">
            <div
              className="fixed inset-0 bg-black/50"
              onClick={() => setMobileFiltersOpen(false)}
            />
            <div className="relative z-10 w-80 max-w-[85vw] bg-white h-full p-5 overflow-y-auto shadow-xl">
              <div className="flex items-center justify-between pb-3 mb-4 border-b border-slate-200">
                <span className="font-extrabold text-sm uppercase text-slate-900">
                  Bộ lọc sản phẩm
                </span>
                <button
                  type="button"
                  onClick={() => setMobileFiltersOpen(false)}
                  className="p-1 rounded-lg text-slate-500 hover:bg-slate-100"
                >
                  <X className="w-5 h-5" />
                </button>
              </div>
              {FilterSidebarContent}
            </div>
          </div>
        )}

        {/* Right Product Grid & Sort Bar */}
        <div className="flex-1 min-w-0 w-full space-y-4">
          {/* Top Sort Bar */}
          <div className="bg-white border border-slate-200 rounded-2xl px-4 py-3 shadow-sm flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => setMobileFiltersOpen(true)}
                className="lg:hidden gap-1.5 text-xs"
              >
                <SlidersHorizontal className="w-3.5 h-3.5" />
                Bộ lọc
              </Button>
              <span className="text-xs font-semibold text-slate-500 hidden sm:inline">
                Sắp xếp theo:
              </span>
            </div>

            <div className="flex items-center gap-1.5 overflow-x-auto scrollbar-none">
              {SORT_OPTIONS.map((opt) => {
                const isSelected = sortBy === opt.value;
                return (
                  <button
                    key={opt.label}
                    type="button"
                    onClick={() =>
                      updateParams((next) => {
                        if (opt.value) next.set('sortBy', opt.value);
                        else next.delete('sortBy');
                      })
                    }
                    className={`px-3 py-1.5 rounded-lg text-xs font-semibold whitespace-nowrap border transition-colors cursor-pointer ${
                      isSelected
                        ? 'bg-[#ff5636] text-white border-[#ff5636]'
                        : 'bg-slate-50 text-slate-700 border-slate-200 hover:border-[#ff5636]/50'
                    }`}
                  >
                    {opt.label}
                  </button>
                );
              })}
            </div>
          </div>

          {/* Products Grid */}
          {isLoading ? (
            <div className="grid grid-cols-2 md:grid-cols-3 xl:grid-cols-4 gap-4">
              {Array.from({ length: 8 }).map((_, i) => (
                <div
                  key={i}
                  className="bg-white border border-slate-200 rounded-2xl h-80 animate-pulse p-4 flex flex-col justify-between"
                >
                  <div className="h-44 bg-slate-100 rounded-xl" />
                  <div className="space-y-2">
                    <div className="h-3 bg-slate-100 rounded w-1/2" />
                    <div className="h-4 bg-slate-100 rounded w-full" />
                    <div className="h-5 bg-slate-100 rounded w-2/3" />
                  </div>
                </div>
              ))}
            </div>
          ) : products.length === 0 ? (
            <div className="bg-white border border-slate-200 rounded-2xl py-16 px-4 text-center shadow-sm">
              <p className="text-base font-bold text-slate-800 mb-1">
                Không tìm thấy sản phẩm phù hợp
              </p>
              <p className="text-sm text-slate-500 mb-5">
                Hãy thử thay đổi từ khóa, thương hiệu hoặc khoảng giá khác.
              </p>
              <Button onClick={handleClearAll} variant="glow" className="rounded-full px-6">
                Xóa bộ lọc
              </Button>
            </div>
          ) : (
            <div
              className={`grid grid-cols-2 md:grid-cols-3 xl:grid-cols-4 gap-3.5 sm:gap-4 transition-opacity ${
                isFetching ? 'opacity-70' : 'opacity-100'
              }`}
            >
              {products.map((product) => (
                <ProductCard key={product.id} product={product} />
              ))}
            </div>
          )}

          {/* Pagination */}
          {totalPages > 1 && (
            <div className="flex items-center justify-center gap-2 pt-4">
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={pageIndex === 0}
                onClick={() => {
                  updateParams((n) => n.set('page', String(pageIndex - 1)), false);
                  window.scrollTo({ top: 0, behavior: 'smooth' });
                }}
              >
                <ChevronLeft className="w-4 h-4 mr-1" />
                Trước
              </Button>

              <div className="flex items-center gap-1">
                {Array.from({ length: totalPages }).map((_, idx) => {
                  if (
                    totalPages > 7 &&
                    idx !== 0 &&
                    idx !== totalPages - 1 &&
                    Math.abs(idx - pageIndex) > 1
                  ) {
                    if (idx === 1 || idx === totalPages - 2) {
                      return (
                        <span key={idx} className="px-1.5 text-xs text-slate-400">
                          ...
                        </span>
                      );
                    }
                    return null;
                  }

                  return (
                    <button
                      key={idx}
                      type="button"
                      onClick={() => {
                        updateParams((n) => n.set('page', String(idx)), false);
                        window.scrollTo({ top: 0, behavior: 'smooth' });
                      }}
                      className={`w-8 h-8 rounded-lg text-xs font-bold transition-colors cursor-pointer ${
                        idx === pageIndex
                          ? 'bg-[#ff5636] text-white'
                          : 'bg-white border border-slate-200 text-slate-700 hover:border-[#ff5636]'
                      }`}
                    >
                      {idx + 1}
                    </button>
                  );
                })}
              </div>

              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={pageIndex >= totalPages - 1}
                onClick={() => {
                  updateParams((n) => n.set('page', String(pageIndex + 1)), false);
                  window.scrollTo({ top: 0, behavior: 'smooth' });
                }}
              >
                Sau
                <ChevronRight className="w-4 h-4 ml-1" />
              </Button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};

