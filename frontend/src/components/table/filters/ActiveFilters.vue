<script setup lang="ts">
import type { Health, TableState } from '../logic/tableState';

type FilterChanges = Partial<Pick<TableState, 'search' | 'regions' | 'health'>>;

const props = defineProps<{
  search: string;
  regions: string[];
  health: Health[];
}>();

const emit = defineEmits<{ change: [changes: FilterChanges] }>();

// The dropdowns hide what is selected; this row shows every active filter, each removable on its own.
const removeRegion = (region: string) => emit('change', { regions: props.regions.filter((r) => r !== region) });
const removeHealth = (health: Health) => emit('change', { health: props.health.filter((h) => h !== health) });
</script>

<template>
  <ul class="active-filters" aria-label="Active filters">
    <li v-if="search" class="filter">
      Search: {{ search }}
      <button type="button" class="remove" :aria-label="`Remove search ${search}`" @click="emit('change', { search: '' })">
        ×
      </button>
    </li>
    <li v-for="region in regions" :key="`region-${region}`" class="filter">
      Region: {{ region }}
      <button type="button" class="remove" :aria-label="`Remove region ${region}`" @click="removeRegion(region)">
        ×
      </button>
    </li>
    <li v-for="h in health" :key="`health-${h}`" class="filter">
      <span class="dot" :class="`health-${h.toLowerCase()}`" aria-hidden="true"></span>
      Health: {{ h }}
      <button type="button" class="remove" :aria-label="`Remove health ${h}`" @click="removeHealth(h)">×</button>
    </li>
  </ul>
</template>

<style scoped>
.active-filters {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
  margin: 0 0 0.75rem;
  padding: 0;
  list-style: none;
}

.filter {
  display: flex;
  gap: 0.35rem;
  align-items: center;
  padding: 0.15rem 0.25rem 0.15rem 0.6rem;
  border: 1px solid var(--border);
  border-radius: 999px;
  background: var(--surface-muted);
  font-size: 0.9em;
}

.remove {
  padding: 0 0.4rem;
  border: 0;
  border-radius: 999px;
  background: none;
  line-height: 1.4;
}

.remove:hover {
  background: var(--border);
}
</style>
