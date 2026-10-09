import { z } from 'zod';

/**
 * Client-side mirrors of the API's DTO rules, for instant feedback only.
 * The server repeats every check and is the authority.
 */

export const requiredText = (label: string, max: number) =>
  z.string().trim().min(1, `${label} is required.`).max(max, `${label} must be at most ${max} characters.`);

export const optionalText = (label: string, max: number) =>
  z.string().trim().max(max, `${label} must be at most ${max} characters.`);

/** Same pattern as the API: digits, optional leading +, spaces or dashes. Empty is allowed. */
export const optionalPhone = z.string().trim().max(30, 'Phone must be at most 30 characters.')
  .refine((v) => v === '' || /^\+?[0-9][0-9 -]{6,28}$/.test(v), 'Enter a valid phone number.');

/** Identity's password policy, so the user learns the rules before submitting. */
export const newPassword = z.string()
  .min(8, 'At least 8 characters.')
  .max(128, 'At most 128 characters.')
  .refine((v) => /[a-z]/.test(v), 'Include a lowercase letter.')
  .refine((v) => /[A-Z]/.test(v), 'Include an uppercase letter.')
  .refine((v) => /[0-9]/.test(v), 'Include a digit.');

/** '' → null for optional fields sent to the API. */
export const orNull = (value: string): string | null => (value.trim() === '' ? null : value.trim());
