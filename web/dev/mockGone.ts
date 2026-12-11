// Goods that disappear (docs/PLAN_0.13.md, section 5). `early`: kept for 3 days, so nothing can be judged until 9 January (today + 32 days);
// `full`: kinds with every verdict. Always "disappeared", never "sold".
import type { DashboardGoneDto, GoneKindDto, GoneProductRowDto, GoneSpeedDto, GoneVerdict, ProductGoneDto } from '../src/api/types'
import { type MockResponse, problem, type Scenario } from './mock'
import { dayIn } from './mockShops'

const KIND_CASES = 20
const PRODUCT_CASES = 5

const SHOPS: [string, string][] = [
  ['kalaki', 'Kalaki Market'],
  ['mtkvari', 'Mtkvari Foods'],
  ['modis', 'Modis Saxli'],
  ['fexi', 'Fexi'],
  ['ostati', 'Ostati'],
  ['tsigni', 'Tsignis Taro'],
]

/** [code, name, cohort, shops, gone within 14, gone within 30 or null when not ready, median days, came back] */
const KINDS: [string, string, number, number, number, number | null, number | null, number][] = [
  ['milk', 'Milk', 48, 5, 31, 39, 5, 2],
  ['bread', 'Bread', 36, 4, 22, 28, 4, 1],
  ['christmas-trees', 'Christmas trees', 24, 3, 13, null, 9, 0],
  ['phones', 'Phones', 64, 6, 18, 27, 11, 3],
  ['cola', 'Cola', 30, 4, 9, 14, 8, 1],
  ['laptops', 'Laptops', 29, 4, 2, 2, 12, 0],
  ['sofas', 'Sofas', 22, 3, 1, 2, 17, 0],
  ['construction-sets', 'Construction sets', 21, 3, 2, null, 10, 1],
  ['guitars', 'Guitars', 9, 2, 1, 2, 14, 0],
  ['tvs', 'TVs', 14, 4, 3, null, 7, 0],
  ['power-tools', 'Power tools', 22, 4, 12, 15, 6, 0],
]

const pctOf = (gone: number, cases: number) => gone / cases

function verdictOf(cohort: number, shops: number, in14: number, in30: number | null, tooEarly: string): [GoneVerdict, string | null] {
  if (cohort < KIND_CASES || shops < 3) return ['notEnough', null]
  if (pctOf(in14, cohort) >= 0.5) return ['fast', null]
  if (in30 === null) return pctOf(in14, cohort) <= 0.1 ? ['tooEarly', tooEarly] : ['between', null]
  return pctOf(in30, cohort) <= 0.1 ? ['slow', null] : ['between', null]
}

function kinds(window: number): GoneKindDto[] {
  return KINDS.map(([kind, name, cohort, shops, in14, in30, median, cameBack]) => {
    const [verdict, tooEarlyFrom] = verdictOf(cohort, shops, in14, in30, dayIn(6))
    return {
      kind, name, cohort: window === 30 && in30 === null ? 0 : cohort, shops,
      within14: { gone: in14, cases: cohort }, within30: in30 === null ? null : { gone: in30, cases: cohort },
      medianDays: median, cameBack, verdict, needed: KIND_CASES, tooEarlyFrom, firstDay: dayIn(-118), lastDay: dayIn(window === 30 ? -47 : -31),
    }
  })
}

/** The middle of the kinds' middles, each counted as often as its cases that disappeared in the window: one kind alone gives its own. */
function middleOf(rows: GoneKindDto[], window: number): number | null {
  const days = rows.flatMap((x) => Array<number>((window === 30 ? x.within30 : x.within14)?.gone ?? 0).fill(x.medianDays ?? 0))
  if (days.length === 0) return null
  const sorted = days.toSorted((a, b) => a - b)
  const mid = Math.floor(sorted.length / 2)
  return sorted.length % 2 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2
}

/** Products of one kind as the server ranks them: those that can be judged first, the fastest first. Ids are products of the mock shops. */
function productsOf(kind: GoneKindDto): GoneProductRowDto[] {
  return Array.from({ length: 6 }, (_, i) => {
    const cohort = 3 + ((i * 3) % 7)
    const shops = Math.min(cohort, 2 + (i % 3))
    const gone = Math.round(cohort * Math.max(0, 0.9 - i * 0.17))
    const verdict: GoneVerdict = cohort < PRODUCT_CASES ? 'notEnough' : gone * 2 >= cohort ? 'fast' : 'between'
    return { productId: 1 + i, name: `${kind.name} ${i + 1}`, cohort, shops, within14: { gone, cases: cohort }, medianDays: gone === 0 ? null : 4 + i * 2, verdict, tooEarlyFrom: null }
  }).toSorted((a, b) => Number(a.verdict === 'notEnough') - Number(b.verdict === 'notEnough') || b.within14!.gone / b.cohort - a.within14!.gone / a.cohort || b.cohort - a.cohort)
}

/** The tags of idea rows: only kinds with a fast or a slow verdict. */
export function speedOf(scenario: Scenario, kind: string): GoneSpeedDto | null {
  if (scenario !== 'full') return null
  const x = kinds(14).find((k) => k.kind === kind)
  if (!x) return null
  if (x.verdict === 'fast') return { verdict: 'fast', gone: x.within14!.gone, cases: x.within14!.cases, window: 14 }
  if (x.verdict === 'slow') return { verdict: 'slow', gone: x.within30!.gone, cases: x.within30!.cases, window: 30 }
  return null
}

export function createGone(scenario: Scenario) {
  const early = scenario === 'early'
  const none = scenario === 'empty' || scenario === 'today'

  function board(query: URLSearchParams): MockResponse {
    const window = Number(query.get('window') ?? 14)
    if (window !== 14 && window !== 30) return problem(400, 'Choose 14 or 30.')
    const kind = query.get('kind') ?? ''
    const shop = query.get('shop') ?? ''
    if (kind && !KINDS.some((x) => x[0] === kind)) return problem(400, 'This kind does not exist.')
    if (shop && !SHOPS.some((x) => x[0] === shop)) return problem(400, 'This shop does not exist.')
    const shown = early || none ? [] : kinds(window).filter((x) => !kind || x.kind === kind).map((x) => (shop ? { ...x, cohort: Math.round(x.cohort / 4), shops: 1, within14: x.within14 && { gone: Math.round(x.within14.gone / 4), cases: Math.round(x.within14.cases / 4) }, within30: x.within30 && { gone: Math.round(x.within30.gone / 4), cases: Math.round(x.within30.cases / 4) }, verdict: 'notEnough' as const, tooEarlyFrom: null } : x))
    // Ranked as the server ranks them: the highest share of the window first.
    const share = (x: GoneKindDto) => { const s = window === 30 ? x.within30 : x.within14; return s && s.cases > 0 ? s.gone / s.cases : -1 }
    shown.sort((a, b) => share(b) - share(a) || b.cohort - a.cohort || a.name.localeCompare(b.name))
    const counted = shown.filter((x) => x.cohort > 0)
    const products = kind && !shop && counted.length === 1 ? productsOf(counted[0]) : []
    const cases = counted.reduce((sum, x) => sum + x.cohort, 0)
    const within = counted.reduce((sum, x) => sum + ((window === 30 ? x.within30 : x.within14)?.gone ?? 0), 0)
    const body: DashboardGoneDto = {
      asOf: new Date(Date.now() - 4 * 60_000).toISOString(), window, cases, within, medianDays: cases === 0 ? null : middleOf(counted, window),
      tooEarlyFrom: early ? dayIn(32 + (window === 30 ? 16 : 0)) : null,
      leftOut: none ? [] : early
        ? [{ reason: 'startedBefore', count: 1_240 }, { reason: 'waiting', count: 12 }]
        : [{ reason: 'startedBefore', count: 3_912 }, { reason: 'rotatingList', count: 214 }, { reason: 'aggregator', count: 168 }, { reason: 'rareReads', count: 57 }, { reason: 'siteTrouble', count: 21 }, { reason: 'cameBack', count: 8 }, { reason: 'waiting', count: 96 }],
      kinds: shown,
      kindChoices: none ? [] : KINDS.map(([code, name]) => ({ code, name })),
      shopChoices: none ? [] : SHOPS.map(([code, name]) => ({ code, name })),
      secondHand: { removed: early || none ? 0 : 37, sitesRead: 1, sitesStopped: 4 },
      keptSince: none ? null : dayIn(early ? -3 : -118),
      periodFrom: dayIn(-120),
      products,
      productCount: products.length,
    }
    return { status: 200, body }
  }

  function product(id: number): ProductGoneDto {
    if (early || none) return { verdict: 'tooEarly', cohort: 0, shops: 0, within14: null, needed: PRODUCT_CASES, neededShops: 2, tooEarlyFrom: dayIn(32), cases: [] }
    const cases = SHOPS.slice(0, id % 2 === 0 ? 3 : 6).map(([, name], i) => ({
      shop: name, firstSeen: dayIn(-60 + i), lastSeen: dayIn(-55 + i * 2), goneOn: dayIn(-54 + i * 2), backOn: i === 4 ? dayIn(-48 + i * 2) : null, leftOut: i === 4 ? ('cameBack' as const) : null, countsFrom: null,
    }))
    const counted = cases.filter((x) => x.leftOut === null).length
    return counted < PRODUCT_CASES
      ? { verdict: 'notEnough', cohort: counted, shops: counted, within14: { gone: counted, cases: counted }, needed: PRODUCT_CASES, neededShops: 2, tooEarlyFrom: null, cases }
      : { verdict: 'fast', cohort: counted, shops: counted, within14: { gone: counted, cases: counted }, needed: PRODUCT_CASES, neededShops: 2, tooEarlyFrom: null, cases }
  }

  return {
    handle(method: string, path: string, query: URLSearchParams): MockResponse | null {
      if (method !== 'GET') return null
      if (path === '/dashboards/gone') return board(query)
      const at = /^\/shops\/products\/(\d+)\/gone$/.exec(path)
      return at ? { status: 200, body: product(Number(at[1])) } : null
    },
  }
}
