import { describe, expect, it } from 'vitest';
import { datesFromRange, parseChartState, rangeFromDates, toSearchParams, type ChartState } from '../chartState';

const parse = (query: string) => parseChartState(new URLSearchParams(query));

describe('parseChartState', () => {
  it('reads a shared link and writes it back unchanged', () => {
    const query = 'id=3&id=1&bucket=day&from=2026-09-01T00%3A00%3A00Z&to=2026-09-08T00%3A00%3A00Z';

    expect(parse(query)).toEqual({
      ids: [3, 1],
      bucket: 'day',
      from: '2026-09-01T00:00:00Z',
      to: '2026-09-08T00:00:00Z',
    } satisfies ChartState);
    expect(toSearchParams(parse(query)).toString()).toBe(query);
  });

  it('cleans up a hand-edited link instead of sending a request the API rejects', () => {
    const ids = Array.from({ length: 12 }, (_, i) => `id=${i + 1}`).join('&');

    const state = parse(`id=0&id=abc&id=2&${ids}&bucket=month&from=2026-09-01T00:00:00Z`);

    expect(state.ids).toEqual([2, 1, 3, 4, 5, 6, 7, 8, 9, 10]); // invalid and repeated ids dropped, at most 10
    expect(state.bucket).toBe('hour');
    expect([state.from, state.to]).toEqual([null, null]); // only one end: the default range
  });
});

describe('date inputs', () => {
  it('show the last day included, while the API range ends at the start of the next day', () => {
    const range = rangeFromDates('2026-09-01', '2026-09-07');

    expect(range).toEqual({ from: '2026-09-01T00:00:00Z', to: '2026-09-08T00:00:00Z' });
    expect(datesFromRange(range.from, range.to)).toEqual({ fromDate: '2026-09-01', toDate: '2026-09-07' });
  });
});
