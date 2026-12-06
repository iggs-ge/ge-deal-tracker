import { useParams } from 'react-router'
import { api } from '../api/client'
import { isRunning, useAction, useLiveCheck } from '../api/hooks'
import type { KeepLiveCheckDto, LiveCheckDto, LiveCheckResultDto } from '../api/types'
import { KindList, NormalPrice, OfferLists } from '../components/Answer'
import { useDomain } from '../components/domain'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, ButtonLink, Card, EmptyState, Loaded, Notice, Page } from '../components/ui'
import { useI18n } from '../i18n'
import { checkPath, productPath } from '../lib/products'

const PROBLEMS = ['refused', 'rateLimited', 'dailyLimit', 'failed', 'appClosed', 'readingOff'] as const
const isKnown = (problem: string): problem is (typeof PROBLEMS)[number] => PROBLEMS.some((x) => x === problem)

/** A check of the sites right now. It goes on when the customer opens another page, and this page finds it again. */
export function LiveCheckPage() {
  const { id = '' } = useParams()
  const check = useLiveCheck(id)
  return <Loaded query={check}>{(data) => <Result data={data} />}</Loaded>
}

function Result({ data }: { data: LiveCheckResultDto }) {
  const { t } = useI18n()
  const domain = useDomain()
  const { check, normalPrice } = data
  const node = domain.node(check.query.categoryCode)
  const name = node ? domain.queryName(check.query, node).name : check.name
  const running = isRunning(check)
  const empty = data.matchCount === 0

  return (
    <>
      <BackLink to={productPath(check.query)}>{name}</BackLink>
      <Page title={t('live.pageTitle', { name })} actions={<ButtonLink to={productPath(check.query)}>{t('live.toProduct')}</ButtonLink>}>
        <Progress check={check} matches={data.matchCount} />
        {normalPrice && <NormalPrice price={normalPrice} mostToPayGel={data.mostToPayGel} />}
        {!normalPrice && !empty && !running && data.groups.length < 2 && <Notice title={t('normal.none')}>{domain.whyNot(data.notEnoughReason, data.groups[0]?.comparables ?? data.comparables)}</Notice>}
        {!normalPrice && <KindList choose groups={data.groups} />}
        <OfferLists goodDeals={data.goodDeals} checkFirst={data.checkFirst} others={data.others} />
        {normalPrice && <KindList choose={false} groups={data.groups} />}
        {empty && !running && (
          <EmptyState
            title={t(check.pagesRead > 0 ? 'live.nothingTitle' : 'live.notReadTitle')}
            action={
              <ButtonLink kind="primary" to={checkPath(check.query)}>
                {t('nav.check')}
              </ButtonLink>
            }
          >
            {t(check.pagesRead > 0 ? 'live.nothing' : 'live.notRead')}
          </EmptyState>
        )}
      </Page>
    </>
  )
}

function Progress({ check, matches }: { check: LiveCheckDto; matches: number }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const stop = useAction(() => api.post(`/live-checks/${check.id}/stop`, {}))
  const keep = useAction(() => api.post(`/live-checks/${check.id}/keep`, { refreshMinutes: 60, alerts: true } satisfies KeepLiveCheckDto))
  const running = isRunning(check)
  const done = check.pagesPlanned === 0 ? 0 : Math.min(100, (check.pagesRead / check.pagesPlanned) * 100)

  return (
    <Card className="space-y-4 p-5 sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-3">
        <div className="space-y-1">
          <h2 role="status" className="font-semibold">
            {check.status === 'running' && check.currentSource ? t('live.reading', { site: domain.sourceName(check.currentSource) }) : t(`live.status.${check.status}`)}
          </h2>
          <p className="text-sm text-muted">
            {t('live.progress', { pages: check.pagesRead, planned: check.pagesPlanned, ads: f.num(check.listingsRead), n: matches, matches: f.num(matches) })}
          </p>
          {running && <p className="text-sm text-muted">{t('live.leave')}</p>}
        </div>
        {running && (
          <Button busy={stop.isPending} onClick={() => stop.mutate()}>
            {t('live.stop')}
          </Button>
        )}
      </div>
      {running && (
        <div role="progressbar" aria-label={t('live.progressLabel')} aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(done)} className="h-1.5 overflow-hidden rounded-full bg-series/15">
          <div className="h-full rounded-full bg-series transition-[width]" style={{ width: `${done}%` }} />
        </div>
      )}
      {check.problem && (
        <Notice tone="warn" title={t(isKnown(check.problem) ? `live.problem.${check.problem}` : 'live.problem.failed')}>
          {(check.problem === 'appClosed' || check.problem === 'readingOff') && <p>{t(`live.todo.${check.problem}`)}</p>}
          {check.pagesRead > 0 && t('live.problemText')}
        </Notice>
      )}
      {!running && (
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2 border-t border-line pt-4 text-sm">
          {check.focusTargetId !== null ? (
            <>
              <p>{t('live.kept')}</p>
              <ButtonLink to={`/settings/watch/${check.focusTargetId}`}>{t('watch.settings')}</ButtonLink>
            </>
          ) : (
            <>
              {check.expiresAt && <p className="text-muted">{t('live.expires', { when: f.dateTime(check.expiresAt) })}</p>}
              <Button kind="primary" busy={keep.isPending} onClick={() => keep.mutate(undefined, { onSuccess: () => toast({ text: t('live.keptToast') }) })}>
                {t('live.follow')}
              </Button>
            </>
          )}
        </div>
      )}
      <ActionError error={stop.error ?? keep.error} />
    </Card>
  )
}
