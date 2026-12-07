import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { ApiError, api } from '../api/client'
import { isOpenUpdate, useAction, useUpdate, useUpdateEstimate, useUpdates } from '../api/hooks'
import type { UpdateDto, UpdateInputDto, UpdatePlanDto, UpdateReason, UpdateRefusedDto, UpdateSiteDto, UpdateState } from '../api/types'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { SelectField } from './forms'
import { Icon } from './icons'
import { ActionError, Button, Dialog, Loaded, Notice } from './ui'

/** "Update now" for one product, one search or one site (docs/PLAN_0.10.md, section 7). An estimate always comes first, and it asks no site. */

const WITH_DAY: UpdateReason[] = ['refused', 'forbidden', 'pageChanged', 'notLearned', 'notThere']

/** Why a shop is not read, with its day where there is one. */
export function useReasonText() {
  const { t, f } = useI18n()
  return (reason: UpdateReason, day: string | null) => {
    if (!WITH_DAY.includes(reason)) return t(`update.reason.${reason as 'off'}`)
    const key = reason as 'refused' | 'forbidden' | 'pageChanged' | 'notLearned' | 'notThere'
    return day ? t(`update.reason.${key}`, { day: f.dayMonth(day) }) : t(`update.reason.${key}.plain`)
  }
}

const minutesOf = (seconds: number) => Math.max(1, Math.round(seconds / 60))

/** The button, its dialog, and the update it asked for. */
export function UpdateButton({ input, name, onAsked, kind = 'secondary' }: { input: UpdateInputDto; name: string; onAsked?: (update: UpdateDto) => void; kind?: 'primary' | 'secondary' }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  return (
    <>
      <Button kind={kind} onClick={() => setOpen(true)}>
        {t('update.button')}
      </Button>
      {open && <UpdateDialog input={input} name={name} onClose={() => setOpen(false)} onAsked={onAsked} />}
    </>
  )
}

export function UpdateDialog({ input, name, onClose, onAsked }: { input: UpdateInputDto; name: string; onClose: () => void; onAsked?: (update: UpdateDto) => void }) {
  const { t } = useI18n()
  const [kind, setKind] = useState(input.kind ?? '')
  const asked = { ...input, kind: kind || null }
  const estimate = useUpdateEstimate(asked)
  return (
    <Dialog title={t('update.title', { name })} onClose={onClose}>
      <Loaded query={estimate} rows={2}>
        {(plan) => (
          <Estimate plan={plan} input={asked} onClose={onClose} onAsked={onAsked}>
            {input.scope === 'site' && plan.kinds.length > 0 && (
              <SelectField
                label={t('update.lists')}
                value={kind}
                onChange={setKind}
                options={[{ value: '', label: t('update.lists.next') }, ...plan.kinds.map((x) => ({ value: x.value, label: t('update.lists.kind', { kind: x.name }) }))]}
              />
            )}
          </Estimate>
        )}
      </Loaded>
    </Dialog>
  )
}

function Estimate({ plan, input, onClose, onAsked, children }: { plan: UpdatePlanDto; input: UpdateInputDto; onClose: () => void; onAsked?: (update: UpdateDto) => void; children: ReactNode }) {
  const { t } = useI18n()
  const reasonText = useReasonText()
  const ask = useAction((tomorrow: boolean) => api.post<UpdateDto>('/shops/updates', { ...input, tomorrow }))
  const refused = ask.error instanceof ApiError && ask.error.status === 409 ? (ask.error.problem as unknown as UpdateRefusedDto) : null
  const go = (tomorrow: boolean) =>
    ask.mutate(tomorrow, {
      onSuccess: (update) => {
        onAsked?.(update)
        onClose()
      },
    })
  // The same was asked a moment ago: follow that one instead of asking again.
  const earlier = refused?.problem === 'same' ? refused.id : null
  const see = useAction((id: number) => api.get<UpdateDto>(`/shops/updates/${id}`))
  const canRead = plan.sites.length > 0
  // Only when midnight can change something: the pages of the day, or a page that the round learns today: it is planned again at 00:00, before the round of that day. Not for a stopped site or a typed price.
  const canWait = plan.notNow.some((x) => x.reason === 'noPages' || (x.reason === 'notLearned' && x.day !== null && x.day <= today()))
  return (
    <div className="space-y-5">
      {children}
      {canRead ? (
        <div className="space-y-1">
          <p>{t('update.canRead', { n: plan.sites.length, pages: plan.pages, time: t('time.min', { n: minutesOf(plan.seconds) }) })}</p>
          {input.scope === 'search' && <p className="text-sm text-muted">{t('update.goods', { n: plan.goods })}</p>}
          {input.scope === 'site' && <p className="text-sm text-muted">{t('update.siteHint')}</p>}
        </div>
      ) : (
        <p className="font-medium">{t('update.nothing')}</p>
      )}
      {canRead && (
        <ul aria-label={t('update.button')} className="space-y-1 text-sm">
          {plan.sites.map((site) => (
            <SiteLine key={site.source} site={site} />
          ))}
        </ul>
      )}
      {plan.notNow.length > 0 && (
        <div className="space-y-1 text-sm">
          <h3 className="font-medium">{t('update.notNow')}</h3>
          <ul aria-label={t('update.notNow')} className="space-y-1">
            {plan.notNow.map((x) => (
              <li key={`${x.source}-${x.name}-${x.reason}`} className="flex flex-wrap gap-x-3">
                <span className="font-medium">{x.name}</span>
                <span className="text-muted">{reasonText(x.reason, x.day)}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
      {!canRead && <p className="text-sm text-muted">{t('update.fromDb')}</p>}
      {refused ? <Refused refused={refused} /> : <ActionError error={ask.error} />}
      <ActionError error={see.error} />
      <div className="flex flex-wrap items-center justify-end gap-3">
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        {earlier !== null ? (
          <Button
            kind="primary"
            busy={see.isPending}
            onClick={() =>
              see.mutate(earlier, {
                onSuccess: (update) => {
                  onAsked?.(update)
                  onClose()
                },
              })
            }
          >
            {t('update.seeIt')}
          </Button>
        ) : canRead ? (
          <Button kind="primary" busy={ask.isPending} onClick={() => go(false)}>
            {t('update.button')}
          </Button>
        ) : (
          canWait && (
            <Button kind="primary" busy={ask.isPending} onClick={() => go(true)}>
              {t('update.tomorrow')}
            </Button>
          )
        )}
      </div>
      {!canRead && canWait && <p className="text-right text-sm text-muted">{t('update.tomorrowText')}</p>}
    </div>
  )
}

function SiteLine({ site }: { site: UpdateSiteDto }) {
  const { t } = useI18n()
  const kept = site.reserved > 0 && site.free <= site.reserved
  return (
    <li className="flex flex-wrap gap-x-3">
      <span className="font-medium">{site.name}</span>
      <span>{t('update.site.pages', { n: site.pages })}</span>
      <span className="text-muted">({t(kept ? 'update.site.kept' : 'update.site.left', { free: site.free, limit: site.limit })})</span>
    </li>
  )
}

function Refused({ refused }: { refused: UpdateRefusedDto }) {
  const { t, f } = useI18n()
  return (
    <p role="alert" className="text-sm text-bad">
      {refused.problem === 'same' && refused.askedAt ? t('update.refused.same', { when: f.relative(refused.askedAt) }) : t(`update.refused.${refused.problem}`)}
    </p>
  )
}

/** Reads the screen again when the update ends, so every price shows its new age. */
export function useAskedUpdate(find: (update: UpdateDto) => boolean) {
  const client = useQueryClient()
  const [asked, setAsked] = useState<number | null>(null)
  const open = useUpdates().data?.find(find)
  const update = useUpdate(asked ?? open?.id ?? null).data ?? null
  const wasOpen = useRef(false)
  const isOpen = update !== null && isOpenUpdate(update)
  useEffect(() => {
    if (wasOpen.current && !isOpen) void client.invalidateQueries({ predicate: (query) => query.queryKey[0] !== '/status' && query.queryKey[0] !== '/shops/updates' })
    wasOpen.current = isOpen
  }, [isOpen, client])
  return { update, onAsked: (x: UpdateDto) => setAsked(x.id) }
}

/** What an update says about one item: waiting, reading, read again, or why not. Null: it is not in the update. */
function itemUpdate(update: UpdateDto | null, itemId: number): { state: UpdateState; reason: UpdateReason | null; day: string | null } | null {
  if (!update) return null
  const site = update.sites.find((x) => x.items.includes(itemId))
  // Each item for itself: the reason of its shop is about the items that were not read.
  if (site?.state === 'waiting' || site?.state === 'reading') return { state: site.state, reason: null, day: null }
  if (site) return site.found.includes(itemId) ? { state: 'done', reason: null, day: null } : { state: 'nothing', reason: site.reason, day: site.day }
  const notNow = update.notNow.find((x) => x.items.includes(itemId))
  return notNow ? { state: 'nothing', reason: notNow.reason, day: notNow.day } : null
}

/**
 * "Reading…" beside a shop, then what the update found: "Same price." or "New price: … (was …).", or the reason.
 * @param price What the page shows now. Kept while the update waits or reads, to compare with what it found.
 * @param seenAt Of that price. Older than the update: the page has not read the product again yet, so it still says "Reading…".
 */
export function ItemUpdate({ update, itemId, price, seenAt }: { update: UpdateDto | null; itemId: number; price: number; seenAt: string | null }) {
  const { t, f } = useI18n()
  const reasonText = useReasonText()
  const [before, setBefore] = useState<{ id: number; price: number } | null>(null)
  const found = itemUpdate(update, itemId)
  const stale = found?.state === 'done' && (seenAt === null || Date.parse(seenAt) < Date.parse(update!.askedAt))
  const state = found && stale ? { ...found, state: 'reading' as const } : found
  const busy = state?.state === 'waiting' || state?.state === 'reading'
  // The price before this update, once (the way React keeps a value from an earlier render).
  if (busy && update && before?.id !== update.id) setBefore({ id: update.id, price })
  if (!state) return null
  const was = before?.id === update?.id ? before?.price : undefined
  const text =
    state.state !== 'done' || was === undefined
      ? t(`update.state.${state.state}`)
      : was === price
        ? t('update.state.same')
        : t('update.state.newPrice', { price: f.price(price), was: f.price(was) })
  return (
    <p role="status" className={`flex items-center gap-1.5 text-sm ${state.state === 'done' ? 'text-good' : 'text-muted'}`}>
      {busy && <span aria-hidden="true" className="size-2 shrink-0 animate-pulse rounded-full bg-series" />}
      {state.state === 'done' && <Icon name="check" className="size-4" />}
      {text}
      {state.reason && !busy && ` ${reasonText(state.reason, state.day)}`}
    </p>
  )
}

/** The updates that wait or are read now, in the top bar. Nothing when there is none. */
export function UpdatesBadge() {
  const { t } = useI18n()
  const updates = useUpdates().data ?? []
  const [open, setOpen] = useState(false)
  if (updates.length === 0 && !open) return null
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="inline-flex min-h-9 items-center gap-1.5 rounded-full px-3 text-sm font-medium whitespace-nowrap text-ink hover:bg-well"
      >
        <span aria-hidden="true" className="size-2 shrink-0 animate-pulse rounded-full bg-series" />
        {t('update.badge', { n: updates.length })}
      </button>
      {open && (
        <Dialog title={t('update.open')} onClose={() => setOpen(false)}>
          {updates.length === 0 ? (
            <p className="text-muted">{t('update.none')}</p>
          ) : (
            <ul className="space-y-4">
              {updates.map((x) => (
                <OpenUpdate key={x.id} update={x} />
              ))}
            </ul>
          )}
        </Dialog>
      )}
    </>
  )
}

function OpenUpdate({ update }: { update: UpdateDto }) {
  const { t, f } = useI18n()
  const stop = useAction(() => api.post<UpdateDto>(`/shops/updates/${update.id}/stop`, {}))
  const pages = update.sites.reduce((sum, x) => sum + x.pages, 0)
  const read = update.sites.reduce((sum, x) => sum + x.read, 0)
  return (
    <li className="flex flex-wrap items-center justify-between gap-3">
      <div className="min-w-0">
        <p className="font-medium break-words">{update.name}</p>
        <p className="text-sm text-muted">
          {update.notBefore && update.state === 'waiting'
            ? t('update.waitsUntil', { time: f.dateTime(update.notBefore) })
            : `${t(`update.state.${update.state}`)} ${t('update.progress', { read, pages })}`}
        </p>
      </div>
      <div className="flex items-center gap-2">
        <ActionError error={stop.error} />
        <Button busy={stop.isPending} onClick={() => stop.mutate()}>
          {t('update.stop')}
        </Button>
      </div>
    </li>
  )
}

/** One line above the results of a search: what an update of this page would read. */
export function FindUpdateLine({ find, name }: { find: string; name: string }) {
  const { t } = useI18n()
  const input: UpdateInputDto = { scope: 'search', productId: null, find, source: null, kind: null, tomorrow: false }
  const plan = useUpdateEstimate(input).data
  const { update, onAsked } = useAskedUpdate((x) => x.scope === 'search' && x.find === find)
  if (!plan) return null
  return (
    <Notice>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm">
          {update && isOpenUpdate(update)
            ? `${t(`update.state.${update.state}`)} ${t('update.progress', { read: update.sites.reduce((s, x) => s + x.read, 0), pages: update.sites.reduce((s, x) => s + x.pages, 0) })}`
            : plan.sites.length > 0
              ? t('update.findLine', { goods: plan.goods, n: plan.sites.length, pages: plan.pages, time: t('time.min', { n: minutesOf(plan.seconds) }) })
              : t('update.findNothing')}
        </p>
        {!(update && isOpenUpdate(update)) && <UpdateButton input={input} name={name} onAsked={onAsked} />}
      </div>
    </Notice>
  )
}

/** On the card of a shop site: what the round would read next, or the lists of one kind. */
export function SiteUpdate({ source }: { source: { code: string; name: string } }) {
  const { t } = useI18n()
  const { update, onAsked } = useAskedUpdate((x) => x.scope === 'site' && x.source === source.code)
  const open = update !== null && isOpenUpdate(update)
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-sm">
      {open ? (
        <p role="status" className="flex items-center gap-1.5">
          <span aria-hidden="true" className="size-2 shrink-0 animate-pulse rounded-full bg-series" />
          {`${t(`update.state.${update.state}`)} ${t('update.progress', { read: update.sites.reduce((s, x) => s + x.read, 0), pages: update.sites.reduce((s, x) => s + x.pages, 0) })}`}
        </p>
      ) : (
        <UpdateButton input={{ scope: 'site', productId: null, find: null, source: source.code, kind: null, tomorrow: false }} name={source.name} onAsked={onAsked} />
      )}
    </div>
  )
}
