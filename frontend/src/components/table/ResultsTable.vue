<script setup lang="ts">
import type { SortDirection, SortField } from './logic/tableState';
import type { PagedResult, TransformerListItem } from './logic/transformersApi';

const props = defineProps<{
  /** null until the first page has loaded. */
  result: PagedResult<TransformerListItem> | null;
  loading: boolean;
  sort: SortField;
  dir: SortDirection;
  /** Whether any filter is active: decides which message an empty result shows. */
  filtered: boolean;
  /** Ids of the transformers in the chart. */
  selected: number[];
  /** True when the chart is full: only ticked rows can still be changed. */
  selectionFull: boolean;
}>();

const emit = defineEmits<{
  sort: [field: SortField];
  clearFilters: [];
  toggleSelected: [id: number];
}>();

const COLUMNS: { field: SortField; label: string }[] = [
  { field: 'name', label: 'Name' },
  { field: 'region', label: 'Region' },
  { field: 'health', label: 'Health' },
];

/** True for an unticked row when the chart is full: it cannot be added. */
const locked = (id: number) => props.selectionFull && !props.selected.includes(id);
const LOCKED_TITLE = 'The chart shows at most 10 transformers';

function ariaSort(field: SortField) {
  if (props.sort !== field) return 'none';
  return props.dir === 'asc' ? 'ascending' : 'descending';
}
</script>

<template>
  <div class="table-wrap" :class="{ busy: loading && result }" :aria-busy="loading">
    <table>
      <thead>
        <tr>
          <th class="select" scope="col">Chart</th>
          <th v-for="column in COLUMNS" :key="column.field" :aria-sort="ariaSort(column.field)">
            <button type="button" class="sort" @click="emit('sort', column.field)">
              {{ column.label }}
              <span class="sort-indicator" aria-hidden="true">
                {{ sort === column.field ? (dir === 'asc' ? '▲' : '▼') : '↕' }}
              </span>
            </button>
          </th>
        </tr>
      </thead>
      <tbody>
        <tr v-if="!result">
          <td colspan="4" class="message">Loading transformers…</td>
        </tr>
        <tr v-else-if="result.items.length === 0">
          <td colspan="4" class="message">
            <template v-if="filtered">
              No transformers match these filters.
              <button type="button" class="link" @click="emit('clearFilters')">Clear filters</button>
            </template>
            <template v-else>No transformers yet. Run the data import first.</template>
          </td>
        </tr>
        <template v-else>
          <tr v-for="t in result.items" :key="t.id">
            <td class="select">
              <input
                :id="`select-${t.id}`"
                type="checkbox"
                :checked="selected.includes(t.id)"
                :disabled="locked(t.id)"
                :title="locked(t.id) ? LOCKED_TITLE : undefined"
                :aria-label="`Show ${t.name} in the chart`"
                @change="emit('toggleSelected', t.id)"
              />
            </td>
            <!-- The name is the checkbox's label: clicking it ticks the row, as the browser does for any label. -->
            <td class="name">
              <label :for="`select-${t.id}`" :class="{ locked: locked(t.id) }" :title="locked(t.id) ? LOCKED_TITLE : undefined">
                {{ t.name }}
              </label>
            </td>
            <td :class="{ muted: !t.region }">{{ t.region ?? 'Unknown' }}</td>
            <td>
              <span class="badge" :class="`health-${t.health.toLowerCase()}`">{{ t.health }}</span>
            </td>
          </tr>
        </template>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
.table-wrap {
  border: 1px solid var(--border);
  border-radius: 8px;
  overflow-x: auto;
  transition: opacity 0.15s;
}

.table-wrap.busy {
  opacity: 0.55;
}

table {
  width: 100%;
  border-collapse: collapse;
  /* Fixed column widths, so the columns do not jump when the rows change. */
  table-layout: fixed;
}

th:nth-child(1) { width: 4.5rem; }
th:nth-child(2) { width: 50%; }
th:nth-child(3) { width: 30%; }
th:nth-child(4) { width: 20%; }

/* The checkbox column: centred, with the header as plain text rather than a sort button. */
.select {
  text-align: center;
}

th.select {
  padding: 0.6rem 0.25rem;
  font-weight: 600;
}

th,
td {
  padding: 0.5rem 0.75rem;
  text-align: left;
  border-bottom: 1px solid var(--border);
}

tbody tr:last-child td {
  border-bottom: 0;
}

th {
  background: var(--surface-muted);
  padding: 0;
}

.sort {
  width: 100%;
  padding: 0.6rem 0.75rem;
  border: 0;
  background: none;
  font: inherit;
  font-weight: 600;
  text-align: left;
  cursor: pointer;
}

.sort-indicator {
  margin-left: 0.25rem;
  color: var(--muted);
  font-size: 0.8em;
}

td.name label {
  display: block;
  cursor: pointer;
}

td.name label.locked {
  cursor: default;
}

.message {
  padding: 2rem;
  text-align: center;
  color: var(--muted);
}
</style>
