import React, { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowLeft,
  ImagePlus,
  Loader2,
  Package,
  Pencil,
  Plus,
  Star,
  Trash2,
  Upload,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  adminCatalogApi,
  type ProductVariantItem,
} from '@/features/catalog/api/adminCatalogApi';
import { formatVND } from '@/lib/format';

const toSlug = (text: string) =>
  text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');

const extractErrorMessage = (err: any, fallback: string) => {
  const errors = err?.response?.data?.errors;
  if (errors && typeof errors === 'object') {
    const firstMsg = Object.values(errors).flat()[0];
    if (typeof firstMsg === 'string') return firstMsg;
  }
  return err?.response?.data?.detail || fallback;
};

export const ProductForm: React.FC = () => {
  const { productId } = useParams<{ productId?: string }>();
  const isEdit = Boolean(productId);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  // Product base fields
  const [name, setName] = useState('');
  const [seoName, setSeoName] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [brandId, setBrandId] = useState('');
  const [status, setStatus] = useState('ACTIVE');
  const [specifications, setSpecifications] = useState('');
  const [description, setDescription] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Optional initial variant & image on create
  const [initSku, setInitSku] = useState('');
  const [initModel, setInitModel] = useState('');
  const [initPrice, setInitPrice] = useState('');
  const [initWarranty, setInitWarranty] = useState('12');
  const [initQty, setInitQty] = useState('0');
  const [initImageUrl, setInitImageUrl] = useState('');
  const [initImageFile, setInitImageFile] = useState<File | null>(null);
  const createFileInputRef = useRef<HTMLInputElement | null>(null);

  // Variant form state
  const [variantFormOpen, setVariantFormOpen] = useState(false);
  const [editingVariantId, setEditingVariantId] = useState<string | null>(null);
  const [vSku, setVSku] = useState('');
  const [vModel, setVModel] = useState('');
  const [vPrice, setVPrice] = useState('0');
  const [vWarranty, setVWarranty] = useState('12');
  const [vInitialQty, setVInitialQty] = useState('0');
  const [vImageUrl, setVImageUrl] = useState('');
  const [vDesc, setVDesc] = useState('');
  const [variantSubmitting, setVariantSubmitting] = useState(false);
  const [variantError, setVariantError] = useState<string | null>(null);
  const [deletingVariantId, setDeletingVariantId] = useState<string | null>(null);

  // Image management state
  const [newImageUrl, setNewImageUrl] = useState('');
  const [imageSubmitting, setImageSubmitting] = useState(false);
  const [imageError, setImageError] = useState<string | null>(null);
  const [busyImageId, setBusyImageId] = useState<string | null>(null);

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

  const invalidateProductQueries = async () => {
    if (productId) {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'product', productId] });
    }
    await queryClient.invalidateQueries({ queryKey: ['admin', 'catalog', 'products'] });
  };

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
          status,
        });
        await invalidateProductQueries();
        navigate('/products');
      } else {
        const created = await adminCatalogApi.createProduct({
          name: name.trim(),
          seoName: resolvedSlug,
          categoryId,
          brandId: brandId || null,
          specifications: specifications.trim() || undefined,
          description: description.trim() || undefined,
          status,
        });

        if (created?.id) {
          if (initSku.trim()) {
            const priceNum = Number(initPrice || 0);
            const warrantyNum = Number(initWarranty || 0);
            const qtyNum = Number(initQty || 0);
            await adminCatalogApi.createVariant(created.id, {
              sku: initSku.trim(),
              model: initModel.trim() || null,
              price: Number.isFinite(priceNum) ? priceNum : 0,
              warrantyMonths: Number.isFinite(warrantyNum) ? warrantyNum : 0,
              initialQuantity: Number.isFinite(qtyNum) ? qtyNum : 0,
            });
          }

          if (initImageFile) {
            await adminCatalogApi.uploadProductImage(created.id, initImageFile, true);
          } else if (initImageUrl.trim()) {
            await adminCatalogApi.addProductImageByUrl(created.id, initImageUrl.trim(), true);
          }
        }

        await invalidateProductQueries();
        navigate('/products');
      }
    } catch (err: any) {
      setError(
        extractErrorMessage(
          err,
          isEdit ? 'Cập nhật sản phẩm thất bại.' : 'Tạo sản phẩm thất bại.',
        ),
      );
    } finally {
      setSubmitting(false);
    }
  };

  const openCreateVariant = () => {
    setEditingVariantId(null);
    setVariantError(null);
    setVSku('');
    setVModel('');
    setVPrice('0');
    setVWarranty('12');
    setVInitialQty('0');
    setVImageUrl('');
    setVDesc('');
    setVariantFormOpen(true);
  };

  const openEditVariant = (v: ProductVariantItem) => {
    setEditingVariantId(v.id);
    setVariantError(null);
    setVSku(v.sku);
    setVModel(v.model ?? '');
    setVPrice(String(v.price));
    setVWarranty(String(v.warrantyMonths));
    setVImageUrl(v.imageUrl ?? '');
    setVDesc(v.description ?? '');
    setVariantFormOpen(true);
  };

  const handleSaveVariant = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!productId) return;
    setVariantError(null);
    setVariantSubmitting(true);
    try {
      const priceNum = Number(vPrice);
      const warrantyNum = Number(vWarranty);
      if (editingVariantId) {
        await adminCatalogApi.updateVariant(editingVariantId, {
          sku: vSku.trim(),
          price: Number.isFinite(priceNum) ? priceNum : 0,
          warrantyMonths: Number.isFinite(warrantyNum) ? warrantyNum : 0,
          model: vModel.trim() || null,
          imageUrl: vImageUrl.trim() || null,
          description: vDesc.trim() || null,
        });
      } else {
        const qtyNum = Number(vInitialQty);
        await adminCatalogApi.createVariant(productId, {
          sku: vSku.trim(),
          price: Number.isFinite(priceNum) ? priceNum : 0,
          initialQuantity: Number.isFinite(qtyNum) ? qtyNum : 0,
          warrantyMonths: Number.isFinite(warrantyNum) ? warrantyNum : 0,
          model: vModel.trim() || null,
          imageUrl: vImageUrl.trim() || null,
          description: vDesc.trim() || null,
        });
      }
      await invalidateProductQueries();
      setVariantFormOpen(false);
      setEditingVariantId(null);
    } catch (err: any) {
      setVariantError(
        extractErrorMessage(
          err,
          editingVariantId ? 'Cập nhật biến thể thất bại.' : 'Thêm biến thể thất bại.',
        ),
      );
    } finally {
      setVariantSubmitting(false);
    }
  };

  const handleDeleteVariant = async (variantId: string) => {
    if (!window.confirm('Xóa biến thể này?')) return;
    setDeletingVariantId(variantId);
    try {
      await adminCatalogApi.deleteVariant(variantId);
      await invalidateProductQueries();
    } finally {
      setDeletingVariantId(null);
    }
  };

  const handleAddImageUrl = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!productId || !newImageUrl.trim()) return;
    setImageError(null);
    setImageSubmitting(true);
    try {
      await adminCatalogApi.addProductImageByUrl(productId, newImageUrl.trim());
      setNewImageUrl('');
      await invalidateProductQueries();
    } catch (err: any) {
      setImageError(extractErrorMessage(err, 'Không thể thêm ảnh từ URL.'));
    } finally {
      setImageSubmitting(false);
    }
  };

  const handleUploadImageFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file || !productId) return;
    setImageError(null);
    setImageSubmitting(true);
    try {
      await adminCatalogApi.uploadProductImage(productId, file);
      await invalidateProductQueries();
    } catch (err: any) {
      setImageError(extractErrorMessage(err, 'Tải ảnh lên thất bại.'));
    } finally {
      setImageSubmitting(false);
      if (fileInputRef.current) {
        fileInputRef.current.value = '';
      }
    }
  };

  const handleSetMainImage = async (imageId: string) => {
    if (!productId) return;
    setBusyImageId(imageId);
    setImageError(null);
    try {
      await adminCatalogApi.setMainProductImage(productId, imageId);
      await invalidateProductQueries();
    } catch (err: any) {
      setImageError(extractErrorMessage(err, 'Không thể đặt làm ảnh chính.'));
    } finally {
      setBusyImageId(null);
    }
  };

  const handleDeleteImage = async (imageId: string) => {
    if (!productId || !window.confirm('Xóa hình ảnh này?')) return;
    setBusyImageId(imageId);
    setImageError(null);
    try {
      await adminCatalogApi.deleteProductImage(productId, imageId);
      await invalidateProductQueries();
    } catch (err: any) {
      setImageError(extractErrorMessage(err, 'Không thể xóa hình ảnh.'));
    } finally {
      setBusyImageId(null);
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
      <div className="space-y-4 max-w-4xl mx-auto">
        <Link
          to="/products"
          className="inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-[#ff5636]"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Quay lại danh sách sản phẩm</span>
        </Link>
        <div className="bg-white border border-rose-200 rounded-2xl p-6 text-sm text-rose-700">
          Không tìm thấy sản phẩm hoặc không thể tải dữ liệu.
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6 max-w-4xl mx-auto">
      <Link
        to="/products"
        className="inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-[#ff5636]"
      >
        <ArrowLeft className="w-4 h-4" />
        <span>Quay lại danh sách sản phẩm</span>
      </Link>

      <div>
        <h1 className="text-2xl font-extrabold text-slate-900">
          {isEdit ? 'Chỉnh sửa sản phẩm' : 'Thêm sản phẩm mới'}
        </h1>
        <p className="text-sm text-slate-500 mt-0.5">
          {isEdit
            ? 'Cập nhật thông tin cơ bản, biến thể và hình ảnh sản phẩm.'
            : 'Nhập đầy đủ thông tin sản phẩm, biến thể mặc định và hình ảnh.'}
        </p>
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

        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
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

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">
              Trạng thái
            </label>
            <select
              value={status}
              onChange={(e) => setStatus(e.target.value)}
              className="w-full h-10 px-3 rounded-xl border border-slate-200 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
            >
              <option value="ACTIVE">Đang bán (ACTIVE)</option>
              <option value="INACTIVE">Ẩn / Ngừng bán (INACTIVE)</option>
            </select>
          </div>
        </div>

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

        <div>
          <label className="block text-xs font-semibold text-slate-700 mb-1.5">Mô tả</label>
          <textarea
            rows={4}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="Nhập mô tả chi tiết sản phẩm..."
            className="w-full p-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
          />
        </div>

        {!isEdit && (
          <div className="pt-2 border-t border-slate-100 space-y-5">
            <div className="space-y-3">
              <div>
                <h2 className="text-sm font-bold text-slate-900">Biến thể mặc định (tùy chọn)</h2>
                <p className="text-xs text-slate-500">
                  Nhập SKU và giá bán để tạo luôn biến thể đầu tiên cho sản phẩm.
                </p>
              </div>
              <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">SKU</label>
                  <input
                    type="text"
                    value={initSku}
                    onChange={(e) => setInitSku(e.target.value)}
                    placeholder="VD: ASUS-4070S-OC"
                    className="w-full h-9 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Model</label>
                  <input
                    type="text"
                    value={initModel}
                    onChange={(e) => setInitModel(e.target.value)}
                    placeholder="VD: Dual OC 12GB"
                    className="w-full h-9 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Giá bán (VND)
                  </label>
                  <input
                    type="number"
                    min={0}
                    value={initPrice}
                    onChange={(e) => setInitPrice(e.target.value)}
                    placeholder="0"
                    className="w-full h-9 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
              </div>
              <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Bảo hành (tháng)
                  </label>
                  <input
                    type="number"
                    min={0}
                    value={initWarranty}
                    onChange={(e) => setInitWarranty(e.target.value)}
                    className="w-full h-9 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Tồn kho ban đầu
                  </label>
                  <input
                    type="number"
                    min={0}
                    value={initQty}
                    onChange={(e) => setInitQty(e.target.value)}
                    className="w-full h-9 px-3 rounded-xl border border-slate-200 text-sm focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>
              </div>
            </div>

            <div className="space-y-3 pt-2 border-t border-slate-100">
              <div>
                <h2 className="text-sm font-bold text-slate-900">Hình ảnh chính (tùy chọn)</h2>
                <p className="text-xs text-slate-500">
                  Chọn file ảnh từ máy hoặc dán URL hình ảnh sản phẩm.
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <input
                  ref={createFileInputRef}
                  type="file"
                  accept="image/png,image/jpeg,image/webp,image/gif,image/svg+xml"
                  onChange={(e) => setInitImageFile(e.target.files?.[0] ?? null)}
                  className="hidden"
                />
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => createFileInputRef.current?.click()}
                >
                  <Upload className="w-3.5 h-3.5" />
                  <span>{initImageFile ? initImageFile.name : 'Chọn file ảnh'}</span>
                </Button>
                <input
                  type="text"
                  value={initImageUrl}
                  onChange={(e) => setInitImageUrl(e.target.value)}
                  disabled={Boolean(initImageFile)}
                  placeholder="Hoặc dán URL hình ảnh (https://...)"
                  className="flex-1 min-w-[220px] h-9 px-3 rounded-xl border border-slate-200 text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636] disabled:bg-slate-50"
                />
                {initImageFile && (
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => {
                      setInitImageFile(null);
                      if (createFileInputRef.current) createFileInputRef.current.value = '';
                    }}
                  >
                    Bỏ chọn file
                  </Button>
                )}
              </div>
            </div>
          </div>
        )}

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
        <>
          {/* Variants management */}
          <div className="bg-white border border-slate-200 rounded-2xl p-6 space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div>
                <h2 className="text-base font-bold text-slate-900">
                  Biến thể sản phẩm ({productDetail.variants?.length ?? 0})
                </h2>
                <p className="text-xs text-slate-500">
                  Quản lý SKU, giá bán và thời gian bảo hành cho từng phiên bản.
                </p>
              </div>
              <Button type="button" variant="default" size="sm" onClick={openCreateVariant}>
                <Plus className="w-3.5 h-3.5" />
                <span>Thêm biến thể</span>
              </Button>
            </div>

            {variantFormOpen && (
              <form
                onSubmit={(e) => void handleSaveVariant(e)}
                className="rounded-xl border border-slate-200 bg-slate-50/70 p-4 space-y-3"
              >
                <div className="text-xs font-bold text-slate-800">
                  {editingVariantId ? 'Cập nhật biến thể' : 'Thêm biến thể mới'}
                </div>

                {variantError && (
                  <div className="rounded-lg border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
                    {variantError}
                  </div>
                )}

                <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">SKU *</label>
                    <input
                      type="text"
                      required
                      value={vSku}
                      onChange={(e) => setVSku(e.target.value)}
                      placeholder="VD: ASUS-4070S-OC"
                      className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                    />
                  </div>
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">Model</label>
                    <input
                      type="text"
                      value={vModel}
                      onChange={(e) => setVModel(e.target.value)}
                      placeholder="VD: Dual OC 12GB"
                      className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                    />
                  </div>
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">
                      Giá bán (VND) *
                    </label>
                    <input
                      type="number"
                      min={0}
                      required
                      value={vPrice}
                      onChange={(e) => setVPrice(e.target.value)}
                      className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                    />
                  </div>
                </div>

                <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">
                      Bảo hành (tháng)
                    </label>
                    <input
                      type="number"
                      min={0}
                      required
                      value={vWarranty}
                      onChange={(e) => setVWarranty(e.target.value)}
                      className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                    />
                  </div>
                  {!editingVariantId && (
                    <div>
                      <label className="block text-xs font-semibold text-slate-700 mb-1">
                        Tồn kho ban đầu
                      </label>
                      <input
                        type="number"
                        min={0}
                        value={vInitialQty}
                        onChange={(e) => setVInitialQty(e.target.value)}
                        className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                      />
                    </div>
                  )}
                  <div className={!editingVariantId ? '' : 'md:col-span-2'}>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">
                      URL ảnh biến thể
                    </label>
                    <input
                      type="text"
                      value={vImageUrl}
                      onChange={(e) => setVImageUrl(e.target.value)}
                      placeholder="https://... hoặc /api/v1/catalog/images/..."
                      className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                    />
                  </div>
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Mô tả biến thể
                  </label>
                  <input
                    type="text"
                    value={vDesc}
                    onChange={(e) => setVDesc(e.target.value)}
                    placeholder="Ghi chú thêm về biến thể..."
                    className="w-full h-9 px-3 rounded-lg border border-slate-200 bg-white text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
                  />
                </div>

                <div className="flex justify-end gap-2 pt-1">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => setVariantFormOpen(false)}
                  >
                    Hủy
                  </Button>
                  <Button type="submit" variant="default" size="sm" disabled={variantSubmitting}>
                    {variantSubmitting
                      ? 'Đang lưu...'
                      : editingVariantId
                        ? 'Lưu biến thể'
                        : 'Tạo biến thể'}
                  </Button>
                </div>
              </form>
            )}

            {!productDetail.variants || productDetail.variants.length === 0 ? (
              <p className="text-xs text-slate-400">Chưa có biến thể nào.</p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left border-collapse text-xs">
                  <thead>
                    <tr className="border-b border-slate-200 text-slate-500 uppercase">
                      <th className="py-2 px-2 font-semibold">SKU / Model</th>
                      <th className="py-2 px-2 font-semibold text-right">Giá bán</th>
                      <th className="py-2 px-2 font-semibold text-right">Bảo hành</th>
                      <th className="py-2 px-2 font-semibold text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {productDetail.variants.map((v) => (
                      <tr key={v.id} className="hover:bg-slate-50">
                        <td className="py-2.5 px-2">
                          <div className="font-semibold text-slate-900">{v.sku}</div>
                          {v.model && <div className="text-slate-400">{v.model}</div>}
                        </td>
                        <td className="py-2.5 px-2 text-right font-bold text-[#ff5636]">
                          {formatVND(v.price)}
                        </td>
                        <td className="py-2.5 px-2 text-right text-slate-500">
                          {v.warrantyMonths} tháng
                        </td>
                        <td className="py-2.5 px-2 text-right whitespace-nowrap">
                          <div className="inline-flex items-center gap-1.5">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => openEditVariant(v)}
                            >
                              <Pencil className="w-3 h-3" />
                              <span>Sửa</span>
                            </Button>
                            <Button
                              type="button"
                              variant="destructive"
                              size="sm"
                              disabled={deletingVariantId === v.id}
                              onClick={() => void handleDeleteVariant(v.id)}
                            >
                              <Trash2 className="w-3 h-3" />
                              <span>Xóa</span>
                            </Button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          {/* Images management */}
          <div className="bg-white border border-slate-200 rounded-2xl p-6 space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h2 className="text-base font-bold text-slate-900">
                  Hình ảnh sản phẩm ({productDetail.images?.length ?? 0})
                </h2>
                <p className="text-xs text-slate-500">
                  Tải ảnh từ máy lên hoặc thêm qua URL, chọn ảnh chính hiển thị ở danh sách.
                </p>
              </div>

              <div>
                <input
                  ref={fileInputRef}
                  type="file"
                  accept="image/png,image/jpeg,image/webp,image/gif,image/svg+xml"
                  onChange={(e) => void handleUploadImageFile(e)}
                  className="hidden"
                />
                <Button
                  type="button"
                  variant="default"
                  size="sm"
                  disabled={imageSubmitting}
                  onClick={() => fileInputRef.current?.click()}
                >
                  <Upload className="w-3.5 h-3.5" />
                  <span>{imageSubmitting ? 'Đang tải...' : 'Tải ảnh lên'}</span>
                </Button>
              </div>
            </div>

            {imageError && (
              <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
                {imageError}
              </div>
            )}

            <form onSubmit={(e) => void handleAddImageUrl(e)} className="flex gap-2">
              <input
                type="text"
                value={newImageUrl}
                onChange={(e) => setNewImageUrl(e.target.value)}
                placeholder="Hoặc dán URL hình ảnh (https://...)"
                className="flex-1 h-9 px-3 rounded-xl border border-slate-200 text-xs focus:outline-none focus:ring-2 focus:ring-[#ff5636]"
              />
              <Button
                type="submit"
                variant="outline"
                size="sm"
                disabled={imageSubmitting || !newImageUrl.trim()}
              >
                <ImagePlus className="w-3.5 h-3.5" />
                <span>Thêm URL</span>
              </Button>
            </form>

            {!productDetail.images || productDetail.images.length === 0 ? (
              <div className="py-6 flex items-center justify-center gap-2 text-xs text-slate-400 border border-dashed border-slate-200 rounded-xl">
                <Package className="w-4 h-4" />
                <span>Chưa có hình ảnh nào cho sản phẩm này.</span>
              </div>
            ) : (
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                {productDetail.images.map((img) => {
                  const isBusy = busyImageId === img.id;
                  return (
                    <div
                      key={img.id}
                      className={`rounded-xl overflow-hidden border bg-slate-50 flex flex-col ${
                        img.isMain ? 'border-[#ff5636] ring-1 ring-[#ff5636]' : 'border-slate-200'
                      }`}
                    >
                      <div className="relative aspect-square bg-white">
                        <img
                          src={img.imageUrl}
                          alt={productDetail.name}
                          className="w-full h-full object-cover"
                        />
                        {img.isMain && (
                          <span className="absolute top-2 left-2 px-2 py-0.5 rounded-md bg-[#ff5636] text-white text-[10px] font-semibold">
                            Ảnh chính
                          </span>
                        )}
                      </div>
                      <div className="p-2 flex items-center justify-between gap-1 bg-white border-t border-slate-100">
                        {!img.isMain ? (
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            disabled={isBusy}
                            onClick={() => void handleSetMainImage(img.id)}
                            className="flex-1 text-[11px] h-7 px-2"
                          >
                            <Star className="w-3 h-3" />
                            <span>Đặt chính</span>
                          </Button>
                        ) : (
                          <span className="text-[11px] font-medium text-[#ff5636] px-1">
                            Đang hiển thị
                          </span>
                        )}
                        <Button
                          type="button"
                          variant="destructive"
                          size="sm"
                          disabled={isBusy}
                          onClick={() => void handleDeleteImage(img.id)}
                          className="h-7 px-2"
                        >
                          <Trash2 className="w-3 h-3" />
                        </Button>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
};
