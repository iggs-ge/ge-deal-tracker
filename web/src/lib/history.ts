import type { PriceFor, ShopHistoryDto, ShopPeriodDto, ShopPointDto } from '../api/types'
import { isKnownOn } from './priceStats'

const DAY = 86_400_000
const time = (day: string) => Date.parse(`${day}T12:00:00Z`)
const dayBefore = (day: string) => new Date(time(day) - DAY).toISOString().slice(0, 10)

/**
 * The points of a tracked line as periods: each one holds until the next point, and ends on its own day before a gap. A point of the same price
 * with no gap before it (the last day before a gap, or the last day of all) only makes the period before it longer.
 */
export const periodsOfPoints = (points: ShopPointDto[]): ShopPeriodDto[] =>
  points.reduce<ShopPeriodDto[]>((periods, p, i) => {
    const next = points[i + 1]
    const lastDay = next && !next.afterGap ? dayBefore(next.day) : p.day
    const before = periods.at(-1)
    if (before && !p.afterGap && before.price === p.price) before.lastDay = lastDay
    else
      periods.push({
        price: p.price, priceFor: 'piece', firstDay: p.day, lastDay,
        reduced: false, shopSaysOld: null, lookDays: 1, priceFrom: false, condition: 'new', gapDays: 0,
      })
    return periods
  }, [])

/** Of the same kind as the newest one: a "from" price or a used one is no history of an exact new one. */
const isLike = (a: ShopPeriodDto, b: ShopPeriodDto) => a.priceFrom === b.priceFrom && a.condition === b.condition

/**
 * One line for each place where the price was read, those with the newest price first. Prices for another amount are not in it, and neither
 * are periods of another kind than the newest one of that place.
 */
export const linesOf = (history: ShopHistoryDto[], priceFor: PriceFor) =>
  history
    .map((x) => {
      const own = x.periods.filter((p) => p.priceFor === priceFor)
      const last = own.at(-1)
      return { key: x.itemId, name: x.shopName, periods: own.filter((p) => isLike(p, last!)) }
    })
    .filter((x) => x.periods.length > 0)

/** Periods that the chart leaves out, so the page can say so. */
export const unlike = (history: ShopHistoryDto[], priceFor: PriceFor) =>
  history.reduce((sum, x) => sum + x.periods.filter((p) => p.priceFor === priceFor).length, 0) - linesOf(history, priceFor).reduce((sum, x) => sum + x.periods.length, 0)

/**
 * One point for each day, from the first price (or `from`, when it is later) to the last one (or `to`, when it is later). Null: nobody looked, or it was not there. A period
 * whose looks were more than 7 days apart is known only on its first and last day: the days between are null, so no line is drawn over them.
 */
export function pointsOf(lines: ReturnType<typeof linesOf>, from?: string, to?: string) {
  const all = lines.flatMap((x) => x.periods)
  if (all.length === 0) return []
  const first = Math.max(Math.min(...all.map((p) => time(p.firstDay))), from ? time(from) : -Infinity)
  // With `to` (today) the days after the last look are there too, as null: a price nobody saw lately never reaches the right edge.
  const last = Math.max(...all.map((p) => time(p.lastDay)), to ? time(to) : -Infinity)
  if (first > last) return []
  return Array.from({ length: Math.round((last - first) / DAY) + 1 }, (_, i) => {
    const at = first + i * DAY
    const day = new Date(at).toISOString().slice(0, 10)
    return { time: at, day, prices: lines.map((x) => x.periods.find((p) => isKnownOn(p, day))?.price ?? null) }
  })
}
