import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { createMock } from '../dev/mock'
import type { DashboardGoneDto, GoneKindDto, ProductGoneDto, ResellIdeasDto } from '../src/api/types'
import { en } from '../src/i18n/en'
import { renderApp } from './renderApp'

/** Goods that disappear (docs/PLAN_0.13.md, section 5). Always "disappeared", never "sold". */

afterEach(() => {
  vi.useRealTimers()
})

/** Today in Tbilisi is 8 Dec 2026, 14:00. */
const at8Dec = () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-08T10:00:00Z'))
}
const main = () => within(screen.getByRole('main'))
const SOLD = /\bsold\b|\bsells\b/i

/** A kind of the board: 10 of its cases disappeared within 14 days. */
const kind = (i: number, cohort: number, shops: number, verdict: GoneKindDto['verdict']): GoneKindDto => ({
  kind: `k${i}`, name: `Kind ${String(i).padStart(2, '0')}`, cohort, shops, within14: { gone: 10, cases: cohort }, within30: null, medianDays: 4, cameBack: 0,
  verdict, needed: 20, tooEarlyFrom: null, firstDay: '2026-10-01', lastDay: '2026-10-20',
})

describe('Dashboards, Disappeared (section 5.1)', () => {
  test('early: too early to say, with the day, and no chart', async () => {
    at8Dec()
    renderApp('/dashboards/gone', 'early')
    expect(await main().findByText(/Too early to say: from 9 Jan/)).toBeTruthy()
    expect(main().queryByRole('heading', { name: /per kind/ })).toBeNull()
    expect(main().getByText('Disappearances before 5 Dec are partly lost: we keep them since then.')).toBeTruthy()
    expect(main().getByText(/Second-hand: 4 of 5 sites are stopped\. No ad was seen to go yet\./)).toBeTruthy()
    expect(screen.getByRole('main').textContent).not.toMatch(SOLD)
  })

  test('full: ranked bars, each with "x of n", the highest share first; thin kinds only in the table', async () => {
    at8Dec()
    renderApp('/dashboards/gone', 'full')
    const card = (await main().findByRole('heading', { name: 'Share that disappeared within 14 days, per kind' })).closest('figure')!
    const bars = within(card).getAllByRole('listitem')
    // Milk 31 of 48 (65%), Bread 22 of 36 (61%), Christmas trees 13 of 24 (54%) ... Guitars and TVs have too few cases.
    expect(bars.map((x) => x.textContent)).toEqual([
      'Milk65% · 31 of 48Disappeared within 14 days: 31 of 48 cases, from 5 shops, first seen 12 Aug to 7 Nov.',
      'Bread61% · 22 of 36Disappeared within 14 days: 22 of 36 cases, from 4 shops, first seen 12 Aug to 7 Nov.',
      'Power tools55% · 12 of 22Disappeared within 14 days: 12 of 22 cases, from 4 shops, first seen 12 Aug to 7 Nov.',
      'Christmas trees54% · 13 of 24Disappeared within 14 days: 13 of 24 cases, from 3 shops, first seen 12 Aug to 7 Nov.',
      'Cola30% · 9 of 30Disappeared within 14 days: 9 of 30 cases, from 4 shops, first seen 12 Aug to 7 Nov.',
      'Phones28% · 18 of 64Disappeared within 14 days: 18 of 64 cases, from 6 shops, first seen 12 Aug to 7 Nov.',
      'Construction sets10% · 2 of 21Disappeared within 14 days: 2 of 21 cases, from 3 shops, first seen 12 Aug to 7 Nov.',
      'Laptops7% · 2 of 29Disappeared within 14 days: 2 of 29 cases, from 4 shops, first seen 12 Aug to 7 Nov.',
      'Sofas5% · 1 of 22Disappeared within 14 days: 1 of 22 cases, from 3 shops, first seen 12 Aug to 7 Nov.',
    ])
    expect(within(card).getByText('2 kinds have too few cases or shops to draw. They are in the table.')).toBeTruthy()
    // A bar opens its kind alone, and its tooltip is its description.
    const milk = within(bars[0]).getByRole('link')
    expect(milk.getAttribute('href')).toBe('/dashboards/gone?kind=milk')
    expect(document.getElementById(milk.getAttribute('aria-describedby')!)!.textContent).toMatch(/^Disappeared within 14 days: 31 of 48 cases/)

    const table = within(main().getByRole('table', { name: 'All kinds' }))
    const row = (name: string) => [...table.getByText(name).closest('tr')!.querySelectorAll('td')].map((x) => x.textContent)
    // The days of its cases go under the name of the kind.
    expect(row('Milk')).toEqual(['Milkfirst seen 12 Aug to 7 Nov', '48', '31 of 48 (65%)', '39 of 48 (81%)', '5', '2', 'Goes fast'])
    expect(row('Sofas')[6]).toBe('Goes slow')
    expect(row('Laptops')[6]).toBe('Goes slow')
    expect(row('Phones')[6]).toBe('In between')
    expect(row('Guitars')[6]).toBe('Not enough: 9 of 20 cases')
    expect(row('Construction sets').slice(3)).toEqual(['Not yet', '10', '1', 'Too early to say: from 14 Dec'])

    // The tiles name their cases, and the left out are counted with their reasons.
    expect(main().getByText('Cases we can count').nextElementSibling!.textContent).toBe('319')
    expect(main().getAllByText('Disappeared within 14 days')[0].parentElement!.textContent).toBe('Disappeared within 14 days 36% 114 of 319')
    const why = within(main().getByRole('table', { name: 'Why some are left out' }))
    expect(why.getByText('list changes a lot').closest('tr')!.textContent).toBe('list changes a lot214')
    expect(why.getByText('aggregator: says only that a shop is no longer listed')).toBeTruthy()
    expect(main().getByText(/Second-hand: 4 of 5 sites are stopped\. 37 ads were seen to go\./)).toBeTruthy()
    expect(screen.getByRole('main').textContent).not.toMatch(SOLD)
  })

  test('one kind chosen: the table is named after it, and its products are ranked, each with its cases, a link and the middle days', async () => {
    at8Dec()
    renderApp('/dashboards/gone?kind=phones', 'full')
    const kinds = within(await main().findByRole('table', { name: 'Phones' }))
    expect(kinds.getAllByRole('row')).toHaveLength(2)
    expect(main().queryByRole('table', { name: 'All kinds' })).toBeNull()
    const products = within(main().getByRole('table', { name: 'Products of Phones' }))
    const rows = products.getAllByRole('row').slice(1)
    expect(rows.length).toBeGreaterThan(1)
    const first = [...rows[0].querySelectorAll('td')].map((x) => x.textContent)
    expect(first[2]).toMatch(/^\d+ of \d+ \(\d+%\)$/)
    expect(within(rows[0]).getByRole('link').getAttribute('href')).toMatch(/^\/shops\/products\/\d+$/)
    // The middle of the kind is the kind's own, as in its row.
    expect(main().getByText('Days until it disappeared, the middle case').nextElementSibling!.textContent).toBe('11 days')
    expect(screen.getByRole('main').textContent).not.toMatch(SOLD)
  })

  test('the filters are lists and write the address; 30 days asks the other window', async () => {
    at8Dec()
    const asked: string[] = []
    const user = userEvent.setup()
    renderApp('/dashboards/gone', 'full', (url) => {
      if (url.startsWith('/api/dashboards/gone')) asked.push(url)
    })
    await main().findByRole('heading', { name: 'Share that disappeared within 14 days, per kind' })
    await user.click(main().getByRole('radio', { name: '30 days' }))
    expect(await main().findByRole('heading', { name: 'Share that disappeared within 30 days, per kind' })).toBeTruthy()
    expect(asked.at(-1)).toContain('window=30')
    await user.selectOptions(main().getByRole('combobox', { name: 'Kind' }), 'milk')
    await waitFor(() => expect(asked.at(-1)).toContain('kind=milk'))
    await user.selectOptions(main().getByRole('combobox', { name: 'Shops' }), 'kalaki')
    await waitFor(() => expect(asked.at(-1)).toContain('shop=kalaki'))
    // One shop: too few cases for a bar, the table says how many of how many.
    expect(await main().findByText('No kind has enough cases to draw yet.')).toBeTruthy()
  })

  test('nothing kept yet: one plain empty state, no zeros as numbers', async () => {
    renderApp('/dashboards/gone', 'empty')
    expect(await main().findByText('Nothing to count yet')).toBeTruthy()
    expect(main().queryByText('Cases we can count')).toBeNull()
  })

  test('an answer of the server is shown as it is, every reason in words', async () => {
    const answer: DashboardGoneDto = {
      asOf: '2026-12-08T09:56:00Z', window: 14, cases: 0, within: 0, medianDays: null, tooEarlyFrom: '2027-01-09',
      leftOut: (['startedBefore', 'rareReads', 'siteTrouble', 'aggregator', 'rotatingList', 'cameBack', 'waiting'] as const).map((reason, i) => ({ reason, count: i + 1 })),
      kinds: [], kindChoices: [], shopChoices: [], secondHand: { removed: 1, sitesRead: 0, sitesStopped: 5 }, keptSince: null, periodFrom: '2026-08-10', products: [], productCount: 0,
    }
    at8Dec()
    renderApp('/dashboards/gone', 'full', (url, body) => {
      if (url.startsWith('/api/dashboards/gone')) Object.assign(body as object, answer)
    })
    const why = within(await main().findByRole('table', { name: 'Why some are left out' }))
    expect(why.getAllByRole('row').slice(1).map((x) => x.textContent)).toEqual([
      'was already on sale when we began1',
      'read too rarely to say when2',
      'site had trouble3',
      'aggregator: says only that a shop is no longer listed4',
      'list changes a lot5',
      'came back6',
      'waiting to see if it comes back7',
    ])
    expect(main().getByText(/1 ad was seen to go\./)).toBeTruthy()
    expect(main().getAllByText('None yet')).toHaveLength(2)
  })

  test('a site that cannot tell what is gone is a reason in words', async () => {
    const answer: DashboardGoneDto = {
      asOf: '2026-12-08T09:56:00Z', window: 14, cases: 0, within: 0, medianDays: null, tooEarlyFrom: null, leftOut: [{ reason: 'cannotTell', count: 20 }],
      kinds: [], kindChoices: [], shopChoices: [], secondHand: { removed: 0, sitesRead: 1, sitesStopped: 0 }, keptSince: null, periodFrom: '2026-08-10', products: [], productCount: 0,
    }
    renderApp('/dashboards/gone', 'full', (url, body) => {
      if (url.startsWith('/api/dashboards/gone')) Object.assign(body as object, answer)
    })
    const why = within(await main().findByRole('table', { name: 'Why some are left out' }))
    expect(why.getAllByRole('row').slice(1).map((x) => x.textContent)).toEqual(['site or list cannot show what is gone20'])
  })

  test('enough cases from too few shops says shops; kinds past the 20 bars are not called thin', async () => {
    const answer: DashboardGoneDto = {
      asOf: '2026-12-08T09:56:00Z', window: 14, cases: 600, within: 230, medianDays: 4, tooEarlyFrom: null, leftOut: [],
      // 22 kinds with a bar, one with 25 cases from 2 shops, one with 9 cases.
      kinds: [...Array.from({ length: 22 }, (_, i) => kind(i, 25, 3, 'fast')), kind(22, 25, 2, 'notEnough'), kind(23, 9, 3, 'notEnough')],
      kindChoices: [], shopChoices: [], secondHand: { removed: 0, sitesRead: 1, sitesStopped: 0 }, keptSince: null, periodFrom: '2026-08-10', products: [], productCount: 0,
    }
    at8Dec()
    renderApp('/dashboards/gone', 'full', (url, body) => {
      if (url.startsWith('/api/dashboards/gone')) Object.assign(body as object, answer)
    })
    const card = (await main().findByRole('heading', { name: 'Share that disappeared within 14 days, per kind' })).closest('figure')!
    expect(within(card).getAllByRole('listitem')).toHaveLength(20)
    expect(within(card).getByText('2 kinds have too few cases or shops to draw. They are in the table. The chart shows the first 20; 2 more kinds are in the table.')).toBeTruthy()
    const table = within(main().getByRole('table', { name: 'All kinds' }))
    const verdict = (name: string) => [...table.getByText(name).closest('tr')!.querySelectorAll('td')][6].textContent
    expect(verdict('Kind 22')).toBe('Not enough: 25 cases, from fewer than 3 shops')
    expect(verdict('Kind 23')).toBe('Not enough: 9 of 20 cases')
  })
})

describe('the product page and the idea rows (sections 5.1 and 5.3)', () => {
  test('How fast it disappears is folded and asks only once opened', async () => {
    at8Dec()
    const asked: string[] = []
    const user = userEvent.setup()
    renderApp('/shops/products/1', 'full', (url) => {
      asked.push(url)
    })
    const title = await main().findByRole('heading', { name: 'How fast it disappears' })
    expect(asked.some((x) => x.endsWith('/gone'))).toBe(false)
    await user.click(title)
    const block = within(title.closest('section')!)
    // Its 5 counted cases all disappeared within 14 days (each was seen 6 to 10 days): the share agrees with the rows.
    expect(await block.findByText('Disappeared from 5 of 5 shops within 14 days.', { exact: false })).toBeTruthy()
    expect(block.getByText('Goes fast')).toBeTruthy()
    const rows = block.getAllByRole('row')
    expect(rows).toHaveLength(7)
    expect(rows[5].textContent).toContain('came back')
    expect(title.closest('section')!.textContent).not.toMatch(SOLD)
  })

  test('a product with too few cases says how many of how many; early says the day', async () => {
    const few: ProductGoneDto = { verdict: 'notEnough', cohort: 3, shops: 3, within14: { gone: 2, cases: 3 }, needed: 5, neededShops: 2, tooEarlyFrom: null,
      cases: [{ shop: 'Kalaki', firstSeen: '2026-12-13', lastSeen: '2026-12-17', goneOn: '2026-12-18', backOn: null, leftOut: null, countsFrom: '2027-01-13' }] }
    const user = userEvent.setup()
    const { unmount } = renderApp('/shops/products/1', 'full', (url, body) => {
      if (url.endsWith('/gone')) Object.assign(body as object, few)
    })
    await user.click(await main().findByRole('heading', { name: 'How fast it disappears' }))
    expect(await main().findByText('Not enough cases: 3 of the 5 needed, from at least 2 shops.')).toBeTruthy()
    // A clean case whose good is too young for the cohort says from when it counts.
    expect(main().getByText('Counts from 13 Jan')).toBeTruthy()
    unmount()
    at8Dec()
    renderApp('/shops/products/1', 'early')
    await user.click(await main().findByRole('heading', { name: 'How fast it disappears' }))
    expect(await main().findByText(/Too early to say: from 9 Jan/)).toBeTruthy()
  })

  test('idea rows of a kind that goes fast or slow carry the tag with its numbers; others none', async () => {
    let ideas: ResellIdeasDto | null = null
    renderApp('/resell', 'full', (url, body) => {
      if (url.startsWith('/api/resell/ideas')) ideas = body as ResellIdeasDto
    })
    await main().findAllByRole('heading', { level: 3 })
    const tagged = ideas!.ideas.filter((x) => x.speed)
    expect(tagged.length).toBeGreaterThan(0)
    const tags = main().getAllByText(/^Goes (fast|slow)$/)
    expect(tags).toHaveLength(tagged.length)
    const holder = tags[0].closest('[aria-describedby]')!
    expect(document.getElementById(holder.getAttribute('aria-describedby')!)!.textContent).toMatch(/^Disappeared within (14|30) days: \d+ of \d+ cases$/)
  })
})

describe('wording (section 14)', () => {
  test('no answer of the mock and no text of Disappeared says sold, sells or profit', () => {
    const WORDS = /\bsold\b|\bsells\b|\bprofit\b/i
    for (const scenario of ['today', 'empty', 'early', 'running', 'full'] as const) {
      const mock = createMock(scenario)
      for (const url of ['/api/dashboards/gone', '/api/dashboards/gone?window=30', '/api/dashboards/gone?shop=kalaki', '/api/shops/products/1/gone', '/api/shops/products/2/gone'])
        expect(JSON.stringify(mock.handle('GET', url).body), `${scenario} ${url}`).not.toMatch(WORDS)
    }
    const texts = Object.entries(en).filter(([key]) => key.startsWith('gone.') || key === 'dash.gone')
    expect(texts.length).toBeGreaterThan(50)
    for (const [key, text] of texts) expect(text, key).not.toMatch(WORDS)
  })
})
