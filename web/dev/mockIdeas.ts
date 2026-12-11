// How ideas turned out (docs/PLAN_0.13.md, section 6). `early`: ideas written down since yesterday, none judged yet; `full`: kinds judged after 7 and
// 30 days, one with too few cases, nothing after 90 days yet. Asking prices, not sales: only the purchases are money really made.
import type { FlipSummaryDto, IdeaKindResultDto, IdeaLookDto, IdeaRowDto, IdeasResultsDto } from '../src/api/types'
import { type MockResponse, problem, type Scenario } from './mock'
import { dayIn } from './mockShops'

const NEEDED = 10
const PAGE = 20
const KINDS = ['chance', 'budget', 'niche', 'good', 'usa', 'hold'] as const

/** [kind, written, after 7: held, shrank, gone, unknown, after 30: the same] in `full`; written down from 40 days ago. */
const FULL: [string, number, number[], number[]][] = [
  ['chance', 38, [21, 6, 5, 2], [9, 3, 6, 1]],
  ['budget', 120, [61, 22, 18, 9], [20, 8, 9, 4]],
  ['niche', 9, [2, 1, 1, 0], [1, 0, 1, 0]],
  ['good', 640, [402, 0, 133, 41], [150, 0, 71, 12]],
  ['hold', 14, [5, 0, 2, 1], [2, 0, 1, 0]],
]
const MEDIAN: Record<string, number> = { chance: -3.4, budget: -1.2, niche: 0, good: 1.6, hold: -4.1 }

const ago = (days: number) => new Date(Date.now() - days * 86_400_000).toISOString()

function kinds(scenario: Scenario, after: number): IdeaKindResultDto[] {
  if (scenario === 'early')
    return [
      { kind: 'budget', written: 18, judged: 0, held: 0, shrank: 0, gone: 0, unknown: 0, medianChangePct: null, medianOf: 0, tooEarlyFrom: dayIn(-1 + after), enough: false },
      { kind: 'good', written: 200, judged: 0, held: 0, shrank: 0, gone: 0, unknown: 0, medianChangePct: null, medianOf: 0, tooEarlyFrom: dayIn(-1 + after), enough: false },
      { kind: 'hold', written: 2, judged: 0, held: 0, shrank: 0, gone: 0, unknown: 0, medianChangePct: null, medianOf: 0, tooEarlyFrom: dayIn(-1 + after), enough: false },
    ]
  return FULL.map(([kind, written, seven, thirty]) => {
    const parts = after === 7 ? seven : after === 30 ? thirty : [0, 0, 0, 0]
    const judged = parts.reduce((sum, x) => sum + x, 0)
    const [held, shrank, gone, unknown] = parts
    return {
      kind, written, judged, held, shrank, gone, unknown, medianChangePct: judged === 0 || kind === 'niche' ? null : MEDIAN[kind],
      medianOf: judged === 0 || kind === 'niche' ? 0 : judged - unknown,
      tooEarlyFrom: judged < written ? dayIn(after === 90 ? 50 : after === 30 ? 2 : 1) : null, enough: judged - unknown >= NEEDED,
    }
  })
}

const look = (after: number, daysAgo: number, result: string | null, changePct: number | null = null): IdeaLookDto => ({
  after, due: dayIn(-daysAgo + after), result, referenceNow: null, lowestNow: null, changePct: result === 'unknown' ? null : changePct,
})

/** Every idea: newest first. Names are of the made-up goods of the mock. */
function rows(scenario: Scenario): IdeaRowDto[] {
  const early = scenario === 'early'
  const out: IdeaRowDto[] = []
  const things: [string, string, number | null, number | null, number | null, string | null][] = [
    ['good', 'Samsung Galaxy A55, 8/256', 1, 1_049, 1_199, null],
    ['budget', 'Bosch drill GSB 13 RE', 2, 189, 239, 'otherShop'],
    ['chance', 'LEGO Technic 42151', 3, 129, 179, 'otherShop'],
    ['hold', 'Philips air fryer HD9252', 4, 229, 205, 'hold'],
    ['niche', 'Construction sets, LEGO, Technic', null, null, null, 'begin'],
    ['usa', 'Apple AirPods Pro 2', 5, 512, 649, 'shop'],
    ['good', 'Milk, Atena, 3.2%, 1 l', 6, 3.9, 4.6, null],
  ]
  for (let i = 0; i < 45; i++) {
    const [kind, name, product, price, reference, reason] = things[i % things.length]
    const daysAgo = early ? 1 : 1 + Math.floor(i * 0.9)
    const day = dayIn(-daysAgo)
    const judged7 = !early && daysAgo >= 7
    const judged30 = !early && daysAgo >= 30
    const result = (n: number) => (['held', 'held', 'shrank', 'gone', 'unknown'] as const)[(i + n) % 5]
    out.push({
      id: 1000 - i, day, kind, productId: product, name: i === 9 ? null : name, price, priceSeenAt: price === null ? null : ago(daysAgo + (i % 3)),
      reference, referenceSeenAt: ['chance', 'budget', 'usa'].includes(kind) ? ago(daysAgo + ((i + 1) % 4)) : null, reason, disappearedOn: i === 2 && !early ? dayIn(-1) : null,
      looks: [
        judged7 ? look(7, daysAgo, kind === 'good' && result(0) === 'shrank' ? 'held' : result(0), kind === 'niche' ? null : ((i % 7) - 3) * 1.4) : look(7, daysAgo, null),
        judged30 ? look(30, daysAgo, result(1), kind === 'niche' ? null : ((i % 5) - 2) * 2.1) : look(30, daysAgo, null),
        look(90, daysAgo, null),
      ],
    })
  }
  return out
}

export function createIdeas(scenario: Scenario, flips: () => FlipSummaryDto) {
  const none = scenario === 'empty' || scenario === 'today'

  function results(query: URLSearchParams): MockResponse {
    const after = Number(query.get('after') ?? 7)
    const kind = query.get('kind') || null
    if (![7, 30, 90].includes(after)) return problem(400, 'Choose 7, 30 or 90.')
    if (kind && !(KINDS as readonly string[]).includes(kind)) return problem(400, 'This kind of idea does not exist.')
    const all = none ? [] : kinds(scenario, after).filter((x) => !kind || x.kind === kind)
    const judged = all.reduce((sum, x) => sum + x.judged, 0)
    const written = all.reduce((sum, x) => sum + x.written, 0)
    const waits = all.map((x) => x.tooEarlyFrom).filter((x) => x !== null).toSorted()
    // With all kinds, good prices are left out of the middle change.
    const medianOf = all.filter((x) => kind || x.kind !== 'good').reduce((sum, x) => sum + x.medianOf, 0)
    const body: IdeasResultsDto = {
      asOf: ago(0.003), after, kind, written, writtenSince: written === 0 ? null : dayIn(scenario === 'early' ? -1 : -40), judged,
      held: all.reduce((sum, x) => sum + x.held, 0), unknown: all.reduce((sum, x) => sum + x.unknown, 0), medianChangePct: medianOf === 0 ? null : kind ? MEDIAN[kind] : -0.8, medianOf,
      tooEarlyFrom: judged === 0 && waits.length > 0 ? waits[0] : null, needed: NEEDED, kinds: all, flips: flips(),
    }
    return { status: 200, body }
  }

  function list(query: URLSearchParams): MockResponse {
    const kind = query.get('kind') || null
    const page = Number(query.get('page') ?? 1)
    const all = none ? [] : rows(scenario).filter((x) => !kind || x.kind === kind)
    return { status: 200, body: { rows: all.slice((page - 1) * PAGE, page * PAGE), total: all.length, page, pageSize: PAGE } }
  }

  return {
    handle(method: string, path: string, query: URLSearchParams): MockResponse | null {
      if (method !== 'GET') return null
      if (path === '/resell/ideas-results') return results(query)
      if (path === '/resell/ideas-results/rows') return list(query)
      return null
    },
  }
}
