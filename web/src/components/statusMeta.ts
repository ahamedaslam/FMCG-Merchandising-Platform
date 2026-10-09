import type { StockStatus, VisitState } from '../features/visits/types';

/** Label + colour per state. Text always carries the meaning; colour only reinforces it. */
export const visitStateMeta: Record<VisitState, { label: string; color: string }> = {
  Pending: { label: 'Pending', color: 'blue' },
  InProgress: { label: 'In progress', color: 'yellow' },
  Overdue: { label: 'Overdue', color: 'red' },
  Submitted: { label: 'Submitted', color: 'teal' },
  Cancelled: { label: 'Cancelled', color: 'gray' },
};

export const stockStatusMeta: Record<StockStatus, { label: string; color: string }> = {
  Available: { label: 'Available', color: 'teal' },
  LowStock: { label: 'Low stock', color: 'yellow' },
  OutOfStock: { label: 'Out of stock', color: 'red' },
};
