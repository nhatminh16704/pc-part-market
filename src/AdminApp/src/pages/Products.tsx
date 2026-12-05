import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Loader2, Package, Pencil, Plus, RefreshCw, Search, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminCatalogApi } from '@/features/catalog/api/adminCatalogApi';
import { formatVND } from '@/lib/format';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

export const Products: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const canWrite = hasPermission(user, 'products.write');
  const canDelete = hasPermission(user, 'products.delete');

  const [searchInput, setSearchInput] = useState('');
  const [name, setName] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [brandId, setBrandId] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const pageSize = 20;

  const [deletingId, setDeletingId] = useState<string | null>(null);

  const { data: categories } = useQuery({
    queryKey: ['admin', 'catalog', 'categories'],
    queryFn: adminCatalogApi.getCategories,
  });

  const { data: brands } = useQuery({
    queryKey: ['admin', 'catalog', 'brands'],
    queryFn: adminCatalogApi.getBrands,
  });

  const { data, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'catalog', 'products', { name, categoryId, brandId, pageIndex, pageSize }],
    queryFn: () =>
      adminCatalogApi.getProducts({
        pageIndex,
        pageSize,
        name: name || undefined,
        categoryId: categoryId || undefined,
        brandId: brandId || undefined,
      }),
  });

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault();
    setPageIndex(0);
    setName(searchInput.trim());
  };

  const handleDelete = async (id: string) => {
    if (!window.confirm('Xóa sản phẩm này?')) return;
    setDeletingId(id);
    try {
      await adminCatalogApi.deleteProduct(id);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'products'] });
    } finally {
      setDeletingId(null);
    }
  };

  const totalPages = data ? Math.max(1, Math.ceil(data.count / data.pageSize)) : 1;

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-900">Quản lý Sản phẩm</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Danh mục sản phẩm, thương hiệu và giá bán hiện tại.
          </p>
        </div>

        <div className="flex items-center gap-2">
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
          {canWrite && (
            <Button
              type="button"
              variant="default"
              size="sm"
              onClick={() => navigate('/products/new')}
            >
              <Plus className="w-3.5 h-3.5" />
              <span>Thêm sản phẩm</span>
            </Button>
          )}
        </div>
      </div>

      <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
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
          </div>

          <form onSubmit={handleSearch} className="flex items-center gap-2">
            <div className="relative">
              <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Tìm tên sản phẩm..."
                className="h-9 pl-9 pr-3 rounded-xl border border-slate-200 text-xs w-56 focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
              />
            </div>
            <Button type="submit" variant="dark" size="sm">
              Tìm
            </Button>
          </form>
        </div>

        {isLoading ? (
          <div className="py-16 flex items-center justify-center">
            <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
            <span className="text-sm text-slate-500">Đang tải sản phẩm...</span>
          </div>
        ) : !data || data.data.length === 0 ? (
          <div className="py-12 text-center text-sm text-slate-500">
            Không tìm thấy sản phẩm nào.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-xs text-slate-500 uppercase">
                  <th className="py-2.5 px-3 font-semibold">Sản phẩm</th>
                  <th className="py-2.5 px-3 font-semibold">Danh mục</th>
                  <th className="py-2.5 px-3 font-semibold">Thương hiệu</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Giá từ</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Bảo hành</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {data.data.map((p) => (
                  <tr key={p.id} className="hover:bg-slate-50 transition-colors">
                    <td className="py-3 px-3">
                      <div className="flex items-center gap-3">
                        {p.mainImageUrl ? (
                          <img
                            src={p.mainImageUrl}
                            alt={p.name}
                            className="w-10 h-10 rounded-lg object-cover border border-slate-200 shrink-0 bg-slate-50"
                          />
                        ) : (
                          <div className="w-10 h-10 rounded-lg border border-slate-200 bg-slate-50 flex items-center justify-center shrink-0">
                            <Package className="w-4 h-4 text-slate-400" />
                          </div>
                        )}
                        <div className="min-w-0">
                          <div className="font-semibold text-slate-900 truncate max-w-[280px]">
                            {p.name}
                          </div>
                          <div className="text-xs text-slate-400 truncate max-w-[280px]">
                            /{p.seoName}
                          </div>
                        </div>
                      </div>
                    </td>
                    <td className="py-3 px-3 text-xs text-slate-700">{p.category?.name || '-'}</td>
                    <td className="py-3 px-3 text-xs text-slate-600">{p.brand?.name || '-'}</td>
                    <td className="py-3 px-3 text-right font-bold text-[#ff5636] whitespace-nowrap">
                      {p.price > 0 ? formatVND(p.price) : '-'}
                    </td>
                    <td className="py-3 px-3 text-right text-xs text-slate-500 whitespace-nowrap">
                      {p.warrantyMonths} tháng
                    </td>
                    <td className="py-3 px-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1.5">
                        {canWrite && (
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={() => navigate(`/products/${p.id}/edit`)}
                          >
                            <Pencil className="w-3.5 h-3.5" />
                            <span>Sửa</span>
                          </Button>
                        )}
                        {canDelete && (
                          <Button
                            type="button"
                            variant="destructive"
                            size="sm"
                            disabled={deletingId === p.id}
                            onClick={() => void handleDelete(p.id)}
                          >
                            <Trash2 className="w-3.5 h-3.5" />
                            <span>Xóa</span>
                          </Button>
                        )}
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
              Tổng {data.count} sản phẩm • Trang {pageIndex + 1}/{totalPages}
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
    </div>
  );
};

