import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import type { BriefDto, ShopSettings } from '../src/api/types'
import { renderApp } from './renderApp'

// The money brief (docs/PLAN_0.9.md, sections 8.1 and 12.10) with the made-up data.

const main = () => within(screen.getByRole('main'))

describe('money brief', () => {
  test('the page has each part with its first facts, and never says profit', async () => {
    renderApp('/brief')
    expect(await screen.findByRole('heading', { level: 1, name: 'Money brief' })).toBeTruthy()
    const since = (await main().findByText(/^Since .+\. We see prices and stock, not sales\.$/)).textContent!.match(/^Since (.+?)\./)![1]
    expect(main().getByRole('heading', { name: /^New chances within 2,000.+ \(3\)/ })).toBeTruthy()
    expect(main().getByText(/^1,269.+ at Megasmart, 228.+ left over before costs \(no costs set\) if it sells for 1,600/)).toBeTruthy()
    // The doubt that the message and the budget carry, and the rest on the page of the budget.
    expect(main().getByText('A buyer can buy it at the cheaper shop too.')).toBeTruthy()
    expect(main().getByRole('link', { name: '1 more' }).getAttribute('href')).toBe('/resell/budget')
    expect(main().getByRole('heading', { name: 'What you hold (1)' })).toBeTruthy()
    expect(main().getByText(/^Shops now from 899.+ \(Zoommer\), below your break-even 1,107\.90.+ and below the 999.+ of the day you bought$/)).toBeTruthy()
    expect(main().getByRole('link', { name: 'Qari X12 128GB' }).getAttribute('href')).toBe('/flips#flip-6')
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

  test('on Home the block shows the first line of each part and leads to the page', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (url.startsWith('/api/brief')) (answer as BriefDto).holdings.push({ ...(answer as BriefDto).holdings[0], flipId: 7, title: 'Second phone' })
    })
    const block = within((await screen.findByRole('heading', { level: 2, name: 'Money brief' })).closest('section')!)
    expect(await block.findByText('Qari X12 128GB')).toBeTruthy()
    expect(block.queryByText('Second phone')).toBeNull()
    expect(block.getByText('What you hold (2)')).toBeTruthy()
    expect(block.getByRole('link', { name: 'Open the brief' }).getAttribute('href')).toBe('/brief')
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
