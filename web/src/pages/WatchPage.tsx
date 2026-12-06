import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useFocusTargets, useRules, useSources, useStatus } from '../api/hooks'
import type { CoverageDto, FocusTargetDto, FocusTargetInputDto, RunKind, RunQueuedDto } from '../api/types'
import { isStopped, Meta, SaveLink, useDomain } from '../components/domain'
import { Switch } from '../components/forms'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, ButtonLink, Card, ConfirmDialog, EmptyState, linkClass, Loaded, Page } from '../components/ui'
import { NoTelegram } from '../components/WatchDialog'
import { useI18n } from '../i18n'
import { describeFilters } from '../lib/filters'
import { isPast } from '../lib/format'
import { productPath } from '../lib/products'

/** The part of a watched product that can be saved. */
const toInput = (x: FocusTargetDto): FocusTargetInputDto => ({
  name: x.name,
  category: x.category,
  categoryCode: x.categoryCode,
  sourceCodes: x.sourceCodes,
  filters: x.filters,
  refreshMinutes: x.refreshMinutes,
  ruleIds: x.ruleIds,
  alertsEnabled: x.alertsEnabled,
  active: x.active,
})

export function WatchPage() {
  const { t } = useI18n()
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('nav.watch')} lead={t('watch.lead')} actions={<Choose />}>
        <WatchList />
      </Page>
    </>
  )
}

function Choose() {
  const { t } = useI18n()
  return (
    <ButtonLink kind="primary" to="/second-hand">
      {t('watch.choose')}
    </ButtonLink>
  )
}

/** Everything of second-hand that is watched. Also on "My list". */
export function WatchList() {
  const { t } = useI18n()
  const targets = useFocusTargets()
  return (
    <Loaded query={targets}>
      {(items) =>
        items.length === 0 ? (
          <EmptyState title={t('watch.emptyTitle')} action={<Choose />}>
            {t('watch.emptyText')}
          </EmptyState>
        ) : (
          <ul className="space-y-5">
            {items.map((target) => (
              <li key={target.id}>
                <TargetCard target={target} />
              </li>
            ))}
          </ul>
        )
      }
    </Loaded>
  )
}

const REASONS = ['alreadyQueued', 'noSite', 'sweepDone', 'dailyLimit', 'workerOff'] as const
const isKnown = (reason: string): reason is (typeof REASONS)[number] => REASONS.some((x) => x === reason)

function TargetCard({ target }: { target: FocusTargetDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const rules = useRules().data
  const sources = useSources().data
  const status = useStatus().data
  const telegram = status?.telegramConnected
  const [confirming, setConfirming] = useState(false)
  const category = domain.category(target.category)
  const filters = category ? describeFilters(target.filters, category, t, f) : []
  const stopped = target.sourceCodes.filter((code) => sources?.some((s) => s.code === code && (s.health === 'blocked' || s.health === 'off')))
  const unknown = domain.node(target.categoryCode)?.sites.filter((s) => target.sourceCodes.includes(s.sourceCode) && !isStopped(s) && !s.categoryKnown) ?? []

  const setActive = useAction((active: boolean) => api.put(`/focus-targets/${target.id}`, { ...toInput(target), active }))
  const run = useAction((kind: RunKind) => api.post<RunQueuedDto>(`/focus-targets/${target.id}/run`, { kind }))
  const remove = useAction(() => api.delete(`/focus-targets/${target.id}`))

  const start = (kind: RunKind) =>
    run.mutate(kind, {
      onSuccess: (result) =>
        toast({ text: result.queued ? t('watch.queued') : result.reason && isKnown(result.reason) ? t(`watch.reason.${result.reason}`) : t('watch.notQueued') }),
    })

  return (
    <Card>
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0 space-y-1">
          <h2 className="text-lg font-semibold break-words">
            {target.categoryCode ? (
              <Link to={productPath({ categoryCode: target.categoryCode, filters: target.filters })} className="hover:text-link">
                {target.name}
              </Link>
            ) : (
              target.name
            )}
          </h2>
          <Meta items={[target.categoryCode ? domain.nodeLabel(target.categoryCode) : domain.categoryLabel(target.category), domain.siteNames(target.sourceCodes)]} />
        </div>
        <Switch checked={target.active} disabled={setActive.isPending} onChange={(active) => setActive.mutate(active)} label={t('watch.activeLabel', { name: target.name })} />
      </div>

      {filters.length > 0 && (
        <dl className="mt-3 flex flex-wrap gap-x-6 gap-y-1.5 text-sm">
          {filters.map((x) => (
            <div key={x.key} className="flex gap-1.5">
              <dt className="text-muted">{x.label}</dt>
              <dd className="font-medium">{x.text}</dd>
            </div>
          ))}
        </dl>
      )}

      <div className="mt-4 grid gap-x-10 gap-y-3 border-t border-line pt-4 text-sm md:grid-cols-2">
        <div className="space-y-1">
          <p>
            <Link to={`/new?target=${target.id}`} className={linkClass}>
              {target.newDealCount > 0 ? t('watch.newFinds', { n: target.newDealCount, count: f.num(target.newDealCount) }) : t('watch.noNewFinds')}
            </Link>
          </p>
          <p>
            <Link to={`/listings?focusTargetId=${target.id}`} className={linkClass}>
              {t('watch.matches', { n: target.matchCount, count: f.num(target.matchCount) })}
            </Link>
          </p>
          <p className="text-muted">
            {target.ruleIds.length === 0 ? t('watch.noRules') : t('watch.rules', { rules: target.ruleIds.map((id) => rules?.find((r) => r.id === id)).map((r) => (r?.isDefault ? t('rules.default') : (r?.name ?? '?'))).join('; ') })}
          </p>
          {telegram === false && <NoTelegram />}
          {telegram && <p className="text-muted">{t(target.alertsEnabled ? 'watch.alertsOn' : 'watch.alertsOff')}</p>}
        </div>
        <div className="space-y-1 text-muted">
          {stopped.length > 0 && (
            <p className="text-warn">
              {t('watch.siteStopped', { sites: domain.siteNames(stopped) })} <SaveLink sources={stopped} />
            </p>
          )}
          {unknown.map((s) => (
            <p key={s.sourceCode} className="text-warn">
              {domain.unknownAt(s)}
            </p>
          ))}
          {stopped.length + unknown.length < target.sourceCodes.length && <p>{t('watch.refresh', { interval: f.interval(target.refreshMinutes) })}</p>}
          <p>{target.lastFocusRunAt ? t('watch.lastRun', { when: f.relative(target.lastFocusRunAt) }) : t('watch.neverRun')}</p>
          {!target.active ? (
            <p>{t('watch.paused')}</p>
          ) : status?.readsSites === false ? (
            <p className="text-warn">{t('watch.reason.workerOff')}</p>
          ) : (
            target.nextFocusRunAt && <p>{isPast(target.nextFocusRunAt) ? t('new.nextSoon') : t('new.next', { when: f.dateTime(target.nextFocusRunAt) })}</p>
          )}
        </div>
      </div>

      {target.coverage.length > 0 && (
        <details className="mt-4 border-t border-line pt-4">
          <summary className={`w-fit text-sm ${linkClass}`}>{t('coverage.title')}</summary>
          <p className="mt-2 max-w-[70ch] text-sm text-muted">{t('coverage.hint')}</p>
          <ul className="mt-4 grid gap-x-10 gap-y-4 md:grid-cols-2">
            {target.coverage.map((c) => (
              <Coverage key={c.sourceCode} coverage={c} />
            ))}
          </ul>
          <Button className="mt-4" busy={run.isPending} disabled={!target.active} onClick={() => start('sweep')}>
            {t('watch.sweepNow')}
          </Button>
        </details>
      )}

      <div className="mt-4 flex flex-wrap items-center gap-2 border-t border-line pt-4">
        <ButtonLink to={`/settings/watch/${target.id}`}>{t('common.edit')}</ButtonLink>
        <Button busy={run.isPending} disabled={!target.active} onClick={() => start('focus')}>
          {t('watch.runNow')}
        </Button>
        <Button kind="danger" onClick={() => setConfirming(true)}>
          {t('watch.stop')}
        </Button>
        <ActionError error={setActive.error ?? run.error} />
      </div>

      {confirming && (
        <ConfirmDialog
          title={t('watch.stopTitle', { name: target.name })}
          text={t('watch.stopText')}
          confirm={t('watch.stop')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => toast({ text: t('watch.stoppedToast') }) })}
          onClose={() => setConfirming(false)}
        />
      )}
    </Card>
  )
}

function Coverage({ coverage: c }: { coverage: CoverageDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const name = domain.sourceName(c.sourceCode)
  return (
    <li className="text-sm">
      <div className="flex justify-between gap-4">
        <span className="font-medium">{name}</span>
        <span>{c.percent === null ? t('coverage.unknown') : f.pct(c.percent, 0)}</span>
      </div>
      <div
        role="progressbar"
        aria-label={t('coverage.of', { site: name })}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={c.percent === null ? undefined : Math.round(c.percent)}
        className="my-1.5 h-1.5 overflow-hidden rounded-full bg-series/15"
      >
        <div className="h-full rounded-full bg-series" style={{ width: `${Math.min(100, c.percent ?? 0)}%` }} />
      </div>
      <p className="text-muted">
        {c.totalPages === null ? t('coverage.pages', { pages: f.num(c.pagesCovered) }) : t('coverage.pagesOf', { pages: f.num(c.pagesCovered), total: f.num(c.totalPages) })}
        {c.totalCount !== null && `, ${t('coverage.count', { n: c.totalCount, count: f.num(c.totalCount) })}`}
      </p>
      <p className="text-muted">
        {t('coverage.cap', { cap: c.pageCapPerDay })}
        {c.daysForFullPass !== null && `. ${t('coverage.days', { n: c.daysForFullPass })}`}
      </p>
      {c.lastFullPassAt && <p className="text-muted">{t('coverage.lastFull', { when: f.relative(c.lastFullPassAt) })}</p>}
      {!c.removalsDetected && <p className="mt-1 text-warn">{t('coverage.noRemovals')}</p>}
    </li>
  )
}
