import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import type { Product } from './api';

const chips: Product = {
  id: 3, sku: 'SKU-CHIPS-150', name: 'Potato Chips 150g', brand: 'Crunchy', category: 'Snacks', isActive: true,
  createdAt: '2026-10-09T12:00:00Z', updatedAt: '2026-10-09T12:00:00Z',
};
const page = (items: Product[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

describe('ProductsPage', () => {
  it('rejects an invalid SKU before calling the server', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/products': () => ({ body: page([]) }) });
    renderApp('/products');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'New product' }));
    const dialog = await screen.findByRole('dialog');

    await user.type(within(dialog).getByLabelText(/SKU/), 'SKU WITH SPACES');
    await user.type(within(dialog).getByLabelText(/Product name/), 'Water');
    await user.click(within(dialog).getByRole('button', { name: 'Create product' }));

    expect(await within(dialog).findByText(/SKU may contain letters, digits/)).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('edits a product without ever sending the SKU', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: page([chips]) }),
      'PUT /api/products/3': ({ body }) => ({ body: { ...chips, ...(body as object) } }),
    });
    renderApp('/products');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Actions for Potato Chips 150g' }));
    await user.click(await screen.findByRole('menuitem', { name: 'Edit' }));
    const dialog = await screen.findByRole('dialog');

    expect(within(dialog).getByLabelText(/SKU/)).toHaveAttribute('readonly');
    const name = within(dialog).getByLabelText(/Product name/);
    await user.clear(name);
    await user.type(name, 'Potato Chips 150g (Salted)');
    await user.click(within(dialog).getByRole('button', { name: 'Save changes' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(server.calls.find((c) => c.method === 'PUT')?.body).toEqual({
      name: 'Potato Chips 150g (Salted)', brand: 'Crunchy', category: 'Snacks',
    });
  });
});
