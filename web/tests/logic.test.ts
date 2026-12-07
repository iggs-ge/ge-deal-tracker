import { describe, expect, test } from 'vitest'
import { readFileSync } from 'node:fs'
import { createMock } from '../dev/mock'
import type { CatalogDto, CategoryTreeDto, FindsDto, ListingSummaryDto, SnapshotDto } from '../src/api/types'
import { translate, type Key } from '../src/i18n/dictionary'
import { en } from '../src/i18n/en'
import { describeFilters, isReversed, setFilter } from '../src/lib/filters'
import { createFormat, isThousandsWithPoints, parseNumber, today } from '../src/lib/format'
import { fromQuery, isNeeded, needsQuantity, toQuery } from '../src/lib/item'
import { found, normalize, romanize } from '../src/lib/latin'
import { attributeFacts, isWebUrl, listingName, priceSeries, rulerPositions, siteTitle } from '../src/lib/listing'
import { checkPath, fieldsFor, nodePath, productPath, queryName, readFilters } from '../src/lib/products'
import { describeReason, describeRule } from '../src/lib/rules'
import { niceTicks } from '../src/lib/ticks'

const f = createFormat(translate)
const nb = '\u00a0'
const pairs = (file: string, pair: RegExp) => [...readFileSync(file, 'utf8').matchAll(pair)].map((x) => `${x[1]}=${x[2]}`).toSorted()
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
  test('plural and values', () => {
    expect(translate('status.listings', { n: 1, count: '1' })).toBe('1 listing collected')
    expect(translate('status.listings', { n: 1200, count: '1,200' })).toBe('1,200 listings collected')
  })
})

/** Words of statistics and of the code. The customer never asked for them. */
describe('plain words', () => {
  const EN = /\b(median|comparables?|confidence|score|focus target|rule fired|groups?|sweep|segment|valuation|flips?|arbitrage|liquidity)\b/i
  test.each(Object.keys(en) as Key[])('%s', (key) => {
    expect(en[key].replace(/\{[^}]*\}/g, '')).not.toMatch(EN)
  })
})

describe('format', () => {
  test('money', () => {
    expect(f.gel(17_500.4)).toBe(`17,500${nb}₾`)
    expect(f.money(-1200, 'USD')).toBe('−$1,200')
    expect(f.gel(12.5)).toBe(`12.5${nb}₾`)
    expect(f.signedGel(1700)).toBe(`+1,700${nb}₾`)
    expect(f.gel(-0.001)).toBe(`0${nb}₾`)
    expect(f.price(1499.99)).toBe(`1,499.99${nb}₾`)
  })

  test('dates are Tbilisi dates', () => {
    expect(f.dateTime('2026-12-02T21:30:00Z')).toBe('3 Dec 2026, 01:30')
    expect(f.day('2026-12-02')).toBe('2 Dec 2026')
    expect(today(Date.parse('2026-12-02T20:30:00Z'))).toBe('2026-12-03')
  })

  test('relative time', () => {
    const now = Date.parse('2026-12-02T12:00:00Z')
    expect(f.relative('2026-12-02T11:55:00Z', now)).toBe('5 min ago')
    expect(f.relative('2026-12-02T14:00:00Z', now)).toBe('in 2 h')
    expect(f.relative('2026-12-01T11:00:00Z', now)).toBe('1 day ago')
    expect(f.relative('2026-11-01T12:00:00Z', now)).toBe('1 Nov 2026')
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

  test.each([
    ['140.000', true],
    ['1.250.000', true],
    [' -2.500 ', true],
    ['140.5', false],
    ['0.500', false],
    ['1400.000', false],
    ['140,000', false],
  ])('a point before three digits has two meanings: %j', (text, expected) => expect(isThousandsWithPoints(text)).toBe(expected))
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
    expect(describeFilters(filters, cars, translate, f).map((x) => `${x.label}: ${x.text}`)).toEqual([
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
    expect(describeRule({ match: 'all', conditions }, translate, f)).toBe('At least 12% below the normal price and price dropped at least 2 times in 14 days')
    expect(describeRule({ match: 'any', conditions }, translate, f)).toContain(' or ')
  })

  test('reasons come from the numbers, the server text is the fallback', () => {
    expect(describeReason({ ...reason, signal: 'belowMarketPct', value: 17.5, comparables: 38 }, translate, f)).toBe('17.5% below 38 similar listings')
    expect(describeReason({ ...reason, signal: 'belowMarketPct', value: 17.5 }, translate, f)).toBe('17.5% below the normal price')
    expect(describeReason({ ...reason, signal: 'belowMarketPct' }, translate, f)).toBe('server text')
    expect(describeReason({ ...reason, signal: 'minNetProfitGel', value: 1700 }, translate, f)).toBe(`Expected profit 1,700${nb}₾`)
    expect(describeReason({ ...reason, signal: 'belowSiteEstimate' }, translate, f)).toBe(translate('reason.belowSiteEstimate'))
  })
})

describe('names of listings', () => {
  const mock = createMock('full')
  const { categories } = mock.handle('GET', '/api/catalog').body as CatalogDto
  const { nodes } = mock.handle('GET', '/api/categories').body as CategoryTreeDto
  const nothing = { propertyType: null, rooms: null, district: null, make: null, brand: null, model: null, year: null, size: null, storageGb: null }
  // The same cases as ListingName.cs: Latin titles stay, the rest is named by its facts.
  test.each([
    ['real_estate', 'flats', 'იყიდება ბინა', 61, { propertyType: 'flat', rooms: 2, district: 'ვაკე' }, '2-room flat, 61 m², Vake', null],
    ['real_estate', 'flats', 'იყიდება ბინა', null, {}, 'Flats', 'იყიდება ბინა'],
    ['general', 'tires', 'Michelin 205/55 R16', null, { size: '205/55 R16' }, 'Michelin 205/55 R16', null],
    ['general', 'tires', 'საბურავები', null, { brand: 'Michelin', size: '205/55 R16' }, 'Tires, Michelin, 205/55 R16', 'საბურავები'],
    ['cars', 'cars', 'ტოიოტა', null, { make: 'Toyota', model: 'Prius', year: 2016 }, 'Toyota Prius 2016', 'ტოიოტა'],
    ['electronics', 'phones', 'ტელეფონი', null, { storageGb: 128 }, 'Mobile phones, 128 GB', 'ტელეფონი'],
    // The same cases as in MarketDataTests.cs.
    ['general', 'chairs', 'იყიდება სკამი', null, {}, 'Chairs', 'იყიდება სკამი'],
    ['general', 'furniture', 'იყიდება სკამები', null, {}, 'Chairs', 'იყიდება სკამები'],
    ['general', 'furniture', 'საწოლი მატრასით', null, {}, 'Beds and mattresses', 'საწოლი მატრასით'],
    ['general', 'furniture', 'სავარძელი', null, {}, 'Sofas and armchairs', 'სავარძელი'],
    ['general', 'furniture', 'ავეჯი დასამზადებლად', null, {}, 'Furniture', 'ავეჯი დასამზადებლად'],
    ['general', 'furniture', 'სარკე', null, {}, 'Something in Furniture', 'სარკე'],
    ['general', 'furniture', 'იუგოსლავიის რბილი ავეჯი სამეული-ოთხეული: დივანი, ორი (2) სავარძელი, ჟურნალის მაგიდა ყავის მაგიდა', null, {}, 'Furniture', 'იუგოსლავიის რბილი ავეჯი სამეული-ოთხეული: დივანი, ორი (2) სავარძელი, ჟურნალის მაგიდა ყავის მაგიდა'],
    ['general', 'furniture', 'ორი (2) სავარძელი და ჟურნალის მაგიდა', null, {}, 'Something in Furniture', 'ორი (2) სავარძელი და ჟურნალის მაგიდა'],
    ['general', 'furniture', 'საძინებელი გარნიტური კომპლექტი პუფი რბილი სკამი', null, {}, 'Something in Furniture', 'საძინებელი გარნიტური კომპლექტი პუფი რბილი სკამი'],
    ['general', 'appliances', 'მაცივარი Samsung', null, {}, 'Fridges and freezers', 'მაცივარი Samsung'],
    ['general', 'washing-machines', 'ფილტრი', null, {}, 'Something in Washing machines and dryers', 'ფილტრი'],
    ['general', 'chairs', 'Стул', null, {}, 'Something in Chairs', 'Стул'],
    ['general', 'other', 'სარკე', null, {}, 'Other goods', 'სარკე'],
    ['general', null, 'სარკე', null, {}, 'Other goods', 'სარკე'],
  ])('%s, %s, %s', (code, categoryCode, title, areaM2, attributes, expected, shownTitle) => {
    const listing = { category: code, categoryCode, title, areaM2, city: 'თბილისი', attributes: { ...nothing, ...attributes } } as unknown as ListingSummaryDto
    const name = listingName(listing, nodes, categories.find((c) => c.code === code), translate, f)
    expect(name).toBe(expected)
    expect(siteTitle(listing, name)).toBe(shownTitle)
  })

  test('the facts do not repeat the place in the words of the site', () => {
    const attributes = { ...nothing, quantity: null, subcategory: 'სკამები', condition: 'used' } as unknown as ListingSummaryDto['attributes']
    const facts = attributeFacts(attributes, categories.find((c) => c.code === 'general'), translate, f)
    expect(facts.map((x) => x.key)).toEqual(['condition'])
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
  test.each([
    ['გერმანია', 'Germany'],
    ['გზაში საქ.-სკენ', 'On the way to Georgia'],
    ['ფოთის გეზ-ი', 'Poti free zone'],
    ['ვაკე, სხვა', 'Vake, Other'],
  ])('countries of myauto.ge: %s', (value, expected) => expect(romanize(value)).toBe(expected))
  test('the table of countries is the same as in the server', () => {
    const server = pairs('../src/GeDeals.Core/Catalog/SearchText.cs', /\["([^"]{2,})"\] = "([^"]+)"/g)
    expect(server.length).toBeGreaterThan(20)
    expect(pairs('src/lib/latin.ts', /'?([ა-ჰ][ა-ჰ .-]+?)'?: '([A-Z][^']+)'/g)).toEqual(server)
  })
  test('names of groups', () => expect(romanize('თბილისი, ვაკე, 2-room flat, 60-79 m²')).toBe('Tbilisi, Vake, 2-room flat, 60-79 m²'))
})

describe('products', () => {
  const mock = createMock('full')
  const { categories } = mock.handle('GET', '/api/catalog').body as CatalogDto
  const { nodes } = mock.handle('GET', '/api/categories').body as CategoryTreeDto
  const node = (code: string) => nodes.find((x) => x.code === code)!
  const category = (code: string) => categories.find((x) => x.code === node(code).category)!
  const nameOf = (code: string, filters: Parameters<typeof productPath>[0]['filters']) => queryName({ categoryCode: code, filters }, node(code), category(code), translate, f)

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

describe('the mock finds as the server does', () => {
  // FindService.OrderOf: "best" puts a price far below its kind last, so a sleeve never stands first among laptops (docs/PLAN_0.10.md, section 6.2).
  test.each(['', 'best'])('order "%s": a price far below its kind comes last', (order) => {
    const { lines } = createMock('full').handle('GET', `/api/finds?q=laptop${order ? `&order=${order}` : ''}`).body as FindsDto
    expect(lines.length).toBeGreaterThan(1)
    expect(lines[0].title).not.toMatch(/sleeve/)
    expect(lines.at(-1)!.title).toMatch(/sleeve/)
  })

  test('cheapest first still puts it first', () => {
    const { lines } = createMock('full').handle('GET', '/api/finds?q=laptop&order=price').body as FindsDto
    expect(lines[0].title).toMatch(/sleeve/)
  })
})
