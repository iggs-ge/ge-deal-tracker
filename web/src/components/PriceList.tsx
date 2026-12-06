import { useState } from 'react'
import { Link } from 'react-router'
import { useSaveShopSettings, useShopPrices, useShops, useShopSettings, useSources } from '../api/hooks'
import type { ShopKindDto, ShopOrder, ShopPricesDto, ShopSettings } from '../api/types'
import { useI18n } from '../i18n'
import { groupOf, MAX_PRICE, OR, ORDERS, priceFilters, several, type Order } from '../lib/priceFilters'
import { PRICE_FOR, WHOM } from '../lib/shops'
import { useDraft, useFilterParams } from '../lib/useParams'
import { Chip } from './Chip'
import { Pager } from './domain'
import { Checkbox, MultiPicker, NumberField, Segmented, SelectField, TextField } from './forms'
import { SaveSearch } from './SaveSearch'
import { NoPricesYet, ShopLines, TypePriceLink, useShopWords } from './shops'
import { Button, EmptyState, linkClass, Loaded } from './ui'

interface Filter {
  key: string
  text: string
  /** What takes it away. Empty: nothing chosen. */
  without?: string
}

/**
 * Prices with their filters, the same on every page. The filters stay in the address. A kind that is opened shows everything. A collection
 * (offers, New Year) shows only what the customer wants to see, and says so.
 */
export function PriceList({
  kind,
  part,
  validOn,
  offers,
}: {
  /** The kind of the page. */
  kind?: ShopKindDto
  /** Of New Year. */
  part?: string
  /** 31 December of this season. Offers can be filtered by it. */
  validOn?: string
  /** "Offers only" is on as long as nobody switches it off. */
  offers?: boolean
}) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const { get, set } = useFilterParams()
  const shops = useShops().data
  const { data: settings, isPending: waits } = useShopSettings()
  const [more, setMore] = useState(false)
  const kinds = shops?.kinds ?? []
  const { chosen, collection, ownSizes, sizeInUse, offersOnly, all, min, max, order, normal, full, query } = priceFilters(get, { kind, part, validOn, offers, kinds, settings })
  const [draftMin, setMin] = useDraft(min, (value) => set({ min: value === null ? '' : String(value) }))
  const [draftMax, setMax] = useDraft(max, (value) => set({ max: value === null ? '' : String(value) }))
  const [draftWords, setWords] = useDraft(get('q'), (value) => set({ q: value }))
  const prices = useShopPrices(query, !waits)
  const data = prices.data

  const like = useLike(settings, groupOf(kinds, chosen))
  const brands = several(get('brand'))
  const chosenShops = several(get('shop'))

  const second: Filter[] = [
    { key: 'brand', text: brands.join(', ') },
    { key: 'min', text: min === null ? '' : t('filter.from', { value: f.price(min) }) },
    { key: 'for', text: WHOM.some((x) => x === get('for')) ? t(`whom.${get('for') as 'women'}`) : '' },
    { key: 'priceFor', text: PRICE_FOR.some((x) => x === get('priceFor')) ? t(`priceFor.${get('priceFor') as 'piece'}`) : '' },
    { key: 'q', text: get('q') && `"${get('q')}"` },
  ].filter((x) => x.text)
  const filters: Filter[] = [
    ...second,
    ...[
      { key: 'shop', text: chosenShops.map(words.shopName).join(', ') },
      { key: 'size', text: get('size') && get('size') !== 'any' ? t('filter.size', { size: get('size') }) : '' },
      { key: 'max', text: max === null ? '' : t('filter.to', { value: f.price(max) }) },
      { key: 'kind', text: !kind && chosen ? chosen.name : '' },
      { key: 'offers', text: !offers && offersOnly ? t('prices.offersOnly') : '' },
      { key: 'valid', text: validOn && get('valid') ? t('prices.valid', { day: f.dayMonth(validOn) }) : '' },
    ].filter((x) => x.text),
  ]
  const options = (list: ShopPricesDto['shops'] | undefined, value: string) => [
    { value: '', label: t('common.any') },
    ...(list ?? []).map((x) => ({ value: x.value, label: t('filter.option', { name: x.name, n: f.num(x.count) }) })),
    // Chosen, but nothing has it any more.
    ...(value && data && !data.sizes.some((x) => x.value === value) ? [{ value, label: value }] : []),
  ]
  const counted = (list: ShopPricesDto['shops'] | undefined) => (list ?? []).map((x) => ({ value: x.value, label: x.name, note: f.num(x.count) }))
  const sized = Boolean(chosen?.sized) || part === 'warm'
  const lines = data?.lines ?? []
  // Not chosen on this page, but they can be why it is empty.
  const hidden = data !== undefined && (data.hiddenByMine > 0 || (data.withoutKnownSizes > 0 && !get('size')))
  const unseen: Filter[] =
    hidden && sizeInUse === 'my' ? [{ key: 'size', text: t('mine.sizes', { sizes: ownSizes }), without: 'any' }]
    : hidden && collection && !all ? [{ key: 'mine', text: t('mine.filter'), without: '0' }]
    : offers && offersOnly && data && data.shops.length > 0 ? [{ key: 'offers', text: t('prices.offersOnly'), without: '0' }]
    : []

  return (
    <div className="space-y-5">
      <div className="space-y-3">
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <MultiPicker label={t('filter.shop')} values={chosenShops} onChange={(next) => set({ shop: next.join(OR) })} options={counted(data?.shops)} onlyKnown={{ note: t('want.unknownShop') }} empty={t('common.any')} all />
          {(sized || chosen?.unit) && (
            <SelectField
              label={t('filter.sizeLabel')}
              value={get('size')}
              onChange={(size) => set({ size })}
              options={
                ownSizes
                  ? [{ value: '', label: t('filter.mySizes', { sizes: ownSizes }) }, { value: 'any', label: t('common.any') }, ...options(data?.sizes, get('size') === 'any' ? '' : get('size')).slice(1)]
                  : options(data?.sizes, get('size'))
              }
            />
          )}
          <NumberField label={t('prices.upTo')} value={draftMax} onChange={setMax} min={0.05} max={MAX_PRICE} unit="₾" />
          <SelectField<Order>
            label={t('prices.order')}
            value={order}
            onChange={(next) => {
              set({ order: next })
              like({ order: next === normal ? null : next, full })
            }}
            options={ORDERS.filter((x) => x !== 'unit' || chosen?.unit).map((x) => ({ value: x, label: x === 'unit' ? t('order.unit', { unit: words.per(chosen?.unit ?? null) }) : t(`order.${x}`) }))}
          />
        </div>
        <div className="flex flex-wrap items-center gap-x-5 gap-y-2">
          <Checkbox checked={offersOnly} onChange={(on) => set({ offers: offers ? (on ? '' : '0') : on ? '1' : '' })}>
            {t('prices.offersOnly')}
          </Checkbox>
          {validOn && (data?.valid || get('valid')) && (
            <Checkbox checked={Boolean(get('valid'))} onChange={(on) => set({ valid: on ? '1' : '' })}>
              {t('prices.valid', { day: f.dayMonth(validOn) })}
            </Checkbox>
          )}
          <Button aria-expanded={more} aria-controls="more-filters" onClick={() => setMore(!more)}>
            {t('prices.more')}
          </Button>
          {second.map((x) => (
            <Chip key={x.key} text={x.text} onRemove={() => set({ [x.key]: '' })} />
          ))}
          {order !== normal && (
            <Button
              kind="plain"
              className="-ml-2"
              onClick={() => {
                set({ order: '' })
                like({ order: null, full })
              }}
            >
              {t('prices.normalOrder')}
            </Button>
          )}
          <span className="flex flex-wrap items-center gap-2 sm:ml-auto">
            <Segmented label={t('prices.rows')} value={full ? 'full' : 'short'} onChange={(next) => like({ order: order === normal ? null : order, full: next === 'full' })} options={[{ value: 'short', label: t('prices.short') }, { value: 'full', label: t('prices.full') }]} />
            <SaveSearch name={[chosen?.name ?? (part ? t('newYear.title') : offers && offersOnly ? t('offers.title') : ''), ...filters.filter((x) => x.key !== 'kind').map((x) => x.text)].filter(Boolean).join(', ') || t('nav.shops')} />
          </span>
        </div>
        {more && (
          <div id="more-filters" className="grid grid-cols-2 gap-3 rounded-2xl bg-surface p-4 shadow-card sm:p-5 lg:grid-cols-4">
            <MultiPicker label={t('filter.brand')} values={brands} onChange={(next) => set({ brand: next.join(OR) })} options={counted(data?.brands)} onlyKnown={{ note: t('filter.unknownBrand') }} empty={t('common.any')} />
            <NumberField label={t('prices.from')} value={draftMin} onChange={setMin} min={0.05} max={MAX_PRICE} unit="₾" />
            <TextField label={t('filter.words')} value={draftWords} onChange={setWords} />
            {sized && (
              <SelectField label={t('filter.for')} value={get('for')} onChange={(whom) => set({ for: whom })} options={[{ value: '', label: t('common.any') }, ...WHOM.map((x) => ({ value: x as string, label: t(`whom.${x as 'women'}`) }))]} />
            )}
            {!chosen?.sized && (
              <SelectField label={t('filter.priceFor')} value={get('priceFor')} onChange={(priceFor) => set({ priceFor })} options={[{ value: '', label: t('common.any') }, ...PRICE_FOR.map((x) => ({ value: x as string, label: t(`priceFor.${x}`) }))]} />
            )}
          </div>
        )}
      </div>

      <Loaded query={prices}>
        {(found) => (
          <div className="space-y-4">
            <div className="space-y-1 text-sm text-muted empty:hidden">
              {found.priceCount > 0 && (
                <p>
                  {t('prices.summary', { n: found.priceCount, count: f.num(found.priceCount), shops: found.shopCount })}
                  {found.lastSeenOn && ` ${t('prices.read', { when: words.seen(found.lastSeenOn) })}`} {t('prices.delivery')}
                </p>
              )}
              {validOn && found.valid && <p>{t('prices.validCount', { day: f.dayMonth(found.valid.day), until: f.num(found.valid.until), before: f.num(found.valid.endsBefore), none: f.num(found.valid.noDay) })}</p>}
              {validOn && !found.valid && found.total > 0 && <p>{t('prices.noDays')}</p>}
              {found.withoutKnownSizes > 0 && <p>{t('prices.withoutSizes', { n: found.withoutKnownSizes })}</p>}
              {collection && !all && found.hiddenByMine > 0 && (
                <p>
                  {t('mine.only', { n: found.hiddenByMine, count: f.num(found.hiddenByMine) })}{' '}
                  <button type="button" className={linkClass} onClick={() => set({ mine: '0' })}>
                    {t('mine.all')}
                  </button>{' '}
                  <Link to="/settings/shops" className={linkClass}>
                    {t('mine.change')}
                  </Link>
                </p>
              )}
              {collection && all && (
                <p>
                  {t('mine.everything')}{' '}
                  <button type="button" className={linkClass} onClick={() => set({ mine: '' })}>
                    {t('mine.back')}
                  </button>
                </p>
              )}
              {[...new Set(found.cut.map((x) => x.shop))].map((shop) => {
                const [first, ...others] = found.cut.filter((x) => x.shop === shop)
                return (
                  <p key={shop}>
                    {others.length > 0
                      ? t('prices.cutLists', { shop, n: others.length + 1 })
                      : first.total !== null
                        ? t('prices.cut', { shop, read: first.pagesRead, total: first.total })
                        : t(first.pagesRead === 1 ? 'prices.cutPage' : 'prices.cutOpen', { shop, read: first.pagesRead })}
                  </p>
                )
              })}
              <StoppedShops prices={found} />
            </div>
            {found.lines.length > 0 ? (
              <>
                <ShopLines lines={found.lines} byUnit={order === 'unit'} noSizeCount={found.noSizeCount} full={full} />
                <Pager
                  page={found.page}
                  pageSize={found.pageSize}
                  total={found.total}
                  onPage={(next) => {
                    set({ page: String(next) })
                    window.scrollTo(0, 0)
                  }}
                />
                {order === 'unit' && lines.some((x) => x.section === 'current') && <p className="text-sm text-muted">{t('prices.unitNote')}</p>}
              </>
            ) : (
              <NoPrices data={found} kind={chosen} part={part} filters={[...unseen, ...filters]} />
            )}
          </div>
        )}
      </Loaded>
    </div>
  )
}

/** Remembers how the customer likes lists of this group. Quietly: the list has changed already. */
function useLike(settings: ShopSettings | undefined, group: string) {
  const save = useSaveShopSettings()
  return (liked: Omit<ShopOrder, 'group'>) => {
    if (!settings) return
    save.mutate(({ orders }) => {
      const others = orders.filter((x) => x.group !== group)
      return { orders: liked.order || liked.full ? [...others, { group, ...liked }] : others }
    })
  }
}

/** The shops of this list that do not let us read them any more. Their prices stay, with their date. */
function StoppedShops({ prices }: { prices: ShopPricesDto }) {
  const { t, f } = useI18n()
  const shops = useShops().data?.shops ?? []
  const sources = useSources().data ?? []
  const here = shops.filter((s) => prices.shops.some((x) => x.value === s.code))
  return sources
    .filter((s) => s.group === 'shop' && s.blockedAt && here.some((x) => x.sourceCode === s.code))
    .map((s) => (
      <p key={s.code}>
        {t('prices.stopped', { site: s.name, day: f.date(s.blockedAt!) })}{' '}
        <Link to="/settings/sites" className={linkClass}>
          {t('status.why')}
        </Link>
      </p>
    ))
}

/** Which kind brings the first prices of a part of New Year. */
const PART_KIND: Record<string, string> = { tree: 'new-year', table: 'cola', presents: 'toys', warm: 'jackets' }

/** Nothing here: the true reason, and what works now. */
function NoPrices({ data, kind, part, filters }: { data: ShopPricesDto; kind: ShopKindDto | undefined; part: string | undefined; filters: Filter[] }) {
  const { t, f } = useI18n()
  const { set } = useFilterParams()
  const reading = useShops().data?.reading
  const ofPart = useShopPrices({ kind: part && PART_KIND[part] }, part !== undefined && filters.length === 0)
  const planned = data.planned ?? (part ? ofPart.data?.planned : null)
  if (filters.length > 0)
    return (
      <EmptyState
        title={filters.every((x) => x.key === 'mine') ? t('mine.hidesAll') : t('prices.nothing', { filters: filters.map((x) => x.text).join(', ') })}
        action={filters.map((x) => (
          <Button key={x.key} onClick={() => set({ [x.key]: x.without ?? '' })}>
            {x.key === 'mine' ? t('mine.all') : t('product.without', { filter: x.text })}
          </Button>
        ))}
      >
        {data.withoutKnownSizes > 0 && t('prices.withoutSizes', { n: data.withoutKnownSizes })}
      </EmptyState>
    )
  return (
    <div className="space-y-4">
      {reading && !kind?.noReader && <NoPricesYet reading={reading} />}
      <EmptyState title={t(kind?.noReader ? 'prices.noReader' : 'prices.none')} action={<TypePriceLink />}>
        <p>{kind?.noReader ? t('prices.noReaderText') : planned ? t('prices.planned', { shop: planned.shop, day: f.dayMonth(planned.on) }) : t('prices.noneText')}</p>
        {kind && (
          <p className="mt-2 flex flex-wrap justify-center gap-x-4 text-sm">
            <Link to={`/second-hand?q=${encodeURIComponent(kind.name)}`} className={linkClass}>
              {t('shopSearch.secondHand')}
            </Link>
          </p>
        )}
      </EmptyState>
    </div>
  )
}
