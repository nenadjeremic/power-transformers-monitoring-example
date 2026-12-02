// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, expect, it, vi } from 'vitest';
import RegionFilter from '../RegionFilter.vue';

afterEach(() => vi.unstubAllGlobals());

const answer = (status: number, body: unknown) =>
  Promise.resolve({ ok: status < 400, status, statusText: '', json: async () => body } as Response);

it('keeps a region from a shared link that is not in the list, and Retry loads the list again', async () => {
  const fetch = vi.fn().mockReturnValueOnce(answer(500, null)).mockReturnValueOnce(answer(200, ['Leeds', 'York']));
  vi.stubGlobal('fetch', fetch);

  const w = mount(RegionFilter, { props: { selected: ['Atlantis'] } });
  await flushPromises();
  expect(w.text()).toContain('Could not load regions.');

  await w.find('button.link').trigger('click');
  await flushPromises();
  expect(w.text()).not.toContain('Could not load regions.');

  const options = w.findAll('label');
  expect(options.map((o) => o.text())).toEqual(['Atlantis', 'Leeds', 'York']);
  expect((options[0].find('input').element as HTMLInputElement).checked).toBe(true);
});
