// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, expect, it } from 'vitest';
import { defineComponent, nextTick } from 'vue';
import { useUrlState, type UrlStateOptions } from '../useUrlState';

// Two parts of a page, each with one URL parameter, like the table and the chart.

const mounted: { unmount: () => void }[] = [];

function mountPart(key: string, storageKey?: string) {
  const options: UrlStateOptions<{ value: string }> = {
    keys: [key],
    parse: (params) => ({ value: params.get(key) ?? '' }),
    serialize: (state) => new URLSearchParams(state.value ? { [key]: state.value } : {}),
    storageKey,
  };
  let api!: ReturnType<typeof useUrlState<{ value: string }>>;
  const wrapper = mount(defineComponent({ setup: () => { api = useUrlState(options); }, render: () => null }));
  mounted.push(wrapper);
  return api;
}

afterEach(() => {
  mounted.splice(0).forEach((w) => w.unmount());
  localStorage.clear();
});

it('lets each part change its parameters without dropping the other part\'s', async () => {
  history.replaceState(null, '', '/?search=grid&id=7');
  const table = mountPart('search');
  const chart = mountPart('id');

  table.update({ value: 'bulk' });
  await nextTick();
  chart.update({ value: '9' });
  await nextTick();

  expect(new URLSearchParams(location.search).get('search')).toBe('bulk');
  expect(new URLSearchParams(location.search).get('id')).toBe('9');

  // Back returns to the previous view for both parts.
  history.back();
  await new Promise((resolve) => window.addEventListener('popstate', resolve, { once: true }));
  expect([table.state.value, chart.state.value]).toEqual(['bulk', '7']);
});

it('restores the last view when the URL has none, and lets a shared link win and become the saved view', async () => {
  localStorage.setItem('test.search', 'search=saved');
  history.replaceState(null, '', '/');
  const restored = mountPart('search', 'test.search');
  await nextTick();
  expect(restored.state.value).toBe('saved');
  expect(location.search).toBe('?search=saved');
  mounted.splice(0).forEach((w) => w.unmount());

  history.replaceState(null, '', '/?search=shared');
  const fromLink = mountPart('search', 'test.search');
  await nextTick();
  expect(fromLink.state.value).toBe('shared');
  expect(localStorage.getItem('test.search')).toBe('search=shared');
});

it('follows a change saved by another tab, without adding a Back entry', async () => {
  history.replaceState(null, '', '/?search=grid');
  const part = mountPart('search', 'test.search');
  await nextTick();
  const historyLength = history.length;

  // The browser fires the storage event only in the other tabs, never in the one that wrote the value.
  window.dispatchEvent(new StorageEvent('storage', { key: 'test.search', newValue: 'search=bulk' }));
  await nextTick();

  expect(part.state.value).toBe('bulk');
  expect(location.search).toBe('?search=bulk');
  expect(history.length).toBe(historyLength);
});
