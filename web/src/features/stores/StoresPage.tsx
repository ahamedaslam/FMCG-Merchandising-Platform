import { ActionIcon, Button, Group, Menu, Table, Text, VisuallyHidden } from '@mantine/core';
import { modals } from '@mantine/modals';
import { IconDots, IconPencil, IconPlayerPause, IconPlayerPlay, IconPlus } from '@tabler/icons-react';
import { useState } from 'react';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { notifyError, notifySuccess, notifyWarning } from '../../components/feedback';
import { ActiveBadge, FormModal, Pager, SearchInput, StatusFilter} from '../../components/listing';
import { isActiveParam, useListParams } from '../../components/listParams';
import { StoreForm } from './StoreForm';
import { useActivateStore, useCreateStore, useDeactivateStore, useStores, useUpdateStore, type Store } from './api';

const PAGE_SIZE = 20;

export function StoresPage() {
  const { values, page, set } = useListParams(['search', 'city', 'status'] as const);
  const stores = useStores({
    search: values.search, city: values.city, isActive: isActiveParam(values.status), page, pageSize: PAGE_SIZE,
  });

  const [editing, setEditing] = useState<Store | 'new' | null>(null);
  const create = useCreateStore();
  const update = useUpdateStore();
  const activate = useActivateStore();
  const deactivate = useDeactivateStore();

  const confirmDeactivate = (store: Store) =>
    modals.openConfirmModal({
      title: `Deactivate ${store.name}?`,
      children: <Text size="sm">No new visits can be assigned to an inactive store. Its history and reports are kept, and you can reactivate it later.</Text>,
      labels: { confirm: 'Deactivate', cancel: 'Cancel' },
      confirmProps: { color: 'red' },
      onConfirm: () => deactivate.mutate(store.id, {
        onSuccess: ({ openVisitCount }) => {
          notifySuccess(`${store.name} deactivated.`);
          if (openVisitCount > 0)
            notifyWarning('Open visits need a decision',
              `${openVisitCount} open visit(s) are still assigned to this store. Reschedule, reassign or cancel them under Visits → Needs reassignment.`);
        },
        onError: notifyError,
      }),
    });

  return (
    <>
      <PageHeader
        title="Stores"
        description="Retail outlets your field team visits."
        actions={<Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>New store</Button>}
      />

      <Group mb="md" align="flex-end" wrap="wrap" gap="sm">
        <SearchInput value={values.search} onChange={(search) => set({ search })} placeholder="Name, address or contact" />
        <SearchInput label="City" icon={false} width={160} value={values.city} onChange={(city) => set({ city })} placeholder="Any city" />
        <StatusFilter value={values.status} onChange={(status) => set({ status })} />
      </Group>

      {stores.isPending ? <LoadingState /> : stores.isError ? <ErrorState error={stores.error} onRetry={() => void stores.refetch()} /> : (
        stores.data.totalCount === 0 ? (
          <EmptyState title={values.search || values.city || values.status ? 'No stores match these filters' : 'No stores yet'}>
            {values.search || values.city || values.status ? 'Try a different search or clear the filters.' : 'Create the first store to start assigning visits.'}
          </EmptyState>
        ) : (
          <>
            <Table.ScrollContainer minWidth={320}>
              <Table striped highlightOnHover verticalSpacing="sm" aria-label="Stores">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Name</Table.Th>
                    <Table.Th visibleFrom="sm">Address</Table.Th>
                    <Table.Th>City</Table.Th>
                    <Table.Th visibleFrom="sm">Contact</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th w={48}><VisuallyHidden>Actions</VisuallyHidden></Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {stores.data.items.map((s) => (
                    <Table.Tr key={s.id}>
                      <Table.Td fw={500}>{s.name}</Table.Td>
                      <Table.Td visibleFrom="sm">{s.address}</Table.Td>
                      <Table.Td>{s.city}</Table.Td>
                      <Table.Td visibleFrom="sm">
                        {s.contactName ?? '—'}
                        {s.contactPhone && <Text size="xs" c="dimmed">{s.contactPhone}</Text>}
                      </Table.Td>
                      <Table.Td><ActiveBadge active={s.isActive} /></Table.Td>
                      <Table.Td>
                        <Menu position="bottom-end" withinPortal>
                          <Menu.Target>
                            <ActionIcon variant="subtle" color="gray" aria-label={`Actions for ${s.name}`}><IconDots size={18} /></ActionIcon>
                          </Menu.Target>
                          <Menu.Dropdown>
                            <Menu.Item leftSection={<IconPencil size={16} />} onClick={() => setEditing(s)}>Edit</Menu.Item>
                            {s.isActive ? (
                              <Menu.Item color="red" leftSection={<IconPlayerPause size={16} />} onClick={() => confirmDeactivate(s)}>Deactivate</Menu.Item>
                            ) : (
                              <Menu.Item leftSection={<IconPlayerPlay size={16} />} onClick={() =>
                                activate.mutate(s.id, { onSuccess: () => notifySuccess(`${s.name} activated.`), onError: notifyError })}>
                                Activate
                              </Menu.Item>
                            )}
                          </Menu.Dropdown>
                        </Menu>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <Pager result={stores.data} onPage={(p) => set({ page: p })} />
          </>
        )
      )}

      <FormModal opened={editing !== null} onClose={() => setEditing(null)} title={editing === 'new' ? 'New store' : 'Edit store'}>
        {editing !== null && (
          <StoreForm
            store={editing === 'new' ? undefined : editing}
            onCancel={() => setEditing(null)}
            onSubmit={async (body) => {
              if (editing === 'new') {
                const created = await create.mutateAsync(body);
                notifySuccess(`${created.name} created.`);
              } else {
                await update.mutateAsync({ id: editing.id, body });
                notifySuccess('Store updated.');
              }
              setEditing(null);
            }}
          />
        )}
      </FormModal>
    </>
  );
}
