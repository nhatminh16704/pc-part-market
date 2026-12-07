import React, { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Loader2, Lock, Pencil, Plus, RefreshCw, Unlock, UserCog, X } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminRbacApi, type StaffUserDto } from '@/features/rbac/api/adminRbacApi';

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  ACTIVE: { label: 'Hoạt động', className: 'bg-emerald-500 text-white' },
  LOCKED: { label: 'Đã khóa', className: 'bg-amber-500 text-white' },
  BANNED: { label: 'Vô hiệu hóa', className: 'bg-rose-500 text-white' },
};

export const Staff: React.FC = () => {
  const queryClient = useQueryClient();

  const [modalOpen, setModalOpen] = useState(false);
  const [editingUser, setEditingUser] = useState<StaffUserDto | null>(null);
  const [userName, setUserName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [role, setRole] = useState('Staff');
  const [status, setStatus] = useState<'ACTIVE' | 'LOCKED' | 'BANNED'>('ACTIVE');
  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const { data: staffList, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'rbac', 'staff'],
    queryFn: adminRbacApi.getStaff,
  });

  const { data: roles } = useQuery({
    queryKey: ['admin', 'rbac', 'roles'],
    queryFn: adminRbacApi.getRoles,
  });

  const assignableRoles = (roles ?? []).filter((r) => r.name.toLowerCase() !== 'customer');

  const openCreateModal = () => {
    setEditingUser(null);
    setFormError(null);
    setUserName('');
    setEmail('');
    setPassword('');
    setPhoneNumber('');
    setRole('Staff');
    setStatus('ACTIVE');
    setModalOpen(true);
  };

  const openEditModal = (u: StaffUserDto) => {
    setEditingUser(u);
    setFormError(null);
    setUserName(u.userName);
    setEmail(u.email);
    setPassword('');
    setPhoneNumber(u.phoneNumber ?? '');
    setRole(u.roles[0] || (u.userType === 'ADMIN' ? 'Admin' : 'Staff'));
    const normalizedStatus = (u.status || 'ACTIVE').toUpperCase();
    setStatus(
      normalizedStatus === 'LOCKED' || normalizedStatus === 'BANNED' ? normalizedStatus : 'ACTIVE'
    );
    setModalOpen(true);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    setSubmitting(true);
    try {
      if (editingUser) {
        await adminRbacApi.updateStaff(editingUser.id, {
          userName: userName.trim(),
          email: email.trim(),
          phoneNumber: phoneNumber.trim() || undefined,
          role,
          newPassword: password.trim() ? password : undefined,
          status,
        });
      } else {
        await adminRbacApi.createStaff({
          userName: userName.trim(),
          email: email.trim(),
          password,
          phoneNumber: phoneNumber.trim() || undefined,
          role,
        });
      }
      await queryClient.invalidateQueries({ queryKey: ['admin', 'rbac'] });
      setModalOpen(false);
      setEditingUser(null);
    } catch (err: any) {
      setFormError(
        err?.response?.data?.detail ||
          (editingUser ? 'Không thể cập nhật nhân viên.' : 'Không thể tạo tài khoản nhân viên.')
      );
    } finally {
      setSubmitting(false);
    }
  };

  const handleRoleChange = async (userId: string, nextRole: string) => {
    setBusyId(userId);
    setActionError(null);
    try {
      await adminRbacApi.updateStaffRole(userId, nextRole);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'rbac'] });
    } catch (err: any) {
      setActionError(err?.response?.data?.detail || 'Không thể đổi vai trò.');
    } finally {
      setBusyId(null);
    }
  };

  const handleToggleStatus = async (
    userId: string,
    nextStatus: 'ACTIVE' | 'LOCKED' | 'BANNED'
  ) => {
    const label =
      nextStatus === 'LOCKED'
        ? 'khóa'
        : nextStatus === 'BANNED'
          ? 'vô hiệu hóa'
          : 'mở khóa';
    if (!window.confirm(`Bạn có chắc muốn ${label} tài khoản nhân viên này?`)) return;
    setBusyId(userId);
    setActionError(null);
    try {
      await adminRbacApi.updateStaffStatus(userId, nextStatus);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'rbac', 'staff'] });
    } catch (err: any) {
      setActionError(err?.response?.data?.detail || `Không thể ${label} tài khoản.`);
    } finally {
      setBusyId(null);
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-900">Quản lý Nhân viên</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Tạo tài khoản nhân viên, gán vai trò và khóa/mở khóa quyền truy cập.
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
            <span>Thêm nhân viên</span>
          </Button>
        </div>
      </div>

      {actionError && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {actionError}
        </div>
      )}

      <div className="bg-white border border-slate-200 rounded-2xl p-4">
        {isLoading ? (
          <div className="py-16 flex items-center justify-center">
            <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
            <span className="text-sm text-slate-500">Đang tải danh sách nhân viên...</span>
          </div>
        ) : !staffList || staffList.length === 0 ? (
          <div className="py-12 text-center text-sm text-slate-500">
            Chưa có tài khoản nhân viên nào.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-xs text-slate-500 uppercase">
                  <th className="py-2.5 px-3 font-semibold">Tài khoản</th>
                  <th className="py-2.5 px-3 font-semibold">Email</th>
                  <th className="py-2.5 px-3 font-semibold">Số điện thoại</th>
                  <th className="py-2.5 px-3 font-semibold">Vai trò</th>
                  <th className="py-2.5 px-3 font-semibold">Trạng thái</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {staffList.map((u) => {
                  const currentRole = u.roles[0] || (u.userType === 'ADMIN' ? 'Admin' : 'Staff');
                  const isDefaultAdmin = u.userName.toLowerCase() === 'alice';
                  const isAdmin = u.userType === 'ADMIN';
                  const isActive = (u.status || 'ACTIVE').toUpperCase() === 'ACTIVE';
                  const badge = STATUS_BADGE[u.status?.toUpperCase()] ?? {
                    label: u.status,
                    className: 'bg-slate-500 text-white',
                  };
                  return (
                    <tr key={u.id} className="hover:bg-slate-50 transition-colors">
                      <td className="py-3 px-3">
                        <div className="flex items-center gap-2.5">
                          <div className="w-8 h-8 rounded-full bg-slate-100 border border-slate-200 flex items-center justify-center">
                            <UserCog className="w-4 h-4 text-slate-500" />
                          </div>
                          <span className="font-semibold text-slate-900">{u.userName}</span>
                        </div>
                      </td>
                      <td className="py-3 px-3 text-slate-700">{u.email}</td>
                      <td className="py-3 px-3 text-slate-600">{u.phoneNumber || '-'}</td>
                      <td className="py-3 px-3">
                        <select
                          value={currentRole}
                          disabled={isDefaultAdmin || busyId === u.id}
                          onChange={(e) => void handleRoleChange(u.id, e.target.value)}
                          className="h-8 px-2.5 rounded-lg border border-slate-200 text-xs bg-white font-semibold focus:outline-none focus:ring-2 focus:ring-[#ff5636] disabled:bg-slate-100 disabled:text-slate-500"
                        >
                          {assignableRoles.map((r) => (
                            <option key={r.id} value={r.name}>
                              {r.name}
                            </option>
                          ))}
                        </select>
                      </td>
                      <td className="py-3 px-3 whitespace-nowrap">
                        <span
                          className={`inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold ${badge.className}`}
                        >
                          {badge.label}
                        </span>
                      </td>
                      <td className="py-3 px-3 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1.5">
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={() => openEditModal(u)}
                          >
                            <Pencil className="w-3.5 h-3.5" />
                            <span>Sửa</span>
                          </Button>
                          {!isAdmin &&
                            (isActive ? (
                              <>
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  disabled={busyId === u.id}
                                  onClick={() => void handleToggleStatus(u.id, 'LOCKED')}
                                >
                                  <Lock className="w-3.5 h-3.5" />
                                  <span>Khóa</span>
                                </Button>
                                <Button
                                  type="button"
                                  variant="destructive"
                                  size="sm"
                                  disabled={busyId === u.id}
                                  onClick={() => void handleToggleStatus(u.id, 'BANNED')}
                                >
                                  <Ban className="w-3.5 h-3.5" />
                                  <span>Vô hiệu hóa</span>
                                </Button>
                              </>
                            ) : (
                              <Button
                                type="button"
                                variant="success"
                                size="sm"
                                disabled={busyId === u.id}
                                onClick={() => void handleToggleStatus(u.id, 'ACTIVE')}
                              >
                                <Unlock className="w-3.5 h-3.5" />
                                <span>Mở khóa</span>
                              </Button>
                            ))}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {modalOpen && (
        <div className="fixed inset-0 z-50 bg-black/40 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xl w-full max-w-md overflow-hidden">
            <div className="px-5 py-4 border-b border-slate-100 flex items-center justify-between">
              <h2 className="text-base font-bold text-slate-900">
                {editingUser ? `Chỉnh sửa: ${editingUser.userName}` : 'Thêm tài khoản nhân viên'}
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
              {formError && (
                <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
                  {formError}
                </div>
              )}

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">
                  Tên đăng nhập *
                </label>
                <input
                  type="text"
                  required
                  disabled={editingUser?.userName.toLowerCase() === 'alice'}
                  value={userName}
                  onChange={(e) => setUserName(e.target.value)}
                  placeholder="VD: staff_kho1"
                  className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636] disabled:bg-slate-50"
                />
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Email *</label>
                <input
                  type="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="staff@pcpartmarket.vn"
                  className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    {editingUser ? 'Mật khẩu mới' : 'Mật khẩu *'}
                  </label>
                  <input
                    type="password"
                    required={!editingUser}
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder={editingUser ? 'Để trống nếu không đổi' : 'VD: Pass123$'}
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Số điện thoại
                  </label>
                  <input
                    type="text"
                    value={phoneNumber}
                    onChange={(e) => setPhoneNumber(e.target.value)}
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
              </div>

              <div className={editingUser ? 'grid grid-cols-2 gap-3' : ''}>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Vai trò *</label>
                  <select
                    value={role}
                    disabled={editingUser?.userName.toLowerCase() === 'alice'}
                    onChange={(e) => setRole(e.target.value)}
                    className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636] disabled:bg-slate-50"
                  >
                    {assignableRoles.map((r) => (
                      <option key={r.id} value={r.name}>
                        {r.name}
                      </option>
                    ))}
                  </select>
                </div>

                {editingUser && (
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">
                      Trạng thái
                    </label>
                    <select
                      value={status}
                      disabled={editingUser.userType === 'ADMIN'}
                      onChange={(e) =>
                        setStatus(e.target.value as 'ACTIVE' | 'LOCKED' | 'BANNED')
                      }
                      className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636] disabled:bg-slate-50"
                    >
                      <option value="ACTIVE">Hoạt động</option>
                      <option value="LOCKED">Đã khóa</option>
                      <option value="BANNED">Vô hiệu hóa</option>
                    </select>
                  </div>
                )}
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  size="md"
                  onClick={() => setModalOpen(false)}
                >
                  Hủy
                </Button>
                <Button type="submit" variant="default" size="md" disabled={submitting}>
                  {submitting
                    ? 'Đang lưu...'
                    : editingUser
                      ? 'Lưu thay đổi'
                      : 'Tạo nhân viên'}
                </Button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};

