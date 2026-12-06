import { useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router'
import { isRunning, useCatalog, useCategories, useProductView } from '../api/hooks'
import type { CategoryDto, CategoryNodeDto, ProductQuery, ProductViewDto } from '../api/types'
import { KindList, NormalPrice, OfferLists } from '../components/Answer'
import { Channels, WhereToSell } from '../components/Channels'
import { CheckNowDialog } from '../components/CheckNowDialog'
import { Chip } from '../components/Chip'
import { Freshness, needsMorePages, SaveMore, useDomain } from '../components/domain'
import { Evidence } from '../components/Evidence'
import { FilterField, hasReversed } from '../components/FilterField'
import { Nothing } from '../components/Nothing'
import { BackLink, Button, ButtonLink, Card, EmptyState, linkClass, Loaded, Notice, Page, Section, Skeleton } from '../components/ui'
import { NewInShops } from '../components/ShopKinds'
import { WatchDialog } from '../components/WatchDialog'
import { useI18n } from '../i18n'
import { describeFilters, setFilter, type Filters } from '../lib/filters'
import { checkPath, fieldsFor, nodePath, readFilters } from '../lib/products'
import { useDraft } from '../lib/useParams'

/** Whatever the customer chose, on one page: is there a good deal, what is normal, what is the most to pay, and where to sell it. */
export function ProductPage() {
  const { t } = useI18n()
  const [params, setParams] = useSearchParams()
  const tree = useCategories()
  const catalog = useCatalog()
  const code = params.get('c') ?? ''

  if (!code) return <Navigate replace to="/categories" />
  return (
    <Loaded query={tree}>
      {({ nodes }) => {
        const node = nodes.find((x) => x.code === code)
        const category = catalog.data?.categories.find((x) => x.code === node?.category)
        if (!node)
          return (
            <Page title={t('error.notFoundTitle')}>
              <EmptyState title={t('tree.unknown')} action={<ButtonLink to="/categories">{t('tree.title')}</ButtonLink>} />
            </Page>
          )
        if (node.mixed) return <Navigate replace to={`/categories/${code}`} />
        if (!category) return <Loaded query={catalog}>{() => <Skeleton />}</Loaded>
        return (
          <Product
            key={code}
            node={node}
            category={category}
            filterText={params.get('f') ?? ''}
            onFilters={(f) => setParams(f ? { c: code, f } : { c: code }, { replace: true })}
          />
        )
      }}
    </Loaded>
  )
}

function Product({ node, category, filterText, onFilters }: { node: CategoryNodeDto; category: CategoryDto; filterText: string; onFilters: (text: string) => void }) {
  const { t } = useI18n()
  const domain = useDomain()
  // "From" above "To" is named at its field and not asked: nothing would fit.
  const [draft, setDraft] = useDraft(filterText, (text) => {
    if (!hasReversed(readFilters(text), category)) onFilters(text)
  })
  const [filtersOpen, setFiltersOpen] = useState(false)
  const [dialog, setDialog] = useState<'watch' | 'check' | null>(null)
  const filters = readFilters(draft)
  const query: ProductQuery = { categoryCode: node.code, filters: readFilters(filterText) }
  // The address follows the fields after a short pause. A click must not be faster than that.
  const chosen: ProductQuery = hasReversed(filters, category) ? query : { categoryCode: node.code, filters }
  const view = useProductView(query)
  const { name, rest } = domain.queryName(query, node)
  const children = domain.children(node.code)
  const parent = domain.node(node.parentCode)
  const fields = fieldsFor(node.code, category)
  const count = fields.filter((x) => filters[x.key]).length
  const change = (next: Filters) => setDraft(Object.keys(next).length === 0 ? '' : JSON.stringify(next))
  const data = view.data
  const stopped = data && !data.sites.some((s) => s.health !== 'blocked' && s.health !== 'off')

  return (
    <>
      <BackLink to={parent ? nodePath(parent) : '/second-hand'}>{parent ? parent.label : t('nav.secondHand')}</BackLink>
      <Page
        title={name}
        actions={
          <>
            {data?.focusTargetId != null ? (
              <ButtonLink to={`/settings/watch/${data.focusTargetId}`}>{t('watch.already')}</ButtonLink>
            ) : (
              <Button kind={stopped ? 'secondary' : 'primary'} onClick={() => setDialog('watch')}>
                {t('watch.button')}
              </Button>
            )}
            <Button onClick={() => setDialog('check')}>{t('live.button')}</Button>
          </>
        }
      >
        <div className="space-y-4">
          {children.length > 0 && (
            <nav aria-label={t('tree.inside')} className="flex flex-wrap gap-2">
              {children.map((child) => (
                <Link key={child.code} to={nodePath(child, Object.fromEntries(Object.entries(query.filters).filter(([key]) => key === 'price' || key === 'city')))} className="rounded-full bg-surface px-3.5 py-1.5 text-sm font-medium shadow-card hover:bg-well">
                  {child.label}
                </Link>
              ))}
            </nav>
          )}
          <div className="flex flex-wrap items-center gap-2">
            <Button aria-expanded={filtersOpen} aria-controls="product-filters" onClick={() => setFiltersOpen(!filtersOpen)}>
              {count > 0 ? t('product.filtersCount', { n: count }) : t('product.filters')}
            </Button>
            {rest.map((x) => (
              <Chip key={x.key} text={`${x.label}: ${x.text}`} onRemove={() => change(setFilter(filters, x.key, {}, category))} />
            ))}
            {count > 0 && (
              <Button kind="plain" onClick={() => change({})}>
                {t('common.clearFilters')}
              </Button>
            )}
          </div>
          {filtersOpen && (
            <div id="product-filters">
              <Card>
                <div className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
                  {fields.map((field) => (
                    <FilterField category={category.code}
                      key={field.key}
                      field={field}
                      filters={filters}
                      sites={node.sites.map((s) => s.sourceCode)}
                      onChange={(value) => change(setFilter(filters, field.key, value, category))}
                    />
                  ))}
                </div>
              </Card>
            </div>
          )}
        </div>

        <Loaded query={view}>{(found) => <Answer view={found} category={category} name={name} onFilters={change} onWatch={() => setDialog('watch')} />}</Loaded>
      </Page>
      {dialog === 'watch' && <WatchDialog query={chosen} node={node} sites={data?.sites ?? node.sites} onClose={() => setDialog(null)} />}
      {dialog === 'check' && <CheckNowDialog query={chosen} node={node} onClose={() => setDialog(null)} />}
    </>
  )
}

function Answer({
  view,
  category,
  name,
  onFilters,
  onWatch,
}: {
  view: ProductViewDto
  category: CategoryDto
  name: string
  onFilters: (filters: Filters) => void
  onWatch: () => void
}) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const { normalPrice, groups, recentCheck } = view
  // Without one price for all of them, the kinds come first: the customer has to choose.
  const choose = normalPrice === null && groups.length > 1
  const check = checkPath(view.query)
  // Only limits that are often the reason for an empty page are offered to be dropped.
  const narrow = describeFilters(view.query.filters, category, t, f).filter((x) => ['price', 'title', 'city', 'sellerType', 'mileage', 'customsCleared'].includes(x.key))

  return (
    <div className="space-y-8">
      {recentCheck && (
        <p className="text-sm">
          <Link to={`/checks/${recentCheck.id}`} className={linkClass}>
            {isRunning(recentCheck) ? t('product.checkRunning') : t('product.recentCheck', { when: f.relative(recentCheck.createdAt) })}
          </Link>
        </p>
      )}

      {normalPrice && (
        <NormalPrice price={normalPrice} mostToPayGel={view.mostToPayGel} resaleTime={view.resaleTime} trend={view.trend}>
          {view.judgedCount < view.listingCount && (
            <p className="text-sm text-muted">{t('product.judged', { n: f.num(view.judgedCount), total: f.num(view.listingCount) })}</p>
          )}
        </NormalPrice>
      )}

      {view.emptyReason ? (
        <Nothing
          reason={view.emptyReason}
          name={name}
          sites={view.sites}
          query={view.query}
          withoutWords={view.withoutWordsCount}
          actions={
            <>
              {view.focusTargetId === null && <Button onClick={onWatch}>{t('watch.button')}</Button>}
              {view.emptyReason === 'nothingFound' &&
                narrow.map((x) => (
                  <Button key={x.key} onClick={() => onFilters(setFilter(view.query.filters, x.key, {}, category))}>
                    {t('product.without', { filter: `${x.label}: ${x.text}` })}
                  </Button>
                ))}
            </>
          }
        />
      ) : (
        <>
          {!normalPrice && !choose && <Notice title={t('normal.none')}>{domain.whyNot(view.notEnoughReason, groups[0]?.comparables ?? view.listingCount)}</Notice>}
          {choose && <KindList choose groups={groups} />}
          {view.pricedCount < view.listingCount && <p>{t('product.priced', { n: view.listingCount, count: f.num(view.listingCount), priced: f.num(view.pricedCount) })}</p>}
          {view.others.some(needsMorePages) && <SaveMore />}
          <OfferLists goodDeals={view.goodDeals} goodDealsTotal={view.goodDealsTotal} checkFirst={view.checkFirst} checkFirstTotal={view.checkFirstTotal} others={view.others} said={!normalPrice && !choose ? view.notEnoughReason : null} />
          {!choose && <KindList choose={false} groups={groups} />}
          {view.whereToBuy.length > 0 && (
            <Section title={t('channels.buy')} hint={t('channels.buyHint')}>
              <Channels channels={view.whereToBuy} kind="buy" />
            </Section>
          )}
          <WhereToSell channels={view.whereToSell} resaleTime={view.resaleTime} amounts={view.mostToPayGel !== null} />
        </>
      )}

      <Evidence evidence={view.evidence} />

      <div className="space-y-2">
        <NewInShops words={name} />
        <p className="text-sm">
          <Link to={`${check}&tab=own`} className={linkClass}>
            {view.ownPriceCount > 0 ? t('product.ownPrices', { n: view.ownPriceCount }) : t('product.addOwnPrice')}
          </Link>
        </p>
        <Freshness sites={view.sites} />
      </div>
    </div>
  )
}
