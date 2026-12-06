import { Link } from 'react-router'
import { useCatalog, useDiscover, useSettings } from '../api/hooks'
import type { CategoryNodeDto, DiscoverDto, DiscoverProductDto, ItemSize } from '../api/types'
import { useI18n } from '../i18n'
import type { Filters } from '../lib/filters'
import { parseNumber } from '../lib/format'
import { nodePath, productPath } from '../lib/products'
import { useDraft, useFilterParams } from '../lib/useParams'
import { Meta, Offers, SAVE_SITES, SaveLink, sizeKey, useDomain } from './domain'
import { NumberField, SelectField } from './forms'
import { Button, ButtonLink, EmptyState, linkClass, Loaded, RowList, Section } from './ui'

const SIZES: ItemSize[] = ['small', 'medium', 'large']

const MAX_BUDGET = 1_000_000_000

/**
 * What was chosen on the home page goes along: into a product as ordinary filters that can be removed, into a place with different
 * kinds of things as the same choice. No product has a filter for its size.
 */
export function useChosen() {
  const { get } = useFilterParams()
  const amount = parseNumber(get('budget'))
  const budget = amount !== null && amount > 0 && amount <= MAX_BUDGET ? amount : null
  const [city, size] = [get('city'), get('size')]
  const filters: Filters = { ...(budget !== null && { price: { max: budget, currency: 'GEL' } }), ...(city && { city: { in: [city] } }) }
  const same = new URLSearchParams({ ...(budget !== null && { budget: String(budget) }), ...(city && { city }), ...(size && { size }) }).toString()
  return { budget, city, size, filters, path: (node: CategoryNodeDto) => (node.mixed && same ? `${nodePath(node)}?${same}` : nodePath(node, filters)) }
}

/** "What is worth buying?", for everything or for one part of the market. The filters stay in the address. */
export function Discovery({ category }: { category?: string }) {
  const { t, f } = useI18n()
  const { set } = useFilterParams()
  const { budget, city, size } = useChosen()
  const [draft, setDraft] = useDraft(budget, (value) => set({ budget: value === null ? '' : String(value) }))
  const discover = useDiscover({ budgetGel: budget, city, maxSize: size, category })
  const marginPct = useSettings().data?.marginPct
  const cities = [...new Set([...(useCatalog().data?.cities ?? []), ...(city ? [city] : [])])]

  return (
    <div className="space-y-8">
      <div className="space-y-2">
        <div className="grid grid-cols-3 gap-2 sm:max-w-2xl sm:gap-4">
          <NumberField label={t('discover.budget')} value={draft} onChange={setDraft} min={1} max={MAX_BUDGET} unit="₾" />
          <SelectField
            label={t('discover.city')}
            value={city}
            onChange={(value) => set({ city: value })}
            options={[{ value: '', label: t('common.anyShort') }, ...cities.map((value) => ({ value, label: f.place(value) }))]}
          />
          <SelectField
            label={t('discover.size')}
            value={size}
            onChange={(value) => set({ size: value })}
            options={[{ value: '', label: t('common.anyShort') }, ...SIZES.map((value) => ({ value, label: t(sizeKey(value)) }))]}
          />
        </div>
        {budget !== null && marginPct !== undefined && <p className="max-w-[70ch] text-sm text-muted">{t('discover.budgetHint', { pct: f.pct(marginPct) })}</p>}
      </div>
      <Loaded query={discover}>{(data) => <Found data={data} budget={budget} />}</Loaded>
    </div>
  )
}

function Found({ data, budget }: { data: DiscoverDto; budget: number | null }) {
  const { t, f } = useI18n()
  return (
    <div className="space-y-8">
      <Section title={t('deals.title')} hint={data.goodDeals.length > 0 ? t('deals.hint') : undefined}>
        {data.goodDeals.length > 0 ? <Offers listings={data.goodDeals} /> : <NoDeal data={data} budget={budget} />}
        {data.goodDealsTotal > data.goodDeals.length && (
          <p className="mt-3 text-sm text-muted">{t('deals.more', { shown: data.goodDeals.length, total: f.num(data.goodDealsTotal) })}</p>
        )}
      </Section>

      {data.products.length > 0 && (
        <Section title={t('discover.products')} hint={t('discover.productsHint')}>
          <RowList>
            {data.products.slice(0, 10).map((x) => (
              <ProductRow key={x.product.id} found={x} />
            ))}
          </RowList>
          {data.products.length > 10 && (
            <details className="mt-3">
              <summary className={`w-fit text-sm ${linkClass}`}>{t('discover.moreProducts', { n: data.products.length - 10 })}</summary>
              <div className="mt-3">
                <RowList>
                  {data.products.slice(10).map((x) => (
                    <ProductRow key={x.product.id} found={x} />
                  ))}
                </RowList>
              </div>
            </details>
          )}
        </Section>
      )}

      {data.checkFirst.length > 0 && (
        <Section title={t('check1st.title')} hint={t('check1st.hint')}>
          <Offers listings={data.checkFirst} />
        </Section>
      )}
    </div>
  )
}

/** The honest answer when there is nothing to recommend: why, and since when nothing new came in. */
function NoDeal({ data, budget }: { data: DiscoverDto; budget: number | null }) {
  const { t, f } = useI18n()
  const { set } = useFilterParams()
  const { aboveBudget, lowestPriceGel: lowest, lastNewListingAt: newest } = data
  const tooDear = budget !== null && aboveBudget > 0
  const reason =
    newest === null
      ? t('noDeal.nothingRead')
      : budget !== null && lowest !== null && lowest > budget
        ? t('noDeal.budget', { budget: f.gel(budget), lowest: f.gel(lowest) })
        : tooDear
          ? t('noDeal.aboveBudget', { n: aboveBudget, budget: f.gel(budget) })
          : lowest === null
            ? t('noDeal.nothingHere')
            : t('noDeal.normal')
  return (
    <EmptyState
      title={tooDear && data.checkFirst.length === 0 ? t('noDeal.nothingFits', { budget: f.gel(budget) }) : t('noDeal.title')}
      action={
        <>
          {tooDear && <Button onClick={() => set({ budget: '' })}>{t('noDeal.removeBudget')}</Button>}
          <ButtonLink kind="primary" to="/check">
            {t('nav.check')}
          </ButtonLink>
          {!data.canReadAnySite && <SaveLink button sources={SAVE_SITES} />}
          {!data.canReadAnySite && <ButtonLink to="/settings/sites">{t('noDeal.sites')}</ButtonLink>}
        </>
      }
    >
      <p>{reason}</p>
      {!data.canReadAnySite && <p className="mt-2">{newest ? t('noDeal.stoppedSince', { when: f.dateTime(newest) }) : t('noDeal.stopped')}</p>}
    </EmptyState>
  )
}

function ProductRow({ found }: { found: DiscoverProductDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const { filters } = useChosen()
  const { product } = found
  return (
    <li className="grid gap-x-6 gap-y-1 px-4 py-3.5 sm:grid-cols-[minmax(0,1fr)_16rem] sm:px-5">
      <div className="min-w-0">
        <h3 className="font-semibold break-words">
          <Link to={productPath({ categoryCode: product.categoryCode, filters: { ...product.filters, ...filters } })} className="hover:text-link">
            {domain.productName({ categoryCode: product.categoryCode, filters: product.filters }, product.name)}
          </Link>
        </h3>
        <Meta
          items={[
            found.goodDealCount > 0 && t('count.goodDeals', { n: found.goodDealCount }),
            found.checkFirstCount > 0 && t('count.checkFirst', { n: found.checkFirstCount }),
            t('count.listings', { n: product.activeCount, count: f.num(product.activeCount) }),
            t(sizeKey(found.size)),
          ]}
        />
      </div>
      <div className="text-sm sm:text-right">
        {found.moneyNeededGel !== null && <p className="font-semibold">{t(found.costsSet ? 'discover.money' : 'discover.moneyReserve', { amount: f.gel(found.moneyNeededGel) })}</p>}
        {found.typicalReturnPct !== null && <p className="text-muted">{t(found.costsSet ? 'discover.return' : 'discover.room', { pct: f.pct(found.typicalReturnPct, 0) })}</p>}
        {found.resaleTime.state === 'ok' && <p className="text-muted">{t('discover.time', { time: domain.resale(found.resaleTime) })}</p>}
      </div>
    </li>
  )
}
