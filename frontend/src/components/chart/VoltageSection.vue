<script setup lang="ts">
import { computed, onMounted, watch } from 'vue';
import RangeControls from './RangeControls.vue';
import SelectedTransformers from './SelectedTransformers.vue';
import VoltageLineChart, { type ChartLine } from './VoltageLineChart.vue';
import { alignToBuckets, bucketTimes } from './logic/buckets';
import { MAX_TRANSFORMERS, rangeProblem, toSearchParams, type ChartState } from './logic/chartState';
import { useVoltageChart } from './logic/useVoltageChart';

const props = defineProps<{
  /** Kept in the URL by the page, which shares the selection with the table. */
  state: ChartState;
}>();

const emit = defineEmits<{
  change: [changes: Partial<ChartState>];
}>();

/**
 * One colour per position in the selection (Tableau 10, chosen to be told apart). Removing a transformer shifts
 * the colours of those selected after it; keeping colours fixed would need colour state of its own.
 */
const PALETTE = ['#4e79a7', '#f28e2b', '#e15759', '#76b7b2', '#59a14f', '#edc948', '#b07aa1', '#ff9da7', '#9c755f', '#bab0ac'];
const colorOf = (id: number) => PALETTE[props.state.ids.indexOf(id)] ?? '#a1a1aa';

// ---- Loading ----

const { data, loading, error, load } = useVoltageChart(props.state);

watch(() => toSearchParams(props.state).toString(), load);
onMounted(load);

// ---- What is shown ----

const problem = computed(() => rangeProblem(props.state));

/** The chips: names come from the last answer; a newly ticked transformer shows its id until its data arrives. */
const selected = computed(() =>
  props.state.ids.map((id) => ({
    id,
    name: data.value?.series.find((s) => s.id === id)?.name ?? `Transformer ${id}`,
    color: colorOf(id),
  })),
);

const times = computed(() => (data.value ? bucketTimes(data.value.from, data.value.to, data.value.bucket) : []));

const lines = computed<ChartLine[]>(() =>
  (data.value?.series ?? []).map((s) => ({ name: s.name, color: colorOf(s.id), values: alignToBuckets(times.value, s.points) })),
);

const isEmpty = computed(() => data.value !== null && data.value.series.every((s) => s.points.length === 0));

const formatDay = (time: number) =>
  new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }).format(time);

/** "1 Sep 2026 and 7 Sep 2026": the last day shown is the one before the (excluded) end. */
const rangeText = computed(() =>
  data.value ? `${formatDay(Date.parse(data.value.from))} and ${formatDay(Date.parse(data.value.to) - 1)}` : '',
);

function remove(id: number) {
  emit('change', { ids: props.state.ids.filter((i) => i !== id) });
}
</script>

<template>
  <section class="voltage">
    <h2>Voltage</h2>

    <p v-if="state.ids.length === 0" class="message">
      Tick transformers in the table to compare their voltage (up to {{ MAX_TRANSFORMERS }}).
    </p>

    <template v-else>
      <SelectedTransformers :items="selected" :max="MAX_TRANSFORMERS" @remove="remove" />

      <RangeControls
        :from="state.from ?? data?.from ?? null"
        :to="state.to ?? data?.to ?? null"
        :bucket="state.bucket"
        :is-default-range="!state.from"
        @change="(changes) => emit('change', changes)"
      />

      <p v-if="problem" class="error" role="alert">{{ problem }}</p>

      <div v-else-if="error" class="error" role="alert">
        <span>Could not load voltages: {{ error }}</span>
        <button type="button" @click="load">Retry</button>
      </div>

      <p v-else-if="!data" class="message">Loading voltages…</p>

      <p v-else-if="isEmpty" class="message">
        No readings between {{ rangeText }}.
        <button v-if="state.from" type="button" class="link" @click="emit('change', { from: null, to: null })">
          Show the latest 7 days
        </button>
      </p>

      <!-- While a new range loads, the previous chart stays, dimmed, instead of jumping to a placeholder. -->
      <div v-else class="chart-wrap" :class="{ busy: loading }" :aria-busy="loading">
        <VoltageLineChart :times="times" :bucket="data.bucket" :lines="lines" />
      </div>
    </template>
  </section>
</template>

<style scoped>
.voltage {
  margin-top: 2rem;
}

h2 {
  margin: 0 0 0.75rem;
  font-size: 1.25rem;
}

.message {
  padding: 2rem;
  border: 1px dashed var(--border);
  border-radius: 8px;
  text-align: center;
  color: var(--muted);
}

.chart-wrap {
  padding: 0.75rem;
  border: 1px solid var(--border);
  border-radius: 8px;
  background: var(--surface);
  transition: opacity 0.15s;
}

.chart-wrap.busy {
  opacity: 0.55;
}
</style>
