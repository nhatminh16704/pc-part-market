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
  Flame,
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
import { Button } from '@/components/ui/button';
import type { Category } from '../types';

interface HeroProps {
  categories: Category[];
}

interface HeroSlide {
  id: string;
  badge: string;
  title: string;
  highlight: string;
  description: string;
  ctaLabel: string;
  ctaTo: string;
  image: string;
  accentBg: string;
}

const HERO_SLIDES: HeroSlide[] = [
  {
    id: 'build-pc',
    badge: 'HOT DEAL LINH KIỆN PC',
    title: 'Xây Dựng Cỗ Máy',
    highlight: 'Gaming & Đồ Họa Đỉnh Cao',
    description:
      'Linh kiện chính hãng từ ASUS, MSI, GIGABYTE, Intel, AMD. Bảo hành 1-đổi-1 30 ngày, hỗ trợ lắp ráp & tối ưu cấu hình chuẩn xác.',
    ctaLabel: 'Khám Phá Tất Cả Sản Phẩm',
    ctaTo: '/products',
    image:
      'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?auto=format&fit=crop&w=1000&q=80',
    accentBg: 'from-slate-900 via-[#0f172a] to-[#1e293b]',
  },
  {
    id: 'cpu-gen-new',
    badge: 'HIỆU NĂNG ĐỘT PHÁ',
    title: 'Bộ Vi Xử Lý',
    highlight: 'Intel Core & AMD Ryzen Mới Nhất',
    description:
      'Sức mạnh đa nhân vượt trội cho gaming FPS cao, render 4K và lập trình AI. Đầy đủ socket mới nhất với giá cạnh tranh.',
    ctaLabel: 'Xem Danh Mục CPU',
    ctaTo: '/category/cpu-bo-vi-xu-ly',
    image:
      'https://images.unsplash.com/photo-1591799264318-7e6ef8ddb7ea?auto=format&fit=crop&w=1000&q=80',
    accentBg: 'from-[#1a1423] via-[#261a35] to-[#111827]',
  },
  {
    id: 'vga-flagship',
    badge: 'CHIẾN GAME 4K RAY TRACING',
    title: 'Card Màn Hình',
    highlight: 'VGA Hiệu Năng Cực Khủng',
    description:
      'Sẵn hàng các phiên bản tản nhiệt 3 fan cao cấp, mát mẻ êm ái, tối ưu cho cả gaming lẫn xử lý đồ họa chuyên sâu.',
    ctaLabel: 'Xem Danh Mục VGA',
    ctaTo: '/category/vga-card-man-hinh',
    image:
      'https://images.unsplash.com/photo-1555617981-dac3880eac6e?auto=format&fit=crop&w=1000&q=80',
    accentBg: 'from-[#00282c] via-[#004147] to-[#0f172a]',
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
  const [activeSlide, setActiveSlide] = useState(0);

  useEffect(() => {
    const timer = window.setInterval(() => {
      setActiveSlide((prev) => (prev + 1) % HERO_SLIDES.length);
    }, 5500);
    return () => window.clearInterval(timer);
  }, []);

  const current = HERO_SLIDES[activeSlide];

  return (
    <section className="container-custom pt-5 pb-2 min-w-0">
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4 items-stretch">
        {/* Left Category Menu (TTGShop style) */}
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

        {/* Right Hero Banner Carousel */}
        <div className="lg:col-span-9 relative rounded-2xl overflow-hidden shadow-md border border-slate-200 min-h-[340px] sm:min-h-[390px] flex">
          <div
            className={`w-full bg-gradient-to-br ${current.accentBg} text-white p-6 sm:p-10 flex flex-col md:flex-row items-center justify-between gap-6 transition-all duration-500`}
          >
            <div className="max-w-xl z-10 space-y-4">
              <div className="inline-flex items-center gap-2 bg-white/10 backdrop-blur-sm border border-white/15 rounded-full px-3 py-1">
                <Flame className="w-3.5 h-3.5 text-[#ff5636]" />
                <span className="text-[11px] font-bold tracking-wider uppercase text-orange-200">
                  {current.badge}
                </span>
              </div>

              <h1 className="text-2xl sm:text-4xl lg:text-5xl font-black leading-tight tracking-tight">
                {current.title} <br />
                <span className="text-[#ff6b4a]">{current.highlight}</span>
              </h1>

              <p className="text-sm sm:text-base text-slate-300 leading-relaxed max-w-lg">
                {current.description}
              </p>

              <div className="flex flex-wrap items-center gap-3 pt-1">
                <Button
                  asChild
                  variant="glow"
                  size="lg"
                  className="rounded-full px-6 font-bold shadow-lg shadow-orange-500/25"
                >
                  <Link to={current.ctaTo}>
                    <span>{current.ctaLabel}</span>
                    <ArrowRight className="w-4 h-4 ml-2" />
                  </Link>
                </Button>
                <Button
                  asChild
                  variant="outline"
                  size="lg"
                  className="rounded-full px-5 border-white/25 bg-white/5 text-white hover:bg-white/15 hover:text-white"
                >
                  <Link to="/products?sortBy=price_asc">Giá Tốt Nhất</Link>
                </Button>
              </div>
            </div>

            <div className="relative w-full md:w-72 lg:w-80 h-48 sm:h-64 rounded-2xl overflow-hidden bg-white/5 border border-white/10 shrink-0 shadow-xl">
              <img
                src={current.image}
                alt={current.highlight}
                className="w-full h-full object-cover"
              />
            </div>
          </div>

          {/* Carousel Controls */}
          <button
            type="button"
            onClick={() =>
              setActiveSlide((prev) => (prev - 1 + HERO_SLIDES.length) % HERO_SLIDES.length)
            }
            aria-label="Slide trước"
            className="absolute left-3 top-1/2 -translate-y-1/2 w-9 h-9 rounded-full bg-black/35 hover:bg-[#ff5636] text-white flex items-center justify-center transition-colors backdrop-blur-xs cursor-pointer z-20"
          >
            <ChevronLeft className="w-5 h-5" />
          </button>
          <button
            type="button"
            onClick={() => setActiveSlide((prev) => (prev + 1) % HERO_SLIDES.length)}
            aria-label="Slide tiếp theo"
            className="absolute right-3 top-1/2 -translate-y-1/2 w-9 h-9 rounded-full bg-black/35 hover:bg-[#ff5636] text-white flex items-center justify-center transition-colors backdrop-blur-xs cursor-pointer z-20"
          >
            <ChevronRight className="w-5 h-5" />
          </button>

          {/* Dots */}
          <div className="absolute bottom-4 left-1/2 -translate-x-1/2 flex items-center gap-2 z-20">
            {HERO_SLIDES.map((slide, idx) => (
              <button
                key={slide.id}
                type="button"
                onClick={() => setActiveSlide(idx)}
                aria-label={`Chọn slide ${idx + 1}`}
                className={`h-2 rounded-full transition-all cursor-pointer ${
                  idx === activeSlide ? 'w-7 bg-[#ff5636]' : 'w-2 bg-white/45 hover:bg-white/75'
                }`}
              />
            ))}
          </div>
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
