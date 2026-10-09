import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import type { VisitDetails } from '../visits/types';
import type { ReportSummary } from './api';

const paged = <T,>(items: T[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
const person = (id: string, fullName: string) => ({ id, fullName, email: `${id}@x.test`, phoneNumber: null });

const summary = (over: Partial<ReportSummary> = {}): ReportSummary => ({
  visitId: 7, plannedDate: '2026-10-12', startedAt: '2026-10-12T06:05:00Z', submittedAt: '2026-10-12T06:40:00Z',
  storeId: 1, storeName: 'ABC Supermarket', storeCity: 'Riyadh', employeeId: 'a1', employeeName: 'Ahmed Al-Harbi',
  productCount: 3, lowStockCount: 1, outOfStockCount: 1, issueCount: 1, ...over,
});

const report: VisitDetails = {
  id: 7, plannedDate: '2026-10-12', status: 'Submitted', state: 'Submitted', instructions: 'Check the beverage aisle.',
  employeeNotes: 'Store manager will reorder chips.',
  store: { id: 1, name: 'ABC Supermarket', address: 'King Fahd Rd', city: 'Riyadh', contactName: null, contactPhone: null, isActive: true },
  employee: person('a1', 'Ahmed Al-Harbi'), startedAt: '2026-10-12T06:05:00Z', submittedAt: '2026-10-12T06:40:00Z', cancellation: null,
  createdBy: person('m1', 'Operations Manager'), createdAt: '2026-10-09T10:00:00Z', updatedAt: '2026-10-12T06:40:00Z',
  productChecks: [
    { productId: 1, sku: 'SKU-WATER', productName: 'Mineral Water', stockStatus: 'Available', note: null, checkedAt: '2026-10-12T06:10:00Z' },
    { productId: 2, sku: 'SKU-JUICE', productName: 'Orange Juice', stockStatus: 'LowStock', note: 'Two units left', checkedAt: '2026-10-12T06:12:00Z' },
    { productId: 3, sku: 'SKU-CHIPS', productName: 'Potato Chips', stockStatus: 'OutOfStock', note: 'Shelf empty', checkedAt: '2026-10-12T06:15:00Z' },
  ],
  issues: [{ id: 1, category: 'ShelfPlacement', productId: 2, productName: 'Orange Juice', description: 'Placed on the bottom shelf', createdAt: '2026-10-12T06:20:00Z' }],
};

describe('ReportsPage', () => {
  it('lists submitted reports with their findings and filters by out-of-stock', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/reports': ({ url }) => ({
        body: paged(url.searchParams.get('hasOutOfStock') === 'true'
          ? [summary()]
          : [summary(), summary({ visitId: 8, storeName: 'Corner Market', lowStockCount: 0, outOfStockCount: 0, issueCount: 0 })]),
      }),
      'GET /api/employees': () => ({ body: paged([]) }),
      'GET /api/stores': () => ({ body: paged([]) }),
    });
    renderApp('/reports');
    const user = userEvent.setup();

    const table = await screen.findByRole('table', { name: 'Reports' });
    expect(within(table).getByText('1 out of stock')).toBeInTheDocument();
    expect(within(table).getByText('All 3 available')).toBeInTheDocument();
    expect(within(table).getByRole('link', { name: 'ABC Supermarket' })).toHaveAttribute('href', '/reports/7');

    await user.click(screen.getByRole('checkbox', { name: 'Has out of stock' }));
    await waitFor(() => expect(within(screen.getByRole('table', { name: 'Reports' })).queryByText('Corner Market')).not.toBeInTheDocument());
    expect(server.calls.some((c) => c.path.startsWith('/api/reports?') && c.path.includes('hasOutOfStock=true'))).toBe(true);
  });

  it('explains when there are no reports yet', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/reports': () => ({ body: paged([]) }),
    });
    renderApp('/reports');
    expect(await screen.findByText('No reports yet')).toBeInTheDocument();
  });
});

describe('ReportDetailPage', () => {
  it('shows the full read-only report: times, every product result, issues and observations', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/reports/7': () => ({ body: report }) });
    renderApp('/reports/7');

    expect(await screen.findByRole('heading', { name: /ABC Supermarket/ })).toBeInTheDocument();
    expect(screen.getByText(/3 products checked: 1 out of stock, 1 low stock, 1 issue\./)).toBeInTheDocument();
    const checks = screen.getByRole('table', { name: 'Product checks' });
    expect(within(checks).getByText('Shelf empty')).toBeInTheDocument();
    expect(within(checks).getByText('Two units left')).toBeInTheDocument();
    expect(screen.getByText('Placed on the bottom shelf')).toBeInTheDocument();
    expect(screen.getByText('Store manager will reorder chips.')).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('Submitted report');
    // Nothing on a report can be edited.
    expect(screen.queryByRole('button', { name: /reschedule|reassign|cancel|submit|remove/i })).not.toBeInTheDocument();
  });

  it('shows the server’s 404 for a visit that is not a submitted report', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/reports/9': () => ({ status: 404, body: { title: 'Not found', status: 404, detail: 'Report for visit 9 was not found. Only submitted visits have reports.' } }),
    });
    renderApp('/reports/9');
    expect(await screen.findByText('Report for visit 9 was not found. Only submitted visits have reports.')).toBeInTheDocument();
  });
});
