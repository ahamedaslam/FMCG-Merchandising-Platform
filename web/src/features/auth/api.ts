import { type QueryClient, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, ApiError } from '../../api/client';
import type { Role } from '../../api/types';

export interface CurrentUser {
  id: string;
  email: string;
  fullName: string;
  role: Role;
}

export const authKeys = {
  me: ['auth', 'me'] as const,
};

/** null = not signed in. Only a real failure (network, 500) is an error. */
async function fetchMe(): Promise<CurrentUser | null> {
  try {
    return await api<CurrentUser>('/api/auth/me');
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null;
    throw error;
  }
}

/**
 * Who is signed in, according to the SERVER. This decides which menu and routes are shown; it is a
 * convenience only, because the API enforces every permission itself.
 */
export function useCurrentUser() {
  return useQuery({
    queryKey: authKeys.me,
    queryFn: fetchMe,
    staleTime: Infinity, // changes only on login/logout, or when a 401 says the session ended
    retry: false,
  });
}

/** Drop anything cached for a previous user before showing this user's screens. */
function startSession(queryClient: QueryClient, user: CurrentUser) {
  queryClient.clear();
  queryClient.setQueryData(authKeys.me, user);
}

export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (credentials: { email: string; password: string }) =>
      api<CurrentUser>('/api/auth/login', { method: 'POST', body: credentials }),
    onSuccess: (user) => startSession(queryClient, user),
  });
}

/** Whether this server offers the one-click demo (a public showcase; off unless Demo:Enabled is set). */
export function useDemoInfo() {
  return useQuery({
    queryKey: ['demo'] as const,
    queryFn: () => api<{ enabled: boolean }>('/api/demo'),
    staleTime: Infinity,
    retry: false,
  });
}

/** Signs in to the shared demo account for a role. The server sets the same session cookie as a login. */
export function useDemoSignIn() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (role: Role) => api<CurrentUser>('/api/demo/sign-in', { method: 'POST', body: { role } }),
    onSuccess: (user) => startSession(queryClient, user),
  });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => api<void>('/api/auth/logout', { method: 'POST' }),
    onSettled: () => {
      queryClient.clear();
      queryClient.setQueryData(authKeys.me, null);
    },
  });
}

/** Where each role lands after login, and when it opens a page meant for the other role. */
export function homePathFor(role: Role): string {
  return role === 'Manager' ? '/dashboard' : '/my/visits';
}
