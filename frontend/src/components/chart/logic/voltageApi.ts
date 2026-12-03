import { getJson } from '../../../api/http';
import { toSearchParams, type Bucket, type ChartState } from './chartState';

/** One time bucket: `time` is its start (UTC); `count` readings went into it. */
export interface VoltagePoint {
  time: string;
  avg: number;
  min: number;
  max: number;
  count: number;
}

/** The buckets of one transformer that have readings, in time order. */
export interface VoltageSeries {
  id: number;
  name: string;
  points: VoltagePoint[];
}

export interface VoltageChartData {
  /** The range actually used: the requested one, or the default (7 days up to the latest reading). */
  from: string;
  to: string;
  /** The bucket of this data, which can differ from the selected one while a new request is loading. */
  bucket: Bucket;
  series: VoltageSeries[];
}

export async function fetchVoltage(state: ChartState, signal?: AbortSignal): Promise<VoltageChartData> {
  // The API names buckets like its enum ("Day"); the page and the URL use "day".
  const data = await getJson<Omit<VoltageChartData, 'bucket'> & { bucket: string }>(
    `/api/assets/power-transformers/voltage?${toSearchParams(state)}`, signal);
  return { ...data, bucket: data.bucket.toLowerCase() as Bucket };
}
