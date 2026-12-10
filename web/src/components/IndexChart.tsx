import { Bar, BarChart, CartesianGrid, Line, LineChart, ReferenceArea, ReferenceLine, Tooltip, XAxis, YAxis, type DotItemDotProps } from 'recharts'
import type { IndexWeekDto, KindIndexDto } from '../api/types'
import { useI18n } from '../i18n'
import { isNewBase } from '../lib/kindIndex'
import { niceTicks } from '../lib/ticks'
import { useWidth } from './PriceChart'

/**
 * The weekly index of asking prices of each chosen kind (docs/PLAN_0.12.md, section 9.2): one small chart per kind on one shared scale, all in
 * `series` (not more hues), a hairline at 100, and under each a thin row of the products compared each week. A week with too few prices is shaded
 * and labelled, and the line breaks there: the next good week is a new base of 100, never joined to the old line. Loaded lazily with the chart library.
 */

const DAY = 86_400_000
const WEEK = 7 * DAY
const Y_AXIS = 52
const X_AXIS = 26
const ROW = 40
/** A label "Too few" needs about this many pixels of its week. */
const LABEL_FROM = 44

const axis = { stroke: 'var(--color-line)', tick: { fill: 'var(--color-muted)', fontSize: 12 }, tickLine: false }
const timeOf = (week: string) => Date.parse(`${week}T00:00:00Z`)

/** A week alone between gaps has no line: it needs a dot to be seen. */
function dotFor(alone: (index: number) => boolean) {
  return function Dot({ cx, cy, index, key }: DotItemDotProps) {
    return alone(index) && cx !== undefined && cy !== undefined ? <circle key={key ?? index} cx={cx} cy={cy} r={4} fill="var(--color-series)" stroke="var(--color-surface)" strokeWidth={2} /> : <g key={key ?? index} />
  }
}

interface Point {
  time: number
  week: string
  index: number | null
  products: number | null
  row: IndexWeekDto | undefined
  base: boolean
}

/** Every Monday from `first` to `last`, with its written week if there is one: a week not written stays empty. */
function pointsOf(weeks: IndexWeekDto[], first: string, last: string): Point[] {
  const byWeek = new Map(weeks.map((x, at) => [x.week, { row: x, base: isNewBase(weeks, at) }]))
  const points: Point[] = []
  for (let time = timeOf(first); time <= timeOf(last); time += WEEK) {
    const week = new Date(time).toISOString().slice(0, 10)
    const { row, base = false } = byWeek.get(week) ?? {}
    points.push({ time, week, index: row?.index ?? null, products: row?.products ?? null, row, base })
  }
  return points
}

export default function IndexChart({ kinds, first, last }: { kinds: KindIndexDto[]; first: string; last: string }) {
  const values = kinds.flatMap((k) => k.weeks.flatMap((w) => (w.index === null ? [] : [w.index])))
  // One scale for all the kinds, with 100 always on it.
  const ticks = niceTicks(Math.min(100, ...values), Math.max(100, ...values), 4)
  const most = Math.max(1, ...kinds.flatMap((k) => k.weeks.map((w) => w.products)))
  return (
    <div className={kinds.length > 1 ? 'grid gap-6 xl:grid-cols-2' : undefined}>
      {kinds.map((k) => (
        <OneKind key={k.code} kind={k} titled={kinds.length > 1} points={pointsOf(k.weeks, first, last)} ticks={ticks} most={most} />
      ))}
    </div>
  )
}

function OneKind({ kind, titled, points, ticks, most }: { kind: KindIndexDto; titled: boolean; points: Point[]; ticks: number[]; most: number }) {
  const { t, f } = useI18n()
  const [box, width] = useWidth(640)
  const height = titled ? 200 : 240
  const domain: [number, number] = [points[0].time - WEEK / 2, points.at(-1)!.time + WEEK / 2]
  const perWeek = (width - Y_AXIS - 12) / points.length
  const alone = (at: number) => points[at]?.index != null && points[at - 1]?.index == null && points[at + 1]?.index == null
  const tooFew = points.filter((x) => x.row?.gap === 'tooFew')
  const indexed = points.some((x) => x.index !== null)
  const last = kind.weeks.at(-1)
  const xAxis = { dataKey: 'time', type: 'number' as const, domain, scale: 'linear' as const, ticks: points.map((x) => x.time), tickFormatter: (time: number) => f.dayShort(new Date(time).toISOString().slice(0, 10)) }
  return (
    <div ref={box} className="min-w-0">
      {titled && <h4 className="mb-1 font-semibold">{kind.name}</h4>}
      {/* Not one week with an index (tyres in the real data): an empty plot says nothing, so words say it. */}
      {!indexed ? (
        <p className="py-6 text-sm text-muted">{last ? t('kinds.tooFewAll', { count: f.num(last.products), shops: f.num(last.shops), n: last.shops }) : t('kinds.noWeeks')}</p>
      ) : (
      <LineChart width={width} height={height} data={points} margin={{ top: 8, right: 12, bottom: 0, left: 0 }} title={`${t('kinds.chart')}: ${kind.name}`}>
        <CartesianGrid vertical={false} stroke="var(--color-line)" strokeWidth={1} />
        {tooFew.map((x) => (
          <ReferenceArea
            key={x.week}
            x1={x.time - WEEK / 2}
            x2={x.time + WEEK / 2}
            fill="var(--color-well)"
            fillOpacity={1}
            ifOverflow="hidden"
            label={perWeek >= LABEL_FROM ? { value: t('kinds.tooFewShort'), position: 'insideTop', fontSize: 11, fill: 'var(--color-muted)' } : undefined}
          />
        ))}
        <XAxis {...xAxis} minTickGap={40} height={X_AXIS} {...axis} />
        <YAxis width={Y_AXIS} domain={[ticks[0], ticks.at(-1)!]} ticks={ticks} axisLine={false} {...axis} />
        <ReferenceLine y={100} stroke="var(--color-edge)" strokeWidth={1} />
        <Tooltip
          cursor={{ stroke: 'var(--color-edge)', strokeWidth: 1 }}
          isAnimationActive={false}
          content={({ active, payload }) => {
            const point = payload?.[0]?.payload as Point | undefined
            if (!active || !point?.row) return null
            const row = point.row
            return (
              <div className="rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl">
                <p className="text-muted">{t('kinds.tip', { day: f.dayShort(row.week) })}</p>
                {row.index === null ? (
                  <p>{t('kinds.tooFew')}</p>
                ) : (
                  <p>
                    <strong className="font-semibold tabular-nums">{f.num(row.index, 1)}</strong>{' '}
                    <span className="text-muted">{[point.base && t('kinds.newBase'), row.link !== null && f.changePct((row.link - 1) * 100)].filter(Boolean).join(', ')}</span>
                  </p>
                )}
                <p className="text-muted">{t('kinds.tipProducts', { count: f.num(row.products), shops: f.num(row.shops) })}</p>
                <p className="text-muted">{t('kinds.written', { time: f.dateTime(row.writtenAt) })}</p>
              </div>
            )
          }}
        />
        <Line
          dataKey="index"
          type="linear"
          stroke="var(--color-series)"
          strokeWidth={2}
          strokeLinecap="round"
          strokeLinejoin="round"
          connectNulls={false}
          dot={dotFor(alone)}
          activeDot={{ r: 5, fill: 'var(--color-series)', stroke: 'var(--color-surface)', strokeWidth: 2 }}
          isAnimationActive={false}
        />
      </LineChart>
      )}
      {/* A narrow week has no room for its own label: the key says what the shade means. */}
      {indexed && tooFew.length > 0 && (
        <p className="mt-1 flex items-center gap-1.5 text-caption text-muted">
          <span aria-hidden="true" className="inline-block h-3.5 w-2 shrink-0 rounded-xs bg-well ring-1 ring-edge" />
          {t('kinds.tooFewKey')}
        </p>
      )}
      {/* The products compared each week, on the same weeks: a thin row in a quiet ink, so it never reads as a second series. */}
      <p className="mt-1 text-caption text-muted">{t('kinds.countRow')}</p>
      <BarChart width={width} height={ROW} data={points} margin={{ top: 2, right: 12, bottom: 0, left: Y_AXIS }} title={`${t('kinds.countRow')}: ${kind.name}`}>
        <XAxis {...xAxis} hide />
        <YAxis hide domain={[0, most]} />
        <Bar dataKey="products" fill="var(--color-edge)" barSize={Math.max(2, Math.min(24, perWeek * 0.6))} radius={[4, 4, 0, 0]} isAnimationActive={false} />
      </BarChart>
    </div>
  )
}
