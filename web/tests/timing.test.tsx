import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { renderApp } from './renderApp'

/** When to buy, from our own prices (docs/PLAN_0.13.md, section 10.4). What we saw, never a forecast; Geostat stays in its own view. */

afterEach(() => {
  vi.useRealTimers()
  localStorage.clear()
})

/** Today in Tbilisi is 11 Dec 2026, 12:00. */
const at11Dec = () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-11T08:00:00Z'))
}
const main = () => within(screen.getByRole('main'))

describe('When to buy, from our prices', () => {
  test('the first choice is From our prices', async () => {
    at11Dec()
    renderApp('/resell/when', 'full')
    const view = await main().findByRole('group', { name: 'Which prices' })
    const choices = within(view).getAllByRole('radio')
    expect(choices.map((x) => x.closest('label')!.textContent)).toEqual(['From our prices', 'Official prices (Geostat)'])
    expect((choices[0] as HTMLInputElement).checked).toBe(true)
  })

  test('early: every statement waits for its day, with the count tiles, and nothing of last year', async () => {
    at11Dec()
    renderApp('/resell/when?kind=laptops', 'early')
    expect(await main().findByText('Not enough history yet: from 8 Feb 2027.', { exact: false })).toBeTruthy()
    expect(main().getByText('Not enough history yet: from 17 Apr 2027.', { exact: false })).toBeTruthy()
    expect(main().getByText('Not enough history yet: from 1 Mar 2027.', { exact: false })).toBeTruthy()
    expect(main().getByText('Not enough history yet: from 4 Jan 2027.', { exact: false })).toBeTruthy()
    for (const title of ['Lately', 'Around holidays', 'Month to month']) expect(main().getByRole('heading', { name: title })).toBeTruthy()
    expect(main().getAllByText('0 of the 3 needed')).toHaveLength(2)
    expect(main().getByText('0 of the 8 needed')).toBeTruthy()
    expect(main().getByText('Shop offers that started in the last 4 weeks')).toBeTruthy()
    const text = screen.getByRole('main').textContent!
    expect(text).not.toMatch(/last year|usually/i)
    expect(text.match(/Geostat/g)).toHaveLength(1) // only the name of the other view
    expect(text).toContain('Asking prices, not sales.')
  })

  test('full: the statements, a bar per week with its words, gaps and labelled holiday bands', async () => {
    at11Dec()
    renderApp('/resell/when?kind=laptops', 'full')
    expect(await main().findByText('Down in 5 of the last 8 weeks compared (index 100 → 96.4).')).toBeTruthy()
    expect(main().getByText('Offers started more often in the week before 3 of 3 holiday periods (1.8 times the usual week).')).toBeTruthy()
    // Each month says how many weeks it rests on.
    // The card leads with what the list means: the biggest drop.
    expect(main().getByText('Biggest drop we saw: September −4% (4 weeks).')).toBeTruthy()
    expect(main().getByText(/^July −2% \(4 weeks\), August \+?0\.4% \(3 weeks\), September −4% \(4 weeks\)/)).toBeTruthy()
    // The tile counts the weeks compared, as the statement does.
    expect(main().getByText('Weeks compared')).toBeTruthy()
    // The gap key says whose goods it counts.
    expect(main().getByText(/goods of all shop sites/)).toBeTruthy()
    const chart = main().getByRole('list', { name: 'Shop offers started per week' })
    const bars = within(chart).getAllByRole('img')
    expect(bars).toHaveLength(26)
    // Holiday periods are bands with words, not colour alone.
    const card = chart.closest('figure')!
    expect(within(card).getAllByText('28 Aug: Mariamoba').length).toBeGreaterThan(0)
    expect(within(card).getAllByText("23 Nov: St George's Day").length).toBeGreaterThan(0)
    // A gap is labelled, never a low bar.
    expect(within(chart).getAllByText('Few sites read').length).toBe(2)
    expect(bars[9].getAttribute('aria-label')).toMatch(/Few sites read \(31% of goods seen\): not counted\./)
    // Each week is reached with the keyboard, its words in its name.
    const user = userEvent.setup()
    await user.tab()
    while (document.activeElement && !bars.includes(document.activeElement as HTMLElement)) await user.tab()
    expect(document.activeElement).toBe(bars[0])
    expect(bars[0].getAttribute('aria-label')).toMatch(/^Week of 8 Jun: \d+ offers started\./)
  })

  test('the kind list is a tree: it opens with no kind and asks for one, a parent counts only its own goods, and the choice is remembered', async () => {
    at11Dec()
    const user = userEvent.setup()
    const first = renderApp('/resell/when', 'full')
    const select = (await main().findByLabelText('Kind')) as HTMLSelectElement
    expect(select.value).toBe('')
    expect(main().getByText('Choose a kind to see when its prices moved.')).toBeTruthy()
    expect(main().queryByRole('heading', { name: 'Month to month' })).toBeNull()
    const options = [...select.options]
    // A parent is its own goods only, said in its name; the kinds below it stand indented under it.
    const parent = options.findIndex((o) => o.text === 'Food and drinks, not sorted further')
    expect(parent).toBeGreaterThanOrEqual(0)
    expect(options[parent + 1].text).toMatch(/^ +\S/)
    await user.selectOptions(select, 'laptops')
    expect(await main().findByRole('heading', { name: 'Month to month' })).toBeTruthy()
    first.unmount()
    renderApp('/resell/when', 'full')
    expect(((await main().findByLabelText('Kind')) as HTMLSelectElement).value).toBe('laptops')
  })

  test('months of two years name their year', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2027-02-11T08:00:00Z'))
    renderApp('/resell/when?kind=laptops', 'full')
    expect(await main().findByText(/^September 2026 −2% \(4 weeks\), October 2026 \+?0\.4% \(3 weeks\), .*, January 2027 −2% \(4 weeks\)\.$/)).toBeTruthy()
  })

  test('a product shows its own offers and leads back to its kind', async () => {
    at11Dec()
    const user = userEvent.setup()
    renderApp('/resell/when?product=12', 'full')
    expect(await main().findByRole('heading', { name: 'Made-up product 12' })).toBeTruthy()
    expect(main().getByText(/On offer 2 times in 30 days, at 3 shops; the last ended 5 Dec\./)).toBeTruthy()
    expect(main().getByRole('link', { name: 'Price over time' }).getAttribute('href')).toBe('/shops/products/12')
    await user.click(main().getByRole('button', { name: 'Show all of Phones' }))
    expect(await main().findByLabelText('Kind')).toBeTruthy()
  })

  test('the official view is the Geostat view, apart', async () => {
    at11Dec()
    const user = userEvent.setup()
    renderApp('/resell/when', 'full')
    await user.click(await main().findByRole('radio', { name: 'Official prices (Geostat)' }))
    expect(await screen.findByText('Lowest in June, 24% below December')).toBeTruthy()
    expect(main().queryByText('Shop offers started per week')).toBeNull()
  })
})

test('a product page asks when it moves', async () => {
  renderApp('/shops/products/1', 'full')
  const link = await main().findByRole('link', { name: 'When does it move?' })
  expect(link.getAttribute('href')).toBe('/resell/when?product=1')
})
