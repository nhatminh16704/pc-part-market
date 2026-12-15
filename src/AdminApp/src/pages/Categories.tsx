import React, { useMemo, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { FolderTree, Loader2, Pencil, Plus, RefreshCw, Search, Trash2, X } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminCatalogApi, type Category } from '@/features/catalog/api/adminCatalogApi';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

const toSlug = (text: string) =>
  text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');

const extractErrorMessage = (err: any, fallback: string) => {
  const errors = err?.response?.data?.errors;
  if (errors && typeof errors === 'object') {
    const firstMsg = Object.values(errors).flat()[0];
    if (typeof firstMsg === 'string') return firstMsg;
  }
  return err?.response?.data?.detail || fallback;
};

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  ACTIVE: { label: 'Hoạt động', className: 'bg-emerald-500 text-white' },
  INACTIVE: { label: 'Tạm ẩn', className: 'bg-slate-400 text-white' },
};

export const Categories: React.FC = () => {
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const canWrite = hasPermission(user, 'products.write');
  const canDelete = hasPermission(user, 'products.delete');

  const [search, setSearch] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<Category | null>(null);
  const [name, setName] = useState('');
  const [seoName, setSeoName] = useState('');
  const [seoTouched, setSeoTouched] = useState(false);
  const [parentId, setParentId] = useState('');
  const [description, setDescription] = useState('');
  const [status, setStatus] = useState('ACTIVE');
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const { data: categories = [], isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'catalog', 'categories'],
    queryFn: adminCatalogApi.getCategories,
  });

  const categoryMap = useMemo(() => {
    const map = new Map<string, Category>();
    categories.forEach((c) => map.set(c.id, c));
    return map;
  }, [categories]);

  const filteredCategories = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return categories;
    return categories.filter(
      (c) =>
        c.name.toLowerCase().includes(q) ||
        c.seoName.toLowerCase().includes(q) ||
        (c.description && c.description.toLowerCase().includes(q)),
    );
  }, [categories, search]);

  const openCreateModal = () => {
    setEditing(null);
    setFormError(null);
    setName('');
    setSeoName('');
    setSeoTouched(false);
    setParentId('');
    setDescription('');
    setStatus('ACTIVE');
    setModalOpen(true);
  };

  const openEditModal = (c: Category) => {
    setEditing(c);
    setFormError(null);
    setName(c.name);
    setSeoName(c.seoName);
    setSeoTouched(true);
    setParentId(c.parentId ?? '');
    setDescription(c.description ?? '');
    setStatus((c.status || 'ACTIVE').toUpperCase() === 'INACTIVE' ? 'INACTIVE' : 'ACTIVE');
    setModalOpen(true);
  };

  const handleNameChange = (value: string) => {
    setName(value);
    if (!seoTouched && !editing) {
      setSeoName(toSlug(value));
    }
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    setSubmitting(true);
    const payload = {
      name: name.trim(),
      seoName: seoName.trim(),
      description: description.trim() || null,
      parentId: parentId || null,
      status,
    };

    try {
      if (editing) {
        await adminCatalogApi.updateCategory(editing.id, payload);
      } else {
        await adminCatalogApi.createCategory(payload);
      }
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'categories'] });
      setModalOpen(false);
    } catch (err: any) {
      setFormError(extractErrorMessage(err, 'Không thể lưu danh mục.'));
    } finally {
      setSubmitting(false);
    }
  };

  const handleDelete = async (c: Category) => {
    if (!window.confirm(`Xóa danh mục "${c.name}"?`)) return;
    setActionError(null);
    setDeletingId(c.id);
    try {
      await adminCatalogApi.deleteCategory(c.id);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'categories'] });
    } catch (err: any) {
      setActionError(extractErrorMessage(err, 'Không thể xóa danh mục.'));
    } finally {
      setDeletingId(null);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản lý danh mục</h1>
          <p className="text-sm text-slate-500">
            Tổng cộng {categories.length} danh mục sản phẩm.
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
              Thêm danh mục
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
            placeholder="Tìm theo tên hoặc slug..."
            className="w-full rounded-lg border border-slate-200 py-2 pl-9 pr-3 text-sm focus:border-blue-500 focus:outline-none"
          />
        </div>
      </div>

      <div className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
        {isLoading ? (
          <div className="flex items-center justify-center py-16 text-slate-500">
            <Loader2 className="mr-2 h-5 w-5 animate-spin" />
            Đang tải danh sách danh mục...
          </div>
        ) : filteredCategories.length === 0 ? (
          <div className="flex flex-col items-center justify-center py-16 text-slate-500">
            <FolderTree className="mb-2 h-8 w-8 text-slate-300" />
            <p className="text-sm">Không có danh mục nào phù hợp.</p>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 bg-slate-50 text-xs font-semibold uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Tên danh mục</th>
                  <th className="px-4 py-3">Slug</th>
                  <th className="px-4 py-3">Danh mục cha</th>
                  <th className="px-4 py-3">Mô tả</th>
                  <th className="px-4 py-3">Trạng thái</th>
                  {(canWrite || canDelete) && <th className="px-4 py-3 text-right">Thao tác</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {filteredCategories.map((c) => {
                  const parent = c.parentId ? categoryMap.get(c.parentId) : undefined;
                  const normalizedStatus = (c.status || 'ACTIVE').toUpperCase();
                  const badge = STATUS_BADGE[normalizedStatus] ?? STATUS_BADGE.ACTIVE;

                  return (
                    <tr key={c.id} className="hover:bg-slate-50">
                      <td className="px-4 py-3 font-medium text-slate-900">{c.name}</td>
                      <td className="px-4 py-3 font-mono text-xs text-slate-600">{c.seoName}</td>
                      <td className="px-4 py-3 text-slate-600">
                        {parent ? parent.name : <span className="text-slate-400">—</span>}
                      </td>
                      <td className="max-w-xs truncate px-4 py-3 text-slate-600">
                        {c.description || <span className="text-slate-400">—</span>}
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
                                onClick={() => openEditModal(c)}
                                title="Chỉnh sửa"
                              >
                                <Pencil className="h-4 w-4 text-slate-600" />
                              </Button>
                            )}
                            {canDelete && (
                              <Button
                                variant="outline"
                                size="sm"
                                onClick={() => handleDelete(c)}
                                disabled={deletingId === c.id}
                                title="Xóa"
                              >
                                {deletingId === c.id ? (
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
                {editing ? 'Chỉnh sửa danh mục' : 'Thêm danh mục mới'}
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
                  Tên danh mục <span className="text-red-500">*</span>
                </label>
                <input
                  type="text"
                  required
                  value={name}
                  onChange={(e) => handleNameChange(e.target.value)}
                  placeholder="Ví dụ: Laptop Gaming"
                  className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="mb-1 block text-sm font-medium text-slate-700">
                  Slug (SEO Name) <span className="text-red-500">*</span>
                </label>
                <input
                  type="text"
                  required
                  value={seoName}
                  onChange={(e) => {
                    setSeoTouched(true);
                    setSeoName(e.target.value);
                  }}
                  placeholder="vi-du-laptop-gaming"
                  className="w-full rounded-lg border border-slate-200 px-3 py-2 font-mono text-sm focus:border-blue-500 focus:outline-none"
                />
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1 block text-sm font-medium text-slate-700">
                    Danh mục cha
                  </label>
                  <select
                    value={parentId}
                    onChange={(e) => setParentId(e.target.value)}
                    className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                  >
                    <option value="">-- Không có --</option>
                    {categories
                      .filter((c) => !editing || c.id !== editing.id)
                      .map((c) => (
                        <option key={c.id} value={c.id}>
                          {c.name}
                        </option>
                      ))}
                  </select>
                </div>

                <div>
                  <label className="mb-1 block text-sm font-medium text-slate-700">
                    Trạng thái
                  </label>
                  <select
                    value={status}
                    onChange={(e) => setStatus(e.target.value)}
                    className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                  >
                    <option value="ACTIVE">Hoạt động</option>
                    <option value="INACTIVE">Tạm ẩn</option>
                  </select>
                </div>
              </div>

              <div>
                <label className="mb-1 block text-sm font-medium text-slate-700">Mô tả</label>
                <textarea
                  rows={3}
                  value={description}
                  onChange={(e) => setDescription(e.target.value)}
                  placeholder="Mô tả ngắn gọn về danh mục..."
                  className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm focus:border-blue-500 focus:outline-none"
                />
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
