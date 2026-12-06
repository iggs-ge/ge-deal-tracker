import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api } from '../api/client'
import { useAction, useLiveCheckEstimate } from '../api/hooks'
import type { CategoryNodeDto, CategorySiteDto, KeepMode, LiveCheckDto, LiveCheckEstimateDto, LiveCheckInputDto, LiveCheckSiteDto, ProductQuery } from '../api/types'
import { useI18n } from '../i18n'
import { checkPath } from '../lib/products'
import { SaveLink, useDomain } from './domain'
import { Segmented } from './forms'
import { ActionError, Button, ButtonLink, Dialog, Loaded, Notice } from './ui'
import { reportsCheckFirst } from './WatchDialog'
import { useWider } from './Wider'

/** Ads on one page of each site, as its connector reads them. */
const ADS_PER_PAGE: Record<string, number> = { autopapa: 10, ssge: 16, myparts: 20, myhome: 24, mymarket: 28, myauto: 30, gancxadebebi: 30 }

const REASONS = ['off', 'stopped', 'dailyLimit'] as const
const isKnown = (reason: string | null): reason is (typeof REASONS)[number] => REASONS.some((x) => x === reason)

/** "Check now": before anything is asked of a site it says how much that is, how long it takes and what happens to the result. */
export function CheckNowDialog({ query, node, onClose }: { query: ProductQuery; node: CategoryNodeDto; onClose: () => void }) {
  const { t } = useI18n()
  const estimate = useLiveCheckEstimate(query)
  return (
    <Dialog title={t('live.title')} onClose={onClose}>
      <Loaded query={estimate} rows={1}>
        {(data) => <Estimate query={query} node={node} estimate={data} onClose={onClose} />}
      </Loaded>
    </Dialog>
  )
}

function Estimate({ query, node, estimate, onClose }: { query: ProductQuery; node: CategoryNodeDto; estimate: LiveCheckEstimateDto; onClose: () => void }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const navigate = useNavigate()
  const [keep, setKeep] = useState<KeepMode>('once')
  const start = useAction((input: LiveCheckInputDto) => api.post<LiveCheckDto>('/live-checks', input))
  const { pages, seconds, recent, sites } = estimate
  const wider = useWider(query, node.sites)
  const kind = domain.category(node.category)
  // Words from the title are not sent to a site, so the newest of everything is read.
  const onlyWords = Boolean(query.filters.title) && !kind?.fields.some((x) => x.segment && query.filters[x.key])
  const minutes = Math.max(1, Math.round(seconds / 60))
  const ads = sites.reduce((sum, s) => sum + s.pages * (ADS_PER_PAGE[s.sourceCode] ?? 16), 0)

  return (
    <div className="space-y-5">
      {recent && (
        <Notice title={t('live.recent', { when: f.relative(recent.finishedAt ?? recent.createdAt) })}>
          <ButtonLink to={`/checks/${recent.id}`} className="mt-2 bg-surface">
            {t('live.showRecent')}
          </ButtonLink>
        </Notice>
      )}
      {pages > 0 ? (
        <>
          <p>{t('live.estimate', { n: pages, ads: f.num(ads), time: t('time.min', { n: minutes }) })}</p>
          {onlyWords && <p className="text-sm text-muted">{t('live.onlyWords')}</p>}
        </>
      ) : (
        <>
          <p className="font-medium">{t('live.cannot')}</p>
          {wider && <p>{wider.text}</p>}
        </>
      )}
      <ul className="space-y-1 text-sm">
        {sites.map((site) => (
          <SiteLine key={site.sourceCode} site={site} place={node.sites.find((s) => s.sourceCode === site.sourceCode)} />
        ))}
      </ul>
      <p className="text-sm empty:hidden">
        <SaveLink sources={sites.filter((s) => s.reason === 'stopped' || s.reason === 'off').map((s) => s.sourceCode)} />
      </p>
      {pages > 0 ? (
        <form
          className="space-y-5"
          onSubmit={(e) => {
            e.preventDefault()
            start.mutate(
              { query, name: domain.fullName(query, node), keep, refreshMinutes: null, alerts: true },
              { onSuccess: (check) => void navigate(`/checks/${check.id}`) },
            )
          }}
        >
          <div className="space-y-2">
            <Segmented
              label={t('live.keep')}
              value={keep}
              onChange={setKeep}
              options={[
                { value: 'once', label: t('live.once') },
                { value: 'follow', label: t('live.follow') },
              ]}
            />
            <p className="text-sm text-muted">{keep === 'once' ? t('live.onceText') : `${t(reportsCheckFirst(node.category) ? 'watch.reportsBoth' : 'watch.reportsGood')} ${t('live.followText')}`}</p>
          </div>
          <div className="flex flex-wrap items-center justify-end gap-3">
            <ActionError error={start.error} />
            <Button onClick={onClose}>{t('common.cancel')}</Button>
            <Button kind="primary" type="submit" busy={start.isPending}>
              {t('live.start')}
            </Button>
          </div>
        </form>
      ) : (
        <div className="flex flex-wrap justify-end gap-3">
          <Button onClick={onClose}>{t('common.close')}</Button>
          <ButtonLink kind={wider ? 'secondary' : 'primary'} to={checkPath(query)}>
            {t('nav.check')}
          </ButtonLink>
          {wider?.links}
        </div>
      )}
    </div>
  )
}

function SiteLine({ site, place }: { site: LiveCheckSiteDto; place: CategorySiteDto | undefined }) {
  const { t } = useI18n()
  const domain = useDomain()
  const name = domain.sourceName(site.sourceCode)
  if (site.reason === 'categoryUnknown' && place) return <li className="text-muted">{domain.unknownAt(place)}</li>
  if (site.pages === 0) return <li className="text-muted">{isKnown(site.reason) ? t(`live.reason.${site.reason}`, { site: name }) : t('live.reason.other', { site: name })}</li>
  return <li>{t('live.site', { site: name, n: site.pages, left: site.pagesLeftToday, limit: site.dailyPageLimit })}</li>
}
