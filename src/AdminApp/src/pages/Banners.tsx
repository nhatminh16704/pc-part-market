import React, { useMemo, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Image as ImageIcon, Loader2, Pencil, Plus, RefreshCw, Search, Trash2, X } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminCatalogApi, type Banner } from '@/features/catalog/api/adminCatalogApi';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

const extractErrorMessage = (err: any, fallback: string) => {
  const errors = err?.response?.data?.errors;
  if (errors && typeof errors === 'object') {
    const firstMsg = Object.values(errors).flat()[0];
    if (typeof firstMsg === 'string') return firstMsg;
  }
  return err?.response?.data?.detail || fallback;
};

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  ACTIVE: { label: 'Hiển thị', className: 'bg-emerald-500 text-white' },
  INACTIVE: { label: 'Tạm ẩn', className: 'bg-slate-400 text-white' },
};

export const Banners: React.FC = () => {
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const canWrite = hasPermission(user, 'products.write');
  const canDelete = hasPermission(user, 'products.delete');

  const [search, setSearch] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<Banner | null>(null);
  const [title, setTitle] = useState('');
  const [imageUrl, setImageUrl] = useState('');
  const [mobileImageUrl, setMobileImageUrl] = useState('');
  const [targetUrl, setTargetUrl] = useState('');
  const [placement, setPlacement] = useState('HERO');
  const [displayOrder, setDisplayOrder] = useState(1);
  const [status, setStatus] = useState('ACTIVE');
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const { data: banners = [], isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'catalog', 'banners'],
    queryFn: adminCatalogApi.getBanners,
  });

  const filteredBanners = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return banners;
    return banners.filter(
      (b) =>
        b.title.toLowerCase().includes(q) ||
        b.placement.toLowerCase().includes(q) ||
        (b.targetUrl && b.targetUrl.toLowerCase().includes(q)),
    );
  }, [banners, search]);

  const openCreateModal = () => {
    setEditing(null);
    setFormError(null);
    setTitle('');
    setImageUrl('');
    setMobileImageUrl('');
    setTargetUrl('/products');
    setPlacement('HERO');
    setDisplayOrder(banners.length + 1);
    setStatus('ACTIVE');
    setModalOpen(true);
  };

  const openEditModal = (b: Banner) => {
    setEditing(b);
    setFormError(null);
    setTitle(b.title);
    setImageUrl(b.imageUrl);
    setMobileImageUrl(b.mobileImageUrl ?? '');
    setTargetUrl(b.targetUrl ?? '');
    setPlacement(b.placement || 'HERO');
    setDisplayOrder(b.displayOrder ?? 0);
    setStatus((b.status || 'ACTIVE').toUpperCase() === 'INACTIVE' ? 'INACTIVE' : 'ACTIVE');
    setModalOpen(true);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    setSubmitting(true);
    const payload = {
      title: title.trim(),
      imageUrl: imageUrl.trim(),
      mobileImageUrl: mobileImageUrl.trim() || null,
      targetUrl: targetUrl.trim() || null,
      placement: placement.trim() || 'HERO',
      displayOrder: Number(displayOrder) || 0,
      status,
    };

    try {
      if (editing) {
        await adminCatalogApi.updateBanner(editing.id, payload);
      } else {
        await adminCatalogApi.createBanner(payload);
      }
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'banners'] });
      setModalOpen(false);
    } catch (err: any) {
      setFormError(extractErrorMessage(err, 'Không thể lưu banner.'));
    } finally {
      setSubmitting(false);
    }
  };

  const handleDelete = async (b: Banner) => {
    if (!window.confirm(`Xóa banner "${b.title}"?`)) return;
    setActionError(null);
    setDeletingId(b.id);
    try {
      await adminCatalogApi.deleteBanner(b.id);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'banners'] });
    } catch (err: any) {
      setActionError(extractErrorMessage(err, 'Không thể xóa banner.'));
    } finally {
      setDeletingId(null);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản lý banner</h1>
          <p className="text-sm text-slate-500">
            Tổng cộng {banners.length} banner hiển thị trên trang chủ.
          </p>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => refetch()} disabled={isFetching}>
            <RefreshCw className={`mr-2 h-4 w-4 ${isFetching ? 'animate-spin' : ''}`} />
            Làm mới
          </Button>
          {canWrite && (
            <Button size="sm" onClick={openCreateModal}>
              <Plus className="mr-2 h-4 w-4" />
              Thêm banner
            </Button>
          )}
        </div>
      </div>

      {actionError && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
          {actionError}
        </div>
      )}

      <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
        <div className="relative max-w-md">
          <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Tìm theo tiêu đề, vị trí hoặc URL..."
            className="w-full rounded-lg border border-slate-200 py-2 pl-9 pr-3 text-sm focus:border-blue-500 focus:outline-none"
          />
        </div>
      </div>

      <div className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
        {isLoading ? (
          <div className="flex items-center justify-center py-16 text-slate-500">
            <Loader2 className="mr-2 h-5 w-5 animate-spin" />
            Đang tải danh sách banner...
          </div>
        ) : filteredBanners.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-16 text-slate-500">
            <ImageIcon className="mb-2 h-8 w-8 text-slate-300" />
            <p className="text-sm">Chưa có banner nào.</p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 bg-slate-50 text-xs font-semibold uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Ảnh</th>
                  <th className="px-4 py-3">Tiêu đề</th>
                  <th className="px-4 py-3">Vị trí</th>
                  <th className="px-4 py-3">Thứ tự</th>
                  <th className="px-4 py-3">Link đích</th>
                  <th className="px-4 py-3">Trạng thái</th>
                  {(canWrite || canDelete) && <th className="px-4 py-3 text-right">Thao tác</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {filteredBanners.map((b) => {
                  const normalizedStatus = (b.status || 'ACTIVE').toUpperCase();
                  const badge = STATUS_BADGE[normalizedStatus] ?? STATUS_BADGE.ACTIVE;

                  return (
                    <tr key={b.id} className="hover:bg-slate-50">
                      <td className="px-4 py-3">
                        <img
                          src={b.imageUrl}
                          alt={b.title}
                          className="h-12 w-24 rounded-lg border border-slate-200 object-cover bg-slate-100"
                        />
                      </td>
                      <td className="px-4 py-3 font-medium text-slate-900">{b.title}</td>
                      <td className="px-4 py-3 font-mono text-xs text-slate-600">{b.placement}</td>
                      <td className="px-4 py-3 text-slate-700">{b.displayOrder}</td>
                      <td className="max-w-xs truncate px-4 py-3 font-mono text-xs text-slate-600">
                        {b.targetUrl || <span className="text-slate-400">—</span>}
                      </td>
                      <td className="px-4 py-3">
                        <span
                          className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${badge.className}`}
                        >
                          {badge.label}
                        </span>
                      </td>
                      {(canWrite || canDelete) && (
                        <td className="px-4 py-3 text-right">
                          <div className="inline-flex items-center gap-1">
                            {canWrite && (
                              <Button
                                variant="outline"
                                size="sm"
                                onClick={() => openEditModal(b)}
                                title="Chỉnh sửa"
                              >
                                <Pencil className="h-4 w-4 text-slate-600" />
                              </Button>
                            )}
                            {canDelete && (
                              <Button
                                variant="outline"
                                size="sm"
                                onClick={() => handleDelete(b)}
                                disabled={deletingId === b.id}
                                title="Xóa"
                              >
                                {deletingId === b.id ? (
                                  <Loader2 className="h-4 w-4 animate-spin text-red-500" />
                                ) : (
                                  <Trash2 className="h-4 w-4 text-red-500" />
                                )}
                              </Button>
                            )}
                          </div>
                        </td>
                      )}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {modalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-xl">
            <div className="mb-4 flex items-center justify-between">
              <h2 className="text-lg font-bold text-slate-900">
                {editing ? 'Chỉnh sửa banner' : 'Thêm banner mới'}
              </h2>
              <button
                type="button"
                onClick={() => setModalOpen(false)}
                className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-600"
              >
                <X className="h-5 w-5" />
              </button>
            </div>

            {formError && (
              <div className="mb-4 rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
                {formError}
              </div>
            )}

            <form onSubmit={handleSave} className="space-y-4">
              <div>
                <label className="mb-1 block text-sm font-medium text-slate-700">
                  Tiêu đề (alt SEO) <span className="text-red-500">*</span>
                </label>
                <input
                  type="text"
                  required
                  value={title}
                  onChange={(e) => setTitle(e.target.value)}
                  placeholder="Ví dụ: Gaming PC & Flagship VGA"
                  className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="mb-1 block text-sm font-medium text-slate-700">
                  URL ảnh banner <span className="text-red-500">*</span>
                </label>
                <input
                  type="url"
                  required
                  value={imageUrl}
                  onChange={(e) => setImageUrl(e.target.value)}
                  placeholder="https://..."
                  className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                />
                {imageUrl && (
                  <img
                    src={imageUrl}
                    alt="Preview"
                    className="mt-2 h-24 w-full rounded-lg border border-slate-200 object-cover bg-slate-50"
                  />
                )}
              </div>

              <div>
                <label className="mb-1 block text-sm font-medium text-slate-700">
                  URL điều hướng khi click
                </label>
                <input
                  type="text"
                  value={targetUrl}
                  onChange={(e) => setTargetUrl(e.target.value)}
                  placeholder="/category/vga-card-man-hinh"
                  className="w-full rounded-lg border border-slate-200 px-3 py-2 font-mono text-sm focus:border-blue-500 focus:outline-none"
                />
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
                <div>
                  <label className="mb-1 block text-sm font-medium text-slate-700">Vị trí</label>
                  <select
                    value={placement}
                    onChange={(e) => setPlacement(e.target.value)}
                    className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                  >
                    <option value="HERO">HERO</option>
                    <option value="SUB_BANNER">SUB_BANNER</option>
                  </select>
                </div>

                <div>
                  <label className="mb-1 block text-sm font-medium text-slate-700">Thứ tự</label>
                  <input
                    type="number"
                    min={0}
                    value={displayOrder}
                    onChange={(e) => setDisplayOrder(Number(e.target.value))}
                    className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                  />
                </div>

                <div>
                  <label className="mb-1 block text-sm font-medium text-slate-700">Trạng thái</label>
                  <select
                    value={status}
                    onChange={(e) => setStatus(e.target.value)}
                    className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                  >
                    <option value="ACTIVE">Hiển thị</option>
                    <option value="INACTIVE">Tạm ẩn</option>
                  </select>
                </div>
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
                  Hủy
                </Button>
                <Button type="submit" disabled={submitting}>
                  {submitting && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
                  {editing ? 'Cập nhật' : 'Tạo mới'}
                </Button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
