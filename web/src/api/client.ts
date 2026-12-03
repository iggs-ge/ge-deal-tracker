import type { ProblemDetails } from './types'

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ProblemDetails | null,
  ) {
    super(problem?.detail ?? problem?.title ?? `Request failed (${status})`)
  }
}

type Query = Record<string, string | number | boolean | null | undefined>

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const response = await fetch(`/api${path}`, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  const text = await response.text()
  if (!response.ok) {
    let problem: ProblemDetails | null = null
    try {
      problem = JSON.parse(text)
    } catch {
      // not a problem document
    }
    throw new ApiError(response.status, problem)
  }
  return (text ? JSON.parse(text) : undefined) as T
}

export const api = {
  get: <T>(path: string, query: Query = {}) => {
    const params = new URLSearchParams()
    for (const [key, value] of Object.entries(query)) if (value != null && value !== '') params.set(key, String(value))
    return request<T>('GET', params.size ? `${path}?${params}` : path)
  },
  post: <T>(path: string, body: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  patch: <T>(path: string, body: unknown) => request<T>('PATCH', path, body),
  delete: (path: string) => request<void>('DELETE', path),
}
