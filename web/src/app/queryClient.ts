import { createTheme } from '@mantine/core';
import { QueryClient } from '@tanstack/react-query';
import { ApiError } from '../api/client';

export const theme = createTheme({
  primaryColor: 'cyan',
  primaryShade: 8,
  defaultRadius: 'md',
  fontFamily: 'system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif',
});

export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        // Retry only failures that might be temporary: never 4xx (bad request, forbidden, not found…).
        retry: (failureCount, error) =>
          !(error instanceof ApiError && error.status >= 400 && error.status < 500) && failureCount < 2,
        staleTime: 30_000,
      },
    },
  });
}
