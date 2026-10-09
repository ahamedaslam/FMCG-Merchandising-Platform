import { Badge } from '@mantine/core';
import type { StockStatus, VisitState } from '../features/visits/types';
import { stockStatusMeta, visitStateMeta } from './statusMeta';

const noTruncate = { label: { overflow: 'visible' } } as const;

export function VisitStateBadge({ state, size }: { state: VisitState; size?: 'sm' | 'md' | 'lg' }) {
  const meta = visitStateMeta[state];
  return <Badge color={meta.color} variant="light" size={size} styles={noTruncate}>{meta.label}</Badge>;
}

export function StockStatusBadge({ status }: { status: StockStatus | null }) {
  if (!status) return <Badge color="gray" variant="outline" styles={noTruncate}>Not checked</Badge>;
  const meta = stockStatusMeta[status];
  return <Badge color={meta.color} variant="light" styles={noTruncate}>{meta.label}</Badge>;
}
