import { render } from '@testing-library/react';
import { createMemoryRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { vi } from 'vitest';
import { AppProviders } from '../app/providers';
import { createQueryClient } from '../app/queryClient';
import { routes } from '../app/routes';
import type { CurrentUser } from '../features/auth/api';

/**
 * A fake backend for component tests: routes "METHOD /path" to a handler. Only the network is
 * faked; the real API client, query cache, router and components all run. Unhandled requests fail
 * loudly so a test can never silently pass against the wrong endpoint.
 */
export type Handler = (request: { url: URL; method: string; body: unknown; headers: Headers }) =>
  { status?: number; body?: unknown } | Promise<{ status?: number; body?: unknown }>;

export interface FakeApi {
  calls: { method: string; path: string; body: unknown; headers: Headers }[];
}

/** Requests most tests don't care about. A test's own handler for the same route wins. */
const defaultHandlers: Record<string, Handler> = {
  'GET /api/demo': () => ({ body: { enabled: false } }), // the login page asks whether to offer the demo
};

export function fakeApi(handlers: Record<string, Handler>): FakeApi {
  const calls: FakeApi['calls'] = [];
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = new URL(String(input), 'http://localhost');
    const method = init?.method ?? 'GET';
    const headers = new Headers(init?.headers);
    const body = typeof init?.body === 'string' ? JSON.parse(init.body) : undefined;
    calls.push({ method, path: url.pathname + url.search, body, headers });

    const handler = handlers[`${method} ${url.pathname}`] ?? defaultHandlers[`${method} ${url.pathname}`];
    if (!handler) throw new Error(`Unexpected request in test: ${method} ${url.pathname}`);
    const result = await handler({ url, method, body, headers });
    const status = result.status ?? 200;
    return new Response(status === 204 ? null : JSON.stringify(result.body ?? {}), {
      status,
      headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json' },
    });
  }));
  return { calls };
}

export const manager: CurrentUser = {
  id: '11111111-1111-1111-1111-111111111111', email: 'manager@fieldops.local', fullName: 'Operations Manager', role: 'Manager',
};
export const ahmed: CurrentUser = {
  id: '22222222-2222-2222-2222-222222222222', email: 'ahmed@fieldops.local', fullName: 'Ahmed Al-Harbi', role: 'Employee',
};

export const signedInAs = (user: CurrentUser | null): Handler => () =>
  user ? { body: user } : { status: 401, body: { title: 'Unauthorized', status: 401 } };

/** Mounts the real app (all routes and providers) at a URL. */
export function renderApp(path: string) {
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  const queryClient = createQueryClient();
  queryClient.setDefaultOptions({ queries: { retry: false } });
  const view = render(
    <AppProviders queryClient={queryClient} env="test">
      <RouterProvider router={router} />
    </AppProviders>,
  );
  return { ...view, router, queryClient };
}
