import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef } from 'react'
import { Link, Navigate, NavLink, Outlet, Route, Routes, useLocation, useParams } from 'react-router'
import { useFocusTargets, useStatus } from './api/hooks'
import { SaveLink, useDomain } from './components/domain'
import { Icon, type IconName } from './components/icons'
import { Preferences } from './components/Preferences'
import { ShopSearch } from './components/SearchForm'
import { ButtonLink, EmptyState, linkClass, Page, Tag, useErrorText } from './components/ui'
import { UpdatesBadge } from './components/UpdateNow'
import { useI18n, type Key } from './i18n'
import { AddPricePage } from './pages/AddPricePage'
import { AddShopPage } from './pages/AddShopPage'
import { AlertsPage } from './pages/AlertsPage'
import { CategoryPage } from './pages/CategoryPage'
import { CheckPage } from './pages/CheckPage'
import { DataPage } from './pages/DataPage'
import { DealCheckPage } from './pages/DealCheckPage'
import { FlipsPage } from './pages/FlipsPage'
import { HomePage } from './pages/HomePage'
import { ListingPage } from './pages/ListingPage'
import { ListingsPage } from './pages/ListingsPage'
import { LiveCheckPage } from './pages/LiveCheckPage'
import { MarketGroupPage, MarketPage } from './pages/MarketPage'
import { MyListPage } from './pages/MyListPage'
import { NewFindsPage } from './pages/NewFindsPage'
import { NewYearPage } from './pages/NewYearPage'
import { BriefPage } from './pages/BriefPage'
import { BudgetPage } from './pages/BudgetPage'
import { NichePage, NichesPage } from './pages/NichesPage'
import { ProductPage } from './pages/ProductPage'
import { ResellPage } from './pages/ResellPage'
import { SavePage } from './pages/SavePage'
import { SecondHandPage } from './pages/SecondHandPage'
import { MoneySettingsPage, SettingsPage } from './pages/SettingsPage'
import { FindPage, ShopKindPage } from './pages/FindPage'
import { OffersPage } from './pages/OffersPage'
import { ShopProductPage } from './pages/ShopProductPage'
import { ShopsPage } from './pages/ShopsPage'
import { SitesPage } from './pages/SitesPage'
import { UnsortedPage } from './pages/UnsortedPage'
import { WantToSeePage } from './pages/WantToSeePage'
import { WatchEditorPage } from './pages/WatchEditorPage'
import { WatchPage } from './pages/WatchPage'
import { WhenToBuyPage } from './pages/WhenToBuyPage'

/** The customer's questions, in the order they come up. Everything technical is behind the last one. */
const menu: { to: string; icon: IconName; label: Key }[] = [
  { to: '/', icon: 'home', label: 'nav.home' },
  { to: '/shops', icon: 'bag', label: 'nav.shops' },
  { to: '/second-hand', icon: 'deals', label: 'nav.secondHand' },
  { to: '/my-list', icon: 'list', label: 'nav.myList' },
  { to: '/settings', icon: 'settings', label: 'nav.settings' },
]

/** Pages that begin with a search of their own. */
const WITH_SEARCH = ['/', '/shops', '/second-hand']

export function App() {
  return (
    <Routes>
      <Route element={<Shell />}>
        <Route index element={<HomePage />} />
        <Route path="shops" element={<ShopsPage />} />
        <Route path="shops/find" element={<FindPage />} />
        <Route path="shops/kind/:code" element={<ShopKindPage />} />
        <Route path="shops/offers" element={<OffersPage />} />
        <Route path="shops/new-year/:part?" element={<NewYearPage />} />
        <Route path="shops/products/:id" element={<ShopProductPage />} />
        <Route path="shops/add" element={<AddPricePage />} />
        <Route path="second-hand" element={<SecondHandPage />} />
        <Route path="my-list" element={<MyListPage />} />
        <Route path="new" element={<NewFindsPage />} />
        <Route path="products" element={<ProductPage />} />
        <Route path="categories/:code?" element={<CategoryPage />} />
        <Route path="checks/:id" element={<LiveCheckPage />} />
        <Route path="listings" element={<ListingsPage />} />
        <Route path="listings/:id" element={<ListingPage />} />
        <Route path="save-page" element={<SavePage />} />
        <Route path="check" element={<CheckPage />} />
        <Route path="check/:id" element={<DealCheckPage />} />
        <Route path="market" element={<MarketPage />} />
        <Route path="market/:groupId" element={<MarketGroupPage />} />
        <Route path="flips" element={<FlipsPage />} />
        <Route path="resell" element={<ResellPage />} />
        <Route path="resell/budget" element={<BudgetPage />} />
        <Route path="brief" element={<BriefPage />} />
        <Route path="resell/when" element={<WhenToBuyPage />} />
        <Route path="resell/niches" element={<NichesPage />} />
        <Route path="resell/niches/:key" element={<NichePage />} />
        <Route path="settings" element={<SettingsPage />} />
        <Route path="settings/shops" element={<WantToSeePage />} />
        <Route path="settings/watch" element={<WatchPage />} />
        <Route path="settings/watch/:id" element={<WatchEditorPage />} />
        <Route path="settings/alerts" element={<AlertsPage />} />
        <Route path="settings/sites" element={<SitesPage />} />
        <Route path="settings/sites/add" element={<AddShopPage />} />
        <Route path="settings/sites/unsorted" element={<UnsortedPage />} />
        <Route path="settings/money" element={<MoneySettingsPage />} />
        <Route path="settings/data" element={<DataPage />} />

        {/* Addresses of earlier versions. They are in bookmarks and in sent messages. */}
        <Route path="ideas" element={<Moved to="/second-hand" />} />
        <Route path="ideas/:id" element={<Moved to="/market" />} />
        <Route path="deals" element={<Moved to="/new" />} />
        <Route path="focus" element={<Moved to="/settings/watch" />} />
        <Route path="focus/new" element={<Moved to="/second-hand" />} />
        <Route path="focus/:id" element={<Moved to="/settings/watch" />} />
        <Route path="explore" element={<Moved to="/listings" />} />
        <Route path="sources" element={<Moved to="/settings/sites" />} />
        <Route path="rules" element={<Moved to="/settings/alerts" />} />
        <Route path="*" element={<UnknownPage />} />
      </Route>
    </Routes>
  )
}

function Moved({ to }: { to: string }) {
  const { id } = useParams()
  const { search } = useLocation()
  return <Navigate replace to={`${id ? `${to}/${id}` : to}${search}`} />
}

function UnknownPage() {
  const { t } = useI18n()
  return (
    <Page title={t('error.noPage')}>
      <EmptyState
        title={t('error.noPageText')}
        action={
          <ButtonLink kind="primary" to="/">
            {t('nav.home')}
          </ButtonLink>
        }
      />
    </Page>
  )
}

function Shell() {
  const { t } = useI18n()
  const { pathname } = useLocation()
  const main = useRef<HTMLElement>(null)
  const previousPath = useRef(pathname)
  useRefreshAfterJobs()

  // Keyboard and screen reader users start at the new page, not at the old link.
  useEffect(() => {
    if (previousPath.current === pathname) return
    previousPath.current = pathname
    window.scrollTo(0, 0)
    main.current?.focus({ preventScroll: true })
  }, [pathname])

  return (
    <div className="lg:grid lg:min-h-dvh lg:grid-cols-[15rem_minmax(0,1fr)]">
      <a href="#main" className="sr-only rounded-full bg-accent px-4 py-2 text-white focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50">
        {t('nav.skip')}
      </a>

      <aside className="sticky top-0 hidden h-dvh flex-col overflow-y-auto border-r border-line px-3 py-6 lg:flex">
        <Link to="/" className="px-3 text-lg font-semibold">
          GE Deal Tracker
        </Link>
        <nav aria-label={t('nav.label')} className="mt-6 flex-1">
          <ul className="space-y-0.5">
            {menu.map((item) => (
              <li key={item.to}>
                <NavLink
                  to={item.to}
                  end={item.to === '/'}
                  className={({ isActive }) =>
                    `flex items-center gap-3 rounded-lg px-3 py-2 text-[15px] font-medium transition-colors ${isActive ? 'bg-accent text-white' : 'hover:bg-line/60'}`
                  }
                >
                  <Icon name={item.icon} />
                  {t(item.label)}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
        <div className="mt-6 space-y-4 px-3">
          <CollectingStatus />
          <Preferences />
        </div>
      </aside>

      <div className="min-w-0">
        <header className="sticky top-0 z-30 border-b border-line bg-canvas/85 backdrop-blur-xl lg:static lg:border-0 lg:bg-transparent lg:backdrop-blur-none">
          <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 px-4 py-2 sm:px-8 lg:justify-end lg:px-12 lg:pt-5 lg:pb-0">
            <Link to="/" className="font-semibold whitespace-nowrap lg:hidden">
              GE Deal Tracker
            </Link>
            <span className="flex items-center gap-1 sm:gap-3">
              {!WITH_SEARCH.includes(pathname) && (
                <>
                  <span className="hidden w-72 sm:block">
                    <ShopSearch small results="/" />
                  </span>
                  <Link to="/" aria-label={t('suggest.anywhere')} className="grid size-11 place-items-center rounded-full text-muted hover:text-ink sm:hidden">
                    <Icon name="search" />
                  </Link>
                </>
              )}
              <UpdatesBadge />
              <NewFindsLink />
            </span>
          </div>
        </header>
        <main id="main" ref={main} tabIndex={-1} className="mx-auto w-full max-w-6xl px-4 pt-5 pb-28 sm:px-8 sm:pt-7 lg:px-12 lg:pt-3 lg:pb-16">
          <Outlet />
        </main>
      </div>

      <nav
        aria-label={t('nav.label')}
        className="fixed inset-x-0 bottom-0 z-40 border-t border-line bg-surface/85 pb-[env(safe-area-inset-bottom)] backdrop-blur-xl lg:hidden"
      >
        <ul className="grid grid-cols-5 py-1">
          {menu.map((item) => (
            <li key={item.to} className="min-w-0">
              <NavLink
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) => `flex w-full flex-col items-center gap-0.5 rounded-lg py-1.5 text-center text-[11px] leading-tight font-medium max-[400px]:text-[10px] ${isActive ? 'text-link' : 'text-muted'}`}
              >
                <Icon name={item.icon} className="size-6" />
                {t(item.label)}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
    </div>
  )
}

/** What both lists found since the customer looked last. On every page, so it cannot be missed. */
function NewFindsLink() {
  const { t, f } = useI18n()
  const status = useStatus().data
  const count = status && status.newDealCount + status.newShopFindCount
  return (
    <NavLink
      to="/new"
      className={({ isActive }) =>
        `inline-flex min-h-9 items-center gap-1.5 rounded-full px-3 whitespace-nowrap text-sm font-medium ${count && !isActive ? 'bg-accent text-white hover:bg-accent-press' : 'text-muted hover:text-ink'}`
      }
    >
      <Icon name="bell" className="size-4.5" />
      {count === undefined ? (
        <span className="max-sm:sr-only">{t('new.title')}</span>
      ) : count > 0 ? (
        <>
          <span className="sm:hidden">{t('new.linkShort', { count: f.num(count) })}</span>
          <span className="max-sm:hidden">{t('new.link', { n: count, count: f.num(count) })}</span>
        </>
      ) : (
        <span className="max-sm:sr-only">{t('new.linkNone')}</span>
      )}
    </NavLink>
  )
}

/** A few quiet lines that answer "is it working?". */
function CollectingStatus() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const status = useStatus()
  const targets = useFocusTargets().data
  const errorText = useErrorText()

  if (status.isError) return <Tag tone="bad">{errorText(status.error)}</Tag>
  if (!status.data) return null
  const { runningJob, listingCount, shopPriceCount, usdRate, blockedSources, lastNewListingAt } = status.data
  const [kind, id] = (runningJob ?? '').replace('shopday', 'shopverdicts').split(':')
  const target = targets?.find((x) => String(x.id) === id)?.name
  const jobText =
    (kind === 'focus' || kind === 'sweep') && target
      ? t(`job.${kind}`, { name: target })
      : kind === 'rates' || kind === 'check' || kind === 'rotation' || kind === 'livecheck' || kind === 'backup' || kind === 'evidence' || kind === 'shops' || kind === 'shopverdicts' || kind === 'facts'
        ? t(`job.${kind}`)
        : t('job.other')

  return (
    <div className="space-y-1 text-sm text-muted">
      {runningJob && (
        <p className="flex gap-2 text-ink">
          <span aria-hidden="true" className="mt-1.5 size-2 shrink-0 animate-pulse rounded-full bg-series" />
          {kind === 'livecheck' && id ? (
            <Link to={`/checks/${id}`} className={linkClass}>
              {jobText}
            </Link>
          ) : (
            jobText
          )}
        </p>
      )}
      <p>{t('status.listings', { n: listingCount, count: f.num(listingCount) })}</p>
      {shopPriceCount > 0 && <p>{t('status.shopPrices', { n: shopPriceCount, count: f.num(shopPriceCount) })}</p>}
      {lastNewListingAt && <p>{t('status.newest', { when: f.relative(lastNewListingAt) })}</p>}
      {blockedSources.length > 0 && (
        <p>
          {t('status.stopped', { sites: domain.siteNames(blockedSources) })}{' '}
          <Link to="/settings/sites" className={linkClass}>
            {t('status.why')}
          </Link>{' '}
          <SaveLink sources={blockedSources} />
        </p>
      )}
      {usdRate !== null && <p>{t('status.rate', { rate: f.num(usdRate, 4) })}</p>}
    </div>
  )
}

/** When the worker finishes something, the numbers on screen are old. */
function useRefreshAfterJobs() {
  const client = useQueryClient()
  const job = useStatus().data?.runningJob
  const previous = useRef(job)
  useEffect(() => {
    if (previous.current && previous.current !== job) {
      void client.invalidateQueries({ predicate: (query) => query.queryKey[0] !== '/status' })
    }
    previous.current = job
  }, [job, client])
}
