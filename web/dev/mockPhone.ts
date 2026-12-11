import type { PhoneKind, PhoneSettings, TelegramDto, TelegramKindsDto, TelegramLinkDto, TelegramLinkStateDto, TelegramTokenInputDto } from '../src/api/types'
import type { MockResponse, Scenario } from './mock'

// Messages on the phone (docs/PLAN_0.13.md, section 7). The mock never asks Telegram: a token with "bad" in it is refused, one with "offline" cannot reach it.

const MINUTE = 60_000
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()
const problem = (status: number, detail: string, code: string): MockResponse => ({ status, body: { title: 'Problem', status, detail, code } })
const TOKEN = /^\d+:[A-Za-z0-9_-]{30,}$/
const KINDS: PhoneKind[] = ['drops', 'chances', 'sites', 'brief', 'hold']
/** The link is seen as answered this long after it was made, so `npm run dev:mock` shows the wait and then the end. */
const LINKED_AFTER = 8_000

export function createPhone(scenario: Scenario, setPhone: (phone: PhoneSettings) => void) {
  const full = scenario === 'full'
  let state: TelegramDto = {
    tokenSet: full, botName: full ? 'giorgi_deals_bot' : null, chatLinked: full, oldPlaceSet: false, kinds: full ? ['drops', 'sites'] : [], perDay: 20, heldToday: full ? 7 : 0,
    onSince: full ? ago(3 * 24 * 60 * MINUTE) : null, isCopy: false, lastSent: full ? ago(40 * MINUTE) : null, lastError: null,
  }
  let link: { until: number; made: number } | null = null
  const put = (next: Partial<TelegramDto>) => {
    state = { ...state, ...next }
    setPhone({ kinds: state.kinds, perDay: state.perDay, onSince: state.onSince })
  }
  const copy = () => (state.isCopy ? problem(409, 'Only in the real app on port 5080.', 'copy') : null)

  function handle(method: string, path: string, body: unknown): MockResponse | null {
    if (!path.startsWith('/telegram')) return null
    const part = path.slice('/telegram'.length)
    if (method === 'GET' && part === '') return { status: 200, body: state }
    if (method === 'GET' && part === '/link') {
      if (!link) return { status: 200, body: { state: 'expired', secondsLeft: 0 } satisfies TelegramLinkStateDto }
      const left = Math.max(0, Math.ceil((link.until - Date.now()) / 1000))
      if (left === 0) return { status: 200, body: { state: 'expired', secondsLeft: 0 } satisfies TelegramLinkStateDto }
      if (Date.now() - link.made >= LINKED_AFTER) {
        put({ chatLinked: true })
        return { status: 200, body: { state: 'linked', secondsLeft: left } satisfies TelegramLinkStateDto }
      }
      return { status: 200, body: { state: 'waiting', secondsLeft: left } satisfies TelegramLinkStateDto }
    }
    const refused = copy()
    if (refused) return refused
    switch (`${method} ${part}`) {
      case 'PUT /token': {
        const token = ((body as TelegramTokenInputDto | undefined)?.token ?? '').trim()
        if (!TOKEN.test(token)) return problem(400, 'This does not look like a bot token.', 'form')
        if (token.includes('bad')) return problem(400, 'Telegram refused this token.', 'refused')
        if (token.includes('offline')) return problem(502, 'Telegram could not be reached.', 'unreachable')
        const same = state.tokenSet
        put({ tokenSet: true, botName: 'giorgi_deals_bot', chatLinked: same && state.chatLinked })
        return { status: 200, body: { botName: 'giorgi_deals_bot' } }
      }
      case 'POST /link': {
        if (!state.tokenSet) return problem(409, 'Save the token first.', 'noToken')
        const made = Date.now()
        link = { made, until: made + 5 * MINUTE }
        return { status: 200, body: { link: 'https://t.me/giorgi_deals_bot?start=K7Q2M9X4WB3T8C5N', until: new Date(link.until).toISOString() } satisfies TelegramLinkDto }
      }
      case 'POST /webhook-off':
        return { status: 204 }
      case 'PUT /kinds': {
        const input = body as TelegramKindsDto
        if (!state.chatLinked) return problem(400, 'Link your chat first.', 'notLinked')
        if (![10, 20, 50].includes(input.perDay) || input.kinds.some((k) => !KINDS.includes(k))) return problem(400, 'Choose from the list.', 'invalid')
        put({ kinds: input.kinds, perDay: input.perDay, onSince: state.onSince ?? (input.kinds.length > 0 ? new Date().toISOString() : null) })
        return { status: 200, body: state }
      }
      case 'POST /test':
        if (!state.chatLinked) return { status: 200, body: { sent: false, error: 'Telegram not connected' } }
        put({ lastSent: new Date().toISOString(), lastError: null })
        return { status: 200, body: { sent: true, error: null } }
      case 'DELETE ':
        link = null
        put({ tokenSet: false, botName: null, chatLinked: false, kinds: [], onSince: null })
        return { status: 204 }
    }
    return null
  }

  return { handle, connected: () => state.tokenSet && state.chatLinked, settings: (): PhoneSettings => ({ kinds: state.kinds, perDay: state.perDay, onSince: state.onSince }) }
}
