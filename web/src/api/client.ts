import type {
  AdjustInventoryRequest,
  DashboardSummaryDto,
  HealthResponse,
  SkuDetailDto,
  SkuOverviewDto,
} from '../types/api';

const DEFAULT_API_BASE_URL = 'http://localhost:5080';

export function getApiBaseUrl(): string {
  const configured = import.meta.env.VITE_API_BASE_URL;
  const raw = typeof configured === 'string' && configured.trim().length > 0
    ? configured.trim()
    : DEFAULT_API_BASE_URL;
  return raw.replace(/\/+$/, '');
}

export class ApiError extends Error {
  readonly status: number;
  readonly fieldErrors?: Record<string, string[]>;

  constructor(message: string, status: number, fieldErrors?: Record<string, string[]>) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.fieldErrors = fieldErrors;
  }
}

interface ProblemDetailsPayload {
  title?: string;
  detail?: string;
  error?: string;
  errors?: Record<string, string[]>;
}

async function parseErrorResponse(response: Response): Promise<ApiError> {
  const fallbackMessage = `Request failed (${response.status} ${response.statusText || 'Error'})`;
  try {
    const data = (await response.json()) as ProblemDetailsPayload;
    const fieldMessages = data.errors
      ? Object.values(data.errors)
          .flat()
          .filter((msg): msg is string => typeof msg === 'string' && msg.trim().length > 0)
      : [];

    const message =
      fieldMessages[0] ??
      data.detail ??
      data.error ??
      data.title ??
      fallbackMessage;

    return new ApiError(message, response.status, data.errors);
  } catch {
    return new ApiError(fallbackMessage, response.status);
  }
}

async function requestJson<T>(path: string, init?: RequestInit): Promise<T> {
  const url = `${getApiBaseUrl()}${path}`;
  const response = await fetch(url, {
    ...init,
    headers: {
      Accept: 'application/json',
      ...(init?.body ? { 'Content-Type': 'application/json' } : {}),
      ...init?.headers,
    },
  });

  if (!response.ok) {
    throw await parseErrorResponse(response);
  }

  return (await response.json()) as T;
}

export async function fetchHealth(signal?: AbortSignal): Promise<HealthResponse> {
  const url = `${getApiBaseUrl()}/api/status`;
  const response = await fetch(url, {
    signal,
    headers: { Accept: 'application/json' },
  });

  // ASP.NET Core health checks return 503 with the same JSON payload when Degraded/Unhealthy
  try {
    const payload = (await response.json()) as HealthResponse;
    if (payload && typeof payload.status === 'string' && Array.isArray(payload.checks)) {
      return payload;
    }
  } catch {
    // Fall through to structured error
  }

  throw new ApiError(`Health check failed (${response.status})`, response.status);
}

const DASHBOARD_RETRY_WINDOW_MS = 90_000;
const DASHBOARD_RETRY_DELAY_MS = 4_000;

function isTemporaryDashboardError(error: unknown): boolean {
  return error instanceof TypeError ||
    error instanceof SyntaxError ||
    (error instanceof ApiError && [502, 503, 504].includes(error.status));
}

function waitForRetry(signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(signal.reason);
      return;
    }

    const onAbort = () => {
      clearTimeout(timer);
      reject(signal?.reason);
    };
    const timer = setTimeout(() => {
      signal?.removeEventListener('abort', onAbort);
      resolve();
    }, DASHBOARD_RETRY_DELAY_MS);
    signal?.addEventListener('abort', onAbort, { once: true });
  });
}

export async function fetchDashboard(
  windowDays: number,
  signal?: AbortSignal,
): Promise<DashboardSummaryDto> {
  const deadline = Date.now() + DASHBOARD_RETRY_WINDOW_MS;
  while (true) {
    try {
      return await requestJson<DashboardSummaryDto>(
        `/api/dashboard?windowDays=${encodeURIComponent(windowDays)}`,
        { signal },
      );
    } catch (error) {
      if (signal?.aborted || !isTemporaryDashboardError(error) ||
        Date.now() + DASHBOARD_RETRY_DELAY_MS > deadline) {
        throw error;
      }
      await waitForRetry(signal);
    }
  }
}

export function fetchSkuDetail(
  skuCode: string,
  windowDays: number,
  signal?: AbortSignal,
): Promise<SkuDetailDto> {
  return requestJson<SkuDetailDto>(
    `/api/skus/${encodeURIComponent(skuCode)}?windowDays=${encodeURIComponent(windowDays)}`,
    { signal },
  );
}

export function adjustSkuInventory(
  skuCode: string,
  payload: AdjustInventoryRequest,
): Promise<SkuOverviewDto> {
  return requestJson<SkuOverviewDto>(
    `/api/skus/${encodeURIComponent(skuCode)}/inventory-adjustments`,
    {
      method: 'POST',
      body: JSON.stringify(payload),
    },
  );
}
