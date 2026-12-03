// The chart's x-axis is the list of every bucket in the range, and each line has one value per bucket: the
// API's point, or null where the API returned none. Chart.js breaks a line at null, so missing data shows as a
// gap instead of a line drawn across it. Buckets are in UTC, like the API's (date_trunc in UTC).

import type { Bucket } from './chartState';
import type { VoltagePoint } from './voltageApi';

const HOUR_MS = 60 * 60 * 1000;
const DAY_MS = 24 * HOUR_MS;

const STEP_MS: Record<Bucket, number> = { hour: HOUR_MS, day: DAY_MS, week: 7 * DAY_MS };

/** The start of the bucket that contains `time` (ms since 1970, UTC). Weeks start on Monday, as in PostgreSQL. */
export function bucketStart(time: number, bucket: Bucket): number {
  if (bucket === 'hour') return Math.floor(time / HOUR_MS) * HOUR_MS;

  const day = Math.floor(time / DAY_MS) * DAY_MS;
  if (bucket === 'day') return day;

  const daysSinceMonday = (new Date(day).getUTCDay() + 6) % 7;
  return day - daysSinceMonday * DAY_MS;
}

/** The start of every bucket that overlaps [from, to). The first can start before `from`, as in the API. */
export function bucketTimes(from: string, to: string, bucket: Bucket): number[] {
  const end = Date.parse(to);
  const times: number[] = [];
  for (let t = bucketStart(Date.parse(from), bucket); t < end; t += STEP_MS[bucket]) {
    times.push(t);
  }
  return times;
}

/** One entry per bucket: the series' point for it, or null if it has none. */
export function alignToBuckets(times: number[], points: VoltagePoint[]): (VoltagePoint | null)[] {
  const byTime = new Map(points.map((p) => [Date.parse(p.time), p]));
  return times.map((t) => byTime.get(t) ?? null);
}
