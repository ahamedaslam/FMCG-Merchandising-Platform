import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { Paged } from '../../api/types';
import type { IssueCategory, StockStatus, VisitDetails, VisitState, VisitSummary } from '../visits/types';

/**
 * The signed-in employee's own visits (/api/my/visits). There is no employee id anywhere in these
 * calls: the server takes it from the session.
 */

export const myVisitKeys = {
  all: ['myVisits'] as const,
  list: (state: VisitState | undefined, page: number) => ['myVisits', 'list', state ?? 'all', page] as const,
  detail: (id: number) => ['myVisits', 'detail', id] as const,
};

export function useMyVisits(state: VisitState | undefined, page = 1, pageSize = 50) {
  return useQuery({
    queryKey: myVisitKeys.list(state, page),
    queryFn: ({ signal }) => api<Paged<VisitSummary>>('/api/my/visits', { query: { state, page, pageSize }, signal }),
    placeholderData: keepPreviousData,
  });
}

export function useMyVisit(id: number) {
  return useQuery({
    queryKey: myVisitKeys.detail(id),
    queryFn: ({ signal }) => api<VisitDetails>(`/api/my/visits/${id}`, { signal }),
  });
}

/**
 * Every change to one visit goes through the same mutation SCOPE, so TanStack runs them one after
 * another in tap order. Without this, two quick taps would race: the API's row-version check would
 * reject the second (409), or an older response could overwrite a newer one on screen.
 * Each response is the whole updated visit, which becomes the cached visit.
 */
function useVisitChange<TVars>(visitId: number, fn: (vars: TVars) => Promise<VisitDetails>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: fn,
    scope: { id: `my-visit-${visitId}` },
    onSuccess: (visit) => {
      queryClient.setQueryData(myVisitKeys.detail(visit.id), visit);
      void queryClient.invalidateQueries({ queryKey: ['myVisits', 'list'] });
    },
  });
}

const base = (id: number) => `/api/my/visits/${id}`;

export const useStartVisit = (id: number) =>
  useVisitChange(id, () => api<VisitDetails>(`${base(id)}/start`, { method: 'POST' }));

export const useRecordCheck = (id: number) =>
  useVisitChange(id, ({ productId, stockStatus, note }: { productId: number; stockStatus: StockStatus; note: string | null }) =>
    api<VisitDetails>(`${base(id)}/checks/${productId}`, { method: 'PUT', body: { stockStatus, note } }));

export const useAddIssue = (id: number) =>
  useVisitChange(id, (body: { category: IssueCategory; productId: number | null; description: string }) =>
    api<VisitDetails>(`${base(id)}/issues`, { method: 'POST', body }));

export const useRemoveIssue = (id: number) =>
  useVisitChange(id, (issueId: number) => api<VisitDetails>(`${base(id)}/issues/${issueId}`, { method: 'DELETE' }));

export const useSaveNotes = (id: number) =>
  useVisitChange(id, (notes: string | null) => api<VisitDetails>(`${base(id)}/notes`, { method: 'PUT', body: { notes } }));

export const useSubmitVisit = (id: number) =>
  useVisitChange(id, () => api<VisitDetails>(`${base(id)}/submit`, { method: 'POST' }));
