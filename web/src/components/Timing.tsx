import { useEffect, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useShops, useTiming } from '../api/hooks'
import type { TimingDto, TimingMonthDto, TimingPeriodDto, TimingWeekDto } from '../api/types'
import { useI18n } from '../i18n'
import { childrenOf } from '../lib/shops'
import { niceTicks } from '../lib/ticks'
import { useFilterParams } from '../lib/useParams'
import { ChartCard } from './ChartCard'
import { useAsOf } from './Today'
import { Card, EmptyState, FilterRow, linkClass, Loaded, Notice, Section, StatTile, TooEarly } from './ui'

/** On a phone only so many weeks are drawn, so each week stays a target of at least 24 px; the table has them all. */
const PHONE_WEEKS = 13

/** The kind chosen last, so the page opens on what he looks at, not on the first kind of a long list. */
const KIND_KEY = 'timing.kind'

/**
 * Resell, When to buy, From our prices (docs/PLAN_0.13.md, section 10): when shop offers start per week, around holiday periods, and how the kind's
 * index moved lately and month to month. Each statement shows only when its rule is met, else "Not enough history yet: from <day>". Geostat is in the
 * other view and never here.
 */
export function OurPrices() {
  const { t } = useI18n()
  const { get } = useFilterParams()
  const shops = useShops()
  const product = get('product')
  const kinds = (shops.data?.kinds ?? []).filter((k) => k.priceCount > 0)
  // The answer counts only the goods filed under the exact kind, while priceCount holds all below it. So a parent is named as its own goods only, and
  // the list is the tree. It opens on the kind chosen last, else on none: a kind of his, not the first of a long list.
  const parents = new Set(kinds.map((k) => k.parent))
  const inTree = (parent: string | null, depth: number): { value: string; label: string }[] =>
    childrenOf(kinds, parent)
      .toSorted((a, b) => a.name.localeCompare(b.name))
      .flatMap((k) => [
        { value: k.code, label: '  '.repeat(depth) + (parents.has(k.code) ? t('timing.rest', { kind: k.name }) : k.name) },
        ...inTree(k.code, depth + 1),
      ])
  const tree = inTree(null, 0)
  const known = (code: string | null) => code !== null && tree.some((x) => x.value === code)
  const last = localStorage.getItem(KIND_KEY)
  const initial = known(last) ? last! : ''
  const options = initial ? tree : [{ value: '', label: t('timing.chooseKind') }, ...tree]
  const kind = known(get('kind')) ? get('kind') : initial
  useEffect(() => {
    if (kind) localStorage.setItem(KIND_KEY, kind)
  }, [kind])
  if (product) return <Answer query={{ product }} />
  return (
    <Loaded query={shops} rows={2}>
      {() =>
        tree.length === 0 ? (
          <EmptyState title={t('timing.noKinds')}>{t('timing.noKindsText')}</EmptyState>
        ) : (
          <div className="space-y-6">
            <FilterRow label={t('timing.choices')} filters={[{ key: 'kind', label: t('timing.kind'), initial, as: 'select', options }]} />
            {kind ? <Answer query={{ kind }} /> : <p className="text-muted">{t('timing.chooseKindText')}</p>}
          </div>
        )
      }
    </Loaded>
  )
}

function Answer({ query }: { query: { kind?: string; product?: string } }) {
  const answer = useTiming(query)
  return (
    <Loaded query={answer} rows={4}>
      {(data) => <Timing data={data} />}
    </Loaded>
  )
}

function Timing({ data }: { data: TimingDto }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  const need = (have: number, needed: number) => (have >= needed ? t('timing.enough') : t('timing.ofNeeded', { have: f.num(have), needed: f.num(needed) }))
  return (
    <div className="space-y-8">
      {data.product && <ProductLine data={data} />}
      <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <li className="grid">
          <StatTile label={t('timing.tileWeeks')} value={f.num(data.weeks)} change={<span className="text-sm text-muted">{need(data.weeks, data.weeksNeeded)}</span>} />
        </li>
        <li className="grid">
          <StatTile label={t('timing.tileStarts')} value={f.num(data.recentStarts)} age={asOf(data.asOf)} />
        </li>
        <li className="grid">
          <StatTile label={t('timing.tileHolidays')} value={f.num(data.holidaysSeen)} change={<span className="text-sm text-muted">{need(data.holidaysSeen, data.holidaysNeeded)}</span>} />
        </li>
        <li className="grid">
          <StatTile label={t('timing.tileMonths')} value={f.num(data.monthsSeen)} change={<span className="text-sm text-muted">{need(data.monthsSeen, data.monthsNeeded)}</span>} />
        </li>
      </ul>
      <OfferWeeks data={data} />
      <Section title={t('timing.saw')} hint={t('timing.apart')}>
        <ul className="grid gap-3 lg:grid-cols-3">
          <li className="grid">
            <Statement title={t('timing.lately')} day={data.tooEarlyFrom.lately} wait={t('timing.waitLately', { have: f.num(data.weeks) })}>
              {data.lately && <Lately data={data} />}
            </Statement>
          </li>
          <li className="grid">
            <Statement title={t('timing.holidays')} day={data.tooEarlyFrom.holidays} wait={t('timing.waitHolidays', { have: f.num(data.holidaysSeen) })}>
              {data.holidays && <Holidays data={data} />}
            </Statement>
          </li>
          <li className="grid">
            <Statement title={t('timing.months')} day={data.tooEarlyFrom.months} wait={t('timing.waitMonths', { have: f.num(data.monthsSeen) })}>
              {data.months && (
                <>
                  <MonthList months={data.months.slice(-12)} />
                  <p className="text-sm text-muted">{t('timing.monthsNote')}</p>
                </>
              )}
            </Statement>
          </li>
        </ul>
      </Section>
    </div>
  )
}

function ProductLine({ data }: { data: TimingDto }) {
  const { t, f } = useI18n()
  const { set } = useFilterParams()
  const x = data.product!
  const offers = x.starts === 0 ? t('timing.productNone') : t('timing.productOffers', { n: x.starts, count: f.num(x.starts), s: x.shops, shops: f.num(x.shops) })
  return (
    <Card className="space-y-2 p-5 sm:p-6">
      <p className="text-sm text-muted">{t('timing.product')}</p>
      <h3 className="text-lg font-semibold">{x.name}</h3>
      <p>
        {offers}
        {x.lastEnded && `; ${t('timing.productEnded', { day: f.dayNear(x.lastEnded) })}`}.
      </p>
      <p className="text-sm text-muted">{t('timing.productIndex', { kind: data.kindName })}</p>
      <div className="flex flex-wrap gap-x-5 gap-y-2 text-sm">
        <Link to={`/shops/products/${x.id}`} className={linkClass}>
          {t('timing.priceOverTime')}
        </Link>
        <button type="button" className={linkClass} onClick={() => set({ product: '', kind: data.kindCode })}>
          {t('timing.backToKind', { kind: data.kindName })}
        </button>
      </div>
    </Card>
  )
}

/** A card of one statement: its words when the rule is met, else the day it can say something and what it waits for. */
function Statement({ title, day, wait, children }: { title: string; day: string | null; wait: string; children: ReactNode }) {
  const { t } = useI18n()
  return (
    <Card className="flex h-full flex-col gap-3 p-5 sm:p-6">
      <h3 className="font-semibold">{title}</h3>
      {children || (day ? <TooEarly day={day} year history>{wait}</TooEarly> : <Notice>{`${t('tooEarly.historyNoDay')} ${wait}`}</Notice>)}
    </Card>
  )
}

/**
 * "July −2% (4 weeks), August +0.4% (3 weeks)": each month with the weeks it rests on, and its year when the months are of two years. It leads with the
 * biggest drop, so the answer to "when was it cheapest" is not left to the reader.
 */
function MonthList({ months }: { months: TimingMonthDto[] }) {
  const { t, f } = useI18n()
  const years = new Set(months.map((m) => m.year)).size > 1
  const name = (m: TimingMonthDto) => (years ? `${f.month(m.month)} ${m.year}` : f.month(m.month))
  const list = months.map((m) => t('timing.monthItem', { month: name(m), change: f.changePct(m.changePct), n: m.weeks, count: f.num(m.weeks) }))
  const drop = months.filter((m) => m.changePct < 0).toSorted((a, b) => a.changePct - b.changePct)[0]
  return (
    <>
      <p className="font-medium">
        {drop ? t('timing.monthsLead', { month: name(drop), change: f.changePct(drop.changePct), n: drop.weeks, count: f.num(drop.weeks) }) : t('timing.monthsLeadNone')}
      </p>
      <p>{t('timing.monthsText', { list: list.join(', ') })}</p>
    </>
  )
}

function Lately({ data }: { data: TimingDto }) {
  const { t, f } = useI18n()
  const x = data.lately!
  const words = { weeks: x.weeks, from: f.num(x.from), to: f.num(x.to, 1) }
  return (
    <>
      <p>
        {x.down > x.up
          ? t('timing.latelyDown', { ...words, n: x.down })
          : x.up > x.down
            ? t('timing.latelyUp', { ...words, n: x.up })
            : t('timing.latelyEven', { ...words, down: x.down, up: x.up })}
      </p>
      <p className="text-sm text-muted">{t('timing.latelyWeeks', { first: f.dayNear(x.firstWeek), last: f.dayNear(x.lastWeek) })}</p>
    </>
  )
}

function Holidays({ data }: { data: TimingDto }) {
  const { t, f } = useI18n()
  const label = usePeriodLabel()
  const x = data.holidays!
  const words = { more: x.more, periods: x.periods, times: x.times === null ? '–' : f.num(x.times, 1) }
  return (
    <>
      <p>{x.met ? t('timing.holidaysMore', words) : t('timing.holidaysNone', words)}</p>
      <p className="text-sm text-muted">{t('timing.holidaysUsual', { count: f.num(x.usualWeek, 1), names: x.seen.map((h) => label(h.period)).join('; ') })}</p>
    </>
  )
}

/** "1 to 19 Jan: New Year, Christmas, Epiphany". */
function usePeriodLabel() {
  const { t, f } = useI18n()
  return (p: TimingPeriodDto) =>
    t('timing.period', { days: p.first === p.last ? f.dayNear(p.first) : t('timing.periodDays', { first: f.dayShort(p.first), last: f.dayNear(p.last) }), names: p.names.join(', ') })
}

/**
 * Offers started per week: one bar per full week from a zero baseline, in the one series colour. A week with few sites read draws no bar: a shaded,
 * labelled gap. Holiday periods are a band with their words above the weeks they touch. Each week is its own target, with a tooltip on hover and focus.
 * Plain HTML, not the chart library: 26 bars need no more.
 */
function OfferWeeks({ data }: { data: TimingDto }) {
  const { t, f } = useI18n()
  const label = usePeriodLabel()
  const weeks = data.offerWeeks
  const periods = new Map(data.periods.map((p) => [p.first, p]))
  const seen = (x: TimingWeekDto) => (x.seenShare === null ? t('timing.notKnown') : f.pct(Math.round(x.seenShare * 100), 0))
  const note = (x: TimingWeekDto) => [x.gap && t('timing.fewRead'), x.holiday && label(periods.get(x.holiday)!)].filter(Boolean).join('. ')
  const early = data.tooEarlyFrom.offers && (
    <TooEarly day={data.tooEarlyFrom.offers} year history>
      {t('timing.waitOffers')}
    </TooEarly>
  )
  // No full week yet: no plot and no empty table, only the day it begins.
  if (weeks.length === 0)
    return (
      <Card className="space-y-3 p-5 sm:p-6">
        <h3 className="text-lg font-semibold">{t('timing.chart')}</h3>
        <p className="text-sm text-muted">{t('timing.chartNote')}</p>
        {early || <p className="text-sm text-muted">{t('timing.noWeeks')}</p>}
      </Card>
    )
  return (
    <ChartCard
      title={t('timing.chart')}
      note={t('timing.chartNote')}
      table={{
        caption: t('timing.chart'),
        head: [t('timing.col.week'), t('timing.col.starts'), t('timing.col.seen'), t('timing.col.note')],
        rows: weeks.map((x) => ({ key: x.week, cells: [f.dayNear(x.week), f.num(x.starts), seen(x), note(x)] })),
        stack: true,
      }}
      after={weeks.length > PHONE_WEEKS && <span className="sm:hidden">{t('timing.phoneWeeks', { n: PHONE_WEEKS })}</span>}
    >
      <div className="space-y-3">
        {early}
        <Bars weeks={weeks} periods={periods} />
      </div>
    </ChartCard>
  )
}

/** The plot is so tall (12rem), under two rows of 2.75rem for the holiday bands. */
const PLOT = 12
const BAND = 2.75

interface Run {
  first: number
  last: number
  period: TimingPeriodDto
}

/** The runs of weeks of one holiday period, from the week `from` on. */
function runsOf(weeks: TimingWeekDto[], periods: Map<string, TimingPeriodDto>, from: number): Run[] {
  const runs: Run[] = []
  for (let at = from; at < weeks.length; at++) {
    const holiday = weeks[at].holiday
    if (!holiday) continue
    const i = at - from
    const run = runs.at(-1)
    if (run && run.period.first === holiday && run.last === i - 1) run.last = i
    else runs.push({ first: i, last: i, period: periods.get(holiday)! })
  }
  return runs
}

/**
 * The words of each holiday period over its weeks, in two rows taking turns. A label starts at its first week and may run on over the next period; the last one, near the right
 * edge, ends at its last week instead, so nothing is cut that has room.
 */
function Bands({ runs, count, className }: { runs: Run[]; count: number; className: string }) {
  const label = usePeriodLabel()
  const pct = (columns: number) => `${(columns / count) * 100}%`
  return (
    <div aria-hidden="true" className={`pointer-events-none absolute inset-x-0 top-0 ${className}`} style={{ height: `${BAND}rem` }}>
      {runs.map((run, i) => {
        // Two rows of words, taking turns, so each may run on over the next period. The last one, near the right edge, ends at its last week.
        const isRight = (at: number) => at === runs.length - 1 && at > 0 && runs[at].first / count > 0.6
        const right = isRight(i)
        // Two labels of one row that face each other share the space between them by the length of their words.
        const split = (at: number) => {
          const [a, b] = [label(runs[at].period).length, label(runs[at + 2].period).length]
          return runs[at].first + ((runs[at + 2].last + 1 - runs[at].first) * a) / (a + b)
        }
        const end = i + 2 >= runs.length ? count : isRight(i + 2) ? split(i) : runs[i + 2].first
        const room = right ? run.last + 1 - (i >= 2 ? split(i - 2) : 0) : end - run.first
        return (
          <span
            key={run.period.first}
            className={`absolute truncate text-caption text-muted ${right ? 'text-right' : ''} ${i % 2 === 0 ? 'bottom-2' : 'bottom-6'}`}
            style={{ ...(right ? { right: pct(count - 1 - run.last) } : { left: pct(run.first) }), maxWidth: pct(room) }}
          >
            {label(run.period)}
          </span>
        )
      })}
    </div>
  )
}

function Bars({ weeks, periods }: { weeks: TimingWeekDto[]; periods: Map<string, TimingPeriodDto> }) {
  const { t } = useI18n()
  const label = usePeriodLabel()
  const most = Math.max(1, ...weeks.filter((x) => !x.gap).map((x) => x.starts))
  const ticks = niceTicks(0, most, 3)
  const top = ticks.at(-1)!
  // On a phone only the last PHONE_WEEKS are drawn.
  const phoneFirst = Math.max(0, weeks.length - PHONE_WEEKS)
  const y = (tick: number) => `${BAND + (1 - tick / top) * PLOT}rem`
  return (
    <div>
      <div className="relative flex gap-2">
        {/* The scale and its lines: zero at the baseline. */}
        <div aria-hidden="true" className="relative w-8 shrink-0 text-right text-caption text-muted tabular-nums">
          {ticks.map((tick) => (
            <span key={tick} className="absolute right-0 -translate-y-1/2" style={{ top: y(tick) }}>
              {tick}
            </span>
          ))}
        </div>
        <div className="relative min-w-0 flex-1">
          {ticks.slice(1).map((tick) => (
            <span key={tick} aria-hidden="true" className="pointer-events-none absolute inset-x-0 border-t border-line" style={{ top: y(tick) }} />
          ))}
          <Bands runs={runsOf(weeks, periods, 0)} count={weeks.length} className={phoneFirst > 0 ? 'max-sm:hidden' : ''} />
          {phoneFirst > 0 && <Bands runs={runsOf(weeks, periods, phoneFirst)} count={weeks.length - phoneFirst} className="sm:hidden" />}
          <ol aria-label={t('timing.chart')} className="relative flex gap-0.5">
            {weeks.map((x, at) => (
              <Week
                key={x.week}
                week={x}
                top={top}
                holiday={x.holiday ? label(periods.get(x.holiday)!) : null}
                hiddenOnPhone={at < phoneFirst}
                dayShown={(weeks.length - 1 - at) % 4 === 0}
                right={at > weeks.length / 2}
              />
            ))}
          </ol>
        </div>
      </div>
      <div className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-caption text-muted">
        {weeks.some((x) => x.gap) && (
          <span className="flex items-center gap-1.5">
            <span aria-hidden="true" className="inline-block h-3.5 w-2 shrink-0 rounded-xs bg-well ring-1 ring-edge" />
            {t('timing.fewKey')}
          </span>
        )}
        {weeks.some((x) => x.holiday) && (
          <span className="flex items-center gap-1.5">
            <span aria-hidden="true" className="inline-block h-0.5 w-4 shrink-0 bg-edge" />
            {t('timing.holidayKey')}
          </span>
        )}
      </div>
    </div>
  )
}

/** One week: the line of its holiday period, its bar or a labelled gap, and its day under every fourth week from the newest. Its words are its name and its tooltip. */
function Week({ week: x, top, holiday, hiddenOnPhone, dayShown, right }: { week: TimingWeekDto; top: number; holiday: string | null; hiddenOnPhone: boolean; dayShown: boolean; right: boolean }) {
  const { t, f } = useI18n()
  const words = [
    t('timing.bar', { day: f.dayNear(x.week), n: x.starts, count: f.num(x.starts) }),
    x.gap ? t('timing.barGap', { pct: f.pct(Math.round((x.seenShare ?? 0) * 100), 0) }) : x.seenShare !== null && t('timing.barSeen', { pct: f.pct(Math.round(x.seenShare * 100), 0) }),
    holiday && t('timing.barHoliday', { period: holiday }),
  ]
    .filter(Boolean)
    .join(' ')
  return (
    <li className={`group relative min-w-0 flex-1 ${hiddenOnPhone ? 'max-sm:hidden' : ''}`}>
      {/* eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- the keyboard reaches what a pointer sees */}
      <div role="img" tabIndex={0} aria-label={words} className="block rounded-t outline-offset-2">
        <div aria-hidden="true" className="relative" style={{ height: `${BAND}rem` }}>
          {holiday && <span className="absolute inset-x-0 bottom-0.5 border-b-2 border-edge" />}
        </div>
        <div aria-hidden="true" className="flex flex-col justify-end border-b border-edge group-hover:bg-well/60 group-has-[:focus-visible]:bg-well/60" style={{ height: `${PLOT}rem` }}>
          {x.gap ? (
            <span className="flex h-full items-start justify-center overflow-hidden rounded-t bg-well pt-1 ring-1 ring-edge ring-inset">
              <span className="text-caption text-muted [writing-mode:vertical-rl]">{t('timing.fewRead')}</span>
            </span>
          ) : (
            <span className="mx-auto block w-full max-w-6 rounded-t bg-series" style={{ height: `${(x.starts / top) * 100}%`, minHeight: x.starts > 0 ? 2 : 0 }} />
          )}
        </div>
        <div aria-hidden="true" className={`mt-1 flex h-5 text-caption whitespace-nowrap text-muted ${dayShown ? '' : 'invisible'} justify-center`}>
          {f.dayShort(x.week)}
        </div>
      </div>
      <span
        aria-hidden="true"
        className={`pointer-events-none absolute bottom-full z-10 mb-1 hidden w-max max-w-64 rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl group-hover:block group-has-[:focus-visible]:block ${right ? 'right-0' : 'left-0'}`}
      >
        {words}
      </span>
    </li>
  )
}
