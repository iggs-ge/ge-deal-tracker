import { useEffect, useState } from 'react'
import { Link, useLocation } from 'react-router'
import { api } from '../api/client'
import { useAction, useCostProfiles, useFlips, useReceipts } from '../api/hooks'
import type { CostItem, CostProfileDto, CostProfileInputDto, FlipAccuracyDto, FlipDto, FlipReasonDto, FlipsDto } from '../api/types'
import { costTypes, costUnit, type CostDraft } from '../components/CostsDialog'
import { Meta, useDomain } from '../components/domain'
import { BuyDialog, CostNameField, emptyFlip, FlipDialog, SaleDialog } from '../components/FlipDialog'
import { NumberField, RemoveButton, SelectField } from '../components/forms'
import { Receipts } from '../components/Receipts'
import { Icon } from '../components/icons'
import { ResellFrame, SecondHandLines, ShopUsedLine, useReasonWords } from '../components/Resell'
import { useToast } from '../components/toast'
import { ActionError, Button, ButtonLink, Card, ConfirmDialog, EmptyState, linkClass, Loaded, Notice, RowList, Section, StatTile, Tag } from '../components/ui'
import { useI18n } from '../i18n'
import { daysSince } from '../lib/shops'
import { useFilterParams } from '../lib/useParams'

export function FlipsPage() {
  const { t } = useI18n()
  const [adding, setAdding] = useState(false)
  const tab = useLocation().pathname === '/resell/costs' ? 'costs' : 'flips'

  return (
    <ResellFrame
      lead={tab === 'flips' && t('flips.lead')}
      actions={
        tab === 'flips' && (
          <Button kind="primary" onClick={() => setAdding(true)}>
            {t('flips.add')}
          </Button>
        )
      }
    >
      {tab === 'costs' ? <CostProfiles /> : <Flips onAdd={() => setAdding(true)} />}
      {adding && <FlipDialog initial={emptyFlip('general')} onClose={() => setAdding(false)} />}
    </ResellFrame>
  )
}

// ---- flips ----

function Flips({ onAdd }: { onAdd: () => void }) {
  const { t } = useI18n()
  const flips = useFlips()
  return (
    <Loaded query={flips}>
      {(data) =>
        data.items.length === 0 ? (
          <EmptyState
            title={t('flips.emptyTitle')}
            action={
              <>
                <Button kind="primary" onClick={onAdd}>
                  {t('flips.add')}
                </Button>
                <ButtonLink to="/resell">{t('resell.seeIdeas')}</ButtonLink>
              </>
            }
          >
            {t('flips.emptyText')}
          </EmptyState>
        ) : (
          <FlipList data={data} />
        )
      }
    </Loaded>
  )
}

function FlipList({ data }: { data: FlipsDto }) {
  const { t, f } = useI18n()
  const { hash } = useLocation()
  // A link to one purchase (`#flip-3`, from Home, the brief and the messages) opens the list at it, with the focus there for the keyboard.
  useEffect(() => {
    const row = /^#flip-\d+$/.test(hash) ? document.getElementById(hash.slice(1)) : null
    row?.scrollIntoView({ block: 'start' })
    row?.focus({ preventScroll: true })
  }, [hash])
  const { items, summary } = data
  const plans = items.filter((x) => x.planned)
  // A part of a purchase can be sold: then the purchases that are sold say too little.
  const bought = items.filter((x) => !x.planned)
  const pieces = bought.reduce((sum, x) => sum + x.pieces, 0)
  const soldPieces = bought.reduce((sum, x) => sum + x.pieces - x.piecesLeft, 0)
  const groups = [
    { title: t('flips.plans', { n: plans.length }), hint: t('flips.plansHint'), items: plans },
    // Open is what has pieces left. One of two can be sold already.
    // "Look at these first": past the day he gave, shops below his line, falling, fewest days left, longest held (the server orders them).
    {
      title: t('flips.open', { n: summary.openCount }),
      hint: t('hold.hint'),
      items: items.filter((x) => !x.planned && x.piecesLeft > 0).toSorted((a, b) => (a.hold?.order ?? Infinity) - (b.hold?.order ?? Infinity) || (a.sellBy ?? '9').localeCompare(b.sellBy ?? '9')),
    },
    { title: t('flips.sold', { n: summary.soldCount }), items: items.filter((x) => !x.planned && x.piecesLeft === 0), done: true },
  ]
  return (
    <div className="space-y-10">
      {/* One KPI row: tied up, plans, sold, result; the whole of it on My money (docs/PLAN_0.12.md, section 6, finding 3). Plans are in no sum. */}
      <div className="space-y-2">
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <StatTile label={t('flips.invested')} value={f.gel(summary.investedOpenGel)} change={t('flips.openCount', { n: summary.openCount })} />
          <StatTile label={t('flips.planned')} value={f.gel(plans.reduce((sum, x) => sum + x.buyPriceGel, 0))} change={t('flips.plansCount', { n: plans.length })} />
          <StatTile
            label={t('flips.soldTile')}
            value={bought.some((x) => x.piecesLeft > 0 && x.piecesLeft < x.pieces) ? t('flips.soldPieces', { n: soldPieces, total: pieces }) : t('flips.soldCount', { n: summary.soldCount })}
            change={summary.averageDaysHeld === null ? undefined : t('flips.averageIn', { days: t('time.day', { n: Math.round(summary.averageDaysHeld) }) })}
          />
          <StatTile
            label={t('flips.realProfitTile')}
            value={!items.some((x) => x.realProfitGel !== null) ? '–' : f.signedPrice(summary.realProfitGel)}
            change={
              <Link to="/resell/books" className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
                {t('flips.afterOther')}
              </Link>
            }
          />
        </div>
        <Link to="/dashboards/money" className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
          {t('flips.myMoney')}
        </Link>
      </div>

      {summary.accuracy.length > 0 && (
        <Section title={t('accuracy.title')} hint={t('accuracy.hint')}>
          <RowList>
            {summary.accuracy.map((a) => (
              <Accuracy key={a.category} accuracy={a} />
            ))}
          </RowList>
        </Section>
      )}

      {groups.map(
        (group) =>
          group.items.length > 0 && (
            <Section key={group.title} title={group.title} hint={group.hint}>
              {group.done && <HowItWent flips={group.items} reasons={summary.reasons} />}
              <RowList>
                {group.items.map((flip) => (
                  <FlipRow key={flip.id} flip={flip} />
                ))}
              </RowList>
            </Section>
          ),
      )}
    </div>
  )
}

const eachBrought = (x: FlipDto) => (x.sellPriceGel ?? x.sales.reduce((sum, s) => sum + s.amountGel, 0)) / x.pieces

/** Against what the customer hoped, and which reasons to buy were good ones. Only what was sold completely. */
function HowItWent({ flips, reasons }: { flips: FlipDto[]; reasons: FlipReasonDto[] }) {
  const { t } = useI18n()
  const hoped = flips.filter((x) => x.hopedPriceGel !== null)
  const better = hoped.filter((x) => eachBrought(x) >= x.hopedPriceGel!).length
  if (hoped.length === 0 && reasons.length === 0) return null
  return (
    <div className="mb-3 max-w-[70ch] space-y-1">
      {hoped.length > 0 && <p>{t('flips.hoped', { better, worse: hoped.length - better, without: flips.length - hoped.length })}</p>}
      {reasons.map((x) => (
        <p key={x.code}>{t(`flips.reason.${x.code as 'otherShop' | 'ownHistory' | 'seenBefore'}`, { n: x.count, better: x.better })}</p>
      ))}
    </div>
  )
}

function Accuracy({ accuracy: a }: { accuracy: FlipAccuracyDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const toast = useToast()
  const profile = useCostProfiles().data?.find((p) => p.category === a.category)
  const apply = useAction((negotiationPct: number) =>
    api.put(`/cost-profiles/${a.category}`, { costs: profile!.costs, minProfitGel: profile!.minProfitGel, negotiationPct } satisfies CostProfileInputDto),
  )
  const measured = a.measuredNegotiationPct === null ? null : Math.round(a.measuredNegotiationPct * 10) / 10

  return (
    <li className="space-y-1 px-5 py-4 text-sm">
      <p className="text-base font-semibold">{domain.categoryLabel(a.category)}</p>
      <p>{t('accuracy.compare', { n: a.count, expected: f.signedGel(a.expectedProfitGel), real: f.signedGel(a.realProfitGel) })}</p>
      {measured === null ? (
        <p className="text-muted">{t('accuracy.more')}</p>
      ) : (
        <p className="text-muted">
          {t('accuracy.measured', { pct: f.pct(measured), current: profile ? f.pct(profile.negotiationPct) : '?' })}{' '}
          {/* Saving a profile marks its costs as set, so an untouched profile is opened instead of changed here. */}
          {profile?.costsSet && measured >= 0 && measured !== profile.negotiationPct && (
            <button type="button" className={linkClass} disabled={apply.isPending} onClick={() => apply.mutate(measured, { onSuccess: () => toast({ text: t('common.saved') }) })}>
              {t('accuracy.use', { pct: f.pct(measured) })}
            </button>
          )}
          {profile && !profile.costsSet && (
            <Link to={`/resell/costs?category=${a.category}`} className={linkClass}>
              {t('costs.enter')}
            </Link>
          )}
        </p>
      )}
      <ActionError error={apply.error} />
    </li>
  )
}

function FlipRow({ flip }: { flip: FlipDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const reason = useReasonWords()
  const toast = useToast()
  const [dialog, setDialog] = useState<'edit' | 'delete' | 'buy' | 'sale' | null>(null)
  const receipts = (useReceipts().data ?? []).filter((x) => x.flipId === flip.id)
  // With receipts the server deletes only after a yes to them too (docs/PLAN_0.13.md, section 8.2).
  const remove = useAction(() => api.delete(`/flips/${flip.id}${receipts.length > 0 ? '?withReceipts=true' : ''}`))
  const undoSale = useAction((index: number) => api.delete(`/flips/${flip.id}/sales/${index}`))
  const { planned, pieces, piecesLeft, shopNow, evidence } = flip
  const open = piecesLeft > 0
  const to = flip.listingId !== null ? `/listings/${flip.listingId}` : flip.shopProductId !== null ? `/shops/products/${flip.shopProductId}` : null
  const each = flip.buyPriceGel / pieces
  const daysLeft = flip.sellBy === null ? null : -daysSince(flip.sellBy)
  const close = () => setDialog(null)

  return (
    <li id={`flip-${flip.id}`} tabIndex={-1} className="grid focus-visible:-outline-offset-4 gap-x-8 gap-y-3 px-4 py-4 sm:grid-cols-[minmax(0,1fr)_15rem] sm:px-5">
      <div className="min-w-0 space-y-1">
        <h3 className="font-semibold break-words">{to === null ? flip.title : <Link to={to} className="hover:text-link">{flip.title}</Link>}</h3>
        <Meta
          items={[
            domain.categoryLabel(flip.category),
            pieces > 1 && (open && piecesLeft < pieces ? t('flips.piecesLeft', { left: piecesLeft, n: pieces }) : t('flips.pieces', { n: pieces })),
            !planned && t('flips.held', { n: flip.daysHeld }),
          ]}
        />
        <p className="text-sm">
          {t(planned ? 'flips.plannedLine' : 'flips.boughtLine', { price: f.price(flip.buyPriceGel), date: f.day(flip.boughtAt) })}
          {pieces > 1 && `, ${t('flips.each', { price: f.price(each) })}`}
          {flip.boughtWhere && `, ${f.place(flip.boughtWhere)}`}
        </p>
        {flip.sales.length === 0 && flip.sellPriceGel !== null && flip.soldAt !== null && (
          <p className="text-sm">
            {t('flips.soldLine', { price: f.price(flip.sellPriceGel), date: f.day(flip.soldAt) })}
            {flip.soldWhere && `, ${f.place(flip.soldWhere)}`}
          </p>
        )}
        {flip.sales.map((x, i) => (
          // Sales have no identity of their own. The server knows them by their place, too.
          // eslint-disable-next-line react/no-array-index-key
          <p key={i} className="flex flex-wrap items-center gap-x-3 text-sm">
            <span>
              {t(pieces > 1 ? 'flips.saleLine' : 'flips.soldLine', { n: x.pieces, price: f.price(x.amountGel), date: f.day(x.day) })}
              {x.where && `, ${f.place(x.where)}`}
            </span>
            <button
              type="button"
              className={linkClass}
              disabled={undoSale.isPending}
              aria-label={t('sale.undoLabel', { name: flip.title, date: f.day(x.day) })}
              onClick={() => undoSale.mutate(i, { onSuccess: () => toast({ text: t('sale.undone') }) })}
            >
              {t('sale.undo')}
            </button>
          </p>
        ))}
        {(!planned || flip.actualCosts.length > 0) && (
          <p className="text-sm text-muted">
            {flip.actualCosts.length === 0
              ? t('flips.noCosts')
              : t('flips.costsLine', { total: f.price(flip.totalCostsGel), items: flip.actualCosts.map((c) => `${c.name} ${f.price(c.amountGel)}`).join(', ') })}
            {flip.sellingFeePct > 0 && `. ${t('flips.fee', { pct: f.pct(flip.sellingFeePct) })}`}
          </p>
        )}
        {evidence && <p className="text-sm text-muted">{t(planned ? 'flips.planBecause' : 'flips.because', { reason: reason(evidence, true) })}</p>}
        {flip.notes && <p className="text-sm break-words text-muted">{flip.notes}</p>}
        {!planned && (
          <div className="pt-1">
            <Receipts owner={{ flipId: flip.id }} name={flip.title} receipts={receipts} />
          </div>
        )}
        <div className="flex flex-wrap items-center gap-2 pt-1">
          {planned && <Button onClick={() => setDialog('buy')}>{t('plan.bought')}</Button>}
          {!planned && open && <Button onClick={() => setDialog('sale')}>{t(piecesLeft > 1 ? 'sale.some' : 'sale.one')}</Button>}
          {!planned && open && (
            <ButtonLink to={`/resell/purchases/${flip.id}/sell`} aria-label={t('sell.buttonLabel', { name: flip.title })}>
              {t('sell.button')}
            </ButtonLink>
          )}
          <Button kind="plain" onClick={() => setDialog('edit')}>
            {t('common.edit')}
          </Button>
          <Button kind="danger" onClick={() => setDialog('delete')}>
            {t('common.delete')}
          </Button>
          <ActionError error={undoSale.error} />
        </div>
      </div>
      <div className="space-y-1 text-sm">
        {planned ? (
          <>
            <Tag icon="clock">{t('flips.isPlan')}</Tag>
            {shopNow && (
              <p>{t(shopNow.price === each ? 'flips.sameAsPlanned' : shopNow.price < each ? 'flips.cheaperNow' : 'flips.dearerNow', { price: f.price(shopNow.price), shop: shopNow.shopName })}</p>
            )}
          </>
        ) : flip.realProfitGel === null ? (
          <Tag icon="clock">{t('flips.notSold')}</Tag>
        ) : (
          <div>
            <p className={`text-xl font-semibold tabular-nums ${flip.realProfitGel >= 0 ? 'text-good' : 'text-bad'}`}>{f.signedPrice(flip.realProfitGel)}</p>
            <p className="text-muted">
              {open ? t('flips.soFar', { n: pieces - piecesLeft }) : t('flips.realProfit')}
              {flip.roiPct !== null && ` (${f.signedPct(flip.roiPct)})`}
            </p>
          </div>
        )}
        {open && <p>{t(pieces > 1 ? 'plan.needEach' : 'plan.need', { price: f.price(flip.breakEvenGel) })}</p>}
        {/* What decides first: break-even, shops now, then the price to ask. */}
        {!planned && open && flip.hold && <HoldFacts flip={flip} />}
        {open && flip.secondHand && <PriceToAsk flip={flip} />}
        {!planned && open && !flip.hold && shopNow && (
          <p className={flip.belowBreakEven ? 'flex gap-1.5 font-medium' : 'text-muted'}>
            {flip.belowBreakEven && <Icon name="warning" className="mt-0.5 size-4 text-warn" />}
            <span>{t(flip.belowBreakEven ? 'flips.shopsAskLess' : 'flips.shopsAsk', { price: f.price(shopNow.price), shop: shopNow.shopName })}</span>
          </p>
        )}
        {open && !flip.hold && flip.sellBy && daysLeft !== null && (
          <p className={daysLeft < 0 ? 'font-medium' : 'text-muted'}>
            {t('flips.sellBy', { day: f.day(flip.sellBy) })} {t(daysLeft < 0 ? 'flips.daysOver' : 'flips.daysLeft', { n: Math.abs(daysLeft) })}
          </p>
        )}
        {flip.hopedPriceGel !== null && <p className="text-muted">{t(open ? 'flips.youHope' : 'flips.youHoped', { price: f.price(flip.hopedPriceGel) })}</p>}
        {flip.listingId !== null && <p className="text-muted">{flip.expectedProfitGel === null ? t('flips.noEstimate') : t('flips.estimate', { profit: f.signedGel(flip.expectedProfitGel) })}</p>}
      </div>
      {dialog === 'edit' && <FlipDialog id={flip.id} initial={flip} onClose={close} />}
      {dialog === 'buy' && <BuyDialog flip={flip} onClose={close} />}
      {dialog === 'sale' && <SaleDialog flip={flip} onClose={close} />}
      {dialog === 'delete' && (
        <ConfirmDialog
          title={t(planned ? 'flips.deletePlan' : 'flips.deleteTitle')}
          text={[t(planned ? 'flips.deletePlanText' : 'flips.deleteText', { name: flip.title }), receipts.length > 0 && t('flips.deleteReceipts', { n: receipts.length })].filter(Boolean).join(' ')}
          confirm={t('common.delete')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => toast({ text: t(planned ? 'flips.planDeleted' : 'flips.deleted') }) })}
          onClose={close}
        />
      )}
    </li>
  )
}

/** The facts of "Hold or sell" (docs/PLAN_0.9.md, section 6.1). Facts with their day: no line says what to do. */
function HoldFacts({ flip }: { flip: FlipDto }) {
  const { t, f } = useI18n()
  const hold = flip.hold!
  const now = flip.shopNow
  const moved = hold.from !== null && hold.to !== null ? { from: f.price(hold.from), to: f.price(hold.to) } : null
  return (
    <>
      {hold.daysLeft !== null && hold.daysLeft < 0 ? (
        <p className="flex gap-1.5 font-medium">
          <Icon name="warning" className="mt-0.5 size-4 shrink-0 text-warn" />
          <span>{t('hold.past', { day: f.day(flip.sellBy!), money: f.price(hold.tiedUpLeft), n: hold.daysHeld })}</span>
        </p>
      ) : (
        hold.daysLeft !== null && <p className="text-muted">{t('hold.dayGiven', { day: f.day(flip.sellBy!), n: hold.daysLeft })}</p>
      )}
      {now &&
        (hold.belowLine ? (
          <p className="flex gap-1.5 font-medium">
            <Icon name="warning" className="mt-0.5 size-4 shrink-0 text-warn" />
            <span>{t('hold.below', { price: f.price(now.price), shop: now.shopName, breakEven: f.price(flip.breakEvenGel), bought: f.price(hold.boughtDayPrice) })}</span>
          </p>
        ) : (
          <p className="text-muted">{t('hold.shopsNow', { price: f.price(now.price), shop: now.shopName })}</p>
        ))}
      {hold.to !== null &&
        (hold.direction === 'tooEarly' ? (
          <p className="text-muted">
            {hold.judgeOn ? t('hold.tooEarly', { day: f.dayMonth(hold.judgeOn) }) : t('hold.tooEarlyNoDay')}
            {hold.lowestSinceBought && ` · ${t('hold.lowest')}`}
          </p>
        ) : (
          moved && (
            <p className={hold.direction === 'falling' ? 'font-medium' : 'text-muted'}>
              {t(`hold.${hold.direction}`, moved)}
              {hold.lowestSinceBought && ` · ${t('hold.lowest')}`}
            </p>
          )
        ))}
    </>
  )
}

/**
 * What used ones of the same model are asked for, for the pieces that are left (docs/PLAN_0.9.md, section 5.3). The middle is what to ask, the careful
 * price is what "Spend my budget" plans with: both are named, so that the two never look like one answer that changed.
 */
function PriceToAsk({ flip }: { flip: FlipDto }) {
  const { t, f } = useI18n()
  const used = flip.secondHand!
  const n = flip.piecesLeft
  if (used.state !== 'known' || flip.askGel == null || flip.askLeftOverGel == null || flip.carefulLeftOverGel == null)
    return (
      <>
        <p className="text-muted">
          {t('flips.noAsk')}
          {flip.shopNow && ` ${t('flips.newFrom', { price: f.price(flip.shopNow.price) })}`}
        </p>
        {(used.state === 'tooFew' || used.state === 'spread') && <SecondHandLines value={used} />}
      </>
    )
  const [left, careful] = [flip.askLeftOverGel, flip.carefulLeftOverGel]
  const less = { price: f.price(used.price!), pct: f.pct(used.negotiationPct) }
  return (
    <>
      <p>
        {t('flips.ask', { price: f.price(flip.askGel), n: used.count })}{' '}
        {left >= 0 ? t('flips.askLeft', { left: f.price(left), n }) : t('flips.askShort', { short: f.price(-left), n })}
      </p>
      <details>
        <summary className={`w-fit ${linkClass}`}>{t('flips.morePrices')}</summary>
        <div className="mt-1 space-y-1">
          <p className="text-muted">{careful >= 0 ? t('flips.careful', { ...less, left: f.price(careful) }) : t('flips.carefulShort', { ...less, short: f.price(-careful) })}</p>
          <ShopUsedLine value={used} />
        </div>
      </details>
    </>
  )
}

// ---- cost profiles ----

function CostProfiles() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const domain = useDomain()
  const profiles = useCostProfiles()
  return (
    <Section title={t('costs.title')} hint={t('costs.hint')}>
      <Loaded query={profiles}>
        {(items) => {
          const profile = items.find((p) => p.category === get('category')) ?? items[0]
          if (!profile) return <EmptyState title={t('costs.none')} />
          return (
            <div className="space-y-5">
              <div className="max-w-80">
                <SelectField
                  label={t('common.category')}
                  hint={profile.category === 'general' ? t('common.otherGoods') : undefined}
                  value={profile.category}
                  onChange={(category) => set({ category })}
                  options={items.map((p) => ({ value: p.category, label: domain.categoryLabel(p.category) }))}
                />
              </div>
              <CostProfileForm key={profile.category} profile={profile} />
            </div>
          )
        }}
      </Loaded>
    </Section>
  )
}

function CostProfileForm({ profile }: { profile: CostProfileDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const domain = useDomain()
  const [costs, setCosts] = useState<CostDraft[]>(profile.costs)
  const [negotiationPct, setNegotiationPct] = useState<number | null>(profile.negotiationPct)
  const [minProfitGel, setMinProfitGel] = useState(profile.minProfitGel)
  const save = useAction((input: CostProfileInputDto) => api.put(`/cost-profiles/${profile.category}`, input))
  const sites = domain.category(profile.category)?.sourceCodes ?? []
  const change = (index: number, part: Partial<CostDraft>) => setCosts(costs.map((c, i) => (i === index ? { ...c, ...part } : c)))

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        // Required fields are filled in when the form is valid.
        save.mutate(
          { costs: (costs as CostItem[]).map((c) => ({ ...c, name: c.name.trim() })), negotiationPct: negotiationPct!, minProfitGel },
          { onSuccess: () => toast({ text: t('costs.saved') }) },
        )
      }}
    >
      <Card className="space-y-7 p-5 sm:p-7">
        {!profile.costsSet && (
          <Notice tone="warn" title={t('costs.notSet')}>
            {t('costs.notSetText')}
          </Notice>
        )}
        <fieldset className="space-y-3">
          <legend className="font-semibold">{t('costs.list')}</legend>
          <p className="text-sm text-muted">{t('costs.listHint')}</p>
          {costs.map((cost, i) => (
            // Rows have no identity of their own and are only edited in place.
            // eslint-disable-next-line react/no-array-index-key
            <div key={i} className="flex items-start gap-2 rounded-xl bg-well p-3">
              <div className="grid min-w-0 flex-1 grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                <CostNameField value={cost.name} onChange={(name) => change(i, { name })} />
                <SelectField
                  label={t('costs.type')}
                  value={cost.type}
                  onChange={(type) => change(i, { type })}
                  options={costTypes(profile.category).map((value) => ({ value, label: t(`costs.type.${value}`) }))}
                />
                <NumberField
                  label={t('costs.amount')}
                  value={cost.value}
                  onChange={(value) => change(i, { value })}
                  min={0}
                  max={cost.type === 'fixed' || cost.type === 'perM2' ? undefined : 100}
                  unit={costUnit(cost.type)}
                  required
                />
                <SelectField
                  label={t('costs.site')}
                  value={cost.sellSourceCode ?? ''}
                  onChange={(code) => change(i, { sellSourceCode: code || null })}
                  options={[{ value: '', label: t('costs.anySite') }, ...sites.map((code) => ({ value: code, label: t('costs.onSite', { site: domain.sourceName(code) }) }))]}
                />
              </div>
              <RemoveButton label={t('costs.remove', { name: cost.name })} onClick={() => setCosts(costs.filter((_, n) => n !== i))} />
            </div>
          ))}
          <Button onClick={() => setCosts([...costs, { name: '', type: 'fixed', value: null, sellSourceCode: null }])}>
            <Icon name="plus" className="size-4" />
            {t('costs.add')}
          </Button>
        </fieldset>
        <div className="grid gap-x-8 gap-y-5 sm:grid-cols-2">
          <NumberField label={t('costs.minProfit')} hint={t('costs.minProfitHint')} value={minProfitGel} onChange={setMinProfitGel} min={0} unit="₾" placeholder={t('costs.minProfitNone')} />
          <NumberField label={t('costs.negotiation')} hint={t('costs.negotiationHint')} value={negotiationPct} onChange={setNegotiationPct} min={0} max={90} unit="%" required />
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" kind="primary" busy={save.isPending}>
            {t(costs.length === 0 && !profile.costsSet ? 'costs.saveNone' : 'common.save')}
          </Button>
          <ActionError error={save.error} />
        </div>
      </Card>
    </form>
  )
}
