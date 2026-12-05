import React from 'react';
import { Boxes, Package, ShoppingBag, Users } from 'lucide-react';
import { Link } from 'react-router-dom';

const MODULES = [
  {
    to: '/orders',
    title: 'Đơn hàng',
    desc: 'Xem tất cả đơn hàng, xác nhận giao hàng và cập nhật đã giao.',
    icon: ShoppingBag,
  },
  {
    to: '/products',
    title: 'Sản phẩm',
    desc: 'Quản lý danh mục, sản phẩm, biến thể và hình ảnh.',
    icon: Package,
  },
  {
    to: '/inventory',
    title: 'Tồn kho',
    desc: 'Theo dõi tồn kho, nhập hàng và lịch sử xuất nhập.',
    icon: Boxes,
  },
  {
    to: '/customers',
    title: 'Khách hàng',
    desc: 'Tra cứu thông tin khách hàng và lịch sử mua sắm.',
    icon: Users,
  },
];

export const Dashboard: React.FC = () => {
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-extrabold text-slate-900">Tổng quan quản trị</h1>
        <p className="text-sm text-slate-500 mt-1">
          Chọn một phân hệ bên dưới hoặc từ thanh điều hướng bên trái để bắt đầu.
        </p>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {MODULES.map(({ to, title, desc, icon: Icon }) => (
          <Link
            key={to}
            to={to}
            className="bg-white border border-slate-200 rounded-2xl p-5 hover:border-[#ff5636]/50 hover:shadow-sm transition-all space-y-3"
          >
            <div className="w-10 h-10 rounded-xl bg-orange-50 text-[#ff5636] flex items-center justify-center">
              <Icon className="w-5 h-5" />
            </div>
            <div>
              <h2 className="text-base font-bold text-slate-900">{title}</h2>
              <p className="text-xs text-slate-500 mt-1 leading-relaxed">{desc}</p>
            </div>
          </Link>
        ))}
      </div>
    </div>
  );
};

