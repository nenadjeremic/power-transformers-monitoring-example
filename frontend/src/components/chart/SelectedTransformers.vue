<script setup lang="ts">
export interface SelectedItem {
  id: number;
  name: string;
  color: string;
}

defineProps<{
  items: SelectedItem[];
  max: number;
}>();

const emit = defineEmits<{
  remove: [id: number];
}>();
</script>

<template>
  <!-- The legend of the chart, and the way to deselect a transformer that is not on the current table page. -->
  <ul class="selected" aria-label="Transformers in the chart">
    <li v-for="item in items" :key="item.id" class="chip">
      <span class="swatch" :style="{ background: item.color }" aria-hidden="true"></span>
      {{ item.name }}
      <button type="button" class="remove" :aria-label="`Remove ${item.name} from the chart`" @click="emit('remove', item.id)">
        ✕
      </button>
    </li>
    <li class="count muted">{{ items.length }} of {{ max }}</li>
  </ul>
</template>

<style scoped>
.selected {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
  align-items: center;
  margin: 0 0 0.75rem;
  padding: 0;
  list-style: none;
}

.chip {
  display: inline-flex;
  gap: 0.4rem;
  align-items: center;
  padding: 0.15rem 0.25rem 0.15rem 0.6rem;
  border: 1px solid var(--border);
  border-radius: 999px;
  background: var(--surface);
  font-size: 0.9em;
}

.swatch {
  width: 0.7rem;
  height: 0.7rem;
  border-radius: 50%;
}

.remove {
  padding: 0 0.4rem;
  border: 0;
  background: none;
  color: var(--muted);
  font-size: 0.85em;
}

.count {
  margin-left: auto;
  font-size: 0.9em;
}
</style>
