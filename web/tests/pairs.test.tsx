import type { QueryClient } from '@tanstack/react-query'
import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import type { AbroadBlockDto, AppSettings } from '../src/api/types'
import { IPHONE_ID, LEGO_ID } from '../dev/mockShops'
import { renderApp as renderFull } from './renderApp'

// US prices next to Georgian ones (docs/PLAN_0.11.md, section 7): the block "In the USA" of a product page and of search, and "Same in the USA?".

const main = () => within(screen.getByRole('main'))

/** These are the eBay and Best Buy parts: the US shop items of the same products (tests/us-show.test.tsx) are left out here. */
const renderApp = (path: string, scenario?: Parameters<typeof renderFull>[1], adapt: (url: string, answer: unknown) => void = () => {}) =>
  renderFull(path, scenario, (url, answer) => {
    if (/\/us-shops(\?|$)/.test(url) && answer) Object.assign(answer as object, { lines: [], total: 0, shops: 0, next: null, notes: [] })
    adapt(url, answer)
  })

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

/** eBay approved, its rules read, a key that works, switched on: as the owner would do it in Settings, through the mock behind fetch. */
async function ebayOn(client: QueryClient) {
  const json = { 'Content-Type': 'application/json' }
  const settings = (await (await fetch('/api/settings')).json()) as AppSettings
  await fetch('/api/settings', { method: 'PUT', headers: json, body: JSON.stringify({ ...settings, approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } } }) })
  await fetch('/api/sources/ebay-us/rules', { method: 'POST', headers: json, body: JSON.stringify({ answer: 'read' }) })
  await fetch('/api/keys/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ fields: { AppId: 'app', CertId: 'cert' } }) })
  await fetch('/api/sources/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ enabled: true, dailyPageLimit: 400 }) })
  await client.invalidateQueries()
}

describe('In the USA on a product page', () => {
  test('Best Buy pairs by its maker code, says where its data is from, and goes cheapest landed first', async () => {
    renderApp(`/shops/products/${LEGO_ID}`)
    expect(await main().findByText('In the USA', {}, { timeout: 10_000 })).toBeTruthy()
    expect(await main().findByText("By Best Buy's maker and model number (lego:43240)")).toBeTruthy()
    expect(main().getByText('Best Buy · the cheapest landed first')).toBeTruthy()
    expect(main().getByText('Data from Best Buy')).toBeTruthy()
    expect(main().queryByText(/Open-Box/)).toBeNull() // an open-box offer is no pair of a new product
    expect(main().getByText(/^From your searches in the USA, not from all of the USA\./)).toBeTruthy()
  })

  test('an eBay offer is proposed with its reason and a way to answer, in eBay\'s order', async () => {
    const { client } = renderApp(`/shops/products/${LEGO_ID}`)
    await ebayOn(client)
    expect(await main().findByText('Same LEGO set number 43240', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByText('Proposed: is it the same?')).toBeTruthy()
    expect(main().getByRole('link', { name: 'Answer' }).getAttribute('href')).toBe('/settings/sites/unsorted?tab=usa')
    expect(main().getByText("eBay · in eBay's order")).toBeTruthy()
  })

  test('a proposal is answered right on the product page', async () => {
    const user = userEvent.setup()
    const { changes, client } = renderApp(`/shops/products/${LEGO_ID}`)
    await ebayOn(client)
    const line = (await main().findByText('Same LEGO set number 43240', {}, { timeout: 10_000 })).closest('li')!
    expect(within(line).getByRole('button', { name: 'Not the same' })).toBeTruthy()
    expect(within(line).getByRole('button', { name: 'Skip' })).toBeTruthy()
    await user.click(within(line).getByRole('button', { name: 'Same' }))
    await waitFor(() => expect(changes.filter((x) => x.url.startsWith('/api/abroad/same'))).toEqual([{ method: 'POST', url: '/api/abroad/same/join', body: { productId: LEGO_ID, usKey: 'ebay-epid:2316580415' } }]))
    expect(await main().findByText(/^You said it is the same on /)).toBeTruthy()
  })

  test('offers that its search found but that are not paired are not called nothing', async () => {
    const user = userEvent.setup()
    renderApp(`/shops/products/${LEGO_ID}`, 'full', (url, answer) => {
      if (!url.startsWith('/api/abroad/products/')) return
      Object.assign(answer as AbroadBlockDto, { state: 'nothingNow', parts: [], total: 0, unpaired: 2, rateDay: null })
    })
    const block = within((await main().findByRole('heading', { level: 2, name: 'In the USA' }, { timeout: 10_000 })).closest('section')!)
    expect(await block.findByText(/^2 offers found by your search in the USA; none is paired with this product\./)).toBeTruthy()
    expect(block.queryByText(/^Nothing in the USA to show now/)).toBeNull()
    expect(block.getByText('No dollar rate yet, so no landed price.')).toBeTruthy()
    await user.click(block.getByRole('button', { name: 'Offers' }))
    expect(await block.findByText("LEGO - Disney Maleficent's Dragon Form 43240")).toBeTruthy()
  })

  test('a phone says how US versions differ', async () => {
    const { client } = renderApp(`/shops/products/${IPHONE_ID}`)
    await ebayOn(client)
    expect(await main().findByText(/no SIM tray \(eSIM only\)/, {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByText(/general notes, not checked for this item/)).toBeTruthy()
  })

  test('without a dollar rate the offers are shown without a landed price, and the block says why', async () => {
    renderApp(`/shops/products/${LEGO_ID}`, 'full', (url, answer) => {
      if (!url.startsWith('/api/abroad/products/')) return
      const block = answer as AbroadBlockDto
      block.rateDay = null
      for (const line of block.parts.flatMap((x) => x.lines)) Object.assign(line.offer, { landedResellGel: null, landedOwnGel: null, missing: 'No dollar rate yet.' })
    })
    const block = within((await main().findByRole('heading', { level: 2, name: 'In the USA' }, { timeout: 10_000 })).closest('section')!)
    expect(await block.findByText('No dollar rate yet, so no landed price.')).toBeTruthy()
    expect(block.getByText('No dollar rate yet.')).toBeTruthy()
    expect(block.queryByText(/^[0-9]+ estimates?$/)).toBeNull()
  })

  test('a line the owner said is the same can be taken back', async () => {
    const user = userEvent.setup()
    const { changes, client } = renderApp(`/shops/products/${LEGO_ID}`)
    await ebayOn(client)
    await fetch('/api/abroad/same/join', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ productId: LEGO_ID, usKey: 'ebay-epid:2316580415' }) })
    await client.invalidateQueries()
    expect(await main().findByText(/^You said it is the same on /, {}, { timeout: 10_000 })).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Not the same' }))
    await waitFor(() =>
      expect(changes.filter((x) => x.url === '/api/abroad/same/not')).toEqual([{ method: 'POST', url: '/api/abroad/same/not', body: { productId: LEGO_ID, usKey: 'ebay-epid:2316580415' } }]),
    )
    await waitFor(() => expect(main().queryByText(/^You said it is the same on /)).toBeNull())
  })

  test('the US offers are of this product only: a milk page shows neither the LEGO set nor the notes of phones', async () => {
    const { client } = renderApp('/shops/products/1')
    await ebayOn(client)
    expect(await main().findByText(/^Not looked for in the USA yet\./, {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText(/43240/)).toBeNull()
    expect(main().queryByText(/eSIM/)).toBeNull()
  })

  test('the LEGO set and the iPhone of the US pairs have their own product pages', async () => {
    renderApp(`/shops/products/${LEGO_ID}`)
    expect(await screen.findByRole('heading', { level: 1, name: /43240/ }, { timeout: 10_000 })).toBeTruthy()
    cleanup()
    renderApp(`/shops/products/${IPHONE_ID}`)
    expect(await screen.findByRole('heading', { level: 1, name: /iPhone 15/ }, { timeout: 10_000 })).toBeTruthy()
  })

  test('a product that was never looked for says so', async () => {
    renderApp('/shops/products/9')
    expect(await main().findByText(/^Not looked for in the USA yet\./, {}, { timeout: 10_000 })).toBeTruthy()
  })

  test('nothing is asked about the USA while it is off', async () => {
    const asked: string[] = []
    renderApp(`/shops/products/${LEGO_ID}`, 'full', (url, answer) => {
      asked.push(url)
      if (url === '/api/settings') (answer as AppSettings).markets = ['GE']
    })
    expect(await main().findByText('I saw another price', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText('In the USA')).toBeNull()
    expect(asked.filter((x) => x.startsWith('/api/abroad'))).toEqual([])
  })
})

describe('In the USA under a search', () => {
  test('offers of the owner\'s searches whose titles have the words come after the Georgian lines', async () => {
    renderApp('/shops/find?q=43240')
    const block = within(await screen.findByRole('region', { name: 'In the USA' }, { timeout: 10_000 }))
    expect(block.getByText("LEGO - Disney Maleficent's Dragon Form 43240")).toBeTruthy()
    expect(block.getByText('From your searches in the USA, not from all of the USA.')).toBeTruthy()
    expect(block.queryByText(/Sony/)).toBeNull()
  })

  test('words that no US offer has show no block', async () => {
    renderApp('/shops/find?q=matsoni')
    await waitFor(() => expect(screen.getByRole('main')).toBeTruthy())
    await new Promise((resolve) => setTimeout(resolve, 200))
    expect(screen.queryByRole('region', { name: 'In the USA' })).toBeNull()
  })
})

describe('Same in the USA?', () => {
  test('a pair by LEGO set number and one by model; Same and Not the same send the US identity', async () => {
    const user = userEvent.setup()
    const { changes, client } = renderApp('/settings/sites/unsorted?tab=usa')
    await ebayOn(client)
    expect(await main().findByText('Same LEGO set number 43240. Same product?', {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().getByText('Same model by the titles: Apple iPhone 15, 128 GB. Same product?')).toBeTruthy()
    expect(main().getByText('All US offers with this model will count as the same. Not for refurbished or used ones.')).toBeTruthy()
    expect(main().getByText(/no SIM tray/)).toBeTruthy()
    expect(main().getByText(/Kalaki Market/)).toBeTruthy() // each shop, with its own title

    const [lego, phone] = main().getAllByRole('listitem').filter((x) => within(x).queryByRole('button', { name: 'Same' }))
    // The landed price says how many of its parts are estimates, and how it is counted.
    expect(within(lego).getByText(/^[0-9]+ estimates?$/)).toBeTruthy()
    expect(within(lego).getByRole('button', { name: 'How we count' })).toBeTruthy()
    await user.click(within(lego).getByRole('button', { name: 'Same' }))
    await waitFor(() => expect(changes.filter((x) => x.url.startsWith('/api/abroad/same'))).toEqual([{ method: 'POST', url: '/api/abroad/same/join', body: { productId: LEGO_ID, usKey: 'ebay-epid:2316580415' } }]))
    await user.click(within(phone).getByRole('button', { name: 'Not the same' }))
    await waitFor(() => expect(changes.filter((x) => x.url === '/api/abroad/same/not')).toEqual([{ method: 'POST', url: '/api/abroad/same/not', body: { productId: IPHONE_ID, usKey: 'device:apple|phones|15|memory=128' } }]))
    expect(await main().findByText('Nothing to check from eBay now.')).toBeTruthy()
  })

  test('says when the USA is off', async () => {
    renderApp('/settings/sites/unsorted?tab=usa', 'empty')
    expect(await main().findByText('The USA is switched off', {}, { timeout: 10_000 })).toBeTruthy()
  })
})
