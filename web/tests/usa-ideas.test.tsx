import type { QueryClient } from '@tanstack/react-query'
import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import type { AppSettings, BudgetDto, ImportIdeaDto, ImportIdeasDto, NicheChoices } from '../src/api/types'
import { IPHONE_ID } from '../dev/mockShops'
import { renderApp } from './renderApp'

// Buy in the USA, sell in Georgia (docs/PLAN_0.11.md, section 8): the tab "From the USA", "Include the USA" in Spend my budget, and sign I of the niches.

const main = () => within(screen.getByRole('main'))
const json = { 'Content-Type': 'application/json' }

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

/** The USA and eBay on, as in Settings, and the owner's "Same" for the made-up iPhone, through the mock behind fetch. */
async function iphoneSaid(client: QueryClient, choices: Partial<NicheChoices> = {}, same = true) {
  const settings = (await (await fetch('/api/settings')).json()) as AppSettings
  await fetch('/api/settings', { method: 'PUT', headers: json, body: JSON.stringify({ ...settings, markets: ['GE', 'US'], approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } } }) })
  await fetch('/api/sources/ebay-us/rules', { method: 'POST', headers: json, body: JSON.stringify({ answer: 'read' }) })
  await fetch('/api/keys/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ fields: { AppId: 'app', CertId: 'cert' } }) })
  await fetch('/api/sources/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ enabled: true, dailyPageLimit: 400 }) })
  if (same) await fetch('/api/abroad/same/join', { method: 'POST', headers: json, body: JSON.stringify({ productId: IPHONE_ID, usKey: 'device:apple|phones|15|memory=128' }) })
  if (Object.keys(choices).length > 0) {
    const budget = (await (await fetch('/api/resell/budget')).json()) as { choices: NicheChoices }
    await fetch('/api/resell/niches/choices', { method: 'PUT', headers: json, body: JSON.stringify({ ...budget.choices, ...choices }) })
  }
  await client.invalidateQueries()
}

describe('From the USA', () => {
  test('an idea shows the landed cost with its estimates, the cheapest Georgian shop as the limit, and what speaks against it', async () => {
    const { client } = renderApp('/resell/usa')
    await iphoneSaid(client)
    const tabs = within(await screen.findByRole('navigation', { name: 'Buy to resell' }))
    // From the USA is under More, which says where you are.
    expect(await tabs.findByRole('button', { name: 'More: From the USA' })).toBeTruthy()
    const idea = within((await main().findByRole('link', { name: 'Apple iPhone 15 128GB Black' }, { timeout: 10_000 })).closest('article')!)
    expect(idea.getByText(/^629 \$ on eBay: about [\d,.]+ ₾ landed in Tbilisi to resell$/)).toBeTruthy()
    // The age of the US price and how long eBay allows showing it, and its condition (sections 8.1 and 8.4).
    expect(idea.getByText('New')).toBeTruthy()
    expect(idea.getByText(/^Seen on eBay .+ · may be shown until .+$/)).toBeTruthy()
    expect(main().getByText(/not profit\. You must find the buyer\.$/)).toBeTruthy()
    expect(idea.getByText(/^The cheapest Georgian shop: .*2,399.* at Teqnopolisi, seen /)).toBeTruthy()
    expect(idea.getByText(/^Sell for at most .*2,399.*, the price of that shop/)).toBeTruthy()
    expect(idea.getByText('No Georgian warranty')).toBeTruthy()
    expect(idea.getByText(/^The Georgian price is of today; your parcel arrives about /)).toBeTruthy()
    expect(idea.getByText('Customs may add up parcels of the same shop on the same flight')).toBeTruthy()
    expect(idea.getByText(/^Is this a low price for the USA\? We cannot say/)).toBeTruthy()
    expect(idea.getByText(/^Too early to say whether the Georgian price is its usual one: from /)).toBeTruthy()
    expect(idea.getByRole('button', { name: 'How we count' })).toBeTruthy()
    for (const word of ['profit', 'will sell', 'split'])
      expect(idea.queryAllByText(new RegExp(word, 'i')).filter((x) => !/not profit/i.test(x.textContent ?? ''))).toEqual([])
    // The US shop items said to be the same are compared too: 4 eBay offers and 2 of US shops.
    expect(main().getByText('US offers compared: 6, paired with a Georgian product: 1.')).toBeTruthy()
  })

  test('ideas name US shops and eBay, not eBay alone', async () => {
    renderApp('/resell/usa')
    expect(await main().findByText(/Only offers you said are the same count: US shops \(the cheapest landed of them\) and eBay/, {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/Only eBay offers count/)).toBeNull()
  })

  test('with US shops read and nothing paired it leads to "Same in the USA?" first', async () => {
    renderApp('/resell/usa')
    expect(await main().findByText(/^\d+ US shops are read, but no item of them is paired with a Georgian product yet\./, {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('link', { name: 'Answer "Same in the USA?" first' }).getAttribute('href')).toBe('/settings/sites/unsorted?tab=usa')
    expect(main().queryByText(/eBay is not read now/)).toBeNull()
  })

  test('with no US offer compared and no US shop read it says why eBay is not read, with a link to its card', async () => {
    renderApp('/resell/usa', 'full', (url, answer) => {
      if (url === '/api/us-shops/summary') Object.assign(answer as object, { on: false })
    })
    expect(await main().findByText("eBay is not read now: Needs eBay's approval.", {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('link', { name: 'eBay in Sources of the USA' }).getAttribute('href')).toBe('/settings/sites?market=US')
    expect(main().queryByText(/Same in the USA\?/)).toBeNull()
  })

  test('with US offers but no pair it links to "Same in the USA?"', async () => {
    const { client } = renderApp('/resell/usa')
    await iphoneSaid(client, {}, false)
    expect(await main().findByText('No US offer is paired with a Georgian product yet.', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByRole('link', { name: 'Answer "Same in the USA?" first' }).getAttribute('href')).toBe('/settings/sites/unsorted?tab=usa')
  })

  test('Careful has no idea from the USA, and says why', async () => {
    const user = userEvent.setup()
    const { client } = renderApp('/resell/usa')
    await iphoneSaid(client)
    await main().findByRole('link', { name: 'Apple iPhone 15 128GB Black' }, { timeout: 10_000 })
    await user.click(main().getByRole('radio', { name: 'Careful' }))
    expect(await main().findByText(/^Careful takes only pairs by a code that a shop prints/)).toBeTruthy()
    expect(await main().findByText('No idea from the USA now')).toBeTruthy()
    expect(main().getByText("1 not paired by a shop's code with a checked duty (Careful)")).toBeTruthy()
  })

  test('without a dollar rate it says so, and not that nothing is paired', async () => {
    const { client } = renderApp('/resell/usa', 'full', (url, answer) => {
      if (url.startsWith('/api/resell/import')) Object.assign(answer as ImportIdeasDto, { rateDay: null, ideas: [], total: 0, compared: 0, paired: 0, fellOut: [] })
    })
    await iphoneSaid(client)
    expect(await main().findByText('No dollar rate yet, so no landed price.', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/^No US offer is paired with a Georgian product yet/)).toBeNull()
    expect(main().queryByText(/^US offers compared:/)).toBeNull()
  })

  test('there is no tab and nothing is asked while the USA is off', async () => {
    const asked: string[] = []
    renderApp('/resell/usa', 'full', (url, answer) => {
      asked.push(url)
      if (url === '/api/settings') (answer as AppSettings).markets = ['GE']
    })
    expect(await main().findByText('The USA is switched off', {}, { timeout: 10_000 })).toBeTruthy()
    expect(within(screen.getByRole('navigation', { name: 'Buy to resell' })).queryByRole('link', { name: 'From the USA' })).toBeNull()
    expect(asked.filter((x) => x.startsWith('/api/resell/import'))).toEqual([])
  })
})

describe('Include the USA in Spend my budget', () => {
  test('a US line is one parcel, and saving sends its offer', async () => {
    const user = userEvent.setup()
    const { client, changes } = renderApp('/resell/budget')
    await iphoneSaid(client, { money: 20_000, days: 60, includeUsa: true, risk: 'normal' })
    const usa = within(await main().findByRole('region', { name: 'From the USA' }, { timeout: 10_000 }))
    expect(usa.getByText(/^Bought on eBay, 1 in one parcel, taxed as goods to resell: one state fee and one clearance\./)).toBeTruthy()
    expect(usa.getByText('US offers compared: 6, paired with a Georgian product: 1.')).toBeTruthy()
    expect(main().getByText(/ · Include the USA$/)).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Change' }))
    expect(main().getByRole('radio', { name: 'Yes', checked: true, description: undefined })).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Save all as plans' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/resell/budget/plans')).toBe(true))
    const post = changes.find((x) => x.url === '/api/resell/budget/plans')!
    expect((post.body as { lines: { itemId: number; offerId: number | null }[] }).lines.filter((x) => x.offerId !== null)).toEqual([expect.objectContaining({ itemId: 0, offerId: 9104 })])
  })

  test('two pieces of a US line are one parcel: its line and "How we count" show the parcel, never one piece', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    const { client } = renderApp('/resell/budget', 'full', (url, answer) => {
      asked.push(url)
      const line = url.startsWith('/api/resell/budget') ? (answer as BudgetDto).usa?.lines[0] : undefined
      if (line) Object.assign(line, { pieces: 2, parcel: { ...line.parcel, totalGel: 4321.09 } })
    })
    await iphoneSaid(client, { money: 20_000, days: 60, includeUsa: true, risk: 'normal' })
    const usa = within(await main().findByRole('region', { name: 'From the USA' }, { timeout: 10_000 }))
    // "about" is said in whole lari; the parts in "How we count" keep their tetri.
    expect(usa.getByText('2 × 629 $ on eBay: about 4,321 ₾ landed in Tbilisi as one parcel, to resell')).toBeTruthy()
    await user.click(usa.getByRole('button', { name: 'How we count' }))
    const dialog = within(await screen.findByRole('dialog'))
    expect(dialog.getByText('The parcel of 2 pieces, to resell.')).toBeTruthy()
    expect(dialog.getByText('4,321.09 ₾')).toBeTruthy()
    expect(asked.filter((x) => /\/api\/abroad\/offers\/\d+\/landed/.test(x))).toEqual([]) // never the cost of one piece
  })

  test('a line that would arrive less than 7 days before the day to sell by is not placed, and says when it arrives', async () => {
    const { client } = renderApp('/resell/budget')
    await iphoneSaid(client, { money: 20_000, days: 30, includeUsa: true, risk: 'normal' })
    const usa = within(await main().findByRole('region', { name: 'From the USA' }, { timeout: 10_000 }))
    expect(usa.getByText(/^: Not placed: arrives too late \(about .+\); it would have to arrive by .+\.$/)).toBeTruthy()
    expect(main().getByText(/idea from the USA arrives less than 7 days before the day to sell by/)).toBeTruthy()
  })

  test('a US idea whose one piece costs more than the money is named with its landed cost', async () => {
    const { client } = renderApp('/resell/budget')
    await iphoneSaid(client, { money: 2_000, days: 60, includeUsa: true, risk: 'normal' })
    const usa = within(await main().findByRole('region', { name: 'From the USA' }, { timeout: 10_000 }))
    expect(await usa.findByText(/^: Not placed: one piece costs 2,0\d\d\.\d\d ₾ landed, more than your 2,000 ₾\.$/)).toBeTruthy()
  })

  test('without a dollar rate the US part says so, not only zero counts', async () => {
    const { client } = renderApp('/resell/budget', 'full', (url, answer) => {
      const usa = url.startsWith('/api/resell/budget') ? (answer as BudgetDto).usa : undefined
      if (usa) Object.assign(usa, { rateDay: null, lines: [], late: [], compared: 0, paired: 0 })
    })
    await iphoneSaid(client, { money: 20_000, days: 60, includeUsa: true, risk: 'normal' })
    expect(await main().findByText('No dollar rate yet, so no landed price.', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/^US offers compared:/)).toBeNull()
  })

  test('the switch is not there while the USA is off', async () => {
    const user = userEvent.setup()
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (url === '/api/settings') (answer as AppSettings).markets = ['GE']
      if (url.startsWith('/api/resell/budget')) (answer as BudgetDto).usa = null
    })
    await user.click(await main().findByRole('button', { name: 'Change' }, { timeout: 10_000 }))
    expect(await main().findByRole('combobox', { name: 'Money' })).toBeTruthy()
    expect(main().queryByRole('group', { name: 'Include the USA' })).toBeNull()
  })
})

describe('sign I of the niches', () => {
  test('"Cheaper to bring from the USA" counts with Normal, never with Careful', async () => {
    const { client } = renderApp('/resell/niches')
    const budget = (await (await fetch('/api/resell/budget')).json()) as { choices: NicheChoices }
    await fetch('/api/resell/niches/choices', { method: 'PUT', headers: json, body: JSON.stringify({ ...budget.choices, risk: 'normal' }) })
    await client.invalidateQueries()
    const sign = await main().findByText(/^Cheaper to bring from the USA: for 3 of the 4 goods with a US offer/, {}, { timeout: 10_000 })
    expect(sign.textContent).not.toMatch(/middle|₾/i) // nothing worked out from US prices is stored with a niche
  })

  test('the page of a niche asks its US offers live, each with its age; the niche itself keeps none', async () => {
    const asked: string[] = []
    let shown: ImportIdeaDto[] = []
    const { client } = renderApp(`/resell/niches/${encodeURIComponent('construction-sets|new|Kubi')}`, 'full', (url, answer) => {
      if (url.startsWith('/api/resell/import') && url.includes('niche=')) {
        asked.push(url)
        ;(answer as ImportIdeasDto).ideas = shown
      }
    })
    expect(await screen.findByRole('heading', { level: 1, name: 'Construction sets, Kubi' }, { timeout: 10_000 })).toBeTruthy()
    expect(await main().findByText(/^No US offer of these goods may be shown now/)).toBeTruthy()
    expect(asked[0]).toContain('niche=construction-sets%7Cnew%7CKubi')
    expect(main().queryByText(/landed 88\.40/)).toBeNull()

    await iphoneSaid(client)
    shown = ((await (await fetch('/api/resell/import?risk=normal')).json()) as ImportIdeasDto).ideas
    await client.invalidateQueries()
    expect(await main().findByText(/^eBay: Apple iPhone 15 128GB .+, about [\d,.]+ ₾ landed to resell · seen .+ · may be shown until .+$/, {}, { timeout: 10_000 })).toBeTruthy()
  })
})
