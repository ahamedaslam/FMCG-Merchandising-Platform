import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeApi, manager, renderApp, signedInAs } from '../../test/utils';
import type { Employee } from './api';

const ahmed: Employee = {
  id: 'a1', fullName: 'Ahmed Al-Harbi', email: 'ahmed@fieldops.local', phoneNumber: '+966 55 123 4567', isActive: true,
  createdAt: '2026-10-09T12:00:00Z', updatedAt: '2026-10-09T12:00:00Z',
};
const page = (items: Employee[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

async function openRegister() {
  const user = userEvent.setup();
  await user.click(await screen.findByRole('button', { name: 'Register employee' }));
  const dialog = await screen.findByRole('dialog');
  const fill = async (name: string, email: string, password: string) => {
    await user.type(within(dialog).getByLabelText(/Full name/), name);
    await user.type(within(dialog).getByLabelText(/^Email/), email);
    await user.type(within(dialog).getByLabelText(/Initial password/), password);
    await user.click(within(dialog).getByRole('button', { name: 'Register employee' }));
  };
  return { user, dialog, fill };
}

describe('EmployeesPage', () => {
  it('explains the password policy before submitting', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(manager), 'GET /api/employees': () => ({ body: page([]) }) });
    renderApp('/employees');
    const { dialog, fill } = await openRegister();

    await fill('Ahmed', 'ahmed@fieldops.local', 'short');

    expect(await within(dialog).findByText('At least 8 characters.')).toBeInTheDocument();
    expect(server.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it("puts the server's password-policy message on the password field", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/employees': () => ({ body: page([]) }),
      'POST /api/employees': () => ({
        status: 400, body: { title: 'One or more validation errors occurred.', errors: { Password: ['Passwords must have at least one non alphanumeric character.'] } },
      }),
    });
    renderApp('/employees');
    const { dialog, fill } = await openRegister();

    await fill('Ahmed', 'ahmed@fieldops.local', 'Ahmed2026x');

    const password = within(dialog).getByLabelText(/Initial password/);
    await waitFor(() => expect(password).toHaveAccessibleDescription(/non alphanumeric/));
    expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument(); // shown on the field, not twice
  });

  it('shows a duplicate email as a form error and keeps the dialog open', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/employees': () => ({ body: page([ahmed]) }),
      'POST /api/employees': () => ({ status: 409, body: { title: 'Conflict.', detail: 'An account with this email already exists.' } }),
    });
    renderApp('/employees');
    const { dialog, fill } = await openRegister();

    await fill('Ahmed Two', 'AHMED@fieldops.local', 'Ahmed#2026');

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('An account with this email already exists.');
  });

  it('registers an employee with the chosen password', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/employees': () => ({ body: page([]) }),
      'POST /api/employees': ({ body }) => ({ status: 201, body: { ...ahmed, ...(body as object) } }),
    });
    renderApp('/employees');
    const { fill } = await openRegister();

    await fill(' Ahmed Al-Harbi ', 'ahmed@fieldops.local', 'Ahmed#2026');

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(server.calls.find((c) => c.method === 'POST')?.body).toEqual({
      fullName: 'Ahmed Al-Harbi', email: 'ahmed@fieldops.local', phoneNumber: null, password: 'Ahmed#2026',
    });
    expect(await screen.findByText(/registered\. They can sign in now/)).toBeInTheDocument();
  });

  it('resets a password from the actions menu', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/employees': () => ({ body: page([ahmed]) }),
      'POST /api/employees/a1/reset-password': () => ({ status: 204 }),
    });
    renderApp('/employees');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Actions for Ahmed Al-Harbi' }));
    await user.click(await screen.findByRole('menuitem', { name: 'Reset password' }));
    const dialog = await screen.findByRole('dialog');
    await user.type(within(dialog).getByLabelText(/New password/), 'NewPass#2026');
    await user.click(within(dialog).getByRole('button', { name: 'Set password' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(server.calls.find((c) => c.path.endsWith('/reset-password'))?.body).toEqual({ newPassword: 'NewPass#2026' });
  });

  it('detail page shows the workload and links to their visits', async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'GET /api/employees/a1': () => ({ body: { employee: ahmed, openVisitCount: 2, submittedVisitCount: 7 } }),
    });
    renderApp('/employees/a1');

    expect(await screen.findByRole('heading', { name: 'Ahmed Al-Harbi' })).toBeInTheDocument();
    expect(screen.getByText('Open visits').parentElement).toHaveTextContent('2');
    expect(screen.getByText('Submitted visits').parentElement).toHaveTextContent('7');
    expect(screen.getByRole('link', { name: /View Ahmed's visits/ })).toHaveAttribute('href', '/visits?employeeId=a1');
  });
});
