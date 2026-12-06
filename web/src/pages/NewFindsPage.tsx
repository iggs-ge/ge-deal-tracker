import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useAlerts, useDeals, useFocusTargets, useStatus } from '../api/hooks'
import type { DealDto, DealsSeenDto, DealStatus } from '../api/types'
import { Offer, Reasons, SaveLink, ScaleNote, useDomain } from '../components/domain'
import { Segmented, SelectField } from '../components/forms'
import { ShopMessage } from '../components/shops'
import { useToast } from '../components/toast'
import { ActionError, Button, ButtonLink, EmptyState, linkClass, Loaded, Page, RowList, Section, Tag } from '../components/ui'
import { useI18n } from '../i18n'
import { isPast } from '../lib/format'
import { useFilterParams } from '../lib/useParams'

/** Which finds are new on this visit. They stay marked until the customer leaves, although the server already knows they were seen. */
function useFresh(deals: DealDto[] | undefined) {
  const client = useQueryClient()
  const [fresh, setFresh] = useState<ReadonlySet<number>>(new Set())
  const sent = useRef(new Set<number>())
  const added = (deals ?? []).filter((d) => d.status === 'new' && !fresh.has(d.listing.id)).map((d) => d.listing.id)
  if (added.length > 0) setFresh(new Set([...fresh, ...added]))

  useEffect(() => {
    const listingIds = [...fresh].filter((id) => !sent.current.has(id))
    if (listingIds.length === 0) return
    for (const id of listingIds) sent.current.add(id)
    // When this fails the number in the header stays, which is then the truth.
    void api.post('/deals/seen', { listingIds } satisfies DealsSeenDto).then(
      () => client.invalidateQueries({ queryKey: ['/status'] }),
      () => undefined,
    )
  }, [fresh, client])
  return fresh
}

export function NewFindsPage() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const target = get('target')
  const dismissed = get('show') === 'dismissed'
  const deals = useDeals({ days: 7, focusTargetId: target, status: dismissed ? 'dismissed' : '' })
  const targets = useFocusTargets().data ?? []
  const fresh = useFresh(deals.data)

  return (
    <Page title={t('new.title')} lead={t('new.lead')} actions={<ButtonLink to="/settings/watch">{t('nav.watch')}</ButtonLink>}>
      {!target && !dismissed && <InShops />}
      <Section title={t('nav.secondHand')}>
        <div className="space-y-6">
      {(targets.length > 0 || dismissed) && (
        <div className="flex flex-wrap items-end gap-4">
          <div className="w-full sm:w-72">
            <SelectField
              label={t('new.target')}
              value={target}
              onChange={(value) => set({ target: value })}
              options={[{ value: '', label: t('common.all') }, ...targets.map((x) => ({ value: String(x.id), label: x.name }))]}
            />
          </div>
          <Segmented
            label={t('new.show')}
            value={dismissed ? 'dismissed' : ''}
            onChange={(show) => set({ show })}
            options={[
              { value: '', label: t('new.showOpen') },
              { value: 'dismissed', label: t('new.showDismissed') },
            ]}
          />
        </div>
      )}
      <Loaded query={deals}>
        {(items) =>
          items.length === 0 ? (
            <Empty dismissed={dismissed} />
          ) : (
            <>
              <ScaleNote listings={items.map((x) => x.listing)} />
              <RowList>
                {items.map((deal) => (
                  <li key={deal.listing.id}>
                    <Find deal={deal} fresh={fresh.has(deal.listing.id)} />
                  </li>
                ))}
              </RowList>
            </>
          )
        }
      </Loaded>
        </div>
      </Section>
    </Page>
  )
}

const DAYS = 7 * 86_400_000

/** What "My list" found in shops. The messages carry no mark, so the newest ones are the new ones, as many as the header says. */
function InShops() {
  const { t, f } = useI18n()
  const client = useQueryClient()
  const count = useStatus().data?.newShopFindCount
  const [since] = useState(() => Date.now() - DAYS)
  const found = (useAlerts().data ?? []).filter((x) => x.kind === 'shopPrice' && Date.parse(x.createdAt) > since)
  // Kept until the customer leaves, although the server already knows that they were seen.
  const [fresh, setFresh] = useState(0)
  if (count !== undefined && count > fresh) setFresh(count)
  useEffect(() => {
    if (!count) return
    // When this fails the number in the header stays, which is then the truth.
    void api.post('/shops/finds/seen', {}).then(
      () => client.invalidateQueries({ queryKey: ['/status'] }),
      () => undefined,
    )
  }, [count, client])
  if (found.length === 0) return null
  return (
    <Section title={t('shopSearch.inShops')} actions={<ButtonLink to="/my-list">{t('nav.myList')}</ButtonLink>}>
      <RowList>
        {found.map((x, i) => (
          <li key={x.id} className="space-y-1 px-4 py-3.5 sm:px-5">
            <p className="flex flex-wrap gap-x-3 text-sm text-muted">
              {i < fresh && (
                <Tag tone="good" icon="bell">
                  {t('new.mark')}
                </Tag>
              )}
              {t('new.found', { when: f.relative(x.createdAt) })}
            </p>
            <ShopMessage alert={x} />
          </li>
        ))}
      </RowList>
    </Section>
  )
}

function Find({ deal, fresh }: { deal: DealDto; fresh: boolean }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const setStatus = useAction((status: DealStatus) => api.patch(`/deals/${deal.listing.id}`, { status }))
  const names = [...new Map(deal.hits.map((x) => [x.focusTargetId, x.focusTargetName])).entries()]
  // Where the price stands is already said above, also for the rule "good deal".
  const reasons = deal.hits.flatMap((x) => x.reasons).filter((r, i, all) => r.signal !== 'goodDeal' && r.signal !== 'belowMarketPct' && all.findIndex((x) => x.signal === r.signal) === i)
  const dismissed = deal.status === 'dismissed'
  return (
    <div>
      <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 px-4 pt-3 text-sm text-muted sm:px-5">
        {fresh && (
          <Tag tone="good" icon="bell">
            {t('new.mark')}
          </Tag>
        )}
        <span>{t('new.found', { when: f.relative(deal.firedAt) })}</span>
        {names.map(([id, name]) => (
          <Link key={id} to={`/settings/watch/${id}`} className={linkClass}>
            {name}
          </Link>
        ))}
      </div>
      <Offer listing={deal.listing}>
        <Reasons reasons={reasons} />
        <Button
          kind="plain"
          className="-ml-2"
          busy={setStatus.isPending}
          onClick={() =>
            setStatus.mutate(dismissed ? 'seen' : 'dismissed', {
              onSuccess: () => {
                if (!dismissed) toast({ text: t('new.dismissed'), actions: [{ label: t('common.undo'), run: () => setStatus.mutate('seen') }] })
              },
            })
          }
        >
          {t(dismissed ? 'new.restore' : 'new.dismiss')}
        </Button>
        <ActionError error={setStatus.error} />
      </Offer>
    </div>
  )
}

/** Nothing new: when the app looks next, or why it does not look. */
function Empty({ dismissed }: { dismissed: boolean }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const targets = useFocusTargets().data
  const status = useStatus().data
  const blocked = status?.blockedSources ?? []
  if (dismissed) return <EmptyState title={t('new.noneDismissed')} />
  if (!targets) return null

  const active = targets.filter((x) => x.active)
  if (active.length === 0) {
    return (
      <EmptyState
        title={t('watch.emptyTitle')}
        action={
          <ButtonLink kind="primary" to="/second-hand">
            {t('watch.choose')}
          </ButtonLink>
        }
      >
        {t('watch.emptyText')}
      </EmptyState>
    )
  }
  const next = active
    .flatMap((x) => x.nextFocusRunAt ?? [])
    .toSorted()
    .at(0)
  const stopped = blocked.filter((code) => active.some((x) => x.sourceCodes.includes(code)))
  return (
    <EmptyState
      title={t('new.none')}
      action={
        <>
          <ButtonLink kind="primary" to="/second-hand">
            {t('nav.deals')}
          </ButtonLink>
          <SaveLink button sources={stopped} />
          {stopped.length > 0 && <ButtonLink to="/settings/sites">{t('noDeal.sites')}</ButtonLink>}
        </>
      }
    >
      <p>
        {status?.readsSites === false
          ? t('watch.reason.workerOff')
          : next
            ? isPast(next)
              ? t('new.nextSoon')
              : t('new.next', { when: f.dateTime(next) })
            : t('new.noNext')}
      </p>
      {stopped.length > 0 && <p className="mt-2">{t('new.stopped', { sites: domain.siteNames(stopped) })}</p>}
    </EmptyState>
  )
}
