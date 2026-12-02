// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import HealthFilter from '../HealthFilter.vue';

it('reports the selection in severity order, whatever order it was ticked in', async () => {
  // Critical is already selected; ticking Good must not give ['Critical', 'Good'], or one selection has two URLs.
  const w = mount(HealthFilter, { props: { selected: ['Critical'] } });

  const good = w.findAll('label').find((label) => label.text() === 'Good')!;
  await good.find('input').setValue(true);

  expect(w.emitted('change')).toEqual([[['Good', 'Critical']]]);
});
