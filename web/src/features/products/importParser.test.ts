import type { SheetData } from 'read-excel-file/universal';
import { describe, expect, it } from 'vitest';
import { workbook } from '../../test/xlsx';
import { MAX_ROWS, mapServerErrors, parseProductSheet, readProductFile, type ImportRow } from './importParser';

const rowsOf = (data: SheetData): ImportRow[] => {
  const result = parseProductSheet(data);
  if (result.error !== undefined) throw new Error(`Expected rows, got error: ${result.error}`);
  return result.rows;
};
const errorOf = (data: SheetData) => parseProductSheet(data).error;

describe('parseProductSheet', () => {
  it('reads valid rows with Excel row numbers', () => {
    const rows = rowsOf([
      ['Sku', 'Name', 'Brand', 'Category'],
      ['JUICE-1L', 'Orange Juice 1L', 'Sunvale', 'Beverages'],
      ['WATER-500', 'Mineral Water 500ml', null, null],
    ]);
    expect(rows).toEqual([
      { excelRow: 2, sku: 'JUICE-1L', name: 'Orange Juice 1L', brand: 'Sunvale', category: 'Beverages', problems: [] },
      { excelRow: 3, sku: 'WATER-500', name: 'Mineral Water 500ml', brand: null, category: null, problems: [] },
    ]);
  });

  it('matches headings ignoring case, spacing and column order, and ignores extra columns', () => {
    const rows = rowsOf([
      ['  name ', 'Notes', 'SKU', 'CATEGORY '],
      ['Chips 150g', 'ignored', 'chips-150', 'Snacks'],
    ]);
    expect(rows[0]).toMatchObject({ sku: 'chips-150', name: 'Chips 150g', brand: null, category: 'Snacks' });
  });

  it('turns a numeric SKU into text and trims values', () => {
    const rows = rowsOf([['Sku', 'Name'], [10023, '  Dates 500g  ']]);
    expect(rows[0]).toMatchObject({ sku: '10023', name: 'Dates 500g', problems: [] });
  });

  it('skips empty rows but keeps the real Excel row numbers', () => {
    const rows = rowsOf([['Sku', 'Name'], ['A-1', 'First'], [null, null], ['', '  '], ['A-2', 'Second']]);
    expect(rows.map((r) => [r.excelRow, r.sku])).toEqual([[2, 'A-1'], [5, 'A-2']]);
  });

  it('names the missing required heading(s)', () => {
    expect(errorOf([['Sku', 'Brand'], ['A-1', 'X']])).toMatch(/Missing: Name\./);
    expect(errorOf([['Product', 'Title'], ['A-1', 'X']])).toMatch(/Missing: Sku, Name\./);
    expect(errorOf([])).toMatch(/Missing: Sku, Name\./);
  });

  it('refuses a sheet without product rows', () => {
    expect(errorOf([['Sku', 'Name'], [null, null]])).toMatch(/no product rows/);
  });

  it(`refuses more than ${MAX_ROWS} rows, and accepts exactly ${MAX_ROWS}`, () => {
    const sheet = (n: number): SheetData => [['Sku', 'Name'], ...Array.from({ length: n }, (_, i) => [`P-${i}`, `Product ${i}`])];
    expect(rowsOf(sheet(MAX_ROWS))).toHaveLength(MAX_ROWS);
    expect(errorOf(sheet(MAX_ROWS + 1))).toMatch(/1001 product rows; at most 1000/);
  });

  it('flags later duplicates of a SKU (ignoring case) and says where it first appeared', () => {
    const rows = rowsOf([['Sku', 'Name'], ['abc-1', 'One'], ['B-2', 'Two'], ['ABC-1', 'Three'], ['Abc-1', 'Four']]);
    expect(rows.map((r) => r.problems)).toEqual([
      [],
      [],
      ["SKU 'ABC-1' appears more than once in the file (first at row 2)."],
      ["SKU 'ABC-1' appears more than once in the file (first at row 2)."],
    ]);
  });

  it('mirrors the server field rules', () => {
    const rows = rowsOf([
      ['Sku', 'Name', 'Brand', 'Category'],
      ['', 'No SKU', null, null],
      ['BAD SKU', 'Spaces', null, null],
      ['-START', 'Leading dash', null, null],
      ['X'.repeat(51), 'Long SKU', null, null],
      ['OK-1', '', null, null],
      ['OK-2', 'N'.repeat(151), null, null],
      ['OK-3', 'Long brand and category', 'B'.repeat(101), 'C'.repeat(101)],
      ['OK.4_x-y', 'N'.repeat(150), 'B'.repeat(100), 'C'.repeat(100)],
    ]);
    expect(rows.map((r) => r.problems)).toEqual([
      ['SKU is required.'],
      ["SKU may contain letters, digits, '.', '-' and '_' only."],
      ["SKU may contain letters, digits, '.', '-' and '_' only."],
      ['SKU must be at most 50 characters.'],
      ['Product name is required.'],
      ['Product name must be at most 150 characters.'],
      ['Brand must be at most 100 characters.', 'Category must be at most 100 characters.'],
      [],
    ]);
  });
});

describe('readProductFile', () => {
  it('reads the first sheet of a real .xlsx file', async () => {
    const file = await workbook([['Sku', 'Name'], [10023, 'Dates 500g'], ['juice-1l', 'Orange Juice 1L']]);
    const result = await readProductFile(file);
    expect(result.rows?.map((r) => [r.excelRow, r.sku, r.name])).toEqual([[2, '10023', 'Dates 500g'], [3, 'juice-1l', 'Orange Juice 1L']]);
  });

  it('refuses other file types, big files and broken files', async () => {
    expect((await readProductFile(new File(['a,b'], 'products.csv'))).error).toMatch(/\.xlsx/);
    expect((await readProductFile(new File([new Uint8Array(2 * 1024 * 1024 + 1)], 'big.xlsx'))).error).toMatch(/larger than 2 MB/);
    expect((await readProductFile(new File(['not a zip'], 'broken.xlsx'))).error).toMatch(/could not be read/);
  });
});

describe('mapServerErrors', () => {
  it('maps 0-based "Rows[i].Field" keys to row indexes and keeps the rest apart', () => {
    expect(mapServerErrors({
      'Rows[1].Sku': ["A product with SKU 'A-1' already exists."],
      'Rows[1].Name': ['The Name field is required.'],
      'Rows[3].Sku': ['Bad SKU.'],
      FileName: ['Too long.'],
    })).toEqual({
      byIndex: { 1: ["A product with SKU 'A-1' already exists.", 'The Name field is required.'], 3: ['Bad SKU.'] },
      other: ['Too long.'],
    });
  });
});
