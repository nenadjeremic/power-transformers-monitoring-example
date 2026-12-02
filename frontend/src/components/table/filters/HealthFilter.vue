<script setup lang="ts">
import { HEALTH_VALUES, type Health } from '../logic/tableState';
import MultiSelectDropdown from '../../common/MultiSelectDropdown.vue';

defineProps<{ selected: Health[] }>();
const emit = defineEmits<{ change: [health: Health[]] }>();

function onChange(selected: string[]) {
  // Keep the canonical order, so that the same selection always gives the same URL.
  emit('change', HEALTH_VALUES.filter((h) => selected.includes(h)));
}
</script>

<template>
  <MultiSelectDropdown
    class="health-filter"
    label="Health"
    :options="[...HEALTH_VALUES]"
    :selected="selected"
    @change="onChange"
  >
    <template #option="{ option }">
      <span class="dot" :class="`health-${option.toLowerCase()}`" aria-hidden="true"></span>
      {{ option }}
    </template>
  </MultiSelectDropdown>
</template>
