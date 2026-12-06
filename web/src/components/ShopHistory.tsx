import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis, type DotItemDotProps } from 'recharts'
import type { PriceFor, ShopHistoryDto } from '../api/types'
import { useI18n } from '../i18n'
import { linesOf, pointsOf } from '../lib/history'
import { niceTicks } from '../lib/ticks'
import { Table } from './domain'
import { useShopWords } from './shops'
import { linkClass } from './ui'

const COLOURS = ['var(--color-series)', 'var(--color-series2)', 'var(--color-series3)', 'var(--color-series4)', 'var(--color-series5)']

/**
 * What was seen of one product: a step line for each shop, and a gap where nobody looked. At most 5 lines, the others stand in the table.
 * Only prices for the same amount are in one chart.
 */
/** `products`: each line is a product, not a shop. */
export default function ShopHistory({ title, history, priceFor, products = false }: { title: string; history: ShopHistoryDto[]; priceFor: PriceFor; products?: boolean }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const lines = linesOf(history, priceFor)
  const shown = lines.slice(0, COLOURS.length)
  const points = pointsOf(shown)
  if (new Set(lines.flatMap((x) => x.periods.flatMap((p) => [p.firstDay, p.lastDay]))).size < 2)
    return <p className="py-2 text-muted">{t(lines.length === 0 ? 'shopHistory.none' : 'shopHistory.oneDay')}</p>

  const prices = shown.flatMap((x) => x.periods.map((p) => p.price))
  const ticks = niceTicks(Math.min(...prices), Math.max(...prices))
  const axis = { stroke: 'var(--color-line)', tick: { fill: 'var(--color-muted)', fontSize: 12 }, tickLine: false }
  const span = (first: string, last: string) => (first === last ? f.dayMonth(first) : t('shopHistory.span', { first: f.dayMonth(first), last: f.dayMonth(last) }))

  return (
    <figure aria-label={title}>
      {shown.length > 1 && (
        <ul className="mb-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-muted">
          {shown.map((x, i) => (
            <li key={x.key} className="flex items-center gap-2">
              <span aria-hidden="true" className="h-0.5 w-5 rounded" style={{ background: COLOURS[i] }} />
              {x.name}
            </li>
          ))}
        </ul>
      )}
      <div className="h-64 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={points} margin={{ top: 8, right: 12, bottom: 0, left: 0 }} title={title}>
            <CartesianGrid vertical={false} stroke="var(--color-line)" strokeWidth={1} />
            <XAxis dataKey="time" type="number" scale="time" domain={[points[0].time, points.at(-1)!.time]} tickFormatter={f.shortDay} minTickGap={48} {...axis} />
            <YAxis width={76} domain={[ticks[0], ticks.at(-1)!]} ticks={ticks} tickFormatter={f.price} axisLine={false} {...axis} />
            <Tooltip
              cursor={{ stroke: 'var(--color-edge)', strokeWidth: 1 }}
              isAnimationActive={false}
              content={({ active, payload }) => {
                const point = payload?.[0]?.payload as (typeof points)[number] | undefined
                if (!active || !point) return null
                return (
                  <div className="rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl">
                    <p className="text-muted">{f.dayMonth(point.day)}</p>
                    {shown.map((x, i) =>
                      point.prices[i] === null ? null : (
                        <p key={x.key} className="flex items-center gap-2">
                          <span aria-hidden="true" className="h-0.5 w-4 rounded" style={{ background: COLOURS[i] }} />
                          <strong className="font-semibold">{f.price(point.prices[i])}</strong> <span className="text-muted">{x.name}</span>
                        </p>
                      ),
                    )}
                  </div>
                )
              }}
            />
            {shown.map((x, i) => (
              <Line
                key={x.key}
                name={x.name}
                dataKey={(point: (typeof points)[number]) => point.prices[i]}
                type="stepAfter"
                stroke={COLOURS[i]}
                strokeWidth={2}
                strokeLinecap="round"
                strokeLinejoin="round"
                connectNulls={false}
                // A price that was seen on one day only has no line. Without a dot it would not be there.
                dot={({ cx, cy, index, key }: DotItemDotProps) => {
                  const at = index
                  const alone = points[at]?.prices[i] !== null && points[at - 1]?.prices[i] == null && points[at + 1]?.prices[i] == null
                  return alone && cx !== undefined && cy !== undefined ? <circle key={key ?? at} cx={cx} cy={cy} r={4} fill={COLOURS[i]} stroke="var(--color-surface)" strokeWidth={2} /> : <g key={key ?? at} />
                }}
                activeDot={{ r: 5, fill: COLOURS[i], stroke: 'var(--color-surface)', strokeWidth: 2 }}
                isAnimationActive={false}
              />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
      {lines.length > shown.length && <p className="mt-2 text-sm text-muted">{t('shopHistory.more', { n: lines.length - shown.length })}</p>}
      <details className="mt-3 text-sm">
        <summary className={`w-fit ${linkClass}`}>{t('chart.table')}</summary>
        <div className="mt-2 max-h-72 overflow-y-auto rounded-xl bg-well">
          <Table
            caption={title}
            head={[t('chart.when'), t(products ? 'compare.what' : 'filter.shop'), t('shopHistory.price'), t('shopHistory.said')]}
            rows={lines
              .flatMap((x) => x.periods.map((p) => ({ ...p, name: x.name, key: `${x.key}-${p.firstDay}` })))
              .toSorted((a, b) => b.lastDay.localeCompare(a.lastDay) || b.firstDay.localeCompare(a.firstDay))
              .map((p) => ({
                key: p.key,
                cells: [span(p.firstDay, p.lastDay), p.name, [f.price(p.price), words.priceFor(p)].filter(Boolean).join(' '), p.shopSaysOld === null ? (p.reduced ? t('shopHistory.reduced') : '–') : t('shopHistory.shopSays', { price: f.price(p.shopSaysOld) })],
              }))}
          />
        </div>
      </details>
    </figure>
  )
}
