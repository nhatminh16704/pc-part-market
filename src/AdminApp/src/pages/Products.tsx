import React, { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Loader2, Package, Pencil, Plus, RefreshCw, Search, Trash2, X } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminCatalogApi, type ProductListItem } from '@/features/catalog/api/adminCatalogApi';
import { formatVND } from '@/lib/format';

const toSlug = (text: string) =>
  text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');

export const Products: React.FC = () => {
  const queryClient = useQueryClient();

  const [searchInput, setSearchInput] = useState('');
  const [name, setName] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [brandId, setBrandId] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const pageSize = 20;

  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [loadingDetail, setLoadingDetail] = useState(false);
  const [formName, setFormName] = useState('');
  const [formSeoName, setFormSeoName] = useState('');
  const [formCategoryId, setFormCategoryId] = useState('');
  const [formBrandId, setFormBrandId] = useState('');
  const [formSpecs, setFormSpecs] = useState('');
  const [formDesc, setFormDesc] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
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

  const openCreateModal = () => {
    setEditingId(null);
    setFormError(null);
    setFormName('');
    setFormSeoName('');
    setFormCategoryId(categories?.[0]?.id ?? '');
    setFormBrandId('');
    setFormSpecs('');
    setFormDesc('');
    setModalOpen(true);
  };

  const openEditModal = async (product: ProductListItem) => {
    setEditingId(product.id);
    setFormError(null);
    setFormName(product.name);
    setFormSeoName(product.seoName);
    setFormCategoryId(product.category?.id ?? '');
    setFormBrandId(product.brand?.id ?? '');
    setFormSpecs('');
    setFormDesc('');
    setModalOpen(true);
    setLoadingDetail(true);
    try {
      const detail = await adminCatalogApi.getProductById(product.id);
      setFormName(detail.name);
      setFormSeoName(detail.seoName);
      setFormCategoryId(detail.category?.id ?? '');
      setFormBrandId(detail.brand?.id ?? '');
      setFormSpecs(detail.specifications ?? '');
      setFormDesc(detail.description ?? '');
    } catch {
      setFormError('Không thể tải chi tiết sản phẩm.');
    } finally {
      setLoadingDetail(false);
    }
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    setSubmitting(true);
    try {
      const seoName = formSeoName.trim() || toSlug(formName);
      if (editingId) {
        await adminCatalogApi.updateProduct(editingId, {
          name: formName.trim(),
          seoName,
          categoryId: formCategoryId,
          brandId: formBrandId || null,
          specifications: formSpecs.trim() || undefined,
          description: formDesc.trim() || undefined,
        });
      } else {
        await adminCatalogApi.createProduct({
          name: formName.trim(),
          seoName,
          categoryId: formCategoryId,
          brandId: formBrandId || null,
          description: formDesc.trim() || undefined,
        });
      }
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'products'] });
      setModalOpen(false);
      setEditingId(null);
    } catch (err: any) {
      const errors = err?.response?.data?.errors;
      const fallback = editingId ? 'Cập nhật sản phẩm thất bại.' : 'Tạo sản phẩm thất bại.';
      if (errors && typeof errors === 'object') {
        const firstMsg = Object.values(errors).flat()[0];
        setFormError(typeof firstMsg === 'string' ? firstMsg : fallback);
      } else {
        setFormError(fallback);
      }
    } finally {
      setSubmitting(false);
    }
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
          <Button
            type="button"
            variant="default"
            size="sm"
            onClick={openCreateModal}
          >
            <Plus className="w-3.5 h-3.5" />
            <span>Thêm sản phẩm</span>
          </Button>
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
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => void openEditModal(p)}
                        >
                          <Pencil className="w-3.5 h-3.5" />
                          <span>Sửa</span>
                        </Button>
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

      {modalOpen && (
        <div className="fixed inset-0 z-50 bg-black/40 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xl w-full max-w-lg overflow-hidden">
            <div className="px-5 py-4 border-b border-slate-100 flex items-center justify-between">
              <h2 className="text-base font-bold text-slate-900">
                {editingId ? 'Chỉnh sửa sản phẩm' : 'Thêm sản phẩm mới'}
              </h2>
              <button
                type="button"
                onClick={() => setModalOpen(false)}
                className="p-1.5 rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-700 cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <form onSubmit={(e) => void handleSave(e)} className="p-5 space-y-4">
              {loadingDetail && (
                <div className="flex items-center gap-2 text-xs text-slate-500">
                  <Loader2 className="w-3.5 h-3.5 animate-spin text-[#ff5636]" />
                  <span>Đang tải thông tin chi tiết...</span>
                </div>
              )}

              {formError && (
                <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
                  {formError}
                </div>
              )}

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Tên sản phẩm</label>
                <input
                  type="text"
                  required
                  value={formName}
                  onChange={(e) => {
                    setFormName(e.target.value);
                    if (!editingId) {
                      setFormSeoName(toSlug(e.target.value));
                    }
                  }}
                  placeholder="VD: Card đồ họa ASUS ROG Strix..."
                  className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                />
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">SEO Slug</label>
                <input
                  type="text"
                  required
                  value={formSeoName}
                  onChange={(e) => setFormSeoName(e.target.value)}
                  placeholder="card-do-hoa-asus-rog-strix"
                  className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Danh mục</label>
                  <select
                    required
                    value={formCategoryId}
                    onChange={(e) => setFormCategoryId(e.target.value)}
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  >
                    <option value="">Chọn danh mục</option>
                    {categories?.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.name}
                      </option>
                    ))}
                  </select>
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Thương hiệu</label>
                  <select
                    value={formBrandId}
                    onChange={(e) => setFormBrandId(e.target.value)}
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  >
                    <option value="">Không chọn</option>
                    {brands?.map((b) => (
                      <option key={b.id} value={b.id}>
                        {b.name}
                      </option>
                    ))}
                  </select>
                </div>
              </div>

              {editingId && (
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Thông số kỹ thuật</label>
                  <textarea
                    rows={2}
                    value={formSpecs}
                    onChange={(e) => setFormSpecs(e.target.value)}
                    placeholder="JSON hoặc mô tả thông số..."
                    className="w-full p-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
              )}

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Mô tả</label>
                <textarea
                  rows={3}
                  value={formDesc}
                  onChange={(e) => setFormDesc(e.target.value)}
                  className="w-full p-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                />
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <Button type="button" variant="outline" size="md" onClick={() => setModalOpen(false)}>
                  Hủy
                </Button>
                <Button type="submit" variant="default" size="md" disabled={submitting || loadingDetail}>
                  {submitting
                    ? editingId
                      ? 'Đang lưu...'
                      : 'Đang tạo...'
                    : editingId
                      ? 'Lưu thay đổi'
                      : 'Tạo sản phẩm'}
                </Button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};

