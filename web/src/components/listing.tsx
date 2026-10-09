import { Badge, Group, Modal, Pagination, Select, Text, TextInput } from '@mantine/core';
import { useDebouncedValue, useMediaQuery } from '@mantine/hooks';
import { IconSearch } from '@tabler/icons-react';
import { useEffect, useState, type ReactNode } from 'react';
import type { Paged } from '../api/types';

/** Search box that waits until typing pauses before changing the URL (and querying the API). */
export function SearchInput({ value, onChange, placeholder, label = 'Search', icon = true, width = 280 }: {
  value: string; onChange: (value: string) => void; placeholder?: string; label?: string; icon?: boolean; width?: number;
}) {
  const [text, setText] = useState(value);
  const [debounced] = useDebouncedValue(text, 300);

  // The URL changed from outside (Back button, a link): show its value. Adjusting state during
  // render is React's recommended alternative to a syncing effect.
  const [lastValue, setLastValue] = useState(value);
  if (value !== lastValue) {
    setLastValue(value);
    if (text.trim() !== value) setText(value);
  }

  // Typing paused: push the text to the URL (which triggers the API query).
  useEffect(() => {
    if (debounced.trim() !== value) onChange(debounced.trim());
  }, [debounced]); // eslint-disable-line react-hooks/exhaustive-deps -- only react to the debounced text

  return (
    <TextInput
      label={label}
      placeholder={placeholder}
      leftSection={icon ? <IconSearch size={16} /> : undefined}
      value={text}
      onChange={(e) => setText(e.currentTarget.value)}
      w={{ base: '100%', sm: width }}
    />
  );
}

export function StatusFilter({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  return (
    <Select
      label="Status"
      data={[{ value: '', label: 'All' }, { value: 'active', label: 'Active' }, { value: 'inactive', label: 'Inactive' }]}
      value={value}
      onChange={(v) => onChange(v ?? '')}
      allowDeselect={false}
      w={{ base: '100%', sm: 140 }}
    />
  );
}

export function ActiveBadge({ active }: { active: boolean }) {
  // A non-truncating label keeps narrow table columns from squeezing it to "INAC…".
  return (
    <Badge variant="light" color={active ? 'teal' : 'gray'} styles={{ label: { overflow: 'visible' } }}>
      {active ? 'Active' : 'Inactive'}
    </Badge>
  );
}

/** "Showing 21–40 of 57" plus page buttons. */
export function Pager<T>({ result, onPage }: { result: Paged<T>; onPage: (page: number) => void }) {
  if (result.totalCount === 0) return null;
  const first = (result.page - 1) * result.pageSize + 1;
  const last = first + result.items.length - 1;
  return (
    <Group justify="space-between" mt="md" wrap="wrap" gap="xs">
      <Text size="sm" c="dimmed">Showing {first}–{last} of {result.totalCount}</Text>
      {result.totalPages > 1 && (
        <Pagination total={result.totalPages} value={result.page} onChange={onPage} size="sm" getControlProps={(control) =>
          ({ 'aria-label': control === 'previous' ? 'Previous page' : control === 'next' ? 'Next page' : undefined })} />
      )}
    </Group>
  );
}

/** Forms open in a dialog; on phones it takes the whole screen. */
export function FormModal({ opened, onClose, title, children }: {
  opened: boolean; onClose: () => void; title: string; children: ReactNode;
}) {
  const phone = useMediaQuery('(max-width: 48em)');
  return (
    <Modal opened={opened} onClose={onClose} title={title} fullScreen={phone} size="lg" closeOnClickOutside={false}>
      {children}
    </Modal>
  );
}
