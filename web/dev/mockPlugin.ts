import { Buffer } from 'node:buffer'
import type { Plugin } from 'vite'
import { createMock, SCENARIOS, type Scenario } from './mock'

/** Answers /api in `npm run dev:mock`. Open /__mock/today, /empty, /early, /running, /full or /error to switch what it plays. */
export function mockApi(): Plugin {
  let mock = createMock('full')
  return {
    name: 'mock-api',
    apply: 'serve',
    // Nobody should take these numbers for real ones, also not in a screenshot.
    transformIndexHtml: () => [
      { tag: 'div', attrs: { style: 'position:fixed;right:8px;bottom:72px;z-index:99;padding:2px 8px;border-radius:8px;background:#8a3ffc;color:#fff;font:600 12px system-ui;pointer-events:none' }, children: 'Made-up data', injectTo: 'body' },
    ],
    configureServer(server) {
      server.middlewares.use((request, response, next) => {
        const url = request.url ?? '/'
        const scenario = SCENARIOS.find((x) => url === `/__mock/${x}`) as Scenario | undefined
        if (scenario) {
          mock = createMock(scenario)
          response.writeHead(302, { Location: '/' }).end()
          return
        }
        if (!url.startsWith('/api/')) return next()
        const chunks: Buffer[] = []
        request.on('data', (chunk: Buffer) => chunks.push(chunk))
        request.on('end', () => {
          const text = Buffer.concat(chunks).toString()
          const result = mock.handle(request.method ?? 'GET', url, text ? JSON.parse(text) : undefined)
          response.writeHead(result.status, { 'Content-Type': 'application/json' })
          response.end(result.body === undefined ? undefined : JSON.stringify(result.body))
        })
      })
    },
  }
}
