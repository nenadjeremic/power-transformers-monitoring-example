<script setup lang="ts">
import { computed } from 'vue';
import { PAGE_SIZES, totalPages } from '../logic/tableState';
import type { PagedResult } from '../logic/transformersApi';

const props = defineProps<{
  /** The loaded page: gives the total and what is shown. */
  result: PagedResult<unknown>;
  /** The requested page and page size, from the URL. */
  page: number;
  pageSize: number;
}>();

const emit = defineEmits<{
  goToPage: [page: number];
  changePageSize: [pageSize: number];
}>();

const pageCount = computed(() => totalPages(props.result.total, props.result.pageSize));

const rangeText = computed(() => {
  const r = props.result;
  if (r.total === 0) return '';
  const first = (r.page - 1) * r.pageSize + 1;
  const last = first + r.items.length - 1;
  return `${first.toLocaleString()}–${last.toLocaleString()} of ${r.total.toLocaleString()}`;
});

function onPageSizeChange(event: Event) {
  emit('changePageSize', Number((event.target as HTMLSelectElement).value));
}
</script>

<template>
  <nav class="pager" aria-label="Pages">
    <span class="muted">{{ rangeText }}</span>
    <button type="button" :disabled="page <= 1" @click="emit('goToPage', 1)" aria-label="First page">«</button>
    <button type="button" :disabled="page <= 1" @click="emit('goToPage', page - 1)">Previous</button>
    <span>Page {{ page.toLocaleString() }} of {{ pageCount.toLocaleString() }}</span>
    <button type="button" :disabled="page >= pageCount" @click="emit('goToPage', page + 1)">Next</button>
    <button type="button" :disabled="page >= pageCount" @click="emit('goToPage', pageCount)" aria-label="Last page">»</button>
    <label class="page-size">
      Rows
      <select :value="pageSize" @change="onPageSizeChange">
        <option v-for="size in PAGE_SIZES" :key="size" :value="size">{{ size }}</option>
      </select>
    </label>
  </nav>
</template>

<style scoped>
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
</style>
