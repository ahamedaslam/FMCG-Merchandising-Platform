import type { CellValue, SheetData } from 'read-excel-file/universal';
import type { CreateProductRequest } from './api';
import { productSchema } from './rules';

/**
 * Turns the first sheet of an .xlsx file into product rows for POST /api/products/import.
 * Everything here runs in the browser and is a convenience preview only: the file itself is never
 * uploaded, and the server repeats every check before saving anything.
 */

export const MAX_FILE_BYTES = 2 * 1024 * 1024;
/** Same limit as the server (ImportProductsRequest.Rows). */
export const MAX_ROWS = 1000;

const COLUMNS = ['sku', 'name', 'brand', 'category'] as const;
const REQUIRED_COLUMNS = ['Sku', 'Name'] as const;
type Column = (typeof COLUMNS)[number];

export interface ImportRow {
  /** The row number Excel shows (the header is row 1, so the first product is row 2). */
  excelRow: number;
  sku: string;
  name: string;
  brand: string | null;
  category: string | null;
  /** Problems found in the browser; empty when the row looks fine. */
  problems: string[];
}

export type ParseResult = { rows: ImportRow[]; error?: undefined } | { rows?: undefined; error: string };

/** Reads the .xlsx file and parses its first sheet. Never throws: problems come back as `error`. */
export async function readProductFile(file: File): Promise<ParseResult> {
  if (!file.name.toLowerCase().endsWith('.xlsx'))
    return { error: 'Choose an Excel workbook (.xlsx). Older .xls files and CSV are not supported: save as .xlsx first.' };
  if (file.size > MAX_FILE_BYTES)
    return { error: 'The file is larger than 2 MB. Split it into smaller files.' };

  let data: SheetData;
  try {
    // Loaded on first use: only this screen needs the Excel reader, so the main bundle stays small.
    const { readSheet } = await import('read-excel-file/universal');
    data = await readSheet(file);
  } catch {
    return { error: 'This file could not be read as an Excel workbook. Open it in Excel and save it again as .xlsx.' };
  }
  return parseProductSheet(data);
}

/** Pure: sheet cells in, product rows (with per-row problems) or one file-level error out. */
export function parseProductSheet(data: SheetData): ParseResult {
  const header = (data[0] ?? []).map((cell) => toText(cell).toLowerCase());
  const index = Object.fromEntries(COLUMNS.map((c) => [c, header.indexOf(c)])) as Record<Column, number>;

  const missing = REQUIRED_COLUMNS.filter((c) => index[c.toLowerCase() as Column] < 0);
  if (missing.length > 0)
    return { error: `Row 1 must have column headings ${REQUIRED_COLUMNS.join(' and ')} (also optional: Brand, Category). Missing: ${missing.join(', ')}.` };

  const cell = (row: SheetData[number], column: Column) => (index[column] < 0 ? '' : toText(row[index[column]]));

  const rows: ImportRow[] = [];
  data.slice(1).forEach((row, i) => {
    if (row.every((value) => toText(value) === '')) return; // blank line in the sheet
    const brand = cell(row, 'brand');
    const category = cell(row, 'category');
    rows.push({
      excelRow: i + 2,
      sku: cell(row, 'sku'),
      name: cell(row, 'name'),
      brand: brand === '' ? null : brand,
      category: category === '' ? null : category,
      problems: [],
    });
  });

  if (rows.length === 0) return { error: 'The first sheet has no product rows under the headings.' };
  if (rows.length > MAX_ROWS)
    return { error: `The file has ${rows.length} product rows; at most ${MAX_ROWS} can be imported at once. Split it into smaller files.` };

  return { rows: checkRows(rows) };
}

/** Mirrors the server's rules: each row as in a single create, plus "SKU only once per file". */
export function checkRows(rows: ImportRow[]): ImportRow[] {
  const firstRowOfSku = new Map<string, number>();
  return rows.map((row) => {
    const result = productSchema.safeParse({ sku: row.sku, name: row.name, brand: row.brand ?? '', category: row.category ?? '' });
    // One message per field, like the product form ("SKU is required", not also "SKU may contain…").
    const issues = result.success ? [] : result.error.issues;
    const problems = issues.filter((issue, i) => issues.findIndex((other) => other.path[0] === issue.path[0]) === i)
      .map((issue) => issue.message);

    // SKUs are stored in upper case, so "abc-1" and "ABC-1" are the same product.
    const key = row.sku.toUpperCase();
    const first = firstRowOfSku.get(key);
    if (key !== '' && first !== undefined) problems.push(`SKU '${key}' appears more than once in the file (first at row ${first}).`);
    else if (key !== '') firstRowOfSku.set(key, row.excelRow);

    return { ...row, problems };
  });
}

export interface ServerRowErrors {
  /** Messages per row, by 0-based index into the rows that were sent. */
  byIndex: Record<number, string[]>;
  /** Messages that do not belong to one row (e.g. about the whole request). */
  other: string[];
}

/**
 * The server answers 400 with keys like "Rows[3].Sku", where 3 is the 0-based index into the rows
 * sent (so the 4th product row). Field rules come first; duplicate and "already exists" SKU errors
 * only arrive once the field errors are fixed.
 */
export function mapServerErrors(fieldErrors: Record<string, string[]>): ServerRowErrors {
  const result: ServerRowErrors = { byIndex: {}, other: [] };
  for (const [key, messages] of Object.entries(fieldErrors)) {
    const match = /^\$?\.?rows\[(\d+)\]/i.exec(key);
    if (match) {
      const i = Number(match[1]);
      result.byIndex[i] = [...(result.byIndex[i] ?? []), ...messages];
    } else {
      result.other.push(...messages);
    }
  }
  return result;
}

/** The JSON rows the API expects. */
export const toRequestRows = (rows: ImportRow[]): CreateProductRequest[] =>
  rows.map(({ sku, name, brand, category }) => ({ sku, name, brand, category }));

/**
 * Excel stores a SKU like 10023 as a number; the API needs text. Text cells are already trimmed by
 * the reader, but trim again so the rule does not depend on the library.
 */
function toText(value: CellValue | null | undefined): string {
  if (value === null || value === undefined) return '';
  if (value instanceof Date) return value.toISOString().slice(0, 10);
  return String(value).trim();
}
