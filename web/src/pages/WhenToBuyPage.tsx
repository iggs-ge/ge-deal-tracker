import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useSeasons, useShops, useShopTargets } from '../api/hooks'
import type { SeasonDto, SeasonsDto, ShopTargetDto } from '../api/types'
import { Table } from '../components/domain'
import { Segmented } from '../components/forms'
import { Icon } from '../components/icons'
import { ResellFrame } from '../components/Resell'
import { OurPrices } from '../components/Timing'
import { useToast } from '../components/toast'
import { ActionError, Button, Card, EmptyState, linkClass, Loaded, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { kindPath } from '../lib/shops'
import { useFilterParams } from '../lib/useParams'

const MONTHS = Array.from({ length: 12 }, (_, i) => i + 1)

/**
 * When to buy (docs/PLAN_0.13.md, section 10): first from our own prices, then, apart, the official prices of Geostat, unchanged. The two views never
 * mix their numbers.
 */
export function WhenToBuyPage() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const view = get('view') === 'official' ? 'official' : 'ours'
  return (
    <ResellFrame lead={view === 'ours' ? t('timing.lead') : t('when.lead')}>
      <div className="space-y-6">
        <Segmented
          label={t('timing.view')}
          value={view}
          onChange={(next) => set({ view: next === 'ours' ? '' : next })}
          options={[
            { value: 'ours', label: t('timing.ours') },
            { value: 'official', label: t('timing.official') },
          ]}
        />
        {view === 'ours' ? <OurPrices /> : <Official />}
      </div>
    </ResellFrame>
  )
}

/** How the average prices of the country go up and down in a year. It is about the past, and about many goods at once. */
function Official() {
  const { t } = useI18n()
  const seasons = useSeasons()
  return <Loaded query={seasons}>{(data) => (data.seasons.length === 0 ? <EmptyState title={t('when.none')}>{t('when.noneText')}</EmptyState> : <Seasons data={data} />)}</Loaded>
}

function Seasons({ data }: { data: SeasonsDto }) {
  const { t, f } = useI18n()
  const shops = useShops().data
  const month = Number(today().slice(5, 7))
  const clear = data.seasons.filter((x) => x.clear)
  const flat = data.seasons.filter((x) => !x.clear)
  const near = (high: boolean) => clear.filter((x) => (high ? x.levels[month - 1] >= 98 : x.levels[month - 1] <= Math.min(...x.levels) + 2)).map((x) => x.name)
  const [highNow, lowNow] = [near(true), near(false)]
  const years = Math.max(...data.seasons.map((x) => x.years))
  return (
    <div className="space-y-8">
      <div className="max-w-[70ch] space-y-1">
        {lowNow.length > 0 && <p>{t('when.lowNow', { month: f.month(month), names: lowNow.join(', ') })}</p>}
        {highNow.length > 0 && <p>{t('when.highNow', { month: f.month(month), names: highNow.join(', ') })}</p>}
        <p className="text-sm text-muted">
          {t('when.source', { n: years })} {data.month && t('when.until', { month: f.monthOf(data.month) })}
        </p>
      </div>
      <ul className="grid gap-4 lg:grid-cols-2">
        {clear.map((x) => (
          <li key={x.kindCode + x.name}>
            <Season season={x} now={month} />
          </li>
        ))}
      </ul>
      {flat.length > 0 && (
        <Section title={t('when.flat')}>
          <p className="max-w-[70ch]">{t('when.flatText', { names: flat.map((x) => x.name).join(', '), pct: f.pct(Math.max(...flat.map((x) => x.pct)), 0) })}</p>
        </Section>
      )}
      <Section title={t('newYear.title')}>
        <p className="max-w-[70ch]">
          {t('when.newYear')}{' '}
          {shops?.newYear && (
            <Link to="/shops/new-year" className={linkClass}>
              {t('when.seeNewYear')}
            </Link>
          )}
        </p>
      </Section>
    </div>
  )
}

/** Twelve bars from zero, so a small season looks small. */
function Season({ season: x, now }: { season: SeasonDto; now: number }) {
  const { t, f } = useI18n()
  const count = useShops().data?.kinds.find((k) => k.code === x.kindCode)?.priceCount ?? 0
  return (
    <Card className="flex h-full flex-col gap-4 p-5">
      <div>
        <h2 className="text-lg font-semibold">{x.name}</h2>
        <p>{t('when.lowest', { lowest: f.month(x.lowest), highest: f.month(x.highest), pct: f.pct(Math.round((1 - x.levels[x.lowest - 1] / x.levels[x.highest - 1]) * 100), 0) })}</p>
      </div>
      <figure>
        <ol aria-hidden="true" className="grid h-28 grid-cols-12 items-end gap-0.5 border-b border-edge sm:gap-1">
          {x.levels.map((level, i) => {
            const is = i + 1 === x.lowest ? 'lowest' : i + 1 === x.highest ? 'highest' : null
            return (
              <li key={MONTHS[i]} title={t('when.bar', { month: f.month(i + 1), level: f.num(level) })} className="flex h-full flex-col items-center justify-end">
                {is && <span className="text-xs font-medium tabular-nums">{f.num(level)}</span>}
                <span className={`w-full max-w-6 rounded-t ${i + 1 === now ? 'bg-series' : 'bg-edge'}`} style={{ height: `${level * 0.82}%` }} />
              </li>
            )
          })}
        </ol>
        <div aria-hidden="true" className="mt-1 grid grid-cols-12 gap-0.5 text-center text-xs text-muted sm:gap-1">
          {MONTHS.map((m) => (
            <span key={m} className={m === now ? 'font-semibold text-ink' : ''}>
              {f.shortMonth(m).slice(0, 1)}
            </span>
          ))}
        </div>
        <figcaption className="mt-2 text-xs text-muted">{t('when.scale', { month: f.month(now) })}</figcaption>
      </figure>
      <details className="text-sm">
        <summary className={`w-fit ${linkClass}`}>{t('chart.table')}</summary>
        <div className="mt-2 rounded-xl bg-well">
          <Table caption={x.name} head={MONTHS.map((m) => f.shortMonth(m))} rows={[{ key: x.name, cells: x.levels.map((level) => f.num(level)) }]} />
        </div>
      </details>
      <div className="mt-auto flex flex-wrap items-center gap-x-4 gap-y-2">
        <Remind season={x} />
        {count > 0 && (
          <Link to={kindPath(x.kindCode)} className={`text-sm ${linkClass}`}>
            {t('when.see', { n: count, count: f.num(count) })}
          </Link>
        )}
      </div>
    </Card>
  )
}

/** One message on the first day of the cheapest month. */
function Remind({ season }: { season: SeasonDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const { kindCode, lowest } = season
  const month = f.month(lowest)
  const there = useShopTargets().data?.some((x) => x.kindCode === kindCode && x.productId === null && x.remindMonth === lowest)
  const remove = useAction((id: number) => api.delete(`/shops/targets/${id}`))
  const add = useAction(() =>
    api.post<ShopTargetDto>('/shops/targets', { productId: null, kindCode, brand: null, sizeAmount: null, sizeUnit: null, sizeName: null, forWhom: null, shopCode: null, goodPrice: false, amount: null, perUnit: false, active: true, remindMonth: lowest }),
  )
  return there ? (
    <Link to="/my-list" className="inline-flex min-h-9 items-center gap-1 text-sm text-muted hover:text-link">
      <Icon name="check" className="size-4" />
      {t('when.reminds', { month })}
    </Link>
  ) : (
    <>
      <Button busy={add.isPending} aria-label={`${season.name}: ${t('when.remind', { month })}`} onClick={() => add.mutate(undefined, { onSuccess: (x) => toast({ text: t('when.willRemind', { month }), actions: [{ label: t('common.undo'), run: () => remove.mutate(x.id) }] }) })}>
        <Icon name="bell" className="size-4" />
        {t('when.remind', { month })}
      </Button>
      <ActionError error={add.error} />
    </>
  )
}
