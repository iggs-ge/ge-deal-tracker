import type { UsGroupDto, UsImportResultDto, UsLaneMode, UsShopRowDto, UsShopSettings, UsShopsInputDto, UsShopsPageDto, UsShopsSummaryDto, UsShopState } from '../src/api/types'
import type { MockResponse, Scenario } from './mock'

// US shops read by the shop reader (docs/PLAN_0.14.md, sections 5, 7.6 and 9). Made-up hosts only; nothing of a person.

const MINUTE = 60_000
const DAY = 24 * 60 * MINUTE
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()
const dayAgo = (days: number) => new Date(Date.now() - days * DAY).toISOString().slice(0, 10)
const problem = (status: number, detail: string, code?: string): MockResponse => ({ status, body: { title: 'Problem', status, detail, code } })
const PAGE = 20
const MOST = [0, 100, 300, 500, 1000, 2000]
const GROUPS: [string, string, number][] = [
  ['electronics', 'Electronics', 1000], ['phones', 'Phones', 300], ['laptops', 'Laptops', 300], ['cameras', 'Cameras', 300], ['consoles', 'Consoles and games', 400],
  ['tools', 'Tools', 300], ['auto', 'Car parts', 600], ['toys', 'Toys and LEGO', 600], ['fashion', 'Clothes and shoes', 1900], ['cosmetics', 'Cosmetics', 800],
  ['home', 'Home', 800], ['sports', 'Sports', 700],
]
const REASONS: Partial<Record<UsShopState, string>> = {
  refused: 'Refused: HTTP 430 (too many requests)', passwordPage: 'Password page: the shop is closed', robotsForbids: 'robots.txt forbids it',
  notShopify: 'Not a Shopify shop any more (HTTP 404)', notDollars: 'Prices in CAD', tooSmall: '12 products, fewer than 50',
  otherGoods: 'None of its goods is of a type of shop you resell', groupFull: 'Cameras has its most shops', neverRead: 'Never read: Amazon, Walmart, Target, eBay, Best Buy',
}

function makeRows(count: number): UsShopRowDto[] {
  const states: UsShopState[] = ['ok', 'ok', 'ok', 'ok', 'ok', 'ok', 'ok', 'refused', 'ok', 'robotsForbids', 'ok', 'passwordPage', 'ok', 'waiting', 'notShopify', 'waiting', 'notDollars', 'tooSmall', 'otherGoods', 'waiting']
  return Array.from({ length: count }, (_, i) => {
    const state = states[i % states.length]
    const [group, groupName] = GROUPS[i % GROUPS.length]
    const read = state === 'ok' || state === 'refused'
    return {
      id: i + 1, host: `${['north', 'river', 'maple', 'cedar', 'harbor', 'summit'][i % 6]}-${group}-${i + 1}.com`, name: null, state, reason: REASONS[state] ?? null,
      group, groupName, lastReadAt: read ? ago(((i * 37) % (6 * 24 * 60)) * MINUTE + 20 * MINUTE) : null, roundDoneOn: state === 'ok' ? dayAgo(i % 7) : null,
      nextPage: i % 11 === 3 ? 3 : 1, items: state === 'ok' ? 40 + ((i * 53) % 1900) : 0, pagesToday: state === 'ok' && i % 7 === 0 ? 1 + (i % 4) : 0,
      offByOwner: i === 4, canReadAgain: i === 4, onlyFirstPage: state === 'ok' && i % 13 === 5,
    }
  })
}

export function createUsShops(scenario: Scenario, usaOn: () => boolean) {
  const full = scenario === 'full' || scenario === 'running'
  let settings: UsShopSettings = { on: full, groups: full ? { fashion: { on: false, most: 1900 } } : {}, leftOutKinds: [], onSince: full ? ago(5 * DAY) : null }
  let rows = full ? makeRows(146) : []
  // Made up: 20 of the shops came from the research, the rest from a file of the owner.
  const fromFile = () => Math.max(0, rows.length - 20)
  // As the server counts: a shop the owner stopped counts as "stopped by you", not in its state.
  const count = (state: UsShopState) => rows.filter((r) => r.state === state && !r.offByOwner).length
  const groupOn = (code: string | null) => code === null || settings.groups[code]?.on !== false

  function lane(): [UsLaneMode, string | null, string | null] {
    if (!usaOn() || !settings.on) return ['off', null, null]
    if (scenario === 'running') return ['waiting', ago(-7 * MINUTE), 'A shop answered 430 (too many requests): every US shop waits 10 minutes.']
    return ['reading', null, null]
  }

  function summary(): UsShopsSummaryDto {
    const groups: UsGroupDto[] = GROUPS.map(([code, name, most]) => {
      const own = settings.groups[code]
      return { code, name, on: own?.on ?? true, most: own?.most ?? most, defaultMost: most, kept: rows.filter((r) => r.group === code && r.state === 'ok').length }
    })
    const [mode, until, why] = lane()
    const kept = count('ok')
    const sent = full ? 1764 : 0
    return {
      marketOn: usaOn(), on: settings.on, shops: rows.length, kept, readIn7Days: full ? kept - 3 : 0, refused: count('refused'), robotsForbids: count('robotsForbids'),
      passwordPage: count('passwordPage'), waiting: count('waiting'), offByYou: rows.filter((r) => r.offByOwner).length,
      other: (['notShopify', 'notDollars', 'notUsa', 'tooSmall', 'groupFull', 'neverRead', 'moved', 'otherGoods'] as const).reduce((sum, s) => sum + count(s), 0),
      sentToday: sent, dayLimit: 6000, sentThisHour: full ? 118 : 0, hourLimit: 250, bytesToday: full ? 412_000_000 : 0, lane: mode, laneUntil: until, laneWhy: why,
      roundDays: 7, pagesAShop: 20, gapSeconds: 15, items: rows.reduce((sum, r) => sum + r.items, 0), itemShops: kept, newestAt: full ? ago(4 * MINUTE) : null,
      oldestAt: full ? ago(6 * DAY + 3 * 60 * MINUTE) : null, stoppedOn: null, groups, neverRead: REASONS.neverRead!,
      userAgent: 'GeDealTracker/0.14 (personal price reader; obeys robots.txt)', listHosts: fromFile(), checked: fromFile() - count('waiting'),
      checksToday: full ? 212 : 0, checkShare: full ? 1430 : 3000, checkDaysLeft: count('waiting') > 0 ? Math.ceil((count('waiting') * 2.2) / (full ? 1430 : 3000)) : null,
      itemsAbout: false, readNow: readNow(), reachADay: 4374,
    }
  }

  function page(query: URLSearchParams): UsShopsPageDto {
    const state = query.get('state') ?? ''
    const group = query.get('group') ?? ''
    const q = (query.get('q') ?? '').toLowerCase()
    const found = rows.filter((r) => (state === '' || (state === 'off' ? r.offByOwner : r.state === state)) && (group === '' || r.group === group) && r.host.includes(q))
    const at = Math.max(1, Number(query.get('page') || 1))
    return { rows: found.slice((at - 1) * PAGE, at * PAGE), total: found.length, page: at, pageSize: PAGE }
  }

  function handle(method: string, path: string, query: URLSearchParams, body: unknown): MockResponse | null {
    if (method === 'GET' && path === '/us-shops/summary') return { status: 200, body: summary() }
    if (method === 'GET' && path === '/us-shops') return { status: 200, body: page(query) }
    if (method === 'GET' && path === '/settings/us-shops') return { status: 200, body: settings }
    if (method === 'PUT' && path === '/settings/us-shops') {
      const input = body as UsShopsInputDto
      if (Object.entries(input.groups ?? {}).some(([code, g]) => !GROUPS.some(([c, , most]) => c === code && (MOST.includes(g.most) || g.most === most))))
        return { status: 400, body: { title: 'Problem', status: 400, errors: { groups: ['Choose a group from the list, and most shops from 0, 100, 300, 500, 1000, 2000 or its usual number.'] } } }
      settings = { on: input.on, groups: input.groups ?? {}, leftOutKinds: input.leftOutKinds ?? [], onSince: input.on && !settings.on ? new Date().toISOString() : input.on ? settings.onSince : null }
      return { status: 200, body: settings }
    }
    if (method === 'POST' && path === '/us-shops/import') {
      const form = body as { shopifyOnly?: string; file?: { name: string; size: number } }
      if (!form.file || form.file.size === 0) return problem(400, 'Choose a file.')
      if (form.file.size > 10 * 1024 * 1024) return problem(400, 'Choose a file of at most 10 MB.')
      // Made up: about one line in 60 bytes, a few left out by reason.
      const lines = Math.max(1, Math.round(form.file.size / 60))
      const result: UsImportResultDto = {
        kept: Math.round(lines * 0.8), noHost: 1, duplicate: Math.round(lines * 0.05), known: Math.min(rows.length, Math.round(lines * 0.02)), neverRead: lines > 50 ? 3 : 0,
        notUs: Math.round(lines * 0.12), myShopify: 0, tooMany: 0, dnsCheck: form.shopifyOnly === 'true',
      }
      const start = rows.length
      rows = [...rows, ...Array.from({ length: Math.min(result.kept, 200) }, (_, i): UsShopRowDto => ({
        id: start + i + 1, host: `added-shop-${start + i + 1}.com`, name: null, state: 'waiting', reason: null, group: null, groupName: null, lastReadAt: null, roundDoneOn: null,
        nextPage: 1, items: 0, pagesToday: 0, offByOwner: false, canReadAgain: false, onlyFirstPage: false,
      }))]
      return { status: 200, body: result }
    }
    const match = /^\/us-shops\/(\d+)\/(off|on)$/.exec(path)
    if (method === 'POST' && match) {
      const row = rows.find((r) => r.id === Number(match[1]))
      if (!row) return problem(404, 'Not found')
      const off = match[2] === 'off'
      if (!off && ['refused', 'passwordPage', 'neverRead'].includes(row.state)) return problem(409, 'This shop refused us. It is never asked again.', 'refused')
      rows = rows.map((r) => (r === row ? { ...r, offByOwner: off, canReadAgain: off } : r))
      return { status: 200, body: rows.find((r) => r.id === row.id) }
    }
    return null
  }

  /** "Read US shops" and the shops kept, for the parts of the product page, the board and the ideas. */
  const readNow = () => rows.filter((r) => r.state === 'ok' && !r.offByOwner && r.lastReadAt !== null && groupOn(r.group)).length
  const reading = () => ({ on: settings.on, kept: readNow() })
  return { handle, reading }
}
