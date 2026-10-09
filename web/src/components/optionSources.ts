import type { ComboboxItem } from '@mantine/core';
import { api } from '../api/client';
import type { Paged } from '../api/types';
import type { Employee, EmployeeDetails } from '../features/employees/api';
import type { Product } from '../features/products/api';
import type { Store } from '../features/stores/api';

/** Where a RemoteSelect gets its options: a server search, plus an optional lookup by id. */
export interface OptionSource {
  /** Cache prefix = the entity's own query key, so creating/editing a store also refreshes store options. */
  entity: 'stores' | 'employees' | 'products';
  key: string;
  search: (text: string) => Promise<ComboboxItem[]>;
  one?: (value: string) => Promise<ComboboxItem>;
}

const LIMIT = 20;

const storeItem = (s: Store): ComboboxItem => ({ value: String(s.id), label: `${s.name} — ${s.city}` });
const employeeItem = (e: Employee): ComboboxItem => ({ value: e.id, label: e.fullName });
const productItem = (p: Product): ComboboxItem => ({ value: String(p.id), label: `${p.name} (${p.sku})` });

/** activeOnly: for choosing what to ASSIGN (BR-1). Filters on lists include inactive ones too. */
export const storeOptions = (activeOnly: boolean): OptionSource => ({
  entity: 'stores',
  key: activeOnly ? 'active' : 'all',
  search: async (text) =>
    (await api<Paged<Store>>('/api/stores', { query: { search: text, isActive: activeOnly || undefined, pageSize: LIMIT } })).items.map(storeItem),
  one: async (id) => storeItem(await api<Store>(`/api/stores/${id}`)),
});

export const employeeOptions = (activeOnly: boolean): OptionSource => ({
  entity: 'employees',
  key: activeOnly ? 'active' : 'all',
  search: async (text) =>
    (await api<Paged<Employee>>('/api/employees', { query: { search: text, isActive: activeOnly || undefined, pageSize: LIMIT } })).items.map(employeeItem),
  one: async (id) => employeeItem((await api<EmployeeDetails>(`/api/employees/${id}`)).employee),
});

export const activeProductOptions: OptionSource = {
  entity: 'products',
  key: 'active',
  search: async (text) =>
    (await api<Paged<Product>>('/api/products', { query: { search: text, isActive: true, pageSize: LIMIT } })).items.map(productItem),
};
