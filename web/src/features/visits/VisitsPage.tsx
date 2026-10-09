import { Anchor, Badge, Button, Checkbox, Group, Select, Table, Text, TextInput } from '@mantine/core';
import { IconPlus } from '@tabler/icons-react';
import { Link } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { RemoteSelect } from '../../components/RemoteSelect';
import { VisitStateBadge } from '../../components/badges';
import { formatDate } from '../../components/format';
import { useListParams } from '../../components/listParams';
import { Pager } from '../../components/listing';
import { employeeOptions, storeOptions } from '../../components/optionSources';
import { visitStateMeta } from '../../components/statusMeta';
import { useVisits } from './api';
import type { VisitState } from './types';

const PAGE_SIZE = 20;
const stateOptions = [
  { value: '', label: 'All states' },
  ...Object.entries(visitStateMeta).map(([value, m]) => ({ value, label: m.label })),
];
// Filters include inactive stores/employees: their history must stay findable.
const allEmployees = employeeOptions(false);
const allStores = storeOptions(false);

export function VisitsPage() {
  const { values, page, set } = useListParams(['state', 'employeeId', 'storeId', 'from', 'to', 'needsReassignment'] as const);
  const needsReassignment = values.needsReassignment === 'true';
  const visits = useVisits({
    state: (values.state || undefined) as VisitState | undefined,
    employeeId: values.employeeId || undefined,
    storeId: values.storeId ? Number(values.storeId) : undefined,
    from: values.from || undefined,
    to: values.to || undefined,
    needsReassignment: needsReassignment || undefined,
    page,
    pageSize: PAGE_SIZE,
  });
  const filtered = Object.values(values).some(Boolean);
  const badRange = !!values.from && !!values.to && values.from > values.to;

  return (
    <>
      <PageHeader
        title="Visits"
        description="Every assignment, newest planned date first. Overdue is worked out from the date, never stored."
        actions={<Button component={Link} to="/visits/new" leftSection={<IconPlus size={16} />}>Assign visit</Button>}
      />

      <Group mb="md" align="flex-end" wrap="wrap" gap="sm">
        <Select label="State" data={stateOptions} value={values.state} onChange={(v) => set({ state: v ?? '' })}
          allowDeselect={false} w={{ base: '100%', sm: 150 }} />
        <RemoteSelect source={allEmployees} label="Employee" placeholder="Any employee" clearable
          value={values.employeeId || null} onChange={(v) => set({ employeeId: v ?? '' })} w={{ base: '100%', sm: 200 }} />
        <RemoteSelect source={allStores} label="Store" placeholder="Any store" clearable
          value={values.storeId || null} onChange={(v) => set({ storeId: v ?? '' })} w={{ base: '100%', sm: 220 }} />
        <TextInput type="date" label="From" value={values.from} onChange={(e) => set({ from: e.currentTarget.value })} w={{ base: '48%', sm: 150 }} />
        <TextInput type="date" label="To" value={values.to} onChange={(e) => set({ to: e.currentTarget.value })} w={{ base: '48%', sm: 150 }}
          error={badRange ? 'Before "From"' : undefined} />
        <Checkbox label="Needs reassignment" checked={needsReassignment} mb={8}
          onChange={(e) => set({ needsReassignment: e.currentTarget.checked ? 'true' : '' })} />
        {filtered && <Button variant="subtle" size="sm" mb={2} onClick={() =>
          set({ state: '', employeeId: '', storeId: '', from: '', to: '', needsReassignment: '' })}>Clear filters</Button>}
      </Group>

      {visits.isPending ? <LoadingState /> : visits.isError ? <ErrorState error={visits.error} onRetry={() => void visits.refetch()} /> : (
        visits.data.totalCount === 0 ? (
          <EmptyState title={filtered ? 'No visits match these filters' : 'No visits yet'}>
            {filtered ? 'Try different filters.' : 'Assign the first visit to a field employee.'}
          </EmptyState>
        ) : (
          <>
            <Table.ScrollContainer minWidth={360}>
              <Table striped highlightOnHover verticalSpacing="sm" aria-label="Visits">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Planned</Table.Th>
                    <Table.Th>Store</Table.Th>
                    <Table.Th visibleFrom="sm">Employee</Table.Th>
                    <Table.Th>State</Table.Th>
                    <Table.Th visibleFrom="md">Checked</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {visits.data.items.map((v) => (
                    <Table.Tr key={v.id}>
                      <Table.Td style={{ whiteSpace: 'nowrap' }}>{formatDate(v.plannedDate)}</Table.Td>
                      <Table.Td>
                        <Anchor component={Link} to={`/visits/${v.id}`} fw={500} size="sm">{v.storeName}</Anchor>
                        <Text size="xs" c="dimmed">{v.storeCity}{!v.storeIsActive && ' · store inactive'}</Text>
                        <Text size="xs" c="dimmed" hiddenFrom="sm">{v.employeeName}</Text>
                      </Table.Td>
                      <Table.Td visibleFrom="sm">
                        {v.employeeName}
                        {!v.employeeIsActive && <Badge ml="xs" size="xs" color="gray">Inactive</Badge>}
                      </Table.Td>
                      <Table.Td><VisitStateBadge state={v.state} /></Table.Td>
                      <Table.Td visibleFrom="md">{v.checkedProductCount} / {v.productCount}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <Pager result={visits.data} onPage={(p) => set({ page: p })} />
          </>
        )
      )}
    </>
  );
}
