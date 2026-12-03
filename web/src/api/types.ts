// Mirrors src/GeDeals.Core/Dtos/*.cs and Model/JsonTypes.cs. ContractTests compares names, nullability and enum values.
// Amounts are GEL unless the name says otherwise. Percentages are 0-100 numbers.

/** ISO 8601 timestamp, UTC. */
export type DateTime = string
/** YYYY-MM-DD */
export type DateOnly = string

// ---- enums ----

export type ListingStatus = 'active' | 'removed'
export type DealType = 'sale' | 'rent' | 'unknown'
export type SellerType = 'private' | 'dealer' | 'unknown'
export type SnapshotReason = 'first' | 'change' | 'heartbeat'
export type RunKind =
  | 'focus'
  | 'sweep'
  | 'check'
  | 'rates'
  | 'catalog'
  | 'rotation'
  | 'liveCheck'
  | 'evidence'
export type RunStatus = 'running' | 'ok' | 'partial' | 'failed' | 'blocked' | 'interrupted'
export type StopReason =
  | 'endOfResults'
  | 'unchangedRun'
  | 'pageCap'
  | 'error'
  | 'blocked'
  | 'interrupted'
  | 'dailyLimit'
export type DataState = 'ok' | 'notEnoughData' | 'collecting'
export type Confidence = 'none' | 'low' | 'medium' | 'high'
export type GroupBasis = 'exact' | 'adjacent'
export type Verdict = 'buy' | 'negotiate' | 'checkFirst' | 'skip' | 'notEnoughData' | 'noPrice' | 'notValued'
export type WarningCode =
  | 'slowSeller'
  | 'fallingPrices'
  | 'fewComparables'
  | 'widePriceSpread'
  | 'suspiciousPrice'
  | 'customsNotCleared'
  | 'costsNotSet'
  | 'mixedBuildings'
  | 'maybeGone'
  | 'oldAd'
  | 'alikeByTitle'
  | 'detailNotSaid'
  | 'firstFloor'
  | 'lastFloor'
  | 'unknownMileage'
export type CostType = 'fixed' | 'percentOfBuy' | 'percentOfSell' | 'perM2'
export type MatchMode = 'all' | 'any'
export type RuleSignal =
  | 'belowMarketPct'
  | 'belowM2MedianPct'
  | 'belowSiteEstimate'
  | 'priceDropCount'
  | 'priceDropPct'
  | 'maxDaysOnMarket'
  | 'firstSeenWithinHours'
  | 'sellerType'
  | 'minNetProfitGel'
  | 'goodDeal'
export type AlertChannel = 'app' | 'telegram'
export type DealStatus = 'new' | 'seen' | 'dismissed'
export type AlertKind = 'deal' | 'health'
export type AlertStatus = 'sent' | 'notSent' | 'failed'
export type SourceHealth = 'ok' | 'warning' | 'error' | 'blocked' | 'off' | 'neverRun'
export type StopKind = 'refused' | 'rateLimited'
export type NotEnoughReason = 'tooFew' | 'tooDifferent' | 'notAlike'
export type PriceBasis = 'collected' | 'own' | 'both'
export type ItemSize = 'small' | 'medium' | 'large' | 'vehicle' | 'fixed'
export type MarketSight = 'visible' | 'partly' | 'notYet'
export type EmptyReason = 'siteStopped' | 'noSite' | 'notReadYet' | 'nothingFound'
export type KeepMode = 'once' | 'follow'
export type LiveCheckStatus = 'queued' | 'running' | 'done' | 'stopped' | 'failed'
export type EvidenceState = 'found' | 'notChecked'
export type EvidenceEffect = 'for' | 'against' | 'info'
export type ChecklistResult = 'ok' | 'problem'
export type FieldType = 'multi' | 'range' | 'bool' | 'price' | 'text'

// ---- shared ----

export interface PagedDto<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

/** Error body (RFC 9457). Validation errors are in `errors`, keyed by field. */
export interface ProblemDetails {
  title?: string
  status?: number
  detail?: string
  errors?: Record<string, string[]>
}

export interface ListingAttributes {
  make: string | null
  model: string | null
  year: number | null
  engine: number | null
  fuel: string | null
  gearbox: string | null
  mileage: number | null
  customsCleared: boolean | null
  rightHandDrive: boolean | null
  propertyType: string | null
  district: string | null
  rooms: number | null
  floor: number | null
  totalFloors: number | null
  buildingStatus: string | null
  partType: string | null
  subcategory: string | null
  brand: string | null
  storageGb: number | null
  condition: string | null
  size: string | null
  quantity: number | null
}

/** Only the members that fit the field type are set; the others are null or left out in requests. */
export interface FilterValue {
  in?: string[] | null
  min?: number | null
  max?: number | null
  currency?: string | null
  is?: boolean | null
  contains?: string | null
}

export interface RuleCondition {
  signal: RuleSignal
  value?: number | null
  days?: number | null
  seller?: SellerType | null
}

export interface Reason {
  signal: RuleSignal
  value: number | null
  threshold: number | null
  days: number | null
  comparables: number | null
  seller: SellerType | null
  text: string
}

export interface CostItem {
  name: string
  type: CostType
  value: number
  sellSourceCode?: string | null
}

export interface ActualCost {
  name: string
  amountGel: number
}

export interface AppSettings {
  sweepPagesPerDay: number
  focusMaxPages: number
  focusStopAfterUnchanged: number
  heartbeatHours: number
  directChecksPerSourcePerDay: number
  directCheckAfterDays: number
  minComparables: number
  comparableWindowDays: number
  minHistoryDays: number
  minRemovedForResaleTime: number
  firstOfferPct: number
  suspiciousBelowPct: number
  marginPct: number
  oldAdDays: number
  rotationEnabled: boolean
  liveCheckMaxPages: number
  telegramMaxPerRun: number
  messageLanguage: string
}

// ---- status ----

export interface StatusDto {
  collectingSince: DateTime | null
  historyDays: number
  minHistoryDays: number
  trendsState: DataState
  listingCount: number
  activeListingCount: number
  snapshotCount: number
  runningJob: string | null
  queuedJobs: number
  usdRate: number | null
  usdRateValidFrom: DateOnly | null
  telegramConnected: boolean
  blockedSources: string[]
  /** When the newest listing was first seen. */
  lastNewListingAt: DateTime | null
  /** Items found on the watch list that the customer has not seen yet. Not all of them are good deals. */
  newDealCount: number
  /** Size of the database on disk. */
  databaseBytes: number
  lastBackupAt: DateTime | null
}

// ---- catalog ----

export interface CatalogDto {
  categories: CategoryDto[]
  /** Where something is for sale now. The city field of a category also has what its sites offer, such as countries of cars. */
  cities: string[]
}

export interface CategoryDto {
  code: string
  labelKa: string
  labelEn: string
  valued: boolean
  sourceCodes: string[]
  fields: FieldDto[]
}

export interface FieldDto {
  key: string
  type: FieldType
  labelKa: string
  labelEn: string
  segment: boolean
  unit: string | null
  parentKey: string | null
  incompleteOn: string[]
  options: OptionDto[]
}

export interface OptionDto {
  value: string
  labelKa: string
  labelEn: string
  parentValue: string | null
}

// ---- sources ----

export interface SourceDto {
  code: string
  name: string
  baseUrl: string
  connectorLevel: number
  categories: string[]
  enabled: boolean
  minSecondsBetweenRequests: number
  blockedAt: DateTime | null
  blockedReason: string | null
  blockedKind: StopKind | null
  retryAfter: DateTime | null
  dailyPageLimit: number
  pagesToday: number
  /** The part of the daily limit for all watched products together: so often the app can look at this site. */
  watchedPagesPerDay: number
  health: SourceHealth
  listingCount: number
  lastRun: CollectionRunDto | null
  lastSuccessAt: DateTime | null
  errorsLast24h: number
}

export interface SourceUpdateDto {
  enabled: boolean
  minSecondsBetweenRequests: number
  dailyPageLimit: number
}

export interface CollectionRunDto {
  id: number
  kind: RunKind
  sourceCode: string
  focusTargetId: number | null
  focusTargetName: string | null
  categoryCode: string | null
  startedAt: DateTime
  finishedAt: DateTime | null
  status: RunStatus
  stopReason: StopReason | null
  firstPage: number | null
  lastPage: number | null
  pagesFetched: number
  totalPages: number | null
  itemsSeen: number
  newCount: number
  changedCount: number
  removedCount: number
  complete: boolean
  error: string | null
}

// ---- focus targets ----

export interface FocusTargetDto {
  id: number
  name: string
  category: string
  categoryCode: string | null
  sourceCodes: string[]
  filters: Record<string, FilterValue>
  refreshMinutes: number
  ruleIds: number[]
  alertsEnabled: boolean
  active: boolean
  lastFocusRunAt: DateTime | null
  nextFocusRunAt: DateTime | null
  matchCount: number
  newDealCount: number
  coverage: CoverageDto[]
}

export interface CoverageDto {
  sourceCode: string
  pagesCovered: number
  totalPages: number | null
  totalCount: number | null
  percent: number | null
  pageCapPerDay: number
  daysForFullPass: number | null
  lastSweepAt: DateTime | null
  lastFullPassAt: DateTime | null
  removalsDetected: boolean
}

export interface FocusTargetInputDto {
  name: string
  category: string
  categoryCode: string | null
  sourceCodes: string[]
  filters: Record<string, FilterValue>
  refreshMinutes: number
  ruleIds: number[]
  alertsEnabled: boolean
  active: boolean
}

export interface RunRequestDto {
  kind: RunKind
}

export interface RunQueuedDto {
  queued: boolean
  reason: string | null
}

// ---- listings ----

export interface ListingSummaryDto {
  id: number
  sourceCode: string
  url: string
  title: string
  category: string
  categoryCode: string | null
  dealType: DealType
  sellerType: SellerType
  city: string | null
  areaM2: number | null
  attributes: ListingAttributes
  status: ListingStatus
  price: number | null
  currency: string | null
  priceGel: number | null
  priceUsd: number | null
  pricePerM2Gel: number | null
  views: number | null
  promoted: boolean
  firstSeen: DateTime
  lastSeen: DateTime
  /** True posting date, only where the site gives one. */
  sitePostedDate: DateTime | null
  /** How often the same item is listed now, with this one. Lists show the cheapest. */
  copies: number
  groupId: number | null
  groupName: string | null
  valuation: ValuationDto | null
}

export interface ValuationDto {
  verdict: Verdict
  notEnoughReason: NotEnoughReason | null
  confidence: Confidence
  comparables: number
  marketPriceGel: number | null
  /** Half of the similar ones ask between low and high. */
  marketLowGel: number | null
  marketHighGel: number | null
  belowMarketPct: number | null
  expectedResaleGel: number | null
  /** Resale minus asking price: left for all costs and the profit. */
  roomGel: number | null
  costsGel: number | null
  costsSet: boolean
  netProfitGel: number | null
  totalCostGel: number | null
  maxBuyGel: number | null
  firstOfferGel: number | null
  roiPct: number | null
  score: ScoreDto | null
  warnings: WarningCode[]
}

export interface ScoreDto {
  value: number
  roiFactor: number
  speedFactor: number
  confidenceFactor: number
}

export interface SnapshotDto {
  seenAt: DateTime
  reason: SnapshotReason
  status: ListingStatus
  price: number | null
  currency: string | null
  priceGel: number | null
  priceUsd: number | null
  views: number | null
  promoted: boolean
}

export interface SiteEstimateDto {
  estimateGel: number | null
  minGel: number | null
  maxGel: number | null
}

export interface ListingDetailDto {
  listing: ListingSummaryDto
  vin: string | null
  siteOrderDate: DateTime | null
  sitePostedDate: DateTime | null
  removedAt: DateTime | null
  siteEstimate: SiteEstimateDto | null
  snapshots: SnapshotDto[]
  market: MarketPointDto | null
  buyPlan: BuyPlanDto
  comparables: ListingSummaryDto[]
  duplicates: ListingSummaryDto[]
  /** Title, category and attributes as they were, oldest first. */
  versions: ListingVersionDto[]
  evidence: EvidenceDto[]
  checklist: ChecklistItemDto[]
  /** The newest purchase made from this listing. */
  flipId: number | null
}

// ---- advisor ----

export interface ResaleTimeDto {
  state: DataState
  days: number | null
  removedCount: number
}

export interface TrendDto {
  state: DataState
  pct: number | null
}

export interface ChannelDto {
  sourceCode: string
  city: string | null
  sellerType: SellerType | null
  listingCount: number
  medianGel: number
  medianPerM2Gel: number | null
  expectedNetGel: number | null
  resaleTime: ResaleTimeDto
}

export interface PlanCostDto {
  name: string
  amountGel: number
}

export interface BuyPlanDto {
  valuation: ValuationDto | null
  verdict: Verdict
  minComparables: number
  /** How many of the similar ones are from the next year or size, because there were too few. */
  fromNeighbours: number
  askingGel: number | null
  suggestedListPriceGel: number | null
  negotiationPct: number
  minProfitGel: number | null
  /** Part of the buying price that must be left, also for costs that are not set. */
  marginPct: number
  costs: PlanCostDto[]
  resaleTime: ResaleTimeDto
  trend: TrendDto
  whereToSell: ChannelDto[]
  reasons: Reason[]
}

// ---- market ----

export interface MarketPointDto {
  day: DateOnly
  basis: GroupBasis
  comparables: number
  medianGel: number | null
  medianUsd: number | null
  p25Gel: number | null
  p75Gel: number | null
  medianPerM2Gel: number | null
  p25PerM2Gel: number | null
  p75PerM2Gel: number | null
  activeCount: number
  removedCount: number
  daysOnMarket: number | null
  confidence: Confidence
}

export interface MarketGroupDto {
  id: number
  name: string
  category: string
  city: string | null
  keyAttributes: ListingAttributes
  /** Active listings, one per item. On a product page and in a live check only those of the choice. */
  listingCount: number
  state: DataState
  /** Why there is no normal price; null when there is one. */
  notEnoughReason: NotEnoughReason | null
  /** Null when the group never had a normal price. */
  latest: MarketPointDto | null
  resaleTime: ResaleTimeDto
  trend: TrendDto
}

export interface MarketGroupDetailDto {
  group: MarketGroupDto
  points: MarketPointDto[]
}

// ---- rules, deals, alerts ----

export interface RuleDto {
  id: number
  name: string
  match: MatchMode
  conditions: RuleCondition[]
  channel: AlertChannel
  enabled: boolean
  isDefault: boolean
  focusTargetIds: number[]
  dealCount: number
}

export interface RuleInputDto {
  name: string
  match: MatchMode
  conditions: RuleCondition[]
  channel: AlertChannel
  enabled: boolean
}

export interface DealDto {
  listing: ListingSummaryDto
  firedAt: DateTime
  status: DealStatus
  hits: DealHitDto[]
}

export interface DealHitDto {
  dealId: number
  ruleId: number
  ruleName: string
  focusTargetId: number
  focusTargetName: string
  firedAt: DateTime
  priceGel: number
  reasons: Reason[]
}

export interface DealStatusInputDto {
  status: DealStatus
}

/** The new finds that were on the screen are no longer new. */
export interface DealsSeenDto {
  listingIds: number[]
}

export interface AlertDto {
  id: number
  createdAt: DateTime
  kind: AlertKind
  channel: AlertChannel
  status: AlertStatus
  statusDetail: string | null
  /** Health alerts: refused, rateLimited, failed or empty. */
  code: string | null
  listingId: number | null
  listingTitle: string | null
  sourceCode: string | null
  reasons: Reason[]
  text: string
  sentAt: DateTime | null
}

// ---- cost profiles, flips ----

export interface CostProfileDto {
  category: string
  costs: CostItem[]
  costsSet: boolean
  negotiationPct: number
  minProfitGel: number | null
}

export interface CostProfileInputDto {
  costs: CostItem[]
  negotiationPct: number
  minProfitGel: number | null
}

export interface FlipDto {
  id: number
  listingId: number | null
  title: string
  category: string
  buyPriceGel: number
  boughtAt: DateOnly
  boughtWhere: string | null
  actualCosts: ActualCost[]
  totalCostsGel: number
  sellPriceGel: number | null
  soldAt: DateOnly | null
  soldWhere: string | null
  notes: string | null
  marketPriceAtBuyGel: number | null
  expectedResaleGel: number | null
  expectedProfitGel: number | null
  realProfitGel: number | null
  roiPct: number | null
  daysHeld: number
}

export interface FlipInputDto {
  listingId: number | null
  title: string
  category: string
  buyPriceGel: number
  boughtAt: DateOnly
  boughtWhere: string | null
  actualCosts: ActualCost[]
  sellPriceGel: number | null
  soldAt: DateOnly | null
  soldWhere: string | null
  notes: string | null
}

export interface FlipsDto {
  items: FlipDto[]
  summary: FlipSummaryDto
}

export interface FlipSummaryDto {
  openCount: number
  soldCount: number
  investedOpenGel: number
  realProfitGel: number
  averageDaysHeld: number | null
  accuracy: FlipAccuracyDto[]
}

export interface FlipAccuracyDto {
  category: string
  count: number
  expectedProfitGel: number
  realProfitGel: number
  measuredNegotiationPct: number | null
}

// ---- categories, products, discovery, checking a deal, live check, evidence (MarketDtos.cs) ----

export interface CategoryTreeDto {
  /** The whole-market reading in total. Each node has its own switch too. */
  rotationEnabled: boolean
  /** Parents before children, in the order to show. */
  nodes: CategoryNodeDto[]
}

/** Counts and sight include everything below the node. */
export interface CategoryNodeDto {
  code: string
  parentCode: string | null
  /** The kind: which filter fields and costs apply. */
  category: string
  labelKa: string
  labelEn: string
  size: ItemSize
  /** Different kinds of things are below it: no product page, no filters, nothing to watch. Show its children and what discovery finds below it. */
  mixed: boolean
  sight: MarketSight
  listingCount: number
  goodDealCount: number
  checkFirstCount: number
  lastNewListingAt: DateTime | null
  /** This node's own switch. Off above it counts too. */
  rotationEnabled: boolean
  /** The sites for this kind of thing, also the stopped ones. */
  sites: CategorySiteDto[]
}

export interface CategorySiteDto {
  sourceCode: string
  /** Blocked, Off and so on, as in Sources. */
  health: SourceHealth
  /** False: the app does not know which category of the site this is, so it reads nothing for it there. */
  categoryKnown: boolean
  /** Pages read in the current pass of the slow reading. */
  pagesCovered: number
  totalPages: number | null
  totalCount: number | null
  /** Null when the site does not report a total. */
  percent: number | null
  /** At the speed allowed now; null when unknown, switched off or stopped. */
  daysForFullPass: number | null
  /** The newest successful reading of any kind: whole market, watched product or live check. */
  lastReadAt: DateTime | null
  lastFullPassAt: DateTime | null
  /** Only without an own category there: the place above this one that the site has as a whole. Chairs are in its "furniture". */
  widerCode: string | null
}

export interface CategoryUpdateDto {
  rotationEnabled: boolean
}

export interface SearchDto {
  /** What the words mean: a category with filters ("Toyota Prius 2016"). Also without a stored listing. */
  choices: ProductQuery[]
  /** At least one word fits, the most words first. */
  categories: CategoryNodeDto[]
  products: ProductSummaryDto[]
  listings: ListingSummaryDto[]
  /** The stored listing when the text is the address or number of one. */
  link: ListingSummaryDto | null
}

export interface ProductSummaryDto {
  id: number
  name: string
  category: string
  categoryCode: string
  /** Together with the category code they open the product page. */
  filters: Record<string, FilterValue>
  activeCount: number
  goodDealCount: number
  checkFirstCount: number
  lowestPriceGel: number | null
  lastSeen: DateTime | null
}

/** What similar ones ask. Half of them are between low and high. */
export interface PriceRangeDto {
  /** Which ones exactly: "Toyota Prius 2016, hybrid, 1.8 l, customs cleared". Always shown next to the amounts. */
  groupName: string
  lowGel: number
  typicalGel: number
  highGel: number
  /** Real estate: the three amounts are GEL per m². */
  perM2: boolean
  basis: PriceBasis
  comparables: number
  /** How many of them the customer entered. */
  ownComparables: number
  /** How many are from the next year or size, because there were too few. */
  fromNeighbours: number
  confidence: Confidence
}

/** One page for whatever the customer chose: a category, a product, or a product with more filters. */
export interface ProductViewDto {
  query: ProductQuery
  product: ProductSummaryDto | null
  /** Active items of the choice; one that is listed twice counts once. */
  listingCount: number
  /** How many of them have a price. */
  pricedCount: number
  /** How many of them have a normal price to compare with. */
  judgedCount: number
  /** Why there are no listings; null when there are some. */
  emptyReason: EmptyReason | null
  /** Why there is no normal price, also when there are listings. */
  notEnoughReason: NotEnoughReason | null
  sites: CategorySiteDto[]
  lastNewListingAt: DateTime | null
  /** Of the kind with the most listings in the choice, named in it. Null when the choice holds several products. */
  normalPrice: PriceRangeDto | null
  /** The highest price for that kind that still leaves the margin. Null without a normal price, and for real estate (it depends on the area). */
  mostToPayGel: number | null
  /** All kinds inside the choice (years, sizes, customs), the most listings first, up to 20. Each has its own price. */
  groups: MarketGroupDto[]
  /** The best 20, seen in the last days. */
  goodDeals: ListingSummaryDto[]
  goodDealsTotal: number
  /** Cheap but not proven, up to 20. Without any profit. Also those not seen for some days: show lastSeen. */
  checkFirst: ListingSummaryDto[]
  checkFirstTotal: number
  /** The best 20 of all other listings: only at a lower price, normal price, or nothing to compare with. */
  others: ListingSummaryDto[]
  whereToBuy: ChannelDto[]
  whereToSell: ChannelDto[]
  resaleTime: ResaleTimeDto
  trend: TrendDto
  /** Set when exactly this choice is followed. */
  focusTargetId: number | null
  /** The last live check of this choice, as long as its results exist. */
  recentCheck: LiveCheckDto | null
  ownPriceCount: number
  evidence: EvidenceDto[]
}

/** "Watch this": creates the focus target with the default rule. */
export interface FollowInputDto {
  query: ProductQuery
  name: string
  refreshMinutes: number
  alerts: boolean
}

export interface DiscoverDto {
  /** The best five of the whole market that fit the filters. */
  goodDeals: ListingSummaryDto[]
  goodDealsTotal: number
  /** The best five that are cheap but not proven. Also those not seen for some days: show lastSeen. */
  checkFirst: ListingSummaryDto[]
  checkFirstTotal: number
  /** Kinds of product with good deals first, best score first, then those with something to check. Up to 50. */
  products: DiscoverProductDto[]
  productsTotal: number
  /** The cheapest active listing there is, for "you need at least". */
  lowestPriceGel: number | null
  lastNewListingAt: DateTime | null
  /** False: every site is stopped or off, so nothing new arrives. */
  canReadAnySite: boolean
}

export interface DiscoverProductDto {
  product: ProductSummaryDto
  size: ItemSize
  goodDealCount: number
  checkFirstCount: number
  /** Median return of its good deals; null when there are only listings to check. */
  typicalReturnPct: number | null
  /** Price and costs of the cheapest good deal, or of the cheapest listing to check. */
  moneyNeededGel: number | null
  resaleTime: ResaleTimeDto
  confidence: Confidence
  /** 0 to 100, only for the order. Not shown. */
  score: number
  bestListing: ListingSummaryDto
}

export interface DealCheckDto {
  id: number
  createdAt: DateTime
  input: DealCheckInputDto
  category: string
  /** Verdict, most to pay, costs and profit, as for a collected listing. */
  plan: BuyPlanDto
  normalPrice: PriceRangeDto | null
  /** Collected listings it was compared with, closest price first, up to 20. */
  comparables: ListingSummaryDto[]
  /** The customer's own prices it was compared with. */
  ownPrices: OwnPriceDto[]
  evidence: EvidenceDto[]
  checklist: ChecklistItemDto[]
}

/** Costs for one item only. Null: the costs saved for the category. */
export interface PlanInputDto {
  costs: CostItem[] | null
}

export interface OwnPriceDto {
  id: number
  categoryCode: string
  title: string
  attributes: ListingAttributes
  city: string | null
  areaM2: number | null
  price: number
  currency: string
  priceGel: number
  sold: boolean
  seenOn: DateOnly
  place: string | null
}

export interface OwnPriceInputDto {
  categoryCode: string
  title: string
  attributes: ListingAttributes
  city: string | null
  areaM2: number | null
  price: number
  currency: string
  sold: boolean
  seenOn: DateOnly
  place: string | null
}

export interface LiveCheckEstimateDto {
  sites: LiveCheckSiteDto[]
  /** Most pages it will read. */
  pages: number
  /** About how long that takes. */
  seconds: number
  /** Finished less than 30 minutes ago: show it first and offer to check again. */
  recent: LiveCheckDto | null
}

export interface LiveCheckSiteDto {
  sourceCode: string
  pages: number
  /** Of the part of the day that is kept for live checks, not of the whole limit. */
  pagesLeftToday: number
  dailyPageLimit: number
  /** off, stopped, categoryUnknown or dailyLimit when pages is 0. */
  reason: string | null
}

export interface LiveCheckInputDto {
  query: ProductQuery
  name: string
  keep: KeepMode
  /** For Follow. Null: every hour. */
  refreshMinutes: number | null
  alerts: boolean
}

export interface LiveCheckDto {
  id: number
  query: ProductQuery
  name: string
  keep: KeepMode
  status: LiveCheckStatus
  createdAt: DateTime
  startedAt: DateTime | null
  finishedAt: DateTime | null
  /** When results that are not saved are removed. */
  expiresAt: DateTime | null
  sourceCodes: string[]
  currentSource: string | null
  pagesPlanned: number
  pagesRead: number
  listingsRead: number
  newCount: number
  /** refused, rateLimited, dailyLimit or failed, when a site did not give everything. */
  problem: string | null
  focusTargetId: number | null
}

/** Grows while the check runs. Listings that are not stored have the id 0 and open on the site only. */
export interface LiveCheckResultDto {
  check: LiveCheckDto
  /** Listings that pass all filters, also the price. */
  matchCount: number
  comparables: number
  normalPrice: PriceRangeDto | null
  notEnoughReason: NotEnoughReason | null
  mostToPayGel: number | null
  /** As on the product page. The id is 0 for a kind that is not stored. */
  groups: MarketGroupDto[]
  goodDeals: ListingSummaryDto[]
  checkFirst: ListingSummaryDto[]
  /** As on the product page: the ordinary offers among the matches. */
  others: ListingSummaryDto[]
}

/** Changes "Just this once" to "Save and follow" while the results exist. */
export interface KeepLiveCheckDto {
  refreshMinutes: number
  alerts: boolean
}

/** One fact from outside the marketplaces. The web app writes the sentence from the code and the values. */
export interface EvidenceDto {
  /** See TECHNICAL.md, section 7.9. */
  code: string
  sourceName: string
  sourceUrl: string | null
  state: EvidenceState
  effect: EvidenceEffect
  /** The day the fact is about or was read; null when not checked. */
  date: DateOnly | null
  values: Record<string, string>
}

export interface ChecklistItemDto {
  code: string
  labelKa: string
  labelEn: string
  url: string | null
  /** Null = not ticked. */
  result: ChecklistResult | null
  checkedAt: DateTime | null
}

export interface ChecklistTickDto {
  code: string
  /** Null removes the tick. */
  result: ChecklistResult | null
}

export interface ListingVersionDto {
  seenAt: DateTime
  title: string
  category: string
  categoryCode: string | null
  sellerType: SellerType
  city: string | null
  areaM2: number | null
  attributes: ListingAttributes
}

/** What the customer looks for: a category of the common tree and optional filters (keys of CategoryCatalog). */
export interface ProductQuery {
  categoryCode: string
  filters: Record<string, FilterValue>
}

/** What the customer tells about an item they found themselves. No seller data and no description. */
export interface DealCheckInputDto {
  categoryCode: string
  title: string
  attributes: ListingAttributes
  city: string | null
  areaM2: number | null
  price: number
  currency: string
  /** Only to find the item again. The app never opens it. */
  url: string | null
  vin: string | null
  /** For this item only. Null: the costs saved for the category. */
  costs: CostItem[] | null
}
