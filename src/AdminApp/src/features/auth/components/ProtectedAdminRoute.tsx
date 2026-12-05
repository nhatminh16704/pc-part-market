import React from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { Loader2, ShieldAlert } from 'lucide-react';
import { useAuthStore } from '../stores/authStore';
import { canAccessAdmin, hasPermission } from './AuthInitializer';

export const ProtectedAdminRoute: React.FC = () => {
  const location = useLocation();
  const { accessToken, user, isInitialized } = useAuthStore();

  if (!isInitialized) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-slate-50">
        <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
        <span className="text-sm font-medium text-slate-600">Đang kiểm tra phiên quản trị...</span>
      </div>
    );
  }

  if (!accessToken || !canAccessAdmin(user)) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />;
  }

  return <Outlet />;
};

export const PermissionGuard: React.FC<{
  permission: string;
  children: React.ReactNode;
}> = ({ permission, children }) => {
  const user = useAuthStore((s) => s.user);
  if (!hasPermission(user, permission)) {
    return (
      <div className="bg-white border border-slate-200 rounded-2xl p-8 max-w-lg mx-auto mt-10 text-center space-y-2">
        <ShieldAlert className="w-8 h-8 text-rose-500 mx-auto" />
        <h2 className="text-base font-bold text-slate-900">Không có quyền truy cập</h2>
        <p className="text-xs text-slate-500">
          Tài khoản của bạn chưa được cấp quyền <code className="font-mono">{permission}</code> để xem mục này.
        </p>
      </div>
    );
  }

  return <>{children}</>;
};

