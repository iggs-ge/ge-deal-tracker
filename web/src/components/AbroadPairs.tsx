import { useEffect, useRef, useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useAbroadFind, useAbroadPairs, useAbroadProduct, useAbroadSearches, useAction, useSettings, useUsShopFind, useUsShopPairs, useUsShopProduct } from '../api/hooks'
import type { AbroadBlockDto, AbroadLineDto, AbroadPairDto, AbroadPairInputDto, AbroadPartDto } from '../api/types'
import { useI18n } from '../i18n'
import { AbroadOffers, Estimates, HowWeCount, Offer, UsShopSeen } from './AbroadOffers'
import { Pager } from './domain'
import { lari } from './Landed'
import { useToast } from './toast'
import { ActionError, Button, ButtonLink, EmptyState, ExternalLink, linkClass, Loaded, Notice, Section, Tag } from './ui'

/** How long each source abroad allows its offers to be shown (abroad-sources.json). */
const SHOWN: Record<string, [string, number]> = { 'ebay-us': ['eBay', 6], bestbuy: ['Best Buy', 24] }

/** The answer buttons: 44px on a phone, as the main actions of a view (DESIGN.md, Layout). */
const ANSWER = 'max-lg:min-h-11'

/**
 * After an answer its line leaves the list: the keyboard goes on with "Same" of the next line, or of the line before it, so the owner keeps his place
 * (finding of the play of 0.14).
 */
function focusNext(from: HTMLElement | null) {
  const item = from?.closest('li')
  const next = item?.nextElementSibling ?? item?.previousElementSibling
  next?.querySelector<HTMLElement>('[data-same]')?.focus()
}

/** "464 ₾ less than the cheapest Georgian shop (−19%)", as USA vs Georgia says it. Null without both prices. */
function useDifference() {
  const { t, f } = useI18n()
  return (landed: number | null, georgia: number | null) => {
    if (landed === null || georgia === null || georgia <= 0) return null
    const gel = Math.round((landed - georgia) * 100) / 100
    if (gel === 0) return t('usaBoard.same')
    return t(gel < 0 ? 'usaBoard.less' : 'usaBoard.more', { gel: lari(Math.abs(gel)), pct: f.changePct((100 * gel) / georgia) })
  }
}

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
function Match({ line, productId, georgia = null }: { line: AbroadLineDto; productId: number; georgia?: number | null }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const difference = useDifference()
  const here = useRef<HTMLDivElement>(null)
  const said = useRef<HTMLSpanElement>(null)
  const [joined, setJoined] = useState(false)
  // After "Same" the line stays and says so: the keyboard goes to those words.
  useEffect(() => {
    if (joined && line.way === 'said') said.current?.focus()
  }, [joined, line.way])
  const input: AbroadPairInputDto = { productId, usKey: line.usKey ?? '' }
  const join = useAction(() => api.post('/abroad/same/join', input))
  const not = useAction(() => api.post('/abroad/same/not', input))
  const skip = useAction(() => api.post('/abroad/same/skip', input))
  const busy = join.isPending || not.isPending || skip.isPending
  const diff = line.way === 'said' ? difference(line.offer.landedResellGel, georgia) : null
  if (line.way === 'said')
    return (
      <div className="flex flex-wrap items-center gap-2">
        <span ref={said} tabIndex={-1}>
          <Tag tone="neutral">{t('usa.said', { when: line.saidAt ? f.dateTimeNear(line.saidAt) : '' })}</Tag>
        </span>
        {diff && <span className="font-medium">{diff}</span>}
        <Button kind="plain" className={ANSWER} busy={not.isPending} onClick={() => not.mutate(undefined, { onSuccess: () => toast({ text: t('pairs.notSaid') }) })}>
          {t('pairs.not')}
        </Button>
        <ActionError error={not.error} />
      </div>
    )
  if (line.way === 'proposed')
    return (
      <div ref={here} className="space-y-2">
        <p className="flex flex-wrap items-center gap-2">
          <Tag tone="warn">{t('usa.proposed')}</Tag>
          <span className="text-muted">{line.why}</span>
          <Link to="/settings/sites/unsorted?tab=usa" className={linkClass}>
            {t('usa.answer')}
          </Link>
        </p>
        <div className="flex flex-wrap gap-2">
          <Button
            data-same
            className={ANSWER}
            busy={join.isPending}
            disabled={busy}
            onClick={() => join.mutate(undefined, { onSuccess: () => { setJoined(true); toast({ text: t('usaPairs.joined') }) } })}
          >
            {t('pairs.same')}
          </Button>
          <Button className={ANSWER} busy={not.isPending} disabled={busy} onClick={() => not.mutate(undefined, { onSuccess: () => { focusNext(here.current); toast({ text: t('pairs.notSaid') }) } })}>
            {t('pairs.not')}
          </Button>
          <Button kind="plain" className={ANSWER} busy={skip.isPending} disabled={busy} onClick={() => skip.mutate(undefined, { onSuccess: () => { focusNext(here.current); toast({ text: t('pairs.skipped') }) } })}>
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
          // One line: the US shops above hold what there is to check (finding of the play of 0.14).
          <section aria-labelledby="same-ebay" className="mt-8 space-y-1">
            <h2 id="same-ebay" className="text-lg font-semibold">
              {t('usaPairs.ebayTitle')}
            </h2>
            <p className="text-sm text-muted">{t('usaPairs.noneLine')}</p>
          </section>
        ) : data.lines.length === 0 && data.page > 1 ? (
          <Navigate replace to={`?tab=usa&page=${Math.ceil(data.total / data.pageSize)}`} />
        ) : (
          <section aria-labelledby="same-ebay" className="mt-8">
            <h2 id="same-ebay" className="mb-1 text-lg font-semibold">
              {t('usaPairs.ebayTitle')}
            </h2>
            <p className="mb-3 text-sm text-muted">{t('pairs.count', { n: data.total, count: f.num(data.total) })}</p>
            <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
              {data.lines.map((x) => (
                <li key={`${x.product.productId}-${x.usKey}`}>
                  <UsaPair pair={x} />
                </li>
              ))}
            </ul>
            <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={(next) => setParams({ tab: 'usa', page: String(next) })} />
          </section>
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
  const here = useRef<HTMLDivElement>(null)
  // An answered pair leaves the list: the keyboard goes on with the next one.
  const answered = (text: string) => () => {
    focusNext(here.current)
    toast({ text })
  }
  return (
    <div ref={here} className="space-y-3 px-4 py-4 sm:px-5">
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
            <span className="tabular-nums">{offer.shop?.priceFrom ? t('usShow.from', { usd: f.usd(offer.priceUsd) }) : f.usd(offer.priceUsd)}</span>
            <span className="font-semibold">{offer.landedResellGel === null ? (offer.missing ?? t('landed.noTotal')) : t('offers.landed', { gel: f.aboutGel(offer.landedResellGel) })}</span>
            <Estimates offer={offer} />
          </p>
          {offer.shop ? <UsShopSeen offer={offer} /> : <p className="text-muted">{t('offers.seen', { when: f.relative(offer.seenAt), source: offer.sourceName, until: f.dateTime(offer.shownUntil) })}</p>}
          <div className="flex flex-wrap items-center gap-3">
            <HowWeCount offer={offer} />
            <ExternalLink href={offer.url}>{t(offer.shop ? 'usShow.open' : 'offers.open', { source: offer.sourceName })}</ExternalLink>
          </div>
        </div>
      </div>
      {pair.wholeModel && <p className="text-sm">{t('usaPairs.wholeModel')}</p>}
      {pair.notes.length > 0 && <VersionNotes notes={pair.notes} />}
      <div className="flex flex-wrap gap-2">
        <Button data-same kind="primary" className={ANSWER} busy={join.isPending} disabled={busy} onClick={() => join.mutate(undefined, { onSuccess: answered(t('usaPairs.joined')) })}>
          {t('pairs.same')}
        </Button>
        <Button className={ANSWER} busy={not.isPending} disabled={busy} onClick={() => not.mutate(undefined, { onSuccess: answered(t('pairs.notSaid')) })}>
          {t('pairs.not')}
        </Button>
        <Button kind="plain" className={ANSWER} busy={skip.isPending} disabled={busy} onClick={() => skip.mutate(undefined, { onSuccess: answered(t('pairs.skipped')) })}>
          {t('pairs.skip')}
        </Button>
      </div>
      <ActionError error={join.error ?? not.error ?? skip.error} />
    </div>
  )
}

/**
 * "US shops" on a Georgian product page (docs/PLAN_0.14.md, sections 7.1 to 7.4): items of small US shops paired by the owner's "Same", or proposed by a
 * LEGO number, a maker code or a model, the cheapest landed first, five at most. Asking prices with their ages; a pair only by the owner's answer.
 */
export function UsShopsBlock({ productId, name }: { productId: number; name: string }) {
  const { t, f } = useI18n()
  const usOn = useUsaOn()
  const block = useUsShopProduct(productId, usOn)
  if (!usOn || !block.data?.marketOn) return null
  const data = block.data
  // Lines come the cheapest landed first: the first said "Same" is set against the cheapest Georgian shop, as on USA vs Georgia.
  const cheapestSaid = data.lines.find((x) => x.way === 'said')
  return (
    <Section title={data.shops > 0 ? t('usShow.titleFrom', { n: data.shops, count: f.num(data.shops) }) : t('usShow.title')} hint={t('usShow.hint')}>
      <div className="space-y-4">
        {data.lines.length === 0 ? (
          <p className="text-sm text-muted">
            {data.readingOn ? t('usShow.none', { n: data.shopsKept, count: f.num(data.shopsKept) }) : t('usShow.notRead')}{' '}
            {data.readingOn ? (
              <Link to={`/shops/find?q=${encodeURIComponent(name)}`} className={linkClass}>
                {t('usShow.lookFor', { name })}
              </Link>
            ) : (
              <Link to="/settings#us-shops" className={linkClass}>
                {t('usShow.toSettings')}
              </Link>
            )}
          </p>
        ) : (
          <>
            {data.rateDay === null && <Notice tone="warn">{t('offers.noRate')}</Notice>}
            <ul className="divide-y divide-line rounded-xl bg-well">
              {data.lines.map((x) => (
                <Offer key={x.offer.id} offer={x.offer} above={<Match line={x} productId={productId} georgia={x === cheapestSaid ? data.georgiaGel : null} />} />
              ))}
            </ul>
            {data.total > data.lines.length && <p className="text-sm text-muted">{t('usShow.more', { n: data.total - data.lines.length, count: f.num(data.total - data.lines.length) })}</p>}
          </>
        )}
        {data.notes.length > 0 && <VersionNotes notes={data.notes} />}
        <p className="text-sm text-muted">
          {t('usShow.asking')} {t('usShow.noBarcode')}
        </p>
      </div>
    </Section>
  )
}

/** Under the Georgian lines of a search: US shop items like the words, never a pair. Nothing when there is none. */
export function UsShopsFindBlock({ q }: { q: string }) {
  const { t } = useI18n()
  const usOn = useUsaOn()
  const block = useUsShopFind(q, usOn)
  if (!usOn || !block.data?.marketOn || block.data.lines.length === 0) return null
  return (
    <section aria-labelledby="us-shops-find" className="space-y-3">
      <h2 id="us-shops-find" className="text-lg font-semibold">
        {t('usShow.find')}
      </h2>
      <p className="text-sm text-muted">
        {t('usShow.findHint')} {t('usShow.asking')}
      </p>
      {block.data.rateDay === null && <Notice tone="warn">{t('offers.noRate')}</Notice>}
      <ul className="divide-y divide-line rounded-xl bg-well">
        {block.data.lines.map((x) => (
          <Offer key={x.id} offer={x} />
        ))}
      </ul>
    </section>
  )
}

/**
 * "Same in the USA?" for US shop items (docs/PLAN_0.14.md, section 7.1): proposals by LEGO number, maker code or model, kept in the order of the items,
 * "Show more" for the next ones. Answered pairs leave the list.
 */
export function SameInUsShops() {
  const { t, f } = useI18n()
  const [pages, setPages] = useState<number[]>([0])
  // The first page says how many wait; "or more" when the list goes on (it is keyed by id, with no total).
  const first = useUsShopPairs(0).data
  const waiting = first?.marketOn ? first.lines.length : 0
  return (
    <section aria-labelledby="same-us-shops" className="space-y-3">
      <h2 id="same-us-shops" className="text-lg font-semibold">
        {waiting === 0 ? t('usShow.sameTitle') : t(first?.next != null ? 'usShow.sameTitleMore' : 'usShow.sameTitleN', { count: f.num(waiting) })}
      </h2>
      <p className="max-w-[65ch] text-sm text-muted">{t('usShow.noBarcode')}</p>
      {pages.map((after, i) => (
        <UsShopPairsPage key={after} after={after} last={i === pages.length - 1} onMore={(next) => setPages((x) => [...x, next])} />
      ))}
    </section>
  )
}

function UsShopPairsPage({ after, last, onMore }: { after: number; last: boolean; onMore: (next: number) => void }) {
  const { t } = useI18n()
  const pairs = useUsShopPairs(after)
  return (
    <Loaded query={pairs}>
      {(data) =>
        !data.marketOn ? null : data.lines.length === 0 ? (
          after === 0 ? <p className="text-sm text-muted">{t('usShow.sameNone')}</p> : null
        ) : (
          <>
            <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
              {data.lines.map((x) => (
                <li key={`${x.product.productId}-${x.offer.id}`}>
                  <UsaPair pair={x} />
                </li>
              ))}
            </ul>
            {last && data.next !== null && <Button onClick={() => onMore(data.next!)}>{t('usShow.showMore')}</Button>}
          </>
        )
      }
    </Loaded>
  )
}
