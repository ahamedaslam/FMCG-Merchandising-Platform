import { Alert, Button, Center, List, Loader, Stack, Text } from '@mantine/core';
import { IconAlertCircle, IconInbox } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { ApiError } from '../api/client';

/** The four states every data screen shows the same way: loading, error, empty, content. */

export function LoadingState({ label = 'Loading…', fullPage = false }: { label?: string; fullPage?: boolean }) {
  return (
    <Center mih={fullPage ? '100dvh' : 160} role="status" aria-live="polite">
      <Stack align="center" gap="xs">
        <Loader size="md" />
        <Text size="sm" c="dimmed">{label}</Text>
      </Stack>
    </Center>
  );
}

export function ErrorState({ error, onRetry, fullPage = false }: { error: unknown; onRetry?: () => void; fullPage?: boolean }) {
  const content = <ErrorAlert error={error} onRetry={onRetry} />;
  return fullPage ? <Center mih="100dvh" p="md">{content}</Center> : content;
}

/** Shows an ApiError's title, detail and itemised problems; never a stack trace. */
export function ErrorAlert({ error, onRetry, title }: { error: unknown; onRetry?: () => void; title?: string }) {
  const apiError = error instanceof ApiError ? error : null;
  const forbidden = apiError?.status === 403;

  return (
    <Alert color="red" icon={<IconAlertCircle size={18} />} role="alert" maw={640} w="100%"
      title={title ?? (forbidden ? 'You do not have access to this.' : apiError?.title ?? 'Something went wrong.')}>
      <Stack gap="xs">
        {apiError?.problem.detail && <Text size="sm">{apiError.problem.detail}</Text>}
        {!apiError && <Text size="sm">An unexpected error occurred. Please try again.</Text>}
        {apiError && apiError.details.length > 0 && (
          <List size="sm">
            {apiError.details.map((d) => <List.Item key={d}>{d}</List.Item>)}
          </List>
        )}
        {apiError?.problem.traceId && apiError.status >= 500 && (
          <Text size="xs" c="dimmed">Reference: {apiError.problem.traceId}</Text>
        )}
        {onRetry && (
          <div>
            <Button size="xs" variant="light" color="red" onClick={onRetry}>Try again</Button>
          </div>
        )}
      </Stack>
    </Alert>
  );
}

export function EmptyState({ title, children, icon }: { title: string; children?: ReactNode; icon?: ReactNode }) {
  return (
    <Center py="xl">
      <Stack align="center" gap={4} maw={360} ta="center">
        {icon ?? <IconInbox size={36} stroke={1.5} color="var(--mantine-color-gray-5)" aria-hidden />}
        <Text fw={600}>{title}</Text>
        {children && <Text size="sm" c="dimmed">{children}</Text>}
      </Stack>
    </Center>
  );
}
