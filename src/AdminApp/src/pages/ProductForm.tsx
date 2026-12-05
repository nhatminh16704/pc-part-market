import React, { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Loader2, Package } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { adminCatalogApi } from '@/features/catalog/api/adminCatalogApi';
import { formatVND } from '@/lib/format';

const toSlug = (text: string) =>
  text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');

export const ProductForm: React.FC = () => {
  const { productId } = useParams<{ productId?: string }>();
  const isEdit = Boolean(productId);
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [name, setName] = useState('');
  const [seoName, setSeoName] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [brandId, setBrandId] = useState('');
  const [specifications, setSpecifications] = useState('');
  const [description, setDescription] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const { data: categories } = useQuery({
    queryKey: ['admin', 'catalog', 'categories'],
    queryFn: adminCatalogApi.getCategories,
  });

  const { data: brands } = useQuery({
    queryKey: ['admin', 'catalog', 'brands'],
    queryFn: adminCatalogApi.getBrands,
  });

  const {
    data: productDetail,
    isLoading: isLoadingDetail,
    isError: isDetailError,
  } = useQuery({
    queryKey: ['admin', 'catalog', 'product', productId],
    queryFn: () => adminCatalogApi.getProductById(productId!),
    enabled: isEdit,
  });

  useEffect(() => {
    if (!isEdit && categories && categories.length > 0 && !categoryId) {
      setCategoryId(categories[0].id);
    }
  }, [isEdit, categories, categoryId]);

  useEffect(() => {
    if (productDetail) {
      setName(productDetail.name);
      setSeoName(productDetail.seoName);
      setCategoryId(productDetail.category?.id ?? '');
      setBrandId(productDetail.brand?.id ?? '');
      setSpecifications(productDetail.specifications ?? '');
      setDescription(productDetail.description ?? '');
    }
  }, [productDetail]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const resolvedSlug = seoName.trim() || toSlug(name);
      if (isEdit && productId) {
        await adminCatalogApi.updateProduct(productId, {
          name: name.trim(),
          seoName: resolvedSlug,
          categoryId,
          brandId: brandId || null,
          specifications: specifications.trim() || undefined,
          description: description.trim() || undefined,
        });
        await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'product', productId] });
      } else {
        await adminCatalogApi.createProduct({
          name: name.trim(),
          seoName: resolvedSlug,
          categoryId,
          brandId: brandId || null,
          description: description.trim() || undefined,
        });
      }
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'products'] });
      navigate('/products');
    } catch (err: any) {
      const errors = err?.response?.data?.errors;
      const fallback = isEdit ? 'Cập nhật sản phẩm thất bại.' : 'Tạo sản phẩm thất bại.';
      if (errors && typeof errors === 'object') {
        const firstMsg = Object.values(errors).flat()[0];
        setError(typeof firstMsg === 'string' ? firstMsg : fallback);
      } else {
        setError(fallback);
      }
    } finally {
      setSubmitting(false);
    }
  };

  if (isEdit && isLoadingDetail) {
    return (
      <div className="py-20 flex items-center justify-center">
        <Loader2 className="w-6 h-6 animate-spin text-[#ff5636] mr-2" />
        <span className="text-sm text-slate-500">Đang tải thông tin sản phẩm...</span>
      </div>
    );
  }

  if (isEdit && isDetailError) {
    return (
      <div className="space-y-4">
        <Button type="button" variant="outline" size="sm" onClick={() => navigate('/products')}>
          <ArrowLeft className="w-4 h-4" />
          <span>Quay lại danh sách</span>
        </Button>
        <div className="bg-white border border-rose-200 rounded-2xl p-6 text-sm text-rose-700">
          Không tìm thấy sản phẩm hoặc không thể tải dữ liệu.
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-5 max-w-4xl mx-auto">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <Button type="button" variant="outline" size="sm" onClick={() => navigate('/products')}>
            <ArrowLeft className="w-4 h-4" />
            <span>Quay lại</span>
          </Button>
          <div>
            <h1 className="text-2xl font-extrabold text-slate-900">
              {isEdit ? 'Chỉnh sửa sản phẩm' : 'Thêm sản phẩm mới'}
            </h1>
            <p className="text-sm text-slate-500 mt-0.5">
              {isEdit
                ? 'Cập nhật thông tin cơ bản, danh mục, thương hiệu và thông số sản phẩm.'
                : 'Tạo sản phẩm mới trong danh mục hệ thống.'}
            </p>
          </div>
        </div>
      </div>

      <form
        onSubmit={(e) => void handleSubmit(e)}
        className="bg-white border border-slate-200 rounded-2xl p-6 space-y-5"
      >
        {error && (
          <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-xs text-rose-700">
            {error}
          </div>
        )}

        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              Tên sản phẩm
            </label>
            <input
              type="text"
              required
              value={name}
              onChange={(e) => {
                setName(e.target.value);
                if (!isEdit) {
                  setSeoName(toSlug(e.target.value));
                }
              }}
              placeholder="VD: Card đồ họa ASUS ROG Strix..."
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            />
          </div>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              SEO Slug
            </label>
            <input
              type="text"
              required
              value={seoName}
              onChange={(e) => setSeoName(e.target.value)}
              placeholder="card-do-hoa-asus-rog-strix"
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            />
          </div>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              Danh mục
            </label>
            <select
              required
              value={categoryId}
              onChange={(e) => setCategoryId(e.target.value)}
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            >
              <option value="">Chọn danh mục</option>
              {categories?.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              Thương hiệu
            </label>
            <select
              value={brandId}
              onChange={(e) => setBrandId(e.target.value)}
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            >
              <option value="">Không chọn</option>
              {brands?.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          </div>
        </div>

        {isEdit && (
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              Thông số kỹ thuật
            </label>
            <textarea
              rows={4}
              value={specifications}
              onChange={(e) => setSpecifications(e.target.value)}
              placeholder="JSON hoặc mô tả thông số..."
              className="w-full p-3 rounded-xl border border-slate-200 text-sm font-mono focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            />
          </div>
        )}

        <div>
          <label className="block text-xs font-semibold text-slate-700 mb-1.5">Mô tả</label>
          <textarea
            rows={5}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="Nhập mô tả chi tiết sản phẩm..."
            className="w-full p-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
          />
        </div>

        <div className="flex items-center justify-end gap-2 pt-2 border-t border-slate-100">
          <Button type="button" variant="outline" size="md" onClick={() => navigate('/products')}>
            Hủy
          </Button>
          <Button type="submit" variant="default" size="md" disabled={submitting}>
            {submitting
              ? isEdit
                ? 'Đang lưu...'
                : 'Đang tạo...'
              : isEdit
                ? 'Lưu thay đổi'
                : 'Tạo sản phẩm'}
          </Button>
        </div>
      </form>

      {isEdit && productDetail && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div className="bg-white border border-slate-200 rounded-2xl p-5 space-y-3">
            <h2 className="text-sm font-bold text-slate-900">
              Biến thể ({productDetail.variants?.length ?? 0})
            </h2>
            {!productDetail.variants || productDetail.variants.length === 0 ? (
              <p className="text-xs text-slate-400">Chưa có biến thể nào.</p>
            ) : (
              <div className="divide-y divide-slate-100">
                {productDetail.variants.map((v) => (
                  <div key={v.id} className="py-2.5 flex items-center justify-between text-xs">
                    <div>
                      <div className="font-semibold text-slate-800">{v.sku}</div>
                      {v.model && <div className="text-slate-400">{v.model}</div>}
                    </div>
                    <div className="text-right">
                      <div className="font-bold text-[#ff5636]">{formatVND(v.price)}</div>
                      <div className="text-slate-400">BH {v.warrantyMonths} tháng</div>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>

          <div className="bg-white border border-slate-200 rounded-2xl p-5 space-y-3">
            <h2 className="text-sm font-bold text-slate-900">
              Hình ảnh ({productDetail.images?.length ?? 0})
            </h2>
            {!productDetail.images || productDetail.images.length === 0 ? (
              <div className="flex items-center gap-2 text-xs text-slate-400">
                <Package className="w-4 h-4" />
                <span>Chưa có hình ảnh.</span>
              </div>
            ) : (
              <div className="grid grid-cols-4 gap-2">
                {productDetail.images.map((img) => (
                  <div
                    key={img.id}
                    className={`relative rounded-xl overflow-hidden border ${
                      img.isMain ? 'border-[#ff5636]' : 'border-slate-200'
                    } bg-slate-50 aspect-square`}
                  >
                    <img
                      src={img.imageUrl}
                      alt={productDetail.name}
                      className="w-full h-full object-cover"
                    />
                    {img.isMain && (
                      <span className="absolute bottom-1 left-1 px-1.5 py-0.5 rounded bg-[#ff5636] text-white text-[10px] font-semibold">
                        Chính
                      </span>
                    )}
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
};

