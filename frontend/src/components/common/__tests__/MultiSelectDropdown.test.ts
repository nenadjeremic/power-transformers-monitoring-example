// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import MultiSelectDropdown from '../MultiSelectDropdown.vue';

it('closes on a click outside, but not on a click inside', async () => {
  const w = mount(MultiSelectDropdown, {
    props: { label: 'Region', options: ['Leeds', 'York'], selected: [] },
    attachTo: document.body,
  });
  const details = w.find('details').element as HTMLDetailsElement;
  details.open = true;

  await w.find('input').trigger('click');
  expect(details.open).toBe(true);
  expect(w.emitted('change')).toEqual([[['Leeds']]]);

  document.body.click();
  expect(details.open).toBe(false);

  w.unmount();
});
