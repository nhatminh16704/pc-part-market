import React, { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { ChevronDown, ChevronRight, Cpu, LayoutGrid, LogOut, Search, ShoppingCart, User } from 'lucide-react';
import { useCart } from '@/features/cart/hooks/useCart';
import { useCategories } from '@/features/catalog/hooks/useCatalog';
import { useAuth } from '@/features/auth/hooks/useAuth';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';

export const Navbar: React.FC = () => {
  const location = useLocation();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const isAuthPage = location.pathname === '/login' || location.pathname === '/register';
  const { openCart, totalCount } = useCart();
  const { data: categories = [] } = useCategories();
  const { user, isAuthenticated, logout, isLoading } = useAuth();

  const urlQuery = searchParams.get('q') ?? '';
  const [localSearch, setLocalSearch] = useState(urlQuery);
  const [catMenuOpen, setCatMenuOpen] = useState(false);
  const catMenuRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    setLocalSearch(urlQuery);
  }, [urlQuery]);

  useEffect(() => {
    setCatMenuOpen(false);
  }, [location.pathname, location.search]);

  useEffect(() => {
    const handleOutside = (e: MouseEvent) => {
      if (catMenuRef.current && !catMenuRef.current.contains(e.target as Node)) {
        setCatMenuOpen(false);
      }
    };
    document.addEventListener('mousedown', handleOutside);
    return () => document.removeEventListener('mousedown', handleOutside);
  }, []);

  const handleSearchSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = localSearch.trim();
    if (trimmed) {
      navigate(`/products?q=${encodeURIComponent(trimmed)}`);
    } else {
      navigate('/products');
    }
  };

  // Simplified header for login & register pages: only brand logo & site title
  if (isAuthPage) {
    return (
      <header className="sticky top-0 z-40 bg-white shadow-sm border-b border-slate-200/80">
        <div className="container-custom py-3.5 flex items-center justify-between min-w-0">
          <Link
            to="/"
            className="flex items-center gap-3 select-none shrink-0"
          >
            <div className="w-10 h-10 rounded-xl bg-gradient-to-br from-[#ff5636] to-[#e63e1c] flex items-center justify-center shadow-md shadow-orange-500/20">
              <Cpu className="w-6 h-6 text-white" />
            </div>
            <div>
              <div className="font-heading text-xl font-extrabold tracking-tight leading-none text-slate-900">
                PC PART <span className="text-[#ff5636]">MARKET</span>
              </div>
              <div className="text-[10px] text-slate-500 tracking-wider uppercase font-medium">
                Linh Kiện & Hiệu Năng Cao
              </div>
            </div>
          </Link>
          <Link
            to="/"
            className="text-xs font-semibold text-slate-500 hover:text-[#ff5636] transition-colors"
          >
            ← Về trang chủ
          </Link>
        </div>
      </header>
    );
  }

  return (
    <header className="sticky top-0 z-40 bg-white shadow-sm border-b border-slate-200/80">

      {/* Main Nav Container */}
      <div className="container-custom py-3 flex items-center justify-between gap-4 sm:gap-6 min-w-0">
        {/* Brand Logo */}
        <Link
          to="/"
          className="flex items-center gap-3 select-none shrink-0"
        >
          <div className="w-10 h-10 rounded-xl bg-gradient-to-br from-[#ff5636] to-[#e63e1c] flex items-center justify-center shadow-md shadow-orange-500/20">
            <Cpu className="w-6 h-6 text-white" />
          </div>
          <div>
            <div className="font-heading text-xl font-extrabold tracking-tight leading-none text-slate-900">
              PC PART <span className="text-[#ff5636]">MARKET</span>
            </div>
            <div className="text-[10px] text-slate-500 tracking-wider uppercase font-medium">
              Linh Kiện & Hiệu Năng Cao
            </div>
          </div>
        </Link>

        {/* Category Dropdown Button */}
        <div ref={catMenuRef} className="relative shrink-0">
          <button
            type="button"
            onClick={() => setCatMenuOpen((prev) => !prev)}
            className="inline-flex items-center gap-2 h-10 px-3.5 rounded-xl bg-[#ff5636] hover:bg-[#e63e1c] text-white text-xs sm:text-sm font-bold shadow-sm transition-colors cursor-pointer"
          >
            <LayoutGrid className="w-4 h-4 shrink-0" />
            <span className="hidden sm:inline">Danh mục sản phẩm</span>
            <span className="sm:hidden">Danh mục</span>
            <ChevronDown className={`w-4 h-4 transition-transform ${catMenuOpen ? 'rotate-180' : ''}`} />
          </button>

          {catMenuOpen && (
            <div className="absolute left-0 mt-2 w-64 bg-white border border-slate-200 rounded-2xl shadow-xl py-1.5 z-50 overflow-hidden">
              <div className="max-h-80 overflow-y-auto divide-y divide-slate-100">
                {categories.map((cat) => (
                  <Link
                    key={cat.id}
                    to={`/category/${cat.seoName}`}
                    onClick={() => setCatMenuOpen(false)}
                    className="flex items-center justify-between px-4 py-2.5 text-sm font-medium text-slate-700 hover:bg-orange-50 hover:text-[#ff5636] transition-colors"
                  >
                    <span className="truncate">{cat.name}</span>
                    <ChevronRight className="w-4 h-4 text-slate-300 shrink-0" />
                  </Link>
                ))}
              </div>
              <div className="border-t border-slate-100 pt-1">
                <Link
                  to="/products"
                  onClick={() => setCatMenuOpen(false)}
                  className="flex items-center justify-between px-4 py-2 text-sm font-bold text-[#ff5636] hover:bg-orange-50 transition-colors"
                >
                  <span>Tất cả sản phẩm</span>
                  <ChevronRight className="w-4 h-4 shrink-0" />
                </Link>
              </div>
            </div>
          )}
        </div>

        {/* Global Search Bar */}
        <form onSubmit={handleSearchSubmit} className="flex-1 min-w-0 max-w-xl hidden md:block">
          <div className="relative flex items-center">
            <input
              type="text"
              value={localSearch}
              onChange={(e) => setLocalSearch(e.target.value)}
              placeholder="Tìm kiếm sản phẩm ..."
              className="w-full h-10 pl-4 pr-12 rounded-full bg-slate-100/80 border border-slate-200 text-sm text-slate-900 placeholder:text-slate-400 focus:outline-none focus:ring-2 focus:ring-[#ff5636] focus:border-[#ff5636] focus:bg-white transition-all shadow-inner"
            />
            <button
              type="submit"
              className="absolute right-1 w-8 h-8 rounded-full bg-[#ff5636] hover:bg-[#e63e1c] text-white flex items-center justify-center transition-colors shadow-sm cursor-pointer"
              title="Tìm kiếm"
            >
              <Search className="w-4 h-4" />
            </button>
          </div>
        </form>

        {/* Actions */}
        <div className="flex items-center gap-2.5">
          {/* Cart Button */}
          <Button
            variant="outline"
            size="sm"
            onClick={openCart}
            className="relative gap-2 border-slate-200 text-slate-700 hover:text-slate-900 hover:border-slate-300 hover:bg-slate-50 shadow-sm"
          >
            <ShoppingCart className="w-4 h-4 text-[#ff5636]" />
            <span className="text-xs font-semibold hidden sm:inline">Giỏ hàng</span>
            {totalCount > 0 && (
              <Badge variant="default" className="bg-[#ff5636] text-white text-[11px] h-5 min-w-[20px] px-1.5 flex items-center justify-center font-bold">
                {totalCount}
              </Badge>
            )}
          </Button>

          {/* User Account / Auth */}
          {isLoading ? (
            <div className="h-8 w-24 bg-slate-100 animate-pulse rounded-lg border border-slate-200" />
          ) : isAuthenticated && user ? (
            <div className="flex items-center gap-1.5">
              <Link
                to="/account"
                title="Hồ sơ & Sổ địa chỉ"
                className="flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg border border-slate-200 bg-slate-50 hover:bg-orange-50 hover:border-orange-200 text-slate-800 text-xs font-semibold shadow-sm transition-colors"
              >
                <User className="w-3.5 h-3.5 text-[#ff5636]" />
                <span className="max-w-[110px] sm:max-w-[140px] truncate">{user.userName || user.email}</span>
              </Link>
              <Button
                variant="ghost"
                size="sm"
                onClick={logout}
                title="Đăng xuất"
                className="h-8 px-2 text-slate-500 hover:text-red-600 hover:bg-red-50 cursor-pointer"
              >
                <LogOut className="w-4 h-4" />
                <span className="sr-only">Đăng xuất</span>
              </Button>
            </div>
          ) : (
            <Button
              variant="outline"
              size="sm"
              asChild
              className="gap-2 border-slate-200 text-slate-700 hover:text-slate-900 hover:border-slate-300 hover:bg-slate-50 shadow-sm"
            >
              <Link to="/login">
                <User className="w-4 h-4 text-slate-600" />
                <span className="text-xs font-semibold hidden sm:inline">Đăng nhập</span>
              </Link>
            </Button>
          )}
        </div>
      </div>
    </header>
  );
};
