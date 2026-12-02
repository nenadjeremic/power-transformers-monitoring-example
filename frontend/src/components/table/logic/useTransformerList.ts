import { onBeforeUnmount, ref } from 'vue';
import { totalPages, type TableState } from './tableState';
import { fetchTransformers, type PagedResult, type TransformerListItem } from './transformersApi';

/**
 * Loads the page of transformers that `state` describes.
 * `onPageOutOfRange` is called instead of showing an empty page when the requested page is past the last one.
 */
export function useTransformerList(state: TableState, onPageOutOfRange: (lastPage: number) => void) {
  const result = ref<PagedResult<TransformerListItem> | null>(null);
  const loading = ref(false);
  const error = ref<string | null>(null);
  let controller: AbortController | null = null;

  async function load() {
    // Only the latest request counts: an older, slower response must not overwrite a newer one.
    controller?.abort();
    const current = (controller = new AbortController());
    loading.value = true;
    error.value = null;

    try {
      const data = await fetchTransformers({ ...state }, current.signal);

      // A shared link can point past the last page once the data has changed: show the last page instead.
      const lastPage = totalPages(data.total, data.pageSize);
      if (data.total > 0 && state.page > lastPage) {
        onPageOutOfRange(lastPage);
        return;
      }

      result.value = data;
    } catch (e) {
      if (current.signal.aborted) return;
      error.value = e instanceof Error ? e.message : String(e);
    } finally {
      if (controller === current) loading.value = false;
    }
  }

  onBeforeUnmount(() => controller?.abort());

  return { result, loading, error, load };
}
