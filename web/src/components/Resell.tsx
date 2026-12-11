import { lazy, Suspense, useState, type ReactNode } from 'react'
import { Link, useLocation } from 'react-router'
import { api } from '../api/client'
import { useAction, useShops } from '../api/hooks'
import type { ResellDoubtDto, ResellEvidence, ResellIdeaDto, SecondHandDto } from '../api/types'
import { useI18n } from '../i18n'
import { CHECK_ANSWERS, daysSince, resaleCategory } from '../lib/shops'
import { useUsaOn } from './AbroadPairs'
import { emptyFlip } from '../lib/flipDraft'
import { Icon } from './icons'
import { ShopFacts, SiteTitle, useShopWords } from './shops'
import { TrackButton } from './TellMeDialog'
import { useToast } from './toast'
import { SpeedTag } from './Gone'
import { ActionError, Button, Page, TabBar } from './ui'

/** Loaded when a plan is first made: the dialog is large and most visits make none (first load under 750 KB, docs/PLAN_0.12.md, section 7.5). */
const FlipDialog = lazy(() => import('./FlipDialog').then((m) => ({ default: m.FlipDialog })))

/** In the order of docs/PLAN_0.12.md, 5.4 and docs/PLAN_0.13.md, 4.1 and 13: the first four always show, so My purchases is never under More. */
const TABS = [
  ['/resell/budget', 'budget.title'],
  ['/resell', 'resell.ideas'],
  ['/resell/purchases', 'nav.flips'],
  ['/resell/niches', 'niche.tab'],
  ['/resell/books', 'books.tab'],
  ['/resell/ideas-results', 'ideasDid.tab'],
  ['/resell/when', 'resell.when'],
  ['/resell/costs', 'flips.tabCosts'],
  ['/brief', 'brief.title'],
] as const

/**
 * A page of "Buy to resell": one `h1` for all of them, the tab bar (links, so each one has an address), and the tab's own name as the `h2` and as the
 * title of the document (docs/PLAN_0.12.md, section 5.4). "From the USA" only while the USA is on.
 */
export function ResellFrame({ lead, actions, docTitle, children }: { lead?: ReactNode; actions?: ReactNode; /** A page under a tab: "Books 2026". */ docTitle?: string; children: ReactNode }) {
  const { t } = useI18n()
  const usaOn = useUsaOn()
  const tabs = (usaOn ? [...TABS.slice(0, 7), ['/resell/usa', 'usaIdeas.tab'] as const, ...TABS.slice(7)] : TABS).map(([to, label]) => ({ to, label: t(label) }))
  const { pathname: path } = useLocation()
  // A year of the books is under the Books tab, and "Help me sell" under My purchases.
  const pathname = path.startsWith('/resell/books/') ? '/resell/books' : path.startsWith('/resell/purchases/') ? '/resell/purchases' : path
  const name = tabs.find((x) => x.to === pathname)?.label ?? t('resell.page')
  return (
    <Page title={t('resell.page')} docTitle={docTitle ?? name} actions={actions}>
      <div className="space-y-6">
        <TabBar label={t('resell.page')} tabs={tabs} current={pathname} />
        <div>
          <h2 className="text-xl font-semibold">{name}</h2>
          {lead && <p className="mt-1 max-w-[65ch] text-muted">{lead}</p>}
        </div>
      </div>
      {children}
    </Page>
  )
}

/** Why a price is interesting, with its source. Always something that was seen, never what will be. */
export function useReasonWords() {
  const { t, f } = useI18n()
  /** `past`: as it was when something was bought. */
  return (x: ResellEvidence, past = false) => {
    const price = x.amountGel === null ? '' : f.price(x.amountGel)
    const source = x.source ?? ''
    if (x.code === 'otherShop') return x.day && (past || daysSince(x.day) > 0) ? t('reason.otherShopOn', { source, price, day: f.dayMonth(x.day) }) : t('reason.otherShop', { source, price })
    if (x.code === 'ownHistory') return x.day && x.until ? t('reason.ownHistoryDays', { source, price, day: f.dayMonth(x.day), until: f.dayMonth(x.until) }) : t('reason.ownHistory', { source, price })
    return t(`reason.${x.code}`, { source, price })
  }
}

export function useDoubtWords() {
  const { t } = useI18n()
  return (x: ResellDoubtDto) => (x.code === 'priceOld' ? t('doubt.priceOld', { n: x.days ?? 0 }) : t(`doubt.${x.code}`))
}

/** Opens the sum for one product. Nothing is bought by it. */
export function PlanButton({ productId, name, kind, price, shopName, evidence = null, withWords = false }: { productId: number; name: string; kind: string; price: number; shopName: string; evidence?: ResellEvidence | null; withWords?: boolean }) {
  const { t } = useI18n()
  const kinds = useShops().data?.kinds ?? []
  const [open, setOpen] = useState(false)
  return (
    <>
      <Button aria-label={t('plan.for', { name })} onClick={() => setOpen(true)}>
        {t(withWords ? 'plan.calculate' : 'plan.short')}
      </Button>
      {open && <Suspense><FlipDialog initial={{ ...emptyFlip(resaleCategory(kinds, kind)), title: name, shopProductId: productId, buyPriceGel: price, boughtWhere: shopName, planned: true, evidence }} onClose={() => setOpen(false)} /></Suspense>}
    </>
  )
}

/** One difference between two prices. `toCheck`: first the customer must say whether it is the same thing. */
export function IdeaRow({ idea, toCheck = false, short = false }: { idea: ResellIdeaDto; toCheck?: boolean; short?: boolean }) {
  const { t, f } = useI18n()
  const reason = useReasonWords()
  const doubt = useDoubtWords()
  const words = useShopWords()
  const { line, evidence, against } = idea
  const { price } = line
  const [main, ...others] = evidence
  return (
    <li className="grid gap-x-8 gap-y-3 px-4 py-4 sm:grid-cols-[minmax(0,1fr)_13rem] sm:px-5">
      <div className="min-w-0 space-y-1">
        <h3 className="font-medium break-words">
          <Link to={`/shops/products/${line.productId}`} className="hover:text-link">
            {line.name}
          </Link>
        </h3>
        <SpeedTag speed={idea.speed} />
        <SiteTitle of={line} />
        <p>
          <strong className="font-semibold tabular-nums">{f.price(price.price)}</strong> {words.priceFor(price)}
        </p>
        <ShopFacts price={price} />
        <p className="pt-1">{reason(main)}</p>
        {!short && others.map((x) => (
          <p key={x.code} className="text-sm text-muted">
            {reason(x)}
          </p>
        ))}
        {!short && <SecondHandLines value={idea.secondHand} onlyKnown />}
        {!short && against.length > 0 && (
          <p className="flex gap-1.5 text-sm">
            <Icon name="info" className="mt-0.5 size-4 text-muted" />
            <span>
              <span className="text-muted">{t('idea.against')}</span> {against.map(doubt).join(' ')}
            </span>
          </p>
        )}
      </div>
      <div className="space-y-1 sm:text-right">
        <p>
          <span className="text-sm text-muted">{t('idea.difference')}</span>{' '}
          <span className="text-lg font-semibold whitespace-nowrap tabular-nums sm:block">
            {f.price(idea.difference)} <span className="text-sm font-normal text-muted">({f.pct(idea.differencePct, 0)})</span>
          </span>
        </p>
        <p className="text-sm text-muted">{t('idea.breakEven', { price: f.price(idea.breakEven) })}</p>
        {toCheck ? (
          <Answers itemId={price.itemId} name={line.name} />
        ) : (
          !short && (
            <div className="flex items-center gap-2 pt-1 sm:justify-end">
              <PlanButton productId={line.productId} name={line.name} kind={line.kind} price={price.price} shopName={price.shopName} evidence={main} />
              <TrackButton productId={line.productId} name={line.name} price={price.price} />
            </div>
          )
        )}
      </div>
    </li>
  )
}

/** "Check it first": only a person can see whether two prices mean the same thing. */
export function Answers({ itemId, name }: { itemId: number; name: string }) {
  const { t } = useI18n()
  const toast = useToast()
  const save = useAction((answer: 'right' | 'other' | 'undo') => api.post(`/shops/items/${itemId}/answer`, { answer }))
  return (
    <div className="flex flex-wrap gap-2 pt-1 sm:justify-end">
      {CHECK_ANSWERS.map((answer) => (
        <Button key={answer} disabled={save.isPending} aria-label={`${name}: ${t(`idea.${answer}`)}`} onClick={() => save.mutate(answer, { onSuccess: () => toast({ text: t(`idea.${answer}Done`), actions: [{ label: t('common.undo'), run: () => save.mutate('undo') }] }) })}>
          {t(`idea.${answer}`)}
        </Button>
      ))}
      <ActionError error={save.error} />
    </div>
  )
}

/**
 * What used ones of the same model are asked for (docs/PLAN_0.9.md, section 5). Asked prices, never "sold for". `onlyKnown`: the sentence of private ads
 * where there is a price, and nothing else (the shop-used line is a reason line of its own there).
 */
export function SecondHandLines({ value, onlyKnown = false }: { value: SecondHandDto | null | undefined; onlyKnown?: boolean }) {
  const { t, f } = useI18n()
  if (!value || (onlyKnown && value.state !== 'known')) return null
  const text =
    value.state === 'known'
      ? `${t('secondHand.known', { low: f.price(value.low!), high: f.price(value.high!), n: value.count, sources: value.sources.join(', '), price: f.price(value.price!) })} ${t('secondHand.note')}`
      : value.state === 'tooFew'
        ? t('secondHand.tooFew', { n: value.count, needed: value.needed })
        : t(`secondHand.${value.state}`)
  return (
    <>
      <p className="text-sm text-muted">{text}</p>
      {!onlyKnown && value.shopUsed && <ShopUsedLine value={value} />}
    </>
  )
}

export function ShopUsedLine({ value }: { value: SecondHandDto }) {
  const { t, f } = useI18n()
  if (!value.shopUsed) return null
  return <p className="text-sm text-muted">{t('secondHand.shopUsed', { price: f.price(value.shopUsed.from), n: value.shopUsed.count, shops: value.shopUsed.shops.join(', ') })}</p>
}
