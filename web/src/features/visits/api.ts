import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { IsoDate, Paged } from '../../api/types';
import type { VisitDetails, VisitState, VisitSummary } from './types';

export interface VisitListParams {
  employeeId?: string;
  storeId?: number;
  from?: IsoDate;
  to?: IsoDate;
  state?: VisitState;
  needsReassignment?: boolean;
  page?: number;
  pageSize?: number;
}

export interface CreateVisitRequest {
  storeId: number;
  employeeId: string;
  plannedDate: IsoDate;
  instructions: string | null;
  productIds: number[];
}

export const visitKeys = {
  all: ['visits'] as const,
  list: (params: VisitListParams) => ['visits', 'list', params] as const,
  detail: (id: number) => ['visits', 'detail', id] as const,
};

export function useVisits(params: VisitListParams) {
  return useQuery({
    queryKey: visitKeys.list(params),
    queryFn: ({ signal }) => api<Paged<VisitSummary>>('/api/visits', { query: { ...params }, signal }),
    placeholderData: keepPreviousData,
  });
}

export function useVisit(id: number) {
  return useQuery({
    queryKey: visitKeys.detail(id),
    queryFn: ({ signal }) => api<VisitDetails>(`/api/visits/${id}`, { signal }),
  });
}

/**
 * A visit change can move numbers elsewhere (employee workload, dashboard, reports), so every
 * visit mutation refreshes all of those caches, and seeds the detail cache with the response.
 */
function useVisitMutation<TVars>(fn: (vars: TVars) => Promise<VisitDetails>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: (visit) => {
      queryClient.setQueryData(visitKeys.detail(visit.id), visit);
      for (const key of [visitKeys.all, ['employees'], ['dashboard'], ['reports']])
        void queryClient.invalidateQueries({ queryKey: key });
    },
  });
}

export const useCreateVisit = () =>
  useVisitMutation((body: CreateVisitRequest) => api<VisitDetails>('/api/visits', { method: 'POST', body }));

export const useRescheduleVisit = () =>
  useVisitMutation(({ id, plannedDate }: { id: number; plannedDate: IsoDate }) =>
    api<VisitDetails>(`/api/visits/${id}/reschedule`, { method: 'POST', body: { plannedDate } }));

export const useReassignVisit = () =>
  useVisitMutation(({ id, employeeId }: { id: number; employeeId: string }) =>
    api<VisitDetails>(`/api/visits/${id}/reassign`, { method: 'POST', body: { employeeId } }));

export const useCancelVisit = () =>
  useVisitMutation(({ id, reason }: { id: number; reason: string }) =>
    api<VisitDetails>(`/api/visits/${id}/cancel`, { method: 'POST', body: { reason } }));
