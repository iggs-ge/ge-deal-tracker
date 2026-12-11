import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import { createMock } from '../dev/mock'
import type { BriefDto, DashboardTodayDto, ShopHomeDto, ShopSettings, SiteTrouble, SourceDto } from '../src/api/types'
import { today } from '../src/lib/format'
import { renderApp } from './renderApp'

// Navigation and Home (docs/PLAN_0.12.md, section 5, and the checks of 15.1).

const main = () => within(screen.getByRole('main'))
const DAY = 86_400_000
/** The side bar is the first "Main" navigation, the bar of a phone the second. */
const bars = async () => {
  await screen.findAllByRole('navigation', { name: 'Main' })
  const [side, bottom] = screen.getAllByRole('navigation', { name: 'Main' })
  return { side: within(side), bottom: within(bottom) }
}
const links = (area: ReturnType<typeof within>) => area.getAllByRole('link').map((x: HTMLElement) => [x.textContent, x.getAttribute('href')])

/**
 * The mix of 275 sites of Georgia on 8 December 2026 (GET /api/sources of the owner's app): 23 wait for their rules to be read and 3 have no robots page
 * (to decide), 13 pages changed, 12 stopped, 7 sold out, 1 without prices (need a fix). 5 of the fixes began yesterday or today.
 */
function realMix(base: SourceDto): SourceDto[] {
  const mix: [SiteTrouble | null, number][] = [['readRules', 23], ['noRobots', 3], ['pageChanged', 13], ['stopped', 12], ['soldOut', 7], ['noPrices', 1], [null, 216]]
  let fresh = 5
  return mix.flatMap(([trouble, count]) =>
    Array.from({ length: count }, (_, i): SourceDto => {
      const isFix = trouble !== null && trouble !== 'readRules' && trouble !== 'noRobots'
      const since = isFix && fresh-- > 0 ? today() : today(Date.now() - 9 * DAY)
      return {
        ...base, code: `${trouble ?? 'fine'}${i}`, name: `${trouble ?? 'fine'}${i}.example`, market: 'GE', enabled: trouble === null, needsYou: trouble, moved: [], termsUrl: null,
        blockedAt: trouble === 'stopped' ? `${since}T08:00:00Z` : null, blockedKind: trouble === 'stopped' ? 'refused' : null, troubleSince: trouble === 'stopped' || !isFix ? null : since,
      }
    }),
  )
}
const withRealMix = (url: string, answer: unknown) => {
  if (url === '/api/sources') {
    const sources = answer as SourceDto[]
    sources.splice(0, sources.length, ...realMix(sources[0]), ...sources.filter((x) => x.market !== 'GE'))
  }
  if (url === '/api/dashboards/today') Object.assign((answer as DashboardTodayDto).data, { needFix: 33, newSinceYesterday: 5, toDecide: 26 })
}

describe('the menu', () => {
  test('the side bar holds the daily places, Second-hand among them, and Settings at its foot', async () => {
    renderApp('/')
    const { side } = await bars()
    expect(links(side).slice(0, 7)).toEqual([
      ['Home', '/'],
      ['Shops', '/shops'],
      ['Second-hand', '/second-hand'],
      ['Dashboards', '/dashboards'],
      ['Resell', '/resell/budget'],
      ['My list', '/my-list'],
      ['Settings', '/settings'],
    ])
    expect(side.getByRole('link', { name: 'Home' }).getAttribute('aria-current')).toBe('page')
  })

  test('the bar of a phone has five places, without Second-hand, and Settings is a gear in the header', async () => {
    renderApp('/resell/niches')
    const { bottom } = await bars()
    expect(links(bottom)).toEqual([
      ['Home', '/'],
      ['Shops', '/shops'],
      ['Dashboards', '/dashboards'],
      ['Resell', '/resell/budget'],
      ['My list', '/my-list'],
    ])
    expect(bottom.getByRole('link', { name: 'Resell' }).getAttribute('aria-current')).toBe('page')
    const gear = within(screen.getByRole('banner')).getByRole('link', { name: 'Settings' })
    expect(gear.getAttribute('href')).toBe('/settings')
    expect(gear.className).toContain('size-11')
  })

  test('the money brief is a place of Resell', async () => {
    renderApp('/brief')
    const { side } = await bars()
    expect(side.getByRole('link', { name: 'Resell' }).getAttribute('aria-current')).toBe('page')
  })

  test.each([
    ['', '5 new problems', true],
    ['today', 'no new problems', false],
  ] as const)('the side bar has one data line (%s)', async (_, words, warns) => {
    renderApp('/', 'full', (url, answer) => {
      if (url === '/api/dashboards/today') (answer as DashboardTodayDto).data.newSinceYesterday = warns ? 5 : 0
    })
    const line = await screen.findByRole('link', { name: `Data: ${words}` })
    expect(line.getAttribute('href')).toBe('/dashboards/data')
    expect(line.querySelector('svg') !== null).toBe(warns)
  })
})

describe('old addresses lead to the new places', () => {
  test.each([
    ['/flips', 'My purchases'],
    ['/flips?tab=costs', 'Costs'],
    ['/flips?tab=costs&category=real_estate', 'Costs'],
  ])('%s opens %s', async (path, name) => {
    renderApp(path)
    expect(await screen.findByRole('heading', { level: 2, name })).toBeTruthy()
    await waitFor(() => expect(document.title).toBe(`${name} – GE Deal Tracker`))
  })

  test('/flips#flip-3 opens My purchases at that purchase, with the focus on it', async () => {
    const scrolled: string[] = []
    const scroll = Element.prototype.scrollIntoView
    Element.prototype.scrollIntoView = function (this: Element) {
      scrolled.push(this.id)
    }
    try {
      renderApp('/flips#flip-3')
      expect(await screen.findByRole('heading', { level: 2, name: 'My purchases' })).toBeTruthy()
      await waitFor(() => expect(document.activeElement?.id).toBe('flip-3'))
      expect(scrolled).toEqual(['flip-3'])
    } finally {
      Element.prototype.scrollIntoView = scroll
    }
  })

  test('the data health of 0.11 is on Dashboards, Data health, with its filter and market', async () => {
    renderApp('/settings/sites?view=health&show=errors')
    expect(await screen.findByRole('heading', { level: 2, name: 'Data health' })).toBeTruthy()
    expect(await main().findByLabelText<HTMLSelectElement>('Which sites')).toHaveProperty('value', 'errors')
  })

  test('the data health of the USA too', async () => {
    renderApp('/settings/sites?market=US&view=health')
    expect(await screen.findByRole('heading', { level: 2, name: 'Data health' })).toBeTruthy()
    expect(await main().findByLabelText<HTMLSelectElement>('Market')).toHaveProperty('value', 'US')
  })

  test('every link to a purchase goes to its new address', async () => {
    const mock = createMock('full')
    expect(JSON.stringify(mock.handle('GET', '/api/brief?period=day').body)).not.toContain('/flips')
    renderApp('/brief')
    await main().findByRole('heading', { name: /^What you hold/ })
    for (const link of main().getAllByRole('link')) expect(link.getAttribute('href')).not.toMatch(/^\/flips/)
  })
})

describe('the tab bars', () => {
  test('Resell shows four tabs and More, with one h1 and the tab as h2 and title', async () => {
    const user = userEvent.setup()
    renderApp('/resell/when')
    expect(await screen.findByRole('heading', { level: 1, name: 'Buy to resell' })).toBeTruthy()
    expect(screen.getAllByRole('heading', { level: 1 })).toHaveLength(1)
    expect(screen.getByRole('heading', { level: 2, name: 'When to buy' })).toBeTruthy()
    await waitFor(() => expect(document.title).toBe('When to buy – GE Deal Tracker'))
    const tabs = within(screen.getByRole('navigation', { name: 'Buy to resell' }))
    const more = await tabs.findByRole('button', { name: /More/ }, { timeout: 10_000 })
    expect(tabs.getAllByRole('link').map((x) => x.textContent)).toEqual(['Spend my budget', 'Ideas', 'My purchases', 'Niches'])
    await user.click(more)
    expect(screen.getByRole('link', { name: 'Money brief' }).getAttribute('href')).toBe('/brief')
  })

  test('Books is the first tab under More of Resell, and a year of the books stays under it (docs/PLAN_0.13.md, section 13)', async () => {
    const user = userEvent.setup()
    renderApp('/resell/books/2026')
    const tabs = within(await screen.findByRole('navigation', { name: 'Buy to resell' }))
    const more = await tabs.findByRole('button', { name: /More/ }, { timeout: 10_000 })
    expect(more.textContent).toMatch(/More: Books/)
    await user.click(more)
    expect(links(tabs).slice(4).map((x: (string | null)[]) => x[0])).toEqual(['Books', 'How ideas did', 'When to buy', 'From the USA', 'Costs', 'Money brief'])
    expect(tabs.getByRole('link', { name: 'Books' }).getAttribute('aria-current')).toBe('page')
  })

  test('Dashboards shows 4 of its seven views and the rest under More, each with its own address and title', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards')
    const tabs = within(await screen.findByRole('navigation', { name: 'Dashboards' }))
    expect(links(tabs)).toEqual([
      ['Product prices', '/dashboards/prices'],
      ['Biggest changes', '/dashboards/changes'],
      ['Prices by kind', '/dashboards/kinds'],
      ['My money', '/dashboards/money'],
    ])
    await user.click(tabs.getByRole('button', { name: 'More' }))
    expect(links(tabs).slice(4)).toEqual([
      ['Disappeared', '/dashboards/gone'],
      ['Data health', '/dashboards/data'],
      ['USA vs Georgia', '/dashboards/usa'],
    ])
    await user.keyboard('{Escape}')
    expect(tabs.getByRole('link', { name: 'Product prices' }).getAttribute('aria-current')).toBe('page')
    // Product prices is built (docs/PLAN_0.12.md, section 8): My list as a board, then the lists to choose another product.
    expect(await main().findByRole('heading', { name: 'My list' })).toBeTruthy()
    expect(main().getByRole('heading', { name: 'Choose a product' })).toBeTruthy()
  })

  test('every page of a tab bar has a title of its own', async () => {
    const pages = {
      '/resell/budget': 'Spend my budget',
      '/resell': 'Ideas',
      '/resell/purchases': 'My purchases',
      '/resell/niches': 'Niches',
      '/resell/ideas-results': 'How ideas did',
      '/resell/books': 'Books',
      '/resell/books/2026': 'Books 2026',
      '/resell/when': 'When to buy',
      '/resell/costs': 'Costs',
      '/brief': 'Money brief',
      '/dashboards/prices': 'Product prices',
      '/dashboards/data': 'Data health',
      '/dashboards/gone': 'Disappeared',
    }
    for (const [path, name] of Object.entries(pages)) {
      const { unmount } = renderApp(path)
      await waitFor(() => expect(document.title).toBe(`${name} – GE Deal Tracker`))
      unmount()
    }
    expect(new Set(Object.values(pages)).size).toBe(13)
  })
})

describe('Home, Today', () => {
  test('four tiles, each a link with its age, and the day in the lead', async () => {
    renderApp('/')
    expect(await screen.findByRole('heading', { level: 1, name: 'Today' })).toBeTruthy()
    expect(main().getByText(/^\w{3} \d{1,2} \w{3}\. Asking prices we saw, not sales\.$/)).toBeTruthy()
    const tiles = within(await main().findByRole('region', { name: 'At a glance' }))
    const rows = await tiles.findAllByRole('listitem')
    expect(rows).toHaveLength(4)
    const hrefs = rows.map((x) => within(x).getAllByRole('link')[0].getAttribute('href'))
    expect(hrefs).toEqual(['/dashboards/changes?days=1', '/my-list', '/dashboards/money', '/dashboards/data?show=needsFix'])
    for (const row of rows) expect(row.textContent).toMatch(/as of \d{2}:\d{2}/)
    // Down and up: an arrow and words, never colour alone.
    expect(tiles.getByText('1 down')).toBeTruthy()
    expect(tiles.getByText(/40 shop offers starting or ending, apart/)).toBeTruthy()
  })

  test('the empty texts say what is missing, and the changes not counted yet say so', async () => {
    renderApp('/', 'empty', (url, answer) => {
      if (url === '/api/dashboards/today') (answer as DashboardTodayDto).changes.asOf = null
    })
    const tiles = within(await main().findByRole('region', { name: 'At a glance' }))
    expect(await tiles.findByText('Not counted yet')).toBeTruthy()
    expect(tiles.getByText('Nothing tracked yet')).toBeTruthy()
    expect(tiles.getByText('Nothing bought yet')).toBeTruthy()
    expect(tiles.queryByText(/NaN|undefined|null/)).toBeNull()
  })

  test('changes not read for more than 2 hours say since when', async () => {
    renderApp('/', 'running')
    const tiles = within(await main().findByRole('region', { name: 'At a glance' }))
    expect(await tiles.findByText(/^Changes not read since \d{2}:\d{2}$/)).toBeTruthy()
  })

  test('Home asks one answer for its tiles, and never the data health of each site', async () => {
    const asked: string[] = []
    renderApp('/', 'full', (url, answer) => {
      asked.push(url)
      // Data today of 0.11 keeps its switch, off by default; only then does Home ask the health of each site.
      if (url === '/api/shops/settings') for (const block of (answer as ShopSettings).blocks) if (block.code === 'dataToday') block.shown = false
      if (url === '/api/shops/home') (answer as ShopHomeDto).blocks = (answer as ShopHomeDto).blocks.filter((x) => x.code !== 'dataToday')
    })
    await main().findByRole('region', { name: 'At a glance' })
    await main().findByText('Qari X12 128GB')
    expect(asked.filter((x) => x === '/api/dashboards/today').length).toBeLessThanOrEqual(1)
    expect(asked.some((x) => x.startsWith('/api/data/health'))).toBe(false)
  })

  test('with the real mix the tile says 33 sites need a fix, 5 of them new, and 26 to decide; each opens as many rows', async () => {
    const user = userEvent.setup()
    renderApp('/', 'full', withRealMix)
    const tiles = within(await main().findByRole('region', { name: 'At a glance' }))
    const sites = (await tiles.findByText('Sites that need a fix')).closest('li')!
    expect(within(sites).getByText('33')).toBeTruthy()
    expect(within(sites).getByText('5 new since yesterday')).toBeTruthy()
    const decide = within(sites).getByRole('link', { name: '26 new sites to decide' })
    await user.click(within(sites).getAllByRole('link')[0])
    expect(await main().findByText('33 of 275 sites')).toBeTruthy()
    await user.click(screen.getAllByRole('link', { name: 'Home' })[0])
    await user.click(await screen.findByRole('link', { name: '26 new sites to decide' }))
    expect(await main().findByText('26 of 275 sites')).toBeTruthy()
    expect(decide).toBeTruthy()
  })

  test('the mock counts its own sites with the rule of the server', () => {
    const mock = createMock('full')
    const sources = (mock.handle('GET', '/api/sources').body as SourceDto[]).filter((x) => x.market === 'GE')
    const data = (mock.handle('GET', '/api/dashboards/today').body as DashboardTodayDto).data
    expect(data.needFix + data.toDecide).toBe(sources.filter((x) => x.needsYou !== null).length)
  })

  test('while the blocks of 0.11 are not there, the tiles and Look at these are, and a skeleton stands for the blocks', async () => {
    renderApp('/', 'full', undefined, (url) => url === '/api/shops/home')
    const tiles = within(await main().findByRole('region', { name: 'At a glance' }))
    expect(await tiles.findAllByRole('listitem')).toHaveLength(4)
    const look = within((await main().findByRole('heading', { level: 2, name: 'Look at these' })).closest('section')!)
    expect(await look.findByText('Qari X12 128GB')).toBeTruthy()
    expect(main().getAllByRole('status').length).toBeGreaterThan(0)
    expect(main().queryByRole('heading', { level: 2, name: 'My list' })).toBeNull()
  })

  test('a very long name breaks in its row and never widens the page', async () => {
    const long = 'Samsung Galaxy S25 Ultra 1TB Titanium Silverblue Dual SIM International Version With Extra Long Model Code SM-S938BZTQEUE'.replaceAll(' ', '')
    renderApp('/', 'full', (url, answer) => {
      if (url.startsWith('/api/brief')) (answer as BriefDto).holdings[0].title = long
    })
    const look = within((await main().findByRole('heading', { level: 2, name: 'Look at these' })).closest('section')!)
    expect((await look.findByText(long)).closest('h3')!.className).toContain('break-words')
  })

  test('the blocks keep the order of the settings: the tiles first, then Look at these', async () => {
    renderApp('/')
    await main().findByRole('region', { name: 'At a glance' })
    const titles = main()
      .getAllByRole('heading', { level: 2 })
      .map((x) => x.textContent)
    expect(titles.slice(0, 3)).toEqual(['At a glance', 'Look at these', 'My list'])
  })

  test('the blocks keep the order he chose, with the tiles and Look at these anywhere among them', async () => {
    const order = ['brief', 'myList', 'glance', 'ideas', 'worthALook', 'newYear', 'endsSoon', 'secondHand', 'toSell', 'cheaper', 'dataToday']
    const byOrder = (a: { code: string }, b: { code: string }) => order.indexOf(a.code) - order.indexOf(b.code)
    renderApp('/', 'full', (url, answer) => {
      if (url === '/api/shops/settings') (answer as ShopSettings).blocks.sort(byOrder)
      if (url !== '/api/shops/home') return
      // As the server: "brief" is there as an empty block, and "ideas" carries the money of the niches as its value.
      const home = answer as ShopHomeDto
      home.blocks = home.blocks.filter((x) => x.code !== 'glance').toSorted(byOrder)
      for (const block of home.blocks) if (block.code === 'ideas') block.value = '500'
    })
    await main().findByRole('heading', { level: 2, name: 'My list' })
    const titles = main()
      .getAllByRole('heading', { level: 2 })
      .map((x) => x.textContent)
    expect(titles.slice(0, 3)).toEqual(['Look at these', 'My list', 'At a glance'])
    expect(titles[3]).toMatch(/^Ideas/)
    expect(titles.indexOf('Worth a look in shops')).toBeGreaterThan(3)
  })
})
