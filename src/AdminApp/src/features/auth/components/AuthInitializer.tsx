import React, { useEffect, useRef } from 'react';
import { authApi } from '../api/authApi';
import { useAuthStore } from '../stores/authStore';

export const isStaffOrAdmin = (userType?: string | null) =>
  userType === 'ADMIN' || userType === 'STAFF';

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

