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
  // A form (a file) goes as it is: the browser sets its own type with the boundary.
  const form = typeof FormData !== 'undefined' && body instanceof FormData
  const response = await fetch(`/api${path}`, {
    method,
    headers: body === undefined || form ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : form ? body : JSON.stringify(body),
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
  /** A file as a form, with its other fields. */
  upload: <T>(path: string, fields: Record<string, string>, file: File) => {
    const form = new FormData()
    for (const [key, value] of Object.entries(fields)) form.set(key, value)
    form.set('file', file, file.name)
    return request<T>('POST', path, form)
  },
}
