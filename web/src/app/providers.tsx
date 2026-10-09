import { MantineProvider } from '@mantine/core';
import { ModalsProvider } from '@mantine/modals';
import { Notifications } from '@mantine/notifications';
import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { useEffect, useState, type ReactNode } from 'react';
import { onUnauthorized } from '../api/client';
import { authKeys } from '../features/auth/api';
import { createQueryClient, theme } from './queryClient';

/** TanStack Query is the only store of server data; there is no other global state. */
export function AppProviders({ children, queryClient, env = 'default' }: {
  children: ReactNode;
  queryClient?: QueryClient;
  /** 'test' turns off Mantine transitions and portals, so tests see dropdowns immediately. */
  env?: 'default' | 'test';
}) {
  const [client] = useState(() => queryClient ?? createQueryClient());

  // Any 401 from the API means the session ended (expired, signed out elsewhere, deactivated):
  // forget the user, and the route guards send them to the login page.
  useEffect(() => {
    onUnauthorized(() => client.setQueryData(authKeys.me, null));
    return () => onUnauthorized(null);
  }, [client]);

  return (
    <QueryClientProvider client={client}>
      <MantineProvider theme={theme} defaultColorScheme="light" env={env}>
        <ModalsProvider>
          <Notifications position="top-right" />
          {children}
        </ModalsProvider>
      </MantineProvider>
    </QueryClientProvider>
  );
}
