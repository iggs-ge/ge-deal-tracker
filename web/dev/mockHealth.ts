// Data health (docs/PLAN_0.10.md, section 8): the shares of each site, the line of the whole database, the checked restore and the second copy.
import type { AppSettings, DataHealthDto, DriveDto, MarketHealthDto, RestoreCheckDto, SourceDto, StatusDto } from '../src/api/types'
import type { MockResponse, Scenario } from './mock'
import { historyOf } from './mockHistory'

const HOUR = 3_600_000
const DAY = 24 * HOUR
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()
/** A day in Tbilisi (UTC+4), as the server counts days. */
const dayIn = (days: number) => new Date(Date.now() + 4 * HOUR + days * DAY).toISOString().slice(0, 10)
const addDay = (day: string, days: number) => new Date(Date.parse(`${day}T00:00:00Z`) + days * DAY).toISOString().slice(0, 10)

type HealthKey = 'seenIn2DaysPct' | 'unknownStockPct' | 'notRecognisedPct' | 'newSinceYesterday' | 'goneSinceYesterday' | 'siteGoodsTrusted' | 'shareOfSitePct'

/** A small number that stays the same for one site. */
const hash = (code: string) => [...code].reduce((sum, c) => (sum * 31 + c.charCodeAt(0)) % 997, 7)
const pct = (part: number, whole: number) => (whole > 0 ? Math.round((1000 * part) / whole) / 10 : null)

/** The health fields of a site, made up from what it has: a slow round has fewer goods seen in 2 days. */
export function withHealth(site: Omit<SourceDto, HealthKey> & Partial<Pick<SourceDto, HealthKey>>): SourceDto {
  const h = hash(site.code)
  const read = site.goods > 0
  const fresh = !read ? null : site.roundDays !== null && site.roundDays > 2 ? Math.min(99, Math.round(200 / site.roundDays) + (h % 20)) : 97 + (h % 3)
  const trusted = site.siteGoods !== null && site.siteGoods > 0 && site.siteGoods >= site.goods
  return {
    ...site,
    seenIn2DaysPct: site.seenIn2DaysPct ?? fresh,
    unknownStockPct: site.unknownStockPct ?? (read ? (h % 4 === 0 ? 100 : h % 45) : null),
    notRecognisedPct: site.notRecognisedPct ?? pct(site.notRecognisedCount, site.shopItemCount),
    newSinceYesterday: site.newSinceYesterday ?? (read && site.lastSuccessAt ? h % 40 : null),
    goneSinceYesterday: site.goneSinceYesterday ?? (read && site.lastSuccessAt ? h % 7 : null),
    siteGoodsTrusted: site.siteGoodsTrusted ?? trusted,
    shareOfSitePct: site.shareOfSitePct ?? (trusted ? pct(site.goods, site.siteGoods!) : null),
  }
}

/** Not a shop: nothing of goods. */
export const NO_HEALTH: Pick<SourceDto, HealthKey> = {
  seenIn2DaysPct: null, unknownStockPct: null, notRecognisedPct: null, newSinceYesterday: null, goneSinceYesterday: null, siteGoodsTrusted: false, shareOfSitePct: null,
}

const DRIVES: DriveDto[] = [
  { root: 'D:\\', label: 'Data', freeBytes: 412_000_000_000, removable: false },
  { root: 'E:\\', label: 'USB stick', freeBytes: 28_500_000_000, removable: true },
]

/**
 * full: checked on Sunday, all rows there; a second copy on F:, a drive that is not connected, missing since 5 hours. today: checked, not enough disk. Others: never checked, no copy.
 * The button starts a check that ends with all rows there at the next question.
 */
export function createHealth(scenario: Scenario, sources: () => SourceDto[], settings: () => AppSettings, shopPrices: () => number, listings: () => number, markets: () => MarketHealthDto[]) {
  const full = scenario === 'full' || scenario === 'running'
  const counts = { shop_prices: 231_904, shop_items: 221_271, shop_stock: 48_210, listings: 771, flips: 3 }
  let restore: RestoreCheckDto | null = full
    ? { at: ago(2 * DAY), ok: true, file: `ge_deals-${dayIn(-2)}.dump`, counts, problem: null }
    : scenario === 'today'
      ? { at: ago(5 * HOUR), ok: false, file: `ge_deals-${dayIn(0)}.dump`, counts: {}, problem: 'Not checked: not enough free disk space (needs 1.1 GB).' }
      : null
  /** Questions until a started check is over. */
  let pending = 0

  /** The drive of the first question: it had copies. One chosen later has none until the next backup. */
  let first: string | null | undefined

  function copy(): DataHealthDto['secondCopy'] {
    const folder = settings().backupCopyFolder
    first ??= folder
    if (folder === null) return { folder: null, at: null, missingSince: null, problem: null }
    const at = folder === first ? ago(DAY + 5 * HOUR) : null
    // Missing only when it is not one of the drives of this PC.
    return DRIVES.some((d) => d.root === folder)
      ? { folder, at: folder === first ? ago(5 * HOUR) : null, missingSince: null, problem: null }
      : { folder, at, missingSince: ago(5 * HOUR), problem: `Drive ${folder.replace(/\\$/, '')} is not connected.` }
  }

  function health(): DataHealthDto {
    const all = sources()
    const shops = all.filter((s) => s.group === 'shop' && s.goods > 0)
    const goods = shops.reduce((sum, s) => sum + s.goods, 0)
    const seen = shops.reduce((sum, s) => sum + (s.goods * (s.seenIn2DaysPct ?? 0)) / 100, 0)
    const products = Math.round(shopPrices() * 0.92)
    if (pending > 0 && --pending === 0) restore = { at: new Date().toISOString(), ok: true, file: `ge_deals-${dayIn(0)}.dump`, counts, problem: null }
    return {
      shopPrices: shopPrices(), shops: shops.length, listings: listings(), seenIn2DaysPct: goods > 0 ? Math.round((1000 * seen) / goods) / 10 : null,
      // The same first day as the dashboards of the mock; a scenario they give none keeps its own.
      historySince: shopPrices() > 0 ? (historyOf(scenario) ?? dayIn(full ? -3 : 0)) : null,
      usualFrom: shopPrices() > 0 ? addDay(historyOf(scenario) ?? dayIn(full ? -3 : 0), 14) : null,
      products, inTwoOrMoreShops: Math.round(products * 0.01), needYou: all.filter((s) => s.needsYou !== null).length, errors: all.filter((s) => s.health === 'error').length,
      lastRestoreCheck: restore, restoreCheckRunning: pending > 0,
      secondCopy: copy(),
      markets: markets(),
    }
  }

  /** The fields of /status that come from here. */
  function status(): Pick<StatusDto, 'lastRestoreCheckAt' | 'lastRestoreCheckOk' | 'secondCopyAt' | 'secondCopyFolder'> {
    const { at, folder } = copy()
    return { lastRestoreCheckAt: restore?.at ?? null, lastRestoreCheckOk: restore?.ok ?? null, secondCopyAt: at, secondCopyFolder: folder }
  }

  function handle(method: string, path: string): MockResponse | null {
    if (method === 'GET' && path === '/data/health') return { status: 200, body: health() }
    if (method === 'GET' && path === '/data/drives') return { status: 200, body: DRIVES }
    if (method === 'POST' && path === '/data/restore-check') {
      if (pending > 0) return { status: 409, body: { title: 'Problem', status: 409, detail: 'A backup is being checked now.', code: 'running' } }
      pending = 2
      return { status: 202 }
    }
    return null
  }

  return { handle, status, drives: DRIVES }
}
