import { Anchor, Badge, Button, Checkbox, Group, Table, Text, TextInput } from '@mantine/core';
import { Link } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { RemoteSelect } from '../../components/RemoteSelect';
import { formatDate, formatDateTime } from '../../components/format';
import { useListParams } from '../../components/listParams';
import { Pager } from '../../components/listing';
import { employeeOptions, storeOptions } from '../../components/optionSources';
import { useReports } from './api';

const PAGE_SIZE = 20;
const allEmployees = employeeOptions(false);
const allStores = storeOptions(false);

/** Submitted visit reports, most recently submitted first. Read-only: reports are never edited or deleted. */
export function ReportsPage() {
  const { values, page, set } = useListParams(['from', 'to', 'employeeId', 'storeId', 'hasOutOfStock', 'hasIssues'] as const);
  const reports = useReports({
    from: values.from || undefined,
    to: values.to || undefined,
    employeeId: values.employeeId || undefined,
    storeId: values.storeId ? Number(values.storeId) : undefined,
    hasOutOfStock: values.hasOutOfStock === 'true' || undefined,
    hasIssues: values.hasIssues === 'true' || undefined,
    page,
    pageSize: PAGE_SIZE,
  });
  const filtered = Object.values(values).some(Boolean);
  const badRange = !!values.from && !!values.to && values.from > values.to;

  return (
    <>
      <PageHeader title="Reports" description="Submitted visit reports, newest first. Dates filter on the planned date." />

      <Group mb="md" align="flex-end" wrap="wrap" gap="sm">
        <TextInput type="date" label="From" value={values.from} onChange={(e) => set({ from: e.currentTarget.value })} w={{ base: '48%', sm: 150 }} />
        <TextInput type="date" label="To" value={values.to} onChange={(e) => set({ to: e.currentTarget.value })} w={{ base: '48%', sm: 150 }}
          error={badRange ? 'Before "From"' : undefined} />
        <RemoteSelect source={allEmployees} label="Employee" placeholder="Any employee" clearable
          value={values.employeeId || null} onChange={(v) => set({ employeeId: v ?? '' })} w={{ base: '100%', sm: 200 }} />
        <RemoteSelect source={allStores} label="Store" placeholder="Any store" clearable
          value={values.storeId || null} onChange={(v) => set({ storeId: v ?? '' })} w={{ base: '100%', sm: 220 }} />
        <Checkbox label="Has out of stock" checked={values.hasOutOfStock === 'true'} mb={8}
          onChange={(e) => set({ hasOutOfStock: e.currentTarget.checked ? 'true' : '' })} />
        <Checkbox label="Has issues" checked={values.hasIssues === 'true'} mb={8}
          onChange={(e) => set({ hasIssues: e.currentTarget.checked ? 'true' : '' })} />
        {filtered && <Button variant="subtle" size="sm" mb={2} onClick={() =>
          set({ from: '', to: '', employeeId: '', storeId: '', hasOutOfStock: '', hasIssues: '' })}>Clear filters</Button>}
      </Group>

      {reports.isPending ? <LoadingState /> : reports.isError ? <ErrorState error={reports.error} onRetry={() => void reports.refetch()} /> : (
        reports.data.totalCount === 0 ? (
          <EmptyState title={filtered ? 'No reports match these filters' : 'No reports yet'}>
            {filtered ? 'Try different filters.' : 'A report appears here as soon as a field employee submits a visit.'}
          </EmptyState>
        ) : (
          <>
            <Table.ScrollContainer minWidth={360}>
              <Table striped highlightOnHover verticalSpacing="sm" aria-label="Reports">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Store</Table.Th>
                    <Table.Th visibleFrom="sm">Employee</Table.Th>
                    <Table.Th visibleFrom="md">Planned</Table.Th>
                    <Table.Th visibleFrom="sm">Submitted</Table.Th>
                    <Table.Th>Findings</Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {reports.data.items.map((r) => (
                    <Table.Tr key={r.visitId}>
                      <Table.Td>
                        <Anchor component={Link} to={`/reports/${r.visitId}`} fw={500} size="sm">{r.storeName}</Anchor>
                        <Text size="xs" c="dimmed">{r.storeCity}</Text>
                        <Text size="xs" c="dimmed" hiddenFrom="sm">{r.employeeName} · {formatDate(r.plannedDate)}</Text>
                      </Table.Td>
                      <Table.Td visibleFrom="sm">{r.employeeName}</Table.Td>
                      <Table.Td visibleFrom="md" style={{ whiteSpace: 'nowrap' }}>{formatDate(r.plannedDate)}</Table.Td>
                      <Table.Td visibleFrom="sm" style={{ whiteSpace: 'nowrap' }}>{formatDateTime(r.submittedAt)}</Table.Td>
                      <Table.Td><Findings report={r} /></Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <Pager result={reports.data} onPage={(p) => set({ page: p })} />
          </>
        )
      )}
    </>
  );
}

function Findings({ report: r }: { report: { productCount: number; lowStockCount: number; outOfStockCount: number; issueCount: number } }) {
  const none = r.lowStockCount === 0 && r.outOfStockCount === 0 && r.issueCount === 0;
  const label = { label: { overflow: 'visible' } } as const;
  return (
    <Group gap={4}>
      {none && <Badge color="teal" variant="light" styles={label}>All {r.productCount} available</Badge>}
      {r.outOfStockCount > 0 && <Badge color="red" variant="light" styles={label}>{r.outOfStockCount} out of stock</Badge>}
      {r.lowStockCount > 0 && <Badge color="yellow" variant="light" styles={label}>{r.lowStockCount} low</Badge>}
      {r.issueCount > 0 && <Badge color="orange" variant="outline" styles={label}>{r.issueCount} issue{r.issueCount > 1 ? 's' : ''}</Badge>}
    </Group>
  );
}
