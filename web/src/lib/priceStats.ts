import type { ShopPeriodDto } from '../api/types'
import { today as todayIn } from './format'

/**
 * The numbers of "Price over time" (docs/PLAN_0.12.md, section 8): the cheapest price now, its change since the start of the period, the lowest and
 * the highest, per shop and for all. Only prices we saw count: a day nobody looked is not a price, and a period whose looks were more than 7 days
 * apart is known only on its first and last day.
 */

export const PERIOD_CHOICES = ['7', '30', '90', 'all'] as const
export type PeriodChoice = (typeof PERIOD_CHOICES)[number]
export const DEFAULT_PERIOD: PeriodChoice = '30'

/** Over so many days between two looks, nobody knows the days between (ShopQueries.CurrentDays). After so many days a price is old. */
const KNOWN_DAYS = 7

const DAY = 86_400_000
export const addDays = (day: string, n: number) => new Date(Date.parse(`${day}T00:00:00Z`) + n * DAY).toISOString().slice(0, 10)
const daysBetween = (from: string, to: string) => Math.round((Date.parse(to) - Date.parse(from)) / DAY)

/** One place where the price was read: a shop, in the order of the chart's data. */
export interface PriceLine {
  key: number
  name: string
  periods: ShopPeriodDto[]
}

/** A price we saw, where and on which day. */
export interface Seen {
  key: number
  name: string
  price: number
  day: string
}

/** The days of a period on which its price is known: all of them, or with looks more than 7 days apart only the first and the last. */
export const isKnownOn = (p: ShopPeriodDto, day: string) => p.firstDay <= day && day <= p.lastDay && (p.gapDays <= KNOWN_DAYS || day === p.firstDay || day === p.lastDay)

/** The known prices of one line between two days, oldest first. */
export function knownOf(line: PriceLine, from: string, to: string): Seen[] {
  const seen: Seen[] = []
  for (const p of line.periods) {
    const days = p.gapDays > KNOWN_DAYS ? [p.firstDay, p.lastDay] : Array.from({ length: daysBetween(p.firstDay, p.lastDay) + 1 }, (_, i) => addDays(p.firstDay, i))
    for (const day of new Set(days)) if (from <= day && day <= to) seen.push({ key: line.key, name: line.name, price: p.price, day })
  }
  return seen.toSorted((a, b) => a.day.localeCompare(b.day))
}

/** The newest price of a line, and whether it is current (seen in the last 7 days). */
export function lastOf(line: PriceLine, today = todayIn()) {
  const last = line.periods.reduce<ShopPeriodDto | null>((newest, p) => (newest === null || p.lastDay >= newest.lastDay ? p : newest), null)
  if (last === null) return null
  return { seen: { key: line.key, name: line.name, price: last.price, day: last.lastDay } satisfies Seen, current: daysBetween(last.lastDay, today) <= KNOWN_DAYS }
}

/** The cheapest now first: current prices before old ones, then by price, then in the order of the data. */
export function byPriceNow(lines: PriceLine[], today = todayIn()) {
  const rank = (x: PriceLine) => lastOf(x, today)
  return lines.toSorted((a, b) => {
    const [x, y] = [rank(a), rank(b)]
    return Number(y?.current ?? false) - Number(x?.current ?? false) || (x?.seen.price ?? Infinity) - (y?.seen.price ?? Infinity)
  })
}

/** The lowest: the newest day it was seen at that price; the highest the same. */
const lowest = (seen: Seen[]) => seen.reduce<Seen | null>((best, x) => (best === null || x.price < best.price || (x.price === best.price && x.day >= best.day) ? x : best), null)
const highest = (seen: Seen[]) => seen.reduce<Seen | null>((best, x) => (best === null || x.price > best.price || (x.price === best.price && x.day >= best.day) ? x : best), null)

const round2 = (value: number) => Math.round(value * 100) / 100
const changeOf = (from: number, to: number) => ({ gel: round2(to - from), pct: from === 0 ? 0 : ((to - from) / from) * 100 })

/** A jump of more than 40% either way is often a wrong match, an accessory or a price for another amount: "Check it first" (PLAN_0.12, 7.3). */
export const isBigChange = (pct: number) => Math.abs(pct) > 40

export interface LineStats {
  key: number
  name: string
  /** Its newest price, also when it is old. */
  now: Seen
  current: boolean
  /** Its first known price in the period. */
  first: Seen
  change: { gel: number; pct: number }
  lowest: Seen
  highest: Seen
}

export interface PriceStats {
  /** The first day of the period that was asked for, and today. */
  from: string
  to: string
  /** Our first price of these lines. */
  firstDay: string | null
  /** The day the change compares from: the first day of the period with a known price, or our first price when the period starts before it. */
  base: string | null
  /** The period starts before our first price, so the change is counted from that price, and says so. */
  ourFirst: boolean
  /** When the chosen period has full days: our first price and the period ("30 days from 3 Jan"). Null for All. */
  fullFrom: string | null
  /**
   * Prices of one day only: no change can be said. That day. No day is promised for more, also when it is today: sites are read every 3 to 6 days,
   * so "from tomorrow" would mostly not hold. The page says "after the next look".
   */
  oneDay: string | null
  /** The cheapest current price. */
  now: Seen | null
  /** The cheapest price we knew on the base day, and of how many shops we knew a price that day. */
  start: (Seen & { shops: number }) | null
  /** Of the cheapest: from the start to now. Null with prices of one day, or without a current price. */
  change: { gel: number; pct: number } | null
  lowest: Seen | null
  highest: Seen | null
  /** Each line that has a price in the period, the cheapest now first. */
  lines: LineStats[]
}

/**
 * The numbers of the lines for a period that ends today. "7" on 8 Dec starts on 1 Dec. The change compares the cheapest price we knew on the first
 * day of the period with the cheapest now; when the period starts before our first price, it counts from that price ("since 4 Dec, our first price").
 */
export function priceStats(lines: PriceLine[], choice: PeriodChoice, today = todayIn()): PriceStats {
  const all = lines.flatMap((x) => knownOf(x, '0000-01-01', today))
  const firstDay = all.reduce<string | null>((first, x) => (first === null || x.day < first ? x.day : first), null)
  const asked = choice === 'all' ? (firstDay ?? today) : addDays(today, -Number(choice))
  const inPeriod = lines.map((x) => ({ line: x, seen: knownOf(x, asked, today) })).filter((x) => x.seen.length > 0)
  const seen = inPeriod.flatMap((x) => x.seen)
  const days = new Set(seen.map((x) => x.day))
  const base = seen.reduce<string | null>((first, x) => (first === null || x.day < first ? x.day : first), null)
  const ourFirst = firstDay !== null && (choice === 'all' || asked < firstDay)
  const now = lowest(
    lines.flatMap((x) => {
      const last = lastOf(x, today)
      return last?.current ? [last.seen] : []
    }),
  )
  const onBase = base === null ? [] : seen.filter((x) => x.day === base)
  const cheapestOnBase = lowest(onBase)
  const start = cheapestOnBase && { ...cheapestOnBase, shops: new Set(onBase.map((x) => x.key)).size }
  const oneDay = days.size === 1 ? [...days][0] : null
  return {
    from: asked,
    to: today,
    firstDay,
    base,
    ourFirst,
    fullFrom: ourFirst && choice !== 'all' && firstDay !== null ? addDays(firstDay, Number(choice)) : null,
    oneDay,
    now,
    start,
    change: start && now && oneDay === null ? changeOf(start.price, now.price) : null,
    lowest: lowest(seen),
    highest: highest(seen),
    lines: byPriceNow(
      inPeriod.map((x) => x.line),
      today,
    ).map((line): LineStats => {
      const own = inPeriod.find((x) => x.line === line)!.seen
      const last = lastOf(line, today)!
      return { key: line.key, name: line.name, now: last.seen, current: last.current, first: own[0], change: changeOf(own[0].price, last.seen.price), lowest: lowest(own)!, highest: highest(own)! }
    }),
  }
}

/**
 * The lowest price we knew on each day from the first known day of the period to `to` (today), with its shop; null on a day nobody looked (My list
 * as a board). The days after the last look are null too, so a price nobody saw lately never looks current.
 */
export function lowestByDay(lines: PriceLine[], from: string, to: string) {
  const seen = lines.flatMap((x) => knownOf(x, from, to))
  if (seen.length === 0) return []
  const first = seen.map((x) => x.day).toSorted()[0]
  return Array.from({ length: daysBetween(first, to) + 1 }, (_, i) => {
    const day = addDays(first, i)
    return { day, low: lowest(seen.filter((x) => x.day === day)) }
  })
}
