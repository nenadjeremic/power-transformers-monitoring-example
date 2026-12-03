import { computed, onBeforeUnmount, onMounted, reactive, watch } from 'vue';

/**
 * How a state change is written to the browser history: 'push' adds an entry (Back returns to the previous view),
 * 'replace' changes the current entry, 'none' leaves the URL alone because the URL itself changed (Back/Forward).
 */
export type HistoryMode = 'push' | 'replace' | 'none';

export interface UrlStateOptions<T> {
  /**
   * The URL parameters this state owns. Writing the state replaces only these and keeps the others, so that
   * several components (the table and the chart) can each keep their part of the view in the same URL.
   */
  keys: readonly string[];
  parse: (params: URLSearchParams) => T;
  serialize: (state: T) => URLSearchParams;
  /**
   * localStorage key under which the state's query string is also saved. A page opened without any of `keys` in
   * its URL restores the last view from it, and other open tabs follow every change (the `storage` event).
   */
  storageKey?: string;
}

/** Keeps a component's state in the page URL, so that a link reproduces the view and Back/Forward move between views. */
export function useUrlState<T extends object>({ keys, parse, serialize, storageKey }: UrlStateOptions<T>) {
  // The URL wins when it has any of this state's parameters (a shared link); otherwise the last saved view.
  const urlHasState = keys.some((key) => currentParams().has(key));
  const stored = urlHasState ? null : readStorage(storageKey);
  const state = reactive(parse(stored === null ? currentParams() : new URLSearchParams(stored))) as T;

  let historyMode: HistoryMode = 'push';
  let fromOtherTab = false;

  function update(changes: Partial<T>, mode: HistoryMode = 'push') {
    historyMode = mode;
    Object.assign(state, changes);
  }

  /** This state's part of the query string: watch it to react to any change. */
  const query = computed(() => serialize(state).toString());

  watch(query, (value) => {
    if (historyMode === 'push') history.pushState(null, '', urlFor(value));
    else if (historyMode === 'replace') history.replaceState(null, '', urlFor(value));
    // A change that came from another tab is already saved; writing it back would only repeat it.
    if (!fromOtherTab) writeStorage(storageKey, value);
    historyMode = 'push';
    fromOtherTab = false;
  });

  function handlePopState() {
    update(parse(currentParams()), 'none');
  }

  /** Another tab saved a new view: show it here too, without adding a Back entry in this tab. */
  function handleStorage(event: StorageEvent) {
    if (event.key !== storageKey || event.newValue === null) return;
    const next = parse(new URLSearchParams(event.newValue));
    if (serialize(next).toString() === query.value) return;
    fromOtherTab = true;
    update(next, 'replace');
  }

  onMounted(() => {
    window.addEventListener('popstate', handlePopState);
    if (storageKey) window.addEventListener('storage', handleStorage);
    // Write the URL back in its canonical form: invalid and default values dropped.
    history.replaceState(null, '', urlFor(query.value));
    // A shared link becomes the saved view, so the other tabs follow it.
    writeStorage(storageKey, query.value);
  });

  onBeforeUnmount(() => {
    window.removeEventListener('popstate', handlePopState);
    window.removeEventListener('storage', handleStorage);
  });

  /** The current URL with this state's parameters replaced by `query`. */
  function urlFor(query: string) {
    const params = currentParams();
    for (const key of keys) params.delete(key);
    for (const [key, value] of new URLSearchParams(query)) params.append(key, value);
    const all = params.toString();
    return all ? `?${all}` : location.pathname;
  }

  return { state, query, update };
}

const currentParams = () => new URLSearchParams(location.search);

// localStorage can be unavailable (blocked, private mode, full): the page then works from the URL alone.

function readStorage(key: string | undefined): string | null {
  if (!key) return null;
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeStorage(key: string | undefined, value: string) {
  if (!key) return;
  try {
    localStorage.setItem(key, value);
  } catch {
    // Not saved: this tab still works, only restoring and syncing are lost.
  }
}
