import React from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { Loader2 } from 'lucide-react';
import { useAuthStore } from '../stores/authStore';
import { isStaffOrAdmin } from './AuthInitializer';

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

  if (!accessToken || !user || !isStaffOrAdmin(user.userType)) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />;
  }

  return <Outlet />;
};

