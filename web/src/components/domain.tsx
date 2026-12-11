import { Fragment, useId, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useCatalog, useCategories, useSources } from '../api/hooks'
import type {
  CategoryNodeDto,
  CategorySiteDto,
  Confidence,
  ItemSize,
  ListingAttributes,
  ListingSummaryDto,
  MarketGroupDto,
  NotEnoughReason,
  ProductQuery,
  Reason,
  ResaleTimeDto,
  TrendDto,
  ValuationDto,
  Verdict,
  WarningCode,
} from '../api/types'
import { useI18n } from '../i18n'
import { romanize } from '../lib/latin'
import { listingName, shortFacts, siteTitle } from '../lib/listing'
import { fullName, PROPERTY_TYPE, queryName } from '../lib/products'
import { describeReason } from '../lib/rules'
import { daysSince } from '../lib/shops'
import { Icon } from './icons'
import { PriceScale, ScaleLegend } from './price'
import { ButtonLink, ExternalLink, linkClass, RowList, Tag, type Tone } from './ui'

/** Names and sentences that need the catalog, the category tree or the sites. */
export function useDomain() {
  const { t, f } = useI18n()
  const catalog = useCatalog().data
  const sources = useSources().data
  const nodes = useCategories().data?.nodes

  const category = (code: string) => catalog?.categories.find((c) => c.code === code)
  const node = (code: string | null) => nodes?.find((n) => n.code === code)
  const categoryLabel = (code: string) => category(code)?.label ?? code
  const nodeLabel = (code: string) => node(code)?.label ?? code
  const sourceName = (code: string) => sources?.find((s) => s.code === code)?.name ?? code
  const nameArgs = (query: ProductQuery, place: CategoryNodeDto) => [query, place, category(place.category), t, f, nodes ?? []] as const

  return {
    category,
    categories: catalog?.categories ?? [],
    categoryLabel,
    nodes: nodes ?? [],
    node,
    children: (code: string | null) => (nodes ?? []).filter((n) => n.parentCode === code),
    nodeLabel,
    queryName: (query: ProductQuery, place: CategoryNodeDto) => queryName(...nameArgs(query, place)),
    /** The name of a kind of product. The server's name is the fallback. */
    productName(query: ProductQuery, fallback: string) {
      const place = node(query.categoryCode)
      return place ? queryName(...nameArgs(query, place)).name : fallback
    },
    fullName: (query: ProductQuery, place: CategoryNodeDto) => fullName(...nameArgs(query, place)),
    /** The server writes the names of groups in English, but places as the Georgian sites write them. */
    groupName: romanize,
    sourceName,
    /** Why a site is not read for a place, although it answers. */
    unknownAt: (site: CategorySiteDto) => {
      const wider = node(site.widerCode)
      return wider ? t('cover.wider', { site: sourceName(site.sourceCode), wider: wider.label }) : t('cover.unknown', { site: sourceName(site.sourceCode) })
    },
    /** "ss.ge, myhome.ge" */
    siteNames: (codes: string[]) => codes.map(sourceName).join(', '),
    listingName: (listing: ListingSummaryDto) => listingName(listing, nodes ?? [], category(listing.category), t, f),
    facts: (listing: ListingSummaryDto) => shortFacts(listing, category(listing.category), t, f),
    resale: (resale: ResaleTimeDto) => (resale.state === 'ok' && resale.days !== null ? t('resale.days', { n: Math.round(resale.days) }) : t('resale.unknown')),
    trend: (trend: TrendDto) => (trend.state === 'ok' && trend.pct !== null ? t('trend.pct', { pct: f.signedPct(trend.pct) }) : t('trend.unknown')),
    /** Where the price stands among similar ones. Null without a normal price. */
    position(v: ValuationDto | null) {
      if (!v || v.belowMarketPct === null) return null
      const below = Math.round(v.belowMarketPct)
      return t(below >= 1 ? 'position.below' : below <= -1 ? 'position.above' : 'position.same', { pct: f.pct(Math.abs(below)), n: v.comparables })
    },
    /** Why something has no normal price. */
    whyNot: (reason: NotEnoughReason | null, n: number, attributes?: ListingAttributes) => {
      if (reason !== 'tooFew' && reason !== null) return t(`whyNot.${reason}`)
      const missing = attributes ? notSaid(attributes) : []
      return missing.length > 0 ? t('whyNot.notSaid', { details: missing.map((x) => t(x)).join(', ') }) : t('whyNot.tooFew', { n })
    },
  }
}

/** What decides the price of a car and is missing in its ad. Only cars have a fuel. A car without one is not compared at all. */
function notSaid(a: ListingAttributes) {
  if (!a.fuel) return []
  return [
    a.customsCleared === null && ('notSaid.customs' as const),
    a.engine === null && a.fuel !== 'electric' && ('notSaid.engine' as const),
    !a.gearbox && ('notSaid.gearbox' as const),
  ].filter((x) => x !== false)
}

/** More ordinary pages would help: too few similar ones, and not because the ad leaves something out. */
export const needsMorePages = ({ sourceCode, attributes, valuation: v }: ListingSummaryDto) =>
  SAVE_SITES.includes(sourceCode) && v?.verdict === 'notEnoughData' && v.notEnoughReason !== 'tooDifferent' && notSaid(attributes).length === 0

/** What the customer can do about it. */
export function SaveMore() {
  const { t } = useI18n()
  return (
    <p className="max-w-[70ch] text-sm text-muted">
      {t('save.more')} <SaveLink sources={SAVE_SITES} />
    </p>
  )
}

// ---- judgements ----

const verdictTone: Record<Verdict, Tone> = {
  buy: 'good',
  negotiate: 'neutral',
  checkFirst: 'warn',
  skip: 'neutral',
  notEnoughData: 'neutral',
  noPrice: 'neutral',
  notValued: 'neutral',
}

/** The same answer in the same words everywhere. "Normal" and "expensive" come from what similar ones ask. */
export function useVerdict() {
  const { t } = useI18n()
  return (verdict: Verdict | null, v: ValuationDto | null, askingGel: number | null) => {
    if (verdict === null) return t('verdict.none')
    if (verdict === 'skip' && v && askingGel !== null) {
      // Far below what others ask, so it is not the price that speaks against it.
      if (v.costsSet && v.marketLowGel !== null && askingGel < 0.95 * v.marketLowGel) return t('verdict.costs')
      if (v.marketHighGel !== null && askingGel > v.marketHighGel) return t('verdict.expensive')
    }
    if (verdict === 'skip') return t('verdict.normal')
    return t(`verdict.${verdict}`)
  }
}

export function VerdictTag({ verdict, valuation, askingGel }: { verdict: Verdict | null; valuation: ValuationDto | null; askingGel: number | null }) {
  const text = useVerdict()
  return (
    <Tag tone={verdict === null ? 'neutral' : verdictTone[verdict]} icon={verdict === null ? 'clock' : undefined}>
      {text(verdict, valuation, askingGel)}
    </Tag>
  )
}

/**
 * How much to pay, only with amounts the server sent. Where the condition or the side of the wheel is not known, the amount is true only
 * for the same one, so both are one sentence. Null without an amount.
 */
export function useAdvice() {
  const { t, f } = useI18n()
  return (v: ValuationDto, propertyType: string | null) => {
    if (v.maxBuyGel === null) return null
    const max = f.gel(v.maxBuyGel)
    const advice =
      v.verdict === 'skip' ? t('plan.toResell', { max }) : v.firstOfferGel === null ? t('plan.payAtMost', { max }) : t('plan.offerAndMax', { offer: f.gel(v.firstOfferGel), max })
    const after = { advice: advice[0].toLowerCase() + advice.slice(1) }
    if (v.warnings.includes('wheelNotSaid')) return t('plan.ifWheel', after)
    if (v.verdict === 'skip' || !v.warnings.includes('mixedBuildings')) return advice
    return t(propertyType === 'land' ? 'plan.ifUse' : 'plan.ifCondition', after)
  }
}

/** How sure we are, always with the number it depends on. */
export function useSureness() {
  const { t } = useI18n()
  return (confidence: Confidence, n: number) => t(`sure.${confidence === 'none' ? 'low' : confidence}`, { n })
}

const mixedKey = (propertyType: string | null) =>
  propertyType === 'land' ? 'warning.mixed.land' : propertyType === 'commercial' || propertyType === 'hotel' ? 'warning.mixed.shop' : 'warning.mixed.home'

export function useWarningText() {
  const { t } = useI18n()
  return (code: WarningCode, attributes: ListingAttributes) => {
    const missing = code === 'detailNotSaid' ? notSaid(attributes) : []
    if (missing.length > 0) return t('warning.notSaid', { details: missing.map((x) => t(x)).join(', ') })
    return t(code === 'mixedBuildings' ? mixedKey(attributes.propertyType) : `warning.${code}`)
  }
}

/** Doubts and facts that a buyer must know. "Costs not set" is said next to the amount it changes. */
export function Warnings({ warnings, attributes }: { warnings: WarningCode[]; attributes: ListingAttributes }) {
  const text = useWarningText()
  const shown = warnings.filter((w) => w !== 'costsNotSet')
  if (shown.length === 0) return null
  return (
    <ul className="flex flex-wrap gap-x-4 gap-y-0.5 text-sm">
      {shown.map((w) => (
        <li key={w} className={`flex items-start gap-1.5 ${w === 'suspiciousPrice' ? 'font-medium text-bad' : 'text-warn'}`}>
          <Icon name="warning" className="mt-0.5 size-4" />
          {text(w, attributes)}
        </li>
      ))}
    </ul>
  )
}

export function Reasons({ reasons }: { reasons: Reason[] }) {
  const { t, f } = useI18n()
  if (reasons.length === 0) return null
  return (
    <ul className="space-y-0.5 text-sm">
      {reasons.map((r) => (
        <li key={`${r.signal}-${r.text}`} className="flex gap-2">
          <Icon name="check" className="mt-0.5 size-4 text-good" />
          {describeReason(r, t, f)}
        </li>
      ))}
    </ul>
  )
}

// ---- how fresh ----

const STOPPED = new Set(['blocked', 'off'])
export const isStopped = (site: CategorySiteDto) => STOPPED.has(site.health)
/** The app can read something new for this place. */
export const canRead = (sites: CategorySiteDto[]) => sites.some((s) => !isStopped(s) && s.categoryKnown)
/** Nothing new can come in, because a site refused. */
export const isRefused = ({ sites }: CategoryNodeDto) => sites.some((s) => s.health === 'blocked') && !canRead(sites)

/** Sites whose open page the user can save with the extension. The app reads gancxadebebi.ge by itself. */
export const SAVE_SITES = ['ssge', 'myhome', 'myauto', 'autopapa', 'mymarket', 'myparts']

/** What works when a site does not let the app read it. Nothing when none of these sites can be saved. */
export function SaveLink({ sources, button = false }: { sources: string[]; button?: boolean }) {
  const { t } = useI18n()
  if (!sources.some((code) => SAVE_SITES.includes(code))) return null
  return button ? (
    <ButtonLink to="/save-page">{t('save.link')}</ButtonLink>
  ) : (
    <Link to="/save-page" className={linkClass}>
      {t('save.link')}
    </Link>
  )
}

/** How much is there, or why nothing is. */
export function useCount() {
  const { t, f } = useI18n()
  const domain = useDomain()
  return (node: CategoryNodeDto) => {
    if (node.listingCount > 0) return t('count.listings', { n: node.listingCount, count: f.num(node.listingCount) })
    const wider = canRead(node.sites) ? undefined : domain.node(node.sites.find((s) => !isStopped(s) && s.widerCode)?.widerCode ?? null)
    if (wider && wider.listingCount > 0) return t('tiles.wider', { wider: wider.label, n: wider.listingCount, count: f.num(wider.listingCount) })
    return t(isRefused(node) ? 'tiles.stopped' : 'tiles.nothingRead')
  }
}

/** One quiet line per list: which sites, when they were read last, and which have stopped us. */
export function Freshness({ sites }: { sites: CategorySiteDto[] }) {
  const { t, f } = useI18n()
  const { sourceName, nodeLabel } = useDomain()
  if (sites.length === 0) return null
  return (
    <p className="flex flex-wrap gap-x-3 text-sm text-muted">
      {sites.map((site) => (
        <span key={site.sourceCode}>
          {site.lastReadAt ? t('fresh.read', { site: sourceName(site.sourceCode), when: f.relative(site.lastReadAt) }) : t('fresh.never', { site: sourceName(site.sourceCode) })}
          {isStopped(site) && ` ${t(site.health === 'off' ? 'fresh.off' : 'fresh.stopped')}`}
          {site.savedAt && ` ${t('fresh.saved', { when: f.relative(site.savedAt) })}`}
          {!isStopped(site) && !site.categoryKnown && ` ${site.widerCode ? t('fresh.wider', { wider: nodeLabel(site.widerCode) }) : t('fresh.unknown')}`}
        </span>
      ))}
      <SaveLink sources={sites.filter(isStopped).map((s) => s.sourceCode)} />
    </p>
  )
}

// ---- offers ----

/** Short facts with space between them. */
export function Meta({ items }: { items: (ReactNode | null | false)[] }) {
  return (
    <p className="flex flex-wrap gap-x-3.5 gap-y-0.5 text-sm text-muted">
      {items.filter(Boolean).map((item, i) => (
        // eslint-disable-next-line react/no-array-index-key
        <span key={i}>{item}</span>
      ))}
    </p>
  )
}

// ---- the age of a price, and its change ----

/** After so many days a price turns grey and counts for nothing (DESIGN.md, Age stamp). */
const OLD_AFTER_DAYS = 7

export const isOldPrice = (day: string) => daysSince(day) > OLD_AFTER_DAYS

/** "today", "yesterday", "5 days ago"; with the time where the app read the price itself: "3 minutes ago", "today at 01:12". */
export function useAgeWords() {
  const { t, f } = useI18n()
  const seen = (day: string) => {
    const days = daysSince(day)
    return days <= 0 ? t('shop.today') : days === 1 ? t('shop.yesterday') : t('shop.daysAgo', { n: days })
  }
  const age = (day: string, at: string | null, now = Date.now()) => {
    if (at !== null && daysSince(day) <= 0) {
      const time = Date.parse(at)
      const minutes = Math.floor((now - time) / 60_000)
      if (minutes < 1) return t('shop.justNow')
      if (minutes < 60) return t('shop.minutesAgo', { n: minutes })
      return t('shop.todayAt', { time: f.time(time) })
    }
    return seen(day)
  }
  return { seen, age }
}

/**
 * Where a price stands in time: "seen today at 01:12", "seen 5 days ago", or with `on` "seen on 8 Dec". Every price carries one. After 7 days it
 * is muted; with `oldNote` it also says that the price counts for nothing.
 */
export function Age({ day, at = null, on = false, oldNote = false, icon = true }: { day: string; at?: string | null; on?: boolean; oldNote?: boolean; icon?: boolean }) {
  const { t, f } = useI18n()
  const { age } = useAgeWords()
  const old = isOldPrice(day)
  return (
    <span className="inline-flex flex-wrap items-center gap-x-1 text-muted">
      {icon && <Icon name="clock" className="size-3.5" />}
      <span>{on ? t('age.on', { day: f.dayShort(day) }) : t('shop.seen', { when: age(day, at) })}</span>
      {old && oldNote && (
        <>
          <span aria-hidden="true">·</span>
          <span>{t('age.old')}</span>
        </>
      )}
    </span>
  )
}

/**
 * A change of a price: "▼ 12 ₾ (−8%)". The arrow wears the direction colour (down blue, up orange: never good or bad), the numbers stay ink, and a
 * screen reader hears "down 12 lari, 8 percent". `since` is its base: "since 1 Dec".
 */
export function Change({ gel, pct, since }: { gel: number; pct: number | null; since?: string }) {
  const { t, f } = useI18n()
  if (gel === 0) return <span className="text-sm">{[t('change.none'), since].filter(Boolean).join(' ')}</span>
  const down = gel < 0
  const amount = f.price(Math.abs(gel))
  // "since 1 Dec" is not split over two lines.
  const shown = [`${amount}${pct === null ? '' : ` (${f.changePct(pct)})`}`, since?.replaceAll(' ', ' ')].filter(Boolean).join(' ')
  const said = [t(down ? 'change.down' : 'change.up', { amount: amount.replace(/\s₾$/u, '') }), pct === null ? null : t('change.pct', { pct: f.num(Math.abs(pct), Math.abs(pct) < 1 ? 1 : 0) }), since]
    .filter(Boolean)
    .join(', ')
  return (
    // It may wrap in a narrow tile: the amount keeps its sign with a no-break space.
    <span className="text-sm">
      <span aria-hidden="true" className={down ? 'text-down' : 'text-up'}>
        {down ? '▼' : '▲'}
      </span>{' '}
      <span aria-hidden="true" className="tabular-nums">
        {shown}
      </span>
      <span className="sr-only">{said}</span>
    </span>
  )
}

/** Helps to find the ad on its site. */
export function SiteTitle({ listing, name }: { listing: ListingSummaryDto; name: string }) {
  const { t } = useI18n()
  const title = siteTitle(listing, name)
  return title && <p className="line-clamp-2 text-sm break-words text-muted">{t('listing.siteTitle', { title })}</p>
}

/** The price in GEL first, the seller's own currency below it. */
export function ListingPrice({ listing }: { listing: ListingSummaryDto }) {
  const { t, f } = useI18n()
  const { price, currency, priceGel } = listing
  if (price === null || currency === null) return <p className="text-muted">{t('listing.noPrice')}</p>
  return (
    <div className="whitespace-nowrap">
      <p className="text-lg leading-snug font-semibold">{priceGel === null ? f.money(price, currency) : f.gel(priceGel)}</p>
      {currency !== 'GEL' && priceGel !== null && <p className="text-sm text-muted">{f.money(price, currency)}</p>}
      {listing.pricePerM2Gel !== null && <p className="text-sm text-muted">{t('listing.perM2', { price: f.gel(listing.pricePerM2Gel) })}</p>}
    </div>
  )
}

const DAY = 86_400_000
export const seenLongAgo = (lastSeen: string) => Date.now() - new Date(lastSeen).getTime() > 3 * DAY

/** What to do at this price, only with amounts the server sent. */
function Advice({ valuation: v, propertyType }: { valuation: ValuationDto; propertyType: string | null }) {
  const { t, f } = useI18n()
  const advice = useAdvice()(v, propertyType)
  return (
    <>
      {advice && <p className="text-sm">{advice}</p>}
      {v.verdict === 'buy' && v.netProfitGel !== null && <p className="text-sm text-muted">{t('plan.stays', { amount: f.gel(v.netProfitGel) })}</p>}
      {v.verdict === 'buy' && v.netProfitGel === null && v.roomGel !== null && <p className="text-sm text-muted">{t('plan.room', { amount: f.gel(v.roomGel) })}</p>}
    </>
  )
}

/** One listing in any list: the answer first, then what it is, where its price stands, and what to do. */
export function Offer({
  listing,
  said,
  onOpen,
  children,
}: {
  listing: ListingSummaryDto
  /** A reason that already stands above the list. */
  said?: NotEnoughReason | null
  /** Called when the customer opens the listing here or on its site. */
  onOpen?: () => void
  children?: ReactNode
}) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const { valuation: v, attributes } = listing
  const position = domain.position(v)
  const name = domain.listingName(listing)
  const nameId = useId()
  const oldSight = listing.status === 'active' && seenLongAgo(listing.lastSeen)
  return (
    <div className="grid grid-cols-[minmax(0,1fr)_auto] gap-x-5 gap-y-2 px-4 py-4 sm:px-5 lg:grid-cols-[minmax(0,1fr)_19rem_8.5rem]">
      <div className="min-w-0 space-y-0.5">
        <VerdictTag verdict={v?.verdict ?? null} valuation={v} askingGel={listing.priceGel} />
        <h3 id={nameId} className="leading-snug font-semibold break-words">
          {/* A result that is not stored has no page here. */}
          {listing.id === 0 ? (
            name
          ) : (
            <Link to={`/listings/${listing.id}`} onClick={onOpen} className="hover:text-link">
              {name}
            </Link>
          )}
        </h3>
        <Meta
          items={[
            ...domain.facts(listing),
            listing.category === 'real_estate' && attributes.district ? null : listing.city && f.place(listing.city),
            listing.sellerType !== 'unknown' && t(`seller.${listing.sellerType}`),
          ]}
        />
        <SiteTitle listing={listing} name={name} />
      </div>
      <div className="text-right lg:order-1">
        <ListingPrice listing={listing} />
      </div>
      <div className="col-span-2 min-w-0 space-y-1 lg:col-span-1">
        {position && <p className="text-sm font-medium">{position}</p>}
        {v && position && <PriceScale values={{ low: v.marketLowGel, high: v.marketHighGel, asking: listing.priceGel, max: v.maxBuyGel }} />}
        {v && <Advice valuation={v} propertyType={attributes.propertyType} />}
        {v && (v.verdict === 'notEnoughData' || (v.verdict === 'notValued' && v.notEnoughReason !== null && v.notEnoughReason !== said)) && (
          <p className="text-sm text-muted">{domain.whyNot(v.notEnoughReason, v.comparables, attributes)}</p>
        )}
      </div>
      <div className="col-span-full space-y-1.5 lg:order-2">
        {v && <Warnings warnings={v.warnings} attributes={attributes} />}
        <Meta
          items={[
            listing.id !== 0 && (
              <Link key="why" to={`/listings/${listing.id}`} onClick={onOpen} aria-describedby={nameId} className={`font-medium ${linkClass}`}>
                {t('listing.why')}
              </Link>
            ),
            <ExternalLink key="site" href={listing.url} onClick={onOpen}>
              {t('listing.openOn', { site: domain.sourceName(listing.sourceCode) })}
            </ExternalLink>,
            listing.copies > 1 && t('listing.copies', { n: listing.copies }),
            listing.sitePostedDate ? t('listing.onlineSince', { date: f.date(listing.sitePostedDate) }) : t('listing.firstSeen', { when: f.relative(listing.firstSeen) }),
            (listing.savedAt || oldSight) && (
              <span key="seen" className={oldSight ? 'text-warn' : ''}>
                {listing.savedAt ? t('listing.saved', { when: f.dateTime(listing.savedAt) }) : listing.staleSince ? t('listing.stale', { day: f.dayMonth(listing.staleSince), site: domain.sourceName(listing.sourceCode) }) : t('listing.lastSeen', { date: f.date(listing.lastSeen) })}
              </span>
            ),
            listing.promoted && t('listing.promoted'),
            listing.status === 'removed' && <Tag key="removed">{t('listing.removed')}</Tag>,
          ]}
        />
        {children}
      </div>
    </div>
  )
}

/** The legend, only where a scale is drawn. */
export const ScaleNote = ({ listings }: { listings: ListingSummaryDto[] }) => (listings.some((x) => x.valuation?.belowMarketPct != null) ? <ScaleLegend /> : null)

export function Offers({ listings, legend = true, said }: { listings: ListingSummaryDto[]; legend?: boolean; said?: NotEnoughReason | null }) {
  const domain = useDomain()
  // One sentence for all of them instead of the same one in every row.
  const common = said !== 'notAlike' && listings.filter((x) => x.valuation?.notEnoughReason === 'notAlike').length > 1
  return (
    <>
      {common && <p className="mb-3 max-w-[70ch] text-sm text-muted">{domain.whyNot('notAlike', 0)}</p>}
      {legend && <ScaleNote listings={listings} />}
      <RowList>
        {listings.map((listing) => (
          <li key={listing.id || listing.url}>
            <Offer listing={listing} said={common ? 'notAlike' : said} />
          </li>
        ))}
      </RowList>
    </>
  )
}

// ---- kinds with their own price ----

/** "17,000–21,000 ₾", per m² for property. Null when there is no normal price. */
export function useGroupPrice() {
  const { t, f } = useI18n()
  return ({ latest }: MarketGroupDto) => {
    if (latest?.medianGel == null) return null
    if (latest.medianPerM2Gel !== null)
      return t('listing.perM2', { price: latest.p25PerM2Gel !== null && latest.p75PerM2Gel !== null ? f.gelRange(latest.p25PerM2Gel, latest.p75PerM2Gel) : f.gel(latest.medianPerM2Gel) })
    return latest.p25Gel !== null && latest.p75Gel !== null ? f.gelRange(latest.p25Gel, latest.p75Gel) : f.gel(latest.medianGel)
  }
}

/** Years, sizes and versions inside a choice. Each has its own price, or a reason why it has none. */
export function Kinds({ groups }: { groups: MarketGroupDto[] }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const price = useGroupPrice()
  return (
    <RowList>
      {groups.map((group) => {
        const name = domain.groupName(group.name)
        return (
          <li key={group.id || group.name} className="grid gap-x-6 gap-y-1 px-4 py-3 sm:grid-cols-[minmax(0,1fr)_16rem] sm:px-5">
            <div className="min-w-0">
              <p className="font-medium break-words">
                {group.id === 0 ? (
                  name
                ) : (
                  <Link to={`/market/${group.id}`} className="hover:text-link">
                    {name}
                  </Link>
                )}
              </p>
              <p className="text-sm text-muted">
                {t('count.listings', { n: group.listingCount, count: f.num(group.listingCount) })}
                {group.id !== 0 && (
                  <>
                    {' '}
                    <Link to={`/listings?groupId=${group.id}`} className={linkClass}>
                      {t('kinds.show')}
                      <span className="sr-only">: {name}</span>
                    </Link>
                  </>
                )}
              </p>
            </div>
            <div className="text-sm sm:text-right">
              <p className={price(group) ? 'font-semibold' : 'text-muted'}>{price(group) ?? domain.whyNot(group.notEnoughReason, group.comparables)}</p>
              {price(group) && group.latest?.confidence === 'low' && <p className="text-muted">{t('sure.lowShort')}</p>}
            </div>
          </li>
        )
      })}
    </RowList>
  )
}

export const sizeKey = (size: ItemSize) => `size.${size}` as const

/** Which sentence about the condition fits this place. */
export const propertyTypeOf = (nodeCode: string | null) => (nodeCode && PROPERTY_TYPE[nodeCode]) || null

// ---- paging and tables ----

export function Pager({ page, pageSize, total, onPage }: { page: number; pageSize: number; total: number; onPage: (page: number) => void }) {
  const { t, f } = useI18n()
  const last = Math.max(1, Math.ceil(total / pageSize))
  if (last === 1) return null
  const button = 'min-h-9 rounded-full bg-surface px-4 text-sm font-medium shadow-card disabled:opacity-40 max-lg:min-h-11'
  return (
    <nav aria-label={t('pager.label')} className="mt-5 flex items-center justify-center gap-4">
      <button type="button" className={button} disabled={page <= 1} onClick={() => onPage(page - 1)}>
        {t('pager.previous')}
      </button>
      <span className="text-sm text-muted">{t('pager.page', { page: f.num(page), last: f.num(last) })}</span>
      <button type="button" className={button} disabled={page >= last} onClick={() => onPage(page + 1)}>
        {t('pager.next')}
      </button>
    </nav>
  )
}

/** A compact table on a surface; scrolls sideways on narrow screens instead of breaking the page. */
/** "stack": below the sm breakpoint each row is a card of "label: value" lines, so that a wide table needs no sideways scroll on a phone. */
/** "cue": a shadow at each edge where more columns are, for a table on a surface (DESIGN.md: never a cut without a cue). */
export function Table({
  caption,
  head,
  rows,
  stack = false,
  cue = false,
}: {
  caption: string
  head: string[]
  rows: { key: string; cells: ReactNode[] }[]
  stack?: boolean
  cue?: boolean
}) {
  const cellClass = stack
    ? 'px-4 py-2.5 align-top whitespace-nowrap tabular-nums sm:px-5 max-sm:flex max-sm:gap-3 max-sm:py-1 max-sm:whitespace-normal max-sm:before:w-28 max-sm:before:shrink-0 max-sm:before:text-muted max-sm:before:content-[attr(data-label)]'
    : 'px-4 py-2.5 align-top whitespace-nowrap tabular-nums sm:px-5'
  return (
    // Focusable, so that the keyboard can scroll it too. Relative: text only for screen readers (sr-only) is placed in it, else it widens the whole page.
    // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex
    <div role="region" aria-label={caption} tabIndex={0} className={cue ? 'scroll-cue relative overflow-x-auto' : 'relative overflow-x-auto'}>
      <table className={stack ? 'w-full text-left text-sm max-sm:block' : 'w-full text-left text-sm'}>
        <caption className="sr-only">{caption}</caption>
        <thead className={stack ? 'max-sm:hidden' : undefined}>
          <tr className="text-muted">
            {head.map((h) => (
              <th key={h} scope="col" className="px-4 py-2.5 font-medium whitespace-nowrap sm:px-5">
                {h}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className={stack ? 'divide-y divide-line border-t border-line max-sm:block' : 'divide-y divide-line border-t border-line'}>
          {rows.map((row) => (
            <tr key={row.key} className={stack ? 'max-sm:block max-sm:py-2' : undefined}>
              {row.cells.map((cell, i) => (
                <td key={head[i]} data-label={stack ? head[i] : undefined} className={cellClass}>
                  <Fragment>{cell}</Fragment>
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
