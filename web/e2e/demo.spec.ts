import { expect, test } from '@playwright/test';
import { goTo, openNavigation } from './support';

/**
 * The one-click demo. Runs only against a server with Demo:Enabled=true; anywhere else it is skipped.
 * CAUTION: the first demo sign-in of a day replaces ALL business data on that server (manager accounts
 * are kept). Other specs create their own data, so a sequential run is unaffected, but never point
 * this at a database you care about.
 */
test.beforeEach(async ({ request }) => {
  const { enabled } = (await (await request.get('/api/demo')).json()) as { enabled: boolean };
  test.skip(!enabled, 'The demo is off on this server (Demo:Enabled is not true).');
});

test('a visitor tries the app as the manager with one click, then signs out', async ({ page }) => {
  await page.goto('/login');
  await expect(page.getByText(/reset every day/)).toBeVisible();
  await page.getByRole('button', { name: 'Try as Manager' }).click();

  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();

  await goTo(page, 'Stores');
  await expect(page.getByText('Palm Grove Market').first()).toBeVisible(); // sample data is there

  await openNavigation(page);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/login$/);
});

test('a visitor tries the app as the field employee with one click', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Try as Field employee' }).click();

  await expect(page).toHaveURL(/\/my\/visits$/);
  await expect(page.getByText('Desert Rose Supermarket').first()).toBeVisible(); // today's visit in progress

  // Signed in as the demo employee (phones hide the name in the header, so ask the server).
  const me = (await (await page.request.get('/api/auth/me')).json()) as { fullName: string; role: string };
  expect(me).toMatchObject({ fullName: 'Ahmed Al-Harbi', role: 'Employee' });

  // Still an ordinary employee session: manager APIs are refused.
  expect((await page.request.get('/api/stores')).status()).toBe(403);
});
