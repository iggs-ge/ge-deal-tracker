import type { BuyPlanDto, ChannelDto, ResaleTimeDto } from '../api/types'
import { useI18n } from '../i18n'
import { Meta, useDomain } from './domain'
import { RowList, Section } from './ui'

/** Places to buy or sell, best first as the API sorted them. One place is a sentence, not a table. */
export function Channels({ channels, kind, amounts = false }: { channels: ChannelDto[]; kind: 'buy' | 'sell'; amounts?: boolean }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const perM2 = channels.some((c) => c.medianPerM2Gel !== null)
  const place = (c: ChannelDto) => (c.city ? f.place(c.city) : t('channels.anyCity'))

  if (channels.length === 0) return <p className="text-muted">{t('channels.empty')}</p>
  if (channels.length === 1) {
    const [only] = channels
    const price = only.medianPerM2Gel !== null ? t('listing.perM2', { price: f.gel(only.medianPerM2Gel) }) : f.gel(only.medianGel)
    return (
      <p className="max-w-[70ch]">
        {t(kind === 'buy' ? 'channels.oneBuy' : 'channels.oneSell', { site: domain.sourceName(only.sourceCode), place: place(only), price, n: only.listingCount })}
      </p>
    )
  }
  return (
    <RowList>
      {channels.map((c, i) => {
        const price = f.gel(c.medianPerM2Gel ?? c.medianGel)
        const priceName = t(perM2 ? 'channels.priceM2' : 'channels.price')
        const net = amounts ? c.expectedNetGel : null
        return (
          <li key={`${c.sourceCode}-${c.city}-${c.sellerType}`} className="flex items-start justify-between gap-4 px-4 py-3 sm:px-5">
            <div className="min-w-0">
              <p className="font-medium">{place(c)}</p>
              <Meta items={[domain.sourceName(c.sourceCode), kind === 'buy' && c.sellerType && c.sellerType !== 'unknown' && t(`seller.${c.sellerType}`), t('count.listings', { n: c.listingCount, count: f.num(c.listingCount) })]} />
              {i === 0 && (kind === 'buy' || amounts) && <p className="text-sm font-medium text-good">{t(kind === 'buy' ? 'channels.cheapest' : 'channels.best')}</p>}
            </div>
            <div className="text-right text-sm text-muted">
              <p>{net === null ? priceName : t('channels.net')}</p>
              <p className="text-base font-semibold whitespace-nowrap text-ink">{net === null ? price : f.gel(net)}</p>
              {net !== null && (
                <p>
                  {priceName}: <span className="whitespace-nowrap">{price}</span>
                </p>
              )}
            </div>
          </li>
        )
      })}
    </RowList>
  )
}

/** "Where do I sell it, for how much, and how long will it take?" */
export function WhereToSell({
  channels,
  resaleTime,
  amounts,
  listAtGel = null,
}: {
  channels: ChannelDto[]
  resaleTime: ResaleTimeDto
  /** Say what selling brings. Only where the app stands behind it: next to an asking price it reads as a profit. */
  amounts: boolean
  listAtGel?: number | null
}) {
  const { t, f } = useI18n()
  const domain = useDomain()
  if (channels.length === 0) return null
  return (
    <Section title={t('channels.sell')} hint={t(amounts ? 'channels.sellHint' : 'channels.sellHintPrices')}>
      <div className="space-y-3">
        <p className="max-w-[70ch]">
          {amounts && listAtGel !== null && `${t('sell.listAt', { price: f.gel(listAtGel) })} `}
          {resaleTime.state === 'ok' ? t('sell.time', { time: domain.resale(resaleTime) }) : t('sell.timeUnknown')}
        </p>
        <Channels channels={channels} kind="sell" amounts={amounts} />
      </div>
    </Section>
  )
}

/** The same for one item. A suspicious price is no reason to think about selling, and only a good deal has amounts. */
export function WhereToSellIt({ plan }: { plan: BuyPlanDto }) {
  if (plan.valuation?.warnings.includes('suspiciousPrice')) return null
  return <WhereToSell channels={plan.whereToSell} resaleTime={plan.resaleTime} amounts={plan.valuation?.expectedResaleGel != null} listAtGel={plan.suggestedListPriceGel} />
}
