import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Eye, Loader2, Lock, RefreshCw, Search, Unlock, User } from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  adminCustomersApi,
  type UserAccountStatus,
} from '@/features/customers/api/adminCustomersApi';
import { hasPermission } from '@/features/auth/components/AuthInitializer';
import { useAuthStore } from '@/features/auth/stores/authStore';

const STATUS_BADGE: Record<string, { label: string; className: string }> = {
  ACTIVE: { label: 'Hoạt động', className: 'bg-emerald-500 text-white' },
  LOCKED: { label: 'Đã khóa', className: 'bg-amber-500 text-white' },
  BANNED: { label: 'Bị cấm', className: 'bg-rose-500 text-white' },
};

export const Customers: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const user = useAuthStore((s) => s.user);
  const canLockCustomer = hasPermission(user, 'customers.lock');
  const [searchInput, setSearchInput] = useState('');
  const [q, setQ] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const pageSize = 20;

  const { data, isLoading, isFetching, refetch } = useQuery({
    queryKey: ['admin', 'customers', { q, pageIndex, pageSize }],
    queryFn: () =>
      adminCustomersApi.getCustomers({
        q: q || undefined,
        pageIndex,
        pageSize,
      }),
  });

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault();
    setPageIndex(0);
    setQ(searchInput.trim());
  };

  const handleToggleStatus = async (id: string, nextStatus: UserAccountStatus) => {
    const label = nextStatus === 'LOCKED' ? 'khóa' : 'mở khóa';
    if (!window.confirm(`Bạn có chắc muốn ${label} tài khoản này?`)) return;
    setBusyId(id);
    setActionError(null);
    try {
      await adminCustomersApi.updateCustomerStatus(id, nextStatus);
      await queryClient.invalidateQueries({ queryKey: ['admin', 'customers'] });
    } catch (err: any) {
      setActionError(err?.response?.data?.detail || `Không thể ${label} tài khoản.`);
    } finally {
      setBusyId(null);
    }
  };

  const totalPages = data ? Math.max(1, Math.ceil(data.count / data.pageSize)) : 1;

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-900">Quản lý Khách hàng</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Tra cứu danh sách và thông tin liên hệ khách hàng.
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

      {actionError && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {actionError}
        </div>
      )}

      <div className="bg-white border border-slate-200 rounded-2xl p-4 space-y-4">
        <div className="flex justify-end">
          <form onSubmit={handleSearch} className="flex items-center gap-2">
            <div className="relative">
              <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Tìm email, tên, SĐT..."
                className="h-9 pl-9 pr-3 rounded-xl border border-slate-200 text-xs w-64 focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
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
            <span className="text-sm text-slate-500">Đang tải danh sách khách hàng...</span>
          </div>
        ) : !data || data.data.length === 0 ? (
          <div className="py-12 text-center text-sm text-slate-500">
            Không tìm thấy khách hàng nào.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left border-collapse text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-xs text-slate-500 uppercase">
                  <th className="py-2.5 px-3 font-semibold">Khách hàng</th>
                  <th className="py-2.5 px-3 font-semibold">Email</th>
                  <th className="py-2.5 px-3 font-semibold">Số điện thoại</th>
                  <th className="py-2.5 px-3 font-semibold">Giới tính</th>
                  <th className="py-2.5 px-3 font-semibold">Trạng thái</th>
                  <th className="py-2.5 px-3 font-semibold">Ngày tham gia</th>
                  <th className="py-2.5 px-3 font-semibold text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {data.data.map((c) => {
                  const fullName = [c.lastName, c.firstName].filter(Boolean).join(' ').trim();
                  const statusKey = (c.status || 'ACTIVE').toUpperCase();
                  const badge = STATUS_BADGE[statusKey] ?? {
                    label: statusKey,
                    className: 'bg-slate-500 text-white',
                  };
                  const isActive = statusKey === 'ACTIVE';
                  const isAdminAccount = (c.userType || '').toUpperCase() === 'ADMIN';
                  return (
                    <tr
                      key={c.id}
                      onClick={() => navigate(`/customers/${c.id}`)}
                      className="hover:bg-slate-50 cursor-pointer transition-colors"
                    >
                      <td className="py-3 px-3">
                        <div className="flex items-center gap-2.5">
                          {c.avatarUrl ? (
                            <img
                              src={c.avatarUrl}
                              alt={fullName || c.email}
                              className="w-8 h-8 rounded-full object-cover border border-slate-200"
                            />
                          ) : (
                            <div className="w-8 h-8 rounded-full bg-slate-100 border border-slate-200 flex items-center justify-center">
                              <User className="w-4 h-4 text-slate-400" />
                            </div>
                          )}
                          <span className="font-semibold text-slate-900">
                            {fullName || '(Chưa cập nhật tên)'}
                          </span>
                        </div>
                      </td>
                      <td className="py-3 px-3 text-slate-700">{c.email}</td>
                      <td className="py-3 px-3 text-slate-600">{c.phoneNumber || '-'}</td>
                      <td className="py-3 px-3 text-xs text-slate-500">{c.gender || '-'}</td>
                      <td className="py-3 px-3 whitespace-nowrap">
                        <span
                          className={`inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold ${badge.className}`}
                        >
                          {badge.label}
                        </span>
                      </td>
                      <td className="py-3 px-3 text-xs text-slate-500 whitespace-nowrap">
                        {new Date(c.createdAt).toLocaleString('vi-VN')}
                      </td>
                      <td className="py-3 px-3 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1.5">
                          {canLockCustomer &&
                            !isAdminAccount &&
                            (isActive ? (
                              <Button
                                type="button"
                                variant="destructive"
                                size="sm"
                                disabled={busyId === c.id}
                                onClick={(e) => {
                                  e.stopPropagation();
                                  void handleToggleStatus(c.id, 'LOCKED');
                                }}
                              >
                                <Lock className="w-3.5 h-3.5" />
                                <span>Khóa</span>
                              </Button>
                            ) : (
                              <Button
                                type="button"
                                variant="success"
                                size="sm"
                                disabled={busyId === c.id}
                                onClick={(e) => {
                                  e.stopPropagation();
                                  void handleToggleStatus(c.id, 'ACTIVE');
                                }}
                              >
                                <Unlock className="w-3.5 h-3.5" />
                                <span>Mở khóa</span>
                              </Button>
                            ))}
                          <Link
                            to={`/customers/${c.id}`}
                            onClick={(e) => e.stopPropagation()}
                            className="inline-flex items-center gap-1.5 h-8 px-3 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-slate-700 text-xs font-semibold shadow-xs"
                          >
                            <Eye className="w-3.5 h-3.5" />
                            <span>Xem</span>
                          </Link>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        {data && data.count > pageSize && (
          <div className="flex items-center justify-between pt-3 border-t border-slate-100 text-xs text-slate-600">
            <span>
              Tổng {data.count} khách hàng • Trang {pageIndex + 1}/{totalPages}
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

