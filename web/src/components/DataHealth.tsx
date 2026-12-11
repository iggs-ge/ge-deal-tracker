import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useAbroadPairs, useAction, useDashboardToday, useDataHealth, useDrives, useSamePairs, useSettings } from '../api/hooks'
import type { AbroadSourceHealthDto, AppSettings, DataHealthDto, MarketHealthDto, NoRobotsDto, RestoreCheckDto, RulesAnswer, SourceDto, SourceUpdateDto } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { today } from '../lib/format'
import { isToDecide, needsFix } from '../lib/health'
import { currentUntil, hostOf } from '../lib/shops'
import { Pager, Table } from './domain'
import { SelectField } from './forms'
import { keyNote, useUsShopsRead } from './Abroad'
import { NoRobotsAnswers, RulesAnswers } from './ShopSites'
import { useToast } from './toast'
import { ActionError, Button, Card, ConfirmDialog, ExternalLink, linkClass, Loaded, Notice, Section } from './ui'

const DAY = 86_400_000
/** A full round that takes longer leaves prices to turn grey (docs/PLAN_0.10.md, section 8.2). */
const SLOW_DAYS = 6
const day = (value: string) => Date.parse(value)
/** Restored, but the backup had no counts (made before version 0.10): no failure. The first words of BackupChecker.NotCompared. */
const notCompared = (check: RestoreCheckDto) => !check.ok && !!check.problem?.startsWith('Restored, but not compared')

/** The whole database in four lines (docs/PLAN_0.10.md, section 8.1). */
export function HealthLine({ health }: { health: DataHealthDto }) {
  const { t, f } = useI18n()
  // The counts and words of the Home tile, from the same small answer (docs/PLAN_0.12.md, section 5.1).
  const sites = useDashboardToday().data?.data
  const now = today()
  const days = health.historySince && Math.round((Date.parse(now) - Date.parse(health.historySince)) / DAY) + 1
  const restore = health.lastRestoreCheck
  const restoreText = !restore
    ? t('dataHealth.restore.never')
    : t(
        restore.ok
          ? 'dataHealth.restore.ok'
          : notCompared(restore)
            ? 'dataHealth.restore.notCompared'
            : restore.problem?.startsWith('Not checked')
              ? 'dataHealth.restore.notChecked'
              : 'dataHealth.restore.failed',
        { day: f.shortDay(day(restore.at)) },
      )
  const copy = health.secondCopy
  const copyText =
    copy.folder === null
      ? t('dataHealth.copy.none')
      : copy.missingSince
        ? t('dataHealth.copy.missing', { day: f.shortDay(day(copy.missingSince)) })
        : copy.at
          ? t('dataHealth.copy.at', { day: f.shortDay(day(copy.at)) })
          : t('dataHealth.copy.notYet')
  return (
    <div className="space-y-1 text-body">
      <p>
        {t('dataHealth.prices', { count: f.num(health.shopPrices), n: health.shopPrices, shopCount: f.num(health.shops), shops: health.shops, listingCount: f.num(health.listings), listings: health.listings })}
      </p>
      <p>
        {health.seenIn7DaysPct === null ? t('dataHealth.noPrices') : t('dataHealth.fresh', { pct: f.pct(health.seenIn7DaysPct, 0) })}{' '}
        {health.historySince && health.usualFrom && days !== null && (
          now >= health.usualFrom
            ? t('dataHealth.historyReady', { since: f.dayMonth(health.historySince), n: days })
            : t('dataHealth.history', { since: f.dayMonth(health.historySince), n: days, usual: f.dayMonth(health.usualFrom) })
        )}
      </p>
      {health.products > 0 && (
        <p>{t('dataHealth.same', { count: f.num(health.inTwoOrMoreShops), n: health.inTwoOrMoreShops, pct: f.pct((100 * health.inTwoOrMoreShops) / health.products, 1) })}</p>
      )}
      <p className="text-muted">
        {sites && (
          <>
            <Link to="/dashboards/data?show=needsFix" className={sites.needFix > 0 ? linkClass : ''}>
              {t('dataHealth.needFix', { count: f.num(sites.needFix) })}
            </Link>
            {' · '}
            <Link to="/dashboards/data?show=toDecide" className={sites.toDecide > 0 ? linkClass : ''}>
              {t('dataHealth.toDecide', { count: f.num(sites.toDecide) })}
            </Link>
            {' · '}
          </>
        )}
        <Link to="/dashboards/data?show=errors" className={health.errors > 0 ? linkClass : ''}>
          {t('dataHealth.errors', { n: health.errors })}
        </Link>
        {' · '}
        <span className={restore && !restore.ok && !notCompared(restore) ? 'text-warn' : ''}>{restoreText}</span>
        {' · '}
        <span className={copy.missingSince ? 'text-warn' : ''}>{copyText}</span>
      </p>
      {health.markets
        .filter((x) => x.on)
        .map((x) => (
          <MarketLine key={x.code} market={x} />
        ))}
    </div>
  )
}

/** Short words for what keeps a source abroad from being read, in the line of its market. */
const waitOf = (row: AbroadSourceHealthDto): Key =>
  row.action === 'addKey' && row.key.lastError ? 'marketHealth.wait.keyRefused' : (`marketHealth.wait.${row.action}` as Key)

/** A market abroad that is on, in the lines of Data today (docs/PLAN_0.11.md, section 9): its sources, offers, calls, pairs, dollar rate and tariff. */
export function MarketLine({ market }: { market: MarketHealthDto }) {
  const { t, f } = useI18n()
  const reading = market.sources.filter((x) => x.reads)
  const waiting = market.sources.filter((x) => !x.reads)
  const first = reading.length > 0
    ? t('marketHealth.reading', { market: market.name, n: reading.length, all: market.sources.length, names: reading.map((x) => x.name).join(', ') })
    : t('marketHealth.noneReading', { market: market.name, all: market.sources.length })
  const calls = market.sources.filter((x) => x.reads || x.callsToday > 0)
  const paired = market.sources.filter((x) => x.paired !== null && (x.reads || x.paired > 0))
  const shops = useUsShopsRead(market.code)
  return (
    <div className="space-y-1 border-t border-line pt-2 text-body">
      <p>{[first, ...waiting.map((x) => t(waitOf(x), { name: x.name })), ...(shops ? [shops] : [])].join('; ')}.</p>
      <p>
        {t('marketHealth.offers', { held: f.num(market.held), n: market.held, shown: f.num(market.shown) })}
        {market.deletedToday > 0 && ` ${t('marketHealth.deleted', { count: f.num(market.deletedToday) })}`}
        {calls.length > 0 && ` ${t('marketHealth.calls', { calls: calls.map((x) => t('marketHealth.call', { name: x.name, n: f.num(x.callsToday), limit: f.num(x.limit) })).join(', ') })}`}
        {paired.map((x) => ` ${t('marketHealth.paired', { count: f.num(x.paired ?? 0), n: x.paired ?? 0, name: x.name })}`).join('')}
      </p>
      <p>
        {market.rateDay === null
          ? <span className="text-warn">{t('marketHealth.noRate')}</span>
          : t(market.rateDaysOld ? 'marketHealth.rate' : 'marketHealth.rateToday', { day: f.shortDay(day(market.rateDay)), n: market.rateDaysOld ?? 0 })}{' '}
        {market.tariffAsOf === null ? (
          t('marketHealth.tariffNone')
        ) : (
          <span className={market.tariffOld ? 'text-warn' : ''}>
            {t(market.tariffOld ? 'marketHealth.tariffOld' : 'marketHealth.tariff', { forwarder: market.forwarder, day: f.shortDay(day(market.tariffAsOf)), n: market.tariffDaysOld ?? 0 })}
          </span>
        )}
      </p>
      <p>
        <Link to={`/dashboards/data?market=${market.code}`} className={`text-sm ${linkClass}`}>
          {t('marketHealth.each', { market: market.name })}
        </Link>
      </p>
    </div>
  )
}

/** On Settings, Data and as a block of Home. */
export function DataToday({ home = false }: { home?: boolean }) {
  const { t } = useI18n()
  const health = useDataHealth()
  return (
    <Section
      title={t(home ? 'home.dataToday' : 'dataHealth.title')}
      hint={home ? undefined : t('dataHealth.hint')}
      actions={
        <Link to={home ? '/settings/data' : '/dashboards/data'} className={`text-sm ${linkClass}`}>
          {t(home ? 'dataHealth.open' : 'dataHealth.sites')}
        </Link>
      }
    >
      <Loaded query={health} rows={2}>
        {(data) => (
          <Card>
            <HealthLine health={data} />
            <PairsToCheck />
          </Card>
        )}
      </Loaded>
    </Section>
  )
}

/**
 * The pairs of "Same product?" and, while the USA is on, of "Same in the USA?" wait for the owner: said where he looks every day, not only at the end of
 * Settings, Sites. Only his "Same" makes an idea from the USA (docs/PLAN_0.11.md, section 8.1).
 */
function PairsToCheck() {
  const { t, f } = useI18n()
  const total = useSamePairs(1).data?.total ?? 0
  const usaOn = useSettings().data?.markets.includes('US') ?? false
  const usa = useAbroadPairs(1, usaOn).data
  const usaTotal = usaOn && usa?.marketOn ? usa.total : 0
  return (
    <>
      {total > 0 && (
        <p className="mt-1 text-body">
          <Link to="/settings/sites/unsorted?tab=same" className={linkClass}>
            {t('dataHealth.pairs', { n: total, count: f.num(total) })}
          </Link>
        </p>
      )}
      {usaTotal > 0 && (
        <p className="mt-1 text-body">
          <Link to="/settings/sites/unsorted?tab=usa" className={linkClass}>
            {t('dataHealth.usaPairs', { n: usaTotal, count: f.num(usaTotal) })}
          </Link>
        </p>
      )}
    </>
  )
}

/** The checked restore and the second copy (docs/PLAN_0.10.md, section 8.3). */
export function Backups() {
  const { t } = useI18n()
  const health = useDataHealth()
  return (
    <Section title={t('backups.title')} hint={t('backups.hint')}>
      <Loaded query={health} rows={2}>
        {(data) => (
          <Card className="space-y-6 p-5 sm:p-6">
            <RestoreCheck health={data} />
            <SecondCopy health={data} />
          </Card>
        )}
      </Loaded>
    </Section>
  )
}

function RestoreCheck({ health }: { health: DataHealthDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const start = useAction(() => api.post('/data/restore-check', {}))
  const last = health.lastRestoreCheck
  return (
    <div className="space-y-2">
      <h3 className="font-semibold">{t('backups.restore')}</h3>
      {health.restoreCheckRunning ? (
        <Notice>{t('backups.restore.running')}</Notice>
      ) : !last ? (
        <p className="text-sm text-muted">{t('backups.restore.never')}</p>
      ) : last.ok || notCompared(last) ? (
        <div className="text-sm">
          <p>{t(last.ok ? 'backups.restore.ok' : 'backups.restore.notCompared', { when: f.relative(last.at), file: last.file })}</p>
          <p className="text-muted">
            {t('backups.restore.counts', { prices: f.num(last.counts.shop_prices ?? 0), listings: f.num(last.counts.listings ?? 0), flips: f.num(last.counts.flips ?? 0) })}
          </p>
        </div>
      ) : (
        <Notice tone="warn" title={t('backups.restore.failed', { when: f.relative(last.at), file: last.file || '–' })}>
          {last.problem}
        </Notice>
      )}
      <div className="flex flex-wrap items-center gap-3">
        <Button disabled={health.restoreCheckRunning} busy={start.isPending} onClick={() => start.mutate(undefined, { onSuccess: () => toast({ text: t('backups.started') }) })}>
          {t('backups.checkNow')}
        </Button>
        <ActionError error={start.error} />
      </div>
    </div>
  )
}

function SecondCopy({ health }: { health: DataHealthDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const drives = useDrives().data ?? []
  const settings = useSettings().data
  const save = useAction((input: AppSettings) => api.put<AppSettings>('/settings', input))
  const copy = health.secondCopy
  const gb = (bytes: number) => t('backups.gb', { n: f.num(bytes / 1_073_741_824, 1) })
  const options = [
    { value: '', label: t('backups.copy.none') },
    ...drives.map((d) => ({ value: d.root, label: t(d.removable ? 'backups.copy.removable' : 'backups.copy.drive', { root: d.root, label: d.label, free: gb(d.freeBytes) }) })),
    ...(copy.folder && !drives.some((d) => d.root === copy.folder) ? [{ value: copy.folder, label: t('backups.copy.notConnected', { root: copy.folder }) }] : []),
  ]
  return (
    <div className="space-y-2">
      <div className="max-w-md">
        <SelectField
          label={t('backups.copy')}
          hint={t('backups.copy.hint')}
          value={copy.folder ?? ''}
          onChange={(root) =>
            settings &&
            save.mutate({ ...settings, backupCopyFolder: root || null }, { onSuccess: () => toast({ text: root ? t('backups.copy.saved', { root }) : t('backups.copy.off') }) })
          }
          options={options}
        />
      </div>
      <ActionError error={save.error} />
      {copy.folder === null ? (
        drives.length === 0 && <p className="text-sm text-muted">{t('backups.copy.noDrives')}</p>
      ) : copy.missingSince ? (
        <Notice tone="warn">{t('backups.copy.missing', { day: f.shortDay(day(copy.missingSince)), problem: copy.problem ?? '' })}</Notice>
      ) : (
        <p className="text-sm text-muted">{copy.at ? t('backups.copy.at', { when: f.relative(copy.at) }) : t('backups.copy.notYet')}</p>
      )}
    </div>
  )
}

/** "needsYou" is both "needsFix" and "toDecide", as in 0.11: old links keep it, and it is a choice only while it is open (docs/PLAN_0.12.md, section 11). */
const FILTERS = ['all', 'needsFix', 'toDecide', 'needsYou', 'errors', 'stopped', 'slow'] as const
type Filter = (typeof FILTERS)[number]
const FITS: Record<Filter, (x: SourceDto) => boolean> = {
  all: () => true,
  needsFix,
  toDecide: (x) => isToDecide(x.needsYou),
  needsYou: (x) => x.needsYou !== null,
  errors: (x) => x.health === 'error',
  stopped: (x) => x.blockedAt !== null,
  slow: (x) => x.roundDays !== null && x.roundDays > SLOW_DAYS,
}
const goodsOf = (x: SourceDto) => (x.group === 'shop' ? x.goods : x.listingCount)
/** The name of a site in the health table: Data health's heatmap jumps to it. */
export const siteRowId = (code: string) => `site-health-${code}`
const JUMP = 'site-health-jump'

/** Scrolls to the name of a site in the table and puts the focus there. False: it is not on the screen. */
function focusSite(code: string) {
  const target = document.getElementById(siteRowId(code))
  if (!target) return false
  const still = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? true
  target.scrollIntoView?.({ block: 'center', behavior: still ? 'auto' : 'smooth' })
  target.focus({ preventScroll: true })
  return true
}

/** From the heatmap to the site's row in the health table, where its buttons are; on another page of the table, that page opens. */
export function jumpToSite(code: string) {
  if (!focusSite(code)) window.dispatchEvent(new CustomEvent(JUMP, { detail: code }))
}

/** Settings, Sites, Data health: one row a site, the ones that need the owner first, then by goods (docs/PLAN_0.10.md, section 8.2). */
/** `picker` false: the choice of sites is in the filter row above (Dashboards, Data health), not twice. */
/**
 * `pageSize`: pages of so many sites (docs/PLAN_0.12.md, section 11). A jump from the heatmap (`jumpToSite`) opens the page of its site and puts the
 * focus on it. Every site is here, also one that has no row of the map yet.
 */
export function SiteHealthTable({ sites, picker = true, pageSize }: { sites: SourceDto[]; picker?: boolean; pageSize?: number }) {
  const { t, f } = useI18n()
  const [page, setPage] = useState(1)
  // The site to put the focus on once its page is on the screen.
  const jumped = useRef<string | null>(null)
  const [params, setParams] = useSearchParams()
  const filter = FILTERS.find((x) => x === params.get('show')) ?? 'all'
  const choose = (value: Filter) =>
    setParams((now) => {
      const next = new URLSearchParams(now)
      if (value === 'all') next.delete('show')
      else next.set('show', value)
      return next
    }, { replace: true })
  const shown = sites.filter(FITS[filter]).toSorted((a, b) => Number(b.needsYou !== null) - Number(a.needsYou !== null) || goodsOf(b) - goodsOf(a) || a.name.localeCompare(b.name))
  const pct = (value: number | null) => (value === null ? '–' : f.pct(value, 0))
  const at = pageSize ? Math.min(page, Math.max(1, Math.ceil(shown.length / pageSize))) : 1
  const rows = pageSize ? shown.slice((at - 1) * pageSize, at * pageSize) : shown
  useEffect(() => {
    if (!pageSize) return
    const open = (event: Event) => {
      const i = shown.findIndex((x) => x.code === (event as CustomEvent<string>).detail)
      if (i < 0) return
      jumped.current = shown[i].code
      setPage(Math.floor(i / pageSize) + 1)
    }
    window.addEventListener(JUMP, open)
    return () => window.removeEventListener(JUMP, open)
  })
  useEffect(() => {
    if (jumped.current !== null && focusSite(jumped.current)) jumped.current = null
  })
  return (
    <div className="space-y-4">
      {picker ? (
        <div className="grid gap-3 sm:grid-cols-[minmax(0,22rem)_1fr] sm:items-end">
          <SelectField label={t('siteHealth.filter')} value={filter} onChange={choose} options={FILTERS.filter((x) => x !== 'needsYou' || filter === 'needsYou').map((x) => ({ value: x, label: t(`siteHealth.filter.${x}`, { n: sites.filter(FITS[x]).length }) }))} />
          <p className="text-sm text-muted">{t('siteHealth.lead')}</p>
        </div>
      ) : (
        <p className="max-w-[65ch] text-sm text-muted">{t('siteHealth.lead')}</p>
      )}
      <p className="text-sm text-muted" aria-live="polite">
        {t('siteHealth.count', { n: shown.length, all: sites.length })}
      </p>
      {shown.length === 0 ? (
        <p className="text-muted">{t('siteHealth.none')}</p>
      ) : (
        <Card className="p-0">
          <Table
            stack
            caption={t('siteHealth.caption')}
            // What the owner can do comes second, so that it is seen without scrolling sideways.
            head={[t('siteHealth.site'), t('siteHealth.action'), t('siteHealth.goods'), t('siteHealth.siteSays'), t('siteHealth.seen'), t('siteHealth.round'), t('siteHealth.last'), t('siteHealth.shares'), t('siteHealth.since')]}
            rows={rows.map((x) => ({
              key: x.code,
              cells: [
                // The heatmap above jumps here (siteRowId), where the buttons of the site are.
                <span key="name" id={siteRowId(x.code)} tabIndex={-1} className="scroll-mt-24 font-medium">
                  {x.name}
                </span>,
                <SiteAction key="action" site={x} />,
                f.num(goodsOf(x)),
                x.siteGoods === null ? (
                  '–'
                ) : x.siteGoodsTrusted ? (
                  t('siteHealth.siteGoods', { count: f.num(x.siteGoods), pct: pct(x.shareOfSitePct) })
                ) : (
                  <span key="unknown" title={t('siteHealth.notKnownHint')}>
                    {t('siteHealth.notKnown')}
                    <span className="sr-only">. {t('siteHealth.notKnownHint')}</span>
                  </span>
                ),
                pct(x.seenIn7DaysPct),
                x.roundDays === null ? '–' : <span key="round" className={x.roundDays > SLOW_DAYS ? 'text-warn' : ''}>{t('siteHealth.days', { n: x.roundDays })}</span>,
                <span key="last">
                  {x.lastSuccessAt ? f.relative(x.lastSuccessAt) : t('siteHealth.never')}
                  {x.errorsLast24h > 0 && <span className="text-warn">, {t('siteHealth.failures', { n: x.errorsLast24h })}</span>}
                </span>,
                `${pct(x.unknownStockPct)} · ${pct(x.notRecognisedPct)}`,
                x.newSinceYesterday === null ? '–' : t('siteHealth.change', { added: f.num(x.newSinceYesterday), gone: f.num(x.goneSinceYesterday ?? 0) }),
              ],
            }))}
          />
        </Card>
      )}
      {pageSize && <Pager page={at} pageSize={pageSize} total={shown.length} onPage={setPage} />}
    </div>
  )
}

/** The one thing the owner can do about a site, by its trouble. Nothing is switched on without his click. */
export function SiteAction({ site }: { site: SourceDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const path = `/sources/${encodeURIComponent(site.code)}`
  const robots = useAction((yes: boolean) => api.post(`${path}/no-robots`, { yes } satisfies NoRobotsDto))
  const resume = useAction(() => api.post(`${path}/resume`, {}))
  const leave = useAction((list: string) => api.post(`${path}/lists/${encodeURIComponent(list)}/leave-out`, {}))
  const switchOn = useAction(() =>
    api.put(path, { enabled: true, minSecondsBetweenRequests: site.minSecondsBetweenRequests, dailyPageLimit: site.dailyPageLimit, readEveryDays: null } satisfies SourceUpdateDto),
  )
  const busy = robots.isPending || resume.isPending || leave.isPending || switchOn.isPending
  const error = robots.error ?? resume.error ?? leave.error ?? switchOn.error
  const done = (text: string) => () => toast({ text })
  const [resuming, setResuming] = useState(false)
  const rulesLink = <ExternalLink href={site.termsUrl ?? site.baseUrl}>{t('siteHealth.do.rulesPage')}</ExternalLink>

  let text: ReactNode = '–'
  let buttons: ReactNode = null
  if (site.blockedAt) {
    const when = { day: f.shortDay(day(site.blockedAt)) }
    if (site.blockedKind === 'rateLimited') {
      text = t('siteHealth.do.rateLimited', when)
      buttons = (
        <Button busy={busy} onClick={() => setResuming(true)}>
          {t('sites.resume')}
        </Button>
      )
    } else {
      text = t(site.blockedKind === 'forbidden' ? 'siteHealth.do.forbidden' : 'siteHealth.do.refused', when)
      buttons = (
        <Link to="/save-page" className={`text-sm ${linkClass}`}>
          {t('siteHealth.do.how')}
        </Link>
      )
    }
  } else if (site.needsYou === 'readRules' || site.needsYou === 'noRobots') {
    const isRules = site.needsYou === 'readRules'
    text = (
      <>
        {t(isRules ? 'siteHealth.do.readRules' : 'siteHealth.do.noRobots')} {rulesLink}.
      </>
    )
    // The rules: the same three answers as on the cards, because "They forbid it" switches the site off for good.
    buttons = isRules ? (
      <RulesAnswers site={site} />
    ) : (
      <>
        <Button kind="primary" busy={busy} onClick={() => robots.mutate(true, { onSuccess: done(t('sites.noRobots.done.yes', { name: site.name })) })}>
          {t('siteHealth.do.yes')}
        </Button>
        <Button busy={busy} onClick={() => robots.mutate(false, { onSuccess: done(t('sites.noRobots.done.no', { name: site.name })) })}>
          {t('siteHealth.do.no')}
        </Button>
      </>
    )
  } else if (site.needsYou === 'pageChanged' && site.troubleSince) {
    const changed = f.dayMonth(site.troubleSince)
    const until = site.lastSeenOn && currentUntil(site.lastSeenOn)
    text = !until
      ? t('siteHealth.do.pageChangedNoPrices', { day: changed })
      : t(until < today() ? 'siteHealth.do.pageChangedGrey' : 'siteHealth.do.pageChanged', { day: changed, until: f.dayMonth(until) })
  } else if (site.needsYou === 'soldOut') {
    text = t('siteHealth.do.soldOut')
  } else if (site.needsYou && site.needsYou !== 'moved') {
    text = `${t(`trouble.${site.needsYou}`)}. ${t('siteHealth.do.other')}`
  } else if (site.needsYou === null && site.health === 'error' && site.lastRun?.error) {
    // No trouble that the owner can answer: what failed, and that the app tries again by itself.
    text = `${t('siteHealth.do.failed', { error: site.lastRun.error })} ${t('siteHealth.do.other')}`
  } else if (!site.enabled && site.offBecause) {
    text = t(OFF_BECAUSE[site.offBecause] ?? 'sites.offBecause.other')
    buttons = (
      <Button busy={busy} onClick={() => switchOn.mutate(undefined, { onSuccess: done(t('sites.switchedOn', { name: site.name })) })}>
        {t('siteHealth.do.switchOn')}
      </Button>
    )
  }
  // A list that sends us to another site stands beside any other trouble (docs/PLAN_0.10.md, section 8.2).
  const away = site.moved.filter((x) => x.otherSite)
  const leaveOut = away.map((x) => (
    <Button key={x.list} busy={busy} onClick={() => leave.mutate(x.list, { onSuccess: done(t('sites.moved.done', { list: x.list, name: site.name })) })}>
      {away.length > 1 ? `${t('siteHealth.do.leaveOut')}: ${x.list}` : t('siteHealth.do.leaveOut')}
    </Button>
  ))
  return (
    <div className="w-72 space-y-1.5 whitespace-normal">
      {(text !== '–' || away.length === 0) && <p>{text}</p>}
      {away.length > 0 && <p>{away.map((x) => t('siteHealth.do.moved', { list: x.list, host: hostOf(x.to) })).join(' ')}</p>}
      {(buttons || away.length > 0) && (
        <div className="flex flex-wrap items-center gap-2">
          {buttons}
          {leaveOut}
        </div>
      )}
      <ActionError error={error} />
      {resuming && (
        <ConfirmDialog
          title={t('sites.resumeTitle', { name: site.name })}
          text={`${String(text)} ${t('sites.resumeLimited')}`}
          confirm={t('sites.resume')}
          busy={resume.isPending}
          error={resume.error}
          onConfirm={() => resume.mutate(undefined, { onSuccess: () => setResuming(false) })}
          onClose={() => setResuming(false)}
        />
      )}
    </div>
  )
}

const OFF_BECAUSE: Record<string, Key> = { shopify: 'sites.offBecause.shopify', adults: 'sites.offBecause.adults', noRobots: 'sites.offBecause.noRobots' }
/** The owner's answer about the rules of a source, in the words of its buttons. */
const RULES_ANSWER: Record<RulesAnswer, Key> = { read: 'sites.rules.read', forbidden: 'sites.rules.forbidden', notSure: 'sites.rules.notSure' }

/**
 * Settings, Sites, Data health of a market abroad (docs/PLAN_0.11.md, section 9): one row per source with its key, calls, lines due, offers held, shown,
 * deleted and paired, and one action. The rows come from /data/health; the actions use the source as the cards have it.
 */
export function AbroadHealthTable({ sites, market }: { sites: SourceDto[]; market: string }) {
  const { t, f } = useI18n()
  const health = useDataHealth()
  return (
    <Loaded query={health} rows={2}>
      {(data) => {
        const line = data.markets.find((x) => x.code === market)
        if (!line) return <p className="text-muted">{t('siteHealth.none')}</p>
        const rows = line.sources.flatMap((row) => {
          const site = sites.find((x) => x.code === row.code)
          return site ? [{ row, site }] : []
        })
        return (
          <div className="space-y-4">
            {!line.on && <Notice tone="warn">{t('abroadHealth.off', { market: line.name })}</Notice>}
            <p className="max-w-[80ch] text-sm text-muted">{t('abroadHealth.lead')}</p>
            <Card className="p-0">
              <Table
                stack
                caption={t('abroadHealth.caption')}
                head={[t('abroadHealth.source'), t('siteHealth.action'), t('abroadHealth.key'), t('abroadHealth.rules'), t('abroadHealth.calls'), t('abroadHealth.last'), t('abroadHealth.due'), t('abroadHealth.offers'), t('abroadHealth.paired')]}
                rows={rows.map(({ row, site }) => ({
                  key: row.code,
                  cells: [
                    <span key="name" className="font-medium">
                      {row.name}
                    </span>,
                    <AbroadAction key="action" row={row} site={site} market={line.name} />,
                    <span key="key" className={row.key.lastError ? 'text-warn' : ''}>
                      {site.abroad ? keyNote(site, t, f) : '–'}
                    </span>,
                    row.rules === null
                      ? t('abroadHealth.rulesNone')
                      : row.rulesOn === null
                        ? t(RULES_ANSWER[row.rules])
                        : t('abroadHealth.rulesOn', { answer: t(RULES_ANSWER[row.rules]), day: f.shortDay(day(row.rulesOn)) }),
                    t('abroadHealth.callsOf', { n: f.num(row.callsToday), limit: f.num(row.limit), quota: f.num(row.quotaPerDay) }),
                    <span key="last">
                      {row.lastSuccessAt ? f.relative(row.lastSuccessAt) : t('siteHealth.never')}
                      {row.lastFailureAt && <span className="text-warn">, {t('abroadHealth.failed', { when: f.relative(row.lastFailureAt), error: row.lastError ?? '–' })}</span>}
                    </span>,
                    row.due === 0 && row.overdue === 0 ? '–' : <span key="due" className={row.overdue > 0 ? 'text-warn' : ''}>{t('abroadHealth.dueOf', { due: f.num(row.due), overdue: f.num(row.overdue) })}</span>,
                    `${f.num(row.held)} · ${f.num(row.shown)} · ${f.num(row.deletedToday)}`,
                    row.paired === null ? <span key="paired" className="text-muted">{t('abroadHealth.displayOnly')}</span> : f.num(row.paired),
                  ],
                }))}
              />
            </Card>
          </div>
        )
      }}
    </Loaded>
  )
}

/** The one thing the owner can do about a source abroad. Nothing is switched on without his click; the key is added on the card, never here. */
function AbroadAction({ row, site, market }: { row: AbroadSourceHealthDto; site: SourceDto; market: string }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const path = `/sources/${encodeURIComponent(site.code)}`
  const resume = useAction(() => api.post(`${path}/resume`, {}))
  const switchOn = useAction(() =>
    api.put(path, { enabled: true, minSecondsBetweenRequests: site.minSecondsBetweenRequests, dailyPageLimit: site.dailyPageLimit, readEveryDays: null } satisfies SourceUpdateDto),
  )
  const [resuming, setResuming] = useState(false)
  const card = (label: Key) => (
    <Link to={`/settings/sites?market=${encodeURIComponent(site.market)}`} className={`text-sm ${linkClass}`}>
      {t(label)}
    </Link>
  )
  let text: ReactNode
  let buttons: ReactNode = null
  switch (row.action) {
    case 'marketOff':
      text = t('abroadHealth.do.marketOff', { market })
      buttons = (
        <Link to="/settings" className={`text-sm ${linkClass}`}>
          {t('abroadHealth.do.switchMarket')}
        </Link>
      )
      break
    case 'readRules':
      text = (
        <>
          {t('abroadHealth.do.readRules')} <ExternalLink href={site.termsUrl ?? site.baseUrl}>{t('siteHealth.do.rulesPage')}</ExternalLink>.
        </>
      )
      buttons = <RulesAnswers site={site} />
      break
    case 'rulesForbid':
      text = t('abroadHealth.do.rulesForbid')
      break
    case 'approval':
      text = t('abroadHealth.do.approval', { name: row.name })
      buttons = card('abroadHealth.card')
      break
    case 'robots':
      text = t('abroad.noRobots', { host: hostOf(site.baseUrl), name: row.name })
      buttons = <NoRobotsAnswers site={site} />
      break
    case 'resume':
      text = `${site.blockedAt ? t('abroadHealth.do.stopped', { day: f.shortDay(day(site.blockedAt)) }) : ''} ${site.blockedReason ?? ''}`.trim()
      buttons = (
        <Button busy={resume.isPending} onClick={() => setResuming(true)}>
          {t('sites.resume')}
        </Button>
      )
      break
    case 'addKey':
      text = row.key.lastError
        ? t('abroadHealth.do.keyRefused', { name: row.name, day: row.keyRefusedOn ? f.shortDay(day(row.keyRefusedOn)) : '–', error: row.key.lastError })
        : t('abroadHealth.do.needsKey')
      buttons = card('abroadHealth.do.addKey')
      break
    case 'switchOn':
      text = t(site.offBecause === 'noRobots' ? 'abroadHealth.do.noRobotsNo' : row.key.workedAt ? 'abroadHealth.do.keyWorks' : 'abroadHealth.do.keySet')
      buttons = (
        <Button busy={switchOn.isPending} onClick={() => switchOn.mutate(undefined, { onSuccess: () => toast({ text: t('sites.switchedOn', { name: site.name }) }) })}>
          {t('siteHealth.do.switchOn')}
        </Button>
      )
      break
    case 'callsUsed':
      text = t('abroadHealth.do.callsUsed')
      break
    default:
      text = t('abroadHealth.do.nothing')
  }
  return (
    <div className="w-72 space-y-1.5 whitespace-normal">
      <p>{text}</p>
      {buttons && <div className="flex flex-wrap items-center gap-2">{buttons}</div>}
      <ActionError error={resume.error ?? switchOn.error} />
      {resuming && (
        <ConfirmDialog
          title={t('sites.resumeTitle', { name: site.name })}
          text={String(text)}
          confirm={t('sites.resume')}
          busy={resume.isPending}
          error={resume.error}
          onConfirm={() => resume.mutate(undefined, { onSuccess: () => setResuming(false) })}
          onClose={() => setResuming(false)}
        />
      )}
    </div>
  )
}
