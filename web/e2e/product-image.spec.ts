import { expect, test, type Page } from '@playwright/test';
import { goTo, managerEmail, managerPassword, signIn, unique } from './support';

// A real 1 × 1 PNG: the server decodes it, so it must be a genuine image.
const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==', 'base64');
const dialog = (page: Page) => page.getByRole('dialog');

test('manager adds a product with an image, sees the thumbnail, then removes the image', async ({ page }) => {
  const sku = `IMG-E2E-${unique().toUpperCase()}`;
  const name = `E2E Pictured Juice ${sku}`;
  await signIn(page, managerEmail, managerPassword);
  await goTo(page, 'Products');

  await page.getByRole('button', { name: 'New product' }).click();
  await dialog(page).getByLabel('SKU').fill(sku);
  await dialog(page).getByLabel('Product name').fill(name);
  await dialog(page).getByLabel('Product image file').setInputFiles({ name: 'juice.png', mimeType: 'image/png', buffer: png });
  await expect(dialog(page).getByRole('img', { name: 'Product image preview' })).toBeVisible();
  await dialog(page).getByRole('button', { name: 'Create product' }).click();
  await expect(page.getByText(`${name} (${sku}) created.`)).toBeVisible();

  // The list shows the stored image, served by the API.
  await page.getByLabel('Search').fill(sku);
  await expect(page.getByText('Showing 1–1 of 1')).toBeVisible();
  const thumb = page.getByRole('row', { name: new RegExp(sku) }).getByRole('img', { name });
  await expect(thumb).toBeVisible();
  await expect(thumb).toHaveAttribute('src', /\/api\/products\/\d+\/image\?v=/);
  const loaded = await thumb.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth > 0);
  expect(loaded).toBe(true);

  // Remove it again in Edit.
  await page.getByRole('button', { name: `Actions for ${name}` }).click();
  await page.getByRole('menuitem', { name: 'Edit' }).click();
  await dialog(page).getByRole('button', { name: 'Remove image' }).click();
  await dialog(page).getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('row', { name: new RegExp(sku) }).getByLabel('No image')).toBeVisible();
});
