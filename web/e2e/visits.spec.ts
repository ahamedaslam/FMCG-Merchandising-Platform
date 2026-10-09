import { expect, test } from '@playwright/test';
import { asManager, managerEmail, managerPassword, pick, signIn, unique } from './support';

test('manager assigns, reschedules, reassigns and cancels a visit', async ({ page, request }) => {
  const arrange = await asManager(request);
  const store = await arrange.createStore();
  const ahmed = await arrange.createEmployee(`Ahmed ${unique()}`);
  const sara = await arrange.createEmployee(`Sara ${unique()}`);
  const water = await arrange.createProduct(`Water ${unique()}`);
  const chips = await arrange.createProduct(`Chips ${unique()}`);

  await signIn(page, managerEmail, managerPassword);
  await expect(page).toHaveURL(/\/dashboard$/);
  await page.goto('/visits/new');

  // Assign (step 4 of the ABC scenario), using server-side search in every select.
  await pick(page, /^Store/, store.name, new RegExp(store.name));
  await pick(page, /^Field employee/, ahmed.fullName, ahmed.fullName);
  await pick(page, /^Products to check/, water.sku, new RegExp(water.sku));
  await pick(page, /^Products to check/, chips.sku, new RegExp(chips.sku));
  await page.getByLabel('Instructions').fill('Check the beverage aisle and the snack end-cap.');
  await page.getByRole('button', { name: 'Assign visit' }).click();

  await expect(page).toHaveURL(/\/visits\/\d+$/);
  const visitUrl = page.url();
  await expect(page.getByText('Pending', { exact: true })).toBeVisible();
  await expect(page.getByText('0 of 2 checked')).toBeVisible();

  // Same employee + store + day again → the server's 409 is shown on the form.
  await page.goto(`/visits/new?storeId=${store.id}&employeeId=${ahmed.id}`);
  await expect(page.getByRole('combobox', { name: /^Store/ })).toHaveValue(new RegExp(store.name));
  await pick(page, /^Products to check/, water.sku, new RegExp(water.sku));
  await page.getByRole('button', { name: 'Assign visit' }).click();
  await expect(page.getByRole('alert')).toContainText('already assigns this employee to this store');

  // The list, filtered by employee via the URL, shows exactly this visit.
  await page.goto(`/visits?employeeId=${ahmed.id}`);
  await expect(page.getByRole('table', { name: 'Visits' }).getByRole('link', { name: store.name })).toHaveCount(1);

  // Reschedule to tomorrow.
  await page.goto(visitUrl);
  await page.getByRole('button', { name: 'Reschedule' }).click();
  const tomorrow = new Date(Date.now() + 86_400_000).toISOString().slice(0, 10);
  await page.getByRole('dialog').getByLabel(/New planned date/).fill(tomorrow);
  await page.getByRole('dialog').getByRole('button', { name: 'Reschedule' }).click();
  await expect(page.getByRole('dialog')).toBeHidden();

  // Reassign to Sara.
  await page.getByRole('button', { name: 'Reassign' }).click();
  await pick(page, /^New field employee/, sara.fullName, sara.fullName);
  await page.getByRole('dialog').getByRole('button', { name: 'Reassign' }).click();
  await expect(page.getByRole('dialog')).toBeHidden();
  await expect(page.getByText(sara.fullName).first()).toBeVisible();

  // Cancel with a reason; the visit stays, as Cancelled, with no further actions.
  await page.getByRole('button', { name: 'Cancel visit' }).click();
  await page.getByRole('dialog').getByLabel(/Reason/).fill('Store closed for inventory');
  await page.getByRole('dialog').getByRole('button', { name: 'Cancel visit' }).click();
  await expect(page.getByText('“Store closed for inventory”')).toBeVisible();
  await expect(page.getByText('Cancelled', { exact: true }).first()).toBeVisible(); // state badge (the field label also says Cancelled)
  await expect(page.getByRole('button', { name: 'Reschedule' })).toHaveCount(0);
});
