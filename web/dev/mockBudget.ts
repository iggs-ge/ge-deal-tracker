// "Spend my budget" of the made-up shops: the rule of BudgetMix.cs again, short, for `npm run dev:mock` and the tests.
import type {
  BudgetDto,
  BudgetLateDto,
  BudgetDearDto,
  BudgetLimit,
  BudgetLineDto,
  BudgetMoreDto,
  BudgetPickDto,
  BudgetPlansInputDto,
  BudgetUsaDto,
  BudgetUsaLineDto,
  FlipInputDto,
  ImportIdeasDto,
  NicheChoices,
  NicheRisk,
  ResellIdeaDto,
  ResellNextDto,
} from '../src/api/types'
import type { MockResponse } from './mock'
import { dayIn, round } from './mockShops'

const STEPS = [50, 100, 200, 500, 1000, 2000, 5000, 10_000, 20_000]
const FAR_APART = 40
const SMALLEST_RATIO: Record<NicheRisk, number> = { careful: 15, normal: 10, open: 5 }
const NEGOTIATION = 5

interface Costs {
  costs: { name: string; amountGel: number }[]
  fee: number
  set: boolean
}

interface Deps {
  ideas: () => ResellIdeaDto[]
  saved: (category: string, pieces: number, price: number) => Costs
  choices: () => NicheChoices
  historySince: () => string | null
  addFlip: (input: FlipInputDto) => number
  removePlans: (mix: string) => number
  mixes: () => string[]
  plans: () => { productId: number | null; pieces: number; buyPriceGel: number; mix: string }[]
  smallestGel: () => number
  isLarge: (kind: string) => boolean
  kindsBelow: (code: string) => string[]
  /** Ideas from the USA with this risk. Null: the USA is off. */
  usa?: (risk: NicheRisk) => ImportIdeasDto | null
}

interface Pick {
  idea: ResellIdeaDto
  pieces: number
  tiedUp: number
  costsGel: number
  sell: number
  less: number
  leftOver: number
  ratio: number
  breakEven: number
  fee: number
}

const breakEven = (pieces: number, tiedUp: number, fee: number) => Math.ceil(Math.round(((100 * tiedUp) / pieces / (1 - fee / 100)) * 1000) / 1000) / 100

export function createBudget(deps: Deps) {
  const fits = (idea: ResellIdeaDto, risk: NicheRisk) => {
    const code = idea.evidence[0].code
    // The made-up shops have no barcodes: an idea at another shop counts as joined by its code.
    return risk === 'careful' ? (code === 'otherShop' || code === 'ownHistory') && idea.differencePct <= FAR_APART : code === 'otherShop' || code === 'ownHistory' || code === 'seenBefore'
  }

  function line(idea: ResellIdeaDto, pieces: number, risk: NicheRisk): Pick {
    const price = idea.line.price.price
    const { costs, fee } = deps.saved(idea.category, pieces, price)
    const costsGel = round(costs.reduce((a, c) => a + c.amountGel, 0))
    const less = risk === 'careful' ? NEGOTIATION : 0
    const sell = round(idea.reference * (1 - less / 100))
    const tiedUp = round(pieces * price + costsGel)
    const leftOver = round(pieces * sell * (1 - fee / 100) - tiedUp)
    return { idea, pieces, tiedUp, costsGel, sell, less, leftOver, ratio: round((100 * leftOver) / tiedUp), breakEven: breakEven(pieces, tiedUp, fee), fee }
  }

  function one(idea: ResellIdeaDto, risk: NicheRisk): Pick | null {
    const stock = idea.line.price
    if (!fits(idea, risk) || stock.stock === 'soldOut' || (stock.stockCount !== null && stock.stockCount !== undefined && stock.stockCount <= 0)) return null
    const x = line(idea, 1, risk)
    return x.leftOver >= deps.smallestGel() && x.ratio >= SMALLEST_RATIO[risk] ? x : null
  }

  function make(goods: ResellIdeaDto[], c: NicheChoices) {
    const order = goods.map((x) => one(x, c.risk)).filter((x): x is Pick => x !== null)
      // More than 40% apart comes last: the widest gaps are the most likely to be a stale price or another thing.
      .toSorted((a, b) => Number(a.idea.differencePct > FAR_APART) - Number(b.idea.differencePct > FAR_APART) || b.ratio - a.ratio || b.leftOver - a.leftOver || a.idea.line.productId - b.idea.line.productId)
    const [kindMost, shopMost] = [(c.money * c.mostKindPct) / 100, (c.money * c.mostShopPct) / 100]
    const kinds = new Map<string, number>()
    const shops = new Map<string, number>()
    const picks: Pick[] = []
    const held: { code: BudgetLimit; one: number }[] = []
    let left = c.money
    for (const x of order) {
      const { kind, price } = x.idea.line
      const shop = price.shopCode
      const most = Math.min(c.mostPieces, price.stock === 'low' ? 1 : (price.stockCount ?? Infinity))
      let [pieces, spent] = [0, 0]
      let stop: BudgetLimit | null = null
      let more = 0
      while (pieces < most) {
        const first = picks.length === 0 && pieces === 0
        const next = (more = round(line(x.idea, pieces + 1, c.risk).tiedUp - spent))
        stop = next > left ? 'money' : !first && c.kinds.length !== 1 && (kinds.get(kind) ?? 0) + next > kindMost ? 'kind' : !first && (shops.get(shop) ?? 0) + next > shopMost ? 'shop' : null
        if (stop) break
        pieces++
        spent += next
        left = round(left - next)
        kinds.set(kind, (kinds.get(kind) ?? 0) + next)
        shops.set(shop, (shops.get(shop) ?? 0) + next)
      }
      if (pieces > 0) picks.push(line(x.idea, pieces, c.risk))
      if (stop && pieces === 0) held.push({ code: stop, one: x.tiedUp })
      else if (stop === 'money') held.push({ code: 'morePieces', one: more })
    }
    const why = (['money', 'kind', 'shop', 'morePieces'] as const)
      .map((code) => held.filter((h) => h.code === code))
      .filter((h) => h.length > 0)
      .map((h) => ({ code: h[0].code, count: h.length, from: Math.min(...h.map((x) => x.one)) }))
    const tiedUp = round(picks.reduce((a, p) => a + p.tiedUp, 0))
    return { picks, why, tiedUp, leftOver: round(picks.reduce((a, p) => a + p.leftOver, 0)), notPlaced: round(c.money - tiedUp) }
  }

  function candidates(c: NicheChoices, without: number[]) {
    const kinds = c.kinds.flatMap(deps.kindsBelow)
    return deps.ideas().filter((x) => !without.includes(x.line.productId) && (c.large || !deps.isLarge(x.line.kind)) && (c.kinds.length === 0 || kinds.includes(x.line.kind)))
  }

  function get(c: NicheChoices, without: number[]): BudgetDto {
    const all = candidates(c, without)
    const mix = make(all, c)
    const more: BudgetMoreDto[] = []
    const compare = (code: BudgetMoreDto['code'], other: NicheChoices) => {
      const then = make(all, other)
      // The count is of the goods that are new, as the examples.
      const added = then.picks.filter((p) => !mix.picks.some((m) => m.idea.line.productId === p.idea.line.productId))
      if (then.picks.length > mix.picks.length)
        more.push({
          code, count: added.length,
          examples: added.slice(0, 3)
            .map((p) => ({ productId: p.idea.line.productId, name: p.idea.line.name, price: p.idea.line.price.price, shop: p.idea.line.price.shopName })),
        })
    }
    if (c.risk !== 'open') compare(c.risk === 'careful' ? 'normal' : 'open', { ...c, risk: c.risk === 'careful' ? 'normal' : 'open' })
    if (mix.why.some((w) => w.code === 'kind' || w.code === 'shop')) compare('noLimits', { ...c, mostKindPct: 100, mostShopPct: 100 })
    let next: ResellNextDto | null = null
    const fit = all.map((x) => one(x, c.risk)).filter((x): x is Pick => x !== null)
    if (mix.picks.length === 0 && fit.length > 0) {
      const least = Math.min(...fit.map((x) => x.tiedUp))
      const step = STEPS.find((s) => s > c.money && s >= least) ?? least
      next = { money: step, count: fit.filter((x) => x.tiedUp <= step).length }
    }
    const since = deps.historySince()
    const sellBy = dayIn(c.days)
    // "Include the USA" (docs/PLAN_0.11.md, section 8.2), short: after the Georgian lines, one parcel of one piece each, placed only when it arrives at
    // least 7 days before the day to sell by and the money left takes it.
    const found = deps.usa?.(c.risk) ?? null
    let usa: BudgetUsaDto | null = null
    const sums = { tiedUp: mix.tiedUp, leftOver: mix.leftOver, notPlaced: mix.notPlaced }
    const why = [...mix.why]
    if (found?.marketOn) {
      const latest = dayIn(c.days - 7)
      const usaLines: BudgetUsaLineDto[] = []
      const late: BudgetLateDto[] = []
      const tooDear: BudgetDearDto[] = []
      if (c.includeUsa)
        for (const x of found.ideas.filter((i) => !without.includes(i.limit.productId)).toSorted((a, b) => b.ratio - a.ratio)) {
          const tiedUp = x.landed.totalGel!
          if (x.arrives.to > latest) late.push({ productId: x.limit.productId, name: x.limit.name, arrives: x.arrives.to, latest })
          else if (tiedUp > c.money) tooDear.push({ productId: x.limit.productId, name: x.limit.name, onePiece: tiedUp, money: c.money })
          else if (tiedUp <= sums.notPlaced) {
            usaLines.push({ idea: x, pieces: 1, parcel: x.landed, tiedUp, sell: x.sellFor, sellLessPct: x.sellLessPct, breakEven: x.breakEven, leftOver: x.leftOver, ratio: x.ratio, sellBy, costsGel: x.costsGel, sellingFeePct: x.sellingFeePct })
            sums.tiedUp = round(sums.tiedUp + tiedUp)
            sums.leftOver = round(sums.leftOver + x.leftOver)
            sums.notPlaced = round(sums.notPlaced - tiedUp)
          }
        }
      if (late.length > 0) why.push({ code: 'arrivesLate', count: late.length, from: Math.min(...found.ideas.filter((x) => late.some((l) => l.productId === x.limit.productId)).map((x) => x.landed.totalGel!)) })
      usa = { included: c.includeUsa, lines: usaLines, late, tooDear, compared: found.compared, paired: found.paired, rateDay: found.rateDay }
    }
    const lines: BudgetLineDto[] = mix.picks.map((p) => {
      // BudgetMix.Doubts: where a buyer can buy it too, then used ones below the selling price, then a gap of more than 40%.
      const against = [...p.idea.against]
      const reason = p.idea.evidence[0]
      if (reason.code === 'ownHistory' && !against.some((x) => x.code === 'saleIsOn')) against.unshift({ code: 'sameShopNow', days: null })
      const at = against.length > 0 && ['buyerCanToo', 'saleIsOn', 'sameShopNow'].includes(against[0].code) ? 1 : 0
      if (p.idea.differencePct > FAR_APART) against.splice(at, 0, { code: 'farApart', days: null })
      const used = p.idea.secondHand?.state === 'known' ? p.idea.secondHand.price : null
      if ((used !== null && used < p.sell) || p.idea.evidence.some((x) => x.code === 'used' && x.amountGel !== null && x.amountGel < p.sell)) against.splice(at, 0, { code: 'usedBelow', days: null })
      // A cheaper shop lowered the reference: the reason does not ask it, so no shop is named.
      const sellFrom = reason.amountGel !== null && p.idea.reference < reason.amountGel
        ? { code: 'otherShop' as const, amountGel: p.idea.reference, source: null, day: null, until: null }
        : { ...reason, amountGel: p.idea.reference }
      // The made-up goods were all first read on the first day.
      const judgeOn = p.idea.line.price.verdict === 'tooEarly' ? ahead(since) : null
      return {
        idea: { ...p.idea, against: against.slice(0, 3) }, pieces: p.pieces, tiedUp: p.tiedUp, sell: p.sell, sellFrom, sellLessPct: p.less,
        breakEven: p.breakEven, leftOver: p.leftOver, ratio: p.ratio, sellBy, costsGel: p.costsGel, sellingFeePct: p.fee, judgeOn,
      }
    })
    const ideas = deps.ideas()
    return {
      lines, tiedUp: sums.tiedUp, leftOver: sums.leftOver, notPlaced: sums.notPlaced, notPlacedWhy: why, more, next, compared: ideas.length > 0 ? 412 : 0, ofGoods: ideas.length > 0 ? 9_870 : 0,
      costsSet: deps.saved('general', 1, 1).set || deps.saved('electronics', 1, 1).set, historySince: since, earlyFrom: ahead(since), choices: c, boards: [],
      without: [...new Set(without)].toSorted((a, b) => a - b), negotiationPct: NEGOTIATION, anyIdea: all.some((x) => one(x, 'open') !== null), usa,
    }
  }

  const same = (a: BudgetPickDto[], b: BudgetPickDto[]) => {
    const key = (x: BudgetPickDto) => `${x.itemId}/${x.offerId ?? ''}/${x.pieces}/${x.price}/${x.sell}`
    return a.length === b.length && a.map(key).toSorted().join() === b.map(key).toSorted().join()
  }

  function save(input: BudgetPlansInputDto): MockResponse {
    if (input.lines.length === 0) return { status: 400, body: { title: 'One or more validation errors occurred.', status: 400, errors: { lines: ['There is nothing to save.'] } } }
    const now = get(input.choices, input.without ?? [])
    const usaLines = now.usa?.lines ?? []
    const picks = [
      ...now.lines.map((l) => ({ itemId: l.idea.line.price.itemId, offerId: null, pieces: l.pieces, price: l.idea.line.price.price, sell: l.sell })),
      ...usaLines.map((l) => ({ itemId: 0, offerId: l.idea.offer.id, pieces: l.pieces, price: l.idea.landed.totalGel!, sell: l.sell })),
    ]
    if (!same(picks, input.lines)) return { status: 409, body: now }
    const day = dayIn(0)
    // A line that is already a plan of a mix of today, with the same pieces and price, is not saved again.
    const plans = deps.plans().filter((x) => x.mix.startsWith(day + '/'))
    const plannedAs = (l: BudgetLineDto) => plans.find((x) => x.productId === l.idea.line.productId && x.pieces === l.pieces && x.buyPriceGel === round(l.pieces * l.idea.line.price.price))
    const fresh = now.lines.filter((l) => !plannedAs(l))
    const already = now.lines.length - fresh.length
    if (fresh.length === 0 && usaLines.length === 0) return { status: 200, body: { mix: plannedAs(now.lines[0])!.mix, flipIds: [], already } }
    const number = Math.max(0, ...deps.mixes().filter((m) => m.startsWith(day + '/')).map((m) => Number(m.slice(day.length + 1)))) + 1
    const mix = `${day}/${number}`
    const flipIds = fresh.map((l) =>
      deps.addFlip({
        listingId: null, title: l.idea.line.title && !l.idea.line.ownWords ? l.idea.line.title : l.idea.line.name, category: l.idea.category, buyPriceGel: round(l.pieces * l.idea.line.price.price), boughtAt: day, boughtWhere: l.idea.line.price.shopName,
        actualCosts: deps.saved(l.idea.category, l.pieces, l.idea.line.price.price).costs, sellPriceGel: null, soldAt: null, soldWhere: null, notes: null, shopProductId: l.idea.line.productId,
        pieces: l.pieces, planned: true, hopedPriceGel: l.sell, sellBy: l.sellBy, sellingFeePct: l.sellingFeePct, evidence: { ...l.idea.evidence[0], mix, exit: 'shop' }, track: true,
      }),
    )
    // A line from the USA keeps the owner's numbers: the Georgian product and the landed parcel as the buying price; never the link.
    const usaIds = usaLines.map((l) =>
      deps.addFlip({
        listingId: null, title: l.idea.limit.name, category: l.idea.category, buyPriceGel: l.tiedUp, boughtAt: dayIn(0), boughtWhere: `${l.idea.offer.sourceName}, USA (landed in Tbilisi)`,
        actualCosts: [], sellPriceGel: null, soldAt: null, soldWhere: null, notes: null, shopProductId: l.idea.limit.productId, pieces: l.pieces, planned: true, hopedPriceGel: l.sell,
        sellBy: l.sellBy, sellingFeePct: l.sellingFeePct, track: false,
        evidence: { code: 'otherShop', amountGel: l.idea.limit.price.price, source: l.idea.limit.price.shopName, day: l.idea.limit.price.seenOn, until: null, mix, exit: 'shop' },
      }),
    )
    return { status: 201, body: { mix, flipIds: [...flipIds, ...usaIds], already } }
  }

  function handle(method: string, url: string, query: URLSearchParams, body: unknown): MockResponse | null {
    const path = url.split('?')[0]
    if (!path.startsWith('/resell/budget')) return null
    if (method === 'GET' && path === '/resell/budget') {
      const without = (query.get('without') ?? '').split(',').filter(Boolean).map(Number)
      return { status: 200, body: get(deps.choices(), without) }
    }
    if (method === 'POST' && path === '/resell/budget/plans') return save(body as BudgetPlansInputDto)
    if (method === 'DELETE' && path.startsWith('/resell/budget/plans/')) return deps.removePlans(decodeURIComponent(path.slice('/resell/budget/plans/'.length))) > 0 ? { status: 204 } : { status: 404, body: { title: 'Not found', status: 404 } }
    return null
  }

  return { handle }
}

const addDays = (day: string, days: number) => new Date(Date.parse(day) + days * 86_400_000).toISOString().slice(0, 10)
/** The first day plus 14, only while it is still ahead: a past day would be a promise not kept. */
const ahead = (since: string | null) => (since && addDays(since, 14) > dayIn(0) ? addDays(since, 14) : null)
