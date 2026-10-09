import { Anchor, Button, Group, Table, VisuallyHidden } from '@mantine/core';
import { IconUserPlus } from '@tabler/icons-react';
import { Link } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { ActiveBadge, Pager, SearchInput, StatusFilter} from '../../components/listing';
import { isActiveParam, useListParams } from '../../components/listParams';
import { useEmployees } from './api';
import { useEmployeeActions } from './useEmployeeActions';

const PAGE_SIZE = 20;

export function EmployeesPage() {
  const { values, page, set } = useListParams(['search', 'status'] as const);
  const employees = useEmployees({ search: values.search, isActive: isActiveParam(values.status), page, pageSize: PAGE_SIZE });
  const actions = useEmployeeActions();
  const filtered = Boolean(values.search || values.status);

  return (
    <>
      <PageHeader
        title="Employees"
        description="Field employees who carry out store visits."
        actions={<Button leftSection={<IconUserPlus size={16} />} onClick={actions.startCreate}>Register employee</Button>}
      />

      <Group mb="md" align="flex-end" wrap="wrap" gap="sm">
        <SearchInput value={values.search} onChange={(search) => set({ search })} placeholder="Name, email or phone" />
        <StatusFilter value={values.status} onChange={(status) => set({ status })} />
      </Group>

      {employees.isPending ? <LoadingState /> : employees.isError ? <ErrorState error={employees.error} onRetry={() => void employees.refetch()} /> : (
        employees.data.totalCount === 0 ? (
          <EmptyState title={filtered ? 'No employees match these filters' : 'No field employees yet'}>
            {filtered ? 'Try a different search or clear the filters.' : 'Register your first field employee.'}
          </EmptyState>
        ) : (
          <>
            <Table.ScrollContainer minWidth={320}>
              <Table striped highlightOnHover verticalSpacing="sm" aria-label="Employees">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Name</Table.Th>
                    <Table.Th visibleFrom="sm">Email</Table.Th>
                    <Table.Th visibleFrom="sm">Phone</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th w={48}><VisuallyHidden>Actions</VisuallyHidden></Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {employees.data.items.map((e) => (
                    <Table.Tr key={e.id}>
                      <Table.Td fw={500}><Anchor component={Link} to={`/employees/${e.id}`}>{e.fullName}</Anchor></Table.Td>
                      <Table.Td visibleFrom="sm">{e.email}</Table.Td>
                      <Table.Td visibleFrom="sm">{e.phoneNumber ?? '—'}</Table.Td>
                      <Table.Td><ActiveBadge active={e.isActive} /></Table.Td>
                      <Table.Td>{actions.menu(e)}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <Pager result={employees.data} onPage={(p) => set({ page: p })} />
          </>
        )
      )}

      {actions.dialogs}
    </>
  );
}
