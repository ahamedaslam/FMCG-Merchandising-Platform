import type { StockStatus } from '../visits/types';

/**
 * Mirrors the server's submit rule (Visit.Submit): Low and Out of stock need a note. Used only to
 * warn early; the server enforces it.
 */
export const needsNote = (s: StockStatus | null) => s === 'LowStock' || s === 'OutOfStock';
