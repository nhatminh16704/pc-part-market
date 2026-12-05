import React from 'react';

const STATUS_MAP: Record<string, { label: string; className: string }> = {
  Pending: { label: 'Đang giữ kho', className: 'bg-slate-500 text-white' },
  AwaitingPayment: { label: 'Chờ thanh toán', className: 'bg-amber-500 text-white' },
  StockConfirmed: { label: 'Chờ xác nhận', className: 'bg-sky-500 text-white' },
  Paid: { label: 'Chờ xác nhận', className: 'bg-sky-500 text-white' },
  Shipped: { label: 'Chờ giao hàng', className: 'bg-indigo-500 text-white' },
  Delivered: { label: 'Đã giao', className: 'bg-emerald-600 text-white' },
  Cancelled: { label: 'Đã hủy', className: 'bg-rose-500 text-white' },
};

export const OrderStatusBadge: React.FC<{ status: string }> = ({ status }) => {
  const config = STATUS_MAP[status] ?? {
    label: status,
    className: 'bg-slate-500 text-white',
  };
  return (
    <span className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold ${config.className}`}>
      {config.label}
    </span>
  );
};
