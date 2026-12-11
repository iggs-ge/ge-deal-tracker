import type { LoginDto, MeDto, StatusDto } from '../src/api/types'
import type { MockResponse } from './mock'

// Server mode (docs/PLAN_0.13.md, section 11). On this PC the app has no login: /api/login, /api/logout and /api/me do not exist (404), as in the mock by
// default. Open /__mock/server in `npm run dev:mock` to play a server: every other /api address answers 401 until the owner signs in.

export const MOCK_OWNER = 'giorgi'
export const MOCK_PASSWORD = 'a long pass phrase'
const PER_MINUTE = 5
const MINUTE = 60_000

const problem = (status: number, title: string): MockResponse => ({ status, body: { title, status } })

/** The answers of server mode around the answers of the app. */
export function createServer(next: (method: string, url: string, body?: unknown) => MockResponse) {
  let user: string | null = null
  let tries: number[] = []

  return function handle(method: string, url: string, body?: unknown): MockResponse {
    const { pathname } = new URL(url, 'http://mock')
    if (method === 'POST' && pathname === '/api/login') {
      const now = Date.now()
      tries = tries.filter((at) => now - at < MINUTE)
      if (tries.length >= PER_MINUTE) return problem(429, 'Too many tries. Wait a minute.')
      tries.push(now)
      const input = body as LoginDto | undefined
      if (input?.user.trim() !== MOCK_OWNER || input.password !== MOCK_PASSWORD) return problem(401, 'Wrong user name or password.')
      user = MOCK_OWNER
      return { status: 204 }
    }
    if (pathname.startsWith('/api/') && !user) return { status: 401 }
    if (method === 'POST' && pathname === '/api/logout') {
      user = null
      return { status: 204 }
    }
    if (method === 'GET' && pathname === '/api/me') return { status: 200, body: { user: user! } satisfies MeDto }
    const answer = next(method, url, body)
    if (method === 'GET' && pathname === '/api/status') return { ...answer, body: { ...(answer.body as StatusDto), signIn: true } }
    return answer
  }
}
