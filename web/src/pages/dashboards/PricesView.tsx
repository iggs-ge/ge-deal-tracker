import { useId, useState, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { useDashboardChanges, useFlips, useShopProduct, useShopTargets } from '../../api/hooks'
import type { ShopProductDto } from '../../api/types'
import { Age, Change, Pager } from '../../components/domain'
import { LazyMiniPriceChart } from '../../components/LazyChart'
import { BigChange, PriceOverTime } from '../../components/PriceOverTime'
import { ProductNameField } from '../../components/SuggestField'
import { ButtonLink, EmptyState, FilterRow, linkClass, Loaded, RowList, Section, Skeleton } from '../../components/ui'
import { useI18n } from '../../i18n'
import { linesOf } from '../../lib/history'
import { DEFAULT_PERIOD, lastOf, lowestByDay, PERIOD_CHOICES, priceStats, type PeriodChoice, type Seen } from '../../lib/priceStats'
import { recentProducts } from '../../lib/recentProducts'
import { useFilterParams } from '../../lib/useParams'

/** At most 12 products on a board, then a pager (docs/PLAN_0.12.md, section 7.5). */
const BOARD = 12
/** Of each list to choose from. */
const LIST = 10

const isPeriod = (value: string): value is PeriodChoice => (PERIOD_CHOICES as readonly string[]).includes(value)

/**
 * Dashboards, Product prices (docs/PLAN_0.12.md, section 8.1). With `?product=<id>`: the price over time of that product, as on its page. Without:
 * My list as a board of small charts, one per product, and the lists to choose another product from.
 */
export function PricesView() {
  const { get } = useFilterParams()
  const id = get('product')
  return id ? <OneProduct id={id} /> : <Board />
}

function OneProduct({ id }: { id: string }) {
  const { t } = useI18n()
  const nameId = useId()
  return (
    <Loaded query={useShopProduct(id)}>
      {(product) => (
        <section aria-labelledby={nameId} className="space-y-5">
          <div className="flex flex-wrap items-baseline justify-between gap-x-6 gap-y-2">
            <h3 id={nameId} className="text-lg font-semibold">
              {product.name}
            </h3>
            <div className="flex flex-wrap gap-x-5 gap-y-1 text-sm">
              <Link to={`/shops/products/${product.id}`} className={`inline-flex min-h-6 items-center ${linkClass}`}>
                {t('overTime.open')}
              </Link>
              <Link to="/dashboards/prices" className={`inline-flex min-h-6 items-center ${linkClass}`}>
                {t('pricesView.other')}
              </Link>
            </div>
          </div>
          <PriceOverTime product={product} />
        </section>
      )}
    </Loaded>
  )
}

function Board() {
  const { t } = useI18n()
  const navigate = useNavigate()
  const [name, setName] = useState('')
  const { get, set } = useFilterParams()
  const targets = useShopTargets()
  const days = get('days')
  const choice = isPeriod(days) ? days : DEFAULT_PERIOD
  const page = Math.max(1, Number(get('page')) || 1)
  return (
    <>
      {/* Any product by its name stands with the period, before the board: the lists below are only quicker ways (task test of 0.12). */}
      <div className="flex flex-wrap items-end gap-x-6 gap-y-3">
        <FilterRow
          label={t('overTime.choices')}
          filters={[{ key: 'days', label: t('overTime.period'), initial: DEFAULT_PERIOD, options: PERIOD_CHOICES.map((x) => ({ value: x, label: x === 'all' ? t('overTime.all') : t('overTime.days', { n: x }) })) }]}
        />
        <div className="w-full sm:w-80">
          <ProductNameField label={t('pricesView.field')} placeholder={t('pricesView.placeholder')} value={name} onChange={setName} onProduct={(x) => navigate(`/dashboards/prices?product=${x.productId}`)} />
        </div>
      </div>
      <Section title={t('pricesView.board')} hint={t('pricesView.boardHint')}>
        <Loaded query={targets}>
          {(all) => {
            const ids = [...new Set(all.flatMap((x) => (x.productId === null ? [] : [x.productId])))]
            if (ids.length === 0)
              return (
                <EmptyState title={t('pricesView.boardEmpty')} action={<ButtonLink to="/shops">{t('pricesView.find')}</ButtonLink>}>
                  {t('pricesView.boardEmptyText')}
                </EmptyState>
              )
            return (
              <>
                <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
                  {ids.slice((page - 1) * BOARD, page * BOARD).map((id) => (
                    <li key={id} className="min-w-0">
                      <BoardCard id={id} choice={choice} />
                    </li>
                  ))}
                </ul>
                <Pager page={page} pageSize={BOARD} total={ids.length} onPage={(next) => set({ page: String(next) })} />
              </>
            )
          }}
        </Loaded>
      </Section>
      <Choose />
    </>
  )
}

/** One product of My list: the lowest price we knew each day on its own scale, its change in the period and its age. Never two products on one axis. */
function BoardCard({ id, choice }: { id: number; choice: PeriodChoice }) {
  const { t, f } = useI18n()
  const product = useShopProduct(String(id))
  const { get } = useFilterParams()
  if (product.isError)
    return (
      <div className="flex h-full flex-col gap-2 rounded-2xl bg-surface px-5 py-4 text-sm shadow-card">
        <p className="text-muted">{t('pricesView.cardError')}</p>
        <Link to={`/shops/products/${id}`} className={`inline-flex min-h-6 w-fit items-center ${linkClass}`}>
          {t('overTime.open')}
        </Link>
      </div>
    )
  if (product.data === undefined) return <Skeleton rows={1} />
  const data: ShopProductDto = product.data
  const priceFor = (data.cheapest ?? data.prices[0])?.priceFor ?? 'piece'
  const every = linesOf(data.history, priceFor)
  // As on its own page: new before other conditions.
  const condition = every.some((x) => x.periods.at(-1)!.condition === 'new') ? 'new' : every[0]?.periods.at(-1)!.condition
  const lines = every.filter((x) => x.periods.at(-1)!.condition === condition)
  const stats = priceStats(lines, choice)
  const newest = lines.map((x) => lastOf(x)!.seen).reduce<Seen | null>((last, x) => (last === null || x.day > last.day ? x : last), null)
  const keep = get('days') ? `&days=${get('days')}` : ''
  return (
    <article className="flex h-full flex-col gap-2 rounded-2xl bg-surface px-5 py-4 shadow-card">
      <h3 className="min-w-0 font-semibold">
        <Link to={`/dashboards/prices?product=${id}${keep}`} className="line-clamp-2 py-0.5 hover:underline">
          {data.name}
        </Link>
      </h3>
      {stats.now ? (
        <p className="flex flex-wrap items-baseline gap-x-2">
          <span className="text-stat font-semibold">{f.price(stats.now.price)}</span>
          <span className="text-sm text-muted">{stats.now.name}</span>
        </p>
      ) : (
        <p className="text-muted">{t('overTime.noneNow')}</p>
      )}
      <p className="text-sm">
        {stats.change ? (
          <>
            <Change gel={stats.change.gel} pct={stats.change.pct} since={stats.ourFirst ? t('overTime.sinceAll', { day: f.dayShort(stats.base!) }) : t('overTime.since', { day: f.dayShort(stats.base!) })} />
            <BigChange pct={stats.change.pct} />
          </>
        ) : (
          <span className="text-muted">{stats.oneDay !== null && stats.now !== null ? t('overTime.oneDay') : t('overTime.noneNowNote')}</span>
        )}
      </p>
      {stats.lowest && stats.highest && <p className="text-sm text-muted">{t('pricesView.lowHigh', { low: f.price(stats.lowest.price), high: f.price(stats.highest.price) })}</p>}
      <div className="mt-auto">
        <LazyMiniPriceChart title={`${t('pricesView.lowestDay')}: ${data.name}`} days={lowestByDay(lines, stats.from, stats.to)} />
      </div>
      {/* Every price has its age: without a price now, the day of the newest one, said to be old. */}
      {(stats.now ?? newest) && (
        <p className="text-caption">{stats.now ? <Age day={stats.now.day} /> : <Age day={newest!.day} on oldNote />}</p>
      )}
    </article>
  )
}

/** The drops of Biggest changes in 7 days, as it shows them at first (docs/PLAN_0.12.md, section 9.1). */
const WEEK_DROPS = { days: '7', kind: '', direction: 'down', order: 'pct', checkFirst: false, offers: false, page: 1 }

/** Another product: from lists first (opened lately, my purchases, the biggest drops this week), then by its name. */
function Choose() {
  const { t } = useI18n()
  const [recent] = useState(recentProducts)
  const flips = useFlips().data?.items ?? []
  const bought = [...new Map(flips.flatMap((x) => (x.shopProductId === null ? [] : [[x.shopProductId, x.title] as const]))).entries()].slice(0, LIST)
  const drops = [...new Map((useDashboardChanges(WEEK_DROPS).data?.drops ?? []).map((x) => [x.productId, x] as const)).values()].slice(0, LIST)
  return (
    <Section title={t('pricesView.choose')}>
      <div className="space-y-5">
        {(recent.length > 0 || bought.length > 0 || drops.length > 0) && (
          <div className="grid gap-5 lg:grid-cols-2 xl:grid-cols-3">
            {recent.length > 0 && (
              <div>
                <h3 className="mb-2 text-sm font-medium text-muted">{t('pricesView.recent')}</h3>
                <RowList>
                  {recent.map((id) => (
                    <RecentRow key={id} id={id} />
                  ))}
                </RowList>
              </div>
            )}
            {bought.length > 0 && (
              <div>
                <h3 className="mb-2 text-sm font-medium text-muted">{t('pricesView.bought')}</h3>
                <RowList>
                  {bought.map(([id, title]) => (
                    <li key={id}>
                      <ProductLink id={id} name={title} />
                    </li>
                  ))}
                </RowList>
              </div>
            )}
            {drops.length > 0 && (
              <div>
                <h3 className="mb-2 text-sm font-medium text-muted">{t('pricesView.biggestDrops')}</h3>
                <RowList>
                  {drops.map((x) => (
                    <li key={x.productId}>
                      <ProductLink id={x.productId} name={x.name} change={<Change gel={x.changeGel} pct={x.changePct} />} />
                    </li>
                  ))}
                </RowList>
              </div>
            )}
          </div>
        )}
      </div>
    </Section>
  )
}

const ProductLink = ({ id, name, change }: { id: number; name: string; change?: ReactNode }) => (
  <Link to={`/dashboards/prices?product=${id}`} className="flex min-h-11 items-center justify-between gap-3 px-5 py-2.5 hover:bg-well">
    <span className="line-clamp-2">{name}</span>
    {change && <span className="shrink-0">{change}</span>}
  </Link>
)

/** Its name is asked for: only the id is kept in this browser. A product that is gone is left out. */
function RecentRow({ id }: { id: number }) {
  const product = useShopProduct(String(id))
  if (product.data === undefined) return product.isError ? null : <li className="h-11 animate-pulse bg-well" />
  return (
    <li>
      <ProductLink id={id} name={product.data.name} />
    </li>
  )
}
