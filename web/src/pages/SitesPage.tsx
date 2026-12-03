import { useState } from 'react'
import { api } from '../api/client'
import { useAction, useRuns, useSources, useStatus } from '../api/hooks'
import type { CollectionRunDto, SourceDto, SourceHealth, SourceUpdateDto } from '../api/types'
import { Meta, Table, useDomain } from '../components/domain'
import { NumberField, SelectField, Switch } from '../components/forms'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, Card, ConfirmDialog, EmptyState, ExternalLink, Loaded, Notice, Page, Section, Tag, type Tone } from '../components/ui'
import { useI18n } from '../i18n'

const healthTone: Record<SourceHealth, Tone> = { ok: 'good', warning: 'warn', error: 'bad', blocked: 'warn', off: 'neutral', neverRun: 'neutral' }

/** Which sites are read, how gently, and why one of them stands still. */
export function SitesPage() {
  const { t, f } = useI18n()
  const sources = useSources()
  const status = useStatus().data
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('nav.sites')} lead={t('sites.lead')}>
        <Loaded query={sources}>
          {(items) => (
            <ul className="grid gap-5 md:grid-cols-2">
              {items.map((source) => (
                <li key={source.code}>
                  <SourceCard source={source} />
                </li>
              ))}
            </ul>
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

/** Above this the app was limited in practice (ss.ge, 2026-12-03, after a few dozen pages). */
const carefulLimit = (code: string) => (code === 'ssge' ? 10 : 30)

function SourceCard({ source }: { source: SourceDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const [seconds, setSeconds] = useState<number | null>(source.minSecondsBetweenRequests)
  const [pages, setPages] = useState<number | null>(source.dailyPageLimit)
  const [resuming, setResuming] = useState(false)
  const save = useAction((input: SourceUpdateDto) => api.put(`/sources/${source.code}`, input))
  const resume = useAction(() => api.post(`/sources/${source.code}/resume`, {}))
  const saved = () => toast({ text: t('common.saved') })
  const market = source.categories.length > 0
  const changed = seconds !== source.minSecondsBetweenRequests || pages !== source.dailyPageLimit
  const limited = source.blockedKind === 'rateLimited'
  const why = t(limited ? 'sites.rateLimited' : 'sites.refused')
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
          onChange={(enabled) => save.mutate({ enabled, minSecondsBetweenRequests: source.minSecondsBetweenRequests, dailyPageLimit: source.dailyPageLimit }, { onSuccess: saved })}
          label={t('sites.enabledLabel', { name: source.name })}
        />
      </div>

      {source.blockedAt && (
        <Notice tone="warn" title={t('sites.stoppedAt', { when: f.relative(source.blockedAt) })}>
          <p>{why}</p>
          {when && <p className="mt-1">{when}</p>}
          <Button className="mt-3 bg-surface" onClick={() => setResuming(true)}>
            {t('sites.resume')}
          </Button>
        </Notice>
      )}

      <div className="flex-1 space-y-0.5 text-sm">
        {market ? (
          <>
            <p>{t('status.listings', { n: source.listingCount, count: f.num(source.listingCount) })}</p>
            <p>{t('sites.pagesToday', { n: f.num(source.pagesToday), limit: f.num(source.dailyPageLimit) })}</p>
            <Meta items={source.categories.map(domain.categoryLabel)} />
          </>
        ) : (
          <p className="text-muted">{t(source.code === 'nbg' ? 'sites.ratesOnly' : source.code === 'geostat' ? 'sites.noReader' : 'sites.official')}</p>
        )}
        <p className="text-muted">{source.lastSuccessAt ? t('sites.lastRead', { when: f.relative(source.lastSuccessAt) }) : t('sites.neverRead')}</p>
        {source.errorsLast24h > 0 && <p className="text-warn">{t('sites.errors', { n: source.errorsLast24h })}</p>}
        {source.code === 'autopapa' && <p className="text-muted">{t('sites.noTerms')}</p>}
        <p>
          <ExternalLink href={source.baseUrl}>{t('sites.open')}</ExternalLink>
        </p>
      </div>

      {market && (
        <form
          className="space-y-3"
          onSubmit={(e) => {
            e.preventDefault()
            // Both fields are required, so a valid form has no nulls.
            save.mutate({ enabled: source.enabled, minSecondsBetweenRequests: seconds!, dailyPageLimit: pages! }, { onSuccess: saved })
          }}
        >
          <div className="grid grid-cols-2 gap-3">
            <NumberField label={t('sites.limit')} value={pages} onChange={setPages} min={0} max={5000} integer required />
            <NumberField label={t('sites.seconds')} value={seconds} onChange={setSeconds} min={3} max={600} integer required unit={t('sites.sec')} />
          </div>
          {pages !== null && pages > carefulLimit(source.code) && <Notice tone="warn">{t('sites.limitWarning', { n: carefulLimit(source.code) })}</Notice>}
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
