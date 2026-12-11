import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test } from 'vitest'
import type { DashboardUsaDto } from '../src/api/types'
import { IPHONE_ID, LEGO_ID } from '../dev/mockShops'
import { renderApp } from './renderApp'

// US shops on product pages, in search, in "Same in the USA?" and on USA vs Georgia (docs/PLAN_0.14.md, section 7). The mock "full": the USA on, US shops
// read; LEGO 43240 at 3 made-up shops and the iPhone 15 at 2, all only proposed until the owner answers.

const main = () => within(screen.getByRole('main'))
const json = { 'Content-Type': 'application/json' }
const block = async (name: RegExp) => within((await main().findByRole('heading', { level: 2, name }, { timeout: 10_000 })).closest('section')!)

afterEach(cleanup)

describe('US shops on a product page', () => {
  test('proposals by LEGO number, cheapest landed first, each with its price, age and weight; Same pairs only that item', async () => {
    const { changes } = renderApp(`/shops/products/${LEGO_ID}`)
    const part = await block(/^US shops · from 3 shops$/)
    const items = part.getAllByRole('listitem')
    expect(items).toHaveLength(3)
    expect(items.map((x) => x.querySelector('p.font-medium')?.textContent)).toEqual([
      "LEGO Disney 43240 Maleficent's Dragon Form",
      "LEGO Disney Maleficent's Dragon Form 43240",
      'LEGO 43240 Disney Maleficent Dragon Form Building Kit',
    ])
    const first = within(items[0])
    expect(first.getByText('Same LEGO set number 43240')).toBeTruthy()
    expect(first.getByText('At Minifigs and More')).toBeTruthy()
    expect(first.getByText(/^seen /)).toBeTruthy()
    expect(first.getByText('Weight 0.68 kg, from the shop')).toBeTruthy()
    expect(first.getByRole('link', { name: /^Open in Minifigs and More/ })).toBeTruthy()
    expect(within(items[2]).getByText('No weight from the shop: the weight of its kind (estimate)')).toBeTruthy()
    expect(within(items[2]).getByText('was 59.99 $')).toBeTruthy()
    // Dollars with two decimals, or none when whole; "about" in whole lari.
    expect(within(items[2]).getByText(/^52\.50 \$/)).toBeTruthy()
    expect(first.getByText(/^about [\d,]+ ₾ in Tbilisi to resell$/)).toBeTruthy()
    expect(part.getByText(/^Asking prices, not sales\. US shops give no barcode: pairs rest on your answers\./)).toBeTruthy()
    first.getByRole('button', { name: 'Same' }).focus()
    await userEvent.keyboard('{Enter}')
    await waitFor(() => expect(changes).toContainEqual({ method: 'POST', url: '/api/abroad/same/join', body: { productId: LEGO_ID, usKey: 'minifigsandmore.com:70003' } }))
    // The keyboard stays on the line: it goes to the words that say the answer, with the date of this year without the year.
    await waitFor(() => expect(document.activeElement?.textContent).toMatch(/^You said it is the same on \d{1,2} [A-Z][a-z]{2}, \d\d:\d\d$/), { timeout: 5_000 })
    // The said line is set against the cheapest Georgian shop, as USA vs Georgia does.
    expect(await part.findByText(/^[\d,.]+ ₾ (less|more) than the cheapest Georgian shop \([−+]?\d+%\)$/)).toBeTruthy()
  })

  test('the answer buttons are 44px on a phone', async () => {
    renderApp(`/shops/products/${LEGO_ID}`)
    const part = await block(/^US shops · from 3 shops$/)
    for (const button of part.getAllByRole('button', { name: /^(Same|Not the same|Skip)$/ })) expect(button.className).toContain('max-lg:min-h-11')
  })

  test('says when no item is paired yet, and nothing at all while the USA is off', async () => {
    renderApp(`/shops/products/${IPHONE_ID}`, 'full', (url, answer) => {
      if (url === `/api/products/${IPHONE_ID}/us-shops`) Object.assign(answer as object, { lines: [], total: 0, shops: 0 })
    })
    const part = await block(/^US shops$/)
    expect(part.getByText(/^No US shop item is paired with this product yet\. \d+ shops are read\./)).toBeTruthy()
    // The next step: look for it in US shops.
    const look = part.getByRole('link', { name: /^Look in US shops for ".+"$/ })
    expect(look.getAttribute('href')).toMatch(/^\/shops\/find\?q=.+/)
    cleanup()
    renderApp(`/shops/products/${LEGO_ID}`, 'today')
    await main().findByRole('heading', { level: 1 }, { timeout: 10_000 })
    expect(main().queryByRole('heading', { level: 2, name: /^US shops/ })).toBeNull()
  })
})

describe('US shops elsewhere', () => {
  test('search shows items like the words, never as a pair', async () => {
    renderApp('/shops/find?q=maleficent')
    const part = within((await main().findByRole('heading', { level: 2, name: 'In US shops' }, { timeout: 10_000 })).closest('section')!)
    expect(part.getAllByRole('listitem')).toHaveLength(3)
    expect(part.queryByRole('button', { name: 'Same' })).toBeNull()
  })

  test('"Same in the USA?" lists US shop proposals, and an answer takes them away', async () => {
    renderApp('/settings/sites/unsorted?tab=usa')
    // US shops come first, with how many wait; eBay, with nothing to check, is one line under them.
    const heading = await main().findByRole('heading', { level: 2, name: 'US shops · 5 to check' }, { timeout: 10_000 })
    const part = within(heading.closest('section')!)
    const headings = main().getAllByRole('heading', { level: 2 }).map((x) => x.textContent)
    expect(headings.indexOf('US shops · 5 to check')).toBeLessThan(headings.indexOf('eBay'))
    expect(main().queryByText('Nothing to check')).toBeNull()
    await waitFor(() => expect(part.getAllByRole('button', { name: 'Same' })).toHaveLength(5))
    expect(part.getAllByText('Weight 0.7 kg, from the shop').length + part.getAllByText('Weight 0.5 kg, from the shop').length).toBe(2)
    const second = part.getAllByRole('button', { name: 'Same' })[1]
    part.getAllByRole('button', { name: 'Not the same' })[0].focus()
    await userEvent.keyboard('{Enter}')
    await waitFor(() => expect(part.getAllByRole('button', { name: 'Same' })).toHaveLength(4), { timeout: 5_000 })
    // The keyboard goes on with the next proposal.
    expect(document.activeElement).toBe(second)
  })

  test('USA vs Georgia starts with US shops: the cheapest landed of the shops said to be the same, from how many shops and how old', async () => {
    const { client } = renderApp('/dashboards/usa')
    for (const usKey of ['brickboxusa.com:70001', 'minifigsandmore.com:70003'])
      await fetch('/api/abroad/same/join', { method: 'POST', headers: json, body: JSON.stringify({ productId: LEGO_ID, usKey }) })
    await client.invalidateQueries()
    const list = await main().findByRole('heading', { name: 'Landed to resell against the cheapest Georgian shop' }, { timeout: 10_000 })
    const rows = within(list.closest('section')!)
      .getAllByRole('listitem')
      .filter((x) => x.querySelector('h4'))
    expect(rows).toHaveLength(1)
    const row = within(rows[0])
    expect(row.getByText('At Minifigs and More')).toBeTruthy()
    expect(row.getByText(/^The cheapest of 2 US shops; the oldest of their prices was seen .+$/)).toBeTruthy()
    expect(main().getByText('Paired products').parentElement!.textContent).toMatch(/^Paired products 1 from 2 US shops/)
    expect(main().getByText('Age of the US prices')).toBeTruthy()
    expect(main().getByText('US shop prices are asking prices, kept for 90 days. They are not sales.')).toBeTruthy()
    // Whole percents (DESIGN.md, Wording).
    expect(row.getByText(/ than the cheapest Georgian shop \([−+]?\d+%\)$/)).toBeTruthy()
    // The ages count calendar days, as the age stamp of each price does.
    const ages = main().getByText('Age of the US prices').closest('div')!.parentElement!.textContent!
    const oldest = row.getByText(/^The cheapest of 2 US shops; the oldest of their prices was seen .+$/).textContent!.match(/(\d+) days ago$/)?.[1]
    if (oldest) expect(ages).toMatch(new RegExp(`to ${oldest} days`))
    expect(main().getByRole('radio', { name: 'US shops' })).toBeTruthy()
    const answer = (await (await fetch('/api/dashboards/usa')).json()) as DashboardUsaDto
    expect(answer.source).toBe('us-shops')
    expect(answer.shops).toBe(2)
  })

  test('an idea from a US shop says from when US shop prices are kept, not that none are', async () => {
    const { client } = renderApp('/resell/usa')
    await fetch('/api/abroad/same/join', { method: 'POST', headers: json, body: JSON.stringify({ productId: IPHONE_ID, usKey: 'device:apple|phones|15|memory=128' }) })
    await client.invalidateQueries()
    expect(await main().findByText(/^Is this low for the USA\? Too early to say: US shop prices start on \d{1,2} [A-Z][a-z]{2}\.$/, {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/we keep no history of US prices/)).toBeNull()
  })

  test('USA vs Georgia with US shops and nothing paired leads to "Same in the USA?"', async () => {
    renderApp('/dashboards/usa')
    expect(await main().findByText('No US shop item to set against Georgia now', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('link', { name: 'Answer "Same in the USA?"' })).toBeTruthy()
  })

  test('Sites of the USA lists the US shops', async () => {
    renderApp('/settings/sites?market=US')
    expect(await main().findByRole('heading', { level: 2, name: 'US shops' }, { timeout: 10_000 })).toBeTruthy()
  })
})
