import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import type { Store } from './api';

const abc: Store = {
  id: 1, name: 'ABC Supermarket', address: 'King Fahd Rd, Al Olaya', city: 'Riyadh',
  contactName: 'Store Supervisor', contactPhone: '+966 11 000 0000', isActive: true,
  createdAt: '2026-10-09T12:00:00Z', updatedAt: '2026-10-09T12:00:00Z',
};
const page = (items: Store[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: items.length ? 1 : 0 });

describe('StoresPage', () => {
  it('lists stores from the API', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/stores': () => ({ body: page([abc]) }) });
    renderApp('/stores');

    const row = (await screen.findByText('ABC Supermarket')).closest('tr')!;
    expect(within(row).getByText('Riyadh')).toBeInTheDocument();
    expect(within(row).getByText('Active')).toBeInTheDocument();
    expect(screen.getByText('Showing 1–1 of 1')).toBeInTheDocument();
  });

  it('sends the search to the API and keeps it in the URL', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/stores': ({ url }) => ({ body: page(url.searchParams.get('search') === 'abc' ? [abc] : []) }),
    });
    const { router } = renderApp('/stores');
    await screen.findByText('No stores yet');

    await userEvent.setup().type(screen.getByLabelText('Search'), 'abc');

    expect(await screen.findByText('ABC Supermarket')).toBeInTheDocument();
    expect(server.calls.some((c) => c.path.startsWith('/api/stores?') && c.path.includes('search=abc'))).toBe(true);
    await waitFor(() => expect(router.state.location.search).toBe('?search=abc'));
  });

  it('validates the form before sending and creates a store with trimmed values', async () => {
    let stores: Store[] = [];
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/stores': () => ({ body: page(stores) }),
      'POST /api/stores': ({ body }) => {
        stores = [{ ...abc, ...(body as object), id: 2 }];
        return { status: 201, body: stores[0] };
      },
    });
    renderApp('/stores');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'New store' }));
    const dialog = await screen.findByRole('dialog');

    await user.type(within(dialog).getByLabelText('Contact phone'), 'call me');
    await user.click(within(dialog).getByRole('button', { name: 'Create store' }));
    expect(await within(dialog).findByText('Store name is required.')).toBeInTheDocument();
    expect(within(dialog).getByText('Enter a valid phone number.')).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'POST')).toBe(false);

    await user.clear(within(dialog).getByLabelText('Contact phone'));
    await user.type(within(dialog).getByLabelText(/Store name/), '  Riyadh Mart  ');
    await user.type(within(dialog).getByLabelText(/Address/), 'Tahlia St');
    await user.type(within(dialog).getByLabelText(/City/), 'Riyadh');
    await user.click(within(dialog).getByRole('button', { name: 'Create store' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(server.calls.find((c) => c.method === 'POST')?.body).toEqual({
      name: 'Riyadh Mart', address: 'Tahlia St', city: 'Riyadh', contactName: null, contactPhone: null,
    });
    expect(await screen.findByText('Riyadh Mart')).toBeInTheDocument(); // list refetched after the change
  });

  it("keeps the form open and shows the server's reason when the store already exists", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/stores': () => ({ body: page([abc]) }),
      'POST /api/stores': () => ({
        status: 409, body: { title: 'Conflict.', detail: "Store 1 'ABC Supermarket' already exists at this address in Riyadh." },
      }),
    });
    renderApp('/stores');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'New store' }));
    const dialog = await screen.findByRole('dialog');

    await user.type(within(dialog).getByLabelText(/Store name/), 'abc supermarket');
    await user.type(within(dialog).getByLabelText(/Address/), 'King Fahd Rd, Al Olaya');
    await user.type(within(dialog).getByLabelText(/City/), 'Riyadh');
    await user.click(within(dialog).getByRole('button', { name: 'Create store' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent("Store 1 'ABC Supermarket' already exists");
    expect(screen.getByRole('dialog')).toBeInTheDocument();
  });

  it('asks before deactivating and warns about open visits', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/stores': () => ({ body: page([abc]) }),
      'POST /api/stores/1/deactivate': () => ({ body: { store: { ...abc, isActive: false }, openVisitCount: 2 } }),
    });
    renderApp('/stores');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Actions for ABC Supermarket' }));
    await user.click(await screen.findByRole('menuitem', { name: 'Deactivate' }));
    expect(await screen.findByText('Deactivate ABC Supermarket?')).toBeInTheDocument();
    expect(server.calls.some((c) => c.path.endsWith('/deactivate'))).toBe(false); // nothing until confirmed

    await user.click(screen.getByRole('button', { name: 'Deactivate' }));

    expect(await screen.findByText(/2 open visit\(s\) are still assigned/)).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'POST' && c.path === '/api/stores/1/deactivate')).toBe(true);
  });

  it('shows an error state with retry when the list fails', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/stores': () => ({ status: 500, body: { title: 'An unexpected error occurred.', traceId: 't-1' } }),
    });
    renderApp('/stores');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('An unexpected error occurred.');
    expect(within(alert).getByRole('button', { name: 'Try again' })).toBeInTheDocument();
  });
});
