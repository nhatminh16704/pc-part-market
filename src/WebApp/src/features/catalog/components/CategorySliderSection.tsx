import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, ChevronLeft, ChevronRight } from 'lucide-react';
import type { Category } from '../types';
import { useProducts } from '../hooks/useCatalog';
import { ProductCard } from './ProductCard';

interface CategorySliderSectionProps {
  category: Category;
}

export const CategorySliderSection: React.FC<CategorySliderSectionProps> = ({ category }) => {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const animFrameRef = useRef<number | null>(null);
  const [isPaused, setIsPaused] = useState(false);

  const { data, isLoading } = useProducts({
    categoryId: category.id,
    pageIndex: 0,
    pageSize: 12,
  });

  const products = data?.data ?? [];
  const totalCount = data?.count ?? 0;

  const animateScrollTo = useCallback((el: HTMLDivElement, targetLeft: number, duration = 950) => {
    if (animFrameRef.current !== null) {
      window.cancelAnimationFrame(animFrameRef.current);
    }

    const startLeft = el.scrollLeft;
    const change = targetLeft - startLeft;
    if (Math.abs(change) < 1) return;

    const startTime = performance.now();
    const easeInOutCubic = (t: number) =>
      t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;

    const step = (now: number) => {
      const elapsed = now - startTime;
      const progress = Math.min(1, elapsed / duration);
      el.scrollLeft = startLeft + change * easeInOutCubic(progress);
      if (progress < 1) {
        animFrameRef.current = window.requestAnimationFrame(step);
      } else {
        animFrameRef.current = null;
      }
    };

    animFrameRef.current = window.requestAnimationFrame(step);
  }, []);

  useEffect(() => {
    return () => {
      if (animFrameRef.current !== null) {
        window.cancelAnimationFrame(animFrameRef.current);
      }
    };
  }, []);

  const scrollTrack = useCallback(
    (direction: 'prev' | 'next', cardsCount = 1) => {
      const el = trackRef.current;
      if (!el) return;

      const maxScroll = el.scrollWidth - el.clientWidth;
      if (maxScroll <= 8) return;

      const firstCard = el.firstElementChild as HTMLElement | null;
      const style = window.getComputedStyle(el);
      const gap = parseFloat(style.columnGap || style.gap || '16') || 16;
      const singleCardStep = firstCard ? firstCard.offsetWidth + gap : 260;
      const distance = singleCardStep * cardsCount;

      if (direction === 'next') {
        const target = el.scrollLeft >= maxScroll - 8 ? 0 : Math.min(maxScroll, el.scrollLeft + distance);
        animateScrollTo(el, target, 950);
      } else {
        const target = el.scrollLeft <= 8 ? maxScroll : Math.max(0, el.scrollLeft - distance);
        animateScrollTo(el, target, 950);
      }
    },
    [animateScrollTo],
  );

  useEffect(() => {
    if (isLoading || products.length <= 1 || isPaused) return;
    const timer = window.setInterval(() => {
      scrollTrack('next', 1);
    }, 4500);
    return () => window.clearInterval(timer);
  }, [isLoading, products.length, isPaused, scrollTrack]);

  if (!isLoading && products.length === 0) {
    return null;
  }

  return (
    <section className="container-custom mt-8 min-w-0">
      <div
        className="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 shadow-sm"
        onMouseEnter={() => setIsPaused(true)}
        onMouseLeave={() => setIsPaused(false)}
        onTouchStart={() => setIsPaused(true)}
        onTouchEnd={() => setIsPaused(false)}
      >
        {/* Section Header */}
        <div className="flex items-center justify-between gap-3 pb-3.5 mb-4 border-b border-slate-100">
          <div className="flex items-center gap-3 min-w-0">
            <span className="w-1.5 h-6 rounded-full bg-[#ff5636] shrink-0" />
            <h2 className="text-lg sm:text-xl font-extrabold text-slate-900 uppercase tracking-tight truncate">
              {category.name}
            </h2>
            {totalCount > 0 && (
              <span className="hidden sm:inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold bg-slate-100 text-slate-600">
                {totalCount} sản phẩm
              </span>
            )}
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <div className="hidden sm:flex items-center gap-1.5 mr-1">
              <button
                type="button"
                onClick={() => scrollTrack('prev')}
                aria-label={`Trượt trái ${category.name}`}
                className="w-8 h-8 rounded-full border border-slate-200 bg-white hover:border-[#ff5636] hover:text-[#ff5636] text-slate-600 flex items-center justify-center transition-colors cursor-pointer"
              >
                <ChevronLeft className="w-4 h-4" />
              </button>
              <button
                type="button"
                onClick={() => scrollTrack('next')}
                aria-label={`Trượt phải ${category.name}`}
                className="w-8 h-8 rounded-full border border-slate-200 bg-white hover:border-[#ff5636] hover:text-[#ff5636] text-slate-600 flex items-center justify-center transition-colors cursor-pointer"
              >
                <ChevronRight className="w-4 h-4" />
              </button>
            </div>

            <Link
              to={`/category/${category.seoName}`}
              className="inline-flex items-center gap-1 text-xs sm:text-sm font-bold text-[#ff5636] hover:text-[#e63e1c] transition-colors whitespace-nowrap"
            >
              <span>Xem tất cả</span>
              <ArrowRight className="w-4 h-4" />
            </Link>
          </div>
        </div>

        {/* Product Slider Track */}
        <div className="relative group/slider">
          {isLoading ? (
            <div className="grid grid-cols-2 md:grid-cols-4 xl:grid-cols-5 gap-4">
              {Array.from({ length: 5 }).map((_, i) => (
                <div
                  key={i}
                  className="bg-slate-50 border border-slate-200 rounded-2xl h-80 animate-pulse p-4 flex flex-col justify-between"
                >
                  <div className="h-40 bg-slate-200 rounded-xl" />
                  <div className="space-y-2">
                    <div className="h-3 bg-slate-200 rounded w-1/2" />
                    <div className="h-4 bg-slate-200 rounded w-full" />
                    <div className="h-5 bg-slate-200 rounded w-2/3" />
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <div
              ref={trackRef}
              className="flex gap-3.5 sm:gap-4 overflow-x-auto scrollbar-none pb-1"
            >
              {products.map((product) => (
                <div
                  key={product.id}
                  className="snap-start shrink-0 w-[76%] sm:w-[46%] md:w-[31.5%] lg:w-[23.8%] xl:w-[19%] flex [&>*]:w-full"
                >
                  <ProductCard product={product} />
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </section>
  );
};

