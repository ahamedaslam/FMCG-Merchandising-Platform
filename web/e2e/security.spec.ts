import { expect, request as playwrightRequest, test, type APIRequestContext } from '@playwright/test';
import { asEmployee, asManager, csrf, signIn, unique } from './support';

/**
 * Phase 6 security and error-handling checks against the real API (and, where a person would
 * notice, the real UI). Each test arranges its own data with unique names.
 */

/** A separate cookie jar, i.e. a different person's browser. */
async function session(baseURL: string | undefined, email?: string, password?: string) {
  const context = await playwrightRequest.newContext({ baseURL });
  if (email && password) {
    const login = await context.post('/api/auth/login', { headers: csrf, data: { email, password } });
    expect(login.ok()).toBeTruthy();
  }
  return context;
}

async function status(response: Promise<{ status(): number }>) {
  return (await response).status();
}

async function arrangeVisit(request: APIRequestContext) {
  const manager = await asManager(request);
  const store = await manager.createStore();
  const ahmed = await manager.createEmployee(`Ahmed ${unique()}`);
  const water = await manager.createProduct(`Water ${unique()}`);
  const chips = await manager.createProduct(`Chips ${unique()}`);
  const visit = await manager.createVisitForToday(store.id, ahmed.id, [water.id, chips.id]);
  return { manager, store, ahmed, water, chips, visit };
}

// The API checks don't depend on the screen size: run them once.
const apiOnly = () => test.skip(test.info().project.name === 'mobile', 'API-only check; the device makes no difference');

test('an employee cannot open or change another employee’s visit (UI error, API 404, data unchanged)', async ({ page, request }) => {
  const { manager, store, water, visit: ahmedsVisit } = await arrangeVisit(request);
  const intruder = await manager.createEmployee(`Omar ${unique()}`); // another field employee
  const before = await manager.getVisit(ahmedsVisit.id);

  // In the UI: Omar's list doesn't show the visit, and opening its URL directly shows an error.
  await signIn(page, intruder.email, intruder.password);
  await expect(page).toHaveURL(/\/my\/visits$/);
  await expect(page.getByText('Nothing to do')).toBeVisible();
  await expect(page.getByRole('link', { name: new RegExp(store.name) })).toHaveCount(0);
  await page.goto(`/my/visits/${ahmedsVisit.id}`);
  await expect(page.getByRole('alert')).toContainText(`Visit ${ahmedsVisit.id} was not found.`);
  await expect(page.getByRole('button', { name: 'Start visit' })).toHaveCount(0);

  // Through the API with Omar's own session cookie: every read and write is 404, exactly as if the
  // visit did not exist (so an employee can't even learn which visit ids exist).
  const api = page.request;
  const base = `/api/my/visits/${ahmedsVisit.id}`;
  expect(await status(api.get(base))).toBe(404);
  expect(await status(api.post(`${base}/start`, { headers: csrf }))).toBe(404);
  expect(await status(api.put(`${base}/checks/${water.id}`, { headers: csrf, data: { stockStatus: 'Available', note: null } }))).toBe(404);
  expect(await status(api.put(`${base}/notes`, { headers: csrf, data: { notes: 'Not my visit' } }))).toBe(404);
  expect(await status(api.post(`${base}/issues`, { headers: csrf, data: { category: 'Other', description: 'x', productId: null } }))).toBe(404);
  expect(await status(api.post(`${base}/submit`, { headers: csrf }))).toBe(404);
  const missing = await api.get('/api/my/visits/2147483647');
  expect(missing.status()).toBe(404);
  expect(((await (await api.get(base)).json()) as { title: string }).title)
    .toBe(((await missing.json()) as { title: string }).title);

  // Nothing changed in the database.
  expect(await manager.getVisit(ahmedsVisit.id)).toEqual(before);
});

test('the assigned employee can work on the visit that another employee could not', async ({ request, baseURL }) => {
  apiOnly();
  // Counterpart of the test above: the 404 is about ownership, not a broken visit.
  const { ahmed, visit } = await arrangeVisit(request);
  const own = await session(baseURL, ahmed.email, ahmed.password);
  expect(await status(own.get(`/api/my/visits/${visit.id}`))).toBe(200);
  expect(await status(own.post(`/api/my/visits/${visit.id}/start`, { headers: csrf }))).toBe(200);
  await own.dispose();
});

test('an employee gets 403 from every manager API, and a manager gets 403 from employee APIs', async ({ request, baseURL }) => {
  apiOnly();
  const { ahmed, store, visit } = await arrangeVisit(request);
  const employee = await session(baseURL, ahmed.email, ahmed.password);

  for (const path of ['/api/stores', '/api/products', '/api/employees', '/api/visits', `/api/visits/${visit.id}`,
    '/api/dashboard', '/api/reports', `/api/stores/${store.id}`])
    expect(await status(employee.get(path)), `GET ${path}`).toBe(403);
  expect(await status(employee.post('/api/stores', { headers: csrf, data: { name: `X ${unique()}`, address: 'a', city: 'b' } }))).toBe(403);
  expect(await status(employee.post(`/api/visits/${visit.id}/cancel`, { headers: csrf, data: { reason: 'not allowed' } }))).toBe(403);
  expect(await status(employee.post(`/api/stores/${store.id}/deactivate`, { headers: csrf }))).toBe(403);
  await employee.dispose();

  // The visit was not cancelled and the store is still active.
  const visitNow = await (await request.get(`/api/visits/${visit.id}`)).json() as { status: string };
  expect(visitNow.status).toBe('Assigned');
  const storeNow = await (await request.get(`/api/stores/${store.id}`)).json() as { isActive: boolean };
  expect(storeNow.isActive).toBe(true);

  // The other way round: the manager's session is not an employee.
  expect(await status(request.get('/api/my/visits'))).toBe(403);
});

test('without signing in, the API answers 401 and the app shows the login page', async ({ page, baseURL }) => {
  const anonymous = await session(baseURL);
  for (const path of ['/api/auth/me', '/api/my/visits', '/api/visits', '/api/dashboard', '/api/reports', '/api/stores'])
    expect(await status(anonymous.get(path)), `GET ${path}`).toBe(401);
  expect(await status(anonymous.post('/api/stores', { headers: csrf, data: { name: 'x', address: 'a', city: 'b' } }))).toBe(401);
  await anonymous.dispose();

  for (const path of ['/dashboard', '/visits', '/my/visits']) {
    await page.goto(path);
    await expect(page).toHaveURL(/\/login$/);
  }
});

test('a state-changing request without the X-FieldOps-Client header is rejected with 400', async ({ request, baseURL }) => {
  apiOnly();
  await asManager(request); // signs this request context in as the manager
  const name = `CSRF probe ${unique()}`;

  const response = await request.post('/api/stores', { data: { name, address: 'King Fahd Rd', city: 'Riyadh' } });
  expect(response.status()).toBe(400);
  expect(await response.json()).toMatchObject({ title: 'Missing required header.' });

  // Nothing was created, and the same request with the header works (so it was only the header).
  const search = await (await request.get(`/api/stores?search=${encodeURIComponent(name)}`)).json() as { totalCount: number };
  expect(search.totalCount).toBe(0);
  expect(await status(request.post('/api/stores', { headers: csrf, data: { name, address: 'King Fahd Rd', city: 'Riyadh' } }))).toBe(201);

  // Login and logout are protected the same way; reads are not affected.
  const anonymous = await session(baseURL);
  expect(await status(anonymous.post('/api/auth/login', { data: { email: 'x@y.z', password: 'whatever' } }))).toBe(400);
  await anonymous.dispose();
  expect(await status(request.post('/api/auth/logout'))).toBe(400);
  expect(await status(request.get('/api/auth/me'))).toBe(200); // still signed in
});

test('a submitted visit cannot be changed by the employee or the manager', async ({ request, baseURL }) => {
  apiOnly();
  const { manager, ahmed, water, chips, visit } = await arrangeVisit(request);
  const employeeContext = await session(baseURL);
  const employee = await asEmployee(employeeContext, ahmed.email, ahmed.password);
  await employee.completeVisit(visit.id, [
    { productId: water.id, stockStatus: 'Available' },
    { productId: chips.id, stockStatus: 'OutOfStock', note: 'Empty shelf.' },
  ]);
  const submitted = await manager.getVisit(visit.id);
  expect(submitted.status).toBe('Submitted');

  // Employee: every change is a 409 conflict (the visit is no longer In Progress).
  const base = `/api/my/visits/${visit.id}`;
  expect(await status(employeeContext.post(`${base}/start`, { headers: csrf }))).toBe(409);
  expect(await status(employeeContext.put(`${base}/checks/${chips.id}`, { headers: csrf, data: { stockStatus: 'Available', note: null } }))).toBe(409);
  expect(await status(employeeContext.put(`${base}/notes`, { headers: csrf, data: { notes: 'Changed my mind' } }))).toBe(409);
  expect(await status(employeeContext.post(`${base}/issues`, { headers: csrf, data: { category: 'Other', description: 'Late', productId: null } }))).toBe(409);
  expect(await status(employeeContext.post(`${base}/submit`, { headers: csrf }))).toBe(409);
  await employeeContext.dispose();

  // Manager: no reschedule, reassign or cancel after submission.
  const tomorrow = new Date(Date.now() + 2 * 86_400_000).toISOString().slice(0, 10);
  const other = await manager.createEmployee(`Sara ${unique()}`);
  expect(await status(request.post(`/api/visits/${visit.id}/reschedule`, { headers: csrf, data: { plannedDate: tomorrow } }))).toBe(409);
  expect(await status(request.post(`/api/visits/${visit.id}/reassign`, { headers: csrf, data: { employeeId: other.id } }))).toBe(409);
  expect(await status(request.post(`/api/visits/${visit.id}/cancel`, { headers: csrf, data: { reason: 'Too late' } }))).toBe(409);

  expect(await manager.getVisit(visit.id)).toEqual(submitted);
});

test('product-check validation: invalid stock status → 400; incomplete report cannot be submitted', async ({ request, baseURL }) => {
  apiOnly();
  const { manager, ahmed, water, chips, visit } = await arrangeVisit(request);
  const other = await manager.createProduct(`Not in this visit ${unique()}`);
  const employee = await session(baseURL, ahmed.email, ahmed.password);
  const base = `/api/my/visits/${visit.id}`;
  expect(await status(employee.post(`${base}/start`, { headers: csrf }))).toBe(200);

  for (const stockStatus of ['SoldOut', '', null, 42]) {
    const response = await employee.put(`${base}/checks/${water.id}`, { headers: csrf, data: { stockStatus, note: null } });
    expect(response.status(), `stockStatus=${JSON.stringify(stockStatus)}`).toBe(400);
  }
  // A product that isn't part of this visit.
  expect(await status(employee.put(`${base}/checks/${other.id}`, { headers: csrf, data: { stockStatus: 'Available', note: null } }))).toBe(400);
  expect((await manager.getVisit(visit.id)).productChecks.every((c) => c.stockStatus === null)).toBe(true);

  // Submit with one product unchecked and an Out of Stock without a note → 400 listing both problems.
  expect(await status(employee.put(`${base}/checks/${chips.id}`, { headers: csrf, data: { stockStatus: 'OutOfStock', note: null } }))).toBe(200);
  const refused = await employee.post(`${base}/submit`, { headers: csrf });
  expect(refused.status()).toBe(400);
  const problem = await refused.json() as { details?: string[] };
  expect(problem.details?.length).toBe(2);
  expect((await manager.getVisit(visit.id)).status).toBe('InProgress');
  await employee.dispose();
});
