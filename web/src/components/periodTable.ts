import type { ShopPeriodDto } from '../api/types'
import { useI18n } from '../i18n'
import type { ChartTableProps } from './ChartCard'
import { useShopWords } from './shops'

/**
 * Every price we saw, one row per period, newest first: when, where, the price with its amount, and what the shop says ("reduced", "it was 4.50 ₾":
 * shown, never counted). The table of the price history of 0.11, used by Price over time and by the compare chart of My list.
 */
export function usePeriodTable() {
  const { t, f } = useI18n()
  const words = useShopWords()
  const span = (first: string, last: string) => (first === last ? f.dayMonth(first) : t('shopHistory.span', { first: f.dayMonth(first), last: f.dayMonth(last) }))
  return (caption: string, nameHead: string, lines: { key: number; name: string; periods: ShopPeriodDto[] }[]): ChartTableProps => ({
    caption,
    head: [t('chart.when'), nameHead, t('shopHistory.price'), t('shopHistory.said')],
    rows: lines
      .flatMap((x) => x.periods.map((p) => ({ ...p, name: x.name, key: `${x.key}-${p.firstDay}` })))
      .toSorted((a, b) => b.lastDay.localeCompare(a.lastDay) || b.firstDay.localeCompare(a.firstDay))
      .map((p) => ({
        key: p.key,
        cells: [span(p.firstDay, p.lastDay), p.name, [f.price(p.price), words.priceFor(p)].filter(Boolean).join(' '), p.shopSaysOld === null ? (p.reduced ? t('shopHistory.reduced') : '–') : t('shopHistory.shopSays', { price: f.price(p.shopSaysOld) })],
      })),
  })
}
