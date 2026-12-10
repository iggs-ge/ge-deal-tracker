import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import type { BriefDto, ShopSettings } from '../src/api/types'
import { renderApp } from './renderApp'

// The money brief (docs/PLAN_0.9.md, sections 8.1 and 12.10) with the made-up data.

const main = () => within(screen.getByRole('main'))
const ORDER = ['From My list', 'You hold it', 'New for your budget']

describe('money brief', () => {
  test('the page has each part with its first facts, and never says profit', async () => {
    renderApp('/brief')
    // A tab of "Buy to resell": its name is the h2 and the title of the document (docs/PLAN_0.12.md, section 5.4).
    expect(await screen.findByRole('heading', { level: 2, name: 'Money brief' })).toBeTruthy()
    await waitFor(() => expect(document.title).toBe('Money brief – GE Deal Tracker'))
    const since = (await main().findByText(/^Since .+\. We see prices and stock, not sales\.$/)).textContent!.match(/^Since (.+?)\./)![1]
    expect(main().getByRole('heading', { name: /^New chances within 2,000.+ \(3\)/ })).toBeTruthy()
    expect(main().getByText(/^1,269.+ at Megasmart, 228.+ left over before costs \(no costs set\) if it sells for 1,600/)).toBeTruthy()
    // The doubt that the message and the budget carry, and the rest on the page of the budget.
    expect(main().getByText('A buyer can buy it at the cheaper shop too.')).toBeTruthy()
    expect(main().getByRole('link', { name: '1 more' }).getAttribute('href')).toBe('/resell/budget')
    expect(main().getByRole('heading', { name: 'What you hold (1)' })).toBeTruthy()
    expect(main().getByText(/^Shops now from 899.+ \(Zoommer\), below your break-even 1,107\.90.+ and below the 999.+ of the day you bought$/)).toBeTruthy()
    expect(main().getByRole('link', { name: 'Qari X12 128GB' }).getAttribute('href')).toBe('/resell/purchases#flip-6')
    expect(main().getByText(`From "Worth watching" to "You can begin"; "Other shops ask more" is met now, not on ${since}`)).toBeTruthy()
    expect(main().getByRole('link', { name: 'Coca-Cola 2 l' })).toBeTruthy()
    // Every page says ₾, also what a message said.
    expect(screen.getByRole('main').textContent).not.toMatch(/\d GEL/)
    expect(main().getByText(/^Own "usual price" for goods read since /)).toBeTruthy()
    expect(main().getByText('"Pieces fewer" in 3 niches')).toBeTruthy()
    expect(main().getByText('alta.ge, since the last brief')).toBeTruthy()
    expect(main().getByText(/^Boots: the country average is highest in November, lowest in August \(19\.9% apart, 16 years\)$/)).toBeTruthy()
    expect(screen.getByRole('main').textContent).not.toMatch(/profit/i)
  })

  test('the week is asked when chosen', async () => {
    const user = userEvent.setup()
    renderApp('/brief')
    await main().findByText(/^Since /)
    await user.click(main().getByRole('radio', { name: 'Last 7 days' }))
    expect(await main().findByText(/^The last 7 days, since /)).toBeTruthy()
    expect(main().getByText('4 more')).toBeTruthy()
  })

  test('a day with nothing says so with the day of the last brief', async () => {
    renderApp('/brief', 'today')
    expect(await main().findByText(/^Nothing changed that touches your money since \d+ \w+\.$/)).toBeTruthy()
    expect(main().queryByRole('heading', { name: /New chances/ })).toBeNull()
  })

  test('on Home "Look at these" is made from it, in the order list, holdings, chances, and leads to the page', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (url.startsWith('/api/brief')) (answer as BriefDto).holdings.push({ ...(answer as BriefDto).holdings[0], flipId: 7, title: 'Second phone' })
    })
    const block = within((await screen.findByRole('heading', { level: 2, name: 'Look at these' })).closest('section')!)
    expect(await block.findByText('Qari X12 128GB')).toBeTruthy()
    // At most 5 rows, each with why it is here.
    const rows = block.getAllByRole('listitem')
    expect(rows.length).toBeLessThanOrEqual(5)
    expect(rows.map((x) => x.querySelector('p')!.textContent)).toEqual(rows.map((x) => x.querySelector('p')!.textContent).toSorted((a, b) => ORDER.indexOf(a!) - ORDER.indexOf(b!)))
    expect(block.getByRole('link', { name: 'Second phone' }).getAttribute('href')).toBe('/resell/purchases#flip-7')
    expect(block.getByRole('link', { name: 'See the whole brief' }).getAttribute('href')).toBe('/brief')
    // Not said twice: the brief of 0.11 is not on Home any more.
    expect(screen.queryByRole('heading', { name: 'Money brief' })).toBeNull()
  })

  test('on Home "Look at these" stops at 5 rows: 3 messages and 2 holdings leave no place for the 4 chances', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (!url.startsWith('/api/brief')) return
      const brief = answer as BriefDto
      brief.list = [0, 1, 2].map((i) => ({ ...brief.list[0], alertId: 900 + i }))
      brief.holdings = [0, 1].map((i) => ({ ...brief.holdings[0], flipId: 900 + i, title: `Held ${i}` }))
      brief.chances = [0, 1, 2, 3].map((i) => ({ ...brief.chances[0], productId: 900 + i, title: `Chance ${i}` }))
    })
    const block = within((await screen.findByRole('heading', { level: 2, name: 'Look at these' })).closest('section')!)
    await block.findByText('Held 0')
    const rows = block.getAllByRole('listitem')
    expect(rows.map((x) => x.querySelector('p')!.textContent)).toEqual([ORDER[0], ORDER[0], ORDER[0], ORDER[1], ORDER[1]])
    expect(block.queryByText(/^Chance /)).toBeNull()
  })

  test('on Home a chance says its doubt, as on the brief: an old price says how old it is', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (!url.startsWith('/api/brief')) return
      const brief = answer as BriefDto
      brief.chances[0].doubt = { code: 'priceOld', days: 9 }
    })
    const block = within((await screen.findByRole('heading', { level: 2, name: 'Look at these' })).closest('section')!)
    expect(await block.findByText('The price was seen 9 days ago.')).toBeTruthy()
    expect(block.getByText('Dell monitor S2721').closest('li')!.textContent).not.toMatch(/The price was seen/)
  })

  test('the message is chosen in Settings, Alerts from a list, and its tag leads to the brief', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/alerts')
    const every = await main().findByRole('radio', { name: 'Every morning' })
    expect((every as HTMLInputElement).checked).toBe(true)
    // The text of the message names no link: the app runs on this computer only.
    expect(main().getByText('The first line of each part. In the app it links to the brief. Nothing is sent on a day when nothing changed.')).toBeTruthy()
    await user.click(main().getByRole('radio', { name: 'Monday morning' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/shops/settings' && (x.body as ShopSettings).brief === 'week')).toBe(true))
    expect(main().getByText('Money brief', { selector: 'span' })).toBeTruthy()
    expect(main().getByRole('link', { name: 'Money brief, today' }).getAttribute('href')).toBe('/brief')
  })
})
