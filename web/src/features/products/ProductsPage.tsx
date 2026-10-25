import { ActionIcon, Alert, Anchor, Badge, Button, Code, Group, Menu, Table, Text, Tooltip, VisuallyHidden } from '@mantine/core';
import { modals } from '@mantine/modals';
import { IconDots, IconFileSpreadsheet, IconPencil, IconPlayerPause, IconPlayerPlay, IconPlus } from '@tabler/icons-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { ApiError } from '../../api/client';
import { notifyError, notifySuccess, notifyWarning } from '../../components/feedback';
import { ActiveBadge, FormModal, Pager, SearchInput, StatusFilter} from '../../components/listing';
import { isActiveParam, useListParams } from '../../components/listParams';
import { ProductForm } from './ProductForm';
import { ProductThumb } from './ProductImageField';
import {
  useActivateProduct, useCreateProduct, useDeactivateProduct, useProductImport, useProducts, useRemoveProductImage,
  useUpdateProduct, useUploadProductImage, type Product,
} from './api';

const PAGE_SIZE = 20;

export function ProductsPage() {
  const { values, page, set } = useListParams(['search', 'category', 'status', 'import'] as const);
  const importId = Number(values.import) || undefined; // ?import=7: the products from one Excel import
  const products = useProducts({
    search: values.search, category: values.category, isActive: isActiveParam(values.status), importId, page, pageSize: PAGE_SIZE,
  });
  const importRecord = useProductImport(importId);
  const importLabel = importRecord.data?.fileName ?? `import #${importId}`;
  const onlyImportFilter = importId !== undefined && !values.search && !values.category && !values.status;

  const [editing, setEditing] = useState<Product | 'new' | null>(null);
  const create = useCreateProduct();
  const update = useUpdateProduct();
  const activate = useActivateProduct();
  const deactivate = useDeactivateProduct();
  const uploadImage = useUploadProductImage();
  const removeImage = useRemoveProductImage();
  const filtered = Boolean(values.search || values.category || values.status || importId);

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

      {importId !== undefined && (
        <Alert color="blue" variant="light" icon={<IconFileSpreadsheet size={18} />} mb="md">
          {importRecord.isError
            ? <>Import #{importId} was not found.</>
            : <>Showing only the products created by the import of <b>{importLabel}</b>.</>}{' '}
          <Anchor component="button" size="sm" onClick={() => set({ import: '' })}>Show all products</Anchor>
        </Alert>
      )}

      {products.isPending ? <LoadingState /> : products.isError ? <ErrorState error={products.error} onRetry={() => void products.refetch()} /> : (
        products.data.totalCount === 0 ? (onlyImportFilter && !importRecord.isError ? (
          // Imports made before products were linked to their import (migration LinkProductsToImports).
          <EmptyState title="No linked products for this import">
            Imports made before products were linked to their import don't record which products they created.
            Their products are still in the full list.
          </EmptyState>
        ) : (
          <EmptyState title={filtered ? 'No products match these filters' : 'No products yet'}>
            {filtered ? 'Try a different search or clear the filters.' : 'Add the products your team should check.'}
          </EmptyState>
        )) : (
          <>
            <Table.ScrollContainer minWidth={320}>
              <Table striped highlightOnHover verticalSpacing="sm" aria-label="Products">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th w={56}><VisuallyHidden>Image</VisuallyHidden></Table.Th>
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
                      <Table.Td><ProductThumb src={p.imageUrl} alt={p.name} /></Table.Td>
                      <Table.Td><Code>{p.sku}</Code></Table.Td>
                      <Table.Td fw={500}>
                        {p.name}
                        {p.importId !== null && (
                          <Tooltip label={`From ${p.importFileName ?? `import #${p.importId}`}: click to see that import's products`} withArrow>
                            <Badge component={Link} to={`/products?import=${p.importId}`} ml="xs" size="sm" variant="light" color="blue"
                              style={{ cursor: 'pointer' }} aria-label={`Imported from ${p.importFileName ?? `import #${p.importId}`}`}>
                              Imported
                            </Badge>
                          </Tooltip>
                        )}
                      </Table.Td>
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
            onSubmit={async ({ sku, ...rest }, image) => {
              const saved = editing === 'new'
                ? await create.mutateAsync({ sku, ...rest })
                : await update.mutateAsync({ id: editing.id, body: rest }); // SKU deliberately not sent
              const done = editing === 'new' ? `${saved.name} (${saved.sku}) created.` : 'Product updated.';
              setEditing(null);

              // The image needs the product's id, so it is saved second. If only the image fails, the
              // product is still saved: say so, and how to retry, instead of losing the other changes.
              try {
                if (image.kind === 'set') await uploadImage.mutateAsync({ id: saved.id, file: image.file });
                if (image.kind === 'remove') await removeImage.mutateAsync(saved.id);
                notifySuccess(done);
              } catch (error) {
                const reason = error instanceof ApiError ? (error.fieldErrors.file?.[0] ?? error.problem.detail ?? error.title) : 'Please try again.';
                notifyWarning(`${done.replace(/\.$/, '')}, but the image was not saved.`, `${reason} Open Edit to try the image again.`);
              }
            }}
          />
        )}
      </FormModal>
    </>
  );
}
