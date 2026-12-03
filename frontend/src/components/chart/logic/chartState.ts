// State of the voltage chart, kept in the page URL next to the table's. Like the table, the URL uses the API's
// parameter names and values, so the chart's part of the URL is the API request.

export const BUCKETS = ['hour', 'day', 'week'] as const;
export type Bucket = (typeof BUCKETS)[number];
export const BUCKET_LABELS: Record<Bucket, string> = { hour: 'Hourly', day: 'Daily', week: 'Weekly' };

/** Mirror the API limits, so that the page explains a limit instead of sending a request the API rejects. */
export const MAX_TRANSFORMERS = 10;
export const MAX_RANGE_DAYS: Record<Bucket, number> = { hour: 31, day: 366, week: 366 };

/** The URL parameters of the chart; the rest of the URL belongs to the table. */
export const CHART_URL_KEYS = ['id', 'from', 'to', 'bucket'] as const;

export interface ChartState {
  /** Selected transformers, in selection order (which decides their colours). */
  ids: number[];
  bucket: Bucket;
  /**
   * The range, as UTC times in the API's format: `from` included, `to` excluded. Both null means the API's
   * default: the 7 days up to the latest reading.
   */
  from: string | null;
  to: string | null;
}

const DAY_MS = 24 * 60 * 60 * 1000;

export function defaultChartState(): ChartState {
  return { ids: [], bucket: 'hour', from: null, to: null };
}

/** Reads the state from URL parameters; missing or invalid values fall back to the defaults. */
export function parseChartState(params: URLSearchParams): ChartState {
  const state = defaultChartState();

  const ids = params.getAll('id').map(Number).filter((id) => Number.isInteger(id) && id > 0);
  state.ids = [...new Set(ids)].slice(0, MAX_TRANSFORMERS);

  const bucket = params.get('bucket');
  if (BUCKETS.includes(bucket as Bucket)) {
    state.bucket = bucket as Bucket;
  }

  // A range needs both ends, in order; anything else means the default range.
  const from = Date.parse(params.get('from') ?? '');
  const to = Date.parse(params.get('to') ?? '');
  if (!Number.isNaN(from) && !Number.isNaN(to) && from < to) {
    state.from = apiTime(from);
    state.to = apiTime(to);
  }

  return state;
}

/** Writes the state as URL parameters (and API parameters), leaving out the defaults. */
export function toSearchParams(state: ChartState): URLSearchParams {
  const params = new URLSearchParams();
  for (const id of state.ids) params.append('id', String(id));
  if (state.bucket !== 'hour') params.set('bucket', state.bucket);
  if (state.from && state.to) {
    params.set('from', state.from);
    params.set('to', state.to);
  }
  return params;
}

/** Adds the transformer at the end of the selection, or removes it if it is selected. */
export function toggleId(ids: number[], id: number): number[] {
  if (ids.includes(id)) return ids.filter((i) => i !== id);
  return ids.length < MAX_TRANSFORMERS ? [...ids, id] : ids;
}

/** Why the range cannot be requested with this bucket, or null when it can. */
export function rangeProblem(state: ChartState): string | null {
  if (!state.from || !state.to) return null;
  const maxDays = MAX_RANGE_DAYS[state.bucket];
  if (Date.parse(state.to) - Date.parse(state.from) > maxDays * DAY_MS) {
    const alternative = state.bucket === 'hour' ? ' or daily buckets' : '';
    return `${BUCKET_LABELS[state.bucket]} buckets cover at most ${maxDays} days. Choose a shorter range${alternative}.`;
  }
  return null;
}

/**
 * The range for two date inputs (YYYY-MM-DD, in UTC). The UI shows the last day included; the API's `to` is
 * excluded, so it is the start of the next day.
 */
export function rangeFromDates(fromDate: string, toDate: string): { from: string; to: string } {
  return { from: apiTime(Date.parse(fromDate)), to: apiTime(Date.parse(toDate) + DAY_MS) };
}

/** The reverse of {@link rangeFromDates}: the first and the last day of the range. */
export function datesFromRange(from: string, to: string): { fromDate: string; toDate: string } {
  // The last included moment is just before `to`, so a `to` at midnight shows the day before.
  return { fromDate: dateOnly(Date.parse(from)), toDate: dateOnly(Date.parse(to) - 1) };
}

/** UTC, without milliseconds: 2026-09-01T00:00:00Z. */
function apiTime(ms: number): string {
  return new Date(ms).toISOString().replace('.000Z', 'Z');
}

function dateOnly(ms: number): string {
  return new Date(ms).toISOString().slice(0, 10);
}
