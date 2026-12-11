import { Link } from 'react-router'
import { useMoneyBoard } from '../../api/hooks'
import type { DashboardMoneyDto, MoneyHoldingDto } from '../../api/types'
import { ChartCard } from '../../components/ChartCard'
import { Icon } from '../../components/icons'
import { LazyChart } from '../../components/LazyChart'
import { ButtonLink, EmptyState, FilterRow, linkClass, Loaded, Notice, RowList, Section, StatTile, Tag } from '../../components/ui'
import { useI18n } from '../../i18n'
import { useFilterParams } from '../../lib/useParams'

const PERIODS = ['30', '90', 'all'] as const
/** A part of the tall bar narrower than this prints no amount: it would not fit. Its amount stays in the tooltip and the table. */
const LABEL_FROM = 0.14

/**
 * Dashboards, My money (docs/PLAN_0.12.md, section 10): what is tied up, the result of sales and what is waiting, against the money given to Spend my
 * budget. That money is a choice of the budget page, not cash, and every tile says so. Facts, never advice.
 */
export function MoneyView() {
  const { t } = useI18n()
  const { get } = useFilterParams()
  const days = (PERIODS as readonly string[]).includes(get('days')) ? get('days') : 'all'
  const answer = useMoneyBoard(days)
  return (
    <>
      <FilterRow
        label={t('myMoney.choices')}
        filters={[{ key: 'days', label: t('myMoney.period'), initial: 'all', options: PERIODS.map((x) => ({ value: x, label: x === 'all' ? t('myMoney.all') : t('myMoney.days', { n: x }) })) }]}
      />
      <Loaded query={answer} rows={4}>
        {(data) => <Money data={data} />}
      </Loaded>
    </>
  )
}

function Money({ data }: { data: DashboardMoneyDto }) {
  const { t, f } = useI18n()
  if (data.days === null && data.open === 0 && data.plans === 0 && data.piecesSold === 0)
    return (
      <EmptyState
        title={t('myMoney.empty')}
        action={
          <>
            <ButtonLink kind="primary" to="/resell/budget">
              {t('budget.title')}
            </ButtonLink>
            <ButtonLink to="/resell/purchases">{t('nav.flips')}</ButtonLink>
          </>
        }
      >
        {t('myMoney.emptyText')}
      </EmptyState>
    )
  const over = data.restOfChoice < 0
  const sold = data.piecesSold > 0
  return (
    <div className="space-y-8">
      <div>
        <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <li className="grid">
            <StatTile label={t('myMoney.tiedUp')} value={f.gel(data.tiedUp)} change={<span className="text-sm">{t('myMoney.tiedUpIn', { n: data.open, pieces: data.piecesHeld })}</span>} />
          </li>
          <li className="grid">
            <StatTile
              label={t('myMoney.result')}
              value={sold ? f.signedPrice(data.result) : t('myMoney.noSale')}
              change={
                <span className="text-sm">
                  {data.from === null ? t('myMoney.resultAll') : t('myMoney.resultDays', { day: f.dayShort(data.from) })}.{' '}
                  {sold && t(data.costsSet ? 'myMoney.afterCosts' : 'myMoney.beforeCosts')}
                </span>
              }
            />
          </li>
          <li className="grid">
            <StatTile
              label={t('myMoney.waiting')}
              value={data.waiting === null ? t('myMoney.noHoped') : f.signedPrice(data.waiting)}
              change={
                <span className="text-sm">
                  {data.waiting !== null && t('myMoney.waitingNote')} {data.noHopedPrice > 0 && t('myMoney.noHopedCount', { n: data.noHopedPrice })}
                </span>
              }
            />
          </li>
          <li className="grid">
            {/* Money that came in and went out; the rest of the budget choice is no money, so it is a line below, never a tile (task test of 0.12). */}
            <StatTile
              label={t('myMoney.sold')}
              to="/resell/books"
              value={f.gel(data.soldFor)}
              change={
                <span className="text-sm">
                  {t('myMoney.soldPieces', { n: data.piecesSold })} {t('myMoney.bought', { n: data.piecesBought, amount: f.gel(data.boughtFor) })}
                </span>
              }
            />
          </li>
        </ul>
        {data.given > 0 && (
          <p className="mt-2 text-sm text-muted">
            {over ? (
              <>
                <span>{t('myMoney.over', { amount: f.gel(-data.restOfChoice) })}</span>. {t('myMoney.notCash')}
              </>
            ) : (
              t('myMoney.restLine', { rest: f.gel(data.restOfChoice), given: f.gel(data.given) })
            )}
          </p>
        )}
        {sold && !data.costsSet && (
          <p className="mt-2 text-sm">
            <Link to="/resell/costs" className={linkClass}>
              {t('myMoney.setCosts')}
            </Link>
          </p>
        )}
        <p className="mt-2 text-sm">
          <Link to="/resell/books" className={`inline-flex min-h-6 items-center ${linkClass}`}>
            {t('money.books')}
          </Link>
        </p>
      </div>
      <BudgetBar data={data} />
      <ResultLine data={data} />
      <Holdings holdings={data.holdings} />
    </div>
  )
}

/** The budget choice in 2 parts that add up to it: tied up, and the rest (DESIGN.md, Charts: a split of money). Plans are a line of their own. */
function BudgetBar({ data }: { data: DashboardMoneyDto }) {
  const { t, f } = useI18n()
  const over = data.restOfChoice < 0
  const parts = [
    { key: 'tied', name: t('myMoney.tiedUp'), amount: data.tiedUp, to: '/resell/purchases', fill: 'bg-series', ink: 'light-dark(#ffffff, #1c1c1e)', swatch: 'bg-series' },
    { key: 'rest', name: t('myMoney.rest'), amount: data.restOfChoice, to: '/resell/budget', fill: 'bg-flat', ink: 'var(--color-ink)', swatch: 'bg-flat' },
  ]
  const share = (amount: number) => (data.given > 0 ? amount / data.given : 0)
  // In tenths of a percent; the rest is what the tied-up share leaves, so the 2 shares add up to 100%.
  const tiedTenths = Math.round(share(data.tiedUp) * 1000)
  const shareText = (key: string) => `${((key === 'tied' ? tiedTenths : 1000 - tiedTenths) / 10).toFixed(1)}%`
  const said = (x: (typeof parts)[number]) => t('myMoney.part', { name: x.name, amount: f.gel(x.amount), share: shareText(x.key) })
  const planned = data.plans > 0 && <p className="mt-3 text-sm">{t('myMoney.planned', { amount: f.gel(data.inPlans), n: data.plans })}</p>
  const change = (
    <Link to="/resell/budget" className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
      {t('myMoney.change')}
    </Link>
  )
  if (over || data.given <= 0)
    return (
      <div className="space-y-3">
        <Notice title={t('myMoney.noBar')}>
          {t('myMoney.overText', { tiedUp: f.gel(data.tiedUp), given: f.gel(data.given) })}
        </Notice>
        {planned}
        {change}
      </div>
    )
  const shown = parts.filter((x) => x.amount > 0)
  return (
    <ChartCard
      title={t('myMoney.barTitle', { given: f.gel(data.given) })}
      note={t('myMoney.barNote')}
      table={{
        caption: t('myMoney.barTitle', { given: f.gel(data.given) }),
        head: [t('myMoney.partName'), t('myMoney.amount'), t('myMoney.share')],
        stack: true,
        rows: parts.map((x) => ({ key: x.key, cells: [x.name, f.gel(x.amount), shareText(x.key)] })),
      }}
      after={
        <>
          {planned}
          <p className="mt-1">{change}</p>
        </>
      }
    >
      {/* A tall bar: 28 px, 4 px corners, 2 px between parts, each part's amount inside at its leading edge (dataviz, Segmented bar). Each part opens
          the page behind it, so it takes focus, and focus shows its tooltip. */}
      <div role="group" aria-label={t('myMoney.barName', { given: f.gel(data.given), parts: parts.map(said).join('; ') })} className="flex h-7 gap-0.5">
        {shown.map((x, i) => (
          <Link
            key={x.key}
            to={x.to}
            aria-label={said(x)}
            className={`group relative flex min-w-1 items-center rounded px-2 text-caption font-medium tabular-nums ${x.fill}`}
            style={{ flexGrow: x.amount, flexBasis: 0, color: x.ink }}
          >
            {/* White on the light blue, near-black on the dark-mode blue: both over 4.5:1. */}
            {share(x.amount) >= LABEL_FROM && <span aria-hidden="true">{f.gel(x.amount)}</span>}
            <span
              role="tooltip"
              style={{ color: 'var(--color-ink)' }}
              className={`pointer-events-none absolute bottom-full ${i === shown.length - 1 && i > 0 ? 'right-0' : 'left-0'} z-10 mb-2 hidden w-max max-w-64 rounded-xl border border-line bg-surface px-3 py-2 text-sm font-normal shadow-xl group-hover:block group-focus-visible:block`}
            >
              {said(x)}
            </span>
          </Link>
        ))}
      </div>
      <ul aria-label={t('chart.legend')} className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-muted">
        {parts.map((x) => (
          <li key={x.key} className="flex items-center gap-2">
            <span aria-hidden="true" className={`size-3 rounded-sm ${x.swatch}`} />
            {x.name}
          </li>
        ))}
      </ul>
    </ChartCard>
  )
}

const timeOf = (day: string) => Date.parse(`${day}T00:00:00Z`)

/** The result of sales added up day by day, from the first sale of the period: a step line, because it holds until the next sale. */
function ResultLine({ data }: { data: DashboardMoneyDto }) {
  const { t, f } = useI18n()
  const title = t('myMoney.lineTitle')
  return (
    <section aria-labelledby="money-line" className="rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <h3 id="money-line" className="text-lg font-semibold">
        {title}
      </h3>
      <p className="mt-0.5 mb-4 max-w-[65ch] text-sm text-muted">
        {t('myMoney.lineNote')} {data.points.length > 0 && t(data.costsSet ? 'myMoney.afterCosts' : 'myMoney.beforeCosts')}
      </p>
      {data.points.length === 0 ? (
        <p className="text-muted">{t('myMoney.noSales')}</p>
      ) : (
        <LazyChart
          title={title}
          points={data.points.map((x) => ({ time: timeOf(x.day), value: x.total }))}
          format={f.signedPrice}
          valueLabel={t('myMoney.lineValue')}
          stepped
          daily
          reference={{ value: 0, label: t('myMoney.even') }}
          single={() => t('myMoney.oneSale', { total: f.signedPrice(data.points[0].total), day: f.dayShort(data.points[0].day) })}
        />
      )}
    </section>
  )
}

function Holdings({ holdings }: { holdings: MoneyHoldingDto[] }) {
  const { t } = useI18n()
  if (holdings.length === 0) return null
  return (
    <Section title={t('myMoney.holdings')} hint={t('myMoney.holdingsHint')}>
      <RowList>
        {holdings.map((x) => (
          <Holding key={x.flipId} holding={x} />
        ))}
      </RowList>
    </Section>
  )
}

/** One purchase with pieces left: what it ties up, the days left to the sell-by day as a meter, and its facts as tags with icon and words. */
function Holding({ holding: x }: { holding: MoneyHoldingDto }) {
  const { t, f } = useI18n()
  const past = x.daysLeft !== null && x.daysLeft < 0
  // Of the days from the purchase to the day he gave, the part that has gone.
  const gone = x.daysLeft === null ? null : past ? 1 : x.daysHeld + x.daysLeft === 0 ? 1 : x.daysHeld / (x.daysHeld + x.daysLeft)
  const days =
    x.sellBy === null || x.daysLeft === null
      ? t('myMoney.noDay')
      : past
        ? t('myMoney.pastBy', { day: f.dayShort(x.sellBy), n: -x.daysLeft })
        : x.daysLeft === 0
          ? t('myMoney.today')
          : t('myMoney.daysLeft', { n: x.daysLeft, day: f.dayShort(x.sellBy) })
  return (
    <li className="px-5 py-4">
      <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
        <Link to={`/resell/purchases#flip-${x.flipId}`} className={`min-w-0 font-medium [overflow-wrap:anywhere] ${linkClass}`}>
          {x.name}
        </Link>
        <span className="font-semibold tabular-nums">{f.gel(x.tiedUpLeft)}</span>
      </div>
      <p className="mt-0.5 text-sm text-muted">
        {t('myMoney.left', { n: x.piecesLeft })} · {t('myMoney.held', { n: x.daysHeld })}
      </p>
      <div className="mt-2 flex items-center gap-3">
        {gone !== null && (
          // A meter: the track is a lighter step of the same blue (dataviz, Meter). Its words are beside it.
          <div aria-hidden="true" className="h-2 w-28 shrink-0 overflow-hidden rounded-full bg-series/20 sm:w-40">
            <div className="h-full rounded-full bg-series" style={{ width: `${Math.round(gone * 100)}%` }} />
          </div>
        )}
        <span className="text-sm">{days}</span>
      </div>
      <ul className="mt-2 flex flex-wrap gap-x-4 gap-y-1">
        {past && (
          <li>
            <Tag tone="warn">{t('myMoney.past')}</Tag>
          </li>
        )}
        {x.belowBreakEven && (
          <li>
            <Tag tone="warn">{t('myMoney.below')}</Tag>
          </li>
        )}
        {x.to !== null && (
          <li>
            <Direction holding={x} />
          </li>
        )}
      </ul>
    </li>
  )
}

/** Only with a shop price to follow (as My purchases). The direction of the cheapest shop price wears the direction colour, never good or bad (DESIGN.md, The Direction Is Not a Verdict Rule). */
function Direction({ holding: x }: { holding: MoneyHoldingDto }) {
  const { t, f } = useI18n()
  if (x.direction === 'tooEarly')
    return (
      <span className="inline-flex items-center gap-1 text-sm font-medium text-muted">
        <Icon name="clock" className="size-4" />
        {x.judgeOn === null ? t('myMoney.tooEarlyNoDay') : t('myMoney.tooEarly', { day: f.dayShort(x.judgeOn) })}
      </span>
    )
  if (x.from === null || x.to === null) return null
  const glyph = x.direction === 'falling' ? '▼' : x.direction === 'rising' ? '▲' : '–'
  const colour = x.direction === 'falling' ? 'text-down' : x.direction === 'rising' ? 'text-up' : 'text-muted'
  return (
    <span className="inline-flex items-center gap-1 text-sm font-medium">
      <span aria-hidden="true" className={colour}>
        {glyph}
      </span>
      {t(x.direction === 'falling' ? 'myMoney.falling' : x.direction === 'rising' ? 'myMoney.rising' : 'myMoney.steady', { from: f.gel(x.from), to: f.gel(x.to) })}
    </span>
  )
}
