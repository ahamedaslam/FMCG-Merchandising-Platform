import { z } from 'zod';
import { optionalText, requiredText } from '../../components/validation';

/**
 * The product field rules, shared by the product form and the Excel import preview.
 * Mirrors CreateProductRequest (Features/Products/ProductDtos.cs); the server repeats every check.
 */
export const productSchema = z.object({
  // Same rule as the API: letters, digits, '.', '-', '_'; must start with a letter or digit.
  sku: requiredText('SKU', 50).regex(/^[A-Za-z0-9][A-Za-z0-9._-]*$/, "SKU may contain letters, digits, '.', '-' and '_' only."),
  name: requiredText('Product name', 150),
  brand: optionalText('Brand', 100),
  category: optionalText('Category', 100),
});

/** What the product form will do with the image when it is saved. */
export type ImageChange = { kind: 'keep' } | { kind: 'set'; file: File } | { kind: 'remove' };

/** Same limits as the API (ProductImages); the server checks the real content again. */
export const IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp'];
export const MAX_IMAGE_BYTES = 4 * 1024 * 1024; // below Vercel's 4.5 MB request limit

export function checkImageFile(file: File): string | null {
  if (!IMAGE_TYPES.includes(file.type)) return 'Choose a JPG, PNG or WebP image.';
  if (file.size > MAX_IMAGE_BYTES) return 'The image must be at most 4 MB.';
  return null;
}
