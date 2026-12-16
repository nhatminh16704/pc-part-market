import React from 'react';
import { Link } from 'react-router-dom';
import { Cpu, Mail, Phone } from 'lucide-react';

const CURRENT_YEAR = new Date().getFullYear();

export const Footer: React.FC = () => {
  return (
    <footer className="mt-16 md:mt-20 bg-[#002023] text-white border-t border-slate-800 pt-10 pb-8 w-full min-w-0">
      <div className="container-custom grid grid-cols-1 md:grid-cols-3 gap-10 mb-8">
        {/* Brand Col */}
        <div>
          <div className="flex items-center gap-2.5 mb-4">
            <div className="w-9 h-9 rounded-xl bg-gradient-to-br from-[#ff5636] to-[#e63e1c] flex items-center justify-center">
              <Cpu className="w-5 h-5 text-white" />
            </div>
            <span className="text-xl font-extrabold font-heading text-white">
              PC PART <span className="text-[#ff5636]">MARKET</span>
            </span>
          </div>
          <p className="text-slate-300 text-sm leading-relaxed mb-4">
            Hệ thống cung cấp linh kiện PC, gaming gear và máy trạm đồ họa chính hãng.
          </p>
          <div className="flex flex-col gap-2 text-slate-300 text-xs">
            <div className="flex items-center gap-2">
              <Phone className="w-4 h-4 text-[#ff5636] shrink-0" />
              <span>Hotline: <strong className="text-white">1900 8888</strong> (08:30 - 21:30)</span>
            </div>
            <div className="flex items-center gap-2">
              <Mail className="w-4 h-4 text-[#ff5636] shrink-0" />
              <span>support@pcpartmarket.vn</span>
            </div>
          </div>
        </div>

        {/* Col 2 */}
        <div>
          <h4 className="text-sm font-bold uppercase tracking-wider text-white mb-4">
            Danh Mục Sản Phẩm
          </h4>
          <ul className="flex flex-col gap-2 text-xs text-slate-300">
            <li><Link to="/category/vga-card-man-hinh" className="hover:text-[#ff5636] transition-colors">VGA - Card màn hình</Link></li>
            <li><Link to="/category/cpu-bo-vi-xu-ly" className="hover:text-[#ff5636] transition-colors">CPU - Bộ vi xử lý</Link></li>
            <li><Link to="/category/mainboard-bo-mach-chu" className="hover:text-[#ff5636] transition-colors">Mainboard - Bo mạch chủ</Link></li>
            <li><Link to="/category/ram-bo-nho-trong" className="hover:text-[#ff5636] transition-colors">RAM - Bộ nhớ trong</Link></li>
            <li><Link to="/category/keyboard" className="hover:text-[#ff5636] transition-colors">Bàn phím cơ</Link></li>
            <li><Link to="/category/mouse" className="hover:text-[#ff5636] transition-colors">Chuột gaming</Link></li>
          </ul>
        </div>

        {/* Col 3 */}
        <div>
          <h4 className="text-sm font-bold uppercase tracking-wider text-white mb-4">
            Chính Sách & Dịch Vụ
          </h4>
          <ul className="flex flex-col gap-2 text-xs text-slate-300">
            <li><span>Bảo hành chính hãng 1-đổi-1 trong 30 ngày</span></li>
            <li><span>Giao hàng toàn quốc, nội thành siêu tốc</span></li>
            <li><span>Tư vấn cấu hình & kiểm tra tương thích PC</span></li>
            <li><span>Hỗ trợ đổi trả & hoàn tiền minh bạch</span></li>
          </ul>
        </div>
      </div>

      <div className="container-custom pt-6 border-t border-white/10 flex flex-col sm:flex-row items-center justify-between gap-4 text-xs text-slate-400">
        <div>
          © {CURRENT_YEAR} PC Part Market.
        </div>
      </div>
    </footer>
  );
};
