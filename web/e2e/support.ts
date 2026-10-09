import { expect, type APIRequestContext, type Page } from '@playwright/test';

export const managerEmail = process.env.E2E_MANAGER_EMAIL ?? 'manager@fieldops.local';
export const managerPassword = process.env.E2E_MANAGER_PASSWORD ?? '';

export const unique = () => Math.random().toString(36).slice(2, 10);

/** The anti-CSRF header every state-changing /api request must carry. */
export const csrf = { 'X-FieldOps-Client': 'e2e' };

/** Signs in through the UI, exactly as a person would. */
export async function signIn(page: Page, email: string, password: string) {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
}

/** Opens the navigation on phones, where it sits behind the menu button. */
export async function openNavigation(page: Page) {
  const phone = (page.viewportSize()?.width ?? 1280) < 768; // Mantine "sm" breakpoint (48em)
  if (!phone) return;
  const burger = page.getByRole('button', { name: 'Toggle navigation' });
  await burger.click(); // waits until the app shell (not the login page) is showing
  await expect(page.getByRole('navigation', { name: 'Main navigation' })).toBeInViewport();
}

/** Follows a link in the main navigation (opening it first on phones). */
export async function goTo(page: Page, link: string) {
  await openNavigation(page);
  await page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: link }).click();
}

/**
 * Picks an option in a server-searched select: type to search, click the match, then close the
 * list the way a person would. A multi-select keeps its list open for more picks, and on a phone
 * that list covers the buttons below it. A single select closes by itself; pressing Escape then
 * would close the surrounding dialog instead.
 */
export async function pick(page: Page, label: string | RegExp, search: string, option: string | RegExp) {
  const box = page.getByRole('combobox', { name: label });
  await box.click();
  await box.fill(search);
  await page.getByRole('option', { name: option }).click();
  if ((await box.getAttribute('aria-expanded')) === 'true') await box.press('Escape');
  await expect(box).not.toHaveAttribute('aria-expanded', 'true');
}

/** Arranges data through the real API as the manager (same endpoints the UI uses). */
export async function asManager(request: APIRequestContext) {
  expect(managerPassword, 'Set E2E_MANAGER_PASSWORD').not.toBe('');
  const login = await request.post('/api/auth/login', { headers: csrf, data: { email: managerEmail, password: managerPassword } });
  expect(login.ok()).toBeTruthy();

  return {
    async createEmployee(fullName: string, password = 'Field#2026') {
      const email = `e2e.${unique()}@fieldops.test`;
      const response = await request.post('/api/employees', { headers: csrf, data: { fullName, email, password } });
      expect(response.status()).toBe(201);
      return { ...(await response.json()) as { id: string }, email, password, fullName };
    },
    async createStore(name = `ABC Supermarket ${unique()}`) {
      const response = await request.post('/api/stores', { headers: csrf, data: { name, address: 'King Fahd Rd, Al Olaya', city: 'Riyadh' } });
      expect(response.status()).toBe(201);
      return (await response.json()) as { id: number; name: string };
    },
    /** A visit for the server's "today" (Riyadh), so it can be started straight away. */
    async createVisitForToday(storeId: number, employeeId: string, productIds: number[]) {
      const { today } = (await (await request.get('/api/dashboard')).json()) as { today: string };
      const response = await request.post('/api/visits', { headers: csrf, data: {
        storeId, employeeId, plannedDate: today, instructions: 'Check the beverage aisle and the snack end-cap.', productIds,
      } });
      expect(response.status()).toBe(201);
      return (await response.json()) as { id: number };
    },
    async getVisit(id: number) {
      return (await (await request.get(`/api/visits/${id}`)).json()) as {
        status: string; employeeNotes: string | null;
        productChecks: { productName: string; stockStatus: string | null; note: string | null }[];
        issues: { category: string; description: string }[];
      };
    },
    async createProduct(name: string) {
      const sku = `E2E-${unique().toUpperCase()}`;
      const response = await request.post('/api/products', { headers: csrf, data: { sku, name } });
      expect(response.status()).toBe(201);
      return (await response.json()) as { id: number; name: string; sku: string };
    },
  };
}

/** Does Ahmed's part through the real employee API, for tests that start after submission. */
export async function asEmployee(request: APIRequestContext, email: string, password: string) {
  const login = await request.post('/api/auth/login', { headers: csrf, data: { email, password } });
  expect(login.ok()).toBeTruthy();
  const ok = async (r: Promise<{ ok(): boolean; status(): number; text(): Promise<string> }>) => {
    const response = await r;
    expect(response.ok(), await response.text()).toBeTruthy();
  };
  return {
    async completeVisit(visitId: number, checks: { productId: number; stockStatus: string; note?: string }[], issue?: { category: string; description: string }) {
      const base = `/api/my/visits/${visitId}`;
      await ok(request.post(`${base}/start`, { headers: csrf }));
      for (const c of checks)
        await ok(request.put(`${base}/checks/${c.productId}`, { headers: csrf, data: { stockStatus: c.stockStatus, note: c.note ?? null } }));
      if (issue) await ok(request.post(`${base}/issues`, { headers: csrf, data: { ...issue, productId: null } }));
      await ok(request.post(`${base}/submit`, { headers: csrf }));
    },
  };
}
