import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { IsoInstant, Paged } from '../../api/types';

/** Mirrors StoreDto (Features/Stores/StoreDtos.cs). */
export interface Store {
  id: number;
  name: string;
  address: string;
  city: string;
  contactName: string | null;
  contactPhone: string | null;
  isActive: boolean;
  createdAt: IsoInstant;
  updatedAt: IsoInstant;
}

export interface SaveStoreRequest {
  name: string;
  address: string;
  city: string;
  contactName: string | null;
  contactPhone: string | null;
}

export interface StoreListParams {
  search?: string;
  city?: string;
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

export const storeKeys = {
  all: ['stores'] as const,
  list: (params: StoreListParams) => ['stores', 'list', params] as const,
};

export function useStores(params: StoreListParams) {
  return useQuery({
    queryKey: storeKeys.list(params),
    queryFn: ({ signal }) => api<Paged<Store>>('/api/stores', { query: { ...params }, signal }),
    placeholderData: keepPreviousData, // keep the old page visible while the next one loads
  });
}

/** Every change refreshes every cached store list (and anything else store-related). */
function useStoreMutation<TVars, TResult>(fn: (vars: TVars) => Promise<TResult>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: storeKeys.all }),
  });
}

export const useCreateStore = () =>
  useStoreMutation((body: SaveStoreRequest) => api<Store>('/api/stores', { method: 'POST', body }));

export const useUpdateStore = () =>
  useStoreMutation(({ id, body }: { id: number; body: SaveStoreRequest }) =>
    api<Store>(`/api/stores/${id}`, { method: 'PUT', body }));

export const useActivateStore = () =>
  useStoreMutation((id: number) => api<Store>(`/api/stores/${id}/activate`, { method: 'POST' }));

export const useDeactivateStore = () =>
  useStoreMutation((id: number) =>
    api<{ store: Store; openVisitCount: number }>(`/api/stores/${id}/deactivate`, { method: 'POST' }));
