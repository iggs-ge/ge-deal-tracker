import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, test, vi } from 'vitest'
import { SCENARIOS } from '../dev/mock'
import type {
  AlertDto,
  CatalogDto,
  CategorySiteDto,
  CategoryTreeDto,
  CostProfileInputDto,
  CostProfileDto,
  DealCheckInputDto,
  DealDto,
  DiscoverDto,
  FlipInputDto,
  FocusTargetInputDto,
  FollowInputDto,
  ListingDetailDto,
  ListingSummaryDto,
  LiveCheckEstimateDto,
  LiveCheckResultDto,
  MarketGroupDetailDto,
  MarketGroupDto,
  OwnPriceInputDto,
  PagedDto,
  ProductViewDto,
  SearchDto,
  StatusDto,
} from '../src/api/types'
import { translate } from '../src/i18n/dictionary'
import { productPath } from '../src/lib/products'
import { EXTENSION_ID } from '../src/pages/SavePage'
import { renderApp } from './renderApp'

const PRIUS = productPath({ categoryCode: 'cars', filters: { make: { in: ['Toyota'] }, model: { in: ['Prius'] } } })
const TILE_PLACES = { name: 'Kinds of things' }
const flatValues = () => ['Rooms', 'Area', 'Floor', 'Floors in the building', 'Price'].map((name) => screen.getByLabelText<HTMLInputElement>(name).value)

const PAGES = [
  '/', '/?q=prius', '/?q=cola', '/?q=zzz', '/second-hand', '/second-hand?budget=25000', '/second-hand?q=prius', '/second-hand?q=iphone%2013', '/second-hand?q=zzz', '/shops', '/shops/kind/milk', '/shops/kind/clothes', '/shops/kind/medicines', '/shops/kind/nothing',
  '/shops/kind/milk?brand=Nope&offers=1', '/shops/offers', '/shops/new-year', '/shops/new-year/table', '/shops/products/1', '/shops/products/16', '/shops/products/20', '/shops/products/9999', '/shops/add', '/shops/add?product=1', '/my-list', '/settings/shops', '/categories', '/categories/vehicles', '/categories/wheels-parts', '/categories/nothing', PRIUS, '/products?c=flats', '/products?c=chairs', '/products?c=nothing',
  '/products?c=cars&f=broken', '/checks/1', '/checks/99', '/new', '/new?show=dismissed', '/new?target=1', '/check', '/check?c=flats', '/check?c=tires', '/check?tab=own&c=chairs', '/check/99', '/listings',
  '/listings?focusTargetId=1&groupId=1&page=2', '/listings?categoryCode=cars', '/listings/1', '/listings/8', '/listings/11', '/listings/17', '/listings/41', '/listings/51', '/listings/90', '/market', '/market/1', '/market/2', '/market/5', '/flips',
  '/flips?tab=costs', '/flips?tab=costs&category=real_estate', '/settings', '/settings#phone', '/settings/watch', '/settings/watch/1', '/settings/watch/2', '/settings/alerts', '/settings/sites', '/settings/data', '/save-page', '/nowhere', '/ideas/1', '/deals', '/focus/2', '/explore',
  '/sources', '/rules', '/settings/import', '/resell', '/resell?money=20', '/resell?kind=tech&evidence=otherShop', '/resell?sort=price', '/resell/when', '/settings/money', '/shops/kind/milk?brand=Alazani|Kalaki',
  // 0.12, NAV: the new places, and the old addresses that lead there.
  '/resell/purchases', '/resell/costs', '/resell/costs?category=parts', '/resell/budget', '/resell/niches', '/brief', '/dashboards', '/dashboards/prices', '/dashboards/changes', '/dashboards/kinds', '/dashboards/money', '/dashboards/data',
  '/dashboards/data?market=US', '/dashboards/data?show=needsFix', '/dashboards/data?show=toDecide', '/dashboards/usa', '/dashboards/usa?use=own&kind=phones', '/dashboards/nothing', '/settings/sites?view=health', '/settings/sites?market=US&view=health',
  // 0.12, MARKET: biggest changes and prices by kind.
  '/dashboards/changes?days=1', '/dashboards/money?days=30', '/dashboards/changes?days=30&kind=phones', '/dashboards/changes?days=90&offers=true&checkFirst=true&order=gel', '/dashboards/kinds?kinds=phones,laptops,tvs&weeks=52',
  // 0.12, EASIER: search results without words, a check filled from search words, the sources of the USA.
  '/shops/find', '/shops/find?q=zzz', '/check?q=iphone%2013', '/settings/sites?market=US',
  // 0.12, PRICES: one product's prices, and a product that is not there.
  '/dashboards/prices?product=1', '/dashboards/prices?product=1&days=all&condition=used', '/dashboards/prices?product=9999',
  // 0.13, GONE: goods that disappear.
  '/dashboards/gone', '/dashboards/gone?window=30&kind=milk', '/dashboards/gone?shop=kalaki',
  // 0.13, TRUST: how ideas did.
  '/resell/books', '/resell/books?show=year', '/resell/books/2026', '/resell/ideas-results', '/resell/ideas-results?after=90', '/resell/ideas-results?after=30&kind=niche',
  // 0.13, SELL: help me sell, a purchase without a shop price, one with a shop and used price, and a plan.
  '/resell/purchases/1/sell', '/resell/purchases/6/sell', '/resell/purchases/4/sell',
  // 0.14, USSHOW: US shops on a product page, in search, in "Same in the USA?" and on USA vs Georgia.
  '/settings#us-shops', '/dashboards/usa?source=us-shops', '/dashboards/usa?source=ebay-us', '/dashboards/usa?source=bestbuy', '/shops/find?q=maleficent', '/settings/sites/unsorted?tab=usa',
]

const consoleError = vi.spyOn(console, 'error').mockImplementation(() => {})
beforeEach(() => {
  consoleError.mockClear()
})

/** The site has a category for all furniture and none for chairs. */
const wider = (sites: CategorySiteDto[]) => Object.assign(sites[0], { health: 'ok', categoryKnown: false, widerCode: 'furniture' })

const loaded = async () => {
  await screen.findAllByRole('heading')
  await waitFor(() => expect(screen.queryByText('Loading')).toBeNull())
}

const isTitle = (x: Element) => x.getAttribute('lang') === 'ka' || x.textContent!.startsWith('Title on the site') || x.previousElementSibling?.textContent === 'Title on the site' || x.closest('table')?.textContent!.includes('Title on the site')
const SEARCH = { name: 'What do you want to buy?' }
/** What a person sees or hears in Georgian letters. Only the titles of the sites may be, where it says so. */
function georgian() {
  return [...document.querySelectorAll('body *')]
    .flatMap((x) => [
      ...[...x.childNodes].map((n) => (n.nodeType === Node.TEXT_NODE && !isTitle(x) ? n.textContent : '')),
      ...['aria-label', 'title', 'placeholder'].map((name) => x.getAttribute(name)),
      x instanceof HTMLInputElement && x.value,
    ])
    .filter((text) => /[ა-ჿ]/.test(text || ''))
}

const amountAt = (area: HTMLElement, label: string) => Number(within(area).getByText(label).closest('div')!.textContent!.replace(/\D/g, ''))

describe.each(SCENARIOS)('every screen renders: %s', (scenario) => {
  test.each(PAGES)('%s', async (path) => {
    localStorage.setItem('lang', 'ka') // saved by an earlier version
    renderApp(path, scenario)
    await loaded()
    expect(document.body.textContent).not.toMatch(/undefined|NaN|null|\{\w+[|}]/)
    expect(georgian()).toEqual([])
    // React reports wrong keys, nesting and crashes here.
    expect(consoleError.mock.calls.map((c) => String(c[0]))).toEqual([])
  })
})

/**
 * One address of PAGES for each route of App.tsx (docs/PLAN_0.12.md, section 15.1). Left out: old addresses that lead to another page (they share its
 * title), and addresses that only show "not found" or an error (/checks/:id and /check/:id have no other in PAGES).
 */
const ONE_PER_ROUTE = [
  '/', '/shops', '/shops/find', '/shops/kind/milk', '/shops/offers', '/shops/new-year', '/shops/products/1', '/shops/add', '/second-hand', '/my-list', '/new', PRIUS, '/categories', '/listings',
  '/listings/1', '/save-page', '/check', '/market', '/market/1', '/dashboards/prices', '/dashboards/changes', '/dashboards/kinds', '/dashboards/money', '/dashboards/data',
  '/dashboards/usa', '/dashboards/gone', '/resell/ideas-results', '/resell/books', '/resell/books/2026', '/resell/purchases', '/resell/purchases/6/sell', '/resell/costs', '/resell', '/resell/budget', '/brief', '/resell/when', '/resell/niches', '/settings', '/settings/shops', '/settings/watch',
  '/settings/watch/1', '/settings/alerts', '/settings/sites', '/settings/import', '/settings/money', '/settings/data', '/nowhere',
]

test('every route has a document title of its own', async () => {
  expect(ONE_PER_ROUTE.filter((x) => !PAGES.includes(x))).toEqual([])
  const titles: [string, string][] = []
  for (const path of ONE_PER_ROUTE) {
    document.title = ''
    const { unmount } = renderApp(path)
    await loaded()
    await waitFor(() => expect(document.title).not.toBe(''))
    titles.push([document.title, path])
    unmount()
  }
  // Each pair is named, so that it can get its own docTitle.
  expect(titles.filter(([title], i) => titles.findIndex((x) => x[0] === title) !== i).map(([title, path]) => `${path}: ${title}`)).toEqual([])
}, 120_000)

const pointer = (area: HTMLElement) => within(area).findAllByRole('link', { name: 'Save a page yourself' })

test('the price index says its quarter and what it covers', async () => {
  renderApp('/listings/11')
  expect(await screen.findByText(/^\+5\.9% in one year, \+1\.5% in three months \(quarter 3 of 2026\)\. This is only about new flats and houses in Tbilisi/)).toBeTruthy()
  expect(screen.getAllByRole('link', { name: /^Geostat/ })).toHaveLength(1)
})

/** The Prius of the examples, with other facts or another answer. */
const car = (change: { attributes?: object; valuation?: object }) => (url: string, answer: unknown) => {
  if (!url.endsWith('/listings/1')) return
  const { listing, buyPlan } = answer as ListingDetailDto
  Object.assign(listing.attributes, change.attributes)
  Object.assign(listing.valuation!, change.valuation)
  buyPlan.valuation = listing.valuation
  buyPlan.verdict = listing.valuation!.verdict
}
const tooFew = { verdict: 'notEnoughData', notEnoughReason: 'tooFew', comparables: 9, belowMarketPct: null, warnings: [] }

describe('save a page', () => {
  test('says how to install it, with the folder and the ID, and where it works', async () => {
    renderApp('/save-page', 'today')
    // The path holds the Windows user name: it is copied, never shown (docs/PLAN_0.12.md, section 6, finding 17).
    expect(await screen.findByRole('button', { name: 'Copy the folder path' })).toBeTruthy()
    expect(document.body.textContent).not.toContain('ge-deal-tracker\\')
    expect(screen.getByText(EXTENSION_ID)).toBeTruthy()
    expect((await screen.findAllByRole('link', { name: /^Open / })).map((a) => a.textContent!.split('(')[0].trim())).toEqual(['Open myauto.ge', 'Open mymarket.ge', 'Open myparts.ge', 'Open ss.ge', 'Open myhome.ge', 'Open autopapa.ge'])
    for (const link of screen.getAllByRole('link', { name: /^(Open|Rules of) / })) expect(link.getAttribute('href')).toMatch(/^https:/)
    expect(screen.getAllByText(/^Last saved /)).toHaveLength(1)
    expect(screen.getAllByText('You have not saved a page yet')).toHaveLength(5)
  })

  test.each(['/second-hand', '/new', '/products?c=cars', '/products?c=flats', '/settings/watch', '/settings/sites', '/settings/data'])('%s leads to it when sites are stopped', async (path) => {
    renderApp(path, 'today')
    for (const link of await pointer(await screen.findByRole('main'))) expect(link.getAttribute('href')).toBe('/save-page')
  })

  test.each(['Track new offers', 'Check now'])('the dialog "%s" leads to it when sites are stopped', async (name) => {
    const user = userEvent.setup()
    renderApp('/products?c=cars', 'today')
    await user.click((await screen.findAllByRole('button', { name }))[0])
    expect(await pointer(await screen.findByRole('dialog'))).toHaveLength(1)
  })

  test('says how to start the app again, and copies the command and the folder without showing them', async () => {
    const user = userEvent.setup()
    const writeText = vi.spyOn(navigator.clipboard, 'writeText').mockResolvedValue()
    renderApp('/save-page', 'today')
    await user.click(await screen.findByRole('button', { name: 'Copy the command' }))
    expect(writeText).toHaveBeenLastCalledWith('powershell -ExecutionPolicy Bypass -File "C:\\ge-deal-tracker\\scripts\\start.ps1"')
    expect(await screen.findByText('Command copied. Paste it into PowerShell.')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Copy the folder path' }))
    expect(writeText).toHaveBeenLastCalledWith('C:\\ge-deal-tracker\\extension')
    expect(document.body.textContent).not.toMatch(/ge-deal-tracker\\/)
    writeText.mockRestore()
  })

  test('a car without the side of the wheel: the doubt is named, and every amount has a condition', async () => {
    for (const verdict of ['checkFirst', 'skip']) {
      const { unmount } = renderApp('/listings/1', 'full', car({ valuation: { verdict, warnings: ['wheelNotSaid'], maxBuyGel: 25300, firstOfferGel: verdict === 'skip' ? null : 24000 } }))
      expect(await screen.findByText(/^We do not know on which side the wheel is. Cars with the wheel on the right cost less.$/)).toBeTruthy()
      expect(screen.getByText(verdict === 'skip' ? /^Only if the wheel is on the left: to sell it again, do not pay more than about 25,300/ : /^Only if the wheel is on the left: offer 24,000 ₾, pay at most 25,300/)).toBeTruthy()
      unmount()
    }
  })

  test('too few similar cars: says that more ordinary pages help', async () => {
    renderApp('/listings/1', 'full', car({ valuation: tooFew }))
    expect(await screen.findByText(/^Save more pages with similar ones. We need at least 12 to compare. Listings that you saved only from pages sorted or filtered by price do not count/)).toBeTruthy()
    expect((await pointer(screen.getByRole('main')))[0].getAttribute('href')).toBe('/save-page')
  })

  test('a fact that is not said is named as the reason', async () => {
    renderApp('/listings/1', 'full', car({ attributes: { customsCleared: null }, valuation: tooFew }))
    expect(await screen.findByText('The listing does not say whether customs is cleared, so we cannot compare it')).toBeTruthy()
    expect(screen.queryByText(/^Save more pages/)).toBeNull()
    cleanup()
    renderApp('/listings/1', 'full', car({ attributes: { engine: null, gearbox: null }, valuation: { warnings: ['detailNotSaid'] } }))
    expect(await screen.findByText('The listing does not say the engine, the gearbox. That decides the price.')).toBeTruthy()
  })

  test('the page of a product says it once', async () => {
    renderApp('/products?c=cars', 'full', (url, answer) => {
      if (url.endsWith('/products/view')) for (const x of (answer as ProductViewDto).others) Object.assign(x.valuation!, tooFew)
    })
    expect(await screen.findAllByText(/^Save more pages/)).toHaveLength(1)
  })

  test.each([
    [true, /^You need about [\d,]+ ₾ with costs$/, /% profit after costs$/],
    [false, /^You need about [\d,]+ ₾, with a reserve for costs$/, /^Room for costs and profit: about /],
  ])('home calls the room before costs no return: costs entered %s', async (costsSet, money, back) => {
    renderApp('/second-hand', 'full', (url, answer) => {
      if (url.includes('/discover')) for (const x of (answer as DiscoverDto).products) Object.assign(x, { costsSet, typicalReturnPct: 25, moneyNeededGel: 24475 })
    })
    expect((await screen.findAllByText(money)).length).toBeGreaterThan(0)
    expect(screen.getAllByText(back).length).toBeGreaterThan(0)
    expect(screen.queryAllByText(costsSet ? /^Room for costs/ : /profit after costs$/)).toEqual([])
  })

  test('a site that cannot be saved has no such link', async () => {
    renderApp('/settings/sites', 'full', (url, answer) => {
      if (url.endsWith('/sources')) for (const s of answer as { code: string; blockedAt: string | null }[]) s.blockedAt = s.code === 'nbg' ? '2026-12-01T00:00:00Z' : null
    })
    await screen.findByText(/^Stopped /)
    expect(within(screen.getByRole('main')).queryByRole('link', { name: 'Save a page yourself' })).toBeNull()
  })

  test('a saved listing says who saw it, the site stays stopped', async () => {
    const { unmount } = renderApp('/listings/11', 'today')
    expect(await screen.findByText('You saved it on')).toBeTruthy()
    expect(screen.queryByText('Last seen by us')).toBeNull()
    unmount()
    renderApp('/products?c=flats', 'today')
    expect(await screen.findByText(/It cannot be read at the moment\. You last saved a page from it/)).toBeTruthy()
    expect((await screen.findAllByText(/^You saved it on /)).length).toBeGreaterThan(0)
  })

  test('the latest runs name a saved page', async () => {
    renderApp('/settings/sites', 'full', (url, answer) => {
      if (url.includes('/runs')) Object.assign((answer as object[])[0], { kind: 'import', pagesFetched: 0 })
    })
    expect(await screen.findByText('A page that you saved')).toBeTruthy()
  })
})

describe('choose a product', () => {
  test.each([
    ['prius', 'empty', 'We have not read prius yet'],
    ['toyota', 'empty', 'We have not read toyota yet'],
    ['iphone 13', 'empty', 'We have not read iphone 13 yet'],
    ['prius', 'today', 'We cannot see Toyota Prius now'],
  ] as const)('"%s" (%s) ends on a page that says why and what works', async (words, scenario, why) => {
    const user = userEvent.setup()
    renderApp('/second-hand', scenario)
    await user.type(await screen.findByRole('combobox', SEARCH), words)
    const choices = await screen.findByRole('region', { name: 'Do you mean this?' })
    await user.click(within(choices).getAllByRole('link')[0])
    expect(await screen.findByText(why)).toBeTruthy()
    const check = within(screen.getByRole('main')).getByRole('link', { name: 'Check a price' })
    expect(check.getAttribute('href')).toMatch(/^\/check\?c=/)
    for (const site of screen.getAllByRole('link', { name: /^Look on / })) expect(site.getAttribute('href')).toMatch(/^https:/)
  })

  test('Enter opens the first answer', async () => {
    const user = userEvent.setup()
    renderApp('/second-hand')
    await user.type(await screen.findByRole('combobox', SEARCH), 'prius')
    await screen.findByRole('heading', { name: 'Do you mean this?' })
    await user.keyboard('{Enter}')
    expect(await screen.findByRole('heading', { level: 1, name: 'Toyota Prius' })).toBeTruthy()
    expect(await screen.findByText(/^We are fairly sure: 38 similar listings/)).toBeTruthy()
  })

  test.each(['https://home.ss.ge/ka/udzravi-qoneba/prius-99999999', 'www.myauto.ge/ka/pr/99999999'])('an unknown address leads to what works: %s', async (address) => {
    const user = userEvent.setup()
    renderApp('/second-hand')
    fireEvent.change(await screen.findByRole('combobox', SEARCH), { target: { value: address } }) // pasted
    expect(await screen.findByText('We have not stored this listing')).toBeTruthy()
    await user.type(screen.getByRole('combobox', SEARCH), '{Enter}') // does not open what a word of the address could mean
    for (const link of within(screen.getByRole('main')).getAllByRole('link', { name: 'Check a price' })) expect(link.getAttribute('href')).toBe('/check')
    expect(within(screen.getByRole('main')).getByRole('link', { name: 'Save a page yourself' }).getAttribute('href')).toBe('/save-page')
  })

  test('words that fit nothing show where to look instead', async () => {
    renderApp('/second-hand?q=zzz')
    expect(await screen.findByText(/zzz/)).toBeTruthy()
    expect(screen.getAllByRole('link', { name: /Furniture/ }).length).toBeGreaterThan(0)
  })

  test('the tile Vehicles leads to cars', async () => {
    const user = userEvent.setup()
    renderApp('/second-hand')
    await user.click(await within(await screen.findByRole('region', TILE_PLACES)).findByRole('link', { name: /^Vehicles/ }))
    await screen.findByRole('heading', { level: 1, name: 'Vehicles' })
    await user.click(within(screen.getByRole('main')).getByRole('link', { name: /^Cars/ }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Cars' })).toBeTruthy()
  })

  test('a tile goes on with the budget', async () => {
    const { unmount } = renderApp('/second-hand?budget=2000')
    const place = await within(await screen.findByRole('region', TILE_PLACES)).findByRole('link', { name: /^Vehicles/ })
    expect(place.getAttribute('href')).toBe('/categories/vehicles?budget=2000')
    unmount()
    renderApp('/categories/vehicles?budget=2000')
    const tile = await screen.findByRole('link', { name: /^Cars/ })
    expect(decodeURIComponent(tile.getAttribute('href')!)).toContain('"price":{"max":2000,"currency":"GEL"}')
  })

  test('the city goes along into kinds, tiles and products, and can be removed there', async () => {
    const user = userEvent.setup()
    const city = encodeURIComponent('ქუთაისი')
    const { unmount } = renderApp(`/?city=${city}&budget=20000&size=vehicle`)
    const place = await within(await screen.findByRole('region', TILE_PLACES)).findByRole('link', { name: /^Vehicles/ })
    const params = new URLSearchParams(place.getAttribute('href')!.split('?')[1])
    expect(Object.fromEntries(params)).toEqual({ city: 'ქუთაისი', budget: '20000', size: 'vehicle' })
    const products = await screen.findByRole('region', { name: 'Worth a look' })
    await user.click(within(products).getByRole('link', { name: 'Toyota Prius 2016' }))
    await screen.findByRole('heading', { level: 1, name: 'Toyota Prius 2016' })
    expect(await screen.findByRole('button', { name: /City: Kutaisi/ })).toBeTruthy()
    unmount()
    renderApp(`/categories/vehicles?city=${city}`)
    const cars = await screen.findByRole('link', { name: /^Cars/ })
    expect(decodeURIComponent(cars.getAttribute('href')!)).toContain('"city":{"in":["ქუთაისი"]}')
  })

  test('with one possible value the list closes after the choice, and opens again', async () => {
    const user = userEvent.setup()
    renderApp('/check')
    const what = await screen.findByRole('combobox', { name: 'What is it?' })
    await user.click(what)
    await user.click(await screen.findByRole('option', { name: /^Tires/ }))
    expect(screen.queryByRole('listbox')).toBeNull()
    await user.click(what)
    expect(screen.getByRole('listbox')).toBeTruthy()
    await user.type(what, 'chairs{Enter}')
    expect(screen.queryByRole('listbox')).toBeNull()
  })

  test('with several values the list stays open', async () => {
    const user = userEvent.setup()
    renderApp('/products?c=cars')
    await user.click(await screen.findByRole('button', { name: /^Choose more exactly/ }))
    await user.click(screen.getByRole('combobox', { name: 'Make' }))
    await user.click(screen.getByRole('option', { name: 'Toyota' }))
    expect(screen.getByRole('option', { name: 'BMW' })).toBeTruthy()
  })

  test('the budget goes to the API after typing', async () => {
    const user = userEvent.setup()
    renderApp('/second-hand')
    const deals = await screen.findByRole('region', { name: 'Good deals' })
    expect(within(deals).getAllByText(/Toyota Prius 2016/)).toHaveLength(1)
    await user.type(screen.getByLabelText('I can spend'), '2 000')
    await waitFor(() => expect(within(screen.getByRole('region', { name: 'Good deals' })).queryByText(/Toyota Prius 2016/)).toBeNull())
    expect((screen.getByLabelText('I can spend') as HTMLInputElement).value).toBe('2 000')
  })

  test('a choice can be made more exact, and the page follows', async () => {
    const user = userEvent.setup()
    renderApp('/products?c=cars')
    await user.click(await screen.findByRole('button', { name: /^Choose more exactly/ }))
    await user.type(screen.getByRole('combobox', { name: 'Make' }), 'toyota{Enter}')
    await user.click(screen.getByRole('combobox', { name: 'Model' }))
    expect(screen.queryByRole('option', { name: 'X5' })).toBeNull()
    await user.click(screen.getByRole('option', { name: 'Prius' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Toyota Prius' })).toBeTruthy()
  })
})

describe('numbers with two meanings, and limits that cannot be', () => {
  test('"140.000" is not 140: the field asks, and the home page forgets the half-typed limit', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    renderApp('/second-hand', 'full', (url) => void (url.includes('/discover') && asked.push(new URL(url, 'http://x').searchParams.get('budgetGel') ?? '')))
    const field = await screen.findByLabelText<HTMLInputElement>('I can spend')
    await user.type(field, '140.000')
    await user.tab()
    expect(screen.getByText('Write 140000 or 140,000')).toBeTruthy()
    expect(field.value).toBe('140.000')
    await new Promise((done) => setTimeout(done, 600))
    expect(asked.at(-1)).toBe('')
    expect(field.value).toBe('140.000')

    await user.clear(field)
    await user.type(field, '140,000')
    await waitFor(() => expect(asked.at(-1)).toBe('140000'))
    expect(screen.queryByText(/^Write /)).toBeNull()
    await user.clear(field)
    await user.type(field, '1500000000')
    await user.tab()
    expect(screen.getByText('At most 1,000,000,000')).toBeTruthy()
    await new Promise((done) => setTimeout(done, 600))
    expect(asked.some((x) => x.length > 10)).toBe(false)
  })

  test('a price with a point is not sent, the size of an engine has one', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp(PRIUS.replace('/products', '/check'))
    await user.type(await screen.findByLabelText('Year'), '2016')
    await user.type(screen.getByRole('combobox', { name: 'Fuel' }), 'hybrid{Enter}')
    await user.type(screen.getByLabelText('Engine'), '1.798')
    await user.type(screen.getByLabelText('They ask'), '15.000')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    expect(screen.getByText('Write 15000 or 15,000')).toBeTruthy()
    expect(changes).toEqual([])
    await user.clear(screen.getByLabelText('They ask'))
    await user.type(screen.getByLabelText('They ask'), '15 000')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0].body).toMatchObject({ price: 15_000, attributes: { engine: 1.798 } })
  })

  test('"From" above "To" is said once and not asked', async () => {
    const user = userEvent.setup()
    const asked: ProductViewDto['query'][] = []
    renderApp('/products?c=cars', 'full', (url, answer) => void (url.endsWith('/products/view') && asked.push((answer as ProductViewDto).query)))
    await user.click(await screen.findByRole('button', { name: /^Choose more exactly/ }))
    await user.type(screen.getByLabelText('Year: To'), '2015')
    await waitFor(() => expect(asked.at(-1)!.filters.year).toEqual({ max: 2015 }))
    await user.type(screen.getByLabelText('Year: From'), '2018')
    expect(screen.getAllByText('"From" is larger than "To"')).toHaveLength(1)
    await new Promise((done) => setTimeout(done, 600))
    expect(asked.some((x) => x.filters.year?.min === 2018)).toBe(false)
    expect(screen.queryByText(translate('product.reversed'))).toBeNull()
  })

  test('a floor above the building and 0 rooms', async () => {
    const user = userEvent.setup()
    renderApp('/check?c=flats')
    await user.type(await screen.findByLabelText('Rooms'), '0')
    await user.type(screen.getByLabelText('Floor'), '12')
    await user.type(screen.getByLabelText('Floors in the building'), '9')
    await user.tab()
    expect(screen.getByText('At least 1')).toBeTruthy()
    expect(screen.getByText('The floor is higher than the building')).toBeTruthy()
  })
})

describe('good deals and why', () => {
  test('an empty page says how many the words in the title hide', async () => {
    const user = userEvent.setup()
    renderApp(productPath({ categoryCode: 'flats', filters: { title: { contains: 'under 300,000' } } }), 'today')
    expect(await screen.findByText('We know no listing like this')).toBeTruthy()
    expect(screen.getByText(/^Without the words in the title there are \d+\.$/)).toBeTruthy()
    await user.click(screen.getByRole('button', { name: /^Without "Words in the title/ }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Flats' })).toBeTruthy()
    await waitFor(() => expect(screen.queryByText('We know no listing like this')).toBeNull())
  })

  test('the number in "too few" is how many count, not how many there are', async () => {
    renderApp('/market/5', 'early', (url, answer) => void (url.includes('/market/groups/') && Object.assign((answer as MarketGroupDetailDto).group, { listingCount: 14, comparables: 8, notEnoughReason: 'tooFew' })))
    expect(await screen.findByText('8 similar listings, too few to compare')).toBeTruthy()
    expect(screen.queryByText(/^14 similar/)).toBeNull()
  })

  test('a normal price that is not sure says so in the list too', async () => {
    const { unmount } = renderApp('/market', 'full', (url, answer) => void (url.includes('/market/groups') && Object.assign((answer as PagedDto<MarketGroupDto>).items.find((x) => x.latest?.medianGel)!.latest!, { confidence: 'low' })))
    const unsure = (await screen.findAllByText('Not very sure')).length
    unmount()
    renderApp('/market')
    await screen.findAllByRole('listitem')
    await screen.findAllByRole('heading', { level: 2, name: /Prius/ })
    expect(screen.queryAllByText('Not very sure').length).toBe(unsure - 1)
  })

  test('a place that a site has only inside a wider one counts that', async () => {
    renderApp('/second-hand?q=chair', 'full', (url, answer) => {
      const nodes = url.endsWith('/categories') ? (answer as CategoryTreeDto).nodes : url.includes('/search') ? (answer as SearchDto).categories : []
      for (const node of nodes) {
        if (node.code === 'chairs') wider(Object.assign(node, { listingCount: 0 }).sites)
        if (node.code === 'furniture') node.listingCount = 59
      }
    })
    const kinds = await screen.findByRole('region', { name: 'Kinds of things' })
    expect(await within(kinds).findByText('Part of Furniture, 59 listings')).toBeTruthy()
  })

  test('dollars stand next to the amounts in lari', async () => {
    renderApp('/listings/1')
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    for (const label of ['They ask', 'The most to pay', 'First offer'])
      expect(within(plan).getAllByText(label)[0].closest('div')!.textContent).toMatch(/₾.*\$[\d,]+$/)
  })

  test('no good deal: why, and since when nothing new came in', async () => {
    renderApp('/second-hand', 'today')
    const deals = await screen.findByRole('region', { name: 'Good deals' })
    expect(within(deals).getByText('No good deal right now')).toBeTruthy()
    expect(within(deals).getByText(/^No site can be read at the moment\. The newest listing we know is from /)).toBeTruthy()
    expect(within(deals).getByRole('link', { name: 'See the sites' }).getAttribute('href')).toBe('/settings/sites')
  })

  test('a budget below the cheapest listing says so', async () => {
    renderApp('/second-hand?budget=10', 'today')
    expect(await screen.findByText(/^The cheapest one we know costs .* and you can spend 10/)).toBeTruthy()
  })

  test('a budget that hides everything says so, with the costs, and can be removed', async () => {
    renderApp('/second-hand?budget=15000', 'full', (url, answer) => {
      if (!url.includes('/discover?') || !url.includes('budgetGel')) return
      Object.assign(answer as DiscoverDto, { goodDeals: [], goodDealsTotal: 0, checkFirst: [], checkFirstTotal: 0, products: [], aboveBudget: 3, lowestPriceGel: 20 })
    })
    expect(await screen.findByText(/^Nothing fits 15,000.* with costs$/)).toBeTruthy()
    expect(screen.getByText(/^3 cheap offers would cost more than 15,000.* with costs\.$/)).toBeTruthy()
    expect(screen.getByText(/^For the price and the costs together\. .* we add 10%/)).toBeTruthy()
    expect(screen.queryByText('No good deal right now')).toBeNull()
    await userEvent.click(screen.getByRole('button', { name: 'Remove the amount' }))
    await waitFor(() => expect(screen.queryByText(/^Nothing fits/)).toBeNull())
    expect(screen.getByLabelText<HTMLInputElement>('I can spend').value).toBe('')
    expect(screen.queryByText(/^For the price and the costs together/)).toBeNull()
  })

  test('a product without good deals shows its other offers', async () => {
    renderApp(productPath({ categoryCode: 'flats', filters: { rooms: { min: 3, max: 3 }, district: { in: ['ვაკე'] } } }))
    expect(await screen.findByRole('region', { name: 'Other offers' })).toBeTruthy()
    expect(screen.getByText(/^None of them is clearly cheap now/)).toBeTruthy()
    expect(screen.queryByRole('region', { name: 'Good deals' })).toBeNull()
  })

  test('kinds that differ too much have no common price, so one has to be chosen', async () => {
    renderApp('/products?c=flats')
    const kinds = await screen.findByRole('region', { name: 'Choose one of these' })
    expect(within(kinds).getAllByRole('link', { name: /^Show them/ })).toHaveLength(2)
    expect(screen.queryByText(/^We are (fairly )?sure/)).toBeNull()
  })

  test.each([
    ['notReadYet', PRIUS, 'empty', 'We have not read Toyota Prius yet'],
    ['siteStopped', PRIUS, 'today', 'We cannot see Toyota Prius now'],
    ['nothingFound', productPath({ categoryCode: 'cars', filters: { make: { in: ['BMW'] } } }), 'full', 'We know no listing like this'],
  ] as const)('the empty page names the right reason: %s', async (_, path, scenario, title) => {
    renderApp(path, scenario)
    expect(await screen.findByText(title)).toBeTruthy()
    expect(document.body.textContent).not.toMatch(/in progress|collecting now/i)
  })

  test('chairs lead to the furniture of the site that has them only there', async () => {
    const user = userEvent.setup()
    renderApp(productPath({ categoryCode: 'chairs', filters: { price: { max: 300, currency: 'GEL' } } }), 'empty', (url, answer) => {
      if (url.endsWith('/categories')) wider((answer as CategoryTreeDto).nodes.find((x) => x.code === 'chairs')!.sites)
      if (url.endsWith('/products/view') && (answer as ProductViewDto).query.categoryCode === 'chairs') {
        wider((answer as ProductViewDto).sites)
        Object.assign(answer as ProductViewDto, { emptyReason: 'noSite' })
      }
      if (url.endsWith('/live-checks/estimate')) Object.assign(answer as LiveCheckEstimateDto, { pages: 0, sites: [{ ...(answer as LiveCheckEstimateDto).sites[0], pages: 0, reason: 'categoryUnknown' }] })
    })
    expect(await screen.findByText('Look for Chairs in Furniture')).toBeTruthy()
    expect(screen.getByText(/^We know no separate category for this on mymarket.ge. There it is part of Furniture/)).toBeTruthy()
    const price = { max: 300, currency: 'GEL' }
    expect(screen.getByRole('link', { name: 'Open Furniture' }).getAttribute('href')).toBe(productPath({ categoryCode: 'furniture', filters: { price } }))
    expect(screen.getByRole('link', { name: 'Show chairs in Furniture' }).getAttribute('href')).toBe(
      productPath({ categoryCode: 'furniture', filters: { price, title: { contains: 'skam' } } }),
    )

    // The Georgian word is only in the filter. The page and the watch list call it chairs.
    const inside = renderApp(productPath({ categoryCode: 'furniture', filters: { title: { contains: 'skam' } } }), 'empty')
    expect(await screen.findByRole('heading', { level: 1, name: 'Furniture, chairs' })).toBeTruthy()
    inside.unmount()

    await user.click(screen.getByRole('button', { name: 'Check now' }))
    const check = await screen.findByRole('dialog')
    expect(await within(check).findByText('mymarket.ge: there it is part of Furniture')).toBeTruthy()
    await user.click(within(check).getByRole('link', { name: 'Open Furniture' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Furniture' })).toBeTruthy()
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  test('the two limits of a price have room for six digits: the currency stands only below them', async () => {
    renderApp('/products?c=flats')
    await userEvent.click(await screen.findByRole('button', { name: 'Choose more exactly' }))
    const field = screen.getByRole('group', { name: 'Price' })
    expect(field.textContent).not.toMatch(/[₾$]/)
    expect(within(field).getByLabelText<HTMLSelectElement>('Currency').value).toBe('GEL')
  })

  test('a city in Latin letters is the one that is stored', async () => {
    renderApp(productPath({ categoryCode: 'furniture', filters: { city: { in: ['Tbilisi'] } } }))
    await userEvent.click(await screen.findByRole('button', { name: /^Choose more exactly/ }))
    expect(screen.getByLabelText('City')).toBeTruthy()
    expect(screen.queryByText(/^We have not seen "Tbilisi"/)).toBeNull()
  })

  test('the filter for a city has only places where something is for sale', async () => {
    renderApp('/second-hand', 'full', (url, answer) => {
      if (url.endsWith('/catalog')) (answer as CatalogDto).cities = ['თბილისი']
    })
    const city = await screen.findByLabelText('City')
    await waitFor(() => expect(within(city).getAllByRole('option').map((x) => x.textContent)).toEqual(['Any', 'Tbilisi']))
  })

  test('too few similar ones give the count and no amounts', async () => {
    renderApp('/listings/1', 'early')
    expect((await screen.findAllByText('5 similar listings, too few to compare')).length).toBeGreaterThan(0)
    expect(screen.queryByText('The most to pay')).toBeNull()
    expect(screen.queryByText('First offer')).toBeNull()
  })

  test('without costs there is room for them, not a profit', async () => {
    renderApp('/listings/21')
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    expect(within(plan).getByText('Room for your costs and profit')).toBeTruthy()
    expect(within(plan).queryByText('Stays with you')).toBeNull()
    expect(within(plan).getByRole('button', { name: 'Enter costs' })).toBeTruthy()
  })

  test('the advice never goes above the asking price', async () => {
    renderApp('/listings/1')
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    const asking = within(plan).getAllByText('They ask')[0].closest('div')!.textContent!.replace(/\D/g, '')
    expect(amountAt(plan, 'The most to pay')).toBe(Number(asking))
    expect(amountAt(plan, 'First offer')).toBeLessThan(Number(asking))
  })

  test.each([
    ['a suspiciously cheap listing shows no price to pay', '/listings/8', 'Suspiciously cheap', ['The most to pay']],
    ['an expensive listing shows no first offer', '/listings/9', 'Expensive', []],
  ])('%s and no profit', async (_, path, says, missing) => {
    renderApp(path)
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    expect(within(plan).getAllByText(says, { exact: false }).length).toBeGreaterThan(0)
    // The API sent null for all of these. Similar listings further down may still show theirs.
    for (const label of [...missing, 'First offer', 'You should get about', 'Stays with you', 'Room for your costs and profit']) expect(within(plan).queryByText(label)).toBeNull()
    expect(within(plan).queryByText(/^\+/)).toBeNull()
  })

  test('a suspicious price has nothing about selling, not even a place', async () => {
    renderApp('/listings/18', 'today')
    expect((await screen.findAllByText(/^Suspiciously cheap/)).length).toBeGreaterThan(0)
    expect(screen.queryByRole('region', { name: 'Where to sell' })).toBeNull()
    expect(document.body.textContent).not.toMatch(/Put it online for|You would get about/)
  })

  test('a flat that is not proven says where others are offered, but not what it would bring', async () => {
    renderApp('/listings/11', 'today')
    const sell = await screen.findByRole('region', { name: 'Where to sell' })
    expect(within(sell).getAllByText('Usual price per m²').length).toBeGreaterThan(0)
    expect(document.body.textContent).not.toMatch(/Put it online for|You would get about|Where you get the most|Best result/)
  })

  test('a checked flat that is not proven gets no resale amounts either', async () => {
    const user = userEvent.setup()
    const { unmount } = renderApp('/check?c=flats&f=' + encodeURIComponent(JSON.stringify({ city: { in: ['თბილისი'] }, district: { in: ['ვაკე'] }, rooms: { min: 2, max: 2 }, area: { min: 68, max: 68 }, floor: { min: 5, max: 5 } })), 'today')
    await user.type(await screen.findByLabelText('Floors in the building'), '9')
    await user.type(screen.getByLabelText('They ask'), '95 000')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await screen.findByRole('region', { name: 'Is it worth it?' })
    expect(document.body.textContent).toContain('Cheap, check it first')
    expect(document.body.textContent).not.toMatch(/Put it online for|You would get about/)
    unmount()
  })

  test('a choice of flats has no resale amount next to its cheap ones', async () => {
    renderApp(productPath({ categoryCode: 'flats', filters: { rooms: { min: 2, max: 2 } } }), 'today')
    expect(await screen.findByRole('region', { name: 'Where to sell' })).toBeTruthy()
    expect(document.body.textContent).not.toContain('You would get about')
  })

  test('a good deal still says what to ask and what it brings', async () => {
    renderApp('/listings/1')
    const sell = await screen.findByRole('region', { name: 'Where to sell' })
    expect(within(sell).getByText(/^Put it online for about/)).toBeTruthy()
    expect(within(sell).getAllByText('You would get about').length).toBeGreaterThan(0)
  })

  test('every offer has a visible way to our answer', async () => {
    const user = userEvent.setup()
    renderApp('/second-hand')
    const deals = await screen.findByRole('region', { name: 'Good deals' })
    const links = within(deals).getAllByRole('link', { name: /^See why and what to check/ })
    expect(links).toHaveLength(within(deals).getAllByRole('link', { name: /^Open on / }).length)
    await user.click(links[0])
    expect(await screen.findByRole('region', { name: 'Is it worth it?' })).toBeTruthy()
  })

  test('listings that could not be compared are not called "normal"', async () => {
    renderApp('/second-hand', 'early')
    const deals = await screen.findByRole('region', { name: 'Good deals' })
    expect(deals.textContent).not.toMatch(/We compared everything/)
    expect(within(deals).getByText(/We cannot compare a listing until we know enough similar ones/)).toBeTruthy()
  })

  test('a listing without a price has no amounts at all', async () => {
    renderApp('/listings/90')
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    expect(plan.textContent).not.toContain('₾')
  })

  test('group names have their places in Latin letters', async () => {
    renderApp('/market', 'full')
    expect(await screen.findByRole('link', { name: 'Tbilisi, Vake, 2-room flat, 60-80 m²' })).toBeTruthy()
  })

  test('a failing API gives a reason and a retry', async () => {
    renderApp('/new', 'error')
    const alert = await screen.findByRole('alert')
    expect(within(alert).getByText('The database does not answer.')).toBeTruthy()
    expect(within(alert).getByRole('button', { name: 'Try again' })).toBeTruthy()
  })

  test('listing links open the site in a new tab without a referrer', async () => {
    renderApp('/listings')
    const [link] = await screen.findAllByRole('link', { name: /Open on myauto.ge/ })
    expect(link.getAttribute('target')).toBe('_blank')
    expect(link.getAttribute('rel')).toBe('noopener noreferrer')
  })
})

describe('costs where they are needed', () => {
  test('"only for this one" is chosen, and only this plan changes', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/listings/21')
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    await user.click(within(plan).getByRole('button', { name: 'Enter costs' }))
    const dialog = screen.getByRole('dialog')
    expect((await within(dialog).findByLabelText<HTMLInputElement>('Only for this one')).checked).toBe(true)
    // No amount is made up, only usual names.
    expect(within(dialog).getByLabelText<HTMLInputElement>('Delivery: Amount').value).toBe('')
    await user.type(within(dialog).getByLabelText('Delivery: Amount'), '20')
    await user.click(within(dialog).getByRole('button', { name: 'Use these costs' }))
    expect(await within(screen.getByRole('region', { name: 'Is it worth it?' })).findByText('Stays with you')).toBeTruthy()
    expect(screen.getByText('These costs are only for this one.')).toBeTruthy()
    expect(changes).toEqual([])
  })

  test('where costs change nothing there is no button for them', async () => {
    const { unmount } = renderApp('/listings/18', 'today')
    await screen.findByRole('region', { name: 'Is it worth it?' })
    expect(screen.queryByRole('button', { name: 'Enter costs' })).toBeNull()
    unmount()
    renderApp('/listings/11', 'today')
    const plan = await screen.findByRole('region', { name: 'Is it worth it?' })
    expect(within(plan).getByRole('button', { name: 'Enter costs' })).toBeTruthy()
    expect(within(plan).getByText('Costs lower the most to pay.')).toBeTruthy()
  })

  test('costs for one listing say how long they last, and go along into a purchase', async () => {
    const user = userEvent.setup()
    renderApp('/listings/21')
    await user.click(await screen.findByRole('button', { name: 'Enter costs' }))
    const dialog = screen.getByRole('dialog')
    expect(await within(dialog).findByText(/^They are gone when you leave this page/)).toBeTruthy()
    await user.type(within(dialog).getByLabelText('Delivery: Amount'), '20')
    await user.click(within(dialog).getByRole('button', { name: 'Use these costs' }))
    await screen.findByText('Stays with you')
    await user.click(screen.getByRole('button', { name: 'I bought it' }))
    const purchase = screen.getByRole('dialog')
    expect(within(purchase).getByLabelText<HTMLInputElement>('Cost').value).toBe('Delivery')
    expect(within(purchase).getByLabelText<HTMLInputElement>('Amount').value).toBe('20')
  })

  // Costs per m² are for the repair of homes, not for land, as in the advice. What selling costs is not known yet.
  test.each([
    ['flat', ['Notary 3000', 'Repair 6200']],
    ['land', ['Notary 3000']],
  ])('saved costs go along into a purchase too: %s', async (propertyType, expected) => {
    const costs = [
      { name: 'Notary', type: 'fixed', value: 3000 },
      { name: 'Repair', type: 'perM2', value: 100 },
      { name: 'Agent', type: 'percentOfSell', value: 3 },
    ]
    renderApp('/listings/11', 'full', (url, answer) => {
      if (url.endsWith('/cost-profiles')) Object.assign((answer as CostProfileDto[]).find((x) => x.category === 'real_estate')!, { costs, costsSet: true })
      if (url.endsWith('/listings/11')) (answer as ListingDetailDto).listing.attributes.propertyType = propertyType
    })
    await userEvent.click(await screen.findByRole('button', { name: 'I bought it' }))
    const dialog = await screen.findByRole('dialog')
    const amounts = within(dialog).getAllByLabelText<HTMLInputElement>('Amount')
    expect(within(dialog).getAllByLabelText<HTMLInputElement>('Cost').map((x, i) => `${x.value} ${amounts[i].value}`)).toEqual(expected)
    expect(await within(dialog).findByText(/^In lari\. 1 USD = [\d.]+ GEL/)).toBeTruthy()
  })

  test('a price that was checked is bought with the saved costs', async () => {
    const user = userEvent.setup()
    renderApp(PRIUS.replace('/products', '/check'), 'full', (url, answer) => {
      if (url.endsWith('/cost-profiles')) for (const x of answer as CostProfileDto[]) Object.assign(x, { costs: [{ name: 'Delivery', type: 'fixed', value: 25 }], costsSet: true })
    })
    await user.type(await screen.findByLabelText('Year'), '2016')
    await user.type(screen.getByRole('combobox', { name: 'Fuel' }), 'hybrid{Enter}')
    await user.type(screen.getByLabelText('They ask'), '5500')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await user.click(await screen.findByRole('button', { name: 'I bought it' }))
    expect(within(await screen.findByRole('dialog')).getByLabelText<HTMLInputElement>('Amount').value).toBe('25')
  })

  test('for all of a kind it says which, and keeps the rest of the profile', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/listings/1')
    await user.click(await screen.findByRole('button', { name: 'Change costs' }))
    const dialog = screen.getByRole('dialog')
    await user.click(await within(dialog).findByLabelText('For all cars'))
    expect(within(dialog).getByText(/^This changes the result for all of them/)).toBeTruthy()
    await user.click(within(dialog).getByRole('button', { name: 'Use these costs' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({ method: 'PUT', url: '/api/cost-profiles/cars' })
    expect(changes[0].body as CostProfileInputDto).toMatchObject({ negotiationPct: 5, minProfitGel: 1000, costs: [{ value: 300 }, { value: 500 }] })
  })

  test('saving an empty cost profile means "no costs"', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/flips?tab=costs&category=parts')
    await user.click(await screen.findByRole('button', { name: 'Save: I have no costs' }))
    await waitFor(() => expect(screen.queryByText('Costs not set')).toBeNull())
    expect(changes).toEqual([{ method: 'PUT', url: '/api/cost-profiles/parts', body: { costs: [], negotiationPct: 5, minProfitGel: null } }])
  })
})

describe('check a price', () => {
  test('a flat asks for the floors of the building, tires for the pieces', async () => {
    const { unmount } = renderApp('/check?c=flats')
    for (const name of ['Rooms', 'Area', 'Floor', 'Floors in the building']) expect(await screen.findByLabelText(name)).toBeTruthy()
    expect(screen.queryByRole('combobox', { name: 'Type' })).toBeNull()
    unmount()
    renderApp('/check?c=tires')
    expect(await screen.findByRole('group', { name: 'Pieces for this price' })).toBeTruthy()
  })

  test.each([
    ['prius', 'Cars (Vehicles)'],
    ['iphone', 'Mobile phones (Phones and tablets)'],
    ['მანქანა', 'Cars (Vehicles)'],
    ['ბინა', 'Flats (Real estate)'],
  ])('"What is it?" understands %s', async (word, kind) => {
    const user = userEvent.setup()
    renderApp('/check')
    await user.type(await screen.findByRole('combobox', { name: 'What is it?' }), word)
    await user.click(await screen.findByRole('option', { name: kind }))
    expect(await screen.findByLabelText('They ask')).toBeTruthy()
  })

  test('"What is it?" does not take a word that is no kind, and keeps it', async () => {
    const user = userEvent.setup()
    renderApp('/check')
    const field = await screen.findByRole<HTMLInputElement>('combobox', { name: 'What is it?' })
    await user.type(field, 'qwxyz{Enter}')
    expect(field.value).toBe('qwxyz')
    expect(screen.getByText('Choose a kind, for example "cars" or "flats"')).toBeTruthy()
    expect(screen.queryByText(translate('form.enterAnyway'))).toBeNull()
  })

  test('a deleted own price comes back with Undo', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?tab=own&c=chairs')
    await user.type(await screen.findByLabelText(/^Name it as a listing would/), 'office chair black')
    await user.type(screen.getByLabelText('Price'), '120')
    await user.click(screen.getByRole('button', { name: 'Add this price' }))
    await user.click(await screen.findByRole('button', { name: /^Delete.*office chair black/ }))
    await user.click(await screen.findByRole('button', { name: 'Undo' }))
    expect(await screen.findByRole('button', { name: /^Delete.*office chair black/ })).toBeTruthy()
    expect(changes.map((x) => x.method)).toEqual(['POST', 'DELETE', 'POST'])
    expect(changes[2].body).toEqual(changes[0].body)
  })

  test('what is missing stands at the field, and nothing is sent', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?c=tires')
    await user.click(await screen.findByRole('button', { name: 'Check a price' }))
    expect(screen.getAllByText('Fill this in').length).toBeGreaterThan(0)
    expect(changes).toEqual([])
  })

  test('a field that was only left is not a mistake, a wrong value in it is', async () => {
    const user = userEvent.setup()
    renderApp('/check?c=cars')
    await user.click(await screen.findByRole('combobox', { name: 'Make' }))
    await user.click(screen.getByLabelText('Year'))
    await user.click(screen.getByLabelText('They ask'))
    await user.tab()
    expect(screen.queryByText('Fill this in')).toBeNull()
    await user.type(screen.getByLabelText('Year'), 'new')
    await user.tab()
    expect(screen.getByText('Enter a whole number')).toBeTruthy()
  })

  test('from the form to the answer', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp(PRIUS.replace('/products', '/check'))
    await user.type(await screen.findByLabelText('Year'), '2016')
    await user.type(screen.getByRole('combobox', { name: 'Fuel' }), 'hybrid{Enter}')
    await user.type(screen.getByLabelText('They ask'), '5 500')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    expect(await screen.findByRole('region', { name: 'Is it worth it?' })).toBeTruthy()
    expect(changes).toHaveLength(1)
    const body = changes[0].body as DealCheckInputDto
    expect(body).toMatchObject({ categoryCode: 'cars', price: 5500, currency: 'USD', attributes: { make: 'Toyota', model: 'Prius', year: 2016, fuel: 'hybrid' } })
    expect(await screen.findByRole('region', { name: 'Where to sell' })).toBeTruthy()
    expect(screen.getByRole('region', { name: 'Before you pay' })).toBeTruthy()
  })

  test('an answer that is not sure names what the customer left empty', async () => {
    const user = userEvent.setup()
    renderApp(PRIUS.replace('/products', '/check'), 'early')
    await user.type(await screen.findByLabelText('Year'), '2016')
    await user.type(screen.getByRole('combobox', { name: 'Fuel' }), 'hybrid{Enter}')
    await user.type(screen.getByLabelText('They ask'), '5 500')
    await user.click(within(screen.getByRole('group', { name: 'Customs cleared' })).getByRole('radio', { name: 'Yes' }))
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    expect(await screen.findByText(/^The price depends on more than you entered: Engine, Gearbox. /)).toBeTruthy()
  })

  test('a pasted link of a known listing leads to it', async () => {
    const user = userEvent.setup()
    renderApp('/check')
    await user.type(await screen.findByLabelText('Link to the listing'), 'https://www.myauto.ge/mock/1')
    expect(await screen.findByRole('heading', { level: 1, name: 'Toyota Prius 2016' })).toBeTruthy()
    expect(screen.getAllByRole('link', { name: /Open on myauto\.ge/ })[0].getAttribute('href')).toBe('https://www.myauto.ge/mock/1')
  })

  test('a price somebody saw is added and called their own', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?tab=own&c=chairs')
    await user.type(await screen.findByLabelText(/^Name it as a listing would/), 'office chair black')
    await user.type(screen.getByLabelText('Price'), '120')
    await user.click(screen.getByRole('button', { name: 'Add this price' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0].url).toBe('/api/own-prices')
    expect(changes[0].body as OwnPriceInputDto[]).toMatchObject([{ categoryCode: 'chairs', title: 'office chair black', price: 120, currency: 'GEL' }])
    expect(await within(await screen.findByRole('region', { name: 'Your own prices: Chairs' })).findByText(/^Your own price, Somebody asks it/)).toBeTruthy()
  })

  test('too few similar ones: the same details are there for own prices, and five of them lead back to an answer', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?c=chairs')
    await user.type(await screen.findByLabelText(/^Name it as a listing would/), 'office chair black')
    await user.type(screen.getByLabelText('They ask'), '60')
    await user.type(screen.getByLabelText('Pieces for this price'), '2')
    await user.type(screen.getByRole('combobox', { name: 'Condition' }), 'used{Enter}')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await user.click(await screen.findByRole('link', { name: 'Add a price you saw' }))
    const price = await screen.findByLabelText('Price')
    expect((price as HTMLInputElement).value).toBe('')
    for (const amount of [200, 210, 220, 230, 240]) {
      await user.type(screen.getByLabelText('Price'), String(amount))
      await user.click(screen.getByRole('button', { name: 'Add this price' }))
      await waitFor(() => expect((screen.getByLabelText('Price') as HTMLInputElement).value).toBe(''))
    }
    expect(changes).toHaveLength(6)
    expect((changes[1].body as OwnPriceInputDto[])[0]).toMatchObject({ categoryCode: 'chairs', title: 'office chair black', price: 200, attributes: { condition: 'used', quantity: 2 } })
    // What makes it alike stands in the list.
    expect((await within(await screen.findByRole('region', { name: 'Your own prices: Chairs' })).findAllByText(/Condition: Used/)).length).toBe(5)
    await user.click(screen.getByRole('link', { name: 'Back to your check' }))
    expect(await screen.findByRole('region', { name: 'Your own prices in this comparison' })).toBeTruthy()
  })

  test('own prices of a car keep the engine of the check, but each car has its own mileage', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?c=cars&f=' + encodeURIComponent(JSON.stringify({ make: { in: ['Honda'] }, model: { in: ['Fit'] }, year: { min: 2014, max: 2014 }, fuel: { in: ['hybrid'] }, engine: { min: 1.5, max: 1.5 }, mileage: { min: 120_000, max: 120_000 } })))
    await user.type(await screen.findByLabelText('They ask'), '4 000')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await user.click(await screen.findByRole('link', { name: 'Add a price you saw' }))
    expect((await screen.findByLabelText<HTMLInputElement>('Engine')).value).toBe('1.5')
    expect(screen.getByLabelText<HTMLInputElement>('Year').value).toBe('2014')
    expect(screen.getByLabelText<HTMLInputElement>('Mileage').value).toBe('')
    await user.type(screen.getByLabelText('Mileage'), '200 000')
    await user.type(screen.getByLabelText('Price'), '3 500')
    await user.click(screen.getByRole('button', { name: 'Add this price' }))
    await waitFor(() => expect(screen.getByLabelText<HTMLInputElement>('Price').value).toBe(''))
    expect((changes[1].body as OwnPriceInputDto[])[0].attributes).toMatchObject({ engine: 1.5, mileage: 200_000 })
    expect(screen.getByLabelText<HTMLInputElement>('Engine').value).toBe('1.5')
    expect(screen.getByLabelText<HTMLInputElement>('Mileage').value).toBe('')
  })

  test('own prices of a flat: the place is copied, area and floors are asked for each one, and nothing is red after a save', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?c=flats&f=' + encodeURIComponent(JSON.stringify({ city: { in: ['თბილისი'] }, district: { in: ['საბურთალო'] }, rooms: { min: 7, max: 7 }, area: { min: 80, max: 80 }, floor: { min: 4, max: 4 } })))
    await user.type(await screen.findByLabelText('Floors in the building'), '9')
    await user.type(screen.getByLabelText('They ask'), '150 000')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await user.click(await screen.findByRole('link', { name: 'Add a price you saw' }))
    await screen.findByRole('button', { name: 'Add this price' })
    expect(flatValues()).toEqual(['7', '', '', '', ''])
    await user.type(screen.getByLabelText('Area'), '60')
    await user.type(screen.getByLabelText('Floor'), '3')
    await user.type(screen.getByLabelText('Floors in the building'), '5')
    await user.type(screen.getByLabelText('Price'), '90 000')
    await user.click(screen.getByRole('button', { name: 'Add this price' }))
    await waitFor(() => expect(flatValues()).toEqual(['7', '', '', '', '']))
    expect((changes[1].body as OwnPriceInputDto[])[0]).toMatchObject({ areaM2: 60, city: 'თბილისი', price: 90_000, attributes: { district: 'საბურთალო', rooms: 7, floor: 3, totalFloors: 5 } })
    expect(screen.queryByText('Fill this in')).toBeNull()
    expect(document.activeElement).toBe(screen.getByLabelText('Area'))
    // A message that appears on the way to "Back to your check" moves the link away from under the mouse.
    fireEvent.blur(screen.getByLabelText('Area'))
    expect(screen.queryByText('Fill this in')).toBeNull()
    // The next try without a value says what is missing.
    await user.click(screen.getByRole('button', { name: 'Add this price' }))
    expect(screen.getAllByText('Fill this in').length).toBeGreaterThan(0)
    expect(changes).toHaveLength(2)
  })

  test('changing a check keeps the details of that one item', async () => {
    const user = userEvent.setup()
    renderApp('/check?c=cars&f=' + encodeURIComponent(JSON.stringify({ make: { in: ['Honda'] }, model: { in: ['Fit'] }, year: { min: 2014, max: 2014 }, fuel: { in: ['hybrid'] }, mileage: { min: 120_000, max: 120_000 } })))
    await user.type(await screen.findByLabelText('They ask'), '4 000')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await user.click(await screen.findByRole('button', { name: 'Edit' }))
    expect((await screen.findByLabelText<HTMLInputElement>('Mileage')).value).toBe('120000')
  })

  test('a product page hands its choice to own prices', async () => {
    const user = userEvent.setup()
    renderApp(productPath({ categoryCode: 'cars', filters: { make: { in: ['Honda'] }, model: { in: ['Fit'] }, year: { min: 2014, max: 2014 } } }))
    await user.click(await screen.findByRole('link', { name: 'Add a price you saw somewhere' }))
    expect((await screen.findByLabelText<HTMLInputElement>('Year')).value).toBe('2014')
    expect(screen.queryByRole('link', { name: 'Back to your check' })).toBeNull()
  })

  test('a check that is gone does not stop anybody from adding a price', async () => {
    renderApp('/check?tab=own&c=chairs&check=999')
    expect(await screen.findByRole('button', { name: 'Add this price' })).toBeTruthy()
  })

  test('a point of the checklist is saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/listings/1')
    const list = await screen.findByRole('region', { name: 'Before you pay' })
    await user.click(within(list).getAllByRole('button', { name: /^Problem/ })[0])
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({ method: 'PUT', url: '/api/listings/1/checklist' })
  })
})

describe('check the sites now', () => {
  test('from the estimate to the watch list', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp(PRIUS)
    await user.click(await screen.findByRole('button', { name: 'Check now' }))
    const dialog = screen.getByRole('dialog')
    expect(await within(dialog).findByText(/^Up to \d+ pages/)).toBeTruthy()
    expect(changes).toEqual([])
    await user.click(within(dialog).getByRole('button', { name: 'Start the check' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Check: Toyota Prius' })).toBeTruthy()
    expect(await screen.findByText('The check is done', {}, { timeout: 20_000 })).toBeTruthy()
    expect(screen.getAllByText('Toyota Prius 2016').length).toBeGreaterThan(0)
    await user.click(screen.getByRole('button', { name: 'Save and follow' }))
    expect(await screen.findByText('It is on your watch list.')).toBeTruthy()
    expect(changes.map((c) => c.url.replace(/\d+/, 'N'))).toEqual(['/api/live-checks', '/api/live-checks/N/keep'])
  }, 30_000)

  test('a running check can be opened again from the home page and from the side', async () => {
    const { unmount } = renderApp('/second-hand', 'running')
    const mine = await screen.findByRole('region', { name: 'Your checks' })
    expect(within(mine).getByRole('link', { name: /Toyota Prius/ }).getAttribute('href')).toBe('/checks/1')
    expect(screen.getByRole('link', { name: 'Checking the sites for you now' }).getAttribute('href')).toBe('/checks/1')
    unmount()
    renderApp(PRIUS, 'running')
    expect((await screen.findByRole('link', { name: 'We are checking this now. See how far it is' })).getAttribute('href')).toBe('/checks/1')
  })

  test('a finished check stays on the page of second-hand and on its product page', async () => {
    const user = userEvent.setup()
    renderApp('/checks/1', 'running')
    await user.click(await screen.findByRole('button', { name: 'Stop the check' }))
    await screen.findByText('You stopped the check')
    await user.click(screen.getByRole('link', { name: 'All we know about it' }))
    expect((await screen.findByRole('link', { name: /^You checked this/ })).getAttribute('href')).toBe('/checks/1')
    await user.click(screen.getAllByRole('link', { name: 'Second-hand' })[0])
    const mine = await screen.findByRole('region', { name: 'Your checks' })
    expect(within(mine).getByText('You stopped the check')).toBeTruthy()
    expect(within(mine).getByText(/^We keep this result until/)).toBeTruthy()
  })

  test.each([
    ['cars', PRIUS, /tell you about good deals/],
    ['flats', '/products?c=flats', /tell you about cheap ones to check/],
  ])('"Save and follow" promises what the watch list does: %s', async (_, path, promise) => {
    const user = userEvent.setup()
    renderApp(path)
    await user.click(await screen.findByRole('button', { name: 'Check now' }))
    const dialog = screen.getByRole('dialog')
    await user.click(await within(dialog).findByLabelText('Save and follow'))
    expect(within(dialog).getByText(promise)).toBeTruthy()
  })

  test('a running check can be stopped', async () => {
    const user = userEvent.setup()
    renderApp('/checks/1', 'running')
    await user.click(await screen.findByRole('button', { name: 'Stop the check' }))
    expect(await screen.findByText('You stopped the check')).toBeTruthy()
  })

  test.each([
    ['appClosed', 'The app was closed during the check', /press "Check now" again/],
    ['readingOff', 'The app was started without reading sites', /Run scripts\\stop\.ps1 and then scripts\\start\.ps1/],
  ] as const)('a check that was given up says what happened and what to do: %s', async (problem, what, todo) => {
    renderApp('/checks/1', 'running', (url, answer) => {
      if (url.endsWith('/live-checks/1')) Object.assign(answer as LiveCheckResultDto, { matchCount: 0, groups: [], goodDeals: [], checkFirst: [], others: [], normalPrice: null, check: { ...(answer as LiveCheckResultDto).check, status: 'failed', problem, pagesRead: 0 } })
    })
    expect(await screen.findByText(what)).toBeTruthy()
    expect(screen.getByText(todo)).toBeTruthy()
    // Nothing was read, so nothing is said about what is there.
    expect(screen.queryByText(translate('live.nothingTitle'))).toBeNull()
    expect(screen.queryByText(translate('live.problemText'))).toBeNull()
    expect(screen.getByText(translate('live.notReadTitle'))).toBeTruthy()
  })

  test('each refusal of the app has its own sentence', async () => {
    const texts = new Set<string>()
    for (const code of ['readingOff', 'noSite', 'checkRunning', 'resultsGone', 'targetRunning'] as const) {
      const { unmount } = renderApp('/checks/1', 'running')
      const mocked = fetch
      vi.stubGlobal('fetch', (url: string, init: RequestInit = {}) =>
        init.method === 'POST' ? Promise.resolve(new Response(JSON.stringify({ status: 409, detail: 'Text of the server', code }), { status: 409 })) : mocked(url, init))
      await userEvent.click(await screen.findByRole('button', { name: translate('live.stop') }))
      const text = translate(`error.conflict.${code}`)
      expect(await screen.findByText(text)).toBeTruthy()
      texts.add(text)
      unmount()
    }
    expect(texts.size).toBe(5)
  })

  test('when no site can be read it says why and starts nothing', async () => {
    const user = userEvent.setup()
    renderApp(PRIUS, 'today')
    await user.click(await screen.findByRole('button', { name: 'Check now' }))
    const dialog = screen.getByRole('dialog')
    expect(await within(dialog).findByText('myauto.ge: the site stopped us')).toBeTruthy()
    expect(within(dialog).queryByRole('button', { name: 'Start the check' })).toBeNull()
  })
})

const notInterested = () => screen.queryAllByRole('button', { name: /^Not interested/ })

describe('new finds and the watch list', () => {
  test('the number in the header, its list, and 0 after it was opened', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/second-hand')
    await user.click(await screen.findByRole('link', { name: /4 new finds/ }))
    await screen.findByRole('heading', { level: 1, name: 'New finds' })
    // Two in shops, two of second-hand.
    await waitFor(() => expect(screen.getAllByText('New')).toHaveLength(4))
    expect(await screen.findByRole('link', { name: 'Nothing new' })).toBeTruthy()
    // They stay marked while the page is open.
    expect(screen.getAllByText('New')).toHaveLength(4)
    expect(changes).toHaveLength(2)
    expect(changes).toEqual(expect.arrayContaining([
      { method: 'POST', url: '/api/deals/seen', body: { listingIds: expect.arrayContaining([1, 11]) } },
      { method: 'POST', url: '/api/shops/finds/seen', body: expect.anything() },
    ]))
  })

  test('"Not interested" and undo', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/new')
    await waitFor(() => expect(notInterested().length).toBeGreaterThan(0))
    const before = notInterested().length
    await user.click(notInterested()[0])
    await waitFor(() => expect(notInterested()).toHaveLength(before - 1))
    await user.click(await screen.findByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(notInterested()).toHaveLength(before))
    expect(changes.filter((c) => c.method === 'PATCH').map((c) => c.body)).toEqual([{ status: 'dismissed' }, { status: 'seen' }])
  })

  test('watch a product with all its filters', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp(PRIUS)
    await user.click(await screen.findByRole('button', { name: /^Choose more exactly/ }))
    // The currency is chosen before the limit, and must survive.
    await user.selectOptions(screen.getByLabelText('Currency'), 'USD')
    await user.type(screen.getByLabelText('Price: To'), '10 000')
    await user.click(within(screen.getByRole('group', { name: 'Customs cleared' })).getByLabelText('Yes'))
    await user.click(screen.getByRole('button', { name: 'Track new offers' }))
    const dialog = screen.getByRole('dialog')
    expect(await within(dialog).findByText(/^myauto\.ge: \d+ looks a day/)).toBeTruthy()
    const name = within(dialog).getByLabelText('Name on your watch list')
    await user.clear(name)
    await user.type(name, 'Cheap Prius')
    await user.click(within(dialog).getByRole('button', { name: 'Track new offers' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toEqual({
      method: 'POST',
      url: '/api/follows',
      body: {
        query: { categoryCode: 'cars', filters: { make: { in: ['Toyota'] }, model: { in: ['Prius'] }, price: { currency: 'USD', max: 10_000 }, customsCleared: { is: true } } },
        name: 'Cheap Prius',
        refreshMinutes: 60,
        alerts: true,
      } satisfies FollowInputDto,
    })
    expect(await screen.findByText('Added to your watch list')).toBeTruthy()
  })

  test('watching something that no site is known to have does not promise looks', async () => {
    const user = userEvent.setup()
    renderApp('/products?c=chairs')
    await user.click(await screen.findByRole('button', { name: 'Track new offers' }))
    const dialog = screen.getByRole('dialog')
    expect(await within(dialog).findByText(/^Nothing is read for this yet/)).toBeTruthy()
    expect(within(dialog).queryByText(/looks? a day/)).toBeNull()
    await user.click(within(dialog).getByRole('button', { name: 'Track new offers' }))
    await screen.findByText('Added to your watch list')
    await user.click(await screen.findByRole('link', { name: 'You track new offers of this' }))
    await user.click(await screen.findByRole('link', { name: 'Watch list' }))
    const card = (await screen.findByRole('link', { name: 'Chairs' })).closest('li')!
    expect(within(card).getByText('mymarket.ge: we have not found this category there yet')).toBeTruthy()
    expect(within(card).queryByText(/^Looks every/)).toBeNull()
  })

  test('a market that is too large for one day says that sold listings are not noticed', async () => {
    renderApp('/settings/watch')
    await screen.findByRole('heading', { name: 'Toyota hybrids 2018-2022' })
    // myhome and ssge, mymarket, myparts; not myauto, where a listing can be asked for
    expect(screen.getAllByText(/We do not notice here when something is sold/)).toHaveLength(4)
  })

  test('a filter says which chosen site does not give the value', async () => {
    const user = userEvent.setup()
    renderApp('/settings/watch/2')
    expect(await screen.findAllByText(/^Not always given on ss\.ge/)).toHaveLength(2) // building and seller
    await user.click(screen.getByRole('checkbox', { name: /ss\.ge/ }))
    expect(screen.queryByText(/^Not always given/)).toBeNull()
  })

  test('a field error from the API stands at the field', async () => {
    const user = userEvent.setup()
    renderApp('/settings/watch/1')
    const name = await screen.findByLabelText('Name on your watch list')
    await user.clear(name)
    await user.type(name, 'bad')
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findAllByText('This name is not allowed.')
    expect(screen.getByLabelText('Name on your watch list').getAttribute('aria-invalid')).toBe('true')
  })

  test('pausing keeps everything else', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/watch')
    await user.click(await screen.findByRole('switch', { name: 'Watch Toyota hybrids 2018-2022' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    const body = changes[0].body as FocusTargetInputDto
    expect(body.active).toBe(false)
    expect(body.categoryCode).toBe('cars')
    expect(body.filters.price).toEqual({ max: 25_000, currency: 'USD' })
    expect(Object.keys(body)).not.toContain('coverage')
  })

  test('"Look now" says in words why nothing starts', async () => {
    const user = userEvent.setup()
    renderApp('/settings/watch')
    const card = (await screen.findByRole('heading', { name: 'Apple phones' })).closest('li')!
    await user.click(within(card).getByRole('button', { name: /^Look now/ }))
    expect(await screen.findByText(/Its sites are stopped or switched off\./)).toBeTruthy()
  })
})

describe('my money and settings', () => {
  test.each([
    ['/listings/90', 'Bicycles', 'mymarket.ge'],
    ['/listings/11', '2-room flat, 62 m², Vake', 'myhome.ge, Tbilisi'],
  ])('a purchase gets the English name and place of its listing: %s', async (path, name, where) => {
    renderApp(path)
    await userEvent.click(await screen.findByRole('button', { name: 'I bought it' }))
    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByLabelText<HTMLInputElement>('What it is').value).toBe(name)
    expect(within(dialog).getByLabelText<HTMLInputElement>('Where you buy it').value).toBe(where)
    expect(georgian()).toEqual([])
  })

  test('add a listing to My purchases', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/listings/1')
    await user.click(await screen.findByRole('button', { name: 'I bought it' }))
    const dialog = screen.getByRole('dialog')
    expect((within(dialog).getByLabelText('Price for one') as HTMLInputElement).value).toBe('14800')
    await user.click(within(dialog).getByRole('button', { name: 'Add purchase' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    const body = changes[0].body as FlipInputDto
    expect(body).toMatchObject({ listingId: 1, buyPriceGel: 14_800, sellPriceGel: null, soldAt: null, category: 'cars' })
  })

  test('places of purchases are written as everywhere else', async () => {
    renderApp('/flips')
    expect((await screen.findAllByText(/myauto, Kutaisi/)).length).toBeGreaterThan(0)
    expect(document.body.textContent).not.toContain('ქუთაისი')
  })

  test('a new rule sends only the members its signal needs', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/alerts')
    await user.click(await screen.findByRole('button', { name: 'New rule' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Name'), 'Private only')
    await user.selectOptions(within(dialog).getByLabelText('Condition'), 'sellerType')
    expect(within(dialog).getByText(/myparts\.ge does not say who sells/)).toBeTruthy()
    await user.click(within(dialog).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0].body).toEqual({ name: 'Private only', match: 'all', conditions: [{ signal: 'sellerType', seller: 'private' }], channel: 'telegram', enabled: true })
  })

  test('the latest messages say the answer, the price and each reason once', async () => {
    renderApp('/settings/alerts', 'full', (url, answer) => {
      if (!url.includes('/alerts?')) return
      const deal = (answer as AlertDto[]).find((x) => x.listingId === 1)!
      const reason = { ...deal.reasons[0], text: 'server text' }
      Object.assign(deal, {
        text: 'Cheap, check it first: we do not know the condition of the building\n2-room flat\nPrice: 215,012 GEL · Tbilisi\nWatch list: x',
        reasons: [{ ...reason, signal: 'goodDeal', value: null }, { ...reason, signal: 'belowMarketPct', value: 26, comparables: 38 }],
      })
    })
    expect(await screen.findByText('Cheap, check it first: we do not know the condition of the building. Price: 215,012 GEL · Tbilisi')).toBeTruthy()
    expect(screen.getByText('26% below 38 similar listings')).toBeTruthy()
  })

  test.each(['/settings/watch', '/new'])('an app that was started without reading promises no look: %s', async (path) => {
    renderApp(path, 'full', (url, answer) => {
      if (url.endsWith('/status')) (answer as StatusDto).readsSites = false
      if (url.includes('/deals?')) (answer as DealDto[]).length = 0
    })
    expect((await screen.findAllByText('Reading is switched off: the app was started without it.')).length).toBeGreaterThan(0)
    expect(screen.queryByText(/^(We look again in a few minutes|Next look)/)).toBeNull()
  })

  test('the watch list says nothing about Telegram before it knows', async () => {
    renderApp('/settings/watch', 'full', (url, answer) => void (url.endsWith('/status') && delete (answer as Partial<StatusDto>).telegramConnected))
    await screen.findAllByRole('heading', { level: 2 })
    expect(screen.queryByText('Telegram messages are on')).toBeNull()
  })

  test('"Other goods" says what it is', async () => {
    renderApp('/flips?tab=costs&category=general')
    expect(await screen.findByText(translate('common.otherGoods'))).toBeTruthy()
  })

  test('an invalid number blocks the form', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/data')
    const field = await screen.findByLabelText('Pages for prices, per watched product and day')
    await user.clear(field)
    await user.type(field, '500')
    await user.tab()
    expect(await screen.findByText('At most 200')).toBeTruthy()
    expect((field as HTMLInputElement).validationMessage).toBe('At most 200')
    expect(changes).toEqual([])
  })

  test('a stopped site continues only after the customer confirmed it', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    await user.click((await screen.findAllByRole('button', { name: /^Continue reading/ }))[0])
    const dialog = screen.getByRole('dialog')
    expect(changes).toEqual([])
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    expect(changes).toEqual([])
  })

})

const planOf = async () => screen.findByRole('region', { name: 'Is it worth it?' })
const unsure = (_: string, answer: unknown) => {
  const price = (answer as ProductViewDto).normalPrice
  if (price) price.confidence = 'low'
}
const goodsNotAlike = (_: string, answer: unknown) => {
  const view = answer as ProductViewDto
  if (!view.others) return
  const notAlike = { ...view.others[0].valuation!, verdict: 'notValued', notEnoughReason: 'notAlike', marketPriceGel: null, belowMarketPct: null, maxBuyGel: null, firstOfferGel: null, warnings: [] } as const
  view.others = view.others.slice(0, 3).map((x) => ({ ...x, valuation: { ...notAlike, warnings: [] } }))
  Object.assign(view, { goodDeals: [], checkFirst: [], goodDealsTotal: 0, checkFirstTotal: 0, normalPrice: null, groups: [], notEnoughReason: 'notAlike', listingCount: 60, pricedCount: 2, judgedCount: 0, whereToBuy: [], whereToSell: [] })
}

test('the export says what "Other goods" are', async () => {
  renderApp('/settings/data')
  await screen.findByRole('option', { name: 'Other goods' })
  await userEvent.setup().selectOptions(screen.getByLabelText('Category'), 'general')
  expect(screen.getByText('Furniture, appliances, tools, clothes and everything else')).toBeTruthy()
})

describe('what to pay, with its condition', () => {
  test('a normal price says the most to pay for selling it again', async () => {
    renderApp('/listings/5')
    const plan = await planOf()
    expect(within(plan).getByText(/^To sell it again, do not pay more than about 15,[0-9]{3} ₾\.$/)).toBeTruthy()
    expect(within(plan).queryByText('We cannot say how much to pay for it.')).toBeNull()
    expect(within(plan).queryByText('First offer')).toBeNull()
  })

  test('only an unsure price has no most to pay', async () => {
    renderApp('/listings/35') // a headlight, 12 similar ones
    expect(within(await planOf()).getByText('We cannot say how much to pay for it.')).toBeTruthy()
  })

  test('costs that are more than it brings are the reason, not the price', async () => {
    renderApp('/listings/3', 'full', (url, answer) => {
      if (!url.endsWith('/listings/3')) return
      const { buyPlan } = answer as ListingDetailDto
      buyPlan.verdict = 'skip'
      Object.assign(buyPlan.valuation!, { verdict: 'skip', maxBuyGel: null, firstOfferGel: null, netProfitGel: null, roomGel: null, expectedResaleGel: null, score: null, warnings: [] })
      buyPlan.costs = [{ name: 'Repair', amountGel: 30_000 }]
    })
    const plan = await planOf()
    expect(within(plan).getByText('Not worth it after your costs')).toBeTruthy()
    expect(within(plan).getByText('Your costs are more than you would get for it.')).toBeTruthy()
    expect(within(plan).getByText('Repair')).toBeTruthy() // and which ones
  })

  test.each([
    ['flat', /^If it is in the same condition as the others: offer .+, pay at most .+\. Take off what the repair costs\.$/],
    ['land', /^If the same may be built there: offer .+, pay at most .+\.$/],
  ])('where the condition is not known, the amount and the condition are one sentence: %s', async (propertyType, sentence) => {
    const adapt = (_: string, answer: unknown) => {
      const listings = (answer as { checkFirst?: ListingSummaryDto[] }).checkFirst ?? ((answer as ListingDetailDto).listing ? [(answer as ListingDetailDto).listing] : [])
      for (const x of listings) x.attributes.propertyType = propertyType
    }
    const { unmount } = renderApp('/listings/11', 'full', adapt)
    expect(within(await planOf()).getByText(sentence)).toBeTruthy()
    unmount()
    renderApp(productPath({ categoryCode: 'flats', filters: { rooms: { min: 2, max: 2 }, district: { in: ['ვაკე'] } } }), 'full', adapt)
    const cheap = await screen.findByRole('region', { name: 'Cheap, check them first' })
    expect(within(cheap).getAllByText(sentence).length).toBeGreaterThan(0)
  })

  test('the answer says when neighbouring sizes or years were used', async () => {
    renderApp('/listings/21')
    expect(within(await planOf()).getByText(/4 of them are a little different/)).toBeTruthy()
  })

  test('a price per m² that is not sure promises no most to pay at each offer', async () => {
    const path = productPath({ categoryCode: 'flats', filters: { rooms: { min: 2, max: 2 }, district: { in: ['ვაკე'] } } })
    const { unmount } = renderApp(path)
    expect(await screen.findByText(/^The most to pay depends on the area/)).toBeTruthy()
    unmount()
    renderApp(path, 'full', unsure)
    expect(await screen.findByText('In the middle')).toBeTruthy()
    expect(screen.queryByText(/^The most to pay depends on the area/)).toBeNull()
  })

  test('a cost per m² shows its unit and what it comes to', async () => {
    const user = userEvent.setup()
    renderApp('/listings/11')
    await user.click(await screen.findByRole('button', { name: 'Enter costs' }))
    const dialog = await screen.findByRole('dialog')
    const repair = await within(dialog).findByLabelText('Repair: Amount')
    expect(repair.parentElement!.textContent).toContain('₾/m²')
    await user.type(repair, '500')
    expect(within(dialog).getByText('500 ₾/m² = 31,000 ₾ for 62 m²')).toBeTruthy()
  })
})

describe('what the app cannot see', () => {
  test('the home page says which kinds it cannot see now, and leads to the sites', async () => {
    renderApp('/second-hand', 'today')
    const sentence = await screen.findByText(/^We cannot see new offers now for: /)
    expect(sentence.textContent).toMatch(/Cars|Vehicles/)
    expect(within(sentence).getByRole('link', { name: 'See the sites' }).getAttribute('href')).toBe('/settings/sites')
    // Directly below the kinds, not at the end of a long page.
    const deals = await screen.findByRole('region', { name: 'Good deals' })
    expect(sentence.compareDocumentPosition(deals) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  test('it names only kinds whose place on a site we know', async () => {
    renderApp('/second-hand', 'today', (url, answer) => {
      if (!url.endsWith('/categories')) return
      for (const node of (answer as CategoryTreeDto).nodes) node.sites = [{ ...node.sites[0], sourceCode: 'myauto', health: 'blocked', categoryKnown: node.code === 'cars' }]
    })
    expect((await screen.findByText(/^We cannot see new offers now for: /)).textContent).toContain('now for: Cars. Their')
  })

  test('nothing of it when the sites can be read', async () => {
    renderApp('/second-hand', 'running')
    await screen.findByRole('region', { name: 'Good deals' })
    expect(screen.queryByText(/^We cannot see new offers now for: Vehicles/)).toBeNull()
  })

  test('a kind that its sites do not let us read is not called "not read yet"', async () => {
    renderApp('/categories', 'today')
    const cars = (await screen.findByRole('link', { name: 'Cars' })).closest('li')!
    expect(within(cars).getAllByText('Its sites do not let us read them').length).toBe(1)
    expect(within(cars).queryByText('Not read yet')).toBeNull()
    expect(within(cars).queryByText('We do not see it yet')).toBeNull()
  })

  test('goods that are not alike: said once, and how many have a price', async () => {
    renderApp('/products?c=tires', 'full', goodsNotAlike)
    expect(await screen.findByText('60 listings, 2 of them with a price.')).toBeTruthy()
    expect(screen.getAllByText(/not alike enough/)).toHaveLength(1)
  })

  test.each([
    [true, 'Tell me on Telegram too'],
    [false, null],
  ])('watching offers Telegram only when it is connected: %s', async (telegramConnected, label) => {
    const user = userEvent.setup()
    const adapt = (url: string, answer: unknown) => {
      if (url.endsWith('/status')) Object.assign(answer as object, { telegramConnected })
    }
    const { unmount } = renderApp(PRIUS, 'full', adapt)
    await user.click(await screen.findByRole('button', { name: 'Track new offers' }))
    const dialog = await screen.findByRole('dialog')
    const hint = 'New finds are shown here in the app. Telegram is not connected.'
    if (label) expect(await within(dialog).findByRole('switch', { name: label })).toBeTruthy()
    else {
      expect((await within(dialog).findByText(hint)).textContent).toBeTruthy()
      expect(within(dialog).queryByRole('switch')).toBeNull()
      expect(within(dialog).getByRole('link', { name: 'Connect Telegram' }).getAttribute('href')).toBe('/settings#phone')
    }
    unmount()
    for (const path of ['/settings/watch', '/settings/watch/1']) {
      const page = renderApp(path, 'full', adapt)
      await loaded()
      await waitFor(() => expect(screen.queryAllByText(hint).length > 0).toBe(!telegramConnected))
      page.unmount()
    }
  })
})

/** An ad of a site that stopped us, not seen for more than 3 days (docs/PLAN_0.10.md, section 5.3). */
test('a stale ad says since when it was not seen and why', async () => {
  renderApp('/listings/18')
  // Whether it can be a good deal depends on a setting, so the notice promises nothing about it.
  expect(await screen.findByText(/^Not seen since .+: ss\.ge stopped us\. It may be gone\. It is not counted as seen now\.$/)).toBeTruthy()
  cleanup()
  renderApp('/listings/11')
  expect(await screen.findByText(/^\+5\.9% in one year/)).toBeTruthy()
  expect(screen.queryByText(/stopped us/)).toBeNull()
})
