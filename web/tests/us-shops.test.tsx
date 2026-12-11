import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import { renderApp } from './renderApp'

// US shops (docs/PLAN_0.14.md, sections 6.5, 7.6 and 9). The mock "full": the USA on, "Read US shops" on, 146 made-up shops, 1,764 requests today.
// "today": the USA off, no US shop yet.

const main = () => within(screen.getByRole('main'))
const section = async () => within((await main().findByRole('heading', { level: 2, name: 'US shops' })).closest('section')!)

describe('Settings, US shops', () => {
  test('says the limits in numbers, the name it uses and what is never read', async () => {
    renderApp('/settings')
    const part = await section()
    // The limits, and what the pauses between requests really allow (finding of the review of 0.14).
    expect(await part.findByText('At least 15 seconds between two requests, one at a time · at most 20 pages a shop a day · 250 requests an hour · 6,000 a day (the pauses allow about 4,374) · each shop again after 7 days')).toBeTruthy()
    expect(part.getByText('It names itself "GeDealTracker/0.14 (personal price reader; obeys robots.txt)" and obeys robots.txt.')).toBeTruthy()
    expect(part.getByText('Never read: Amazon, Walmart, Target, eBay, Best Buy.')).toBeTruthy()
    expect(part.getByText("Read by your decision of 11 Dec 2026; Shopify's standard terms forbid it. The risk is yours.")).toBeTruthy()
    expect(part.getByRole('switch', { name: 'Read US shops' }).getAttribute('aria-checked')).toBe('true')
    expect(part.getByText(/^On\. One shop at a time\. \d+ read now\.$/)).toBeTruthy()
  })

  test('the link to all US shops opens Data health of the USA, not another page', async () => {
    renderApp('/settings')
    const part = await section()
    expect((await part.findByRole('link', { name: /^See all 146 US shops in Data health$/ })).getAttribute('href')).toBe('/dashboards/data?market=US#us-shops')
  })

  test('switching on asks first, with the limits and the risk, and only then saves', async () => {
    const { changes } = renderApp('/settings', 'today', (url, answer) => {
      if (url === '/api/us-shops/summary') Object.assign(answer as object, { marketOn: true })
    })
    const part = await section()
    await userEvent.click(await part.findByRole('switch', { name: 'Read US shops' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Read US shops?' }))
    expect(dialog.getByText(/at most 20 pages a shop a day, 250 requests an hour and 6,000 a day over all shops/)).toBeTruthy()
    expect(dialog.getByText(/It is never tried another way\./)).toBeTruthy()
    expect(dialog.getByText(/reading pauses until tomorrow; after 3 such days it switches itself off\./)).toBeTruthy()
    expect(dialog.getByText('Amazon, Walmart, Target, eBay and Best Buy are never read this way.')).toBeTruthy()
    expect(dialog.getByText("Read by your decision of 11 Dec 2026; Shopify's standard terms forbid it. The risk is yours.")).toBeTruthy()
    expect(changes).toEqual([])
    await userEvent.click(dialog.getByRole('button', { name: 'Switch US shops on' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'PUT', url: '/api/settings/us-shops', body: { on: true, groups: {}, leftOutKinds: [] } }]))
  })

  test('cannot be switched on while the USA is off', async () => {
    renderApp('/settings', 'today')
    const part = await section()
    const toggle = await part.findByRole('switch', { name: 'Read US shops' })
    expect(toggle.hasAttribute('disabled')).toBe(true)
    expect(part.getByText('Switch the USA on first.')).toBeTruthy()
  })

  test('a type of shop can be switched off and given another most', async () => {
    const { changes } = renderApp('/settings')
    const part = await section()
    await userEvent.click(await part.findByText('Types of shop'))
    await userEvent.click(part.getByRole('switch', { name: 'Read Toys and LEGO' }))
    await waitFor(() => expect(changes.at(-1)?.body).toMatchObject({ on: true, groups: { toys: { on: false, most: 600 } } }))
    // The words say it, not only the switch: a toast, and the line of the type.
    expect(await screen.findByText('Toys and LEGO shops switched off')).toBeTruthy()
    // Clothes and shoes was off already.
    await waitFor(() => expect(part.getAllByText(/^Off: not read · \d+ kept$/)).toHaveLength(2), { timeout: 5_000 })
    await userEvent.selectOptions(part.getByRole('combobox', { name: 'Most shops of Cameras' }), '500')
    await waitFor(() => expect(changes.at(-1)?.body).toMatchObject({ groups: { cameras: { on: true, most: 500 } } }))
  })
})

describe('US shops are counted where the USA is', () => {
  test('Settings, Markets and Home name the US shops read, beside eBay and Best Buy', async () => {
    renderApp('/settings')
    const markets = within((await main().findByRole('heading', { level: 2, name: 'Markets' }, { timeout: 10_000 })).closest('section')!)
    expect(await markets.findByText(/ · \d+ US shops read$/)).toBeTruthy()
    cleanup()
    renderApp('/')
    expect(await main().findByText(/^USA: .*; \d+ US shops read\.$/, {}, { timeout: 10_000 })).toBeTruthy()
  })

  test('Sites of the USA says that US shops are read from their price lists', async () => {
    renderApp('/settings/sites?market=US')
    expect(await main().findByText('eBay and Best Buy are read through their official APIs. US Shopify shops are read from their public price lists (see US shops below).', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/No site is scraped/)).toBeNull()
  })

  test('with US shops switched off, it says that the prices kept stay until 90 days old', async () => {
    renderApp('/settings', 'full', (url, answer) => {
      if (url === '/api/settings/us-shops') Object.assign(answer as object, { on: false })
    })
    expect(await (await section()).findByText('Prices already kept stay on the screens until they are 90 days old.')).toBeTruthy()
  })
})

describe('Data health, US shops', () => {
  test('counts the requests against 6,000 a day and 250 an hour, and the shops by state', async () => {
    renderApp('/dashboards/data?market=US')
    const part = await section()
    expect(await part.findByText('Requests today')).toBeTruthy()
    expect(part.getByText('of 6,000 allowed')).toBeTruthy()
    expect(part.getByText('of 250 allowed')).toBeTruthy()
    // Every shop is in one of the numbers: they add up to 146.
    const line = part.getByText(/^146 shops: \d+ kept, \d+ of them read in the last 7 days\. \d+ refused us, \d+ password page, robots\.txt forbids \d+, \d+ not checked yet, \d+ left out \(not Shopify, not in dollars, too small or other goods\), 1 stopped by you\.$/).textContent!
    const [, kept, , , refused, password, robots, waiting, other, off] = line.match(/\d+/g)!.map(Number)
    expect(kept + refused + password + robots + waiting + other + off).toBe(146)
    // US shops come first: they hold the US prices; eBay and Best Buy keep counts only.
    const headings = main().getAllByRole('heading', { level: 2 }).map((x) => x.textContent)
    expect(headings.indexOf('US shops')).toBeLessThan(headings.indexOf('eBay and Best Buy'))
    expect(part.getByText('On. One shop at a time.')).toBeTruthy()
  })

  test('the table is paged and filtered, a refused shop has no button, and a stopped one can be read again', async () => {
    const { changes } = renderApp('/dashboards/data?market=US')
    const part = await section()
    const table = within(await part.findByRole('region', { name: 'US shops and their state' }))
    expect(table.getAllByRole('row')).toHaveLength(21)
    expect(within(part.getByRole('combobox', { name: 'State' })).getByRole('option', { name: 'Moved' })).toBeTruthy()
    await userEvent.selectOptions(part.getByRole('combobox', { name: 'State' }), 'refused')
    await waitFor(() => expect(within(part.getByRole('region', { name: 'US shops and their state' })).getAllByRole('row').length).toBeLessThan(21))
    const refused = within(part.getByRole('region', { name: 'US shops and their state' }))
    expect(refused.getAllByText('Refused: HTTP 430 (too many requests)').length).toBeGreaterThan(0)
    expect(refused.queryByRole('button')).toBeNull()

    // A shop of a type switched off (Clothes and shoes) says so beside its state.
    await userEvent.selectOptions(part.getByRole('combobox', { name: 'State' }), 'ok')
    await userEvent.selectOptions(part.getByRole('combobox', { name: 'Type' }), 'fashion')
    expect((await part.findAllByText('Its type is switched off')).length).toBeGreaterThan(0)
    await userEvent.selectOptions(part.getByRole('combobox', { name: 'Type' }), '')

    await userEvent.selectOptions(part.getByRole('combobox', { name: 'State' }), 'off')
    const again = await part.findByRole('button', { name: /^Read again / })
    await userEvent.click(again)
    await waitFor(() => expect(changes.at(-1)).toMatchObject({ method: 'POST', url: '/api/us-shops/5/on' }))
  })

  test('says so when no US shop is on the list', async () => {
    renderApp('/dashboards/data?market=US', 'today')
    expect(await (await section()).findByText('No US shop is on the list yet.')).toBeTruthy()
  })
})

describe('the list of US shops (docs/PLAN_0.14.md, section 6)', () => {
  test('a file of hosts is sent as a form with "Keep only Shopify addresses", and the answer says what was kept and left out', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings')
    const part = await section()
    await user.click(await part.findByText('Add hosts', { selector: 'summary' }))
    const add = part.getByRole('button', { name: 'Add hosts' })
    expect(add.hasAttribute('disabled')).toBe(true)
    await user.upload(part.getByLabelText('Choose file'), new File(['domain,email\n' + 'shop-a.com,a@b.com\n'.repeat(500)], 'hosts.csv', { type: 'text/csv' }))
    expect(part.getByText(/^hosts\.csv \(10 KB\)$/)).toBeTruthy()
    await user.click(part.getByRole('checkbox', { name: /Keep only Shopify addresses/ }))
    await user.click(add)
    await waitFor(() => expect(changes.at(-1)).toMatchObject({ method: 'POST', url: '/api/us-shops/import', body: { shopifyOnly: 'true', file: { name: 'hosts.csv' } } }))
    expect(await part.findByText(/^\d[\d,]* hosts wait for the DNS look-up and then the check\.$/)).toBeTruthy()
    expect(part.getByText(/^Left out: .*not in the USA by their address.*never read \(Amazon, Walmart, Target, eBay, Best Buy\)/)).toBeTruthy()
  })

  test('a file over 10 MB is refused before it is sent', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings')
    const part = await section()
    await user.click(await part.findByText('Add hosts', { selector: 'summary' }))
    const big = new File(['x'], 'big.csv', { type: 'text/csv' })
    Object.defineProperty(big, 'size', { value: 11 * 1024 * 1024 })
    await user.upload(part.getByLabelText('Choose file'), big)
    expect(part.getByText('This file is over 10 MB. Split it into smaller files.')).toBeTruthy()
    expect(part.getByRole('button', { name: 'Add hosts' }).hasAttribute('disabled')).toBe(true)
    expect(changes).toEqual([])
  })

  test('the check of the files shows how far it is, with the days left as an estimate', async () => {
    renderApp('/settings')
    const part = await section()
    expect(await part.findByText(/^Your host files: Checked \d[\d,]* of 126 · \d+ kept · about \d+ days? left \(estimate\)\.$/)).toBeTruthy()
    renderApp('/dashboards/data?market=US')
    expect(await screen.findByText(/^Your host files: Checked \d[\d,]* of 126 · \d+ kept · about \d+ days? left \(estimate\)\.$/)).toBeTruthy()
  })

  test('kinds of goods can be left out', async () => {
    renderApp('/settings')
    const part = await section()
    await userEvent.click(await part.findByText('Kinds of goods left out'))
    expect(part.getByText('Goods of these kinds are not kept from US shops, for example T-shirts or pins.')).toBeTruthy()
  })

  test('a shop of other goods says so in the table', async () => {
    renderApp('/dashboards/data?market=US')
    const part = await section()
    await userEvent.selectOptions(await part.findByRole('combobox', { name: 'State' }), 'otherGoods')
    expect((await part.findAllByText('Sells other goods')).length).toBeGreaterThan(0)
  })
})
