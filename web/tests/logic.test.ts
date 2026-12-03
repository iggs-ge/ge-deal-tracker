import { describe, expect, test } from 'vitest'
import { createMock } from '../dev/mock'
import type { CatalogDto, CategoryTreeDto, SnapshotDto } from '../src/api/types'
import { translate, type Key, type Params } from '../src/i18n/dictionary'
import { en } from '../src/i18n/en'
import { ka } from '../src/i18n/ka'
import { describeFilters, isReversed, setFilter } from '../src/lib/filters'
import { createFormat, parseNumber, today } from '../src/lib/format'
import { fromQuery, isNeeded, needsQuantity, toQuery } from '../src/lib/item'
import { found, normalize, romanize } from '../src/lib/latin'
import { groupName, isWebUrl, priceSeries, rulerPositions } from '../src/lib/listing'
import { checkPath, fieldsFor, nodePath, productPath, queryName, readFilters } from '../src/lib/products'
import { describeReason, describeRule } from '../src/lib/rules'
import { niceTicks } from '../src/lib/ticks'

const tEn = (key: Key, params?: Params) => translate('en', key, params)
const tKa = (key: Key, params?: Params) => translate('ka', key, params)
const fEn = createFormat('en', tEn)
const fKa = createFormat('ka', tKa)
const nb = '\u00a0'
const names = (text: string) => [...new Set([...text.matchAll(/\{(\w+)/g)].map((m) => m[1]))].filter((x) => x !== 'n')
const label = (x: { labelEn: string }) => x.labelEn
const snapshot = (seenAt: string, priceGel: number | null, status: SnapshotDto['status'] = 'active'): SnapshotDto => ({
  seenAt,
  reason: 'change',
  status,
  price: priceGel,
  currency: 'GEL',
  priceGel,
  priceUsd: priceGel === null ? null : priceGel / 2,
  views: null,
  promoted: false,
})

describe('dictionary', () => {
  test.each(Object.keys(en) as Key[])('%s uses the same values in both languages', (key) => {
    expect(names(ka[key]).toSorted()).toEqual(names(en[key]).toSorted())
  })

  test('plural and values', () => {
    expect(tEn('status.listings', { n: 1, count: '1' })).toBe('1 listing collected')
    expect(tEn('status.listings', { n: 1200, count: '1,200' })).toBe('1,200 listings collected')
    expect(tKa('time.day', { n: 3 })).toBe('3 დღე')
  })
})

/** Words of statistics and of the code. The customer never asked for them. */
describe('plain words', () => {
  const EN = /\b(median|comparables?|confidence|score|focus target|rule fired|groups?|sweep|segment|valuation|flips?|arbitrage|liquidity)\b/i
  const KA = /მედიანა|სანდოობა|ქულა|ჯგუფ|გარიგებ|სეგმენტ/
  test.each(Object.keys(en) as Key[])('%s', (key) => {
    expect(en[key].replace(/\{[^}]*\}/g, '')).not.toMatch(EN)
    expect(ka[key].replace(/\{[^}]*\}/g, '')).not.toMatch(KA)
  })
})

describe('format', () => {
  test('money', () => {
    expect(fEn.gel(17_500.4)).toBe(`17,500${nb}₾`)
    expect(fKa.gel(17_500)).toBe(`17${nb}500${nb}₾`)
    expect(fEn.money(-1200, 'USD')).toBe('−$1,200')
    expect(fEn.gel(12.5)).toBe(`12.5${nb}₾`)
    expect(fKa.gel(12.5)).toBe(`12,5${nb}₾`)
    expect(fEn.signedGel(1700)).toBe(`+1,700${nb}₾`)
    expect(fEn.gel(-0.001)).toBe(`0${nb}₾`)
  })

  test('dates are Tbilisi dates', () => {
    expect(fEn.dateTime('2026-12-02T21:30:00Z')).toBe('3 Dec 2026, 01:30')
    expect(fKa.date('2026-12-02T10:00:00Z')).toBe('2 დეკ 2026')
    expect(fEn.day('2026-12-02')).toBe('2 Dec 2026')
    expect(today(Date.parse('2026-12-02T20:30:00Z'))).toBe('2026-12-03')
  })

  test('relative time', () => {
    const now = Date.parse('2026-12-02T12:00:00Z')
    expect(fEn.relative('2026-12-02T11:55:00Z', now)).toBe('5 min ago')
    expect(fEn.relative('2026-12-02T14:00:00Z', now)).toBe('in 2 h')
    expect(fEn.relative('2026-12-01T11:00:00Z', now)).toBe('1 day ago')
    expect(fEn.relative('2026-11-01T12:00:00Z', now)).toBe('1 Nov 2026')
  })

  test.each([
    ['10000', 10_000],
    ['10 000', 10_000],
    ['10,000', 10_000],
    ['1,5', 1.5],
    ['1.5', 1.5],
    ['12,500.75', 12_500.75],
    ['', null],
    ['abc', Number.NaN],
    ['1-2', Number.NaN],
  ])('parseNumber(%j)', (text, expected) => expect(parseNumber(text)).toEqual(expected))
})

describe('filters', () => {
  const { categories } = createMock('full').handle('GET', '/api/catalog').body as CatalogDto
  const cars = categories.find((c) => c.code === 'cars')!
  test('empty values are no filters', () => {
    expect(setFilter({ year: { min: 2018 } }, 'year', { min: null, max: null }, cars)).toEqual({})
    expect(setFilter({}, 'title', { contains: '  ' }, cars)).toEqual({})
    expect(setFilter({}, 'price', { min: null, currency: 'USD' }, cars)).toEqual({})
    expect(setFilter({}, 'customsCleared', { is: false }, cars)).toEqual({ customsCleared: { is: false } })
  })

  test('changing the make removes models of other makes but keeps unknown ones', () => {
    const before = { make: { in: ['Toyota'] }, model: { in: ['Prius', 'typed by hand'] } }
    expect(setFilter(before, 'make', { in: ['BMW'] }, cars)).toEqual({ make: { in: ['BMW'] }, model: { in: ['typed by hand'] } })
  })

  test('summary in field order', () => {
    const filters = { customsCleared: { is: true }, price: { max: 25_000, currency: 'USD' }, year: { min: 2018, max: 2022 }, fuel: { in: ['hybrid'] }, mileage: { min: 1000 } }
    expect(describeFilters(filters, cars, tEn, fEn, label).map((x) => `${x.label}: ${x.text}`)).toEqual([
      'Year: 2018–2022',
      'Price: up to $25,000',
      'Fuel: Hybrid',
      `Mileage: from 1,000${nb}km`,
      'Customs cleared: Yes',
    ])
  })

  test('reversed range', () => {
    expect(isReversed({ min: 5, max: 3 })).toBe(true)
    expect(isReversed({ min: 0, max: 0 })).toBe(false)
    expect(isReversed({ min: 5 })).toBe(false)
  })
})

describe('rules and reasons', () => {
  const reason = { value: null, threshold: null, days: null, comparables: null, seller: null, text: 'server text' }

  test('a rule as one sentence', () => {
    const conditions = [
      { signal: 'belowMarketPct' as const, value: 12 },
      { signal: 'priceDropCount' as const, value: 2, days: 14 },
    ]
    expect(describeRule({ match: 'all', conditions }, tEn, fEn)).toBe('At least 12% below the normal price and price dropped at least 2 times in 14 days')
    expect(describeRule({ match: 'any', conditions }, tKa, fKa)).toContain(' ან ')
  })

  test('reasons come from the numbers, the server text is the fallback', () => {
    expect(describeReason({ ...reason, signal: 'belowMarketPct', value: 17.5, comparables: 38 }, tEn, fEn)).toBe('17.5% below 38 similar listings')
    expect(describeReason({ ...reason, signal: 'belowMarketPct', value: 17.5 }, tEn, fEn)).toBe('17.5% below the normal price')
    expect(describeReason({ ...reason, signal: 'belowMarketPct' }, tEn, fEn)).toBe('server text')
    expect(describeReason({ ...reason, signal: 'minNetProfitGel', value: 1700 }, tEn, fEn)).toBe(`Expected profit 1,700${nb}₾`)
    expect(describeReason({ ...reason, signal: 'belowSiteEstimate' }, tKa, fKa)).toBe('საიტის საკუთარ შეფასებაზე იაფია')
  })
})

describe('group names', () => {
  const { categories } = createMock('full').handle('GET', '/api/catalog').body as CatalogDto
  const of = (code: string) => categories.find((c) => c.code === code)
  test.each([
    ['real_estate', 'თბილისი, ვაკე, 2-room flat, 60-79 m²', 'თბილისი, ვაკე, 2-⁠ოთახიანი ბინა, 60-79 მ²', 'Tbilisi, Vake, 2-room flat, 60-79 m²'], // the dictionary keeps "2-" and the word together
    ['real_estate', 'თბილისი, წყნეთი, land, 600-999 m²', 'თბილისი, წყნეთი, მიწის ნაკვეთი, 600-999 მ²', 'Tbilisi, Tsqneti, land, 600-999 m²'],
    ['cars', 'Toyota Prius 2016, 1.8 l, hybrid, automatic, customs not cleared', 'Toyota Prius 2016, 1.8 ლ, ჰიბრიდი, ავტომატიკა, განუბაჟებელი', 'Toyota Prius 2016, 1.8 l, hybrid, automatic, customs not cleared'],
    ['cars', 'Nissan Note 2005, petrol, customs cleared, right-hand drive', 'Nissan Note 2005, ბენზინი, განბაჟებული, მარჯვენა საჭე', 'Nissan Note 2005, petrol, customs cleared, right-hand drive'],
    ['general', 'Michelin, 205/55 R16, used, 4 pieces', 'Michelin, 205/55 R16, მეორადი, 4 ცალი', 'Michelin, 205/55 R16, used, 4 pieces'],
    ['general', 'Michelin, used, 1 piece', 'Michelin, მეორადი, 1 ცალი', 'Michelin, used, 1 piece'],
    ['general', 'Michelin, used, number of pieces not said', 'Michelin, მეორადი, რაოდენობა არ წერია', 'Michelin, used, number of pieces not said'],
    ['electronics', 'Apple iPhone 13, 128 GB, for parts', 'Apple iPhone 13, 128 GB, ნაწილებად', 'Apple iPhone 13, 128 GB, for parts'],
  ])('%s in both languages', (code, name, expected, english) => {
    expect(groupName(name, of(code), 'ka', tKa, fKa)).toBe(expected)
    expect(groupName(name, of(code), 'en', tEn, fEn)).toBe(english)
    expect(groupName(name, undefined, 'ka', tKa, fKa)).toContain(name.split(', ')[0])
  })
})

describe('listing numbers', () => {
  test('the last price holds until the listing was last seen, and not after its removal', () => {
    const series = priceSeries([snapshot('2026-12-03T00:00:00Z', 90), snapshot('2026-12-01T00:00:00Z', 100), snapshot('2026-12-05T00:00:00Z', 90, 'removed')], '2026-12-05T00:00:00Z', 'USD')
    expect(series.map((p) => p.price)).toEqual([50, 45, 45])
    expect(series.at(-1)!.time).toBe(Date.parse('2026-12-05T00:00:00Z'))
  })

  test('a missing price stays a gap', () => {
    expect(priceSeries([snapshot('2026-12-01T00:00:00Z', null)], '2026-12-01T00:00:00Z', 'GEL')).toEqual([{ time: Date.parse('2026-12-01T00:00:00Z'), price: null }])
  })

  test('price line keeps order and stays inside', () => {
    const at = rulerPositions({ offer: 15_650, max: 17_200, asking: 16_500, resale: 19_000, unknown: null })
    expect(at.offer!).toBeLessThan(at.asking!)
    expect(at.asking!).toBeLessThan(at.max!)
    expect(at.max!).toBeLessThan(at.resale!)
    expect(at.offer!).toBeGreaterThan(0)
    expect(at.resale!).toBeLessThan(100)
    expect('unknown' in at).toBe(false)
    expect(Number.isFinite(rulerPositions({ a: 0, b: 0 }).a)).toBe(true)
  })

  test('only web addresses are links', () => {
    expect(isWebUrl('https://www.myauto.ge/x')).toBe(true)
    expect(isWebUrl('javascript:alert(1)')).toBe(false)
  })

  test.each([
    [17_339, 24_339],
    [6_180, 7_954],
    [58, 288],
    [5, 5],
    [0, 0],
    [0.12, 0.34],
  ])('axis values for %d to %d are round and cover the range', (low, high) => {
    const ticks = niceTicks(low, high)
    expect(ticks[0]).toBeLessThanOrEqual(low)
    expect(ticks.at(-1)!).toBeGreaterThanOrEqual(high)
    expect(ticks.length).toBeGreaterThanOrEqual(2)
    expect(ticks.length).toBeLessThanOrEqual(7)
  })
})

describe('both alphabets', () => {
  test('a Latin word finds a Georgian one and the other way round', () => {
    expect(normalize('  ვაკე  Tbilisi ')).toBe('vake tbilisi')
    expect(found('თბილისი, ვაკე', 'vake')).toBe(true)
    expect(found('Toyota Prius', 'prius toyota')).toBe(true)
    expect(found('Toyota Prius', 'prius 2016')).toBe(false)
  })

  test('place names in English', () => expect(romanize('დიდი დიღომი')).toBe('Didi Dighomi'))
})

describe('products', () => {
  const mock = createMock('full')
  const { categories } = mock.handle('GET', '/api/catalog').body as CatalogDto
  const { nodes } = mock.handle('GET', '/api/categories').body as CategoryTreeDto
  const node = (code: string) => nodes.find((x) => x.code === code)!
  const category = (code: string) => categories.find((x) => x.code === node(code).category)!
  const nameOf = (code: string, filters: Parameters<typeof productPath>[0]['filters']) => queryName({ categoryCode: code, filters }, node(code), category(code), tEn, fEn, label)

  const keys = (code: string) => fieldsFor(code, category(code)).map((x) => x.key)

  test('the address holds the whole choice', () => {
    const query = { categoryCode: 'cars', filters: { make: { in: ['Toyota'] }, price: { max: 5000, currency: 'GEL' } } }
    const path = productPath(query)
    expect(readFilters(new URLSearchParams(path.split('?')[1]).get('f'))).toEqual(query.filters)
    expect(checkPath(query)).toBe(path.replace('/products', '/check'))
    expect(productPath({ categoryCode: 'cars', filters: {} })).toBe('/products?c=cars')
  })

  test.each([null, '', '[1]', '5', '{broken'])('an address changed by hand is no choice: %j', (text) => expect(readFilters(text)).toEqual({}))

  test('a place with different kinds of things shows what is inside', () => {
    expect(nodePath(node('vehicles'))).toBe('/categories/vehicles')
    expect(nodePath(node('cars'))).toBe('/products?c=cars')
  })

  test('names', () => {
    expect(nameOf('cars', { make: { in: ['Toyota'] }, model: { in: ['Prius'] }, year: { min: 2016, max: 2016 } }).name).toBe('Toyota Prius 2016')
    expect(nameOf('flats', { district: { in: ['ვაკე'] }, rooms: { min: 2, max: 2 } }).name).toBe('Flats, Vake, 2 rooms')
    expect(nameOf('chairs', {}).name).toBe('Chairs')
    const { name, rest } = nameOf('cars', { make: { in: ['Toyota'] }, price: { max: 25_000, currency: 'USD' } })
    expect([name, rest.map((x) => x.text)]).toEqual(['Toyota', ['up to $25,000']])
  })

  test('nobody is asked what the place already says', () => {
    expect(keys('flats')).not.toContain('propertyType')
    expect(keys('land')).not.toContain('rooms')
    expect(keys('tires')).not.toContain('subcategory')
  })

  test('what is needed to compare an item', () => {
    expect(['rooms', 'floor', 'totalFloors', 'area'].every((key) => isNeeded(key, node('flats')))).toBe(true)
    expect(isNeeded('rooms', node('land'))).toBe(false)
    expect([needsQuantity(node('tires'), nodes), needsQuantity(node('chairs'), nodes)]).toEqual([true, false])
  })

  test('a choice becomes an item, but a range is not taken for a value', () => {
    const draft = fromQuery({ categoryCode: 'cars', filters: { make: { in: ['Toyota'] }, year: { min: 2015, max: 2018 }, price: { max: 9000, currency: 'GEL' } } }, node('cars'), category('cars'))
    expect(draft).toMatchObject({ attributes: { make: 'Toyota', year: null }, price: null, currency: 'USD' })
    expect(toQuery(draft, category('cars'))).toEqual({ categoryCode: 'cars', filters: { make: { in: ['Toyota'] } } })
    expect(fromQuery({ categoryCode: 'flats', filters: {} }, node('flats'), category('flats')).attributes.propertyType).toBe('flat')
  })
})
