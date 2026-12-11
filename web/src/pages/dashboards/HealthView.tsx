import { useHealthBoard, useSources } from '../../api/hooks'
import type { DashboardHealthDto } from '../../api/types'
import { AbroadHealthTable, SiteHealthTable } from '../../components/DataHealth'
import { Table } from '../../components/domain'
import { HEALTH_PAGE, HealthMap } from '../../components/HealthMap'
import { LazyChart } from '../../components/LazyChart'
import { UsShopsHealth } from '../../components/UsShops'
import { Card, EmptyState, FilterRow, Loaded, Section, StatTile, TooEarly } from '../../components/ui'
import { useI18n } from '../../i18n'
import { today } from '../../lib/format'
import { useFilterParams } from '../../lib/useParams'

const PERIODS = ['14', '30', '90'] as const
/** The choices of 0.11 stay, so old links keep their filter. "needsYou" is a choice only while it is open (docs/PLAN_0.12.md, section 11). */
const SHOWS = ['all', 'needsFix', 'toDecide', 'needsYou', 'errors', 'stopped', 'slow'] as const
const DAY = 86_400_000

const pick = <T extends string>(value: string, choices: readonly T[], initial: T): T => ((choices as readonly string[]).includes(value) ? (value as T) : initial)
const addDays = (day: string, days: number) => new Date(Date.parse(`${day}T00:00:00Z`) + days * DAY).toISOString().slice(0, 10)
const timeOf = (day: string) => Date.parse(`${day}T00:00:00Z`)

/**
 * Dashboards, Data health (docs/PLAN_0.12.md, section 11): how much of the goods the app saw in 7 days, day by day, weighted by goods; each site day by
 * day with its one action; then the health table of each site as it was under Settings, Sites. The USA: counts only.
 */
export function HealthView() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const market = get('market') === 'US' ? 'US' : 'GE'
  const days = pick(get('days'), PERIODS, '14')
  const show = pick(get('show'), SHOWS, 'all')
  const page = Math.max(1, Number(get('page')) || 1)
  const answer = useHealthBoard({ days: days === '14' ? undefined : days, market: market === 'GE' ? undefined : market, show: show === 'all' ? undefined : show, page: page === 1 ? undefined : page })
  const counts = answer.data?.counts
  return (
    <>
      <FilterRow
        label={t('health.choices')}
        filters={[
          { key: 'market', label: t('dash.market'), initial: 'GE', as: 'select', options: [{ value: 'GE', label: t('dash.market.GE') }, { value: 'US', label: t('dash.market.US') }] },
          { key: 'days', label: t('health.period'), initial: '14', options: PERIODS.map((x) => ({ value: x, label: t('health.days', { n: x }) })) },
          ...(market === 'GE'
            ? [
                {
                  key: 'show',
                  label: t('siteHealth.filter'),
                  initial: 'all',
                  as: 'select' as const,
                  options: SHOWS.filter((x) => x !== 'needsYou' || show === 'needsYou').map((x) => ({
                    value: x,
                    label: t(`siteHealth.filter.${x}`, { n: counts ? (x === 'all' ? counts.all : counts[x]) : '…' }),
                  })),
                },
              ]
            : []),
        ]}
      />
      <Loaded query={answer} rows={6}>
        {(data) => (market === 'GE' ? <Georgia data={data} onPage={(next) => set({ page: String(next) })} /> : <Usa data={data} />)}
      </Loaded>
    </>
  )
}

/** "as of 9 Dec, 06:00": the time the rows of that day were written. */
function useRowAge() {
  const { t, f } = useI18n()
  return (day: string | null, at: string | null) => (day && at ? t('health.asOf', { day: f.dayShort(day), time: f.time(Date.parse(at)) }) : undefined)
}

/** Before the first row, or while the rows are fewer than the days chosen: the day the view is full. */
function Early({ data }: { data: DashboardHealthDto }) {
  const { t, f } = useI18n()
  if (data.firstDay === null)
    return <EmptyState title={t('health.none')}>{t('health.noneText')}</EmptyState>
  if (data.firstDay <= data.from) return null
  return <TooEarly day={addDays(data.firstDay, data.period - 1)}>{t('health.early', { first: f.dayShort(data.firstDay) })}</TooEarly>
}

function Georgia({ data, onPage }: { data: DashboardHealthDto; onPage: (page: number) => void }) {
  const { t, f } = useI18n()
  const age = useRowAge()
  const now = data.now
  const usualKnown = data.usualFrom !== null && today() >= data.usualFrom
  const shown = data.days.filter((d) => data.firstDay !== null && d.day >= data.firstDay)
  // A tile keeps the days chosen; 14 is the start, so its link stays short.
  const keepDays = data.period === 14 ? '' : `days=${data.period}&`
  return (
    <div className="space-y-8">
      <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <li className="grid">
          <StatTile
            label={t('health.seen')}
            value={now.sharePct === null ? '–' : f.pct(now.sharePct, now.sharePct < 1 ? 1 : 0)}
            change={<span className="text-sm">{now.sharePct === null ? t('health.noDay') : t('health.seenNote')}</span>}
            age={age(now.day, now.at)}
          />
        </li>
        <li className="grid">
          <StatTile
            label={t('health.needFix')}
            value={f.num(now.needFix)}
            change={<span className="text-sm">{now.needFix === 0 ? t('health.allFine') : t('health.newSince', { n: f.num(now.newSinceYesterday) })}</span>}
            to={`/dashboards/data?${keepDays}show=needsFix`}
          />
        </li>
        <li className="grid">
          <StatTile label={t('health.toDecide')} value={f.num(now.toDecide)} change={<span className="text-sm">{t('health.toDecideNote')}</span>} to={`/dashboards/data?${keepDays}show=toDecide`} />
        </li>
        <li className="grid">
          <StatTile
            label={t('health.history')}
            value={data.historySince === null ? '–' : t('health.historySince', { day: f.dayShort(data.historySince) })}
            change={<span className="text-sm">{data.usualFrom === null ? t('health.noHistory') : t(usualKnown ? 'health.usualReady' : 'health.usualFrom', { day: f.dayShort(data.usualFrom) })}</span>}
          />
        </li>
      </ul>
      <Early data={data} />
      {data.firstDay !== null && (
        <section aria-labelledby="health-line" className="rounded-2xl bg-surface p-5 shadow-card sm:p-6">
          <h3 id="health-line" className="text-lg font-semibold">
            {t('health.lineTitle')}
          </h3>
          <p className="mt-0.5 mb-4 max-w-[65ch] text-sm text-muted">{t('health.lineNote')}</p>
          <LazyChart
            title={t('health.lineTitle')}
            points={shown.map((d) => ({ time: timeOf(d.day), value: d.sharePct }))}
            format={(value) => f.pct(value, 0)}
            valueLabel={t('health.lineValue')}
            daily
            range={[0, 100]}
            gapLabel={t('health.noRow')}
            single={(point) => t('health.lineOne', { day: f.shortDay(point.time), pct: f.pct(point.value, 0) })}
          />
        </section>
      )}
      {shown.length === 0 ? null : data.sites.length === 0 ? (
        <p className="text-muted">{t('health.noSites')}</p>
      ) : (
        <HealthMap key={data.period} sites={data.sites} days={shown.map((d) => d.day)} period={data.period} page={data.page} total={data.total} onPage={onPage} />
      )}
      <SiteTable market="GE" />
    </div>
  )
}

/** A market abroad: counts only, our own bookkeeping of offers (docs/PLAN_0.12.md, section 11). No share: an offer is kept only while it may be shown. */
function Usa({ data }: { data: DashboardHealthDto }) {
  const { t, f } = useI18n()
  const age = useRowAge()
  const last = data.days.findLast((d) => d.sites > 0)
  const rows = data.days.filter((d) => d.sites > 0).toReversed()
  // US shops first: they hold the US prices. eBay and Best Buy keep counts only (finding of the play of 0.14).
  return (
    <div className="space-y-8">
      <UsShopsHealth />
      <h2 className="text-section font-semibold">{t('health.usa.ebayTitle')}</h2>
      <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {(
          [
            ['health.usa.held', last?.goods],
            ['health.usa.shown', last?.seen2d],
            ['health.usa.calls', last?.pages],
            ['health.usa.failed', last?.failedRuns],
          ] as const
        ).map(([label, value]) => (
          <li key={label} className="grid">
            <StatTile label={t(label)} value={value === undefined ? '–' : f.num(value)} age={age(last?.day ?? null, last?.at ?? null)} />
          </li>
        ))}
      </ul>
      <Early data={data} />
      {rows.length > 0 && (
        <Section title={t('health.usa.title')} hint={t('health.usa.note')}>
          <Card className="p-0">
            <Table
              stack
              caption={t('health.usa.title')}
              head={[t('health.day'), t('health.usa.held'), t('health.usa.shown'), t('health.usa.calls'), t('health.usa.failed')]}
              rows={rows.map((d) => ({ key: d.day, cells: [f.dayShort(d.day), f.num(d.goods), f.num(d.seen2d), f.num(d.pages), f.num(d.failedRuns)] }))}
            />
          </Card>
        </Section>
      )}
      <SiteTable market="US" />
    </div>
  )
}

/** The health table of each site, moved here from Settings, Sites in 0.12 (docs/PLAN_0.12.md, section 5.3). Its buttons are the actions. */
function SiteTable({ market }: { market: 'GE' | 'US' }) {
  const { t } = useI18n()
  const sources = useSources()
  return (
    <Section title={t('health.tableTitle')} hint={t('health.tableHint')}>
      <Loaded query={sources}>
        {(all) => {
          const sites = all.filter((x) => x.market === market)
          return market === 'GE' ? <SiteHealthTable sites={sites} picker={false} pageSize={HEALTH_PAGE} /> : <AbroadHealthTable sites={sites} market={market} />
        }}
      </Loaded>
    </Section>
  )
}
