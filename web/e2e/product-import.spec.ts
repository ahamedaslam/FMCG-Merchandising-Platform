import { expect, test } from '@playwright/test';
import writeXlsxFile from 'write-excel-file/node';
import { goTo, managerEmail, managerPassword, signIn, unique } from './support';

test('manager imports products from an Excel file and sees it in the history', async ({ page }) => {
  // Unique SKUs and file name: earlier runs leave their products in the development database.
  const id = unique().toUpperCase();
  const fileName = `e2e-products-${id}.xlsx`;
  const buffer = await writeXlsxFile([
    ['Sku', 'Name', 'Brand', 'Category'],
    [`E2E-IMP-${id}-1`, 'E2E Imported Juice 1L', 'Sunvale', 'Beverages'],
    [`e2e-imp-${id}-2`, 'E2E Imported Water 500ml', null, 'Beverages'],
  ]).toBuffer();

  await signIn(page, managerEmail, managerPassword);
  await goTo(page, 'Products');
  await page.getByRole('link', { name: 'Import from Excel' }).click();
  await expect(page).toHaveURL(/\/products\/import$/);

  await page.getByLabel('Excel file').setInputFiles({
    name: fileName, mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', buffer,
  });
  await expect(page.getByText('2 rows, 0 with problems')).toBeVisible();
  await page.getByRole('button', { name: 'Import 2 products' }).click();

  await expect(page.getByText('2 products imported.')).toBeVisible();
  await expect(page.getByRole('table', { name: 'Import history' }).getByRole('row', { name: new RegExp(fileName) })).toBeVisible();

  // The products are really there, SKU upper-cased by the server.
  await page.getByRole('link', { name: 'Back to products' }).click();
  await page.getByLabel('Search').fill(`E2E-IMP-${id}`);
  await expect(page.getByText('Showing 1–2 of 2')).toBeVisible();
  await expect(page.getByRole('row', { name: new RegExp(`E2E-IMP-${id}-2`) })).toBeVisible();
});
