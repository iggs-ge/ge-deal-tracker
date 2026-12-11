import { useQueryClient } from '@tanstack/react-query'
import { lazy, Suspense, useEffect, useRef, type ComponentType } from 'react'
import { Link, Navigate, NavLink, Outlet, Route, Routes, useLocation, useParams } from 'react-router'
import { ApiError } from './api/client'
import { useDashboardToday, useFocusTargets, useMe, useStatus } from './api/hooks'
import { useDomain } from './components/domain'
import { Icon, type IconName } from './components/icons'
import { Preferences } from './components/Preferences'
import { ShopSearch } from './components/SearchForm'
import { ButtonLink, EmptyState, linkClass, Page, Skeleton, Tag, useErrorText } from './components/ui'
import { UpdatesBadge } from './components/UpdateNow'
import { useI18n, type Key } from './i18n'
import { HomePage } from './pages/HomePage'
import { MyListPage } from './pages/MyListPage'
import { FindPage, ShopKindPage } from './pages/FindPage'
import { ShopProductPage } from './pages/ShopProductPage'
import { ShopsPage } from './pages/ShopsPage'
import { SignInPage } from './pages/SignInPage'
import { WatchPage } from './pages/WatchPage'

/**
 * Pages away from the daily path load when they are first opened (docs/PLAN_0.12.md, section 4.3): Buy to resell, Settings and second-hand, and
 * since the task test of 0.12 also Offers, New Year, New finds and I saw a price, to keep the first load under 750 KB. Home, Shops, the search results,
 * the product page and My list stay in the first load. Watch is part of My list, so it stays too.
 */
function lazyPage<K extends string>(load: () => Promise<{ [P in K]: ComponentType }>, name: K) {
  loaders.push(load)
  return lazy(async () => ({ default: (await load())[name] }))
}

const loaders: (() => Promise<unknown>)[] = []

/** Loads every lazy page now. For the tests: a page that loads while a test waits for it can take longer than the test waits. */
export const preloadPages = () => Promise.all(loaders.map((load) => load()))

const AbroadPage = lazyPage(() => import('./pages/AbroadPage'), 'AbroadPage')
const AddShopPage = lazyPage(() => import('./pages/AddShopPage'), 'AddShopPage')
const AlertsPage = lazyPage(() => import('./pages/AlertsPage'), 'AlertsPage')
const ImportPage = lazyPage(() => import('./pages/ImportPage'), 'ImportPage')
const CategoryPage = lazyPage(() => import('./pages/CategoryPage'), 'CategoryPage')
const CheckPage = lazyPage(() => import('./pages/CheckPage'), 'CheckPage')
const DataPage = lazyPage(() => import('./pages/DataPage'), 'DataPage')
const DealCheckPage = lazyPage(() => import('./pages/DealCheckPage'), 'DealCheckPage')
const FlipsPage = lazyPage(() => import('./pages/FlipsPage'), 'FlipsPage')
const ListingPage = lazyPage(() => import('./pages/ListingPage'), 'ListingPage')
const ListingsPage = lazyPage(() => import('./pages/ListingsPage'), 'ListingsPage')
const LiveCheckPage = lazyPage(() => import('./pages/LiveCheckPage'), 'LiveCheckPage')
const BriefPage = lazyPage(() => import('./pages/BriefPage'), 'BriefPage')
const BudgetPage = lazyPage(() => import('./pages/BudgetPage'), 'BudgetPage')
const ImportIdeasPage = lazyPage(() => import('./pages/ImportIdeasPage'), 'ImportIdeasPage')
const IdeasResultsPage = lazyPage(() => import('./pages/IdeasResultsPage'), 'IdeasResultsPage')
const BooksPage = lazyPage(() => import('./pages/BooksPage'), 'BooksPage')
const BooksYearPage = lazyPage(() => import('./pages/BooksYearPage'), 'BooksYearPage')
const SellPage = lazyPage(() => import('./pages/SellPage'), 'SellPage')
const ProductPage = lazyPage(() => import('./pages/ProductPage'), 'ProductPage')
const ResellPage = lazyPage(() => import('./pages/ResellPage'), 'ResellPage')
const SavePage = lazyPage(() => import('./pages/SavePage'), 'SavePage')
const SecondHandPage = lazyPage(() => import('./pages/SecondHandPage'), 'SecondHandPage')
const SitesPage = lazyPage(() => import('./pages/SitesPage'), 'SitesPage')
const UnsortedPage = lazyPage(() => import('./pages/UnsortedPage'), 'UnsortedPage')
const WantToSeePage = lazyPage(() => import('./pages/WantToSeePage'), 'WantToSeePage')
const WatchEditorPage = lazyPage(() => import('./pages/WatchEditorPage'), 'WatchEditorPage')
const WhenToBuyPage = lazyPage(() => import('./pages/WhenToBuyPage'), 'WhenToBuyPage')
const MarketPage = lazyPage(() => import('./pages/MarketPage'), 'MarketPage')
const MarketGroupPage = lazyPage(() => import('./pages/MarketPage'), 'MarketGroupPage')
const NichesPage = lazyPage(() => import('./pages/NichesPage'), 'NichesPage')
const NichePage = lazyPage(() => import('./pages/NichesPage'), 'NichePage')
const SettingsPage = lazyPage(() => import('./pages/SettingsPage'), 'SettingsPage')
const MoneySettingsPage = lazyPage(() => import('./pages/SettingsPage'), 'MoneySettingsPage')

const AddPricePage = lazyPage(() => import('./pages/AddPricePage'), 'AddPricePage')
const NewFindsPage = lazyPage(() => import('./pages/NewFindsPage'), 'NewFindsPage')
const NewYearPage = lazyPage(() => import('./pages/NewYearPage'), 'NewYearPage')
const OffersPage = lazyPage(() => import('./pages/OffersPage'), 'OffersPage')

const DashboardsPage = lazyPage(() => import('./pages/DashboardsPage'), 'DashboardsPage')

interface MenuEntry {
  to: string
  icon: IconName
  label: Key
  /** The pages where it is the current entry. */
  on: (path: string) => boolean
  /** Only in the sidebar: the bar of a phone holds 5. */
  wide?: boolean
}

const under = (path: string, ...roots: string[]) => roots.some((root) => path === root || path.startsWith(`${root}/`))

/**
 * The owner's daily places (docs/PLAN_0.12.md, section 5.1): look (Home, Dashboards), find (Shops), act on money (Resell), follow (My list). Second-hand
 * keeps its page but not a place in the bar of a phone: 6 of its 7 sites are stopped. Everything technical is behind Settings, at the foot or a gear.
 */
const menu: MenuEntry[] = [
  { to: '/', icon: 'home', label: 'nav.home', on: (p) => p === '/' },
  { to: '/shops', icon: 'bag', label: 'nav.shops', on: (p) => under(p, '/shops') },
  { to: '/second-hand', icon: 'deals', label: 'nav.secondHand', wide: true, on: (p) => under(p, '/second-hand', '/products', '/categories', '/listings', '/check', '/checks', '/market') },
  { to: '/dashboards', icon: 'dashboards', label: 'nav.dashboards', on: (p) => under(p, '/dashboards') },
  { to: '/resell/budget', icon: 'resell', label: 'nav.resell', on: (p) => under(p, '/resell', '/brief') },
  { to: '/my-list', icon: 'list', label: 'nav.myList', on: (p) => under(p, '/my-list', '/new') },
]
const settingsEntry: MenuEntry = { to: '/settings', icon: 'settings', label: 'nav.settings', on: (p) => under(p, '/settings') }

/** Pages that begin with a search of their own. */
const WITH_SEARCH = ['/', '/shops', '/second-hand']

export function App() {
  // Server mode only (docs/PLAN_0.13.md, section 11): 401 means nobody is signed in. On this PC no answer is 401, /api/me is never asked, and nothing changes.
  const status = useStatus()
  const me = useMe()
  if ([status.error, me.error].some((error) => error instanceof ApiError && error.status === 401)) return <SignInPage />
  // Server mode: nothing until "who is signed in" answers, so the menu does not show before it is known. On this PC signIn is false and nothing waits.
  if (status.data?.signIn && me.isPending) return null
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
        <Route path="dashboards" element={<Navigate replace to="/dashboards/prices" />} />
        <Route path="dashboards/:view" element={<DashboardsPage />} />
        <Route path="resell/purchases" element={<FlipsPage />} />
        <Route path="resell/purchases/:id/sell" element={<SellPage />} />
        <Route path="resell/costs" element={<FlipsPage />} />
        <Route path="resell" element={<ResellPage />} />
        <Route path="resell/budget" element={<BudgetPage />} />
        <Route path="resell/usa" element={<ImportIdeasPage />} />
        <Route path="resell/ideas-results" element={<IdeasResultsPage />} />
        <Route path="resell/books" element={<BooksPage />} />
        <Route path="resell/books/:year" element={<BooksYearPage />} />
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
        <Route path="settings/abroad" element={<AbroadPage />} />
        <Route path="settings/import" element={<ImportPage />} />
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
        <Route path="flips" element={<FlipsMoved />} />
        <Route path="*" element={<UnknownPage />} />
      </Route>
    </Routes>
  )
}

/** The query and the hash go along: "#flip-3" still opens that purchase. */
function Moved({ to }: { to: string }) {
  const { id } = useParams()
  const { search, hash } = useLocation()
  return <Navigate replace to={`${id ? `${to}/${id}` : to}${search}${hash}`} />
}

/** "/flips" was My purchases, and "/flips?tab=costs" its costs, until 0.11 (docs/PLAN_0.12.md, section 5.3). */
function FlipsMoved() {
  const { search, hash } = useLocation()
  const query = new URLSearchParams(search)
  const costs = query.get('tab') === 'costs'
  query.delete('tab')
  const rest = query.toString()
  return <Navigate replace to={`/resell/${costs ? 'costs' : 'purchases'}${rest ? `?${rest}` : ''}${hash}`} />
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
  const { pathname, hash } = useLocation()
  const main = useRef<HTMLElement>(null)
  const previousPath = useRef(pathname)
  useRefreshAfterJobs()

  // Keyboard and screen reader users start at the new page, not at the old link. With a hash (`#flip-3`) the page itself goes to that place;
  // a new hash on the same page moves nothing.
  useEffect(() => {
    if (previousPath.current === pathname) return
    previousPath.current = pathname
    if (hash) return
    window.scrollTo(0, 0)
    main.current?.focus({ preventScroll: true })
  }, [pathname, hash])

  return (
    <div className="lg:grid lg:min-h-dvh lg:grid-cols-[15rem_minmax(0,1fr)]">
      <a href="#main" className="sr-only rounded-full bg-accent px-4 py-2 text-white focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50">
        {t('nav.skip')}
      </a>

      <aside className="sticky top-0 hidden h-dvh flex-col overflow-y-auto border-r border-line px-3 py-6 lg:flex">
        <Link to="/" className="px-3 text-lg font-semibold">
          GE Deal Tracker
        </Link>
        <nav aria-label={t('nav.label')} className="mt-6 flex flex-1 flex-col">
          <ul className="space-y-0.5">
            {menu.map((item) => (
              <li key={item.to}>
                <SideLink item={item} here={pathname} />
              </li>
            ))}
          </ul>
          <ul className="mt-auto pt-6">
            <li>
              <SideLink item={settingsEntry} here={pathname} />
            </li>
          </ul>
        </nav>
        <div className="mt-4 space-y-4 px-3">
          <CollectingStatus />
          <Preferences />
          <SignedInAs />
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
              <Link
                to={settingsEntry.to}
                aria-label={t('nav.settings')}
                aria-current={settingsEntry.on(pathname) ? 'page' : undefined}
                className={`grid size-11 place-items-center rounded-full lg:hidden ${settingsEntry.on(pathname) ? 'text-link' : 'text-muted hover:text-ink'}`}
              >
                <Icon name="settings" />
              </Link>
            </span>
          </div>
        </header>
        <main id="main" ref={main} tabIndex={-1} className="mx-auto w-full max-w-6xl px-4 pt-5 pb-28 sm:px-8 sm:pt-7 lg:px-12 lg:pt-3 lg:pb-16">
          <Suspense fallback={<Skeleton />}>
            <Outlet />
          </Suspense>
        </main>
      </div>

      <nav
        aria-label={t('nav.label')}
        className="fixed inset-x-0 bottom-0 z-40 border-t border-line bg-surface/85 pb-[env(safe-area-inset-bottom)] backdrop-blur-xl lg:hidden"
      >
        <ul className="grid grid-cols-5 py-1">
          {menu
            .filter((item) => !item.wide)
            .map((item) => (
              <li key={item.to} className="min-w-0">
                <Link
                  to={item.to}
                  aria-current={item.on(pathname) ? 'page' : undefined}
                  className={`flex min-h-11 w-full flex-col items-center gap-0.5 rounded-lg py-1.5 text-center text-tab leading-tight font-medium max-[400px]:text-tab-narrow ${item.on(pathname) ? 'text-link' : 'text-muted'}`}
                >
                  <Icon name={item.icon} className="size-6" />
                  {t(item.label)}
                </Link>
              </li>
            ))}
        </ul>
      </nav>
    </div>
  )
}

/** An entry of the sidebar: icon and words, the current one in the accent. */
function SideLink({ item, here }: { item: MenuEntry; here: string }) {
  const { t } = useI18n()
  const on = item.on(here)
  return (
    <Link
      to={item.to}
      aria-current={on ? 'page' : undefined}
      className={`flex items-center gap-3 rounded-lg px-3 py-2 text-body font-medium transition-colors ${on ? 'bg-accent text-white' : 'hover:bg-line/60'}`}
    >
      <Icon name={item.icon} />
      {t(item.label)}
    </Link>
  )
}

/** "Signed in as giorgi" at the foot of the sidebar, in server mode only. Sign out is in Settings. */
function SignedInAs() {
  const { t } = useI18n()
  const user = useMe().data?.user
  if (!user) return null
  return (
    <p className="text-sm text-muted">
      <Link to="/settings#sign-in" className="hover:text-ink hover:underline">
        {t('signIn.as', { user })}
      </Link>
    </p>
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

/**
 * Answers "is it working?" in one quiet line, and a second one only while something runs. The line says only what is new, so it does not warn every day
 * about the same known things (docs/PLAN_0.12.md, section 5.1). The counts and the dollar rate are on the pages that use them.
 */
function CollectingStatus() {
  const { t } = useI18n()
  // The names of kinds and sites are asked on every page, as in 0.11, so that no page shows a name in Georgian while they load.
  useDomain()
  const status = useStatus()
  const targets = useFocusTargets().data
  const errorText = useErrorText()

  if (status.isError) return <Tag tone="bad">{errorText(status.error)}</Tag>
  if (!status.data) return null
  const { runningJob } = status.data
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
      <DataLine />
    </div>
  )
}

/** "Data: 5 new problems": sites whose trouble began yesterday or today. Sites that wait for a decision are never problems. */
function DataLine() {
  const { t, f } = useI18n()
  const data = useDashboardToday().data?.data
  if (!data) return null
  const n = data.newSinceYesterday
  return (
    <p>
      <Link to="/dashboards/data" className={`inline-flex items-center gap-1.5 ${linkClass}`}>
        {n > 0 && <Icon name="warning" className="size-4 text-warn" />}
        {n > 0 ? t('nav.dataSome', { n, count: f.num(n) }) : t('nav.dataNone')}
      </Link>
    </p>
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
