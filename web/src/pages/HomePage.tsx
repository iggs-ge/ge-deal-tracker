import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { isRunning, useLiveChecks, useSearch } from '../api/hooks'
import type { CategoryNodeDto, ListingSummaryDto, LiveCheckDto, SearchDto } from '../api/types'
import { Discovery } from '../components/Discovery'
import { isRefused, ListingPrice, Meta, useCount, useDomain } from '../components/domain'
import { Icon } from '../components/icons'
import { Tile, withListingsFirst } from '../components/Tiles'
import { Button, EmptyState, linkClass, Loaded, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { nodePath, productPath } from '../lib/products'
import { useDraft, useFilterParams } from '../lib/useParams'

/** The first question of every customer, and the best answers the app has. */
export function HomePage() {
  const { t } = useI18n()
  const navigate = useNavigate()
  const { get, set } = useFilterParams()
  const q = get('q').trim()
  const [draft, setDraft] = useDraft(get('q'), (value) => set({ q: value }))
  const search = useSearch(q)

  return (
    <Page title={t('home.title')}>
      <form
        role="search"
        className="relative -mt-3"
        onSubmit={(e) => {
          e.preventDefault()
          // Enter opens the first answer. While it is still being looked for, the list appears by itself.
          const first = search.data && draft.trim() === q && !search.isPlaceholderData ? firstPath(search.data) : null
          if (first) void navigate(first)
        }}
      >
        <label htmlFor="home-search" className="sr-only">
          {t('home.title')}
        </label>
        <Icon name="search" className="pointer-events-none absolute top-1/2 left-4 size-5 -translate-y-1/2 text-muted" />
        <input
          id="home-search"
          type="search"
          value={draft}
          maxLength={200}
          autoComplete="off"
          placeholder={t('home.placeholder')}
          onChange={(e) => setDraft(e.target.value)}
          className="min-h-13 w-full rounded-2xl border border-edge bg-surface pr-4 pl-12 text-lg shadow-card placeholder:text-muted"
        />
      </form>
      {q.length > 1 ? (
        <Loaded query={search} rows={2}>
          {(data) => <Results q={q} data={data} />}
        </Loaded>
      ) : (
        <>
          <MyChecks />
          <div className="space-y-2">
            <Places />
            <WhatWeSee />
          </div>
          <Discovery />
        </>
      )}
    </Page>
  )
}

const DAY = 86_400_000
const isRecent = (check: LiveCheckDto) => isRunning(check) || Date.now() - new Date(check.createdAt).getTime() < DAY

/** A check goes on when the customer leaves it, so this is the way back. Saved ones are on the watch list after a day. */
function MyChecks() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const checks = (useLiveChecks().data ?? []).filter(isRecent)
  if (checks.length === 0) return null
  const row = (check: LiveCheckDto) => {
    const node = domain.node(check.query.categoryCode)
    return (
      <Hit
        key={check.id}
        to={`/checks/${check.id}`}
        name={node ? domain.fullName(check.query, node) : check.name}
        note={[t(`live.status.${check.status}`), !isRunning(check) && check.expiresAt !== null && t('live.expires', { when: f.dateTime(check.expiresAt) })]}
      />
    )
  }
  return (
    <Section title={t('live.yours')}>
      <RowList>{checks.slice(0, 2).map(row)}</RowList>
      {checks.length > 2 && (
        <details className="mt-3">
          <summary className={`w-fit text-sm ${linkClass}`}>{t('live.older', { n: checks.length - 2 })}</summary>
          <div className="mt-3">
            <RowList>{checks.slice(2).map(row)}</RowList>
          </div>
        </details>
      )}
    </Section>
  )
}

/** The first result in the order of the page. */
function firstPath({ link, choices, products, categories, listings }: SearchDto) {
  if (link) return `/listings/${link.id}`
  if (choices[0]) return productPath(choices[0])
  if (products[0]) return productPath(products[0])
  if (categories[0]) return nodePath(categories[0])
  return listings[0] ? `/listings/${listings[0].id}` : null
}

const FEW = 6
const NAMED = 4

function Places() {
  const { t } = useI18n()
  const domain = useDomain()
  const [all, setAll] = useState(false)
  const places = domain.children(null)
  const sorted = all ? places : withListingsFirst(places)
  return (
    <section aria-label={t('home.places')}>
      <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3 sm:gap-3 xl:grid-cols-6">
        {(all ? sorted : sorted.slice(0, FEW)).map((node, i) => (
          // On a phone the good deals have to fit on the first screen too.
          <li key={node.code} className={!all && i >= 4 ? 'max-sm:hidden' : undefined}>
            <Tile node={node} />
          </li>
        ))}
      </ul>
      {places.length > FEW && (
        <Button kind="plain" className="mt-1" aria-expanded={all} onClick={() => setAll(!all)}>
          {all ? t('home.fewer') : t('home.all', { n: places.length })}
        </Button>
      )}
    </section>
  )
}

/** Where we never knew the place on the site, nothing has stopped. */
const isLost = (node: CategoryNodeDto) => isRefused(node) && node.sites.some((s) => s.health === 'blocked' && s.categoryKnown)

/** So that nobody takes our picture for the whole market, or an empty list for "no offers". */
function WhatWeSee() {
  const { t, f, label } = useI18n()
  const domain = useDomain()
  const places = domain.children(null)
  if (places.length === 0) return null
  // A whole part of the market, or what is refused inside it.
  const stopped = places.flatMap((x) => (isLost(x) ? [x] : domain.children(x.code).filter(isLost))).map(label)
  const named = stopped.slice(0, NAMED).join(', ')
  const seen = places.filter((x) => x.listingCount > 0)
  const listings = seen.reduce((sum, x) => sum + x.listingCount, 0)
  return (
    <div className="max-w-[70ch] space-y-1 text-sm text-muted">
      {stopped.length > 0 && (
        <p>
          {t('home.stopped', { places: stopped.length > NAMED ? t('home.stoppedMore', { places: named, n: stopped.length - NAMED }) : named })}{' '}
          <Link to="/settings/sites" className={linkClass}>
            {t('noDeal.sites')}
          </Link>
        </p>
      )}
      <p>
        {seen.length === 0 ? t('home.seeNothing') : t('home.see', { count: f.num(listings), n: seen.length, total: places.length })}{' '}
        <Link to="/categories" className={linkClass}>
          {t('home.seeLink')}
        </Link>
      </p>
    </div>
  )
}

function Results({ q, data }: { q: string; data: SearchDto }) {
  const { t, f, label } = useI18n()
  const count = useCount()
  const domain = useDomain()
  const { link, choices, products, categories, listings } = data

  if (!link && choices.length + products.length + categories.length + listings.length === 0) {
    return (
      <div className="space-y-6">
        <EmptyState title={t('search.nothingTitle', { q })}>{t('search.nothing')}</EmptyState>
        <Section title={t('search.choose')}>
          <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3 sm:gap-3 xl:grid-cols-6">
            {domain.children(null).map((node) => (
              <li key={node.code}>
                <Tile node={node} />
              </li>
            ))}
          </ul>
        </Section>
      </div>
    )
  }

  return (
    <div className="space-y-8">
      {link && (
        <Section title={t('search.link')}>
          <ListingHits listings={[link]} />
        </Section>
      )}
      {choices.length > 0 && (
        <Section title={t('search.choices')} hint={t('search.choicesHint')}>
          <RowList>
            {choices.map((query) => {
              const node = domain.node(query.categoryCode)
              if (!node) return null
              const { name, kind, rest } = domain.queryName(query, node)
              return <Hit key={productPath(query)} to={productPath(query)} name={name} note={[kind !== name && kind, ...rest.map((x) => `${x.label}: ${x.text}`)]} />
            })}
          </RowList>
        </Section>
      )}
      {products.length > 0 && (
        <Section title={t('search.products')}>
          <RowList>
            {products.map((x) => (
              <Hit
                key={x.id}
                to={productPath(x)}
                name={domain.productName(x, x.name)}
                note={[
                  t('count.listings', { n: x.activeCount, count: f.num(x.activeCount) }),
                  x.goodDealCount > 0 && t('count.goodDeals', { n: x.goodDealCount }),
                  x.checkFirstCount > 0 && t('count.checkFirst', { n: x.checkFirstCount }),
                  x.lowestPriceGel !== null && t('filter.from', { value: f.gel(x.lowestPriceGel) }),
                ]}
              />
            ))}
          </RowList>
        </Section>
      )}
      {categories.length > 0 && (
        <Section title={t('search.categories')}>
          <RowList>
            {categories.map((node) => (
              <Hit
                key={node.code}
                to={nodePath(node)}
                name={label(node)}
                note={[
                  node.parentCode && domain.nodeLabel(node.parentCode),
                  count(node),
                ]}
              />
            ))}
          </RowList>
        </Section>
      )}
      {listings.length > 0 && (
        <Section
          title={t('search.listings')}
          actions={
            <Link to={`/listings?q=${encodeURIComponent(q)}`} className={`text-sm ${linkClass}`}>
              {t('search.allListings')}
            </Link>
          }
        >
          <ListingHits listings={listings} />
        </Section>
      )}
    </div>
  )
}

function Hit({ to, name, note }: { to: string; name: string; note: (string | null | false)[] }) {
  return (
    <li>
      <Link to={to} className="flex items-center justify-between gap-4 px-4 py-3 hover:bg-well sm:px-5">
        <span className="min-w-0">
          <span className="block font-medium break-words">{name}</span>
          <Meta items={note} />
        </span>
        <Icon name="forward" className="size-4 text-muted" />
      </Link>
    </li>
  )
}

function ListingHits({ listings }: { listings: ListingSummaryDto[] }) {
  const { f } = useI18n()
  const domain = useDomain()
  return (
    <RowList>
      {listings.map((x) => (
        <li key={x.id}>
          <Link to={`/listings/${x.id}`} className="flex items-start justify-between gap-4 px-4 py-3 hover:bg-well sm:px-5">
            <div className="min-w-0">
              <p className="font-medium break-words">{domain.listingName(x)}</p>
              <Meta items={[...domain.facts(x), x.city && f.place(x.city), domain.sourceName(x.sourceCode)]} />
            </div>
            <div className="text-right">
              <ListingPrice listing={x} />
            </div>
          </Link>
        </li>
      ))}
    </RowList>
  )
}
