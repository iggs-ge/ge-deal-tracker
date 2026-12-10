import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { createMock } from '../dev/mock'
import type { AppSettings, FindsDto, ImportCostInputDto, ShopProductDto } from '../src/api/types'
import { IPHONE_ID } from '../dev/mockShops'
import { renderApp } from './renderApp'

// The landed price in lari (docs/PLAN_0.11.md, section 5): Import costs from lists, "Cost of a US price" without any source or key, and the breakdown.

const main = () => within(screen.getByRole('main'))
const dialog = () => within(screen.getByRole('dialog'))
const savedSettings = (changes: { method: string; url: string; body: unknown }[]) => changes.filter((x) => x.method === 'PUT' && x.url === '/api/settings').map((x) => x.body as AppSettings)

const productId = () => (createMock('full').handle('GET', '/api/finds?q=Dila%20Barista&condition=new|opened|used|notSaid|copy').body as FindsDto).lines[0].productId

/** The product as a LEGO set, so its kind has our guess of a weight. */
const asLego = (id: number) => (url: string, answer: unknown) => {
  if (url.endsWith(`/api/shops/products/${id}`)) (answer as ShopProductDto).kind = 'construction-sets'
}

/** Watches the mock behind fetch. Returns every POST to /import/landed, which only asks. */
function watchCosts() {
  const spy = vi.fn(fetch)
  vi.stubGlobal('fetch', spy)
  return () =>
    (spy.mock.calls as unknown as [string, RequestInit?][])
      .filter(([url, init]) => url === '/api/import/landed' && init?.method === 'POST')
      .map(([, init]) => JSON.parse(init!.body as string) as ImportCostInputDto)
}

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

describe('cost of a US price', () => {
  test('on a product page the owner gives the dollar price and sees every part, for both uses', async () => {
    const user = userEvent.setup()
    const id = productId()
    const { changes } = renderApp(`/shops/products/${id}`, 'full', asLego(id))
    const asked = watchCosts()
    await user.click(await main().findByRole('button', { name: 'Cost of a US price' }))
    expect(dialog().getByText(/reads no US site and keeps nothing/)).toBeTruthy()
    await user.type(dialog().getByLabelText('Price in the US shop'), '49.99')
    await user.selectOptions(dialog().getByLabelText('US shipping to the forwarder'), 'Free')
    await user.click(dialog().getByRole('button', { name: 'Count' }))

    expect(await dialog().findByText('Landed in Tbilisi, to resell: 243.18 ₾')).toBeTruthy()
    expect(dialog().getByText('For your own use: 157.25 ₾')).toBeTruthy()
    expect(dialog().getByText('3 of 9 parts are estimates.')).toBeTruthy()
    expect(dialog().getByText('Your price, entered now')).toBeTruthy()
    expect(dialog().getByText(/^Not counted: your bank or card converts at its own rate/)).toBeTruthy()
    expect(dialog().getByText('This is an estimate, not a customs decision.')).toBeTruthy()
    expect(asked()).toEqual([{ priceUsd: 49.99, shippingUsd: 0, kind: 'construction-sets', weightKg: null, boxCm: null }])
    expect(changes).toEqual([]) // nothing is stored

    await user.click(dialog().getByRole('radio', { name: 'For my own use' }))
    expect(await dialog().findByText('1 of 9 parts is an estimate.')).toBeTruthy()
    expect(dialog().getByText(/^For your own use, up to 300 ₾ and 30 kg: no duty/)).toBeTruthy()
    // "not profit" is the one way the word may stand: beside the Georgian price, a difference of asking prices.
    const text = screen.getByRole('dialog').textContent!.toLowerCase().replaceAll('not profit', '')
    for (const word of ['split', 'tax free', 'profit']) expect(text).not.toContain(word)
  })

  test('on a product page the landed price is set against its cheapest Georgian price, with its age', async () => {
    const user = userEvent.setup()
    renderApp(`/shops/products/${IPHONE_ID}`)
    await user.click(await main().findByRole('button', { name: 'Cost of a US price' }, { timeout: 10_000 }))
    await user.type(dialog().getByLabelText('Price in the US shop'), '629')
    await user.selectOptions(dialog().getByLabelText('US shipping to the forwarder'), 'Free')
    await user.click(dialog().getByRole('button', { name: 'Count' }))
    expect(
      await dialog().findByText(/^The cheapest Georgian shop, Teqnopolisi, asks 2,399 ₾ \(seen .+\): landed to resell, the US price is [\d,.]+ ₾ less\. A difference of asking prices, not profit\.$/),
    ).toBeTruthy()
  })

  test('typing part of a word puts the kind whose main word it is first: a phone before its cases', async () => {
    const user = userEvent.setup()
    renderApp('/settings/import')
    await user.type(await main().findByRole('combobox', { name: 'Kind' }, { timeout: 10_000 }), 'phon')
    const options = within(await screen.findByRole('listbox')).getAllByRole('option')
    expect(options[0].textContent).toMatch(/^Mobile phones/)
  })

  test('a kind without a weight asks for one before it counts', async () => {
    const user = userEvent.setup()
    renderApp(`/shops/products/${productId()}`)
    const asked = watchCosts()
    await user.click(await main().findByRole('button', { name: 'Cost of a US price' }))
    await user.type(dialog().getByLabelText('Price in the US shop'), '120')
    expect(dialog().getByText(/We have no weight for this kind/)).toBeTruthy()
    expect((dialog().getByRole('button', { name: 'Count' }) as HTMLButtonElement).disabled).toBe(true)
    await user.selectOptions(dialog().getByLabelText('Weight of the parcel'), '3 kg')
    await user.selectOptions(dialog().getByLabelText('Box'), '40 × 30 × 10 cm')
    await user.click(dialog().getByRole('button', { name: 'Count' }))
    expect(await dialog().findByText(/^Landed in Tbilisi, to resell:/)).toBeTruthy()
    expect(asked().at(-1)).toMatchObject({ priceUsd: 120, shippingUsd: null, weightKg: 3, boxCm: [40, 30, 10] })
  })

  test('a kind below one with a weight takes its weight, as the server does', async () => {
    const user = userEvent.setup()
    const id = productId()
    renderApp(`/shops/products/${id}`, 'full', (url, answer) => {
      if (url.endsWith(`/api/shops/products/${id}`)) (answer as ShopProductDto).kind = 'sneakers'
    })
    await user.click(await main().findByRole('button', { name: 'Cost of a US price' }))
    await user.type(dialog().getByLabelText('Price in the US shop'), '80')
    expect(dialog().getByRole('option', { name: '1.3 kg (our guess)' })).toBeTruthy()
    // The box and the word estimate are a note under the field (docs/PLAN_0.12.md, section 6, finding 19).
    expect(dialog().getByText('Our guess for the kind, an estimate. Box 35 × 24 × 13 cm.')).toBeTruthy()
    expect(dialog().queryByText(/We have no weight for this kind/)).toBeNull()
    expect((dialog().getByRole('button', { name: 'Count' }) as HTMLButtonElement).disabled).toBe(false)
  })

  test('the button is there only while the USA is on', async () => {
    renderApp(`/shops/products/${productId()}`, 'full', (url, answer) => {
      if (url === '/api/settings') (answer as AppSettings).markets = ['GE']
    })
    expect(await main().findByRole('heading', { level: 1 })).toBeTruthy()
    await waitFor(() => expect(main().getAllByRole('button').length).toBeGreaterThan(2))
    expect(main().queryByRole('button', { name: 'Cost of a US price' })).toBeNull()
  })

  test('without a dollar rate there is no landed price, and it says why', async () => {
    const user = userEvent.setup()
    const id = productId()
    renderApp(`/shops/products/${id}`, 'full', asLego(id))
    const mock = fetch
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) =>
        url === '/api/import/landed'
          ? new Response(JSON.stringify({ title: 'Problem', status: 409, detail: "No dollar rate yet: the National Bank's rate is read every 6 hours.", code: 'noRate' }), { status: 409 })
          : mock(url, init),
      ),
    )
    await user.click(await main().findByRole('button', { name: 'Cost of a US price' }))
    await user.type(dialog().getByLabelText('Price in the US shop'), '49.99')
    await user.click(dialog().getByRole('button', { name: 'Count' }))
    expect(await dialog().findByText(/No dollar rate yet/)).toBeTruthy()
    expect(dialog().queryByText(/^Landed in Tbilisi/)).toBeNull()
  })
})

describe('import costs in Settings', () => {
  test('the forwarder, the US side and a weight are chosen from lists and saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/import')
    await user.selectOptions(await main().findByLabelText('Your forwarder'), 'Camex')
    await waitFor(() => expect(savedSettings(changes).at(-1)?.import.forwarder).toBe('camex'))
    await user.selectOptions(main().getByLabelText('Its US address is in'), 'Another state')
    await waitFor(() => expect(savedSettings(changes).at(-1)?.import.usState).toBe('other'))
    await user.selectOptions(await main().findByLabelText('Sales tax of that state'), '6.25%')
    await waitFor(() => expect(savedSettings(changes).at(-1)?.import.salesTaxPct).toBe(6.25))
    await user.selectOptions(main().getByLabelText('Weight of Construction sets'), '2 kg')
    await waitFor(() => expect(savedSettings(changes).at(-1)?.import.weights['construction-sets']).toEqual({ kg: 2, boxCm: [35, 25, 6] }))
    await user.click(main().getByRole('radio', { name: 'To resell' }))
    await waitFor(() => expect(savedSettings(changes).at(-1)?.import.taxesFor).toBe('resell'))
  })

  test('a guess of a weight is on the list, so the box alone can be changed', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/import')
    const weight = (await main().findByLabelText('Weight of Laptops')) as HTMLSelectElement
    expect(weight.value).toBe('2.5')
    expect(weight.selectedOptions[0].textContent).toBe('2.5 kg')
    await user.selectOptions(main().getByLabelText('Box of Laptops'), '40 × 30 × 10 cm')
    await waitFor(() => expect(savedSettings(changes).at(-1)?.import.weights.laptops).toEqual({ kg: 2.5, boxCm: [40, 30, 10] }))
  })

  test('How we count names each rule, whether it is official, and the day it was read', async () => {
    renderApp('/settings/import')
    expect(await main().findByRole('heading', { name: 'How we count' })).toBeTruthy()
    const rule = within(main().getByText('Parcels of one shop').closest('li') as HTMLElement)
    expect(rule.getByText('not official')).toBeTruthy()
    expect(rule.getByText(/read on 7 Dec 2026/)).toBeTruthy()
    expect(main().getByText(/Every other kind counts 12%, the highest/)).toBeTruthy()
  })

  test('the first time the USA goes on, the forwarder is chosen with it', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings', 'empty')
    await user.click(await main().findByRole('switch', { name: 'Read USA' }))
    await user.selectOptions(await dialog().findByLabelText('Your forwarder'), 'Getit')
    await user.click(dialog().getByRole('button', { name: 'Switch the USA on' }))
    await waitFor(() => expect(savedSettings(changes).map((x) => [x.markets, x.import.forwarder])).toEqual([[['GE', 'US'], 'getit']]))
  })
})
