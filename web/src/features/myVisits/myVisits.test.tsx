import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ahmed, fakeApi, renderApp, signedInAs } from '../../test/utils';
import type { StockStatus, VisitDetails, VisitSummary } from '../visits/types';

const paged = <T,>(items: T[]) => ({ items, page: 1, pageSize: 50, totalCount: items.length, totalPages: items.length ? 1 : 0 });
const person = (id: string, fullName: string) => ({ id, fullName, email: null, phoneNumber: null });

const visit = (over: Partial<VisitDetails> = {}): VisitDetails => ({
  id: 7, plannedDate: '2026-10-09', status: 'InProgress', state: 'InProgress', instructions: 'Check the beverage aisle.', employeeNotes: null,
  store: { id: 1, name: 'ABC Supermarket', address: 'King Fahd Rd', city: 'Riyadh', contactName: 'Supervisor', contactPhone: '+966 11 000 0000', isActive: true },
  employee: person('a', 'Ahmed Al-Harbi'), startedAt: '2026-10-09T06:00:00Z', submittedAt: null, cancellation: null,
  createdBy: person('m', 'Operations Manager'), createdAt: '2026-10-08T10:00:00Z', updatedAt: '2026-10-09T06:00:00Z',
  productChecks: [
    { productId: 1, sku: 'SKU-WATER', productName: 'Mineral Water', stockStatus: null, note: null, checkedAt: null },
    { productId: 2, sku: 'SKU-JUICE', productName: 'Orange Juice', stockStatus: null, note: null, checkedAt: null },
    { productId: 3, sku: 'SKU-CHIPS', productName: 'Potato Chips', stockStatus: null, note: null, checkedAt: null },
  ],
  issues: [], ...over,
});

/** A tiny in-memory server for one visit, applying checks the way the API does. */
function visitServer(initial: VisitDetails) {
  let current = initial;
  const record = (productId: number, stockStatus: StockStatus, note: string | null) => {
    current = { ...current, productChecks: current.productChecks.map((c) =>
      c.productId === productId ? { ...c, stockStatus, note, checkedAt: '2026-10-09T06:10:00Z' } : c) };
    return current;
  };
  return { get: () => current, set: (v: VisitDetails) => { current = v; }, record };
}

const card = (name: string) => screen.getByRole('region', { name });

describe('MyVisitsPage', () => {
  it('shows started, overdue and upcoming visits in that order', async () => {
    const summary = (id: number, state: VisitSummary['state'], storeName: string): VisitSummary => ({
      id, plannedDate: '2026-10-09', status: state === 'Pending' ? 'Assigned' : 'InProgress', state, storeId: id, storeName,
      storeCity: 'Riyadh', storeIsActive: true, employeeId: ahmed.id, employeeName: ahmed.fullName, employeeIsActive: true,
      productCount: 3, checkedProductCount: 1, startedAt: null, submittedAt: null,
    });
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits': ({ url }) => ({ body: paged({
        InProgress: [summary(1, 'InProgress', 'Started Mart')],
        Overdue: [summary(2, 'Overdue', 'Late Mart')],
        Pending: [summary(3, 'Pending', 'Tomorrow Mart')],
      }[url.searchParams.get('state')!] ?? []) }),
    });
    renderApp('/my/visits');

    const sections = await screen.findAllByRole('region');
    expect(sections.map((s) => s.getAttribute('aria-label'))).toEqual(['In progress', 'Overdue', 'Upcoming']);
    expect(within(sections[1]).getByText('Late Mart')).toBeInTheDocument();
    // No employee id is ever sent: the server knows who is asking.
    expect(server.calls.every((c) => !c.path.includes('employeeId'))).toBe(true);
  });

  it('says so when there is nothing to do', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(ahmed), 'GET /api/my/visits': () => ({ body: paged([]) }) });
    renderApp('/my/visits');
    expect(await screen.findByText('Nothing to do')).toBeInTheDocument();
  });
});

describe('MyVisitPage', () => {
  it('starts an assigned visit', async () => {
    const s = visitServer(visit({ status: 'Assigned', state: 'Pending', startedAt: null }));
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/7': () => ({ body: s.get() }),
      'POST /api/my/visits/7/start': () => { s.set({ ...s.get(), status: 'InProgress', state: 'InProgress' }); return { body: s.get() }; },
      'GET /api/my/visits': () => ({ body: paged([]) }),
    });
    renderApp('/my/visits/7');

    await userEvent.setup().click(await screen.findByRole('button', { name: 'Start visit' }));

    expect(await screen.findByRole('region', { name: 'Mineral Water' })).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'POST' && c.path === '/api/my/visits/7/start')).toBe(true);
  });

  it('does not offer to start before the planned date', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(ahmed), 'GET /api/my/visits/7': () => ({ body: visit({ status: 'Assigned', state: 'Pending', plannedDate: '2099-01-01' }) }) });
    renderApp('/my/visits/7');

    expect(await screen.findByRole('button', { name: 'Start visit' })).toBeDisabled();
    expect(screen.getByText(/You can start this visit on/)).toBeInTheDocument();
  });

  it('a tap saves the status immediately; out of stock asks for a note, saved on leaving the field', async () => {
    const s = visitServer(visit());
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/7': () => ({ body: s.get() }),
      'PUT /api/my/visits/7/checks/1': ({ body }) => { const b = body as { stockStatus: StockStatus; note: string | null }; return { body: s.record(1, b.stockStatus, b.note) }; },
      'PUT /api/my/visits/7/checks/3': ({ body }) => { const b = body as { stockStatus: StockStatus; note: string | null }; return { body: s.record(3, b.stockStatus, b.note) }; },
      'GET /api/my/visits': () => ({ body: paged([]) }),
    });
    renderApp('/my/visits/7');
    const user = userEvent.setup();

    await user.click(within(await screen.findByRole('region', { name: 'Mineral Water' })).getByRole('button', { name: 'Available' }));
    await waitFor(() => expect(within(card('Mineral Water')).getByRole('button', { name: 'Available' })).toHaveAttribute('aria-pressed', 'true'));
    expect(screen.getByText('1 of 3 checked')).toBeInTheDocument();

    await user.click(within(card('Potato Chips')).getByRole('button', { name: 'Out of stock' }));
    const note = await within(card('Potato Chips')).findByLabelText(/^Note/);
    expect(within(card('Potato Chips')).getByText('Required for low or out-of-stock products.')).toBeInTheDocument();
    await user.type(note, 'Shelf empty, none in the storeroom');
    await user.tab(); // leave the field → save

    await waitFor(() => expect(server.calls.filter((c) => c.path.endsWith('/checks/3'))).toHaveLength(2));
    expect(server.calls.filter((c) => c.path.endsWith('/checks/3')).map((c) => c.body)).toEqual([
      { stockStatus: 'OutOfStock', note: null },
      { stockStatus: 'OutOfStock', note: 'Shelf empty, none in the storeroom' },
    ]);
  });

  it('quick taps are sent one at a time, in order (no racing saves)', async () => {
    const s = visitServer(visit());
    let releaseFirst!: () => void;
    const firstHeld = new Promise<void>((r) => { releaseFirst = r; });
    let puts = 0;
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/7': () => ({ body: s.get() }),
      'PUT /api/my/visits/7/checks/1': async ({ body }) => {
        puts++;
        if (puts === 1) await firstHeld; // the first save is slow
        const b = body as { stockStatus: StockStatus };
        return { body: s.record(1, b.stockStatus, null) };
      },
      'PUT /api/my/visits/7/checks/2': ({ body }) => ({ body: s.record(2, (body as { stockStatus: StockStatus }).stockStatus, null) }),
      'GET /api/my/visits': () => ({ body: paged([]) }),
    });
    renderApp('/my/visits/7');
    const user = userEvent.setup();

    await user.click(within(await screen.findByRole('region', { name: 'Mineral Water' })).getByRole('button', { name: 'Available' }));
    await user.click(within(card('Orange Juice')).getByRole('button', { name: 'Available' }));
    await new Promise((r) => setTimeout(r, 50));

    const putCalls = () => server.calls.filter((c) => c.method === 'PUT').map((c) => c.path);
    expect(putCalls()).toEqual(['/api/my/visits/7/checks/1']); // second one waits its turn

    releaseFirst();
    await waitFor(() => expect(putCalls()).toEqual(['/api/my/visits/7/checks/1', '/api/my/visits/7/checks/2']));
    await waitFor(() => expect(screen.getByText('2 of 3 checked')).toBeInTheDocument());
  });

  it("refused submit shows the server's list of what is missing", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/7': () => ({ body: visit() }),
      'POST /api/my/visits/7/submit': () => ({ status: 400, body: {
        title: 'Business rule violated.', detail: 'The visit cannot be submitted yet.',
        details: ['Mineral Water: stock status not recorded.', 'Potato Chips: a note is required for OutOfStock.'],
      } }),
    });
    renderApp('/my/visits/7');

    await userEvent.setup().click(await screen.findByRole('button', { name: 'Submit' }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('The visit cannot be submitted yet.');
    expect(within(alert).getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      'Mineral Water: stock status not recorded.', 'Potato Chips: a note is required for OutOfStock.',
    ]);
  });

  it('after submitting, the report is shown read-only', async () => {
    const s = visitServer(visit());
    fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/7': () => ({ body: s.get() }),
      'POST /api/my/visits/7/submit': () => {
        s.set({ ...s.get(), status: 'Submitted', state: 'Submitted', submittedAt: '2026-10-09T06:30:00Z',
          productChecks: s.get().productChecks.map((c) => ({ ...c, stockStatus: 'Available' as const, checkedAt: '2026-10-09T06:20:00Z' })) });
        return { body: s.get() };
      },
      'GET /api/my/visits': () => ({ body: paged([]) }),
    });
    renderApp('/my/visits/7');

    await userEvent.setup().click(await screen.findByRole('button', { name: 'Submit' }));

    expect(await screen.findByRole('status', { name: /Report submitted/ })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Available' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Submit' })).not.toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Product checks' })).toBeInTheDocument();
  });

  it('adds an issue for one of the visit products', async () => {
    const s = visitServer(visit());
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/7': () => ({ body: s.get() }),
      'POST /api/my/visits/7/issues': ({ body }) => {
        const b = body as { category: 'PricingLabel'; productId: number; description: string };
        s.set({ ...s.get(), issues: [{ id: 1, ...b, productName: 'Orange Juice', createdAt: '2026-10-09T06:15:00Z' }] });
        return { body: s.get() };
      },
      'GET /api/my/visits': () => ({ body: paged([]) }),
    });
    renderApp('/my/visits/7');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Add issue' }));
    const dialog = await screen.findByRole('dialog');
    await user.click(within(dialog).getByRole('combobox', { name: /Category/ }));
    await user.click(await screen.findByRole('option', { name: 'Pricing / label' }));
    await user.click(within(dialog).getByRole('combobox', { name: /Product/ }));
    await user.click(await screen.findByRole('option', { name: 'Orange Juice' }));
    await user.type(within(dialog).getByLabelText(/What did you find/), 'Shelf label shows the old price');
    await user.click(within(dialog).getByRole('button', { name: 'Add issue' }));

    expect(await screen.findByText('Shelf label shows the old price')).toBeInTheDocument();
    expect(server.calls.find((c) => c.method === 'POST' && c.path.endsWith('/issues'))?.body)
      .toEqual({ category: 'PricingLabel', productId: 2, description: 'Shelf label shows the old price' });
  });

  it("another employee's visit is simply not found", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits/99': () => ({ status: 404, body: { title: 'Not found.', detail: 'Visit 99 was not found.' } }),
    });
    renderApp('/my/visits/99');

    expect(await screen.findByRole('alert')).toHaveTextContent('Visit 99 was not found.');
  });
});
