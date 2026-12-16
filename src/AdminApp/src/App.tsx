import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthInitializer } from '@/features/auth/components/AuthInitializer';
import { Roles } from '@/pages/Roles';
import { Staff } from '@/pages/Staff';
import { PermissionGuard, ProtectedAdminRoute } from '@/features/auth/components/ProtectedAdminRoute';
import { AdminLayout } from '@/components/layout/AdminLayout';
import { Login } from '@/pages/Login';
import { Dashboard } from '@/pages/Dashboard';
import { Orders } from '@/pages/Orders';
import { OrderDetail } from '@/pages/OrderDetail';
import { Inventory } from '@/pages/Inventory';
import { Customers } from '@/pages/Customers';
import { CustomerDetail } from '@/pages/CustomerDetail';
import { Products } from '@/pages/Products';
import { ProductForm } from '@/pages/ProductForm';
import { Categories } from '@/pages/Categories';
import { Brands } from '@/pages/Brands';
import { Banners } from '@/pages/Banners';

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
                <Route path="/" element={<PermissionGuard permission="dashboard.view"><Dashboard /></PermissionGuard>} />
                <Route path="/orders" element={<PermissionGuard permission="orders.read"><Orders /></PermissionGuard>} />
                <Route path="/orders/:orderId" element={<PermissionGuard permission="orders.read"><OrderDetail /></PermissionGuard>} />
                <Route path="/products" element={<PermissionGuard permission="products.read"><Products /></PermissionGuard>} />
                <Route path="/products/new" element={<PermissionGuard permission="products.write"><ProductForm /></PermissionGuard>} />
                <Route path="/products/:productId/edit" element={<PermissionGuard permission="products.write"><ProductForm /></PermissionGuard>} />
                <Route path="/categories" element={<PermissionGuard permission="products.read"><Categories /></PermissionGuard>} />
                <Route path="/brands" element={<PermissionGuard permission="products.read"><Brands /></PermissionGuard>} />
                <Route path="/banners" element={<PermissionGuard permission="products.read"><Banners /></PermissionGuard>} />
                <Route path="/inventory" element={<PermissionGuard permission="inventory.read"><Inventory /></PermissionGuard>} />
                <Route path="/customers" element={<PermissionGuard permission="customers.read"><Customers /></PermissionGuard>} />
                <Route path="/customers/:customerId" element={<PermissionGuard permission="customers.read"><CustomerDetail /></PermissionGuard>} />
                <Route path="/roles" element={<PermissionGuard permission="rbac.manage"><Roles /></PermissionGuard>} />
                <Route path="/staff" element={<PermissionGuard permission="rbac.manage"><Staff /></PermissionGuard>} />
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

