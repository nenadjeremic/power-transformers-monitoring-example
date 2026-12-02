<script setup lang="ts">
import { ref } from 'vue';

// The page keeps its state in the URL, so the current address is the link to share.
const copied = ref(false);

async function copyLink() {
  await navigator.clipboard.writeText(location.href);
  copied.value = true;
  setTimeout(() => (copied.value = false), 2000);
}
</script>

<template>
  <button type="button" class="secondary" @click="copyLink">{{ copied ? 'Link copied' : 'Copy link' }}</button>
</template>
