import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  ArrowRight,
  Box,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Cpu,
  Fan,
  HardDrive,
  Headphones,
  Keyboard,
  LayoutGrid,
  MemoryStick,
  Monitor,
  Mouse,
  ShieldCheck,
  Truck,
  Wrench,
  Zap,
} from 'lucide-react';
import type { Banner, Category } from '../types';
import { useBanners } from '../hooks/useCatalog';

interface HeroProps {
  categories: Category[];
}

const FALLBACK_BANNERS: Banner[] = [
  {
    id: 'fallback-1',
    title: 'NVIDIA GeForce RTX Ecosystem',
    imageUrl:
      'https://www.nvidia.com/content/dam/en-zz/Solutions/homepage/v2/geforce/geforce-ecosystem-og-image-1200x630.jpg',
    targetUrl: '/category/vga-card-man-hinh',
    placement: 'HERO',
    displayOrder: 1,
    status: 'ACTIVE',
  },
  {
    id: 'fallback-2',
    title: 'AMD Ryzen 9000 Series Desktop Processors',
    imageUrl:
      'https://www.amd.com/content/dam/amd/en/images/products/processors/ryzen/2613900-amd-ryzen-9000-desktop-og.jpg',
    targetUrl: '/category/cpu-bo-vi-xu-ly',
    placement: 'HERO',
    displayOrder: 2,
    status: 'ACTIVE',
  },
  {
    id: 'fallback-3',
    title: 'Corsair Gaming Peripherals & Gear',
    imageUrl:
      'https://assets.corsair.com/image/upload/c_limit,w_3840,f_auto,q_auto/v1796570427/hp-main-gift-guide.png',
    targetUrl: '/category/keyboard',
    placement: 'HERO',
    displayOrder: 3,
    status: 'ACTIVE',
  },
  {
    id: 'fallback-4',
    title: 'High-Performance PC Hardware',
    imageUrl:
      'https://assets.corsair.com/image/upload/f_auto/q_auto/v1690325467/akamai/content/images/corsair-social-default-image.jpg',
    targetUrl: '/products',
    placement: 'HERO',
    displayOrder: 4,
    status: 'ACTIVE',
  },
];

const getCategoryIcon = (seoName: string) => {
  const key = seoName.toLowerCase();
  if (key.includes('cpu')) return Cpu;
  if (key.includes('vga') || key.includes('gpu')) return Monitor;
  if (key.includes('ram')) return MemoryStick;
  if (key.includes('ssd') || key.includes('hdd') || key.includes('storage')) return HardDrive;
  if (key.includes('keyboard') || key.includes('ban-phim')) return Keyboard;
  if (key.includes('mouse') || key.includes('chuot')) return Mouse;
  if (key.includes('headset') || key.includes('headphone') || key.includes('tai-nghe')) return Headphones;
  if (key.includes('psu') || key.includes('nguon')) return Zap;
  if (key.includes('cool') || key.includes('tan')) return Fan;
  if (key.includes('case') || key.includes('vo')) return Box;
  return LayoutGrid;
};

export const Hero: React.FC<HeroProps> = ({ categories }) => {
  const { data: apiBanners = [] } = useBanners('HERO');
  const banners = apiBanners.length > 0 ? apiBanners : FALLBACK_BANNERS;
  const [activeSlide, setActiveSlide] = useState(0);

  useEffect(() => {
    if (activeSlide >= banners.length) {
      setActiveSlide(0);
    }
  }, [banners.length, activeSlide]);

  useEffect(() => {
    if (banners.length <= 1) return;
    const timer = window.setInterval(() => {
      setActiveSlide((prev) => (prev + 1) % banners.length);
    }, 5500);
    return () => window.clearInterval(timer);
  }, [banners.length]);

  const current = banners[activeSlide] ?? banners[0];

  return (
    <section className="container-custom pt-5 pb-2 min-w-0">
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4 items-stretch">
        {/* Left Category Menu */}
        <aside className="hidden lg:flex lg:col-span-3 flex-col bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden">
          <div className="bg-[#ff5636] text-white px-4 py-3 flex items-center gap-2.5 font-bold text-sm">
            <LayoutGrid className="w-4 h-4 shrink-0" />
            <span>DANH MỤC SẢN PHẨM</span>
          </div>

          <nav className="flex-1 divide-y divide-slate-100 overflow-y-auto max-h-[380px]">
            {categories.map((cat) => {
              const Icon = getCategoryIcon(cat.seoName);
              return (
                <Link
                  key={cat.id}
                  to={`/category/${cat.seoName}`}
                  className="flex items-center justify-between px-4 py-2.5 text-sm font-medium text-slate-700 hover:bg-orange-50/70 hover:text-[#ff5636] transition-colors group"
                >
                  <span className="flex items-center gap-2.5 min-w-0">
                    <Icon className="w-4 h-4 text-slate-400 group-hover:text-[#ff5636] shrink-0 transition-colors" />
                    <span className="truncate">{cat.name}</span>
                  </span>
                  <ChevronRight className="w-4 h-4 text-slate-300 group-hover:text-[#ff5636] shrink-0 transition-colors" />
                </Link>
              );
            })}
            <Link
              to="/products"
              className="flex items-center justify-between px-4 py-2.5 text-sm font-semibold text-[#ff5636] hover:bg-orange-50 transition-colors"
            >
              <span>Xem tất cả linh kiện</span>
              <ArrowRight className="w-4 h-4" />
            </Link>
          </nav>
        </aside>

        {/* Right Pure Image Hero Banner Carousel */}
        <div className="lg:col-span-9 relative rounded-2xl overflow-hidden shadow-md border border-slate-200 bg-slate-900 h-[220px] sm:h-[320px] lg:h-[420px]">
          <Link
            to={current.targetUrl || '/products'}
            aria-label={current.title}
            className="block w-full h-full group"
          >
            <img
              src={current.imageUrl}
              alt={current.title}
              className="w-full h-full object-cover transition-transform duration-700 group-hover:scale-[1.015]"
            />
          </Link>

          {/* Carousel Controls */}
          {banners.length > 1 && (
            <>
              <button
                type="button"
                onClick={() =>
                  setActiveSlide((prev) => (prev - 1 + banners.length) % banners.length)
                }
                aria-label="Slide trước"
                className="absolute left-3 top-1/2 -translate-y-1/2 w-9 h-9 rounded-full bg-black/40 hover:bg-[#ff5636] text-white flex items-center justify-center transition-colors backdrop-blur-xs cursor-pointer z-20"
              >
                <ChevronLeft className="w-5 h-5" />
              </button>
              <button
                type="button"
                onClick={() => setActiveSlide((prev) => (prev + 1) % banners.length)}
                aria-label="Slide tiếp theo"
                className="absolute right-3 top-1/2 -translate-y-1/2 w-9 h-9 rounded-full bg-black/40 hover:bg-[#ff5636] text-white flex items-center justify-center transition-colors backdrop-blur-xs cursor-pointer z-20"
              >
                <ChevronRight className="w-5 h-5" />
              </button>

              <div className="absolute bottom-3.5 left-1/2 -translate-x-1/2 flex items-center gap-2 z-20">
                {banners.map((banner, idx) => (
                  <button
                    key={banner.id}
                    type="button"
                    onClick={() => setActiveSlide(idx)}
                    aria-label={`Chọn banner ${idx + 1}`}
                    className={`h-2 rounded-full transition-all cursor-pointer ${
                      idx === activeSlide ? 'w-7 bg-[#ff5636]' : 'w-2 bg-white/60 hover:bg-white'
                    }`}
                  />
                ))}
              </div>
            </>
          )}
        </div>
      </div>

      {/* Policy / Service Strip */}
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3 mt-4">
        <div className="bg-white border border-slate-200 rounded-xl px-4 py-3 flex items-center gap-3 shadow-xs">
          <div className="w-9 h-9 rounded-lg bg-orange-50 text-[#ff5636] flex items-center justify-center shrink-0">
            <CheckCircle2 className="w-5 h-5" />
          </div>
          <div className="min-w-0">
            <div className="text-xs font-bold text-slate-900 truncate">100% Chính Hãng</div>
            <div className="text-[11px] text-slate-500 truncate">Fullbox nguyên seal VAT</div>
          </div>
        </div>

        <div className="bg-white border border-slate-200 rounded-xl px-4 py-3 flex items-center gap-3 shadow-xs">
          <div className="w-9 h-9 rounded-lg bg-emerald-50 text-emerald-600 flex items-center justify-center shrink-0">
            <ShieldCheck className="w-5 h-5" />
          </div>
          <div className="min-w-0">
            <div className="text-xs font-bold text-slate-900 truncate">Bảo Hành 1-Đổi-1</div>
            <div className="text-[11px] text-slate-500 truncate">Đổi mới nhanh 30 ngày</div>
          </div>
        </div>

        <div className="bg-white border border-slate-200 rounded-xl px-4 py-3 flex items-center gap-3 shadow-xs">
          <div className="w-9 h-9 rounded-lg bg-blue-50 text-blue-600 flex items-center justify-center shrink-0">
            <Truck className="w-5 h-5" />
          </div>
          <div className="min-w-0">
            <div className="text-xs font-bold text-slate-900 truncate">Giao Hàng Toàn Quốc</div>
            <div className="text-[11px] text-slate-500 truncate">Siêu tốc nội thành 2H</div>
          </div>
        </div>

        <div className="bg-white border border-slate-200 rounded-xl px-4 py-3 flex items-center gap-3 shadow-xs">
          <div className="w-9 h-9 rounded-lg bg-amber-50 text-amber-600 flex items-center justify-center shrink-0">
            <Wrench className="w-5 h-5" />
          </div>
          <div className="min-w-0">
            <div className="text-xs font-bold text-slate-900 truncate">Tư Vấn Build PC</div>
            <div className="text-[11px] text-slate-500 truncate">Tối ưu hiệu năng & ngân sách</div>
          </div>
        </div>
      </div>
    </section>
  );
};
