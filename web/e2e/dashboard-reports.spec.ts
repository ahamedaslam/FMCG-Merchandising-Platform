import { expect, request as playwrightRequest, test } from '@playwright/test';
import { asEmployee, asManager, openNavigation, signIn, managerEmail, managerPassword, unique } from './support';

test('the manager sees Ahmed’s submitted visit on the dashboard and in reports (scenario steps 12–14)', async ({ page, request, baseURL }) => {
  // Arrange steps 1–11 through the API (the UI for them is covered by the other specs).
  const manager = await asManager(request);
  const store = await manager.createStore(`ABC Supermarket ${unique()}`);
  const ahmed = await manager.createEmployee(`Ahmed ${unique()}`);
  const water = await manager.createProduct('Mineral Water 500ml');
  const juice = await manager.createProduct('Orange Juice 1L');
  const chips = await manager.createProduct('Potato Chips 150g');
  const visit = await manager.createVisitForToday(store.id, ahmed.id, [water.id, juice.id, chips.id]);

  const employeeContext = await playwrightRequest.newContext({ baseURL }); // Ahmed's own session
  const employee = await asEmployee(employeeContext, ahmed.email, ahmed.password);
  await employee.completeVisit(visit.id, [
    { productId: water.id, stockStatus: 'Available' },
    { productId: juice.id, stockStatus: 'Available' },
    { productId: chips.id, stockStatus: 'OutOfStock', note: 'Shelf empty; none in the storeroom.' },
  ], { category: 'ShelfPlacement', description: 'Empty shelf space given to a competitor.' });
  await employeeContext.dispose();

  // 12. The dashboard, filtered to this store, shows it as submitted with one out-of-stock product.
  await signIn(page, managerEmail, managerPassword);
  await expect(page).toHaveURL(/\/dashboard$/);
  await page.goto(`/dashboard?storeId=${store.id}`);
  await expect(page.getByRole('combobox', { name: 'Store' })).toHaveValue(new RegExp(store.name));
  const states = page.getByRole('region', { name: 'Visits by state' });
  await expect(states.getByRole('link', { name: 'Submitted: 1. Show these visits' })).toBeVisible();
  await expect(states.getByRole('link', { name: 'Overdue: 0. Show these visits' })).toBeVisible();
  await expect(page.getByRole('region', { name: 'Shelf availability' })).toContainText('3 product checks in submitted reports');
  await expect(page.getByRole('table', { name: 'Most often out of stock' })).toContainText('Potato Chips 150g');
  const completion = page.getByRole('table', { name: 'Completion by employee' });
  await expect(completion.getByRole('row', { name: new RegExp(ahmed.fullName) })).toContainText('100%');

  // The "Out of stock" figure opens the reports list with the same filters.
  await page.getByRole('link', { name: 'Out of stock: 1. Show reports' }).click();
  await expect(page).toHaveURL(new RegExp(`/reports\\?storeId=${store.id}&hasOutOfStock=true`));
  await expect(page.getByRole('checkbox', { name: 'Has out of stock' })).toBeChecked();
  const table = page.getByRole('table', { name: 'Reports' });
  await expect(table.getByRole('row')).toHaveCount(2); // header + this report
  await expect(table).toContainText('1 out of stock');

  // 13. The full report.
  await table.getByRole('link', { name: store.name }).click();
  await expect(page).toHaveURL(new RegExp(`/reports/${visit.id}$`));
  await expect(page.getByText('3 products checked: 1 out of stock, 0 low stock, 1 issue.')).toBeVisible();
  const checks = page.getByRole('table', { name: 'Product checks' });
  await expect(checks.getByRole('row', { name: /Potato Chips 150g/ })).toContainText('Shelf empty; none in the storeroom.');
  await expect(page.getByText('Empty shelf space given to a competitor.')).toBeVisible();
  await expect(page.getByRole('button', { name: /reschedule|reassign|cancel visit/i })).toHaveCount(0);

  // 14. History: the report is still in the list from the Reports menu, unfiltered by date.
  await openNavigation(page);
  await page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Reports' }).click();
  await expect(page.getByRole('table', { name: 'Reports' }).getByRole('link', { name: store.name })).toBeVisible();

  // A visit that isn't submitted has no report page.
  const otherStore = await manager.createStore(); // one visit per employee, store and day (BR-3)
  const pending = await manager.createVisitForToday(otherStore.id, ahmed.id, [water.id]);
  await page.goto(`/reports/${pending.id}`);
  await expect(page.getByRole('alert')).toContainText('Only submitted visits have reports.');
});
