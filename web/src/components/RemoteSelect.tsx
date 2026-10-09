import { MultiSelect, Select, type ComboboxItem, type OptionsFilter } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import type { OptionSource } from './optionSources';

/**
 * Select whose options come from the API as you type, so it scales to thousands of stores or
 * products. Mantine's own filtering is switched off (the server already filtered), and the chosen
 * option is remembered so it stays visible when it isn't in the current search results.
 */

const serverFiltered: OptionsFilter<string> = ({ options }) => options;

function useOptions(source: OptionSource, search: string) {
  const [debounced] = useDebouncedValue(search, 250);
  return useQuery({
    queryKey: [source.entity, 'options', source.key, debounced],
    queryFn: () => source.search(debounced),
    placeholderData: keepPreviousData,
    staleTime: 30_000,
  });
}

/** Label for a value set from outside (e.g. ?employeeId= in the URL) that isn't in the options yet. */
function useLabelFor(source: OptionSource, value: string | null, known: boolean) {
  return useQuery({
    queryKey: [source.entity, 'options', 'one', value],
    queryFn: () => source.one!(value!),
    enabled: !!value && !known && !!source.one,
    staleTime: Infinity,
  });
}

function withSelected(options: ComboboxItem[], selected: ComboboxItem[]): ComboboxItem[] {
  const missing = selected.filter((s) => !options.some((o) => o.value === s.value));
  return [...missing, ...options];
}

interface CommonProps {
  source: OptionSource;
  label: string;
  placeholder?: string;
  error?: string;
  withAsterisk?: boolean;
  description?: string;
  w?: number | string | Record<string, number | string>;
}

export function RemoteSelect({ source, value, onChange, clearable, ...props }: CommonProps & {
  value: string | null;
  onChange: (value: string | null) => void;
  clearable?: boolean;
}) {
  const [search, setSearch] = useState('');
  const [chosen, setChosen] = useState<ComboboxItem | null>(null);

  // After choosing, Mantine shows the option's label in the input: don't search for that text.
  const query = chosen && search === chosen.label ? '' : search;
  const options = useOptions(source, query);

  const known = !!value && (chosen?.value === value || !!options.data?.some((o) => o.value === value));
  const outside = useLabelFor(source, value, known);

  const selected = [chosen?.value === value ? chosen : null, outside.data ?? null].filter((x): x is ComboboxItem => !!x);
  const data = withSelected(options.data ?? [], selected);

  return (
    <Select
      {...props}
      searchable
      clearable={clearable}
      searchValue={search}
      onSearchChange={setSearch}
      filter={serverFiltered}
      data={data}
      value={value}
      onChange={(v, option) => { setChosen(v ? option : null); onChange(v); }}
      nothingFoundMessage={options.isFetching ? 'Searching…' : 'No matches'}
      maxDropdownHeight={280}
    />
  );
}

export function RemoteMultiSelect({ source, value, onChange, ...props }: CommonProps & {
  value: string[];
  onChange: (value: string[]) => void;
}) {
  const [search, setSearch] = useState('');
  const [chosen, setChosen] = useState<ComboboxItem[]>([]);
  const options = useOptions(source, search);

  const data = withSelected(options.data ?? [], chosen.filter((c) => value.includes(c.value)));

  return (
    <MultiSelect
      {...props}
      searchable
      searchValue={search}
      onSearchChange={setSearch}
      filter={serverFiltered}
      data={data}
      value={value}
      onChange={(next) => {
        // Remember labels of everything chosen, so chips keep their names when the search changes.
        const all = [...chosen, ...(options.data ?? [])];
        setChosen(next.map((v) => all.find((o) => o.value === v)).filter((x): x is ComboboxItem => !!x));
        onChange(next);
      }}
      nothingFoundMessage={options.isFetching ? 'Searching…' : 'No matches'}
      maxDropdownHeight={280}
      hidePickedOptions
    />
  );
}
