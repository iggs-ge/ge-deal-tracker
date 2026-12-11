import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, onTestFinished, test, vi } from 'vitest'
import { createMock } from '../dev/mock'
import { healthOf } from '../dev/mockDashboards'
import type { DashboardChangesDto, DashboardHealthDto, DashboardKindsDto, DashboardMoneyDto, FlipsDto, ShopHistoryDto, ShopPeriodDto, ShopProductDto, SourceDto } from '../src/api/types'
import { heatStep } from '../src/lib/health'
import { keepPlaces, seriesColour } from '../src/lib/colours'
import { linesOf, pointsOf } from '../src/lib/history'
import { isBigChange, lowestByDay, priceStats, type PriceLine } from '../src/lib/priceStats'
import { renderApp } from './renderApp'

/** The dashboards of 0.12 (docs/PLAN_0.12.md, sections 7 to 12, tests in 15.1). */

// The chart library is there before the first test, so no test waits for it to load.
await import('../src/components/PriceChart')
await import('../src/components/IndexChart')
await import('../src/components/charts')

afterEach(() => {
  vi.useRealTimers()
})

/** Today in Tbilisi is 8 Dec 2026, 14:00. */
const at8Dec = () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-08T10:00:00Z'))
}

const period = (price: number, firstDay: string, lastDay: string, more: Partial<ShopPeriodDto> = {}): ShopPeriodDto => ({
  price, priceFor: 'piece', firstDay, lastDay, reduced: false, shopSaysOld: null, lookDays: 1, priceFrom: false, condition: 'new', gapDays: 1, ...more,
})
const line = (key: number, name: string, ...periods: ShopPeriodDto[]): PriceLine => ({ key, name, periods })
const shop = (itemId: number, shopName: string, ...periods: ShopPeriodDto[]): ShopHistoryDto => ({ itemId, shopCode: shopName.toLowerCase(), shopName, place: 'online', periods })

/** Shop A: 3.90 ₾ from 1 to 3 Dec and again from 6 to 8 Dec, nobody looked on 4 and 5 Dec. Shop B: 3.60 ₾ from 1 to 8 Dec (15.1, case 2). */
const A = shop(11, 'Alpha', period(3.9, '2026-12-01', '2026-12-03'), period(3.9, '2026-12-06', '2026-12-08'))
const B = shop(12, 'Beta', period(3.6, '2026-12-01', '2026-12-08'))

describe('Product prices: the numbers (section 8)', () => {
  test('a period with looks more than 7 days apart is known only on its first and last day (case 3)', () => {
    const points = pointsOf(linesOf([shop(1, 'Alpha', period(100, '2026-12-01', '2026-12-20', { gapDays: 9 }))], 'piece'))
    expect(points).toHaveLength(20)
    expect(points.filter((x) => x.prices[0] !== null).map((x) => x.day)).toEqual(['2026-12-01', '2026-12-20'])
  })

  test('days nobody looked between two periods are no price, and a period from a day on starts there', () => {
    const points = pointsOf(linesOf([A, B], 'piece'), '2026-12-03')
    expect(points.map((x) => x.day)).toEqual(['2026-12-03', '2026-12-04', '2026-12-05', '2026-12-06', '2026-12-07', '2026-12-08'])
    expect(points.map((x) => x.prices[0])).toEqual([3.9, null, null, 3.9, 3.9, 3.9])
  })

  test('cheapest now, lowest and highest with their shop and day; the change since the start of the period', () => {
    at8Dec()
    const stats = priceStats(linesOf([A, B], 'piece'), '7')
    expect(stats.from).toBe('2026-12-01')
    expect([stats.now?.price, stats.now?.name]).toEqual([3.6, 'Beta'])
    expect([stats.lowest?.price, stats.lowest?.name, stats.lowest?.day]).toEqual([3.6, 'Beta', '2026-12-08'])
    expect([stats.highest?.price, stats.highest?.name, stats.highest?.day]).toEqual([3.9, 'Alpha', '2026-12-08'])
    // On 1 Dec we knew 2 shops, and B was the cheapest: no change.
    expect([stats.base, stats.start?.price, stats.start?.shops, stats.ourFirst]).toEqual(['2026-12-01', 3.6, 2, false])
    expect(stats.change).toEqual({ gel: 0, pct: 0 })
    expect(stats.lines.map((x) => [x.name, x.now.price, x.first.price, x.first.day, x.change.gel])).toEqual([
      ['Beta', 3.6, 3.6, '2026-12-01', 0],
      ['Alpha', 3.9, 3.9, '2026-12-01', 0],
    ])
  })

  test('a drop: in lari and percent, from the cheapest of the first day to the cheapest now', () => {
    at8Dec()
    const stats = priceStats([line(1, 'Alpha', period(150, '2026-11-20', '2026-12-02'), period(138, '2026-12-03', '2026-12-08')), line(2, 'Beta', period(160, '2026-11-25', '2026-12-08'))], '7')
    expect(stats.change!.gel).toBe(-12)
    expect(stats.change!.pct).toBeCloseTo(-8, 5)
    expect([stats.lowest?.price, stats.highest?.price, stats.highest?.name]).toEqual([138, 160, 'Beta'])
  })

  test('a period that starts before our first price counts from that price, and names the day the period is full', () => {
    at8Dec()
    const stats = priceStats([line(1, 'Alpha', period(100, '2026-12-04', '2026-12-05'), period(90, '2026-12-06', '2026-12-08'))], '30')
    expect([stats.ourFirst, stats.base, stats.fullFrom]).toEqual([true, '2026-12-04', '2027-01-03'])
    expect(stats.change).toEqual({ gel: -10, pct: -10 })
  })

  test('with prices of one day only there is no change', () => {
    at8Dec()
    const stats = priceStats([line(1, 'Alpha', period(100, '2026-12-08', '2026-12-08')), line(2, 'Beta', period(120, '2026-12-08', '2026-12-08'))], '30')
    expect([stats.oneDay, stats.change, stats.now?.price]).toEqual(['2026-12-08', null, 100])
    // One old day only: there is no price now.
    const old = priceStats([line(1, 'Alpha', period(100, '2026-11-27', '2026-11-27'))], '30')
    expect([old.oneDay, old.now]).toEqual(['2026-11-27', null])
  })

  test('one look 4 days ago, still current: no change', () => {
    at8Dec()
    const stats = priceStats([line(1, 'Alpha', period(100, '2026-12-04', '2026-12-04')), line(2, 'Beta', period(120, '2026-12-04', '2026-12-04'))], '30')
    expect([stats.oneDay, stats.change, stats.now?.price]).toEqual(['2026-12-04', null, 100])
  })

  test('a change of more than 40% either way is big: check it first', () => {
    at8Dec()
    const stats = priceStats([line(1, 'Alpha', period(100, '2026-12-01', '2026-12-03'), period(50, '2026-12-04', '2026-12-08'))], '7')
    expect(stats.change).toEqual({ gel: -50, pct: -50 })
    expect([isBigChange(stats.change!.pct), isBigChange(stats.lines[0].change.pct)]).toEqual([true, true])
    expect([isBigChange(40), isBigChange(-40), isBigChange(41), isBigChange(-41)]).toEqual([false, false, true, true])
  })

  test('a price older than 7 days is not "now", but is still in the lowest and the table', () => {
    at8Dec()
    const stats = priceStats([line(1, 'Alpha', period(80, '2026-11-20', '2026-11-28')), line(2, 'Beta', period(100, '2026-11-20', '2026-12-08'))], '30')
    expect([stats.now?.name, stats.lowest?.name]).toEqual(['Beta', 'Alpha'])
    expect(stats.lines.map((x) => [x.name, x.current])).toEqual([
      ['Beta', true],
      ['Alpha', false],
    ])
  })

  test('My list as a board: the lowest price we knew each day, with its shop, a gap where nobody looked, and empty days up to today', () => {
    const days = lowestByDay(linesOf([A, shop(12, 'Beta', period(3.6, '2026-12-01', '2026-12-02'))], 'piece'), '2026-11-01', '2026-12-10')
    expect(days.map((x) => [x.day, x.low?.price ?? null, x.low?.name ?? null])).toEqual([
      ['2026-12-01', 3.6, 'Beta'],
      ['2026-12-02', 3.6, 'Beta'],
      ['2026-12-03', 3.9, 'Alpha'],
      ['2026-12-04', null, null],
      ['2026-12-05', null, null],
      ['2026-12-06', 3.9, 'Alpha'],
      ['2026-12-07', 3.9, 'Alpha'],
      ['2026-12-08', 3.9, 'Alpha'],
      ['2026-12-09', null, null],
      ['2026-12-10', null, null],
    ])
  })

  test('with all prices older than 7 days, the chart still runs to today: the last point is today, with no price', () => {
    const lines = linesOf([shop(1, 'Alpha', period(449, '2026-11-10', '2026-11-30'))], 'piece')
    const points = pointsOf(lines, '2026-11-09', '2026-12-09')
    expect([points.at(-1)!.day, points.at(-1)!.prices[0]]).toEqual(['2026-12-09', null])
    expect(points.filter((x) => x.prices[0] !== null).at(-1)!.day).toBe('2026-11-30')
    const days = lowestByDay(lines, '2026-11-09', '2026-12-09')
    expect([days.at(-1)!.day, days.at(-1)!.low]).toEqual(['2026-12-09', null])
  })

  test('fixed colours: hiding B leaves A and C in their colours (case 4)', () => {
    const shown = keepPlaces([], [1, 2, 3])
    const before = [1, 3].map((x) => seriesColour(x, shown))
    const after = keepPlaces(shown, [1, 3])
    expect([1, 3].map((x) => seriesColour(x, after))).toEqual(before)
  })
})

const main = () => within(screen.getByRole('main'))
/** The product page and the dashboard of product 1, with its history made by the test. */
const withHistory = (history: ShopHistoryDto[]) => (url: string, answer: unknown) => {
  if (url.startsWith('/api/shops/products/1')) Object.assign(answer as ShopProductDto, { history })
}
/** The words of a tile, with plain spaces. */
const tile = (label: string) => ({ textContent: main().getByText(label, { selector: 'span' }).parentElement!.textContent!.replace(/\s+/gu, ' ') })
const rowOf = (table: HTMLElement, name: string) => within(table).getAllByRole('row').find((x) => x.querySelector('td')?.textContent === name)!

describe('Product prices: the screens (section 8, cases 2, 5 and 6)', () => {
  test('tiles, a chart with a break where nobody looked, and a table whose every price has its age', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([A, B]))
    expect(await main().findByRole('heading', { name: 'Product prices', level: 2 })).toBeTruthy()
    await main().findByText('Cheapest now', { selector: 'span' })
    expect(tile('Cheapest now').textContent).toMatch(/3\.60 ₾.*Beta.*seen today/)
    expect(tile('Lowest').textContent).toMatch(/3\.60 ₾.*Beta.*seen on 8 Dec/)
    expect(tile('Highest').textContent).toMatch(/3\.90 ₾.*Alpha.*seen on 8 Dec/)
    expect(tile('Change of the cheapest').textContent).toMatch(/No change.*since 1 Dec.*cheapest on 1 Dec of the 2 shops we knew that day/)

    // B is the cheapest, so it has the first colour; A the second. A's line breaks over 4 and 5 Dec.
    const card = main().getByRole('figure', { name: 'Price per shop' })
    const lineOf = (colour: string) => waitFor(() => { const curve = card.querySelector(`path.recharts-line-curve[stroke="${colour}"]`); if (!curve) throw new Error(`no line in ${colour} yet`); return curve })
    expect((await lineOf('var(--color-series2)')).getAttribute('d')!.match(/M/g)).toHaveLength(2)
    expect((await lineOf('var(--color-series)')).getAttribute('d')!.match(/M/g)).toHaveLength(1)

    const table = within(card).getAllByRole('table')[0]
    expect(within(rowOf(table, 'Alpha')).getAllByRole('cell').map((x) => x.textContent!.replace(/\s+/gu, ' '))).toEqual(['Alpha', '3.90 ₾seen today', '3.90 ₾seen on 1 Dec', 'No change', '3.90 ₾seen on 8 Dec', '3.90 ₾seen on 8 Dec'])
    // Every price in the table carries its age.
    for (const row of within(table).getAllByRole('row').slice(1))
      for (const cell of within(row).getAllByRole('cell').filter((x) => /₾/.test(x.textContent!))) expect(cell.textContent).toMatch(/₾seen /)
    // The labels at the line ends say the same as the table.
    const ends = [...card.querySelectorAll('[data-end-label]')].map((x) => [x.getAttribute('data-end-label'), x.querySelector('tspan')!.textContent!.replace(/\s+/gu, ' ')])
    expect(ends.toSorted()).toEqual([
      ['Alpha', '3.90 ₾'],
      ['Beta', '3.60 ₾'],
    ])
  })

  test('a period that starts before our first price says from which day it counts, and never "in 30 days"', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1', 'full', withHistory([shop(11, 'Alpha', period(100, '2026-12-04', '2026-12-05'), period(90, '2026-12-06', '2026-12-08'))]))
    await main().findByText('Change of the cheapest', { selector: 'span' })
    const change = tile('Change of the cheapest').textContent
    // The arrow says the direction; the amount has no sign of its own, as in the board's change ("▼ 10 ₾ (−10%)").
    expect(change).toMatch(/▼\s*10 ₾/)
    expect(change).not.toContain('−10 ₾')
    expect(main().getByText('down 10 lari')).toBeTruthy()
    expect(change).toContain('−10% since 4 Dec, our first price; 30 days from 3 Jan')
    expect(main().queryByText(/in 30 days/)).toBeNull()
  })

  test('with prices of today only: no change, and no promise of tomorrow, as sites are read every few days', async () => {
    at8Dec()
    renderApp('/shops/products/1', 'full', withHistory([shop(11, 'Alpha', period(100, '2026-12-08', '2026-12-08')), shop(12, 'Beta', period(120, '2026-12-08', '2026-12-08'))]))
    expect(await main().findByText(/^We saw prices on 8 Dec only.*after the next look\./)).toBeTruthy()
    expect(main().queryByText(/Too early to say: from/)).toBeNull()
    expect(tile('Change of the cheapest').textContent).not.toMatch(/₾/)
  })

  test('a big change (100 to 50 ₾) says "Check it first" on the tile and in the table', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([shop(11, 'Alpha', period(100, '2026-12-01', '2026-12-03'), period(50, '2026-12-04', '2026-12-08'))]))
    await main().findByText('Change of the cheapest', { selector: 'span' })
    expect(tile('Change of the cheapest').textContent).toMatch(/−50%.*Check it first/)
    const card = main().getByRole('figure', { name: 'Price per shop' })
    expect(within(rowOf(within(card).getAllByRole('table')[0], 'Alpha')).getAllByRole('cell')[3].textContent).toContain('Check it first')
  })

  test('a small change carries no "Check it first"', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([shop(11, 'Alpha', period(100, '2026-12-01', '2026-12-03'), period(90, '2026-12-04', '2026-12-08'))]))
    await main().findByText('Change of the cheapest', { selector: 'span' })
    expect(main().queryByText('Check it first')).toBeNull()
  })

  test('one look on an earlier day that is still current: it names that day, and never a day that has passed as the day it can say more', async () => {
    at8Dec()
    renderApp('/shops/products/1', 'full', withHistory([shop(11, 'Alpha', period(100, '2026-12-04', '2026-12-04')), shop(12, 'Beta', period(120, '2026-12-04', '2026-12-04'))]))
    expect(await main().findByText(/^We saw prices on 4 Dec only/)).toBeTruthy()
    expect(main().queryByText(/Too early to say: from/)).toBeNull()
    expect(tile('Change of the cheapest').textContent).not.toMatch(/₾/)
  })

  test('nothing recorded yet', async () => {
    renderApp('/dashboards/prices?product=1', 'full', withHistory([]))
    expect(await main().findByText('Nothing recorded yet.')).toBeTruthy()
  })

  test('no price in a 7-day period says so and asks for a longer one; no tiles and no chart', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([shop(11, 'Alpha', period(100, '2026-11-20', '2026-11-25'))]))
    expect(await main().findByText('No price seen in this period. Choose a longer one.')).toBeTruthy()
    expect(main().queryByText('Cheapest now', { selector: 'span' })).toBeNull()
    expect(main().queryByRole('figure', { name: 'Price per shop' })).toBeNull()
  })

  test('a long shop name: the label at the line end is cut with "…", the legend and the table keep it whole', async () => {
    at8Dec()
    const long = 'A shop with a very long name that goes on and on, Tbilisi 01'
    expect(long).toHaveLength(60)
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([shop(11, long, period(3.9, '2026-12-01', '2026-12-08')), B]))
    const card = await main().findByRole('figure', { name: 'Price per shop' })
    const label = await waitFor(() => {
      const x = card.querySelector(`[data-end-label="${long}"] tspan:last-child`)
      if (!x) throw new Error('no end label yet')
      return x
    })
    expect(label.textContent!.trim()).toBe('A shop with a v…')
    expect(within(within(card).getByRole('list', { name: 'Legend' })).getByText(long)).toBeTruthy()
    expect(rowOf(within(card).getAllByRole('table')[0], long)).toBeTruthy()
  })

  test('the table has every price we saw, with what the shop says, as the price history of 0.11 had', async () => {
    at8Dec()
    renderApp('/shops/products/1', 'full', withHistory([shop(11, 'Alpha', period(4.5, '2026-12-01', '2026-12-03'), period(3.9, '2026-12-06', '2026-12-08', { shopSaysOld: 4.5 })), shop(12, 'Beta', period(3.6, '2026-12-01', '2026-12-08', { reduced: true }))]))
    const card = await main().findByRole('figure', { name: 'Price per shop' })
    const every = within(card).getByRole('table', { name: 'Every price we saw' })
    const rows = within(every).getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell').map((c) => c.textContent!.replace(/\s+/gu, ' ')))
    expect(rows).toEqual([
      ['6 December to 8 December', 'Alpha', '3.90 ₾', 'it was 4.50 ₾'],
      ['1 December to 8 December', 'Beta', '3.60 ₾', 'reduced'],
      ['1 December to 3 December', 'Alpha', '4.50 ₾', '–'],
    ])
  })

  test('the table says the same as the tooltip of the last day', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([A, B]))
    const card = await main().findByRole('figure', { name: 'Price per shop' })
    const wrapper = await waitFor(() => {
      const x = card.querySelector('.recharts-wrapper')
      if (!x) throw new Error('no chart yet')
      return x as HTMLElement
    })
    // The pointer at the right end of the plot (640 px wide in the tests, 168 px kept for the labels at the line ends): the last day, 8 Dec.
    fireEvent.mouseMove(wrapper, { clientX: 470, clientY: 100 })
    const tip = await waitFor(() => {
      const x = card.querySelector('.recharts-tooltip-wrapper')
      if (!x?.textContent?.includes('8 December')) throw new Error('no tooltip of 8 December yet')
      return x.textContent!.replace(/\s+/gu, ' ')
    })
    const table = within(card).getAllByRole('table')[0]
    for (const name of ['Alpha', 'Beta']) {
      const now = within(rowOf(table, name)).getAllByRole('cell')[1].textContent!.replace(/\s+/gu, ' ').match(/[\d.,]+ ₾/u)![0]
      expect(tip).toContain(`${now}${name}`)
    }
  })

  test('the price axis writes all its values the same way: "3.00 ₾", never "3 ₾" beside "3.20 ₾"', async () => {
    at8Dec()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([shop(11, 'Alpha', period(3.1, '2026-12-01', '2026-12-08')), shop(12, 'Beta', period(3.9, '2026-12-01', '2026-12-08'))]))
    const card = await main().findByRole('figure', { name: 'Price per shop' })
    const ticks = await waitFor(() => {
      const x = [...card.querySelectorAll('.recharts-yAxis-tick-labels .recharts-cartesian-axis-tick-value')].map((t) => t.textContent!.replace(/\s+/gu, ' '))
      if (x.length === 0) throw new Error('no axis yet')
      return x
    })
    expect(ticks).toContain('3.00 ₾')
    for (const x of ticks) expect(x).toMatch(/^\d+\.\d\d ₾$/u)
  })

  test('when the cheapest now is a price to check first, the tile shows the cheapest we trust and names the other', async () => {
    at8Dec()
    renderApp('/shops/products/1?days=7', 'full', (url, answer) => {
      if (!url.startsWith('/api/shops/products/1')) return
      const product = answer as ShopProductDto
      const base = product.prices[0]
      const doubtful = { ...base, itemId: 12, shopName: 'Beta', price: 3.6, verdict: 'checkFirst' as const, current: true, seenOn: '2026-12-08' }
      const trusted = { ...base, itemId: 11, shopName: 'Alpha', price: 3.9, verdict: 'normal' as const, current: true, seenOn: '2026-12-08' }
      Object.assign(product, { history: [A, B], prices: [doubtful, trusted], cheapest: trusted })
    })
    await main().findByText('Cheapest we trust', { selector: 'span' })
    expect(tile('Cheapest we trust').textContent).toMatch(/3.90 ₾.*Alpha.*Beta asks 3.60 ₾: check it first/)
    expect(main().queryByText('Cheapest now', { selector: 'span' })).toBeNull()
  })

  test('the tiles say that they count all shops when the chart shows fewer', async () => {
    at8Dec()
    const user = userEvent.setup()
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([A, B]))
    await main().findByText('Cheapest now', { selector: 'span' })
    expect(main().queryByText(/^These numbers count all/)).toBeNull()
    await user.click(main().getByText('Shops', { selector: 'summary span' }))
    await user.click(main().getByRole('checkbox', { name: /^Beta/ }))
    expect(await main().findByText('These numbers count all 2 shops, also those not on the chart.')).toBeTruthy()
  })

  test('the list of shops closes with Escape, the focus back on its button, and with a click outside', async () => {
    const user = userEvent.setup()
    renderApp('/shops/products/1')
    await main().findByRole('heading', { name: 'Price over time' })
    const summary = main().getByText('Shops', { selector: 'summary span' }).closest('summary')!
    const details = summary.closest('details')!
    await user.click(summary)
    expect(details.open).toBe(true)
    await user.tab()
    expect(details.contains(document.activeElement)).toBe(true)
    await user.keyboard('{Escape}')
    expect(details.open).toBe(false)
    expect(document.activeElement).toBe(summary)
    await user.click(summary)
    expect(details.open).toBe(true)
    await user.click(main().getByRole('heading', { name: 'Price over time' }))
    expect(details.open).toBe(false)
  })

  test('on a phone the table is open at first, and each shop is a small card', async () => {
    at8Dec()
    vi.stubGlobal('matchMedia', (query: string) => ({ matches: query.includes('max-width'), addEventListener: () => {}, removeEventListener: () => {} }))
    renderApp('/dashboards/prices?product=1&days=7', 'full', withHistory([A, B]))
    const card = await main().findByRole('figure', { name: 'Price per shop' })
    expect(within(card).getByText('Show as table').closest('details')!.open).toBe(true)
    // Stacked: each cell carries the name of its column, shown before it on a phone.
    expect(within(rowOf(within(card).getAllByRole('table')[0], 'Alpha')).getAllByRole('cell')[1].getAttribute('data-label')).toBe('Now')
    // The cards flow with the page on a phone: no small box that scrolls inside it.
    for (const table of within(card).getAllByRole('table')) expect(table.closest('[role="region"]')!.parentElement!.className).toContain('max-sm:max-h-none')
  })

  test('on the product page "Price over time" comes before "Where", and hiding a shop keeps the colours of the others', async () => {
    const user = userEvent.setup()
    renderApp('/shops/products/1')
    const over = await main().findByRole('heading', { name: 'Price over time' })
    expect(over.compareDocumentPosition(main().getByRole('heading', { name: 'Where' })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    const legend = async () => (await main().findByRole('list', { name: 'Legend' })).querySelectorAll('li')
    const colours = async () => Object.fromEntries([...(await legend())].map((x) => [x.textContent, x.querySelector('span')!.getAttribute('style')]))
    const before = await colours()
    expect(Object.keys(before)).toHaveLength(3)
    await user.click(main().getByText('Shops', { selector: 'summary span' }))
    const [hidden, ...kept] = Object.keys(before)
    await user.click(main().getByRole('checkbox', { name: new RegExp(`^${hidden}`) }))
    const after = await colours()
    expect(Object.keys(after).toSorted()).toEqual(kept.toSorted())
    for (const name of kept) expect(after[name]).toBe(before[name])
  })
})

describe('Product prices: the dashboard without a product (section 8.1)', () => {
  test('My list as a board: one card per tracked product, each a link to its prices; then the lists to choose from', async () => {
    localStorage.setItem('recent:products', JSON.stringify([1]))
    renderApp('/dashboards/prices')
    const board = await main().findByRole('heading', { name: 'My list' })
    const cards = await within(board.closest('section')!).findAllByRole('article')
    expect(cards.length).toBeGreaterThan(0)
    expect(cards.length).toBeLessThanOrEqual(12)
    for (const card of cards) expect(within(card).getByRole('link').getAttribute('href')).toMatch(/^\/dashboards\/prices\?product=\d+$/)
    const choose = main().getByRole('heading', { name: 'Choose a product' }).closest('section')!
    expect(await within(choose).findByText('Opened lately')).toBeTruthy()
    expect((await within(choose).findAllByRole('link')).some((x) => x.getAttribute('href') === '/dashboards/prices?product=1')).toBe(true)
    // Any other product by its name: in the row of choices at the top, before the board, not under the lists.
    const field = main().getByRole('combobox', { name: 'Product' })
    expect(within(choose).queryByRole('combobox', { name: 'Product' })).toBeNull()
    expect(field.compareDocumentPosition(board) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    // Each card with a price says its lowest and highest in the period.
    expect(cards.some((card) => /^low [\d,.]+\s₾ · high [\d,.]+\s₾$/u.test(within(card).queryByText(/^low /u)?.textContent ?? ''))).toBe(true)
  })

  test('13 tracked products: 12 cards and a pager; a card that cannot load says so; a card without a price now gives the day of its last price', async () => {
    at8Dec()
    renderApp('/dashboards/prices', 'full', (url, answer) => {
      if (url === '/api/shops/targets') {
        const all = answer as { id: number; productId: number | null }[]
        const first = all.find((x) => x.productId !== null)!
        all.splice(0, all.length, ...Array.from({ length: 13 }, (_, i) => ({ ...first, id: 100 + i, productId: i === 0 ? 1 : 1000 + i })))
      }
      if (url === '/api/shops/products/1') Object.assign(answer as ShopProductDto, { history: [shop(11, 'Alpha', period(80, '2026-11-20', '2026-11-30'))] })
    })
    // Products 1001 to 1012 answer as product 2; 1002 is not found.
    const inner = globalThis.fetch
    vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => {
      if (url === '/api/shops/products/1002') return new Response(JSON.stringify({ title: 'Not found' }), { status: 404 })
      return inner(/^\/api\/shops\/products\/10\d\d$/u.test(url) ? '/api/shops/products/2' : url, init)
    })
    const board = (await main().findByRole('heading', { name: 'My list' })).closest('section')!
    await waitFor(() => expect(within(board).getAllByRole('article')).toHaveLength(11))
    const broken = await within(board).findByText('Could not load this product.')
    expect(within(broken.closest('li')!).getByRole('link', { name: 'Open the product' }).getAttribute('href')).toBe('/shops/products/1002')
    expect(within(board).getByRole('navigation', { name: 'Pages' })).toBeTruthy()
    expect(within(board).getByText('Page 1 of 2')).toBeTruthy()
    const card = within(board).getAllByRole('article')[0]
    expect(within(card).getByText('No price now')).toBeTruthy()
    expect(card.textContent).toMatch(/seen on 30 Nov.*old price, counts for nothing/)
  })

  test('with nothing tracked the board says what to do', async () => {
    renderApp('/dashboards/prices', 'empty')
    expect(await main().findByText('Nothing tracked yet')).toBeTruthy()
    expect(main().getByRole('link', { name: 'Find a product' }).getAttribute('href')).toBe('/shops')
  })
})

/** Biggest changes: the answer the view gets, from the same mock; a switch; the table of all changes and its rows. */
const answerOf = (query: string) => createMock('full').handle('GET', `/api/dashboards/changes?${query}`).body as DashboardChangesDto
const switchOf = (name: RegExp) => main().getByRole('switch', { name })
const table = async () => within((await main().findByRole('heading', { name: 'All changes' })).closest('section')!).getByRole('table')
const rows = async () => within(await table()).getAllByRole('row').slice(1)

describe('Biggest changes (section 9.1, cases 5 to 8 and 13)', () => {
  test('every price of the table has its age, and every row says between which days it changed (case 5)', async () => {
    renderApp('/dashboards/changes?days=90&offers=true&checkFirst=true')
    const all = await rows()
    expect(all).toHaveLength(20)
    for (const row of all) {
      const [, , was, now, , when] = within(row).getAllByRole('cell').map((x) => x.textContent!)
      expect(was).toMatch(/₾last seen \d{1,2} \w{3}$/u)
      expect(now).toMatch(/₾seen /u)
      expect(when).toMatch(/^changed between \d{1,2} \w{3} and \d{1,2} \w{3}/u)
    }
    expect(main().getByRole('navigation', { name: 'Pages' })).toBeTruthy()
  })

  test('the tiles count what the choices show; the bars say the same as their table (cases 6 and 8)', async () => {
    const data = answerOf('days=7')
    renderApp('/dashboards/changes')
    await main().findByRole('heading', { name: 'All changes' })
    expect(tile('Changes').textContent).toBe(`Changes ${data.totals.changes} and ${data.totals.offers} shop offers starting or ending, not counted`)
    expect(tile('Drops').textContent).toBe(`Drops ▼ ${data.totals.down}`)
    expect(tile('Rises').textContent).toBe(`Rises ▲ ${data.totals.up}`)
    expect(main().queryByText(/^The tiles and the chart count drops and rises/u)).toBeNull()
    const card = main().getByRole('figure', { name: 'Largest drops and rises (up to 10 each)' })
    const bars = within(card).getAllByRole('link')
    expect(bars).toHaveLength(data.drops.length + data.rises.length)
    const labels = bars.map((x) => x.querySelector('.tabular-nums')!.textContent!.replace(/^[▼▲]\s/u, ''))
    const twin = within(within(card).getByRole('table')).getAllByRole('row').slice(1).map((x) => within(x).getAllByRole('cell')[2].textContent)
    expect(labels).toEqual(twin)
    expect(labels[0]).toMatch(/^−\d+% · −[\d,.]+\s₾$/u)
    for (const bar of bars) expect(bar.getAttribute('href')).toMatch(/^\/dashboards\/prices\?product=\d+$/u)
  })

  test('with Drops chosen the list has only drops, and the page says the tiles and the chart count both ways', async () => {
    const data = answerOf('days=7&direction=down')
    renderApp('/dashboards/changes?direction=down')
    await main().findByRole('heading', { name: 'All changes' })
    expect(await rows()).toHaveLength(data.rows.length)
    for (const row of data.rows) expect(row.changeGel).toBeLessThan(0)
    expect(tile('Rises').textContent).toBe(`Rises ▲ ${data.totals.up}`)
    expect(main().getByText('The tiles and the chart count drops and rises. The list below shows only drops.')).toBeTruthy()
  })

  test('two items of one product in one shop that changed on the same day are two rows, each with its own key', async () => {
    const errors = vi.spyOn(console, 'error').mockImplementation(() => {})
    renderApp('/dashboards/changes', 'full', (url, answer) => {
      if (!url.startsWith('/api/dashboards/changes?')) return
      const data = answer as DashboardChangesDto
      data.rows.push({ ...data.rows[0], itemId: data.rows[0].itemId + 100_000 })
      data.drops.push({ ...data.drops[0], itemId: data.drops[0].itemId + 100_000 })
    })
    await main().findByRole('heading', { name: 'All changes' })
    expect(errors.mock.calls.flat().join(' ')).not.toMatch(/same key/u)
    errors.mockRestore()
  })

  test('changes to check first and shop offers are hidden until switched on, with their counts and tags (case 8)', async () => {
    const plain = answerOf('days=90')
    const all = answerOf('days=90&checkFirst=true&offers=true')
    expect(plain.totals.checkFirst).toBeGreaterThan(0)
    renderApp('/dashboards/changes?days=90')
    await main().findByRole('heading', { name: 'All changes' })
    expect(switchOf(/^Also changes to check first/).getAttribute('aria-checked')).toBe('false')
    expect(switchOf(/^Also changes to check first/).getAttribute('aria-label')).toBe(`Also changes to check first (${plain.totals.checkFirst})`)
    expect(switchOf(/^Also shop offers/).getAttribute('aria-label')).toBe(`Also shop offers starting or ending (${plain.totals.offers})`)
    expect(within(await table()).queryByText('Check it first')).toBeNull()
    expect(within(await table()).queryByText('Shop offer')).toBeNull()

    await userEvent.click(switchOf(/^Also changes to check first/))
    await userEvent.click(switchOf(/^Also shop offers/))
    await waitFor(() => expect(tile('Changes').textContent).toBe(`Changes ${all.totals.changes}`))
    await waitFor(async () => expect(within(await table()).getAllByText('Check it first').length).toBeGreaterThan(0))
    // In 1 day most changes start or end a shop offer: they carry their tag.
    await userEvent.click(main().getByRole('radio', { name: '1 day' }))
    await waitFor(async () => expect((await table()).textContent).toContain("Offer ended: back to the shop's old price"))
    await userEvent.click(main().getByRole('radio', { name: 'Drops' }))
    await waitFor(async () => expect((await table()).textContent).toContain('Shop offer'))
  })

  test('with a short history it says from which day the period is full; with nothing counted yet it says so (case 7)', async () => {
    at8Dec()
    renderApp('/dashboards/changes?days=30', 'early')
    expect(await main().findByText(/^Too early to say: from 3 Jan\. Only 5 days of history so far \(since 4 Dec\)\./u)).toBeTruthy()
    expect(main().getByText('Not counted yet')).toBeTruthy()
  })

  test('with nothing changed: "No change read", not an alert (case 7)', async () => {
    renderApp('/dashboards/changes', 'empty')
    expect(await main().findByText('No change read')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
    expect(main().getByText(/^as of \d{2}:\d{2}$/u)).toBeTruthy()
  })

  test('only shop offers changed: the empty view says how to see them', async () => {
    renderApp('/dashboards/changes?days=1', 'today')
    expect(await main().findByText('No change read')).toBeTruthy()
    expect(main().getByText(/turn on "Also shop offers starting or ending"/u)).toBeTruthy()
    expect(switchOf(/^Also shop offers/).getAttribute('aria-label')).toBe('Also shop offers starting or ending (12)')
  })

  test('changes 3 hours old show the warn notice with its time; 30 minutes old, only "as of" (case 8)', async () => {
    renderApp('/dashboards/changes', 'running')
    expect(await main().findByText(/^Changes not read since \d{2}:\d{2}$/u)).toBeTruthy()
  })

  test('fresh changes say as of when, and no warning', async () => {
    renderApp('/dashboards/changes')
    expect(await main().findByText(/^as of \d{2}:\d{2}$/u)).toBeTruthy()
    expect(main().queryByText(/^Changes not read since/u)).toBeNull()
  })

  test('the Home tile counts the rows of its link: changes of 1 day, shop offers apart', async () => {
    const day = answerOf('days=1')
    renderApp('/dashboards/changes?days=1')
    await main().findByRole('heading', { name: 'All changes' })
    expect(await rows()).toHaveLength(day.totals.changes)
    expect(day.totals.down).toBe(1)
    expect(day.totals.up).toBe(3)
    expect(day.totals.offers).toBe(40)
  })

  test('the kind choice lists the kinds with their counts, and a kind keeps only its rows', async () => {
    renderApp('/dashboards/changes?days=30&kind=phones')
    await main().findByRole('heading', { name: 'All changes' })
    const select = main().getByRole('combobox', { name: 'Kind' }) as HTMLSelectElement
    expect(select.value).toBe('phones')
    expect(select.options[0].textContent).toBe('All kinds')
    expect(select.selectedOptions[0].textContent).toMatch(/^Mobile phones \(\d+\)$/u)
    for (const row of await rows()) expect(row.textContent).toContain('Mobile phones')
  })

  test('a kind with only shop offers and no price change is no choice: it would open an empty view', async () => {
    renderApp('/dashboards/changes?days=1')
    await main().findByRole('heading', { name: 'All changes' })
    const kinds = createMock('full').handle('GET', '/api/dashboards/changes/kinds?days=1').body as { changes: number; offers: number }[]
    expect(kinds.some((x) => x.changes === 0 && x.offers > 0)).toBe(true)
    const select = main().getByRole('combobox', { name: 'Kind' }) as HTMLSelectElement
    await waitFor(() => expect(select.options.length).toBe(1 + kinds.filter((x) => x.changes > 0).length))
    for (const option of [...select.options].slice(1)) expect(option.textContent).not.toMatch(/\(0\)$/u)
  })

  test('keyboard: every bar can be focused, and what focus says is its tooltip (case 13)', async () => {
    renderApp('/dashboards/changes')
    const card = await main().findByRole('figure', { name: 'Largest drops and rises (up to 10 each)' })
    const bars = within(card).getAllByRole('link')
    for (const bar of bars) {
      const tip = document.getElementById(bar.getAttribute('aria-describedby')!)!
      expect(tip.getAttribute('role')).toBe('tooltip')
      // Outside the link, so a screen reader hears it once, as the description, and not again in the name.
      expect(bar.contains(tip)).toBe(false)
      expect(tip.textContent).toMatch(/^[\d,.]+\s₾ on \d{1,2} \w{3}, [\d,.]+\s₾ from \d{1,2} \w{3}changed between \d{1,2} \w{3} and \d{1,2} \w{3}seen /u)
    }
    bars[0].focus()
    expect(document.activeElement).toBe(bars[0])
    // From the filters on, the bars come before "Show as table".
    const order = [...screen.getByRole('main').querySelectorAll('a, button, input, select, summary')].filter((x) => x === bars.at(-1) || x.textContent === 'Show as table')
    expect(order[0]).toBe(bars.at(-1))
  })
})

describe('Prices by kind (section 9.2, case 9)', () => {
  test('before the first link: too early with its day, and the changes by kind', async () => {
    at8Dec()
    renderApp('/dashboards/kinds', 'early')
    expect(await main().findByText('Too early to say: from 21 Dec.')).toBeTruthy()
    expect(main().getByRole('heading', { name: 'Changes by kind' })).toBeTruthy()
    expect(main().queryByRole('figure')).toBeNull()
  })

  test('a week with too few prices has no point, breaks the line, and says so in the table', async () => {
    const data = createMock('full').handle('GET', '/api/dashboards/kinds?kinds=phones&weeks=26').body as DashboardKindsDto
    const gaps = data.kinds[0].weeks.filter((x) => x.gap === 'tooFew')
    expect(gaps).toHaveLength(1)
    renderApp('/dashboards/kinds?weeks=26')
    const card = await main().findByRole('figure', { name: 'Index of asking prices by week' })
    const curve = await waitFor(() => {
      const path = card.querySelector('path.recharts-line-curve')
      if (!path) throw new Error('no line yet')
      return path
    })
    expect(curve.getAttribute('d')!.match(/M/gu)).toHaveLength(2)
    // The shaded week is explained under the chart, also where the week is too narrow for its own label.
    expect(within(card).getByText('Too few prices: no index that week')).toBeTruthy()
    const twin = within(card).getAllByRole('table')[0]
    const gapRow = within(twin).getAllByRole('row').find((x) => x.textContent!.includes('Too few prices to say'))!
    expect(gapRow).toBeTruthy()
    // The week after the gap is a new base of 100.
    const next = gapRow.nextElementSibling!
    expect(within(next as HTMLElement).getAllByRole('cell')[1].textContent).toBe('new base: 100')
    expect(tile('Products compared last week').textContent).toMatch(/^Products compared last week \d+ in \d shops$/u)
  })

  test('up to 3 kinds: small charts on one scale; a kind can be added from the list and removed', async () => {
    renderApp('/dashboards/kinds?kinds=phones,laptops')
    const card = await main().findByRole('figure', { name: 'Index of asking prices by week' })
    expect(within(card).getByRole('heading', { name: 'Mobile phones' })).toBeTruthy()
    expect(within(card).getByRole('heading', { name: 'Laptops' })).toBeTruthy()
    // A list with search: the real list has hundreds of kinds.
    const add = await main().findByRole('combobox', { name: 'Add a kind' })
    await userEvent.click(add)
    const few = await screen.findByRole('group', { name: 'Too few prices' })
    expect(within(few).getByRole('option', { name: /^Tires/u })).toBeTruthy()
    await userEvent.type(add, 'perf')
    await userEvent.click(await screen.findByRole('option', { name: /^Perf/u }))
    expect(await main().findByText('Up to 3 kinds at once.')).toBeTruthy()
    await userEvent.click(main().getByRole('button', { name: 'Remove Laptops' }))
    await waitFor(() => expect(main().queryByRole('button', { name: 'Remove Laptops' })).toBeNull())
  })

  test('under the chart, all kinds of the last week sorted by their change, the cheaper first; a row adds its kind to the chart', async () => {
    renderApp('/dashboards/kinds')
    const allKinds = within(await main().findByRole('table', { name: /^All kinds, week of \d+ \w+$/u }))
    const list = createMock('full').handle('GET', '/api/dashboards/kinds/list').body as { code: string; name: string; changePct: number | null }[]
    const expected = list.filter((x) => x.changePct !== null).toSorted((a, b) => a.changePct! - b.changePct! || a.name.localeCompare(b.name))
    expect(expected.length).toBeGreaterThan(1)
    expect(allKinds.getAllByRole('row').slice(1).map((x) => x.querySelector('td, th')!.textContent)).toEqual(expected.map((x) => x.name))
    const other = expected.find((x) => x.code !== 'phones')!
    await userEvent.click(allKinds.getByRole('button', { name: `Add ${other.name} to the chart` }))
    expect(await main().findByRole('button', { name: `Remove ${other.name}` })).toBeTruthy()
  })

  test('a kind with too few prices in every week says so in words, not with an empty chart', async () => {
    const data = createMock('full').handle('GET', '/api/dashboards/kinds?kinds=tvs&weeks=26').body as DashboardKindsDto
    const last = data.kinds[0].weeks.at(-1)!
    expect(data.kinds[0].weeks.every((x) => x.gap === 'tooFew')).toBe(true)
    renderApp('/dashboards/kinds?kinds=phones,tvs&weeks=26')
    const card = await main().findByRole('figure', { name: 'Index of asking prices by week' })
    const tvs = within(card).getByRole('heading', { name: 'TVs' }).parentElement!
    expect(within(tvs).getByText(`Too few prices to say in any of these weeks (${last.products} products in ${last.shops} shops last week)`)).toBeTruthy()
    expect(tvs.querySelector('.recharts-line')).toBeNull()
    expect(within(tvs).queryByText('Too few prices: no index that week')).toBeNull()
    // The products compared each week stay under it.
    expect(within(tvs).getByText('Products compared each week')).toBeTruthy()
  })

  test('a chosen kind with no week written says so, not with an empty chart', async () => {
    renderApp('/dashboards/kinds?kinds=phones,tires&weeks=26')
    const card = await main().findByRole('figure', { name: 'Index of asking prices by week' })
    const tires = within(card).getByRole('heading', { name: /^Tires/u }).parentElement!
    expect(within(tires).getByText('No week written for this kind yet.')).toBeTruthy()
    expect(tires.querySelector('.recharts-line')).toBeNull()
  })
})

/** Phones were not written for the last week: they had no prices. The newest week written for any kind is `newest`. */
const phonesWithoutLastWeek = (newest: (last: string) => string) => (url: string, answer: unknown) => {
  if (!url.startsWith('/api/dashboards/kinds?')) return
  const data = answer as DashboardKindsDto
  data.kinds[0].weeks.pop()
  data.lastWrittenWeek = newest(data.lastFullWeek)
}

describe('Prices by kind: the late notice (section 9.2)', () => {
  test('a chosen kind with no prices last week does not say the week is late when other kinds were written', async () => {
    at8Dec()
    renderApp('/dashboards/kinds', 'full', phonesWithoutLastWeek((last) => last))
    await main().findByRole('figure', { name: 'Index of asking prices by week' })
    expect(main().queryByText(/is not written yet$/u)).toBeNull()
  })

  test('when no kind has the last week, it says the week is late', async () => {
    at8Dec()
    renderApp('/dashboards/kinds', 'full', phonesWithoutLastWeek((last) => new Date(Date.parse(last) - 7 * 86_400_000).toISOString().slice(0, 10)))
    expect(await main().findByText(/^The index of the week of \d{1,2} \w{3} is not written yet$/u)).toBeTruthy()
  })
})

describe('Product prices: the biggest drops this week (section 8.1, from 9.1)', () => {
  test('the list to choose from has the drops of Biggest changes in 7 days, each with its change', async () => {
    const drops = createMock('full').handle('GET', '/api/dashboards/changes?days=7&direction=down').body as DashboardChangesDto
    renderApp('/dashboards/prices')
    const list = (await main().findByText('Biggest drops this week')).parentElement!
    const links = await within(list).findAllByRole('link')
    expect(links.length).toBe(new Set(drops.drops.map((x) => x.productId)).size)
    expect(links[0].getAttribute('href')).toBe(`/dashboards/prices?product=${drops.drops[0].productId}`)
    expect(links[0].textContent).toMatch(/▼/u)
  })
})

/** A: 2 pieces for 358 ₾ with costs, one sold at 273 ₾; tied up 179 ₾ of the 2,000 ₾ given; a plan of 500 ₾ (as MoneyBoardTests on the server). */
const board = (more: Partial<DashboardMoneyDto> = {}): DashboardMoneyDto => ({
  days: null, from: null, given: 2000, tiedUp: 179, open: 1, piecesHeld: 1, inPlans: 500, plans: 1, restOfChoice: 1821, result: 94, piecesSold: 1, costsSet: true,
  waiting: 104, noHopedPrice: 1, soldFor: 273, piecesBought: 2, boughtFor: 338, points: [{ day: '2026-12-07', result: 94, total: 94 }],
  holdings: [
    { flipId: 1, name: 'Kettle', tiedUpLeft: 179, piecesLeft: 1, boughtAt: '2026-11-18', sellBy: '2026-12-05', daysLeft: -3, daysHeld: 20, belowBreakEven: true, direction: 'tooEarly', judgeOn: '2026-12-18', from: 170, to: 170 },
    { flipId: 2, name: 'Lamp', tiedUpLeft: 100, piecesLeft: 1, boughtAt: '2026-12-01', sellBy: null, daysLeft: null, daysHeld: 7, belowBreakEven: false, direction: 'falling', judgeOn: null, from: 120, to: 100 },
  ],
  at: '2026-12-08T10:00:00Z',
  ...more,
})
const withMoney = (answer: DashboardMoneyDto) => (url: string, body: unknown) => {
  if (url.includes('/dashboards/money')) Object.assign(body as DashboardMoneyDto, answer)
}

describe('My money (section 10, case 10)', () => {
  test('with nothing bought it says what to do, with links to Spend my budget and My purchases, not an error', async () => {
    renderApp('/dashboards/money', 'empty')
    expect(await main().findByText('Nothing bought yet')).toBeTruthy()
    expect(main().getByRole('link', { name: 'Spend my budget' }).getAttribute('href')).toBe('/resell/budget')
    expect(main().getByRole('link', { name: 'My purchases' }).getAttribute('href')).toBe('/resell/purchases')
    expect(main().queryByRole('alert')).toBeNull()
  })

  test('the bar has 2 parts that add up to the budget choice; plans are a line of their own', async () => {
    renderApp('/dashboards/money', 'full', withMoney(board()))
    await main().findByText('500 ₾ planned, not bought (1 plan).')
    // The amounts keep their sign with a no-break space.
    const bar = main().getByRole('group', { name: /^Budget choice of 2,000\s₾/ })
    const parts = within(bar).getAllByLabelText(/₾, /)
    expect(parts.map((x) => x.getAttribute('aria-label')!.replace(/\s/g, ' '))).toEqual(['Tied up in goods: 179 ₾, 9.0%', 'Rest of your budget choice: 1,821 ₾, 91.0%'])
    expect(parts.map((x) => Number(x.style.flexGrow)).reduce((a, b) => a + b)).toBe(2000)
    expect(main().getByText('500 ₾ planned, not bought (1 plan).')).toBeTruthy()
    expect(main().getByText(/A choice, not cash\./)).toBeTruthy()
    expect(main().getByText(/Your number, not a forecast\./)).toBeTruthy()
    expect(main().getByText(/1 piece has no hoped price, not counted\./)).toBeTruthy()
    expect(main().getByText(/After the costs you set\./, { selector: 'span' })).toBeTruthy()
    // Its table has the same numbers.
    const split = main().getByRole('table', { name: /^Your budget choice: 2,000\s₾$/, hidden: true })
    expect(within(split).getByText('1,821 ₾')).toBeTruthy()
  })

  test('more tied up than the choice: no bar, and the words say by how much', async () => {
    renderApp('/dashboards/money', 'full', withMoney(board({ tiedUp: 2300, restOfChoice: -300 })))
    expect((await main().findAllByText('300 ₾ more than your budget choice')).length).toBeGreaterThan(0)
    expect(main().queryByRole('group', { name: /^Budget choice of/ })).toBeNull()
    // No tile shows the gap as a loss: it is a choice, not cash, and it is said in words under the tiles.
    expect(main().queryByText('−300 ₾')).toBeNull()
    expect(main().queryByText('Rest of your budget choice', { selector: 'span' })).toBeNull()
  })

  test('a tile says what was bought and sold in pieces and lari; the rest of the budget choice is a line under the tiles', async () => {
    renderApp('/dashboards/money', 'full', withMoney(board()))
    await main().findByText('Sold', { selector: 'span' })
    expect(tile('Sold').textContent).toMatch(/^Sold 273 ₾ 1 piece. Bought 2 pieces for 338 ₾.$/u)
    expect(main().getByText('1,821 ₾ of the 2,000 ₾ you gave Spend my budget is not tied up. A choice, not cash.')).toBeTruthy()
  })

  test('before costs when none are set, and no value when no hoped price is set', async () => {
    renderApp('/dashboards/money', 'full', withMoney(board({ costsSet: false, waiting: null, noHopedPrice: 2 })))
    expect(await main().findByText('No hoped price set')).toBeTruthy()
    expect(main().getByText(/2 pieces have no hoped price, not counted\./)).toBeTruthy()
    expect(main().getAllByText(/Before costs: you have not set them\./).length).toBeGreaterThan(0)
    expect(main().getByRole('link', { name: 'Set your costs' }).getAttribute('href')).toBe('/resell/costs')
  })

  test('holdings: days left, past the day, below the break-even and the direction, each with words', async () => {
    at8Dec()
    renderApp('/dashboards/money', 'full', withMoney(board()))
    const list = await main().findByRole('heading', { name: 'What you hold' })
    const held = within(list.closest('section')!).getAllByRole('listitem').filter((x) => x.querySelector('a'))
    expect(held.map((x) => x.querySelector('a')!.getAttribute('href'))).toEqual(['/resell/purchases#flip-1', '/resell/purchases#flip-2'])
    expect(within(held[0]).getByText('Past your day (5 Dec) by 3 days')).toBeTruthy()
    expect(within(held[0]).getByText('Past your day')).toBeTruthy()
    expect(within(held[0]).getByText('Shops now below your break-even')).toBeTruthy()
    expect(within(held[0]).getByText('Shop price: too early to say, judge on 18 Dec')).toBeTruthy()
    expect(within(held[1]).getByText('No sell-by day')).toBeTruthy()
    expect(within(held[1]).getByText(/^Shop price falling: 120\s₾ → 100\s₾ in 14 days$/)).toBeTruthy()
  })

  test('a holding with no shop price to follow (a second-hand car) shows no direction, not "too early to say"', async () => {
    const car = { flipId: 3, name: 'Toyota Prius 2015', tiedUpLeft: 9000, piecesLeft: 1, boughtAt: '2026-11-18', sellBy: null, daysLeft: null, daysHeld: 20,
      belowBreakEven: false, direction: 'tooEarly' as const, judgeOn: null, from: null, to: null }
    renderApp('/dashboards/money', 'full', withMoney(board({ holdings: [car] })))
    const row = (await main().findByRole('link', { name: 'Toyota Prius 2015' })).closest('li')!
    expect(within(row).queryByText(/too early to say/i)).toBeNull()
    expect(within(row).queryByText(/Shop price/)).toBeNull()
  })

  test('a very long holding name breaks anywhere instead of running out of its row', async () => {
    const name = 'X'.repeat(200)
    renderApp('/dashboards/money', 'full', withMoney(board({ holdings: [{ ...board().holdings[0], name }] })))
    const link = await main().findByRole('link', { name })
    expect(link.className).toContain('[overflow-wrap:anywhere]')
    expect(link.className).toContain('min-w-0')
  })

  test('the result line: its table rows are the points, newest first', async () => {
    const points = [
      { day: '2026-11-20', result: -30, total: -30 },
      { day: '2026-12-01', result: 50, total: 20 },
      { day: '2026-12-07', result: -45, total: -25 },
    ]
    renderApp('/dashboards/money', 'full', withMoney(board({ points, result: -25, piecesSold: 3 })))
    const lineTable = await main().findByRole('table', { name: 'Result of sales over time', hidden: true })
    const values = within(lineTable).getAllByRole('row', { hidden: true }).slice(1).map((x) => [...x.querySelectorAll('th, td')].map((c) => c.textContent!.replace(/\s/g, ' ')))
    expect(values).toEqual([['7 Dec 2026', '−25 ₾'], ['1 Dec 2026', '+20 ₾'], ['20 Nov 2026', '−30 ₾']])
  })

  test('one day of sales: one sentence with the day, no chart', async () => {
    at8Dec()
    renderApp('/dashboards/money', 'full', withMoney(board()))
    expect(await main().findByText(/^One day of sales so far: \+94\s₾ on 7 Dec\.$/)).toBeTruthy()
    expect(main().queryByRole('table', { name: 'Result of sales over time', hidden: true })).toBeNull()
  })

  test('a period with no sale says so in the tile and under the line', async () => {
    renderApp('/dashboards/money', 'full', withMoney(board({ days: 30, from: '2026-11-08', points: [], result: 0, piecesSold: 0 })))
    expect(await main().findByText('No sale in this period.')).toBeTruthy()
    expect(main().getByText('Nothing sold')).toBeTruthy()
  })

  test('the period is in the address and asked of the server; what is tied up does not change with it', async () => {
    const asked: string[] = []
    renderApp('/dashboards/money', 'full', (url) => {
      if (url.includes('/dashboards/money')) asked.push(url)
    })
    await main().findByRole('group', { name: 'Choices of My money' })
    await main().findByText('What you hold')
    const tiedUp = () => main().getByText('Tied up in goods', { selector: 'ul li *' }).closest('li')!.textContent
    const before = tiedUp()
    await userEvent.click(main().getByRole('radio', { name: '30 days' }))
    await waitFor(() => expect(asked.at(-1)).toContain('days=30'))
    await waitFor(() => expect(main().queryByRole('radio', { name: '30 days', checked: true })).toBeTruthy())
    expect(tiedUp()).toBe(before)
  })

  test('the mock works the numbers out as the server does', () => {
    const mock = createMock('full')
    const all = mock.handle('GET', '/api/dashboards/money').body as DashboardMoneyDto
    const flips = mock.handle('GET', '/api/flips').body as FlipsDto
    expect([all.tiedUp, all.result]).toEqual([flips.summary.investedOpenGel, flips.summary.realProfitGel])
    expect(all.points.at(-1)!.total).toBe(all.result)
    expect(all.given + 0).toBe(all.tiedUp + all.restOfChoice)
    expect(all.holdings.map((x) => x.flipId)).toEqual(flips.items.filter((x) => x.hold).toSorted((a, b) => a.hold!.order - b.hold!.order).map((x) => x.id))
    expect(mock.handle('GET', '/api/dashboards/money?days=7').status).toBe(400)
  })
})

/** Changes the answer of Data health before the app gets it. */
const withHealth = (change: (answer: DashboardHealthDto) => void) => (url: string, answer: unknown) => {
  if (url.startsWith('/api/dashboards/health')) change(answer as DashboardHealthDto)
}
// The first is the map; its twin under "Show as table" has the same name.
/** The section of the table of each site under the map. */
const sitePart = async () => within((await main().findByRole('heading', { name: 'Each site now' })).closest('section')!)
const healthMap = async () => within((await main().findAllByRole('table', { name: 'Seen in 7 days, by site and day' }))[0])

describe('Data health (section 11, case 11)', () => {
  test('Data today and Data health give one first day and one usual-price day, in every scenario of the mock', () => {
    for (const scenario of ['full', 'today', 'early'] as const) {
      const mock = createMock(scenario)
      const data = mock.handle('GET', '/api/data/health').body as { historySince: string | null; usualFrom: string | null }
      const boardHealth = mock.handle('GET', '/api/dashboards/health').body as DashboardHealthDto
      if (data.historySince === null) continue
      expect([data.historySince, data.usualFrom]).toEqual([boardHealth.historySince, boardHealth.usualFrom])
    }
  })

  test('the steps of the heat ramp go by 20%', () => {
    expect([0, 19.9, 20, 45, 60, 79.9, 80, 100].map(heatStep)).toEqual([1, 1, 2, 3, 4, 4, 5, 5])
  })

  test('the share seen in 7 days is weighted by goods: 1,000 goods all seen and 9,000 none seen is 10%, not 50%', () => {
    const sources = createMock('full').handle('GET', '/api/sources').body as SourceDto[]
    const [a, b] = sources.filter((x) => x.market === 'GE')
    const two = [{ ...a, goods: 1000, seenIn7DaysPct: 100, errorsLast24h: 0 }, { ...b, goods: 9000, seenIn7DaysPct: 0, errorsLast24h: 0 }]
    const answer = healthOf('early', two, new URLSearchParams()).body as DashboardHealthDto
    expect(answer.days.at(-1)).toMatchObject({ sites: 2, goods: 10000, seen7d: 1000, sharePct: 10 })
    expect(answer.now.sharePct).toBe(10)
  })

  test('four tiles with ages and links, a line of the share per day with its gap, and a heatmap of 25 sites a page', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards/data')
    const seen = (await main().findByText('Sites are planned to be read within 6 days. A site that fails still counts here for up to 7 days: see Sites that need a fix.')).closest('div')!
    expect(within(seen).getByText(/^as of \d+ \w+, \d\d:\d\d$/)).toBeTruthy()
    expect(within(seen).getByText('Sites are planned to be read within 6 days. A site that fails still counts here for up to 7 days: see Sites that need a fix.')).toBeTruthy()
    expect(main().getByRole('link', { name: /^Sites that need a fix/ }).getAttribute('href')).toBe('/dashboards/data?show=needsFix')
    expect(main().getByRole('link', { name: /^New sites to decide/ }).getAttribute('href')).toBe('/dashboards/data?show=toDecide')
    expect(main().getByText(/^since \d+ \w+$/)).toBeTruthy()
    // The PC was off 6 days ago in the mock: the line's table says so, and invents no share.
    const shares = await main().findByRole('table', { name: 'Goods seen in 7 days, per day', hidden: true })
    expect(within(shares).getAllByText('not counted').length).toBe(1)
    const grid = await healthMap()
    expect(grid.getAllByRole('row')).toHaveLength(26)
    // The map's own pages: the first of the two page bars (the table of each site has its own).
    expect(main().getAllByText(/^Page 1 of \d+$/).length).toBe(2)
    await user.click(main().getAllByRole('button', { name: 'Next' })[0])
    expect(await main().findByText(/^Page 2 of \d+$/)).toBeTruthy()
    expect((await healthMap()).getAllByRole('row')).toHaveLength(26)
  })

  test('a cell with failed runs has an icon in the colour made for its step, and its words in the name and the table', async () => {
    renderApp(
      '/dashboards/data',
      'full',
      withHealth((x) => {
        Object.assign(x.sites[0].cells.at(-1)!, { sharePct: 92, goods: 400, failedRuns: 2 })
      }),
    )
    const grid = await healthMap()
    const cell = grid.getByRole('button', { name: /: 92% of 400 goods seen in 7 days, 2 failed runs$/ })
    expect(cell.className).toContain('bg-heat5')
    expect(cell.querySelector('svg')!.getAttribute('class')).toContain('text-on-heat5')
    expect(cell.querySelector('svg')!.getAttribute('class')).not.toContain('text-ink')
  })

  test('one tab stop for the map; the arrow keys move from cell to cell and the line above reads the cell', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards/data')
    const grid = await healthMap()
    const cells = grid.getAllByRole('button')
    expect(cells.filter((x) => x.tabIndex === 0)).toHaveLength(1)
    const first = cells.find((x) => x.tabIndex === 0)!
    first.focus()
    await user.keyboard('{ArrowLeft}')
    const next = document.activeElement as HTMLElement
    expect(next).not.toBe(first)
    expect(next.tabIndex).toBe(0)
    expect(main().getByText(next.getAttribute('aria-label')!)).toBeTruthy()
  })

  test('a tile’s number is the number of rows its link opens, and the action of a row jumps to the site in the table below', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards/data?show=needsFix')
    const tileText = (await main().findByRole('link', { name: /^Sites that need a fix/ })).textContent!
    const n = Number(/fix\s*(\d+)/.exec(tileText.replace(/,/g, ''))![1])
    expect(n).toBeGreaterThan(0)
    expect((await healthMap()).getAllByRole('row')).toHaveLength(Math.min(n, 25) + 1)
    expect(await main().findByText(new RegExp(`^${n} of \\d+ sites$`))).toBeTruthy()
    const act = (await healthMap()).getAllByRole('link')[0]
    await user.click(act)
    const target = document.activeElement as HTMLElement
    expect(target.id).toMatch(/^site-health-/)
    expect(target.textContent).toBe(act.closest('th')!.querySelector('span')!.textContent)
  })

  test('the table of each site has pages of 25 sites, and a jump from the map to a site on another page opens that page', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards/data')
    const siteRows = async () => within(await (await sitePart()).findByRole('table', { name: 'Data health of each site' })).getAllByRole('row').slice(1)
    await waitFor(async () => expect((await siteRows()).length).toBe(25))
    expect((await sitePart()).getByText(/^Page 1 of \d+$/)).toBeTruthy()
    await user.click((await sitePart()).getByRole('button', { name: 'Next' }))
    expect(await (await sitePart()).findByText(/^Page 2 of \d+$/)).toBeTruthy()
    // A site of the map that is not on this page of the table: its action opens the page of the site and puts the focus on it.
    const here = (await siteRows()).map((x) => x.querySelector('[id^="site-health-"]')!.id)
    const act = (await healthMap()).getAllByRole('link').find((x) => !here.includes(x.getAttribute('href')!.slice(1)))!
    expect(act).toBeTruthy()
    await user.click(act)
    await waitFor(() => expect((document.activeElement as HTMLElement).id).toBe(act.getAttribute('href')!.slice(1)))
  })

  test('a site whose pages changed says the reader needs a fix, as the table below does, and does not say it tries again', async () => {
    renderApp(
      '/dashboards/data',
      'full',
      withHealth((x) => {
        Object.assign(x.sites[0], { action: 'pageChanged', trouble: 'pageChanged' })
        Object.assign(x.sites[1], { action: 'soldOut', trouble: 'soldOut' })
      }),
    )
    const lines = (await healthMap()).getAllByRole('row')
    expect(within(lines[1]).getByText('The reader needs a fix')).toBeTruthy()
    expect(within(lines[2]).getByText('Almost nothing in stock')).toBeTruthy()
    expect(within(lines[1]).queryByText('Nothing to do: it tries again')).toBeNull()
  })

  test('before 14 days of rows it names the day the view is full', async () => {
    renderApp('/dashboards/data', 'today')
    expect(await main().findByText(/^Too early to say: from \d+ \w+\. Rows are written once a day since \d+ \w+; the days before stay empty\.$/)).toBeTruthy()
  })

  test('with no row yet: it says when the first is written, not an error', async () => {
    renderApp('/dashboards/data', 'empty')
    expect(await main().findByText('The app writes one row for each site every morning at 06:00. Come back after that.')).toBeTruthy()
    expect(main().queryByRole('alert')).toBeNull()
  })

  test('the USA: counts only, no heatmap, and the table of each source', async () => {
    renderApp('/dashboards/data?market=US')
    expect((await main().findAllByText('Offers held')).length).toBeGreaterThan(0)
    expect(main().getAllByText('May be shown').length).toBeGreaterThan(0)
    expect(main().queryByRole('table', { name: 'Seen in 7 days, by site and day' })).toBeNull()
    expect(await main().findByRole('region', { name: 'Data health of each source abroad' })).toBeTruthy()
  })

  test('after another choice of sites the map still has one tab stop, also when the cell in focus was past the new rows', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards/data')
    ;(await healthMap()).getAllByRole('button').find((x) => x.tabIndex === 0)!.focus()
    for (let i = 0; i < 10; i++) await user.keyboard('{ArrowDown}')
    await user.selectOptions(main().getByRole('combobox', { name: 'Which sites' }), 'needsFix')
    await waitFor(async () => expect((await healthMap()).getAllByRole('row').length).toBeLessThan(11))
    expect((await healthMap()).getAllByRole('button').filter((x) => x.tabIndex === 0)).toHaveLength(1)
  })

  test('a very long site name is cut in its row, and the cells and the title carry it whole', async () => {
    const name = 'A shop with a very long name that goes on and on '.repeat(3).trim()
    expect(name.length).toBeGreaterThan(120)
    renderApp('/dashboards/data', 'full', withHealth((x) => void (x.sites[0].name = name)))
    const grid = await healthMap()
    const head = grid.getByText(name)
    expect(head.className).toContain('truncate')
    expect(head.getAttribute('title')).toBe(name)
    expect(grid.getAllByRole('button', { name: new RegExp(`^${name}, `) }).length).toBeGreaterThan(0)
  })

  test('a tile keeps the days chosen', async () => {
    renderApp('/dashboards/data?days=30')
    expect((await main().findByRole('link', { name: /^Sites that need a fix/ })).getAttribute('href')).toBe('/dashboards/data?days=30&show=needsFix')
    expect(main().getByRole('link', { name: /^New sites to decide/ }).getAttribute('href')).toBe('/dashboards/data?days=30&show=toDecide')
  })

  test('a day with no known day beside it is drawn as a dot in a line of more than 12 days, and nothing is drawn in the gaps', async () => {
    // The shared line chart measures its box only with a ResizeObserver: give it one and a size, as a browser would.
    vi.stubGlobal('ResizeObserver', class { observe() {} unobserve() {} disconnect() {} })
    const width = vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(600)
    const height = vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(256)
    onTestFinished(() => {
      width.mockRestore()
      height.mockRestore()
    })
    renderApp(
      '/dashboards/data',
      'full',
      withHealth((x) => {
        x.firstDay = x.from
        x.days.forEach((d, i) => (d.sharePct = i === 4 ? 40 : i >= 10 ? 50 : null))
      }),
    )
    const card = (await main().findByRole('heading', { name: 'Goods seen in 7 days, per day' })).closest('section')!
    const curve = await waitFor(() => {
      const path = card.querySelector('path.recharts-line-curve')
      if (!path) throw new Error('no line yet')
      return path
    })
    const dots = card.querySelectorAll('.recharts-line-dots circle')
    expect(dots).toHaveLength(1)
    // Two pieces: the lone day, a line of no length that only the dot shows, and the 4 known days in a row. Nothing joins them over the gap.
    const pieces = curve.getAttribute('d')!.split('M').filter(Boolean)
    expect(pieces).toHaveLength(2)
    expect(pieces[0]).not.toContain('L')
    expect(Number(dots[0].getAttribute('cx'))).toBeCloseTo(Number(pieces[0].split(',')[0]))
  })
})
