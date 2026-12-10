import { Link } from 'react-router'
import { useChangeKinds, useIndexKinds, useKindIndex } from '../../api/hooks'
import type { DashboardKindsDto, IndexKindDto, IndexWeekDto, KindIndexDto } from '../../api/types'
import { ChartCard } from '../../components/ChartCard'
import { Table } from '../../components/domain'
import { MultiPicker } from '../../components/forms'
import { Icon } from '../../components/icons'
import { LazyIndexChart } from '../../components/LazyChart'
import { Arrow } from '../../components/Today'
import { EmptyState, FilterRow, linkClass, Loaded, Notice, Section, StatTile, TooEarly } from '../../components/ui'
import { useI18n } from '../../i18n'
import { today } from '../../lib/format'
import { isNewBase } from '../../lib/kindIndex'
import { useFilterParams } from '../../lib/useParams'

const WEEKS = ['12', '26', '52'] as const
/** Up to 3 kinds at once: more lines would not be read (docs/PLAN_0.12.md, section 9.2). */
const MOST = 3
const FIRST = 'phones'

const addDays = (day: string, days: number) => new Date(Date.parse(`${day}T00:00:00Z`) + days * 86_400_000).toISOString().slice(0, 10)
/** From Tuesday 06:00 in Tbilisi the week that ended on Sunday should have been written on Monday (docs/PLAN_0.12.md, section 9.2). */
const isPastTuesday = (week: string) => Date.now() >= Date.parse(`${addDays(week, 8)}T02:00:00Z`)

/**
 * Dashboards, Prices by kind (docs/PLAN_0.12.md, section 9.2): the weekly chained index of asking prices of the same goods, per kind. Before the
 * first link can be written it says when, and shows the changes by kind instead.
 */
export function KindsView() {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const weeks = (WEEKS as readonly string[]).includes(get('weeks')) ? get('weeks') : '12'
  const chosen = [...new Set(get('kinds').split(',').filter(Boolean))].slice(0, MOST)
  const kinds = chosen.length > 0 ? chosen : [FIRST]
  const answer = useKindIndex(kinds, weeks)
  const list = useIndexKinds().data ?? []
  const nameOf = (code: string) => answer.data?.kinds.find((x) => x.code === code)?.name ?? list.find((x) => x.code === code)?.name ?? code
  const choose = (next: string[]) => set({ kinds: next.length === 1 && next[0] === FIRST ? '' : next.join(',') })
  return (
    <>
      <div className="flex flex-wrap items-end gap-x-6 gap-y-3">
        <FilterRow label={t('kinds.choices')} filters={[{ key: 'weeks', label: t('kinds.weeks'), initial: '12', options: WEEKS.map((x) => ({ value: x, label: t('kinds.weeksN', { n: x }) })) }]} />
        <div className="min-w-0">
          <p className="mb-1 text-sm font-medium">{t('kinds.kinds')}</p>
          <ul className="flex flex-wrap items-center gap-2">
            {kinds.map((code) => (
              <li key={code} className="inline-flex min-h-9 items-center gap-1 rounded-full bg-well py-1 pr-1 pl-3.5 text-sm font-medium max-lg:min-h-11">
                {nameOf(code)}
                {kinds.length > 1 && (
                  <button type="button" aria-label={t('kinds.remove', { name: nameOf(code) })} onClick={() => choose(kinds.filter((x) => x !== code))} className="grid size-7 place-items-center rounded-full text-muted hover:bg-line hover:text-ink">
                    <Icon name="close" className="size-4" />
                  </button>
                )}
              </li>
            ))}
          </ul>
        </div>
        {kinds.length < MOST ? (
          <div className="w-full sm:w-72">
            {/* A list with search: hundreds of kinds have prices. Kinds with too few prices stand apart, at the end. */}
            <MultiPicker
              label={t('kinds.add')}
              single
              values={[]}
              onChange={([code]) => code && choose([...kinds, code])}
              empty={t('kinds.addOne')}
              options={list
                .filter((x) => !kinds.includes(x.code))
                .map((x) => (x.enough ? { value: x.code, label: x.name, note: t('kinds.optionNote', { count: f.num(x.productsLastWeek) }) } : { value: x.code, label: x.name, group: t('kinds.fewGroup') }))}
              onlyKnown={{ note: t('kinds.notInList') }}
              all
            />
          </div>
        ) : (
          <p className="pb-2 text-sm text-muted">{t('kinds.most')}</p>
        )}
      </div>
      <Loaded query={answer} rows={4}>
        {(data) => <Index data={data} weeks={Number(weeks)} />}
      </Loaded>
      <AllKinds kinds={list} chosen={kinds} onAdd={kinds.length < MOST ? (code) => choose([...kinds, code]) : undefined} />
    </>
  )
}

/** The last written week of a kind, and the week its chain started at 100. */
function lastOf(kind: KindIndexDto) {
  const last = kind.weeks.at(-1)
  let base: IndexWeekDto | undefined
  kind.weeks.forEach((week, at) => {
    if (isNewBase(kind.weeks, at)) base = week
  })
  return { last, base: last?.index === null ? undefined : base }
}

function Index({ data, weeks }: { data: DashboardKindsDto; weeks: number }) {
  const { t, f } = useI18n()
  if (data.historySince === null || data.firstLinkOn === null)
    return (
      <EmptyState title={t('kinds.none')}>
        <p>{t('kinds.noneText')}</p>
      </EmptyState>
    )
  if (today() < data.firstLinkOn)
    return (
      <div className="space-y-6">
        <TooEarly day={data.firstLinkOn} />
        <ChangesByKind />
      </div>
    )
  // The axis starts at the first written week when the history is shorter than the weeks chosen: no empty months before it.
  const oldest = data.kinds.flatMap((k) => k.weeks.slice(0, 1).map((w) => w.week)).toSorted()[0]
  const first = [addDays(data.lastFullWeek, -7 * (weeks - 1)), oldest ?? ''].toSorted().at(-1)!
  const written = data.kinds.some((k) => k.weeks.length > 0)
  // A kind without prices in a week has no row for it: the newest week of any kind says whether the job is late.
  const late = data.lastWrittenWeek !== null && data.lastWrittenWeek < data.lastFullWeek && isPastTuesday(data.lastFullWeek)
  const lead = data.kinds[0]
  const { last, base } = lastOf(lead)
  const several = data.kinds.length > 1
  return (
    <div className="space-y-6">
      {late && (
        <Notice tone="warn" title={t('kinds.late', { day: f.dayShort(data.lastFullWeek) })}>
          {t('kinds.lateText')}
        </Notice>
      )}
      {last === undefined ? (
        <Notice>{t('kinds.noWeeks')}</Notice>
      ) : (
        <ul className="grid grid-cols-2 gap-3 lg:grid-cols-3">
          <li className="grid">
            <StatTile
              label={t('kinds.indexNow', { name: lead.name })}
              value={last.index === null ? <span className="block text-lg leading-snug">{t('kinds.tooFew')}</span> : f.num(last.index, 1)}
              change={base && <span className="text-sm text-muted">{t('kinds.indexBase', { day: f.dayShort(base.week) })}</span>}
              age={t('kinds.written', { time: f.dateTime(last.writtenAt) })}
            />
          </li>
          <li className="grid">
            <StatTile
              label={t('kinds.lastWeek')}
              value={
                last.link === null ? (
                  <span className="block text-lg leading-snug">{last.index === null ? t('kinds.tooFew') : t('kinds.newBase')}</span>
                ) : last.link === 1 ? (
                  t('change.none')
                ) : (
                  <Arrow down={last.link < 1}>{f.changePct((last.link - 1) * 100)}</Arrow>
                )
              }
              change={<span className="text-sm text-muted">{t('kinds.tip', { day: f.dayShort(last.week) })}</span>}
            />
          </li>
          <li className="col-span-2 grid lg:col-span-1">
            <StatTile label={t('kinds.products')} value={f.num(last.products)} change={<span className="text-sm text-muted">{t('kinds.inShops', { n: last.shops, count: f.num(last.shops) })}</span>} />
          </li>
        </ul>
      )}
      <p className="max-w-[75ch] text-sm text-muted">{t('kinds.lead')}</p>
      {written && (
        <ChartCard
          title={t('kinds.chart')}
          note={t('kinds.chartNote')}
          table={{
            caption: t('kinds.chart'),
            head: [...(several ? [t('changes.kind')] : []), t('kinds.week'), t('kinds.index'), t('kinds.link'), t('kinds.products'), t('kinds.shops'), t('kinds.middle'), t('kinds.leftOut'), t('kinds.writtenOn')],
            rows: data.kinds.flatMap((k) =>
              k.weeks.map((w, at) => ({
                key: `${k.code}-${w.week}`,
                cells: [
                  ...(several ? [k.name] : []),
                  f.dayShort(w.week),
                  w.index === null ? t('kinds.tooFew') : isNewBase(k.weeks, at) ? t('kinds.newBase') : f.num(w.index, 1),
                  w.link === null ? '' : f.changePct((w.link - 1) * 100),
                  f.num(w.products),
                  f.num(w.shops),
                  w.medianChangePct === null ? '' : f.changePct(w.medianChangePct),
                  f.num(w.leftOut),
                  f.dateTime(w.writtenAt),
                ],
              })),
            ),
            // Up to 156 rows: on a phone they scroll in their box, as cards they would make the page very long.
            stack: false,
          }}
        >
          <LazyIndexChart kinds={data.kinds} first={first} last={data.lastFullWeek} />
        </ChartCard>
      )}
    </div>
  )
}

/**
 * Under the chart: every kind of the last written week, sorted by the change of its index, so "which kinds got cheaper" needs no choosing. A row adds
 * its kind to the chart. Kinds with no change that week (a gap, a new chain) stand at the end.
 */
function AllKinds({ kinds, chosen, onAdd }: { kinds: IndexKindDto[]; chosen: string[]; onAdd?: (code: string) => void }) {
  const { t, f } = useI18n()
  const week = kinds.find((x) => x.week !== null)?.week
  const rows = kinds.filter((x) => x.week !== null && x.changePct !== null).toSorted((a, b) => a.changePct! - b.changePct! || a.name.localeCompare(b.name))
  if (!week || rows.length === 0) return null
  return (
    <Section title={t('kinds.allTitle', { day: f.dayShort(week) })} hint={t('kinds.allHint')}>
      <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
        <Table
          caption={t('kinds.allTitle', { day: f.dayShort(week) })}
          stack
          head={[t('changes.kind'), t('kinds.link'), t('kinds.products'), '']}
          rows={rows.map((x) => ({
            key: x.code,
            cells: [
              <span key="name" className="font-medium">
                {x.name}
              </span>,
              x.changePct === 0 ? t('change.none') : <Arrow key="change" down={x.changePct! < 0}>{f.changePct(x.changePct!)}</Arrow>,
              f.num(x.productsLastWeek),
              chosen.includes(x.code) ? (
                <span key="on" className="text-sm text-muted">{t('kinds.onChart')}</span>
              ) : onAdd ? (
                <button key="add" type="button" aria-label={t('kinds.addRow', { name: x.name })} onClick={() => onAdd(x.code)} className={`min-h-6 text-sm ${linkClass}`}>
                  {t('kinds.addShort')}
                </button>
              ) : (
                ''
              ),
            ],
          }))}
        />
      </div>
    </Section>
  )
}

/** Before the first link: what changed per kind in the last 7 days, never called an index (docs/PLAN_0.12.md, section 9.2). */
function ChangesByKind() {
  const { t, f } = useI18n()
  const kinds = useChangeKinds('7')
  return (
    <Section title={t('changes.byKind')} hint={t('changes.byKindNote')} actions={<Link to="/dashboards/changes" className={`text-sm ${linkClass}`}>{t('changes.open')}</Link>}>
      <Loaded query={kinds}>
        {(rows) =>
          rows.length === 0 ? (
            <EmptyState title={t('changes.none')} />
          ) : (
            <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
              <Table
                caption={t('changes.byKind')}
                stack
                head={[t('changes.kind'), t('changes.tileChanges'), t('changes.tileDrops'), t('changes.tileRises'), t('changes.tileMiddle'), t('changes.offers')]}
                rows={rows.map((x) => ({
                  key: x.code,
                  cells: [
                    <Link key="kind" to={`/dashboards/changes?kind=${x.code}`} className="font-medium hover:underline">
                      {x.name}
                    </Link>,
                    f.num(x.changes),
                    <Arrow key="down" down>
                      {f.num(x.down)}
                    </Arrow>,
                    <Arrow key="up" down={false}>
                      {f.num(x.up)}
                    </Arrow>,
                    x.medianPct === null ? '' : f.changePct(x.medianPct),
                    f.num(x.offers),
                  ],
                }))}
              />
            </div>
          )
        }
      </Loaded>
    </Section>
  )
}
