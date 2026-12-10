import { useId } from 'react'
import { Link } from 'react-router'
import { useChangeKinds, useDashboardChanges } from '../../api/hooks'
import type { ChangeRowDto, DashboardChangesDto } from '../../api/types'
import { ChartCard } from '../../components/ChartCard'
import { Age, Change, Pager, Table } from '../../components/domain'
import { Switch } from '../../components/forms'
import { Arrow, isLate, useAsOf } from '../../components/Today'
import { EmptyState, FilterRow, Loaded, Notice, Section, StatTile, Tag, TooEarly } from '../../components/ui'
import { useI18n } from '../../i18n'
import { today, type Format } from '../../lib/format'
import { useFilterParams } from '../../lib/useParams'

/** The periods of Biggest changes; 7 days at first (docs/PLAN_0.12.md, section 9.1). */
const PERIODS = ['1', '7', '30', '90'] as const
const PAGE = 20

/** The words at the end of a bar, and in its table: "−20% · −40 ₾". */
const barLabel = (f: Format, x: ChangeRowDto) => `${f.changePct(x.changePct)} · ${f.signedPrice(x.changeGel)}`

const pick = <T extends string>(value: string, choices: readonly T[], initial: T): T => ((choices as readonly string[]).includes(value) ? (value as T) : initial)

/**
 * Dashboards, Biggest changes (docs/PLAN_0.12.md, section 9.1): the net change of each item in the period, as the job Changes found it. Shop offers
 * starting or ending, and changes to check first, are hidden until asked for and counted apart.
 */
export function ChangesView() {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const days = pick(get('days'), PERIODS, '7')
  const kind = get('kind')
  const query = {
    days,
    kind,
    direction: pick(get('direction'), ['all', 'down', 'up'], 'all'),
    order: pick(get('order'), ['pct', 'gel'], 'pct'),
    checkFirst: get('checkFirst') === 'true',
    offers: get('offers') === 'true',
    page: Math.max(1, Number(get('page')) || 1),
  }
  const answer = useDashboardChanges(query)
  const kinds = useChangeKinds(days).data ?? []
  const totals = answer.data?.totals
  // Only kinds with a price change: one with shop offers alone would open an empty view. The chosen kind stays a choice even when it has no change.
  const kindOptions = [
    { value: '', label: t('changes.allKinds') },
    ...kinds.filter((x) => x.changes > 0 || x.code === kind).map((x) => ({ value: x.code, label: t('changes.kindCount', { name: x.name, count: f.num(x.changes) }) })),
    ...(kind && !kinds.some((x) => x.code === kind) ? [{ value: kind, label: t('changes.kindCount', { name: answer.data?.rows[0]?.kindName ?? kind, count: '0' }) }] : []),
  ]
  return (
    <>
      <div className="space-y-4">
        <FilterRow
          label={t('changes.choices')}
          filters={[
            { key: 'days', label: t('changes.period'), initial: '7', options: PERIODS.map((x) => ({ value: x, label: x === '1' ? t('changes.day') : t('changes.days', { n: x }) })) },
            { key: 'kind', label: t('changes.kind'), initial: '', as: 'select', options: kindOptions },
            { key: 'direction', label: t('changes.direction'), initial: 'all', options: [{ value: 'all', label: t('changes.all') }, { value: 'down', label: t('changes.drops') }, { value: 'up', label: t('changes.rises') }] },
            { key: 'order', label: t('changes.order'), initial: 'pct', options: [{ value: 'pct', label: t('changes.byPct') }, { value: 'gel', label: t('changes.byGel') }] },
          ]}
        />
        <div className="flex flex-wrap gap-x-6 gap-y-2">
          <Switch showLabel checked={query.checkFirst} onChange={(on) => set({ checkFirst: on ? 'true' : '' })} label={t('changes.alsoCheckFirst', { count: f.num(totals?.checkFirst ?? 0) })} />
          <Switch showLabel checked={query.offers} onChange={(on) => set({ offers: on ? 'true' : '' })} label={t('changes.alsoOffers', { count: f.num(totals?.offers ?? 0) })} />
        </div>
      </div>
      <Loaded query={answer} rows={4}>
        {(data) => <Changes data={data} direction={query.direction} showsOffers={query.offers} byGel={query.order === 'gel'} onPage={(page) => set({ page: String(page) })} />}
      </Loaded>
    </>
  )
}

function Changes({ data, direction, showsOffers, byGel, onPage }: { data: DashboardChangesDto; direction: 'all' | 'down' | 'up'; showsOffers: boolean; byGel: boolean; onPage: (page: number) => void }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  const { totals } = data
  const history = data.historySince === null ? 0 : Math.round((Date.parse(today()) - Date.parse(data.historySince)) / 86_400_000) + 1
  const notices = (
    <>
      {data.fullFrom !== null && data.historySince !== null && (
        <TooEarly day={data.fullFrom}>{t('changes.history', { n: history, count: f.num(history), day: f.dayShort(data.historySince) })}</TooEarly>
      )}
      {data.asOf !== null && isLate(data.asOf) && (
        <Notice tone="warn" title={t('changes.late', { time: f.time(Date.parse(data.asOf)) })}>
          {t('changes.lateText')}
        </Notice>
      )}
    </>
  )
  if (data.asOf === null || totals.changes === 0)
    return (
      <div className="space-y-4">
        {notices}
        {data.asOf === null ? (
          <EmptyState title={t('changes.notYet')}>
            <p>{t('changes.notYetText')}</p>
          </EmptyState>
        ) : (
          <EmptyState title={t('changes.none')}>
            <p>{t('changes.noneText')}</p>
            {!showsOffers && totals.offers > 0 && <p className="mt-1">{t('changes.noneOffers')}</p>}
          </EmptyState>
        )}
        {data.asOf !== null && <p className="text-caption text-muted">{asOf(data.asOf)}</p>}
      </div>
    )
  return (
    <div className="space-y-8">
      <div className="space-y-4">
        {notices}
        <div>
          <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
            <li className="grid">
              <StatTile
                label={t('changes.tileChanges')}
                value={f.num(totals.changes)}
                change={!showsOffers && totals.offers > 0 && <span className="text-sm text-muted">{t('changes.offersApart', { n: totals.offers, count: f.num(totals.offers) })}</span>}
              />
            </li>
            <li className="grid">
              <StatTile label={t('changes.tileDrops')} value={<Arrow down>{f.num(totals.down)}</Arrow>} />
            </li>
            <li className="grid">
              <StatTile label={t('changes.tileRises')} value={<Arrow down={false}>{f.num(totals.up)}</Arrow>} />
            </li>
            <li className="grid">
              <StatTile label={t('changes.tileMiddle')} value={totals.medianPct === null ? t('changes.middleNone') : f.changePct(totals.medianPct)} />
            </li>
          </ul>
          <p className="mt-2 text-caption text-muted">{asOf(data.asOf)}</p>
          {/* The tiles and the chart count both ways whatever the direction (docs/PLAN_0.12.md, section 17): say so, or Drops would seem not to work. */}
          {direction !== 'all' && <p className="mt-1 text-caption text-muted">{t(direction === 'down' ? 'changes.onlyDrops' : 'changes.onlyRises')}</p>}
        </div>
        <p className="max-w-[75ch] text-sm text-muted">
          {t('changes.lead')} {t('changes.checkFirstNote')}
        </p>
      </div>
      <ChartCard
        title={t('changes.chart')}
        note={`${t('changes.chartNote')} ${t(byGel ? 'changes.chartGel' : 'changes.chartPct')}`}
        table={{
          caption: t('changes.chartTable'),
          head: [t('changes.product'), t('changes.shop'), t('changes.change')],
          rows: [...data.drops, ...data.rises].map((x) => ({ key: String(x.itemId), cells: [x.name, x.shopName, barLabel(f, x)] })),
          stack: true,
        }}
      >
        <ChangeBars drops={data.drops} rises={data.rises} byGel={byGel} />
      </ChartCard>
      <Section title={t('changes.table')}>
        <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
          <Table
            caption={t('changes.table')}
            stack
            head={[t('changes.product'), t('changes.shop'), t('changes.was'), t('changes.now'), t('changes.change'), t('changes.when')]}
            rows={data.rows.map((x) => ({
              key: String(x.itemId),
              cells: [
                <span key="product" className="block max-w-72 whitespace-normal">
                  <Link to={`/dashboards/prices?product=${x.productId}`} className="font-medium hover:underline">
                    {x.name}
                  </Link>
                  <span className="block text-caption text-muted">{x.kindName}</span>
                </span>,
                x.shopName,
                <span key="was">
                  {f.price(x.was)}
                  <span className="block text-caption text-muted">{t('changes.wasSeen', { day: f.dayShort(x.wasLastDay) })}</span>
                </span>,
                <span key="now">
                  {f.price(x.now)}
                  <span className="block text-caption">
                    <Age day={today(Date.parse(x.nowSeenAt))} at={x.nowSeenAt} icon={false} />
                  </span>
                </span>,
                <span key="change" className="block whitespace-normal">
                  <Change gel={x.changeGel} pct={x.changePct} />
                  <Flags row={x} />
                </span>,
                <span key="when" className="block whitespace-normal">
                  {t('changes.between', { first: f.dayShort(x.wasLastDay), last: f.dayShort(x.nowFirstDay) })}
                  {x.count > 1 && <span className="block text-caption text-muted">{t('changes.count', { count: f.num(x.count) })}</span>}
                </span>,
              ],
            }))}
          />
        </div>
        <Pager page={data.page} pageSize={PAGE} total={data.pages * PAGE} onPage={onPage} />
        {totals.notCurrent > 0 && <p className="mt-3 text-sm text-muted">{t('changes.notCurrent', { count: f.num(totals.notCurrent) })}</p>}
      </Section>
    </div>
  )
}

function Flags({ row }: { row: ChangeRowDto }) {
  const { t } = useI18n()
  if (!row.offerStarted && !row.offerEnded && !row.checkFirst) return null
  return (
    <span className="mt-1 flex flex-col gap-0.5">
      {row.offerStarted && <Tag icon="info">{t('changes.offerStarted')}</Tag>}
      {row.offerEnded && <Tag icon="info">{t('changes.offerEnded')}</Tag>}
      {row.checkFirst && <Tag tone="warn">{t('shopVerdict.checkFirst')}</Tag>}
    </span>
  )
}

/**
 * Ranked bars on one zero line (DESIGN.md, Charts): drops to the left in `down` with ▼, rises to the right in `up` with ▲, one scale for both. On a
 * phone the two lists stack, each bar growing from the left. Each bar is a link to the product; its tooltip is also its description, so focus says
 * what a pointer sees. The tooltip stands beside the link, not in it, so a screen reader hears it once.
 */
function ChangeBars({ drops, rises, byGel }: { drops: ChangeRowDto[]; rises: ChangeRowDto[]; byGel: boolean }) {
  const { t } = useI18n()
  const size = (x: ChangeRowDto) => Math.abs(byGel ? x.changeGel : x.changePct)
  const most = Math.max(...[...drops, ...rises].map(size), 0) || 1
  return (
    <div className="grid gap-6 lg:grid-cols-2 lg:gap-0">
      <BarList title={t('changes.drops')} rows={drops} share={(x) => size(x) / most} down empty={t('changes.noDrops')} />
      <BarList title={t('changes.rises')} rows={rises} share={(x) => size(x) / most} down={false} empty={t('changes.noRises')} />
    </div>
  )
}

function BarList({ title, rows, share, down, empty }: { title: string; rows: ChangeRowDto[]; share: (x: ChangeRowDto) => number; down: boolean; empty: string }) {
  const id = useId()
  // On a wide screen the drops face the zero line from the left, the rises from the right; the line is the border between the two lists.
  const side = down ? 'lg:border-r lg:border-edge lg:pr-4' : 'lg:pl-4'
  return (
    <section aria-labelledby={id} className={`min-w-0 ${side}`}>
      <h4 id={id} className={`mb-2 text-sm font-medium text-muted ${down ? 'lg:text-right' : ''}`}>
        {title}
      </h4>
      {rows.length === 0 ? (
        <p className={`text-sm text-muted ${down ? 'lg:text-right' : ''}`}>{empty}</p>
      ) : (
        <ol className="space-y-1">
          {rows.map((x) => (
            <li key={x.itemId}>
              <Bar row={x} share={share(x)} down={down} />
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}

function Bar({ row, share, down }: { row: ChangeRowDto; share: number; down: boolean }) {
  const { t, f } = useI18n()
  const tip = useId()
  const label = barLabel(f, row)
  return (
    <div className="group relative">
      <Link to={`/dashboards/prices?product=${row.productId}`} aria-describedby={tip} className="block rounded-lg px-2 py-1.5 hover:bg-well focus-visible:bg-well">
        <span className={`flex items-baseline gap-2 text-sm ${down ? 'lg:flex-row-reverse lg:text-right' : ''}`}>
          <span className="min-w-0 truncate font-medium">{row.name}</span>
          <span className="shrink-0 text-caption text-muted">{row.shopName}</span>
        </span>
        {/* The bar starts at the zero line and its label follows its end; the room of the label is kept, so the longest bar still fits. The label wears
            ink, the arrow the direction colour. */}
        <span className={`mt-1 flex items-center gap-2 ${down ? 'lg:flex-row-reverse' : ''}`}>
          <span
            aria-hidden="true"
            className={`block h-3 min-w-0.5 shrink-0 ${down ? 'bg-down max-lg:rounded-r-sm lg:rounded-l-sm' : 'bg-up rounded-r-sm'}`}
            style={{ width: `calc(${Math.max(share, 0.01)} * (100% - 10rem))` }}
          />
          <span className="text-sm tabular-nums whitespace-nowrap">
            <Arrow down={down}>{label}</Arrow>
          </span>
        </span>
      </Link>
      <span
        id={tip}
        role="tooltip"
        className="pointer-events-none absolute top-full left-2 z-10 mt-1 hidden w-max max-w-72 rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl group-hover:block group-has-[a:focus-visible]:block"
      >
        <span className="block">
          {t('changes.tip', { was: f.price(row.was), wasDay: f.dayShort(row.wasLastDay), now: f.price(row.now), nowDay: f.dayShort(row.nowFirstDay) })}
        </span>
        <span className="block text-muted">{t('changes.between', { first: f.dayShort(row.wasLastDay), last: f.dayShort(row.nowFirstDay) })}</span>
        <span className="block">
          <Age day={today(Date.parse(row.nowSeenAt))} at={row.nowSeenAt} icon={false} />
        </span>
      </span>
    </div>
  )
}
