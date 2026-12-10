// Made-up import costs (docs/PLAN_0.11.md, section 5), for `npm run dev:mock`. A short copy of the server's rules, enough to show every state:
// own use under 300 ₾, above 300 ₾, a kind without a weight, estimates, and no dollar rate (scenario "empty").
import type { AppSettings, ImportCostDto, ImportCostInputDto, ImportRulesDto, ImportSettings, LandedDto, LandedPartDto, LandedUse } from '../src/api/types'
import type { MockResponse, Scenario } from './mock'

export const IMPORT_SETTINGS: ImportSettings = {
  forwarder: 'usa2georgia', otherUsdPerKg: null, usState: null, salesTaxPct: 0, usShippingUsd: 7, insurancePct: 0, weights: {}, taxesFor: 'both',
}

const problem = (status: number, detail: string, code?: string, errors?: Record<string, string[]>): MockResponse => ({ status, body: { title: 'Problem', status, detail, code, errors } })

const GUESSES: Record<string, { name: string; kg: number; box: number[]; note?: string }> = {
  phones: { name: 'Mobile phones', kg: 0.5, box: [18, 10, 7] },
  laptops: { name: 'Laptops', kg: 2.5, box: [45, 32, 9] },
  headphones: { name: 'Headphones', kg: 0.6, box: [22, 20, 9] },
  'construction-sets': { name: 'Construction sets', kg: 1, box: [35, 25, 6], note: 'Sets differ a lot: change it per item.' },
  shoes: { name: 'Shoes', kg: 1.3, box: [35, 24, 13] },
  tvs: { name: 'TVs', kg: 15, box: [135, 85, 15], note: 'A large thing.' },
}
const CHECKED: Record<string, { hs: string; pct: number }> = { phones: { hs: '8517', pct: 0 }, laptops: { hs: '8471', pct: 0 } }
export const FORWARDERS = {
  usa2georgia: { name: 'USA2Georgia', perKg: 9.95, clearance: 16 },
  camex: { name: 'Camex', perKg: 8.95, clearance: 10 },
  gflex: { name: 'Gflex', perKg: 9, clearance: null },
  getit: { name: 'Getit', perKg: 9.9, clearance: null },
  other: { name: 'Other', perKg: null, clearance: null },
} as Record<string, { name: string; perKg: number | null; clearance: number | null }>

export const RATE = 2.5902
const round = (x: number) => Math.round((x + Number.EPSILON) * 100) / 100
const dayOf = (date: Date) => date.toISOString().slice(0, 10)
const addDays = (days: number) => dayOf(new Date(Date.now() + days * 86_400_000))
/** The first day of the dollar rate of the whole mock: landed prices, offers and Sites say the same day. */
export const RATE_DAY = () => addDays(-2)

export function createImport(scenario: Scenario, settings: () => AppSettings) {
  const rules = (): ImportRulesDto => ({
    read: '2026-12-07', limitGel: 300, limitKg: 30, vatPct: 18, vatExemptUntil: '2028-01-01', uncheckedDutyPct: 12,
    rules: [
      { code: 'C1', topic: 'The 300 ₾ limit', says: 'A parcel for a person is free of import duty when its goods are not meant for economic activity, are worth up to 300 ₾ and weigh up to 30 kg.', source: 'Tax Code of Georgia, Art. 199', url: 'https://matsne.gov.ge/en/document/view/1043717', official: true, checked: '2026-12-07' },
      { code: 'C7', topic: 'Bought to resell', says: 'Goods bought to resell pay duty, VAT and fees, also below 300 ₾.', source: 'Tax Code, Art. 9(1) and Art. 199', url: 'https://matsne.gov.ge/en/document/view/1043717', official: true, checked: '2026-12-07' },
      { code: 'C6', topic: 'Parcels of one shop', says: 'Customs may add up parcels of the same shop on the same flight. Forwarders say so; the official text was not found.', source: 'Camex FAQ', url: 'https://camex.ge/?module=faq&lang=en', official: false, checked: '2026-12-07' },
    ],
    forwarders: Object.entries(FORWARDERS).map(([code, x]) => ({
      code, name: x.name, state: code === 'usa2georgia' || code === 'gflex' ? 'Delaware' : 'not known', taxFree: code === 'usa2georgia' || code === 'gflex', usdPerKg: x.perKg,
      weighs: 'The greater of real and volume weight (L × W × H / 6000, divisor not published); rounding not published (0.1 kg counted)', fees: x.clearance ? `clearance ${x.clearance} ₾` : 'clearance not published',
      days: code === 'usa2georgia' ? '7 to 10 working days' : 'not published', asOf: code === 'other' ? null : '2026-12-07', source: `${x.name} (made up for the mock)`, url: null,
    })),
    weights: [...new Set([...Object.keys(GUESSES), ...Object.keys(settings().import.weights)])].map((kind) => ({
      kind, name: GUESSES[kind]?.name ?? kind, default: GUESSES[kind] ? { kg: GUESSES[kind].kg, boxCm: GUESSES[kind].box } : null, yours: settings().import.weights[kind] ?? null, note: GUESSES[kind]?.note ?? null,
    })),
    duties: Object.entries(CHECKED).map(([kind, x]) => ({ kind, name: GUESSES[kind].name, hs: x.hs, dutyPct: x.pct, checked: true })),
    kgList: [0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.75, 1, 1.2, 1.3, 1.5, 2, 2.5, 3, 4, 4.5, 5, 7.5, 10, 15, 20, 30],
    boxes: [[18, 10, 7], [22, 20, 9], [35, 25, 6], [40, 30, 10], [45, 32, 9], [135, 85, 15]],
    shippingUsd: [0, 4, 7, 10, 15], insurancePct: [0, 1, 2, 3],
    perKg: Array.from({ length: 101 }, (_, i) => round(7 + i * 0.05)), salesTaxPct: Array.from({ length: 41 }, (_, i) => i * 0.25),
    holidayYears: [2026, 2027, 2028],
    notCounted: ['Your bank or card converts at its own rate, usually above the National Bank\'s.', 'Courier inside Georgia: your choice.'],
  })

  /** "source": the name of the source of an offer abroad; without it the owner typed the price. */
  function landed(input: ImportCostInputDto, use: LandedUse, source?: string): LandedDto {
    const s = settings().import
    const fw = FORWARDERS[s.forwarder] ?? FORWARDERS.usa2georgia
    const rateDay = RATE_DAY()
    const part = (p: Omit<LandedPartDto, 'usd'> & { usd?: number | null }): LandedPartDto => ({ usd: null, ...p })
    const item = round(input.priceUsd * RATE)
    const shipUsd = input.shippingUsd ?? s.usShippingUsd
    const parts: LandedPartDto[] = [
      part({ part: 'item', name: `Item, ${input.priceUsd.toFixed(2)} $`, gel: item, usd: input.priceUsd, from: source ? 'source' : 'you', estimate: false, why: source ? `From ${source}` : 'Your price, entered now' }),
      part({ part: 'usTax', name: 'US sales tax', gel: 0, usd: 0, from: 'official', estimate: false, why: `Delaware has no sales tax (${fw.name}'s warehouse)` }),
      part({ part: 'usShipping', name: 'US shipping', gel: round(shipUsd * RATE), usd: shipUsd, from: input.shippingUsd === null ? 'setting' : source ? 'source' : 'you', estimate: input.shippingUsd === null, why: input.shippingUsd === null ? `estimate: the shop did not say, your setting of ${shipUsd.toFixed(2)} $` : source ? `From ${source}` : 'Your choice' }),
    ]
    const guess = GUESSES[input.kind]
    const kg = input.weightKg ?? s.weights[input.kind]?.kg ?? guess?.kg ?? null
    const base = { use, rate: RATE, rateDay, rateDaysOld: 2, kg, boxCm: null, forwarder: fw.name }
    if (kg === null) {
      parts.push(part({ part: 'freight', name: 'Freight', gel: 0, from: 'forwarder', estimate: true, why: 'Weight not known: choose it' }))
      return { ...base, parts, customsValueGel: null, exempt: false, exemptWhy: 'Weight not known: choose it', totalGel: null, arrives: null, estimates: 2, notes: [], missing: 'Weight not known: choose it' }
    }
    const perKg = fw.perKg ?? s.otherUsdPerKg ?? 9
    const fromKind = input.weightKg === null && !s.weights[input.kind]
    parts.push(part({ part: 'freight', name: `Freight, ${kg.toFixed(1)} kg × ${perKg.toFixed(2)} $`, gel: round(perKg * kg * RATE), usd: perKg * kg, from: 'forwarder', estimate: fromKind, why: `${fw.name}, tariff of 7 Dec${fromKind ? ` · estimate: weight of ${guess.name.toLowerCase()}, change it` : ' · your weight'}` }))
    const customs = round(parts.reduce((sum, p) => sum + p.gel, 0))
    const handling = item < 100 ? 1 : item < 200 ? 2 : item < 300 ? 3 : round(item * 0.02)
    parts.push(part({ part: 'handling', name: 'Handling', gel: handling, from: 'forwarder', estimate: false, why: fw.name }))
    const exempt = use === 'own' && customs <= 300 && kg <= 30
    const checked = CHECKED[input.kind]
    const dutyPct = checked?.pct ?? 12
    const duty = exempt ? 0 : round(customs * dutyPct / 100)
    const vat = exempt ? 0 : round((customs + duty) * 0.18)
    parts.push(
      part({ part: 'duty', name: exempt ? 'Import duty' : `Import duty ${dutyPct}%`, gel: duty, from: 'official', estimate: !exempt && !checked, why: exempt ? 'Not paid: for your own use up to 300 ₾ and 30 kg (Tax Code Art. 199)' : checked ? `HS ${checked.hs}: 0% (Tax Code Art. 197)` : 'estimate: rate of this kind not checked (0, 5 or 12%)' }),
      part({ part: 'vat', name: 'VAT 18%', gel: vat, from: 'official', estimate: false, why: exempt ? 'Not paid until 1 Jan 2028 (Tax Code, transitional paragraph 132)' : 'Tax Code Art. 164-1, 166' }),
      part({ part: 'stateFee', name: 'State fee', gel: exempt ? 0 : customs > 3000 ? 100 : 20, from: 'official', estimate: !exempt && customs <= 300, why: exempt ? 'Not paid: up to 300 ₾' : customs <= 300 ? 'estimate: no fee found for a parcel up to 300 ₾ declared for resale' : 'Government Resolution No 96, row 87' }),
      part({ part: 'clearance', name: 'Clearance', gel: exempt ? 0 : (fw.clearance ?? 16), from: 'forwarder', estimate: !exempt && fw.clearance === null, why: exempt ? 'Not needed: nothing to declare' : fw.clearance ? fw.name : `estimate: ${fw.name} publishes no clearance fee` }),
    )
    const total = round(parts.reduce((sum, p) => sum + p.gel, 0))
    const why = [use === 'resell' && 'Bought to resell: duty, VAT and fees are counted also below 300 ₾ (Tax Code Art. 9 and 199)', customs > 300 && 'Above 300 ₾: the whole value is taxed (Tax Code Art. 199)'].filter(Boolean)
    return {
      ...base, parts, customsValueGel: customs, exempt, exemptWhy: exempt ? 'For your own use, up to 300 ₾ and 30 kg: no duty (Tax Code Art. 199)' : why.join('. '), totalGel: total,
      arrives: { from: addDays(exempt ? 16 : 20), to: addDays(exempt ? 21 : 28), holidaysCounted: true }, estimates: parts.filter((p) => p.estimate).length,
      // The notes of the server (LandedCost.cs), in its order.
      notes: [
        ...(exempt && customs >= 300 * 0.9 ? ['Close to 300 ₾: a heavier parcel, other shipping or the rate of the day of the declaration may make it taxed.'] : []),
        use === 'resell'
          ? 'For your own use a parcel up to 300 ₾ and 30 kg pays none; VAT so until 1 Jan 2028.'
          : 'For your own use a parcel up to 300 ₾ and 30 kg pays no duty, and no VAT until 1 Jan 2028 (Tax Code Art. 199). Goods bought to resell pay them also below 300 ₾.',
        'The 300 ₾ count the shipping too (cautious: the law says "value").',
        `Rate of the National Bank: ${RATE.toFixed(4)} ₾ per $, of ${new Date(rateDay).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' })}; customs uses the rate of the day of the declaration.`,
        "Not counted: your bank or card converts at its own rate, usually above the National Bank's (and the forwarder may bill its freight at its own rate, unverified); courier inside Georgia; the 3 ₾ per kg fee on clothing and textiles, known only from news.",
        ...(exempt ? [] : ['Customs may add up parcels of the same shop on the same flight (forwarders say so).']),
        'This is an estimate, not a customs decision.',
      ],
      missing: null,
    }
  }

  function handle(method: string, path: string, body: unknown): MockResponse | undefined {
    if (method === 'GET' && path === '/import/rules') return { status: 200, body: rules() }
    if (method === 'POST' && path === '/import/landed') {
      const input = body as ImportCostInputDto
      if (!(input.priceUsd > 0)) return problem(400, 'Validation', undefined, { priceUsd: ['Enter the price in dollars, above 0.'] })
      // The empty data has no dollar rate yet.
      if (scenario === 'empty') return problem(409, 'No dollar rate yet: the National Bank\'s rate is read every 6 hours.', 'noRate')
      const answer: ImportCostDto = { resell: landed(input, 'resell'), own: landed(input, 'own'), show: settings().import.taxesFor }
      return { status: 200, body: answer }
    }
    return undefined
  }

  return { handle, landed }
}
