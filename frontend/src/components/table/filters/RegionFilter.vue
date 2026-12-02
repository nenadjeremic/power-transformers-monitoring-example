<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { fetchRegions } from '../logic/transformersApi';

const props = defineProps<{ selected: string[] }>();
const emit = defineEmits<{ change: [regions: string[]] }>();

// Only this filter needs the list of regions, so it loads the list itself.
const regions = ref<string[]>([]);
const loadFailed = ref(false);

async function loadRegions() {
  try {
    regions.value = await fetchRegions();
    loadFailed.value = false;
  } catch {
    loadFailed.value = true;
  }
}

onMounted(loadRegions);

/** Regions selected in a shared link stay visible even when they are not (or no longer) in the list. */
const options = computed(() => [...new Set([...regions.value, ...props.selected])].sort());

function toggle(region: string) {
  emit(
    'change',
    props.selected.includes(region) ? props.selected.filter((r) => r !== region) : [...props.selected, region],
  );
}
</script>

<template>
  <details class="dropdown">
    <summary>
      Region<span v-if="selected.length" class="count">{{ selected.length }}</span>
    </summary>
    <div class="dropdown-panel">
      <p v-if="loadFailed" class="muted">
        Could not load regions. <button type="button" class="link" @click="loadRegions">Retry</button>
      </p>
      <p v-else-if="options.length === 0" class="muted">No regions.</p>
      <label v-for="region in options" :key="region" class="option">
        <input type="checkbox" :checked="selected.includes(region)" @change="toggle(region)" />
        {{ region }}
      </label>
    </div>
  </details>
</template>

<style scoped>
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
</style>
