import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import shopRules from '../../../extension/shop-rules.json' with { type: 'json' }
import { api } from '../api/client'
import { useAction, useRuns, useSources, useStatus } from '../api/hooks'
import type { CollectionRunDto, SourceDto, SourceGroup, SourceHealth, SourceUpdateDto } from '../api/types'
import { SiteHealthTable } from '../components/DataHealth'
import { Meta, SaveLink, Table, useDomain } from '../components/domain'
import { NumberField, SelectField, Switch } from '../components/forms'
import { AddShopLink, ShopSites } from '../components/ShopSites'
import { TypePriceLink } from '../components/shops'
import { useToast } from '../components/toast'
import { SiteUpdate } from '../components/UpdateNow'
import { ActionError, BackLink, Button, Card, ConfirmDialog, EmptyState, ExternalLink, linkClass, Loaded, Notice, Page, Section, Tag, type Tone } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { addressPath, currentUntil, hostOf } from '../lib/shops'

const GROUPS: SourceGroup[] = ['shop', 'secondHand', 'other']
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
  const choose = (value: 'cards' | 'health') =>
    setParams(value === 'health' ? { view: value } : {}, { replace: true }) // the filters of the other view do not fit this one
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('nav.sites')} lead={t('sites.lead')}>
        <div className="w-56">
          <SelectField label={t('sites.view')} value={view} onChange={choose} options={(['cards', 'health'] as const).map((x) => ({ value: x, label: t(`sites.view.${x}`) }))} />
        </div>
        <Loaded query={sources}>
          {(items) => view === 'health' ? <SiteHealthTable sites={items} /> : (
            <div className="space-y-10">
              {GROUPS.filter((group) => items.some((x) => x.group === group)).map((group) => (
                <Section key={group} title={t(`sites.group.${group}`)} actions={group === 'shop' && <AddShopLink />}>
                  {group === 'shop' ? (
                    <ShopSites sites={items.filter((x) => x.group === group)} card={(source) => <SourceCard source={source} />} />
                  ) : (
                  <ul className="grid grid-cols-1 gap-5 md:grid-cols-2">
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
          )}
        </Loaded>
        {status?.usdRateValidFrom && status.usdRate !== null && (
          <p className="text-sm text-muted">{t('sites.rate', { rate: f.num(status.usdRate, 4), date: f.day(status.usdRateValidFrom) })}</p>
        )}
        <Runs />
      </Page>
    </>
  )
}

/** Shops without a switch, and why. */
function OffLimits() {
  const { t } = useI18n()
  return (
    <div className="mt-5 max-w-[80ch] space-y-1.5 text-sm text-muted">
      <p>{t('sites.offForbidden', { sites: shopRules.forbidden.join(', ') })}</p>
      <p>{t('sites.offRefused', { sites: shopRules.refused.join(', ') })}</p>
      <p className="flex flex-wrap gap-x-4">
        {t('shops.missing')} <TypePriceLink />
        <Link to="/save-page" className={linkClass}>
          {t('save.title')}
        </Link>
      </p>
    </div>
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
  const why = t(limited ? 'sites.rateLimited' : source.blockedKind === 'forbidden' ? 'sites.forbidden' : 'sites.refused')
  const when = source.retryAfter && t('sites.retryAfter', { when: f.dateTime(source.retryAfter) })

  return (
    <Card className="flex h-full flex-col gap-4 p-5 sm:p-6">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0 space-y-1">
          <h2 className="text-lg font-semibold">{source.name}</h2>
          <Tag tone={healthTone[source.health]} icon={source.health === 'neverRun' ? 'clock' : undefined}>
            {t(`health.${source.health}`)}
          </Tag>
        </div>
        <Switch
          checked={source.enabled}
          disabled={save.isPending}
          onChange={(enabled) => save.mutate({ enabled, minSecondsBetweenRequests: source.minSecondsBetweenRequests, dailyPageLimit: source.dailyPageLimit, readEveryDays: null }, { onSuccess: saved })}
          label={t('sites.enabledLabel', { name: source.name })}
        />
      </div>

      {source.blockedAt && (
        <Notice tone="warn" title={t('sites.stoppedAt', { when: f.relative(source.blockedAt) })}>
          <p>{why}</p>
          {when && <p className="mt-1">{when}</p>}
          <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-2">
            <Button className="bg-surface" onClick={() => setResuming(true)}>
              {t('sites.resume')}
            </Button>
            <SaveLink sources={[source.code]} />
          </div>
        </Notice>
      )}

      <div className="flex-1 space-y-0.5 text-sm">
        {shop ? (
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
        <p className="text-muted">{source.lastSuccessAt ? t('sites.lastRead', { when: f.relative(source.lastSuccessAt) }) : t('sites.neverRead')}</p>
        {source.savedAt && <p className="text-muted">{t('fresh.saved', { when: f.relative(source.savedAt) })}</p>}
        {source.errorsLast24h > 0 && <p className="text-warn">{t('sites.errors', { n: source.errorsLast24h })}</p>}
        {source.code === 'autopapa' && <p className="text-muted">{t('sites.noTerms')}</p>}
        <p>
          <ExternalLink href={source.baseUrl}>{t('sites.open')}</ExternalLink>
        </p>
      </div>

      {shop && <SiteUpdate source={source} />}

      {(shop || market) && (
        <form
          className="space-y-3"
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
      <ActionError error={save.error} />

      {resuming && (
        <ConfirmDialog
          title={t('sites.resumeTitle', { name: source.name })}
          text={[why, when, t(limited ? 'sites.resumeLimited' : 'sites.resumeRefused')].filter(Boolean).join(' ')}
          confirm={t('sites.resume')}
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

function Runs() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const [source, setSource] = useState('')
  const runs = useRuns(50, source)
  const sources = useSources().data ?? []

  return (
    <Section
      title={t('runs.title')}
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
        {(items) =>
          items.length === 0 ? (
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
        }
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
