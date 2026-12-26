import React, { useState } from 'react';
import { useParams, Link, useNavigate } from 'react-router-dom';
import { useProduct, useProductBySeo, useVariantAvailability } from '@/features/catalog/hooks/useCatalog';
import { formatVND } from '@/utils/format';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { parseSpecifications } from '@/utils/specs';
import { useCart } from '@/features/cart/hooks/useCart';
import { useAuthStore } from '@/features/auth/stores/authStore';
import { useCreateCheckoutSession } from '@/features/checkout/hooks/useCheckout';
import { ArrowLeft, ShoppingCart, ShieldCheck, Truck, Wrench, Zap } from 'lucide-react';
import type { ProductVariant } from '@/features/catalog/types';

export const ProductDetail: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const accessToken = useAuthStore((s) => s.accessToken);
  const createCheckoutSession = useCreateCheckoutSession();
  const [buyNowError, setBuyNowError] = useState<string | null>(null);
  const isGuid = id && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id);

  const { data: productById, isLoading: loadingId } = useProduct(isGuid ? id : undefined);
  const { data: productBySeo, isLoading: loadingSeo } = useProductBySeo(!isGuid ? id : undefined);

  const product = productById || productBySeo;
  const isLoading = loadingId || loadingSeo;
  const variantIds = product?.variants?.map((v) => v.id) ?? [];
  const { data: availabilityMap } = useVariantAvailability(variantIds);

  const { addItem } = useCart();

  const [selectedVariant, setSelectedVariant] = useState<ProductVariant | undefined>(undefined);
  const [selectedImage, setSelectedImage] = useState<string | null>(null);

  if (isLoading) {
    return (
      <div className="max-w-[1360px] mx-auto px-6 py-16">
        <div className="bg-white border border-slate-200 p-8 flex flex-col md:flex-row gap-8 rounded-2xl shadow-sm">
          <div className="skeleton h-96 w-full md:w-1/2" />
          <div className="flex-1 flex flex-col gap-4">
            <div className="skeleton h-8 w-1/3" />
            <div className="skeleton h-12 w-4/5" />
            <div className="skeleton h-16 w-1/2" />
            <div className="skeleton h-32 w-full mt-auto" />
          </div>
        </div>
      </div>
    );
  }

  if (!product) {
    return (
      <div className="max-w-[1360px] mx-auto px-6 py-20 text-center">
        <div className="text-5xl mb-4">🔍</div>
        <h2 className="text-2xl font-bold mb-2 text-slate-900">Không tìm thấy linh kiện</h2>
        <p className="text-slate-500 mb-6">Sản phẩm này có thể đã ngừng kinh doanh hoặc đường dẫn không đúng.</p>
        <Link to="/">
          <Button variant="default" className="bg-[#ff5636] hover:bg-[#e63e1c]">
            <ArrowLeft className="w-4 h-4 mr-2" />
            <span>Quay lại trang chủ</span>
          </Button>
        </Link>
      </div>
    );
  }

  const currentVariant =
    (selectedVariant && product.variants?.find((v) => v.id === selectedVariant.id)) ||
    product.variants?.[0];
  const availableQuantity = currentVariant
    ? (availabilityMap?.[currentVariant.id] ?? 0)
    : 0;
  const currentImage =
    (selectedImage && product.images?.some((img) => img.imageUrl === selectedImage) ? selectedImage : null) ||
    product.images?.[0]?.imageUrl ||
    'https://images.unsplash.com/photo-1587202372775-e229f172b9d7?auto=format&fit=crop&w=800&q=80';
  const price = currentVariant?.price ?? 0;

  return (
    <div className="max-w-[1360px] mx-auto px-6 py-8">
      <Link to="/" className="inline-flex items-center text-xs font-semibold text-slate-500 hover:text-[#ff5636] mb-5 transition-colors">
        <ArrowLeft className="w-4 h-4 mr-1.5" />
        <span>Quay lại danh mục</span>
      </Link>

      <div className="bg-white border border-slate-200 p-6 md:p-10 rounded-2xl shadow-sm grid grid-cols-1 md:grid-cols-2 gap-10">
        {/* Left: Product Images */}
        <div>
          <div className="h-80 md:h-96 bg-slate-50 rounded-xl border border-slate-200 p-6 flex items-center justify-center overflow-hidden mb-4">
            <img src={currentImage} alt={product.name} className="max-w-full max-h-full object-contain" />
          </div>

          {product.images && product.images.length > 1 && (
            <div className="flex gap-2.5 overflow-x-auto pb-1">
              {product.images.map((img) => (
                <button
                  key={img.id}
                  onClick={() => setSelectedImage(img.imageUrl)}
                  className={`w-16 h-16 rounded-xl border p-1 overflow-hidden transition-all cursor-pointer ${
                    currentImage === img.imageUrl ? 'border-[#ff5636] bg-orange-50/50 ring-2 ring-[#ff5636]/20' : 'border-slate-200 bg-slate-50 hover:border-slate-300'
                  }`}
                >
                  <img src={img.imageUrl} alt="" className="w-full h-full object-contain" />
                </button>
              ))}
            </div>
          )}
        </div>

        {/* Right: Info & Purchase */}
        <div className="flex flex-col gap-5">
          <div>
            {product.brand && (
              <Badge variant="secondary" className="mb-2 bg-slate-100 text-slate-700 font-bold border-slate-200">
                {product.brand.name}
              </Badge>
            )}
            <h1 className="text-2xl md:text-3xl font-extrabold text-slate-900 leading-tight">
              {product.name}
            </h1>
          </div>

          <div className="p-5 rounded-xl bg-orange-50/60 border border-orange-200/80">
            <div className="text-3xl font-extrabold text-[#ff5636] font-heading">
              {price > 0 ? formatVND(price) : 'Liên hệ báo giá'}
            </div>
            {currentVariant?.warrantyMonths && (
              <div className="text-xs text-slate-600 mt-1">
                Bảo hành chính hãng: <strong className="text-slate-900">{currentVariant.warrantyMonths} tháng</strong>
              </div>
            )}
          </div>

          {/* Variants */}
          {product.variants && product.variants.length > 1 && (
            <div>
              <label className="text-xs uppercase tracking-wider text-slate-500 font-bold block mb-2">
                Chọn phiên bản cấu hình:
              </label>
              <div className="flex flex-wrap gap-2">
                {product.variants.map((v) => (
                  <Button
                    key={v.id}
                    variant={currentVariant?.id === v.id ? 'default' : 'outline'}
                    size="sm"
                    onClick={() => setSelectedVariant(v)}
                    className={
                      currentVariant?.id === v.id 
                        ? 'bg-[#ff5636] text-white font-bold' 
                        : 'border-slate-200 text-slate-700 hover:bg-slate-50'
                    }
                  >
                    {v.sku || v.model || formatVND(v.price)}
                  </Button>
                ))}
              </div>
            </div>
          )}

          {/* Short SKU / Stock meta */}
          {currentVariant && (
            <div className="flex flex-wrap items-center gap-3 text-xs text-slate-600">
              {currentVariant.sku && (
                <span>
                  SKU: <strong className="text-slate-900">{currentVariant.sku}</strong>
                </span>
              )}
              <span>•</span>
              <span>
                Tình trạng:{' '}
                <strong className={availableQuantity > 0 ? 'text-emerald-600' : 'text-rose-600'}>
                  {availableQuantity > 0 ? `Còn hàng (${availableQuantity})` : 'Hết hàng'}
                </strong>
              </span>
            </div>
          )}

          {buyNowError && (
            <div className="p-2.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-xs">
              {buyNowError}
            </div>
          )}

          {/* Add to Cart & Buy Now CTA */}
          <div className="flex flex-col sm:flex-row gap-3 mt-2">
            <Button
              variant="outline"
              size="lg"
              disabled={!currentVariant || availableQuantity < 1}
              className="flex-1 border-[#ff5636] text-[#ff5636] hover:bg-orange-50 font-bold disabled:opacity-50"
              onClick={() => addItem(product, currentVariant)}
            >
              <ShoppingCart className="w-5 h-5 mr-2" />
              <span>Thêm vào giỏ hàng</span>
            </Button>

            <Button
              variant="default"
              size="lg"
              disabled={!currentVariant || availableQuantity < 1 || createCheckoutSession.isPending}
              className="flex-1 bg-[#ff5636] hover:bg-[#e63e1c] text-white font-bold shadow-md shadow-orange-500/20 disabled:opacity-50"
              onClick={async () => {
                if (!currentVariant) return;
                setBuyNowError(null);
                if (!accessToken) {
                  navigate('/login');
                  return;
                }
                try {
                  const session = await createCheckoutSession.mutateAsync({
                    source: 'BUY_NOW',
                    items: [{ variantId: currentVariant.id, quantity: 1 }],
                  });
                  navigate(`/checkout/${session.id}`);
                } catch (err: any) {
                  const message =
                    err?.response?.data ||
                    err?.message ||
                    'Không thể tạo phiên mua ngay.';
                  setBuyNowError(typeof message === 'string' ? message : 'Không thể tạo phiên mua ngay.');
                }
              }}
            >
              <Zap className="w-5 h-5 mr-2" />
              <span>{createCheckoutSession.isPending ? 'Đang xử lý...' : 'Mua ngay'}</span>
            </Button>
          </div>

          {/* Trust badges */}
          <div className="grid grid-cols-3 gap-2 pt-4 border-t border-slate-100 text-center text-xs text-slate-600">
            <div className="flex flex-col items-center gap-1">
              <ShieldCheck className="w-4 h-4 text-emerald-600" />
              <span>Chính hãng 100%</span>
            </div>
            <div className="flex flex-col items-center gap-1">
              <Truck className="w-4 h-4 text-[#ff5636]" />
              <span>Giao hàng 2H</span>
            </div>
            <div className="flex flex-col items-center gap-1">
              <Wrench className="w-4 h-4 text-[#004147]" />
              <span>Hỗ trợ lắp ráp</span>
            </div>
          </div>
        </div>
      </div>

      {/* Lower Details Section: Description & Specifications */}
      {(() => {
        const specs = parseSpecifications(product.specifications);
        const specEntries = Object.entries(specs);
        if (!product.description && specEntries.length === 0) return null;

        return (
          <div className="mt-8 grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
            {product.description && (
              <section
                className={`bg-white border border-slate-200 rounded-2xl p-6 md:p-8 shadow-sm ${
                  specEntries.length > 0 ? 'lg:col-span-7' : 'lg:col-span-12'
                }`}
              >
                <h2 className="text-lg font-extrabold text-slate-900 mb-4 pb-3 border-b border-slate-100">
                  Mô tả sản phẩm
                </h2>
                <p className="text-sm text-slate-600 leading-relaxed whitespace-pre-line">
                  {product.description}
                </p>
              </section>
            )}

            {specEntries.length > 0 && (
              <section
                className={`bg-white border border-slate-200 rounded-2xl p-6 md:p-8 shadow-sm ${
                  product.description ? 'lg:col-span-5' : 'lg:col-span-12'
                }`}
              >
                <h2 className="text-lg font-extrabold text-slate-900 mb-4 pb-3 border-b border-slate-100">
                  Thông số kỹ thuật
                </h2>
                <div className="divide-y divide-slate-100 border border-slate-200 rounded-xl overflow-hidden text-sm">
                  {specEntries.map(([key, val], idx) => (
                    <div
                      key={key}
                      className={`grid grid-cols-5 gap-3 px-4 py-2.5 ${
                        idx % 2 === 0 ? 'bg-slate-50/70' : 'bg-white'
                      }`}
                    >
                      <span className="col-span-2 text-slate-500 font-medium">{key}</span>
                      <span className="col-span-3 text-slate-900 font-semibold break-words">
                        {val}
                      </span>
                    </div>
                  ))}
                </div>
              </section>
            )}
          </div>
        );
      })()}
    </div>
  );
};
