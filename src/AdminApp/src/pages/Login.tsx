import React, { useState } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { Loader2, ShieldCheck } from 'lucide-react';
import { authApi } from '@/features/auth/api/authApi';
import { useAuthStore } from '@/features/auth/stores/authStore';
import { isStaffOrAdmin } from '@/features/auth/components/AuthInitializer';

export const Login: React.FC = () => {
  const navigate = useNavigate();
  const location = useLocation();
  const { accessToken, user, setAccessToken, setUser, clearAuth } = useAuthStore();

  const [email, setEmail] = useState('alice');
  const [password, setPassword] = useState('Pass123$');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (accessToken && user && isStaffOrAdmin(user.userType)) {
    return <Navigate to="/" replace />;
  }

  const from = (location.state as { from?: string } | null)?.from || '/';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);

    try {
      const auth = await authApi.login({ email: email.trim(), password });
      setAccessToken(auth.accessToken);

      const me = await authApi.getCurrentUser();
      if (!isStaffOrAdmin(me.userType)) {
        try {
          await authApi.logout();
        } catch {
          // ignore
        }
        clearAuth();
        setError('Tài khoản khách hàng không có quyền truy cập trang quản trị.');
        return;
      }

      setUser(me);
      navigate(from, { replace: true });
    } catch (err: any) {
      clearAuth();
      const msg = err?.response?.data?.message || err?.response?.data || 'Đăng nhập thất bại.';
      setError(typeof msg === 'string' ? msg : 'Email hoặc mật khẩu không đúng.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center bg-slate-100 px-4">
      <div className="w-full max-w-md bg-white border border-slate-200 rounded-2xl shadow-sm p-8">
        <div className="flex items-center gap-3 mb-6">
          <div className="w-10 h-10 rounded-xl bg-[#ff5636] flex items-center justify-center">
            <ShieldCheck className="w-6 h-6 text-white" />
          </div>
          <div>
            <h1 className="text-xl font-extrabold text-slate-900">PC Part Market Admin</h1>
            <p className="text-xs text-slate-500">Đăng nhập dành cho Nhân viên & Quản trị viên</p>
          </div>
        </div>

        {error && (
          <div className="mb-4 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
            {error}
          </div>
        )}

        <form onSubmit={(e) => void handleSubmit(e)} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              Tên đăng nhập hoặc Email
            </label>
            <input
              type="text"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="alice"
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            />
          </div>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">Mật khẩu</label>
            <input
              type="password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="••••••••"
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            />
          </div>

          <button
            type="submit"
            disabled={submitting}
            className="w-full h-10 rounded-xl bg-[#ff5636] hover:bg-[#e63e1c] text-white text-sm font-bold flex items-center justify-center gap-2 transition-colors disabled:opacity-60 cursor-pointer"
          >
            {submitting && <Loader2 className="w-4 h-4 animate-spin" />}
            <span>{submitting ? 'Đang đăng nhập...' : 'Đăng nhập'}</span>
          </button>
        </form>

        <div className="mt-5 rounded-xl border border-slate-200 bg-slate-50 px-3.5 py-2.5 text-xs text-slate-600 flex items-center justify-between gap-2">
          <div>
            <span className="font-semibold text-slate-800">Tài khoản test (Admin):</span>{' '}
            <code className="font-mono text-slate-900">alice</code> /{' '}
            <code className="font-mono text-slate-900">Pass123$</code>
          </div>
          <button
            type="button"
            onClick={() => {
              setEmail('alice');
              setPassword('Pass123$');
            }}
            className="text-[#ff5636] font-semibold hover:underline shrink-0 cursor-pointer"
          >
            Điền nhanh
          </button>
        </div>
      </div>
    </div>
  );
};

