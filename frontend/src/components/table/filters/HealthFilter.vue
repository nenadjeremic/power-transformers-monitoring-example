<script setup lang="ts">
import { HEALTH_VALUES, type Health } from '../logic/tableState';

const props = defineProps<{ selected: Health[] }>();
const emit = defineEmits<{ change: [health: Health[]] }>();

function toggle(health: Health) {
  const selected = props.selected.includes(health)
    ? props.selected.filter((h) => h !== health)
    : [...props.selected, health];
  // Keep the canonical order, so that the same selection always gives the same URL.
  emit('change', HEALTH_VALUES.filter((h) => selected.includes(h)));
}
</script>

<template>
  <fieldset class="health-filter">
    <legend class="visually-hidden">Health</legend>
    <label
      v-for="health in HEALTH_VALUES"
      :key="health"
      class="chip"
      :class="[`health-${health.toLowerCase()}`, { selected: selected.includes(health) }]"
    >
      <input type="checkbox" :checked="selected.includes(health)" @change="toggle(health)" />
      {{ health }}
    </label>
  </fieldset>
</template>

<style scoped>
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
</style>
