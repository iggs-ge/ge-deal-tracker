import { Fragment, useId, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useCatalog, useCategories, useSources } from '../api/hooks'
import type {
  CategoryNodeDto,
  CategorySiteDto,
  Confidence,
  ItemSize,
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
import { groupName, listingName, shortFacts } from '../lib/listing'
import { fullName, PROPERTY_TYPE, queryName } from '../lib/products'
import { describeReason } from '../lib/rules'
import { Icon } from './icons'
import { PriceScale, ScaleLegend } from './price'
import { ExternalLink, linkClass, RowList, Tag, type Tone } from './ui'

/** Names and sentences that need the catalog, the category tree or the sites. */
export function useDomain() {
  const { lang, t, f, label } = useI18n()
  const catalog = useCatalog().data
  const sources = useSources().data
  const nodes = useCategories().data?.nodes

  const category = (code: string) => catalog?.categories.find((c) => c.code === code)
  const node = (code: string | null) => nodes?.find((n) => n.code === code)
  const sourceName = (code: string) => sources?.find((s) => s.code === code)?.name ?? code
  const nameArgs = (query: ProductQuery, place: CategoryNodeDto) => [query, place, category(place.category), t, f, label] as const

  return {
    category,
    categories: catalog?.categories ?? [],
    categoryLabel: (code: string) => {
      const known = category(code)
      return known ? label(known) : code
    },
    nodes: nodes ?? [],
    node,
    children: (code: string | null) => (nodes ?? []).filter((n) => n.parentCode === code),
    nodeLabel: (code: string) => {
      const known = node(code)
      return known ? label(known) : code
    },
    queryName: (query: ProductQuery, place: CategoryNodeDto) => queryName(...nameArgs(query, place)),
    /** The name of a kind of product in the current language. The server's name is the fallback. */
    productName(query: ProductQuery, fallback: string) {
      const place = node(query.categoryCode)
      return place ? queryName(...nameArgs(query, place)).name : fallback
    },
    fullName: (query: ProductQuery, place: CategoryNodeDto) => fullName(...nameArgs(query, place)),
    groupName: (name: string, categoryCode: string) => groupName(name, category(categoryCode), lang, t, f),
    sourceName,
    /** Why a site is not read for a place, although it answers. */
    unknownAt: (site: CategorySiteDto) => {
      const wider = node(site.widerCode)
      return wider ? t('cover.wider', { site: sourceName(site.sourceCode), wider: label(wider) }) : t('cover.unknown', { site: sourceName(site.sourceCode) })
    },
    /** "ss.ge, myhome.ge" */
    siteNames: (codes: string[]) => codes.map(sourceName).join(', '),
    listingName: (listing: ListingSummaryDto) => listingName(listing, category(listing.category), t, f, label),
    facts: (listing: ListingSummaryDto) => shortFacts(listing, category(listing.category), t, f, label),
    resale: (resale: ResaleTimeDto) => (resale.state === 'ok' && resale.days !== null ? t('resale.days', { n: Math.round(resale.days) }) : t('resale.unknown')),
    trend: (trend: TrendDto) => (trend.state === 'ok' && trend.pct !== null ? t('trend.pct', { pct: f.signedPct(trend.pct) }) : t('trend.unknown')),
    /** Where the price stands among similar ones. Null without a normal price. */
    position(v: ValuationDto | null) {
      if (!v || v.belowMarketPct === null) return null
      const below = Math.round(v.belowMarketPct)
      return t(below >= 1 ? 'position.below' : below <= -1 ? 'position.above' : 'position.same', { pct: f.pct(Math.abs(below)), n: v.comparables })
    },
    /** Why something has no normal price. */
    whyNot: (reason: NotEnoughReason | null, n: number) => (reason === 'tooFew' || reason === null ? t('whyNot.tooFew', { n }) : t(`whyNot.${reason}`)),
  }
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
 * How much to pay, only with amounts the server sent. Where the condition is not known, the amount is true only for the same condition,
 * so both are one sentence. Null without an amount.
 */
export function useAdvice() {
  const { t, f } = useI18n()
  return (v: ValuationDto, propertyType: string | null) => {
    if (v.maxBuyGel === null) return null
    const max = f.gel(v.maxBuyGel)
    if (v.verdict === 'skip') return t('plan.toResell', { max })
    const advice = v.firstOfferGel === null ? t('plan.payAtMost', { max }) : t('plan.offerAndMax', { offer: f.gel(v.firstOfferGel), max })
    if (!v.warnings.includes('mixedBuildings')) return advice
    return t(propertyType === 'land' ? 'plan.ifUse' : 'plan.ifCondition', { advice: advice[0].toLowerCase() + advice.slice(1) })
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
  return (code: WarningCode, propertyType: string | null) => t(code === 'mixedBuildings' ? mixedKey(propertyType) : `warning.${code}`)
}

/** Doubts and facts that a buyer must know. "Costs not set" is said next to the amount it changes. */
export function Warnings({ warnings, propertyType }: { warnings: WarningCode[]; propertyType: string | null }) {
  const text = useWarningText()
  const shown = warnings.filter((w) => w !== 'costsNotSet')
  if (shown.length === 0) return null
  return (
    <ul className="flex flex-wrap gap-x-4 gap-y-0.5 text-sm">
      {shown.map((w) => (
        <li key={w} className={`flex items-start gap-1.5 ${w === 'suspiciousPrice' ? 'font-medium text-bad' : 'text-warn'}`}>
          <Icon name="warning" className="mt-0.5 size-4" />
          {text(w, propertyType)}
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

/** How much is there, or why nothing is. */
export function useCount() {
  const { t, f } = useI18n()
  return (node: CategoryNodeDto) =>
    node.listingCount > 0 ? t('count.listings', { n: node.listingCount, count: f.num(node.listingCount) }) : t(isRefused(node) ? 'tiles.stopped' : 'tiles.nothingRead')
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
          {!isStopped(site) && !site.categoryKnown && ` ${site.widerCode ? t('fresh.wider', { wider: nodeLabel(site.widerCode) }) : t('fresh.unknown')}`}
        </span>
      ))}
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
      </div>
      <div className="text-right lg:order-1">
        <ListingPrice listing={listing} />
      </div>
      <div className="col-span-2 min-w-0 space-y-1 lg:col-span-1">
        {position && <p className="text-sm font-medium">{position}</p>}
        {v && position && <PriceScale values={{ low: v.marketLowGel, high: v.marketHighGel, asking: listing.priceGel, max: v.maxBuyGel }} />}
        {v && <Advice valuation={v} propertyType={attributes.propertyType} />}
        {v && (v.verdict === 'notEnoughData' || (v.verdict === 'notValued' && v.notEnoughReason !== null && v.notEnoughReason !== said)) && (
          <p className="text-sm text-muted">{domain.whyNot(v.notEnoughReason, v.comparables)}</p>
        )}
      </div>
      <div className="col-span-full space-y-1.5 lg:order-2">
        {v && <Warnings warnings={v.warnings} propertyType={attributes.propertyType} />}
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
            oldSight && (
              <span key="seen" className="text-warn">
                {t('listing.lastSeen', { date: f.date(listing.lastSeen) })}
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
        const name = domain.groupName(group.name, group.category)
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
            <p className={`text-sm sm:text-right ${price(group) ? 'font-semibold' : 'text-muted'}`}>{price(group) ?? domain.whyNot(group.notEnoughReason, group.listingCount)}</p>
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
  const button = 'min-h-9 rounded-full bg-surface px-4 text-sm font-medium shadow-card disabled:opacity-40'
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
export function Table({ caption, head, rows }: { caption: string; head: string[]; rows: { key: string; cells: ReactNode[] }[] }) {
  return (
    // Focusable, so that the keyboard can scroll it too.
    // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex
    <div role="region" aria-label={caption} tabIndex={0} className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr className="text-muted">
            {head.map((h) => (
              <th key={h} scope="col" className="px-4 py-2.5 font-medium whitespace-nowrap sm:px-5">
                {h}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-line border-t border-line">
          {rows.map((row) => (
            <tr key={row.key}>
              {row.cells.map((cell, i) => (
                <td key={head[i]} className="px-4 py-2.5 align-top whitespace-nowrap tabular-nums sm:px-5">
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
