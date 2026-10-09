import { afterEach, describe, expect, it, vi } from 'vitest';
import { api, ApiError, CSRF_HEADER, onUnauthorized, toQueryString } from './client';
import { fakeApi } from '../test/utils';

describe('api client', () => {
  afterEach(() => onUnauthorized(null));

  it('sends GETs without the CSRF header and parses JSON', async () => {
    const server = fakeApi({ 'GET /api/stores': () => ({ body: { items: [], totalCount: 0 } }) });

    const result = await api<{ totalCount: number }>('/api/stores', { query: { search: 'abc', city: '', page: 1 } });

    expect(result.totalCount).toBe(0);
    expect(server.calls[0].path).toBe('/api/stores?search=abc&page=1'); // empty values dropped
    expect(server.calls[0].headers.has(CSRF_HEADER)).toBe(false);
  });

  it('adds the CSRF header and a JSON body to state-changing requests', async () => {
    const server = fakeApi({ 'POST /api/stores': () => ({ status: 201, body: { id: 7 } }) });

    await api('/api/stores', { method: 'POST', body: { name: 'ABC Supermarket' } });

    const call = server.calls[0];
    expect(call.headers.get(CSRF_HEADER)).toBe('web');
    expect(call.headers.get('Content-Type')).toBe('application/json');
    expect(call.body).toEqual({ name: 'ABC Supermarket' });
  });

  it('turns Problem Details into an ApiError with field errors and itemised details', async () => {
    fakeApi({
      'POST /api/my/visits/1/submit': () => ({
        status: 400,
        body: { title: 'Business rule violated.', detail: 'The visit cannot be submitted yet.', details: ['Chips: stock status not recorded.'] },
      }),
      'POST /api/employees': () => ({
        status: 400,
        body: { title: 'One or more validation errors occurred.', errors: { Password: ['Passwords must have at least one digit.'] } },
      }),
    });

    const submit = await api('/api/my/visits/1/submit', { method: 'POST' }).catch((e: unknown) => e);
    const create = await api('/api/employees', { method: 'POST', body: {} }).catch((e: unknown) => e);

    expect(submit).toBeInstanceOf(ApiError);
    expect((submit as ApiError).status).toBe(400);
    expect((submit as ApiError).message).toBe('The visit cannot be submitted yet.');
    expect((submit as ApiError).details).toEqual(['Chips: stock status not recorded.']);
    expect((create as ApiError).fieldErrors).toEqual({ Password: ['Passwords must have at least one digit.'] });
  });

  it('returns undefined for 204 No Content', async () => {
    fakeApi({ 'POST /api/auth/logout': () => ({ status: 204 }) });
    await expect(api('/api/auth/logout', { method: 'POST' })).resolves.toBeUndefined();
  });

  it('reports a network failure as ApiError with status 0', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')));

    const error = await api('/api/stores').catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(0);
    expect((error as ApiError).title).toBe('Cannot reach the server.');
  });

  it('signals an expired session on 401, except for the auth endpoints themselves', async () => {
    fakeApi({
      'GET /api/stores': () => ({ status: 401, body: { title: 'Unauthorized' } }),
      'POST /api/auth/login': () => ({ status: 401, body: { title: 'Invalid email or password.' } }),
    });
    const handler = vi.fn();
    onUnauthorized(handler);

    await api('/api/auth/login', { method: 'POST', body: {} }).catch(() => {});
    expect(handler).not.toHaveBeenCalled();

    await api('/api/stores').catch(() => {});
    expect(handler).toHaveBeenCalledOnce();
  });

  it('builds query strings safely', () => {
    expect(toQueryString({ search: '50% & more', page: 2, isActive: false, x: undefined })).toBe('?search=50%25+%26+more&page=2&isActive=false');
    expect(toQueryString({})).toBe('');
  });
});
