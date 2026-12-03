<script setup lang="ts">
import {
  CategoryScale,
  Chart,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  Tooltip,
  type ChartData,
  type TooltipItem,
} from 'chart.js';
import { onBeforeUnmount, onMounted, useTemplateRef, watch } from 'vue';
import type { Bucket } from './logic/chartState';
import type { VoltagePoint } from './logic/voltageApi';

// Only the parts this chart uses, so the rest of Chart.js is left out of the bundle.
Chart.register(LineController, LineElement, PointElement, CategoryScale, LinearScale, Tooltip);

export interface ChartLine {
  name: string;
  color: string;
  /** One entry per bucket in `times`; null where there are no readings. */
  values: (VoltagePoint | null)[];
}

const props = defineProps<{
  /** Start of every bucket (ms, UTC): the x-axis. */
  times: number[];
  bucket: Bucket;
  lines: ChartLine[];
}>();

const canvas = useTemplateRef<HTMLCanvasElement>('canvas');

// Deliberately not a ref: Vue's reactive proxy around a Chart instance breaks Chart.js's internals.
let chart: Chart | null = null;

const kilovolts = (volts: number) => (volts / 1000).toFixed(2);

const LABEL_FORMATS: Record<Bucket, Intl.DateTimeFormatOptions> = {
  hour: { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' },
  day: { day: 'numeric', month: 'short' },
  week: { day: 'numeric', month: 'short' },
};

/** Bucket labels in UTC, the time zone of the buckets. */
function formatTime(time: number, options: Intl.DateTimeFormatOptions) {
  return new Intl.DateTimeFormat('en-GB', { ...options, timeZone: 'UTC' }).format(time);
}

function chartData(): ChartData<'line', (number | null)[], string> {
  const prefix = props.bucket === 'week' ? 'Week of ' : '';
  return {
    labels: props.times.map((t) => prefix + formatTime(t, LABEL_FORMATS[props.bucket])),
    datasets: props.lines.map((line) => ({
      label: line.name,
      data: line.values.map((v) => v?.avg ?? null),
      borderColor: line.color,
      backgroundColor: line.color,
      borderWidth: 2,
      // Points are hidden, except where a value has no neighbours: a line needs two points, so a lone
      // value between gaps would otherwise not show at all.
      pointRadius: line.values.map((v, i) => (v && !line.values[i - 1] && !line.values[i + 1] ? 3 : 0)),
      pointHoverRadius: 4,
    })),
  };
}

/** "Oakham Grid T1: 34.08 kV (min 32.58, max 35.43, 24 readings)" */
function tooltipLabel(item: TooltipItem<'line'>) {
  const point = props.lines[item.datasetIndex].values[item.dataIndex]!;
  const readings = point.count === 1 ? '1 reading' : `${point.count} readings`;
  return `${item.dataset.label}: ${kilovolts(point.avg)} kV (min ${kilovolts(point.min)}, max ${kilovolts(point.max)}, ${readings})`;
}

onMounted(() => {
  chart = new Chart(canvas.value!, {
    type: 'line',
    data: chartData(),
    options: {
      // Redraw at once when the selection or range changes.
      animation: false,
      maintainAspectRatio: false,
      // Hovering anywhere above a bucket shows every transformer's value for it.
      interaction: { mode: 'index', intersect: false },
      scales: {
        x: {
          title: { display: true, text: 'Time (UTC)' },
          ticks: { maxRotation: 0, autoSkipPadding: 16 },
        },
        y: {
          // Not from zero: a zero baseline would flatten lines around 33 kV.
          title: { display: true, text: 'Voltage (kV)' },
          ticks: { callback: (value) => kilovolts(Number(value)) },
        },
      },
      plugins: {
        // The chips above the chart are the legend (and the way to deselect).
        legend: { display: false },
        tooltip: {
          filter: (item) => item.raw !== null,
          callbacks: {
            title: (items) => formatTime(props.times[items[0].dataIndex], {
              weekday: 'short', day: 'numeric', month: 'short', year: 'numeric',
              ...(props.bucket === 'hour' ? { hour: '2-digit', minute: '2-digit' } : {}),
            }) + ' UTC',
            label: tooltipLabel,
          },
        },
      },
    },
  });
});

watch(
  () => [props.times, props.lines, props.bucket],
  () => {
    if (!chart) return;
    chart.data = chartData();
    chart.update();
  },
);

onBeforeUnmount(() => {
  chart?.destroy();
  chart = null;
});
</script>

<template>
  <div class="chart">
    <canvas ref="canvas" role="img" aria-label="Line chart of average voltage per time bucket"></canvas>
  </div>
</template>

<style scoped>
/* Chart.js sizes the canvas to this box (maintainAspectRatio: false). */
.chart {
  position: relative;
  height: 22rem;
}
</style>
