import { useId } from 'react'
import { Link } from 'react-router'
import { useGoneBoard } from '../../api/hooks'
import type { DashboardGoneDto, GoneKindDto, GoneShareDto } from '../../api/types'
import { ChartCard } from '../../components/ChartCard'
import { Table } from '../../components/domain'
import { GoneVerdictText, shareText } from '../../components/Gone'
import { useAsOf } from '../../components/Today'
import { EmptyState, FilterRow, Loaded, Section, StatTile, TooEarly } from '../../components/ui'
import { useI18n } from '../../i18n'
import { useFilterParams } from '../../lib/useParams'

const WINDOWS = ['14', '30'] as const
/** At most so many bars: the rest are in the table (docs/PLAN_0.13.md, section 5.1). */
const MOST_BARS = 20
/** Shops a kind's verdict needs (GoneCount.KindShops). */
const KIND_SHOPS = 3
/** Cases and shops a product's verdict needs (GoneCount.ProductCases, ProductShops). */
const PRODUCT_CASES = 5
const PRODUCT_SHOPS = 2

const pick = <T extends string>(value: string, choices: readonly T[], initial: T): T => ((choices as readonly string[]).includes(value) ? (value as T) : initial)

/**
 * Dashboards, Disappeared (docs/PLAN_0.13.md, section 5.1): of the shop offers we saw appear, the share that disappeared within 14 or 30 days, per kind.
 * Only cases the rules can trust are counted, and every number names its cases. Never "sold".
 */
export function GoneView() {
  const { t } = useI18n()
  const { get } = useFilterParams()
  const window = pick(get('window'), WINDOWS, '14')
  const answer = useGoneBoard({ kind: get('kind'), window, shop: get('shop') })
  const data = answer.data
  const kind = get('kind')
  const shop = get('shop')
  // The chosen one stays a choice even when it has no clean item now.
  const kinds = [{ value: '', label: t('gone.allKinds') }, ...(data?.kindChoices ?? []).map((x) => ({ value: x.code, label: x.name }))]
  if (kind && !kinds.some((x) => x.value === kind)) kinds.push({ value: kind, label: data?.kinds.find((x) => x.kind === kind)?.name ?? kind })
  const shops = [{ value: '', label: t('gone.allShops') }, ...(data?.shopChoices ?? []).map((x) => ({ value: x.code, label: x.name }))]
  if (shop && !shops.some((x) => x.value === shop)) shops.push({ value: shop, label: shop })
  return (
    <>
      <FilterRow
        label={t('gone.choices')}
        filters={[
          { key: 'kind', label: t('gone.kind'), initial: '', as: 'select', options: kinds },
          { key: 'window', label: t('gone.window'), initial: '14', options: WINDOWS.map((x) => ({ value: x, label: t('gone.days', { n: x }) })) },
          { key: 'shop', label: t('gone.shop'), initial: '', as: 'select', options: shops },
        ]}
      />
      <Loaded query={answer} rows={4}>
        {(x) => <Gone data={x} />}
      </Loaded>
    </>
  )
}

function Gone({ data }: { data: DashboardGoneDto }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  const leftOut = data.leftOut.reduce((sum, x) => sum + x.count, 0)
  const nothing = data.cases === 0 && data.tooEarlyFrom === null && data.kinds.length === 0 && leftOut === 0
  const notes = (
    <div className="space-y-1 text-sm text-muted">
      {data.keptSince && <p>{t('gone.kept', { day: f.dayShort(data.keptSince) })}</p>}
      <p>{t('gone.period', { day: f.dayShort(data.periodFrom) })}</p>
      <p>
        {t('gone.secondHand', { stopped: f.num(data.secondHand.sitesStopped), all: f.num(data.secondHand.sitesStopped + data.secondHand.sitesRead) })}{' '}
        {data.secondHand.removed === 0 ? t('gone.secondHandNone') : t('gone.secondHandSome', { n: data.secondHand.removed, count: f.num(data.secondHand.removed) })}
      </p>
    </div>
  )
  if (nothing)
    return (
      <div className="space-y-4">
        <EmptyState title={t('gone.emptyTitle')}>
          <p>{t('gone.emptyText')}</p>
        </EmptyState>
        {notes}
      </div>
    )
  return (
    <div className="space-y-8">
      <div className="space-y-4">
        {data.tooEarlyFrom !== null && <TooEarly day={data.tooEarlyFrom}>{t('gone.tooEarlyText')}</TooEarly>}
        <div>
          <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
            <li className="grid">
              <StatTile label={t('gone.tileCases')} value={f.num(data.cases)} age={asOf(data.asOf)} />
            </li>
            <li className="grid">
              <StatTile
                label={t('gone.tileWithin', { n: data.window })}
                value={data.cases === 0 ? t('gone.noneYet') : f.pct(Math.round((data.within / data.cases) * 100), 0)}
                change={data.cases > 0 && <span className="text-sm text-muted">{t('gone.ofCases', { gone: f.num(data.within), cases: f.num(data.cases) })}</span>}
              />
            </li>
            <li className="grid">
              <StatTile
                label={t('gone.tileMedian')}
                value={data.medianDays === null ? t('gone.noneYet') : t('gone.medianValue', { n: data.medianDays, count: f.num(data.medianDays, 1) })}
                change={data.medianDays !== null && <span className="text-sm text-muted">{t('gone.medianOf', { count: f.num(data.within) })}</span>}
              />
            </li>
            <li className="grid">
              <StatTile label={t('gone.tileLeftOut')} value={f.num(leftOut)} change={<span className="text-sm text-muted">{t('gone.leftOutHint')}</span>} />
            </li>
          </ul>
        </div>
      </div>
      {data.kinds.length > 0 && <Kinds data={data} />}
      {data.products.length > 0 && <Products data={data} />}
      <Section title={t('gone.why')}>
        {data.leftOut.length === 0 ? (
          <p className="text-sm text-muted">{t('gone.whyNone')}</p>
        ) : (
          <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
            <Table caption={t('gone.why')} stack head={[t('gone.whyReason'), t('gone.whyCount')]} rows={data.leftOut.map((x) => ({ key: x.reason, cells: [t(`gone.why.${x.reason}`), f.num(x.count)] }))} />
          </div>
        )}
      </Section>
      {notes}
    </div>
  )
}

const shareOf = (x: GoneShareDto | null) => (x === null || x.cases === 0 ? 0 : x.gone / x.cases)

function Kinds({ data }: { data: DashboardGoneDto }) {
  const { t, f } = useI18n()
  const shop = useFilterParams().get('shop')
  const within = (x: GoneKindDto) => (data.window === 30 ? x.within30 : x.within14)
  // A bar only for a kind with enough cases from enough shops; the highest share first, on one zero baseline.
  const drawn = data.kinds.filter((x) => within(x) !== null && x.cohort >= x.needed && x.shops >= KIND_SHOPS)
  const bars = drawn.toSorted((a, b) => shareOf(within(b)) - shareOf(within(a)) || a.name.localeCompare(b.name)).slice(0, MOST_BARS)
  // Thin kinds and kinds past the first bars are told apart: only the first have too few cases or shops.
  const few = data.kinds.length - drawn.length
  const more = drawn.length - bars.length
  // One kind chosen: the table carries its name, not "All kinds".
  const tableTitle = useFilterParams().get('kind') && data.kinds.length === 1 ? data.kinds[0].name : t('gone.table')
  const after = [few > 0 && t('gone.fewKinds', { n: few, count: f.num(few) }), more > 0 && t('gone.moreKinds', { most: MOST_BARS, n: more, count: f.num(more) })].filter(Boolean).join(' ')
  return (
    <>
      <ChartCard
        title={t('gone.chart', { n: data.window })}
        note={t('gone.chartNote', { needed: data.kinds[0]?.needed ?? 20, shops: KIND_SHOPS })}
        table={{
          caption: t('gone.chart', { n: data.window }),
          head: [t('gone.col.kind'), t('gone.col.cases'), t('gone.tileWithin', { n: data.window })],
          rows: bars.map((x) => ({ key: x.kind, cells: [x.name, f.num(x.cohort), shareText(t, f, within(x)!)] })),
          stack: true,
        }}
        after={bars.length > 0 && after}
      >
        {bars.length === 0 ? (
          <p className="text-sm text-muted">{t('gone.noBars')}</p>
        ) : (
          <ol className="space-y-1">
            {bars.map((x) => (
              <li key={x.kind}>
                <Bar kind={x} share={within(x)!} window={data.window} shop={shop} />
              </li>
            ))}
          </ol>
        )}
      </ChartCard>
      <Section title={tableTitle}>
        <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
          <Table
            caption={tableTitle}
            stack
            head={[t('gone.col.kind'), t('gone.col.cases'), t('gone.col.within14'), t('gone.col.within30'), t('gone.col.median'), t('gone.col.back'), t('gone.col.verdict')]}
            rows={data.kinds.map((x) => ({
              key: x.kind,
              cells: [
                // The days its cases were first seen go under its name, so the table fits 1280 px without a sideways scroll.
                <span key="kind" className="block">
                  <span className="block font-medium">{x.name}</span>
                  {x.firstDay !== null && x.lastDay !== null && (
                    <span className="block text-xs whitespace-normal text-muted">{t('gone.firstSeenBetween', { first: f.dayShort(x.firstDay), last: f.dayShort(x.lastDay) })}</span>
                  )}
                </span>,
                f.num(x.cohort),
                x.within14 === null ? t('gone.notYet') : shareText(t, f, x.within14),
                x.within30 === null ? t('gone.notYet') : shareText(t, f, x.within30),
                x.medianDays === null ? '' : f.num(x.medianDays, 1),
                f.num(x.cameBack),
                <GoneVerdictText key="verdict" verdict={x.verdict} count={x.within14?.cases ?? 0} needed={x.needed} shops={KIND_SHOPS} day={x.tooEarlyFrom} />,
              ],
            }))}
          />
        </div>
      </Section>
    </>
  )
}

/** Products of one kind, from the same counts as a product page: which of them disappear fast. 14 days, each shop one case. */
function Products({ data }: { data: DashboardGoneDto }) {
  const { t, f } = useI18n()
  const title = t('gone.productsTitle', { kind: data.kinds[0]?.name ?? '' })
  return (
    <Section title={title} hint={t('gone.productsHint', { needed: PRODUCT_CASES, shops: PRODUCT_SHOPS })}>
      <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
        <Table
          caption={title}
          stack
          head={[t('gone.col.product'), t('gone.col.cases'), t('gone.col.within14'), t('gone.col.median'), t('gone.col.verdict')]}
          rows={data.products.map((x) => ({
            key: String(x.productId),
            cells: [
              <Link key="name" to={`/shops/products/${x.productId}`} className="inline-flex min-h-6 items-center font-medium hover:text-link">
                {x.name}
              </Link>,
              f.num(x.cohort),
              x.within14 === null ? t('gone.notYet') : shareText(t, f, x.within14),
              x.medianDays === null ? '' : f.num(x.medianDays, 1),
              <GoneVerdictText key="verdict" verdict={x.verdict} count={x.cohort} needed={PRODUCT_CASES} shops={PRODUCT_SHOPS} day={x.tooEarlyFrom} />,
            ],
          }))}
        />
      </div>
      {data.productCount > data.products.length && <p className="mt-2 text-sm text-muted">{t('gone.productsMore', { shown: f.num(data.products.length), count: f.num(data.productCount) })}</p>}
    </Section>
  )
}

/**
 * One bar from the zero line, its length the share on a 0 to 100% scale, in the one series colour (one measure, DESIGN.md Charts). Its words "38% ·
 * 9 of 24" follow its end in ink. It opens its kind alone. The tooltip is also its description, so focus says what a pointer sees.
 */
function Bar({ kind, share, window, shop }: { kind: GoneKindDto; share: GoneShareDto; window: number; shop: string }) {
  const { t, f } = useI18n()
  const tip = useId()
  const part = shareOf(share)
  return (
    <div className="group relative">
      <Link to={`/dashboards/gone?kind=${encodeURIComponent(kind.kind)}${window === 30 ? '&window=30' : ''}${shop ? `&shop=${encodeURIComponent(shop)}` : ''}`} aria-describedby={tip} className="block rounded-lg px-2 py-1.5 hover:bg-well focus-visible:bg-well">
        <span className="block truncate text-sm font-medium">{kind.name}</span>
        <span className="mt-1 flex items-center gap-2">
          <span aria-hidden="true" className="block h-3 min-w-0.5 shrink-0 rounded-r-sm bg-series" style={{ width: `calc(${Math.max(part, 0.005)} * (100% - 9rem))` }} />
          <span className="text-sm whitespace-nowrap tabular-nums">{t('gone.barLabel', { pct: f.pct(Math.round(part * 100), 0), gone: f.num(share.gone), cases: f.num(share.cases) })}</span>
        </span>
      </Link>
      <span
        id={tip}
        role="tooltip"
        className="pointer-events-none absolute top-full left-2 z-10 mt-1 hidden w-max max-w-72 rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl group-hover:block group-has-[a:focus-visible]:block"
      >
        {t('gone.barTip', {
          n: window,
          gone: f.num(share.gone),
          cases: f.num(share.cases),
          shops: f.num(kind.shops),
          first: kind.firstDay ? f.dayShort(kind.firstDay) : '',
          last: kind.lastDay ? f.dayShort(kind.lastDay) : '',
        })}
      </span>
    </div>
  )
}
