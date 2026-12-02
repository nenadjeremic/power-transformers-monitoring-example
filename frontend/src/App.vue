<script setup lang="ts">
import TransformerTable from './components/table/TransformerTable.vue';
</script>

<template>
  <main>
    <h1>Power Transformers</h1>
    <TransformerTable />
  </main>
</template>

<style>
:root {
  --border: #d4d4d8;
  --surface: #ffffff;
  --surface-muted: #f4f4f5;
  --muted: #71717a;
  --accent: #2563eb;
  font-family: system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif;
  color: #18181b;
  background: #fafafa;
}

body {
  margin: 0;
}

main {
  max-width: 64rem;
  margin: 0 auto;
  padding: 1.5rem 1rem;
}

h1 {
  margin: 0 0 1rem;
  font-size: 1.5rem;
}

input[type='search'],
select,
button {
  font: inherit;
  padding: 0.4rem 0.75rem;
  border: 1px solid var(--border);
  border-radius: 6px;
  background: var(--surface);
  color: inherit;
}

button:not(:disabled) {
  cursor: pointer;
}

button:disabled {
  opacity: 0.45;
}
</style>
