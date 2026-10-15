import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import { workbook } from '../../test/xlsx';
import type { ProductImport } from './api';

const page = (items: ProductImport[]) => ({ items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1 });
const lastImport: ProductImport = {
  id: 7, fileName: 'products.xlsx', rowCount: 2, importedAt: '2026-10-12T09:30:00Z',
  importedById: manager.id, importedByName: manager.fullName,
};

async function pickFile(data: Parameters<typeof workbook>[0]) {
  const user = userEvent.setup();
  await user.upload(await screen.findByLabelText('Excel file'), await workbook(data));
  return user;
}

describe('ProductImportPage', () => {
  it('opens from the products list', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } }),
      'GET /api/products/imports': () => ({ body: page([]) }),
    });
    const { router } = renderApp('/products');
    await userEvent.setup().click(await screen.findByRole('link', { name: 'Import from Excel' }));
    expect(router.state.location.pathname).toBe('/products/import');
    expect(await screen.findByText('No imports yet')).toBeInTheDocument();
  });

  it('opens from the New product dialog, closing the dialog', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products': () => ({ body: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } }),
      'GET /api/products/imports': () => ({ body: page([]) }),
    });
    const { router } = renderApp('/products');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'New product' }));
    await user.click(within(await screen.findByRole('dialog')).getByRole('link', { name: 'Import from Excel' }));

    expect(router.state.location.pathname).toBe('/products/import');
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('shows the preview and blocks Import while rows have problems', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/products/imports': () => ({ body: page([]) }) });
    renderApp('/products/import');
    await pickFile([['Sku', 'Name'], ['A-1', 'Apple Juice'], ['a-1', 'Same SKU'], ['B 2', '']]);

    const table = await screen.findByRole('table', { name: 'Rows to import' });
    expect(screen.getByText('3 rows, 2 with problems')).toBeInTheDocument();
    expect(within(table).getByText(/first at row 2/)).toBeInTheDocument();
    expect(within(table).getByText('Product name is required.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Import 3 products' })).toBeDisabled();
    expect(server.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('sends the rows as JSON and refreshes the history after a successful import', async () => {
    let history: ProductImport[] = [];
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products/imports': () => ({ body: page(history) }),
      'POST /api/products/import': () => {
        history = [lastImport];
        return { body: { created: 2, importId: 7 } };
      },
    });
    renderApp('/products/import');
    expect(await screen.findByText('No imports yet')).toBeInTheDocument();
    const user = await pickFile([['Sku', 'Name', 'Brand', 'Category'], [10023, 'Dates 500g', null, 'Food'], ['juice-1l', 'Orange Juice 1L', 'Sunvale', null]]);

    await user.click(await screen.findByRole('button', { name: 'Import 2 products' }));

    expect(await screen.findByText('2 products imported.')).toBeInTheDocument();
    expect(server.calls.find((c) => c.method === 'POST')?.body).toEqual({
      fileName: 'products.xlsx',
      rows: [
        { sku: '10023', name: 'Dates 500g', brand: null, category: 'Food' },
        { sku: 'juice-1l', name: 'Orange Juice 1L', brand: 'Sunvale', category: null },
      ],
    });
    const historyTable = await screen.findByRole('table', { name: 'Import history' });
    expect(within(historyTable).getByText('products.xlsx')).toBeInTheDocument();
    expect(within(historyTable).getByRole('link', { name: 'View products from products.xlsx' })).toHaveAttribute('href', '/products?import=7');
    expect(screen.queryByRole('table', { name: 'Rows to import' })).not.toBeInTheDocument();
  });

  it("shows the server's 400 on the right Excel row and saves nothing", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/products/imports': () => ({ body: page([]) }),
      'POST /api/products/import': () => ({
        status: 400,
        body: { title: 'One or more validation errors occurred.', status: 400, errors: { 'Rows[1].Sku': ["A product with SKU 'B-2' already exists."] } },
      }),
    });
    renderApp('/products/import');
    const user = await pickFile([['Sku', 'Name'], ['A-1', 'Apple Juice'], ['B-2', 'Banana Milk']]);
    await user.click(await screen.findByRole('button', { name: 'Import 2 products' }));

    expect(await screen.findByText('Nothing was imported')).toBeInTheDocument();
    // Rows[1] = the second product = Excel row 3.
    const row = screen.getByRole('row', { name: /^3 B-2/ });
    expect(within(row).getByText("A product with SKU 'B-2' already exists.")).toBeInTheDocument();
    expect(screen.getByText('2 rows, 1 with problems')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Import 2 products' })).toBeDisabled();

    // Picking the fixed file again clears the old server errors.
    await user.upload(screen.getByLabelText('Excel file'), await workbook([['Sku', 'Name'], ['A-1', 'Apple Juice'], ['C-3', 'Banana Milk']]));
    await waitFor(() => expect(screen.queryByText('Nothing was imported')).not.toBeInTheDocument());
    expect(await screen.findByText('2 rows, 0 with problems')).toBeInTheDocument();
  });
});
