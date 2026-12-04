import React from 'react';
import { Badge, type BadgeProps } from '@/components/ui/badge';

const STATUS_MAP: Record<string, { label: string; variant: BadgeProps['variant'] }> = {
  Pending: { label: 'Đang xử lý kho', variant: 'secondary' },
  AwaitingPayment: { label: 'Chờ thanh toán', variant: 'orange' },
  StockConfirmed: { label: 'Đã xác nhận kho', variant: 'outline' },
  Paid: { label: 'Đã thanh toán', variant: 'emerald' },
  Shipped: { label: 'Đang giao hàng', variant: 'purple' },
  Delivered: { label: 'Đã giao', variant: 'emerald' },
  Cancelled: { label: 'Đã hủy', variant: 'destructive' },
};

export const OrderStatusBadge: React.FC<{ status: string }> = ({ status }) => {
  const config = STATUS_MAP[status] ?? { label: status, variant: 'secondary' as const };
  return <Badge variant={config.variant}>{config.label}</Badge>;
};
