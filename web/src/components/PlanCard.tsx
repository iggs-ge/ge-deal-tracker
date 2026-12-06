import type { ReactNode } from 'react'
import type { BuyPlanDto, ListingAttributes } from '../api/types'
import { useI18n } from '../i18n'
import { Reasons, useAdvice, useDomain, useSureness, useVerdict, VerdictTag, Warnings } from './domain'
import { PriceFacts, PriceScale } from './price'
import { Button, Card } from './ui'

/**
 * The advice for one item, the same for a listing and for something the customer found: where the price stands, what to pay and
 * what is left. Every amount comes from the server. One that is missing there is missing here.
 */
export function PlanCard(props: Parameters<typeof Plan>[0]) {
  const { t } = useI18n()
  return (
    <section aria-label={t('plan.title')}>
      <Plan {...props} />
    </section>
  )
}

function Plan({
  plan,
  attributes,
  asked,
  ownCosts = null,
  ownPrices = 0,
  onCosts,
  children,
}: {
  plan: BuyPlanDto
  attributes: ListingAttributes
  /** The price as the seller asks it. Dollars are shown next to the lari, because the customer bargains in them. */
  asked: { price: number | null; currency: string | null }
  /** The plan uses costs that the customer entered for this item only: stored with it, or until the page is left. */
  ownCosts?: 'saved' | 'page' | null
  /** How many of the similar ones the customer entered. */
  ownPrices?: number
  onCosts: () => void
  children?: ReactNode
}) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const sureness = useSureness()
  const verdictText = useVerdict()
  const adviceFor = useAdvice()
  const v = plan.valuation
  const position = domain.position(v)
  const inDollars = (gel: number) =>
    asked.currency === 'USD' && asked.price !== null && plan.askingGel ? f.money(Math.round((gel * asked.price) / plan.askingGel), 'USD') : undefined

  if (!v || !position) {
    const why =
      plan.verdict === 'noPrice'
        ? t('plan.noPrice')
        : v === null && plan.verdict !== 'notValued'
          ? t('plan.notYet')
          : plan.verdict === 'notEnoughData' || v?.notEnoughReason
            ? domain.whyNot(v?.notEnoughReason ?? null, v?.comparables ?? 0, attributes)
            : t('plan.notValued')
    return (
      <Card className="space-y-4 p-5 sm:p-7">
        <div className="max-w-[60ch] space-y-1.5">
          <VerdictTag verdict={v === null && plan.verdict === 'notEnoughData' ? null : plan.verdict} valuation={v} askingGel={plan.askingGel} />
          <p className="text-xl leading-snug font-semibold">{why}</p>
          {plan.verdict === 'notEnoughData' && <p className="text-muted">{t('plan.ownPricesHelp')}</p>}
        </div>
        {plan.askingGel !== null && <PriceFacts items={[{ label: t('plan.asking'), value: f.gel(plan.askingGel), mark: 'asking', note: inDollars(plan.askingGel) }]} />}
        {v && <Warnings warnings={v.warnings} attributes={attributes} />}
        {children}
      </Card>
    )
  }

  const suspicious = v.warnings.includes('suspiciousPrice')
  const range = v.marketLowGel !== null && v.marketHighGel !== null ? f.gelRange(v.marketLowGel, v.marketHighGel) : null
  const advice = suspicious
    ? t('plan.suspicious')
    : (adviceFor(v, attributes.propertyType) ??
      // With a sure price, or with their own ones, only the costs can leave nothing to pay.
      t(plan.verdict === 'checkFirst' ? 'plan.checkFirst' : v.costsSet && (v.confidence !== 'low' || ownPrices > 0) ? 'plan.costsTooHigh' : 'plan.noMax'))

  return (
    <Card className="space-y-6 p-5 sm:p-7">
      <div className="max-w-[60ch] space-y-2">
        <VerdictTag verdict={plan.verdict} valuation={v} askingGel={plan.askingGel} />
        <p className="text-xl leading-snug font-semibold sm:text-2xl">{range ? t('plan.headline', { position, range: range.replace('–', '–⁠') }) : position}</p>
        <p>{advice}</p>
        <p className="text-sm text-muted">
          {sureness(v.confidence, v.comparables)} {ownPrices > 0 && t('normal.own', { n: ownPrices })} {plan.fromNeighbours > 0 && t('normal.neighbours', { n: plan.fromNeighbours })}
        </p>
        <Warnings warnings={v.warnings} attributes={attributes} />
      </div>

      <div className="space-y-4">
        <PriceScale large values={{ low: v.marketLowGel, high: v.marketHighGel, asking: plan.askingGel, max: v.maxBuyGel }} />
        <PriceFacts
          items={[
            ...(plan.askingGel === null ? [] : [{ label: t('plan.asking'), value: f.gel(plan.askingGel), mark: 'asking' as const, note: inDollars(plan.askingGel) }]),
            ...(range ? [{ label: t('plan.similarAsk'), value: range, mark: 'band' as const }] : []),
            ...(v.maxBuyGel === null ? [] : [{ label: t('plan.max'), value: f.gel(v.maxBuyGel), mark: 'max' as const, note: inDollars(v.maxBuyGel) }]),
            ...(v.firstOfferGel === null ? [] : [{ label: t('plan.offer'), value: f.gel(v.firstOfferGel), note: inDollars(v.firstOfferGel) }]),
          ]}
        />
      </div>

      <div className="grid gap-x-10 gap-y-6 border-t border-line pt-6 md:grid-cols-2">
        <Money plan={plan} ownCosts={ownCosts} onCosts={onCosts} />
        <div className="space-y-4">
          <Reasons reasons={plan.reasons.filter((r) => r.signal !== 'goodDeal' && r.signal !== 'belowMarketPct')} />
          <p className="text-sm text-muted">{t(plan.verdict === 'buy' ? 'plan.whyGood' : 'plan.whyThis', { verdict: verdictText(plan.verdict, v, plan.askingGel), pct: f.pct(plan.marginPct) })}</p>
          <p className="text-sm text-muted">{t('plan.disclaimer')}</p>
        </div>
      </div>
      {children}
    </Card>
  )
}

const row = (label: string, value: string, strong = false) => (
  <div className={`flex justify-between gap-6 py-1 ${strong ? 'mt-1 border-t border-line pt-2 text-base font-semibold' : ''}`}>
    <dt className={strong ? '' : 'text-muted'}>{label}</dt>
    <dd className="whitespace-nowrap tabular-nums">{value}</dd>
  </div>
)

/** What is left when it is sold again. With costs a profit, without them only the room for both. */
function Money({ plan, ownCosts, onCosts }: { plan: BuyPlanDto; ownCosts: 'saved' | 'page' | null; onCosts: () => void }) {
  const { t, f } = useI18n()
  const v = plan.valuation!
  const proven = v.expectedResaleGel !== null
  // Costs never make a suspicious price better, and without a most to pay there is nothing they could lower.
  const costsMatter = !v.warnings.includes('suspiciousPrice') && (proven || v.maxBuyGel !== null || v.costsSet)
  return (
    <div className="space-y-3">
      <h3 className="font-semibold">{t('money.title')}</h3>
      <dl className="text-sm empty:hidden">
        {v.expectedResaleGel !== null && row(t('money.resale'), f.gel(v.expectedResaleGel))}
        {v.expectedResaleGel !== null && plan.askingGel !== null && row(t('plan.asking'), f.gel(plan.askingGel))}
        {/* Two costs may have the same name. */}
        {/* eslint-disable-next-line react/no-array-index-key */}
        {v.costsSet && plan.costs.map((c, i) => <div key={i}>{row(c.name, f.gel(c.amountGel))}</div>)}
        {v.costsSet && v.expectedResaleGel !== null && plan.costs.length === 0 && row(t('money.costs'), f.gel(0))}
        {v.costsSet && v.netProfitGel !== null && row(t('money.profit'), f.signedGel(v.netProfitGel), true)}
        {!v.costsSet && v.roomGel !== null && row(t('money.room'), v.roomGel > 0 ? f.gel(v.roomGel) : t('money.roomNone'), true)}
      </dl>
      {!proven && <p className="text-sm text-muted">{t('money.noProfit')}</p>}
      {!proven && costsMatter && v.maxBuyGel !== null && <p className="text-sm text-muted">{t('money.lowersMax')}</p>}
      {proven && <p className="text-sm text-muted">{t('money.discount', { pct: f.pct(plan.negotiationPct) })}</p>}
      {ownCosts && <p className="text-sm text-muted">{t('money.own')}</p>}
      {ownCosts === 'page' && <p className="text-sm text-muted">{t('costs.untilLeave')}</p>}
      {costsMatter && (
        <Button kind={v.costsSet || !proven ? 'secondary' : 'primary'} onClick={onCosts}>
          {t(v.costsSet ? 'costs.change' : 'costs.enter')}
        </Button>
      )}
    </div>
  )
}
