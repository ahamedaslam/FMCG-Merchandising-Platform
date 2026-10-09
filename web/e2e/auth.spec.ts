import { expect, test } from '@playwright/test';
import { asManager, managerEmail, managerPassword, openNavigation, signIn } from './support';

test('manager signs in, sees management navigation, and signs out', async ({ page }) => {
  await signIn(page, managerEmail, managerPassword);

  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();

  await openNavigation(page);
  const nav = page.getByRole('navigation', { name: 'Main navigation' });
  for (const item of ['Dashboard', 'Visits', 'Reports', 'Stores', 'Products', 'Employees'])
    await expect(nav.getByRole('link', { name: item })).toBeVisible();

  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/login$/);

  // The session really ended on the server: protected pages bounce back to login.
  await page.goto('/stores');
  await expect(page).toHaveURL(/\/login$/);
});

test('field employee lands on My visits and cannot open manager pages', async ({ page, request }) => {
  const ahmed = await (await asManager(request)).createEmployee('Ahmed E2E');

  await signIn(page, ahmed.email, ahmed.password);
  await expect(page).toHaveURL(/\/my\/visits$/);

  await openNavigation(page);
  await expect(page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link')).toHaveText(['My visits']);

  await page.goto('/employees');
  await expect(page).toHaveURL(/\/my\/visits$/);

  // And the API agrees, independently of the UI.
  const direct = await page.request.get('/api/employees');
  expect(direct.status()).toBe(403);
});

test('wrong password shows the server message', async ({ page }) => {
  await signIn(page, managerEmail, 'Definitely#Wrong1');

  await expect(page.getByRole('alert')).toContainText('Invalid email or password.');
  await expect(page).toHaveURL(/\/login$/);
});

test('the session cookie is HttpOnly and invisible to JavaScript', async ({ page, context }) => {
  await signIn(page, managerEmail, managerPassword);
  await expect(page).toHaveURL(/\/dashboard$/);

  const cookie = (await context.cookies()).find((c) => c.name === 'fieldops.auth');
  expect(cookie?.httpOnly).toBe(true);
  expect(cookie?.sameSite).toBe('Strict');
  expect(await page.evaluate(() => document.cookie)).not.toContain('fieldops.auth');
});
