import React from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Award,
  Boxes,
  FolderTree,
  Image as ImageIcon,
  KeyRound,
  LayoutDashboard,
  LogOut,
  Package,
  ShieldCheck,
  ShoppingBag,
  UserCog,
  Users,
} from 'lucide-react';
import { authApi } from '@/features/auth/api/authApi';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

const NAV_ITEMS = [
  { to: '/', label: 'Tổng quan', icon: LayoutDashboard, end: true, permission: 'dashboard.view' },
  { to: '/orders', label: 'Đơn hàng', icon: ShoppingBag, end: false, permission: 'orders.read' },
  { to: '/products', label: 'Sản phẩm', icon: Package, end: false, permission: 'products.read' },
  { to: '/categories', label: 'Danh mục', icon: FolderTree, end: false, permission: 'products.read' },
  { to: '/brands', label: 'Thương hiệu', icon: Award, end: false, permission: 'products.read' },
  { to: '/banners', label: 'Banner', icon: ImageIcon, end: false, permission: 'products.read' },
  { to: '/inventory', label: 'Tồn kho', icon: Boxes, end: false, permission: 'inventory.read' },
  { to: '/customers', label: 'Khách hàng', icon: Users, end: false, permission: 'customers.read' },
  { to: '/staff', label: 'Nhân viên', icon: UserCog, end: false, permission: 'rbac.manage' },
  { to: '/roles', label: 'Phân quyền', icon: KeyRound, end: false, permission: 'rbac.manage' },
];

export const AdminLayout: React.FC = () => {
  const navigate = useNavigate();
  const { user, clearAuth } = useAuthStore();

  const handleLogout = async () => {
    try {
      await authApi.logout();
    } catch {
      // Ignore logout API errors
    } finally {
      clearAuth();
      navigate('/login', { replace: true });
    }
  };

  return (
    <div className="min-h-screen flex bg-slate-50 text-slate-900">
      <aside className="sticky top-0 h-screen w-64 bg-slate-900 text-slate-100 flex flex-col shrink-0">
        <div className="h-16 px-5 flex items-center gap-2.5 border-b border-slate-800 shrink-0">
          <div className="w-8 h-8 rounded-lg bg-[#ff5636] flex items-center justify-center">
            <ShieldCheck className="w-5 h-5 text-white" />
          </div>
          <div>
            <div className="text-sm font-extrabold tracking-tight text-white">PC Part Market</div>
            <div className="text-[11px] text-slate-400">Admin Portal</div>
          </div>
        </div>

        <nav className="flex-1 p-3 space-y-1 overflow-y-auto">
          {NAV_ITEMS.filter((item) => hasPermission(user, item.permission)).map(
            ({ to, label, icon: Icon, end }) => (
            <NavLink
              key={to}
              to={to}
              end={end}
              className={({ isActive }) =>
                `flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-medium transition-colors ${
                  isActive
                    ? 'bg-[#ff5636] text-white shadow-sm'
                    : 'text-slate-300 hover:bg-slate-800 hover:text-white'
                }`
              }
            >
              <Icon className="w-4 h-4 shrink-0" />
              <span>{label}</span>
            </NavLink>
          ))}
        </nav>

        <div className="p-3 border-t border-slate-800 space-y-2">
          <div className="px-3 py-2 rounded-xl bg-slate-800/70">
            <div className="text-xs font-semibold text-white truncate">
              {user?.userName || user?.email}
            </div>
            <div className="text-[11px] text-amber-400 font-medium">
              {user?.roles?.[0] || user?.role || user?.userType}
            </div>
          </div>
          <button
            type="button"
            onClick={() => void handleLogout()}
            className="w-full flex items-center gap-2.5 px-3 py-2 rounded-xl text-xs font-semibold text-slate-300 hover:bg-rose-500/20 hover:text-rose-300 transition-colors cursor-pointer"
          >
            <LogOut className="w-4 h-4" />
            <span>Đăng xuất</span>
          </button>
        </div>
      </aside>

      <main className="flex-1 min-w-0 p-6 lg:p-8">
        <Outlet />
      </main>
    </div>
  );
};

