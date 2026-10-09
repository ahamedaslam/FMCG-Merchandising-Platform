import {
  Anchor, Button, Card, Group, Progress, Select, SimpleGrid, Stack, Table, Text, TextInput, Title, Tooltip,
} from '@mantine/core';
import dayjs from 'dayjs';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import type { IsoDate } from '../../api/types';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { RemoteSelect } from '../../components/RemoteSelect';
import { formatDate } from '../../components/format';
import { useListParams } from '../../components/listParams';
import { employeeOptions, storeOptions } from '../../components/optionSources';
import { stockStatusMeta, visitStateMeta } from '../../components/statusMeta';
import { issueCategoryLabels, type VisitState } from '../visits/types';
import { useDashboard, type Dashboard } from './api';

const stateOptions = [
  { value: '', label: 'All states' },
  ...Object.entries(visitStateMeta).map(([value, m]) => ({ value, label: m.label })),
];
const allEmployees = employeeOptions(false);
const allStores = storeOptions(false);
const filterKeys = ['from', 'to', 'employeeId', 'storeId', 'state'] as const;
type Filters = Record<(typeof filterKeys)[number], string>;

/** Builds a link to another screen carrying the same filters, so the numbers there match. */
function linkTo(path: string, filters: Partial<Filters>, extra: Record<string, string> = {}) {
  const q = new URLSearchParams();
  for (const [k, v] of Object.entries({ ...filters, ...extra })) if (v) q.set(k, v);
  const s = q.toString();
  return s ? `${path}?${s}` : path;
}

/**
 * "This week" etc. are worked out from the SERVER's today (Riyadh), returned with every dashboard
 * response, not from the browser's clock, which may be in another time zone.
 */
function periods(today: IsoDate) {
  const t = dayjs(today);
  // Saudi working week starts on Sunday, which is also dayjs's default.
  return [
    { label: 'Today', from: today, to: today },
    { label: 'This week', from: t.startOf('week').format('YYYY-MM-DD'), to: t.endOf('week').format('YYYY-MM-DD') },
    { label: 'This month', from: t.startOf('month').format('YYYY-MM-DD'), to: t.endOf('month').format('YYYY-MM-DD') },
  ];
}

export function DashboardPage() {
  const { values, set } = useListParams(filterKeys);
  const badRange = !!values.from && !!values.to && values.from > values.to;
  const dashboard = useDashboard({
    from: values.from || undefined,
    to: values.to || undefined,
    employeeId: values.employeeId || undefined,
    storeId: values.storeId ? Number(values.storeId) : undefined,
    state: (values.state || undefined) as VisitState | undefined,
  });
  const today = dashboard.data?.today;
  const filtered = Object.values(values).some(Boolean);

  return (
    <>
      <PageHeader
        title="Dashboard"
        description={today
          ? <>Today is {formatDate(today)} (Riyadh). All filters apply to the visit’s planned date.</>
          : 'All filters apply to the visit’s planned date.'}
      />

      <Stack gap="xs" mb="lg">
        <Group gap="xs" role="group" aria-label="Period">
          <Button size="xs" variant={!values.from && !values.to ? 'filled' : 'default'} onClick={() => set({ from: '', to: '' })}>All dates</Button>
          {today && periods(today).map((p) => (
            <Button key={p.label} size="xs" variant={values.from === p.from && values.to === p.to ? 'filled' : 'default'}
              onClick={() => set({ from: p.from, to: p.to })}>{p.label}</Button>
          ))}
        </Group>
        <Group align="flex-end" wrap="wrap" gap="sm">
          <TextInput type="date" label="From" value={values.from} onChange={(e) => set({ from: e.currentTarget.value })} w={{ base: '48%', sm: 150 }} />
          <TextInput type="date" label="To" value={values.to} onChange={(e) => set({ to: e.currentTarget.value })} w={{ base: '48%', sm: 150 }}
            error={badRange ? 'Before "From"' : undefined} />
          <RemoteSelect source={allEmployees} label="Employee" placeholder="All employees" clearable
            value={values.employeeId || null} onChange={(v) => set({ employeeId: v ?? '' })} w={{ base: '100%', sm: 200 }} />
          <RemoteSelect source={allStores} label="Store" placeholder="All stores" clearable
            value={values.storeId || null} onChange={(v) => set({ storeId: v ?? '' })} w={{ base: '100%', sm: 220 }} />
          <Select label="State" data={stateOptions} value={values.state} onChange={(v) => set({ state: v ?? '' })}
            allowDeselect={false} w={{ base: '100%', sm: 150 }} />
          {filtered && <Button variant="subtle" size="sm" mb={2}
            onClick={() => set({ from: '', to: '', employeeId: '', storeId: '', state: '' })}>Clear filters</Button>}
        </Group>
      </Stack>

      {dashboard.isPending ? <LoadingState /> : dashboard.isError
        ? <ErrorState error={dashboard.error} onRetry={() => void dashboard.refetch()} />
        : <Metrics data={dashboard.data} filters={values} />}
    </>
  );
}

function Metrics({ data, filters }: { data: Dashboard; filters: Filters }) {
  const v = data.visits;
  const { state: _state, ...withoutState } = filters;
  const visitsLink = (state: VisitState) => linkTo('/visits', withoutState, { state });
  // Reports have no state filter: they are all Submitted already.
  const reportsLink = (extra: Record<string, string> = {}) => linkTo('/reports', withoutState, extra);

  if (v.total === 0 && v.cancelled === 0)
    return <EmptyState title="No visits in this selection">Change the filters, or assign visits to see figures here.</EmptyState>;

  const states: { state: VisitState; count: number; hint: string }[] = [
    { state: 'Pending', count: v.pending, hint: 'Assigned, not started, planned for today or later.' },
    { state: 'InProgress', count: v.inProgress, hint: 'Started, not yet submitted.' },
    { state: 'Overdue', count: v.overdue, hint: 'Planned date has passed and not submitted.' },
    { state: 'Submitted', count: v.submitted, hint: 'Report submitted and locked.' },
    { state: 'Cancelled', count: v.cancelled, hint: 'Not part of the total.' },
  ];
  const s = data.stock;
  const checks = s.available + s.lowStock + s.outOfStock;

  return (
    <Stack gap="lg">
      <section aria-label="Visits by state">
        <SimpleGrid cols={{ base: 2, sm: 3, lg: 6 }} spacing="sm">
          <MetricCard label="Total visits" value={v.total}
            footer={<Text size="xs" c="dimmed">{v.total ? Math.round((v.submitted / v.total) * 100) : 0}% submitted</Text>} />
          {states.map((x) => (
            <MetricCard key={x.state} label={visitStateMeta[x.state].label} value={x.count} color={visitStateMeta[x.state].color}
              to={visitsLink(x.state)} hint={x.hint} />
          ))}
        </SimpleGrid>
      </section>

      <SimpleGrid cols={{ base: 1, md: 2 }} spacing="lg">
        <Card withBorder component="section" aria-label="Shelf availability">
          <Title order={2} size="h5">Shelf availability</Title>
          <Text size="xs" c="dimmed" mb="sm">{checks} product checks in submitted reports</Text>
          {checks === 0 ? <Text size="sm" c="dimmed">No submitted reports yet.</Text> : (
            <Stack gap="sm">
              <Progress.Root size="xl" aria-hidden>
                <Progress.Section value={(s.available / checks) * 100} color={stockStatusMeta.Available.color} />
                <Progress.Section value={(s.lowStock / checks) * 100} color={stockStatusMeta.LowStock.color} />
                <Progress.Section value={(s.outOfStock / checks) * 100} color={stockStatusMeta.OutOfStock.color} />
              </Progress.Root>
              <SimpleGrid cols={3} spacing="xs">
                <StockFigure label={stockStatusMeta.Available.label} count={s.available} total={checks} color="teal" />
                <StockFigure label={stockStatusMeta.LowStock.label} count={s.lowStock} total={checks} color="yellow" />
                <StockFigure label={stockStatusMeta.OutOfStock.label} count={s.outOfStock} total={checks} color="red"
                  to={s.outOfStock > 0 ? reportsLink({ hasOutOfStock: 'true' }) : undefined} />
              </SimpleGrid>
            </Stack>
          )}
        </Card>

        <Card withBorder component="section" aria-label="Merchandising issues">
          <Group justify="space-between" align="baseline">
            <Title order={2} size="h5">Merchandising issues</Title>
            {data.issueCount > 0 && <Anchor component={Link} to={reportsLink({ hasIssues: 'true' })} size="sm">See reports</Anchor>}
          </Group>
          <Text size="xs" c="dimmed" mb="sm">{data.issueCount} reported in submitted reports</Text>
          {data.issuesByCategory.length === 0 ? <Text size="sm" c="dimmed">None reported.</Text> : (
            <Stack gap="xs">
              {data.issuesByCategory.map((i) => (
                <div key={i.category}>
                  <Group justify="space-between" gap="xs"><Text size="sm">{issueCategoryLabels[i.category]}</Text><Text size="sm" fw={600}>{i.count}</Text></Group>
                  <Progress value={(i.count / data.issueCount) * 100} size="sm" color="orange" aria-hidden />
                </div>
              ))}
            </Stack>
          )}
        </Card>
      </SimpleGrid>

      <SimpleGrid cols={{ base: 1, md: 2 }} spacing="lg">
        <Card withBorder component="section" aria-label="Most often out of stock">
          <Title order={2} size="h5">Most often out of stock</Title>
          <Text size="xs" c="dimmed" mb="sm">Times reported Out of stock, top 5</Text>
          {data.topOutOfStockProducts.length === 0 ? <Text size="sm" c="dimmed">No product was reported out of stock.</Text> : (
            <Table verticalSpacing="xs" aria-label="Most often out of stock">
              <Table.Thead><Table.Tr><Table.Th>Product</Table.Th><Table.Th ta="right">Times</Table.Th></Table.Tr></Table.Thead>
              <Table.Tbody>
                {data.topOutOfStockProducts.map((p) => (
                  <Table.Tr key={p.productId}>
                    <Table.Td><Text size="sm" fw={500}>{p.name}</Text><Text size="xs" c="dimmed">{p.sku}</Text></Table.Td>
                    <Table.Td ta="right">{p.outOfStockCount}</Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          )}
        </Card>

        <Card withBorder component="section" aria-label="Completion by employee">
          <Title order={2} size="h5">Completion by employee</Title>
          <Text size="xs" c="dimmed" mb="sm">Submitted ÷ visits due by today. Lowest first.</Text>
          {data.employeeCompletion.length === 0 ? <Text size="sm" c="dimmed">No visits assigned.</Text> : (
            <Table verticalSpacing="xs" aria-label="Completion by employee">
              <Table.Thead>
                <Table.Tr><Table.Th>Employee</Table.Th><Table.Th>Completion</Table.Th><Table.Th ta="right">Overdue</Table.Th></Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {data.employeeCompletion.map((e) => (
                  <Table.Tr key={e.employeeId}>
                    <Table.Td><Anchor component={Link} to={`/employees/${e.employeeId}`} size="sm">{e.employeeName}</Anchor></Table.Td>
                    <Table.Td miw={140}>
                      {e.completionRate === null ? <Text size="sm" c="dimmed">Nothing due yet</Text> : (
                        <>
                          <Text size="sm">{Math.round(e.completionRate * 100)}% <Text span size="xs" c="dimmed">({e.submitted} of {e.dueVisits})</Text></Text>
                          <Progress value={e.completionRate * 100} size="sm" aria-hidden
                            color={e.completionRate >= 0.9 ? 'teal' : e.completionRate >= 0.6 ? 'yellow' : 'red'} />
                        </>
                      )}
                    </Table.Td>
                    <Table.Td ta="right">
                      {e.overdue > 0
                        ? <Anchor component={Link} to={linkTo('/visits', withoutState, { employeeId: e.employeeId, state: 'Overdue' })} size="sm" c="red" fw={600}>{e.overdue}</Anchor>
                        : <Text size="sm" c="dimmed">0</Text>}
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          )}
        </Card>
      </SimpleGrid>
    </Stack>
  );
}

function MetricCard({ label, value, color, to, hint, footer }: {
  label: string; value: number; color?: string; to?: string; hint?: string; footer?: ReactNode;
}) {
  const body = (
    <Card withBorder padding="md" h="100%" style={to ? { cursor: 'pointer' } : undefined}>
      <Text size="xs" c="dimmed" tt="uppercase" fw={600}>{label}</Text>
      <Text fz={28} fw={700} c={color ? `${color}.7` : undefined} lh={1.2}>{value}</Text>
      {footer}
    </Card>
  );
  if (!to) return body;
  return (
    <Tooltip label={hint} disabled={!hint} withArrow>
      <Anchor component={Link} to={to} underline="never" c="inherit" aria-label={`${label}: ${value}. Show these visits`}>{body}</Anchor>
    </Tooltip>
  );
}

function StockFigure({ label, count, total, color, to }: { label: string; count: number; total: number; color: string; to?: string }) {
  const content = (
    <>
      <Text size="xs" c="dimmed">{label}</Text>
      <Text fw={700} c={`${color}.7`}>{count} <Text span size="xs" c="dimmed" fw={400}>({Math.round((count / total) * 100)}%)</Text></Text>
    </>
  );
  return to
    ? <Anchor component={Link} to={to} underline="hover" c="inherit" aria-label={`${label}: ${count}. Show reports`}>{content}</Anchor>
    : <div>{content}</div>;
}
