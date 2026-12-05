import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthInitializer } from '@/features/auth/components/AuthInitializer';
import { ProtectedAdminRoute } from '@/features/auth/components/ProtectedAdminRoute';
import { AdminLayout } from '@/components/layout/AdminLayout';
import { Login } from '@/pages/Login';
import { Dashboard } from '@/pages/Dashboard';
import { PlaceholderPage } from '@/pages/PlaceholderPage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
});

export const App: React.FC = () => {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthInitializer>
        <BrowserRouter>
          <Routes>
            <Route path="/login" element={<Login />} />
            <Route element={<ProtectedAdminRoute />}>
              <Route element={<AdminLayout />}>
                <Route path="/" element={<Dashboard />} />
                <Route
                  path="/orders"
                  element={
                    <PlaceholderPage
                      title="Quản lý Đơn hàng"
                      description="Phân hệ quản lý đơn hàng sẽ được triển khai ở bước tiếp theo."
                    />
                  }
                />
                <Route
                  path="/products"
                  element={
                    <PlaceholderPage
                      title="Quản lý Sản phẩm"
                      description="Phân hệ quản lý sản phẩm & danh mục sẽ được triển khai ở bước tiếp theo."
                    />
                  }
                />
                <Route
                  path="/inventory"
                  element={
                    <PlaceholderPage
                      title="Quản lý Tồn kho"
                      description="Phân hệ quản lý tồn kho sẽ được triển khai ở bước tiếp theo."
                    />
                  }
                />
                <Route
                  path="/customers"
                  element={
                    <PlaceholderPage
                      title="Quản lý Khách hàng"
                      description="Phân hệ quản lý khách hàng sẽ được triển khai ở bước tiếp theo."
                    />
                  }
                />
              </Route>
            </Route>
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>
      </AuthInitializer>
    </QueryClientProvider>
  );
};

export default App;

