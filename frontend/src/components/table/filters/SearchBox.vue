<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue';
import { MAX_SEARCH_LENGTH } from '../logic/tableState';

const SEARCH_DEBOUNCE_MS = 300;

const props = defineProps<{ value: string }>();
const emit = defineEmits<{ change: [search: string] }>();

const text = ref(props.value);
let timer: ReturnType<typeof setTimeout> | undefined;

// Report the search once typing pauses, not on every keystroke.
watch(text, (value) => {
  clearTimeout(timer);
  timer = setTimeout(() => {
    const search = value.trim();
    if (search !== props.value) emit('change', search);
  }, SEARCH_DEBOUNCE_MS);
});

// The search also changes from outside: Back/Forward, "Clear filters", removing it from the active filters.
// Compare trimmed, so that a pause after a space does not delete the space while the user is still typing.
watch(
  () => props.value,
  (value) => {
    if (text.value.trim() !== value) {
      clearTimeout(timer);
      text.value = value;
    }
  },
);

onBeforeUnmount(() => clearTimeout(timer));
</script>

<template>
  <input
    v-model="text"
    type="search"
    placeholder="Search by name…"
    aria-label="Search transformers by name"
    :maxlength="MAX_SEARCH_LENGTH"
  />
</template>
