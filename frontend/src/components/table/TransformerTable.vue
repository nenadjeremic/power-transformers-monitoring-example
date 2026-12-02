<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue';
import { fetchRegions, fetchTransformers, type PagedResult, type TransformerListItem } from './transformersApi';
import {
  HEALTH_VALUES,
  MAX_SEARCH_LENGTH,
  PAGE_SIZES,
  defaultTableState,
  hasFilters,
  parseTableState,
  toSearchParams,
  totalPages,
  type Health,
  type SortField,
  type TableState,
} from './tableState';

const SEARCH_DEBOUNCE_MS = 300;

const COLUMNS: { field: SortField; label: string }[] = [
  { field: 'name', label: 'Name' },
  { field: 'region', label: 'Region' },
  { field: 'health', label: 'Health' },
];

// ---- State, kept in the URL ----

const state = reactive<TableState>(parseTableState(new URLSearchParams(location.search)));
const searchInput = ref(state.search);

/** How the next state change is written to the browser history. */
let historyMode: 'push' | 'replace' | 'none' = 'push';

function update(changes: Partial<TableState>, mode: typeof historyMode = 'push') {
  historyMode = mode;
  Object.assign(state, changes);
}

/** Any change to what is shown starts again at page 1. */
function updateFilters(changes: Partial<TableState>, mode: typeof historyMode = 'push') {
  update({ ...changes, page: 1 }, mode);
}

const query = computed(() => toSearchParams(state).toString());

watch(query, (value) => {
  const url = value ? `?${value}` : location.pathname;
  if (historyMode === 'push') history.pushState(null, '', url);
  else if (historyMode === 'replace') history.replaceState(null, '', url);
  historyMode = 'push';
  load();
});

function onPopState() {
  update(parseTableState(new URLSearchParams(location.search)), 'none');
  searchInput.value = state.search;
}

// Typing replaces the history entry instead of adding one per keystroke.
let searchTimer: ReturnType<typeof setTimeout> | undefined;
watch(searchInput, (value) => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => {
    const search = value.trim();
    if (search !== state.search) updateFilters({ search }, 'replace');
  }, SEARCH_DEBOUNCE_MS);
});

// ---- Loading ----

const result = ref<PagedResult<TransformerListItem> | null>(null);
const loading = ref(false);
const error = ref<string | null>(null);
let controller: AbortController | null = null;

async function load() {
  // Only the latest request counts: an older, slower response must not overwrite a newer one.
  controller?.abort();
  const current = (controller = new AbortController());
  loading.value = true;
  error.value = null;

  try {
    const data = await fetchTransformers({ ...state }, current.signal);

    // A shared link can point past the last page once the data has changed: show the last page instead.
    const lastPage = totalPages(data.total, data.pageSize);
    if (data.total > 0 && state.page > lastPage) {
      update({ page: lastPage }, 'replace');
      return;
    }

    result.value = data;
  } catch (e) {
    if (current.signal.aborted) return;
    error.value = e instanceof Error ? e.message : String(e);
  } finally {
    if (controller === current) loading.value = false;
  }
}

const regions = ref<string[]>([]);
const regionsError = ref(false);

async function loadRegions() {
  try {
    regions.value = await fetchRegions();
    regionsError.value = false;
  } catch {
    regionsError.value = true;
  }
}

/** Regions selected in a shared link stay visible even when they are not (or no longer) in the list. */
const regionOptions = computed(() => [...new Set([...regions.value, ...state.regions])].sort());

onMounted(() => {
  window.addEventListener('popstate', onPopState);
  history.replaceState(null, '', query.value ? `?${query.value}` : location.pathname);
  load();
  loadRegions();
});

onBeforeUnmount(() => {
  window.removeEventListener('popstate', onPopState);
  clearTimeout(searchTimer);
  controller?.abort();
});

// ---- Actions ----

function toggleSort(field: SortField) {
  const dir = state.sort === field && state.dir === 'asc' ? 'desc' : 'asc';
  updateFilters({ sort: field, dir });
}

function toggleRegion(region: string) {
  const regions = state.regions.includes(region)
    ? state.regions.filter((r) => r !== region)
    : [...state.regions, region];
  updateFilters({ regions });
}

function toggleHealth(health: Health) {
  const selected = state.health.includes(health)
    ? state.health.filter((h) => h !== health)
    : [...state.health, health];
  updateFilters({ health: HEALTH_VALUES.filter((h) => selected.includes(h)) });
}

function clearFilters() {
  clearTimeout(searchTimer);
  searchInput.value = '';
  const { search, regions, health } = defaultTableState();
  updateFilters({ search, regions, health });
}

function goToPage(page: number) {
  update({ page });
}

function setPageSize(event: Event) {
  updateFilters({ pageSize: Number((event.target as HTMLSelectElement).value) });
}

const copied = ref(false);
async function copyLink() {
  await navigator.clipboard.writeText(location.href);
  copied.value = true;
  setTimeout(() => (copied.value = false), 2000);
}

// ---- View ----

const pageCount = computed(() => (result.value ? totalPages(result.value.total, result.value.pageSize) : 1));

const rangeText = computed(() => {
  const r = result.value;
  if (!r || r.total === 0) return '';
  const first = (r.page - 1) * r.pageSize + 1;
  const last = first + r.items.length - 1;
  return `${first.toLocaleString()}–${last.toLocaleString()} of ${r.total.toLocaleString()}`;
});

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

      <details class="dropdown">
        <summary>
          Region<span v-if="state.regions.length" class="count">{{ state.regions.length }}</span>
        </summary>
        <div class="dropdown-panel">
          <p v-if="regionsError" class="muted">
            Could not load regions. <button type="button" class="link" @click="loadRegions">Retry</button>
          </p>
          <p v-else-if="regionOptions.length === 0" class="muted">No regions.</p>
          <label v-for="region in regionOptions" :key="region" class="option">
            <input type="checkbox" :checked="state.regions.includes(region)" @change="toggleRegion(region)" />
            {{ region }}
          </label>
        </div>
      </details>

      <fieldset class="health-filter">
        <legend class="visually-hidden">Health</legend>
        <label
          v-for="health in HEALTH_VALUES"
          :key="health"
          class="chip"
          :class="[`health-${health.toLowerCase()}`, { selected: state.health.includes(health) }]"
        >
          <input type="checkbox" :checked="state.health.includes(health)" @change="toggleHealth(health)" />
          {{ health }}
        </label>
      </fieldset>

      <button v-if="hasFilters(state)" type="button" class="secondary" @click="clearFilters">Clear filters</button>
      <button type="button" class="secondary share" @click="copyLink">{{ copied ? 'Link copied' : 'Copy link' }}</button>
    </div>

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

    <nav v-if="result && result.total > 0 && !error" class="pager" aria-label="Pages">
      <span class="muted">{{ rangeText }}</span>
      <button type="button" :disabled="state.page <= 1" @click="goToPage(1)" aria-label="First page">«</button>
      <button type="button" :disabled="state.page <= 1" @click="goToPage(state.page - 1)">Previous</button>
      <span>Page {{ state.page.toLocaleString() }} of {{ pageCount.toLocaleString() }}</span>
      <button type="button" :disabled="state.page >= pageCount" @click="goToPage(state.page + 1)">Next</button>
      <button type="button" :disabled="state.page >= pageCount" @click="goToPage(pageCount)" aria-label="Last page">»</button>
      <label class="page-size">
        Rows
        <select :value="state.pageSize" @change="setPageSize">
          <option v-for="size in PAGE_SIZES" :key="size" :value="size">{{ size }}</option>
        </select>
      </label>
    </nav>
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

.dropdown {
  position: relative;
}

.dropdown summary {
  cursor: pointer;
  list-style: none;
  padding: 0.4rem 0.75rem;
  border: 1px solid var(--border);
  border-radius: 6px;
  background: var(--surface);
  user-select: none;
}

.dropdown summary::after {
  content: ' ▾';
}

.dropdown-panel {
  position: absolute;
  z-index: 10;
  top: calc(100% + 4px);
  left: 0;
  min-width: 12rem;
  max-height: 18rem;
  overflow-y: auto;
  padding: 0.5rem;
  border: 1px solid var(--border);
  border-radius: 6px;
  background: var(--surface);
  box-shadow: 0 6px 20px rgb(0 0 0 / 0.12);
}

.option {
  display: flex;
  gap: 0.5rem;
  padding: 0.2rem 0.25rem;
  cursor: pointer;
}

.count {
  display: inline-block;
  margin-left: 0.4rem;
  padding: 0 0.4rem;
  border-radius: 999px;
  background: var(--accent);
  color: white;
  font-size: 0.8em;
}

.health-filter {
  display: flex;
  gap: 0.25rem;
  margin: 0;
  padding: 0;
  border: 0;
}

.chip {
  padding: 0.3rem 0.6rem;
  border: 1px solid var(--border);
  border-radius: 999px;
  cursor: pointer;
  font-size: 0.9em;
  opacity: 0.65;
}

.chip input {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.chip:focus-within {
  outline: 2px solid var(--accent);
  outline-offset: 1px;
}

.chip.selected {
  opacity: 1;
  border-color: currentColor;
  font-weight: 600;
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

.badge {
  display: inline-block;
  padding: 0.1rem 0.55rem;
  border-radius: 999px;
  font-size: 0.85em;
  font-weight: 600;
}

.badge.health-excellent { background: #dcfce7; color: #166534; }
.badge.health-good      { background: #e0f2fe; color: #075985; }
.badge.health-fair      { background: #fef9c3; color: #854d0e; }
.badge.health-poor      { background: #ffedd5; color: #9a3412; }
.badge.health-critical  { background: #fee2e2; color: #991b1b; }

.chip.health-excellent { color: #166534; }
.chip.health-good      { color: #075985; }
.chip.health-fair      { color: #854d0e; }
.chip.health-poor      { color: #9a3412; }
.chip.health-critical  { color: #991b1b; }

.error {
  display: flex;
  gap: 1rem;
  align-items: center;
  justify-content: space-between;
  padding: 0.75rem 1rem;
  border: 1px solid #fca5a5;
  border-radius: 8px;
  background: #fef2f2;
  color: #991b1b;
}

.pager {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  align-items: center;
  justify-content: flex-end;
  margin-top: 0.75rem;
}

.pager > .muted {
  margin-right: auto;
}

.page-size {
  display: flex;
  gap: 0.4rem;
  align-items: center;
  margin-left: 0.5rem;
}

.muted {
  color: var(--muted);
}

.link {
  padding: 0;
  border: 0;
  background: none;
  color: var(--accent);
  text-decoration: underline;
  cursor: pointer;
  font: inherit;
}

.visually-hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip-path: inset(50%);
}
</style>
