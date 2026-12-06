import type { PriceFor, ShopHistoryDto, ShopPeriodDto } from '../api/types'

const DAY = 86_400_000
const time = (day: string) => Date.parse(`${day}T12:00:00Z`)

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

/** One point for each day. Null: nobody looked, or it was not there. */
export function pointsOf(lines: ReturnType<typeof linesOf>) {
  const all = lines.flatMap((x) => x.periods)
  if (all.length === 0) return []
  const first = Math.min(...all.map((p) => time(p.firstDay)))
  const last = Math.max(...all.map((p) => time(p.lastDay)))
  return Array.from({ length: Math.round((last - first) / DAY) + 1 }, (_, i) => {
    const at = first + i * DAY
    const day = new Date(at).toISOString().slice(0, 10)
    return { time: at, day, prices: lines.map((x) => x.periods.find((p) => p.firstDay <= day && day <= p.lastDay)?.price ?? null) }
  })
}
