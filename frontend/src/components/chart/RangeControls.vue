<script setup lang="ts">
import { computed, ref, useTemplateRef } from 'vue';
import { BUCKET_LABELS, BUCKETS, datesFromRange, rangeFromDates, type Bucket, type ChartState } from './logic/chartState';

const props = defineProps<{
  /** The range shown: the one in the URL, or the one the API used by default. Null before the first answer. */
  from: string | null;
  to: string | null;
  bucket: Bucket;
  /** True when the URL has no range, so the API's default (latest 7 days) is shown. */
  isDefaultRange: boolean;
}>();

const emit = defineEmits<{
  change: [changes: Partial<ChartState>];
}>();

const dates = computed(() => (props.from && props.to ? datesFromRange(props.from, props.to) : { fromDate: '', toDate: '' }));

const fromInput = useTemplateRef<HTMLInputElement>('fromInput');
const toInput = useTemplateRef<HTMLInputElement>('toInput');
const problem = ref<string | null>(null);

/** Either date changed: the range becomes both inputs' values, so a default range turns into an explicit one. */
function changeDates() {
  const fromDate = fromInput.value!.value;
  const toDate = toInput.value!.value;
  if (!fromDate || !toDate) return;
  if (toDate < fromDate) {
    problem.value = 'The end date is before the start date.';
    return;
  }
  problem.value = null;
  emit('change', rangeFromDates(fromDate, toDate));
}

function showLatest() {
  problem.value = null;
  emit('change', { from: null, to: null });
}
</script>

<template>
  <div class="range">
    <label>
      From
      <input ref="fromInput" type="date" :value="dates.fromDate" @change="changeDates" />
    </label>
    <label>
      To
      <input ref="toInput" type="date" :value="dates.toDate" @change="changeDates" />
    </label>
    <label>
      Buckets
      <select :value="bucket" @change="emit('change', { bucket: ($event.target as HTMLSelectElement).value as Bucket })">
        <option v-for="b in BUCKETS" :key="b" :value="b">{{ BUCKET_LABELS[b] }}</option>
      </select>
    </label>
    <button type="button" class="secondary" :disabled="isDefaultRange" @click="showLatest">Latest 7 days</button>
    <span class="muted note">Dates in UTC</span>
  </div>
  <p v-if="problem" class="error" role="alert">{{ problem }}</p>
</template>

<style scoped>
.range {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  align-items: center;
  margin-bottom: 0.75rem;
}

label {
  display: inline-flex;
  gap: 0.4rem;
  align-items: center;
}

input[type='date'] {
  font: inherit;
  padding: 0.35rem 0.5rem;
  border: 1px solid var(--border);
  border-radius: 6px;
  background: var(--surface);
  color: inherit;
}

.note {
  margin-left: auto;
  font-size: 0.9em;
}

.error {
  margin: 0 0 0.75rem;
}
</style>
