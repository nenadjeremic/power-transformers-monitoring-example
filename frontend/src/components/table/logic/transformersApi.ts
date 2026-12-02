import { getJson } from '../../../api/http';
import type { Health, TableState } from './tableState';
import { toSearchParams } from './tableState';

export interface TransformerListItem {
  id: number;
  assetId: number;
  name: string;
  region: string | null;
  health: Health;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

const BASE = '/api/assets/power-transformers';

export function fetchTransformers(state: TableState, signal?: AbortSignal): Promise<PagedResult<TransformerListItem>> {
  const query = toSearchParams(state).toString();
  return getJson(query ? `${BASE}?${query}` : BASE, signal);
}

export function fetchRegions(signal?: AbortSignal): Promise<string[]> {
  return getJson(`${BASE}/regions`, signal);
}
