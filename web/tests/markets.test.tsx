import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import sourceFile from '../../src/GeDeals.Core/Abroad/abroad-sources.json' with { type: 'json' }
import { createMock } from '../dev/mock'
import type { AbroadOffersDto, AppSettings, ImportCostDto, KeyInputDto, SourceDto, StatusDto } from '../src/api/types'
import { IPHONE_ID } from '../dev/mockShops'
import { renderApp } from './renderApp'

// Markets and sources abroad (docs/PLAN_0.11.md, section 4): switches, the key in password fields only, and what is looked for in the USA.

const main = () => within(screen.getByRole('main'))
const dialog = () => within(screen.getByRole('dialog'))
const savedSettings = (changes: { method: string; url: string; body: unknown }[]) => changes.filter((x) => x.method === 'PUT' && x.url === '/api/settings').map((x) => x.body as AppSettings)

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

describe('markets in Settings', () => {
  test('switching the USA on the first time says what it needs before anything is saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings', 'empty')
    await user.click(await main().findByRole('switch', { name: 'Read USA' }))
    // Three short lines, the forwarder and a link to the long text (docs/PLAN_0.12.md, section 6, finding 12).
    expect(await dialog().findByText(/each with a key of your own. Until you add one, nothing is read there/)).toBeTruthy()
    expect(dialog().getByText(/asking prices, not sales/)).toBeTruthy()
    expect(await dialog().findByLabelText('Your forwarder')).toBeTruthy()
    expect(dialog().getByRole('link', { name: 'More about keys' }).getAttribute('href')).toBe('/settings/sites?market=US#keys')
    expect(dialog().queryByText(/which OneDrive copies to the cloud/)).toBeNull()
    expect(savedSettings(changes)).toEqual([])
    await user.click(dialog().getByRole('button', { name: 'Switch the USA on' }))
    await waitFor(() => expect(savedSettings(changes).map((x) => x.markets)).toEqual([['GE', 'US']]))
  })

  test('the first time, it says what works without any key; the hurdle of each source and where the key is kept are on the page of the US sources', async () => {
    const user = userEvent.setup()
    renderApp('/settings', 'empty')
    await user.click(await main().findByRole('switch', { name: 'Read USA' }))
    expect(await dialog().findByText(/Without any key, Cost of a US price already works/)).toBeTruthy()
    await user.click(dialog().getByRole('link', { name: 'More about keys' }))
    const keys = within(await main().findByRole('region', { name: 'About keys' }))
    expect(keys.getByText(/never make an account for you/)).toBeTruthy()
    expect(keys.getByText(/eBay: needs eBay's approval through its Partner Network first/)).toBeTruthy()
    expect(keys.getByText(/Best Buy: a free key, but only for a company e-mail address \(not Gmail or Yahoo\)/)).toBeTruthy()
    expect(keys.getByText(/which OneDrive copies to the cloud/)).toBeTruthy() // where the key really is (docs/PLAN_0.11.md, section 4.3)
    expect(keys.getByText(/backups\\program-0\.x\) copy it too/)).toBeTruthy()
  })

  test('Georgia off is confirmed first', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings')
    await user.click(await main().findByRole('switch', { name: 'Read Georgia' }))
    expect(await dialog().findByText(/No Georgian site or shop is read/)).toBeTruthy()
    expect(dialog().getByText(/ideas from the USA need current Georgian prices/)).toBeTruthy()
    await user.click(dialog().getByRole('button', { name: 'Cancel' }))
    expect(savedSettings(changes)).toEqual([])
    await user.click(main().getByRole('switch', { name: 'Read Georgia' }))
    await user.click(await dialog().findByRole('button', { name: 'Switch Georgia off' }))
    await waitFor(() => expect(savedSettings(changes).map((x) => x.markets)).toEqual([['US']]))
  })
})

describe('sources of the USA', () => {
  test('each card says its access and what it waits for; eBay waits for its approval and shows no key fields', async () => {
    renderApp('/settings/sites?market=US')
    expect(await main().findByRole('heading', { name: 'Abroad' })).toBeTruthy()
    expect(main().queryByRole('heading', { name: 'myauto.ge' })).toBeNull() // only the market chosen
    const ebay = within(main().getByRole('heading', { name: 'eBay' }).closest('div.flex.h-full') as HTMLElement)
    expect(ebay.getByText('Key after the source approves you')).toBeTruthy()
    expect(ebay.getAllByText("Needs eBay's approval")).not.toEqual([]) // on its tag and beside its switch
    expect(ebay.queryByLabelText('App ID (Client ID)')).toBeNull()
    const bestBuy = within(main().getByRole('heading', { name: 'Best Buy' }).closest('div.flex.h-full') as HTMLElement)
    expect(bestBuy.getByText('Free key, needs a company email')).toBeTruthy()
    expect(bestBuy.getByText(/^Your key worked/)).toBeTruthy()
  })

  test('a key is typed into a password field, sent once and not shown again', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?market=US')
    const card = within((await main().findByRole('heading', { name: 'Best Buy' })).closest('div.flex.h-full') as HTMLElement)
    const field = card.getByLabelText('API key') as HTMLInputElement
    expect(field.type).toBe('password')
    expect(card.getByText(/which OneDrive copies to the cloud/)).toBeTruthy()
    await user.type(field, 'made-up-key')
    await user.click(card.getByRole('button', { name: 'Save and try the key' }))
    expect(await card.findByText(/Your key works/)).toBeTruthy()
    expect(changes.filter((x) => x.url === '/api/keys/bestbuy').map((x) => (x.body as KeyInputDto).fields)).toEqual([{ ApiKey: 'made-up-key' }])
    expect((card.getByLabelText('API key') as HTMLInputElement).value).toBe('')
    expect(screen.queryByText('made-up-key')).toBeNull()
  })

  test('a key that works on a source still off says "Key works · Off" beside its switch, never only "Works"', async () => {
    renderApp('/settings/sites?market=US', 'full', (url, answer) => {
      if (url === '/api/sources') Object.assign((answer as SourceDto[]).find((x) => x.code === 'bestbuy')!, { enabled: false, health: 'ok' })
    })
    const card = within((await main().findByRole('heading', { name: 'Best Buy' })).closest('div.flex.h-full') as HTMLElement)
    expect(card.getByText('Key works · Off')).toBeTruthy()
    expect(card.queryByText('Works')).toBeNull()
    expect(card.getByText('Switch it on to read it.')).toBeTruthy()
    expect((card.getByRole('switch', { name: 'Read Best Buy' }) as HTMLInputElement).disabled).toBe(false)
  })

  test('Sites shows Georgia unless the USA is chosen', async () => {
    renderApp('/settings/sites')
    expect(await main().findByRole('heading', { name: 'myauto.ge' })).toBeTruthy()
    expect(main().queryByRole('heading', { name: 'eBay' })).toBeNull()
    expect((main().getByLabelText('Market') as HTMLSelectElement).value).toBe('GE')
  })

  test('a robots.txt closed to programs without a key is asked about in words of an API', async () => {
    renderApp('/settings/sites?market=US', 'full', (url, answer) => {
      if (url.startsWith('/api/sources') && Array.isArray(answer)) Object.assign((answer as SourceDto[]).find((x) => x.code === 'bestbuy') ?? {}, { needsYou: 'noRobots' })
    })
    const card = within((await main().findByRole('heading', { name: 'Best Buy' })).closest('div.flex.h-full') as HTMLElement)
    expect(card.getByText("api.bestbuy.com gives no robots.txt to programs without a key. The app never sends your key for it. May Best Buy's API be read without a robots.txt?")).toBeTruthy()
    expect(card.queryByText(/a page of the shop/)).toBeNull()
    expect(card.getByRole('button', { name: 'Yes, read it' })).toBeTruthy()
  })

  test('a refused key says the day and what to check', async () => {
    renderApp('/settings/sites?market=US', 'full', (url, answer) => {
      if (url.startsWith('/api/sources') && Array.isArray(answer)) {
        const ebay = (answer as SourceDto[]).find((x) => x.code === 'ebay-us')!
        Object.assign(ebay, { troubleSince: '2026-12-08', abroad: { ...ebay.abroad!, key: { set: true, workedAt: null, lastError: 'invalid_client', waits: null } } })
      }
    })
    const card = within((await main().findByRole('heading', { name: 'eBay' })).closest('div.flex.h-full') as HTMLElement)
    expect(card.getByText('eBay refused your key on 8 Dec 2026: invalid_client')).toBeTruthy()
    expect(card.getByText('Check the App ID and Cert ID.')).toBeTruthy()
  })

  test('answering the rules of a US source says it stays off until the key, never that it is on', async () => {
    const user = userEvent.setup()
    const { client } = renderApp('/settings/sites?market=US', 'today')
    const settings = (await (await fetch('/api/settings')).json()) as AppSettings
    await fetch('/api/settings', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...settings, markets: ['GE', 'US'] }) })
    await client.invalidateQueries()
    const card = within((await main().findByRole('heading', { name: 'Best Buy' }, { timeout: 10_000 })).closest('div.flex.h-full') as HTMLElement)
    await user.click(await card.findByRole('button', { name: 'They allow it' }))
    expect(await screen.findByText('Best Buy: rules answered. Add your key next; it stays off until you switch it on.')).toBeTruthy()
    expect(screen.queryByText('Best Buy is switched on.')).toBeNull()
  })

  test('a refused key says what to check and offers to try the same key, not that the site stopped us', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites?market=US')
    const card = within((await main().findByRole('heading', { name: 'Best Buy' })).closest('div.flex.h-full') as HTMLElement)
    await user.type(card.getByLabelText('API key'), 'bad-key-123')
    await user.click(card.getByRole('button', { name: 'Save and try the key' }))
    expect(await card.findByRole('button', { name: 'Try the same key again' })).toBeTruthy()
    expect(card.queryByText(/The site refused to answer us/)).toBeNull()
    expect(card.queryByRole('button', { name: 'Continue reading' })).toBeNull()
    expect(card.queryByText('Stopped by the site')).toBeNull()
    expect(card.queryByText('Stopped. Continue reading first')).toBeNull()
    expect(card.getAllByText(/^Best Buy refused your key on .+: HTTP 401$/).length).toBeGreaterThan(0)
    expect(card.getByText("Check the key and that you activated it from Best Buy's mail.")).toBeTruthy()
  })

  test('a US source cannot be switched on before its rules and key, and the switch says why', async () => {
    renderApp('/settings/sites?market=US')
    const ebay = await main().findByRole('switch', { name: 'Read eBay' })
    expect((ebay as HTMLButtonElement).disabled).toBe(true)
    expect(ebay.getAttribute('aria-describedby')).toBeTruthy()
    expect(document.getElementById(ebay.getAttribute('aria-describedby')!)?.textContent).toBe("Needs eBay's approval")
    expect((main().getByRole('switch', { name: 'Read Best Buy' }) as HTMLButtonElement).disabled).toBe(false) // on: it can always be switched off
  })

  test('the key fields ask the browser not to remember them', async () => {
    renderApp('/settings/sites?market=US')
    const card = within((await main().findByRole('heading', { name: 'Best Buy' })).closest('div.flex.h-full') as HTMLElement)
    const field = card.getByLabelText('API key')
    expect(field.getAttribute('autocomplete')).toBe('off')
    expect(field.getAttribute('data-1p-ignore')).not.toBeNull()
    expect(field.getAttribute('data-lpignore')).toBe('true')
  })

  test('with the USA chosen, the latest runs are of its sources only', async () => {
    renderApp('/settings/sites?market=US')
    expect(await main().findByRole('heading', { name: 'eBay' })).toBeTruthy()
    const runs = within((await main().findByRole('heading', { name: 'Latest runs' })).closest('section') as HTMLElement)
    expect([...(runs.getByLabelText('Site') as HTMLSelectElement).options].map((x) => x.text)).toEqual(['All sites', 'eBay', 'Best Buy'])
    await waitFor(() => expect(runs.queryByText('myauto.ge')).toBeNull())
    expect(await runs.findByText('Nothing has run yet')).toBeTruthy()
    cleanup()
    renderApp('/settings/sites')
    const georgian = within((await main().findByRole('heading', { name: 'Latest runs' }, { timeout: 10_000 })).closest('section') as HTMLElement)
    expect(await georgian.findAllByText('myauto.ge')).not.toEqual([])
    expect([...(georgian.getByLabelText('Site') as HTMLSelectElement).options].map((x) => x.text)).not.toContain('eBay')
  })

  test('the day of the approval is written as the app writes days', async () => {
    const { client } = renderApp('/settings/sites?market=US')
    const settings = (await (await fetch('/api/settings')).json()) as AppSettings
    await fetch('/api/settings', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...settings, approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } } }) })
    await client.invalidateQueries()
    const card = within((await main().findByRole('heading', { name: 'eBay' })).closest('div.flex.h-full') as HTMLElement)
    // Next to the date field, as every date field writes it (docs/PLAN_0.12.md, section 6, finding 16).
    expect(await card.findByText('1 Dec 2026')).toBeTruthy()
  })

  test('the approval is chosen from a list', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?market=US')
    const card = within((await main().findByRole('heading', { name: 'eBay' })).closest('div.flex.h-full') as HTMLElement)
    await user.selectOptions(await card.findByLabelText('Approval'), 'approved')
    await waitFor(() => expect(savedSettings(changes).at(-1)?.approvals['ebay-us']?.state).toBe('approved'))
    expect(savedSettings(changes).at(-1)?.approvals['ebay-us']?.on).toMatch(/^\d{4}-\d{2}-\d{2}$/)
  })
})

describe('what to look for in the USA', () => {
  test('every line says what each source is asked, and a line of the ideas can be paused but not removed', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/abroad')
    expect(await main().findByText(/^Best Buy is asked for model 43240 by LEGO/)).toBeTruthy()
    expect(main().getByText(/^eBay is asked for LEGO 43240/)).toBeTruthy()
    const idea = (main().getByText('Apple iPhone 15 128 GB').closest('li') as HTMLElement)
    expect(within(idea).queryByRole('button', { name: 'Remove' })).toBeNull()
    await user.click(within(idea).getByRole('button', { name: 'Pause' }))
    await waitFor(() => expect(changes.some((x) => x.method === 'PUT' && x.url === '/api/abroad/searches/3')).toBe(true))
  })

  test('the page says who reads, and each card how often and for how long its offers are shown', async () => {
    renderApp('/settings/abroad')
    expect(await main().findByText(/^Read by Best Buy through its official API,/)).toBeTruthy()
    expect(main().getByText(/It is not the whole US market\./)).toBeTruthy()
    cleanup()
    renderApp('/settings/sites?market=US')
    expect(await main().findByRole('heading', { name: 'eBay' })).toBeTruthy()
    expect(main().getByText('Reads only the lines of What to look for in the USA, each every 6 hours, through its official API. Its offers are shown 6 hours and deleted after 24 hours.')).toBeTruthy()
    expect(main().getByText(/each every 24 hours, through its official API\. Its offers are shown 24 hours and deleted after 48 hours\./)).toBeTruthy()
  })

  test('Read now asks once, and a paused line has no Read now', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/abroad')
    const lego = (await main().findByText("LEGO Disney Maleficent's Dragon 43240")).closest('li') as HTMLElement
    await user.click(within(lego).getByRole('button', { name: 'Read now' }))
    await waitFor(() => expect(changes.filter((x) => x.url === '/api/abroad/searches/1/now').map((x) => x.method)).toEqual(['POST']))
    expect(await screen.findByText('It is read next, within the calls of today.')).toBeTruthy()
    const paused = main().getByText('dyson v15').closest('li') as HTMLElement
    expect(within(paused).queryByRole('button', { name: 'Read now' })).toBeNull()
  })

  test('the offers of a line: Best Buy cheapest landed first, with its words, its link, the age and the landed price', async () => {
    const user = userEvent.setup()
    renderApp('/settings/abroad')
    const lego = (await main().findByText("LEGO Disney Maleficent's Dragon 43240")).closest('li') as HTMLElement
    await user.click(within(lego).getByRole('button', { name: 'Offers' }))
    expect(await within(lego).findByText('Best Buy · the cheapest landed first')).toBeTruthy()
    expect(within(lego).getAllByText('Data from Best Buy')).toHaveLength(2)
    const links = within(lego).getAllByRole('link', { name: /Open on Best Buy/ })
    expect(links.map((x) => x.getAttribute('href'))).toEqual(['https://example.com/bestbuy/9002', 'https://example.com/bestbuy/9001']) // 44.99 $ lands cheaper than 47.99 $
    expect(within(lego).getAllByText(/^about .+ ₾ in Tbilisi to resell$/)).toHaveLength(2)
    expect(within(lego).getAllByText(/^Seen on Best Buy .+ · may be shown until /)).toHaveLength(2)
    expect(within(lego).getByText(/From your searches in the USA, not from all of the USA\./)).toBeTruthy()
    expect(within(lego).getByText(/We cannot say: eBay and Best Buy allow only short copies/)).toBeTruthy()
  })

  test('an offer without a weight says so, and one older than allowed is not shown', async () => {
    const user = userEvent.setup()
    renderApp('/settings/abroad')
    const sony = (await main().findByText('Headphones, Sony')).closest('li') as HTMLElement
    await user.click(within(sony).getByRole('button', { name: 'Offers' }))
    expect(await within(sony).findByText('Weight not known: choose it')).toBeTruthy()
    expect(within(sony).getByText(/1 older offer is not shown: eBay allows 6 hours, Best Buy 24 hours\./)).toBeTruthy()
    expect(within(sony).queryByText(/WH-CH720N/)).toBeNull()
  })

  test('How we count of an offer names the source of the item', async () => {
    const user = userEvent.setup()
    renderApp('/settings/abroad')
    const lego = (await main().findByText("LEGO Disney Maleficent's Dragon 43240")).closest('li') as HTMLElement
    await user.click(within(lego).getByRole('button', { name: 'Offers' }))
    await user.click((await within(lego).findAllByRole('button', { name: 'How we count' }))[0])
    expect(await dialog().findByText('From Best Buy', { selector: 'span' })).toBeTruthy()
    expect(dialog().getByText('Data from Best Buy')).toBeTruthy()
    expect(dialog().getByText(/^Landed in Tbilisi, to resell: /)).toBeTruthy()
  })

  test('words are added with their conditions and price', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/abroad')
    await user.click(await main().findByRole('radio', { name: 'Words' }))
    await user.type(main().getByRole('textbox', { name: 'Words' }), 'kindle paperwhite')
    await user.click(main().getByRole('checkbox', { name: 'Refurbished' }))
    await user.click(main().getByRole('button', { name: 'Add' }))
    await waitFor(() =>
      expect(changes.filter((x) => x.method === 'POST' && x.url === '/api/abroad/searches').map((x) => x.body)).toEqual([
        { productId: null, kind: null, brand: null, words: 'kindle paperwhite', conditions: ['new', 'refurbished'], maxUsd: null, source: null },
      ]),
    )
    expect(await main().findByText('kindle paperwhite')).toBeTruthy()
  })

  test('with the USA off it says so', async () => {
    renderApp('/settings/abroad', 'empty')
    expect(await main().findByText(/The USA is switched off in Settings/)).toBeTruthy()
  })

  // Text queries: role queries over a whole product page are slow in the full suite.
  test('a product page asks nothing about the USA while the USA is off', async () => {
    const asked: string[] = []
    renderApp('/shops/products/9', 'full', (url, answer) => {
      asked.push(url)
      if (url === '/api/settings') (answer as AppSettings).markets = ['GE']
    })
    expect(await main().findByText('I saw another price')).toBeTruthy()
    await waitFor(() => expect(asked).toContain('/api/settings'))
    expect(main().queryByText('Look in the USA')).toBeNull()
    expect(asked.filter((x) => x.startsWith('/api/abroad'))).toEqual([])
  })

  test('a product looked for with nothing now names only the sources that can read', async () => {
    renderApp(`/shops/products/${IPHONE_ID}`)
    expect(await main().findByText(/^Nothing in the USA to show now\. Best Buy offers may be shown for 24 hours\./, {}, { timeout: 30_000 })).toBeTruthy()
    expect(main().queryByText(/eBay offers may be shown/)).toBeNull()
  })

  test('a product page offers to look in the USA while it is on', async () => {
    renderApp('/shops/products/9')
    expect(await main().findByText('Look in the USA', {}, { timeout: 30_000 })).toBeTruthy() // the product page is slow to settle in a loaded full run
  })
})

// The mock behind `npm run dev:mock` is played as the real app: its words, ages, stops and notes must be those of the server.
const ask = (mock: ReturnType<typeof createMock>, method: string, url: string, body?: unknown) => mock.handle(method, url, body).body as never

describe('the mock of the USA', () => {

  test('the steps and words of each source are those of abroad-sources.json', () => {
    const sources = ask(createMock('full'), 'GET', '/api/sources?market=US') as SourceDto[]
    for (const file of sourceFile.sources) {
      const card = sources.find((x) => x.code === file.code)!
      expect([card.abroad!.howTo, card.abroad!.says, card.abroad!.quota]).toEqual([file.howTo, file.says, file.quota])
    }
  })

  test('offers just read are minutes to hours old, inside the hours their source allows', () => {
    const offers = (ask(createMock('full'), 'GET', '/api/abroad/offers') as AbroadOffersDto).offers
    expect(offers.length).toBeGreaterThan(0)
    for (const x of offers) {
      expect(Date.now() - Date.parse(x.seenAt)).toBeLessThan(6 * 3_600_000)
      expect(Date.parse(x.shownUntil)).toBeGreaterThan(Date.now())
    }
  })

  test('a refused key stops the source at once, and is no "stopped, continue first" wait', () => {
    const mock = createMock('full')
    ask(mock, 'PUT', '/api/keys/bestbuy', { fields: { ApiKey: 'bad-key-123' } })
    const card = (ask(mock, 'GET', '/api/sources?market=US') as SourceDto[]).find((x) => x.code === 'bestbuy')!
    expect(card.abroad!.key.waits).toBeNull()
    expect(Date.now() - Date.parse(card.blockedAt!)).toBeLessThan(60_000)
  })

  test('the landed notes are those of the server: close to 300 ₾, and what is not counted', () => {
    const cost = ask(createMock('full'), 'POST', '/api/import/landed', { priceUsd: 102.13, shippingUsd: 0, kind: 'headphones', weightKg: null, boxCm: null }) as ImportCostDto
    expect(cost.own.exempt).toBe(true)
    expect(cost.own.notes).toContain('Close to 300 ₾: a heavier parcel, other shipping or the rate of the day of the declaration may make it taxed.')
    expect(cost.own.notes.some((x) => x.startsWith('Not counted: your bank or card converts at its own rate'))).toBe(true)
    expect(cost.resell.notes.some((x) => x.startsWith('Bought to resell'))).toBe(false) // said once, above the notes
  })

  test('eBay gives no weight, so a phone of eBay counts the weight of its kind as an estimate; one rate day everywhere', () => {
    const mock = createMock('full')
    const settings = ask(mock, 'GET', '/api/settings') as AppSettings
    ask(mock, 'PUT', '/api/settings', { ...settings, approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } } })
    ask(mock, 'PUT', '/api/keys/ebay-us', { fields: { AppId: 'app', CertId: 'cert' } })
    ask(mock, 'PUT', '/api/sources/ebay-us', { enabled: true, dailyPageLimit: 400 })
    const offers = ask(mock, 'GET', '/api/abroad/offers') as AbroadOffersDto
    const phone = offers.offers.find((x) => x.id === 9104)!
    expect(phone.estimates).toBeGreaterThan(0)
    const status = ask(mock, 'GET', '/api/status') as StatusDto
    const landed = (ask(mock, 'GET', '/api/abroad/offers/9104/landed') as ImportCostDto).resell
    expect([offers.rateDay, landed.rateDay]).toEqual([status.usdRateValidFrom, status.usdRateValidFrom])
  })
})
