// Made-up answers for the API, for `npm run dev:mock` and the tests. Never imported from src, so it is never built.
import type {
  AlertDto,
  AppSettings,
  CatalogDto,
  CategoryDto,
  BuyPlanDto,
  ChannelDto,
  CollectionRunDto,
  Confidence,
  CostItem,
  CostProfileDto,
  DealDto,
  DealsSeenDto,
  FieldDto,
  FilterValue,
  FocusTargetDto,
  FocusTargetInputDto,
  FollowInputDto,
  ListingAttributes,
  ListingDetailDto,
  ListingSummaryDto,
  MarketGroupDto,
  MarketPointDto,
  Reason,
  RuleDto,
  RuleInputDto,
  FlipsDto,
  ShopTargetDto,
  SourceDto,
  SourceUpdateDto,
  StatusDto,
  ValuationDto,
  WarningCode,
} from '../src/api/types'
import { createMarket } from './mockMarket'
import { createAbroad } from './mockAbroad'
import { createImport, IMPORT_SETTINGS, RATE, RATE_DAY } from './mockImport'
import { createHealth, NO_HEALTH } from './mockHealth'
import { createNiches, createSiteChanges } from './mockNiches'
import { brief } from './mockBrief'
import { createMoves, healthOf, moneyOf, todayOf } from './mockDashboards'
import { createPhone } from './mockPhone'
import { createServer } from './mockServer'
import { createGone } from './mockGone'
import { createTiming } from './mockTiming'
import { createIdeas } from './mockIdeas'
import { createResell } from './mockResell'
import { createBooks } from './mockBooks'
import { createSell } from './mockSell'
import { createShops } from './mockShops'
import { createUsShops } from './mockUsShops'
import { codesBelow, kindOf } from './mockTree'

/**
 * today: one reading of flats, and every site has stopped the app. empty: first minutes after the first start. early: listings, but
 * nothing can be compared yet. running: full, and a check of the sites is going on. full: months of data. error: the API fails.
 */
export type Scenario = 'today' | 'empty' | 'early' | 'running' | 'full' | 'error'
export const SCENARIOS: Scenario[] = ['today', 'empty', 'early', 'running', 'full', 'error']

export interface MockResponse {
  status: number
  body?: unknown
}

export const USD = 2.59
const MINUTE = 60_000
export const DAY = 24 * 60 * MINUTE
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()
const dayAgo = (days: number) => ago(days * DAY).slice(0, 10)

// ---- catalog: the same shape as GET /api/catalog ----

const field = (key: string, type: FieldDto['type'], label: string, extra: Partial<FieldDto> = {}): FieldDto => ({
  key,
  type,
  label,
  segment: false,
  unit: null,
  parentKey: null,
  incompleteOn: [],
  options: [],
  ...extra,
})
const option = (value: string, label = value, parentValue: string | null = null) => ({ value, label, parentValue })

const price = field('price', 'price', 'Price')
const title = field('title', 'text', 'Words in the title')
const seller = field('sellerType', 'multi', 'Seller', {
  options: [option('private', 'Private seller'), option('dealer', 'Dealer or shop')],
})
const condition = field('condition', 'multi', 'Condition', {
  options: [option('new', 'New'), option('used', 'Used'), option('for_parts', 'For parts')],
})

function catalog(full: boolean): CatalogDto {
  const known = (options: FieldDto['options']) => (full ? options : [])
  const city = field('city', 'multi', 'City', { options: known([option('თბილისი', 'Tbilisi'), option('ქუთაისი', 'Kutaisi'), option('ბათუმი', 'Batumi')]) })
  const make = field('make', 'multi', 'Make', { segment: true, options: known([option('Toyota'), option('BMW'), option('Mercedes-Benz'), option('Honda')]) })
  const model = field('model', 'multi', 'Model', {
    segment: true,
    parentKey: 'make',
    options: known([option('Prius', 'Prius', 'Toyota'), option('Corolla', 'Corolla', 'Toyota'), option('X5', 'X5', 'BMW'), option('Fit', 'Fit', 'Honda')]),
  })
  const category = (code: string, label: string, sourceCodes: string[], fields: FieldDto[]): CategoryDto => ({
    code,
    label,
    valued: true,
    sourceCodes,
    fields,
  })
  return {
    cities: full ? ['ბათუმი', 'თბილისი', 'ქუთაისი'] : [],
    categories: [
      category('cars', 'Cars', ['myauto', 'autopapa'], [
        make,
        model,
        field('year', 'range', 'Year'),
        price,
        field('fuel', 'multi', 'Fuel', { options: [option('petrol', 'Petrol'), option('diesel', 'Diesel'), option('hybrid', 'Hybrid'), option('electric', 'Electric')] }),
        field('engine', 'range', 'Engine', { unit: 'l' }),
        field('gearbox', 'multi', 'Gearbox', { options: [option('manual', 'Manual'), option('automatic', 'Automatic')] }),
        field('mileage', 'range', 'Mileage', { unit: 'km' }),
        field('customsCleared', 'bool', 'Customs cleared'),
        field('rightHandDrive', 'bool', 'Right-hand drive'),
        city,
        { ...seller, incompleteOn: ['autopapa'] },
        title,
      ]),
      category('real_estate', 'Real estate', ['myhome', 'ssge'], [
        field('propertyType', 'multi', 'Property type', { segment: true, options: [option('flat', 'Flat'), option('house', 'House'), option('cottage', 'Cottage'), option('land', 'Land'), option('commercial', 'Commercial'), option('hotel', 'Hotel')] }),
        { ...city, segment: true },
        field('district', 'multi', 'District', { segment: true, parentKey: 'city', options: known([option('ვაკე', 'Vake', 'თბილისი'), option('საბურთალო', 'Saburtalo', 'თბილისი')]) }),
        price,
        field('rooms', 'range', 'Rooms'),
        field('area', 'range', 'Area', { unit: 'm²' }),
        field('floor', 'range', 'Floor'),
        field('buildingStatus', 'multi', 'Building', { options: [option('new', 'New'), option('old', 'Old')], incompleteOn: ['ssge'] }),
        { ...seller, incompleteOn: ['ssge'] },
        title,
      ]),
      category('electronics', 'Phones and electronics', ['mymarket'], [
        field('subcategory', 'multi', 'Subcategory', { segment: true }),
        field('brand', 'multi', 'Brand', { segment: true, parentKey: 'subcategory', options: known([option('Apple'), option('Samsung')]) }),
        field('model', 'multi', 'Model', { segment: true, parentKey: 'brand', options: known([option('iPhone 14 Pro', 'iPhone 14 Pro', 'Apple'), option('Galaxy S23', 'Galaxy S23', 'Samsung')]) }),
        price,
        field('storageGb', 'range', 'Storage', { unit: 'GB' }),
        condition,
        city,
        seller,
        title,
      ]),
      category('parts', 'Car parts', ['myparts'], [
        field('partType', 'multi', 'Part type', { segment: true }),
        { ...make, label: 'Car make' },
        { ...model, label: 'Car model' },
        price,
        condition,
        city,
        title,
      ]),
      category('general', 'Other goods', ['mymarket'], [
        field('subcategory', 'multi', 'Subcategory', { segment: true }), field('brand', 'multi', 'Brand', { segment: true }), field('model', 'multi', 'Model'), field('size', 'multi', 'Size'), price, condition, city, seller, title,
      ]),
    ],
  }
}

// ---- listings and groups ----

const noAttributes: ListingAttributes = {
  make: null, model: null, year: null, engine: null, fuel: null, gearbox: null, mileage: null, customsCleared: null, rightHandDrive: null, propertyType: null, district: null,
  rooms: null, floor: null, totalFloors: null, buildingStatus: null, partType: null, subcategory: null, brand: null, storageGb: null, condition: null, size: null, quantity: null,
}

export interface GroupSpec {
  id: number
  name: string
  category: string
  /** The place in the category tree. */
  code: string
  source: string
  city: string | null
  median: number
  perM2: number | null
  area: number | null
  attributes: Partial<ListingAttributes>
  /** Open the product page of exactly this kind. */
  filters: Record<string, FilterValue>
  titles: string[]
  confidence: Confidence
  comparables: number
  /** What is not known about it. With a doubt nothing is a good deal, only "check it first". */
  doubts: WarningCode[]
  /** Too few to compare. */
  few?: true
}

const groupSpecs: GroupSpec[] = [
  { id: 1, name: 'Toyota Prius 2016, hybrid, 1.8 l', category: 'cars', code: 'cars', source: 'myauto', city: null, median: 20_000, perM2: null, area: null, confidence: 'medium', comparables: 38, doubts: [], attributes: { make: 'Toyota', model: 'Prius', year: 2016, engine: 1.8, fuel: 'hybrid', gearbox: 'automatic', customsCleared: true }, filters: { make: { in: ['Toyota'] }, model: { in: ['Prius'] }, year: { min: 2016, max: 2016 } }, titles: ['Toyota Prius 2016', 'Toyota Prius Two Eco'] },
  { id: 2, name: 'თბილისი, ვაკე, 2-room flat, 60-80 m²', category: 'real_estate', code: 'flats', source: 'myhome', city: 'თბილისი', median: 342_000, perM2: 4_900, area: 68, confidence: 'medium', comparables: 25, doubts: ['mixedBuildings'], attributes: { propertyType: 'flat', district: 'ვაკე', rooms: 2, floor: 5, totalFloors: 9 }, filters: { city: { in: ['თბილისი'] }, district: { in: ['ვაკე'] }, rooms: { min: 2, max: 2 } }, titles: ['იყიდება 2 ოთახიანი ბინა ვაკეში', 'ბინა ჭავჭავაძის გამზირზე'] },
  { id: 3, name: 'Apple iPhone 14 Pro 256 GB, used', category: 'electronics', code: 'phones', source: 'mymarket', city: null, median: 1_900, perM2: null, area: null, confidence: 'medium', comparables: 22, doubts: [], attributes: { brand: 'Apple', model: 'iPhone 14 Pro', storageGb: 256, condition: 'used' }, filters: { brand: { in: ['Apple'] }, model: { in: ['iPhone 14 Pro'] } }, titles: ['iPhone 14 Pro 256GB', 'Apple iPhone 14 Pro Deep Purple'] },
  { id: 4, name: 'ფარი, Toyota Prius, used', category: 'parts', code: 'car-parts', source: 'myparts', city: null, median: 420, perM2: null, area: null, confidence: 'low', comparables: 12, doubts: ['fewComparables'], attributes: { partType: 'ფარი', make: 'Toyota', model: 'Prius', condition: 'used' }, filters: { partType: { in: ['ფარი'] }, make: { in: ['Toyota'] }, model: { in: ['Prius'] } }, titles: ['Prius 30 ფარი მარჯვენა'] },
  { id: 5, name: 'თბილისი, ვაკე, 3-room flat, 80-100 m²', category: 'real_estate', code: 'flats', source: 'myhome', city: 'თბილისი', median: 510_000, perM2: 5_600, area: 91, confidence: 'none', comparables: 3, doubts: [], few: true, attributes: { propertyType: 'flat', district: 'ვაკე', rooms: 3, floor: 3, totalFloors: 5 }, filters: { city: { in: ['თბილისი'] }, district: { in: ['ვაკე'] }, rooms: { min: 3, max: 3 } }, titles: ['3 ოთახიანი ბინა აბაშიძეზე'] },
  { id: 6, name: 'michelin 205/55 r16', category: 'general', code: 'tires', source: 'mymarket', city: null, median: 480, perM2: null, area: null, confidence: 'medium', comparables: 17, doubts: ['alikeByTitle'], attributes: { brand: 'Michelin', size: '205/55 R16', condition: 'used', quantity: 4 }, filters: { title: { contains: 'michelin' } }, titles: ['Michelin 205/55 R16, 4 ცალი'] },
]

/** The sums of docs/TECHNICAL.md, section 7.3, without the finer points. */
function valuation(spec: GroupSpec, asking: number | null, area: number | null, costs: CostItem[] | null, minProfit: number): ValuationDto {
  const base: ValuationDto = { ...notEnough, notEnoughReason: spec.few ? 'tooFew' : null, comparables: spec.comparables, costsSet: costs !== null }
  if (asking === null) return { ...base, verdict: 'noPrice' }
  if (spec.few) return base
  const market = spec.perM2 && area ? spec.perM2 * area : spec.median
  const sum = (type: CostItem['type']) => (costs ?? []).filter((c) => c.type === type).reduce((total, c) => total + c.value, 0)
  const fixed = sum('fixed') + sum('perM2') * (area ?? 0)
  const buy = sum('percentOfBuy') / 100
  const resale = market * 0.92 * 0.95
  const left = resale * (1 - sum('percentOfSell') / 100) - fixed
  const limit = Math.min((left - minProfit) / (1 + buy), left / (1 + buy + 0.1))
  const step = market < 5_000 ? 10 : market < 50_000 ? 50 : 100
  const down = (n: number) => Math.floor(n / step) * step
  const below = (1 - asking / market) * 100
  const known: ValuationDto = { ...base, confidence: spec.confidence, marketPriceGel: market, marketLowGel: market * 0.92, marketHighGel: market * 1.1, belowMarketPct: below }
  const warnings: WarningCode[] = [...spec.doubts, ...(costs === null ? (['costsNotSet'] as const) : [])]
  if (below >= 40) return { ...known, verdict: 'checkFirst', warnings: ['suspiciousPrice', ...warnings] }
  const verdict = asking <= limit ? (spec.doubts.length === 0 && spec.confidence !== 'low' ? 'buy' : 'checkFirst') : limit >= asking * 0.9 ? 'negotiate' : 'skip'
  const maxBuy = spec.confidence === 'low' ? null : asking <= limit ? asking : down(limit) || null
  const advised: ValuationDto = { ...known, verdict, maxBuyGel: maxBuy, firstOfferGel: maxBuy === null || verdict === 'skip' ? null : down(maxBuy * 0.95), warnings }
  if (verdict !== 'buy') return advised
  const spent = buy * asking + resale - left
  const net = resale - asking - spent
  const roiFactor = Math.max(0, Math.min(1, (costs === null ? resale / asking - 1.1 : net / (asking + spent)) / 0.2))
  return {
    ...advised, expectedResaleGel: resale, roomGel: resale - asking, costsGel: costs === null ? null : spent, netProfitGel: costs === null ? null : net, totalCostGel: costs === null ? null : asking + spent, roiPct: costs === null ? null : (net / (asking + spent)) * 100,
    score: { value: 100 * roiFactor * 0.93 * 0.8, roiFactor, speedFactor: 0.93, confidenceFactor: 0.8 },
  }
}

const notEnough: ValuationDto = {
  verdict: 'notEnoughData', confidence: 'none', comparables: 5, notEnoughReason: 'tooFew', marketPriceGel: null, marketLowGel: null, marketHighGel: null, roomGel: null, belowMarketPct: null, expectedResaleGel: null, costsGel: null, costsSet: false,
  netProfitGel: null, totalCostGel: null, maxBuyGel: null, firstOfferGel: null, roiPct: null, score: null, warnings: ['costsNotSet'],
}

/** Asking price as a part of the market price, one listing each. */
const LEVELS = [0.74, 0.77, 0.83, 0.98, 1, 1.04, 1.1, 0.45, 1.25]
const CITIES = ['ქუთაისი', 'თბილისი', 'თბილისი', 'ბათუმი']
const CAR_COSTS: CostItem[] = [
  { name: 'Transport', type: 'fixed', value: 300, sellSourceCode: null },
  { name: 'Re-registration', type: 'fixed', value: 500, sellSourceCode: null },
]

function makeListings(scenario: Scenario): ListingSummaryDto[] {
  // Today: only flats from ss.ge, read once, and no site can be read now.
  const today = scenario === 'today'
  const specs = today ? groupSpecs.filter((x) => x.category === 'real_estate') : groupSpecs
  const items = specs.flatMap((spec) =>
    LEVELS.slice(0, spec.few ? 3 : undefined).map((level, i): ListingSummaryDto => {
      const g = spec.id - 1
      const area = spec.area === null ? null : spec.area - 6 + i * 2
      const market = spec.perM2 && area ? spec.perM2 * area : spec.median
      const priceGel = Math.round((market * level) / 10) * 10
      const usd = spec.category === 'cars' || spec.category === 'real_estate'
      const removed = i === 6
      const firstSeen = today ? ago(8 * 60 * MINUTE + i * MINUTE) : ago(scenario === 'early' ? (i * 4 + 3) * MINUTE : (i * 3 + 1) * DAY - 5 * MINUTE)
      const sourceCode = spec.category === 'real_estate' && (today || i % 2 === 1) ? 'ssge' : spec.source
      return {
        id: g * 10 + i + 1,
        sourceCode,
        url: `https://www.${sourceCode === 'ssge' ? 'ss' : spec.source}.ge/mock/${g * 10 + i + 1}`,
        title: spec.titles[i % spec.titles.length],
        category: spec.category,
        categoryCode: spec.code,
        dealType: 'sale',
        sellerType: i % 3 === 2 ? 'dealer' : 'private',
        city: spec.city ?? CITIES[i % CITIES.length],
        areaM2: area,
        attributes: { ...noAttributes, ...spec.attributes, ...(g === 0 && { mileage: 98_000 + i * 11_500, customsCleared: i !== 2 }) },
        status: removed ? 'removed' : 'active',
        price: usd ? Math.round(priceGel / USD) : priceGel,
        currency: usd ? 'USD' : 'GEL',
        priceGel,
        priceUsd: priceGel / USD,
        pricePerM2Gel: area ? priceGel / area : null,
        views: 240 + i * 37,
        promoted: i === 3,
        firstSeen,
        lastSeen: removed ? ago(2 * DAY) : today ? firstSeen : i === 7 ? ago(6 * DAY) : ago(14 * MINUTE),
        savedAt: today && g === 1 && i === 0 ? firstSeen : null, // the only one that the user saved
        sitePostedDate: spec.category === 'real_estate' ? ago((50 + i * 20) * DAY) : null,
        copies: i === 1 ? 2 : 1,
        groupId: spec.id,
        groupName: spec.name,
        valuation: scenario === 'early' ? notEnough : valuation(spec, priceGel, area, spec.category === 'cars' ? CAR_COSTS : null, spec.category === 'cars' ? 1000 : 0),
        // ss.ge stopped us, and this one was not seen for 6 days.
        staleSince: sourceCode === 'ssge' && !today && !removed && i === 7 ? ago(6 * DAY).slice(0, 10) : null,
      }
    }),
  )
  const base = items[0]
  const extra: ListingSummaryDto = {
    ...base, id: 90, sourceCode: 'mymarket', category: 'general', categoryCode: 'bicycles', title: 'ველოსიპედი, თითქმის ახალი, ძალიან გრძელი სათაურით რომელიც ტელეფონზე ორ ან სამ ხაზზე გადადის',
    attributes: { ...noAttributes, condition: 'used' }, price: null, currency: null, priceGel: null, priceUsd: null, areaM2: null, pricePerM2Gel: null, sitePostedDate: null, groupId: null, groupName: null, valuation: null, city: null, sellerType: 'unknown',
  }
  return today ? items : [...items, extra]
}

const points = (spec: GroupSpec, days: number): MarketPointDto[] =>
  Array.from({ length: days }, (_, i) => {
    const wave = 1 + 0.03 * Math.sin(i / 9) + 0.0006 * (days - i)
    return {
      day: dayAgo(days - 1 - i),
      basis: spec.id === 3 ? 'adjacent' : 'exact',
      comparables: spec.comparables,
      medianGel: Math.round(spec.median * wave),
      medianUsd: Math.round((spec.median * wave) / USD),
      p25Gel: Math.round(spec.median * wave * 0.91),
      p75Gel: Math.round(spec.median * wave * 1.08),
      medianPerM2Gel: spec.perM2 === null ? null : Math.round(spec.perM2 * wave),
      p25PerM2Gel: spec.perM2 === null ? null : Math.round(spec.perM2 * wave * 0.92),
      p75PerM2Gel: spec.perM2 === null ? null : Math.round(spec.perM2 * wave * 1.1),
      activeCount: spec.id === 1 ? 31 : 10,
      removedCount: spec.id === 1 ? 9 : 2,
      daysOnMarket: spec.id === 1 ? 24 : null,
      confidence: spec.confidence,
    }
  })

function marketGroup(spec: GroupSpec, compared: boolean): MarketGroupDto {
  const full = compared && !spec.few
  const latest = points(spec, 1)[0]
  return {
    id: spec.id,
    name: spec.name,
    category: spec.category,
    city: spec.city,
    keyAttributes: { ...noAttributes, ...spec.attributes },
    listingCount: full ? latest.activeCount : spec.few ? 3 : 5,
    comparables: full ? latest.comparables : spec.few ? 2 : 5,
    state: full ? 'ok' : 'notEnoughData',
    notEnoughReason: full ? null : 'tooFew',
    latest: full ? latest : { ...latest, comparables: 5, medianGel: null, medianUsd: null, p25Gel: null, p75Gel: null, medianPerM2Gel: null, p25PerM2Gel: null, p75PerM2Gel: null, confidence: 'none' },
    resaleTime: !full ? { state: 'collecting', days: null, removedCount: 0 } : spec.id === 1 ? { state: 'ok', days: 24, removedCount: 9 } : { state: 'notEnoughData', days: null, removedCount: 2 },
    trend: !full ? { state: 'collecting', pct: null } : { state: 'ok', pct: spec.id === 2 ? 2.4 : -1.2 },
  }
}

export function channels(spec: GroupSpec, kind: 'buy' | 'sell'): ChannelDto[] {
  const sources = spec.category === 'real_estate' ? ['ssge', 'myhome'] : [spec.source]
  return (spec.city ? [spec.city] : ['ქუთაისი', 'თბილისი']).flatMap((city, c) =>
    sources.map((sourceCode, s): ChannelDto => {
      const medianGel = Math.round(spec.median * (0.93 + c * 0.08 + s * 0.03))
      return {
        sourceCode,
        city,
        sellerType: kind === 'buy' ? (c === 0 ? 'private' : 'dealer') : null,
        listingCount: 6 + c * 15,
        medianGel,
        medianPerM2Gel: spec.perM2 && Math.round(spec.perM2 * (0.93 + c * 0.08 + s * 0.03)),
        expectedNetGel: kind === 'sell' ? Math.round(medianGel * 0.94) : null,
        resaleTime: c === 1 ? { state: 'ok', days: 24, removedCount: 7 } : { state: 'notEnoughData', days: null, removedCount: 2 },
      }
    }),
  ).toSorted((a, b) => (kind === 'buy' ? a.medianGel - b.medianGel : b.medianGel - a.medianGel))
}

const reason = (part: Partial<Reason> & Pick<Reason, 'signal'>): Reason => ({ value: null, threshold: null, days: null, comparables: null, seller: null, text: `${part.signal} (server text)`, ...part })

// ---- the mock server ----

const settings: AppSettings = {
  sweepPagesPerDay: 20, focusMaxPages: 5, focusStopAfterUnchanged: 15, heartbeatHours: 24, directChecksPerSourcePerDay: 30, directCheckAfterDays: 3, minComparables: 12,
  comparableWindowDays: 30, minHistoryDays: 14, minRemovedForResaleTime: 5, firstOfferPct: 5, suspiciousBelowPct: 30, marginPct: 10, oldAdDays: 90, rotationEnabled: true, liveCheckMaxPages: 10, telegramMaxPerRun: 10,
  backupCopyFolder: null, markets: ['GE'], abroadIdeaProducts: 50, approvals: {}, import: IMPORT_SETTINGS, phone: { kinds: [], perDay: 20, onSince: null }, books: { status: 'unknown' },
  usShops: { on: false, groups: {}, leftOutKinds: [], onSince: null },
}

export const problem = (status: number, detail: string, errors?: Record<string, string[]>, code?: string): MockResponse => ({ status, body: { title: 'Problem', status, detail, code, errors } })

/** server: play the app in server mode (dev/mockServer.ts): a sign-in first. */
export function createMock(scenario: Scenario, { server = false }: { server?: boolean } = {}) {
  const full = scenario === 'full' || scenario === 'running'
  const today = scenario === 'today'
  const compared = full || today
  const hasListings = compared || scenario === 'early'
  const historyDays = full ? 120 : 0
  const shops = createShops(scenario)
  // The full data has a second copy on a USB stick that is not in (docs/PLAN_0.10.md, section 8.3).
  // The full data reads the USA too: Best Buy with a key, eBay waiting for its approval (docs/PLAN_0.11.md, section 4).
  let appSettings: AppSettings = { ...settings, backupCopyFolder: full ? 'F:\\' : null, markets: full ? ['GE', 'US'] : ['GE'], approvals: full ? { 'ebay-us': { state: 'waiting', on: null } } : {} }
  const phone = createPhone(scenario, (next) => (appSettings = { ...appSettings, phone: next }))
  appSettings = { ...appSettings, phone: phone.settings() }
  const usShops = createUsShops(scenario, () => appSettings.markets.includes('US'))
  let nextId = 100

  const listings = hasListings ? makeListings(scenario) : []
  const groups = groupSpecs.filter((g) => listings.some((l) => l.groupId === g.id))

  const run = (id: number, sourceCode: string, part: Partial<CollectionRunDto> = {}): CollectionRunDto => ({
    id, kind: 'focus', sourceCode, focusTargetId: 1, focusTargetName: 'Toyota hybrids 2018-2022', categoryCode: null, startedAt: ago(id * 17 * MINUTE), finishedAt: ago(id * 17 * MINUTE - 40_000), status: 'ok',
    stopReason: 'unchangedRun', firstPage: 1, lastPage: 2, pagesFetched: 2, totalPages: 178, itemsSeen: 60, newCount: 4, changedCount: 2, removedCount: 0, complete: false, error: null, ...part,
  })
  const runs: CollectionRunDto[] = !hasListings
    ? []
    : [
        run(1, 'myauto'),
        run(2, 'nbg', { kind: 'rates', focusTargetId: null, focusTargetName: null, stopReason: null, firstPage: null, lastPage: null, totalPages: null, pagesFetched: 1, itemsSeen: 3, newCount: 0, changedCount: 0 }),
        run(3, 'myhome', { kind: 'sweep', focusTargetId: 2, focusTargetName: '2-room flats in Vake', firstPage: 11, lastPage: 20, pagesFetched: 10, totalPages: 64, itemsSeen: 240, newCount: 180, stopReason: 'pageCap' }),
        run(4, 'ssge', { status: 'blocked', stopReason: 'blocked', error: 'HTTP 403 from home.ss.ge', itemsSeen: 0, newCount: 0, changedCount: 0, pagesFetched: 1, lastPage: 1 }),
        run(5, 'mymarket', { status: 'failed', stopReason: 'error', error: 'The request timed out after 30 seconds', itemsSeen: 0, newCount: 0, changedCount: 0 }),
      ]

  const sources: SourceDto[] = (
    [
      ['myauto', 'myauto.ge', 'https://www.myauto.ge', ['cars'], 'ok'],
      ['mymarket', 'mymarket.ge', 'https://www.mymarket.ge', ['electronics', 'general'], 'error'],
      ['myparts', 'myparts.ge', 'https://www.myparts.ge', ['parts'], 'ok'],
      ['ssge', 'ss.ge', 'https://home.ss.ge', ['real_estate'], 'blocked'],
      ['myhome', 'myhome.ge', 'https://www.myhome.ge', ['real_estate'], 'ok'],
      ['autopapa', 'autopapa.ge', 'https://autopapa.ge', ['cars'], 'ok'],
      ['nbg', 'National Bank of Georgia', 'https://nbg.gov.ge', [], 'ok'],
    ] as const
  ).map(([code, name, baseUrl, categories, health]): SourceDto => {
    const limited = today && code === 'ssge'
    const blocked = (hasListings && health === 'blocked') || (today && code !== 'nbg')
    return {
      code, name, baseUrl, connectorLevel: 1, categories: [...categories], enabled: true, minSecondsBetweenRequests: 3,
      blockedAt: blocked ? ago(68 * MINUTE) : null, blockedReason: blocked ? `HTTP 403 from ${name}` : null, blockedKind: limited ? 'rateLimited' : blocked ? 'refused' : null, retryAfter: limited ? ago(-16 * 60 * MINUTE) : null,
      dailyPageLimit: code === 'ssge' ? 10 : 30, pagesToday: hasListings ? 7 : 0, watchedPagesPerDay: code === 'ssge' ? 3 : 9, health: blocked ? 'blocked' : hasListings ? health : 'neverRun',
      listingCount: listings.filter((l) => l.sourceCode === code).length, lastRun: runs.find((r) => r.sourceCode === code) ?? null,
      lastSuccessAt: today ? (limited || code === 'nbg' ? ago(8 * 60 * MINUTE) : null) : hasListings ? ago(20 * MINUTE) : null, savedAt: listings.find((l) => l.sourceCode === code && l.savedAt)?.savedAt ?? null, errorsLast24h: hasListings && health === 'error' ? 2 : 0,
      group: code === 'nbg' ? 'other' : 'secondHand', readEveryDays: 1, shopItemCount: 0, notRecognisedCount: 0, roundDays: null, roundDoneOn: null, cutLists: 0,
      reader: null, own: false, sells: [], siteGoods: null, goods: 0, nextOn: null, needsYou: null, termsUrl: null, firstForMe: false, shopGroup: null, offBecause: null, troubleSince: null, moved: [], lastSeenOn: null, market: 'GE', abroad: null, ...NO_HEALTH,
    }
  })
  sources.unshift(...shops.sources())
  const siteChanges = createSiteChanges(sources)
  const health = createHealth(scenario, () => sources, () => appSettings, () => shops.priceCount(), () => listings.length, () => abroad.health())
  const niches = createNiches(scenario, shops.inside)
  const moves = createMoves(scenario, shops.inside)
  const gone = createGone(scenario)
  const timing = createTiming(scenario)
  const ideas = createIdeas(scenario, () => (handle('GET', '/api/flips').body as FlipsDto).summary)
  const importCosts = createImport(scenario, () => appSettings)
  const abroad = createAbroad(scenario, () => appSettings, importCosts.landed, usShops.reading)

  const rules: RuleDto[] = [
    { id: 5, name: 'Good deal', match: 'all', conditions: [{ signal: 'goodDeal' }], channel: 'telegram', enabled: true, isDefault: true, focusTargetIds: [1, 2, 3, 4], dealCount: full ? 4 : 0 },
    { id: 1, name: '12% or more below the normal price', match: 'all', conditions: [{ signal: 'belowMarketPct', value: 12 }], channel: 'telegram', enabled: true, isDefault: false, focusTargetIds: [1, 2, 3, 4], dealCount: full ? 5 : 0 },
    { id: 2, name: 'Price dropped twice in 14 days', match: 'all', conditions: [{ signal: 'priceDropCount', value: 2, days: 14 }], channel: 'telegram', enabled: true, isDefault: false, focusTargetIds: [1, 2, 3, 4], dealCount: full ? 2 : 0 },
    { id: 3, name: "Below myauto's own estimate", match: 'all', conditions: [{ signal: 'belowSiteEstimate' }], channel: 'telegram', enabled: true, isDefault: false, focusTargetIds: [1], dealCount: 0 },
    ...(full ? [{ id: 4, name: 'Private and fresh', match: 'any', conditions: [{ signal: 'sellerType', seller: 'private' }, { signal: 'firstSeenWithinHours', value: 2 }], channel: 'app', enabled: false, isDefault: false, focusTargetIds: [], dealCount: 0 } satisfies RuleDto] : []),
  ]

  const target = (id: number, name: string, categoryCode: string, sourceCodes: string[], filters: FocusTargetDto['filters'], ruleIds: number[], groupId: number): FocusTargetDto => ({
    id, name, category: kindOf(categoryCode), categoryCode, sourceCodes, filters, refreshMinutes: 60, ruleIds, alertsEnabled: true, active: !(full && id === 4),
    lastFocusRunAt: hasListings ? ago(17 * MINUTE) : null, nextFocusRunAt: today ? null : ago(hasListings ? -43 * MINUTE : MINUTE), matchCount: listings.filter((l) => l.groupId === groupId).length, newDealCount: 0,
    coverage: hasListings && !today
      ? sourceCodes.map((sourceCode) => ({
          sourceCode, pagesCovered: 20, totalPages: 178, totalCount: 5_321, percent: 11.2, pageCapPerDay: Math.floor(20 / sourceCodes.length),
          daysForFullPass: 9 * sourceCodes.length, lastSweepAt: ago(5 * 60 * MINUTE), lastFullPassAt: full ? ago(4 * DAY) : null, removalsDetected: sourceCode === 'myauto',
        }))
      : [],
  })
  let targets = [
    target(1, 'Toyota hybrids 2018-2022', 'cars', ['myauto'], { make: { in: ['Toyota'] }, fuel: { in: ['hybrid'] }, year: { min: 2018, max: 2022 }, price: { max: 25_000, currency: 'USD' }, customsCleared: { is: true } }, [5, 1, 2, 3], 1),
    target(2, '2-room flats in Vake', 'flats', ['myhome', 'ssge'], { city: { in: ['თბილისი'] }, district: { in: ['ვაკე'] }, rooms: { min: 2, max: 2 } }, [5, 1], 2),
    target(3, 'Apple phones', 'phones', ['mymarket'], { brand: { in: ['Apple'] } }, [1, 2], 3),
    target(4, 'Toyota parts', 'car-parts', ['myparts'], { make: { in: ['Toyota'] } }, [1, 2], 4),
  ]

  let profiles: CostProfileDto[] = ['cars', 'real_estate', 'parts', 'electronics', 'general'].map((category) => ({
    category,
    costs: full && category === 'cars' ? CAR_COSTS : [],
    costsSet: full && category === 'cars',
    negotiationPct: 5,
    minProfitGel: full && category === 'cars' ? 1000 : null,
  }))

  const resell = createResell(scenario, shops, () => profiles, niches.choices, (risk) => (abroad.usaOn() ? abroad.usaIdeas(risk) : null))
  shops.connect(resell)
  const sell = createSell(resell.flips, () => sources)
  const books = createBooks(scenario, resell.flips, (code) => catalog(true).categories.find((c) => c.code === code)?.label ?? code)

  const status = (): StatusDto => ({
    collectingSince: hasListings ? ago(Math.max(historyDays * DAY, today ? 9 * 60 * MINUTE : 40 * MINUTE)) : null, historyDays, minHistoryDays: appSettings.minHistoryDays, trendsState: full ? 'ok' : 'collecting',
    listingCount: listings.length, activeListingCount: listings.filter((l) => l.status === 'active').length, snapshotCount: listings.length * 3, runningJob: scenario === 'running' ? 'livecheck:1' : compared ? null : 'focus:1', queuedJobs: 0,
    usdRate: RATE, usdRateValidFrom: RATE_DAY(), usdRateDaysOld: 2, telegramConnected: phone.connected(), blockedSources: sources.filter((s) => s.blockedAt).map((s) => s.code),
    lastNewListingAt: today ? ago(8 * 60 * MINUTE) : hasListings ? ago(14 * MINUTE) : null, newDealCount: deals.filter((d) => d.status === 'new').length, databaseBytes: 10_200_000, lastBackupAt: hasListings ? ago(9 * 60 * MINUTE) : null, extensionFolder: 'C:\\ge-deal-tracker\\extension', readsSites: true, signIn: false, newShopFindCount: shops.newFinds(), shopPriceCount: shops.priceCount(),
    ...health.status(),
  })

  let deals: DealDto[] = !full
    ? []
    : [1, 11, 22, 21, 12].map((id, i): DealDto => {
        const listing = listings.find((l) => l.id === id)!
        const hit = (ruleId: number, reasons: Reason[]) => ({ dealId: id * 10 + ruleId, ruleId, ruleName: rules.find((r) => r.id === ruleId)!.name, focusTargetId: listing.groupId!, focusTargetName: targets[listing.groupId! - 1].name, firedAt: ago((i + 1) * 45 * MINUTE), priceGel: listing.priceGel!, reasons })
        return {
          listing, firedAt: ago((i + 1) * 45 * MINUTE), status: i < 2 ? 'new' : 'seen',
          hits: [hit(5, [reason({ signal: 'goodDeal', comparables: listing.valuation!.comparables })]), ...(i % 2 === 0 ? [hit(2, [reason({ signal: 'priceDropCount', value: 2, days: 14 })])] : [])],
        }
      })

  const alerts: AlertDto[] = !full
    ? []
    : [
        ...shops.alerts(),
        { id: 1, createdAt: ago(45 * MINUTE), kind: 'deal', channel: 'telegram', status: 'notSent', statusDetail: 'telegram_not_connected', code: null, listingId: 1, listingName: 'Toyota Prius 2016', reasons: [reason({ signal: 'belowMarketPct', value: 26, comparables: 38 })], sourceCode: null, text: 'Good deal\nToyota Prius 2016\n26% below 38 similar ones, which ask 17,900-21,300 GEL\nPrice: 15,200 GEL · Tbilisi', sentAt: null, shopProductId: null },
        { id: 2, createdAt: ago(68 * MINUTE), kind: 'health', channel: 'telegram', status: 'failed', statusDetail: 'HTTP 400', code: 'refused', listingId: null, listingName: null, reasons: [], sourceCode: 'ssge', text: 'ss.ge refused to answer. We stopped reading it. To go on, press "Continue reading" in Settings, Sites.', sentAt: null, shopProductId: null },
        { id: 3, createdAt: ago(3 * DAY), kind: 'deal', channel: 'telegram', status: 'sent', statusDetail: null, code: null, listingId: 11, listingName: '2-room flat, 61 m², Vake', reasons: [], sourceCode: null, text: 'იყიდება 2 ოთახიანი ბინა ვაკეში', sentAt: ago(3 * DAY), shopProductId: null },
      ]

  /** The plan of a listing, or of something the customer found. Costs that are given count for this one only. */
  function plan(spec: GroupSpec | undefined, item: Pick<ListingSummaryDto, 'priceGel' | 'areaM2' | 'category'>, own: CostItem[] | null, ownPrices: number): BuyPlanDto {
    const profile = profiles.find((p) => p.category === item.category)
    const costs = own ?? (profile?.costsSet ? profile.costs : null)
    const minProfitGel = profile?.costsSet ? profile.minProfitGel : null
    const v = item.priceGel === null ? null : !spec ? { ...notEnough, comparables: ownPrices } : scenario === 'early' ? notEnough : valuation(spec, item.priceGel, item.areaM2, costs, minProfitGel ?? 0)
    const judged = v?.marketPriceGel != null
    const group = spec && spec.id > 0 ? marketGroup(spec, compared) : null
    const amount = (c: CostItem) => (c.type === 'fixed' ? c.value : c.type === 'perM2' ? c.value * (item.areaM2 ?? 0) : (c.value / 100) * ((c.type === 'percentOfBuy' ? item.priceGel : v?.expectedResaleGel) ?? 0))
    return {
      valuation: v, verdict: v?.verdict ?? 'noPrice', minComparables: appSettings.minComparables, fromNeighbours: judged && spec?.id === 3 ? 4 : 0, askingGel: item.priceGel, suggestedListPriceGel: judged ? v.marketPriceGel : null,
      negotiationPct: 5, minProfitGel, marginPct: appSettings.marginPct, costs: (judged ? (costs ?? []) : []).map((c) => ({ name: c.name, amountGel: amount(c) })),
      resaleTime: group?.resaleTime ?? { state: 'notEnoughData', days: null, removedCount: 0 }, trend: group?.trend ?? { state: 'notEnoughData', pct: null },
      whereToSell: judged && spec && spec.id > 0 ? channels(spec, 'sell') : [],
      reasons: judged && v.belowMarketPct! > 5 ? [reason({ signal: 'belowMarketPct', value: v.belowMarketPct, comparables: v.comparables }), ...(full && 'firstSeen' in item ? [reason({ signal: 'priceDropCount', value: 2, days: 14 })] : [])] : [],
    }
  }

  const follow = ({ query, name, refreshMinutes, alerts: alertsEnabled }: FollowInputDto): FocusTargetDto => {
    const category = kindOf(query.categoryCode)
    const sourceCodes = sources.filter((s) => s.categories.includes(category)).map((s) => s.code)
    const added: FocusTargetDto = {
      id: nextId++, name, category, categoryCode: query.categoryCode, sourceCodes, filters: query.filters, refreshMinutes, ruleIds: [5], alertsEnabled, active: true, lastFocusRunAt: null, nextFocusRunAt: null, matchCount: 0, newDealCount: 0, coverage: [],
    }
    targets = [...targets, added]
    return added
  }

  const market = createMarket({
    listings, groups, sources, plan, follow, catalog: () => catalog(hasListings), marketGroup: (spec) => marketGroup(spec, compared), targets: () => targets, rotation: () => appSettings.rotationEnabled, running: scenario === 'running',
  })

  function listingDetail(id: number): ListingDetailDto | null {
    const listing = listings.find((l) => l.id === id)
    if (!listing) return null
    const spec = groupSpecs.find((g) => g.id === listing.groupId)
    const steps = full ? [1.12, 1.12, 1.06, 1.06, 1] : [1]
    return {
      listing,
      vin: listing.category === 'cars' ? 'JTDKBRFU0G3000000' : null,
      siteOrderDate: ago(DAY),
      sitePostedDate: listing.category === 'real_estate' ? ago(50 * DAY) : null,
      removedAt: listing.status === 'removed' ? ago(2 * DAY) : null,
      siteEstimate: listing.category === 'cars' ? { estimateGel: 19_400, minGel: 18_200, maxGel: 20_900 } : null,
      snapshots: listing.priceGel === null ? [] : steps.map((factor, i) => ({
        seenAt: full ? ago((steps.length - i) * 5 * DAY) : listing.lastSeen, reason: i === 0 ? 'first' : 'change', status: 'active', price: listing.price! * factor, currency: listing.currency,
        priceGel: listing.priceGel! * factor, priceUsd: listing.priceUsd! * factor, views: 60 + i * 55, promoted: false,
      })),
      market: spec ? marketGroup(spec, compared).latest : null,
      buyPlan: plan(spec, listing, null, 0),
      comparables: listings.filter((l) => l.groupId !== null && l.groupId === listing.groupId && l.id !== id).slice(0, 5),
      duplicates: id === 1 ? listings.filter((l) => l.id === 5) : [],
      versions: id === 11 ? [{ seenAt: ago(9 * DAY), title: 'ბინა ვაკეში', category: 'real_estate', categoryCode: 'flats', sellerType: 'private', city: 'თბილისი', areaM2: 60, attributes: listing.attributes }] : [],
      evidence: [
        { code: 'usdRate', sourceName: 'National Bank of Georgia', sourceUrl: 'https://nbg.gov.ge', state: 'found', effect: 'info', date: dayAgo(0), values: { rate: String(USD), changePct30: '-1.2' } },
        ...(listing.category === 'cars'
          ? [
              { code: 'siteEstimate', sourceName: 'myauto.ge', sourceUrl: null, state: 'found', effect: 'for', date: dayAgo(1), values: { min: '18200', max: '20900' } } as const,
              { code: 'recalls', sourceName: 'NHTSA (USA)', sourceUrl: 'https://www.nhtsa.gov', state: 'notChecked', effect: 'info', date: null, values: {} } as const,
            ]
          : []),
        ...(listing.category === 'real_estate' ? [{ code: 'tbilisiPriceIndex', sourceName: 'Geostat', sourceUrl: 'https://www.geostat.ge', state: 'found', effect: 'info', date: dayAgo(40), values: { period: '2026-Q3', changeYearPct: '5.86', changeQuarterPct: '1.5' } } as const] : []),
      ],
      checklist: market.checklist(`listing-${id}`, listing.category, listing.categoryCode), flipId: resell.flipOf(id),
    }
  }

  function queryListings(query: URLSearchParams) {
    const is = (key: string, value: string | null) => !query.get(key) || query.get(key) === value
    const found = listings.filter(
      (l) =>
        l.title.toLowerCase().includes((query.get('q') ?? '').toLowerCase()) && is('source', l.sourceCode) && is('category', l.category) && (!query.get('categoryCode') || codesBelow(query.get('categoryCode')!).has(l.categoryCode ?? '')) && is('city', l.city) && is('sellerType', l.sellerType) &&
        (query.get('dealType') || 'sale') === l.dealType && (query.get('status') === 'all' || (query.get('status') || 'active') === l.status) && is('groupId', String(l.groupId)) && is('focusTargetId', String(l.groupId)) &&
        (l.priceGel ?? 0) >= Number(query.get('priceMin') ?? 0) && (!query.get('priceMax') || (l.priceGel ?? Infinity) <= Number(query.get('priceMax'))),
    )
    if (query.get('sort') === 'score') found.sort((a, b) => (b.valuation?.score?.value ?? -1) - (a.valuation?.score?.value ?? -1))
    if (query.get('sort') === 'priceAsc') found.sort((a, b) => (a.priceGel ?? Infinity) - (b.priceGel ?? Infinity))
    const page = Number(query.get('page') || 1)
    const pageSize = 20
    return { items: found.slice((page - 1) * pageSize, page * pageSize), total: found.length, page, pageSize }
  }

  // ---- routes ----

  function handle(method: string, url: string, body?: unknown): MockResponse {
    if (scenario === 'error') return problem(500, 'The database does not answer.')
    const { pathname, searchParams: query } = new URL(url, 'http://mock')
    const [, resource, id, action, part] = pathname.replace(/^\/api/, '').split('/')
    const ok = (value: unknown): MockResponse => (value == null ? problem(404, 'Not found') : { status: 200, body: value })

    if (method === 'GET' && resource === 'brief') return ok(brief(scenario, query.get('period') === 'week' ? 'week' : 'day'))
    if (method === 'GET' && pathname === '/api/dashboards/today') {
      const asked = (path: string) => handle('GET', `/api${path}`).body
      return ok(todayOf(asked('/sources') as SourceDto[], asked('/flips') as FlipsDto, asked('/shops/targets') as ShopTargetDto[], moves.today()))
    }
    if (method === 'GET' && pathname === '/api/dashboards/money') {
      const days = query.get('days') ?? 'all'
      if (!['all', '30', '90'].includes(days)) return problem(400, 'Choose 30, 90 or all.')
      const set = new Set(profiles.filter((p) => p.costsSet).map((p) => p.category))
      return ok(moneyOf(handle('GET', '/api/flips').body as FlipsDto, niches.choices().money, set, days === 'all' ? null : Number(days)))
    }
    if (method === 'GET' && pathname === '/api/dashboards/health') return healthOf(scenario, handle('GET', '/api/sources').body as SourceDto[], query)
    const answer = usShops.handle(method, pathname.slice('/api'.length), query, body) ?? sell.handle(method, pathname.slice('/api'.length), body) ?? books.handle(method, pathname.slice('/api'.length), query, body) ?? phone.handle(method, pathname.slice('/api'.length), body) ?? gone.handle(method, pathname.slice('/api'.length), query) ?? timing.handle(method, pathname.slice('/api'.length), query) ?? ideas.handle(method, pathname.slice('/api'.length), query) ?? moves.handle(method, pathname.slice('/api'.length), query) ?? abroad.handle(method, pathname.slice('/api'.length), query, body, () => sources) ?? importCosts.handle(method, pathname.slice('/api'.length), body) ?? health.handle(method, pathname.slice('/api'.length)) ?? siteChanges.handle(method, resource, id, action, part, body) ?? resell.budget(method, pathname.slice('/api'.length), query, body) ?? niches.handle(method, resource, id, action, part, query, body) ?? shops.handle(method, pathname.slice('/api'.length), query, body) ?? resell.handle(method, resource, id, action, part, query, body) ?? market.handle(method, resource, id, action, query, body)
    if (answer) return answer

    if (method === 'GET') {
      switch (resource) {
        case 'status': return ok(status())
        case 'catalog': return ok(catalog(hasListings))
        case 'settings': return ok(appSettings)
        case 'sources': return ok(sources)
        case 'runs': return ok(runs.filter((r) => !query.get('source') || r.sourceCode === query.get('source')))
        case 'focus-targets': {
          const all = targets.map((x) => ({ ...x, newDealCount: deals.filter((d) => d.status === 'new' && d.hits[0].focusTargetId === x.id).length }))
          return ok(id ? all.find((x) => x.id === Number(id)) : all)
        }
        case 'listings': return ok(id ? listingDetail(Number(id)) : queryListings(query))
        case 'deals': return ok(deals.filter((d) => (query.get('status') ? d.status === query.get('status') : d.status !== 'dismissed') && (!query.get('category') || d.listing.category === query.get('category')) && (!query.get('focusTargetId') || d.hits[0].focusTargetId === Number(query.get('focusTargetId')))))
        case 'market': {
          if (!action) {
            const items = groups.filter((g) => (!query.get('category') || g.category === query.get('category')) && g.name.toLowerCase().includes((query.get('q') ?? '').toLowerCase())).map((g) => marketGroup(g, compared))
            return ok({ items, total: items.length, page: 1, pageSize: 50 })
          }
          const spec = groups.find((g) => g.id === Number(action))
          return ok(spec && { group: marketGroup(spec, compared), points: compared && !spec.few ? points(spec, Math.min(full ? 120 : 1, Number(query.get('days') ?? 180))) : [] })
        }
        case 'rules': return ok(rules)
        case 'alerts': return ok(alerts)
        case 'cost-profiles': return ok(profiles)
        default: return problem(404, 'Not found')
      }
    }

    switch (`${method} ${resource}`) {
      case 'PUT settings': appSettings = { ...(body as AppSettings), phone: appSettings.phone, usShops: appSettings.usShops }; return ok(appSettings)
      case 'PUT sources': return ok(Object.assign(sources.find((s) => s.code === id)!, body, { readEveryDays: (body as SourceUpdateDto).readEveryDays ?? sources.find((s) => s.code === id)!.readEveryDays }))
      case 'POST sources': return ok(Object.assign(sources.find((s) => s.code === id)!, { blockedAt: null, blockedReason: null, health: 'warning' }))
      case 'POST focus-targets': {
        if (action === 'run') return { status: 202, body: id === '3' ? { queued: false, reason: 'noSite' } : { queued: true, reason: null } }
        return problem(404, 'Not found')
      }
      case 'PUT focus-targets':
        if ((body as FocusTargetInputDto).name === 'bad') return problem(400, 'One or more validation errors occurred.', { name: ['This name is not allowed.'] })
        targets = targets.map((x) => (x.id === Number(id) ? { ...x, ...(body as FocusTargetInputDto) } : x)); return ok(targets.find((x) => x.id === Number(id)))
      case 'DELETE focus-targets': targets = targets.filter((x) => x.id !== Number(id)); return { status: 204 }
      case 'POST deals': deals = deals.map((d) => (d.status === 'new' && (body as DealsSeenDto).listingIds.includes(d.listing.id) ? { ...d, status: 'seen' } : d)); return { status: 204 }
      case 'PATCH deals': deals = deals.map((d) => (d.listing.id === Number(id) ? { ...d, ...(body as Pick<DealDto, 'status'>) } : d)); return { status: 204 }
      case 'POST rules': rules.push({ ...(body as RuleInputDto), id: nextId++, isDefault: false, focusTargetIds: [], dealCount: 0 }); return { status: 201, body: rules.at(-1) }
      case 'PUT rules': return ok(Object.assign(rules.find((r) => r.id === Number(id))!, body))
      case 'DELETE rules': rules.splice(rules.findIndex((r) => r.id === Number(id)), 1); return { status: 204 }
      case 'PUT cost-profiles': profiles = profiles.map((p) => (p.category === id ? { ...p, ...(body as CostProfileDto), costsSet: true } : p)); return ok(profiles.find((p) => p.category === id))
      default: return problem(404, 'Not found')
    }
  }

  return { handle: server ? createServer(handle) : handle }
}
