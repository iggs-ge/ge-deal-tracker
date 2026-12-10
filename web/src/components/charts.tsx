import type { ReactNode } from 'react'
import { type DotItemDotProps, Area, CartesianGrid, ComposedChart, Line, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { useI18n } from '../i18n'
import { niceTicks } from '../lib/ticks'
import { ChartTable } from './ChartCard'

export interface ChartPoint {
  time: number
  value: number | null
  /** Optional range around the value, drawn as a light band. */
  band?: [number, number] | null
}

const DAY = 86_400_000

interface Props {
  title: string
  points: ChartPoint[]
  format: (value: number) => string
  valueLabel: string
  bandLabel?: string
  /** Asking prices hold until they change; medians and views move between points. */
  stepped?: boolean
  reference?: { value: number; label: string }
  /** Points are whole days: no time of day in the tooltip and the table. */
  daily?: boolean
  /** A fixed value axis, such as 0 to 100 for a share. Without it the axis follows the values. */
  range?: [number, number]
  /** The words for a day without a value, in the tooltip and the table. Default: "No price". */
  gapLabel?: string
  /** Shown instead of a chart while there is a single point. */
  single: (point: { time: number; value: number }) => ReactNode
}

/** One measure over time, with crosshair, keyboard access and the same numbers as a table. */
export default function TimeChart({ title, points, format, valueLabel, bandLabel, stepped = false, reference, daily = false, range, gapLabel, single }: Props) {
  const { t, f } = useI18n()
  const known = points.filter((p): p is ChartPoint & { value: number } => p.value !== null)
  if (known.length === 0) return <p className="py-6 text-muted">{t('chart.empty')}</p>
  const first = known[0]
  if (new Set(known.map((p) => p.time)).size === 1) return <div className="py-6 text-muted">{single(first)}</div>

  const start = points[0].time
  const end = points.at(-1)!.time
  const short = end - start < 2 * DAY
  const tick = (time: number) => (short && !daily ? f.time(time) : f.shortDay(time))
  const when = (time: number) => (daily ? f.date(time) : short || stepped ? f.dateTime(time) : f.date(time))
  const hasBand = points.some((p) => p.band)
  const shown = [...known.map((p) => p.value), ...points.flatMap((p) => p.band ?? []), ...(reference ? [reference.value] : [])]
  const ticks = range ? niceTicks(range[0], range[1]) : niceTicks(Math.min(...shown), Math.max(...shown))
  const axis = { stroke: 'var(--color-line)', tick: { fill: 'var(--color-muted)', fontSize: 12 }, tickLine: false }

  return (
    <figure aria-label={title}>
      {(hasBand || reference) && (
        <ul className="mb-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-muted">
          <LegendItem mark={<span className="h-0.5 w-5 rounded bg-series" />}>{valueLabel}</LegendItem>
          {hasBand && <LegendItem mark={<span className="h-3 w-5 rounded-sm bg-series/15" />}>{bandLabel}</LegendItem>}
          {reference && <LegendItem mark={<span className="h-0.5 w-5 rounded bg-edge" />}>{reference.label}</LegendItem>}
        </ul>
      )}
      <div className="h-64 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart data={points} margin={{ top: 8, right: 12, bottom: 0, left: 0 }} title={title}>
            <CartesianGrid vertical={false} stroke="var(--color-line)" strokeWidth={1} />
            <XAxis dataKey="time" type="number" scale="time" domain={[start, end]} tickFormatter={tick} minTickGap={48} {...axis} />
            <YAxis
              width={76}
              domain={[ticks[0], ticks.at(-1)!]}
              ticks={ticks}
              tickFormatter={format}
              axisLine={false}
              {...axis}
            />
            <Tooltip
              cursor={{ stroke: 'var(--color-edge)', strokeWidth: 1 }}
              isAnimationActive={false}
              content={({ active, payload }) => {
                const point = payload?.[0]?.payload as ChartPoint | undefined
                if (!active || !point) return null
                return (
                  <div className="rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl">
                    <p className="text-muted">{when(point.time)}</p>
                    <p className="font-semibold">{point.value === null ? (gapLabel ?? t('listing.noPrice')) : format(point.value)}</p>
                    {point.band && (
                      <p className="text-muted">
                        {bandLabel}: {format(point.band[0])}–{format(point.band[1])}
                      </p>
                    )}
                  </div>
                )
              }}
            />
            {hasBand && <Area dataKey="band" stroke="none" fill="var(--color-series)" fillOpacity={0.13} isAnimationActive={false} activeDot={false} />}
            {reference && <ReferenceLine y={reference.value} stroke="var(--color-edge)" strokeWidth={2} />}
            <Line
              dataKey="value"
              type={stepped ? 'stepAfter' : 'linear'}
              stroke="var(--color-series)"
              strokeWidth={2}
              strokeLinecap="round"
              strokeLinejoin="round"
              dot={points.length <= 12 ? { r: 4, fill: 'var(--color-series)', stroke: 'var(--color-surface)', strokeWidth: 2 } : (props: DotItemDotProps) => (
                // A point with no known neighbour is a line of no length: drawn as a dot, so a lone day is still seen.
                props.index !== undefined && props.cx !== undefined && props.cy !== undefined && isolated(points, props.index) ? <circle key={props.key ?? undefined} cx={props.cx} cy={props.cy} r={4} fill="var(--color-series)" stroke="var(--color-surface)" strokeWidth={2} /> : <g key={props.key ?? undefined} />
              )}
              activeDot={{ r: 5, fill: 'var(--color-series)', stroke: 'var(--color-surface)', strokeWidth: 2 }}
              isAnimationActive={false}
            />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
      <ChartTable
        caption={title}
        head={[t('chart.when'), valueLabel, ...(hasBand && bandLabel ? [bandLabel] : [])]}
        rows={points.toReversed().map((p, i) => ({
          key: `${p.time}-${i}`,
          cells: [
            when(p.time),
            p.value === null ? (gapLabel ?? t('listing.noPrice')) : format(p.value),
            ...(hasBand ? [p.band ? `${format(p.band[0])}–${format(p.band[1])}` : '–'] : []),
          ],
        }))}
      />
    </figure>
  )
}

function LegendItem({ mark, children }: { mark: ReactNode; children: ReactNode }) {
  return (
    <li className="flex items-center gap-2">
      <span aria-hidden="true" className="grid place-items-center">
        {mark}
      </span>
      {children}
    </li>
  )
}

/** A known value with no known value on either side. */
const isolated = (points: ChartPoint[], i: number) => points[i]?.value != null && points[i - 1]?.value == null && points[i + 1]?.value == null
