import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { IsoInstant, Paged } from '../../api/types';

/** Mirrors ProductDto (Features/Products/ProductDtos.cs). */
export interface Product {
  id: number;
  sku: string;
  name: string;
  brand: string | null;
  category: string | null;
  isActive: boolean;
  createdAt: IsoInstant;
  updatedAt: IsoInstant;
  /** The Excel import that created it; null when it was created on its own. */
  importId: number | null;
  importFileName: string | null;
  /** The product image (versioned, so it changes when the image does); null when there is none. */
  imageUrl: string | null;
}

export interface CreateProductRequest { sku: string; name: string; brand: string | null; category: string | null }
/** No SKU: it cannot change once reports refer to it. */
export interface UpdateProductRequest { name: string; brand: string | null; category: string | null }

/** All or nothing: the server saves every row or none (ImportProductsRequest). */
export interface ImportProductsRequest { fileName: string | null; rows: CreateProductRequest[] }
export interface ImportProductsResult { created: number; importId: number }

/** Mirrors ProductImportDto: one line of import history. */
export interface ProductImport {
  id: number;
  fileName: string | null;
  rowCount: number;
  importedAt: IsoInstant;
  importedById: string;
  importedByName: string;
}

export interface ProductListParams {
  search?: string;
  category?: string;
  isActive?: boolean;
  importId?: number;
  page?: number;
  pageSize?: number;
}

export const productKeys = {
  all: ['products'] as const,
  list: (params: ProductListParams) => ['products', 'list', params] as const,
  // Under 'products', so every product mutation (an import included) also refreshes the history.
  imports: (params: { page: number; pageSize: number }) => ['products', 'imports', params] as const,
};

export function useProducts(params: ProductListParams, options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: productKeys.list(params),
    queryFn: ({ signal }) => api<Paged<Product>>('/api/products', { query: { ...params }, signal }),
    placeholderData: keepPreviousData,
    enabled: options.enabled,
  });
}

function useProductMutation<TVars, TResult>(fn: (vars: TVars) => Promise<TResult>) {
  const queryClient = useQueryClient();
  return useMutation({ mutationFn: fn, onSuccess: () => queryClient.invalidateQueries({ queryKey: productKeys.all }) });
}

export const useCreateProduct = () =>
  useProductMutation((body: CreateProductRequest) => api<Product>('/api/products', { method: 'POST', body }));

export const useUpdateProduct = () =>
  useProductMutation(({ id, body }: { id: number; body: UpdateProductRequest }) =>
    api<Product>(`/api/products/${id}`, { method: 'PUT', body }));

export const useActivateProduct = () =>
  useProductMutation((id: number) => api<Product>(`/api/products/${id}/activate`, { method: 'POST' }));

export const useDeactivateProduct = () =>
  useProductMutation((id: number) => api<Product>(`/api/products/${id}/deactivate`, { method: 'POST' }));

/** Sent as form field "file"; the server checks, shrinks and stores it. */
export const useUploadProductImage = () =>
  useProductMutation(({ id, file }: { id: number; file: File }) => {
    const form = new FormData();
    form.append('file', file);
    return api<Product>(`/api/products/${id}/image`, { method: 'PUT', body: form });
  });

export const useRemoveProductImage = () =>
  useProductMutation((id: number) => api<Product>(`/api/products/${id}/image`, { method: 'DELETE' }));

export const useImportProducts = () =>
  useProductMutation((body: ImportProductsRequest) =>
    api<ImportProductsResult>('/api/products/import', { method: 'POST', body }));

/** One import-history record (for its file name), only when an id is given. */
export function useProductImport(id: number | undefined) {
  return useQuery({
    queryKey: ['products', 'imports', 'one', id] as const,
    queryFn: ({ signal }) => api<ProductImport>(`/api/products/imports/${id}`, { signal }),
    enabled: id !== undefined,
  });
}

export function useProductImports(params: { page: number; pageSize: number }) {
  return useQuery({
    queryKey: productKeys.imports(params),
    queryFn: ({ signal }) => api<Paged<ProductImport>>('/api/products/imports', { query: { ...params }, signal }),
    placeholderData: keepPreviousData,
  });
}
