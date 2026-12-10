import { useLayoutEffect, useRef, useState, useSyncExternalStore } from 'react'
import { CartesianGrid, Line, LineChart, ReferenceLine, Tooltip, XAxis, YAxis, type DotItemDotProps } from 'recharts'
import type { ShopPeriodDto } from '../api/types'
import { useI18n } from '../i18n'
import { pointsOf } from '../lib/history'
import { isKnownOn, type Seen } from '../lib/priceStats'
import { niceTicks } from '../lib/ticks'

/**
 * The price of each chosen shop over a period (docs/PLAN_0.12.md, section 8.1): a step line per shop, because a price holds until it changes; a dot for
 * a price seen on one day; a break where nobody looked; each line ends at its last look. Loaded lazily with the chart library.
 */

export interface ChartLine {
  key: number
  name: string
  /** A token colour from seriesColour: the shop keeps it when another one is hidden. */
  colour: string
  periods: ShopPeriodDto[]
}

const HEIGHT = 256
const TOP = 8
const X_AXIS = 30
/** Direct labels at the line ends need room at the right: only on wide screens, and for at most 4 lines (DESIGN.md, Charts). */
const LABELS_UP_TO = 4
const LABEL_ROOM = 168
const LABEL_GAP = 15

const wideQuery = '(min-width: 640px)'
const subscribe = (change: () => void) => {
  if (typeof window.matchMedia !== 'function') return () => {}
  const query = window.matchMedia(wideQuery)
  query.addEventListener('change', change)
  return () => query.removeEventListener('change', change)
}
const isWide = () => typeof window.matchMedia !== 'function' || window.matchMedia(wideQuery).matches
const useWide = () => useSyncExternalStore(subscribe, isWide)

/**
 * The width of the box the chart is drawn in, followed when it changes. Before it is measured (and where nothing can be measured, as in the tests)
 * the chart is drawn at a usual width, so it is never empty.
 */
export function useWidth(usual: number) {
  const box = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(0)
  useLayoutEffect(() => {
    const element = box.current
    if (!element) return
    const measure = () => setWidth(element.clientWidth)
    measure()
    if (typeof ResizeObserver === 'undefined') return
    const observer = new ResizeObserver(measure)
    observer.observe(element)
    return () => observer.disconnect()
  }, [])
  return [box, width > 0 ? width : usual] as const
}

const axis = { stroke: 'var(--color-line)', tick: { fill: 'var(--color-muted)', fontSize: 12 }, tickLine: false }

/** A line that is alone on its day (nobody looked the day before nor after) has no length: it needs a dot to be seen. */
function dotFor(colour: string, alone: (index: number) => boolean) {
  return function Dot({ cx, cy, index, key }: DotItemDotProps) {
    return alone(index) && cx !== undefined && cy !== undefined ? <circle key={key ?? index} cx={cx} cy={cy} r={4} fill={colour} stroke="var(--color-surface)" strokeWidth={2} /> : <g key={key ?? index} />
  }
}

/** The labels at the line ends, moved apart so that two shops of about the same price do not write over each other. Pixels from the top. */
function labelPlaces(ends: number[], low: number, high: number) {
  const inner = HEIGHT - TOP - X_AXIS
  const order = ends.map((price, i) => ({ i, y: TOP + ((high - price) / (high - low || 1)) * inner })).toSorted((a, b) => a.y - b.y)
  for (let k = 1; k < order.length; k++) order[k].y = Math.max(order[k].y, order[k - 1].y + LABEL_GAP)
  const over = order.length > 0 ? order.at(-1)!.y - (HEIGHT - X_AXIS) : 0
  if (over > 0) for (const x of order) x.y -= over
  return ends.map((_, i) => order.find((x) => x.i === i)!.y)
}

/**
 * `from` and `to`: the chosen period. The axis runs to `to` (today), so the days nobody saw the product at the end show as a gap. `reference`: one
 * level across the whole chart with its label (the landed price of a US offer today), never a line over time.
 */
export default function PriceChart({ title, lines, from, to, reference }: { title: string; lines: ChartLine[]; from?: string; to?: string; reference?: { value: number; label: string } }) {
  const { t, f } = useI18n()
  const wide = useWide()
  const [box, width] = useWidth(640)
  const points = pointsOf(lines, from, to)
  const prices = points.flatMap((x) => x.prices.filter((p): p is number => p !== null))
  if (prices.length === 0) return null
  const levels = reference ? [...prices, reference.value] : prices
  const ticks = niceTicks(Math.min(...levels), Math.max(...levels))
  const [low, high] = [ticks[0], ticks.at(-1)!]
  // One way for the whole axis: "4.00 ₾, 3.50 ₾", never "4 ₾, 3.50 ₾".
  const tick = ticks.every(Number.isInteger) ? f.price : (value: number) => `${value.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₾`
  const ends = lines.map((_, i) => points.findLastIndex((x) => x.prices[i] !== null))
  const labelled = wide && lines.length <= LABELS_UP_TO
  const places = labelled ? labelPlaces(ends.map((at, i) => points[at]?.prices[i] ?? low), low, high) : []
  const alone = (i: number) => (at: number) => points[at]?.prices[i] != null && points[at - 1]?.prices[i] == null && points[at + 1]?.prices[i] == null
  const seenWords = (p: ShopPeriodDto) => (p.firstDay === p.lastDay ? t('age.on', { day: f.dayShort(p.firstDay) }) : t('overTime.seenSpan', { first: f.dayShort(p.firstDay), last: f.dayShort(p.lastDay) }))

  return (
    <div ref={box} className="w-full" style={{ height: HEIGHT }}>
      <LineChart width={width} height={HEIGHT} data={points} margin={{ top: TOP, right: labelled ? LABEL_ROOM : 12, bottom: 0, left: 0 }} title={title}>
          <CartesianGrid vertical={false} stroke="var(--color-line)" strokeWidth={1} />
          <XAxis dataKey="time" type="number" scale="time" domain={[points[0].time, points.at(-1)!.time]} tickFormatter={f.shortDay} minTickGap={48} height={X_AXIS} {...axis} />
          <YAxis width={76} domain={[low, high]} ticks={ticks} tickFormatter={tick} axisLine={false} {...axis} />
          <Tooltip
            cursor={{ stroke: 'var(--color-edge)', strokeWidth: 1 }}
            isAnimationActive={false}
            content={({ active, payload }) => {
              const point = payload?.[0]?.payload as (typeof points)[number] | undefined
              if (!active || !point) return null
              return (
                <div className="rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl">
                  <p className="text-muted">{f.dayMonth(point.day)}</p>
                  {lines.map((x, i) => {
                    const period = point.prices[i] === null ? undefined : x.periods.find((p) => isKnownOn(p, point.day))
                    return period === undefined ? null : (
                      <p key={x.key} className="flex flex-wrap items-center gap-x-2">
                        <span aria-hidden="true" className="h-0.5 w-4 rounded" style={{ background: x.colour }} />
                        <strong className="font-semibold tabular-nums">{f.price(period.price)}</strong>
                        <span className="text-muted">{x.name}</span>
                        <span className="text-muted">{seenWords(period)}</span>
                      </p>
                    )
                  })}
                </div>
              )
            }}
          />
          {reference && (
            <ReferenceLine
              y={reference.value}
              stroke="var(--color-edge)"
              strokeWidth={2}
              strokeDasharray="6 4"
              label={({ viewBox }: { viewBox?: { x?: number; y?: number } }) => (
                <text data-us-landed x={(viewBox?.x ?? 0) + 6} y={(viewBox?.y ?? 0) - 6} fontSize={12} fill="var(--color-muted)">
                  {reference.label}
                </text>
              )}
            />
          )}
          {lines.map((x, i) => (
            <Line
              key={x.key}
              name={x.name}
              dataKey={(point: (typeof points)[number]) => point.prices[i]}
              type="stepAfter"
              stroke={x.colour}
              strokeWidth={2}
              strokeLinecap="round"
              strokeLinejoin="round"
              connectNulls={false}
              dot={dotFor(x.colour, alone(i))}
              activeDot={{ r: 5, fill: x.colour, stroke: 'var(--color-surface)', strokeWidth: 2 }}
              isAnimationActive={false}
              label={
                labelled
                  ? ({ x: cx, index }: { x?: number | string; index?: number }) =>
                      index === ends[i] && typeof cx === 'number' ? (
                        // Text wears ink: the colour of the shop is the short line beside it.
                        <g key={`end-${x.key}`} data-end-label={x.name}>
                          <line x1={cx + 8} x2={cx + 18} y1={places[i]} y2={places[i]} stroke={x.colour} strokeWidth={2} strokeLinecap="round" />
                          <text x={cx + 22} y={places[i]} dy="0.32em" fontSize={12} fill="var(--color-ink)">
                            <tspan fontWeight={600}>{f.price(points[ends[i]].prices[i]!)}</tspan>
                            <tspan fill="var(--color-muted)"> {x.name.length > 16 ? `${x.name.slice(0, 15)}…` : x.name}</tspan>
                          </text>
                        </g>
                      ) : (
                        <g key={`none-${x.key}-${index}`} />
                      )
                  : false
              }
            />
          ))}
      </LineChart>
    </div>
  )
}

/** One product of My list as a board: the lowest price we knew each day, on its own scale, with the shop of each point in the tooltip. */
export function MiniPriceChart({ title, days }: { title: string; days: { day: string; low: Seen | null }[] }) {
  const { f } = useI18n()
  const [box, width] = useWidth(300)
  const points = days.map((x) => ({ time: Date.parse(`${x.day}T12:00:00Z`), day: x.day, price: x.low?.price ?? null, name: x.low?.name ?? null }))
  const prices = points.flatMap((x) => (x.price === null ? [] : [x.price]))
  if (prices.length === 0) return null
  // Only the two ends are named: a small chart has no room for more.
  const nice = niceTicks(Math.min(...prices), Math.max(...prices), 2)
  const ticks = [nice[0], nice.at(-1)!]
  const alone = (at: number) => points[at]?.price != null && points[at - 1]?.price == null && points[at + 1]?.price == null
  return (
    <div ref={box} className="h-28 w-full">
      <LineChart width={width} height={112} data={points} margin={{ top: 6, right: 8, bottom: 0, left: 0 }} title={title}>
          <CartesianGrid vertical={false} stroke="var(--color-line)" strokeWidth={1} />
          <XAxis dataKey="time" type="number" scale="time" domain={[points[0].time, points.at(-1)!.time]} tickFormatter={f.shortDay} minTickGap={40} height={22} {...axis} tick={{ fill: 'var(--color-muted)', fontSize: 11 }} />
          <YAxis width={64} domain={[ticks[0], ticks.at(-1)!]} ticks={ticks} tickFormatter={f.price} axisLine={false} {...axis} tick={{ fill: 'var(--color-muted)', fontSize: 11 }} />
          <Tooltip
            cursor={{ stroke: 'var(--color-edge)', strokeWidth: 1 }}
            isAnimationActive={false}
            content={({ active, payload }) => {
              const point = payload?.[0]?.payload as (typeof points)[number] | undefined
              if (!active || !point || point.price === null) return null
              return (
                <div className="rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl">
                  <p className="text-muted">{f.dayMonth(point.day)}</p>
                  <p>
                    <strong className="font-semibold tabular-nums">{f.price(point.price)}</strong> <span className="text-muted">{point.name}</span>
                  </p>
                </div>
              )
            }}
          />
          <Line
            dataKey="price"
            type="stepAfter"
            stroke="var(--color-series)"
            strokeWidth={2}
            strokeLinecap="round"
            strokeLinejoin="round"
            connectNulls={false}
            dot={dotFor('var(--color-series)', alone)}
            activeDot={{ r: 4, fill: 'var(--color-series)', stroke: 'var(--color-surface)', strokeWidth: 2 }}
            isAnimationActive={false}
          />
      </LineChart>
    </div>
  )
}
