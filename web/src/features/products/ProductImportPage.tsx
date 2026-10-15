import {
  Alert, Anchor, Badge, Button, Code, FileButton, Group, List, Paper, Stack, Switch, Table, Text, Title, VisuallyHidden,
} from '@mantine/core';
import { IconAlertCircle, IconArrowLeft, IconFileSpreadsheet, IconUpload } from '@tabler/icons-react';
import { useRef, useState } from 'react';
import { Link } from 'react-router';
import { ApiError } from '../../api/client';
import { PageHeader } from '../../components/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/QueryStates';
import { notifyError, notifySuccess } from '../../components/feedback';
import { formatDateTime } from '../../components/format';
import { Pager } from '../../components/listing';
import { useListParams } from '../../components/listParams';
import { useImportProducts, useProductImports } from './api';
import {
  MAX_ROWS, mapServerErrors, readProductFile, toRequestRows, type ImportRow, type ParseResult, type ServerRowErrors,
} from './importParser';

const HISTORY_PAGE_SIZE = 10;

/**
 * Import products from an Excel file: the browser reads the file and shows a preview with the
 * problems it can spot; the server checks everything again and saves all rows or none.
 */
export function ProductImportPage() {
  const [fileName, setFileName] = useState<string | null>(null);
  const [parsing, setParsing] = useState(false);
  const [parsed, setParsed] = useState<ParseResult | null>(null);
  const [serverErrors, setServerErrors] = useState<ServerRowErrors | null>(null);
  const [onlyProblems, setOnlyProblems] = useState(false);
  const resetPicker = useRef<() => void>(null);
  const latestPick = useRef(0);
  const importProducts = useImportProducts();

  const pickFile = async (file: File | null) => {
    resetPicker.current?.(); // so picking the same (fixed) file again still counts as a change
    if (!file) return;
    const pick = ++latestPick.current;
    setFileName(file.name);
    setParsed(null);
    setServerErrors(null);
    setOnlyProblems(false);
    setParsing(true);
    const result = await readProductFile(file);
    if (pick !== latestPick.current) return; // a newer file was picked meanwhile
    setParsed(result);
    setParsing(false);
  };

  const rows = parsed?.rows ?? [];
  const problemsOf = (row: ImportRow, i: number) => [...row.problems, ...(serverErrors?.byIndex[i] ?? [])];
  const problemCount = rows.filter((row, i) => problemsOf(row, i).length > 0).length;

  const submit = () => {
    setServerErrors(null);
    importProducts.mutate({ fileName, rows: toRequestRows(rows) }, {
      onSuccess: ({ created }) => {
        notifySuccess(`${created} ${created === 1 ? 'product' : 'products'} imported.`);
        setFileName(null);
        setParsed(null);
      },
      onError: (error) => {
        // 400 = the server found problems in the rows; nothing was saved. Show them on the rows.
        if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0)
          setServerErrors(mapServerErrors(error.fieldErrors));
        else notifyError(error);
      },
    });
  };

  return (
    <>
      <PageHeader
        title="Import products"
        description="Add many products at once from an Excel file."
        actions={<Button component={Link} to="/products" variant="default" leftSection={<IconArrowLeft size={16} />}>Back to products</Button>}
      />

      <Paper withBorder p="md" mb="lg">
        <Stack gap="sm">
          <Text size="sm">
            Use the <b>first sheet</b> of an <b>.xlsx</b> file (up to 2 MB, {MAX_ROWS} products). Row 1 holds the column
            headings <Code>Sku</Code> and <Code>Name</Code> (required), and optionally <Code>Brand</Code> and <Code>Category</Code>.
            Other columns are ignored. Nothing is saved until you press Import, and then either every row is saved or none.
          </Text>
          <Group gap="sm">
            <FileButton onChange={(file) => void pickFile(file)} accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
              resetRef={resetPicker} inputProps={{ 'aria-label': 'Excel file' }}>
              {(props) => (
                <Button {...props} variant="light" leftSection={<IconFileSpreadsheet size={16} />} disabled={importProducts.isPending}>
                  {fileName ? 'Choose another file' : 'Choose Excel file'}
                </Button>
              )}
            </FileButton>
            {fileName && <Text size="sm" c="dimmed">{fileName}</Text>}
          </Group>
        </Stack>
      </Paper>

      {parsing && <LoadingState label="Reading the file…" />}
      {parsed?.error && (
        <Alert color="red" icon={<IconAlertCircle size={18} />} role="alert" title="This file cannot be imported" mb="lg">
          {parsed.error}
        </Alert>
      )}

      {rows.length > 0 && (
        <Stack gap="sm" mb="xl">
          {serverErrors && (
            <Alert color="red" icon={<IconAlertCircle size={18} />} role="alert" title="Nothing was imported">
              <Stack gap="xs">
                <Text size="sm">The server found problems in the rows marked below. Fix them in Excel, save, and choose the file again.</Text>
                {serverErrors.other.length > 0 && <List size="sm">{serverErrors.other.map((m) => <List.Item key={m}>{m}</List.Item>)}</List>}
              </Stack>
            </Alert>
          )}

          <Group justify="space-between" wrap="wrap" gap="sm">
            <Text fw={500}>{rows.length} {rows.length === 1 ? 'row' : 'rows'}, {problemCount} with problems</Text>
            <Group gap="md">
              {problemCount > 0 && (
                <Switch label="Show only rows with problems" checked={onlyProblems} onChange={(e) => setOnlyProblems(e.currentTarget.checked)} />
              )}
              <Button leftSection={<IconUpload size={16} />} onClick={submit} disabled={problemCount > 0} loading={importProducts.isPending}>
                Import {rows.length} {rows.length === 1 ? 'product' : 'products'}
              </Button>
            </Group>
          </Group>

          <Table.ScrollContainer minWidth={320}>
            <Table striped verticalSpacing="xs" aria-label="Rows to import">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th w={60}>Row</Table.Th>
                  <Table.Th>SKU</Table.Th>
                  <Table.Th>Name</Table.Th>
                  <Table.Th visibleFrom="sm">Brand</Table.Th>
                  <Table.Th visibleFrom="sm">Category</Table.Th>
                  <Table.Th>Status</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {rows.map((row, i) => {
                  const problems = problemsOf(row, i);
                  if (onlyProblems && problems.length === 0) return null;
                  return (
                    <Table.Tr key={row.excelRow} bg={problems.length > 0 ? 'var(--mantine-color-red-light)' : undefined}>
                      <Table.Td>{row.excelRow}</Table.Td>
                      <Table.Td>{row.sku ? <Code>{row.sku}</Code> : '—'}</Table.Td>
                      <Table.Td>{row.name || '—'}</Table.Td>
                      <Table.Td visibleFrom="sm">{row.brand ?? '—'}</Table.Td>
                      <Table.Td visibleFrom="sm">{row.category ?? '—'}</Table.Td>
                      <Table.Td>
                        {problems.length === 0 ? <Badge variant="light" color="teal">OK</Badge> : (
                          <List size="sm" c="red">{problems.map((p) => <List.Item key={p}>{p}</List.Item>)}</List>
                        )}
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      )}

      <ImportHistory />
    </>
  );
}

function ImportHistory() {
  const { page, set } = useListParams([] as const);
  const imports = useProductImports({ page, pageSize: HISTORY_PAGE_SIZE });

  return (
    <section aria-labelledby="import-history">
      <Title order={2} size="h4" mb="sm" id="import-history">Import history</Title>
      {imports.isPending ? <LoadingState /> : imports.isError ? <ErrorState error={imports.error} onRetry={() => void imports.refetch()} /> : (
        imports.data.totalCount === 0 ? (
          <EmptyState title="No imports yet">Products imported from Excel will be listed here.</EmptyState>
        ) : (
          <>
            <Table.ScrollContainer minWidth={320}>
              <Table striped verticalSpacing="sm" aria-label="Import history">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>File</Table.Th>
                    <Table.Th>Rows</Table.Th>
                    <Table.Th visibleFrom="sm">Imported by</Table.Th>
                    <Table.Th>Date</Table.Th>
                    <Table.Th><VisuallyHidden>Products</VisuallyHidden></Table.Th>
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {imports.data.items.map((i) => (
                    <Table.Tr key={i.id}>
                      <Table.Td>{i.fileName ?? '—'}</Table.Td>
                      <Table.Td>{i.rowCount}</Table.Td>
                      <Table.Td visibleFrom="sm">{i.importedByName}</Table.Td>
                      <Table.Td>{formatDateTime(i.importedAt)}</Table.Td>
                      <Table.Td>
                        <Anchor component={Link} to={`/products?import=${i.id}`} size="sm"
                          aria-label={`View products from ${i.fileName ?? `import #${i.id}`}`}>
                          View products
                        </Anchor>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
            <Pager result={imports.data} onPage={(pg) => set({ page: pg })} />
          </>
        )
      )}
    </section>
  );
}
