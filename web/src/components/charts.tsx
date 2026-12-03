import type { ReactNode } from 'react'
import { Area, CartesianGrid, ComposedChart, Line, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { useI18n } from '../i18n'
import { niceTicks } from '../lib/ticks'
import { Table } from './domain'
import { linkClass } from './ui'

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
  /** Shown instead of a chart while there is a single point. */
  single: (point: { time: number; value: number }) => ReactNode
}

/** One measure over time, with crosshair, keyboard access and the same numbers as a table. */
export default function TimeChart({ title, points, format, valueLabel, bandLabel, stepped = false, reference, single }: Props) {
  const { t, f } = useI18n()
  const known = points.filter((p): p is ChartPoint & { value: number } => p.value !== null)
  if (known.length === 0) return <p className="py-6 text-muted">{t('chart.empty')}</p>
  const first = known[0]
  if (new Set(known.map((p) => p.time)).size === 1) return <div className="py-6 text-muted">{single(first)}</div>

  const start = points[0].time
  const end = points.at(-1)!.time
  const short = end - start < 2 * DAY
  const tick = (time: number) => (short ? f.time(time) : f.shortDay(time))
  const when = (time: number) => (short || stepped ? f.dateTime(time) : f.date(time))
  const hasBand = points.some((p) => p.band)
  const shown = [...known.map((p) => p.value), ...points.flatMap((p) => p.band ?? []), ...(reference ? [reference.value] : [])]
  const ticks = niceTicks(Math.min(...shown), Math.max(...shown))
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
                    <p className="font-semibold">{point.value === null ? t('listing.noPrice') : format(point.value)}</p>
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
              dot={points.length <= 12 ? { r: 4, fill: 'var(--color-series)', stroke: 'var(--color-surface)', strokeWidth: 2 } : false}
              activeDot={{ r: 5, fill: 'var(--color-series)', stroke: 'var(--color-surface)', strokeWidth: 2 }}
              isAnimationActive={false}
            />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
      <details className="mt-3 text-sm">
        <summary className={`w-fit ${linkClass}`}>{t('chart.table')}</summary>
        <div className="mt-2 max-h-72 overflow-y-auto rounded-xl bg-well">
          <Table
            caption={title}
            head={[t('chart.when'), valueLabel, ...(hasBand && bandLabel ? [bandLabel] : [])]}
            rows={points.toReversed().map((p, i) => ({
              key: `${p.time}-${i}`,
              cells: [
                when(p.time),
                p.value === null ? t('listing.noPrice') : format(p.value),
                ...(hasBand ? [p.band ? `${format(p.band[0])}–${format(p.band[1])}` : '–'] : []),
              ],
            }))}
          />
        </div>
      </details>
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
