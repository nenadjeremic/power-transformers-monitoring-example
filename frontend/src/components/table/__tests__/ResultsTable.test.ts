// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import ResultsTable from '../ResultsTable.vue';

const empty = { items: [], total: 0, page: 1, pageSize: 25 };
const props = { result: empty, loading: false, sort: 'health' as const, dir: 'desc' as const, filtered: true, selected: [], selectionFull: false };

it('tells "no matches" apart from "no data", and marks the sorted column for screen readers', async () => {
  const w = mount(ResultsTable, { props });

  expect(w.text()).toContain('No transformers match these filters.');
  await w.find('button.link').trigger('click');
  expect(w.emitted('clearFilters')).toHaveLength(1);

  expect(w.findAll('th[aria-sort]').map((th) => th.attributes('aria-sort'))).toEqual(['none', 'none', 'descending']);

  await w.setProps({ filtered: false });
  expect(w.text()).toContain('No transformers yet. Run the data import first.');
  expect(w.find('button.link').exists()).toBe(false);
});

it('ticks a row for the chart when its name is clicked, unless the chart is full', async () => {
  const items = [1, 2].map((id) => ({ id, assetId: id, name: `T${id}`, region: 'York', health: 'Good' as const }));
  const result = { items, total: 2, page: 1, pageSize: 25 };
  // Attached to the document, where the browser resolves a label's `for` to its checkbox.
  const w = mount(ResultsTable, { props: { ...props, result, selected: [1] }, attachTo: document.body });

  await w.findAll('td.name label')[0].trigger('click');
  expect(w.emitted('toggleSelected')).toEqual([[1]]);

  await w.setProps({ selectionFull: true });
  await w.findAll('td.name label')[1].trigger('click');
  expect(w.emitted('toggleSelected')).toEqual([[1]]);

  w.unmount();
});
