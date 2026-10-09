import { ApiError } from '../api/client';
import { ErrorAlert } from './QueryStates';

/**
 * The part of a failed save that couldn't be shown next to a field: e.g. 409 "store already exists",
 * or a business rule. Field errors are shown on their fields instead (applyServerErrors).
 */
export function FormError({ error, fieldErrorsShown }: { error: unknown; fieldErrorsShown: boolean }) {
  if (!error || fieldErrorsShown) return null;
  if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) return null;
  return <ErrorAlert error={error} />;
}
