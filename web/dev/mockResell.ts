// Made-up numbers for "Buy to resell" and "My purchases": ideas out of the made-up shops, seasons, sums, plans, purchases and sales.
import type {
  CostProfileDto,
  FlipBuyInputDto,
  FlipDto,
  FlipHoldDto,
  FlipInputDto,
  FlipSale,
  FlipSaleInputDto,
  FlipsDto,
  ImportIdeasDto,
  NicheChoices,
  NicheRisk,
  ResaleSumDto,
  ResaleSumInputDto,
  ResellDoubt,
  ResellEvidence,
  ResellIdeaDto,
  ResellIdeasDto,
  ResellReason,
  SeasonDto,
  SecondHandDto,
  SecondHandState,
  ShopNowDto,
} from '../src/api/types'
import type { MockResponse, Scenario } from './mock'
import { createBudget } from './mockBudget'
import { speedOf } from './mockGone'
import { below, dayIn, round, type createShops, type Item } from './mockShops'

const DAY = 86_400_000
/** Average level of each month, 100 is the highest. */
const SEASONS: [string, string, number[]][] = [
  ['jackets', "Man's warm jacket", [94, 90, 88, 86, 85, 84, 83, 82, 88, 95, 99, 100]],
  ['boots', "Woman's winter shoes", [93, 89, 87, 86, 85, 85, 84, 83, 90, 97, 100, 99]],
  ['heaters', 'Gas heater', [97, 95, 93, 92, 91, 90, 90, 91, 95, 99, 100, 99]],
  ['dresses', "Woman's summer dress", [86, 84, 88, 95, 100, 99, 94, 87, 84, 83, 84, 85]],
  ['eggs', 'Egg', [98, 92, 86, 88, 79, 76, 77, 81, 87, 93, 97, 100]],
]
const FLAT: [string, string][] = [['tvs', 'TV set'], ['phones', 'Mobile phone'], ['fridges', 'Refrigerator'], ['washing-machines', 'Washing machine'], ['air-conditioners', 'Air conditioner'], ['tires', 'Motor car tire'], ['toys', 'Toy']]

const sum = (values: number[]) => values.reduce((a, b) => a + b, 0)

export function createResell(scenario: Scenario, shops: ReturnType<typeof createShops>, profiles: () => CostProfileDto[], choices: () => NicheChoices, usa?: (risk: NicheRisk) => ImportIdeasDto | null) {
  const full = scenario === 'full'
  const { items, judge, others, isCurrent, lineDto, nameOf, inherited, kindsBelow, settings, isTracked, track } = shops.inside
  let nextId = 500

  // ---- ideas ----

  const isFood = (code: string) => kindsBelow('food').includes(code)
  const categoryOf = (code: string) => (['tech', 'appliances'].some((x) => kindsBelow(x).includes(code)) ? 'electronics' : code === 'tires' ? 'parts' : 'general')
  function saved(category: string, pieces: number, price: number) {
    const profile = profiles().find((x) => x.category === category)
    const all = profile?.costsSet ? profile.costs : []
    const counted = all.filter((x) => x.sellSourceCode === null && x.type !== 'perM2')
    return {
      set: profile?.costsSet ?? false,
      costs: counted.filter((x) => x.type !== 'percentOfSell').map((x) => ({ name: x.name, amountGel: round(x.type === 'fixed' ? x.value * pieces : (x.value / 100) * pieces * price) })),
      fee: sum(counted.filter((x) => x.type === 'percentOfSell').map((x) => x.value)),
      notCounted: all.filter((x) => !counted.includes(x)),
    }
  }
  const breakEven = (pieces: number, tiedUp: number, fee: number) => Math.ceil(Math.round((100 * tiedUp) / pieces / (1 - fee / 100) * 1000) / 1000) / 100

  function reasons(x: Item): ResellEvidence[] {
    const { old, usual, path, place } = x.offer
    const all: ResellEvidence[] = []
    const next = others(x).find((o) => judge(o).verdict !== 'checkFirst')
    if (next) all.push({ code: 'otherShop', amountGel: next.offer.price, source: nameOf(next.offer.shop), day: dayIn(-(next.offer.seen ?? 0)), until: null })
    const stood = path?.slice(0, -1).filter(([since], i) => since - path[i + 1][0] >= 14 && path[i + 1][0] <= 90).toSorted((a, b) => a[1] - b[1])[0]
    if (scenario !== 'early' && stood) all.push({ code: 'ownHistory', amountGel: stood[1], source: nameOf(x.offer.shop), day: dayIn(-stood[0]), until: dayIn(-path![path!.indexOf(stood) + 1][0] - 1) })
    else if (scenario !== 'early' && usual) all.push({ code: 'ownHistory', amountGel: usual, source: nameOf(x.offer.shop), day: null, until: null })
    if (place === 'seenOnPricechek' && old) all.push({ code: 'seenBefore', amountGel: old, source: 'pricechek.ge', day: null, until: null })
    return all
  }

  function idea(x: Item): ResellIdeaDto | null {
    const all = reasons(x)
    const [reason] = all
    if (!reason) return null
    const { price } = x.offer
    const reference = reason.amountGel!
    const category = categoryOf(x.spec.kind)
    const { costs, fee } = saved(category, 1, price)
    const least = breakEven(1, price + sum(costs.map((c) => c.amountGel)), fee)
    if (reference - price < settings().smallestDifferenceGel || price > 0.9 * reference || reference <= least) return null
    const month = Number(dayIn(0).slice(5, 7)) - 1
    const used = items.filter((o) => x.spec.code && o.spec.code === x.spec.code && o.spec.used).toSorted((a, b) => a.offer.price - b.offer.price)[0]
    const season = SEASONS.find(([kind, , levels]) => kind === x.spec.kind && levels[month] < (Math.min(...levels) + 100) / 2)
    const doubts: [ResellDoubt, boolean][] = [
      ['saleIsOn', x.offer.old !== undefined || x.until !== null], ['oneShop', others(x).length === 0], ['priceOld', (x.offer.seen ?? 0) >= 3], ['bestBefore', isFood(x.spec.kind)],
      ['sizeNotKnown', Boolean(inherited(x.spec.kind, 'sized')) && !x.offer.sizes], ['newerComes', ['phones', 'tablets', 'smart-watches', 'laptops', 'tvs'].includes(x.spec.kind)], ['warranty', category === 'electronics'],
    ]
    return {
      line: lineDto(x, 1, false), reference, difference: round(reference - price), differencePct: below(price, reference), breakEven: least, category, tracked: isTracked(x.productId),
      secondHand: [secondHand(x.productId)].find((s) => s && s.state !== 'notComparable') ?? null,
      speed: speedOf(scenario, x.spec.kind),
      evidence: [
        ...all,
        ...(used ? [{ code: 'used' as const, amountGel: used.offer.price, source: nameOf(used.offer.shop), day: dayIn(0), until: null }] : []),
        ...(season ? [{ code: 'season' as const, amountGel: null, source: season[1], day: null, until: null }] : []),
        ...(x.offer.old && x.offer.place !== 'seenOnPricechek' ? [{ code: 'shopSays' as const, amountGel: x.offer.old, source: nameOf(x.offer.shop), day: dayIn(0), until: null }] : []),
      ],
      against: doubts.filter(([, is]) => is).slice(0, 3).map(([code]) => ({ code, days: code === 'priceOld' ? (x.offer.seen ?? null) : null })),
    }
  }

  function ideas(query: URLSearchParams): ResellIdeasDto {
    const get = (key: string) => query.get(key)
    const codes = get('kind') ? kindsBelow(get('kind')!) : null
    const goods = [...new Map(items.filter((x) => isCurrent(x) && lineDto(x, 1, false).price.answer !== 'other' && !x.typed && x.offer.shop !== 'naperi' && !x.spec.used && (!isFood(x.spec.kind) || inherited(x.spec.kind, 'keeps')) && (!codes || codes.includes(x.spec.kind))).toSorted((a, b) => b.offer.price - a.offer.price).map((x) => [x.productId, x])).values()]
    const all = goods.map((x) => ({ question: judge(x).verdict === 'checkFirst', idea: idea(x) })).filter((x): x is { question: boolean; idea: ResellIdeaDto } => x.idea !== null)
    const wanted = all.filter(({ idea: i }) => (!get('evidence') || i.evidence[0].code === get('evidence')) && i.difference >= Number(get('min') ?? 0))
    const money = get('money') ? Number(get('money')) : Infinity
    const priceOf = (i: ResellIdeaDto) => i.line.price.price
    const dear = wanted.filter((x) => !x.question).map((x) => x.idea)
    const sort = get('sort') ?? 'best'
    const found = dear
      .filter((i) => priceOf(i) <= money)
      .toSorted((a, b) =>
        sort === 'pct' ? b.differencePct - a.differencePct : sort === 'price' ? priceOf(a) - priceOf(b) : sort === 'difference' ? b.difference - a.difference : Number(a.evidence[0].code === 'seenBefore') - Number(b.evidence[0].code === 'seenBefore') || b.difference - a.difference)
    const step = [50, 100, 200, 500, 1000, 2000, 5000].find((s) => dear.some((i) => priceOf(i) <= s))
    const page = Number(get('page') ?? 1)
    const hasPrices = items.length > 0
    return {
      ideas: found.slice((page - 1) * 20, page * 20), total: found.length, page, pageSize: 20, toCheck: wanted.filter((x) => x.question && priceOf(x.idea) <= money).map((x) => x.idea),
      next: found.length === 0 && step ? { money: step, count: dear.filter((i) => priceOf(i) <= step).length } : null, historySince: shops.inside.reading.firstDay,
      lookedAt: !hasPrices ? 0 : full ? 118 : 14, toLookAt: hasPrices ? 132 : 0, lookedAllOn: hasPrices ? dayIn(full ? 2 : 9) : null, costsSet: profiles().some((x) => x.costsSet && x.category !== 'cars'),
    }
  }


  // ---- second-hand price (docs/PLAN_0.9.md, section 5): every state once ----

  const ADS: Record<string, { state: SecondHandState; count: number; low?: number; middle?: number; high?: number }> = {
    'QX12-128': { state: 'known', count: 14, low: 520, middle: 560, high: 610 },
    'QX12-256': { state: 'tooFew', count: 7 },
    'MZ-M5': { state: 'spread', count: 13 },
    'SF3-BK': { state: 'tooFew', count: 0 },
  }
  function secondHand(productId: number | null): SecondHandDto | null {
    const x = items.find((o) => o.productId === productId)
    if (!x) return null
    const negotiationPct = profiles().find((p) => p.category === categoryOf(x.spec.kind))?.negotiationPct ?? 5
    const ads = x.spec.code && !x.spec.used && !x.spec.condition && ['phones', 'tablets', 'smart-watches'].includes(x.spec.kind) ? (ADS[x.spec.code] ?? { state: 'tooFew' as const, count: 0 }) : null
    const shopUsed = items.filter((o) => ads && o.spec.used && o.spec.code === x.spec.code && isCurrent(o)).toSorted((a, b) => a.offer.price - b.offer.price)
    const known = ads?.state === 'known'
    return {
      state: ads?.state ?? 'notComparable', count: ads?.count ?? 0, needed: 12, sources: ads && ads.count > 0 ? ['Yarmarka'] : [], low: known ? ads.low! : null, middle: known ? ads.middle! : null,
      high: known ? ads.high! : null, price: known ? round(ads.low! * (1 - negotiationPct / 100)) : null, negotiationPct,
      shopUsed: shopUsed.length === 0 ? null : { from: shopUsed[0].offer.price, count: shopUsed.length, shops: [...new Set(shopUsed.map((o) => nameOf(o.offer.shop)))] },
    }
  }
  // ---- when to buy ----

  const season = ([kindCode, name, levels]: [string, string, number[]], clear: boolean): SeasonDto => {
    const [low, high] = [Math.min(...levels), Math.max(...levels)]
    return { kindCode, kindName: shops.inside.kindName(kindCode), name, levels, lowest: levels.indexOf(low) + 1, highest: levels.indexOf(high) + 1, pct: Math.round((high / low - 1) * 1000) / 10, years: 16, clear }
  }
  const seasons = items.length > 0 ? [...SEASONS.map((x) => season(x, true)).toSorted((a, b) => b.pct - a.pct), ...FLAT.map(([kind, name]) => season([kind, name, [100, 100, 99, 99, 99, 99, 99, 99, 99, 100, 100, 99]], false))] : []

  // ---- sums ----

  const shopsNow = (productId: number | null): ShopNowDto[] =>
    items.filter((x) => x.productId === productId && isCurrent(x) && !x.typed && judge(x).verdict !== 'checkFirst').toSorted((a, b) => a.offer.price - b.offer.price).map((x) => ({ shopName: nameOf(x.offer.shop), price: x.offer.price, seenOn: dayIn(-(x.offer.seen ?? 0)) }))

  function calculate(input: ResaleSumInputDto): ResaleSumDto {
    const own = saved(input.category, input.pieces, input.priceEachGel)
    const fee = input.sellingFeePct ?? own.fee
    const tiedUp = round(input.pieces * input.priceEachGel + (input.costsGel ?? sum(own.costs.map((c) => c.amountGel))))
    const now = shopsNow(input.shopProductId)
    const cheapest = items.filter((x) => x.productId === input.shopProductId && isCurrent(x)).toSorted((a, b) => a.offer.price - b.offer.price)[0]
    return {
      tiedUp, breakEven: breakEven(input.pieces, tiedUp, fee), leftOver: input.hopedPriceGel == null ? null : round(input.pieces * input.hopedPriceGel * (1 - fee / 100) - tiedUp),
      days: input.sellBy ? Math.round((Date.parse(input.sellBy) - Date.parse(input.buyOn ?? dayIn(0))) / DAY) : null, sellingFeePct: fee, costs: own.costs, notCounted: own.notCounted, costsSet: own.set, shopsNow: now,
      choices: [
        ...(cheapest ? reasons(cheapest).filter((r) => r.amountGel! > input.priceEachGel && !(now[1] && r.amountGel! > now[1].price)) : []),
        ...[secondHand(input.shopProductId)].flatMap((s) => (s?.state === 'known' ? [{ code: 'used' as const, amountGel: s.price, source: s.sources.join(', '), day: null, until: null }] : [])),
      ],
    }
  }

  // ---- plans, purchases, sales ----

  function toFlip(id: number, x: FlipInputDto, estimate: number | null, sales: FlipSale[] = []): FlipDto {
    const pieces = x.pieces ?? 1
    const fee = x.sellingFeePct ?? 0
    const totalCostsGel = round(sum(x.actualCosts.map((c) => c.amountGel)))
    const tiedUp = x.buyPriceGel + totalCostsGel
    const sold = sales.length > 0 ? sum(sales.map((s) => s.pieces)) : x.sellPriceGel === null ? 0 : pieces
    const received = sales.length > 0 ? sum(sales.map((s) => s.amountGel)) : (x.sellPriceGel ?? 0)
    const real = sold === 0 ? null : round(received * (1 - fee / 100) - (tiedUp * sold) / pieces)
    const last = sales.at(-1)
    const soldAt = sales.length > 0 ? (sold === pieces ? last!.day : null) : x.soldAt
    const now = x.shopProductId ? (shopsNow(x.shopProductId)[0] ?? null) : null
    const least = breakEven(pieces, tiedUp, fee)
    const used = x.shopProductId ? secondHand(x.shopProductId) : null
    const left = pieces - sold
    const leftAt = (each: number) => round(left * each * (1 - fee / 100) - (tiedUp * left) / pieces)
    const hold = (x.planned ?? false) || left <= 0 ? null : holdOf(x, now, least, tiedUp, left, pieces)
    const ask = used?.state === 'known' && left > 0 ? { askGel: used.middle, askLeftOverGel: leftAt(used.middle!), carefulLeftOverGel: leftAt(used.price!) } : { askGel: null, askLeftOverGel: null, carefulLeftOverGel: null }
    return {
      ...x, id, shopProductId: x.shopProductId ?? null, pieces, piecesLeft: pieces - sold, planned: x.planned ?? false, hopedPriceGel: x.hopedPriceGel ?? null, sellBy: x.sellBy ?? null, sellingFeePct: fee, sales, evidence: x.evidence ?? null, soldAt, soldWhere: last?.where ?? x.soldWhere,
      sellPriceGel: sales.length > 0 ? (sold === pieces ? received : null) : x.sellPriceGel, breakEvenGel: least, shopNow: now, belowBreakEven: now !== null && now.price < least, totalCostsGel, secondHand: used, ...ask, hold, marketPriceAtBuyGel: estimate === null ? null : x.buyPriceGel * 1.2,
      expectedResaleGel: estimate === null ? null : x.buyPriceGel * 1.14, expectedProfitGel: estimate, realProfitGel: real, roiPct: real === null ? null : (real / ((tiedUp * sold) / pieces)) * 100, daysHeld: Math.max(0, Math.round(((soldAt ? Date.parse(soldAt) : Date.now()) - Date.parse(x.boughtAt)) / DAY)),
    }
  }
  /** "Hold or sell" (docs/PLAN_0.9.md, section 6.2), roughly: the mock has no daily history, so the day of the purchase stands for it. */
  function holdOf(x: FlipInputDto, now: ShopNowDto | null, least: number, tiedUp: number, left: number, pieces: number): FlipHoldDto {
    const each = round(x.buyPriceGel / pieces)
    const line = Math.min(least, each)
    const held = Math.max(0, Math.round((Date.parse(dayIn(0)) - Date.parse(x.boughtAt)) / DAY))
    const known = now !== null && held >= 14
    const direction = !known ? 'tooEarly' : now.price <= each * 0.97 ? 'falling' : now.price >= each * 1.03 ? 'rising' : 'steady'
    return {
      boughtDayPrice: each, line, belowLine: now !== null && now.price < line, lowestSinceBought: known && now.price < each, direction, from: known ? each : null, to: now?.price ?? null,
      judgeOn: known || now === null ? null : dayIn(14 - held),
      daysLeft: x.sellBy ? Math.round((Date.parse(x.sellBy) - Date.parse(dayIn(0))) / DAY) : null, daysHeld: held, tiedUpLeft: round((tiedUp * left) / pieces), order: 0,
    }
  }
  const flip = (title: string, category: string, buyPriceGel: number, days: number, more: Partial<FlipInputDto> = {}): FlipInputDto => ({
    listingId: null, title, category, buyPriceGel, boughtAt: dayIn(-days), boughtWhere: null, actualCosts: [], sellPriceGel: null, soldAt: null, soldWhere: null, notes: null, ...more,
  })
  const car = { boughtWhere: 'myauto, ქუთაისი', actualCosts: [{ name: 'Transport', amountGel: 250 }, { name: 'Cleaning', amountGel: 120 }] }
  const ofShop = (code: string) => items.find((x) => x.spec.code === code && !x.spec.used)
  const why = (code: ResellReason, amountGel: number, source: string, days: number): ResellEvidence => ({ code, amountGel, source, day: dayIn(-days), until: null })
  function fromShop(code: string, buyPriceGel: number, days: number, more: Partial<FlipInputDto>): FlipInputDto {
    const x = ofShop(code)!
    return flip(lineDto(x, 1, false).name, categoryOf(x.spec.kind), buyPriceGel, days, { shopProductId: x.productId, boughtWhere: nameOf(x.offer.shop), ...more })
  }
  let flips: FlipDto[] = full
    ? [
        toFlip(1, flip('Toyota Prius 2015', 'cars', 15_800, 12, { ...car, sellBy: dayIn(-3) }), 1_450),
        toFlip(2, flip('Honda Fit 2014', 'cars', 11_200, 60, { ...car, sellPriceGel: 13_100, soldAt: dayIn(-39), soldWhere: 'myauto, თბილისი' }), 1_700),
        toFlip(3, flip('iPhone 13 128 GB', 'electronics', 1_250, 75, { ...car, sellPriceGel: 1_500, soldAt: dayIn(-54), soldWhere: 'myauto, თბილისი' }), null),
        toFlip(4, fromShop('TM-1000', 2_580, -3, { planned: true, pieces: 2, hopedPriceGel: 1_430, sellBy: dayIn(45), evidence: why('otherShop', 1_449, 'Teqnopolisi', 0) }), null),
        toFlip(5, fromShop('DB-20', 1_167, 8, { pieces: 3, actualCosts: [{ name: 'Transport', amountGel: 15 }], hopedPriceGel: 480, sellBy: dayIn(30), evidence: why('otherShop', 519, 'Ekrani', 8) }), null, [{ day: dayIn(-2), pieces: 1, amountGel: 470, where: 'Friends' }]),
        toFlip(6, fromShop('QX12-128', 2_097, 40, { pieces: 2, actualCosts: [{ name: 'Packing', amountGel: 8 }], hopedPriceGel: 1_100, sellBy: dayIn(5), sellingFeePct: 5, evidence: why('seenBefore', 1_199, 'pricechek.ge', 40) }), null),
        ...([['OT-108', 258, 98, 2, 330, 'otherShop'], ['KH-2000', 357, 130, 3, 432, 'otherShop'], ['SF3-BK', 420, 88, 2, 399, 'otherShop'], ['MG-275', 790, 110, 1, 880, 'otherShop'], ['OG-125', 190, 70, 2, 236, 'otherShop'], ['EK55U7', 1_599, 66, 1, 1_640, 'ownHistory']] as const).map(([code, paid, days, pieces, got, reason], i) =>
          toFlip(7 + i, fromShop(code, paid, days, { pieces, actualCosts: [{ name: 'Transport', amountGel: 10 }], evidence: why(reason, Math.round((got / pieces) * 1.05), 'Kalaki Market', days) }), null, [{ day: dayIn(-days + 24), pieces, amountGel: got, where: i % 2 ? 'mymarket.ge' : 'Friends' }])),
      ]
    : []

  /** Past the day he gave, below the line, falling, fewest days left, longest held. */
  const ranked = (all: FlipDto[]): FlipDto[] => {
    const open = all.filter((x) => x.hold).toSorted((a, b) => {
      const [p, q] = [a.hold!, b.hold!]
      const key = (h: FlipHoldDto) => [h.daysLeft !== null && h.daysLeft < 0 ? 0 : 1, h.belowLine ? 0 : 1, h.direction === 'falling' ? 0 : 1, h.daysLeft ?? Infinity, -h.daysHeld]
      const [x, y] = [key(p), key(q)]
      return x.reduce((d, v, i) => d || v - y[i], 0) || a.id - b.id
    })
    return all.map((x) => (x.hold ? { ...x, hold: { ...x.hold, order: open.indexOf(x) + 1 } } : x))
  }

  function flipsDto(): FlipsDto {
    const bought = flips.filter((x) => !x.planned)
    const sold = bought.filter((x) => x.realProfitGel !== null)
    const done = bought.filter((x) => x.piecesLeft === 0)
    const codes = [...new Set(done.flatMap((x) => x.evidence?.code ?? []))]
    return {
      items: ranked(flips).toSorted((a, b) => b.boughtAt.localeCompare(a.boughtAt)),
      summary: {
        openCount: bought.length - done.length, soldCount: done.length, investedOpenGel: round(sum(bought.map((x) => ((x.buyPriceGel + x.totalCostsGel) * x.piecesLeft) / x.pieces))), realProfitGel: round(sum(sold.map((x) => x.realProfitGel!))),
        averageDaysHeld: done.length ? 23 : null, accuracy: full ? [{ category: 'cars', count: 3, expectedProfitGel: 4_700, realProfitGel: 3_950, measuredNegotiationPct: 6.2 }] : [],
        reasons: codes.map((code) => ({ code, all: done.filter((x) => x.evidence?.code === code) })).filter((x) => x.all.length >= 5).map(({ code, all }) => ({ code, count: all.length, better: all.filter((x) => x.realProfitGel! > 0).length })),
      },
    }
  }
  const change = (id: number, to: (x: FlipDto) => FlipDto) => {
    flips = flips.map((x) => (x.id === id ? to(x) : x))
    return flips.find((x) => x.id === id)
  }

  // ---- spend my budget ----

  const LARGE = ['fridges', 'washing-machines', 'dishwashers', 'cookers', 'air-conditioners', 'freezers', 'sofas', 'wardrobes']
  function everyIdea() {
    const all: ResellIdeaDto[] = []
    for (let page = 1; ; page++) {
      const found = ideas(new URLSearchParams({ page: String(page) }))
      all.push(...found.ideas)
      if (found.ideas.length === 0 || all.length >= found.total) return all
    }
  }
  const budget = createBudget({
    ideas: everyIdea, saved, choices, historySince: () => shops.inside.reading.firstDay, smallestGel: () => settings().smallestDifferenceGel, isLarge: (kind) => LARGE.includes(kind), kindsBelow, usa,
    addFlip: (input) => {
      flips = [toFlip(nextId++, input, null), ...flips]
      if (input.track && input.shopProductId) track(input.shopProductId)
      return flips[0].id
    },
    removePlans: (mix) => {
      const before = flips.length
      flips = flips.filter((x) => !(x.planned && x.evidence?.mix === mix))
      return before - flips.length
    },
    mixes: () => flips.map((x) => x.evidence?.mix).filter((x): x is string => Boolean(x)),
    plans: () => flips.filter((x) => x.planned && x.evidence?.mix).map((x) => ({ productId: x.shopProductId, pieces: x.pieces, buyPriceGel: x.buyPriceGel, mix: x.evidence!.mix! })),
  })

  function handle(method: string, resource: string, id: string | undefined, action: string | undefined, index: string | undefined, query: URLSearchParams, body: unknown): MockResponse | null {
    const ok = (value: unknown): MockResponse => (value == null ? { status: 404, body: { title: 'Not found', status: 404 } } : { status: 200, body: value })
    if (resource === 'resell' && id === 'secondhand') return ok(secondHand(Number(action)))
    if (resource === 'resell') return ok(id === 'ideas' ? ideas(query) : id === 'seasons' ? { month: seasons.length > 0 ? dayIn(-30).slice(0, 7) : null, seasons } : calculate(body as ResaleSumInputDto))
    if (resource !== 'flips') return null
    switch (`${method} ${action ?? ''}`) {
      case 'GET ': return ok(flipsDto())
      case 'POST ': {
        const input = body as FlipInputDto
        flips = [toFlip(nextId++, input, input.listingId === null ? null : 1_500), ...flips]
        if (input.track && input.shopProductId) track(input.shopProductId)
        return { status: 201, body: flips[0] }
      }
      case 'PUT ': return ok(change(Number(id), (x) => toFlip(x.id, { ...(body as FlipInputDto), evidence: x.evidence }, x.expectedProfitGel, x.sales)))
      case 'DELETE ': flips = flips.filter((x) => x.id !== Number(id)); return { status: 204 }
      case 'POST buy': {
        const input = body as FlipBuyInputDto
        return ok(change(Number(id), (x) => toFlip(x.id, { ...x, planned: false, boughtAt: input.day, buyPriceGel: input.buyPriceGel ?? x.buyPriceGel, boughtWhere: input.where ?? x.boughtWhere }, null)))
      }
      case 'POST sales': return ok(change(Number(id), (x) => toFlip(x.id, x, x.expectedProfitGel, [...x.sales, { where: null, ...(body as FlipSaleInputDto) }].toSorted((a, b) => a.day.localeCompare(b.day)))))
      case 'DELETE sales': return ok(change(Number(id), (x) => toFlip(x.id, { ...x, sellPriceGel: null, soldAt: null, soldWhere: null }, x.expectedProfitGel, x.sales.filter((_, i) => i !== Number(index)))))
      default: return ok(null)
    }
  }

  return { handle, budget: budget.handle, flips: () => flips, flipOf: (listingId: number) => flips.find((x) => x.listingId === listingId)?.id ?? null, toSell: () => ranked(flips).filter((x) => x.hold).toSorted((a, b) => a.hold!.order - b.hold!.order), ideas }
}
