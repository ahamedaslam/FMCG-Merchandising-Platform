/**
 * The one place the frontend talks to the backend.
 *
 * - Sends the session cookie (same origin; JavaScript never sees it: it is HttpOnly).
 * - Adds the CSRF header to every state-changing request, as the API requires.
 * - Turns every non-2xx response into an ApiError carrying the server's Problem Details,
 *   so screens handle errors one way.
 * - Reports 401s so the app can return to the login page when a session expires.
 */

export const CSRF_HEADER = 'X-FieldOps-Client';

/** RFC 7807 Problem Details, as returned by the API for every error. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  /** Field errors from validation: { "Email": ["The Email field is not a valid e-mail address."] } */
  errors?: Record<string, string[]>;
  /** Itemised business-rule problems, e.g. the products still unchecked on submit. */
  details?: string[];
  traceId?: string;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails;

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? `Request failed (${status})`);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }

  /** Short headline for an alert ("Invalid email or password."). */
  get title(): string {
    return this.problem.title ?? 'Something went wrong.';
  }

  get fieldErrors(): Record<string, string[]> {
    return this.problem.errors ?? {};
  }

  get details(): string[] {
    return this.problem.details ?? [];
  }
}

type QueryValue = string | number | boolean | null | undefined;
export type Query = Record<string, QueryValue>;

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  query?: Query;
  signal?: AbortSignal;
}

let unauthorizedHandler: (() => void) | null = null;

/** Called by the app once, so a 401 anywhere sends the user back to the login page. */
export function onUnauthorized(handler: (() => void) | null): void {
  unauthorizedHandler = handler;
}

export function toQueryString(query?: Query): string {
  if (!query) return '';
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null || value === '') continue;
    params.set(key, String(value));
  }
  const text = params.toString();
  return text ? `?${text}` : '';
}

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const method = options.method ?? 'GET';
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (method !== 'GET') headers[CSRF_HEADER] = 'web';
  // A file upload (FormData) sets its own multipart Content-Type; everything else is JSON.
  const isForm = options.body instanceof FormData;
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json';

  let response: Response;
  try {
    response = await fetch(path + toQueryString(options.query), {
      method,
      headers,
      body: options.body === undefined ? undefined : isForm ? (options.body as FormData) : JSON.stringify(options.body),
      credentials: 'same-origin',
      signal: options.signal,
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error;
    throw new ApiError(0, {
      title: 'Cannot reach the server.',
      detail: 'Check your connection and try again.',
    });
  }

  // Login failures and "who am I" checks are handled by the auth feature itself.
  if (response.status === 401 && !path.startsWith('/api/auth/')) unauthorizedHandler?.();

  if (!response.ok) throw new ApiError(response.status, await readProblem(response));
  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    const body = (await response.json()) as ProblemDetails;
    return { status: response.status, ...body };
  } catch {
    return { status: response.status, title: response.statusText || `Request failed (${response.status})` };
  }
}
