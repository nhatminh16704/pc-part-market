import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Loader2, RefreshCw, Search, User } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminCustomersApi } from '@/features/customers/api/adminCustomersApi';

export const Customers: React.FC = () => {
  const [searchInput, setSearchInput] = useState('');
  const [q, setQ] = useState('');
  const [pageIndex, setPageIndex] = useState(0);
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
                  <th className="py-2.5 px-3 font-semibold">Ngày tham gia</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {data.data.map((c) => {
                  const fullName = [c.lastName, c.firstName].filter(Boolean).join(' ').trim();
                  return (
                    <tr key={c.id} className="hover:bg-slate-50 transition-colors">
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
                      <td className="py-3 px-3 text-xs text-slate-500 whitespace-nowrap">
                        {new Date(c.createdAt).toLocaleString('vi-VN')}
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
