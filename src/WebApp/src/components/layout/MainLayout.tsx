import React from 'react';
import { Outlet } from 'react-router-dom';
import { Navbar } from './Navbar';
import { Footer } from './Footer';
import { ScrollToTop } from './ScrollToTop';
import { CartDrawer } from '@/features/cart/components/CartDrawer';
import { ChatWidget } from '@/features/ai-chat';

export const MainLayout: React.FC = () => {
  return (
    <div className="min-h-screen flex flex-col bg-[#f5f5f7] text-slate-900 w-full max-w-full overflow-x-clip">
      <Navbar />
      <main className="flex-1">
        <Outlet />
      </main>
      <ScrollToTop />
      <CartDrawer />
      <ChatWidget />
      <Footer />
    </div>
  );
};
