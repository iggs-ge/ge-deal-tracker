import type { ReactNode } from 'react'
import type { ListingSummaryDto, MarketGroupDto, NotEnoughReason, PriceRangeDto, ResaleTimeDto, TrendDto } from '../api/types'
import { useI18n } from '../i18n'
import { Offers, ScaleNote, useDomain, useSureness, Kinds } from './domain'
import { PriceFacts, PriceScale } from './price'
import { Card, Section } from './ui'

/** "What does it normally cost, how sure are we, and what is the most to pay?" */
export function NormalPrice({
  category,
  price,
  mostToPayGel,
  resaleTime,
  trend,
  children,
}: {
  category: string
  price: PriceRangeDto
  mostToPayGel: number | null
  resaleTime?: ResaleTimeDto
  trend?: TrendDto
  children?: ReactNode
}) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const sureness = useSureness()
  const perM2 = (text: string) => (price.perM2 ? t('listing.perM2', { price: text }) : text)
  return (
    <Card className="space-y-5 p-5 sm:p-7">
      <div>
        <h2 className="text-sm text-muted">{t('normal.title')}</h2>
        <p className="text-[1.75rem] leading-tight font-semibold">{perM2(f.gelRange(price.lowGel, price.highGel))}</p>
        <p className="mt-1 max-w-[70ch]">{t('normal.for', { name: domain.groupName(price.groupName, category) })}</p>
        <p className="text-sm text-muted">{sureness(price.confidence, price.comparables)}</p>
      </div>
      <PriceScale large values={{ low: price.lowGel, high: price.highGel, max: mostToPayGel }} />
      <PriceFacts
        items={[
          { label: t('normal.typical'), value: perM2(f.gel(price.typicalGel)), mark: 'band' },
          ...(mostToPayGel === null ? [] : [{ label: t('plan.max'), value: f.gel(mostToPayGel), mark: 'max' as const }]),
        ]}
      />
      <div className="space-y-1 text-sm text-muted">
        <p>{t('normal.half')}</p>
        {mostToPayGel === null && price.perM2 && price.confidence !== 'low' && <p>{t('normal.maxDepends')}</p>}
        {price.ownComparables > 0 && <p>{t('normal.own', { n: price.ownComparables })}</p>}
        {price.fromNeighbours > 0 && <p>{t('normal.neighbours', { n: price.fromNeighbours })}</p>}
        {resaleTime?.state === 'ok' && <p>{t('normal.time', { time: domain.resale(resaleTime) })}</p>}
        {trend?.state === 'ok' && trend.pct !== null && <p>{t('normal.trend', { trend: domain.trend(trend) })}</p>}
      </div>
      {children}
    </Card>
  )
}

/** The offers of a choice: good ones, cheap ones to check, then all others. Others are never hidden behind an empty list. */
export function OfferLists({
  goodDeals,
  goodDealsTotal = goodDeals.length,
  checkFirst,
  checkFirstTotal = checkFirst.length,
  others,
  said,
}: {
  goodDeals: ListingSummaryDto[]
  goodDealsTotal?: number
  checkFirst: ListingSummaryDto[]
  checkFirstTotal?: number
  others: ListingSummaryDto[]
  /** Why there is no normal price, when the page already says it. */
  said?: NotEnoughReason | null
}) {
  const { t, f } = useI18n()
  const more = (shown: number, total: number) => total > shown && <p className="mt-3 text-sm text-muted">{t('deals.more', { shown, total: f.num(total) })}</p>
  if (goodDeals.length + checkFirst.length + others.length === 0) return null
  return (
    <div className="space-y-8">
      <ScaleNote listings={[...goodDeals, ...checkFirst, ...others]} />
      {goodDeals.length > 0 && (
        <Section title={t('deals.title')} hint={t('deals.hint')}>
          <Offers legend={false} listings={goodDeals} />
          {more(goodDeals.length, goodDealsTotal)}
        </Section>
      )}
      {checkFirst.length > 0 && (
        <Section title={t('check1st.title')} hint={t('check1st.hint')}>
          <Offers legend={false} listings={checkFirst} />
          {more(checkFirst.length, checkFirstTotal)}
        </Section>
      )}
      {goodDeals.length + checkFirst.length === 0 && <p>{t('others.only')}</p>}
      {others.length > 0 && (
        <Section title={t('others.title')} hint={t('others.hint')}>
          <Offers legend={false} listings={others} said={said} />
        </Section>
      )}
    </div>
  )
}

/** The kinds inside a choice. Without one normal price for all, the customer has to say which one it is. */
export function KindList({ groups, choose }: { groups: MarketGroupDto[]; choose: boolean }) {
  const { t } = useI18n()
  if (groups.length === 0 || (groups.length === 1 && !choose)) return null
  return (
    <Section title={t(choose && groups.length > 1 ? 'kinds.choose' : 'kinds.title')} hint={t(choose && groups.length > 1 ? 'kinds.chooseHint' : 'kinds.hint')}>
      <Kinds groups={groups} />
    </Section>
  )
}
