<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { fetchRegions } from '../logic/transformersApi';
import MultiSelectDropdown from '../../common/MultiSelectDropdown.vue';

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
</script>

<template>
  <MultiSelectDropdown
    label="Region"
    :options="options"
    :selected="selected"
    @change="(regions) => emit('change', regions)"
  >
    <template #status>
      <p v-if="loadFailed" class="muted">
        Could not load regions. <button type="button" class="link" @click="loadRegions">Retry</button>
      </p>
      <p v-else-if="options.length === 0" class="muted">No regions.</p>
    </template>
  </MultiSelectDropdown>
</template>
