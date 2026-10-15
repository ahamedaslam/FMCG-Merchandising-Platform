import { ActionIcon, Anchor, Button, Code, Group, Menu, Table, Text, VisuallyHidden } from '@mantine/core';
import { modals } from '@mantine/modals';
import { IconDots, IconFileSpreadsheet, IconPencil, IconPlayerPause, IconPlayerPlay, IconPlus } from '@tabler/icons-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { notifyError, notifySuccess } from '../../components/feedback';
import { ActiveBadge, FormModal, Pager, SearchInput, StatusFilter} from '../../components/listing';
import { isActiveParam, useListParams } from '../../components/listParams';
import { ProductForm } from './ProductForm';
import { useActivateProduct, useCreateProduct, useDeactivateProduct, useProducts, useUpdateProduct, type Product } from './api';

const PAGE_SIZE = 20;

export function ProductsPage() {
  const { values, page, set } = useListParams(['search', 'category', 'status'] as const);
  const products = useProducts({
    search: values.search, category: values.category, isActive: isActiveParam(values.status), page, pageSize: PAGE_SIZE,
  });

  const [editing, setEditing] = useState<Product | 'new' | null>(null);
  const create = useCreateProduct();
  const update = useUpdateProduct();
  const activate = useActivateProduct();
  const deactivate = useDeactivateProduct();
  const filtered = Boolean(values.search || values.category || values.status);

  const confirmDeactivate = (p: Product) =>
    modals.openConfirmModal({
      title: `Deactivate ${p.name}?`,
      children: <Text size="sm">It can no longer be added to new visits. Visits that already include it, and past reports, are unchanged.</Text>,
      labels: { confirm: 'Deactivate', cancel: 'Cancel' },
      confirmProps: { color: 'red' },
      onConfirm: () => deactivate.mutate(p.id, { onSuccess: () => notifySuccess(`${p.name} deactivated.`), onError: notifyError }),
    });

  return (
    <>
      <PageHeader
        title="Products"
        description="The client's product master: what field employees check on the shelf."
        actions={<>
          <Button component={Link} to="/products/import" variant="default" leftSection={<IconFileSpreadsheet size={16} />}>Import from Excel</Button>
          <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing('new')}>New product</Button>
        </>}
      />

      <Group mb="md" align="flex-end" wrap="wrap" gap="sm">
        <SearchInput value={values.search} onChange={(search) => set({ search })} placeholder="SKU, name or brand" />
        <SearchInput label="Category" icon={false} width={180} value={values.category} onChange={(category) => set({ category })} placeholder="Any category" />
        <StatusFilter value={values.status} onChange={(status) => set({ status })} />
      </Group>

      {products.isPending ? <LoadingState /> : products.isError ? <ErrorState error={products.error} onRetry={() => void products.refetch()} /> : (
        products.data.totalCount === 0 ? (
          <EmptyState title={filtered ? 'No products match these filters' : 'No products yet'}>
            {filtered ? 'Try a different search or clear the filters.' : 'Add the products your team should check.'}
          </EmptyState>
        ) : (
          <>
            <Table.ScrollContainer minWidth={320}>
              <Table striped highlightOnHover verticalSpacing="sm" aria-label="Products">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>SKU</Table.Th>
                    <Table.Th>Name</Table.Th>
                    <Table.Th visibleFrom="sm">Brand</Table.Th>
                    <Table.Th visibleFrom="sm">Category</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th w={48}><VisuallyHidden>Actions</VisuallyHidden></Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {products.data.items.map((p) => (
                    <Table.Tr key={p.id}>
                      <Table.Td><Code>{p.sku}</Code></Table.Td>
                      <Table.Td fw={500}>{p.name}</Table.Td>
                      <Table.Td visibleFrom="sm">{p.brand ?? '—'}</Table.Td>
                      <Table.Td visibleFrom="sm">{p.category ?? '—'}</Table.Td>
                      <Table.Td><ActiveBadge active={p.isActive} /></Table.Td>
                      <Table.Td>
                        <Menu position="bottom-end" withinPortal>
                          <Menu.Target>
                            <ActionIcon variant="subtle" color="gray" aria-label={`Actions for ${p.name}`}><IconDots size={18} /></ActionIcon>
                          </Menu.Target>
                          <Menu.Dropdown>
                            <Menu.Item leftSection={<IconPencil size={16} />} onClick={() => setEditing(p)}>Edit</Menu.Item>
                            {p.isActive ? (
                              <Menu.Item color="red" leftSection={<IconPlayerPause size={16} />} onClick={() => confirmDeactivate(p)}>Deactivate</Menu.Item>
                            ) : (
                              <Menu.Item leftSection={<IconPlayerPlay size={16} />} onClick={() =>
                                activate.mutate(p.id, { onSuccess: () => notifySuccess(`${p.name} activated.`), onError: notifyError })}>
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
            <Pager result={products.data} onPage={(pg) => set({ page: pg })} />
          </>
        )
      )}

      <FormModal opened={editing !== null} onClose={() => setEditing(null)} title={editing === 'new' ? 'New product' : 'Edit product'}>
        {editing === 'new' && (
          <Text size="sm" c="dimmed" mb="md">
            Adding many products? <Anchor component={Link} to="/products/import">Import from Excel</Anchor>
          </Text>
        )}
        {editing !== null && (
          <ProductForm
            product={editing === 'new' ? undefined : editing}
            onCancel={() => setEditing(null)}
            onSubmit={async ({ sku, ...rest }) => {
              if (editing === 'new') {
                const created = await create.mutateAsync({ sku, ...rest });
                notifySuccess(`${created.name} (${created.sku}) created.`);
              } else {
                await update.mutateAsync({ id: editing.id, body: rest }); // SKU deliberately not sent
                notifySuccess('Product updated.');
              }
              setEditing(null);
            }}
          />
        )}
      </FormModal>
    </>
  );
}
