import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs, type Handler } from '../../test/utils';
import type { VisitDetails, VisitSummary } from './types';

const paged = <T,>(items: T[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

const summary = (over: Partial<VisitSummary>): VisitSummary => ({
  id: 1, plannedDate: '2026-10-12', status: 'Assigned', state: 'Pending', storeId: 1, storeName: 'ABC Supermarket',
  storeCity: 'Riyadh', storeIsActive: true, employeeId: 'a1', employeeName: 'Ahmed Al-Harbi', employeeIsActive: true,
  productCount: 3, checkedProductCount: 0, startedAt: null, submittedAt: null, ...over,
});

const person = (id: string, fullName: string) => ({ id, fullName, email: `${id}@x.test`, phoneNumber: null });

const details = (over: Partial<VisitDetails> = {}): VisitDetails => ({
  id: 1, plannedDate: '2026-10-12', status: 'Assigned', state: 'Pending', instructions: 'Check the beverage aisle.', employeeNotes: null,
  store: { id: 1, name: 'ABC Supermarket', address: 'King Fahd Rd', city: 'Riyadh', contactName: null, contactPhone: null, isActive: true },
  employee: person('a1', 'Ahmed Al-Harbi'), startedAt: null, submittedAt: null, cancellation: null,
  createdBy: person('m1', 'Operations Manager'), createdAt: '2026-10-09T10:00:00Z', updatedAt: '2026-10-09T10:00:00Z',
  productChecks: [
    { productId: 1, sku: 'SKU-WATER', productName: 'Mineral Water', stockStatus: null, note: null, checkedAt: null },
    { productId: 3, sku: 'SKU-CHIPS', productName: 'Potato Chips', stockStatus: null, note: null, checkedAt: null },
  ],
  issues: [], ...over,
});

// Option sources used by the selects.
const optionHandlers: Record<string, Handler> = {
  'GET /api/stores': () => ({ body: paged([{ id: 1, name: 'ABC Supermarket', city: 'Riyadh', address: '', contactName: null, contactPhone: null, isActive: true }]) }),
  'GET /api/employees': () => ({ body: paged([{ id: 'a1', fullName: 'Ahmed Al-Harbi', email: 'a@x', phoneNumber: null, isActive: true }]) }),
  'GET /api/products': () => ({ body: paged([
    { id: 1, sku: 'SKU-WATER', name: 'Mineral Water', brand: null, category: null, isActive: true },
    { id: 3, sku: 'SKU-CHIPS', name: 'Potato Chips', brand: null, category: null, isActive: true },
  ]) }),
};

async function choose(user: ReturnType<typeof userEvent.setup>, label: RegExp, option: string) {
  await user.click(screen.getByRole('combobox', { name: label }));
  await user.click(await screen.findByRole('option', { name: option }));
}

describe('VisitsPage', () => {
  it('lists visits with their server-computed state and filters by state', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/visits': ({ url }) => ({
        body: paged(url.searchParams.get('state') === 'Overdue'
          ? [summary({ id: 2, state: 'Overdue', plannedDate: '2026-10-08' })]
          : [summary({}), summary({ id: 2, state: 'Overdue', plannedDate: '2026-10-08' })]),
      }),
    });
    renderApp('/visits');
    const user = userEvent.setup();

    const table = await screen.findByRole('table', { name: 'Visits' });
    expect(within(table).getByText('Pending')).toBeInTheDocument();
    expect(within(table).getByText('Overdue')).toBeInTheDocument();

    await user.click(screen.getByRole('combobox', { name: 'State' }));
    await user.click(await screen.findByRole('option', { name: 'Overdue' }));

    await waitFor(() => expect(within(screen.getByRole('table', { name: 'Visits' })).queryByText('Pending')).not.toBeInTheDocument());
    expect(server.calls.some((c) => c.path.includes('state=Overdue'))).toBe(true);
  });

  it('opens pre-filtered from an employee page and shows the employee by name', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/visits': () => ({ body: paged([summary({})]) }),
      'GET /api/employees': () => ({ body: paged([]) }),
      'GET /api/stores': () => ({ body: paged([]) }),
      'GET /api/employees/a1': () => ({ body: { employee: { id: 'a1', fullName: 'Ahmed Al-Harbi' }, openVisitCount: 1, submittedVisitCount: 0 } }),
    });
    renderApp('/visits?employeeId=a1');

    await waitFor(() => expect(screen.getByRole('combobox', { name: 'Employee' })).toHaveValue('Ahmed Al-Harbi'));
    expect(server.calls.some((c) => c.path.startsWith('/api/visits?') && c.path.includes('employeeId=a1'))).toBe(true);
  });

  it('the needs-reassignment filter is sent to the server', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/visits': () => ({ body: paged([]) }), ...optionHandlers });
    renderApp('/visits');

    await userEvent.setup().click(await screen.findByLabelText('Needs reassignment'));

    await waitFor(() => expect(server.calls.some((c) => c.path.includes('needsReassignment=true'))).toBe(true));
  });
});

describe('AssignVisitPage', () => {
  it('requires store, employee and at least one product before sending', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(manager), ...optionHandlers });
    renderApp('/visits/new');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Assign visit' }));

    expect(await screen.findByText('Choose a store.')).toBeInTheDocument();
    expect(screen.getByText('Choose a field employee.')).toBeInTheDocument();
    expect(screen.getByText('Choose at least one product to check.')).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('assigns the visit and opens it', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      ...optionHandlers,
      'POST /api/visits': () => ({ status: 201, body: details({ id: 42 }) }),
      'GET /api/visits/42': () => ({ body: details({ id: 42 }) }),
    });
    const { router } = renderApp('/visits/new');
    const user = userEvent.setup();
    await screen.findByRole('heading', { name: 'Assign visit' });

    await choose(user, /^Store/, 'ABC Supermarket — Riyadh');
    await choose(user, /^Field employee/, 'Ahmed Al-Harbi');
    await choose(user, /^Products to check/, 'Mineral Water (SKU-WATER)');
    await choose(user, /^Products to check/, 'Potato Chips (SKU-CHIPS)');
    const date = screen.getByLabelText(/Planned date/);
    await user.clear(date);
    await user.type(date, '2026-10-12');
    await user.type(screen.getByLabelText('Instructions'), 'Check the beverage aisle.');
    await user.click(screen.getByRole('button', { name: 'Assign visit' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/visits/42'));
    expect(server.calls.find((c) => c.method === 'POST')?.body).toEqual({
      storeId: 1, employeeId: 'a1', plannedDate: '2026-10-12', instructions: 'Check the beverage aisle.', productIds: [1, 3],
    });
  });

  it("shows the server's business-rule details (e.g. inactive product) and stays on the form", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      ...optionHandlers,
      'POST /api/visits': () => ({
        status: 400,
        body: { title: 'Business rule violated.', detail: 'Inactive products cannot be added to a visit.', details: ['Potato Chips is inactive.'] },
      }),
    });
    const { router } = renderApp('/visits/new?storeId=1&employeeId=a1');
    const user = userEvent.setup();
    await screen.findByRole('heading', { name: 'Assign visit' });

    await choose(user, /^Products to check/, 'Potato Chips (SKU-CHIPS)');
    await user.click(screen.getByRole('button', { name: 'Assign visit' }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Inactive products cannot be added to a visit.');
    expect(alert).toHaveTextContent('Potato Chips is inactive.');
    expect(router.state.location.pathname).toBe('/visits/new');
  });
});

describe('VisitDetailPage', () => {
  it('shows the plan and offers reschedule, reassign and cancel while Assigned', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/visits/1': () => ({ body: details() }) });
    renderApp('/visits/1');

    expect(await screen.findByRole('heading', { name: /ABC Supermarket/ })).toBeInTheDocument();
    expect(screen.getByText('Check the beverage aisle.')).toBeInTheDocument();
    expect(screen.getByText('0 of 2 checked')).toBeInTheDocument();
    for (const action of ['Reschedule', 'Reassign', 'Cancel visit'])
      expect(screen.getByRole('button', { name: action })).toBeInTheDocument();
  });

  it('offers only "Open report" once submitted, and shows the results', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/visits/1': () => ({ body: details({
        status: 'Submitted', state: 'Submitted', startedAt: '2026-10-12T06:05:00Z', submittedAt: '2026-10-12T06:30:00Z',
        employeeNotes: 'Store manager will reorder.',
        productChecks: [
          { productId: 1, sku: 'SKU-WATER', productName: 'Mineral Water', stockStatus: 'Available', note: null, checkedAt: '2026-10-12T06:10:00Z' },
          { productId: 3, sku: 'SKU-CHIPS', productName: 'Potato Chips', stockStatus: 'OutOfStock', note: 'Shelf empty', checkedAt: '2026-10-12T06:12:00Z' },
        ],
        issues: [{ id: 9, category: 'ShelfPlacement', productId: 3, productName: 'Potato Chips', description: 'Competitor took the space', createdAt: '2026-10-12T06:15:00Z' }],
      }) }),
    });
    renderApp('/visits/1');

    const checks = await screen.findByRole('table', { name: 'Product checks' });
    expect(within(checks).getByText('Out of stock')).toBeInTheDocument();
    expect(within(checks).getByText('Shelf empty')).toBeInTheDocument();
    expect(screen.getByText('Competitor took the space')).toBeInTheDocument();
    expect(screen.getByText('Store manager will reorder.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Open report' })).toHaveAttribute('href', '/reports/1');
    expect(screen.queryByRole('button', { name: 'Reschedule' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancel visit' })).not.toBeInTheDocument();
  });

  it('cancelling needs a reason, then sends it', async () => {
    let visit = details();
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/visits/1': () => ({ body: visit }),
      'POST /api/visits/1/cancel': ({ body }) => {
        visit = details({ status: 'Cancelled', state: 'Cancelled',
          cancellation: { cancelledAt: '2026-10-12T07:00:00Z', reason: (body as { reason: string }).reason, cancelledBy: person('m1', 'Operations Manager') } });
        return { body: visit };
      },
    });
    renderApp('/visits/1');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Cancel visit' }));
    const dialog = await screen.findByRole('dialog');
    await user.click(within(dialog).getByRole('button', { name: 'Cancel visit' }));
    expect(await within(dialog).findByText('A reason is required.')).toBeInTheDocument();

    await user.type(within(dialog).getByLabelText(/Reason/), 'Store closed for inventory');
    await user.click(within(dialog).getByRole('button', { name: 'Cancel visit' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(server.calls.find((c) => c.path.endsWith('/cancel'))?.body).toEqual({ reason: 'Store closed for inventory' });
    expect(await screen.findByText('“Store closed for inventory”')).toBeInTheDocument();
  });

  it("if the employee started the visit meanwhile, the server's 409 is shown in the dialog", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/visits/1': () => ({ body: details() }),
      'POST /api/visits/1/reschedule': () => ({ status: 409, body: { title: 'Invalid visit status.', detail: 'Cannot reschedule a visit that is InProgress.' } }),
    });
    renderApp('/visits/1');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Reschedule' }));
    const dialog = await screen.findByRole('dialog');
    await user.click(within(dialog).getByRole('button', { name: 'Reschedule' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Cannot reschedule a visit that is InProgress.');
  });
});
