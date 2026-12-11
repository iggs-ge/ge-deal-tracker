// Made-up markets, sources abroad, keys and "What to look for in the USA" (docs/PLAN_0.11.md, section 4), for `npm run dev:mock`. No real key is here.
import type {
  AbroadAction,
  AbroadBlockDto,
  AbroadCondition,
  AbroadLineDto,
  AbroadPairDto,
  AbroadPairInputDto,
  AbroadPairsDto,
  AbroadPartDto,
  AbroadOfferDto,
  AbroadOffersDto,
  AbroadSearchDto,
  AbroadSearchInputDto,
  DashboardUsaDto,
  UsaRowDto,
  UsShopBlockDto,
  UsShopFindDto,
  UsShopPairsDto,
  AbroadSourceHealthDto,
  AbroadSourceDto,
  AppSettings,
  ImportCostDto,
  ImportFell,
  ImportFellDto,
  ImportIdeaDto,
  ImportIdeasDto,
  ImportCostInputDto,
  LandedDto,
  LandedUse,
  KeyInputDto,
  KeyStateDto,
  KeyTestDto,
  KeyWait,
  MarketDto,
  MarketHealthDto,
  NicheRisk,
  RulesAnswer,
  ShopLineDto,
  SourceDto,
  SourceUpdateDto,
} from '../src/api/types'
import type { MockResponse, Scenario } from './mock'
import { NO_HEALTH } from './mockHealth'
import { FORWARDERS, RATE_DAY } from './mockImport'
import { IPHONE_ID, LEGO_ID } from './mockShops'
import sourceFile from '../../src/GeDeals.Core/Abroad/abroad-sources.json' with { type: 'json' }

const HOUR = 3_600_000
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()
const addDays = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10)
const problem = (status: number, detail: string, code?: string, errors?: Record<string, string[]>): MockResponse => ({ status, body: { title: 'Problem', status, detail, code, errors } })

interface Abroad {
  code: string
  name: string
  baseUrl: string
  termsUrl: string
  info: Omit<AbroadSourceDto, 'approval' | 'key' | 'callsToday'>
}

/** The real list of sources abroad (abroad-sources.json): its words, steps, links and hours, so that the mock shows what the app says. */
const fromFile = (code: string): Abroad => {
  const x = sourceFile.sources.find((s) => s.code === code)!
  return {
    code: x.code, name: x.name, baseUrl: x.baseUrl, termsUrl: x.termsUrl,
    info: {
      access: x.access as AbroadSourceDto['access'], says: x.says, needsApproval: x.needsApproval, keyFields: x.keyFields, quota: x.quota, limits: x.limits, howTo: x.howTo, links: x.links,
      readEveryHours: x.readEveryHours, shownHours: x.shownHours, keptHours: x.keptHours,
    },
  }
}
const EBAY = fromFile('ebay-us')
const BEST_BUY = fromFile('bestbuy')

interface State {
  enabled: boolean
  rules: RulesAnswer | null
  key: boolean
  workedAt: string | null
  error: string | null
  /** A refused key stops the source at once, as the server does (SiteClient): the time of that stop. */
  stoppedAt: string | null
  limit: number
  calls: number
}

/** The landed price of the import mock: one set of rules for "Cost of a US price" and for offers. */
type Landed = (input: ImportCostInputDto, use: LandedUse, source?: string) => LandedDto

export function createAbroad(scenario: Scenario, settings: () => AppSettings, landed: Landed, usReading: () => { on: boolean; kept: number } = () => ({ on: false, kept: 0 })) {
  const full = scenario === 'full' || scenario === 'running'
  const state: Record<string, State> = {
    [EBAY.code]: { enabled: false, rules: full ? 'read' : null, key: false, workedAt: null, error: null, stoppedAt: null, limit: 400, calls: 0 },
    [BEST_BUY.code]: { enabled: full, rules: full ? 'read' : null, key: full, workedAt: full ? ago(2 * HOUR) : null, error: null, stoppedAt: null, limit: 300, calls: full ? 12 : 0 },
  }
  let nextId = 500
  const search = (part: Partial<AbroadSearchDto> & Pick<AbroadSearchDto, 'id' | 'title' | 'madeBy'>): AbroadSearchDto => ({
    market: 'US', source: null, productId: null, kindCode: null, brand: null, words: null, conditions: ['new'], maxUsd: null, paused: false, weightKg: null, boxCm: null, reads: [], createdAt: ago(3 * 24 * HOUR), ...part,
  })
  let searches: AbroadSearchDto[] = full
    ? [
        search({ id: 1, title: 'LEGO Disney Maleficent\'s Dragon 43240', madeBy: 'product', productId: LEGO_ID }),
        search({ id: 2, title: 'Headphones, Sony', madeBy: 'kind', kindCode: 'headphones', brand: 'Sony', conditions: ['new', 'opened'], maxUsd: 250 }),
        search({ id: 3, title: 'Apple iPhone 15 128 GB', madeBy: 'ideas', productId: IPHONE_ID }),
        search({ id: 4, title: 'dyson v15', madeBy: 'words', words: 'dyson v15', paused: true }),
      ]
    : []

  const sources = [EBAY, BEST_BUY]
  const usaOn = () => settings().markets.includes('US')
  const approved = (x: Abroad) => !x.info.needsApproval || settings().approvals[x.code]?.state === 'approved'
  const waits = (x: Abroad): KeyWait | null =>
    !usaOn() ? 'marketOff' : state[x.code].rules !== 'read' ? 'rules' : !approved(x) ? 'approval' : null
  const keyOf = (x: Abroad): KeyStateDto => ({ set: state[x.code].key, workedAt: state[x.code].workedAt, lastError: state[x.code].error, waits: waits(x) })
  const readable = () => sources.filter((x) => state[x.code].enabled && state[x.code].key && !state[x.code].error && waits(x) === null).map((x) => x.code)

  const dto = (x: Abroad): SourceDto => {
    const s = state[x.code]
    return {
      ...NO_HEALTH,
      code: x.code, name: x.name, baseUrl: x.baseUrl, connectorLevel: 1, categories: [], enabled: s.enabled, minSecondsBetweenRequests: 3,
      blockedAt: s.error ? s.stoppedAt : null, blockedReason: s.error ? `${x.name} refused your key (${s.error}).` : null, blockedKind: s.error ? 'refused' : null, retryAfter: null,
      dailyPageLimit: s.limit, pagesToday: s.calls, watchedPagesPerDay: 0, health: s.error ? 'blocked' : s.workedAt ? 'ok' : s.enabled ? 'neverRun' : 'off', listingCount: 0, lastRun: null,
      lastSuccessAt: s.workedAt, savedAt: null, errorsLast24h: 0, group: 'abroad', readEveryDays: 1, shopItemCount: 0, notRecognisedCount: 0, roundDays: null, roundDoneOn: null, cutLists: 0,
      reader: null, own: false, sells: [], siteGoods: null, goods: 0, nextOn: null, needsYou: s.error && s.enabled ? 'keyRefused' : s.rules === null ? 'readRules' : null, termsUrl: x.termsUrl,
      firstForMe: false, shopGroup: null, offBecause: null, troubleSince: s.error ? s.stoppedAt!.slice(0, 10) : null, moved: [], lastSeenOn: null, market: 'US',
      abroad: { ...x.info, approval: x.info.needsApproval ? (settings().approvals[x.code] ?? { state: 'notApplied', on: null }) : null, key: keyOf(x), callsToday: s.calls },
    }
  }

  const asks = (line: AbroadSearchDto, x: Abroad) =>
    line.words ?? (line.kindCode ? `${line.brand ?? ''} ${line.title.split(',')[0]}`.trim() : line.productId !== LEGO_ID ? line.title : x === BEST_BUY ? 'model 43240 by LEGO' : 'LEGO 43240')
  const withReads = (line: AbroadSearchDto): AbroadSearchDto => ({
    ...line,
    reads: sources
      .filter((x) => line.source === null || line.source === x.code)
      .map((x) => {
        const read = state[x.code].workedAt && !line.paused && readable().includes(x.code) ? ago((line.id % 100) * 600_000) : null
        return { source: x.code, name: x.name, asks: asks(line, x), readAt: read, nextAt: read && new Date(Date.parse(read) + x.info.readEveryHours * HOUR).toISOString() }
      }),
  })

  const test = (x: Abroad): KeyTestDto => {
    const s = state[x.code]
    // A key that begins with "bad" is refused, so the dialog can be seen in both ways.
    if (s.error) return { key: keyOf(x), outcome: 'refused', message: `${x.name} refused your key (${s.error}).` }
    s.workedAt = new Date().toISOString()
    s.calls++
    return { key: keyOf(x), outcome: 'works', message: 'Your key works. 1 call used.' }
  }

  // Offers that a source read (docs/PLAN_0.11.md, section 6): Best Buy's once its key works, eBay's once eBay is on with a working key. Every state:
  // a weight of the source, a kind without a weight, one above 300 ₾ for own use, and one older than it may be shown.
  interface Held {
    offer: Omit<AbroadOfferDto, 'landedResellGel' | 'landedOwnGel' | 'estimates' | 'missing'>
    weightKg: number | null
    shown: boolean
  }
  const made = Date.now()
  const offer = (o: Partial<AbroadOfferDto> & Pick<AbroadOfferDto, 'id' | 'source' | 'title' | 'priceUsd' | 'searchId'>, weightKg: number | null = null, shown = true): Held => {
    const x = sources.find((s) => s.code === o.source)!
    const seenAt = new Date(made - (shown ? (o.id % 100) * 600_000 : (x.info.shownHours + 1) * HOUR)).toISOString()
    return {
      offer: {
        sourceName: x.name, condition: 'new', shippingUsd: null, seenAt, shownUntil: new Date(Date.parse(seenAt) + x.info.shownHours * HOUR).toISOString(), url: `https://example.com/${o.source}/${o.id}`,
        kind: null, kindName: null, rank: null, attribution: o.source === BEST_BUY.code ? 'Data from Best Buy' : null, shop: null, ...o,
      },
      weightKg,
      shown,
    }
  }
  const allOffers: Held[] = [
    offer({ id: 9001, source: 'bestbuy', title: 'LEGO - Disney Maleficent\'s Dragon Form 43240', priceUsd: 47.99, searchId: 1, kind: 'construction-sets', kindName: 'Construction sets' }, 0.7),
    offer({ id: 9002, source: 'bestbuy', title: 'LEGO - Disney Maleficent\'s Dragon Form 43240 - Open-Box', priceUsd: 44.99, searchId: 1, condition: 'opened', kind: 'construction-sets', kindName: 'Construction sets' }),
    offer({ id: 9003, source: 'bestbuy', title: 'Sony - WH-1000XM5 Wireless Noise-Canceling Headphones', priceUsd: 329.99, searchId: 2, kind: 'headphones', kindName: 'Headphones' }, 0.9),
    offer({ id: 9004, source: 'bestbuy', title: 'Sony - ULT FIELD 1 Wireless Speaker', priceUsd: 99.99, searchId: 2 }),
    offer({ id: 9005, source: 'bestbuy', title: 'Sony - WH-CH720N Headphones', priceUsd: 99.99, searchId: 2, kind: 'headphones', kindName: 'Headphones' }, 0.5, false),
    offer({ id: 9101, source: 'ebay-us', title: 'LEGO Disney Maleficent\'s Dragon Form 43240 New Sealed', priceUsd: 54.99, shippingUsd: 6.5, searchId: 1, rank: 1, kind: 'construction-sets', kindName: 'Construction sets' }),
    offer({ id: 9102, source: 'ebay-us', title: 'LEGO 43240 Maleficent\'s Dragon - open box, bags sealed', priceUsd: 41, searchId: 1, rank: 2, condition: 'opened', kind: 'construction-sets', kindName: 'Construction sets' }),
    offer({ id: 9103, source: 'ebay-us', title: 'Sony WH-1000XM5 Black - Used, very good', priceUsd: 199, shippingUsd: 0, searchId: 2, rank: 1, condition: 'used', kind: 'headphones', kindName: 'Headphones' }),
    offer({ id: 9104, source: 'ebay-us', title: 'Apple iPhone 15 128GB Unlocked - Black', priceUsd: 629, shippingUsd: 0, searchId: 3, rank: 1, kind: 'phones', kindName: 'Mobile phones' }), // eBay gives no weight
  ]
  const read = (code: string) => state[code].workedAt !== null && !state[code].error && (code === BEST_BUY.code || state[code].enabled)
  const costOf = (held: Held, use: LandedUse) =>
    landed({ priceUsd: held.offer.priceUsd, shippingUsd: held.offer.shippingUsd, kind: held.offer.kind ?? 'other', weightKg: held.weightKg, boxCm: null }, use, held.offer.sourceName)
  const withCost = (held: Held): AbroadOfferDto => {
    const resell = costOf(held, 'resell')
    return { ...held.offer, landedResellGel: resell.totalGel, landedOwnGel: costOf(held, 'own').totalGel, estimates: resell.estimates, missing: resell.missing }
  }
  const offers = (query: URLSearchParams): AbroadOffersDto => {
    const searchId = Number(query.get('searchId') ?? NaN)
    const productId = Number(query.get('productId') ?? NaN)
    const held = allOffers.filter(
      (x) => usaOn() && read(x.offer.source) && (Number.isNaN(searchId) || x.offer.searchId === searchId) && (Number.isNaN(productId) || searches.find((s) => s.id === x.offer.searchId)?.productId === productId),
    )
    const shown = held.filter((x) => x.shown).map(withCost)
    const ordered = [
      ...shown.filter((x) => x.source === BEST_BUY.code).toSorted((a, b) => (a.landedResellGel ?? Infinity) - (b.landedResellGel ?? Infinity)),
      ...shown.filter((x) => x.source === EBAY.code).toSorted((a, b) => (a.searchId ?? 0) - (b.searchId ?? 0) || (a.rank ?? 0) - (b.rank ?? 0)),
    ]
    return { marketOn: usaOn(), offers: ordered, total: ordered.length, page: 1, pageSize: 50, held: held.length, notShown: held.length - shown.length, rateDay: scenario === 'empty' ? null : RATE_DAY() }
  }

  // US offers next to Georgian products (docs/PLAN_0.11.md, section 7): Best Buy's LEGO set pairs by its maker code; eBay's set and iPhone are proposed
  // until answered. Open-box and used offers are never paired.
  const answers = new Map<string, 'same' | 'not' | 'skip'>()
  const PHONE_NOTE = 'US iPhones since the 14 have no SIM tray (eSIM only); eBay phones may be locked to a US carrier.'
  // The same goods as in mockShops.ts, at the same shops and prices.
  const georgian: Record<number, AbroadPairDto['product']> = {
    [LEGO_ID]: { productId: LEGO_ID, kind: 'construction-sets', kindName: 'Construction sets', shopCount: 2, shops: [
      { shopName: 'Tsignis Taro', title: "LEGO Disney Maleficent's Dragon Form 43240", price: 299, seenAt: ago(3 * HOUR) },
      { shopName: 'Kalaki Market', title: "LEGO Disney Maleficent's Dragon Form 43240", price: 320, seenAt: ago(26 * HOUR) },
    ] },
    [IPHONE_ID]: { productId: IPHONE_ID, kind: 'phones', kindName: 'Mobile phones', shopCount: 1, shops: [{ shopName: 'Teqnopolisi', title: 'Apple iPhone 15 128GB Black', price: 2399, seenAt: ago(5 * HOUR) }] },
  }
  const SHOP_CODE: Record<string, string> = { 'Tsignis Taro': 'tsigni', 'Kalaki Market': 'kalaki', Teqnopolisi: 'teqno' }
  const proposals: Record<number, Pick<AbroadPairDto, 'reason' | 'why' | 'usKey' | 'model' | 'wholeModel' | 'notes'> & { productId: number }> = {
    9101: { productId: LEGO_ID, reason: 'legoSet', why: 'Same LEGO set number 43240', usKey: 'ebay-epid:2316580415', model: null, wholeModel: false, notes: [] },
    9104: { productId: IPHONE_ID, reason: 'model', why: 'Same model by the titles: Apple iPhone 15, 128 GB', usKey: 'device:apple|phones|15|memory=128', model: 'Apple iPhone 15, 128 GB', wholeModel: true, notes: [PHONE_NOTE] },
  }
  const shownOffers = () => allOffers.filter((x) => usaOn() && read(x.offer.source) && x.shown)
  const lineOf = (held: Held, productId: number): AbroadLineDto | null => {
    if (held.offer.condition !== 'new') return null
    if (held.offer.source === BEST_BUY.code) return held.offer.id === 9001 && productId === LEGO_ID ? { offer: withCost(held), way: 'makerCode', reason: null, why: "By Best Buy's maker and model number (lego:43240)", usKey: 'bestbuy:9001', saidAt: null } : null
    const proposal = proposals[held.offer.id]
    if (!proposal || proposal.productId !== productId) return null
    const answer = answers.get(`${productId}|${proposal.usKey}`)
    if (answer === 'same') return { offer: withCost(held), way: 'said', reason: proposal.reason, why: 'You said it is the same', usKey: proposal.usKey, saidAt: ago(HOUR) }
    return answer ? null : { offer: withCost(held), way: 'proposed', reason: proposal.reason, why: proposal.why, usKey: proposal.usKey, saidAt: null }
  }
  const partsOf = (lines: AbroadLineDto[]): AbroadPartDto[] =>
    [
      { source: BEST_BUY.code, sourceName: BEST_BUY.name, inSourceOrder: false, lines: lines.filter((x) => x.offer.source === BEST_BUY.code).toSorted((a, b) => (a.offer.landedResellGel ?? Infinity) - (b.offer.landedResellGel ?? Infinity)).slice(0, 5) },
      { source: EBAY.code, sourceName: EBAY.name, inSourceOrder: true, lines: lines.filter((x) => x.offer.source === EBAY.code).slice(0, 5) },
    ].filter((x) => x.lines.length > 0)
  const block = (productId: number): AbroadBlockDto => {
    const rateDay = scenario === 'empty' ? null : RATE_DAY()
    if (!usaOn()) return { marketOn: false, state: 'notLookedFor', parts: [], total: 0, nextLookAt: null, readable: false, notes: [], rateDay, unpaired: 0 }
    const lines = shownOffers().map((x) => lineOf(x, productId)).filter((x) => x !== null)
    const own = shownOffers().filter((x) => searches.find((s) => s.id === x.offer.searchId)?.productId === productId)
    const looked = searches.some((x) => x.productId === productId)
    const notes = georgian[productId]?.kind === 'phones' ? [PHONE_NOTE] : []
    return {
      marketOn: true, state: lines.length > 0 ? 'offers' : looked ? 'nothingNow' : 'notLookedFor', parts: partsOf(lines), total: lines.length,
      nextLookAt: lines.length === 0 && looked && readable().length > 0 ? new Date(Date.now() + 3 * HOUR).toISOString() : null, readable: readable().length > 0, notes, rateDay,
      unpaired: own.filter((x) => !lines.some((l) => l.offer.id === x.offer.id)).length,
    }
  }
  const find = (q: string): AbroadBlockDto => {
    const words = q.toLowerCase().split(/\s+/).filter(Boolean)
    const lines: AbroadLineDto[] = shownOffers().filter((x) => words.every((w) => x.offer.title.toLowerCase().includes(w)))
      .map((x) => ({ offer: withCost(x), way: null, reason: null, why: null, usKey: null, saidAt: null }))
    return { marketOn: usaOn(), state: lines.length > 0 ? 'offers' : 'nothingNow', parts: usaOn() ? partsOf(lines) : [], total: usaOn() ? lines.length : 0, nextLookAt: null, readable: readable().length > 0, notes: [], rateDay: scenario === 'empty' ? null : RATE_DAY(), unpaired: 0 }
  }
  const pairs = (page: number): AbroadPairsDto => {
    const lines: AbroadPairDto[] = shownOffers()
      .filter((x) => x.offer.source === EBAY.code && x.offer.condition === 'new' && proposals[x.offer.id] && !answers.has(`${proposals[x.offer.id].productId}|${proposals[x.offer.id].usKey}`))
      .map((x) => {
        const { productId, ...rest } = proposals[x.offer.id]
        return { product: georgian[productId], offer: withCost(x), ...rest }
      })
    return { marketOn: usaOn(), lines: lines.slice((page - 1) * 30, page * 30), total: lines.length, page, pageSize: 30 }
  }

  // US shop items (docs/PLAN_0.14.md, section 7): asking prices with their ages, the shop's grams where it gives some. No barcode: LEGO numbers and
  // models are only proposals until the owner answers; "Same" for the model of the iPhone holds for eBay and the US shops alike.
  const usItem = (o: { id: number; code: string; name: string; title: string; priceUsd: number; days: number; grams: number | null; kind: string; kindName: string; from?: boolean; oldUsd?: number }): Held => {
    const seenAt = ago(o.days * 24 * HOUR + 2 * HOUR)
    return {
      offer: {
        id: o.id, source: o.code, sourceName: o.name, title: o.title, condition: 'new', priceUsd: o.priceUsd, shippingUsd: null, seenAt,
        shownUntil: new Date(Date.parse(seenAt) + 90 * 24 * HOUR).toISOString(), url: `https://${o.code}/products/${o.id}`, kind: o.kind, kindName: o.kindName, searchId: null,
        rank: null, attribution: null, shop: { priceFrom: o.from ?? false, oldUsd: o.oldUsd ?? null, grams: o.grams, inStock: true, shops: 1, oldestSeenAt: null },
      },
      weightKg: o.grams === null ? null : o.grams / 1000,
      shown: true,
    }
  }
  const LEGO_KIND = { kind: 'construction-sets', kindName: 'Construction sets' }
  const PHONE_KIND = { kind: 'phones', kindName: 'Mobile phones' }
  const usItems: Held[] = [
    usItem({ id: 70001, code: 'brickboxusa.com', name: 'Brick Box USA', title: "LEGO Disney Maleficent's Dragon Form 43240", priceUsd: 49.99, days: 2, grams: 700, ...LEGO_KIND }),
    usItem({ id: 70002, code: 'toyvault.com', name: 'Toy Vault', title: 'LEGO 43240 Disney Maleficent Dragon Form Building Kit', priceUsd: 52.5, days: 5, grams: null, oldUsd: 59.99, ...LEGO_KIND }),
    usItem({ id: 70003, code: 'minifigsandmore.com', name: 'Minifigs and More', title: "LEGO Disney 43240 Maleficent's Dragon Form", priceUsd: 47, days: 1, grams: 680, ...LEGO_KIND }),
    usItem({ id: 70004, code: 'phonedepotusa.com', name: 'Phone Depot USA', title: 'Apple iPhone 15 128GB Black', priceUsd: 599, days: 3, grams: 500, ...PHONE_KIND }),
    usItem({ id: 70005, code: 'gadgetoutlet.com', name: 'Gadget Outlet', title: 'Apple iPhone 15 (128 GB) - Black', priceUsd: 619, days: 6, grams: null, from: true, ...PHONE_KIND }),
  ]
  const IPHONE_MODEL = { reason: 'model' as const, why: 'Same model by the titles: Apple iPhone 15, 128 GB', usKey: 'device:apple|phones|15|memory=128', model: 'Apple iPhone 15, 128 GB', wholeModel: true, notes: [PHONE_NOTE] }
  const usProposals: Record<number, (typeof proposals)[number]> = {
    70001: { productId: LEGO_ID, reason: 'legoSet', why: 'Same LEGO set number 43240', usKey: 'brickboxusa.com:70001', model: null, wholeModel: false, notes: [] },
    70002: { productId: LEGO_ID, reason: 'legoSet', why: 'Same LEGO set number 43240', usKey: 'toyvault.com:70002', model: null, wholeModel: false, notes: [] },
    70003: { productId: LEGO_ID, reason: 'legoSet', why: 'Same LEGO set number 43240', usKey: 'minifigsandmore.com:70003', model: null, wholeModel: false, notes: [] },
    70004: { productId: IPHONE_ID, ...IPHONE_MODEL },
    70005: { productId: IPHONE_ID, ...IPHONE_MODEL },
  }
  const usShown = () => (usaOn() ? usItems : [])
  const usLineOf = (held: Held, productId: number): AbroadLineDto | null => {
    const proposal = usProposals[held.offer.id]
    if (!proposal || proposal.productId !== productId) return null
    const answer = answers.get(`${productId}|${proposal.usKey}`)
    if (answer === 'same') return { offer: withCost(held), way: 'said', reason: proposal.reason, why: 'You said it is the same', usKey: proposal.usKey, saidAt: ago(HOUR) }
    return answer ? null : { offer: withCost(held), way: 'proposed', reason: proposal.reason, why: proposal.why, usKey: proposal.usKey, saidAt: null }
  }
  const byLanded = (a: AbroadLineDto, b: AbroadLineDto) => (a.offer.landedResellGel ?? Infinity) - (b.offer.landedResellGel ?? Infinity) || a.offer.id - b.offer.id
  const usBlock = (productId: number): UsShopBlockDto => {
    const rateDay = scenario === 'empty' ? null : RATE_DAY()
    const { on: readingOn, kept } = usReading()
    if (!usaOn()) return { marketOn: false, readingOn, shopsKept: 0, lines: [], total: 0, shops: 0, rateDay, notes: [], georgiaGel: null }
    const lines = usShown().map((x) => usLineOf(x, productId)).filter((x) => x !== null).toSorted(byLanded)
    return {
      marketOn: true, readingOn, shopsKept: kept, lines: lines.slice(0, 5), total: lines.length, shops: new Set(lines.map((x) => x.offer.source)).size, rateDay,
      notes: lines.length > 0 && georgian[productId]?.kind === 'phones' ? [PHONE_NOTE] : [],
      georgiaGel: lines.length > 0 && georgian[productId] ? limitOf(productId).price.price : null,
    }
  }
  const usFind = (q: string): UsShopFindDto => {
    const words = q.toLowerCase().split(/\s+/).filter(Boolean)
    return { marketOn: usaOn(), lines: usShown().filter((x) => words.every((w) => x.offer.title.toLowerCase().includes(w))).slice(0, 5).map(withCost), rateDay: scenario === 'empty' ? null : RATE_DAY() }
  }
  const usPairs = (after: number): UsShopPairsDto => ({
    marketOn: usaOn(),
    lines: usShown().filter((x) => x.offer.id > after && usProposals[x.offer.id] && !answers.has(`${usProposals[x.offer.id].productId}|${usProposals[x.offer.id].usKey}`)).map((x) => {
      const { productId, ...rest } = usProposals[x.offer.id]
      return { product: georgian[productId], offer: withCost(x), ...rest }
    }),
    next: null,
  })
  /** Of the US shops said to be the same, the cheapest landed, and of how many shops it is the cheapest. */
  const usCheapest = (productId: number): { held: Held; line: AbroadLineDto } | null => {
    const said = usShown().map((x) => ({ held: x, line: usLineOf(x, productId) })).filter((x) => x.line?.way === 'said')
    if (said.length === 0) return null
    const first = said.toSorted((a, b) => byLanded(a.line!, b.line!))[0]
    const oldest = said.map((x) => x.held.offer.seenAt).toSorted()[0]
    const held = { ...first.held, offer: { ...first.held.offer, shop: { ...first.held.offer.shop!, shops: new Set(said.map((x) => x.held.offer.source)).size, oldestSeenAt: oldest } } }
    return { held, line: { ...first.line!, offer: withCost(held) } }
  }

  // Ideas from the USA (docs/PLAN_0.11.md, section 8.1): eBay offers that the owner said are the same as a Georgian product, with the landed cost to resell
  // as the buying price and the cheapest Georgian shop as the limit. Best Buy's copy is for display only. "Careful" takes none: no pair is by a shop's code.
  const SMALLEST_RATIO: Record<NicheRisk, number> = { careful: 15, normal: 10, open: 5 }
  const limitOf = (productId: number): ShopLineDto => {
    const product = georgian[productId]
    const shop = product.shops[0]
    return {
      productId, name: shop.title, title: shop.title, ownWords: false, kind: product.kind, kindName: product.kindName, brand: null, sizeAmount: null, sizeUnit: null, forWhom: null,
      modelKey: null, colours: 1, section: 'current', shopCount: product.shopCount, differencePct: null, condition: 'new', facts: [], priceFrom: false, asked: null, askedIn: null,
      sizeSure: null, listingId: null,
      price: {
        itemId: 7000 + productId, shopCode: SHOP_CODE[shop.shopName], shopName: shop.shopName, privateUse: false, price: shop.price, priceFor: 'piece', unitPrice: null, unit: null,
        checkSize: false, shopSaysOld: null, earlierOnPricechek: null, offerFrom: null, offerUntil: null, seenOn: shop.seenAt.slice(0, 10), savedOn: null, current: true, state: 'current',
        place: 'online', stock: 'inStock', sizes: [], verdict: 'tooEarly', facts: [], url: `https://${SHOP_CODE[shop.shopName]}.example/${productId}`, linkTo: 'shop', goneOn: null,
        answer: null, otherSites: [], priceFrom: false, asked: null, askedIn: null, stockCount: null, condition: 'new', oldNotShown: false, seenAt: shop.seenAt, title: shop.title,
      },
    }
  }
  /** Each paired product with the first eBay offer in eBay's order that passes, or why the first one does not. */
  const judged = (risk: NicheRisk) =>
    Object.keys(georgian).map(Number).flatMap((productId): { productId: number; idea: ImportIdeaDto | null; fell: ImportFell | null }[] => {
      const usa = usCheapest(productId)
      const paired = [...shownOffers().filter((x) => x.offer.source === EBAY.code).map((x) => ({ held: x, line: lineOf(x, productId) })).filter((x) => x.line?.way === 'said'), ...(usa ? [usa] : [])]
      if (paired.length === 0) return []
      let fell: ImportFell | null = null
      for (const { held, line } of paired) {
        const cost = costOf(held, 'resell')
        const limit = limitOf(productId)
        const total = cost.totalGel
        const left = total === null ? 0 : Math.round((limit.price.price - total) * 100) / 100
        const why: ImportFell | null = total === null ? 'noWeight' : risk === 'careful' ? 'notCareful' : left <= 0 ? 'limitBelow'
          : left < Math.max(smallest(), (total * SMALLEST_RATIO[risk]) / 100) ? 'tooLittle' : null
        if (why) {
          fell ??= why
          continue
        }
        const notes = productId === IPHONE_ID ? [PHONE_NOTE] : []
        const idea: ImportIdeaDto = {
          offer: withCost(held), way: 'said', why: line!.why, landed: cost, limit, sellFor: limit.price.price, sellFrom: 'shop', sellLessPct: 0, costsGel: 0, sellingFeePct: 0,
          breakEven: total!, leftOver: left, ratio: Math.round((10_000 * left) / total!) / 100, arrives: cost.arrives!,
          against: [
            ...(cost.estimates > 0 ? [`Costs carry ${cost.estimates} ${cost.estimates === 1 ? 'estimate' : 'estimates'}`] : []), 'No Georgian warranty', ...notes,
            `The Georgian price is of today; your parcel arrives about ${new Date(cost.arrives!.to).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' })}`,
            'Customs may add up parcels of the same shop on the same flight',
          ],
          judgeOn: addDays(14), category: 'electronics', secondHand: null,
        }
        return [{ productId, idea, fell: null }]
      }
      return [{ productId, idea: null, fell }]
    })
  const smallest = () => 10
  /** US shop items the owner said are the same: they are compared too, as the server counts them. */
  const usSaid = () => usShown().filter((u) => { const p = usProposals[u.offer.id]; return p !== undefined && usLineOf(u, p.productId)?.way === 'said' }).length
  /** "From the USA" of Buy to resell, the most left over first. */
  const usaIdeas = (risk: NicheRisk, money: number | null = null): ImportIdeasDto => {
    const rateDay = scenario === 'empty' ? null : RATE_DAY()
    if (!usaOn() || rateDay === null) return { marketOn: usaOn(), rateDay, risk, ideas: [], total: 0, page: 1, pageSize: 20, compared: 0, paired: 0, fellOut: [], costsSet: false }
    const all = judged(risk)
    const ideas = all.map((x) => x.idea).filter((x) => x !== null && (money === null || x.landed.totalGel! <= money)).toSorted((a, b) => b!.leftOver - a!.leftOver) as ImportIdeaDto[]
    const counts = new Map<ImportFell, number>()
    for (const x of all) if (x.fell) counts.set(x.fell, (counts.get(x.fell) ?? 0) + 1)
    const fellOut: ImportFellDto[] = [...counts].map(([code, count]) => ({ code, count })).toSorted((a, b) => b.count - a.count)
    return { marketOn: true, rateDay, risk, ideas, total: ideas.length, page: 1, pageSize: 20, compared: shownOffers().filter((x) => x.offer.source === EBAY.code).length + usSaid(), paired: all.length, fellOut, costsSet: false }
  }

  /**
   * USA vs Georgia (docs/PLAN_0.12.md, section 12; docs/PLAN_0.14.md, section 7.5): each Georgian product with an offer of the chosen source, no rule of
   * ideas applied. US shops: the cheapest landed of those said to be the same, by name; eBay: its first said one, in eBay's order; Best Buy: by its codes.
   */
  const usaBoard = (use: LandedUse, kind: string | null, page: number, source: string): DashboardUsaDto => {
    const rateDay = scenario === 'empty' ? null : RATE_DAY()
    const ebay = { on: state[EBAY.code].enabled && !state[EBAY.code].error, key: keyOf(EBAY) }
    const firstOf = (productId: number) => {
      if (source === 'us-shops') return usCheapest(productId)
      return shownOffers().filter((x) => x.offer.source === source).map((x) => ({ held: x, line: lineOf(x, productId) })).find((x) => x.line?.way === (source === BEST_BUY.code ? 'makerCode' : 'said'))
    }
    const paired = !usaOn() || rateDay === null ? [] : Object.keys(georgian).map(Number).flatMap((productId) => {
      const first = firstOf(productId)
      return first ? [{ productId, ...first }] : []
    })
    const kinds = [...new Set(paired.map((x) => georgian[x.productId].kind))].map((code) => ({ code, name: paired.map((x) => georgian[x.productId]).find((x) => x.kind === code)!.kindName, count: paired.filter((x) => georgian[x.productId].kind === code).length }))
    const chosen = paired.filter((x) => kind === null || georgian[x.productId].kind === kind)
    const rows: UsaRowDto[] = chosen
      .toSorted((a, b) => source === 'us-shops' ? limitOf(a.productId).name.localeCompare(limitOf(b.productId).name)
        : (a.held.offer.searchId ?? 0) - (b.held.offer.searchId ?? 0) || (a.held.offer.rank ?? 0) - (b.held.offer.rank ?? 0) || a.held.offer.id - b.held.offer.id)
      .map(({ productId, held, line }) => {
        const cost = costOf(held, use)
        const limit = limitOf(productId)
        const total = cost.totalGel
        const georgia = limit.price.price
        return {
          productId, name: limit.name, kind: limit.kind, kindName: limit.kindName, offer: withCost(held), way: line!.way!, why: line!.why, landed: cost, georgia: limit.price,
          shops: georgian[productId].shopCount, checkFirst: false,
          differenceGel: total === null ? null : Math.round((total - georgia) * 100) / 100,
          differencePct: total === null ? null : Math.round((1000 * (total - georgia)) / georgia) / 10,
        }
      })
    const count = (fits: (x: UsaRowDto) => boolean) => rows.filter(fits).length
    const priced = (x: UsaRowDto) => x.landed?.totalGel != null && x.georgia !== null
    const seen = rows.flatMap((x) => [x.offer.seenAt, ...(x.offer.shop?.oldestSeenAt ? [x.offer.shop.oldestSeenAt] : [])]).toSorted()
    const shops = source === 'us-shops'
      ? new Set(chosen.flatMap((x) => usShown().filter((u) => usLineOf(u, x.productId)?.way === 'said').map((u) => u.offer.source))).size
      : new Set(rows.map((x) => x.offer.source)).size
    return {
      marketOn: usaOn(), ebay, rateDay, use, kind, kinds, rows: rows.slice((page - 1) * 10, page * 10), total: rows.length, page, pageSize: 10,
      counts: {
        paired: rows.length, cheaper: count((x) => priced(x) && x.differenceGel! < 0), dearer: count((x) => priced(x) && x.differenceGel! > 0),
        same: count((x) => priced(x) && x.differenceGel === 0), noTotal: count((x) => x.landed?.totalGel == null), noGeorgia: count((x) => x.landed?.totalGel != null && x.georgia === null),
      },
      compared: usaOn() && rateDay !== null ? shownOffers().filter((x) => x.offer.source === EBAY.code).length : 0, at: new Date().toISOString(),
      source, usShops: usReading(), shops, newestAt: seen.at(-1) ?? null, oldestAt: seen[0] ?? null,
    }
  }

  /** Answers what is about markets, keys and sources abroad, else undefined. */
  function handle(method: string, path: string, query: URLSearchParams, body: unknown, others: () => SourceDto[]): MockResponse | undefined {
    const [, resource, id, action] = path.split('/')
    const source = sources.find((x) => x.code === id)
    const ok = (value: unknown): MockResponse => ({ status: 200, body: value })
    if (method === 'GET' && resource === 'markets') {
      const georgia = others()
      return ok([
        { code: 'GE', name: 'Georgia', currency: 'GEL', on: settings().markets.includes('GE'), home: true, sources: georgia.length, sourcesOn: georgia.filter((x) => x.enabled && !x.blockedAt).length, keysSet: 0 },
        { code: 'US', name: 'USA', currency: 'USD', on: usaOn(), home: false, sources: 2, sourcesOn: sources.filter((x) => state[x.code].enabled).length, keysSet: sources.filter((x) => state[x.code].key).length },
      ] satisfies MarketDto[])
    }
    if (method === 'GET' && resource === 'sources' && !id) {
      const market = query.get('market')
      return ok([...others().map((x) => ({ ...x, market: 'GE' })), ...sources.map(dto)].filter((x) => !market || x.market === market))
    }
    if (method === 'GET' && resource === 'keys') return ok(sources.map((x) => ({ source: x.code, name: x.name, key: keyOf(x) })))
    if (resource === 'keys' && source) {
      const s = state[source.code]
      if (method === 'DELETE') {
        Object.assign(s, { key: false, enabled: false, workedAt: null, error: null, stoppedAt: null })
        return { status: 204 }
      }
      if (s.rules !== 'read') return problem(409, 'Read its rules first, and say that they allow it.', 'rulesFirst')
      if (!approved(source)) return problem(409, `Say first that ${source.name} approved your access.`, 'approvalFirst')
      if (method === 'PUT') {
        const fields = (body as KeyInputDto).fields
        const refused = Object.values(fields).some((x) => x.startsWith('bad'))
        Object.assign(s, { key: true, workedAt: null, error: refused ? 'HTTP 401' : null, stoppedAt: refused ? new Date().toISOString() : null })
        return ok(test(source))
      }
      if (method === 'POST' && action === 'test') return s.key ? ok(test(source)) : problem(409, 'Save your key first.', 'noKey')
    }
    if (resource === 'sources' && source) {
      const s = state[source.code]
      if (method === 'POST' && action === 'rules') {
        s.rules = (body as { answer: RulesAnswer }).answer // it stays off: its key comes next
        return ok(dto(source))
      }
      if (method === 'POST' && action === 'resume') {
        Object.assign(s, { error: null, stoppedAt: null })
        return ok(dto(source))
      }
      if (method === 'PUT') {
        const input = body as SourceUpdateDto
        if (input.enabled && !s.enabled && (!approved(source) || !s.key || s.rules !== 'read'))
          return problem(400, 'Validation', undefined, { enabled: [s.rules !== 'read' ? 'Read its rules first.' : !approved(source) ? `Say first that ${source.name} approved your access.` : 'Add your key first.'] })
        Object.assign(s, { enabled: input.enabled, limit: input.dailyPageLimit })
        return ok(dto(source))
      }
    }
    if (resource === 'abroad' && id === 'searches') {
      const lineId = Number(action)
      const line = searches.find((x) => x.id === lineId)
      if (method === 'GET' && !action)
        return ok({ market: 'US', marketOn: usaOn(), ideaProducts: settings().abroadIdeaProducts, readable: readable(), searches: searches.map(withReads) })
      if (method === 'POST' && !action) {
        const input = body as AbroadSearchInputDto
        if (input.productId !== null) {
          const known = searches.find((x) => x.productId === input.productId)
          if (known) return ok(withReads(Object.assign(known, { madeBy: 'product' })))
        }
        const conditions: AbroadCondition[] = input.conditions ?? ['new']
        const added = search({
          id: nextId++, madeBy: input.productId !== null ? 'product' : input.kind ? 'kind' : 'words', productId: input.productId, kindCode: input.kind, brand: input.brand, words: input.words,
          title: input.productId !== null ? `Product ${input.productId}` : input.kind ? [input.kind, input.brand].filter(Boolean).join(', ') : (input.words ?? ''), conditions, maxUsd: input.maxUsd, source: input.source, createdAt: new Date().toISOString(),
        })
        searches = [added, ...searches]
        return { status: 201, body: withReads(added) }
      }
      if (!line) return undefined
      if (method === 'PUT') return ok(withReads(Object.assign(line, { paused: (body as { paused: boolean }).paused })))
      if (method === 'DELETE') {
        if (line.madeBy === 'ideas') return problem(409, 'This line comes from your Georgian ideas and would come back. Pause it, or choose fewer idea products.', 'fromIdeas')
        searches = searches.filter((x) => x !== line)
        return { status: 204 }
      }
      if (method === 'POST' && line.paused) return problem(409, 'This line is paused. Go on with it first.', 'paused')
      if (method === 'POST' && action && readable().length === 0) return problem(409, 'No source of this market can be read now: each needs its rules answered, your key, and to be switched on.', 'noSource')
      if (method === 'POST') return { status: 202, body: withReads(line) }
    }
    if (resource === 'abroad' && id === 'products' && method === 'GET') return ok(block(Number(action)))
    if (method === 'GET' && resource === 'products' && action === 'us-shops') return ok(usBlock(Number(id)))
    if (method === 'GET' && path === '/search/us-shops') {
      const q = query.get('q') ?? ''
      if (q.trim() === '') return problem(400, 'Validation', undefined, { q: ['Words, at most 100 characters.'] })
      return ok(usFind(q))
    }
    if (method === 'GET' && path === '/abroad/same/us-shops') return ok(usPairs(Number(query.get('after')) || 0))
    if (method === 'GET' && resource === 'us-items' && path.endsWith('/landed')) {
      const held = usShown().find((x) => x.offer.id === Number(id))
      if (!held) return { status: 404 }
      if (scenario === 'empty') return problem(409, 'No dollar rate yet: the National Bank\'s rate is read every 6 hours.', 'noRate')
      return ok({ resell: costOf(held, 'resell'), own: costOf(held, 'own'), show: settings().import.taxesFor } satisfies ImportCostDto)
    }
    if (method === 'GET' && path === '/dashboards/usa') {
      const use = query.get('use') || 'resell'
      const kind = query.get('kind') || null
      if (use !== 'resell' && use !== 'own') return problem(400, 'Validation', undefined, { use: ['Choose resell or own.'] })
      const chosen = query.get('source') || 'us-shops'
      if (!['us-shops', EBAY.code, BEST_BUY.code].includes(chosen)) return problem(400, 'Validation', undefined, { source: ['Choose US shops, eBay or Best Buy.'] })
      return ok(usaBoard(use, kind, Math.max(1, Number(query.get('page')) || 1), chosen))
    }
    if (method === 'GET' && path === '/resell/import') {
      const risk = (query.get('risk') || 'normal') as NicheRisk
      if (!['careful', 'normal', 'open'].includes(risk)) return problem(400, 'Validation', undefined, { risk: ['Choose one of the list.'] })
      const ideas = usaIdeas(risk, query.get('money') ? Number(query.get('money')) : null)
      // A niche: the goods of its kind (the real one also takes its brand and facts).
      const niche = query.get('niche')
      return ok(niche ? { ...ideas, ideas: ideas.ideas.filter((x) => x.limit.kind === niche.split('|')[0]) } : ideas)
    }
    if (resource === 'abroad' && id === 'finds' && method === 'GET') return ok(find(query.get('q') ?? ''))
    if (resource === 'abroad' && id === 'same') {
      if (method === 'GET' && !action) return ok(pairs(Math.max(1, Number(query.get('page')) || 1)))
      const input = body as AbroadPairInputDto
      if (method === 'POST' && (action === 'join' || action === 'not' || action === 'skip')) {
        if (!georgian[input.productId]) return { status: 404 }
        if (action === 'join' && ![...Object.values(proposals), ...Object.values(usProposals)].some((x) => x.productId === input.productId && x.usKey === input.usKey))
          return problem(409, 'This pair is not proposed now: the US offer may not be shown any more, or it does not pass the rules.', 'notAPair')
        answers.set(`${input.productId}|${input.usKey}`, action === 'join' ? 'same' : action)
        return { status: 200 }
      }
    }
    if (resource === 'abroad' && id === 'offers') {
      if (method === 'GET' && !action) return ok(offers(query))
      const held = allOffers.find((x) => x.offer.id === Number(action))
      if (method === 'GET' && path.endsWith('/landed')) {
        if (!held || !read(held.offer.source)) return { status: 404 }
        if (!held.shown) return problem(409, `Older than ${held.offer.source === EBAY.code ? 6 : 24} hours: ${held.offer.sourceName} does not allow us to show it.`, 'tooOld')
        if (scenario === 'empty') return problem(409, 'No dollar rate yet: the National Bank\'s rate is read every 6 hours.', 'noRate')
        return ok({ resell: costOf(held, 'resell'), own: costOf(held, 'own'), show: settings().import.taxesFor } satisfies ImportCostDto)
      }
    }
    return undefined
  }

  // Data health of the USA (docs/PLAN_0.11.md, section 9): one row per source with its one action, and the line of Data today. "running" has a
  // forwarder tariff older than 90 days.
  const actionOf = (x: Abroad): AbroadAction => {
    const s = state[x.code]
    if (!usaOn()) return 'marketOff'
    if (s.rules === 'forbidden') return 'rulesForbid'
    if (s.rules !== 'read') return 'readRules'
    if (!approved(x)) return 'approval'
    if (!s.key || s.error) return 'addKey' // the mock's only stop is a refused key
    return !s.enabled ? 'switchOn' : s.calls >= s.limit ? 'callsUsed' : 'nothing'
  }
  const saidSame = (held: Held) => {
    const proposal = proposals[held.offer.id]
    return !!proposal && answers.get(`${proposal.productId}|${proposal.usKey}`) === 'same'
  }
  const health = (): MarketHealthDto[] => {
    const rows = sources.map((x): AbroadSourceHealthDto => {
      const s = state[x.code]
      const action = actionOf(x)
      const held = allOffers.filter((o) => o.offer.source === x.code && read(x.code))
      const shown = usaOn() ? held.filter((o) => o.shown) : []
      const lines = searches.filter((l) => !l.paused && (l.source === null || l.source === x.code)).length
      return {
        code: x.code, name: x.name, enabled: s.enabled, reads: action === 'nothing', action, key: keyOf(x), keyRefusedOn: s.error ? addDays(0) : null, rules: s.rules, rulesOn: s.rules ? addDays(-1) : null,
        callsToday: s.calls, limit: s.limit, quotaPerDay: x === EBAY ? 5_000 : 50_000, quota: x.info.quota, lastSuccessAt: s.workedAt, lastFailureAt: s.stoppedAt,
        lastError: s.error, due: action === 'nothing' ? 1 : lines, overdue: action === 'nothing' ? 0 : lines, held: held.length, shown: shown.length,
        deletedToday: held.length > 0 ? 3 : 0, paired: x.code === BEST_BUY.code ? null : shown.filter(saidSame).length,
      }
    })
    const rateDay = scenario === 'empty' ? null : RATE_DAY()
    const code = settings().import.forwarder
    const asOf = code === 'other' ? null : scenario === 'running' ? addDays(-95) : addDays(-1)
    const days = asOf && Math.floor((Date.now() - Date.parse(asOf)) / 86_400_000)
    return [{
      code: 'US', name: 'USA', on: usaOn(), sources: rows, held: rows.reduce((n, x) => n + x.held, 0), shown: rows.reduce((n, x) => n + x.shown, 0),
      deletedToday: rows.reduce((n, x) => n + x.deletedToday, 0), paired: rows.reduce((n, x) => n + (x.paired ?? 0), 0), rateDay, rateDaysOld: rateDay ? 2 : null,
      forwarder: FORWARDERS[code]?.name ?? code, tariffAsOf: asOf, tariffDaysOld: days || (asOf ? 0 : null), tariffOld: !!days && days > 90,
    }]
  }

  return { handle, usaIdeas, usaOn, health }
}
