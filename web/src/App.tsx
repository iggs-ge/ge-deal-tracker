import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef } from 'react'
import { Link, Navigate, NavLink, Outlet, Route, Routes, useLocation, useParams } from 'react-router'
import { useFocusTargets, useStatus } from './api/hooks'
import { useDomain } from './components/domain'
import { Icon, type IconName } from './components/icons'
import { Preferences } from './components/Preferences'
import { ButtonLink, EmptyState, linkClass, Page, Tag, useErrorText } from './components/ui'
import { useI18n, type Key } from './i18n'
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
import { NewFindsPage } from './pages/NewFindsPage'
import { ProductPage } from './pages/ProductPage'
import { SettingsPage } from './pages/SettingsPage'
import { SitesPage } from './pages/SitesPage'
import { WatchEditorPage } from './pages/WatchEditorPage'
import { WatchPage } from './pages/WatchPage'

/** The customer's questions, in the order they come up. Everything technical is behind the last one. */
const menu: { to: string; icon: IconName; label: Key; short?: Key }[] = [
  { to: '/', icon: 'deals', label: 'nav.deals', short: 'nav.dealsShort' },
  { to: '/check', icon: 'scale', label: 'nav.check', short: 'nav.checkShort' },
  { to: '/market', icon: 'market', label: 'nav.market' },
  { to: '/flips', icon: 'bag', label: 'nav.flips', short: 'nav.flipsShort' },
  { to: '/settings', icon: 'settings', label: 'nav.settings' },
]

export function App() {
  return (
    <Routes>
      <Route element={<Shell />}>
        <Route index element={<HomePage />} />
        <Route path="new" element={<NewFindsPage />} />
        <Route path="products" element={<ProductPage />} />
        <Route path="categories/:code?" element={<CategoryPage />} />
        <Route path="checks/:id" element={<LiveCheckPage />} />
        <Route path="listings" element={<ListingsPage />} />
        <Route path="listings/:id" element={<ListingPage />} />
        <Route path="check" element={<CheckPage />} />
        <Route path="check/:id" element={<DealCheckPage />} />
        <Route path="market" element={<MarketPage />} />
        <Route path="market/:groupId" element={<MarketGroupPage />} />
        <Route path="flips" element={<FlipsPage />} />
        <Route path="settings" element={<SettingsPage />} />
        <Route path="settings/watch" element={<WatchPage />} />
        <Route path="settings/watch/:id" element={<WatchEditorPage />} />
        <Route path="settings/alerts" element={<AlertsPage />} />
        <Route path="settings/sites" element={<SitesPage />} />
        <Route path="settings/data" element={<DataPage />} />

        {/* Addresses of earlier versions. They are in bookmarks and in sent messages. */}
        <Route path="ideas" element={<Moved to="/" />} />
        <Route path="ideas/:id" element={<Moved to="/market" />} />
        <Route path="deals" element={<Moved to="/new" />} />
        <Route path="focus" element={<Moved to="/settings/watch" />} />
        <Route path="focus/new" element={<Moved to="/" />} />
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
            {t('nav.deals')}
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
          <div className="mx-auto flex max-w-6xl items-center justify-between gap-3 px-4 py-2 sm:px-8 lg:justify-end lg:px-12 lg:pt-5 lg:pb-0">
            <Link to="/" className="font-semibold whitespace-nowrap lg:hidden">
              GE Deal Tracker
            </Link>
            <div className="flex items-center gap-1">
              <LanguageSwitch />
              <NewFindsLink />
            </div>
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
                {t(item.short ?? item.label)}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
    </div>
  )
}

/** On a phone the settings are far away, and somebody who cannot read the page needs this first. */
function LanguageSwitch() {
  const { lang, setLang } = useI18n()
  const other = lang === 'ka' ? 'en' : 'ka'
  return (
    <button type="button" lang={other} onClick={() => setLang(other)} className={`min-h-9 px-2 text-sm lg:hidden ${linkClass}`}>
      {other === 'ka' ? 'ქართული' : 'English'}
    </button>
  )
}

/** What the watch list found since the customer looked last. On every page, so it cannot be missed. */
function NewFindsLink() {
  const { t, f } = useI18n()
  const count = useStatus().data?.newDealCount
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
  const { runningJob, listingCount, usdRate, blockedSources, lastNewListingAt } = status.data
  const [kind, id] = (runningJob ?? '').split(':')
  const target = targets?.find((x) => String(x.id) === id)?.name
  const jobText =
    (kind === 'focus' || kind === 'sweep') && target
      ? t(`job.${kind}`, { name: target })
      : kind === 'rates' || kind === 'check' || kind === 'rotation' || kind === 'livecheck' || kind === 'backup' || kind === 'evidence'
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
      {lastNewListingAt && <p>{t('status.newest', { when: f.relative(lastNewListingAt) })}</p>}
      {blockedSources.length > 0 && (
        <p>
          {t('status.stopped', { sites: domain.siteNames(blockedSources) })}{' '}
          <Link to="/settings/sites" className={linkClass}>
            {t('status.why')}
          </Link>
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
