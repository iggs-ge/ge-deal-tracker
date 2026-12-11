import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { renderApp } from './renderApp'

/** How ideas did (docs/PLAN_0.13.md, sections 6.1 and 6.6). Asking prices, not sales: only Real purchases is money really made. */

afterEach(() => {
  vi.useRealTimers()
})

/** Today in Tbilisi is 13 Dec 2026, 14:00; the ideas of `early` were written down on 12 Dec. */
const at13Dec = () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-13T10:00:00Z'))
}
const main = () => within(screen.getByRole('main'))
const cellsOfRow = (row: HTMLElement) => [...row.querySelectorAll('td')].map((x) => x.textContent)
const WORDS = /\bsold\b|\bsells\b|\bprofit\b/i

/** The page without its Real purchases part, which is about money really made. */
const outsideReal = () => {
  const copy = screen.getByRole('main').cloneNode(true) as HTMLElement
  const real = [...copy.querySelectorAll('section')].find((x) => x.querySelector('h2')?.textContent === 'Real purchases')
  real?.remove()
  return copy.textContent ?? ''
}

describe('Resell, How ideas did', () => {
  test('early: too early to say, with the day of the window', async () => {
    at13Dec()
    const user = userEvent.setup({ advanceTimers: () => {} })
    renderApp('/resell/ideas-results', 'early')
    expect(await main().findByText(/Too early to say: from 19 Dec\./)).toBeTruthy()
    expect(main().getByText('Ideas judged').nextElementSibling!.textContent).toBe('0')
    expect(main().getByText('of 220 written down since 12 Dec')).toBeTruthy()
    await user.click(main().getByRole('radio', { name: '90 days' }))
    await waitFor(() => expect(main().getAllByText(/Too early to say: from/).map((x) => x.textContent)).toContain('Too early to say: from 12 Mar 2027. The first ideas are looked at again 90 days after they were written down.'))
    expect(outsideReal()).not.toMatch(WORDS)
  })

  test('full: a bar per kind with enough cases, its parts add up to the judged, and unknown is named in words', async () => {
    renderApp('/resell/ideas-results', 'full')
    const card = (await main().findByRole('heading', { name: 'How each kind of idea held up after 7 days' })).closest('figure')!
    const bars = within(card).getAllByRole('listitem').filter((x) => x.querySelector('[role="img"]'))
    expect(bars.map((x) => x.querySelector('p')!.textContent)).toEqual(['Chances', 'Budget lines', 'Good prices'])
    const table = within(main().getByRole('table', { name: 'Every kind of idea' }))
    for (const bar of bars) {
      const name = bar.querySelector('p')!.textContent!
      const judged = Number(table.getByText(name).closest('tr')!.querySelectorAll('td')[2].textContent!.replace(/,/g, ''))
      const parts = [...bar.querySelectorAll<HTMLElement>('[role="img"] > span')].map((x) => Number(x.style.flexGrow))
      expect(parts.reduce((sum, x) => sum + x, 0)).toBe(judged)
      expect(bar.textContent).toMatch(/\d+ unknown$/)
    }
    // Kinds with too few judged ideas have no bar, and say how many they have.
    expect(within(card).getByText(/Niche ideas: Not enough cases with a price: 4 of the 10 needed\./)).toBeTruthy()
    // Unknown cases measured nothing: hold or sell has 8 judged, 1 of them unknown.
    expect(within(card).getByText(/Hold or sell: Not enough cases with a price: 7 of the 10 needed\./)).toBeTruthy()
    // The bar tells its parts to the keyboard too.
    expect(within(bars[0]).getByRole('img').getAttribute('aria-label')).toBe('Chances after 7 days: Held up: 21 of 34; Shrank: 6 of 34; Gone: 5 of 34; Unknown: 2 of 34')
    // The share rests on the judged with a price: 732 judged, 53 of them unknown.
    expect(main().getAllByText('Held up')[0].parentElement!.textContent).toContain('491 of 679 with a price')
    expect(main().getAllByText('Held up')[0].parentElement!.textContent).toContain('72% · 53 unknown not counted')
    // The middle change says what its sign means.
    expect(main().getByText('The prices they were compared to are 1% lower now: the gap to them shrank.')).toBeTruthy()
    // The middle change names the cases it rests on: judged with a price (no unknown), and with all kinds without good prices (32 + 101 + 7).
    expect(main().getByText('of 140 judged with a price, good prices left out')).toBeTruthy()
    // Every kind has judged ideas, so none is "too early", though new ones wait for their look.
    expect(table.getAllByRole('row').slice(1).map((x) => x.lastElementChild!.textContent)).toEqual(['', '', '', '', '', ''])
    // Every kind has a row: one with none written says so.
    expect(cellsOfRow(table.getByText('From the USA').closest('tr')!).slice(1, 3)).toEqual(['None written yet', ''])
    expect(outsideReal()).not.toMatch(WORDS)
  })

  test('one kind: its middle change names its own cases', async () => {
    renderApp('/resell/ideas-results?kind=good', 'full')
    expect(await main().findByText('of 535 judged with a price')).toBeTruthy()
  })

  test('Every idea opens with each look and its day, and the price then with its age', async () => {
    at13Dec()
    const user = userEvent.setup({ advanceTimers: () => {} })
    renderApp('/resell/ideas-results', 'full')
    await user.click(await main().findByText('Every idea'))
    const table = within(await main().findByRole('table', { name: 'Every idea' }))
    const rows = table.getAllByRole('row').slice(1)
    expect(rows).toHaveLength(20)
    expect(rows[0].textContent).toContain('seen on')
    expect(rows[0].textContent).toMatch(/from \d+ \w{3}/)
    // The compared-to price says what it is; a shop price has its age too, a usual price is worked out and has none of its own.
    expect(rows[0].textContent).toContain('usual price')
    expect(rows[0].textContent!.match(/seen on/g)).toHaveLength(1)
    expect(rows[1].textContent).toContain('cheapest other shop')
    expect(rows[1].textContent!.match(/seen on/g)).toHaveLength(2)
    expect(table.getAllByText(/^(Held up|Shrank|Gone|Unknown) on \d+ \w{3}/).length).toBeGreaterThan(0)
    expect(table.getByText('Disappeared on 12 Dec')).toBeTruthy()
    expect(within(main().getByRole('navigation', { name: 'Pages' })).getByText(/1/)).toBeTruthy()
    expect(outsideReal()).not.toMatch(WORDS)
  })

  test('empty: nothing written down yet, and Real purchases links to My purchases', async () => {
    renderApp('/resell/ideas-results', 'empty')
    expect(await main().findByText('Nothing written down yet')).toBeTruthy()
    const real = main().getByRole('heading', { name: 'Real purchases' }).closest('section')!
    expect(within(real).getByText('What you really made, from your own sales.')).toBeTruthy()
    expect(within(real).getByRole('link', { name: 'Open My purchases' }).getAttribute('href')).toBe('/resell/purchases')
  })

  test('the tab is under More, which says where you are', async () => {
    const user = userEvent.setup()
    renderApp('/resell/ideas-results', 'empty')
    await waitFor(() => expect(document.title).toBe('How ideas did – GE Deal Tracker'))
    const tabs = within(screen.getByRole('navigation', { name: 'Buy to resell' }))
    await user.click(await tabs.findByRole('button', { name: 'More: How ideas did' }, { timeout: 10_000 }))
    expect(tabs.getAllByRole('link').map((x) => x.textContent).slice(4)).toEqual(['Books', 'How ideas did', 'When to buy', 'Costs', 'Money brief'])
  })
})
