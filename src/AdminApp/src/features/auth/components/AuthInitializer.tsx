import React, { useEffect, useRef } from 'react';
import { authApi } from '../api/authApi';
import { useAuthStore } from '../stores/authStore';
import type { AdminUser } from '../types';

export const isStaffOrAdmin = (userType?: string | null) =>
  userType === 'ADMIN' || userType === 'STAFF';

export const canAccessAdmin = (user?: AdminUser | null) =>
  Boolean(
    user &&
      (isStaffOrAdmin(user.userType) || (user.permissions && user.permissions.length > 0))
  );

export const hasPermission = (user: AdminUser | null | undefined, permission?: string) => {
  if (!user) return false;
  if (!permission) return true;
  if (
    user.userType === 'ADMIN' ||
    user.role === 'Admin' ||
    user.roles?.some((r) => r.toLowerCase() === 'admin')
  ) {
    return true;
  }
  return Boolean(user.permissions?.includes(permission));
};

export const AuthInitializer: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const initializedRef = useRef(false);

  useEffect(() => {
    if (initializedRef.current) return;
    initializedRef.current = true;

    const initAuth = async () => {
      try {
        if (!useAuthStore.getState().accessToken) {
          const res = await authApi.refreshToken();
          useAuthStore.getState().setAccessToken(res.accessToken);
        }

        const user = await authApi.getCurrentUser();
        if (isStaffOrAdmin(user.userType)) {
          useAuthStore.getState().setUser(user);
        } else {
          useAuthStore.getState().clearAuth();
        }
      } catch {
        useAuthStore.getState().clearAuth();
      } finally {
        useAuthStore.getState().setInitialized(true);
      }
    };

    void initAuth();
  }, []);

  return <>{children}</>;
};

