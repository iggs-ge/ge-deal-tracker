import { useId, useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router'
import shopRules from '../../../extension/shop-rules.json' with { type: 'json' }
import { api } from '../api/client'
import { useAction, useRuns, useSources, useStatus } from '../api/hooks'
import type { CollectionRunDto, SourceDto, SourceGroup, SourceHealth, SourceUpdateDto } from '../api/types'
import { Meta, SaveLink, Table, useDomain } from '../components/domain'
import { NumberField, SelectField, Switch } from '../components/forms'
import { AboutKeys, AbroadPart, CHECK_KEY, keyNote } from '../components/Abroad'
import { AddShopLink, NoRobotsAnswers, RulesAnswers, ShopSites } from '../components/ShopSites'
import { TypePriceLink } from '../components/shops'
import { UsShopsHealth } from '../components/UsShops'
import { useToast } from '../components/toast'
import { SiteUpdate } from '../components/UpdateNow'
import { ActionError, BackLink, Button, Card, ConfirmDialog, EmptyState, ExternalLink, linkClass, Loaded, Notice, Page, Section, Tag, type Tone } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { addressPath, currentUntil, hostOf } from '../lib/shops'

const GROUPS: SourceGroup[] = ['shop', 'secondHand', 'other', 'abroad']
/** Georgia first and by default, so the page looks as before the USA (docs/PLAN_0.11.md, section 4.1). */
const MARKETS = ['GE', 'US'] as const
const READ_EVERY = [1, 2, 7]
/** A price that is older does not count any more. */
const CURRENT_DAYS = 7

const healthTone: Record<SourceHealth, Tone> = { ok: 'good', warning: 'warn', error: 'bad', blocked: 'warn', off: 'neutral', neverRun: 'neutral' }

/** Which sites are read, how gently, and why one of them stands still. */
export function SitesPage() {
  const { t, f } = useI18n()
  const sources = useSources()
  const status = useStatus().data
  const [params, setParams] = useSearchParams()
  const view = params.get('view') === 'health' ? 'health' : 'cards'
  const market = MARKETS.find((x) => x === params.get('market')) ?? 'GE'
  // The view and the market stay when the other one changes; the filters of one view do not fit the other.
  const go = (nextView: 'cards' | 'health', nextMarket: (typeof MARKETS)[number]) =>
    setParams({ ...(nextView === 'health' ? { view: nextView } : {}), ...(nextMarket === 'GE' ? {} : { market: nextMarket }) }, { replace: true })
  const chooseMarket = (value: (typeof MARKETS)[number]) => go(view, value)
  const choose = (value: 'cards' | 'health') => go(value, market)
  // The health table moved to Data health, so one question has one screen (docs/PLAN_0.12.md, section 5.3). Its filter and market go along.
  if (view === 'health') {
    const show = params.get('show')
    const query = new URLSearchParams({ ...(show ? { show } : {}), ...(market === 'GE' ? {} : { market }) }).toString()
    return <Navigate replace to={`/dashboards/data${query ? `?${query}` : ''}`} />
  }
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('nav.sites')} lead={t('sites.lead')}>
        <div className="flex flex-wrap gap-4">
        <div className="w-56">
          <SelectField label={t('sites.view')} value={view} onChange={choose} options={(['cards', 'health'] as const).map((x) => ({ value: x, label: t(`sites.view.${x}`) }))} />
        </div>
        <div className="w-56">
          <SelectField label={t('sites.market')} value={market} onChange={chooseMarket} options={MARKETS.map((x) => ({ value: x, label: x === 'GE' ? 'Georgia' : 'USA' }))} />
        </div>
        </div>
        {market === 'US' && <AboutKeys />}
        <Loaded query={sources}>
          {(all) => { const items = all.filter((x) => x.market === market); return (
            <div className="space-y-8">
              {GROUPS.filter((group) => items.some((x) => x.group === group)).map((group) => (
                <Section key={group} title={t(`sites.group.${group}`)} actions={group === 'shop' && <AddShopLink />}>
                  {group === 'shop' ? (
                    <ShopSites sites={items.filter((x) => x.group === group)} card={(source) => <SourceCard source={source} />} />
                  ) : (
                  <ul className="grid grid-cols-1 items-start gap-5 md:grid-cols-2 xl:grid-cols-3">
                    {items
                      .filter((x) => x.group === group)
                      .map((source) => (
                        <li key={source.code}>
                          <SourceCard source={source} />
                        </li>
                      ))}
                  </ul>
                  )}
                  {group === 'shop' && <OffLimits />}
                </Section>
              ))}
            </div>
          )}}
        </Loaded>
        {status?.usdRateValidFrom && status.usdRate !== null && (
          <p className="text-sm text-muted">{t('sites.rate', { rate: f.num(status.usdRate, 4), date: f.day(status.usdRateValidFrom) })}</p>
        )}
        {market === 'US' && <UsShopsHealth />}
        <Runs market={market} />
      </Page>
    </>
  )
}

/** Shops without a switch, and why. */
function OffLimits() {
  const { t } = useI18n()
  return (
    <details className="mt-5 max-w-[80ch] text-sm text-muted">
      <summary className="inline-flex min-h-6 cursor-pointer items-center font-medium text-ink">{t('sites.offLimits')}</summary>
      <div className="mt-1 space-y-1.5">
      <p>{t('sites.offForbidden', { sites: shopRules.forbidden.join(', ') })}</p>
      <p>{t('sites.offRefused', { sites: shopRules.refused.join(', ') })}</p>
      <p className="flex flex-wrap gap-x-4">
        {t('shops.missing')} <TypePriceLink />
        <Link to="/save-page" className={linkClass}>
          {t('save.title')}
        </Link>
      </p>
      </div>
    </details>
  )
}

/** Above this the app was limited in practice (ss.ge, 2026-12-03, after a few dozen pages). */
const carefulLimit = ({ code, group }: SourceDto) => (code === 'ssge' ? 10 : group === 'shop' ? 40 : 30)

function SourceCard({ source }: { source: SourceDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const [seconds, setSeconds] = useState<number | null>(source.minSecondsBetweenRequests)
  const [pages, setPages] = useState<number | null>(source.dailyPageLimit)
  const [every, setEvery] = useState(source.readEveryDays)
  const [resuming, setResuming] = useState(false)
  const save = useAction((input: SourceUpdateDto) => api.put(`/sources/${source.code}`, input))
  const resume = useAction(() => api.post(`/sources/${source.code}/resume`, {}))
  const saved = () => toast({ text: t('common.saved') })
  const shop = source.group === 'shop'
  const market = source.categories.length > 0
  const changed = (shop && every !== source.readEveryDays) || seconds !== source.minSecondsBetweenRequests || pages !== source.dailyPageLimit
  const limited = source.blockedKind === 'rateLimited'
  // A source abroad that refused the owner's key: the site did not stop us, the key is wrong (docs/PLAN_0.11.md, section 4.4).
  const keyRefused = !!source.abroad && !!source.blockedAt && !!source.abroad.key.lastError
  const check = keyRefused ? CHECK_KEY[source.code] : undefined
  const why = keyRefused ? keyNote(source, t, f) : t(limited ? 'sites.rateLimited' : source.blockedKind === 'forbidden' ? 'sites.forbidden' : 'sites.refused')
  // A source abroad is switched on only with its rules answered, its approval and a key; until then the switch says what is missing.
  const waiting = !!source.abroad && !source.enabled && (source.abroad.key.waits !== null || !source.abroad.key.set)
  const waitingId = useId()
  // A key that works is not reading: until the switch is on, the status says off (task test of 0.12, task 10).
  const readyOff = !!source.abroad && !source.enabled && !waiting && !keyRefused && !source.abroad.key.lastError
  const when = source.retryAfter && t('sites.retryAfter', { when: f.dateTime(source.retryAfter) })

  return (
    <Card className="flex h-full flex-col gap-3 p-5 sm:p-6">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0 space-y-1">
          <h2 className="text-lg font-semibold">{source.name}</h2>
          {readyOff ? (
            <Tag tone="neutral">{t('abroad.worksOff')}</Tag>
          ) : (
            <Tag tone={healthTone[source.health]} icon={source.health === 'neverRun' ? 'clock' : undefined}>
              {keyRefused ? t('trouble.keyRefused') : t(`health.${source.health}`)}
            </Tag>
          )}
        </div>
        <div className="flex max-w-40 flex-col items-end gap-1 text-right">
          <Switch
            checked={source.enabled}
            disabled={save.isPending || waiting}
            describedBy={waiting ? waitingId : undefined}
            onChange={(enabled) => save.mutate({ enabled, minSecondsBetweenRequests: source.minSecondsBetweenRequests, dailyPageLimit: source.dailyPageLimit, readEveryDays: null }, { onSuccess: saved })}
            label={t('sites.enabledLabel', { name: source.name })}
          />
          {waiting && (
            <p id={waitingId} className="text-xs text-muted">
              {keyNote(source, t, f)}
            </p>
          )}
          {readyOff && <p className="text-xs font-medium">{t('abroad.switchOn')}</p>}
        </div>
      </div>

      {source.blockedAt && (
        <Notice tone="warn" title={t('sites.stoppedAt', { when: f.relative(source.blockedAt) })}>
          <p>{why}</p>
          {check && <p className="mt-1">{t(check)}</p>}
          {when && <p className="mt-1">{when}</p>}
          <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-2">
            <Button className="bg-surface" onClick={() => setResuming(true)}>
              {t(keyRefused ? 'abroad.tryAgain' : 'sites.resume')}
            </Button>
            {!source.abroad && <SaveLink sources={[source.code]} />}
          </div>
        </Notice>
      )}

      {source.abroad && source.needsYou === 'readRules' && (
        <div className="space-y-2 text-sm">
          {source.termsUrl && <ExternalLink href={source.termsUrl}>{t('sites.rules.open')}</ExternalLink>}
          <RulesAnswers site={source} />
        </div>
      )}
      {source.abroad && source.needsYou === 'noRobots' && !source.blockedAt && (
        <div className="space-y-2 text-sm">
          <p>{t('abroad.noRobots', { host: hostOf(source.baseUrl), name: source.name })}</p>
          <NoRobotsAnswers site={source} />
        </div>
      )}
      {source.abroad && <AbroadPart source={source} />}
      {source.abroad && (
        <SelectField
          label={t('abroad.limits')}
          value={String(source.dailyPageLimit)}
          onChange={(value) => save.mutate({ enabled: source.enabled, minSecondsBetweenRequests: source.minSecondsBetweenRequests, dailyPageLimit: Number(value), readEveryDays: null }, { onSuccess: saved })}
          options={[...new Set([...source.abroad.limits, source.dailyPageLimit])].toSorted((a, b) => a - b).map((n) => ({ value: String(n), label: f.num(n) }))}
        />
      )}

      <div className="flex-1 space-y-0.5 text-sm">
        {source.abroad ? null : shop ? (
          <ShopFacts source={source} />
        ) : market ? (
          <>
            <p>{t('status.listings', { n: source.listingCount, count: f.num(source.listingCount) })}</p>
            <p>{t('sites.pagesToday', { n: f.num(source.pagesToday), limit: f.num(source.dailyPageLimit) })}</p>
            <Meta items={source.categories.map(domain.categoryLabel)} />
          </>
        ) : (
          <p className="text-muted">{t(source.code === 'nbg' ? 'sites.ratesOnly' : source.code === 'geostat' ? 'sites.priceIndex' : 'sites.official')}</p>
        )}
        {/* A source abroad says how its key stands instead. */}
        {(source.lastSuccessAt || !source.abroad) && <p className="text-muted">{source.lastSuccessAt ? t('sites.lastRead', { when: f.relative(source.lastSuccessAt) }) : t('sites.neverRead')}</p>}
        {source.savedAt && <p className="text-muted">{t('fresh.saved', { when: f.relative(source.savedAt) })}</p>}
        {source.errorsLast24h > 0 && <p className="text-warn">{t('sites.errors', { n: source.errorsLast24h })}</p>}
      </div>
      {shop && <SiteUpdate source={source} />}

      {/* Its state shows; how it is read, its rules and links are under Details (docs/PLAN_0.12.md, section 6, finding 10). */}
      <details className="text-sm">
        <summary className="inline-flex min-h-6 cursor-pointer items-center font-medium">{t('abroad.details')}</summary>
        <div className="mt-1 space-y-0.5">
          {source.code === 'autopapa' && <p className="text-muted">{t('sites.noTerms')}</p>}
          {source.termsUrl && !source.abroad && (
            <p>
              <ExternalLink href={source.termsUrl}>{t('sites.rules.open')}</ExternalLink>
            </p>
          )}
          <p>
            <ExternalLink href={source.baseUrl}>{t('sites.open')}</ExternalLink>
          </p>
        </div>
        {(shop || market) && (
          <form
            className="mt-3 space-y-3"
            onSubmit={(e) => {
              e.preventDefault()
              // Both fields are required, so a valid form has no nulls.
              save.mutate({ enabled: source.enabled, minSecondsBetweenRequests: seconds!, dailyPageLimit: pages!, readEveryDays: shop ? every : null }, { onSuccess: saved })
            }}
          >
            {shop && (
              <SelectField
                label={t('sites.every')}
                value={String(every)}
                onChange={(value) => setEvery(Number(value))}
                options={READ_EVERY.map((n) => ({ value: String(n), label: t(`sites.every.${n as 1 | 2 | 7}`) }))}
              />
            )}
            <div className="grid grid-cols-2 gap-3">
              <NumberField label={t('sites.limit')} value={pages} onChange={setPages} min={0} max={5000} integer required />
              <NumberField label={t('sites.seconds')} value={seconds} onChange={setSeconds} min={shop ? 5 : 3} max={600} integer required unit={t('sites.sec')} />
            </div>
            {pages !== null && pages > carefulLimit(source) && <Notice tone="warn">{t('sites.limitWarning', { n: carefulLimit(source) })}</Notice>}
            {changed && (
              <Button type="submit" kind="primary" busy={save.isPending}>
                {t('common.save')}
              </Button>
            )}
          </form>
        )}
      </details>

      <ActionError error={save.error} />

      {resuming && (
        <ConfirmDialog
          title={t(keyRefused ? 'abroad.tryAgainTitle' : 'sites.resumeTitle', { name: source.name })}
          text={[why, check && t(check), when, keyRefused ? t('abroad.tryAgainText', { name: source.name }) : t(limited ? 'sites.resumeLimited' : 'sites.resumeRefused')].filter(Boolean).join(' ')}
          confirm={t(keyRefused ? 'abroad.tryAgain' : 'sites.resume')}
          busy={resume.isPending}
          error={resume.error}
          onConfirm={() => resume.mutate(undefined, { onSuccess: () => setResuming(false) })}
          onClose={() => setResuming(false)}
        />
      )}
    </Card>
  )
}

/** What a shop site brings, and how long everything takes. The round is as long as the saved limits make it. */
function ShopFacts({ source }: { source: SourceDto }) {
  const { t, f } = useI18n()
  const { roundDays, roundDoneOn } = source
  return (
    <>
      <p>
        {t('count.prices', { n: source.shopItemCount, count: f.num(source.shopItemCount) })}
        {source.notRecognisedCount > 0 && <span className="text-muted">, {t('sites.notRecognised', { n: source.notRecognisedCount, count: f.num(source.notRecognisedCount) })}</span>}
      </p>
      <p>{t('sites.pagesToday', { n: f.num(source.pagesToday), limit: f.num(source.dailyPageLimit) })}</p>
      {roundDays !== null && (
        <p>
          {t('sites.round', { n: roundDays })} {roundDoneOn && t('sites.roundDone', { day: f.dayMonth(roundDoneOn) })}
        </p>
      )}
      {roundDays !== null && roundDays > CURRENT_DAYS && <p className="text-warn">{t('sites.roundLong', { n: roundDays })}</p>}
      {source.cutLists > 0 && <p className="text-muted">{t('sites.cutLists', { n: source.cutLists })}</p>}
      {source.needsYou === 'pageChanged' && source.troubleSince && (
        <p className="text-warn">
          {t('sites.pageChanged', { day: f.dayMonth(source.troubleSince) })} <PricesAfterChange source={source} />
        </p>
      )}
      {source.moved.map((x) => (
        <p key={x.list} className={x.otherSite ? 'text-warn' : 'text-muted'}>
          {x.otherSite
            ? t('sites.moved.other', { list: x.list, host: hostOf(x.to), day: f.shortDay(Date.parse(x.at)) })
            : t('sites.moved.same', { day: f.shortDay(Date.parse(x.at)), path: addressPath(x.to) })}
        </p>
      ))}
    </>
  )
}

/** What the changed pages mean for its prices: they count 7 days from the last day one was seen, unless its other lists still bring new ones. */
function PricesAfterChange({ source }: { source: SourceDto }) {
  const { t, f } = useI18n()
  if (source.lastSeenOn === null) return t('sites.pageChanged.noPrices')
  if (source.lastRun?.status === 'ok') return t('sites.pageChanged.othersRead')
  const until = currentUntil(source.lastSeenOn)
  return t(until < today() ? 'sites.pageChanged.grey' : 'sites.pageChanged.until', { until: f.dayMonth(until) })
}

/** The runs of the sources of the chosen market: under the USA no Georgian site, and the other way round. */
function Runs({ market }: { market: string }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const [source, setSource] = useState('')
  const runs = useRuns(50, source)
  const sources = (useSources().data ?? []).filter((x) => x.market === market)
  const codes = new Set(sources.map((x) => x.code))

  // Folded: a look back that is wanted now and then (docs/PLAN_0.12.md, section 6, finding 10).
  return (
    <Section
      title={t('runs.title')}
      folded
      actions={
        <div className="w-52">
          <SelectField
            hideLabel
            label={t('listings.site')}
            value={source}
            onChange={setSource}
            options={[{ value: '', label: t('runs.allSites') }, ...sources.map((s) => ({ value: s.code, label: s.name }))]}
          />
        </div>
      }
    >
      <Loaded query={runs} rows={1}>
        {(all) => {
          const items = all.filter((x) => codes.has(x.sourceCode))
          return items.length === 0 ? (
            <EmptyState title={t('runs.empty')}>{t('runs.emptyText')}</EmptyState>
          ) : (
            <Card className="max-h-[32rem] overflow-y-auto">
              <Table
                caption={t('runs.title')}
                head={[t('runs.started'), t('listings.site'), t('runs.what'), t('runs.result'), t('runs.pages'), t('runs.seen'), t('runs.new'), t('runs.changed'), t('runs.removed')]}
                rows={items.map((run) => ({
                  key: String(run.id),
                  cells: [
                    f.dateTime(run.startedAt),
                    domain.sourceName(run.sourceCode),
                    <div key="what">
                      <p>{t(`run.kind.${run.kind}`)}</p>
                      {run.focusTargetName && <p className="text-muted">{run.focusTargetName}</p>}
                    </div>,
                    <RunResult key="result" run={run} />,
                    run.firstPage !== null && run.lastPage !== null
                      ? t('runs.pageRange', { first: run.firstPage, last: run.lastPage, total: run.totalPages === null ? '?' : f.num(run.totalPages) })
                      : f.num(run.pagesFetched),
                    f.num(run.itemsSeen),
                    f.num(run.newCount),
                    f.num(run.changedCount),
                    f.num(run.removedCount),
                  ],
                }))}
              />
            </Card>
          )
        }}
      </Loaded>
    </Section>
  )
}

const runTone: Record<CollectionRunDto['status'], Tone> = { running: 'neutral', ok: 'good', partial: 'warn', failed: 'bad', blocked: 'bad', interrupted: 'warn' }

function RunResult({ run }: { run: CollectionRunDto }) {
  const { t } = useI18n()
  return (
    <div className="w-56 whitespace-normal">
      <Tag tone={runTone[run.status]} icon={run.status === 'running' ? 'clock' : undefined}>
        {t(`run.status.${run.status}`)}
      </Tag>
      {run.error ? (
        <p className="break-words text-muted">{run.error}</p>
      ) : (
        run.stopReason && run.stopReason !== 'error' && run.stopReason !== 'blocked' && <p className="text-muted">{t(`run.stop.${run.stopReason}`)}</p>
      )}
    </div>
  )
}
