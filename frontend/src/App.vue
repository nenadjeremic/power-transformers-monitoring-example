<script setup lang="ts">
import VoltageSection from './components/chart/VoltageSection.vue';
import {
  CHART_URL_KEYS,
  MAX_TRANSFORMERS,
  parseChartState,
  toggleId,
  toSearchParams,
  type ChartState,
} from './components/chart/logic/chartState';
import TransformerTable from './components/table/TransformerTable.vue';
import { useUrlState } from './composables/useUrlState';

// The chart's state lives here because the table and the chart share it: the table's checkboxes select the
// transformers, the chart shows them. The table keeps its own state in its own URL parameters.
const { state: chart, update: updateChart } = useUrlState<ChartState>({
  keys: CHART_URL_KEYS,
  parse: parseChartState,
  serialize: toSearchParams,
  storageKey: 'ptm.chart',
});
</script>

<template>
  <main>
    <h1>Power Transformers</h1>
    <TransformerTable
      :selected="chart.ids"
      :selection-full="chart.ids.length >= MAX_TRANSFORMERS"
      @toggle-selected="(id) => updateChart({ ids: toggleId(chart.ids, id) })"
    />
    <VoltageSection :state="chart" @change="updateChart" />
  </main>
</template>

<style>
:root {
  --border: #d4d4d8;
  --surface: #ffffff;
  --surface-muted: #f4f4f5;
  --muted: #71717a;
  --accent: #2563eb;
  font-family: system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif;
  color: #18181b;
  background: #fafafa;
}

body {
  margin: 0;
}

main {
  max-width: 64rem;
  margin: 0 auto;
  padding: 1.5rem 1rem;
}

h1 {
  margin: 0 0 1rem;
  font-size: 1.5rem;
}

input[type='search'],
select,
button {
  font: inherit;
  padding: 0.4rem 0.75rem;
  border: 1px solid var(--border);
  border-radius: 6px;
  background: var(--surface);
  color: inherit;
}

button:not(:disabled) {
  cursor: pointer;
}

button:disabled {
  opacity: 0.45;
}
</style>
