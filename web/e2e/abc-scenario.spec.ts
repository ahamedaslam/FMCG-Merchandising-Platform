import { expect, test, type Page } from '@playwright/test';
import { goTo, managerEmail, managerPassword, pick, signIn, unique } from './support';

/**
 * The spec's primary acceptance test (requirements §8), all 14 steps through the UI only.
 * The manager and Ahmed are two people in two separate browser sessions, signed in at the same
 * time. Persistence is checked by reloading pages, so what we see comes from the database.
 */
test('ABC Supermarket: the complete scenario, manager and Ahmed signed in at the same time', async ({ page, browser }) => {
  test.setTimeout(240_000); // one long story across two sessions

  const id = unique();
  const storeName = `ABC Supermarket ${id}`;
  const ahmed = { name: `Ahmed ${id}`, email: `ahmed.${id}@fieldops.test`, password: 'Ahmed#2026' };
  const water = `Mineral Water 500ml ${id}`;
  const juice = `Orange Juice 1L ${id}`;
  const chips = `Potato Chips 150g ${id}`;
  const chipsNote = 'Shelf empty; none in the storeroom. Last delivery 5 days ago.';
  const observation = 'Chips are out of stock. The store supervisor will place an urgent order today.';

  const manager = page;
  const dialog = (p: Page) => p.getByRole('dialog');

  // 1. The manager logs in.
  await signIn(manager, managerEmail, managerPassword);
  await expect(manager).toHaveURL(/\/dashboard$/);

  // 2. The manager creates a store called ABC Supermarket.
  await goTo(manager, 'Stores');
  await manager.getByRole('button', { name: 'New store' }).click();
  await dialog(manager).getByLabel('Store name').fill(storeName);
  await dialog(manager).getByLabel('Address').fill('King Fahd Rd, Al Olaya');
  await dialog(manager).getByLabel('City').fill('Riyadh');
  await dialog(manager).getByRole('button', { name: 'Create store' }).click();
  await expect(dialog(manager)).toBeHidden();

  // (Prerequisite for step 7: the three products Ahmed will inspect.)
  await goTo(manager, 'Products');
  for (const name of [water, juice, chips]) {
    await manager.getByRole('button', { name: 'New product' }).click();
    await dialog(manager).getByLabel('SKU').fill(`ABC-${unique()}`);
    await dialog(manager).getByLabel('Product name').fill(name);
    await dialog(manager).getByLabel('Category').fill('Grocery');
    await dialog(manager).getByRole('button', { name: 'Create product' }).click();
    await expect(dialog(manager)).toBeHidden();
  }

  // 3. The manager registers a field employee called Ahmed.
  await goTo(manager, 'Employees');
  await manager.getByRole('button', { name: 'Register employee' }).click();
  await dialog(manager).getByLabel('Full name').fill(ahmed.name);
  await dialog(manager).getByLabel('Email').fill(ahmed.email);
  await dialog(manager).getByLabel('Initial password').fill(ahmed.password);
  await dialog(manager).getByRole('button', { name: 'Register employee' }).click();
  await expect(dialog(manager)).toBeHidden();

  // 4. The manager assigns a visit for Ahmed at ABC Supermarket (planned date defaults to today).
  await goTo(manager, 'Visits');
  await manager.getByRole('link', { name: 'Assign visit' }).click();
  await pick(manager, /^Store/, storeName, new RegExp(storeName));
  await pick(manager, /^Field employee/, ahmed.name, ahmed.name);
  for (const name of [water, juice, chips]) await pick(manager, /^Products to check/, name, new RegExp(name));
  await manager.getByLabel('Instructions').fill('Check the beverage aisle and the snack end-cap.');
  await manager.getByRole('button', { name: 'Assign visit' }).click();
  await expect(manager).toHaveURL(/\/visits\/\d+$/);
  const visitUrl = new URL(manager.url()).pathname;
  const visitId = visitUrl.split('/').pop()!;
  await expect(manager.getByText('Pending', { exact: true })).toBeVisible();
  await expect(manager.getByText('0 of 3 checked')).toBeVisible();

  // 5. Ahmed logs in (his own browser session, while the manager stays signed in) and sees the visit.
  const ahmedContext = await browser.newContext();
  const phone = await ahmedContext.newPage();
  await signIn(phone, ahmed.email, ahmed.password);
  await expect(phone).toHaveURL(/\/my\/visits$/);
  const upcoming = phone.getByRole('region', { name: 'Upcoming' });
  await expect(upcoming.getByRole('link', { name: new RegExp(storeName) })).toBeVisible();

  // 6. Ahmed opens the assignment and starts the visit.
  await upcoming.getByRole('link', { name: new RegExp(storeName) }).click();
  await expect(phone).toHaveURL(new RegExp(`/my/visits/${visitId}$`));
  await expect(phone.getByRole('note')).toContainText('Check the beverage aisle and the snack end-cap.');
  await phone.getByRole('button', { name: 'Start visit' }).click();
  await expect(phone.getByText('In progress', { exact: true })).toBeVisible();

  // The manager's session sees the state change (status transition Assigned → InProgress, persisted).
  await manager.reload();
  await expect(manager.getByText('In progress', { exact: true }).first()).toBeVisible();

  // 7–8. Ahmed inspects three products: two Available, one Out of Stock.
  const product = (name: string) => phone.getByRole('region', { name });
  await product(water).getByRole('button', { name: 'Available' }).click();
  await product(juice).getByRole('button', { name: 'Available' }).click();
  await product(chips).getByRole('button', { name: 'Out of stock' }).click();
  await expect(phone.getByText('3 of 3 checked · 1 note missing')).toBeVisible();

  // Product-check validation: submitting without the Out of Stock note is refused by the server (BR-9).
  await phone.getByRole('button', { name: 'Submit' }).click();
  await expect(phone.getByRole('alert')).toContainText('a note is required');

  // 9. The observation explaining the stock shortage (product note + visit observations).
  await product(chips).getByLabel('Note').fill(chipsNote);
  await phone.getByRole('textbox', { name: 'Observations' }).click(); // leaving the note field saves it
  await expect(phone.getByText('3 of 3 checked', { exact: true })).toBeVisible();
  await phone.getByRole('textbox', { name: 'Observations' }).fill(observation);
  await product(chips).getByLabel('Note').click(); // leaving Observations saves it
  await expect(phone.getByRole('region', { name: 'Observations' }).getByText('Saved', { exact: true })).toBeVisible();

  // Draft saves survive a reload before submission (BR-8).
  await phone.reload();
  await expect(product(chips).getByLabel('Note')).toHaveValue(chipsNote);
  await expect(phone.getByRole('textbox', { name: 'Observations' })).toHaveValue(observation);

  // 10. Ahmed submits the visit report.
  await phone.getByRole('button', { name: 'Submit' }).click();
  await expect(phone.getByRole('status').filter({ hasText: 'Report submitted' })).toBeVisible();
  await expect(phone.getByRole('button', { name: 'Submit' })).toHaveCount(0);

  // 11. Persisted: after a reload the report is locked and shows exactly what Ahmed entered.
  await phone.reload();
  await expect(phone.getByRole('status').filter({ hasText: 'Report submitted' })).toBeVisible();
  await expect(phone.getByRole('button', { name: /Submit|Start visit|Available/ })).toHaveCount(0);
  const ahmedChecks = phone.getByRole('table', { name: 'Product checks' });
  await expect(ahmedChecks.getByRole('row', { name: new RegExp(chips) })).toContainText('Out of stock');
  await expect(ahmedChecks.getByRole('row', { name: new RegExp(chips) })).toContainText(chipsNote);
  await expect(ahmedChecks.getByRole('row', { name: new RegExp(water) })).toContainText('Available');
  await expect(ahmedChecks.getByRole('row', { name: new RegExp(juice) })).toContainText('Available');
  await expect(phone.getByText(observation)).toBeVisible();
  await phone.getByRole('main').getByRole('link', { name: 'My visits' }).click();
  await phone.getByText('History', { exact: true }).click();
  await expect(phone.getByRole('link', { name: new RegExp(storeName) })).toBeVisible();

  // 12. The manager opens the dashboard and sees the submitted visit and the out-of-stock issue.
  await goTo(manager, 'Dashboard');
  await pick(manager, 'Store', storeName, new RegExp(storeName));
  const states = manager.getByRole('region', { name: 'Visits by state' });
  await expect(states.getByRole('link', { name: 'Submitted: 1. Show these visits' })).toBeVisible();
  await expect(states.getByRole('link', { name: 'In progress: 0. Show these visits' })).toBeVisible();
  await expect(manager.getByRole('region', { name: 'Shelf availability' })).toContainText('3 product checks in submitted reports');
  await expect(manager.getByRole('table', { name: 'Most often out of stock' })).toContainText(chips);
  await expect(manager.getByRole('table', { name: 'Completion by employee' }).getByRole('row', { name: new RegExp(ahmed.name) }))
    .toContainText('100%');

  // 13. The manager opens the visit report and reviews the inspection details.
  await manager.getByRole('link', { name: 'Out of stock: 1. Show reports' }).click();
  const reports = manager.getByRole('table', { name: 'Reports' });
  await expect(reports.getByRole('row')).toHaveCount(2); // header + this report
  await reports.getByRole('link', { name: storeName }).click();
  await expect(manager).toHaveURL(new RegExp(`/reports/${visitId}$`));
  await expect(manager.getByText(`Visit report by ${ahmed.name}. 3 products checked: 1 out of stock, 0 low stock, 0 issues.`)).toBeVisible();
  const checks = manager.getByRole('table', { name: 'Product checks' });
  await expect(checks.getByRole('row', { name: new RegExp(chips) })).toContainText(chipsNote);
  await expect(manager.getByText(observation)).toBeVisible();
  await expect(manager.getByRole('button', { name: /reschedule|reassign|cancel visit/i })).toHaveCount(0);

  // The visit page agrees, and the visit is locked for the manager too (BR-10).
  await manager.goto(visitUrl);
  await expect(manager.getByText('Submitted', { exact: true }).first()).toBeVisible();
  await expect(manager.getByText('3 of 3 checked')).toBeVisible();
  await expect(manager.getByRole('button', { name: /Reschedule|Reassign|Cancel visit/ })).toHaveCount(0);

  // 14. The visit remains in the historical reports: unfiltered list from the menu, and after a reload.
  await goTo(manager, 'Reports');
  await expect(manager.getByRole('table', { name: 'Reports' }).getByRole('link', { name: storeName })).toBeVisible();
  await manager.goto(`/reports/${visitId}`);
  await manager.reload();
  await expect(manager.getByRole('table', { name: 'Product checks' }).getByRole('row', { name: new RegExp(chips) }))
    .toContainText('Out of stock');

  await ahmedContext.close();
});
