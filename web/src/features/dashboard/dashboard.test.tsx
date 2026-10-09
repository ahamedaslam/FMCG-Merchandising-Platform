import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ahmed, fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import type { Dashboard } from './api';

const paged = <T,>(items: T[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

const dashboard = (over: Partial<Dashboard> = {}): Dashboard => ({
  today: '2026-10-08', // a Thursday
  visits: { total: 6, pending: 2, inProgress: 1, overdue: 1, submitted: 2, cancelled: 1 },
  stock: { available: 4, lowStock: 1, outOfStock: 1 },
  issueCount: 1,
  issuesByCategory: [{ category: 'ShelfPlacement', count: 1 }],
  topOutOfStockProducts: [{ productId: 3, sku: 'SKU-CHIPS', name: 'Potato Chips', outOfStockCount: 1 }],
  employeeCompletion: [
    { employeeId: 'a1', employeeName: 'Ahmed Al-Harbi', dueVisits: 3, submitted: 2, overdue: 1, completionRate: 0.6667 },
    { employeeId: 'b2', employeeName: 'Sara Khan', dueVisits: 0, submitted: 0, overdue: 0, completionRate: null },
  ],
  ...over,
});

describe('DashboardPage', () => {
  it('shows server-computed figures and links each state to the matching visit list', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/dashboard': () => ({ body: dashboard() }) });
    renderApp('/dashboard');

    const states = await screen.findByRole('region', { name: 'Visits by state' });
    expect(within(states).getByText('Total visits').parentElement).toHaveTextContent('6');
    expect(within(states).getByText('33% submitted')).toBeInTheDocument();
    expect(within(states).getByRole('link', { name: 'Overdue: 1. Show these visits' })).toHaveAttribute('href', '/visits?state=Overdue');

    const shelf = screen.getByRole('region', { name: 'Shelf availability' });
    expect(within(shelf).getByText('6 product checks in submitted reports')).toBeInTheDocument();
    expect(within(shelf).getByRole('link', { name: 'Out of stock: 1. Show reports' })).toHaveAttribute('href', '/reports?hasOutOfStock=true');

    expect(within(screen.getByRole('table', { name: 'Most often out of stock' })).getByText('Potato Chips')).toBeInTheDocument();
    const completion = screen.getByRole('table', { name: 'Completion by employee' });
    expect(within(completion).getByText(/67%/)).toBeInTheDocument();
    expect(within(completion).getByText('Nothing due yet')).toBeInTheDocument();
    expect(within(completion).getByRole('link', { name: '1' })).toHaveAttribute('href', '/visits?employeeId=a1&state=Overdue');
  });

  it('computes period shortcuts from the server’s today and sends them as planned-date filters', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/dashboard': () => ({ body: dashboard() }) });
    const { router } = renderApp('/dashboard');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'This week' }));
    // 2026-10-08 is a Thursday; the week runs Sunday 4 Oct to Saturday 10 Oct.
    await waitFor(() => expect(router.state.location.search).toBe('?from=2026-10-04&to=2026-10-10'));
    await waitFor(() => expect(server.calls.some((c) => c.path === '/api/dashboard?from=2026-10-04&to=2026-10-10')).toBe(true));

    // Links carry the same filters, so the visit list shows the same visits as the card counted.
    expect(await screen.findByRole('link', { name: 'Pending: 2. Show these visits' }))
      .toHaveAttribute('href', '/visits?from=2026-10-04&to=2026-10-10&state=Pending');
  });

  it('shows an empty state when nothing matches', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/dashboard': () => ({ body: dashboard({ visits: { total: 0, pending: 0, inProgress: 0, overdue: 0, submitted: 0, cancelled: 0 } }) }),
    });
    renderApp('/dashboard?from=2030-01-01');
    expect(await screen.findByText('No visits in this selection')).toBeInTheDocument();
  });

  it('is not reachable for a field employee', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(ahmed),
      'GET /api/my/visits': () => ({ body: paged([]) }),
    });
    const { router } = renderApp('/dashboard');
    await waitFor(() => expect(router.state.location.pathname).not.toBe('/dashboard'));
    expect(server.calls.some((c) => c.path.startsWith('/api/dashboard'))).toBe(false);
  });
});
