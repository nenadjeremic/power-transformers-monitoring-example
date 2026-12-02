<script setup lang="ts">
import { onBeforeUnmount, onMounted, useTemplateRef } from 'vue';

const props = defineProps<{
  label: string;
  options: string[];
  selected: string[];
}>();

const emit = defineEmits<{ change: [selected: string[]] }>();

defineSlots<{
  /** Shown above the options, e.g. a loading error. */
  status?: () => unknown;
  /** How one option is shown; the option text by default. */
  option?: (props: { option: string }) => unknown;
}>();

// <details> stays open until its summary is clicked again; a dropdown should also close on a click elsewhere.
const details = useTemplateRef<HTMLDetailsElement>('details');

function closeOnClickOutside(event: MouseEvent) {
  if (details.value?.open && !details.value.contains(event.target as Node)) details.value.open = false;
}

onMounted(() => document.addEventListener('click', closeOnClickOutside));
onBeforeUnmount(() => document.removeEventListener('click', closeOnClickOutside));

function toggle(option: string) {
  emit(
    'change',
    props.selected.includes(option) ? props.selected.filter((o) => o !== option) : [...props.selected, option],
  );
}
</script>

<template>
  <!-- <details> opens and closes by itself and works with the keyboard; the script only closes it on a click outside. -->
  <details ref="details" class="dropdown">
    <summary>{{ label }}</summary>
    <div class="dropdown-panel">
      <slot name="status" />
      <label v-for="option in options" :key="option" class="option">
        <input type="checkbox" :checked="selected.includes(option)" @change="toggle(option)" />
        <slot name="option" :option="option">{{ option }}</slot>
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
  align-items: center;
  padding: 0.2rem 0.25rem;
  cursor: pointer;
}
</style>
