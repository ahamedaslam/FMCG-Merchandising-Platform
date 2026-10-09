import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { api } from '../../api/client';
import type { IsoDate } from '../../api/types';
import type { IssueCategory, VisitState } from '../visits/types';

/** Mirrors DashboardQuery. Every filter applies to the visit's PLANNED date. */
export interface DashboardParams {
  from?: IsoDate;
  to?: IsoDate;
  employeeId?: string;
  storeId?: number;
  state?: VisitState;
}

/** Mirrors DashboardDto. Pending + InProgress + Overdue + Submitted = Total; Cancelled is separate. */
export interface Dashboard {
  today: IsoDate;
  visits: { total: number; pending: number; inProgress: number; overdue: number; submitted: number; cancelled: number };
  stock: { available: number; lowStock: number; outOfStock: number };
  issueCount: number;
  issuesByCategory: { category: IssueCategory; count: number }[];
  topOutOfStockProducts: { productId: number; sku: string; name: string; outOfStockCount: number }[];
  employeeCompletion: {
    employeeId: string; employeeName: string; dueVisits: number; submitted: number; overdue: number; completionRate: number | null;
  }[];
}

export function useDashboard(params: DashboardParams) {
  return useQuery({
    // ['dashboard'] is invalidated by every visit mutation (features/visits/api.ts, myVisits/api.ts).
    queryKey: ['dashboard', params],
    queryFn: ({ signal }) => api<Dashboard>('/api/dashboard', { query: { ...params }, signal }),
    placeholderData: keepPreviousData,
  });
}
