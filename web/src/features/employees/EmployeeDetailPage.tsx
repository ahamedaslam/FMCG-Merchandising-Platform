import { Anchor, Breadcrumbs, Button, Card, Group, SimpleGrid, Stack, Text } from '@mantine/core';
import { IconMapPin, IconPlus } from '@tabler/icons-react';
import { Link, useParams } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { ErrorState, LoadingState } from '../../components/QueryStates';
import { ActiveBadge } from '../../components/listing';
import { formatDateTime } from '../../components/format';
import { useEmployeeActions } from './useEmployeeActions';
import { useEmployee } from './api';

/** Employee details plus their workload; the visit list itself is on the Visits screen, filtered to them. */
export function EmployeeDetailPage() {
  const { id = '' } = useParams();
  const details = useEmployee(id);
  const actions = useEmployeeActions();

  if (details.isPending) return <LoadingState />;
  if (details.isError) return <ErrorState error={details.error} onRetry={() => void details.refetch()} />;

  const { employee: e, openVisitCount, submittedVisitCount } = details.data;

  return (
    <>
      <Breadcrumbs mb="sm">
        <Anchor component={Link} to="/employees" size="sm">Employees</Anchor>
        <Text size="sm">{e.fullName}</Text>
      </Breadcrumbs>
      <PageHeader
        title={e.fullName}
        description={<Group gap="xs" component="span"><ActiveBadge active={e.isActive} /></Group>}
        actions={actions.menu(e)}
      />

      <SimpleGrid cols={{ base: 1, sm: 3 }} mb="lg">
        <Stat label="Open visits" value={openVisitCount} hint="Assigned or in progress" />
        <Stat label="Submitted visits" value={submittedVisitCount} hint="Completed reports" />
        <Card withBorder padding="md">
          <Stack gap={4}>
            <Text size="sm" c="dimmed">Contact</Text>
            <Text size="sm">{e.email}</Text>
            <Text size="sm">{e.phoneNumber ?? 'No phone number'}</Text>
          </Stack>
        </Card>
      </SimpleGrid>

      <Group>
        {e.isActive && (
          <Button component={Link} to={`/visits/new?employeeId=${e.id}`} leftSection={<IconPlus size={16} />}>Assign visit</Button>
        )}
        <Button component={Link} to={`/visits?employeeId=${e.id}`} variant="light" leftSection={<IconMapPin size={16} />}>
          View {e.fullName.split(' ')[0]}'s visits
        </Button>
      </Group>

      <Text size="xs" c="dimmed" mt="lg">Registered {formatDateTime(e.createdAt)} · Last updated {formatDateTime(e.updatedAt)}</Text>

      {actions.dialogs}
    </>
  );
}

function Stat({ label, value, hint }: { label: string; value: number; hint: string }) {
  return (
    <Card withBorder padding="md">
      <Text size="sm" c="dimmed">{label}</Text>
      <Text fz={28} fw={700} lh={1.2}>{value}</Text>
      <Text size="xs" c="dimmed">{hint}</Text>
    </Card>
  );
}
