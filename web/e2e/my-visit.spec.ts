import { expect, test } from '@playwright/test';
import { asManager, signIn, unique } from './support';

test('Ahmed completes the ABC Supermarket visit on his phone (scenario steps 5–11)', async ({ page, request }) => {
  const manager = await asManager(request);
  const store = await manager.createStore(`ABC Supermarket ${unique()}`);
  const ahmed = await manager.createEmployee(`Ahmed ${unique()}`);
  const water = await manager.createProduct('Mineral Water 500ml');
  const juice = await manager.createProduct('Orange Juice 1L');
  const chips = await manager.createProduct('Potato Chips 150g');
  const visit = await manager.createVisitForToday(store.id, ahmed.id, [water.id, juice.id, chips.id]);

  // 5. Ahmed signs in and sees the visit under "To do".
  await signIn(page, ahmed.email, ahmed.password);
  await expect(page).toHaveURL(/\/my\/visits$/);
  const upcoming = page.getByRole('region', { name: 'Upcoming' });
  await upcoming.getByRole('link', { name: new RegExp(store.name) }).click();

  // 6. Opens it, reads the instructions, starts.
  await expect(page.getByText('Check the beverage aisle and the snack end-cap.')).toBeVisible();
  await page.getByRole('button', { name: 'Start visit' }).click();

  // 7–8. Two Available, one Out of Stock.
  const product = (name: string) => page.getByRole('region', { name });
  await product('Mineral Water 500ml').getByRole('button', { name: 'Available' }).click();
  await product('Orange Juice 1L').getByRole('button', { name: 'Available' }).click();
  await product('Potato Chips 150g').getByRole('button', { name: 'Out of stock' }).click();

  // Submitting now is refused by the server: the note is missing.
  await page.getByRole('button', { name: 'Submit' }).click();
  await expect(page.getByRole('alert')).toContainText('a note is required');

  // 9. The observation explaining the shortage.
  await product('Potato Chips 150g').getByLabel('Note').fill('Shelf empty; none in the storeroom. Last delivery 5 days ago.');
  await page.getByRole('textbox', { name: 'Observations' }).click(); // leaving the note field saves it
  await page.getByRole('textbox', { name: 'Observations' }).fill('Store supervisor will place an urgent order for chips.');
  await product('Potato Chips 150g').getByLabel('Note').click(); // leaving Observations saves it
  await expect(page.getByText('3 of 3 checked')).toBeVisible();

  // An issue, too.
  await page.getByRole('button', { name: 'Add issue' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('combobox', { name: /Category/ }).click();
  await page.getByRole('option', { name: 'Shelf placement' }).click();
  await dialog.getByLabel(/What did you find/).fill('Empty shelf space given to a competitor.');
  await dialog.getByRole('button', { name: 'Add issue' }).click();
  await expect(page.getByText('Empty shelf space given to a competitor.')).toBeVisible();

  // 10. Submit.
  await page.getByRole('button', { name: 'Submit' }).click();
  await expect(page.getByRole('status', { name: /Report submitted/ })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Submit' })).toHaveCount(0);

  // 11. Persisted exactly, as the manager's API sees it.
  const saved = await manager.getVisit(visit.id);
  expect(saved.status).toBe('Submitted');
  expect(saved.employeeNotes).toBe('Store supervisor will place an urgent order for chips.');
  expect(saved.productChecks.map((c) => c.stockStatus).sort()).toEqual(['Available', 'Available', 'OutOfStock']);
  expect(saved.productChecks.find((c) => c.stockStatus === 'OutOfStock')?.note).toContain('Shelf empty');
  expect(saved.issues).toEqual([expect.objectContaining({ category: 'ShelfPlacement' })]);

  // History shows it.
  await page.goto('/my/visits?tab=history');
  await expect(page.getByRole('link', { name: new RegExp(store.name) })).toBeVisible();
});
