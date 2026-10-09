import { Button, Card, Group, Loader, SimpleGrid, Stack, Text, Textarea } from '@mantine/core';
import { IconCheck } from '@tabler/icons-react';
import { useState } from 'react';
import { stockStatusMeta } from '../../components/statusMeta';
import { notifyError } from '../../components/feedback';
import type { ProductCheck, StockStatus } from '../visits/types';
import { useRecordCheck } from './api';
import { needsNote } from './rules';

const statuses: StockStatus[] = ['Available', 'LowStock', 'OutOfStock'];

/**
 * One product on the shelf. A tap on a status saves immediately (a draft: it can be changed until
 * submit). Low / Out of stock ask for a note, which saves when the field loses focus.
 */
export function ProductCheckCard({ visitId, check }: { visitId: number; check: ProductCheck }) {
  const record = useRecordCheck(visitId);
  const [note, setNote] = useState(check.note ?? '');
  const status = check.stockStatus;
  const missingNote = needsNote(status) && note.trim() === '';

  const save = (stockStatus: StockStatus, noteText: string) =>
    record.mutate({ productId: check.productId, stockStatus, note: noteText.trim() || null }, { onError: notifyError });

  return (
    <Card withBorder padding="md" aria-label={check.productName} component="section">
      <Stack gap="sm">
        <Group justify="space-between" wrap="nowrap" align="flex-start">
          <div style={{ minWidth: 0 }}>
            <Text fw={600}>{check.productName}</Text>
            <Text size="xs" c="dimmed">{check.sku}</Text>
          </div>
          {record.isPending
            ? <Loader size="xs" aria-label="Saving" />
            : status && <IconCheck size={18} color="var(--mantine-color-teal-6)" aria-label="Saved" />}
        </Group>

        <SimpleGrid cols={3} spacing="xs" role="group" aria-label={`Stock status for ${check.productName}`}>
          {statuses.map((s) => (
            <Button
              key={s}
              size="md"
              px={4}
              color={stockStatusMeta[s].color}
              variant={status === s ? 'filled' : 'default'}
              aria-pressed={status === s}
              onClick={() => status !== s && save(s, note)}
              styles={{ label: { whiteSpace: 'normal', lineHeight: 1.15, fontSize: 'var(--mantine-font-size-sm)' } }}
            >
              {stockStatusMeta[s].label}
            </Button>
          ))}
        </SimpleGrid>

        {(needsNote(status) || note) && (
          <Textarea
            label="Note"
            placeholder={status === 'OutOfStock' ? 'e.g. Shelf empty, none in the storeroom' : 'e.g. Two units left'}
            autosize
            minRows={2}
            maxLength={1000}
            value={note}
            onChange={(e) => setNote(e.currentTarget.value)}
            onBlur={() => { if (status && note.trim() !== (check.note ?? '')) save(status, note); }}
            withAsterisk
            // Guidance, not an error: Ahmed is still working. The submit check reports it if left empty.
            description={missingNote ? 'Required for low or out-of-stock products.' : undefined}
          />
        )}
      </Stack>
    </Card>
  );
}
