import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { ChevronDown, ChevronUp, Loader2, Package, RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ordersApi, type OrderItemSummary } from '@/features/orders/api/ordersApi';
import { OrderStatusBadge } from '@/features/orders/components/OrderStatusBadge';
import { formatVND } from '@/utils/format';

const STATUS_FILTERS: Array<{ value: string; label: string; statuses?: string[] }> = [
  { value: 'ALL', label: 'Tất cả' },
  { value: 'AwaitingPayment', label: 'Chờ thanh toán', statuses: ['AwaitingPayment'] },
  { value: 'WaitingConfirmation', label: 'Chờ xác nhận', statuses: ['Pending', 'StockConfirmed', 'Paid'] },
  { value: 'Shipped', label: 'Chờ giao hàng', statuses: ['Shipped'] },
  { value: 'Delivered', label: 'Đã giao', statuses: ['Delivered'] },
  { value: 'Cancelled', label: 'Đã hủy', statuses: ['Cancelled'] },
];

const OrderItemRow: React.FC<{ item: OrderItemSummary }> = ({ item }) => (
  <div className="flex items-center gap-2.5 py-1">
    {item.pictureUrl ? (
      <img
        src={item.pictureUrl}
        alt={item.productName}
        className="w-10 h-10 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
      />
    ) : (
      <div className="w-10 h-10 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
        <Package className="w-4 h-4 text-slate-400" />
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
  const navigate = useNavigate();
  const [expandedOrders, setExpandedOrders] = useState<Record<number, boolean>>({});
  const [statusFilter, setStatusFilter] = useState<string>('ALL');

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
        <>
          <div className="flex flex-wrap gap-1.5 mb-4 pb-3 border-b border-slate-100">
            {STATUS_FILTERS.map((f) => {
              const count =
                f.value === 'ALL'
                  ? orders.length
                  : orders.filter((o) => f.statuses?.includes(o.status)).length;
              const active = statusFilter === f.value;

              return (
                <button
                  key={f.value}
                  type="button"
                  onClick={() => setStatusFilter(f.value)}
                  className={`px-3 py-1.5 rounded-full text-xs font-semibold transition-colors cursor-pointer ${
                    active
                      ? 'bg-[#ff5636] text-white shadow-sm'
                      : 'bg-slate-100 text-slate-600 hover:bg-slate-200 hover:text-slate-900'
                  }`}
                >
                  {f.label} ({count})
                </button>
              );
            })}
          </div>

          {(() => {
            const activeFilter = STATUS_FILTERS.find((f) => f.value === statusFilter);
            const filteredOrders =
              statusFilter === 'ALL' || !activeFilter?.statuses
                ? orders
                : orders.filter((o) => activeFilter.statuses!.includes(o.status));

            if (filteredOrders.length === 0) {
              return (
                <div className="py-10 text-center">
                  <p className="text-sm text-slate-500 mb-3">
                    Không có đơn hàng nào ở trạng thái này.
                  </p>
                  <Button type="button" variant="outline" size="sm" onClick={() => setStatusFilter('ALL')}>
                    Xem tất cả đơn hàng
                  </Button>
                </div>
              );
            }

            return (
              <div className="space-y-2.5">
                {filteredOrders.map((order) => {
            const items = order.orderItems ?? [];
            const firstItem = items[0];
            const extraItems = items.slice(1);
            const totalUnits = items.reduce((sum, i) => sum + i.units, 0);
            const isExpanded = !!expandedOrders[order.orderId];

            return (
              <div
                key={order.orderId}
                onClick={() => navigate(`/orders/${order.orderId}`)}
                className="border border-slate-200 rounded-xl p-3 hover:border-slate-300 transition-colors space-y-1.5 cursor-pointer"
              >
                <div className="flex items-center justify-end pb-1.5 border-b border-slate-100">
                  <OrderStatusBadge status={order.status} />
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
                      onClick={(e) => {
                        e.stopPropagation();
                        toggleExpand(order.orderId);
                      }}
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

                <div className="flex flex-wrap items-center justify-between gap-2 pt-1.5 border-t border-slate-100">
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
            );
          })()}
        </>
      )}
    </div>
  );
};
