import { afterEach, describe, expect, it, vi } from 'vitest';
import { fetchDashboard } from '../api/client';

afterEach(() => {
  vi.restoreAllMocks();
  vi.useRealTimers();
});

describe('dashboard startup retry', () => {
  it('retries a temporary service failure and returns the dashboard', async () => {
    vi.useFakeTimers();
    const dashboard = { windowDays: 14, skus: [] };
    const fetchMock = vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(new Response(JSON.stringify({ detail: 'Service starting' }), { status: 503 }))
      .mockResolvedValueOnce(new Response(JSON.stringify(dashboard), { status: 200 }));

    const result = fetchDashboard(14);
    await vi.advanceTimersByTimeAsync(4_000);

    await expect(result).resolves.toEqual(dashboard);
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
});
