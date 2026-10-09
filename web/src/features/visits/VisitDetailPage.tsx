import { Alert, Anchor, Breadcrumbs, Button, Group, Text } from '@mantine/core';
import { IconArrowsExchange, IconCalendarEvent, IconFileAnalytics, IconX } from '@tabler/icons-react';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { ErrorState, LoadingState } from '../../components/QueryStates';
import { VisitStateBadge } from '../../components/badges';
import { formatDate } from '../../components/format';
import { FormModal } from '../../components/listing';
import { CancelVisitForm, ReassignForm, RescheduleForm } from './VisitActions';
import { IssuesList, ProductChecksTable, VisitOverview, VisitTexts } from './VisitSections';
import { useVisit } from './api';

type Dialog = 'reschedule' | 'reassign' | 'cancel' | null;

export function VisitDetailPage() {
  const id = Number(useParams().id);
  const visit = useVisit(id);
  const [dialog, setDialog] = useState<Dialog>(null);

  if (visit.isPending) return <LoadingState />;
  if (visit.isError) return <ErrorState error={visit.error} onRetry={() => void visit.refetch()} />;
  const v = visit.data;

  // Mirrors the server's rules (BR-5, BR-11) to decide which buttons make sense.
  const canChangePlan = v.status === 'Assigned';
  const canCancel = v.status === 'Assigned' || v.status === 'InProgress';
  const open = canCancel;
  const close = () => setDialog(null);

  return (
    <>
      <Breadcrumbs mb="sm">
        <Anchor component={Link} to="/visits" size="sm">Visits</Anchor>
        <Text size="sm">Visit #{v.id}</Text>
      </Breadcrumbs>
      <PageHeader
        title={`${v.store.name} · ${formatDate(v.plannedDate)}`}
        description={<Group gap="xs"><VisitStateBadge state={v.state} /><Text size="sm" c="dimmed">Visit #{v.id}</Text></Group>}
        actions={
          <>
            {canChangePlan && <Button variant="default" leftSection={<IconCalendarEvent size={16} />} onClick={() => setDialog('reschedule')}>Reschedule</Button>}
            {canChangePlan && <Button variant="default" leftSection={<IconArrowsExchange size={16} />} onClick={() => setDialog('reassign')}>Reassign</Button>}
            {canCancel && <Button variant="light" color="red" leftSection={<IconX size={16} />} onClick={() => setDialog('cancel')}>Cancel visit</Button>}
            {v.status === 'Submitted' && <Button component={Link} to={`/reports/${v.id}`} leftSection={<IconFileAnalytics size={16} />}>Open report</Button>}
          </>
        }
      />

      {open && !v.store.isActive && (
        <Alert color="orange" mb="md" title="Store is inactive" role="status">This open visit points at an inactive store. Reschedule it elsewhere or cancel it.</Alert>
      )}
      {v.state === 'Overdue' && (
        <Alert color="red" mb="md" title="Overdue" role="status">
          The planned date has passed and the visit is not submitted. {canChangePlan ? 'Reschedule, reassign or cancel it.' : 'It was started but not submitted.'}
        </Alert>
      )}
      {v.status === 'InProgress' && v.state !== 'Overdue' && (
        <Alert color="yellow" mb="md" title="In progress" role="status">
          {v.employee.fullName} has started this visit. It can no longer be rescheduled or reassigned; results below are drafts until submitted.
        </Alert>
      )}

      <VisitOverview visit={v} />
      <VisitTexts visit={v} />
      <ProductChecksTable visit={v} />
      <IssuesList visit={v} />

      <FormModal opened={dialog === 'reschedule'} onClose={close} title="Reschedule visit">
        {dialog === 'reschedule' && <RescheduleForm visit={v} onDone={close} onCancel={close} />}
      </FormModal>
      <FormModal opened={dialog === 'reassign'} onClose={close} title="Reassign visit">
        {dialog === 'reassign' && <ReassignForm visit={v} onDone={close} onCancel={close} />}
      </FormModal>
      <FormModal opened={dialog === 'cancel'} onClose={close} title="Cancel visit">
        {dialog === 'cancel' && <CancelVisitForm visit={v} onDone={close} onCancel={close} />}
      </FormModal>
    </>
  );
}
