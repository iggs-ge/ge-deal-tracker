// Mirrors src/GeDeals.Core/Dtos/*.cs and Model/*.cs. ContractTests compares names, nullability and enum values.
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
  | 'import'
  | 'shop'
  | 'robots'
  | 'api'
  | 'apiToken'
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
  | 'wheelNotSaid'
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
export type AlertKind = 'deal' | 'health' | 'shopPrice'
export type AlertStatus = 'sent' | 'notSent' | 'failed'
export type SourceHealth = 'ok' | 'warning' | 'error' | 'blocked' | 'off' | 'neverRun'
export type SourceGroup = 'shop' | 'secondHand' | 'other' | 'abroad'
export type StopKind = 'refused' | 'rateLimited' | 'forbidden'
export type SiteTrouble = 'wrongPrices' | 'noPrices' | 'otherThings' | 'fewCards' | 'soldOut' | 'pageChanged' | 'noAnswer' | 'stopped' | 'readRules' | 'noRobots' | 'moved' | 'keyRefused'
export type RulesAnswer = 'read' | 'forbidden' | 'notSure'
export type LookStep = 'begun' | 'rules' | 'goods' | 'ready' | 'refused' | 'byHand' | 'failed'
export type ShopCodeKind = 'own' | 'maker' | 'barcode' | 'isbn'
export type ShopRowCondition = 'new' | 'opened' | 'used' | 'ad' | 'auction' | 'notSaid' | 'attribute'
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
  /** For some refusals, see `useErrorText`. */
  code?: string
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
  /** The root of another drive for a second copy of each daily backup, from GET /data/drives. Null: none. */
  backupCopyFolder: string | null
  /** Codes of the markets that are read: GE, US. */
  markets: string[]
  /** Products of the Georgian ideas looked for in the USA: 0, 25, 50 or 100. */
  abroadIdeaProducts: number
  /** What the owner said about the approval of a source abroad, by its code. */
  approvals: Record<string, SourceApproval>
  /** Import costs: forwarder, US side, weights per kind, which taxes the product page shows. */
  import: ImportSettings
  /** What goes to the phone by Telegram. Changed only through /telegram (docs/PLAN_0.13.md, section 7). */
  phone: PhoneSettings
  /** The books. Changed only through /books/status (docs/PLAN_0.13.md, section 8). */
  books: BooksSettings
  /** US shops. Changed only through /settings/us-shops (docs/PLAN_0.14.md, section 6.5). */
  usShops: UsShopSettings
}

// ---- the books (docs/PLAN_0.13.md, section 8) ----

/** What he says he is for the tax office. It changes only which limit notes show; it is never sent anywhere. */
export type SellerStatus = 'unknown' | 'notRegistered' | 'individual' | 'micro' | 'small' | 'vat'

export interface BooksSettings {
  status: SellerStatus
}

/** The sums of a month or a year. Planned purchases are in none. */
export interface BookSumsDto {
  boughtGel: number
  /** Costs of the purchases: counted in the month of the purchase. */
  itemCostsGel: number
  otherCostsGel: number
  /** Money in. */
  soldGel: number
  feesGel: number
  costOfSoldGel: number
  /** Money in − fees − cost of what sold − other costs. */
  resultGel: number
  /** Bought + item costs + other costs. */
  moneyOutGel: number
  piecesBought: number
  piecesSold: number
  medianDaysHeld: number | null
}

/** Only months with something in them. */
export interface BookMonthDto {
  /** 1 to 12. */
  month: number
  sums: BookSumsDto
}

export interface ReceiptDto {
  id: number
  flipId: number | null
  entryId: number | null
  /** The cleaned name he gave it: only a label. */
  fileName: string
  contentType: string
  sizeBytes: number
  addedAt: DateTime
}

/** transport, fees, ads, packaging, phone, other. */
export interface MoneyEntryDto {
  id: number
  day: DateOnly
  kind: string
  amountGel: number
  note: string | null
  receipts: ReceiptDto[]
}

export interface MoneyEntryInputDto {
  day: DateOnly
  kind: string
  amountGel: number
  note: string | null
}

export interface BooksDto {
  year: number
  /** This year first. */
  years: number[]
  empty: boolean
  totals: BookSumsDto
  months: BookMonthDto[]
  piecesHeld: number
  heldCostGel: number
  /** Today for this year, else the last day of the year. */
  heldOn: DateOnly
  entries: MoneyEntryDto[]
  status: SellerStatus
}

export interface BookGroupDto {
  name: string
  soldGel: number
  /** Before other costs. */
  resultGel: number
  piecesSold: number
}

export interface BooksYearDto {
  year: number
  empty: boolean
  totals: BookSumsDto
  months: BookMonthDto[]
  byKind: BookGroupDto[]
  byWhere: BookGroupDto[]
  piecesHeld: number
  heldCostGel: number
  heldOn: DateOnly
  purchases: number
  purchasesWithoutReceipt: number
  receipts: number
  keepUntilYear: number
  keepRule: SellerRuleDto
}

/** An official rule, as read on matsne.gov.ge. */
export interface SellerRuleDto {
  id: string
  topic: string
  rule: string
  articles: string
  link: string
  readIn: string
  checked: DateOnly
  /** Read over a year ago: check it again. */
  stale: boolean
}

/** vat, micro, small; business and filing are always there, folded. */
export interface LimitNoteDto {
  code: string
  warn: boolean
  folded: boolean
  salesGel: number | null
  limitGel: number | null
  rules: string[]
}

export interface LimitsDto {
  status: SellerStatus
  today: DateOnly
  salesLast12Gel: number
  last12From: DateOnly
  salesThisYearGel: number
  notes: LimitNoteDto[]
  rules: SellerRuleDto[]
}

export interface BooksStatusInputDto {
  status: SellerStatus
}

// ---- messages on the phone (docs/PLAN_0.13.md, section 7) ----

export type PhoneKind = 'drops' | 'chances' | 'sites' | 'brief' | 'hold'

export interface PhoneSettings {
  kinds: PhoneKind[]
  /** 10, 20 or 50. */
  perDay: number
  /** When the first kind was switched on: only alerts made after it are sent. */
  onSince: DateTime | null
}

export type TelegramLinkState = 'waiting' | 'linked' | 'expired' | 'webhook' | 'refused'

/** The token itself is never in an answer. */
export interface TelegramDto {
  tokenSet: boolean
  botName: string | null
  chatLinked: boolean
  /** The old part "Telegram" of the secrets file holds a token too. */
  oldPlaceSet: boolean
  kinds: PhoneKind[]
  perDay: number
  heldToday: number
  onSince: DateTime | null
  isCopy: boolean
  lastSent: DateTime | null
  lastError: string | null
}

export interface TelegramTokenInputDto {
  token: string
}

export interface TelegramBotDto {
  botName: string
}

export interface TelegramLinkDto {
  link: string
  until: DateTime
}

export interface TelegramLinkStateDto {
  state: TelegramLinkState
  secondsLeft: number
}

export interface TelegramKindsDto {
  kinds: PhoneKind[]
  perDay: number
}

export interface TelegramTestDto {
  sent: boolean
  error: string | null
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
  /** Where the extension of "Save this page" is on this PC. */
  extensionFolder: string
  /** False: the app was started without reading, so it looks at no site. */
  readsSites: boolean
  /** Messages of "My list" about shops that the customer has not seen yet. */
  newShopFindCount: number
  /** Prices of shops that we know, also old ones. */
  shopPriceCount: number
  lastRestoreCheckAt: DateTime | null
  lastRestoreCheckOk: boolean | null
  /** The last second copy of a daily backup that was written. */
  secondCopyAt: DateTime | null
  secondCopyFolder: string | null
  /** Days from usdRateValidFrom to today in Tbilisi. Null: no rate. */
  usdRateDaysOld: number | null
  /** Server mode: the app asks for a sign-in. On this PC false, and /api/me is never asked. */
  signIn: boolean
}

// ---- data health (docs/PLAN_0.10.md, section 8) ----

/** The whole database in one line. */
export interface DataHealthDto {
  /** Goods of shops with a price. */
  shopPrices: number
  /** Sites with goods that are offered now. */
  shops: number
  listings: number
  /** Of the goods offered now, seen in the last 7 days: their prices are current. Null without any. */
  seenIn7DaysPct: number | null
  /** The first day of our own history of shop prices. */
  historySince: DateOnly | null
  /** From this day a usual price can be known. */
  usualFrom: DateOnly | null
  products: number
  inTwoOrMoreShops: number
  needYou: number
  errors: number
  lastRestoreCheck: RestoreCheckDto | null
  restoreCheckRunning: boolean
  secondCopy: SecondCopyDto
  /** The markets abroad, also those that are off (docs/PLAN_0.11.md, section 9). Georgia is the rest of this answer. */
  markets: MarketHealthDto[]
}

export interface RestoreCheckDto {
  at: DateTime
  ok: boolean
  /** The name of the daily backup. */
  file: string
  /** Rows of each counted table in the restored copy. */
  counts: Record<string, number>
  /** Why it failed, or why it was not checked. */
  problem: string | null
}

export interface SecondCopyDto {
  /** The chosen drive. Null: none. */
  folder: string | null
  at: DateTime | null
  /** Since then each copy failed. */
  missingSince: DateTime | null
  problem: string | null
}

/** A drive that can hold the second copy. */
export interface DriveDto {
  root: string
  label: string
  freeBytes: number
  removable: boolean
}

// ---- catalog ----

export interface CatalogDto {
  categories: CategoryDto[]
  /** Where something is for sale now. The city field of a category also has what its sites offer, such as countries of cars. */
  cities: string[]
}

export interface CategoryDto {
  code: string
  label: string
  valued: boolean
  sourceCodes: string[]
  fields: FieldDto[]
}

export interface FieldDto {
  key: string
  type: FieldType
  label: string
  segment: boolean
  unit: string | null
  parentKey: string | null
  incompleteOn: string[]
  options: OptionDto[]
}

export interface OptionDto {
  value: string
  label: string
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
  /** When the user last saved a page of this site. */
  savedAt: DateTime | null
  errorsLast24h: number
  group: SourceGroup
  /** Shops only: 1, 2 or 7. */
  readEveryDays: number
  /** Shops only: prices that were read here, also old ones. */
  shopItemCount: number
  /** Shops only: those of which we know only roughly what they are. */
  notRecognisedCount: number
  /** Shops only: days until everything was read once, at this limit. Null: never. */
  roundDays: number | null
  /** Shops only: the day when the last round was complete. */
  roundDoneOn: DateOnly | null
  /** Shops only: lists that show only their first part. */
  cutLists: number
  /** The shop system, when no code of its own reads it. */
  reader: string | null
  /** Added by the customer. */
  own: boolean
  /** Codes of kinds. Empty: not said. */
  sells: string[]
  /** So many goods the shop says that it has. */
  siteGoods: number | null
  /** So many of them we know and did not see disappear. */
  goods: number
  /** The next day with a request. Null: never. */
  nextOn: DateOnly | null
  /** A person should look at it. */
  needsYou: SiteTrouble | null
  /** Its rules. */
  termsUrl: string | null
  firstForMe: boolean
  /** Of shop-sites.json: electronics, food and so on. Null: not a shop of the file. */
  shopGroup: string | null
  /** Off until the customer switches it on by itself: shopify (a decision of the owner), adults, noRobots (the customer said no). */
  offBecause: string | null
  /** The first day of the trouble in needsYou, when it is one of its pages. */
  troubleSince: DateOnly | null
  /** Its lists that the site sends to another address for good, and that are not left out. */
  moved: MovedListDto[]
  /** Shops only: the last day on which a price of it was seen. Its prices are current for 7 days from then. */
  lastSeenOn: DateOnly | null
  /** Of its goods offered now, seen in the last 7 days: their prices are current. Null without any. */
  seenIn7DaysPct: number | null
  unknownStockPct: number | null
  notRecognisedPct: number | null
  /** From the rows of the last two days. Null when they are missing. */
  newSinceYesterday: number | null
  /** Net: goods that came back count against it. */
  goneSinceYesterday: number | null
  /** The number that the site gives is not below what we read. */
  siteGoodsTrusted: boolean
  /** Our goods of the number that the site gives, only when it is trusted. */
  shareOfSitePct: number | null
  /** GE or US. */
  market: string
  /** Sources abroad only: access, approval, key and steps. Never the key itself. */
  abroad: AbroadSourceDto | null
}

/** A list of a shop that moved for good. */
export interface MovedListDto {
  /** Its key. */
  list: string
  /** The whole address it moved to. */
  to: string
  at: DateTime
  /** On another site, or without https: never followed, and the list is not read until it is left out. */
  otherSite: boolean
}

/** May a shop whose robots.txt is a web page be read as if it had none? */
export interface NoRobotsDto {
  yes: boolean
}

/** Many sites at once. Null: it stays. */
export interface SourcesUpdateDto {
  codes: string[]
  enabled: boolean | null
  firstForMe: boolean | null
}

/** How a site was before the change, for Undo. One that cannot be switched on is not in the answer. */
export interface SourceStateDto {
  code: string
  enabled: boolean
  firstForMe: boolean
}

// ---- add a shop ----

export interface LookStartDto {
  address: string
}

export interface RulesAnswerDto {
  answer: RulesAnswer
}

/** Sells: codes of kinds, empty for anything. Condition: new, used or notSaid. */
export interface LookSaveDto {
  sells: string[]
  codes: ShopCodeKind
  condition: ShopRowCondition
}

/** Price: in GEL, or in the currency. From: others of its variants cost more. */
export interface LookGood {
  title: string
  price: number
  currency: string
  oldPrice: number | null
  from: boolean
  code: string | null
}

/** A shop that the customer looks at. Asked and most: its requests. */
export interface LookDto {
  code: string
  baseUrl: string
  step: LookStep
  asked: number
  most: number
  since: DateOnly
  problem: string | null
  answer: RulesAnswer | null
  rulesUrl: string | null
  links: string[]
  sentences: string[]
  system: string | null
  goods: number | null
  pages: number | null
  preview: LookGood[]
}

export interface SourceUpdateDto {
  enabled: boolean
  minSecondsBetweenRequests: number
  dailyPageLimit: number
  /** Null: it stays. */
  readEveryDays: number | null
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
  /** Set when it was last seen by the user, who saved the page. Null when the app saw it last. */
  savedAt: DateTime | null
  /** True posting date, only where the site gives one. */
  sitePostedDate: DateTime | null
  /** How often the same item is listed now, with this one. Lists show the cheapest. */
  copies: number
  groupId: number | null
  groupName: string | null
  valuation: ValuationDto | null
  /** Its site stopped us and it was not seen for more than 3 days: the day it was seen last. It may be gone. */
  staleSince: DateOnly | null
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
  /** How many count for the normal price, also when they are too few. Listings from a page sorted by price do not. */
  comparables: number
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
  /** In English. */
  listingName: string | null
  sourceCode: string | null
  reasons: Reason[]
  text: string
  sentAt: DateTime | null
  shopProductId: number | null
  /** Messages of "Hold or sell" (codes breakEven and sellBy): the purchase. */
  flipId?: number | null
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
  /** Of what was sold, without its costs and the selling fee. Null before the first sale. */
  realProfitGel: number | null
  roiPct: number | null
  daysHeld: number
  shopProductId: number | null
  /** The buying price is for all of them. */
  pieces: number
  piecesLeft: number
  /** Not bought yet. It is in no sum. */
  planned: boolean
  /** For one piece. A number of the customer. */
  hopedPriceGel: number | null
  sellBy: DateOnly | null
  sellingFeePct: number
  /** Empty with a selling price: everything was sold at once. */
  sales: FlipSale[]
  evidence: ResellEvidence | null
  /** Each piece must bring at least so much. */
  breakEvenGel: number
  /** The cheapest shop now. Null: no current price, or no product of shops. */
  shopNow: ShopNowDto | null
  /** Shops ask less than the break-even. */
  belowBreakEven: boolean
  /** What private ads of the same model ask. Null: no product of shops. */
  secondHand?: SecondHandDto | null
  /** The price to ask for each piece: the middle of the ads. Null: we cannot say, or nothing is left. */
  askGel?: number | null
  /** If the pieces that are left sell at askGel, after the fee. Below 0: short of what was put in. */
  askLeftOverGel?: number | null
  /** If they sell at the careful price of secondHand. */
  carefulLeftOverGel?: number | null
  /** Facts of "Hold or sell". Only of a purchase with pieces left. */
  hold?: FlipHoldDto | null
}

/** Facts with their day, never advice (docs/PLAN_0.9.md, section 6). */
export interface FlipHoldDto {
  /** The cheapest daily price of shops on the day of the purchase, or its own price each. */
  boughtDayPrice: number
  /** The lower of the break-even and boughtDayPrice. */
  line: number
  /** The cheapest shop now asks less than line. */
  belowLine: boolean
  lowestSinceBought: boolean
  direction: HoldDirection
  /** 14 days ago. Null unless the direction is known. */
  from: number | null
  /** Today. Null: no price of shops is known. */
  to: number | null
  /** With tooEarly: when it can be said. Null: nobody knows when. */
  judgeOn: DateOnly | null
  /** Below 0: past the day he gave. Null: no day. */
  daysLeft: number | null
  daysHeld: number
  tiedUpLeft: number
  /** 1 is the first to look at. */
  order: number
}

export type HoldDirection = 'rising' | 'steady' | 'falling' | 'tooEarly'

export interface FlipInputDto {
  listingId: number | null
  title: string
  category: string
  buyPriceGel: number
  boughtAt: DateOnly
  boughtWhere: string | null
  actualCosts: ActualCost[]
  /** Not used when there are single sales: those decide. */
  sellPriceGel: number | null
  soldAt: DateOnly | null
  soldWhere: string | null
  notes: string | null
  shopProductId?: number | null
  pieces?: number
  planned?: boolean
  hopedPriceGel?: number | null
  sellBy?: DateOnly | null
  sellingFeePct?: number
  /** Why it is bought. Only used when creating. */
  evidence?: ResellEvidence | null
  /** Only used when creating: follow the product in "My list". */
  track?: boolean
}

export interface FlipSaleInputDto {
  day: DateOnly
  pieces: number
  /** Received for all these pieces, before the fee. */
  amountGel: number
  where?: string | null
}

/** A plan becomes a purchase. */
export interface FlipBuyInputDto {
  day: DateOnly
  /** For all pieces. Null: as planned. */
  buyPriceGel?: number | null
  where?: string | null
  track?: boolean
}

export interface FlipsDto {
  items: FlipDto[]
  summary: FlipSummaryDto
}

/** Plans are in none of these numbers. */
export interface FlipSummaryDto {
  openCount: number
  soldCount: number
  /** In the pieces that are not sold. */
  investedOpenGel: number
  /** Of everything that was sold, also of a part. */
  realProfitGel: number
  averageDaysHeld: number | null
  accuracy: FlipAccuracyDto[]
  /** How purchases ended that were made for one reason, from 5 on. */
  reasons: FlipReasonDto[]
}

export interface FlipReasonDto {
  code: ResellReason
  count: number
  /** So many brought more than they cost. */
  better: number
}

export interface FlipAccuracyDto {
  category: string
  count: number
  expectedProfitGel: number
  realProfitGel: number
  measuredNegotiationPct: number | null
}

// ---- buy to resell (ResellDtos.cs). Differences between prices, never a forecast. ----

/** Why a price is an idea, the strongest first. Season, used and shopSays are lines only and never the reason. */
export type ResellReason = 'otherShop' | 'ownHistory' | 'seenBefore' | 'used' | 'season' | 'shopSays'
/** What speaks against an idea, the most important first. */
export type ResellDoubt = 'buyerCanToo' | 'saleIsOn' | 'oneShop' | 'priceOld' | 'bestBefore' | 'sizeNotKnown' | 'newerComes' | 'warranty' | 'perhapsElsewhere' | 'farApart' | 'sameShopNow' | 'usedBelow'

export interface ResellEvidence {
  code: ResellReason
  /** What it is compared with. */
  amountGel: number | null
  /** Name of the shop or site. */
  source: string | null
  /** When this was seen, or the first day with this price. */
  day: DateOnly | null
  /** The last day with this price, when there were several. */
  until: DateOnly | null
  /** Key of the niche that the plan came from. */
  niche?: string | null
  /** The budget that the plan came from: "2026-12-06/1". */
  mix?: string | null
  /** Where the plan hoped to sell: shop or secondHand. */
  exit?: string | null
}

export interface FlipSale {
  day: DateOnly
  pieces: number
  /** Received for all these pieces, before the fee. */
  amountGel: number
  where: string | null
}

export interface ResellIdeasDto {
  ideas: ResellIdeaDto[]
  /** Ideas of all pages. */
  total: number
  page: number
  pageSize: number
  /** The difference is so large that it may be another thing. The customer can answer. */
  toCheck: ResellIdeaDto[]
  /** With no idea at all: for how much money there are some. */
  next: ResellNextDto | null
  /** The day of the first price that we read. Null: none yet. */
  historySince: DateOnly | null
  /** Goods whose prices in all shops we have read, of toLookAt. */
  lookedAt: number
  toLookAt: number
  /** When the others will be read, roughly. Null: we cannot say. */
  lookedAllOn: DateOnly | null
  /** The customer has set costs for goods of shops. Without them the break-even has none. */
  costsSet: boolean
}

export interface ResellIdeaDto {
  /** The price to buy at. */
  line: ShopLineDto
  /** What it is compared with. Never above what another shop asks. */
  reference: number
  difference: number
  differencePct: number
  /** At least so much for one piece, with the costs and the fee of the customer. */
  breakEven: number
  /** The reason first, then everything else that we know. */
  evidence: ResellEvidence[]
  /** At most three. */
  against: ResellDoubtDto[]
  /** Second-hand category of a purchase of this. */
  category: string
  tracked: boolean
  /** Of phones, tablets and smart watches only. A line, never the reference. */
  secondHand?: SecondHandDto | null
  /** Goes fast or goes slow, when its kind has that verdict (docs/PLAN_0.13.md, section 5.1). */
  speed?: GoneSpeedDto | null
}

/** What used ones of the same model are asked for (docs/PLAN_0.9.md, section 5). Asked prices, never "sold for". The numbers are of private ads only, and only when known. */
export interface SecondHandDto {
  state: SecondHandState
  /** Private ads of the same model that count. */
  count: number
  /** Ads needed for a price. */
  needed: number
  /** Sites of the ads. */
  sources: string[]
  /** Lower quartile. */
  low: number | null
  /** Median: the price to ask. */
  middle: number | null
  /** Upper quartile. */
  high: number | null
  /** The careful selling price: the lower quartile less the negotiation. */
  price: number | null
  negotiationPct: number
  /** Used ones that shops sell with a warranty. Never in the numbers above. */
  shopUsed: ShopUsedLineDto | null
}

/** Known: a price. TooFew: fewer ads than needed. Spread: the middle half spreads too widely. NotComparable: not a phone, tablet or watch. */
export type SecondHandState = 'known' | 'tooFew' | 'spread' | 'notComparable'

export interface ShopUsedLineDto {
  /** The cheapest. */
  from: number
  count: number
  /** The cheapest first. */
  shops: string[]
}

export interface ResellDoubtDto {
  code: ResellDoubt
  /** Of priceOld: since the last look. */
  days: number | null
}

export interface ResellNextDto {
  money: number
  count: number
}

// ---- spend my budget (BudgetDtos.cs, docs/PLAN_0.9.md, section 4). Differences between asked prices, never a forecast or a profit. ----

/** morePieces: one more piece of a good that is a line already costs more than the money left. */
export type BudgetLimit = 'money' | 'kind' | 'shop' | 'morePieces' | 'arrivesLate'
/** normal or open: the next risk. noLimits: 100% in one kind and one shop. */
export type BudgetMore = 'normal' | 'open' | 'noLimits'

export interface BudgetDto {
  /** The most left over for each lari first. */
  lines: BudgetLineDto[]
  tiedUp: number
  /** If each piece sells at the price shown, after costs and the fee. */
  leftOver: number
  notPlaced: number
  /** Ideas that a rule held back. Empty: no more ideas pass the risk. */
  notPlacedWhy: BudgetWhyDto[]
  more: BudgetMoreDto[]
  /** With no line: the next amount that would place something. */
  next: ResellNextDto | null
  /** Current goods that two or more shops sell, of ofGoods. */
  compared: number
  ofGoods: number
  costsSet: boolean
  historySince: DateOnly | null
  /** From this day our own history can judge a price. Null: no price yet, or the day is not ahead any more. */
  earlyFrom: DateOnly | null
  choices: NicheChoices
  /** Sites that have a cost of their own in Costs. */
  boards: BudgetBoardDto[]
  /** Products left out of this mix. */
  without: number[]
  /** "Careful" sells for so much less than the other shop asks. */
  negotiationPct: number
  /** False: nothing to buy today at all. */
  anyIdea: boolean
  /** "Include the USA". Null: the USA is switched off. The lines, sums and reasons above count its lines too. */
  usa: BudgetUsaDto | null
}

/** The USA in the budget. Each line is one parcel, taxed as goods to resell. */
export interface BudgetUsaDto {
  /** The switch "Include the USA" is on. Off: nothing below is worked out. */
  included: boolean
  lines: BudgetUsaLineDto[]
  /** Ideas that would arrive less than 7 days before the day to sell by: not placed. */
  late: BudgetLateDto[]
  /** Ideas whose one piece, landed, costs more than the money: not placed. */
  tooDear: BudgetDearDto[]
  /** US offers that may be used for ideas now. */
  compared: number
  /** Of them paired with a Georgian product. */
  paired: number
  /** The first day of the dollar rate. Null: no rate, so no US line. */
  rateDay: DateOnly | null
}

/** One good from the USA in the mix: so many pieces in one parcel. */
export interface BudgetUsaLineDto {
  idea: ImportIdeaDto
  pieces: number
  /** The landed cost to resell of all pieces as one parcel: one state fee and one clearance. */
  parcel: LandedDto
  tiedUp: number
  /** What each piece must bring. */
  sell: number
  sellLessPct: number
  breakEven: number
  /** If all pieces sell at sell. Never a profit. */
  leftOver: number
  ratio: number
  sellBy: DateOnly
  costsGel: number
  sellingFeePct: number
}

export interface BudgetDearDto {
  productId: number
  name: string
  /** One piece landed to resell, with the saved costs. */
  onePiece: number
  /** The money of the budget. */
  money: number
}

export interface BudgetLateDto {
  productId: number
  name: string
  /** At the latest, if bought today. */
  arrives: DateOnly
  /** It would have to arrive by this day: 7 days before the day to sell by. */
  latest: DateOnly
}

export interface BudgetLineDto {
  idea: ResellIdeaDto
  pieces: number
  /** All pieces with their costs. */
  tiedUp: number
  /** What each piece must bring for leftOver. */
  sell: number
  /** Where the selling price comes from. */
  sellFrom: ResellEvidence
  /** So much less than sellFrom asks. 0: just that. */
  sellLessPct: number
  breakEven: number
  leftOver: number
  /** Left over for each 100 lari tied up. */
  ratio: number
  sellBy: DateOnly
  costsGel: number
  sellingFeePct: number
  /** Too early to judge this price: the first day that we read it plus 14 days. Null: it can be judged, or that day is not ahead any more. */
  judgeOn: DateOnly | null
}

export interface BudgetWhyDto {
  code: BudgetLimit
  count: number
  /** The least that one more piece of them would tie up. */
  from: number
}

export interface BudgetMoreDto {
  code: BudgetMore
  /** Goods that are not in the mix now. */
  count: number
  examples: BudgetExampleDto[]
}

export interface BudgetExampleDto {
  productId: number
  name: string
  price: number
  shop: string
}

export interface BudgetBoardDto {
  code: string
  name: string
}

export interface BudgetPlansInputDto {
  choices: NicheChoices
  /** As the page showed them. */
  lines: BudgetPickDto[]
  without?: number[] | null
}

export interface BudgetPickDto {
  /** The Georgian price. 0 for a line from the USA. */
  itemId: number
  /** The US offer of a line from the USA. Null: a Georgian line. */
  offerId: number | null
  pieces: number
  /** For one piece. */
  price: number
  /** For one piece, as the page showed it. */
  sell: number
}

export interface BudgetPlansDto {
  /** For Undo. When nothing was new: the mix that has these lines already. */
  mix: string
  flipIds: number[]
  /** Lines that were already plans of a mix of today, with the same pieces and price. They are not saved again. */
  already: number
}

export interface ResaleSumInputDto {
  shopProductId: number | null
  category: string
  pieces: number
  /** For one piece. */
  priceEachGel: number
  /** For all pieces. Null: worked out from the saved costs of the category. */
  costsGel?: number | null
  /** Null: from the saved costs. */
  sellingFeePct?: number | null
  /** For one piece. A number of the customer. */
  hopedPriceGel?: number | null
  buyOn?: DateOnly | null
  sellBy?: DateOnly | null
}

export interface ResaleSumDto {
  tiedUp: number
  /** Each must bring at least so much. */
  breakEven: number
  /** When each brings the hoped price. Null without one. */
  leftOver: number | null
  /** From buying to selling. */
  days: number | null
  sellingFeePct: number
  /** Of the saved costs, worked out for these pieces. */
  costs: ActualCost[]
  /** Saved costs that this sum leaves out: per m², or only when selling on one site. */
  notCounted: CostItem[]
  costsSet: boolean
  /** The cheapest first. */
  shopsNow: ShopNowDto[]
  /** Known prices for the hoped one. None is above what a shop asks now. */
  choices: ResellEvidence[]
}

export interface ShopNowDto {
  shopName: string
  price: number
  seenOn: DateOnly
}

export interface SeasonsDto {
  /** The newest month in the numbers: "2026-11". Null without numbers. */
  month: string | null
  seasons: SeasonDto[]
}

/** Average of the whole country over many years (Geostat). It describes the past. */
export interface SeasonDto {
  kindCode: string
  kindName: string
  /** As Geostat writes it. A kind can have several. */
  name: string
  /** January to December, 100 is the highest. */
  levels: number[]
  /** 1 to 12. */
  lowest: number
  highest: number
  /** From the lowest to the highest. */
  pct: number
  years: number
  /** False: hardly any season. */
  clear: boolean
}

// ---- the money brief (BriefDtos.cs, docs/PLAN_0.9.md, section 8): it puts together what other pages say, and adds no judgement ----

export type BriefPeriod = 'day' | 'week'

/** What changed that can make or lose money since `since`. Stored once a day and period, the same all day. */
export interface BriefDto {
  day: DateOnly
  period: BriefPeriod
  /** Day: the day of the last brief, or yesterday. Week: 7 days ago. */
  since: DateOnly
  madeAt: DateTime
  /** Of the saved budget choices. */
  money: number
  /** New since the last brief, the largest left-over first, at most 5. */
  chances: BriefChanceDto[]
  moreChances: number
  /** Below the line, past the day he gave, or falling. At most 10. */
  holdings: BriefHoldingDto[]
  /** Met or lost a sign, or moved between Begin, Watch and Early. At most 5. */
  niches: BriefNicheDto[]
  /** Messages of My list, the newest first. At most 5. */
  list: BriefListDto[]
  judgedToday: BriefJudgedDto[]
  /** Sites with a trouble that began in the period. */
  stopped: number
  /** The first 3 of them. */
  stoppedNames: string[]
  season: BriefSeasonDto | null
  /** Nothing changed that touches his money. The season does not count. */
  empty: boolean
}

export interface BriefChanceDto {
  productId: number
  title: string
  shop: string
  price: number
  /** The price that leftOver is worked out with. */
  sell: number
  leftOver: number
  /** False: leftOver is before costs. */
  costsSet: boolean
  /** The first doubt, as the page of the budget says it. */
  doubt: ResellDoubtDto | null
}

export interface BriefHoldingDto {
  flipId: number
  title: string
  piecesLeft: number
  breakEvenGel: number
  sellBy: DateOnly | null
  shopNow: ShopNowDto | null
  hold: FlipHoldDto
}

export type NicheState = 'begin' | 'watch' | 'early'

export interface BriefNicheDto {
  key: string
  name: string
  /** Null: in none of the three. */
  was: NicheState | null
  now: NicheState | null
  gained: NicheSignCode[]
  lost: NicheSignCode[]
}

export interface BriefListDto {
  alertId: number
  /** fall, look, month, or null. */
  code: string | null
  /** The name on the first line. */
  text: string
  shopProductId: number | null
  at: DateTime
}

export type BriefJudged = 'ownUsual' | 'pricechekAll' | 'nicheSign'

export interface BriefJudgedDto {
  what: BriefJudged
  day: DateOnly
  sign: NicheSignCode | null
  niches: number
}

export interface BriefSeasonDto {
  season: SeasonDto
  /** Its lowest month is this or the next one. False: it is at its highest now. */
  buyNow: boolean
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
  label: string
  /** The Georgian name, to look for it in the titles of a wider category. */
  labelKa: string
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
  /** When the user last saved a listing of this place there. */
  savedAt: DateTime | null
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
  /** When there are no listings: how many there would be without the words in the title. */
  withoutWordsCount: number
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
  /** Good deals and things to check first that cost more than the budget. */
  aboveBudget: number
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
  /** False: the return is the room before all costs, and the money needed has the margin instead of them. */
  costsSet: boolean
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
  label: string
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

// ---- "Save this page": sent by the extension, not by this app (docs/TECHNICAL.md, section 4.15) ----

export type JsonObject = Record<string, unknown>
export type PageImportPer = 'm2' | 'time'
export type PageImportState = 'new' | 'changed' | 'unchanged'

export interface PageImportInputDto {
  url: string
  store: boolean
  pricePage: boolean | null
  items: PageImportItemDto[]
}

export interface PageImportItemDto {
  id: string
  shown: PageImportAmountDto[]
  data: JsonObject | null
  facts: PageImportFactsDto | null
}

export interface PageImportAmountDto {
  amount: number | null
  currency: string
  per: PageImportPer | null
}

export interface PageImportFactsDto {
  title: string | null
  year: number | null
  mileage: number | null
  engine: number | null
  fuel: string | null
  gearbox: string | null
  customsCleared: boolean | null
  rightHandDrive: boolean | null
}

export interface PageImportDto {
  sourceCode: string
  stored: boolean
  listings: PageImportListingDto[]
  skipped: Record<string, number>
  pricePage: boolean | null
  pricePageDetected: boolean
}

export interface PageImportListingDto {
  id: number | null
  externalId: string
  /** In English. */
  name: string
  /** As on the site. */
  title: string
  price: number
  currency: string
  state: PageImportState
  oldPrice: number | null
  oldCurrency: string | null
  /** As it is stored now. */
  counts: PageImportCountDto
}

export interface PageImportCountDto {
  externalId: string
  /** Its price is one of those that make the normal price. */
  counts: boolean
  /** Because the user saved it then as "not sorted by price". */
  savedAt: DateTime | null
}

/** "Save this page" for a shop. Only the extension sends it. */
export interface ShopPageInputDto {
  url: string
  store: boolean
  items: JsonObject[]
  meta: Record<string, string>
  shown: ShopShownDto[]
  kindCode: string | null
  priceFor: PriceFor | null
  rulesSeen: boolean
  /** Follow it in "My list". Only with store. */
  track?: boolean
}

export interface ShopShownDto {
  amount: number
  monthly: boolean
  crossedOut: boolean
  letterSize: number
}

export interface ShopPageDto {
  stored: boolean
  shopName: string
  newShop: boolean
  privateUse: boolean
  name: string
  title: string
  brand: string | null
  barcode: string | null
  makerCode: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  price: number
  priceFor: PriceFor | null
  kindCode: string
  kindName: string
  productId: number | null
}

export interface PageImportTakeBackDto {
  url: string
  items: PageImportTakeBackItemDto[]
}

export interface PageImportTakeBackItemDto {
  id: string
  savedAt: DateTime
}

// ---- shops ----
// New goods (docs/TECHNICAL_SHOPS.md). Days are Tbilisi days, all prices are in lari.

/** What one price buys. Only prices for the same are ever compared. */
/** NotSaid: a metre, a square metre or a roll, and the shop does not say which. It is compared with nothing. */
export type PriceFor = 'piece' | 'kg' | 'litre' | 'm2' | 'set' | 'notSaid'
/** Where a price counts and where it was read. The customer sees it at each price. */
export type ShopPlace =
  | 'online'
  | 'onlineOnly'
  | 'branchOnly'
  | 'chainOffer'
  | 'seenOnPricechek'
  | 'saved'
  | 'typed'
export type ShopStock = 'unknown' | 'inStock' | 'low' | 'soldOut'
export type ShopAudience = 'women' | 'men' | 'children' | 'unisex'
export type ShopSizeType = 'clothes' | 'shoes'
/** In the order of the questions (docs/PRODUCT_SHOPS.md, section 4.1). GoodPrice is never said because of what the shop says. */
export type ShopVerdict =
  | 'checkFirst'
  | 'cheaperElsewhere'
  | 'goodPrice'
  | 'lowestSeen'
  | 'aboveUsual'
  | 'normal'
  | 'tooEarly'
export type ShopFactCode =
  | 'checkShop'
  | 'checkUsual'
  | 'checkEarlier'
  | 'cheaperAt'
  | 'belowUsual'
  | 'belowShops'
  | 'usual'
  | 'lowestSeen'
  | 'sinceDay'
  | 'alreadyReduced'
  | 'cheapestOf'
  | 'unitBelowKind'
  | 'sawFall'
  | 'raisedBefore'
  | 'earlierOnPricechek'
  | 'shopSays'
  | 'doubtfulOther'
  | 'cheaperNotInSize'
  | 'offerEnded'
  | 'farFromKind'
/** Where a line stands in a list. Only the first two have a price that can be compared. */
export type ShopSection = 'current' | 'otherUnit' | 'noSize' | 'old' | 'soldOut'
export type ShopLinkTo = 'shop' | 'ekalata' | 'pricechek' | 'none'
/** OneShop: we know only one price. Question: is it the same thing? */
export type ShopResellState = 'ok' | 'oneShop' | 'question' | 'privateUse'
export type ShopStoreState = 'ok' | 'doesNotKeep' | 'noUsualPrice' | 'notCheaper' | 'noPrice'
/** Why a price counts or not. Ended: what it costs since then is not known. Gone: the site does not offer it any more. */
export type ShopState = 'current' | 'ended' | 'gone' | 'old' | 'soldOut'
/** Right: I looked, it is right. Other: it is something else. */
export type ShopAnswer = 'right' | 'other' | 'undo'
/**
 * How the price of a followed product stays current. OnlyInLists: its own page cannot be read again. YouMustLook: it was typed or saved, and the
 * customer wanted to look again by now. NotAllowed: the rules of the site forbid its page.
 */
export type TrackState =
  | 'readToday'
  | 'waiting'
  | 'onlyInLists'
  | 'youMustLook'
  | 'notInOffers'
  | 'pageGone'
  | 'notAllowed'
  | 'siteStopped'

/** What the customer wants to see of the shops. Everything empty: everything. */
export interface ShopSettings {
  /** Codes of kinds. Everything below them is meant too. */
  kinds: string[]
  shops: string[]
  hiddenWords: string[]
  /** Women, men, children. Never empty. */
  audiences: ShopAudience[]
  /** A group and type that is not here is not filtered. */
  sizes: ShopOwnSizes[]
  /** So much below its usual price, or below the middle of other shops, is a good price. */
  goodPricePct: number
  /** The home page, in this order. */
  blocks: ShopBlock[]
  /** The line on the home page that leads to these settings was closed. */
  hintClosed: boolean
  savedSearches: ShopSavedSearch[]
  /** How the customer likes lists. What is not here has its normal order. */
  orders: ShopOrder[]
  /** A difference between two prices below this is no idea to resell. */
  smallestDifferenceGel: number
  /** So many sites are read side by side: 1, 2, 4 or 8. */
  lanes: number
  /** Groups of shops that have two turns on the first days for one of the others. */
  firstGroups: string[]
  /** The last choices on the page of niches. Saved only by that page. */
  niches?: NicheChoices
  /** A message when a new idea fits the choices of the budget (docs/PLAN_0.9.md, section 7). Missing: off. */
  chances?: ShopChances
  /** The money brief as a message: off, every morning or Monday morning. Missing: every morning. */
  brief?: BriefWhen
}

export type BriefWhen = 'off' | 'day' | 'week'

/** "New chances". The criteria are the choices of the budget: nothing else to set. */
export interface ShopChances {
  /** Off at first. */
  on: boolean
  /** At most so many messages a day: 1, 3 or 5. */
  mostADay: number
  /** Each must leave at least so much: 10, 30, 50 or 100 GEL. */
  smallestLeftGel: number
  /** The last check, written by the server only. */
  checkedAt: DateTime | null
  /** When it was last switched on, written by the server only. */
  onSince: DateTime | null
}

// ---- niches of "Buy to resell" (docs/PLAN_MARKET.md, section 8). Signs from prices and stock, not sales ----

/** How many signs a niche needs. */
export type NicheRisk = 'careful' | 'normal' | 'open'

export interface NicheChoices {
  /** To begin with, in GEL. */
  money: number
  /** Sold within so many days. */
  days: number
  /** Also things that need a car or a van. */
  large: boolean
  /** Codes of kinds, each with everything below it. Empty: all. */
  kinds: string[]
  risk: NicheRisk
  /** New or used. Null: both. */
  condition: ShopCondition | null
  /** "Spend my budget": at most so many pieces of one thing (1, 2, 3, 5). */
  mostPieces: number
  /** At most so much of the money in one kind (25, 40, 60, 100). */
  mostKindPct: number
  /** At most so much of the money in one shop (25, 50, 100). */
  mostShopPct: number
  /** Code of the site where it is sold: its costs count too. Null: not said. */
  sellAt: string | null
  /** "Spend my budget": also goods bought in the USA. */
  includeUsa: boolean
}

/** G, F, O, N, A, U, W and R of the plan. otherShops, stockFalls, adsGo and usedKeeps are the strong ones. */
export type NicheSignCode = 'otherShops' | 'fewSellers' | 'soldOut' | 'stockFalls' | 'adsGo' | 'usedKeeps' | 'season' | 'lowestRises' | 'fromUsa'

/** NicheDtos.cs says what count, of, amount and percent mean for each sign. */
export interface NicheSign {
  code: NicheSignCode
  /** False: its days are not over (from), or only metCareful is true. */
  met: boolean
  metCareful: boolean
  count: number
  of: number
  amount: number | null
  percent: number | null
  days: number | null
  /** From this day on the sign can be judged. Null: now. */
  from: DateOnly | null
  sources: string[]
  /** Products behind it, at most 20. */
  goods: number[]
}

export type NicheDoubt =
  | 'buyerCanToo'
  | 'sameEverywhere'
  | 'smallDifference'
  | 'bestBefore'
  | 'large'
  | 'newerComes'
  | 'oftenCopied'
  | 'warranty'
  | 'permit'
  | 'fewGoods'
  | 'oneSeller'

export interface NicheIdea {
  productId: number
  title: string
  shop: string
  price: number
  reference: number
  reason: ResellReason
  referenceShop: string | null
  leftOver: number
  /** Sold for less than this, it loses money. */
  leavesNothing: number
  /** Our own history: the days of the higher price. */
  day?: DateOnly | null
  until?: DateOnly | null
}

export interface NicheLinkDto {
  host: string
  reason: string | null
  /** Opened by the customer, never by the app. */
  link: string
}

export interface NicheDto {
  key: string
  name: string
  kindCode: string
  condition: ShopCondition
  brand: string | null
  /** For /finds: f.theme=Technic. */
  facts: Record<string, string>
  goods: number
  sellers: number
  signs: NicheSign[]
  against: NicheDoubt[]
  begin: number | null
  beginCount: number
  leftOver: number | null
  leavesNothing: number | null
  mostToPay: number | null
  lowest: number | null
  lowestProductId: number | null
  ideas: NicheIdea[]
  links: NicheLinkDto[]
  followed: boolean
  hidden: boolean
  earlyUntil: DateOnly | null
  firstShownOn: DateOnly
  calculatedOn: DateOnly
  /** Goes fast or goes slow, when its kind has that verdict (docs/PLAN_0.13.md, section 5.1). */
  speed?: GoneSpeedDto | null
}

export interface NicheMoreDto {
  withNormal: number
  withOpen: number
  money: number | null
  withMoney: number
}

export interface NichesDto {
  begin: NicheDto[]
  watch: NicheDto[]
  early: NicheDto[]
  earlyFrom: DateOnly | null
  more: NicheMoreDto
  hidden: number
  calculatedOn: DateOnly | null
  choices: NicheChoices
}

export interface ShopSavedSearch {
  name: string
  /** In the web app, with its filters: "/shops/kind/boots?size=42". */
  path: string
}

export interface ShopOrder {
  /** food, clothes or rest. */
  group: string
  /** As in the address of a list. Null: the normal one. */
  order: string | null
  /** Full rows in place of short ones. */
  full: boolean
}

/** A reason or a fact. The web app writes the sentence. */
export interface ShopFact {
  code: ShopFactCode
  price: number | null
  percent: number | null
  count: number | null
  day: DateOnly | null
  /** Code of another shop. */
  shop: string | null
  /** The price is for one litre, kilo or piece of the kind: l, kg or piece. */
  unit?: string | null
}

export interface ShopItemSize {
  /** As the shop writes it. */
  name: string
  /** Null: the shop does not say it. */
  inStock: boolean | null
}

export interface ShopOwnSizes {
  audience: ShopAudience
  type: ShopSizeType
  names: string[]
}

export interface ShopBlock {
  code: string
  shown: boolean
  /** 3, 5 or 10. */
  rows: number
  /** Of "search" the name of the saved search, of "kind" its code. */
  value: string | null
}

export interface ShopsDto {
  kinds: ShopKindDto[]
  shops: ShopDto[]
  reading: ShopReadingDto
  /** It is time for it: 1 December to 14 January. */
  newYear: boolean
}

export interface ShopKindDto {
  code: string
  name: string
  parent: string | null
  /** In which it is compared: l, kg, piece or m2. */
  unit: string | null
  sized: ShopSizeType | null
  /** tree, table, presents or warm. */
  newYear: string | null
  /** No shop lets a program read this. Prices can be typed. */
  noReader: boolean
  /** Current prices, with everything below it. */
  priceCount: number
}

export interface ShopDto {
  code: string
  name: string
  url: string | null
  privateUse: boolean
  /** Its own site, when that one is read. */
  sourceCode: string | null
  priceCount: number
  /** The newest look at any of its prices. */
  seenOn: DateOnly | null
}

export interface ShopReadingDto {
  /** False: the app was started without reading any site. */
  on: boolean
  /** Of the first price that we read. Null: none yet. */
  firstDay: DateOnly | null
  /** From this day on a price that falls can be judged. */
  judgeFrom: DateOnly | null
  /** The sentence about these days is still news. */
  showDates: boolean
  /** The site that is read now. */
  running: string | null
}

export interface ShopHomeDto {
  /** In the order of the settings. Without those that are switched off, and without New Year, "worth a look" and "ends soon" when they have nothing to show. */
  blocks: ShopHomeBlockDto[]
  reading: ShopReadingDto
  /** The settings hide something. */
  filtered: boolean
  hintClosed: boolean
}

export interface ShopHomeBlockDto {
  /** myList, newYear, ideas, worthALook, endsSoon, secondHand, toSell, cheaper, search or kind. The web app fills secondHand and search itself. */
  code: string
  /** Of "search" the name of the saved search, of "kind" its code. */
  value: string | null
  /** At most so many of the following. */
  rows: number
  total: number
  /** Of worthALook, endsSoon and kind. */
  lines: ShopLineDto[]
  /** Of myList and cheaper. */
  targets: ShopTargetDto[]
  newYear: ShopNewYearDto | null
  ideas: ResellIdeaDto[]
  /** Of toSell. */
  flips: FlipDto[]
}

export interface ShopNewYearDto {
  shown: boolean
  /** 31 December of this season. */
  validOn: DateOnly
  /** tree, later table. */
  firstPart: string
  parts: ShopPartDto[]
}

export interface ShopPartDto {
  /** tree, table, presents or warm. */
  code: string
  priceCount: number
  /** With the number of their prices that belong to this part. */
  kinds: ShopKindDto[]
}

export interface ShopPricesDto {
  /** Null: prices of all kinds. */
  kind: ShopKindDto | null
  /** Lines of all pages. */
  total: number
  /** Current prices in these lines. */
  priceCount: number
  shopCount: number
  lastSeenOn: DateOnly | null
  lines: ShopLineDto[]
  page: number
  pageSize: number
  /** Lines without a price per unit. They stand below the others. */
  noSizeCount: number
  /** Lines without a current price. */
  oldCount: number
  /** Not shown, because a size was asked for and nobody knows theirs. */
  withoutKnownSizes: number
  /** Not shown, because of "What I want to see". */
  hiddenByMine: number
  /** Null when no offer here names a last day. */
  valid: ShopValidDto | null
  shops: ShopOptionDto[]
  brands: ShopOptionDto[]
  sizes: ShopOptionDto[]
  /** When the first prices of this kind are expected. Null: they are there, or we cannot say. */
  planned: ShopPlannedDto | null
  /** Lists of this kind that we do not read to their end. */
  cut: ShopCutDto[]
}

/** A list of a shop that is longer than we read. */
export interface ShopCutDto {
  shop: string
  pagesRead: number
  /** Null: the shop does not say it. */
  total: number | null
}

/** One product, or one model with all its colours, with its cheapest price under the filters. */
export interface ShopLineDto {
  productId: number
  /** Made of facts, in English. */
  name: string
  /** On the site, or with ownWords what the customer wrote. */
  title: string
  ownWords: boolean
  kind: string
  kindName: string
  brand: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  forWhom: ShopAudience | null
  /** To list its colours. Null when there is one. */
  modelKey: string | null
  /** How many products this line stands for. */
  colours: number
  section: ShopSection
  price: ShopPriceDto
  /** With a current price. */
  shopCount: number
  /** From the cheapest shop to the next one. Null when nothing can be said about selling it on. */
  differencePct: number | null
  condition: ShopCondition
  facts: FindFactDto[]
  /** The cheapest of its variants. Others cost more. */
  priceFrom: boolean
  /** In the money of the shop, when that is not lari. */
  asked: number | null
  askedIn: string | null
  /** Only when a size was asked: false when the shop does not say that it is there. */
  sizeSure: boolean | null
  /** An ad of a board and no product. productId is 0 then. */
  listingId: number | null
}

/** Things of different conditions are never compared. notSaid: the shop sells new and used ones and does not say which this is. */
export type ShopCondition = 'new' | 'opened' | 'used' | 'copy' | 'ad' | 'auction' | 'notSaid'

export interface FindFactDto {
  code: string
  name: string
  /** For the address. */
  value: string
  text: string
}

export interface FindsDto {
  /** The one kind that was chosen or understood. */
  kind: ShopKindDto | null
  /** Words of the question that became filters. */
  understood: FindUnderstoodDto[]
  /** What is left of the question and is looked for in the titles. */
  words: string
  lines: ShopLineDto[]
  /** Lines of all pages. */
  total: number
  page: number
  pageSize: number
  sellers: number
  /** Without a current price. They are not in the lines. */
  oldCount: number
  /** By fact: so many do not say it, and are not shown when it is a filter. */
  notSaid: Record<string, number>
  /** Each value has the number that is there with all other filters. */
  filters: FindFilterDto[]
  /** By condition, also those that are not shown. */
  conditions: Record<string, number>
  kinds: ShopOptionDto[]
  brands: ShopOptionDto[]
  shops: ShopOptionDto[]
  sizes: ShopOptionDto[]
  /** Only the kinds are counted: choose one to see more filters. */
  tooMany: boolean
}

export interface FindUnderstoodDto {
  /** As in the address: kind, brand, size or f.memory. */
  filter: string
  value: string
  name: string
}

export interface FindFilterDto {
  code: string
  name: string
  /** It can be asked from one value to another: f.memory=128-512 */
  isNumber: boolean
  values: ShopOptionDto[]
}

/** Who sells such things, as far as we know. There are more sellers than we know. */
export interface FindCoverageDto {
  /** Empty: the words name no kind. */
  kinds: ShopKindDto[]
  /** All three lists together. */
  known: number
  /** In it and later. */
  canBeRead: number
  /** In it. */
  read: number
  in: CoverageSiteDto[]
  later: CoverageSiteDto[]
  outside: CoverageSiteDto[]
  /** The kind in Georgian, because most shops find only that. */
  georgian: string | null
}

export interface CoverageSiteDto {
  name: string
  /** Its code on the page of sources. */
  source: string | null
  /**
   * Later: next, off, rules, stopped, notBuilt. Outside: forbidden, refused, consent, personal, rulesNotRead, programs, others, noList.
   * Null: it is in the app.
   */
  reason: string | null
  /** Of the kind, with a current price. */
  goods: number
  /** Of everything, here. */
  allGoods: number | null
  /** So many the shop has. */
  ofAll: number | null
  seenOn: DateOnly | null
  nextOn: DateOnly | null
  home: string | null
  /** Its search with the words, or with the kind in Georgian when there are none. */
  link: string | null
  georgianLink: string | null
}

/** A category of a shop whose goods are in no kind, or only in a group. */
/** A product that the title took away from the kind of its site category: a hub is no laptop. */
export interface DisagreeLineDto {
  productId: number
  title: string
  /** The site that read it. */
  source: string
  sourceName: string
  /** As the site names it. */
  siteCategory: string
  /** What the category of the site would have said. */
  siteKind: string
  siteKindName: string
  /** Where it is now. */
  kind: string
  kindName: string
  price: number
}

/** "Title and site disagree": the largest site first, 50 at a time. */
export interface UnsortedDisagreeDto {
  lines: DisagreeLineDto[]
  total: number
  page: number
  pageSize: number
}

export interface UnsortedDto {
  source: string
  sourceName: string
  siteKind: string
  goods: number
  titles: string[]
  /** Where they are now. */
  kind: string
  kindName: string
  /** What the customer said. It counts for all of them, also later ones. */
  chosen: string | null
}

export interface SiteKindInputDto {
  siteKind: string
  kind: string | null
}

export interface ProductKindInputDto {
  kind: string | null
}

/** Why two products may be one: the same model by their titles, a barcode that is split today, or nearly the same words. */
export type SameReason = 'model' | 'barcode' | 'words'

/** What speaks against a pair. otherSize: the same barcode, but the titles name other sizes. */
export type SameDoubt = 'otherSize'

/** One product of a pair of "Same product?". */
export interface SameSideDto {
  productId: number
  /** The shop's own title of its cheapest current price. */
  title: string
  /** The shop of that price. */
  shopName: string
  /** Shops with a current new price. */
  shopCount: number
  price: number
  /** "6.2 l". Null: none is known. */
  size: string | null
}

/** Two products that may be one, for the owner to join with one click. Nothing is joined before. */
export interface SameCandidateDto {
  a: SameSideDto
  b: SameSideDto
  reason: SameReason
  /** Of the words of both titles without brand, colour, kind and size, the share that both have, in percent. */
  score: number
  /** With reason model: what the model key is built from, "Apple iPhone 15, 128 GB". */
  model: string | null
  doubt: SameDoubt | null
  kind: string
  kindName: string
}

/** "Same product?": models first, then split barcodes, then the kinds of "What I want to see", then the dearer pairs; 30 at a time. */
export interface SameCandidatesDto {
  lines: SameCandidateDto[]
  total: number
  page: number
  pageSize: number
}

/** A pair of "Same product?". The order does not matter. */
export interface SamePairInputDto {
  a: number
  b: number
}

export interface SameJoinedDto {
  /** The product that has both now. */
  id: number
}

export interface SameInputDto {
  /** False: never ask again. */
  same: boolean
}

/** One price, the same on every screen. */
export interface ShopPriceDto {
  itemId: number
  shopCode: string
  shopName: string
  privateUse: boolean
  price: number
  priceFor: PriceFor
  unitPrice: number | null
  unit: string | null
  /** So cheap per unit that its size is probably wrong. */
  checkSize: boolean
  /** The shop says that it was so much. */
  shopSaysOld: number | null
  /** pricechek.ge saw this price before. Never mixed with the claim of a shop. */
  earlierOnPricechek: number | null
  offerFrom: DateOnly | null
  offerUntil: DateOnly | null
  seenOn: DateOnly
  /** The customer saved it from a page on this day. The app does not look again. */
  savedOn: DateOnly | null
  current: boolean
  state: ShopState
  place: ShopPlace
  stock: ShopStock
  sizes: ShopItemSize[]
  /** Null when the price is not current. */
  verdict: ShopVerdict | null
  facts: ShopFact[]
  url: string | null
  linkTo: ShopLinkTo
  /** Since this day we know that the site does not offer it any more. */
  goneOn: DateOnly | null
  /** What the customer said to "Check it first" at this price. Null: nothing yet. */
  answer: ShopAnswer | null
  /** Other places that name a price of this shop, on the product page. */
  otherSites: ShopOtherSiteDto[]
  /** The cheapest of its variants. Others cost more. */
  priceFrom: boolean
  /** In the money of the shop, when that is not lari. */
  asked: number | null
  askedIn: string | null
  /** Pieces, when the shop says it. */
  stockCount: number | null
  /** Of this price. Different conditions are never compared. */
  condition: ShopCondition
  /** The shop names an old price that is more than 5 times this one, so it is not shown and is no discount. */
  oldNotShown: boolean
  /** When the price was last seen on its page. Null: typed, saved or of a board. */
  seenAt: DateTime | null
  /** The shop's own title of this price. Null on lines that are no prices of a shop. */
  title?: string | null
}

export interface ShopOtherSiteDto {
  itemId: number
  price: number
  priceFor: PriceFor
  place: ShopPlace
  state: ShopState
  seenOn: DateOnly
  offerUntil: DateOnly | null
  url: string | null
  linkTo: ShopLinkTo
}

export interface ShopOptionDto {
  /** For the address. */
  value: string
  name: string
  count: number
}

/** Offers by their last day. The three numbers together are all offers of the list. */
export interface ShopValidDto {
  day: DateOnly
  until: number
  endsBefore: number
  noDay: number
}

export interface ShopPlannedDto {
  shop: string
  on: DateOnly
}

export interface ShopProductDto {
  id: number
  name: string
  title: string
  /** No site has this title, the customer wrote it. */
  ownWords: boolean
  kind: string
  kindName: string
  brand: string | null
  modelCode: string | null
  colour: string | null
  detail: string | null
  barcode: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  forWhom: ShopAudience | null
  /** Null: no current price. */
  cheapest: ShopPriceDto | null
  shopCount: number
  /** One for each shop, current ones first, the cheapest first. What the customer typed stands for itself. */
  prices: ShopPriceDto[]
  history: ShopHistoryDto[]
  usual: ShopUsualDto | null
  resell: ShopResellDto | null
  resellState: ShopResellState
  store: ShopStoreDto | null
  storeState: ShopStoreState
  colours: ShopVariantDto[]
  otherSizes: ShopVariantDto[]
  /** The line of "My list" for this product. */
  targetId: number | null
  privateUse: boolean
  /** The same model, used, with a warranty. The cheapest first. */
  used: ShopUsedDto[]
  /** Of the whole country, in the unit of this product. Only to compare. */
  averages: ShopAverageDto[]
  condition: ShopCondition
  facts: FindFactDto[]
  /** The customer said the kind. */
  kindChosen: boolean
  /** The same brand, model and facts, and more than twice as dear or less than half. The customer says whether they are the same. */
  perhapsSame: ShopLineDto[]
  /** No shop has a price now, and the first sold-out one of prices is so since this day. */
  soldOutSince: DateOnly | null
  /** It was never in stock when we looked: soldOutSince is the day we first saw it, and says nothing about a sale. */
  soldOutWhenFirstSeen: boolean
  /** Shops of it were joined by their titles, not by a barcode or maker code. The Careful budget does not count those. */
  joinedByTitles?: boolean
}

export interface ShopUsedDto {
  productId: number
  /** With the grade of the shop: "Apple iPhone 15 128 GB, used, grade A". */
  title: string
  price: number
  shop: string
  seenOn: DateOnly
}

/** By Geostat. */
export interface ShopAverageDto {
  /** As Geostat writes it. */
  name: string
  /** For one unit. */
  price: number
  unit: string
  /** "2026-11" */
  month: string
}

export interface ShopHistoryDto {
  itemId: number
  shopCode: string
  shopName: string
  place: ShopPlace
  periods: ShopPeriodDto[]
}

/** It had this price on all looks between the two days. Between two periods we know nothing. */
export interface ShopPeriodDto {
  price: number
  priceFor: PriceFor
  firstDay: DateOnly
  lastDay: DateOnly
  reduced: boolean
  shopSaysOld: number | null
  lookDays: number
  /** A "from" price of that time. */
  priceFrom: boolean
  /** Of that time. Only periods like the present one are its history. */
  condition: ShopCondition
  /** The longest time between two looks at this price. Over 7 days nobody knows the days between: only its first and last day are known. */
  gapDays: number
}

/** At the shop that is the cheapest now. */
export interface ShopUsualDto {
  price: number
  days: number
}

export interface ShopResellDto {
  /** What the next cheapest shop asks. */
  next: number
  nextShop: string
  differenceGel: number
  differencePct: number
}

export interface ShopStoreDto {
  /** For one piece, against its usual price. */
  saved: number
  until: DateOnly | null
}

/** The same thing in another colour or size. */
export interface ShopVariantDto {
  productId: number
  name: string
  colour: string | null
  price: number | null
  unitPrice: number | null
  unit: string | null
}

export interface ShopSearchDto {
  kinds: ShopKindHitDto[]
  products: ShopLineDto[]
  /** The address of the web app that Enter opens: exactly what was typed. Null: Enter shows the list of results. */
  firstAnswer: string | null
}

/** Help with typing. */
export interface ShopSuggestDto {
  /** The question with another word. Everything else belongs to it. Null: what was typed finds something. */
  didYouMean: string | null
  kinds: ShopKindHitDto[]
  brands: ShopOptionDto[]
  products: ShopSuggestedDto[]
  /** With the number of their current prices, as all other numbers here. */
  shops: ShopOptionDto[]
  /** Of clothes and shoes, as shops write them. */
  sizes: ShopOptionDto[]
  /** The question is an address. Nothing is ever asked there. */
  isLink: boolean
  /** The product with this address. Null: we do not have it. */
  link: number | null
  /** The question as filters of a list. */
  understood: ShopUnderstoodDto | null
}

export interface ShopSuggestedDto {
  productId: number
  name: string
  title: string
  kindCode: string
  kindName: string
  brand: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  /** The cheapest current one. Null: none. */
  price: number | null
  priceFor: PriceFor | null
  shopName: string | null
}

export interface ShopUnderstoodDto {
  kindCode: string
  kindName: string
  brand: string | null
  /** "42", "2 l". */
  size: string | null
  priceCount: number
  /** In the web app. */
  path: string
}

/** The answer of the customer to "Check it first", for this price. */
export interface ShopAnswerInputDto {
  answer: ShopAnswer
}

/** "I looked again" at something that was typed or saved. */
export interface ShopLookInputDto {
  /** Null with same. */
  price?: number | null
  same?: boolean
}

export interface ShopKindHitDto {
  code: string
  name: string
  priceCount: number
  /** The question named this brand, and the kind has prices of it. */
  brand: string | null
  noReader: boolean
}

/** A price that the customer saw. */
export interface ShopTypedInputDto {
  /** "I saw another price". Then what it is, is known: name, kind, size, brand and barcode are not used. */
  productId: number | null
  name: string | null
  kindCode: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  brand: string | null
  barcode: string | null
  price: number
  priceFor: PriceFor
  /** Or shopName. */
  shopCode: string | null
  shopName: string | null
  day: DateOnly
  offerUntil: DateOnly | null
  /** Only stored and shown. The app never opens it. */
  url: string | null
}

export interface ShopKindOfDto {
  /** The kind that the words of a name say. Null: they say none. */
  code: string | null
}

export interface ShopTypedDto {
  product: ShopProductDto
  typedItemId: number
  /** Other products with a current price and all words of the name. Empty when the product was given. */
  perhapsSame: ShopLineDto[]
}

/** A line of "My list". Exactly one of product and kind. */
export interface ShopTargetInputDto {
  productId: number | null
  kindCode: string | null
  brand: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  /** Clothes and shoes, as the shop writes it: "M". */
  sizeName: string | null
  /** Clothes and shoes: women, men or children. Null: for all. */
  forWhom: ShopAudience | null
  shopCode: string | null
  /** At most one of goodPrice, amount and anyFall. None: it is only followed. */
  goodPrice: boolean
  amount: number | null
  /** The amount is for one litre, kilo, piece or m² of the kind. */
  perUnit: boolean
  active: boolean
  /** At each new lowest price since it began. */
  anyFall?: boolean
  /** 3, 7 or 14: ask me for a look at what I typed or saved. */
  lookAgainDays?: number | null
  /** 1 to 12: say it once in this month. */
  remindMonth?: number | null
  /** Only to bring back a deleted line: when it began, and at which price. */
  createdAt?: DateTime | null
  startPrice?: number | null
}

export interface ShopTargetDto {
  id: number
  productId: number | null
  kindCode: string | null
  /** Of the product or kind. */
  name: string
  /** Of the product. Null for a kind. */
  title: string | null
  ownWords: boolean
  brand: string | null
  sizeAmount: number | null
  sizeUnit: string | null
  sizeName: string | null
  forWhom: ShopAudience | null
  shopCode: string | null
  shopName: string | null
  goodPrice: boolean
  amount: number | null
  perUnit: boolean
  unit: string | null
  active: boolean
  createdAt: DateTime
  /** The cheapest that fits. Null: nothing has a current price. */
  now: ShopLineDto | null
  /** It is so now. With a good price: one of those that fit is one. */
  reached: boolean
  /** The newest look at something that fits, also when it is not current. */
  lastSeenOn: DateOnly | null
  anyFall: boolean
  lookAgainDays: number | null
  remindMonth: number | null
  /** The cheapest when it began, in the measure of the line. */
  startPrice: number | null
  /** Since it began. This and the following are only known for one product. */
  lowest: number | null
  lowestOn: DateOnly | null
  highest: number | null
  highestOn: DateOnly | null
  /** On so many days somebody looked. */
  daysSeen: number
  /** The cheapest price, a new point where it changes, and the last day. */
  points: ShopPointDto[]
  /** Null for a kind. */
  state: TrackState | null
  /** When it is read again, roughly. With youMustLook: since when a look is missing. */
  nextOn: DateOnly | null
}

export interface ShopPointDto {
  day: DateOnly
  price: number
  /** Nobody looked on the day before it: a line must not join it to the point before. */
  afterGap: boolean
}

/** What a line would say now. Nothing is stored. */
export interface ShopTargetPreviewDto {
  priceCount: number
  now: ShopLineDto | null
  reached: boolean
  /** Of everything that fits, so that "cola" does not mean another cola by accident. */
  brands: string[]
  /** In the measure of the line, as the next two. */
  lowest: number | null
  middle: number | null
  highest: number | null
}

// ---- update now (docs/PLAN_0.10.md, section 7) ----

export type UpdateScope = 'product' | 'search' | 'site'
export type UpdateState = 'waiting' | 'reading' | 'done' | 'partly' | 'nothing'
export type UpdateReason =
  | 'off'
  | 'rules'
  | 'robots'
  | 'refused'
  | 'forbidden'
  | 'pageChanged'
  | 'noPages'
  | 'notAllowed'
  | 'notRead'
  | 'notLearned'
  | 'broken'
  | 'closed'
  | 'notThere'
  | 'failed'
  | 'stopped'
  | 'limit'
  | 'interrupted'
export type UpdateRefusal = 'same' | 'full' | 'nothing' | 'off' | 'georgiaOff'

export interface UpdateInputDto {
  scope: UpdateScope
  productId: number | null
  /** The address of the find page after "?": "q=iphone&kind=phones". */
  find: string | null
  source: string | null
  kind: string | null
  /** Read it first after midnight, when nothing can be read now. */
  tomorrow: boolean
}

/** A site that would be read now. */
export interface UpdateSiteDto {
  source: string
  name: string
  pages: number
  /** Pages left today for an update. */
  free: number
  /** Of them, kept for updates: the round does not take them before 20:00. */
  reserved: number
  limit: number
  seconds: number
  items: number[]
}

/** What is not read now, and why. */
export interface UpdateNotNowDto {
  /** Null: a price that a person typed or saved. */
  source: string | null
  name: string
  reason: UpdateReason
  /** Since when, or from when it can be read. */
  day: DateOnly | null
  items: number[]
}

export interface UpdatePlanDto {
  sites: UpdateSiteDto[]
  notNow: UpdateNotNowDto[]
  pages: number
  seconds: number
  goods: number
  /** Of the lists of a site, to read only one kind. */
  kinds: ShopOptionDto[]
}

export interface UpdateSiteStateDto {
  source: string
  name: string
  state: UpdateState
  pages: number
  read: number
  reason: UpdateReason | null
  day: DateOnly | null
  items: number[]
  /** Of the items, those that a page had: read again. The reason is about the others. */
  found: number[]
}

export interface UpdateDto {
  id: number
  scope: UpdateScope
  state: UpdateState
  sites: UpdateSiteStateDto[]
  notNow: UpdateNotNowDto[]
  askedAt: DateTime
  finishedAt: DateTime | null
  /** Not read before this time: "first tomorrow". */
  notBefore: DateTime | null
  productId: number | null
  find: string | null
  source: string | null
  kind: string | null
  name: string
  goods: number
  seconds: number
}

/** 409: why an update was not taken. */
export interface UpdateRefusedDto {
  problem: UpdateRefusal
  /** Same: the update asked a moment ago. */
  id: number | null
  askedAt: DateTime | null
}

// ---- markets and sources abroad (docs/PLAN_0.11.md, section 4) ----

export type ApprovalState = 'notApplied' | 'waiting' | 'approved'
export type AbroadAccess = 'freeKeyCompanyEmail' | 'approval'
export type KeyWait = 'marketOff' | 'rules' | 'approval' | 'robots' | 'stopped'
export type KeyTestOutcome = 'works' | 'refused' | 'notTried' | 'noAnswer'
export type AbroadAction = 'marketOff' | 'readRules' | 'rulesForbid' | 'approval' | 'robots' | 'resume' | 'addKey' | 'switchOn' | 'callsUsed' | 'nothing'
export type SearchMadeBy = 'ideas' | 'kind' | 'product' | 'words'
export type AbroadCondition = 'new' | 'opened' | 'refurbished' | 'used'

export interface SourceApproval {
  state: ApprovalState
  /** The day it was approved. */
  on: DateOnly | null
}

export interface MarketDto {
  code: string
  name: string
  currency: string
  on: boolean
  /** Georgia: where the goods are sold. */
  home: boolean
  sources: number
  sourcesOn: number
  keysSet: number
}

export interface KeyStateDto {
  set: boolean
  /** The last call with this key that was answered. */
  workedAt: DateTime | null
  /** Its last refusal: "HTTP 403", "invalid_client". Never the key. */
  lastError: string | null
  /** What it waits for before it can read. Null: nothing. */
  waits: KeyWait | null
}

export interface SourceKeyDto {
  source: string
  name: string
  key: KeyStateDto
}

export interface KeyTestDto {
  key: KeyStateDto
  outcome: KeyTestOutcome
  message: string | null
}

export interface KeyInputDto {
  fields: Record<string, string>
}

export interface KeyFieldDto {
  name: string
  label: string
}

export interface SourceLinkDto {
  label: string
  url: string
}

export interface AbroadSourceDto {
  access: AbroadAccess
  says: string
  needsApproval: boolean
  approval: SourceApproval | null
  key: KeyStateDto
  keyFields: KeyFieldDto[]
  quota: string
  limits: number[]
  howTo: string[]
  links: SourceLinkDto[]
  readEveryHours: number
  shownHours: number
  /** When an offer is deleted, in hours after it was read. */
  keptHours: number
  callsToday: number
}

export interface SearchReadDto {
  source: string
  name: string
  /** What is asked there. Null: this source cannot be asked for it. */
  asks: string | null
  readAt: DateTime | null
  nextAt: DateTime | null
}

export interface AbroadSearchDto {
  id: number
  market: string
  madeBy: SearchMadeBy
  title: string
  source: string | null
  productId: number | null
  kindCode: string | null
  brand: string | null
  words: string | null
  conditions: AbroadCondition[]
  maxUsd: number | null
  paused: boolean
  weightKg: number | null
  boxCm: number[] | null
  reads: SearchReadDto[]
  createdAt: DateTime
}

export interface AbroadSearchesDto {
  market: string
  marketOn: boolean
  ideaProducts: number
  readable: string[]
  searches: AbroadSearchDto[]
}

/** One offer abroad that may be shown now (docs/PLAN_0.11.md, sections 6.3 and 6.5). Nothing of a seller. */
export interface AbroadOfferDto {
  id: number
  source: string
  sourceName: string
  title: string
  condition: AbroadCondition
  priceUsd: number
  shippingUsd: number | null
  seenAt: DateTime
  shownUntil: DateTime
  url: string
  kind: string | null
  kindName: string | null
  searchId: number | null
  rank: number | null
  landedResellGel: number | null
  landedOwnGel: number | null
  estimates: number
  missing: string | null
  attribution: string | null
  /** An item of a US shop (docs/PLAN_0.14.md, section 7): `id` is its us_items id. Null: an offer of eBay or Best Buy. */
  shop: UsShopFactsDto | null
}

/** Best Buy's cheapest landed first, then eBay's in eBay's own order. Only from the owner's searches. */
export interface AbroadOffersDto {
  marketOn: boolean
  offers: AbroadOfferDto[]
  total: number
  page: number
  pageSize: number
  held: number
  notShown: number
  rateDay: DateOnly | null
}

// ---- US offers next to Georgian prices (docs/PLAN_0.11.md, section 7) ----

/** How a US offer points to a Georgian product: codes of a shop (Careful), the owner's "Same" (Normal), or proposed. */
export type PairWay = 'barcode' | 'makerCode' | 'said' | 'proposed'

export type PairReason = 'gtin' | 'legoSet' | 'makerCode' | 'model' | 'words'

export type AbroadBlockState = 'offers' | 'notLookedFor' | 'nothingNow'

export interface AbroadLineDto {
  offer: AbroadOfferDto
  way: PairWay | null
  reason: PairReason | null
  why: string | null
  usKey: string | null
  saidAt: DateTime | null
}

export interface AbroadPartDto {
  source: string
  sourceName: string
  inSourceOrder: boolean
  lines: AbroadLineDto[]
}

export interface AbroadBlockDto {
  marketOn: boolean
  state: AbroadBlockState
  parts: AbroadPartDto[]
  total: number
  nextLookAt: DateTime | null
  readable: boolean
  notes: string[]
  rateDay: DateOnly | null
  unpaired: number
}

export interface PairShopDto {
  shopName: string
  title: string
  price: number
  seenAt: DateTime
}

export interface PairProductDto {
  productId: number
  kind: string
  kindName: string
  shops: PairShopDto[]
  shopCount: number
}

export interface AbroadPairDto {
  product: PairProductDto
  offer: AbroadOfferDto
  reason: PairReason
  why: string
  usKey: string
  model: string | null
  wholeModel: boolean
  notes: string[]
}

export interface AbroadPairsDto {
  marketOn: boolean
  lines: AbroadPairDto[]
  total: number
  page: number
  pageSize: number
}

export interface AbroadPairInputDto {
  productId: number
  usKey: string
}

export interface AbroadSearchInputDto {
  productId: number | null
  kind: string | null
  brand: string | null
  words: string | null
  conditions: AbroadCondition[] | null
  maxUsd: number | null
  source: string | null
}

export interface AbroadSearchUpdateDto {
  paused: boolean
}


// ---- import costs: the landed price in lari (docs/PLAN_0.11.md, section 5) ----

export type TaxesFor = 'resell' | 'own' | 'both'

export interface ParcelSize {
  kg: number
  /** Length, width, height in cm, from the list of boxes. */
  boxCm: number[] | null
}

export interface ImportSettings {
  /** A code of the forwarders of GET /import/rules. */
  forwarder: string
  /** USD per kg of the forwarder "other". */
  otherUsdPerKg: number | null
  /** 'DE', 'OR' or 'other'. Null: as the forwarder says. */
  usState: string | null
  salesTaxPct: number
  usShippingUsd: number
  insurancePct: number
  weights: Record<string, ParcelSize>
  taxesFor: TaxesFor
}

export type LandedPart = 'item' | 'usTax' | 'usShipping' | 'freight' | 'insurance' | 'handling' | 'duty' | 'vat' | 'stateFee' | 'clearance'

export type PartFrom = 'official' | 'source' | 'you' | 'forwarder' | 'setting'

export type LandedUse = 'resell' | 'own'

export interface LandedPartDto {
  part: LandedPart
  name: string
  gel: number
  usd: number | null
  from: PartFrom
  estimate: boolean
  why: string
}

export interface ArrivalDto {
  from: DateOnly
  to: DateOnly
  holidaysCounted: boolean
}

export interface LandedDto {
  use: LandedUse
  parts: LandedPartDto[]
  customsValueGel: number | null
  exempt: boolean
  exemptWhy: string
  totalGel: number | null
  rate: number
  rateDay: DateOnly
  rateDaysOld: number
  arrives: ArrivalDto | null
  estimates: number
  notes: string[]
  /** What stops a total: "Weight not known: choose it". */
  missing: string | null
  kg: number | null
  boxCm: number[] | null
  forwarder: string
}

export interface ImportCostInputDto {
  priceUsd: number
  shippingUsd: number | null
  kind: string
  weightKg: number | null
  boxCm: number[] | null
}

export interface ImportCostDto {
  resell: LandedDto
  own: LandedDto
  show: TaxesFor
}

export interface ImportRuleDto {
  code: string
  topic: string
  says: string
  source: string
  url: string | null
  official: boolean
  checked: DateOnly
}

export interface ForwarderDto {
  code: string
  name: string
  state: string
  taxFree: boolean
  usdPerKg: number | null
  weighs: string
  fees: string
  days: string
  asOf: DateOnly | null
  source: string
  url: string | null
}

export interface KindWeightDto {
  kind: string
  name: string
  default: ParcelSize | null
  yours: ParcelSize | null
  note: string | null
}

export interface KindDutyDto {
  kind: string
  name: string
  hs: string
  dutyPct: number
  checked: boolean
}

export interface ImportRulesDto {
  read: DateOnly
  limitGel: number
  limitKg: number
  vatPct: number
  vatExemptUntil: DateOnly
  uncheckedDutyPct: number
  rules: ImportRuleDto[]
  forwarders: ForwarderDto[]
  weights: KindWeightDto[]
  duties: KindDutyDto[]
  kgList: number[]
  boxes: number[][]
  shippingUsd: number[]
  insurancePct: number[]
  perKg: number[]
  salesTaxPct: number[]
  holidayYears: number[]
  notCounted: string[]
}

// Buy in the USA, sell in Georgia (docs/PLAN_0.11.md, section 8). Differences between a US asking price with estimated costs and Georgian asking prices.

export type ImportFell = 'kind' | 'large' | 'noWeight' | 'noLimit' | 'cannotSay' | 'notCareful' | 'farApart' | 'limitBelow' | 'tooLittle' | 'question'

/** Where the selling price comes from: the cheapest Georgian shop, or what used ones are asked for in Georgian ads. */
export type ImportSellFrom = 'shop' | 'secondHand'

/** One idea from the USA: a Georgian product, its US offer and the landed cost to resell as the buying price. */
export interface ImportIdeaDto {
  /** The first offer in the source's own order that passes the rules, never the cheapest picked by us. */
  offer: AbroadOfferDto
  way: PairWay
  why: string | null
  /** To resell, one piece: every part, and which are estimates. */
  landed: LandedDto
  /** The cheapest current new Georgian shop price of the product. */
  limit: ShopLineDto
  sellFor: number
  sellFrom: ImportSellFrom
  sellLessPct: number
  costsGel: number
  sellingFeePct: number
  breakEven: number
  /** If one piece sells at sellFor. Never a profit. */
  leftOver: number
  ratio: number
  /** If bought today. Always an estimate. */
  arrives: ArrivalDto
  against: string[]
  /** From this day our own history can say whether the Georgian price is its usual one. */
  judgeOn: DateOnly | null
  category: string
  secondHand: SecondHandDto | null
}

export interface ImportFellDto {
  code: ImportFell
  count: number
}

/** "From the USA" of Buy to resell: the most left over first. */
export interface ImportIdeasDto {
  marketOn: boolean
  rateDay: DateOnly | null
  risk: NicheRisk
  ideas: ImportIdeaDto[]
  total: number
  page: number
  pageSize: number
  /** US offers that may be shown now and may be used for ideas. */
  compared: number
  /** Georgian products with such an offer paired with them. */
  paired: number
  fellOut: ImportFellDto[]
  costsSet: boolean
}

// ---- data health of the markets abroad (docs/PLAN_0.11.md, section 9) ----

/** One source abroad in Data health. Counts are of rows held: an item that two lines of "What to look for" find is held twice. */
export interface AbroadSourceHealthDto {
  code: string
  name: string
  enabled: boolean
  /** It is read now: nothing stands in the way. */
  reads: boolean
  action: AbroadAction
  key: KeyStateDto
  /** The day on which it refused the owner's key. */
  keyRefusedOn: DateOnly | null
  rules: RulesAnswer | null
  /** The day the owner answered about its rules, when known. */
  rulesOn: DateOnly | null
  /** Searches and key tests of the day; tokens and robots.txt are not counted. */
  callsToday: number
  limit: number
  quotaPerDay: number
  quota: string
  lastSuccessAt: DateTime | null
  lastFailureAt: DateTime | null
  lastError: string | null
  /** Lines of "What to look for" whose time to be read here has come; overdue: waiting for one more round. */
  due: number
  overdue: number
  held: number
  /** Of held, those that may be shown now. */
  shown: number
  /** Deleted today: past the hours their licence allows, or their listing ended. */
  deletedToday: number
  /** May be shown and said to be the same as a Georgian product. Null: its copy is for display only (Best Buy). */
  paired: number | null
}

/** A market abroad in one line of Data today, and its sources. */
export interface MarketHealthDto {
  code: string
  name: string
  on: boolean
  sources: AbroadSourceHealthDto[]
  held: number
  shown: number
  deletedToday: number
  paired: number
  /** The first day of the National Bank's dollar rate counted in landed prices. Null: none yet. */
  rateDay: DateOnly | null
  rateDaysOld: number | null
  forwarder: string
  /** The day of the forwarder's tariff. Null for "Other": the owner's own price. */
  tariffAsOf: DateOnly | null
  tariffDaysOld: number | null
  /** Older than 90 days: it may have changed. */
  tariffOld: boolean
}

// ---- dashboards (DashboardDtos.cs, docs/PLAN_0.12.md, sections 5 and 13) ----

/** The four tiles of Home and the data line of the menu. */
export interface DashboardTodayDto {
  changes: TodayChangesDto
  myList: TodayListDto
  money: TodayMoneyDto
  data: TodayDataDto
  /** When these numbers were counted. */
  at: DateTime
}

/** Changes whose new price was first seen since `since` (yesterday), without shop offers starting or ending, which are `offers`. */
export interface TodayChangesDto {
  down: number
  up: number
  offers: number
  since: DateOnly
  /** When the job that finds changes last finished. Null: not counted yet, and the numbers say nothing. */
  asOf: DateTime | null
}

export interface TodayListDto {
  tracked: number
  cheaper: number
  reached: number
}

/** Plans are in none of these numbers. */
export interface TodayMoneyDto {
  open: number
  sold: number
  tiedUp: number
  result: number
}

/** Sites of Georgia (docs/PLAN_0.12.md, section 5.1). To decide: new sites that wait for their rules or robots page; never problems. */
export interface TodayDataDto {
  needFix: number
  newSinceYesterday: number
  toDecide: number
  day: DateOnly
}

// ---- the market: biggest changes and prices by kind (DashboardDtos.cs, docs/PLAN_0.12.md, section 9) ----

/** One row per item: its net change in the period, whose new price was first seen since `from`. Only items whose newest price is current. */
export interface DashboardChangesDto {
  days: number
  from: DateOnly
  /** The day of the first shop price. */
  historySince: DateOnly | null
  /** The period is covered by the history from this day. Null: now. */
  fullFrom: DateOnly | null
  /** When the job that finds changes last finished. */
  asOf: DateTime | null
  totals: ChangeTotalsDto
  /** The page of the table. */
  rows: ChangeRowDto[]
  /** The 10 largest drops and rises in the chosen order, for the chart. */
  drops: ChangeRowDto[]
  rises: ChangeRowDto[]
  page: number
  pages: number
}

/** Of the rows the switches show, whatever the direction. `checkFirst` and `offers`: what their switches add or hold. */
export interface ChangeTotalsDto {
  changes: number
  down: number
  up: number
  medianPct: number | null
  checkFirst: number
  offers: number
  notCurrent: number
}

export interface ChangeRowDto {
  /** The shop item: a product can have several items in one shop. */
  itemId: number
  productId: number
  name: string
  kindCode: string
  kindName: string
  shopCode: string
  shopName: string
  was: number
  /** The last day the old price was seen. */
  wasLastDay: DateOnly
  now: number
  /** The first day the new price was seen. */
  nowFirstDay: DateOnly
  /** The last look at the new price: its age. */
  nowSeenAt: DateTime
  changeGel: number
  changePct: number
  /** Changes of the item in the period. */
  count: number
  offerStarted: boolean
  offerEnded: boolean
  checkFirst: boolean
}

/** Without shop offers and changes to check first; shop offers counted apart. */
export interface ChangeKindDto {
  code: string
  name: string
  changes: number
  down: number
  up: number
  medianPct: number | null
  offers: number
}

export interface DashboardKindsDto {
  historySince: DateOnly | null
  /** The day the first link can be written. */
  firstLinkOn: DateOnly | null
  /** The Monday of the last week that has ended, written or not. */
  lastFullWeek: DateOnly
  /** The newest week written for any kind; null before the first. A kind without prices that week has no row for it. */
  lastWrittenWeek: DateOnly | null
  kinds: KindIndexDto[]
}

export interface KindIndexDto {
  code: string
  name: string
  /** Written weeks only, oldest first. */
  weeks: IndexWeekDto[]
}

export interface IndexWeekDto {
  /** The Monday. */
  week: DateOnly
  /** 100 at the start of a chain; null in a gap. */
  index: number | null
  link: number | null
  products: number
  items: number
  shops: number
  leftOut: number
  medianChangePct: number | null
  gap: IndexGap | null
  writtenAt: DateTime
}

export type IndexGap = 'tooFew'

export interface IndexKindDto {
  code: string
  name: string
  productsLastWeek: number
  enough: boolean
  /** The change of its index in the last written week, in percent. Null in a gap, at the start of a chain, or with no row that week. */
  changePct: number | null
  /** The Monday of that week. Null: no row that week. */
  week: DateOnly | null
}

/**
 * My money (docs/PLAN_0.12.md, section 10): tied up, plans, sold, result and waiting, against the money given to Spend my budget. That money is a
 * choice, not cash. Plans are in no sum but inPlans.
 */
export interface DashboardMoneyDto {
  /** 30 or 90; null: all. */
  days: number | null
  from: DateOnly | null
  given: number
  /** Now, whatever the period. */
  tiedUp: number
  open: number
  piecesHeld: number
  inPlans: number
  plans: number
  /** given minus tiedUp. Below 0: more is tied up than the budget choice. */
  restOfChoice: number
  /** Of the sales in the period, after their costs and fee. */
  result: number
  piecesSold: number
  costsSet: boolean
  /** The owner's number, not a forecast. Null: no held piece has a hoped price. */
  waiting: number | null
  noHopedPrice: number
  points: MoneyPointDto[]
  holdings: MoneyHoldingDto[]
  at: DateTime
  /** What the sales of the period brought, before costs and fee. */
  soldFor: number
  /** Pieces of the purchases bought in the period (plans are not bought), and their buying price without costs. */
  piecesBought: number
  boughtFor: number
}

export interface MoneyPointDto {
  day: DateOnly
  result: number
  /** From the start of the period to that day. */
  total: number
}

export interface MoneyHoldingDto {
  flipId: number
  name: string
  tiedUpLeft: number
  piecesLeft: number
  boughtAt: DateOnly
  sellBy: DateOnly | null
  /** Below 0: past the sell-by day. Null: no day. */
  daysLeft: number | null
  daysHeld: number
  belowBreakEven: boolean
  direction: HoldDirection
  judgeOn: DateOnly | null
  /** The cheapest shop price 14 days ago. */
  from: number | null
  /** The cheapest shop price now. Null: no shop price to follow (no shop product, or none known), so no direction. */
  to: number | null
}

// ---- data health (DashboardDtos.cs, docs/PLAN_0.12.md, section 11) ----

/** One market day by day, from the rows of source_days (one per site and day, written at 06:00). What the app read, not what the sites have. */
export interface DashboardHealthDto {
  market: string
  /** 14, 30 or 90 days, today included. */
  period: number
  from: DateOnly
  /** The first row of any site. Null: no row yet. */
  firstDay: DateOnly | null
  historySince: DateOnly | null
  usualFrom: DateOnly | null
  /** Every day of the period, oldest first. */
  days: HealthDayDto[]
  now: HealthNowDto
  /** Sites for each choice of Show: a choice's number is the number of rows it opens. */
  counts: HealthCountsDto
  show: string
  total: number
  /** One page, the worst first. */
  sites: HealthSiteDto[]
  page: number
  pages: number
  at: DateTime
}

/** All sites of the market on one day. Abroad: goods are offers held, seen the offers that may be shown. */
export interface HealthDayDto {
  day: DateOnly
  /** Sites with a row that day. 0: the day was not counted. */
  sites: number
  goods: number
  /** Seen in the 2 days before, as in 0.10. */
  seen2d: number
  /** Seen in the 7 days before. Null: no row of that day can tell it (before 0.13). */
  seen7d: number | null
  /** Of goods seen in 7 days, weighted by goods. Null: no row, no goods, or no row that can tell it. */
  sharePct: number | null
  failedRuns: number
  /** Pages read (calls, abroad) the day before. */
  pages: number
  at: DateTime | null
}

export interface HealthNowDto {
  needFix: number
  newSinceYesterday: number
  toDecide: number
  errors: number
  /** Of the newest day with rows. */
  sharePct: number | null
  day: DateOnly | null
  at: DateTime | null
}

export interface HealthCountsDto {
  all: number
  needsFix: number
  toDecide: number
  needsYou: number
  errors: number
  stopped: number
  slow: number
}

export type HealthAction = 'readRules' | 'noRobots' | 'resume' | 'savePage' | 'switchOn' | 'leaveOut' | 'pageChanged' | 'soldOut' | 'wait' | 'nothing'

export interface HealthSiteDto {
  code: string
  name: string
  action: HealthAction
  trouble: SiteTrouble | null
  /** Only the days with a row: a day that is not here stays empty. */
  cells: HealthCellDto[]
}

export interface HealthCellDto {
  day: DateOnly
  goods: number
  /** Null: no goods. */
  sharePct: number | null
  failedRuns: number
}

// ---- USA vs Georgia (DashboardDtos.cs, docs/PLAN_0.12.md, section 12) ----

/** Every Georgian product with a paired eBay offer, in eBay's own order, never sorted by the difference. A live snapshot: no US number is kept. */
export interface DashboardUsaDto {
  marketOn: boolean
  ebay: UsaEbayDto
  /** Null: no dollar rate, so no landed price. */
  rateDay: DateOnly | null
  use: LandedUse
  kind: string | null
  kinds: UsaKindDto[]
  /** Of all rows of the chosen kind, not only this page. */
  counts: UsaCountsDto
  rows: UsaRowDto[]
  total: number
  page: number
  pageSize: number
  /** eBay offers that may be shown now. */
  compared: number
  at: DateTime
  /** us-shops, ebay-us or bestbuy (docs/PLAN_0.14.md, section 7.5). */
  source: string
  /** "Read US shops" and the shops kept: the empty state says what is missing. */
  usShops: UsaShopsDto | null
  /** Shops that the numbers of all rows rest on. */
  shops: number
  newestAt: DateTime | null
  oldestAt: DateTime | null
}

export interface UsaEbayDto {
  /** Switched on and not stopped. */
  on: boolean
  key: KeyStateDto
}

export interface UsaKindDto {
  code: string
  name: string
  count: number
}

export interface UsaCountsDto {
  paired: number
  cheaper: number
  dearer: number
  same: number
  noTotal: number
  noGeorgia: number
}

export interface UsaRowDto {
  productId: number
  name: string
  kind: string
  kindName: string
  offer: AbroadOfferDto
  way: PairWay
  why: string | null
  /** For the chosen use. Null: no dollar rate. */
  landed: LandedDto | null
  /** The cheapest current new Georgian shop. Null: none seen in the last 7 days. */
  georgia: ShopPriceDto | null
  shops: number
  checkFirst: boolean
  /** Landed minus Georgia: below 0 when landed is cheaper. Never a profit. */
  differenceGel: number | null
  differencePct: number | null
}

// ---- goods that disappear (docs/PLAN_0.13.md, section 5). Always "disappeared", never "sold": we see asking prices, not sales. ----

/** Fast: at least half disappeared within 14 days. Slow: at most 10% within 30 days. Between: neither. */
export type GoneVerdict = 'fast' | 'slow' | 'between' | 'notEnough' | 'tooEarly'

/** Why a disappearance or an item is not counted (docs/PLAN_0.13.md, section 5.2). */
/** relisted: within 14 days of the card going, the same shop offered the same product under another card. */
export type GoneReason = 'startedBefore' | 'rareReads' | 'siteTrouble' | 'aggregator' | 'rotatingList' | 'cameBack' | 'waiting' | 'cannotTell' | 'relisted'

export interface GoneShareDto {
  /** Of cases, disappeared within the window. */
  gone: number
  /** Clean items first seen long enough ago to judge the window: the cohort. */
  cases: number
}

export interface GoneLeftOutDto {
  reason: GoneReason
  count: number
}

export interface GoneKindDto {
  kind: string
  name: string
  /** Of the window chosen. */
  cohort: number
  shops: number
  within14: GoneShareDto | null
  within30: GoneShareDto | null
  /** Of those that disappeared within the window chosen: the last day seen minus the first, plus one. */
  medianDays: number | null
  /** Seen again within 14 days of being noticed gone: not counted. */
  cameBack: number
  verdict: GoneVerdict
  /** Cases a verdict needs. */
  needed: number
  tooEarlyFrom: DateOnly | null
  firstDay: DateOnly | null
  lastDay: DateOnly | null
}

export interface GoneChoiceDto {
  code: string
  name: string
}

export interface GoneSecondHandDto {
  /** Second-hand ads that we saw go. */
  removed: number
  sitesRead: number
  sitesStopped: number
}

/** Dashboards, Disappeared (docs/PLAN_0.13.md, section 5.1). */
export interface DashboardGoneDto {
  /** Counted live at this time. */
  asOf: DateTime
  window: number
  /** The cohort of the window: clean items, old enough to judge. */
  cases: number
  within: number
  medianDays: number | null
  /** With no case yet: the first day the window can be judged. */
  tooEarlyFrom: DateOnly | null
  leftOut: GoneLeftOutDto[]
  kinds: GoneKindDto[]
  kindChoices: GoneChoiceDto[]
  shopChoices: GoneChoiceDto[]
  secondHand: GoneSecondHandDto
  /** The first day disappearances were kept. Those before it are partly lost. */
  keptSince: DateOnly | null
  /** Only items first seen from this day on are counted. */
  periodFrom: DateOnly
  /** With one kind chosen: its products with a counted case, those that can be judged first, the fastest first, at most 50. Else empty. */
  products: GoneProductRowDto[]
  /** With one kind chosen: all its products with a counted case. */
  productCount: number
}

/** One product of the chosen kind, from the same counts as a product page: the 14-day window. */
export interface GoneProductRowDto {
  productId: number
  /** The title of one of its shop items. */
  name: string
  cohort: number
  shops: number
  within14: GoneShareDto | null
  medianDays: number | null
  verdict: GoneVerdict
  tooEarlyFrom: DateOnly | null
}

export interface GoneCaseDto {
  shop: string
  firstSeen: DateOnly
  lastSeen: DateOnly
  goneOn: DateOnly
  backOn: DateOnly | null
  /** Why it is not counted. Null: it counts. */
  leftOut: GoneReason | null
  /** Not left out, but its good is too young for the 14-day cohort: it counts from this day. Null: it counts now, or it is left out. */
  countsFrom: DateOnly | null
}

/** A product page, How fast it disappears: each shop of it is one case. */
export interface ProductGoneDto {
  verdict: GoneVerdict
  cohort: number
  shops: number
  within14: GoneShareDto | null
  needed: number
  neededShops: number
  tooEarlyFrom: DateOnly | null
  cases: GoneCaseDto[]
}

/** The tag of an idea row: only fast or slow, with its numbers. */
export interface GoneSpeedDto {
  verdict: GoneVerdict
  gone: number
  cases: number
  /** 14 for fast, 30 for slow. */
  window: number
}

// ---- how ideas turned out (docs/PLAN_0.13.md, section 6) ----

/** chance, budget, niche, good, usa, hold. */
export type IdeaKind = 'chance' | 'budget' | 'niche' | 'good' | 'usa' | 'hold'
/** held, shrank, gone, unknown. */
export type IdeaResult = 'held' | 'shrank' | 'gone' | 'unknown'

/** Resell, How ideas did: every kind of idea after one window. Asking prices, not sales; only Flips is money really made. */
export interface IdeasResultsDto {
  asOf: DateTime
  /** 7, 30 or 90. */
  after: number
  kind: string | null
  written: number
  writtenSince: DateOnly | null
  judged: number
  held: number
  /** Of the judged, those with no price or no gap: nothing was measured, so shares leave them out. */
  unknown: number
  /** With all kinds, good prices are left out: they compare the lowest price seen later with their own price. */
  medianChangePct: number | null
  /** The judged cases with a change that the middle change rests on (unknown ones have none). */
  medianOf: number
  /** Nothing of the window can be judged before this day. */
  tooEarlyFrom: DateOnly | null
  /** A share and a bar need so many judged cases of a kind. */
  needed: number
  kinds: IdeaKindResultDto[]
  flips: FlipSummaryDto
}

export interface IdeaKindResultDto {
  kind: string
  written: number
  judged: number
  held: number
  shrank: number
  gone: number
  unknown: number
  medianChangePct: number | null
  medianOf: number
  /** The next look of an idea not judged yet, tomorrow at the earliest. */
  tooEarlyFrom: DateOnly | null
  enough: boolean
}

export interface IdeaRowsDto {
  rows: IdeaRowDto[]
  total: number
  page: number
  pageSize: number
}

export interface IdeaRowDto {
  id: number
  day: DateOnly
  kind: string
  productId: number | null
  name: string | null
  price: number | null
  priceSeenAt: DateTime | null
  reference: number | null
  /** When the compared-to shop price was seen. Null for a usual price (good) or a break-even (hold). */
  referenceSeenAt: DateTime | null
  reason: string | null
  /** No longer on sale since this day: a fact, never a result. */
  disappearedOn: DateOnly | null
  looks: IdeaLookDto[]
}

export interface IdeaLookDto {
  after: number
  due: DateOnly
  result: string | null
  referenceNow: number | null
  lowestNow: number | null
  changePct: number | null
}

// ---- help me sell (docs/PLAN_0.13.md, section 9) ----

export type SellCondition = 'newSealed' | 'newOpened' | 'usedLikeNew' | 'usedWorn'

export type SellWarranty = 'none' | 'shop' | 'maker'

export type SellCity = 'tbilisi' | 'batumi' | 'kutaisi' | 'rustavi' | 'zugdidi' | 'gori' | 'other'

export type SellBasis = 'shop' | 'used' | 'none'

/** His choices, saved on the purchase. */
export interface SellFactsDto {
  condition: SellCondition
  withBox: boolean
  warranty: SellWarranty
  /** "2027-05". Only with a warranty. */
  warrantyUntil: string | null
  included: string[]
  city: SellCity
  canTalk: boolean
  georgian: boolean
  note: string | null
}

export interface SellShopDto {
  price: number
  shopName: string
  seenAt: DateTime
  /** Seen at most 7 days ago. False: shown with its age, used for nothing. */
  current: boolean
}

export interface SellPriceDto {
  top: number | null
  bottom: number
  start: number | null
  basis: SellBasis
  below: boolean
  firstOfferPct: number
  shop: SellShopDto | null
  used: SecondHandDto | null
  usedFrom: DateOnly | null
  usedTo: DateOnly | null
  breakEven: number
  buyPriceGel: number
  costsGel: number
  sellingFeePct: number
  pieces: number
  hoped: number | null
}

export interface SellTextDto {
  en: string
  ka: string | null
  price: number | null
  removedPhone: boolean
}

export interface SellSiteDto {
  code: string
  name: string
  url: string
  ads: number
  lastSeen: DateTime | null
  canRead: boolean
}

export interface SellDto {
  flipId: number
  title: string
  name: string
  place: string
  piecesLeft: number
  facts: SellFactsDto
  includedChoices: string[]
  /** Packed goods: the choice of the box and its sentence. False for cars, car parts and real estate. */
  boxed: boolean
  price: SellPriceDto
  text: SellTextDto
  sites: SellSiteDto[]
}

// ---- When prices move, from our own history (docs/PLAN_0.13.md, section 10) ----

/** One full week, Monday to Sunday in Tbilisi, of shop offers that started. */
export interface TimingWeekDto {
  /** The Monday. */
  week: DateOnly
  starts: number
  /** Of the goods of the shop sites, the part seen in the 7 days up to the end of the week (0 to 1). Null: no row can tell. */
  seenShare: number | null
  /** Fewer than half of the goods were seen: "Few sites read", never a low week. */
  gap: boolean
  /** The first day of a holiday period with a day in this week. */
  holiday: DateOnly | null
}

/** Public holidays less than 14 days apart, as one period. */
export interface TimingPeriodDto {
  first: DateOnly
  last: DateOnly
  names: string[]
}

/** The last 8 weeks of the kind's index that have a link. */
export interface TimingLatelyDto {
  weeks: number
  down: number
  up: number
  firstWeek: DateOnly
  lastWeek: DateOnly
  from: number
  to: number
}

export interface TimingHolidayDto {
  period: TimingPeriodDto
  /** From 7 days before its first day to 7 days after its last. */
  windowStarts: number
  /** In the 7 days before its first day. */
  weekBefore: number
  /** Against the usual week. Null: the usual week has no start. */
  times: number | null
  more: boolean
}

export interface TimingHolidaysDto {
  periods: number
  more: number
  usualWeek: number
  times: number | null
  /** More in at least 2 of every 3 periods. Else "no clear change". */
  met: boolean
  seen: TimingHolidayDto[]
}

export interface TimingMonthDto {
  year: number
  month: number
  changePct: number
  weeks: number
}

/** The first day each part can say something. Null: it can already, or the day is not known. */
export interface TimingTooEarlyDto {
  offers: DateOnly | null
  lately: DateOnly | null
  holidays: DateOnly | null
  months: DateOnly | null
}

export interface TimingProductDto {
  id: number
  name: string
  /** Offers of it that started in the last 30 days. */
  starts: number
  shops: number
  lastEnded: DateOnly | null
}

/** Resell, When to buy, From our prices. */
export interface TimingDto {
  asOf: DateTime
  kindCode: string
  kindName: string
  product: TimingProductDto | null
  historyFrom: DateOnly | null
  weeks: number
  weeksNeeded: number
  holidaysSeen: number
  holidaysNeeded: number
  monthsSeen: number
  monthsNeeded: number
  /** Offers that started in the last 28 days, up to yesterday. */
  recentStarts: number
  offerWeeks: TimingWeekDto[]
  periods: TimingPeriodDto[]
  lately: TimingLatelyDto | null
  holidays: TimingHolidaysDto | null
  months: TimingMonthDto[] | null
  tooEarlyFrom: TimingTooEarlyDto
}

// ---- server mode: the owner's login (docs/PLAN_0.13.md, section 11.3). On this PC these routes answer 404. ----

export interface LoginDto {
  user: string
  password: string
}

export interface MeDto {
  user: string
}

// ---- US shops (docs/PLAN_0.14.md, sections 5, 7.6 and 9) ----

/** What the owner chose for US shops. */
export interface UsShopSettings {
  /** "Read US shops": off at first. It needs the USA switched on too. */
  on: boolean
  /** Per group code: switched off, or another "most shops". A group without a line has its defaults. */
  groups: Record<string, UsGroupSetting>
  /** Kind codes whose items are not stored. */
  leftOutKinds: string[]
  onSince: DateTime | null
}

export interface UsGroupSetting {
  on: boolean
  /** One of 0, 100, 300, 500, 1000, 2000. */
  most: number
}

/** The state of the one US lane. */
export interface UsLaneState {
  waitUntil: DateTime | null
  hits: UsLaneHit[]
  pausedUntil: DateTime | null
  pausedOn: DateOnly[]
  stoppedOn: DateOnly | null
}

export interface UsLaneHit {
  at: DateTime
  host: string
}

/** Where a host of the US shop list stands. */
export type UsShopState =
  | 'waiting'
  | 'ok'
  | 'robotsForbids'
  | 'refused'
  | 'passwordPage'
  | 'notShopify'
  | 'notDollars'
  | 'notUsa'
  | 'tooSmall'
  | 'groupFull'
  | 'neverRead'
  | 'moved'
  | 'otherGoods'

/** What the one US lane does now. Off: the USA or "Read US shops" is off. Stopped: three paused days in a row switched it off. */
export type UsLaneMode = 'off' | 'reading' | 'waiting' | 'paused' | 'stopped'

export interface UsGroupDto {
  code: string
  name: string
  on: boolean
  most: number
  defaultMost: number
  /** Shops of the group that are read. */
  kept: number
}

/** The US shops at a glance. Every number is counted, none guessed. */
export interface UsShopsSummaryDto {
  marketOn: boolean
  on: boolean
  shops: number
  kept: number
  readIn7Days: number
  refused: number
  robotsForbids: number
  passwordPage: number
  waiting: number
  offByYou: number
  other: number
  sentToday: number
  dayLimit: number
  sentThisHour: number
  hourLimit: number
  /** Of the answers, as read (after unpacking). */
  bytesToday: number
  lane: UsLaneMode
  laneUntil: DateTime | null
  laneWhy: string | null
  /** Days between two readings of one shop: 7, or more when the day cannot hold all that is due. */
  roundDays: number
  pagesAShop: number
  gapSeconds: number
  items: number
  itemShops: number
  newestAt: DateTime | null
  oldestAt: DateTime | null
  stoppedOn: DateOnly | null
  groups: UsGroupDto[]
  neverRead: string
  userAgent: string
  /** Hosts that came from the owner's files. */
  listHosts: number
  /** Of those, the ones the check has finished with. */
  checked: number
  checksToday: number
  /** Requests of the day the check may have: what reading and the refresh leave. */
  checkShare: number
  /** An estimate. Null: none waits, or the share is 0. */
  checkDaysLeft: number | null
  /** <code>items</code> is the estimate of PostgreSQL: say "about". */
  itemsAbout: boolean
  /** Shops read now: kept, not stopped, of a type switched on, read at least once. */
  readNow: number
  /** The most requests the pauses between them allow in a day, below dayLimit. */
  reachADay: number
}

/** What a file of hosts gave: the hosts kept for the check, and the lines dropped by reason. No request was sent. */
export interface UsImportResultDto {
  kept: number
  noHost: number
  duplicate: number
  known: number
  neverRead: number
  notUs: number
  myShopify: number
  tooMany: number
  dnsCheck: boolean
}

/** One host of the US shop list. Nothing of a person. */
export interface UsShopRowDto {
  id: number
  host: string
  name: string | null
  state: UsShopState
  reason: string | null
  group: string | null
  groupName: string | null
  lastReadAt: DateTime | null
  roundDoneOn: DateOnly | null
  nextPage: number
  items: number
  /** Pages asked today, robots.txt not counted. */
  pagesToday: number
  offByOwner: boolean
  /** Stopped by the owner; a refused shop is never read again. */
  canReadAgain: boolean
  onlyFirstPage: boolean
}

export interface UsShopsPageDto {
  rows: UsShopRowDto[]
  total: number
  page: number
  pageSize: number
}

export interface UsShopsInputDto {
  on: boolean
  groups: Record<string, UsGroupSetting> | null
  leftOutKinds: string[] | null
}

// ---- US shops next to Georgian products (docs/PLAN_0.14.md, section 7) ----

/** What a US shop says of its item beyond the price. Asking prices; no US tax or shipping. */
export interface UsShopFactsDto {
  /** Other versions cost more. */
  priceFrom: boolean
  oldUsd: number | null
  /** Of the cheapest version. Null: none given, the weight of its kind is used (an estimate). */
  grams: number | null
  inStock: boolean
  /** US shops of which this is the cheapest landed. 1 elsewhere. */
  shops: number
  oldestSeenAt: DateTime | null
}

/** "US shops" of a product page: the 5 cheapest landed first. */
export interface UsShopBlockDto {
  marketOn: boolean
  readingOn: boolean
  shopsKept: number
  lines: AbroadLineDto[]
  total: number
  shops: number
  rateDay: DateOnly | null
  notes: string[]
  /** The cheapest current new price of a Georgian shop, as USA vs Georgia sets a US line against it. */
  georgiaGel: number | null
}

/** Under a search: US shop items like the words, never a pair. */
export interface UsShopFindDto {
  marketOn: boolean
  lines: AbroadOfferDto[]
  rateDay: DateOnly | null
}

/** "Same in the USA?" for US shop items, keyed by the item id. */
export interface UsShopPairsDto {
  marketOn: boolean
  lines: AbroadPairDto[]
  /** Ask with after=next for more. Null: no more. */
  next: number | null
}

export interface UsaShopsDto {
  on: boolean
  kept: number
}
