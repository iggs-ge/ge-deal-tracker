import { useState, type ReactNode } from 'react'
import { useAbroadOffers, useOfferLanded } from '../api/hooks'
import type { AbroadOfferDto } from '../api/types'
import { useI18n } from '../i18n'
import { ImportCostAnswer, lari } from './Landed'
import { ActionError, Button, Dialog, ExternalLink, Loaded, Notice, Tag } from './ui'

const BEST_BUY = 'bestbuy'

/**
 * US offers that may be shown now (docs/PLAN_0.11.md, sections 6.3 and 7.3): Best Buy's cheapest landed first, then eBay's in eBay's own order, never sorted
 * by us. Each with its dollar price beside the landed price, its age, how long it may be shown, and a link to the source's own page. Best Buy's say where
 * they are from. Only from the owner's lines, never the whole US market, and no history: the licences allow short copies only.
 */
export function AbroadOffers({ searchId, productId }: { searchId?: number; productId?: number }) {
  const { t } = useI18n()
  const offers = useAbroadOffers({ searchId, productId })
  return (
    <Loaded query={offers}>
      {(data) => {
        if (data.offers.length === 0)
          return <p className="text-sm text-muted">{data.notShown > 0 ? t('offers.tooOld', { n: data.notShown }) : t('offers.none')}</p>
        const bestBuy = data.offers.filter((x) => x.source === BEST_BUY)
        const ebay = data.offers.filter((x) => x.source !== BEST_BUY)
        return (
          <div className="space-y-4">
            {data.rateDay === null && <Notice tone="warn">{t('offers.noRate')}</Notice>}
            {bestBuy.length > 0 && <Part title={t('offers.bestBuy')} offers={bestBuy} />}
            {ebay.length > 0 && <Part title={t('offers.ebay')} offers={ebay} />}
            <p className="text-sm text-muted">
              {t('offers.only')} {t('offers.noHistory')}
              {data.notShown > 0 && ` ${t('offers.tooOld', { n: data.notShown })}`}
            </p>
          </div>
        )
      }}
    </Loaded>
  )
}

function Part({ title, offers }: { title: string; offers: AbroadOfferDto[] }) {
  return (
    <div>
      <h4 className="mb-1 text-sm font-semibold">{title}</h4>
      <ul className="divide-y divide-line rounded-xl bg-well">
        {offers.map((x) => (
          <Offer key={x.id} offer={x} />
        ))}
      </ul>
    </div>
  )
}

/** One US offer: dollar price beside the landed price, its age, how long it may be shown, and the source's own page. <code>above</code>: how it belongs to a product. */
export function Offer({ offer, above }: { offer: AbroadOfferDto; above?: ReactNode }) {
  const { t, f } = useI18n()
  const usd = (value: number) => `${f.num(value, 2)} $`
  return (
    <li className="space-y-1 px-3 py-2.5 text-sm">
      {above}
      <p className="font-medium">{offer.title}</p>
      <div className="flex flex-wrap items-center gap-2">
        <Tag tone="neutral">{t(`abroad.condition.${offer.condition}`)}</Tag>
        <span>
          {usd(offer.priceUsd)}
          {' · '}
          {offer.shippingUsd === null ? t('offers.shippingNotSaid') : t('offers.shipping', { usd: usd(offer.shippingUsd) })}
        </span>
        <span className="font-semibold">
          {offer.landedResellGel === null ? (offer.missing ?? t('landed.noTotal')) : t('offers.landed', { gel: lari(offer.landedResellGel) })}
        </span>
        {offer.landedOwnGel !== null && <span className="text-muted">{t('offers.own', { gel: lari(offer.landedOwnGel) })}</span>}
        <Estimates offer={offer} />
      </div>
      <p className="text-muted">
        {t('offers.seen', { when: f.relative(offer.seenAt), source: offer.sourceName, until: f.dateTime(offer.shownUntil) })}
        {offer.attribution && <span className="ml-2 font-medium text-ink">{offer.attribution}</span>}
      </p>
      <div className="flex flex-wrap items-center gap-3">
        <HowWeCount offer={offer} />
        <ExternalLink href={offer.url}>{t('offers.open', { source: offer.sourceName })}</ExternalLink>
      </div>
    </li>
  )
}

/** How many parts of the landed price are estimates. Nothing without a landed price. */
export function Estimates({ offer }: { offer: AbroadOfferDto }) {
  const { t, f } = useI18n()
  if (offer.landedResellGel === null) return null
  return <Tag tone={offer.estimates > 0 ? 'warn' : 'neutral'}>{t('offers.estimates', { n: offer.estimates, count: f.num(offer.estimates) })}</Tag>
}

/** Every part of the landed price of an offer, and which are estimates. */
export function HowWeCount({ offer }: { offer: AbroadOfferDto }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  return (
    <>
      <Button kind="plain" onClick={() => setOpen(true)}>
        {t('landed.howWeCount')}
      </Button>
      {open && (
        <Dialog title={offer.title} onClose={() => setOpen(false)}>
          <OfferCost offer={offer} />
        </Dialog>
      )}
    </>
  )
}

function OfferCost({ offer }: { offer: AbroadOfferDto }) {
  const { t } = useI18n()
  const cost = useOfferLanded(offer.id)
  if (cost.error) return <ActionError error={cost.error} />
  return (
    <Loaded query={cost}>
      {(data) => (
        <div className="space-y-3">
          {offer.attribution && <p className="text-sm font-medium">{offer.attribution}</p>}
          <ImportCostAnswer cost={data} />
          <p className="text-sm text-muted">{t('offers.noHistory')}</p>
        </div>
      )}
    </Loaded>
  )
}
