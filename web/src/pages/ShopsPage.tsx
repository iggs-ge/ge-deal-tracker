import { Link } from 'react-router'
import { useSaveShopSettings, useShopPrices, useShops, useShopSearch, useShopSettings } from '../api/hooks'
import type { ShopDto, ShopSavedSearch } from '../api/types'
import { Meta } from '../components/domain'
import { Icon } from '../components/icons'
import { ShopSearch } from '../components/SearchForm'
import { isAddress } from '../components/SecondHandSearch'
import { DidYouMean, hasAnswer, KindTiles, ShopResults } from '../components/ShopKinds'
import { JudgeDates, NoPricesYet, ShopLines, TypePriceLink, useShopWords } from '../components/shops'
import { useToast } from '../components/toast'
import { UnknownLink } from '../components/UnknownLink'
import { ActionError, ButtonLink, EmptyState, linkClass, Loaded, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { ALL_PRICES, newYearKey, PRICES } from '../lib/shops'
import { useFilterParams } from '../lib/useParams'

const FEW = 5

/** New goods of all shops: search, kinds, offers, and how old the prices of each shop are. */
export function ShopsPage() {
  const { t } = useI18n()
  const q = useFilterParams().get('q').trim()
  const shops = useShops()
  const search = useShopSearch(q)
  return (
    <Page
      title={t('nav.shops')}
      actions={
        <>
          {shops.data?.newYear && <ButtonLink to="/shops/new-year">{t(newYearKey())}</ButtonLink>}
          <ButtonLink to="/resell">{t('resell.page')}</ButtonLink>
          <ButtonLink to="/shops/add">{t('typed.add')}</ButtonLink>
        </>
      }
    >
      <ShopSearch results="/shops/find" />
      {q.length > 1 && <DidYouMean q={q} results="/shops" />}
      {q.length > 1 ? (
        <Loaded query={search} rows={2}>
          {(data) => (hasAnswer(data) ? <ShopResults q={q} data={data} /> : isAddress(q) ? <UnknownLink url={q} /> : <NothingInShops q={q} />)}
        </Loaded>
      ) : (
        <Loaded query={shops}>
          {(data) => (
            <div className="space-y-8">
              <NoPricesYet reading={data.reading} />
              <SavedSearches />
              <KindTiles />
              <OffersNow />
              <ShopList shops={data.shops} />
            </div>
          )}
        </Loaded>
      )}
    </Page>
  )
}

function NothingInShops({ q }: { q: string }) {
  const { t } = useI18n()
  return (
    <div className="space-y-6">
      <EmptyState
        title={t('search.nothingTitle', { q })}
        action={
          <>
            <ButtonLink kind="primary" to={`/shops/add?q=${encodeURIComponent(q)}`}>
              {t('typed.add')}
            </ButtonLink>
            <ButtonLink to={`/second-hand?q=${encodeURIComponent(q)}`}>{t('shopSearch.secondHand')}</ButtonLink>
          </>
        }
      >
        {t('shopSearch.nothing')}
      </EmptyState>
      <KindTiles />
    </div>
  )
}

/** Lists that the customer saved under a name. */
function SavedSearches() {
  const { t } = useI18n()
  const toast = useToast()
  const settings = useShopSettings().data
  const save = useSaveShopSettings()
  if (!settings || settings.savedSearches.length === 0) return null
  /** Its block on Home goes with it. "Undo" brings both back to their places. */
  function remove(search: ShopSavedSearch) {
    const at = settings!.savedSearches.indexOf(search)
    const blockAt = settings!.blocks.findIndex((b) => b.code === 'search' && b.value === search.name)
    const block = settings!.blocks.slice(blockAt, blockAt + 1)
    save.mutate(
      (now) => ({ savedSearches: now.savedSearches.filter((s) => s.name !== search.name), blocks: now.blocks.filter((b) => b.code !== 'search' || b.value !== search.name) }),
      {
        onSuccess: () =>
          toast({
            text: t('saved.removed'),
            actions: [{ label: t('common.undo'), run: () => save.mutate((now) => ({ savedSearches: now.savedSearches.toSpliced(at, 0, search), blocks: now.blocks.toSpliced(blockAt, 0, ...block) })) }],
          }),
      },
    )
  }
  return (
    <Section title={t('saved.title')}>
      <ul className="flex flex-wrap gap-2">
        {settings.savedSearches.map((x) => (
          <li key={x.name} className="inline-flex max-w-full items-center rounded-full bg-surface pl-4 shadow-card">
            <Link to={x.path} className="min-w-0 truncate py-2 text-sm font-medium hover:text-link">
              {x.name}
            </Link>
            <button
              type="button"
              aria-label={t('saved.remove', { name: x.name })}
              disabled={save.isPending}
              onClick={() => remove(x)}
              className="grid size-10 shrink-0 place-items-center rounded-full text-muted hover:text-ink"
            >
              <Icon name="close" className="size-3.5" />
            </button>
          </li>
        ))}
      </ul>
      <ActionError error={save.error} />
    </Section>
  )
}

function OffersNow() {
  const { t, f } = useI18n()
  const reading = useShops().data?.reading
  const offers = useShopPrices({ offers: true, mine: true, order: 'best', page: 1 }).data
  if (!offers) return null
  const hidden = offers.hiddenByMine + offers.withoutKnownSizes
  if (offers.lines.length === 0 && hidden === 0) return null
  return (
    <Section
      title={t('offers.title')}
      hint={t('prices.delivery')}
      actions={
        <span className="flex flex-wrap gap-x-5 text-sm">
          <Link to={PRICES} className={linkClass}>
            {t('common.seeAll')}
          </Link>
          <Link to={ALL_PRICES} className={linkClass}>
            {t('offers.allPrices')}
          </Link>
        </span>
      }
    >
      {reading && (
        <div className="mb-3 empty:hidden">
          <JudgeDates reading={reading} />
        </div>
      )}
      {hidden > 0 && (
        <p className="mb-3 flex flex-wrap items-baseline gap-x-4 text-sm text-muted">
          {t('mine.only', { n: hidden, count: f.num(hidden) })}{' '}
          <Link to={`${PRICES}?mine=0`} className={linkClass}>
            {t('mine.all')}
          </Link>
          <Link to="/settings/shops" className={linkClass}>
            {t('mine.change')}
          </Link>
        </p>
      )}
      {offers.lines.length > 0 && <ShopLines lines={offers.lines.slice(0, FEW)} />}
    </Section>
  )
}

/** Those with prices. The others are named in one sentence: we know them only from the plan. */
function ShopList({ shops }: { shops: ShopDto[] }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const known = shops.filter((s) => s.seenOn !== null).toSorted((a, b) => b.priceCount - a.priceCount)
  return (
    <Section title={t('shops.list')} actions={<ButtonLink to="/settings/sites">{t('shops.sites')}</ButtonLink>}>
      {known.length > 0 && (
        <RowList>
          {known.map((s) => (
            <li key={s.code} className="flex items-baseline justify-between gap-5 px-4 py-3 sm:px-5">
              <div className="min-w-0">
                <h3 className="font-medium">
                  <Link to={`${ALL_PRICES}&shop=${encodeURIComponent(s.code)}`} className="hover:text-link">
                    {s.name}
                  </Link>
                </h3>
                <Meta items={[t('shop.seen', { when: words.seen(s.seenOn!) }), s.privateUse && t('shop.privateUse')]} />
              </div>
              <p className="text-sm whitespace-nowrap text-muted">{t('count.prices', { n: s.priceCount, count: f.num(s.priceCount) })}</p>
            </li>
          ))}
        </RowList>
      )}
      <p className="mt-3 flex flex-wrap gap-x-4 text-sm text-muted">
        {t('shops.missing')} <TypePriceLink />
        <Link to="/save-page" className={linkClass}>
          {t('save.title')}
        </Link>
      </p>
    </Section>
  )
}
