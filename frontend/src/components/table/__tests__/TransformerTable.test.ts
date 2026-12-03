// @vitest-environment jsdom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { PagedResult, TransformerListItem } from '../logic/transformersApi';
import TransformerTable from '../TransformerTable.vue';

// The component is tested through its real collaborators (URL, history, the API client); only the network is fake.
// Each request to the transformers endpoint waits until the test answers it, so the order of responses is
// under the test's control.

interface PendingRequest {
  url: URL;
  respond: (body: PagedResult<TransformerListItem>, status?: number) => void;
}

let requests: PendingRequest[];
let wrapper: VueWrapper | undefined;

function fakeFetch(input: string, init?: RequestInit): Promise<Response> {
  const url = new URL(input, 'http://localhost');
  if (url.pathname.endsWith('/regions')) return Promise.resolve(jsonResponse(['Leeds', 'York']));

  return new Promise((resolve, reject) => {
    // Like the real fetch: an aborted request rejects, even if its answer comes later.
    init?.signal?.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')));
    requests.push({ url, respond: (body, status = 200) => resolve(jsonResponse(body, status)) });
  });
}

function jsonResponse(body: unknown, status = 200): Response {
  return { ok: status < 400, status, statusText: '', json: async () => body } as Response;
}

function pageOf(names: string[], { total = names.length, page = 1, pageSize = 25 } = {}) {
  const items = names.map((name, i) => ({ id: i + 1, assetId: i + 1, name, region: 'York', health: 'Good' as const }));
  return { items, total, page, pageSize };
}

async function mountAt(search: string) {
  history.replaceState(null, '', `/${search}`);
  wrapper = mount(TransformerTable);
  await flushPromises();
  return wrapper;
}

/** The most recent request to the transformers endpoint. */
const lastRequest = () => requests[requests.length - 1];

/** Ticks one option in the health filter. */
const selectHealth = (w: VueWrapper, health: string) =>
  w.findAll('.health-filter label').find((label) => label.text() === health)!.find('input').setValue(true);

const rowNames = (w: VueWrapper) => w.findAll('tbody tr td.name').map((td) => td.text());

beforeEach(() => {
  requests = [];
  vi.stubGlobal('fetch', vi.fn(fakeFetch));
});

afterEach(() => {
  wrapper?.unmount();
  wrapper = undefined;
  vi.unstubAllGlobals();
  localStorage.clear(); // the table saves its view; a test must not start from the previous test's
});

describe('TransformerTable', () => {
  it('loads the view a shared link describes', async () => {
    const w = await mountAt('?region=York&health=Poor&sort=health&dir=desc&page=2');

    expect(requests).toHaveLength(1);
    expect(lastRequest().url.search).toBe('?region=York&health=Poor&sort=health&dir=desc&page=2');

    lastRequest().respond(pageOf(['T-26', 'T-27'], { total: 27, page: 2 }));
    await flushPromises();

    expect(rowNames(w)).toEqual(['T-26', 'T-27']);
    expect(w.text()).toContain('Page 2 of 2');
  });

  it('a filter change starts at page 1 in a new history entry, and Back restores the previous view', async () => {
    const w = await mountAt('?page=3');
    lastRequest().respond(pageOf(['A'], { total: 100, page: 3 }));
    await flushPromises();

    await selectHealth(w, 'Poor');
    expect(location.search).toBe('?health=Poor');
    expect(lastRequest().url.search).toBe('?health=Poor');

    history.back();
    await vi.waitFor(() => expect(location.search).toBe('?page=3'));
    await flushPromises();
    expect(lastRequest().url.search).toBe('?page=3');
  });

  it('removing one active filter keeps the others and starts at page 1', async () => {
    const w = await mountAt('?search=grid&region=York&health=Poor&health=Critical&page=2');
    lastRequest().respond(pageOf(['A'], { total: 30, page: 2 }));
    await flushPromises();

    await w.find('[aria-label="Remove health Poor"]').trigger('click');
    expect(location.search).toBe('?search=grid&region=York&health=Critical');
    expect(lastRequest().url.search).toBe('?search=grid&region=York&health=Critical');

    // The search box shows the same as the URL after its filter is removed.
    await w.find('[aria-label="Remove search grid"]').trigger('click');
    expect((w.find('input[type="search"]').element as HTMLInputElement).value).toBe('');
    expect(location.search).toBe('?region=York&health=Critical');
  });

  it('Back puts the earlier search back into the search box', async () => {
    const w = await mountAt('?search=grid');
    lastRequest().respond(pageOf(['Grid T1']));
    await flushPromises();
    const box = () => (w.find('input[type="search"]').element as HTMLInputElement).value;

    await w.find('[aria-label="Remove search grid"]').trigger('click');
    expect(box()).toBe('');

    history.back();
    await vi.waitFor(() => expect(location.search).toBe('?search=grid'));
    await flushPromises();
    expect(box()).toBe('grid');
  });

  it('a link past the last page shows the last page instead', async () => {
    await mountAt('?page=9');
    lastRequest().respond(pageOf([], { total: 30, page: 9 }));
    await flushPromises();

    // Replaced, not pushed: Back must not lead to the empty page again.
    expect(location.search).toBe('?page=2');
    expect(lastRequest().url.search).toBe('?page=2');
  });

  it('a slower, older response does not overwrite a newer one', async () => {
    const w = await mountAt('');
    const first = lastRequest();
    first.respond(pageOf(['Initial']));
    await flushPromises();

    await w.find('button.sort').trigger('click'); // name ascending -> descending
    const older = lastRequest();
    await selectHealth(w, 'Poor');
    const newer = lastRequest();

    newer.respond(pageOf(['Newer']));
    older.respond(pageOf(['Older']));
    await flushPromises();

    expect(rowNames(w)).toEqual(['Newer']);
  });

  it('shows the error and loads again on Retry', async () => {
    const w = await mountAt('');
    lastRequest().respond(pageOf([]), 500);
    await flushPromises();

    expect(w.find('[role="alert"]').text()).toContain('The server answered 500');

    await w.find('[role="alert"] button').trigger('click');
    lastRequest().respond(pageOf(['T-1']));
    await flushPromises();

    expect(w.find('[role="alert"]').exists()).toBe(false);
    expect(rowNames(w)).toEqual(['T-1']);
  });
});
