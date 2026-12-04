import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { ChevronDown, ChevronUp, Loader2, Package, RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ordersApi, type OrderItemSummary } from '@/features/orders/api/ordersApi';
import { formatVND } from '@/utils/format';

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  Pending: { label: 'Đang xử lý kho', className: 'bg-slate-100 text-slate-700' },
  AwaitingPayment: { label: 'Chờ thanh toán', className: 'bg-amber-100 text-amber-800' },
  StockConfirmed: { label: 'Đã xác nhận kho', className: 'bg-sky-100 text-sky-800' },
  Paid: { label: 'Đã thanh toán', className: 'bg-emerald-100 text-emerald-800' },
  Shipped: { label: 'Đang giao hàng', className: 'bg-indigo-100 text-indigo-800' },
  Delivered: { label: 'Đã giao', className: 'bg-emerald-100 text-emerald-800' },
  Cancelled: { label: 'Đã hủy', className: 'bg-rose-100 text-rose-700' },
};

const OrderItemRow: React.FC<{ item: OrderItemSummary }> = ({ item }) => (
  <div className="flex items-center gap-3 py-2">
    {item.pictureUrl ? (
      <img
        src={item.pictureUrl}
        alt={item.productName}
        className="w-12 h-12 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
      />
    ) : (
      <div className="w-12 h-12 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
        <Package className="w-5 h-5 text-slate-400" />
      </div>
    )}
    <div className="min-w-0 flex-1">
      <p className="text-sm font-semibold text-slate-900 truncate">{item.productName}</p>
      <p className="text-xs text-slate-500">
        SKU: {item.sku} • SL: x{item.units}
      </p>
    </div>
    <div className="text-sm font-semibold text-slate-800 shrink-0">
      {formatVND(item.unitPrice * item.units - item.discount)}
    </div>
  </div>
);

export const OrderHistory: React.FC = () => {
  const [expandedOrders, setExpandedOrders] = useState<Record<number, boolean>>({});

  const { data: orders, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['orders', 'me'],
    queryFn: ordersApi.getMyOrders,
    refetchInterval: (query) => {
      const hasPending = query.state.data?.some((o) => o.status === 'Pending');
      return hasPending ? 1500 : false;
    },
  });

  const toggleExpand = (orderId: number) => {
    setExpandedOrders((prev) => ({ ...prev, [orderId]: !prev[orderId] }));
  };

  if (isLoading) {
    return (
      <div className="bg-white border border-slate-200 rounded-2xl p-8 flex items-center justify-center">
        <Loader2 className="w-5 h-5 animate-spin text-[#ff5636] mr-2" />
        <span className="text-sm text-slate-600">Đang tải danh sách đơn hàng...</span>
      </div>
    );
  }

  return (
    <div className="bg-white border border-slate-200 rounded-2xl shadow-sm p-6">
      <div className="flex items-center justify-between gap-3 mb-5">
        <div>
          <h2 className="text-lg font-bold text-slate-900">Đơn hàng của tôi</h2>
          <p className="text-xs text-slate-500 mt-0.5">
            Theo dõi trạng thái các đơn hàng của bạn.
          </p>
        </div>
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => void refetch()}
          disabled={isFetching}
        >
          <RefreshCw className={`w-3.5 h-3.5 mr-1.5 ${isFetching ? 'animate-spin' : ''}`} />
          Làm mới
        </Button>
      </div>

      {!orders || orders.length === 0 ? (
        <div className="py-12 text-center">
          <Package className="w-10 h-10 text-slate-300 mx-auto mb-3" />
          <p className="text-sm text-slate-500 mb-4">Bạn chưa có đơn hàng nào.</p>
          <Link to="/">
            <Button className="bg-[#ff5636] hover:bg-[#e63e1c] text-white">Mua sắm ngay</Button>
          </Link>
        </div>
      ) : (
        <div className="space-y-4">
          {orders.map((order) => {
            const badge = STATUS_BADGE[order.status] ?? {
              label: order.status,
              className: 'bg-slate-100 text-slate-700',
            };

            const items = order.orderItems ?? [];
            const firstItem = items[0];
            const extraItems = items.slice(1);
            const totalUnits = items.reduce((sum, i) => sum + i.units, 0);
            const isExpanded = !!expandedOrders[order.orderId];

            return (
              <div
                key={order.orderId}
                className="border border-slate-200 rounded-xl p-4 hover:border-slate-300 transition-colors space-y-3"
              >
                <div className="flex items-center justify-end pb-2.5 border-b border-slate-100">
                  <span className={`text-xs font-semibold px-2.5 py-0.5 rounded-full ${badge.className}`}>
                    {badge.label}
                  </span>
                </div>

                {firstItem && (
                  <div className="divide-y divide-slate-100">
                    <OrderItemRow item={firstItem} />
                    {isExpanded &&
                      extraItems.map((item) => (
                        <OrderItemRow key={`${order.orderId}-${item.variantId}`} item={item} />
                      ))}
                  </div>
                )}

                {extraItems.length > 0 && (
                  <div>
                    <button
                      type="button"
                      onClick={() => toggleExpand(order.orderId)}
                      className="inline-flex items-center gap-1 text-xs font-semibold text-slate-600 hover:text-[#ff5636] transition-colors cursor-pointer"
                    >
                      {isExpanded ? (
                        <>
                          <ChevronUp className="w-3.5 h-3.5" />
                          <span>Thu gọn</span>
                        </>
                      ) : (
                        <>
                          <ChevronDown className="w-3.5 h-3.5" />
                          <span>Xem thêm {extraItems.length} sản phẩm</span>
                        </>
                      )}
                    </button>
                  </div>
                )}

                <div className="flex flex-wrap items-center justify-between gap-3 pt-2.5 border-t border-slate-100">
                  <div className="text-sm text-slate-600">
                    Tổng tiền ({totalUnits} sản phẩm):{' '}
                    <span className="text-base font-extrabold text-[#ff5636]">
                      {formatVND(order.total)}
                    </span>
                  </div>

                  <Link to={`/orders/${order.orderId}`}>
                    <Button type="button" variant="outline" size="sm">
                      Xem chi tiết
                    </Button>
                  </Link>
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
};
