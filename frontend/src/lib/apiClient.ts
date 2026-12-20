import type { LoginResponse } from '../types/auth';

// Access token lives strictly in memory (never LocalStorage / SessionStorage).
let inMemoryAccessToken: string | null = null;
let refreshPromise: Promise<string | null> | null = null;

export function setAccessToken(token: string | null): void {
  inMemoryAccessToken = token;
}

export function getAccessToken(): string | null {
  return inMemoryAccessToken;
}

export class ApiError extends Error {
  public readonly status: number;
  public readonly detail: string;

  constructor(status: number, detail: string) {
    super(detail);
    this.status = status;
    this.detail = detail;
  }
}

interface ProblemResponse {
  detail?: string;
  title?: string;
  errors?: string[] | Record<string, string[]>;
}

async function parseErrorDetail(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as ProblemResponse;
    if (body.detail) return body.detail;
    if (Array.isArray(body.errors) && body.errors.length > 0) return body.errors.join(' ');
    if (body.title) return body.title;
  } catch {
    // ignore non-JSON error bodies
  }
  return `Request failed with status ${response.status}`;
}

export async function tryRefreshToken(): Promise<string | null> {
  if (refreshPromise) {
    return refreshPromise;
  }

  refreshPromise = (async () => {
    try {
      const response = await fetch('/api/v1/auth/refresh', {
        method: 'POST',
        credentials: 'include',
        headers: {
          'X-Requested-With': 'HammerBudget',
        },
      });
      if (!response.ok) {
        inMemoryAccessToken = null;
        return null;
      }
      const data = (await response.json()) as LoginResponse;
      inMemoryAccessToken = data.accessToken;
      return data.accessToken;
    } catch {
      inMemoryAccessToken = null;
      return null;
    } finally {
      refreshPromise = null;
    }
  })();

  return refreshPromise;
}

export async function apiRequest<T>(
  path: string,
  options: RequestInit = {},
  retryOnUnauthorized = true,
): Promise<T> {
  const headers = new Headers(options.headers);
  headers.set('X-Requested-With', 'HammerBudget');
  if (!(options.body instanceof FormData) && options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }
  if (inMemoryAccessToken) {
    headers.set('Authorization', `Bearer ${inMemoryAccessToken}`);
  }

  const response = await fetch(path, {
    ...options,
    credentials: 'include',
    headers,
  });

  if (response.status === 401 && retryOnUnauthorized && !path.startsWith('/api/v1/auth/login')) {
    const nextToken = await tryRefreshToken();
    if (nextToken) {
      return apiRequest<T>(path, options, false);
    }
  }

  if (!response.ok) {
    throw new ApiError(response.status, await parseErrorDetail(response));
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('text/csv')) {
    return (await response.blob()) as unknown as T;
  }

  return (await response.json()) as T;
}
