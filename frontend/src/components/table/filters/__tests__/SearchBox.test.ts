// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import SearchBox from '../SearchBox.vue';

beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

it('reports the trimmed search once typing pauses, and keeps what the user typed', async () => {
  const w = mount(SearchBox, { props: { value: '' } });
  const input = w.find('input');

  await input.setValue('gri');
  await input.setValue('grid ');
  vi.advanceTimersByTime(299);
  expect(w.emitted('change')).toBeUndefined();

  vi.advanceTimersByTime(1);
  expect(w.emitted('change')).toEqual([['grid']]);

  // The parent sends the trimmed value back; the space the user is about to type after must not disappear.
  await w.setProps({ value: 'grid' });
  expect((input.element as HTMLInputElement).value).toBe('grid ');
});
