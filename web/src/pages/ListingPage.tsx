import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { api } from '../api/client'
import { useListing } from '../api/hooks'
import type { BuyPlanDto, CostItem, ListingDetailDto, PlanInputDto } from '../api/types'
import { WhereToSellIt } from '../components/Channels'
import { CostsDialog } from '../components/CostsDialog'
import { Meta, needsMorePages, Offers, SaveMore, Table, useDomain } from '../components/domain'
import { Checklist, Evidence } from '../components/Evidence'
import { FlipDialog, flipFromListing, useBuyingCosts } from '../components/FlipDialog'
import { Segmented } from '../components/forms'
import { LazyChart } from '../components/LazyChart'
import { PlanCard } from '../components/PlanCard'
import { SimilarTable } from '../components/SimilarTable'
import { BackLink, Button, ButtonLink, Card, ExternalLink, linkClass, Loaded, Notice, Page, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { attributeFacts, priceSeries } from '../lib/listing'
import { productPath } from '../lib/products'

export function ListingPage() {
  const { id = '' } = useParams()
  const listing = useListing(id)
  return <Loaded query={listing}>{(data) => <ListingDetail key={data.listing.id} data={data} />}</Loaded>
}

function ListingDetail({ data }: { data: ListingDetailDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const [dialog, setDialog] = useState<'buy' | 'costs' | null>(null)
  // Costs for this one only are not stored, so they live as long as the page.
  const [own, setOwn] = useState<{ costs: CostItem[]; plan: BuyPlanDto } | null>(null)
  const { listing } = data
  const plan = own?.plan ?? data.buyPlan
  const { propertyType } = listing.attributes
  const node = domain.node(listing.categoryCode)
  const name = domain.listingName(listing)
  const paid = useBuyingCosts(listing.category, own?.costs, { ...listing, propertyType })

  return (
    <>
      {node && !node.mixed && <BackLink to={productPath({ categoryCode: node.code, filters: {} })}>{domain.nodeLabel(node.code)}</BackLink>}
      <Page
        title={name}
        lead={
          <Meta
            items={[
              ...domain.facts(listing),
              listing.city && f.place(listing.city),
              listing.sellerType !== 'unknown' && t(`seller.${listing.sellerType}`),
              listing.sitePostedDate ? t('listing.onlineSince', { date: f.date(listing.sitePostedDate) }) : t('listing.firstSeen', { when: f.relative(listing.firstSeen) }),
              listing.copies > 1 && t('listing.copies', { n: listing.copies }),
              listing.promoted && t('listing.promoted'),
            ]}
          />
        }
        actions={
          <>
            <ExternalLink href={listing.url} button>
              {t('listing.openOn', { site: domain.sourceName(listing.sourceCode) })}
            </ExternalLink>
            {data.flipId === null ? (
              <Button onClick={() => setDialog('buy')}>{t('listing.bought')}</Button>
            ) : (
              <ButtonLink to="/resell/purchases">{t('listing.youBought')}</ButtonLink>
            )}
          </>
        }
      >
        {listing.staleSince && listing.status === 'active' && (
          <Notice tone="warn">{t('listing.stale', { day: f.dayMonth(listing.staleSince), site: domain.sourceName(listing.sourceCode) })} {t('listing.staleText')}</Notice>
        )}
        {listing.status === 'removed' && (
          <Notice title={t('listing.removed')}>{data.removedAt ? t('listing.removedSince', { date: f.date(data.removedAt) }) : t('listing.removedText')}</Notice>
        )}

        <PlanCard plan={plan} attributes={listing.attributes} asked={listing} ownCosts={own ? 'page' : null} onCosts={() => setDialog('costs')}>
          {needsMorePages(listing) && <SaveMore />}
        </PlanCard>

        {data.comparables.length > 0 && (
          <Section
            title={t('similar.title')}
            hint={t('similar.hint')}
            actions={
              listing.groupId !== null && (
                <Link to={`/market/${listing.groupId}`} className={`text-sm ${linkClass}`}>
                  {t('similar.history')}
                </Link>
              )
            }
          >
            <SimilarTable listings={data.comparables} />
          </Section>
        )}

        <WhereToSellIt plan={plan} />

        <Evidence evidence={data.evidence} />
        {(propertyType === 'land' || propertyType === 'house' || propertyType === 'cottage') && <Potential data={data} />}
        <Checklist items={data.checklist} path={`/listings/${listing.id}/checklist`} />

        <PriceHistory data={data} />
        <Facts data={data} />

        {data.duplicates.length > 0 && (
          <Section title={t('listing.duplicates')} hint={t('listing.duplicatesHint')}>
            <Offers legend={false} listings={data.duplicates} />
          </Section>
        )}
      </Page>

      {dialog === 'buy' && paid && <FlipDialog initial={{ ...flipFromListing(listing, name, domain.sourceName(listing.sourceCode)), actualCosts: paid }} onClose={() => setDialog(null)} />}
      {dialog === 'costs' && (
        <CostsDialog
          category={listing.category}
          propertyType={propertyType}
          areaM2={listing.areaM2}
          current={own?.costs ?? null}
          untilLeave
          onlyThis={async (costs) => setOwn({ costs, plan: await api.post<BuyPlanDto>(`/listings/${listing.id}/plan`, { costs } satisfies PlanInputDto) })}
          forAll={() => setOwn(null)}
          onClose={() => setDialog(null)}
        />
      )}
    </>
  )
}

/** What speaks for land or a house later, from facts the app has. No forecast. */
function Potential({ data }: { data: ListingDetailDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const { listing, market, buyPlan, evidence, checklist } = data
  const index = evidence.find((x) => x.code === 'tbilisiPriceIndex' && x.state === 'found')
  const use = checklist.find((x) => x.code === 'use')?.result
  const facts = [
    listing.areaM2 !== null && t('potential.area', { area: f.area(listing.areaM2) }),
    listing.pricePerM2Gel !== null &&
      (market?.p25PerM2Gel != null && market.p75PerM2Gel !== null
        ? t('potential.perM2Compared', { price: f.gel(listing.pricePerM2Gel), range: f.gelRange(market.p25PerM2Gel, market.p75PerM2Gel) })
        : t('potential.perM2', { price: f.gel(listing.pricePerM2Gel) })),
    buyPlan.trend.state === 'ok' && buyPlan.trend.pct !== null && t('potential.trend', { trend: domain.trend(buyPlan.trend) }),
    index?.values.changeYearPct !== undefined && t('potential.index', { pct: f.signedPct(Number(index.values.changeYearPct)) }),
    listing.attributes.propertyType === 'land' && t(use === 'ok' ? 'potential.useOk' : use === 'problem' ? 'potential.useProblem' : 'potential.useUnknown'),
  ].filter((x) => x !== false)
  if (facts.length === 0) return null
  return (
    <Section title={t('potential.title')} hint={t('potential.hint')}>
      <Card>
        <ul className="list-disc space-y-1.5 pl-5">
          {facts.map((fact) => (
            <li key={fact}>{fact}</li>
          ))}
        </ul>
      </Card>
    </Section>
  )
}

function PriceHistory({ data }: { data: ListingDetailDto }) {
  const { t, f } = useI18n()
  const { listing, snapshots, market } = data
  const [currency, setCurrency] = useState<'GEL' | 'USD'>(listing.currency === 'USD' ? 'USD' : 'GEL')
  const end = data.removedAt ?? listing.lastSeen
  const prices = priceSeries(snapshots, end, currency)
  const views = snapshots.filter((s) => s.views !== null).map((s) => ({ time: new Date(s.seenAt).getTime(), value: s.views }))
  const money = (value: number) => f.money(value, currency)
  // For real estate the typical price of its kind is a total for other sizes, so the listing's own normal price is the right line.
  const marketGel = listing.valuation?.marketPriceGel ?? null
  const usdRate = market?.medianGel && market.medianUsd ? market.medianGel / market.medianUsd : null
  const reference = marketGel === null ? null : currency === 'GEL' ? marketGel : usdRate && marketGel / usdRate

  return (
    <Section
      title={t('history.title')}
      hint={t('history.hint', { date: f.date(listing.firstSeen) })}
      actions={
        <Segmented
          label={t('filter.currency')}
          value={currency}
          onChange={setCurrency}
          options={[
            { value: 'GEL', label: '₾ GEL' },
            { value: 'USD', label: '$ USD' },
          ]}
        />
      }
    >
      <div className="grid gap-5">
        <Card>
          <LazyChart
            title={t('history.price', { currency })}
            points={prices.map((p) => ({ time: p.time, value: p.price }))}
            format={money}
            valueLabel={t('plan.asking')}
            stepped
            reference={reference ? { value: reference, label: t('history.normalToday') } : undefined}
            single={(p) => t('history.single', { price: money(p.value), date: f.dateTime(p.time) })}
          />
        </Card>
        {views.length > 1 && (
          <Card>
            <h3 className="mb-3 font-semibold">{t('history.views')}</h3>
            <LazyChart
              title={t('history.views')}
              points={views}
              format={(n) => f.num(n)}
              valueLabel={t('history.viewsLabel')}
              single={(p) => t('history.singleViews', { n: p.value, count: f.num(p.value), date: f.dateTime(p.time) })}
            />
          </Card>
        )}
      </div>
    </Section>
  )
}

function Facts({ data }: { data: ListingDetailDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const { listing, siteEstimate, versions } = data
  const site = domain.sourceName(listing.sourceCode)
  const facts: [string, ReactNode][] = [[t('facts.originalTitle'), listing.title]]
  if (listing.categoryCode) facts.push([t('common.category'), domain.nodeLabel(listing.categoryCode)])
  facts.push(...attributeFacts(listing.attributes, domain.category(listing.category), t, f).map((x): [string, ReactNode] => [x.label, x.value]))
  if (listing.areaM2 !== null) facts.push([t('facts.area'), f.area(listing.areaM2)])
  if (listing.pricePerM2Gel !== null) facts.push([t('facts.perM2'), f.gel(listing.pricePerM2Gel)])
  if (data.vin) facts.push(['VIN', <span key="vin" className="break-all">{data.vin}</span>])
  if (siteEstimate && siteEstimate.minGel !== null && siteEstimate.maxGel !== null) {
    facts.push([t('facts.siteEstimate', { site }), f.gelRange(siteEstimate.minGel, siteEstimate.maxGel)])
  } else if (siteEstimate?.estimateGel != null) {
    facts.push([t('facts.siteEstimate', { site }), f.gel(siteEstimate.estimateGel)])
  }
  if (listing.sitePostedDate) facts.push([t('facts.posted'), f.date(listing.sitePostedDate)])
  facts.push([t('facts.firstSeen'), f.dateTime(listing.firstSeen)], [t(listing.savedAt ? 'facts.saved' : 'facts.lastSeen'), f.dateTime(listing.lastSeen)])
  if (data.siteOrderDate) facts.push([t('facts.bumped'), f.date(data.siteOrderDate)])
  if (listing.views !== null) facts.push([t('history.viewsLabel'), f.num(listing.views)])

  return (
    <Section title={t('facts.title')} hint={t('facts.hint')}>
      <Card>
        <dl className="grid gap-x-10 sm:grid-cols-2">
          {facts.map(([name, value]) => (
            <div key={name} className="flex justify-between gap-6 border-b border-line py-2 text-sm last:border-0">
              <dt className="shrink-0 text-muted">{name}</dt>
              <dd className="min-w-0 text-right font-medium break-words">{value}</dd>
            </div>
          ))}
        </dl>
        {versions.length > 1 && (
          <details className="mt-4">
            <summary className={`w-fit text-sm ${linkClass}`}>{t('facts.versions', { n: versions.length })}</summary>
            <div className="mt-2">
              <Table
                caption={t('facts.versions', { n: versions.length })}
                head={[t('chart.when'), t('facts.originalTitle'), t('facts.area')]}
                rows={versions.map((x) => ({ key: x.seenAt, cells: [f.dateTime(x.seenAt), x.title, x.areaM2 === null ? '–' : f.area(x.areaM2)] }))}
              />
            </div>
          </details>
        )}
      </Card>
    </Section>
  )
}
