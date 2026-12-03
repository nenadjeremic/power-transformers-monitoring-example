// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, expect, it } from 'vitest';
import { defineComponent, nextTick } from 'vue';
import { useUrlState, type UrlStateOptions } from '../useUrlState';

// Two parts of a page, each with one URL parameter, like the table and the chart.

const mounted: { unmount: () => void }[] = [];

function mountPart(key: string) {
  const options: UrlStateOptions<{ value: string }> = {
    keys: [key],
    parse: (params) => ({ value: params.get(key) ?? '' }),
    serialize: (state) => new URLSearchParams(state.value ? { [key]: state.value } : {}),
  };
  let api!: ReturnType<typeof useUrlState<{ value: string }>>;
  const wrapper = mount(defineComponent({ setup: () => { api = useUrlState(options); }, render: () => null }));
  mounted.push(wrapper);
  return api;
}

afterEach(() => mounted.splice(0).forEach((w) => w.unmount()));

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
