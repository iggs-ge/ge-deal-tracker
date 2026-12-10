import { Link } from 'react-router'
import type { ListingSummaryDto, SearchDto } from '../api/types'
import { useI18n } from '../i18n'
import { isWebUrl } from '../lib/listing'
import { nodePath, productPath } from '../lib/products'
import { ListingPrice, Meta, SAVE_SITES, SaveLink, SiteTitle, useCount, useDomain } from './domain'
import { Icon } from './icons'
import { Tile } from './Tiles'
import { ButtonLink, EmptyState, linkClass, RowList, Section } from './ui'

export const isAddress = (text: string) => isWebUrl(text) || /^[\w.-]+\.ge\//i.test(text)
/** Check a price with Brand and Model from the search words (docs/PLAN_0.12.md, section 6, finding 2). An address is no words. */
export const checkWordsPath = (q: string) => (q.trim().length > 1 && !isAddress(q) ? `/check?q=${encodeURIComponent(q.trim())}` : '/check')

/** The first result in the order of the page. The words inside an address mean nothing. */
export function firstPath(q: string, { link, choices, products, categories, listings }: SearchDto) {
  if (link) return `/listings/${link.id}`
  if (isAddress(q)) return null
  if (choices[0]) return productPath(choices[0])
  if (products[0]) return productPath(products[0])
  if (categories[0]) return nodePath(categories[0])
  return listings[0] ? `/listings/${listings[0].id}` : null
}

export const isNothing = ({ link, choices, products, categories, listings }: SearchDto) => !link && choices.length + products.length + categories.length + listings.length === 0

/** What the second-hand market knows about some words. */
export function SecondHandResults({ q, data }: { q: string; data: SearchDto }) {
  const { t, f } = useI18n()
  const count = useCount()
  const domain = useDomain()
  const { link, choices, products, categories, listings } = data

  if (!link && isAddress(q))
    return (
      <EmptyState
        title={t('search.linkTitle')}
        action={
          <>
            <ButtonLink kind="primary" to="/check">
              {t('nav.check')}
            </ButtonLink>
            <SaveLink button sources={SAVE_SITES} />
          </>
        }
      >
        {t('search.linkText')}
      </EmptyState>
    )

  if (isNothing(data)) {
    return (
      <div className="space-y-6">
        <EmptyState
          title={t('search.nothingTitle', { q })}
          action={
            <ButtonLink kind="primary" to={checkWordsPath(q)}>
              {t('nav.check')}
            </ButtonLink>
          }
        >
          {t('search.nothing')}
        </EmptyState>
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
                name={node.label}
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

export function Hit({ to, name, note }: { to: string; name: string; note: (string | null | false)[] }) {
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
              <SiteTitle listing={x} name={domain.listingName(x)} />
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
