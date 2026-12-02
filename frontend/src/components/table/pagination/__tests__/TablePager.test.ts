// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import TablePager from '../TablePager.vue';

const pageOf = (page: number, count: number) => ({ items: Array(count).fill({}), total: 27, page, pageSize: 25 });

const disabled = (w: ReturnType<typeof mount>) =>
  w.findAll('button').filter((b) => b.attributes('disabled') !== undefined).map((b) => b.text());

it('shows the range of the last, partly filled page and disables the buttons that lead nowhere', async () => {
  const w = mount(TablePager, { props: { result: pageOf(2, 2), page: 2, pageSize: 25 } });

  expect(w.text()).toContain('26–27 of 27');
  expect(w.text()).toContain('Page 2 of 2');
  expect(disabled(w)).toEqual(['Next', '»']);

  await w.setProps({ result: pageOf(1, 25), page: 1 });
  expect(disabled(w)).toEqual(['«', 'Previous']);

  await w.find('select').setValue('50');
  expect(w.emitted('changePageSize')).toEqual([[50]]);
});
