// The part of the mock that answers the customer's questions: choose, discover, check a price, check now.
import type {
  BuyPlanDto,
  CatalogDto,
  CategorySiteDto,
  ChecklistItemDto,
  ChecklistTickDto,
  CostItem,
  DealCheckDto,
  DealCheckInputDto,
  DiscoverDto,
  EvidenceDto,
  FilterValue,
  FocusTargetDto,
  FollowInputDto,
  ItemSize,
  ListingSummaryDto,
  LiveCheckDto,
  LiveCheckEstimateDto,
  LiveCheckInputDto,
  LiveCheckResultDto,
  MarketGroupDto,
  OwnPriceDto,
  OwnPriceInputDto,
  PriceRangeDto,
  ProductQuery,
  ProductSummaryDto,
  ProductViewDto,
  SearchDto,
  SourceDto,
} from '../src/api/types'
import { found, normalize } from '../src/lib/latin'
import { channels, DAY, problem, USD, type GroupSpec, type MockResponse } from './mock'
import { checklistFor, codesBelow, kindOf, makeNodes, searchTree, sizeOf } from './mockTree'

/** What the rest of the mock shares. */
export interface MarketContext {
  listings: ListingSummaryDto[]
  groups: GroupSpec[]
  sources: SourceDto[]
  catalog: () => CatalogDto
  marketGroup: (spec: GroupSpec) => MarketGroupDto
  plan: (spec: GroupSpec | undefined, listing: Pick<ListingSummaryDto, 'priceGel' | 'areaM2' | 'category'>, costs: CostItem[] | null, few: number) => BuyPlanDto
  follow: (input: Pick<FollowInputDto, 'query' | 'name' | 'refreshMinutes' | 'alerts'>) => FocusTargetDto
  targets: () => FocusTargetDto[]
  rotation: () => boolean
  /** A check that has just started is there from the beginning. */
  running: boolean
}

const now = () => new Date().toISOString()
const toGel = (price: number, currency: string) => (currency === 'USD' ? price * USD : price)
const SIZES: ItemSize[] = ['small', 'medium', 'large', 'vehicle', 'fixed']
const LIVE_PART: Record<string, number> = { ssge: 4, myauto: 9, autopapa: 2 }

function fits(listing: ListingSummaryDto, filters: Record<string, FilterValue>) {
  return Object.entries(filters).every(([key, x]) => {
    if (key === 'title') return found(listing.title, x.contains ?? '')
    if (key === 'price') {
      const inGel = (n: number) => toGel(n, x.currency ?? 'GEL')
      return listing.priceGel !== null && (x.min == null || listing.priceGel >= inGel(x.min)) && (x.max == null || listing.priceGel <= inGel(x.max))
    }
    const value = key === 'city' ? listing.city : key === 'area' ? listing.areaM2 : key === 'sellerType' ? listing.sellerType : listing.attributes[key as keyof typeof listing.attributes]
    if (value == null) return false
    if (x.in?.length) return x.in.includes(String(value))
    if (x.is != null) return value === x.is
    return (x.min == null || Number(value) >= x.min) && (x.max == null || Number(value) <= x.max)
  })
}

export function createMarket(context: MarketContext) {
  const { listings, groups, sources, marketGroup, plan } = context
  let nextId = 500
  let dealChecks: DealCheckDto[] = []
  let ownPrices: OwnPriceDto[] = []
  const liveChecks: LiveCheckDto[] = []
  const off = new Set<string>()
  const ticks = new Map<string, ChecklistItemDto[]>()

  const nodes = () => makeNodes(sources, listings, off)
  const node = (code: string) => nodes().find((x) => x.code === code)
  const usable = (site: CategorySiteDto) => site.health !== 'blocked' && site.health !== 'off'
  const matches = ({ categoryCode, filters }: ProductQuery) => {
    const codes = codesBelow(categoryCode)
    return listings.filter((l) => l.status === 'active' && codes.has(l.categoryCode ?? '') && fits(l, filters))
  }
  const suspicious = (l: ListingSummaryDto) => l.valuation!.warnings.includes('suspiciousPrice')
  const best = (items: ListingSummaryDto[]) => ({
    goodDeals: items.filter((l) => l.valuation?.verdict === 'buy').toSorted((a, b) => b.valuation!.score!.value - a.valuation!.score!.value),
    checkFirst: items.filter((l) => l.valuation?.verdict === 'checkFirst').toSorted((a, b) => Number(suspicious(a)) - Number(suspicious(b)) || b.valuation!.belowMarketPct! - a.valuation!.belowMarketPct!),
    others: items.filter((l) => l.valuation?.verdict !== 'buy' && l.valuation?.verdict !== 'checkFirst').toSorted((a, b) => (a.priceGel ?? Infinity) - (b.priceGel ?? Infinity)),
  })
  const groupsOf = (items: ListingSummaryDto[]) =>
    groups
      .map((spec) => ({ spec, n: items.filter((l) => l.groupId === spec.id).length }))
      .filter((x) => x.n > 0)
      .toSorted((a, b) => b.n - a.n)
  const range = (spec: GroupSpec): PriceRangeDto | null => {
    const { latest, name } = marketGroup(spec)
    if (!latest?.medianGel) return null
    const perM2 = spec.perM2 !== null
    return {
      groupName: name, lowGel: perM2 ? latest.p25PerM2Gel! : latest.p25Gel!, typicalGel: perM2 ? latest.medianPerM2Gel! : latest.medianGel, highGel: perM2 ? latest.p75PerM2Gel! : latest.p75Gel!, perM2,
      basis: 'collected', comparables: latest.comparables, ownComparables: 0, fromNeighbours: spec.id === 3 ? 4 : 0, confidence: latest.confidence,
    }
  }

  const summary = (spec: GroupSpec): ProductSummaryDto => {
    const active = listings.filter((l) => l.groupId === spec.id && l.status === 'active')
    return {
      id: spec.id, name: spec.name, category: spec.category, categoryCode: spec.code, filters: spec.filters, activeCount: active.length, goodDealCount: best(active).goodDeals.length, checkFirstCount: best(active).checkFirst.length,
      lowestPriceGel: Math.min(...active.map((l) => l.priceGel!)), lastSeen: active[0].lastSeen,
    }
  }

  function view(query: ProductQuery): ProductViewDto {
    const place = node(query.categoryCode)!
    const items = matches(query)
    const inside = groupsOf(items)
    const price = inside.length === 1 ? range(inside[0].spec) : null
    const only = inside.length === 1 ? marketGroup(inside[0].spec) : null
    const { goodDeals, checkFirst, others } = best(items)
    const priced = items.find((l) => l.valuation?.maxBuyGel != null)?.valuation
    return {
      query, product: inside.length === 1 ? summary(inside[0].spec) : null, listingCount: items.length, pricedCount: items.filter((l) => l.priceGel !== null).length, judgedCount: items.filter((l) => l.valuation?.marketPriceGel != null).length,
      emptyReason: items.length > 0 ? null : place.listingCount > 0 ? 'nothingFound' : place.sites.every((s) => !usable(s)) ? 'siteStopped' : 'notReadYet',
      withoutWordsCount: items.length > 0 || !query.filters.title ? 0 : matches({ ...query, filters: { ...query.filters, title: {} } }).length,
      notEnoughReason: items.length === 0 || price ? null : inside.length > 1 ? 'tooDifferent' : inside.length === 0 ? 'notAlike' : only!.notEnoughReason,
      sites: place.sites, lastNewListingAt: place.lastNewListingAt, normalPrice: price, mostToPayGel: price && !price.perM2 && priced ? Math.floor(price.lowGel * 0.086) * 10 : null,
      groups: inside.map(({ spec, n }) => ({ ...marketGroup(spec), listingCount: n })),
      goodDeals, goodDealsTotal: goodDeals.length, checkFirst, checkFirstTotal: checkFirst.length, others,
      whereToBuy: price ? channels(inside[0].spec, 'buy') : [], whereToSell: price ? channels(inside[0].spec, 'sell') : [],
      resaleTime: only?.resaleTime ?? { state: 'notEnoughData', days: null, removedCount: 0 }, trend: only?.trend ?? { state: 'notEnoughData', pct: null },
      focusTargetId: context.targets().find((x) => x.categoryCode === query.categoryCode && JSON.stringify(x.filters) === JSON.stringify(query.filters))?.id ?? null,
      recentCheck: liveChecks.find((x) => JSON.stringify(x.query) === JSON.stringify(query)) ?? null, ownPriceCount: ownPrices.filter((x) => x.categoryCode === query.categoryCode).length, evidence: [],
    }
  }

  function discover(query: URLSearchParams): DiscoverDto {
    const number = (key: string) => (query.get(key) ? Number(query.get(key)) : null)
    const budget = number('budgetGel')
    const codes = query.get('category') ? codesBelow(query.get('category')!) : null
    const largest = query.get('maxSize') ? SIZES.indexOf(query.get('maxSize') as ItemSize) : 99
    const inPlace = listings.filter((l) => l.status === 'active' && l.categoryCode !== null && (!codes || codes.has(l.categoryCode)) && SIZES.indexOf(sizeOf(l.categoryCode)) <= largest && (!query.get('city') || l.city === query.get('city')))
    const items = inPlace.filter((l) => budget === null || (l.priceGel !== null && (l.valuation?.totalCostGel ?? l.priceGel) <= budget))
    const { goodDeals, checkFirst } = best(items)
    const products = groupsOf([...goodDeals, ...checkFirst]).map(({ spec }) => {
      const here = best(items.filter((l) => l.groupId === spec.id))
      const bestListing = here.goodDeals[0] ?? here.checkFirst[0]
      return {
        product: summary(spec), size: sizeOf(spec.code), goodDealCount: here.goodDeals.length, checkFirstCount: here.checkFirst.length, costsSet: bestListing.valuation!.costsSet, typicalReturnPct: bestListing.valuation!.roiPct, moneyNeededGel: bestListing.valuation!.totalCostGel ?? bestListing.priceGel,
        resaleTime: marketGroup(spec).resaleTime, confidence: bestListing.valuation!.confidence, score: bestListing.valuation!.score?.value ?? 0, bestListing,
      }
    })
    const prices = inPlace.flatMap((l) => l.priceGel ?? [])
    return {
      goodDeals: goodDeals.slice(0, 5), goodDealsTotal: goodDeals.length, checkFirst: checkFirst.slice(0, 5), checkFirstTotal: checkFirst.length, products: products.toSorted((a, b) => b.score - a.score), productsTotal: products.length,
      aboveBudget: best(inPlace.filter((l) => !items.includes(l))).goodDeals.length + best(inPlace.filter((l) => !items.includes(l))).checkFirst.length,
      lowestPriceGel: prices.length ? Math.min(...prices) : null, lastNewListingAt: listings.map((l) => l.firstSeen).toSorted().at(-1) ?? null, canReadAnySite: sources.some((s) => s.categories.length > 0 && s.health !== 'blocked' && s.health !== 'off'),
    }
  }

  function search(q: string): SearchDto {
    const link = listings.find((l) => q.includes(l.url) || q === String(l.id)) ?? null
    const { choices, codes } = searchTree(q, context.catalog())
    const all = nodes()
    const digits = normalize(q)
    return {
      link, choices, categories: codes.map((code) => all.find((x) => x.code === code)!), products: groups.filter((g) => found(g.name, q) || found(g.titles[0], q)).map(summary),
      listings: digits.length > 1 ? listings.filter((l) => l.status === 'active' && found(l.title, q)).slice(0, 10) : [],
    }
  }

  // ---- check a price ----

  const evidence = (input: DealCheckInputDto): EvidenceDto[] => [
    { code: 'usdRate', sourceName: 'National Bank of Georgia', sourceUrl: 'https://nbg.gov.ge', state: 'found', effect: 'info', date: now().slice(0, 10), values: { rate: String(USD), changePct30: '-1.2' } },
    ...(input.vin
      ? [
          { code: 'vinDecoded', sourceName: 'NHTSA (USA)', sourceUrl: 'https://vpic.nhtsa.dot.gov', state: 'found', effect: 'for', date: now().slice(0, 10), values: { make: 'TOYOTA', model: 'Prius', year: '2016' } } satisfies EvidenceDto,
          { code: 'recalls', sourceName: 'NHTSA (USA)', sourceUrl: 'https://www.nhtsa.gov', state: 'notChecked', effect: 'info', date: null, values: {} } satisfies EvidenceDto,
        ]
      : []),
  ]

  function dealCheck(id: number, createdAt: string, input: DealCheckInputDto): DealCheckDto {
    const category = kindOf(input.categoryCode)
    const a = input.attributes
    const spec = groups.find((g) => g.category === category && g.code === input.categoryCode && (['make', 'model', 'year', 'partType', 'brand', 'district', 'rooms', 'size'] as const).every((key) => g.attributes[key] == null || g.attributes[key] === a[key]))
    const own = ownPrices.filter((x) => x.categoryCode === input.categoryCode && x.attributes.condition === a.condition && x.attributes.quantity === a.quantity)
    const enough = !spec && own.length >= 5
    const gel = own.map((x) => x.priceGel).toSorted((x, y) => x - y)
    const at = (part: number) => gel[Math.round((gel.length - 1) * part)]
    const fromOwn: GroupSpec | undefined = enough
      ? { id: 0, name: input.title, category, code: input.categoryCode, source: 'mymarket', city: null, median: at(0.5), perM2: null, area: null, attributes: {}, filters: {}, titles: [], confidence: 'low', comparables: own.length, doubts: ['alikeByTitle'] }
      : undefined
    const normalPrice: PriceRangeDto | null = spec
      ? range(spec)
      : enough
        ? { groupName: input.title, lowGel: at(0.25), typicalGel: at(0.5), highGel: at(0.75), perM2: false, basis: 'own', comparables: own.length, ownComparables: own.length, fromNeighbours: 0, confidence: 'low' }
        : null
    return {
      id, createdAt, input, category, plan: plan(spec ?? fromOwn, { priceGel: toGel(input.price, input.currency), areaM2: input.areaM2, category }, input.costs, own.length), normalPrice,
      comparables: spec ? listings.filter((l) => l.groupId === spec.id && l.status === 'active').slice(0, 6) : [], ownPrices: spec ? [] : own, evidence: evidence(input), checklist: checklist(`check-${id}`, category, input.categoryCode),
    }
  }

  function checklist(key: string, category: string, code: string | null) {
    if (!ticks.has(key)) ticks.set(key, checklistFor(category, code))
    return ticks.get(key)!
  }
  function tick(key: string, { code, result }: ChecklistTickDto) {
    const items = (ticks.get(key) ?? []).map((x) => (x.code === code ? { ...x, result, checkedAt: result ? now() : null } : x))
    ticks.set(key, items)
    return items
  }

  // ---- check now ----

  function estimate(query: ProductQuery): LiveCheckEstimateDto {
    const sites = node(query.categoryCode)!.sites.map((site) => {
      const limit = LIVE_PART[site.sourceCode] ?? 12
      const reason = site.health === 'off' ? 'off' : site.health === 'blocked' ? 'stopped' : site.categoryKnown ? null : 'categoryUnknown'
      return { sourceCode: site.sourceCode, pages: reason ? 0 : Math.min(limit, 10), pagesLeftToday: limit, dailyPageLimit: limit, reason }
    })
    const pages = sites.reduce((sum, x) => sum + x.pages, 0)
    return { sites, pages, seconds: pages * 8, recent: liveChecks.find((x) => x.status === 'done' && JSON.stringify(x.query) === JSON.stringify(query)) ?? null }
  }

  function startCheck(input: LiveCheckInputDto): LiveCheckDto {
    const { sites, pages } = estimate(input.query)
    const check: LiveCheckDto = {
      id: nextId++, query: input.query, name: input.name, keep: input.keep, status: 'queued', createdAt: now(), startedAt: null, finishedAt: null, expiresAt: null, sourceCodes: sites.filter((s) => s.pages > 0).map((s) => s.sourceCode),
      currentSource: null, pagesPlanned: pages, pagesRead: 0, listingsRead: 0, newCount: 0, problem: null, focusTargetId: input.keep === 'follow' ? context.follow({ ...input, refreshMinutes: input.refreshMinutes ?? 60 }).id : null,
    }
    liveChecks.unshift(check)
    return check
  }
  const finish = (check: LiveCheckDto, status: LiveCheckDto['status']) => Object.assign(check, { status, currentSource: null, finishedAt: now(), expiresAt: new Date(Date.now() + DAY).toISOString() })

  /** Every look at it reads two more pages, so the screen can be seen growing. */
  function read(check: LiveCheckDto): LiveCheckResultDto {
    if (check.status === 'queued') Object.assign(check, { status: 'running', startedAt: now(), currentSource: check.sourceCodes[0] })
    else if (check.status === 'running') {
      check.pagesRead = Math.min(check.pagesPlanned, check.pagesRead + 2)
      check.listingsRead = check.pagesRead * 16
      if (check.pagesRead === check.pagesPlanned) finish(check, 'done')
    }
    const all = matches(check.query)
    const items = all.slice(0, check.pagesPlanned === 0 ? 0 : Math.ceil((all.length * check.pagesRead) / check.pagesPlanned))
    const inside = groupsOf(items)
    const price = inside.length === 1 && items.length > 3 ? range(inside[0].spec) : null
    return {
      check, matchCount: items.length, comparables: price?.comparables ?? items.length, normalPrice: price, notEnoughReason: price ? null : inside.length > 1 ? 'tooDifferent' : 'tooFew', mostToPayGel: price && !price.perM2 ? Math.floor(price.lowGel * 0.086) * 10 : null,
      groups: inside.map(({ spec, n }) => ({ ...marketGroup(spec), listingCount: n })), ...best(items),
    }
  }
  if (context.running) Object.assign(startCheck({ query: { categoryCode: 'cars', filters: { make: { in: ['Toyota'] }, model: { in: ['Prius'] } } }, name: 'Toyota Prius', keep: 'once', refreshMinutes: null, alerts: false }), { id: 1 })

  // ---- routes ----

  const ok = (body: unknown): MockResponse => ({ status: 200, body })
  const missing = problem(404, 'Not found')

  function handle(method: string, resource: string, id: string | undefined, action: string | undefined, query: URLSearchParams, body: unknown): MockResponse | null {
    switch (`${method} ${resource}`) {
      case 'GET categories': return ok({ rotationEnabled: context.rotation(), nodes: nodes() })
      case 'PUT categories':
        if ((body as { rotationEnabled: boolean }).rotationEnabled) off.delete(id!)
        else off.add(id!)
        return ok(node(id!))
      case 'GET discover': return ok(discover(query))
      case 'GET search': return ok(search(query.get('q') ?? ''))
      case 'POST products': return node((body as ProductQuery).categoryCode) ? ok(view(body as ProductQuery)) : problem(400, 'Unknown category.', { categoryCode: ['This category does not exist.'] })
      case 'POST follows': return { status: 201, body: context.follow(body as FollowInputDto) }

      case 'GET deal-checks': {
        if (!id) return ok(dealChecks)
        const check = dealChecks.find((x) => x.id === Number(id))
        return check ? ok(dealCheck(check.id, check.createdAt, check.input)) : missing
      }
      case 'POST deal-checks': dealChecks = [dealCheck(nextId++, now(), body as DealCheckInputDto), ...dealChecks]; return { status: 201, body: dealChecks[0] }
      case 'PUT deal-checks': {
        if (action === 'checklist') return ok(tick(`check-${id}`, body as ChecklistTickDto))
        dealChecks = dealChecks.map((x) => (x.id === Number(id) ? dealCheck(x.id, x.createdAt, body as DealCheckInputDto) : x))
        return ok(dealChecks.find((x) => x.id === Number(id)))
      }
      case 'DELETE deal-checks': dealChecks = dealChecks.filter((x) => x.id !== Number(id)); return { status: 204 }

      case 'GET own-prices': return ok(ownPrices.filter((x) => !query.get('categoryCode') || x.categoryCode === query.get('categoryCode')))
      case 'POST own-prices': {
        const added = (body as OwnPriceInputDto[]).map((x) => ({ ...x, id: nextId++, priceGel: toGel(x.price, x.currency) / (x.attributes.quantity ?? 1) }))
        ownPrices = [...added, ...ownPrices]
        return { status: 201, body: added }
      }
      case 'DELETE own-prices': ownPrices = ownPrices.filter((x) => x.id !== Number(id)); return { status: 204 }

      case 'GET live-checks': {
        if (!id) return ok(liveChecks)
        const check = liveChecks.find((x) => x.id === Number(id))
        return check ? ok(read(check)) : missing
      }
      case 'POST live-checks': {
        if (id === 'estimate') return ok(estimate(body as ProductQuery))
        if (!id) return estimate((body as LiveCheckInputDto).query).pages === 0 ? problem(409, 'No site can be read for this now.', undefined, 'noSite') : { status: 201, body: startCheck(body as LiveCheckInputDto) }
        const check = liveChecks.find((x) => x.id === Number(id))
        if (!check) return missing
        if (action === 'stop') return ok(finish(check, 'stopped'))
        return ok(Object.assign(check, { keep: 'follow', expiresAt: null, focusTargetId: context.follow({ query: check.query, name: check.name, refreshMinutes: 60, alerts: true }).id }))
      }

      case 'PUT listings': return ok(tick(`listing-${id}`, body as ChecklistTickDto))
      case 'POST listings': {
        const listing = listings.find((l) => l.id === Number(id))
        return listing ? ok(plan(groups.find((g) => g.id === listing.groupId), listing, (body as { costs: CostItem[] | null }).costs, 0)) : missing
      }
      default: return null
    }
  }

  return { handle, checklist }
}
