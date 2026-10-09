import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import { ApiError } from './client';

/**
 * Puts the server's field errors onto the matching form fields. The API uses C# property names
 * ("FullName"); forms use camelCase ("fullName"). Returns true if at least one field was matched,
 * so the caller knows whether a general error message is still needed.
 *
 * The server is the authority: this is how a rule only the server knows ("password needs a digit",
 * "email already used") reaches the field the user has to fix.
 */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[],
): boolean {
  if (!(error instanceof ApiError)) return false;

  let matched = false;
  for (const [serverName, messages] of Object.entries(error.fieldErrors)) {
    const name = serverName.charAt(0).toLowerCase() + serverName.slice(1);
    const field = fields.find((f) => f === name);
    if (field && messages.length > 0) {
      setError(field, { type: 'server', message: messages.join(' ') });
      matched = true;
    }
  }
  return matched;
}
