import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ahmed, fakeApi, manager, renderApp, signedInAs } from '../../test/utils';

describe('LoginPage', () => {
  it('validates on the client before calling the server', async () => {
    const server = fakeApi({ 'GET /api/auth/me': signedInAs(null) });
    renderApp('/login');
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Sign in' }));

    expect(await screen.findByText('Enter your email.')).toBeInTheDocument();
    expect(screen.getByText('Enter your password.')).toBeInTheDocument();

    await user.type(screen.getByLabelText('Email'), 'not-an-email');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));
    expect(await screen.findByText('Enter a valid email address.')).toBeInTheDocument();

    expect(server.calls.filter((c) => c.path === '/api/auth/login')).toHaveLength(0);
  });

  it('signs a manager in and opens the dashboard', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(null),
      'POST /api/auth/login': () => ({ body: manager }),
    });
    const { router } = renderApp('/login');
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText('Email'), '  manager@fieldops.local ');
    await user.type(screen.getByLabelText('Password'), 'Manager#2026');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/dashboard'));
    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument();
    expect(server.calls.find((c) => c.path === '/api/auth/login')?.body)
      .toEqual({ email: 'manager@fieldops.local', password: 'Manager#2026' }); // email trimmed
  });

  it('sends a field employee to My visits', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(null), 'POST /api/auth/login': () => ({ body: ahmed }) });
    const { router } = renderApp('/login');
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText('Email'), ahmed.email);
    await user.type(screen.getByLabelText('Password'), 'Ahmed#2026');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/my/visits'));
  });

  it("shows the server's message for wrong credentials and stays on the login page", async () => {
    fakeApi({
      'GET /api/auth/me': signedInAs(null),
      'POST /api/auth/login': () => ({ status: 401, body: { title: 'Invalid email or password.', status: 401 } }),
    });
    const { router } = renderApp('/login');
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText('Email'), 'manager@fieldops.local');
    await user.type(screen.getByLabelText('Password'), 'wrong');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid email or password.');
    expect(router.state.location.pathname).toBe('/login');
  });

  it('returns to the page the user originally asked for', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(null), 'POST /api/auth/login': () => ({ body: manager }) });
    const { router } = renderApp('/stores');
    const user = userEvent.setup();

    await waitFor(() => expect(router.state.location.pathname).toBe('/login'));
    await user.type(await screen.findByLabelText('Email'), manager.email);
    await user.type(screen.getByLabelText('Password'), 'Manager#2026');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/stores'));
  });

  describe('one-click demo', () => {
    const demoOn = { 'GET /api/demo': () => ({ body: { enabled: true } }) };

    it('is not offered when the server has the demo switched off', async () => {
      const server = fakeApi({ 'GET /api/auth/me': signedInAs(null) }); // GET /api/demo → { enabled: false }
      renderApp('/login');

      await screen.findByRole('button', { name: 'Sign in' });
      await waitFor(() => expect(server.calls.some((c) => c.path === '/api/demo')).toBe(true));
      expect(screen.queryByRole('button', { name: 'Try as Manager' })).not.toBeInTheDocument();
      expect(screen.queryByRole('button', { name: 'Try as Field employee' })).not.toBeInTheDocument();
    });

    it('Try as Manager signs in without a password and opens the dashboard', async () => {
      const server = fakeApi({
        'GET /api/auth/me': signedInAs(null),
        ...demoOn,
        'POST /api/demo/sign-in': () => ({ body: { ...manager, email: 'demo.manager@example.com', fullName: 'Demo Manager' } }),
      });
      const { router } = renderApp('/login');

      expect(await screen.findByText(/reset every day/)).toBeInTheDocument();
      await userEvent.setup().click(await screen.findByRole('button', { name: 'Try as Manager' }));

      await waitFor(() => expect(router.state.location.pathname).toBe('/dashboard'));
      const call = server.calls.find((c) => c.path === '/api/demo/sign-in');
      expect(call?.body).toEqual({ role: 'Manager' });
      expect(call?.headers.get('X-FieldOps-Client')).toBeTruthy(); // CSRF header, like every unsafe request
      expect(server.calls.filter((c) => c.path === '/api/auth/login')).toHaveLength(0);
    });

    it('Try as Field employee opens My visits', async () => {
      const server = fakeApi({
        'GET /api/auth/me': signedInAs(null),
        ...demoOn,
        'POST /api/demo/sign-in': () => ({ body: ahmed }),
      });
      const { router } = renderApp('/login');

      await userEvent.setup().click(await screen.findByRole('button', { name: 'Try as Field employee' }));

      await waitFor(() => expect(router.state.location.pathname).toBe('/my/visits'));
      expect(server.calls.find((c) => c.path === '/api/demo/sign-in')?.body).toEqual({ role: 'Employee' });
    });

    it("shows the server's message when the demo sign-in fails", async () => {
      fakeApi({
        'GET /api/auth/me': signedInAs(null),
        ...demoOn,
        'POST /api/demo/sign-in': () => ({
          status: 404, body: { title: 'Not found.', detail: 'The demo is not available on this server.', status: 404 },
        }),
      });
      const { router } = renderApp('/login');

      await userEvent.setup().click(await screen.findByRole('button', { name: 'Try as Manager' }));

      expect(await screen.findByRole('alert')).toHaveTextContent('The demo is not available on this server.');
      expect(router.state.location.pathname).toBe('/login');
    });
  });
});
