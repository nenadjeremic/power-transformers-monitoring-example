<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue';
import CopyLinkButton from '../CopyLinkButton.vue';
import { useUrlState } from '../../composables/useUrlState';
import ActiveFilters from './filters/ActiveFilters.vue';
import HealthFilter from './filters/HealthFilter.vue';
import RegionFilter from './filters/RegionFilter.vue';
import TablePager from './TablePager.vue';
import {
  MAX_SEARCH_LENGTH,
  defaultTableState,
  hasFilters,
  parseTableState,
  toSearchParams,
  type SortField,
  type TableState,
} from './logic/tableState';
import { useTransformerList } from './logic/useTransformerList';

const SEARCH_DEBOUNCE_MS = 300;

const COLUMNS: { field: SortField; label: string }[] = [
  { field: 'name', label: 'Name' },
  { field: 'region', label: 'Region' },
  { field: 'health', label: 'Health' },
];

// ---- State, kept in the URL ----

const { state, query, update } = useUrlState<TableState>({
  parse: parseTableState,
  serialize: toSearchParams,
  onPopState: () => (searchInput.value = state.search),
});

/** Any change to what is shown starts again at page 1. */
function updateFilters(changes: Partial<TableState>, mode?: 'push' | 'replace') {
  update({ ...changes, page: 1 }, mode);
}

// Typing replaces the history entry instead of adding one per keystroke.
const searchInput = ref(state.search);
let searchTimer: ReturnType<typeof setTimeout> | undefined;
watch(searchInput, (value) => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => {
    const search = value.trim();
    if (search !== state.search) updateFilters({ search }, 'replace');
  }, SEARCH_DEBOUNCE_MS);
});

// ---- Loading ----

const { result, loading, error, load } = useTransformerList(state, (lastPage) => update({ page: lastPage }, 'replace'));

watch(query, load);
onMounted(load);
onBeforeUnmount(() => clearTimeout(searchTimer));

// ---- Actions ----

function toggleSort(field: SortField) {
  const dir = state.sort === field && state.dir === 'asc' ? 'desc' : 'asc';
  updateFilters({ sort: field, dir });
}

/** A filter change from outside the search box also updates what the box shows. */
function changeFilters(changes: Partial<TableState>) {
  if (changes.search !== undefined) {
    clearTimeout(searchTimer);
    searchInput.value = changes.search;
  }
  updateFilters(changes);
}

function clearFilters() {
  const { search, regions, health } = defaultTableState();
  changeFilters({ search, regions, health });
}

function ariaSort(field: SortField) {
  if (state.sort !== field) return 'none';
  return state.dir === 'asc' ? 'ascending' : 'descending';
}
</script>

<template>
  <section class="transformers">
    <div class="toolbar">
      <input
        v-model="searchInput"
        class="search"
        type="search"
        placeholder="Search by name…"
        aria-label="Search transformers by name"
        :maxlength="MAX_SEARCH_LENGTH"
      />
      <RegionFilter :selected="state.regions" @change="(regions) => updateFilters({ regions })" />
      <HealthFilter :selected="state.health" @change="(health) => updateFilters({ health })" />
      <!-- Always shown, so that the toolbar does not shift when the first filter is chosen. -->
      <button type="button" class="secondary" :disabled="!hasFilters(state)" @click="clearFilters">Clear filters</button>
      <CopyLinkButton class="share" />
    </div>

    <ActiveFilters
      v-if="hasFilters(state)"
      :search="state.search"
      :regions="state.regions"
      :health="state.health"
      @change="changeFilters"
    />

    <div v-if="error" class="error" role="alert">
      <span>Could not load transformers: {{ error }}</span>
      <button type="button" @click="load">Retry</button>
    </div>

    <div v-else class="table-wrap" :class="{ busy: loading && result }" :aria-busy="loading">
      <table>
        <thead>
          <tr>
            <th v-for="column in COLUMNS" :key="column.field" :aria-sort="ariaSort(column.field)">
              <button type="button" class="sort" @click="toggleSort(column.field)">
                {{ column.label }}
                <span class="sort-indicator" aria-hidden="true">
                  {{ state.sort === column.field ? (state.dir === 'asc' ? '▲' : '▼') : '↕' }}
                </span>
              </button>
            </th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="!result">
            <td colspan="3" class="message">Loading transformers…</td>
          </tr>
          <tr v-else-if="result.items.length === 0">
            <td colspan="3" class="message">
              <template v-if="hasFilters(state)">
                No transformers match these filters.
                <button type="button" class="link" @click="clearFilters">Clear filters</button>
              </template>
              <template v-else>No transformers yet. Run the data import first.</template>
            </td>
          </tr>
          <template v-else>
            <tr v-for="t in result.items" :key="t.id">
              <td>{{ t.name }}</td>
              <td :class="{ muted: !t.region }">{{ t.region ?? 'Unknown' }}</td>
              <td>
                <span class="badge" :class="`health-${t.health.toLowerCase()}`">{{ t.health }}</span>
              </td>
            </tr>
          </template>
        </tbody>
      </table>
    </div>

    <TablePager
      v-if="result && result.total > 0 && !error"
      :result="result"
      :page="state.page"
      :page-size="state.pageSize"
      @go-to-page="(page) => update({ page })"
      @change-page-size="(pageSize) => updateFilters({ pageSize })"
    />
  </section>
</template>

<style scoped>
.toolbar {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  align-items: center;
  margin-bottom: 0.75rem;
}

.search {
  flex: 1 1 14rem;
  min-width: 10rem;
}

.share {
  margin-left: auto;
}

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

th:nth-child(1) { width: 50%; }
th:nth-child(2) { width: 30%; }
th:nth-child(3) { width: 20%; }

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

.message {
  padding: 2rem;
  text-align: center;
  color: var(--muted);
}
</style>
