// Shared HTTP helper. The calls for each part of the page live next to its component.

export async function getJson<T>(url: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, { signal, headers: { Accept: 'application/json' } });
  if (!response.ok) {
    throw new Error(await errorMessage(response));
  }
  return (await response.json()) as T;
}

/**
 * The API rejects invalid requests with problem details; their first validation message says what was wrong
 * (e.g. "Unknown transformer ids: 7." from an old link). Other errors only have a status.
 */
async function errorMessage(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as { errors?: Record<string, string[]> };
    const first = Object.values(body?.errors ?? {}).flat()[0];
    if (typeof first === 'string') return first;
  } catch {
    // Not JSON: fall back to the status.
  }
  return `The server answered ${response.status} ${response.statusText}`.trim();
}
