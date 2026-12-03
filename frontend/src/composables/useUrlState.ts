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
}

/** Keeps a component's state in the page URL, so that a link reproduces the view and Back/Forward move between views. */
export function useUrlState<T extends object>({ keys, parse, serialize }: UrlStateOptions<T>) {
  const state = reactive(parse(currentParams())) as T;

  let historyMode: HistoryMode = 'push';

  function update(changes: Partial<T>, mode: HistoryMode = 'push') {
    historyMode = mode;
    Object.assign(state, changes);
  }

  /** This state's part of the query string: watch it to react to any change. */
  const query = computed(() => serialize(state).toString());

  watch(query, (value) => {
    if (historyMode === 'push') history.pushState(null, '', urlFor(value));
    else if (historyMode === 'replace') history.replaceState(null, '', urlFor(value));
    historyMode = 'push';
  });

  function handlePopState() {
    update(parse(currentParams()), 'none');
  }

  onMounted(() => {
    window.addEventListener('popstate', handlePopState);
    // Write the URL back in its canonical form: invalid and default values dropped.
    history.replaceState(null, '', urlFor(query.value));
  });

  onBeforeUnmount(() => window.removeEventListener('popstate', handlePopState));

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
