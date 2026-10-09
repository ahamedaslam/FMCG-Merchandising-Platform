import { Card, Group, Progress, SegmentedControl, Stack, Text, Title, UnstyledButton } from '@mantine/core';
import { IconChevronRight } from '@tabler/icons-react';
import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { VisitStateBadge } from '../../components/badges';
import { formatDate, formatDateTime } from '../../components/format';
import { Pager } from '../../components/listing';
import type { VisitState, VisitSummary } from '../visits/types';
import { useMyVisits } from './api';

/**
 * Ahmed's phone home screen. "To do": started first, then overdue, then upcoming.
 * "History": submitted reports, newest first.
 */
export function MyVisitsPage() {
  const [params, setParams] = useSearchParams();
  const tab = params.get('tab') === 'history' ? 'history' : 'todo';

  return (
    <Stack maw={720} mx="auto">
      <Title order={1} size="h2">My visits</Title>
      <SegmentedControl
        fullWidth
        value={tab}
        onChange={(v) => setParams(v === 'history' ? { tab: 'history' } : {}, { replace: true })}
        data={[{ value: 'todo', label: 'To do' }, { value: 'history', label: 'History' }]}
      />
      {tab === 'todo' ? <ToDo /> : <History />}
    </Stack>
  );
}

function ToDo() {
  const inProgress = useMyVisits('InProgress');
  const overdue = useMyVisits('Overdue');
  const upcoming = useMyVisits('Pending');
  const results: { state: VisitState; title: string; query: typeof inProgress }[] = [
    { state: 'InProgress', title: 'In progress', query: inProgress },
    { state: 'Overdue', title: 'Overdue', query: overdue },
    { state: 'Pending', title: 'Upcoming', query: upcoming },
  ];

  if (results.some((r) => r.query.isPending)) return <LoadingState />;
  const failed = results.find((r) => r.query.isError);
  if (failed) return <ErrorState error={failed.query.error} onRetry={() => results.forEach((r) => void r.query.refetch())} />;
  if (results.every((r) => r.query.data!.totalCount === 0))
    return <EmptyState title="Nothing to do">No visits are assigned to you right now.</EmptyState>;

  return (
    <Stack gap="lg">
      {results.filter((r) => r.query.data!.totalCount > 0).map((r) => (
        <Stack key={r.state} gap="xs" component="section" aria-label={r.title}>
          <Text fw={600} c="dimmed" size="sm" tt="uppercase">{r.title} · {r.query.data!.totalCount}</Text>
          {r.query.data!.items.map((v) => <VisitCard key={v.id} visit={v} />)}
        </Stack>
      ))}
    </Stack>
  );
}

function History() {
  const [page, setPage] = useState(1);
  const history = useMyVisits('Submitted', page, 20);

  if (history.isPending) return <LoadingState />;
  if (history.isError) return <ErrorState error={history.error} onRetry={() => void history.refetch()} />;
  if (history.data.totalCount === 0) return <EmptyState title="No submitted visits yet" />;
  return (
    <Stack gap="xs">
      {history.data.items.map((v) => <VisitCard key={v.id} visit={v} />)}
      <Pager result={history.data} onPage={setPage} />
    </Stack>
  );
}

function VisitCard({ visit: v }: { visit: VisitSummary }) {
  const done = v.productCount === 0 ? 0 : Math.round((v.checkedProductCount / v.productCount) * 100);
  return (
    <UnstyledButton component={Link} to={`/my/visits/${v.id}`} aria-label={`${v.storeName}, ${formatDate(v.plannedDate)}`}>
      <Card withBorder padding="md">
        <Group justify="space-between" wrap="nowrap" align="flex-start">
          <Stack gap={4} style={{ minWidth: 0 }}>
            <Text fw={600} truncate>{v.storeName}</Text>
            <Text size="sm" c="dimmed">{v.storeCity} · {formatDate(v.plannedDate)}</Text>
            {v.state === 'Submitted'
              ? <Text size="xs" c="dimmed">Submitted {formatDateTime(v.submittedAt)}</Text>
              : <Text size="xs" c="dimmed">{v.checkedProductCount} of {v.productCount} products checked</Text>}
          </Stack>
          <Group gap="xs" wrap="nowrap">
            <VisitStateBadge state={v.state} />
            <IconChevronRight size={18} color="var(--mantine-color-gray-5)" aria-hidden />
          </Group>
        </Group>
        {v.status === 'InProgress' && <Progress value={done} size="sm" mt="sm" aria-label="Products checked" />}
      </Card>
    </UnstyledButton>
  );
}
