import { useSearchParams } from 'react-router';

/**
 * List filters live in the URL (?search=abc&status=active&page=2), so Back/Forward, refresh and
 * shared links all reproduce exactly the same list.
 */
export function useListParams<K extends string>(keys: readonly K[]) {
  const [params, setParams] = useSearchParams();

  const values = Object.fromEntries(keys.map((k) => [k, params.get(k) ?? ''])) as Record<K, string>;
  const page = Math.max(1, Number(params.get('page')) || 1);

  /** Changing a filter returns to page 1; changing the page keeps the filters. */
  const set = (patch: Partial<Record<K | 'page', string | number>>) =>
    setParams((current) => {
      const next = new URLSearchParams(current);
      for (const [key, value] of Object.entries(patch)) {
        if (value === '' || value === undefined || value === null) next.delete(key);
        else next.set(key, String(value));
      }
      if (!('page' in patch)) next.delete('page');
      return next;
    }, { replace: true });

  return { values, page, set };
}

/** "active" | "inactive" | "" (all) → the API's isActive=true/false/omitted. */
export const isActiveParam = (status: string): boolean | undefined =>
  status === 'active' ? true : status === 'inactive' ? false : undefined;
