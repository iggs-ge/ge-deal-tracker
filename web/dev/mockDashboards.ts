// The dashboards of version 0.12 (docs/PLAN_0.12.md, sections 5 and 9). The tiles of Home are made from the mock's own answers, so a tile's number is
// the number of rows its link opens.
import type {
  ChangeKindDto,
  ChangeRowDto,
  ChangeTotalsDto,
  DashboardChangesDto,
  DashboardHealthDto,
  DashboardKindsDto,
  DashboardMoneyDto,
  DashboardTodayDto,
  FlipDto,
  FlipSale,
  FlipsDto,
  HealthAction,
  HealthCellDto,
  IndexKindDto,
  IndexWeekDto,
  ShopTargetDto,
  SourceDto,
} from '../src/api/types'
import { today } from '../src/lib/format'
import { isToDecide, needsFix } from '../src/lib/health'
import type { MockResponse, Scenario } from './mock'
import { historyOf } from './mockHistory'
import { type createShops, dayIn } from './mockShops'

const MINUTE = 60_000
const DAY = 86_400_000
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()

/** The day a site's trouble began: the day it was stopped, else the day of its trouble. */
const since = (x: SourceDto) => (x.blockedAt && (x.needsYou === 'stopped' || x.needsYou === 'keyRefused') ? today(Date.parse(x.blockedAt)) : x.troubleSince)

/**
 * The changes are those of Biggest changes of 1 day (createMoves): full has them 30 minutes old, running is late (3 hours), early is not counted yet.
 * My list, My money and the sites come from the answers of /shops/targets, /flips and /sources.
 */
export function todayOf(sources: SourceDto[], flips: FlipsDto, targets: ShopTargetDto[], moved: { down: number; up: number; offers: number; asOf: string | null }): DashboardTodayDto {
  const day = today()
  const yesterday = today(Date.now() - DAY)
  const georgia = sources.filter((x) => x.market === 'GE')
  const fix = georgia.filter(needsFix)
  const on = targets.filter((x) => x.active)
  const changes = { down: moved.down, up: moved.up, offers: moved.offers, asOf: moved.asOf }
  return {
    changes: { ...changes, since: yesterday },
    myList: {
      tracked: on.length,
      cheaper: on.filter((x) => {
        const now = x.now === null ? null : x.perUnit ? x.now.price.unitPrice : x.now.price.price
        return x.startPrice !== null && now !== null && now < x.startPrice
      }).length,
      reached: on.filter((x) => x.reached).length,
    },
    money: { open: flips.summary.openCount, sold: flips.summary.soldCount, tiedUp: flips.summary.investedOpenGel, result: flips.summary.realProfitGel },
    data: { needFix: fix.length, newSinceYesterday: fix.filter((x) => (since(x) ?? '') >= yesterday).length, toDecide: georgia.filter((x) => isToDecide(x.needsYou)).length, day },
    at: new Date().toISOString(),
  }
}

// ---- the market: biggest changes and prices by kind (docs/PLAN_0.12.md, section 9) ----

type Inside = ReturnType<typeof createShops>['inside']

const PAGE = 20
const CHART = 10
const NAMED = ['phones', 'laptops', 'tires', 'tvs']
const round = (value: number) => Math.round(value * 100) / 100
const addDays = (day: string, days: number) => new Date(Date.parse(`${day}T00:00:00Z`) + days * DAY).toISOString().slice(0, 10)
/** The Monday of the week of a day. */
const monday = (day: string) => addDays(day, -((new Date(`${day}T00:00:00Z`).getUTCDay() + 6) % 7))
const isCheckFirst = (pct: number) => Math.abs(pct) > 40
const isOffer = (x: ChangeRowDto) => x.offerStarted || x.offerEnded


/**
 * Made-up changes of the shop items of the mock, one net change per item. full: in the last day 1 drop, 3 rises and 40 shop offers starting or ending
 * (the numbers of the Home tile), then changes spread over 90 days, some over 40% and some shop offers. today: 12 shop offers in the last day and a few
 * older changes. Every other scenario has none.
 */
function changesOf(scenario: Scenario, inside: Inside): ChangeRowDto[] {
  if (scenario !== 'full' && scenario !== 'today') return []
  const pool = inside.items.filter((x) => inside.isCurrent(x) && !x.offer.from && !x.offer.asked && !x.typed && x.offer.place !== 'saved' && x.spec.offers.length > 0)
  const fresh = pool.filter((x) => (x.offer.seen ?? 0) <= 1)
  const rest = pool.filter((x) => !fresh.includes(x))
  const rows: ChangeRowDto[] = []
  const add = (x: Inside['items'][number], daysAgo: number, pct: number, kind: 'plain' | 'start' | 'end' = 'plain', count = 1) => {
    const seen = x.offer.seen ?? 0
    const day = Math.max(daysAgo, seen)
    const now = x.offer.price
    const was = round(now / (1 + pct / 100))
    const change = round(now - was)
    rows.push({
      itemId: x.id, productId: x.productId, name: inside.nameOfProduct(x.spec), kindCode: x.spec.kind, kindName: inside.kindName(x.spec.kind), shopCode: x.offer.shop, shopName: inside.nameOf(x.offer.shop),
      was, wasLastDay: dayIn(-day - 1 - (x.id % 3)), now, nowFirstDay: dayIn(-day), nowSeenAt: new Date(Date.now() - seen * DAY - 2 * 3_600_000).toISOString(),
      changeGel: change, changePct: round((change / was) * 100), count, offerStarted: kind === 'start', offerEnded: kind === 'end', checkFirst: isCheckFirst((change / was) * 100),
    })
  }
  const recent = [...fresh, ...rest]
  if (scenario === 'today') {
    recent.slice(0, 12).forEach((x, i) => add(x, i % 2, i % 2 ? 25 : -20, i % 2 ? 'end' : 'start'))
    recent.slice(12, 20).forEach((x, i) => add(x, 3 + i * 2, [-6, 9, -14, 4, -3, 12, -8, 5][i]))
    return rows
  }
  add(fresh[0], 1, -9)
  fresh.slice(1, 4).forEach((x, i) => add(x, i % 2, [6, 12, 4][i]))
  fresh.slice(4, 44).forEach((x, i) => add(x, i % 2, i % 2 ? 25 : -20, i % 2 ? 'end' : 'start'))
  const PCTS = [-4, -11, -27, 7, 16, -6, 48, -52, 3, -15, 9, -2, 22, -33, 5]
  ;[...fresh.slice(44), ...rest].forEach((x, i) => add(x, 2 + ((i * 13) % 88), PCTS[i % PCTS.length], i % 5 === 4 ? 'start' : 'plain', 1 + (i % 3)))
  return rows
}

/** Made-up weeks of the price index: phones with one thin week, laptops with two, TVs always too few, perfume smooth. Tires have none. */
function weeksOf(kind: string, first: string, last: string): IndexWeekDto[] {
  const LINKS = [0.996, 0.982, 1.004, 0.991, 0.975, 1.012, 0.988, 0.997, 1.006, 0.979, 0.993, 1.001]
  const plan: Record<string, { products: number; shops: number; thin: number[] }> = {
    phones: { products: 38, shops: 6, thin: [9] },
    laptops: { products: 24, shops: 4, thin: [4, 12] },
    tvs: { products: 9, shops: 3, thin: [] },
    perfume: { products: 120, shops: 8, thin: [] },
  }
  const spec = plan[kind]
  if (!spec) return []
  const weeks: IndexWeekDto[] = []
  let index: number | null = null
  for (let week = first, i = 0; week <= last; week = addDays(week, 7), i++) {
    const products = spec.thin.includes(i) ? 14 : spec.products + ((i * 7) % 9)
    const enough = products >= 20 && spec.shops >= 3
    const link = i === 0 || !enough ? null : LINKS[(i + kind.length) % LINKS.length]
    index = !enough ? null : i === 0 || index === null ? 100 : round(index * link! * 100) / 100
    weeks.push({
      week, index, link, products, items: products + 6, shops: spec.shops, leftOut: i % 4 === 1 ? 1 : 0,
      medianChangePct: link === null ? null : round((link - 1) * 100), gap: enough ? null : 'tooFew', writtenAt: `${addDays(week, 7)}T02:10:00.000Z`,
    })
  }
  return weeks
}

export function createMoves(scenario: Scenario, inside: Inside) {
  const changes = changesOf(scenario, inside)
  const historySince = historyOf(scenario)
  const asOf = { full: ago(30 * MINUTE), running: ago(180 * MINUTE), today: ago(10 * MINUTE), early: null, empty: ago(5 * MINUTE), error: null }[scenario]
  const lastFullWeek = addDays(monday(today()), -7)
  const firstWeek = historySince === null ? null : monday(addDays(historySince, 6))
  const ranked = (rows: ChangeRowDto[], byGel: boolean) =>
    rows.toSorted((a, b) => (byGel ? Math.abs(b.changeGel) - Math.abs(a.changeGel) || Math.abs(b.changePct) - Math.abs(a.changePct) : Math.abs(b.changePct) - Math.abs(a.changePct) || Math.abs(b.changeGel) - Math.abs(a.changeGel)) || a.itemId - b.itemId)

  /** As the server: items of the kind, current, with the switches; the direction only for the table. */
  function totalsOf(rows: ChangeRowDto[], checkFirst: boolean, offers: boolean) {
    const shown = rows.filter((x) => (offers || !isOffer(x)) && (checkFirst || !x.checkFirst))
    const pcts = shown.map((x) => x.changePct).toSorted((a, b) => a - b)
    const middle = pcts.length === 0 ? null : round((pcts[Math.floor((pcts.length - 1) / 2)] + pcts[Math.floor(pcts.length / 2)]) / 2)
    const totals: ChangeTotalsDto = {
      changes: shown.length, down: shown.filter((x) => x.changeGel < 0).length, up: shown.filter((x) => x.changeGel > 0).length, medianPct: middle,
      checkFirst: rows.filter((x) => x.checkFirst && (offers || !isOffer(x))).length, offers: rows.filter((x) => isOffer(x) && (checkFirst || !x.checkFirst)).length, notCurrent: 0,
    }
    return { shown, totals }
  }

  function changesAnswer(query: URLSearchParams): DashboardChangesDto {
    const days = Number(query.get('days') || 7)
    const from = dayIn(-days)
    const inPeriod = changes.filter((x) => x.nowFirstDay >= from && (!query.get('kind') || x.kindCode === query.get('kind')))
    const { shown, totals } = totalsOf(inPeriod, query.get('checkFirst') === 'true', query.get('offers') === 'true')
    const byGel = query.get('order') === 'gel'
    const direction = query.get('direction')
    const listed = ranked(shown.filter((x) => (direction === 'down' ? x.changeGel < 0 : direction === 'up' ? x.changeGel > 0 : true)), byGel)
    const page = Number(query.get('page') || 1)
    return {
      days, from, historySince, fullFrom: historySince !== null && historySince > from ? addDays(historySince, days) : null, asOf, totals: { ...totals, notCurrent: scenario === 'full' && days >= 7 ? 4 : 0 },
      rows: listed.slice((page - 1) * PAGE, page * PAGE), drops: ranked(shown.filter((x) => x.changeGel < 0), byGel).slice(0, CHART),
      rises: ranked(shown.filter((x) => x.changeGel > 0), byGel).slice(0, CHART), page, pages: Math.max(1, Math.ceil(listed.length / PAGE)),
    }
  }

  function kindsOfChanges(days: number): ChangeKindDto[] {
    const from = dayIn(-days)
    const byKind = new Map<string, ChangeRowDto[]>()
    for (const x of changes.filter((c) => c.nowFirstDay >= from)) byKind.set(x.kindCode, [...(byKind.get(x.kindCode) ?? []), x])
    return [...byKind.entries()]
      .map(([code, rows]) => {
        const { totals } = totalsOf(rows, false, false)
        return { code, name: rows[0].kindName, changes: totals.changes, down: totals.down, up: totals.up, medianPct: totals.medianPct, offers: totals.offers }
      })
      .filter((x) => x.changes + x.offers > 0)
      .toSorted((a, b) => b.changes - a.changes || b.offers - a.offers || a.name.localeCompare(b.name))
      .slice(0, 30)
  }

  function weeksOfKind(code: string) {
    return firstWeek === null || firstWeek > lastFullWeek ? [] : weeksOf(code, firstWeek, lastFullWeek)
  }

  function kindsAnswer(query: URLSearchParams): DashboardKindsDto {
    const codes = (query.get('kinds') || 'phones').split(',').filter(Boolean).slice(0, 3)
    const oldest = addDays(lastFullWeek, -7 * (Number(query.get('weeks') || 12) - 1))
    return {
      historySince, firstLinkOn: firstWeek === null ? null : addDays(firstWeek, 14), lastFullWeek, lastWrittenWeek: firstWeek === null || firstWeek > lastFullWeek ? null : lastFullWeek,
      kinds: codes.map((code) => ({ code, name: inside.kindName(code), weeks: weeksOfKind(code).filter((x) => x.week >= oldest) })),
    }
  }

  function indexKinds(): IndexKindDto[] {
    const of = (code: string): IndexKindDto => {
      const last = weeksOfKind(code).at(-1)
      return {
        code, name: inside.kindName(code), productsLastWeek: last?.products ?? 0, enough: (last?.index ?? null) !== null,
        changePct: last?.link == null ? null : round((last.link - 1) * 100), week: last?.week ?? null,
      }
    }
    return [...NAMED.map(of), of('perfume')]
  }

  return {
    /** For the tile of Home: as Biggest changes of 1 day at first. */
    today: () => ({ ...changesAnswer(new URLSearchParams({ days: '1' })).totals, asOf }),
    handle(method: string, path: string, query: URLSearchParams): MockResponse | null {
      if (method !== 'GET') return null
      if (path === '/dashboards/changes') return { status: 200, body: changesAnswer(query) }
      if (path === '/dashboards/changes/kinds') return { status: 200, body: kindsOfChanges(Number(query.get('days') || 7)) }
      if (path === '/dashboards/kinds') return { status: 200, body: kindsAnswer(query) }
      if (path === '/dashboards/kinds/list') return { status: 200, body: indexKinds() }
      return null
    },
  }
}

// ---- my money (docs/PLAN_0.12.md, section 10) ----

const saleList = (x: FlipDto): FlipSale[] =>
  x.sales.length > 0 || x.sellPriceGel === null ? x.sales : [{ day: x.soldAt ?? x.boughtAt, pieces: x.pieces, amountGel: x.sellPriceGel, where: x.soldWhere }]
const resultOf = (x: FlipDto, sales: FlipSale[]) => {
  const received = sales.reduce((s, y) => s + y.amountGel, 0)
  const pieces = sales.reduce((s, y) => s + y.pieces, 0)
  return round(received * (1 - x.sellingFeePct / 100) - ((x.buyPriceGel + x.totalCostsGel) * pieces) / x.pieces)
}
const tiedUpLeft = (x: FlipDto) => x.hold?.tiedUpLeft ?? round(((x.buyPriceGel + x.totalCostsGel) * x.piecesLeft) / x.pieces)

/** As MoneyBoard.Of on the server, from the answer of /flips, the money given to Spend my budget and the categories whose costs are saved. */
export function moneyOf(flips: FlipsDto, given: number, costsSet: Set<string>, days: number | null): DashboardMoneyDto {
  const from = days === null ? null : addDays(today(), -days)
  const bought = flips.items.filter((x) => !x.planned)
  const plans = flips.items.filter((x) => x.planned)
  const open = bought.filter((x) => x.piecesLeft > 0)
  const sold = bought.map((x) => ({ flip: x, sales: saleList(x).filter((s) => from === null || s.day >= from) })).filter((x) => x.sales.length > 0)
  const points: DashboardMoneyDto['points'] = []
  for (const day of [...new Set(sold.flatMap((x) => x.sales.map((s) => s.day)))].toSorted()) {
    const total = round(sold.reduce((s, x) => s + (x.sales.some((y) => y.day <= day) ? resultOf(x.flip, x.sales.filter((y) => y.day <= day)) : 0), 0))
    points.push({ day, result: round(total - (points.at(-1)?.total ?? 0)), total })
  }
  const hoped = open.filter((x) => x.hopedPriceGel !== null)
  const tiedUp = flips.summary.investedOpenGel
  const boughtNow = bought.filter((x) => from === null || x.boughtAt >= from)
  return {
    soldFor: round(sold.reduce((s, x) => s + x.sales.reduce((t, y) => t + y.amountGel, 0), 0)),
    piecesBought: boughtNow.reduce((s, x) => s + x.pieces, 0),
    boughtFor: round(boughtNow.reduce((s, x) => s + x.buyPriceGel, 0)),
    days, from, given, tiedUp, open: open.length, piecesHeld: open.reduce((s, x) => s + x.piecesLeft, 0),
    inPlans: round(plans.reduce((s, x) => s + x.buyPriceGel + x.totalCostsGel, 0)), plans: plans.length, restOfChoice: round(given - tiedUp),
    result: round(sold.reduce((s, x) => s + resultOf(x.flip, x.sales), 0)), piecesSold: sold.reduce((s, x) => s + x.sales.reduce((t, y) => t + y.pieces, 0), 0),
    costsSet: sold.every((x) => x.flip.actualCosts.length > 0 || x.flip.sellingFeePct > 0 || costsSet.has(x.flip.category)),
    waiting: hoped.length === 0 ? null : round(hoped.reduce((s, x) => s + x.hopedPriceGel! * x.piecesLeft * (1 - x.sellingFeePct / 100) - tiedUpLeft(x), 0)),
    noHopedPrice: open.filter((x) => x.hopedPriceGel === null).reduce((s, x) => s + x.piecesLeft, 0),
    points,
    holdings: open
      .toSorted((a, b) => (a.hold?.order ?? Infinity) - (b.hold?.order ?? Infinity) || a.id - b.id)
      .map((x) => ({
        flipId: x.id, name: x.title, tiedUpLeft: tiedUpLeft(x), piecesLeft: x.piecesLeft, boughtAt: x.boughtAt, sellBy: x.sellBy,
        daysLeft: x.hold?.daysLeft ?? (x.sellBy === null ? null : Math.round((Date.parse(x.sellBy) - Date.parse(today())) / DAY)), daysHeld: x.daysHeld,
        belowBreakEven: x.belowBreakEven, direction: x.hold?.direction ?? 'tooEarly', judgeOn: x.hold?.judgeOn ?? null,
        from: x.hold?.from ?? null, to: x.hold?.to ?? null,
      })),
    at: new Date().toISOString(),
  }
}

// ---- data health (docs/PLAN_0.12.md, section 11) ----

const HEALTH_PAGE = 25
/** The days of rows of each scenario: none in empty, today only in early, 3 days in today and running (as on 9 Dec 2026, from 7 Dec), 20 in full. */
const ROW_DAYS: Record<Scenario, number> = { full: 20, today: 3, running: 3, early: 1, empty: 0, error: 0 }
/** In full the PC was off 6 days ago: no row that day, so the chart and the heatmap show a gap. */
const OFF_DAY = 6
const SLOW_DAYS = 6
const spread = (text: string) => [...text].reduce((sum, c) => (sum * 31 + c.charCodeAt(0)) % 9973, 11)
const share = (part: number, whole: number) => (whole > 0 ? Math.round((1000 * part) / whole) / 10 : null)

const FITS: Record<string, (x: SourceDto) => boolean> = {
  all: () => true,
  needsFix,
  toDecide: (x) => isToDecide(x.needsYou),
  needsYou: (x) => x.needsYou !== null,
  errors: (x) => x.health === 'error',
  stopped: (x) => x.blockedAt !== null,
  slow: (x) => x.roundDays !== null && x.roundDays > SLOW_DAYS,
}

/** In the order of the health table of Settings, Sites, as the server has it (HealthDashboard.ActionOf). */
function actionOf(x: SourceDto): HealthAction {
  if (x.blockedAt) return x.blockedKind === 'rateLimited' ? 'resume' : 'savePage'
  if (x.needsYou === 'readRules') return 'readRules'
  if (x.needsYou === 'noRobots') return 'noRobots'
  if (x.moved.some((m) => m.otherSite)) return 'leaveOut'
  if (x.needsYou === 'pageChanged') return 'pageChanged'
  if (x.needsYou === 'soldOut') return 'soldOut'
  if (x.needsYou !== null || x.health === 'error') return 'wait'
  if (!x.enabled && x.offBecause) return 'switchOn'
  return 'nothing'
}

/** One row a site and day, made up from what each site has today: its share seen in 7 days moves a little from day to day. */
function cellsOf(x: SourceDto, days: string[]): HealthCellDto[] {
  const base = x.seenIn7DaysPct ?? (x.goods > 0 ? 50 : 0)
  return days.map((day, i) => {
    const h = spread(x.code + day)
    const pct = i === days.length - 1 ? base : Math.max(0, Math.min(100, base + (h % 31) - 15))
    const seen = Math.round((x.goods * pct) / 100)
    const failed = i === days.length - 1 ? x.errorsLast24h : h % 11 === 0 ? 1 + (h % 3) : 0
    return { day, goods: x.goods, sharePct: share(seen, x.goods), failedRuns: failed }
  })
}

/** GET /dashboards/health: the days and the sites of one market, with the rules of the server. */
export function healthOf(scenario: Scenario, sources: SourceDto[], query: URLSearchParams): MockResponse {
  const period = Number(query.get('days') ?? 14)
  const market = query.get('market') || 'GE'
  const show = query.get('show') || 'all'
  const page = Number(query.get('page') ?? 1)
  if (![14, 30, 90].includes(period)) return { status: 400, body: { title: 'Choose 14, 30 or 90.', errors: { days: ['Choose 14, 30 or 90.'] } } }
  if (!(show in FITS)) return { status: 400, body: { title: 'Choose a filter.', errors: { show: ['Choose a filter.'] } } }
  const day = today()
  const from = addDays(day, 1 - period)
  const all = Array.from({ length: ROW_DAYS[scenario] }, (_, i) => addDays(day, i + 1 - ROW_DAYS[scenario])).filter((d) => scenario !== 'full' || d !== addDays(day, -OFF_DAY))
  const rowDays = all.filter((d) => d >= from)
  const here = sources.filter((x) => x.market === market)
  const sites = here.map((x) => ({ x, cells: cellsOf(x, rowDays) }))
  const newest = (cells: HealthCellDto[]) => cells.findLast((c) => c.goods > 0)
  const shown = sites
    .filter(({ x }) => FITS[show](x))
    .toSorted(
      (a, b) =>
        Number(!needsFix(a.x)) + Number(!a.x.needsYou) - (Number(!needsFix(b.x)) + Number(!b.x.needsYou)) ||
        (newest(a.cells)?.sharePct ?? Infinity) - (newest(b.cells)?.sharePct ?? Infinity) ||
        (newest(b.cells)?.goods ?? 0) - (newest(a.cells)?.goods ?? 0) ||
        a.x.name.localeCompare(b.x.name),
    )
  const at = (d: string) => `${d}T02:00:00Z`
  const days = Array.from({ length: period }, (_, i) => {
    const d = addDays(from, i)
    const cells = sites.flatMap((x) => x.cells.filter((c) => c.day === d))
    const goods = cells.reduce((sum, c) => sum + c.goods, 0)
    const seen = cells.reduce((sum, c) => sum + Math.round(((c.sharePct ?? 0) * c.goods) / 100), 0)
    return { day: d, sites: cells.length, goods, seen2d: Math.round(seen / 2), seen7d: seen, sharePct: share(seen, goods), failedRuns: cells.reduce((sum, c) => sum + c.failedRuns, 0), pages: cells.length * 12, at: cells.length ? at(d) : null }
  })
  const last = days.findLast((d) => d.sites > 0)
  const fix = here.filter(needsFix)
  const yesterday = addDays(day, -1)
  const history = historyOf(scenario)
  const count = (key: string) => here.filter(FITS[key]).length
  const body: DashboardHealthDto = {
    market,
    period,
    from,
    firstDay: all[0] ?? null,
    historySince: history,
    usualFrom: history && addDays(history, 14),
    days,
    now: {
      needFix: fix.length,
      newSinceYesterday: fix.filter((x) => (since(x) ?? '') >= yesterday).length,
      toDecide: count('toDecide'),
      errors: count('errors'),
      sharePct: last?.sharePct ?? null,
      day: last?.day ?? null,
      at: last?.at ?? null,
    },
    counts: { all: here.length, needsFix: count('needsFix'), toDecide: count('toDecide'), needsYou: count('needsYou'), errors: count('errors'), stopped: count('stopped'), slow: count('slow') },
    show,
    total: shown.length,
    sites: shown.slice((page - 1) * HEALTH_PAGE, page * HEALTH_PAGE).map(({ x, cells }) => ({ code: x.code, name: x.name, action: actionOf(x), trouble: x.needsYou, cells })),
    page,
    pages: Math.max(1, Math.ceil(shown.length / HEALTH_PAGE)),
    at: new Date().toISOString(),
  }
  return { status: 200, body }
}
