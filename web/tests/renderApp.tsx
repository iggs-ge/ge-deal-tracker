import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import { createMock, type Scenario } from '../dev/mock'
import { createQueryClient } from '../src/api/queryClient'
import { App, preloadPages } from '../src/App'
import { ToastProvider } from '../src/components/toast'

// Every page is there before the first test begins, so no test waits for a lazy page to load.
await preloadPages()

export interface Call {
  method: string
  url: string
  body: unknown
}

/** They are sent with a body, but only ask something. */
const QUESTIONS = /\/(products\/view|shops\/updates\/estimate|shops\/targets\/preview|resell\/calculate|import\/landed|live-checks\/estimate|listings\/\d+\/plan)$/

/**
 * The real app at an address, with the mock behind fetch. Returns the calls that changed something.
 * "server" plays server mode: a sign-in first (dev/mockServer.ts).
 * "adapt" changes an answer of the mock before the app gets it. "hold" names addresses that never answer. "client" can read an answer again at once, without
 * waiting for its time.
 */
export function renderApp(path: string, scenario: Scenario = 'full', adapt: (url: string, answer: unknown) => void = () => {}, hold: (url: string) => boolean = () => false, { server = false }: { server?: boolean } = {}) {
  const mock = createMock(scenario, { server })
  const changes: Call[] = []
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    if (hold(url)) return new Promise<Response>(() => {})
    const method = init.method ?? 'GET'
    // A file goes as a form: the mock gets its fields and the name, size and type of the file.
    const body = init.body instanceof FormData ? formOf(init.body) : init.body ? JSON.parse(init.body as string) : undefined
    if (method !== 'GET' && !QUESTIONS.test(url)) changes.push({ method, url, body })
    const result = structuredClone(mock.handle(method, url, body))
    adapt(url, result.body)
    return new Response(result.body === undefined ? null : JSON.stringify(result.body), { status: result.status })
  })
  const client = createQueryClient()
  client.setDefaultOptions({ queries: { ...client.getDefaultOptions().queries, retry: false } })
  const { unmount } = render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter initialEntries={[path]}>
          <App />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
  return { changes, unmount, client }
}

/** A form as the mock takes it: its fields, and of a file only its name, size and type (as dev/mockPlugin.ts reads them). */
function formOf(form: FormData) {
  return Object.fromEntries([...form.entries()].map(([key, value]) => [key, typeof value === 'string' ? value : { name: value.name, size: value.size, type: value.type }]))
}
