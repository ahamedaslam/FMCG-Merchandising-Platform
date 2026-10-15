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
