// The books (docs/PLAN_0.13.md, section 8), worked out from the purchases of the mock as the server does it (BookMath, BookLimits). `full`: the purchases of
// the mock, three other costs and two receipts; `empty`: nothing yet. Receipts keep no file in the mock: opening one answers 404.
import type {
  BookGroupDto,
  BookMonthDto,
  BookSumsDto,
  BooksDto,
  BooksYearDto,
  FlipDto,
  FlipSale,
  LimitNoteDto,
  LimitsDto,
  MoneyEntryDto,
  MoneyEntryInputDto,
  ReceiptDto,
  SellerRuleDto,
  SellerStatus,
} from '../src/api/types'
import ruleFile from '../../src/GeDeals.Core/Books/seller-rules.json' with { type: 'json' }
import { type MockResponse, problem, type Scenario } from './mock'
import { dayIn } from './mockShops'

const KINDS = ['transport', 'fees', 'ads', 'packaging', 'phone', 'other']
const round = (x: number) => Math.round(x * 100) / 100
const sum = (xs: number[]) => xs.reduce((a, b) => a + b, 0)
const median = (xs: number[]) => {
  const s = xs.toSorted((a, b) => a - b)
  return s.length === 0 ? null : s.length % 2 ? s[(s.length - 1) / 2] : (s[s.length / 2 - 1] + s[s.length / 2]) / 2
}
const daysBetween = (a: string, b: string) => Math.round((Date.parse(b) - Date.parse(a)) / 86_400_000)
const lastDay = (year: number, month: number) => new Date(Date.UTC(year, month, 0)).toISOString().slice(0, 10)
const pad = (n: number) => String(n).padStart(2, '0')

/** Sales as the server counts them: single sales decide; without them a sale price sells everything at once. */
const salesOf = (x: FlipDto): FlipSale[] =>
  x.sales.length > 0 || x.sellPriceGel === null ? x.sales : [{ day: x.soldAt ?? x.boughtAt, pieces: x.pieces, amountGel: x.sellPriceGel, where: x.soldWhere }]
const tiedUp = (x: FlipDto) => x.buyPriceGel + sum(x.actualCosts.map((c) => c.amountGel))

export function createBooks(scenario: Scenario, flips: () => FlipDto[], categoryName: (code: string) => string) {
  const full = scenario !== 'empty' && scenario !== 'today'
  let status: SellerStatus = 'unknown'
  let nextId = 4
  let nextReceipt = 3
  let entries: Omit<MoneyEntryDto, 'receipts'>[] = full
    ? [
        { id: 1, day: dayIn(-3), kind: 'ads', amountGel: 25, note: 'Boosted ad on mymarket' },
        { id: 2, day: dayIn(-40), kind: 'transport', amountGel: 18.5, note: null },
        { id: 3, day: dayIn(-75), kind: 'packaging', amountGel: 12, note: 'Boxes and tape' },
      ]
    : []
  let receipts: ReceiptDto[] = full
    ? [
        { id: 1, flipId: 2, entryId: null, fileName: 'honda-fit-contract.pdf', contentType: 'application/pdf', sizeBytes: 182_400, addedAt: new Date(Date.parse(dayIn(-60))).toISOString() },
        { id: 2, flipId: null, entryId: 1, fileName: 'mymarket-invoice.png', contentType: 'image/png', sizeBytes: 64_200, addedAt: new Date(Date.parse(dayIn(-3))).toISOString() },
      ]
    : []

  const bought = () => flips().filter((x) => !x.planned)
  const today = () => dayIn(0)

  function sums(from: string, to: string): BookSumsDto {
    const inside = (day: string) => day >= from && day <= to
    const got = bought().filter((x) => inside(x.boughtAt))
    const [boughtGel, itemCosts] = [round(sum(got.map((x) => x.buyPriceGel))), round(sum(got.map((x) => sum(x.actualCosts.map((c) => c.amountGel)))))]
    const other = round(sum(entries.filter((e) => inside(e.day)).map((e) => e.amountGel)))
    let [sold, fees, cost] = [0, 0, 0]
    const days: number[] = []
    for (const x of bought())
      for (const s of salesOf(x).filter((y) => inside(y.day))) {
        sold += s.amountGel
        fees += (s.amountGel * x.sellingFeePct) / 100
        cost += (s.pieces * tiedUp(x)) / x.pieces
        for (let i = 0; i < s.pieces; i++) days.push(daysBetween(x.boughtAt, s.day))
      }
    const [r, f, c] = [round(sold), round(fees), round(cost)]
    return {
      boughtGel, itemCostsGel: itemCosts, otherCostsGel: other, soldGel: r, feesGel: f, costOfSoldGel: c, resultGel: round(r - f - c - other), moneyOutGel: round(boughtGel + itemCosts + other),
      piecesBought: sum(got.map((x) => x.pieces)), piecesSold: days.length, medianDaysHeld: median(days),
    }
  }

  const months = (year: number): BookMonthDto[] =>
    Array.from({ length: 12 }, (_, i) => ({ month: i + 1, sums: sums(`${year}-${pad(i + 1)}-01`, lastDay(year, i + 1)) })).filter(
      (m) => m.sums.piecesBought > 0 || m.sums.piecesSold > 0 || m.sums.otherCostsGel > 0 || m.sums.itemCostsGel > 0,
    )

  function total(list: BookMonthDto[], year: number): BookSumsDto {
    const add = (pick: (s: BookSumsDto) => number) => round(sum(list.map((m) => pick(m.sums))))
    return {
      boughtGel: add((s) => s.boughtGel), itemCostsGel: add((s) => s.itemCostsGel), otherCostsGel: add((s) => s.otherCostsGel), soldGel: add((s) => s.soldGel), feesGel: add((s) => s.feesGel),
      costOfSoldGel: add((s) => s.costOfSoldGel), resultGel: add((s) => s.resultGel), moneyOutGel: add((s) => s.moneyOutGel), piecesBought: add((s) => s.piecesBought),
      piecesSold: add((s) => s.piecesSold), medianDaysHeld: sums(`${year}-01-01`, `${year}-12-31`).medianDaysHeld,
    }
  }

  function held(on: string) {
    let [pieces, cost] = [0, 0]
    for (const x of bought().filter((y) => y.boughtAt <= on)) {
      const left = x.pieces - sum(salesOf(x).filter((s) => s.day <= on).map((s) => s.pieces))
      pieces += left
      cost += (tiedUp(x) * left) / x.pieces
    }
    return { pieces, cost: round(cost) }
  }

  const years = () => [...new Set([...bought().flatMap((x) => [x.boughtAt, ...salesOf(x).map((s) => s.day)]), ...entries.map((e) => e.day), today()].map((d) => Number(d.slice(0, 4))))].toSorted((a, b) => b - a)
  const heldOn = (year: number) => (year === Number(today().slice(0, 4)) ? today() : `${year}-12-31`)
  const valid = (year: number) => year >= 2000 && year <= Number(today().slice(0, 4))
  const withReceipts = (e: Omit<MoneyEntryDto, 'receipts'>): MoneyEntryDto => ({ ...e, receipts: receipts.filter((r) => r.entryId === e.id) })

  function groups(year: number, key: (x: FlipDto, s: FlipSale) => string): BookGroupDto[] {
    const map = new Map<string, BookGroupDto>()
    for (const x of bought())
      for (const s of salesOf(x).filter((y) => y.day.startsWith(`${year}-`))) {
        const name = key(x, s)
        const g = map.get(name) ?? { name, soldGel: 0, resultGel: 0, piecesSold: 0 }
        map.set(name, { name, soldGel: round(g.soldGel + s.amountGel), resultGel: round(g.resultGel + s.amountGel * (1 - x.sellingFeePct / 100) - (s.pieces * tiedUp(x)) / x.pieces), piecesSold: g.piecesSold + s.pieces })
      }
    return [...map.values()].toSorted((a, b) => b.soldGel - a.soldGel)
  }

  function books(year: number): BooksDto {
    const list = months(year)
    const h = held(heldOn(year))
    return {
      year, years: years(), empty: bought().length === 0 && entries.length === 0, totals: total(list, year), months: list, piecesHeld: h.pieces, heldCostGel: h.cost, heldOn: heldOn(year),
      entries: entries.filter((e) => e.day.startsWith(`${year}-`)).toSorted((a, b) => b.day.localeCompare(a.day) || b.id - a.id).map(withReceipts), status,
    }
  }

  const ruleOf = (id: string, on: string): SellerRuleDto => {
    const r = ruleFile.rules.find((x) => x.id === id)!
    const stale = new Date(Date.parse(r.checked)).setUTCFullYear(Number(r.checked.slice(0, 4)) + 1) < Date.parse(on)
    return { id: r.id, topic: r.topic, rule: r.rule, articles: r.articles, link: r.link, readIn: r.readIn, checked: r.checked, stale }
  }

  function yearOf(year: number): BooksYearDto {
    const list = months(year)
    const h = held(heldOn(year))
    const boughtThen = bought().filter((x) => x.boughtAt.startsWith(`${year}-`))
    const entryIds = entries.filter((e) => e.day.startsWith(`${year}-`)).map((e) => e.id)
    const mine = receipts.filter((r) => (r.flipId !== null && boughtThen.some((x) => x.id === r.flipId)) || (r.entryId !== null && entryIds.includes(r.entryId)))
    return {
      year, empty: list.length === 0, totals: total(list, year), months: list, byKind: groups(year, (x) => categoryName(x.category)),
      byWhere: groups(year, (_, s) => s.where?.trim() || 'Not said'), piecesHeld: h.pieces, heldCostGel: h.cost, heldOn: heldOn(year), purchases: boughtThen.length,
      purchasesWithoutReceipt: boughtThen.filter((x) => !mine.some((r) => r.flipId === x.id)).length, receipts: mine.length, keepUntilYear: year + 3, keepRule: ruleOf('G15', today()),
    }
  }

  function limits(): LimitsDto {
    const now = today()
    const from = new Date(Date.parse(now))
    from.setUTCMonth(from.getUTCMonth() - 12)
    from.setUTCDate(from.getUTCDate() + 1)
    const last12From = from.toISOString().slice(0, 10)
    const sales = bought().flatMap(salesOf).filter((s) => s.day <= now)
    // Its own sales, so the note and the tiles agree; tests play a year near the VAT limit through the answer.
    const last12 = round(sum(sales.filter((s) => s.day >= last12From).map((s) => s.amountGel)))
    const thisYear = round(sum(sales.filter((s) => s.day.startsWith(now.slice(0, 4))).map((s) => s.amountGel)))
    const notes: LimitNoteDto[] = []
    const near = (code: string, amount: number, limit: number, rules: string[]) => {
      if (amount >= 0.7 * limit) notes.push({ code, warn: amount >= 0.9 * limit, folded: false, salesGel: amount, limitGel: limit, rules })
    }
    if (status !== 'vat') near('vat', last12, 100_000, ['G13'])
    if (status === 'micro') near('micro', thisYear, 30_000, ['G7'])
    if (status === 'small') near('small', thisYear, 500_000, ['G9', 'G10'])
    notes.push({ code: 'business', warn: false, folded: true, salesGel: null, limitGel: null, rules: ['G1', 'G2', 'G5'] }, { code: 'filing', warn: false, folded: true, salesGel: null, limitGel: null, rules: ['G11', 'G6'] })
    return { status, today: now, salesLast12Gel: last12, last12From, salesThisYearGel: thisYear, notes, rules: ruleFile.rules.map((r) => ruleOf(r.id, now)) }
  }

  function checkEntry(input: MoneyEntryInputDto): MockResponse | null {
    if (!KINDS.includes(input.kind)) return problem(400, 'Choose a kind from the list.')
    if (!(input.amountGel > 0)) return problem(400, 'Enter an amount above 0, with at most 2 decimals.')
    if ((input.note ?? '').trim().length > 80) return problem(400, 'Use up to 80 characters.')
    if (/\d(?:[^\p{L}\d]{0,5}\d){8,}/u.test(input.note ?? '')) return problem(400, 'Leave out phone numbers.')
    if (input.day > today()) return problem(400, 'Enter a day until today.')
    return null
  }
  const clean = (input: MoneyEntryInputDto) => ({ day: input.day, kind: input.kind, amountGel: input.amountGel, note: input.note?.trim() || null })

  /** Deleting what has receipts needs a yes ("withReceipts=true"), as the server says (409). */
  function deleting(owner: (r: ReceiptDto) => boolean, query: URLSearchParams): MockResponse | null {
    const own = receipts.filter(owner)
    if (own.length > 0 && query.get('withReceipts') !== 'true') return { status: 409, body: { title: 'It has receipts', status: 409, detail: `It has ${own.length} receipts. Delete them too?`, code: 'receipts', receipts: own.length } }
    receipts = receipts.filter((r) => !owner(r))
    return null
  }

  function handle(method: string, path: string, query: URLSearchParams, body: unknown): MockResponse | null {
    const ok = (value: unknown, code = 200): MockResponse => ({ status: code, body: value })
    const flip = /^\/flips\/(\d+)$/.exec(path)
    if (method === 'DELETE' && flip) return deleting((r) => r.flipId === Number(flip[1]), query) // null: the purchases go on and delete it
    if (method === 'GET' && path === '/books') {
      const year = Number(query.get('year') || today().slice(0, 4))
      return valid(year) ? ok(books(year)) : problem(404, 'Not found')
    }
    if (method === 'GET' && path === '/books/limits') return ok(limits())
    if (method === 'PUT' && path === '/books/status') {
      status = (body as { status: SellerStatus }).status
      return ok(limits())
    }
    const csv = /^\/books\/(\d{4})\.csv$/.exec(path)
    if (method === 'GET' && csv) return valid(Number(csv[1])) ? ok('date,type,thing,kind,pieces,amount_gel,where,receipts') : problem(404, 'Not found')
    const year = /^\/books\/(\d{4})$/.exec(path)
    if (method === 'GET' && year) return valid(Number(year[1])) ? ok(yearOf(Number(year[1]))) : problem(404, 'Not found')
    if (path === '/books/entries') {
      if (method === 'GET') return ok(entries.map(withReceipts))
      if (method === 'POST') {
        const input = body as MoneyEntryInputDto
        const refused = checkEntry(input)
        if (refused) return refused
        const entry = { id: nextId++, ...clean(input) }
        entries = [entry, ...entries]
        return ok(withReceipts(entry), 201)
      }
    }
    const entry = /^\/books\/entries\/(\d+)$/.exec(path)
    if (entry) {
      const id = Number(entry[1])
      if (!entries.some((e) => e.id === id)) return problem(404, 'Not found')
      if (method === 'PUT') {
        const input = body as MoneyEntryInputDto
        const refused = checkEntry(input)
        if (refused) return refused
        entries = entries.map((e) => (e.id === id ? { id, ...clean(input) } : e))
        return ok(withReceipts(entries.find((e) => e.id === id)!))
      }
      if (method === 'DELETE') {
        const refused = deleting((r) => r.entryId === id, query)
        if (refused) return refused
        entries = entries.filter((e) => e.id !== id)
        return { status: 204 }
      }
    }
    if (path === '/receipts') {
      if (method === 'GET') return ok(receipts.filter((r) => (!query.get('flipId') || r.flipId === Number(query.get('flipId'))) && (!query.get('entryId') || r.entryId === Number(query.get('entryId')))))
      if (method === 'POST') {
        const form = body as { flipId?: string; entryId?: string; file?: { name: string; size: number; type: string } }
        const name = form.file?.name ?? ''
        const type = /\.pdf$/i.test(name) ? 'application/pdf' : /\.jpe?g$/i.test(name) ? 'image/jpeg' : /\.png$/i.test(name) ? 'image/png' : null
        if (!form.file || type === null) return problem(400, 'Choose a PDF, JPG or PNG file.')
        if (form.file.size > 10 * 1024 * 1024) return problem(400, 'Choose a file of at most 10 MB.')
        const receipt: ReceiptDto = {
          id: nextReceipt++, flipId: form.flipId ? Number(form.flipId) : null, entryId: form.entryId ? Number(form.entryId) : null, fileName: name.split(/[\\/]/).pop()!.slice(-100),
          contentType: type, sizeBytes: form.file.size, addedAt: new Date().toISOString(),
        }
        receipts = [...receipts, receipt]
        return ok(receipt, 201)
      }
    }
    const receipt = /^\/receipts\/(\d+)$/.exec(path)
    if (receipt && method === 'DELETE') {
      const id = Number(receipt[1])
      if (!receipts.some((r) => r.id === id)) return problem(404, 'Not found')
      receipts = receipts.filter((r) => r.id !== id)
      return { status: 204 }
    }
    if (receipt && method === 'GET') return problem(404, 'The mock keeps no files.')
    return null
  }

  return { handle }
}
