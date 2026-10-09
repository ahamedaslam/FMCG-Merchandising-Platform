import { Alert, Anchor, Button, Card, Group, List, Paper, Progress, Stack, Text, Textarea, Title } from '@mantine/core';
import { IconArrowLeft, IconLock, IconMapPin, IconPhone, IconPlayerPlay, IconSend } from '@tabler/icons-react';
import dayjs from 'dayjs';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { ApiError } from '../../api/client';
import { ErrorState, LoadingState } from '../../components/QueryStates';
import { VisitStateBadge } from '../../components/badges';
import { notifyError, notifySuccess } from '../../components/feedback';
import { formatDate, formatDateTime } from '../../components/format';
import { IssuesList, ProductChecksTable, VisitTexts } from '../visits/VisitSections';
import type { VisitDetails } from '../visits/types';
import { IssuesEditor } from './IssuesEditor';
import { ProductCheckCard } from './ProductCheckCard';
import { needsNote } from './rules';
import { useMyVisit, useSaveNotes, useStartVisit, useSubmitVisit } from './api';

/** The screen Ahmed works from inside the store, on his phone. */
export function MyVisitPage() {
  const id = Number(useParams().id);
  const visit = useMyVisit(id);

  if (visit.isPending) return <LoadingState />;
  if (visit.isError) return <ErrorState error={visit.error} onRetry={() => void visit.refetch()} />;
  const v = visit.data;

  return (
    <Stack maw={720} mx="auto" gap="md" pb={v.status === 'InProgress' ? 140 : 0}>
      <Anchor component={Link} to="/my/visits" size="sm"><Group gap={4}><IconArrowLeft size={14} />My visits</Group></Anchor>
      <Header visit={v} />
      {v.status === 'Assigned' && <StartCard visit={v} />}
      {v.status === 'InProgress' && <Execution visit={v} />}
      {(v.status === 'Submitted' || v.status === 'Cancelled') && <Locked visit={v} />}
    </Stack>
  );
}

function Header({ visit: v }: { visit: VisitDetails }) {
  const s = v.store;
  return (
    <Stack gap="sm">
      <Group justify="space-between" align="flex-start" wrap="nowrap">
        <div>
          <Title order={1} size="h2">{s.name}</Title>
          <Text c="dimmed" size="sm">{formatDate(v.plannedDate)}</Text>
        </div>
        <VisitStateBadge state={v.state} size="lg" />
      </Group>
      <Card withBorder padding="sm">
        <Stack gap={6}>
          <Group gap="xs" wrap="nowrap"><IconMapPin size={16} aria-hidden /><Text size="sm">{s.address}, {s.city}</Text></Group>
          {s.contactPhone && (
            <Group gap="xs" wrap="nowrap">
              <IconPhone size={16} aria-hidden />
              <Anchor href={`tel:${s.contactPhone}`} size="sm">{s.contactName ? `${s.contactName} · ` : ''}{s.contactPhone}</Anchor>
            </Group>
          )}
        </Stack>
      </Card>
      {v.instructions && (
        <Alert color="blue" variant="light" title="Instructions" role="note">
          <Text size="sm" style={{ whiteSpace: 'pre-wrap' }}>{v.instructions}</Text>
        </Alert>
      )}
    </Stack>
  );
}

function StartCard({ visit: v }: { visit: VisitDetails }) {
  const start = useStartVisit(v.id);
  // A hint only: the server decides with Riyadh's "today" and returns 400 if it's too early.
  const tooEarly = dayjs(v.plannedDate).isAfter(dayjs(), 'day');

  return (
    <Card withBorder padding="lg">
      <Stack>
        <Text size="sm">{v.productChecks.length} products to check: {v.productChecks.map((c) => c.productName).join(', ')}.</Text>
        {tooEarly && <Text size="sm" c="dimmed">You can start this visit on {formatDate(v.plannedDate)}.</Text>}
        <Button size="lg" fullWidth leftSection={<IconPlayerPlay size={20} />} disabled={tooEarly} loading={start.isPending}
          onClick={() => start.mutate(undefined, { onError: notifyError })}>
          Start visit
        </Button>
      </Stack>
    </Card>
  );
}

function Execution({ visit: v }: { visit: VisitDetails }) {
  return (
    <>
      <Stack gap="sm" component="section" aria-label="Products to check">
        <Title order={2} size="h4">Products</Title>
        {v.productChecks.map((c) => <ProductCheckCard key={c.productId} visitId={v.id} check={c} />)}
      </Stack>
      <IssuesEditor visit={v} />
      <NotesEditor visit={v} />
      <SubmitBar visit={v} />
    </>
  );
}

function NotesEditor({ visit: v }: { visit: VisitDetails }) {
  const save = useSaveNotes(v.id);
  const [notes, setNotes] = useState(v.employeeNotes ?? '');
  const dirty = notes.trim() !== (v.employeeNotes ?? '');

  return (
    <Card withBorder padding="md" component="section" aria-label="Observations">
      <Textarea
        label="Observations"
        description="Anything the manager should know about this visit. Saved when you leave the field."
        autosize minRows={3} maxLength={4000}
        value={notes}
        onChange={(e) => setNotes(e.currentTarget.value)}
        onBlur={() => { if (dirty) save.mutate(notes.trim() || null, { onError: notifyError }); }}
      />
      <Text size="xs" c="dimmed" mt={4} aria-live="polite">
        {save.isPending ? 'Saving…' : dirty ? 'Not saved yet' : v.employeeNotes ? 'Saved' : ''}
      </Text>
    </Card>
  );
}

/** Always visible at the bottom: progress, and the server's reasons if submit is refused. */
function SubmitBar({ visit: v }: { visit: VisitDetails }) {
  const submit = useSubmitVisit(v.id);
  const checked = v.productChecks.filter((c) => c.stockStatus).length;
  const missingNotes = v.productChecks.filter((c) => needsNote(c.stockStatus) && !c.note).length;
  const total = v.productChecks.length;
  const problem = submit.error instanceof ApiError ? submit.error : null;

  return (
    <Paper withBorder shadow="md" p="md" radius={0}
      style={{ position: 'fixed', left: 0, right: 0, bottom: 0, zIndex: 150 }}>
      <Stack gap="xs" maw={720} mx="auto">
        {submit.isError && (
          <Alert color="red" title={problem?.problem.detail ?? 'Could not submit.'} role="alert" py="xs">
            {problem && problem.details.length > 0
              ? <List size="sm">{problem.details.map((d) => <List.Item key={d}>{d}</List.Item>)}</List>
              : <Text size="sm">Please try again.</Text>}
          </Alert>
        )}
        <Group justify="space-between" wrap="nowrap" gap="sm">
          <Stack gap={4} style={{ flex: 1 }}>
            <Text size="sm">{checked} of {total} checked{missingNotes > 0 && ` · ${missingNotes} note${missingNotes > 1 ? 's' : ''} missing`}</Text>
            <Progress value={total ? (checked / total) * 100 : 0} size="sm" aria-label="Products checked" />
          </Stack>
          <Button size="md" leftSection={<IconSend size={18} />} loading={submit.isPending}
            onClick={() => submit.mutate(undefined, {
              onSuccess: () => { notifySuccess('Report submitted. Thank you!'); window.scrollTo({ top: 0 }); },
            })}>
            Submit
          </Button>
        </Group>
      </Stack>
    </Paper>
  );
}

function Locked({ visit: v }: { visit: VisitDetails }) {
  return (
    <>
      {v.status === 'Submitted' ? (
        <Alert color="teal" icon={<IconLock size={18} />} title="Report submitted" role="status">
          Started {formatDateTime(v.startedAt)}, submitted {formatDateTime(v.submittedAt)}. A submitted report can no longer be changed.
        </Alert>
      ) : (
        <Alert color="gray" icon={<IconLock size={18} />} title="Visit cancelled" role="status">
          Cancelled by {v.cancellation?.cancelledBy.fullName}: “{v.cancellation?.reason}”
        </Alert>
      )}
      <ProductChecksTable visit={v} />
      <IssuesList visit={v} />
      <VisitTexts visit={{ ...v, instructions: null }} />
    </>
  );
}
