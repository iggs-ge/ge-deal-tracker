import { useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useAbroadFind, useAbroadPairs, useAbroadProduct, useAbroadSearches, useAction, useSettings } from '../api/hooks'
import type { AbroadBlockDto, AbroadLineDto, AbroadPairDto, AbroadPairInputDto, AbroadPartDto } from '../api/types'
import { useI18n } from '../i18n'
import { AbroadOffers, Estimates, HowWeCount, Offer } from './AbroadOffers'
import { Pager } from './domain'
import { lari } from './Landed'
import { useToast } from './toast'
import { ActionError, Button, ButtonLink, EmptyState, ExternalLink, linkClass, Loaded, Notice, Section, Tag } from './ui'

/** How long each source abroad allows its offers to be shown (abroad-sources.json). */
const SHOWN: Record<string, [string, number]> = { 'ebay-us': ['eBay', 6], bestbuy: ['Best Buy', 24] }

/** The USA is switched on in the settings: nothing about it is asked before. */
export const useUsaOn = () => useSettings().data?.markets.includes('US') ?? false

/**
 * "In the USA" on a Georgian product page (docs/PLAN_0.11.md, section 7.3): US offers that belong to it by codes that a shop prints, by the owner's answer,
 * or that are proposed, each with its dollar price beside the landed price. The Georgian lines above it do not change.
 */
export function UsaBlock({ productId }: { productId: number }) {
  const { t, f } = useI18n()
  const usOn = useUsaOn()
  const block = useAbroadProduct(productId, usOn)
  // Only the sources that can read now are named: one that waits for its approval or key will not look.
  const readable = useAbroadSearches('US', usOn).data?.readable ?? []
  const [unpairedShown, setUnpairedShown] = useState(false)
  if (!usOn || !block.data?.marketOn) return null
  const data = block.data
  const unpaired = data.state === 'nothingNow' && data.unpaired > 0
  return (
    <Section title={t('usa.title')} hint={t('usa.hint')}>
      <div className="space-y-4">
        {data.state === 'notLookedFor' && <p className="text-sm text-muted">{t('usa.notLooked')}</p>}
        {data.state === 'nothingNow' && (
          <p className="text-sm text-muted">
            {unpaired ? t('usa.unpaired', { n: data.unpaired, count: f.num(data.unpaired) }) : [t('usa.nothingNow'), ...readable.filter((x) => SHOWN[x]).map((x) => t('usa.shownFor', { name: SHOWN[x][0], hours: SHOWN[x][1] }))].join(' ')}{' '}
            {data.nextLookAt ? t('usa.nextLook', { when: f.dateTime(data.nextLookAt) }) : data.readable ? t('usa.nextTurn') : t('usa.noSource')}
            {!data.readable && (
              <>
                {' '}
                <Link to="/settings/sites?market=US" className={linkClass}>
                  {t('usa.sources')}
                </Link>
              </>
            )}
          </p>
        )}
        {data.rateDay === null && (data.total > 0 || (unpaired && !unpairedShown)) && <Notice tone="warn">{t('offers.noRate')}</Notice>}
        {unpaired && (
          <div className="space-y-3">
            <Button kind="plain" onClick={() => setUnpairedShown((x) => !x)}>
              {t(unpairedShown ? 'abroad.hideOffers' : 'abroad.offers')}
            </Button>
            {unpairedShown && <AbroadOffers productId={productId} />}
          </div>
        )}
        <Parts data={data} productId={productId} />
        {data.notes.length > 0 && <VersionNotes notes={data.notes} />}
        {data.total > 0 && (
          <p className="text-sm text-muted">
            {t('offers.only')} {t('usa.careful')} {t('offers.noHistory')}
          </p>
        )}
      </div>
    </Section>
  )
}

/** Under the Georgian lines of a search: US offers from the owner's searches whose titles have the words. Nothing when there is none. */
export function UsaFindBlock({ q }: { q: string }) {
  const { t } = useI18n()
  const usOn = useUsaOn()
  const block = useAbroadFind(q, usOn)
  if (!usOn || !block.data?.marketOn || block.data.total === 0) return null
  return (
    <section aria-labelledby="usa-find" className="space-y-3">
      <h2 id="usa-find" className="text-lg font-semibold">
        {t('usa.title')}
      </h2>
      <p className="text-sm text-muted">{t('offers.only')}</p>
      {block.data.rateDay === null && <Notice tone="warn">{t('offers.noRate')}</Notice>}
      <Parts data={block.data} />
    </section>
  )
}

function Parts({ data, productId }: { data: AbroadBlockDto; productId?: number }) {
  return (
    <>
      {data.parts.map((part) => (
        <Part key={part.source} part={part} productId={productId} />
      ))}
    </>
  )
}

function Part({ part, productId }: { part: AbroadPartDto; productId?: number }) {
  const { t } = useI18n()
  return (
    <div>
      <h3 className="mb-1 text-sm font-semibold">{part.inSourceOrder ? t('usa.inOrder', { source: part.sourceName }) : t('usa.cheapestFirst', { source: part.sourceName })}</h3>
      <ul className="divide-y divide-line rounded-xl bg-well">
        {part.lines.map((x) => (
          <Offer key={x.offer.id} offer={x.offer} above={x.way && productId !== undefined && <Match line={x} productId={productId} />} />
        ))}
      </ul>
    </div>
  )
}

/** How the offer belongs to the product: codes of a shop, the owner's "Same" with the way to take it back, or a proposal with the way to answer it. */
function Match({ line, productId }: { line: AbroadLineDto; productId: number }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const input: AbroadPairInputDto = { productId, usKey: line.usKey ?? '' }
  const join = useAction(() => api.post('/abroad/same/join', input))
  const not = useAction(() => api.post('/abroad/same/not', input))
  const skip = useAction(() => api.post('/abroad/same/skip', input))
  const busy = join.isPending || not.isPending || skip.isPending
  if (line.way === 'said')
    return (
      <div className="flex flex-wrap items-center gap-2">
        <Tag tone="neutral">{t('usa.said', { when: line.saidAt ? f.dateTime(line.saidAt) : '' })}</Tag>
        <Button kind="plain" busy={not.isPending} onClick={() => not.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.notSaid') }) })}>
          {t('pairs.not')}
        </Button>
        <ActionError error={not.error} />
      </div>
    )
  if (line.way === 'proposed')
    return (
      <div className="space-y-2">
        <p className="flex flex-wrap items-center gap-2">
          <Tag tone="warn">{t('usa.proposed')}</Tag>
          <span className="text-muted">{line.why}</span>
          <Link to="/settings/sites/unsorted?tab=usa" className={linkClass}>
            {t('usa.answer')}
          </Link>
        </p>
        <div className="flex flex-wrap gap-2">
          <Button busy={join.isPending} disabled={busy} onClick={() => join.mutate(undefined, { onSuccess: () => toast({ text: t('usaPairs.joined') }) })}>
            {t('pairs.same')}
          </Button>
          <Button busy={not.isPending} disabled={busy} onClick={() => not.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.notSaid') }) })}>
            {t('pairs.not')}
          </Button>
          <Button kind="plain" busy={skip.isPending} disabled={busy} onClick={() => skip.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.skipped') }) })}>
            {t('pairs.skip')}
          </Button>
        </div>
        <ActionError error={join.error ?? not.error ?? skip.error} />
      </div>
    )
  return (
    <p>
      <Tag tone="good">{line.why}</Tag>
    </p>
  )
}

function VersionNotes({ notes }: { notes: string[] }) {
  const { t } = useI18n()
  return (
    <div className="text-sm">
      <p className="font-medium">{t('usa.versions')}</p>
      <ul className="list-disc pl-5 text-muted">
        {notes.map((x) => (
          <li key={x}>{x}</li>
        ))}
      </ul>
    </div>
  )
}

/**
 * "Same in the USA?" (docs/PLAN_0.11.md, section 7.2): a Georgian product and an eBay offer that may be one, 30 at a time. Only the owner's "Same" pairs
 * them; the answer is kept for the US identity, so it holds when the offer is gone.
 */
export function SameInUsa() {
  const { t, f } = useI18n()
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Number(params.get('page')) || 1)
  const pairs = useAbroadPairs(page)
  return (
    <Loaded query={pairs}>
      {(data) =>
        !data.marketOn ? (
          <EmptyState title={t('usaPairs.off')} action={<ButtonLink to="/settings">{t('usaPairs.toSettings')}</ButtonLink>}>
            {t('usaPairs.offText')}
          </EmptyState>
        ) : data.total === 0 ? (
          <EmptyState title={t('pairs.none')}>{t('usaPairs.noneText')}</EmptyState>
        ) : data.lines.length === 0 && data.page > 1 ? (
          <Navigate replace to={`?tab=usa&page=${Math.ceil(data.total / data.pageSize)}`} />
        ) : (
          <>
            <p className="mb-3 text-sm text-muted">{t('pairs.count', { n: data.total, count: f.num(data.total) })}</p>
            <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
              {data.lines.map((x) => (
                <li key={`${x.product.productId}-${x.usKey}`}>
                  <UsaPair pair={x} />
                </li>
              ))}
            </ul>
            <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={(next) => setParams({ tab: 'usa', page: String(next) })} />
          </>
        )
      }
    </Loaded>
  )
}

function UsaPair({ pair }: { pair: AbroadPairDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const input: AbroadPairInputDto = { productId: pair.product.productId, usKey: pair.usKey }
  const join = useAction(() => api.post('/abroad/same/join', input))
  const not = useAction(() => api.post('/abroad/same/not', input))
  const skip = useAction(() => api.post('/abroad/same/skip', input))
  const busy = join.isPending || not.isPending || skip.isPending
  const offer = pair.offer
  return (
    <div className="space-y-3 px-4 py-4 sm:px-5">
      <p className="font-medium">
        {t('usaPairs.question', { why: pair.why })}
        <span className="font-normal text-muted"> · {pair.product.kindName}</span>
      </p>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="min-w-0 space-y-1 rounded-xl border border-line px-3 py-2.5 text-sm">
          <p className="font-medium">{t('usaPairs.georgia')}</p>
          {pair.product.shops.map((x) => (
            <p key={x.shopName} className="break-words">
              <Link to={`/shops/products/${pair.product.productId}`} className={linkClass}>
                {x.title}
              </Link>{' '}
              <span className="font-semibold tabular-nums">{f.price(x.price)}</span> {t('pairs.shop', { shop: x.shopName })}
              <span className="text-muted"> · {t('usaPairs.seen', { when: f.relative(x.seenAt) })}</span>
            </p>
          ))}
          {pair.product.shopCount > pair.product.shops.length && <p className="text-muted">{t('pairs.more', { n: pair.product.shopCount - pair.product.shops.length })}</p>}
        </div>
        <div className="min-w-0 space-y-1 rounded-xl border border-line px-3 py-2.5 text-sm">
          <p className="font-medium">{t('usaPairs.usa', { source: offer.sourceName })}</p>
          <p className="break-words">{offer.title}</p>
          <p className="flex flex-wrap items-center gap-2">
            <Tag tone="neutral">{t(`abroad.condition.${offer.condition}`)}</Tag>
            <span className="tabular-nums">{f.num(offer.priceUsd, 2)} $</span>
            <span className="font-semibold">{offer.landedResellGel === null ? (offer.missing ?? t('landed.noTotal')) : t('offers.landed', { gel: lari(offer.landedResellGel) })}</span>
            <Estimates offer={offer} />
          </p>
          <p className="text-muted">{t('offers.seen', { when: f.relative(offer.seenAt), source: offer.sourceName, until: f.dateTime(offer.shownUntil) })}</p>
          <div className="flex flex-wrap items-center gap-3">
            <HowWeCount offer={offer} />
            <ExternalLink href={offer.url}>{t('offers.open', { source: offer.sourceName })}</ExternalLink>
          </div>
        </div>
      </div>
      {pair.wholeModel && <p className="text-sm">{t('usaPairs.wholeModel')}</p>}
      {pair.notes.length > 0 && <VersionNotes notes={pair.notes} />}
      <div className="flex flex-wrap gap-2">
        <Button kind="primary" busy={join.isPending} disabled={busy} onClick={() => join.mutate(undefined, { onSuccess: () => toast({ text: t('usaPairs.joined') }) })}>
          {t('pairs.same')}
        </Button>
        <Button busy={not.isPending} disabled={busy} onClick={() => not.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.notSaid') }) })}>
          {t('pairs.not')}
        </Button>
        <Button kind="plain" busy={skip.isPending} disabled={busy} onClick={() => skip.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.skipped') }) })}>
          {t('pairs.skip')}
        </Button>
      </div>
      <ActionError error={join.error ?? not.error ?? skip.error} />
    </div>
  )
}
