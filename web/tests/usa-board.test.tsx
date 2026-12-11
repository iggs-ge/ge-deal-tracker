import type { QueryClient } from '@tanstack/react-query'
import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import type { AppSettings, DashboardUsaDto, LandedDto, LandedPartDto } from '../src/api/types'
import { IPHONE_ID, LEGO_ID } from '../dev/mockShops'
import { groupsOf } from '../src/lib/landedGroups'
import { renderApp } from './renderApp'

// Dashboards, USA vs Georgia (docs/PLAN_0.12.md, section 12, and 15.1 test 12): the landed price of a paired eBay offer against the cheapest Georgian
// shop, in eBay's order, every part shown; with the USA off or no key, Cost of a US price in its place.

const main = () => within(screen.getByRole('main'))
const json = { 'Content-Type': 'application/json' }

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

/** The USA and eBay on, as in Settings, and the owner's "Same" for the made-up LEGO set and iPhone, through the mock behind fetch. */
async function bothSaid(client: QueryClient) {
  const settings = (await (await fetch('/api/settings')).json()) as AppSettings
  await fetch('/api/settings', {
    method: 'PUT',
    headers: json,
    body: JSON.stringify({
      ...settings,
      markets: ['GE', 'US'],
      approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } },
    }),
  })
  await fetch('/api/sources/ebay-us/rules', {
    method: 'POST',
    headers: json,
    body: JSON.stringify({ answer: 'read' }),
  })
  await fetch('/api/keys/ebay-us', {
    method: 'PUT',
    headers: json,
    body: JSON.stringify({ fields: { AppId: 'app', CertId: 'cert' } }),
  })
  await fetch('/api/sources/ebay-us', {
    method: 'PUT',
    headers: json,
    body: JSON.stringify({ enabled: true, dailyPageLimit: 400 }),
  })
  await fetch('/api/abroad/same/join', {
    method: 'POST',
    headers: json,
    body: JSON.stringify({
      productId: IPHONE_ID,
      usKey: 'device:apple|phones|15|memory=128',
    }),
  })
  await fetch('/api/abroad/same/join', {
    method: 'POST',
    headers: json,
    body: JSON.stringify({ productId: LEGO_ID, usKey: 'ebay-epid:2316580415' }),
  })
  await client.invalidateQueries()
}

const part = (x: Partial<LandedPartDto> & Pick<LandedPartDto, 'part' | 'gel'>): LandedPartDto => ({
  name: x.part,
  usd: null,
  from: 'official',
  estimate: false,
  why: '',
  ...x,
})

describe('the parts in 4 groups', () => {
  test('the groups add up to the parts, in a fixed order, and a group at 0 ₾ stays for the table', () => {
    const landed = {
      totalGel: 2006.29,
      parts: [
        part({ part: 'item', gel: 1629.24 }),
        part({ part: 'usShipping', gel: 0 }),
        part({ part: 'freight', gel: 12.9, estimate: true }),
        part({ part: 'insurance', gel: 0.01 }),
        part({ part: 'duty', gel: 0 }),
        part({ part: 'vat', gel: 295.58 }),
        part({ part: 'usTax', gel: 0 }),
        part({ part: 'stateFee', gel: 26 }),
        part({ part: 'clearance', gel: 42.56 }),
      ],
    } as LandedDto
    const groups = groupsOf(landed)
    expect(groups.map((x) => [x.group, x.gel, x.estimate])).toEqual([
      ['price', 1629.24, false],
      ['transport', 12.91, true],
      ['taxes', 295.58, false],
      ['fees', 68.56, false],
    ])
    expect(Math.round(groups.reduce((sum, x) => sum + x.gel * 100, 0))).toBe(200_629)
    // A group with no part at all is not a row; a group of parts at 0 ₾ is.
    expect(
      groupsOf({
        ...landed,
        parts: [part({ part: 'item', gel: 10 }), part({ part: 'duty', gel: 0 })],
      }).map((x) => x.group),
    ).toEqual(['price', 'taxes'])
  })
})

describe('USA vs Georgia', () => {
  test('with the USA off it says so, what it needs, and Cost of a US price works in its place', async () => {
    const user = userEvent.setup()
    renderApp('/dashboards/usa?source=ebay-us', 'full', (url, answer) => {
      if (url === '/api/settings') (answer as AppSettings).markets = ['GE']
      if (url.startsWith('/api/dashboards/usa')) (answer as DashboardUsaDto).marketOn = false
    })
    expect(await main().findByText('The USA is off', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByText(/^Switch the USA on in Settings, Markets\./)).toBeTruthy()
    expect(main().getByRole('link', { name: 'Settings, Markets' }).getAttribute('href')).toBe('/settings')
    expect(main().getByRole('heading', { name: 'Cost of a US price' })).toBeTruthy()
    await user.type(await main().findByLabelText('Price in the US shop'), '629')
    expect(main().getByRole('button', { name: 'Count' })).toBeTruthy()
    expect(main().queryByRole('group', { name: 'Choose what to compare' })).toBeNull()
    expect(document.title).toMatch(/^USA vs Georgia/)
  })

  test('with the USA on and no key: "No key yet", a link to the eBay card, and Cost of a US price', async () => {
    renderApp('/dashboards/usa?source=ebay-us')
    expect(await main().findByText('No key yet', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('link', { name: 'eBay in Sources of the USA' }).getAttribute('href')).toBe('/settings/sites?market=US')
    expect(await main().findByLabelText('Price in the US shop')).toBeTruthy()
  })

  test("rows are in eBay's order, each with the difference, both prices with their age, and every landed part", async () => {
    const { client } = renderApp('/dashboards/usa?source=ebay-us')
    await bothSaid(client)
    const list = await main().findByRole('heading', { name: 'Landed to resell against the cheapest Georgian shop' }, { timeout: 10_000 })
    const rows = within(list.closest('section')!)
      .getAllByRole('listitem')
      .filter((x) => x.querySelector('h4'))
    // Search 1 (the LEGO set) before search 3 (the iPhone): eBay's order, not the size of the difference.
    expect(rows.map((x) => x.querySelector('h4')!.textContent)).toEqual(["LEGO Disney Maleficent's Dragon Form 43240", 'Apple iPhone 15 128GB Black'])
    const phone = within(rows[1])
    expect(phone.getByText(/^[\d,.]+ ₾ less than the cheapest Georgian shop \(−\d+(\.\d)?%\)$/)).toBeTruthy()
    expect(phone.getByText(/^Landed in Tbilisi: [\d,.]+ ₾$/)).toBeTruthy()
    expect(phone.getByText(/^629(\.00)? \$ on eBay, seen .+, may be shown until .+$/)).toBeTruthy()
    expect(phone.getByText(/^Cheapest Georgian shop: 2,399\s₾ at Teqnopolisi$/)).toBeTruthy()
    expect(phone.getByText(/^seen /)).toBeTruthy()
    expect(
      phone.getByRole('img', {
        name: /^Apple iPhone 15 128GB Black: landed [\d,.]+ ₾, cheapest Georgian shop 2,399\s₾$/,
      }),
    ).toBeTruthy()
    // Every part of the landed price, with "estimate" where it is one, and the total.
    const table = within(phone.getByRole('table', { name: 'Parts of the landed price' }))
    // The 4 groups with their sums are always there; each part is one click away.
    expect(table.getByRole('rowheader', { name: /^US price [\d,.]+ ₾/ })).toBeTruthy()
    expect(table.queryByRole('rowheader', { name: 'VAT' })).toBeNull()
    await userEvent.setup().click(phone.getByRole('button', { name: 'Every part' }))
    expect(phone.getByRole('button', { name: 'Every part' }).getAttribute('aria-expanded')).toBe('true')
    const answer = (await (await fetch('/api/dashboards/usa?source=ebay-us')).json()) as DashboardUsaDto
    const landed = answer.rows.find((x) => x.productId === IPHONE_ID)!.landed!
    for (const x of landed.parts) expect(table.getByRole('rowheader', { name: x.name })).toBeTruthy()
    expect(table.getAllByText('estimate')).toHaveLength(landed.parts.filter((x) => x.estimate).length)
    expect(table.getByRole('rowheader', { name: 'Landed in Tbilisi, to resell' })).toBeTruthy()
    // Best Buy's LEGO offer is paired by its maker code but is for display only: never a row.
    expect(main().queryByText('Data from Best Buy')).toBeNull()
    expect(
      main()
        .getAllByRole('link')
        .filter((x) => x.getAttribute('href')?.includes('/bestbuy/')),
    ).toEqual([])
    expect(main().getAllByRole('link', { name: /^Open on eBay/ })).toHaveLength(2)
    expect(main().getByText(/^Differences between asking prices with estimated costs, not profit\./)).toBeTruthy()
    expect(main().getByText('No history of US prices is kept: eBay allows only short copies.')).toBeTruthy()
    // Best Buy is only a choice of the source above, never in the rows.
    expect(within(list.closest('section')!).queryByText(/Best Buy/)).toBeNull()
    // The tiles count every row of the kind.
    expect(main().getByText('Paired products').parentElement!.textContent).toMatch(/^Paired products 2 of 4 eBay offers/)
  })

  test('the rows keep the order of the answer: the page never sorts them', async () => {
    const { client } = renderApp('/dashboards/usa?source=ebay-us', 'full', (url, answer) => {
      if (url.startsWith('/api/dashboards/usa')) (answer as DashboardUsaDto).rows.reverse()
    })
    await bothSaid(client)
    const list = await main().findByRole('heading', { name: 'Landed to resell against the cheapest Georgian shop' }, { timeout: 10_000 })
    const names = within(list.closest('section')!)
      .getAllByRole('heading', { level: 4 })
      .map((x) => x.textContent)
    expect(names).toEqual(['Apple iPhone 15 128GB Black', "LEGO Disney Maleficent's Dragon Form 43240"])
  })

  test('for your own use and a kind are choices of the address', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    const { client } = renderApp('/dashboards/usa?source=ebay-us', 'full', (url) => asked.push(url))
    await bothSaid(client)
    await main().findByRole('heading', { name: 'Landed to resell against the cheapest Georgian shop' }, { timeout: 10_000 })
    await user.click(main().getByRole('radio', { name: 'For my own use' }))
    expect(
      await main().findByRole('heading', {
        name: 'Landed for your own use against the cheapest Georgian shop',
      }),
    ).toBeTruthy()
    expect(asked).toContain('/api/dashboards/usa?source=ebay-us&use=own')
    const kind = within(main().getByRole('group', { name: 'Choose what to compare' })).getByLabelText('Kind')
    expect(
      within(kind)
        .getAllByRole('option')
        .map((x) => x.textContent),
    ).toEqual(['All kinds', 'Construction sets (1)', 'Mobile phones (1)'])
    await user.selectOptions(kind, 'phones')
    await waitFor(() =>
      expect(
        main()
          .getAllByRole('heading', { level: 4 })
          .map((x) => x.textContent),
      ).toEqual(['Apple iPhone 15 128GB Black']),
    )
    expect(asked).toContain('/api/dashboards/usa?source=ebay-us&use=own&kind=phones')
  })

  test('with eBay on but nothing paired it says to answer "Same in the USA?"', async () => {
    renderApp('/dashboards/usa?source=ebay-us', 'full', (url, answer) => {
      if (url.startsWith('/api/dashboards/usa'))
        Object.assign(answer as DashboardUsaDto, {
          ebay: {
            on: true,
            key: { set: true, workedAt: null, lastError: null, waits: null },
          },
          rows: [],
          total: 0,
        })
    })
    expect(await main().findByText('No US offer to set against Georgia now', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('link', { name: 'Answer "Same in the USA?"' }).getAttribute('href')).toBe('/settings/sites/unsorted?tab=usa')
  })

  test('a page past the end says so and leads back to the first page; the tiles stay', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    const { client } = renderApp('/dashboards/usa?source=ebay-us&page=3', 'full', (url) => asked.push(url))
    await bothSaid(client)
    expect(await main().findByText('No row on this page', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText('No US offer to set against Georgia now')).toBeNull()
    expect(main().getByText('Paired products').parentElement!.textContent).toMatch(/^Paired products 2/)
    await user.click(main().getByRole('button', { name: 'First page' }))
    expect(
      await main().findByRole('heading', {
        name: 'Landed to resell against the cheapest Georgian shop',
      }),
    ).toBeTruthy()
    expect(asked.filter((x) => x.startsWith('/api/dashboards/usa')).at(-1)).toBe('/api/dashboards/usa?source=ebay-us')
  })

  test('a kept kind with no row now says so and offers all kinds', async () => {
    const user = userEvent.setup()
    const { client } = renderApp('/dashboards/usa?source=ebay-us&kind=phones', 'full', (url, answer) => {
      if (url.startsWith('/api/dashboards/usa') && url.includes('kind=phones')) Object.assign(answer as DashboardUsaDto, { rows: [], total: 0 })
    })
    await bothSaid(client)
    expect(await main().findByText('No paired product of this kind now', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/^No eBay offer that may be shown now is paired/)).toBeNull()
    await user.click(main().getByRole('button', { name: 'All kinds' }))
    await waitFor(() => expect(main().getAllByRole('heading', { level: 4 })).toHaveLength(2))
  })

  test('the pager asks for the other page', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    // The mock has 2 rows: page 2 of 15 gets the rows of page 1 again.
    let kept: DashboardUsaDto['rows'] = []
    const { client } = renderApp('/dashboards/usa?source=ebay-us&page=2', 'full', (url, answer) => {
      asked.push(url)
      if (!url.startsWith('/api/dashboards/usa')) return
      const board = answer as DashboardUsaDto
      if (url === '/api/dashboards/usa?source=ebay-us') kept = board.rows
      Object.assign(board, {
        total: 15,
        rows: board.rows.length > 0 ? board.rows : kept,
      })
    })
    await bothSaid(client)
    await fetch('/api/dashboards/usa?source=ebay-us')
    await client.invalidateQueries()
    expect(await main().findByText('Page 2 of 2', {}, { timeout: 10_000 })).toBeTruthy()
    expect(asked).toContain('/api/dashboards/usa?source=ebay-us&page=2')
    await user.click(main().getByRole('button', { name: 'Previous' }))
    expect(await main().findByText('Page 1 of 2')).toBeTruthy()
  })

  test('a row without a landed total or a Georgian price says why, with no figure; a long name wraps', async () => {
    const name = 'A very long name '.repeat(12).trim()
    const { client } = renderApp('/dashboards/usa?source=ebay-us', 'full', (url, answer) => {
      if (!url.startsWith('/api/dashboards/usa')) return
      const [first, second] = (answer as DashboardUsaDto).rows
      if (!first || !second) return
      Object.assign(first, {
        name,
        landed: {
          ...first.landed!,
          totalGel: null,
          missing: 'no weight for this kind',
        },
        differenceGel: null,
        differencePct: null,
      })
      Object.assign(second, {
        georgia: null,
        differenceGel: null,
        differencePct: null,
      })
    })
    await bothSaid(client)
    const title = await main().findByRole('heading', { level: 4, name }, { timeout: 10_000 })
    expect(title.className).toContain('[overflow-wrap:anywhere]')
    const rows = main()
      .getAllByRole('heading', { level: 4 })
      .map((x) => within(x.closest('li')!))
    expect(rows[0].getByText('No landed total: no weight for this kind')).toBeTruthy()
    expect(rows[0].queryByRole('img')).toBeNull()
    expect(rows[0].queryByText(/less than the|more than the/)).toBeNull()
    expect(rows[1].getByText('No Georgian shop price seen in the last 7 days, so nothing to set it against.')).toBeTruthy()
    expect(rows[1].queryByText(/less than the|more than the/)).toBeNull()
  })

  test('the difference is said in whole percents (DESIGN.md, Wording)', async () => {
    const { client } = renderApp('/dashboards/usa?source=ebay-us', 'full', (url, answer) => {
      const first = (answer as DashboardUsaDto | undefined)?.rows?.[0]
      if (url.startsWith('/api/dashboards/usa') && first) Object.assign(first, { differenceGel: -16.43, differencePct: -5.5 })
    })
    await bothSaid(client)
    expect(await main().findByText('16.43 ₾ less than the cheapest Georgian shop (−6%)', {}, { timeout: 10_000 })).toBeTruthy()
  })

  test('without a dollar rate: the notice and Cost of a US price, with no choices', async () => {
    const { client } = renderApp('/dashboards/usa?source=ebay-us', 'full', (url, answer) => {
      if (url.startsWith('/api/dashboards/usa')) (answer as DashboardUsaDto).rateDay = null
    })
    await bothSaid(client)
    expect(await main().findByText('No dollar rate yet, so no landed price.', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('heading', { name: 'Cost of a US price' })).toBeTruthy()
    expect(main().queryByRole('group', { name: 'Choose what to compare' })).toBeNull()
    expect(main().queryByRole('heading', { level: 4 })).toBeNull()
  })

  test('the product page draws the landed price of today as one labelled line, never a US line over time', async () => {
    const { client } = renderApp(`/shops/products/${IPHONE_ID}`)
    const card = await main().findByRole('figure', { name: 'Price per shop' }, { timeout: 10_000 })
    // No key yet: no eBay offer may be shown, so no line.
    expect(within(card).queryByText(/^Dashed line:/)).toBeNull()
    await bothSaid(client)
    expect(await within(card).findByText(/^Dashed line: landed in Tbilisi to resell today, [\d,.]+ ₾, from eBay, seen .+\. No US price is kept, so it is not a line over time\.$/, {}, { timeout: 10_000 })).toBeTruthy()
    await waitFor(() => expect(card.querySelector('[data-us-landed]')?.textContent).toMatch(/^Landed today, eBay, seen /))
  })
})
