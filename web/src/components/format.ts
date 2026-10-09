import dayjs from 'dayjs';
import type { IsoDate, IsoInstant } from '../api/types';

/**
 * Display formats. Instants come from the API in UTC and are shown in the viewer's local time.
 * Planned dates are business days ("2026-10-12"), shown as-is without any time-zone shift.
 */
export const formatDate = (date: IsoDate) => dayjs(date).format('ddd D MMM YYYY');

export const formatDateTime = (instant: IsoInstant | null | undefined) =>
  instant ? dayjs(instant).format('D MMM YYYY, HH:mm') : '—';

export const formatTime = (instant: IsoInstant | null | undefined) =>
  instant ? dayjs(instant).format('HH:mm') : '—';
