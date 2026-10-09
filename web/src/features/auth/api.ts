import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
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

export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (credentials: { email: string; password: string }) =>
      api<CurrentUser>('/api/auth/login', { method: 'POST', body: credentials }),
    onSuccess: (user) => {
      // Drop anything cached for a previous user before showing this user's screens.
      queryClient.clear();
      queryClient.setQueryData(authKeys.me, user);
    },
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
