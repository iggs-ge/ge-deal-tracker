import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import { createMock, type Scenario } from '../dev/mock'
import { createQueryClient } from '../src/api/queryClient'
import { App } from '../src/App'
import { ToastProvider } from '../src/components/toast'
import { I18nProvider, type Lang } from '../src/i18n'

export interface Call {
  method: string
  url: string
  body: unknown
}

/** They are sent with a body, but only ask something. */
const QUESTIONS = /\/(products\/view|live-checks\/estimate|listings\/\d+\/plan)$/

/**
 * The real app at an address, with the mock behind fetch. Returns the calls that changed something.
 * "adapt" changes an answer of the mock before the app gets it.
 */
export function renderApp(path: string, scenario: Scenario = 'full', lang: Lang = 'en', adapt: (url: string, answer: unknown) => void = () => {}) {
  localStorage.setItem('lang', lang)
  const mock = createMock(scenario)
  const changes: Call[] = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    const method = init.method ?? 'GET'
    const body = init.body ? JSON.parse(init.body as string) : undefined
    if (method !== 'GET' && !QUESTIONS.test(url)) changes.push({ method, url, body })
    const result = structuredClone(mock.handle(method, url, body))
    adapt(url, result.body)
    return new Response(result.body === undefined ? null : JSON.stringify(result.body), { status: result.status })
  })
  const client = createQueryClient()
  client.setDefaultOptions({ queries: { ...client.getDefaultOptions().queries, retry: false } })
  const { unmount } = render(
    <QueryClientProvider client={client}>
      <I18nProvider>
        <ToastProvider>
          <MemoryRouter initialEntries={[path]}>
            <App />
          </MemoryRouter>
        </ToastProvider>
      </I18nProvider>
    </QueryClientProvider>,
  )
  return { changes, unmount }
}
