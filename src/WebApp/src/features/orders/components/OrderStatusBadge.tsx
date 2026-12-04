import React from 'react';
import { Badge } from '@/components/ui/badge';

const STATUS_MAP: Record<string, { label: string; className: string }> = {
  AwaitingPayment: { label: 'Chờ thanh toán', className: 'border-transparent bg-amber-500 text-white hover:bg-amber-500' },
  Pending: { label: 'Chờ xác nhận', className: 'border-transparent bg-sky-500 text-white hover:bg-sky-500' },
  StockConfirmed: { label: 'Chờ xác nhận', className: 'border-transparent bg-sky-500 text-white hover:bg-sky-500' },
  Paid: { label: 'Chờ xác nhận', className: 'border-transparent bg-sky-500 text-white hover:bg-sky-500' },
  Shipped: { label: 'Chờ giao hàng', className: 'border-transparent bg-indigo-500 text-white hover:bg-indigo-500' },
  Delivered: { label: 'Đã giao', className: 'border-transparent bg-emerald-500 text-white hover:bg-emerald-500' },
  Cancelled: { label: 'Đã hủy', className: 'border-transparent bg-rose-500 text-white hover:bg-rose-500' },
};

export const OrderStatusBadge: React.FC<{ status: string }> = ({ status }) => {
  const config = STATUS_MAP[status] ?? {
    label: status,
    className: 'border-transparent bg-slate-500 text-white',
  };
  return <Badge className={config.className}>{config.label}</Badge>;
};
