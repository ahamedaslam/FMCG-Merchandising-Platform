import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import type { Product, ProductImport } from './api';

const chips: Product = {
  id: 3, sku: 'SKU-CHIPS-150', name: 'Potato Chips 150g', brand: 'Crunchy', category: 'Snacks', isActive: true,
  createdAt: '2026-10-09T12:00:00Z', updatedAt: '2026-10-09T12:00:00Z', importId: null, importFileName: null, imageUrl: null,
};
const dates: Product = {
  ...chips, id: 4, sku: 'DATES-500', name: 'Sukkari Dates 500g', importId: 7, importFileName: 'october.xlsx',
};
const october: ProductImport = {
  id: 7, fileName: 'october.xlsx', rowCount: 1, importedAt: '2026-10-12T09:30:00Z', importedById: manager.id, importedByName: manager.fullName,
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

  it('marks imported products and links them to their import', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/products': () => ({ body: page([chips, dates]) }) });
    renderApp('/products');

    const badge = await screen.findByRole('link', { name: 'Imported from october.xlsx' });
    expect(badge).toHaveAttribute('href', '/products?import=7');
    expect(within(screen.getByRole('row', { name: /Sukkari Dates/ })).getByText('Imported')).toBeInTheDocument();
    expect(within(screen.getByRole('row', { name: /Potato Chips/ })).queryByText('Imported')).not.toBeInTheDocument();
  });

  it('?import=7 lists only that import, and "Show all products" clears it', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': ({ url }) => ({ body: page(url.searchParams.get('importId') === '7' ? [dates] : [chips, dates]) }),
      'GET /api/products/imports/7': () => ({ body: october }),
    });
    const { router } = renderApp('/products?import=7');

    expect(await screen.findByText('october.xlsx')).toBeInTheDocument();
    expect(screen.getByText(/Showing only the products created by the import of/)).toBeInTheDocument();
    expect(server.calls.some((c) => c.path.startsWith('/api/products?') && c.path.includes('importId=7'))).toBe(true);

    await userEvent.setup().click(screen.getByRole('button', { name: 'Show all products' }));
    await waitFor(() => expect(router.state.location.search).toBe(''));
    expect(await screen.findByText('Potato Chips 150g')).toBeInTheDocument();
    expect(screen.queryByText(/Showing only the products/)).not.toBeInTheDocument();
  });

  it('explains an import made before products were linked (no products, file name from the history)', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: page([]) }),
      'GET /api/products/imports/2': () => ({ body: { ...october, id: 2, fileName: 'old.xlsx' } }),
    });
    renderApp('/products?import=2');

    expect(await screen.findByText('No linked products for this import')).toBeInTheDocument();
    expect(await screen.findByText('old.xlsx')).toBeInTheDocument();
  });

  it('says so when the import does not exist', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: page([]) }),
      'GET /api/products/imports/99': () => ({ status: 404, body: { title: 'Not Found', status: 404 } }),
    });
    renderApp('/products?import=99');

    expect(await screen.findByText('Import #99 was not found.')).toBeInTheDocument();
    expect(screen.getByText('No products match these filters')).toBeInTheDocument();
  });

  it('creates a product, then uploads its image as multipart form data', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: page([]) }),
      'POST /api/products': () => ({ status: 201, body: { ...chips, id: 9, sku: 'WATER-1', name: 'Water' } }),
      'PUT /api/products/9/image': () => ({ body: { ...chips, id: 9, imageUrl: '/api/products/9/image?v=abc' } }),
    });
    renderApp('/products');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'New product' }));
    const dialog = await screen.findByRole('dialog');
    await user.type(within(dialog).getByLabelText(/SKU/), 'water-1');
    await user.type(within(dialog).getByLabelText(/Product name/), 'Water');
    await user.upload(within(dialog).getByLabelText('Product image file'), new File(['png'], 'water.png', { type: 'image/png' }));
    expect(within(dialog).getByRole('img', { name: 'Product image preview' })).toHaveAttribute('src', 'blob:test/water.png');

    await user.click(within(dialog).getByRole('button', { name: 'Create product' }));

    expect(await screen.findByText('Water (WATER-1) created.')).toBeInTheDocument();
    const upload = server.calls.find((c) => c.method === 'PUT');
    expect(upload?.path).toBe('/api/products/9/image');
    expect(upload?.headers.get('Content-Type')).toBeNull(); // the browser adds multipart/form-data with its boundary
    expect(upload?.headers.get('X-FieldOps-Client')).toBe('web');
  });

  it('refuses a non-image file before anything is sent', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/products': () => ({ body: page([]) }) });
    renderApp('/products');
    const user = userEvent.setup({ applyAccept: false });
    await user.click(await screen.findByRole('button', { name: 'New product' }));
    const dialog = await screen.findByRole('dialog');

    await user.upload(within(dialog).getByLabelText('Product image file'), new File(['%PDF'], 'menu.pdf', { type: 'application/pdf' }));

    expect(within(dialog).getByText('Choose a JPG, PNG or WebP image.')).toBeInTheDocument();
    expect(within(dialog).getByLabelText('No image')).toBeInTheDocument();
  });

  it('shows thumbnails, and a placeholder for products without an image', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: page([{ ...chips, imageUrl: '/api/products/3/image?v=abc' }, dates]) }),
    });
    renderApp('/products');

    expect(await screen.findByRole('img', { name: 'Potato Chips 150g' })).toHaveAttribute('src', '/api/products/3/image?v=abc');
    expect(within(screen.getByRole('row', { name: /Sukkari Dates/ })).getByLabelText('No image')).toBeInTheDocument();
  });

  it('removes the image of an existing product when saving', async () => {
    const withImage = { ...chips, imageUrl: '/api/products/3/image?v=abc' };
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: page([withImage]) }),
      'PUT /api/products/3': () => ({ body: withImage }),
      'DELETE /api/products/3/image': () => ({ body: chips }),
    });
    renderApp('/products');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'Actions for Potato Chips 150g' }));
    await user.click(await screen.findByRole('menuitem', { name: 'Edit' }));
    const dialog = await screen.findByRole('dialog');

    await user.click(within(dialog).getByRole('button', { name: 'Remove image' }));
    expect(within(dialog).getByText('The image will be removed when you save.')).toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Save changes' }));

    expect(await screen.findByText('Product updated.')).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'DELETE' && c.path === '/api/products/3/image')).toBe(true);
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
