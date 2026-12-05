import React, { useMemo, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Loader2, Pencil, Plus, RefreshCw, Shield, Trash2, X } from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  adminRbacApi,
  type PermissionDefinition,
  type RoleDto,
} from '@/features/rbac/api/adminRbacApi';

export const Roles: React.FC = () => {
  const queryClient = useQueryClient();

  const [modalOpen, setModalOpen] = useState(false);
  const [editingRole, setEditingRole] = useState<RoleDto | null>(null);
  const [roleName, setRoleName] = useState('');
  const [selectedPerms, setSelectedPerms] = useState<string[]>([]);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<string | null>(null);

  const { data: roles, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'rbac', 'roles'],
    queryFn: adminRbacApi.getRoles,
  });

  const { data: permissions } = useQuery({
    queryKey: ['admin', 'rbac', 'permissions'],
    queryFn: adminRbacApi.getPermissions,
  });

  const groupedPermissions = useMemo(() => {
    const groups = new Map<string, PermissionDefinition[]>();
    for (const p of permissions ?? []) {
      const list = groups.get(p.group) ?? [];
      list.push(p);
      groups.set(p.group, list);
    }
    return Array.from(groups.entries());
  }, [permissions]);

  const openCreate = () => {
    setEditingRole(null);
    setRoleName('');
    setSelectedPerms(['dashboard.view']);
    setError(null);
    setModalOpen(true);
  };

  const openEdit = (role: RoleDto) => {
    setEditingRole(role);
    setRoleName(role.name);
    setSelectedPerms(role.permissions ?? []);
    setError(null);
    setModalOpen(true);
  };

  const togglePermission = (key: string) => {
    setSelectedPerms((prev) =>
      prev.includes(key) ? prev.filter((p) => p !== key) : [...prev, key]
    );
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      if (editingRole) {
        await adminRbacApi.updateRole(editingRole.id, {
          name: roleName.trim(),
          permissions: selectedPerms,
        });
      } else {
        await adminRbacApi.createRole({
          name: roleName.trim(),
          permissions: selectedPerms,
        });
      }
      await queryClient.invalidateQueries({ queryKey: ['admin', 'rbac', 'roles'] });
      setModalOpen(false);
    } catch (err: any) {
      setError(err?.response?.data?.detail || 'Không thể lưu vai trò.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleDelete = async (role: RoleDto) => {
    if (!window.confirm(`Xóa vai trò "${role.name}"?`)) return;
    setDeletingId(role.id);
    try {
      await adminRbacApi.deleteRole(role.id);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'rbac', 'roles'] });
    } catch (err: any) {
      window.alert(err?.response?.data?.detail || 'Không thể xóa vai trò.');
    } finally {
      setDeletingId(null);
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-900">Vai trò & Phân quyền</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Tạo vai trò và gán quyền chi tiết (áp dụng ngay lập tức qua HybridCache + Redis).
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
          <Button type="button" variant="default" size="sm" onClick={openCreate}>
            <Plus className="w-3.5 h-3.5" />
            <span>Tạo vai trò</span>
          </Button>
        </div>
      </div>

      {isLoading ? (
        <div className="bg-white border border-slate-200 rounded-2xl py-16 flex items-center justify-center">
          <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
          <span className="text-sm text-slate-500">Đang tải danh sách vai trò...</span>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {(roles ?? []).map((role) => {
            const isAdminRole = role.name.toLowerCase() === 'admin';
            return (
              <div
                key={role.id}
                className="bg-white border border-slate-200 rounded-2xl p-5 flex flex-col justify-between space-y-4"
              >
                <div className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-center gap-2.5">
                      <div className="w-9 h-9 rounded-xl bg-orange-50 text-[#ff5636] flex items-center justify-center shrink-0">
                        <Shield className="w-4 h-4" />
                      </div>
                      <div>
                        <div className="font-bold text-slate-900 flex items-center gap-1.5">
                          <span>{role.name}</span>
                          {role.isSystem && (
                            <span className="px-1.5 py-0.5 rounded bg-slate-100 text-slate-500 text-[10px] font-semibold">
                              Mặc định
                            </span>
                          )}
                        </div>
                        <div className="text-xs text-slate-500">
                          {role.userCount} tài khoản • {role.permissions.length} quyền
                        </div>
                      </div>
                    </div>
                  </div>

                  <div className="flex flex-wrap gap-1.5">
                    {role.permissions.length === 0 ? (
                      <span className="text-xs text-slate-400">Không có quyền quản trị</span>
                    ) : (
                      role.permissions.map((perm) => (
                        <span
                          key={perm}
                          className="px-2 py-0.5 rounded-md bg-slate-100 text-slate-700 text-[11px] font-mono"
                        >
                          {perm}
                        </span>
                      ))
                    )}
                  </div>
                </div>

                <div className="pt-3 border-t border-slate-100 flex items-center justify-end gap-2">
                  {!isAdminRole && (
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() => openEdit(role)}
                    >
                      <Pencil className="w-3.5 h-3.5" />
                      <span>Phân quyền</span>
                    </Button>
                  )}
                  {!role.isSystem && (
                    <Button
                      type="button"
                      variant="destructive"
                      size="sm"
                      disabled={deletingId === role.id}
                      onClick={() => void handleDelete(role)}
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                      <span>Xóa</span>
                    </Button>
                  )}
                  {isAdminRole && (
                    <span className="text-xs text-slate-400 font-medium">Toàn quyền hệ thống</span>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {modalOpen && (
        <div className="fixed inset-0 z-50 bg-black/40 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xl w-full max-w-2xl max-h-[90vh] flex flex-col overflow-hidden">
            <div className="px-5 py-4 border-b border-slate-100 flex items-center justify-between">
              <h2 className="text-base font-bold text-slate-900">
                {editingRole ? `Phân quyền: ${editingRole.name}` : 'Tạo vai trò mới'}
              </h2>
              <button
                type="button"
                onClick={() => setModalOpen(false)}
                className="p-1.5 rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-700 cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <form
              onSubmit={(e) => void handleSave(e)}
              className="p-5 space-y-4 overflow-y-auto flex-1"
            >
              {error && (
                <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
                  {error}
                </div>
              )}

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">
                  Tên vai trò
                </label>
                <input
                  type="text"
                  required
                  disabled={Boolean(editingRole?.isSystem)}
                  value={roleName}
                  onChange={(e) => setRoleName(e.target.value)}
                  placeholder="VD: WarehouseStaff, OrderManager..."
                  className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636] disabled:bg-slate-50"
                />
              </div>

              <div className="space-y-3">
                <div className="text-xs font-semibold text-slate-700">
                  Chọn quyền ({selectedPerms.length} đã chọn)
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  {groupedPermissions.map(([groupName, perms]) => (
                    <div
                      key={groupName}
                      className="rounded-xl border border-slate-200 p-3 space-y-2 bg-slate-50/50"
                    >
                      <div className="text-xs font-bold text-slate-800">{groupName}</div>
                      <div className="space-y-1.5">
                        {perms.map((p) => {
                          const checked = selectedPerms.includes(p.key);
                          return (
                            <label
                              key={p.key}
                              className="flex items-start gap-2 text-xs cursor-pointer select-none"
                            >
                              <input
                                type="checkbox"
                                checked={checked}
                                onChange={() => togglePermission(p.key)}
                                className="mt-0.5 rounded border-slate-300 text-[#ff5636] focus:ring-[#ff5636]"
                              />
                              <div>
                                <div className="font-medium text-slate-800">{p.label}</div>
                                <div className="text-[11px] font-mono text-slate-400">{p.key}</div>
                              </div>
                            </label>
                          );
                        })}
                      </div>
                    </div>
                  ))}
                </div>
              </div>

              <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
                <Button
                  type="button"
                  variant="outline"
                  size="md"
                  onClick={() => setModalOpen(false)}
                >
                  Hủy
                </Button>
                <Button type="submit" variant="default" size="md" disabled={submitting}>
                  <Check className="w-4 h-4" />
                  <span>{submitting ? 'Đang lưu...' : 'Lưu vai trò'}</span>
                </Button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
