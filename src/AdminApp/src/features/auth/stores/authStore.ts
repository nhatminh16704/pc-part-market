import { create } from 'zustand';
import type { AdminUser } from '../types';

interface AuthState {
  accessToken: string | null;
  user: AdminUser | null;
  isInitialized: boolean;
  setAccessToken: (token: string | null) => void;
  setUser: (user: AdminUser | null) => void;
  setInitialized: (initialized: boolean) => void;
  clearAuth: () => void;
}

export const useAuthStore = create<AuthState>((set) => ({
  accessToken: null,
  user: null,
  isInitialized: false,
  setAccessToken: (accessToken) => set({ accessToken }),
  setUser: (user) => set({ user }),
  setInitialized: (isInitialized) => set({ isInitialized }),
  clearAuth: () => set({ accessToken: null, user: null }),
}));

export const getAccessToken = () => useAuthStore.getState().accessToken;
export const setAccessToken = (token: string | null) =>
  useAuthStore.getState().setAccessToken(token);

