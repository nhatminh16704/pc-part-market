import React, { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowDownToLine,
  History,
  Loader2,
  Package,
  RefreshCw,
  Search,
  SlidersHorizontal,
  X,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  adminInventoryApi,
  type StockItemDto,
  type StockSortOption,
  type StockStatusFilter,
} from '@/features/inventory/api/adminInventoryApi';
import { adminCatalogApi } from '@/features/catalog/api/adminCatalogApi';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

type ModalState =
  | { type: 'inbound'; item: StockItemDto }
  | { type: 'adjust'; item: StockItemDto }
  | { type: 'movements'; item: StockItemDto }
  | null;

const MOVEMENT_BADGE: Record<string, string> = {
  INBOUND: 'bg-emerald-500 text-white',
  RESERVE: 'bg-amber-500 text-white',
  RELEASE: 'bg-sky-500 text-white',
  COMMIT: 'bg-indigo-500 text-white',
  ADJUSTMENT: 'bg-purple-500 text-white',
  RETURN: 'bg-teal-500 text-white',
};

export const Inventory: React.FC = () => {
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const canManageInventory = hasPermission(user, 'inventory.manage');
  const [status, setStatus] = useState<StockStatusFilter>('all');
  const [categoryId, setCategoryId] = useState('');
  const [brandId, setBrandId] = useState('');
  const [sort, setSort] = useState<StockSortOption>('sku');
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const pageSize = 20;
  const [modal, setModal] = useState<ModalState>(null);

  const [qtyInput, setQtyInput] = useState('10');
  const [thresholdInput, setThresholdInput] = useState('5');
  const [noteInput, setNoteInput] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const { data: categories } = useQuery({
    queryKey: ['admin', 'catalog', 'categories'],
    queryFn: adminCatalogApi.getCategories,
  });

  const { data: brands } = useQuery({
    queryKey: ['admin', 'catalog', 'brands'],
    queryFn: adminCatalogApi.getBrands,
  });

  const { data, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'inventory', { status, categoryId, brandId, sort, search, pageIndex, pageSize }],
    queryFn: () =>
      adminInventoryApi.getStockItems({
        pageIndex,
        pageSize,
        status,
        search: search || undefined,
        categoryId: categoryId || undefined,
        brandId: brandId || undefined,
        sort,
      }),
  });

  const { data: movements, isLoading: loadingMovements } = useQuery({
    queryKey: ['admin', 'inventory', 'movements', modal?.type === 'movements' ? modal.item.variantId : null],
    queryFn: () =>
      modal?.type === 'movements' ? adminInventoryApi.getMovements(modal.item.variantId) : Promise.resolve([]),
    enabled: modal?.type === 'movements',
  });

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault();
    setPageIndex(0);
    setSearch(searchInput.trim());
  };

  const items = data?.data ?? [];
  const totalPages = data ? Math.max(1, Math.ceil(data.count / data.pageSize)) : 1;

  const openInbound = (item: StockItemDto) => {
    setFormError(null);
    setQtyInput('10');
    setNoteInput('');
    setModal({ type: 'inbound', item });
  };

  const openAdjust = (item: StockItemDto) => {
    setFormError(null);
    setQtyInput(String(item.quantityOnHand));
    setThresholdInput(String(item.minThreshold));
    setNoteInput('');
    setModal({ type: 'adjust', item });
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!modal || modal.type === 'movements') return;

    setFormError(null);
    setSubmitting(true);
    try {
      if (modal.type === 'inbound') {
        const qty = Number(qtyInput);
        if (!Number.isInteger(qty) || qty <= 0) {
          setFormError('Số lượng nhập phải là số nguyên dương.');
          setSubmitting(false);
          return;
        }
        await adminInventoryApi.inboundStock(modal.item.variantId, {
          quantity: qty,
          note: noteInput.trim() || undefined,
        });
      } else {
        const newQty = Number(qtyInput);
        const minThreshold = Number(thresholdInput);
        if (!Number.isInteger(newQty) || newQty < 0) {
          setFormError('Số lượng tồn mới không được âm.');
          setSubmitting(false);
          return;
        }
        await adminInventoryApi.adjustStock(modal.item.variantId, {
          newQuantityOnHand: newQty,
          minThreshold: Number.isInteger(minThreshold) && minThreshold >= 0 ? minThreshold : undefined,
          note: noteInput.trim() || undefined,
        });
      }

      await queryClient.invalidateQueries({ queryKey: ['admin', 'inventory'] });
      setModal(null);
    } catch (err: any) {
      const msg = err?.response?.data?.title || err?.response?.data || 'Cập nhật tồn kho thất bại.';
      setFormError(typeof msg === 'string' ? msg : 'Cập nhật tồn kho thất bại.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-900">Quản lý Tồn kho</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Theo dõi số lượng tồn kho, nhập hàng và kiểm tra lịch sử biến động.
          </p>
        </div>

        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => void refetch()}
          disabled={isFetching}
        >
          <RefreshCw className={`w-3.5 h-3.5 ${isFetching ? 'animate-spin' : ''}`} />
          <span>Làm mới</span>
        </Button>
      </div>

      <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="inline-flex flex-wrap gap-1 bg-slate-100 p-1 rounded-xl">
            {(
              [
                { value: 'all', label: 'Tất cả' },
                { value: 'in_stock', label: 'Còn hàng' },
                { value: 'low_stock', label: 'Sắp hết hàng', icon: true },
                { value: 'out_of_stock', label: 'Hết hàng' },
              ] as const
            ).map((tab) => (
              <button
                key={tab.value}
                type="button"
                onClick={() => {
                  setStatus(tab.value);
                  setPageIndex(0);
                }}
                className={`px-3 py-1.5 rounded-lg text-xs font-semibold transition-all cursor-pointer inline-flex items-center gap-1.5 ${
                  status === tab.value
                    ? 'bg-white text-[#ff5636] shadow-sm'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                {'icon' in tab && tab.icon && <AlertTriangle className="w-3.5 h-3.5" />}
                <span>{tab.label}</span>
              </button>
            ))}
          </div>

          <form onSubmit={handleSearch} className="flex items-center gap-2">
            <div className="relative">
              <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Tìm tên sản phẩm, SKU..."
                className="h-9 pl-9 pr-3 rounded-xl border border-slate-200 text-xs w-64 focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
              />
            </div>
            <Button type="submit" variant="dark" size="sm">
              Tìm
            </Button>
          </form>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <select
            value={categoryId}
            onChange={(e) => {
              setCategoryId(e.target.value);
              setPageIndex(0);
            }}
            className="h-9 px-3 rounded-xl border border-slate-200 text-xs bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
          >
            <option value="">Tất cả danh mục</option>
            {categories?.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>

          <select
            value={brandId}
            onChange={(e) => {
              setBrandId(e.target.value);
              setPageIndex(0);
            }}
            className="h-9 px-3 rounded-xl border border-slate-200 text-xs bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
          >
            <option value="">Tất cả thương hiệu</option>
            {brands?.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name}
              </option>
            ))}
          </select>

          <select
            value={sort}
            onChange={(e) => {
              setSort(e.target.value as StockSortOption);
              setPageIndex(0);
            }}
            className="h-9 px-3 rounded-xl border border-slate-200 text-xs bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
          >
            <option value="sku">Sắp xếp: SKU (A-Z)</option>
            <option value="available_asc">Sắp xếp: Khả dụng tăng dần</option>
            <option value="available_desc">Sắp xếp: Khả dụng giảm dần</option>
            <option value="updated_desc">Sắp xếp: Mới cập nhật</option>
          </select>
        </div>

        {isLoading ? (
          <div className="py-16 flex items-center justify-center">
            <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
            <span className="text-sm text-slate-500">Đang tải dữ liệu tồn kho...</span>
          </div>
        ) : items.length === 0 ? (
          <div className="py-12 text-center text-sm text-slate-500">
            Không có SKU nào khớp bộ lọc.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-xs text-slate-500 uppercase">
                  <th className="py-2.5 px-3 font-semibold">Sản phẩm / SKU</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thực tế</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Đang giữ</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Khả dụng</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Ngưỡng cảnh báo</th>
                  <th className="py-2.5 px-3 font-semibold">Trạng thái</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {items.map((item) => (
                  <tr key={item.variantId} className="hover:bg-slate-50 transition-colors">
                    <td className="py-3 px-3">
                      <div className="flex items-center gap-3">
                        {item.imageUrl ? (
                          <img
                            src={item.imageUrl}
                            alt={item.productName || item.sku}
                            className="w-10 h-10 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
                          />
                        ) : (
                          <div className="w-10 h-10 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
                            <Package className="w-4 h-4 text-slate-400" />
                          </div>
                        )}
                        <div className="min-w-0">
                          <div className="font-semibold text-slate-900 truncate max-w-[280px]">
                            {item.productName || item.sku}
                          </div>
                          <div className="text-xs font-medium text-slate-500 truncate max-w-[280px]">
                            SKU: {item.sku}
                          </div>
                        </div>
                      </div>
                    </td>
                    <td className="py-3 px-3 text-right font-medium text-slate-800">
                      {item.quantityOnHand}
                    </td>
                    <td className="py-3 px-3 text-right text-amber-600 font-medium">
                      {item.reservedQuantity}
                    </td>
                    <td className="py-3 px-3 text-right font-extrabold text-slate-900">
                      {item.availableQuantity}
                    </td>
                    <td className="py-3 px-3 text-right text-slate-500">{item.minThreshold}</td>
                    <td className="py-3 px-3 whitespace-nowrap">
                      {item.availableQuantity <= 0 ? (
                        <span className="inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold bg-rose-500 text-white">
                          Hết hàng
                        </span>
                      ) : item.isLowStock ? (
                        <span className="inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold bg-amber-500 text-white">
                          Sắp hết
                        </span>
                      ) : (
                        <span className="inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold bg-emerald-500 text-white">
                          Còn hàng
                        </span>
                      )}
                    </td>
                    <td className="py-3 px-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1.5">
                        {canManageInventory && (
                          <>
                            <Button
                              type="button"
                              variant="default"
                              size="sm"
                              onClick={() => openInbound(item)}
                            >
                              <ArrowDownToLine className="w-3.5 h-3.5" />
                              <span>Nhập kho</span>
                            </Button>
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => openAdjust(item)}
                            >
                              <SlidersHorizontal className="w-3.5 h-3.5" />
                              <span>Điều chỉnh</span>
                            </Button>
                          </>
                        )}
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => setModal({ type: 'movements', item })}
                        >
                          <History className="w-3.5 h-3.5" />
                          <span>Lịch sử</span>
                        </Button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {data && data.count > pageSize && (
          <div className="flex items-center justify-between pt-3 border-t border-slate-100 text-xs text-slate-600">
            <span>
              Tổng {data.count} SKU • Trang {pageIndex + 1}/{totalPages}
            </span>
            <div className="flex gap-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={pageIndex <= 0}
                onClick={() => setPageIndex((p) => p - 1)}
              >
                Trước
              </Button>
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={pageIndex + 1 >= totalPages}
                onClick={() => setPageIndex((p) => p + 1)}
              >
                Sau
              </Button>
            </div>
          </div>
        )}
      </div>

      {modal && (
        <div className="fixed inset-0 z-50 bg-black/40 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xl w-full max-w-lg overflow-hidden">
            <div className="px-5 py-4 border-b border-slate-100 flex items-center justify-between">
              <div>
                <h2 className="text-base font-bold text-slate-900">
                  {modal.type === 'inbound'
                    ? 'Nhập kho'
                    : modal.type === 'adjust'
                      ? 'Điều chỉnh tồn kho'
                      : 'Lịch sử xuất nhập kho'}
                </h2>
                <p className="text-xs text-slate-500">SKU: {modal.item.sku}</p>
              </div>
              <button
                type="button"
                onClick={() => setModal(null)}
                className="p-1.5 rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-700 cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            {modal.type === 'movements' ? (
              <div className="p-5 max-h-[65vh] overflow-y-auto">
                {loadingMovements ? (
                  <div className="py-10 flex items-center justify-center">
                    <Loader2 className="w-5 h-5 animate-spin text-[#ff5636] mr-2" />
                    <span className="text-xs text-slate-500">Đang tải lịch sử...</span>
                  </div>
                ) : !movements || movements.length === 0 ? (
                  <p className="text-sm text-slate-500 text-center py-8">Chưa có lịch sử biến động.</p>
                ) : (
                  <div className="space-y-2.5">
                    {movements.map((m) => (
                      <div
                        key={m.id}
                        className="border border-slate-200 rounded-xl p-3 flex items-center justify-between gap-3 text-xs"
                      >
                        <div className="space-y-1">
                          <div className="flex items-center gap-2">
                            <span
                              className={`px-2 py-0.5 rounded-full font-semibold ${
                                MOVEMENT_BADGE[m.type] ?? 'bg-slate-500 text-white'
                              }`}
                            >
                              {m.type}
                            </span>
                            <span className="text-slate-500">
                              {new Date(m.createdAt).toLocaleString('vi-VN')}
                            </span>
                          </div>
                          {m.note && <p className="text-slate-600">{m.note}</p>}
                        </div>
                        <div className="text-right shrink-0">
                          <div
                            className={`font-bold text-sm ${
                              m.quantityDelta >= 0 ? 'text-emerald-600' : 'text-rose-600'
                            }`}
                          >
                            {m.quantityDelta >= 0 ? `+${m.quantityDelta}` : m.quantityDelta}
                          </div>
                          <div className="text-slate-500">Khả dụng: {m.balanceAfter}</div>
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            ) : (
              <form onSubmit={(e) => void handleSubmit(e)} className="p-5 space-y-4">
                {formError && (
                  <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
                    {formError}
                  </div>
                )}

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    {modal.type === 'inbound' ? 'Số lượng nhập thêm' : 'Số lượng thực tế mới'}
                  </label>
                  <input
                    type="number"
                    min={modal.type === 'inbound' ? 1 : 0}
                    required
                    value={qtyInput}
                    onChange={(e) => setQtyInput(e.target.value)}
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>

                {modal.type === 'adjust' && (
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">
                      Ngưỡng cảnh báo sắp hết hàng
                    </label>
                    <input
                      type="number"
                      min={0}
                      value={thresholdInput}
                      onChange={(e) => setThresholdInput(e.target.value)}
                      className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                    />
                  </div>
                )}

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Ghi chú</label>
                  <input
                    type="text"
                    value={noteInput}
                    onChange={(e) => setNoteInput(e.target.value)}
                    placeholder={
                      modal.type === 'inbound' ? 'Nhập hàng từ nhà cung cấp...' : 'Kiểm kê kho...'
                    }
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>

                <div className="flex justify-end gap-2 pt-2">
                  <Button type="button" variant="outline" size="md" onClick={() => setModal(null)}>
                    Hủy
                  </Button>
                  <Button type="submit" variant="default" size="md" disabled={submitting}>
                    {submitting ? 'Đang lưu...' : 'Xác nhận'}
                  </Button>
                </div>
              </form>
            )}
          </div>
        </div>
      )}
    </div>
  );
};

