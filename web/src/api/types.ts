/**
 * TypeScript mirrors of the API's DTOs. Hand-written on purpose (see Phase 2): each type matches
 * one C# record in src/FieldOps.Api/Features/**. Dates without a time ("2026-10-12") are strings;
 * instants are ISO strings in UTC.
 */

export type Role = 'Manager' | 'Employee';

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

/** "yyyy-MM-dd": a business day in Saudi time. */
export type IsoDate = string;
/** ISO 8601 instant, e.g. "2026-10-12T06:05:00+00:00". */
export type IsoInstant = string;
