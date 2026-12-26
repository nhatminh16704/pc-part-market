import React, { useState, useRef, useEffect } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { formatVND } from '@/utils/format';
import {
  Bot,
  Send,
  X,
  Sparkles,
  Trash2,
  ChevronRight,
  Cpu,
  ImagePlus,
  Package,
  RefreshCw,
  ExternalLink,
} from 'lucide-react';

const ORDER_STATUS_META: Record<string, { label: string; className: string }> = {
  AwaitingPayment: { label: 'Chờ thanh toán', className: 'bg-amber-100 text-amber-800 border-amber-200' },
  StockConfirmed: { label: 'Chờ xác nhận', className: 'bg-sky-100 text-sky-800 border-sky-200' },
  Paid: { label: 'Chờ xác nhận', className: 'bg-sky-100 text-sky-800 border-sky-200' },
  Shipped: { label: 'Chờ giao hàng', className: 'bg-indigo-100 text-indigo-800 border-indigo-200' },
  Delivered: { label: 'Đã giao', className: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  Cancelled: { label: 'Đã hủy', className: 'bg-rose-100 text-rose-800 border-rose-200' },
  Pending: { label: 'Đang xử lý', className: 'bg-slate-100 text-slate-700 border-slate-200' },
};
import type { ChatMessage, QuickPrompt } from '../types';
import { streamChatMessage, type ChatImageAttachment, type ChatPageContext } from '../api/aiChatApi';

interface AttachedImage extends ChatImageAttachment {
  previewUrl: string;
}

const MAX_IMAGE_DIM = 1024;
const MAX_UPLOAD_FILE_BYTES = 10 * 1024 * 1024;

const compressImageToBase64 = (file: File): Promise<AttachedImage> =>
  new Promise((resolve, reject) => {
    if (!file.type.startsWith('image/')) {
      reject(new Error('Vui lòng chọn file ảnh (JPG, PNG, WebP).'));
      return;
    }
    if (file.size > MAX_UPLOAD_FILE_BYTES) {
      reject(new Error('Ảnh quá lớn (tối đa 10 MB).'));
      return;
    }
    const reader = new FileReader();
    reader.onerror = () => reject(new Error('Không thể đọc file ảnh.'));
    reader.onload = () => {
      const img = new Image();
      img.onerror = () => reject(new Error('File ảnh không hợp lệ.'));
      img.onload = () => {
        const scale = Math.min(1, MAX_IMAGE_DIM / Math.max(img.width, img.height));
        const width = Math.max(1, Math.round(img.width * scale));
        const height = Math.max(1, Math.round(img.height * scale));
        const canvas = document.createElement('canvas');
        canvas.width = width;
        canvas.height = height;
        const ctx = canvas.getContext('2d');
        if (!ctx) {
          reject(new Error('Trình duyệt không hỗ trợ xử lý ảnh.'));
          return;
        }
        ctx.drawImage(img, 0, 0, width, height);
        const dataUrl = canvas.toDataURL('image/jpeg', 0.85);
        const base64 = dataUrl.split(',')[1] ?? '';
        resolve({ base64, mediaType: 'image/jpeg', previewUrl: dataUrl });
      };
      img.src = String(reader.result);
    };
    reader.readAsDataURL(file);
  });

const QUICK_PROMPTS: QuickPrompt[] = [
  { label: '🔥 Card RTX 3060 ASUS', prompt: 'Tìm cho tôi card màn hình RTX 3060 của ASUS' },
  { label: '⚡ Tìm CPU Core i5', prompt: 'Có những dòng CPU Intel Core i5 nào?' },
  { label: '💰 Tư vấn PC 20 triệu', prompt: 'Tư vấn cấu hình máy tính chơi game tầm 20 triệu VNĐ' },
  { label: '🚀 RAM DDR5 giá tốt', prompt: 'Tìm kit RAM DDR5 cho bo mạch chủ mới nhất' },
];

const INITIAL_MESSAGE: ChatMessage = {
  id: 'init-msg',
  sender: 'assistant',
  text: 'Xin chào! 👋 Tôi là **Trợ lý AI của PC Part Market**.\n\nTôi có thể giúp bạn tra cứu giá cả linh kiện máy tính có sẵn trong kho, kiểm tra tương thích và tư vấn cấu hình PC tối ưu nhất. Bạn đang cần tìm linh kiện gì hôm nay?',
  timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
};

export const ChatWidget: React.FC = () => {
  const location = useLocation();
  const [isOpen, setIsOpen] = useState(false);
  const [input, setInput] = useState('');
  const [attachedImage, setAttachedImage] = useState<AttachedImage | null>(null);
  const [isLoading, setIsLoading] = useState(false);
  const [sessionId] = useState<string>(() =>
    typeof crypto !== 'undefined' && crypto.randomUUID
      ? crypto.randomUUID()
      : `sess-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
  );
  const [messages, setMessages] = useState<ChatMessage[]>([INITIAL_MESSAGE]);

  const messagesEndRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const handleImageFile = async (file: File) => {
    try {
      const processed = await compressImageToBase64(file);
      setAttachedImage(processed);
    } catch (err: any) {
      setMessages((prev) => [
        ...prev,
        {
          id: `err-${Date.now()}`,
          sender: 'assistant',
          text: `⚠️ ${err?.message || 'Không thể đính kèm ảnh.'}`,
          timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
          isError: true,
        },
      ]);
    }
  };

  const scrollToBottom = () => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  };

  useEffect(() => {
    if (isOpen) {
      scrollToBottom();
      setTimeout(() => inputRef.current?.focus(), 150);
    }
  }, [isOpen, messages, isLoading]);

  const handleSend = async (messageText?: string) => {
    const textToSend = (messageText ?? input).trim();
    const imageToSend = messageText ? null : attachedImage;
    if ((!textToSend && !imageToSend) || isLoading) return;

    const userMsg: ChatMessage = {
      id: `user-${Date.now()}`,
      sender: 'user',
      text: textToSend || 'Tìm sản phẩm trong ảnh giúp mình',
      imagePreviewUrl: imageToSend?.previewUrl,
      timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
    };

    setMessages((prev) => [...prev, userMsg]);
    setInput('');
    if (imageToSend) setAttachedImage(null);
    setIsLoading(true);

    try {
      const path = location.pathname;
      const pageContext: ChatPageContext | undefined = (() => {
        if (path.startsWith('/products/seo/')) {
          return { current_product_id: decodeURIComponent(path.replace('/products/seo/', '').split('/')[0] ?? '') };
        }
        if (path.startsWith('/products/') && path !== '/products/new') {
          return { current_product_id: decodeURIComponent(path.replace('/products/', '').split('/')[0] ?? '') };
        }
        if (path.startsWith('/category/')) {
          return { current_category: decodeURIComponent(path.replace('/category/', '').split('/')[0] ?? '') };
        }
        return undefined;
      })();

      const assistantMsgId = `ai-${Date.now()}`;
      let createdAssistantMsg = false;

      await streamChatMessage(
        textToSend,
        pageContext,
        sessionId,
        {
        onDelta: (chunk) => {
          if (!createdAssistantMsg) {
            createdAssistantMsg = true;
            setIsLoading(false);
            setMessages((prev) => [
              ...prev,
              {
                id: assistantMsgId,
                sender: 'assistant',
                text: chunk,
                timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
              },
            ]);
          } else {
            setMessages((prev) =>
              prev.map((m) => (m.id === assistantMsgId ? { ...m, text: m.text + chunk } : m)),
            );
          }
        },
        onDone: (payload) => {
          if (!createdAssistantMsg) {
            createdAssistantMsg = true;
            setIsLoading(false);
            setMessages((prev) => [
              ...prev,
              {
                id: assistantMsgId,
                sender: 'assistant',
                text: '',
                timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
                products: payload.products,
                orders: payload.orders,
              },
            ]);
          } else if (
            (payload.products && payload.products.length > 0) ||
            (payload.orders && payload.orders.length > 0)
          ) {
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantMsgId
                  ? {
                      ...m,
                      ...(payload.products && payload.products.length > 0 ? { products: payload.products } : {}),
                      ...(payload.orders && payload.orders.length > 0 ? { orders: payload.orders } : {}),
                    }
                  : m,
              ),
            );
          }
        },
        },
        imageToSend ? { base64: imageToSend.base64, mediaType: imageToSend.mediaType } : undefined,
      );
    } catch (err: any) {
      const errorMsg: ChatMessage = {
        id: `err-${Date.now()}`,
        sender: 'assistant',
        text: `⚠️ **Không thể lấy phản hồi:** ${err.message || 'Lỗi không xác định.'}`,
        timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
        isError: true,
      };
      setMessages((prev) => [...prev, errorMsg]);
    } finally {
      setIsLoading(false);
    }
  };

  const handleClearChat = () => {
    setMessages([
      {
        ...INITIAL_MESSAGE,
        timestamp: new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }),
      },
    ]);
  };

  const renderFormattedText = (text: string) => {
    const lines = text.split('\n');
    return lines.map((line, idx) => {
      const trimmed = line.trim();

      // Heading 2 (e.g. ## 🔹 Core i5 thế hệ 10)
      if (trimmed.startsWith('## ')) {
        return (
          <h3 key={idx} className="font-bold text-[#002023] text-sm mt-3 mb-1.5 flex items-center gap-1.5 border-b border-slate-200 pb-1">
            <Cpu className="w-4 h-4 text-[#ff5636] shrink-0" />
            <span>{trimmed.replace(/^##\s+/, '')}</span>
          </h3>
        );
      }

      // Heading 3 / 4
      if (trimmed.startsWith('### ')) {
        return (
          <h4 key={idx} className="font-bold text-[#004147] text-xs mt-2 mb-1 flex items-center gap-1.5">
            <Cpu className="w-3.5 h-3.5 text-[#ff5636] shrink-0" />
            <span>{trimmed.replace(/^###\s+/, '')}</span>
          </h4>
        );
      }

      // Divider line
      if (trimmed.startsWith('---')) {
        return <hr key={idx} className="border-slate-200 my-2" />;
      }

      // Markdown Table Rows (e.g. | Model | Giá | or |---|---|)
      if (trimmed.startsWith('|') && trimmed.endsWith('|')) {
        // Skip table separator line |---|---|
        if (/^\|[\s\-:|]+\|$/.test(trimmed)) {
          return null;
        }

        const cells = trimmed
          .split('|')
          .map((c) => c.trim())
          .filter(Boolean);

        // Skip generic table header row (Model, Giá, Thông số...)
        const isHeaderRow = cells.some((c) =>
          ['model', 'tên', 'giá', 'nhân/luồng', 'xung nhịp', 'cache', 'thông số'].includes(c.toLowerCase())
        );
        if (isHeaderRow) {
          return null;
        }

        // Render table row as clean, compact item
        const [firstCell, ...otherCells] = cells;
        return (
          <div
            key={idx}
            className="my-1 p-2 rounded-lg bg-slate-50 border border-slate-200 flex flex-wrap items-center justify-between gap-1.5 text-xs text-slate-700"
          >
            <div className="font-semibold text-slate-900 flex items-center gap-1.5">
              <span className="w-1.5 h-1.5 rounded-full bg-[#ff5636] inline-block"></span>
              {parseInlineMarkdown(firstCell)}
            </div>
            {otherCells.length > 0 && (
              <div className="flex flex-wrap items-center gap-1.5 text-[11px] text-slate-600">
                {otherCells.map((cell, cIdx) => (
                  <span
                    key={cIdx}
                    className="bg-white px-1.5 py-0.5 rounded border border-slate-200 text-slate-700 font-medium"
                  >
                    {parseInlineMarkdown(cell)}
                  </span>
                ))}
              </div>
            )}
          </div>
        );
      }

      // Bullet points
      if (trimmed.startsWith('* ') || trimmed.startsWith('- ')) {
        const bulletText = trimmed.substring(2);
        return (
          <li key={idx} className="ml-4 list-disc text-slate-700 text-xs my-0.5 leading-relaxed">
            {parseInlineMarkdown(bulletText)}
          </li>
        );
      }

      // Blank line
      if (!trimmed) {
        return null;
      }

      return (
        <p key={idx} className="text-xs text-slate-700 my-1 leading-relaxed">
          {parseInlineMarkdown(line)}
        </p>
      );
    });
  };

  const parseInlineMarkdown = (content: string) => {
    // Support **bold** and internal markdown links [label](/path)
    const parts = content.split(/(\*\*.*?\*\*|\[[^\]]+\]\(\/[^\s)]+\))/g);
    return parts.map((part, i) => {
      if (part.startsWith('**') && part.endsWith('**')) {
        const boldText = part.slice(2, -2);
        // Highlight price VND specially
        if (boldText.includes('VNĐ') || boldText.includes('đ') || boldText.includes('VND')) {
          return (
            <span key={i} className="font-bold text-[#ff5636] bg-[#ff5636]/10 px-1 py-0.5 rounded text-[11px]">
              {boldText}
            </span>
          );
        }
        return (
          <strong key={i} className="font-bold text-slate-900">
            {boldText}
          </strong>
        );
      }
      const linkMatch = part.match(/^\[([^\]]+)\]\((\/[^\s)]+)\)$/);
      if (linkMatch) {
        const [, label, to] = linkMatch;
        return (
          <Link
            key={i}
            to={to}
            className="font-semibold text-[#ff5636] hover:text-[#e03e1e] underline underline-offset-2"
          >
            {label}
          </Link>
        );
      }
      return part;
    });
  };

  return (
    <>
      {/* Floating Launcher Button */}
      {!isOpen && (
        <div className="fixed bottom-6 right-6 z-40 flex items-center gap-3">
          <button
            type="button"
            onClick={() => setIsOpen(true)}
            className="hidden sm:flex items-center gap-2 bg-white hover:bg-orange-50 text-slate-800 border border-slate-200 px-3.5 py-1.5 rounded-full text-xs font-medium shadow-md cursor-pointer transition-colors"
          >
            <Sparkles className="w-3.5 h-3.5 text-[#ff5636]" />
            <span>Hỏi AI tư vấn PC & tra cứu kho</span>
          </button>

          <button
            type="button"
            onClick={() => setIsOpen(true)}
            className="group relative w-14 h-14 rounded-2xl bg-[#ff5636] hover:bg-[#e03e1e] p-0.5 shadow-xl shadow-[#ff5636]/30 hover:scale-105 active:scale-95 transition-all duration-300 cursor-pointer"
            title="Mở Trợ lý AI PC Part Market"
            aria-label="Mở Trợ lý AI PC Part Market"
          >
            <div className="w-full h-full rounded-[14px] flex items-center justify-center">
              <Bot className="w-7 h-7 text-white group-hover:scale-110 transition-transform duration-300" />
            </div>

            {/* Pulsing online badge */}
            <span className="absolute -top-1 -right-1 flex h-4 w-4">
              <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-emerald-400 opacity-75"></span>
              <span className="relative inline-flex rounded-full h-4 w-4 bg-emerald-500 border-2 border-white"></span>
            </span>
          </button>
        </div>
      )}

      {/* Floating Chat Modal */}
      {isOpen && (
        <div className="fixed right-4 sm:right-6 bottom-4 sm:bottom-6 z-40 transition-all duration-300 flex flex-col w-[calc(100vw-2rem)] sm:w-[420px] h-[580px] max-h-[85vh] rounded-2xl bg-white border border-slate-200 shadow-2xl overflow-hidden">
          {/* Header */}
          <div className="bg-[#002023] px-4 py-3 border-b border-[#004147] flex items-center justify-between select-none">
            <div className="flex items-center gap-2.5">
              <div className="relative w-8 h-8 rounded-xl bg-[#ff5636] flex items-center justify-center shadow-md shadow-[#ff5636]/30">
                <Bot className="w-4 h-4 text-white" />
                <span className="absolute -bottom-0.5 -right-0.5 w-2.5 h-2.5 bg-emerald-400 border-2 border-[#002023] rounded-full"></span>
              </div>
              <div>
                <div className="text-xs font-bold text-white flex items-center gap-1.5">
                  Trợ lý AI PC Part Market
                </div>
                <div className="text-[10px] text-slate-300 flex items-center gap-1">
                  <span className="w-1.5 h-1.5 rounded-full bg-emerald-400 inline-block animate-pulse"></span>
                  Sẵn sàng tư vấn linh kiện & cấu hình PC
                </div>
              </div>
            </div>

            {/* Header controls */}
            <div className="flex items-center gap-1">
              <button
                type="button"
                onClick={handleClearChat}
                className="p-1.5 text-slate-300 hover:text-white hover:bg-white/10 rounded-lg transition-colors cursor-pointer"
                title="Xóa đoạn chat"
              >
                <Trash2 className="w-3.5 h-3.5" />
              </button>
              <button
                type="button"
                onClick={() => setIsOpen(false)}
                className="p-1.5 text-slate-300 hover:text-rose-400 hover:bg-white/10 rounded-lg transition-colors cursor-pointer"
                title="Đóng chat"
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          </div>

          {/* Body Content */}
          <div className="flex-1 flex flex-col min-h-0">
              {/* Messages scroll area */}
              <div className="flex-1 overflow-y-auto p-4 space-y-3.5 bg-slate-50/70 scrollbar-thin scrollbar-thumb-slate-300">
                {messages.map((msg) => (
                  <div
                    key={msg.id}
                    className={`flex flex-col ${msg.sender === 'user' ? 'items-end' : 'items-start'}`}
                  >
                    <div
                      className={`max-w-[88%] rounded-2xl px-3.5 py-2.5 text-xs shadow-xs ${
                        msg.sender === 'user'
                          ? 'bg-[#ff5636] text-white rounded-br-xs'
                          : msg.isError
                          ? 'bg-rose-50 text-rose-800 border border-rose-200 rounded-bl-xs'
                          : 'bg-white text-slate-800 border border-slate-200 rounded-bl-xs'
                      }`}
                    >
                      {msg.sender === 'assistant' ? (
                        <div>
                          {renderFormattedText(msg.text)}

                          {/* Render Rich Product Cards if any products were retrieved */}
                          {msg.products && msg.products.length > 0 && (
                            <div className="mt-3 pt-2.5 border-t border-slate-200 space-y-2">
                              <div className="text-[11px] font-semibold text-[#002023] flex items-center gap-1">
                                <Cpu className="w-3.5 h-3.5 text-[#ff5636]" />
                                <span>Linh kiện gợi ý trong kho:</span>
                              </div>
                              <div className="flex flex-col gap-2">
                                {msg.products.map((p) => (
                                  <Link
                                    key={p.id}
                                    to={`/products/${p.id}`}
                                    className="group/card flex items-center gap-2.5 p-2 rounded-xl bg-slate-50 hover:bg-orange-50/60 border border-slate-200 hover:border-[#ff5636]/40 transition-all duration-200"
                                  >
                                    <div className="w-12 h-12 rounded-lg bg-white border border-slate-200 overflow-hidden shrink-0 flex items-center justify-center p-1">
                                      <img
                                        src={p.imageUrl || 'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?auto=format&fit=crop&w=200&q=80'}
                                        alt={p.name}
                                        className="w-full h-full object-contain group-hover/card:scale-105 transition-transform"
                                      />
                                    </div>
                                    <div className="flex-1 min-w-0">
                                      {p.brand && (
                                        <span className="text-[9px] uppercase tracking-wider text-[#ff5636] font-bold block">
                                          {p.brand}
                                        </span>
                                      )}
                                      <div className="text-[11px] font-semibold text-slate-900 truncate group-hover/card:text-[#ff5636] transition-colors">
                                        {p.name}
                                      </div>
                                      <div className="flex items-center justify-between gap-1 mt-0.5">
                                        <span className="text-[11px] font-bold text-[#ff5636]">
                                          {p.price > 0 ? formatVND(p.price) : 'Liên hệ'}
                                        </span>
                                        <span className="text-[9px] text-slate-500 group-hover/card:text-[#ff5636] flex items-center gap-0.5 group-hover/card:translate-x-0.5 transition-transform font-medium">
                                          Xem chi tiết <ExternalLink className="w-2.5 h-2.5" />
                                        </span>
                                      </div>
                                    </div>
                                  </Link>
                                ))}
                              </div>
                            </div>
                          )}

                          {/* Render Order Cards if any orders were retrieved */}
                          {msg.orders && msg.orders.length > 0 && (
                            <div className="mt-3 pt-2.5 border-t border-slate-200 space-y-2">
                              <div className="text-[11px] font-semibold text-[#002023] flex items-center gap-1">
                                <Package className="w-3.5 h-3.5 text-[#ff5636]" />
                                <span>Đơn hàng của bạn:</span>
                              </div>
                              <div className="flex flex-col gap-2">
                                {msg.orders.map((o) => {
                                  const statusMeta = ORDER_STATUS_META[o.status] ?? {
                                    label: o.status,
                                    className: 'bg-slate-100 text-slate-700 border-slate-200',
                                  };
                                  const formattedDate = o.date
                                    ? new Date(o.date).toLocaleDateString('vi-VN')
                                    : '';
                                  return (
                                    <Link
                                      key={o.order_id}
                                      to={`/orders/${o.order_id}`}
                                      className="group/order flex items-center gap-2.5 p-2 rounded-xl bg-slate-50 hover:bg-orange-50/60 border border-slate-200 hover:border-[#ff5636]/40 transition-all duration-200"
                                    >
                                      <div className="w-12 h-12 rounded-lg bg-white border border-slate-200 overflow-hidden shrink-0 flex items-center justify-center p-1">
                                        {o.first_item_image ? (
                                          <img
                                            src={o.first_item_image}
                                            alt={o.first_item_name || o.order_number}
                                            className="w-full h-full object-contain group-hover/order:scale-105 transition-transform"
                                          />
                                        ) : (
                                          <Package className="w-5 h-5 text-slate-400" />
                                        )}
                                      </div>
                                      <div className="flex-1 min-w-0">
                                        <div className="flex items-center justify-between gap-1">
                                          <span className="text-[10px] font-bold text-[#002023] truncate">
                                            {o.order_number}
                                          </span>
                                          <span
                                            className={`text-[9px] font-semibold px-1.5 py-0.5 rounded-full border shrink-0 ${statusMeta.className}`}
                                          >
                                            {statusMeta.label}
                                          </span>
                                        </div>
                                        {o.first_item_name && (
                                          <div className="text-[10px] text-slate-600 truncate mt-0.5">
                                            {o.first_item_name}
                                            {o.item_count > 1 ? ` (+${o.item_count - 1})` : ''}
                                          </div>
                                        )}
                                        <div className="flex items-center justify-between gap-1 mt-0.5">
                                          <span className="text-[11px] font-bold text-[#ff5636]">
                                            {formatVND(o.total)}
                                          </span>
                                          <span className="text-[9px] text-slate-500 flex items-center gap-1 font-medium">
                                            {formattedDate}
                                            <ExternalLink className="w-2.5 h-2.5 group-hover/order:text-[#ff5636]" />
                                          </span>
                                        </div>
                                      </div>
                                    </Link>
                                  );
                                })}
                              </div>
                            </div>
                          )}
                        </div>
                      ) : (
                        <div>
                          {msg.imagePreviewUrl && (
                            <img
                              src={msg.imagePreviewUrl}
                              alt="Ảnh đính kèm"
                              className="max-h-40 rounded-lg mb-1.5 object-contain bg-white/10"
                            />
                          )}
                          <p className="whitespace-pre-wrap leading-relaxed">{msg.text}</p>
                        </div>
                      )}
                    </div>
                    <span className="text-[10px] text-slate-400 mt-1 px-1">{msg.timestamp}</span>
                  </div>
                ))}

                {/* Loading indicator */}
                {isLoading && (
                  <div className="flex items-center gap-2 text-xs text-slate-700 bg-white border border-slate-200 rounded-2xl rounded-bl-xs px-3.5 py-2.5 max-w-[75%] shadow-xs animate-pulse">
                    <RefreshCw className="w-3.5 h-3.5 animate-spin text-[#ff5636]" />
                    <span>AI đang phân tích & tra cứu catalog...</span>
                  </div>
                )}
                <div ref={messagesEndRef} />
              </div>

              {/* Quick Prompt Chips */}
              <div className="px-3 py-2 bg-white border-t border-slate-200 flex gap-1.5 overflow-x-auto scrollbar-none">
                {QUICK_PROMPTS.map((item, idx) => (
                  <button
                    key={idx}
                    disabled={isLoading}
                    onClick={() => handleSend(item.prompt)}
                    className="shrink-0 text-[11px] bg-slate-50 hover:bg-orange-50 text-slate-700 hover:text-[#ff5636] border border-slate-200 hover:border-[#ff5636]/40 rounded-full px-2.5 py-1 transition-all flex items-center gap-1 active:scale-95 disabled:opacity-50"
                  >
                    <span>{item.label}</span>
                    <ChevronRight className="w-3 h-3 text-slate-400" />
                  </button>
                ))}
              </div>

              {/* Input Form */}
              <div className="p-3 bg-white border-t border-slate-200">
                {attachedImage && (
                  <div className="mb-2 flex items-center gap-2">
                    <div className="relative inline-block">
                      <img
                        src={attachedImage.previewUrl}
                        alt="Xem trước ảnh"
                        className="h-14 w-14 rounded-lg object-cover border border-slate-200"
                      />
                      <button
                        type="button"
                        onClick={() => setAttachedImage(null)}
                        className="absolute -top-1.5 -right-1.5 w-5 h-5 rounded-full bg-slate-800 hover:bg-rose-600 text-white flex items-center justify-center shadow-sm cursor-pointer"
                        title="Gỡ ảnh"
                      >
                        <X className="w-3 h-3" />
                      </button>
                    </div>
                    <span className="text-[11px] text-slate-500">Đã đính kèm ảnh (sẽ gửi cùng tin nhắn)</span>
                  </div>
                )}
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    handleSend();
                  }}
                  className="flex items-center gap-2"
                >
                  <input
                    ref={fileInputRef}
                    type="file"
                    accept="image/jpeg,image/png,image/webp"
                    className="hidden"
                    onChange={(e) => {
                      const file = e.target.files?.[0];
                      e.target.value = '';
                      if (file) void handleImageFile(file);
                    }}
                  />
                  <button
                    type="button"
                    disabled={isLoading}
                    onClick={() => fileInputRef.current?.click()}
                    className="h-8 w-8 rounded-xl bg-slate-100 hover:bg-orange-50 text-slate-600 hover:text-[#ff5636] flex items-center justify-center transition-all disabled:opacity-40 cursor-pointer shrink-0"
                    title="Đính kèm ảnh (hoặc dán Ctrl+V)"
                  >
                    <ImagePlus className="w-4 h-4" />
                  </button>
                  <input
                    ref={inputRef}
                    type="text"
                    value={input}
                    onChange={(e) => setInput(e.target.value)}
                    onPaste={(e) => {
                      const item = Array.from(e.clipboardData.items).find((i) => i.type.startsWith('image/'));
                      const file = item?.getAsFile();
                      if (file) {
                        e.preventDefault();
                        void handleImageFile(file);
                      }
                    }}
                    placeholder="Hỏi AI hoặc đính kèm ảnh linh kiện..."
                    disabled={isLoading}
                    className="flex-1 bg-slate-50 border border-slate-200 focus:border-[#ff5636] focus:bg-white focus:ring-1 focus:ring-[#ff5636]/30 rounded-xl px-3.5 py-2 text-xs text-slate-900 placeholder-slate-400 outline-none transition-all disabled:opacity-50"
                  />
                  <button
                    type="submit"
                    disabled={(!input.trim() && !attachedImage) || isLoading}
                    className="h-8 w-8 rounded-xl bg-[#ff5636] hover:bg-[#e03e1e] text-white flex items-center justify-center transition-all disabled:opacity-40 disabled:cursor-not-allowed shadow-sm active:scale-95"
                    title="Gửi tin nhắn"
                  >
                    <Send className="w-3.5 h-3.5" />
                  </button>
                </form>
                <div className="text-[10px] text-center text-slate-400 mt-1.5">
                  Được hỗ trợ bởi AI & dữ liệu PC Part Market
                </div>
              </div>
          </div>
        </div>
      )}
    </>
  );
};
