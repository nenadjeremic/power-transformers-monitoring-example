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
