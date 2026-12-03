import { describe, expect, it } from 'vitest';
import { alignToBuckets, bucketTimes } from '../buckets';

const point = (time: string, avg: number) => ({ time, avg, min: avg, max: avg, count: 1 });
const iso = (times: number[]) => times.map((t) => new Date(t).toISOString());

describe('buckets', () => {
  it('give an hour without readings a null, so the line shows a gap', () => {
    const times = bucketTimes('2026-09-01T00:00:00Z', '2026-09-01T03:00:00Z', 'hour');
    const a = point('2026-09-01T00:00:00Z', 33000);
    const c = point('2026-09-01T02:00:00Z', 33200);

    expect(alignToBuckets(times, [a, c])).toEqual([a, null, c]);
  });

  it('start weeks on Monday, as the API does, even when the range starts mid-week', () => {
    // 2026-09-03 is a Thursday; the weeks start on Mondays 31 Aug and 7 Sep.
    expect(iso(bucketTimes('2026-09-03T00:00:00Z', '2026-09-10T00:00:00Z', 'week'))).toEqual([
      '2026-08-31T00:00:00.000Z',
      '2026-09-07T00:00:00.000Z',
    ]);
  });
});
