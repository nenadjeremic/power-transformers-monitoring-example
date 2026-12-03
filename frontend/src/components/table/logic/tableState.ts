// State of the transformer table, kept in the page URL so that a link reproduces the same view.
// The URL uses the API's query parameter names, so the same string is sent to the API.

export const HEALTH_VALUES = ['Excellent', 'Good', 'Fair', 'Poor', 'Critical'] as const;
export type Health = (typeof HEALTH_VALUES)[number];

export const SORT_FIELDS = ['name', 'region', 'health'] as const;
export type SortField = (typeof SORT_FIELDS)[number];
export type SortDirection = 'asc' | 'desc';

/** Page sizes offered in the UI; the API allows at most 100. */
export const PAGE_SIZES = [10, 25, 50, 100] as const;

/** Mirrors the API limits, so a hand-edited URL cannot produce a request the API rejects. */
export const MAX_SEARCH_LENGTH = 100;
export const MAX_REGIONS = 50;

/** The URL parameters of the table; the rest of the URL belongs to other parts of the page. */
export const TABLE_URL_KEYS = ['search', 'region', 'health', 'sort', 'dir', 'page', 'pageSize'] as const;

export interface TableState {
  search: string;
  regions: string[];
  health: Health[];
  sort: SortField;
  dir: SortDirection;
  page: number;
  pageSize: number;
}

export function defaultTableState(): TableState {
  return { search: '', regions: [], health: [], sort: 'name', dir: 'asc', page: 1, pageSize: 25 };
}

/** Reads the state from URL parameters; missing or invalid values fall back to the defaults. */
export function parseTableState(params: URLSearchParams): TableState {
  const state = defaultTableState();

  state.search = (params.get('search') ?? '').trim().slice(0, MAX_SEARCH_LENGTH);

  state.regions = unique(params.getAll('region').map((r) => r.trim()).filter((r) => r !== '')).slice(0, MAX_REGIONS);

  // Keep the canonical order, so that the same selection always gives the same URL.
  const health = new Set(params.getAll('health'));
  state.health = HEALTH_VALUES.filter((h) => health.has(h));

  const sort = params.get('sort');
  if (isOneOf(SORT_FIELDS, sort)) {
    state.sort = sort;
  }

  if (params.get('dir') === 'desc') {
    state.dir = 'desc';
  }

  const page = Number(params.get('page'));
  if (Number.isInteger(page) && page >= 1) {
    state.page = page;
  }

  const pageSize = Number(params.get('pageSize'));
  if (isOneOf(PAGE_SIZES, pageSize)) {
    state.pageSize = pageSize;
  }

  return state;
}

/** Writes the state as URL parameters, leaving out the values that equal the defaults. */
export function toSearchParams(state: TableState): URLSearchParams {
  const defaults = defaultTableState();
  const params = new URLSearchParams();

  const search = state.search.trim();
  if (search !== '') params.set('search', search);
  for (const region of state.regions) params.append('region', region);
  for (const health of HEALTH_VALUES.filter((h) => state.health.includes(h))) params.append('health', health);
  if (state.sort !== defaults.sort) params.set('sort', state.sort);
  if (state.dir !== defaults.dir) params.set('dir', state.dir);
  if (state.page !== defaults.page) params.set('page', String(state.page));
  if (state.pageSize !== defaults.pageSize) params.set('pageSize', String(state.pageSize));

  return params;
}

/** True when any search or filter narrows the list. */
export function hasFilters(state: TableState): boolean {
  return state.search.trim() !== '' || state.regions.length > 0 || state.health.length > 0;
}

export function totalPages(total: number, pageSize: number): number {
  return Math.max(1, Math.ceil(total / pageSize));
}

function unique<T>(values: T[]): T[] {
  return [...new Set(values)];
}

function isOneOf<T>(values: readonly T[], value: unknown): value is T {
  return values.includes(value as T);
}
