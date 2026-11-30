<script setup lang="ts">
import { ref, onMounted } from "vue";

interface PowerTransformer {
  name: string;
}

const powerTransformers = ref<PowerTransformer[]>([]);

onMounted(async () => {
  powerTransformers.value = await (await fetch("/api/assets/power-transformers")).json();
});
</script>

<template>
  <h1>Power Transformers</h1>
  <ul>
    <li v-for="transformer in powerTransformers" :key="transformer.name">
      {{ transformer.name }}
    </li>
  </ul>
</template>
