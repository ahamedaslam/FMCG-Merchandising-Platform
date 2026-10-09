import type { IsoDate, IsoInstant } from '../../api/types';

/** Stored status (Features/Visits). */
export type VisitStatus = 'Assigned' | 'InProgress' | 'Submitted' | 'Cancelled';

/**
 * Derived state, computed by the server with one rule (VisitStates.Classify). The UI never works it
 * out itself, so lists, detail pages and the dashboard can't disagree.
 */
export type VisitState = 'Pending' | 'InProgress' | 'Overdue' | 'Submitted' | 'Cancelled';

export type StockStatus = 'Available' | 'LowStock' | 'OutOfStock';

export type IssueCategory =
  | 'ShelfPlacement' | 'PricingLabel' | 'DamagedProduct' | 'ExpiredProduct' | 'PromotionNotExecuted' | 'Other';

/** Mirrors VisitSummaryDto. */
export interface VisitSummary {
  id: number;
  plannedDate: IsoDate;
  status: VisitStatus;
  state: VisitState;
  storeId: number;
  storeName: string;
  storeCity: string;
  storeIsActive: boolean;
  employeeId: string;
  employeeName: string;
  employeeIsActive: boolean;
  productCount: number;
  checkedProductCount: number;
  startedAt: IsoInstant | null;
  submittedAt: IsoInstant | null;
}

export interface VisitPerson { id: string; fullName: string; email: string | null; phoneNumber: string | null }

export interface ProductCheck {
  productId: number;
  sku: string;
  productName: string;
  stockStatus: StockStatus | null;
  note: string | null;
  checkedAt: IsoInstant | null;
}

export interface VisitIssue {
  id: number;
  category: IssueCategory;
  productId: number | null;
  productName: string | null;
  description: string;
  createdAt: IsoInstant;
}

/** Mirrors VisitDetailsDto: used by the manager visit page, the employee screen and reports. */
export interface VisitDetails {
  id: number;
  plannedDate: IsoDate;
  status: VisitStatus;
  state: VisitState;
  instructions: string | null;
  employeeNotes: string | null;
  store: { id: number; name: string; address: string; city: string; contactName: string | null; contactPhone: string | null; isActive: boolean };
  employee: VisitPerson;
  startedAt: IsoInstant | null;
  submittedAt: IsoInstant | null;
  cancellation: { cancelledAt: IsoInstant; reason: string; cancelledBy: VisitPerson } | null;
  createdBy: VisitPerson;
  createdAt: IsoInstant;
  updatedAt: IsoInstant;
  productChecks: ProductCheck[];
  issues: VisitIssue[];
}

export const issueCategoryLabels: Record<IssueCategory, string> = {
  ShelfPlacement: 'Shelf placement',
  PricingLabel: 'Pricing / label',
  DamagedProduct: 'Damaged product',
  ExpiredProduct: 'Expired product',
  PromotionNotExecuted: 'Promotion not executed',
  Other: 'Other',
};
