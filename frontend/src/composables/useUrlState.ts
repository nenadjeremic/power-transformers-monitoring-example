import { computed, onBeforeUnmount, onMounted, reactive, watch } from 'vue';

/**
 * How a state change is written to the browser history: 'push' adds an entry (Back returns to the previous view),
 * 'replace' changes the current entry, 'none' leaves the URL alone because the URL itself changed (Back/Forward).
 */
export type HistoryMode = 'push' | 'replace' | 'none';

export interface UrlStateOptions<T> {
  parse: (params: URLSearchParams) => T;
  serialize: (state: T) => URLSearchParams;
  /** Called after Back or Forward has put an earlier state back. */
  onPopState?: () => void;
}

/** Keeps a component's state in the page URL, so that a link reproduces the view and Back/Forward move between views. */
export function useUrlState<T extends object>({ parse, serialize, onPopState }: UrlStateOptions<T>) {
  const state = reactive(parse(currentParams())) as T;

  let historyMode: HistoryMode = 'push';

  function update(changes: Partial<T>, mode: HistoryMode = 'push') {
    historyMode = mode;
    Object.assign(state, changes);
  }

  /** The state as a query string: watch it to react to any change. */
  const query = computed(() => serialize(state).toString());

  watch(query, (value) => {
    if (historyMode === 'push') history.pushState(null, '', urlFor(value));
    else if (historyMode === 'replace') history.replaceState(null, '', urlFor(value));
    historyMode = 'push';
  });

  function handlePopState() {
    update(parse(currentParams()), 'none');
    onPopState?.();
  }

  onMounted(() => {
    window.addEventListener('popstate', handlePopState);
    // Write the URL back in its canonical form: invalid and default values dropped.
    history.replaceState(null, '', urlFor(query.value));
  });

  onBeforeUnmount(() => window.removeEventListener('popstate', handlePopState));

  return { state, query, update };
}

const currentParams = () => new URLSearchParams(location.search);
const urlFor = (query: string) => (query ? `?${query}` : location.pathname);
