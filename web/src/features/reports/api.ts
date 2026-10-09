import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { IsoDate, IsoInstant, Paged } from '../../api/types';
import type { VisitDetails } from '../visits/types';

/** Mirrors ReportSummaryDto: one submitted visit with its finding counts. */
export interface ReportSummary {
  visitId: number;
  plannedDate: IsoDate;
  startedAt: IsoInstant;
  submittedAt: IsoInstant;
  storeId: number;
  storeName: string;
  storeCity: string;
  employeeId: string;
  employeeName: string;
  productCount: number;
  lowStockCount: number;
  outOfStockCount: number;
  issueCount: number;
}

export interface ReportListParams {
  from?: IsoDate;
  to?: IsoDate;
  employeeId?: string;
  storeId?: number;
  hasOutOfStock?: boolean;
  hasIssues?: boolean;
  page?: number;
  pageSize?: number;
}

export function useReports(params: ReportListParams) {
  return useQuery({
    queryKey: ['reports', 'list', params],
    queryFn: ({ signal }) => api<Paged<ReportSummary>>('/api/reports', { query: { ...params }, signal }),
    placeholderData: keepPreviousData,
  });
}

/** Only submitted visits are reports; the API answers 404 for anything else. */
export function useReport(visitId: number) {
  return useQuery({
    queryKey: ['reports', 'detail', visitId],
    queryFn: ({ signal }) => api<VisitDetails>(`/api/reports/${visitId}`, { signal }),
  });
}
