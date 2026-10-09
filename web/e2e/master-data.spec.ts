import { expect, test, type Page } from '@playwright/test';
import { goTo, managerEmail, managerPassword, signIn, unique } from './support';

const dialog = (page: Page) => page.getByRole('dialog');

test('manager creates, finds, edits and deactivates a store', async ({ page }) => {
  const name = `ABC Supermarket ${unique()}`;
  await signIn(page, managerEmail, managerPassword);
  await goTo(page, 'Stores');

  await page.getByRole('button', { name: 'New store' }).click();
  await dialog(page).getByLabel('Store name').fill(name);
  await dialog(page).getByLabel('Address').fill('King Fahd Rd, Al Olaya');
  await dialog(page).getByLabel('City').fill('Riyadh');
  await dialog(page).getByLabel('Contact phone').fill('+966 11 000 0000');
  await dialog(page).getByRole('button', { name: 'Create store' }).click();
  await expect(dialog(page)).toBeHidden();

  // Find it through the search box (debounced → API → URL).
  await page.getByLabel('Search').fill(name);
  await expect(page).toHaveURL(/search=/);
  const row = page.getByRole('row', { name: new RegExp(name) });
  await expect(row).toBeVisible();

  // Same store again (different case) → the server's 409 is shown in the form.
  await page.getByRole('button', { name: 'New store' }).click();
  await dialog(page).getByLabel('Store name').fill(name.toUpperCase());
  await dialog(page).getByLabel('Address').fill('king fahd rd, al olaya');
  await dialog(page).getByLabel('City').fill('riyadh');
  await dialog(page).getByRole('button', { name: 'Create store' }).click();
  await expect(dialog(page).getByRole('alert')).toContainText('already exists');
  await dialog(page).getByRole('button', { name: 'Cancel' }).click();

  // Edit.
  await page.getByRole('button', { name: `Actions for ${name}` }).click();
  await page.getByRole('menuitem', { name: 'Edit' }).click();
  await dialog(page).getByLabel('City').fill('Jeddah');
  await dialog(page).getByRole('button', { name: 'Save changes' }).click();
  await expect(row.getByText('Jeddah')).toBeVisible();

  // Deactivate (with confirmation).
  await page.getByRole('button', { name: `Actions for ${name}` }).click();
  await page.getByRole('menuitem', { name: 'Deactivate' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Deactivate' }).click();
  await expect(row.getByText('Inactive')).toBeVisible();
});

test('manager adds a product; the SKU is upper-cased and locked afterwards', async ({ page }) => {
  const sku = `sku-e2e-${unique()}`;
  await signIn(page, managerEmail, managerPassword);
  await goTo(page, 'Products');

  await page.getByRole('button', { name: 'New product' }).click();
  await dialog(page).getByLabel('SKU').fill(sku);
  await dialog(page).getByLabel('Product name').fill('E2E Sparkling Water 330ml');
  await dialog(page).getByLabel('Category').fill('Beverages');
  await dialog(page).getByRole('button', { name: 'Create product' }).click();
  await expect(dialog(page)).toBeHidden();

  // Earlier runs left products with the same name: wait until the search has narrowed the list to
  // this one, otherwise the list re-renders under the open menu and closes it.
  await page.getByLabel('Search').fill(sku);
  await expect(page.getByText('Showing 1–1 of 1')).toBeVisible();
  const row = page.getByRole('row', { name: new RegExp(sku.toUpperCase()) });
  await expect(row).toBeVisible();

  await row.getByRole('button', { name: 'Actions for E2E Sparkling Water 330ml' }).click();
  await page.getByRole('menuitem', { name: 'Edit' }).click();
  await expect(dialog(page).getByLabel('SKU')).toHaveAttribute('readonly', '');
});

test('manager registers an employee who can then sign in', async ({ page, browser }) => {
  const id = unique();
  const email = `e2e.${id}@fieldops.test`;
  const name = `Ahmed ${id}`;
  await signIn(page, managerEmail, managerPassword);
  await goTo(page, 'Employees');

  await page.getByRole('button', { name: 'Register employee' }).click();
  await dialog(page).getByLabel('Full name').fill(name);
  await dialog(page).getByLabel('Email').fill(email);
  // Weak password: the rule appears before anything is sent.
  await dialog(page).getByLabel('Initial password').fill('weakpass');
  await dialog(page).getByRole('button', { name: 'Register employee' }).click();
  await expect(dialog(page).getByText('Include an uppercase letter.')).toBeVisible();
  await dialog(page).getByLabel('Initial password').fill('Ahmed#2026');
  await dialog(page).getByRole('button', { name: 'Register employee' }).click();
  await expect(dialog(page)).toBeHidden();

  // Open the detail page from the list.
  await page.getByLabel('Search').fill(email);
  await page.getByRole('link', { name }).click();
  await expect(page.getByRole('heading', { name })).toBeVisible();
  await expect(page.getByText('Open visits')).toBeVisible();

  // The new employee signs in (separate browser session).
  const employeeContext = await browser.newContext();
  const employeePage = await employeeContext.newPage();
  await signIn(employeePage, email, 'Ahmed#2026');
  await expect(employeePage).toHaveURL(/\/my\/visits$/);
  await employeeContext.close();
});
