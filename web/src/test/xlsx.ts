import writeXlsxFile, { type SheetData } from 'write-excel-file/universal';

/** A real .xlsx file, built in memory, as a user would pick it (no binary fixtures in the repo). */
export async function workbook(data: SheetData, name = 'products.xlsx') {
  return new File([await writeXlsxFile(data).toBlob()], name);
}
