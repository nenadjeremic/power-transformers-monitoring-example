<script setup lang="ts">
import { onMounted, watch } from 'vue';
import CopyLinkButton from '../common/CopyLinkButton.vue';
import { useUrlState } from '../../composables/useUrlState';
import ActiveFilters from './filters/ActiveFilters.vue';
import HealthFilter from './filters/HealthFilter.vue';
import RegionFilter from './filters/RegionFilter.vue';
import SearchBox from './filters/SearchBox.vue';
import ResultsTable from './ResultsTable.vue';
import TablePager from './pagination/TablePager.vue';
import {
  defaultTableState,
  hasFilters,
  parseTableState,
  TABLE_URL_KEYS,
  toSearchParams,
  type SortField,
  type TableState,
} from './logic/tableState';
import { useTransformerList } from './logic/useTransformerList';

const props = withDefaults(
  defineProps<{
    /** Ids of the transformers shown in the chart: their rows are ticked. */
    selected?: number[];
    /** True when no more transformers can be added to the chart. */
    selectionFull?: boolean;
  }>(),
  { selected: () => [], selectionFull: false },
);

const emit = defineEmits<{
  toggleSelected: [id: number];
}>();

// ---- State, kept in the URL (and in localStorage, for the next visit and the other tabs) ----

const { state, query, update } = useUrlState<TableState>({
  keys: TABLE_URL_KEYS,
  parse: parseTableState,
  serialize: toSearchParams,
  storageKey: 'ptm.table',
});

/** Any change to what is shown starts again at page 1. */
function updateFilters(changes: Partial<TableState>, mode?: 'push' | 'replace') {
  update({ ...changes, page: 1 }, mode);
}

// ---- Loading ----

const { result, loading, error, load } = useTransformerList(state, (lastPage) => update({ page: lastPage }, 'replace'));

watch(query, load);
onMounted(load);

// ---- Actions ----

function toggleSort(field: SortField) {
  const dir = state.sort === field && state.dir === 'asc' ? 'desc' : 'asc';
  updateFilters({ sort: field, dir });
}

function clearFilters() {
  const { search, regions, health } = defaultTableState();
  updateFilters({ search, regions, health });
}
</script>

<template>
  <section class="transformers">
    <div class="toolbar">
      <!-- Typing replaces the history entry instead of adding one per search. -->
      <SearchBox class="search" :value="state.search" @change="(search) => updateFilters({ search }, 'replace')" />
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
      @change="updateFilters"
    />

    <div v-if="error" class="error" role="alert">
      <span>Could not load transformers: {{ error }}</span>
      <button type="button" @click="load">Retry</button>
    </div>

    <ResultsTable
      v-else
      :result="result"
      :loading="loading"
      :sort="state.sort"
      :dir="state.dir"
      :filtered="hasFilters(state)"
      :selected="props.selected"
      :selection-full="props.selectionFull"
      @sort="toggleSort"
      @clear-filters="clearFilters"
      @toggle-selected="(id) => emit('toggleSelected', id)"
    />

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
</style>
