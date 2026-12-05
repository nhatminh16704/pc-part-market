import React, { useEffect, useState } from 'react';
import { Clock } from 'lucide-react';

const getRemainingSeconds = (expiresAt?: string | null): number | null => {
  if (!expiresAt) return null;
  const target = Date.parse(expiresAt);
  if (Number.isNaN(target)) return null;
  return Math.max(0, Math.floor((target - Date.now()) / 1000));
};

export const PaymentCountdown: React.FC<{ expiresAt?: string | null; className?: string }> = ({
  expiresAt,
  className = '',
}) => {
  const [remaining, setRemaining] = useState<number | null>(() => getRemainingSeconds(expiresAt));

  useEffect(() => {
    setRemaining(getRemainingSeconds(expiresAt));
    if (!expiresAt) return;

    const timer = window.setInterval(() => {
      const next = getRemainingSeconds(expiresAt);
      setRemaining(next);
      if (next !== null && next <= 0) {
        window.clearInterval(timer);
      }
    }, 1000);

    return () => window.clearInterval(timer);
  }, [expiresAt]);

  if (remaining === null) return null;

  const mins = Math.floor(remaining / 60);
  const secs = remaining % 60;
  const formatted = `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;

  return (
    <div
      className={`inline-flex items-center gap-1.5 text-xs font-semibold px-2.5 py-1 rounded-full ${
        remaining === 0
          ? 'bg-rose-50 text-rose-700 border border-rose-200'
          : 'bg-amber-50 text-amber-800 border border-amber-200'
      } ${className}`}
    >
      <Clock className="w-3.5 h-3.5 shrink-0" />
      <span>{remaining === 0 ? 'Đã hết hạn thanh toán' : `Hạn thanh toán: ${formatted}`}</span>
    </div>
  );
};
