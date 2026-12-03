import { onBeforeUnmount, ref } from 'vue';
import { rangeProblem, type ChartState } from './chartState';
import { fetchVoltage, type VoltageChartData } from './voltageApi';

/** Loads the chart data that `state` describes. Nothing is requested without a selection or with an invalid range. */
export function useVoltageChart(state: ChartState) {
  const data = ref<VoltageChartData | null>(null);
  const loading = ref(false);
  const error = ref<string | null>(null);
  let controller: AbortController | null = null;

  async function load() {
    // Only the latest request counts: an older, slower response must not overwrite a newer one.
    controller?.abort();
    error.value = null;
    if (state.ids.length === 0 || rangeProblem(state)) {
      data.value = null;
      loading.value = false;
      return;
    }

    const current = (controller = new AbortController());
    loading.value = true;
    try {
      data.value = await fetchVoltage({ ...state }, current.signal);
    } catch (e) {
      if (current.signal.aborted) return;
      error.value = e instanceof Error ? e.message : String(e);
    } finally {
      if (controller === current) loading.value = false;
    }
  }

  onBeforeUnmount(() => controller?.abort());

  return { data, loading, error, load };
}
