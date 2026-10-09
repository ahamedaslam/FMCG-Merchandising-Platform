import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ahmed, fakeApi, manager, renderApp, signedInAs } from '../test/utils';

const navLinks = async () =>
  within(await screen.findByRole('navigation', { name: 'Main navigation' })).getAllByRole('link').map((a) => a.textContent);

describe('role-specific navigation', () => {
  it('shows managers the management screens only', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager) });
    renderApp('/dashboard');

    expect(await navLinks()).toEqual(['Dashboard', 'Visits', 'Reports', 'Stores', 'Products', 'Employees']);
    expect(screen.getByText('Operations Manager')).toBeInTheDocument();
  });

  it('shows field employees only their visits', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(ahmed) });
    renderApp('/my/visits');

    expect(await navLinks()).toEqual(['My visits']);
  });

  it('sends an employee who opens a manager page to their own home', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(ahmed) });
    const { router } = renderApp('/stores');

    await waitFor(() => expect(router.state.location.pathname).toBe('/my/visits'));
  });

  it('sends a manager who opens an employee page to the dashboard', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager) });
    const { router } = renderApp('/my/visits');

    await waitFor(() => expect(router.state.location.pathname).toBe('/dashboard'));
  });

  it('sends anonymous visitors to the login page', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(null) });
    const { router } = renderApp('/dashboard');

    await waitFor(() => expect(router.state.location.pathname).toBe('/login'));
  });

  it('"/" opens the home page for the role', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager) });
    const { router } = renderApp('/');

    await waitFor(() => expect(router.state.location.pathname).toBe('/dashboard'));
  });

  it('signing out calls the API, forgets the user and returns to login', async () => {
    const server = fakeApi({
      'GET /api/auth/me': signedInAs(manager),
      'POST /api/auth/logout': () => ({ status: 204 }),
    });
    const { router, queryClient } = renderApp('/dashboard');

    await userEvent.setup().click(await screen.findByRole('button', { name: 'Sign out' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/login'));
    expect(server.calls.some((c) => c.method === 'POST' && c.path === '/api/auth/logout')).toBe(true);
    expect(queryClient.getQueryData(['auth', 'me'])).toBeNull();
  });

  it('a server failure while checking the session shows an error, not a blank page', async () => {
    fakeApi({ 'GET /api/auth/me': () => ({ status: 500, body: { title: 'An unexpected error occurred.', traceId: 'abc-123' } }) });
    renderApp('/dashboard');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('An unexpected error occurred.');
    expect(alert).toHaveTextContent('abc-123');
  });

  it('shows a not-found page for unknown addresses', async () => {
    fakeApi({ 'GET /api/auth/me': signedInAs(manager) });
    renderApp('/no-such-page');

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument();
  });
});
