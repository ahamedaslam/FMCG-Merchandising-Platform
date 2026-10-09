import { Anchor, Badge, Card, Group, List, SimpleGrid, Stack, Table, Text, Title } from '@mantine/core';
import { IconAlertTriangle } from '@tabler/icons-react';
import { StockStatusBadge } from '../../components/badges';
import { EmptyState } from '../../components/QueryStates';
import { formatDate, formatDateTime } from '../../components/format';
import { issueCategoryLabels, type VisitDetails } from './types';

/** Read-only building blocks of a visit, shared by the manager's visit page and the report page. */

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <Text size="xs" c="dimmed" tt="uppercase" fw={600}>{label}</Text>
      <Text size="sm" component="div">{children}</Text>
    </div>
  );
}

export function VisitOverview({ visit }: { visit: VisitDetails }) {
  const s = visit.store;
  return (
    <SimpleGrid cols={{ base: 1, md: 3 }} mb="lg">
      <Card withBorder>
        <Stack gap="sm">
          <Title order={2} size="h5">Store</Title>
          <Field label="Name">{s.name}{!s.isActive && <Badge ml="xs" size="xs" color="gray">Inactive</Badge>}</Field>
          <Field label="Address">{s.address}, {s.city}</Field>
          <Field label="Contact">{s.contactName ?? '—'}{s.contactPhone && <> · <Anchor href={`tel:${s.contactPhone}`} size="sm">{s.contactPhone}</Anchor></>}</Field>
        </Stack>
      </Card>
      <Card withBorder>
        <Stack gap="sm">
          <Title order={2} size="h5">Assignment</Title>
          <Field label="Planned date">{formatDate(visit.plannedDate)}</Field>
          <Field label="Field employee">{visit.employee.fullName}</Field>
          <Field label="Assigned by">{visit.createdBy.fullName} · {formatDateTime(visit.createdAt)}</Field>
        </Stack>
      </Card>
      <Card withBorder>
        <Stack gap="sm">
          <Title order={2} size="h5">Execution</Title>
          <Field label="Started">{formatDateTime(visit.startedAt)}</Field>
          <Field label="Submitted">{formatDateTime(visit.submittedAt)}</Field>
          {visit.cancellation && (
            <Field label="Cancelled">
              {formatDateTime(visit.cancellation.cancelledAt)} by {visit.cancellation.cancelledBy.fullName}
              <Text size="sm" c="dimmed">“{visit.cancellation.reason}”</Text>
            </Field>
          )}
        </Stack>
      </Card>
    </SimpleGrid>
  );
}

export function VisitTexts({ visit }: { visit: VisitDetails }) {
  if (!visit.instructions && !visit.employeeNotes) return null;
  return (
    <SimpleGrid cols={{ base: 1, md: 2 }} mb="lg">
      {visit.instructions && (
        <Card withBorder>
          <Title order={2} size="h5" mb="xs">Instructions</Title>
          <Text size="sm" style={{ whiteSpace: 'pre-wrap' }}>{visit.instructions}</Text>
        </Card>
      )}
      {visit.employeeNotes && (
        <Card withBorder>
          <Title order={2} size="h5" mb="xs">Employee observations</Title>
          <Text size="sm" style={{ whiteSpace: 'pre-wrap' }}>{visit.employeeNotes}</Text>
        </Card>
      )}
    </SimpleGrid>
  );
}

export function ProductChecksTable({ visit }: { visit: VisitDetails }) {
  const checked = visit.productChecks.filter((c) => c.stockStatus).length;
  return (
    <Card withBorder mb="lg">
      <Group justify="space-between" mb="sm">
        <Title order={2} size="h5">Product checks</Title>
        <Text size="sm" c="dimmed">{checked} of {visit.productChecks.length} checked</Text>
      </Group>
      <Table.ScrollContainer minWidth={480}>
        <Table verticalSpacing="sm" aria-label="Product checks">
          <Table.Thead>
            <Table.Tr>
              <Table.Th>Product</Table.Th>
              <Table.Th>Result</Table.Th>
              <Table.Th>Note</Table.Th>
              <Table.Th visibleFrom="sm">Checked at</Table.Th>
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {visit.productChecks.map((c) => (
              <Table.Tr key={c.productId}>
                <Table.Td>
                  <Text size="sm" fw={500}>{c.productName}</Text>
                  <Text size="xs" c="dimmed">{c.sku}</Text>
                </Table.Td>
                <Table.Td><StockStatusBadge status={c.stockStatus} /></Table.Td>
                <Table.Td><Text size="sm">{c.note ?? '—'}</Text></Table.Td>
                <Table.Td visibleFrom="sm"><Text size="sm">{formatDateTime(c.checkedAt)}</Text></Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
    </Card>
  );
}

export function IssuesList({ visit }: { visit: VisitDetails }) {
  return (
    <Card withBorder mb="lg">
      <Title order={2} size="h5" mb="sm">Merchandising issues</Title>
      {visit.issues.length === 0 ? (
        <EmptyState title="No issues reported" />
      ) : (
        <List spacing="sm" icon={<IconAlertTriangle size={16} color="var(--mantine-color-orange-6)" />} center>
          {visit.issues.map((i) => (
            <List.Item key={i.id}>
              <Text size="sm" fw={500}>
                {issueCategoryLabels[i.category]}{i.productName && <Text span c="dimmed" fw={400}> · {i.productName}</Text>}
              </Text>
              <Text size="sm">{i.description}</Text>
            </List.Item>
          ))}
        </List>
      )}
    </Card>
  );
}
