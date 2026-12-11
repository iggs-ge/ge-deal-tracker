import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { readFileSync } from 'node:fs'
import { describe, expect, onTestFinished, test, vi } from 'vitest'
import { createMock } from '../dev/mock'
import type { FlipsDto, SearchDto, ShopPricesDto, ShopSearchDto, ShopSettings, ShopSuggestDto, ShopTargetDto } from '../src/api/types'
import { renderApp } from './renderApp'

// Buying to resell, following a price, and what makes typing shorter.

const main = () => within(screen.getByRole('main'))
const SEARCH = { name: 'What do you want to buy?' }

describe('typing', () => {
  test('the arrow keys choose, Enter opens the choice, and nothing is chosen by itself', async () => {
    const user = userEvent.setup()
    renderApp('/')
    const field = await screen.findByRole('combobox', SEARCH)
    await user.type(field, 'mil')
    await screen.findByRole('option', { name: /^Milk, Alazani, 3.2%, 1 l/ })
    const option = screen.getAllByRole('option')[0]
    expect(field.getAttribute('aria-activedescendant')).toBeFalsy() // nothing is chosen by itself
    await user.keyboard('{ArrowDown}')
    expect(field.getAttribute('aria-activedescendant')).toBe(option.id)
    await user.keyboard('{Enter}')
    expect(await screen.findByRole('heading', { level: 1, name: 'Milk' })).toBeTruthy()
  })

  test('Escape closes only the list', async () => {
    const user = userEvent.setup()
    renderApp('/')
    const field = await screen.findByRole<HTMLInputElement>('combobox', SEARCH)
    await user.type(field, 'milk')
    await screen.findAllByRole('option')
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('listbox')).toBeNull()
    expect(field.value).toBe('milk')
  })

  test('the old address of My purchases opens it at its new one (docs/PLAN_0.12.md, section 5.3)', async () => {
    renderApp('/flips')
    expect(await screen.findByRole('heading', { level: 2, name: 'My purchases' })).toBeTruthy()
    expect(within(screen.getByRole('navigation', { name: 'Buy to resell' })).getByRole('link', { name: 'My purchases' }).getAttribute('aria-current')).toBe('page')
  })

  test('what is not sold yet is counted in purchases', async () => {
    renderApp('/flips', 'full', (url, answer) => {
      if (url.startsWith('/api/flips') && (answer as FlipsDto).summary) (answer as FlipsDto).summary.openCount = 1
    })
    expect(await screen.findByText('1 purchase not sold yet')).toBeTruthy()
  })

  test('a part sale counts its pieces, and not "0 sold"', async () => {
    renderApp('/flips', 'full', (url, answer) => {
      const flips = answer as FlipsDto
      if (!url.startsWith('/api/flips') || !flips.summary) return
      const bought = flips.items.find((x) => !x.planned)!
      flips.items = [{ ...bought, pieces: 3, piecesLeft: 1 }]
      flips.summary.soldCount = 0
    })
    expect(await screen.findByText('2 of 3 pieces sold')).toBeTruthy()
    expect(screen.queryByText('0 sold')).toBeNull()
  })

  test('a filled field keeps its list closed until it is clicked', async () => {
    const user = userEvent.setup()
    renderApp('/flips')
    await user.click((await screen.findAllByRole('button', { name: 'Edit' }))[0])
    const dialog = within(await screen.findByRole('dialog'))
    const place = dialog.getByRole<HTMLInputElement>('combobox', { name: 'Where you buy it' })
    expect(place.value).not.toBe('')
    place.focus()
    expect(dialog.queryByRole('listbox')).toBeNull()
    await user.click(place)
    expect(await dialog.findByRole('listbox')).toBeTruthy()
  })

  test('several brands are sent as one filter', async () => {
    const asked: URLSearchParams[] = []
    renderApp('/shops/kind/milk?brand=Alazani|Kalaki', 'full', (url) => void (url.startsWith('/api/finds?') && asked.push(new URL(url, 'http://x').searchParams)))
    await main().findByRole('link', { name: 'Milk, Kalaki, 2.2%, 1 l' })
    expect(asked[0].get('brand')).toBe('Alazani|Kalaki')
    expect(main().queryByText(/Zghapari/)).toBeNull()
  })
})

describe('Enter with a typing mistake', () => {
  // On the real data each of these words stands in some second-hand offer too.
  const used = (createMock('full').handle('GET', '/api/search?q=prius').body as SearchDto).listings.slice(0, 1)
  const withUsed = (url: string, answer: unknown) => void (url.startsWith('/api/search') && Object.assign(answer as SearchDto, { listings: used }))

  test.each([['/', 'mlik', 'milk'], ['/', 'cofee', 'coffee'], ['/shops', 'mlik', 'milk']])('on %s "%s" asks whether "%s" was meant', async (path, typed, meant) => {
    const user = userEvent.setup()
    renderApp(path, 'full', withUsed)
    await user.type(await main().findByRole('combobox', SEARCH), `${typed}{Enter}`)
    const link = await main().findByRole('link', { name: `Did you mean: ${meant}` })
    expect(main().getByRole<HTMLInputElement>('combobox', SEARCH).value).toBe(typed) // no other page was opened
    await user.click(link)
    expect((await main().findAllByRole('link', { name: meant === 'milk' ? /^Milk/ : /coffee/i })).length).toBeGreaterThan(0)
    await waitFor(() => expect(screen.queryByText(/^Did you mean/)).toBeNull())
  })

  test('the better spelling stands above a wrong answer too', async () => {
    const user = userEvent.setup()
    renderApp('/', 'full', (url, answer) => {
      if (url.startsWith('/api/shops/suggest') && url.includes('q=milky')) Object.assign(answer as ShopSuggestDto, { didYouMean: 'milk' })
      if (url.startsWith('/api/shops/search')) (answer as ShopSearchDto).firstAnswer = null
    })
    await user.type(await main().findByRole('combobox', SEARCH), 'milky{Enter}')
    expect(await main().findByRole('link', { name: 'Did you mean: milk' })).toBeTruthy()
  })

  test('one offer that only has the words is never opened', async () => {
    const user = userEvent.setup()
    renderApp('/', 'full', withUsed)
    await user.type(await main().findByRole('combobox', SEARCH), 'qqqqq{Enter}')
    expect(await main().findByRole('heading', { name: 'Second-hand' })).toBeTruthy()
    expect(main().getByRole<HTMLInputElement>('combobox', SEARCH).value).toBe('qqqqq')
  })
})

describe('the list of prices', () => {
  test('says once for each shop what we do not read', async () => {
    const cut = [['Topsport', 1, null], ['Topsport', 1, null], ['Dressup', 1, null], ['Domino', 20, 39]].map(([shop, pagesRead, total]) => ({ shop, pagesRead, total }))
    renderApp('/shops/offers?offers=0&kind=milk', 'full', (url, answer) => void (url.startsWith('/api/shops/prices') && Object.assign(answer as ShopPricesDto, { cut })))
    expect(await main().findByText('We read only the beginning of 2 lists at Topsport.')).toBeTruthy()
    expect(main().getByText('We read only the first page of this list at Dressup.')).toBeTruthy()
    expect(main().getByText('We read the first 20 of 39 pages of this list at Domino.')).toBeTruthy()
    expect(main().getAllByText(/at Topsport\.$/)).toHaveLength(1)
  })

  test('remembers the order for all kinds of food, and one button goes back', async () => {
    const user = userEvent.setup()
    const first = renderApp('/shops/kind/milk')
    await user.selectOptions(await screen.findByLabelText('Order'), 'Lowest price')
    await screen.findByRole('button', { name: 'Back to the normal order' })
    const { orders } = first.changes[0].body as ShopSettings
    expect(orders).toContainEqual({ group: 'food', order: 'price', full: false })
    first.unmount()
    let isBack = false
    renderApp('/shops/kind/cola', 'full', (url, answer) => void (url === '/api/shops/settings' && !isBack && Object.assign(answer as ShopSettings, { orders })))
    await waitFor(() => expect(screen.getByLabelText<HTMLSelectElement>('Order').selectedOptions[0].textContent).toBe('Lowest price'))
    isBack = true
    await user.click(screen.getByRole('button', { name: 'Back to the normal order' }))
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Back to the normal order' })).toBeNull())
  })

  test('a search is saved with its filters, a name only once', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk?max=4')
    await user.click(await screen.findByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog'))
    const name = dialog.getByLabelText('Name')
    await user.clear(name)
    await user.type(name, 'milk UP to 3 ₾')
    expect(dialog.getByText('You have a search with this name')).toBeTruthy()
    await user.clear(name)
    await user.type(name, 'Cheap milk{Enter}')
    await waitFor(() => expect(changes).toHaveLength(1))
    expect((changes[0].body as ShopSettings).savedSearches.at(-1)).toEqual({ name: 'Cheap milk', path: '/shops/kind/milk?max=4' })
    expect(await screen.findByText('Saved as "Cheap milk"')).toBeTruthy()
  })

  test('a saved search can be a part of the home page, with its number of rows', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/')
    await user.click(await screen.findByRole('button', { name: 'Change this page' }))
    await user.selectOptions(await screen.findByLabelText('Add a saved search'), 'Milk up to 3 ₾')
    await waitFor(() => expect(changes).toHaveLength(1))
    expect((changes[0].body as ShopSettings).blocks[0]).toEqual({ code: 'search', value: 'Milk up to 3 ₾', shown: true, rows: 5 })
    expect(await main().findByRole('heading', { level: 2, name: 'Milk up to 3 ₾' })).toBeTruthy()
  })
})

describe('New Year', () => {
  test.each([['2027-01-01T12:00:00', 'New Year'], ['2027-01-02T12:00:00', 'New Year leftovers'], ['2027-02-01T12:00:00', 'New Year']])('on %s the page is called "%s"', async (now, title) => {
    vi.useFakeTimers({ now: new Date(now), toFake: ['Date'] })
    try {
      renderApp('/shops/new-year')
      expect(await screen.findByRole('heading', { level: 1, name: title })).toBeTruthy()
    } finally {
      vi.useRealTimers()
    }
  })
})

describe('following a price', () => {
  test('one click, and it can be taken back', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk')
    await user.click(await screen.findByRole('button', { name: 'Track Milk, Kalaki, 2.2%, 1 l' }))
    expect(changes[0]).toMatchObject({ method: 'POST', url: '/api/shops/targets', body: { goodPrice: false, amount: null } })
    expect(await screen.findByText('Tracked since today, 2.75 ₾.')).toBeTruthy()
    expect(await screen.findByRole('link', { name: 'Milk, Kalaki, 2.2%, 1 l is tracked. Open my list' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(changes[1]).toMatchObject({ method: 'DELETE' }))
    expect(await screen.findByRole('button', { name: 'Track Milk, Kalaki, 2.2%, 1 l' })).toBeTruthy()
  })

  test('"Tell me when" in the message opens the dialog on the page of the product too', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk')
    await user.click(await main().findByRole('link', { name: 'Milk, Kalaki, 2.2%, 1 l' }))
    await user.click(await main().findByRole('button', { name: /^Track Milk/ }))
    expect(await main().findByRole('link', { name: /is tracked. Open my list$/ })).toBeTruthy()
    await user.click(await screen.findByRole('button', { name: 'Tell me when…' }))
    expect(await screen.findByRole('dialog', { name: 'Tell me when' })).toBeTruthy()
    expect(changes).toHaveLength(1)
  })

  test('a deleted line comes back with its first day and price', async () => {
    const user = userEvent.setup()
    let tracked: ShopTargetDto | undefined
    const { changes } = renderApp('/my-list', 'full', (url, answer) => {
      if (url === '/api/shops/targets' && Array.isArray(answer)) tracked ??= (answer as ShopTargetDto[]).find((x) => x.productId !== null && x.amount !== null)
    })
    const card = (await main().findByRole('link', { name: tracked!.name })).closest<HTMLElement>('.shadow-card')!
    await user.click(within(card).getByRole('button', { name: 'Delete' }))
    await user.click(await screen.findByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(changes).toHaveLength(2))
    expect(changes[1]).toMatchObject({ method: 'POST', url: '/api/shops/targets', body: { productId: tracked!.productId, createdAt: tracked!.createdAt, startPrice: tracked!.startPrice } })
  })

  test.each([
    ['readToday', 'Read today.'], ['waiting', 'It waits for its turn.'], ['onlyInLists', 'We cannot read its own page.'], ['notInOffers', 'It is in no offer now.'],
    ['pageGone', 'The shop does not have this page any more.'], ['siteStopped', 'We do not read this site now.'], ['youMustLook', 'Please look again.'],
  ] as const)('the card says how the price stays current: %s', async (state, expected) => {
    renderApp('/my-list', 'full', (url, answer) => {
      if (!url.startsWith('/api/shops/targets')) return
      const list = answer as ShopTargetDto[]
      if (Array.isArray(list)) list.splice(0, list.length, { ...list.find((x) => x.productId !== null)!, active: true, state })
    })
    expect(await main().findByText(new RegExp(expected.replaceAll('.', '\\.')))).toBeTruthy()
    expect(screen.queryByRole('form', { name: /^Look again/ }) !== null).toBe(state === 'youMustLook')
  })

  test('a price that was the same before the customer began says since when', async () => {
    renderApp('/my-list', 'full', (url, answer) => {
      if (url !== '/api/shops/targets' || !Array.isArray(answer)) return
      const list = answer as ShopTargetDto[]
      const one = list.find((x) => x.productId !== null)!
      list.splice(0, list.length, {
        ...one, startPrice: 499, createdAt: '2026-12-04T20:00:00Z', now: { ...one.now!, price: { ...one.now!.price, price: 499 } }, daysSeen: 3,
        points: [{ day: '2026-08-08', price: 623.75, afterGap: false }, { day: '2026-12-04', price: 499, afterGap: true }, { day: '2026-12-05', price: 499, afterGap: false }], lowest: 499, lowestOn: '2026-12-04', highest: 623.75, highestOn: '2026-08-08',
      })
    })
    expect(await main().findByText(/^the same since 4 Dec/)).toBeTruthy()
    expect(main().getByText(/^Lowest 499.*highest 623\.75/)).toBeTruthy()
  })

  test('"still the same" keeps a price of the customer current', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/my-list')
    const form = within(await screen.findByRole('form', { name: /^Look again/ }))
    await user.click(form.getByRole('button', { name: 'Still 85 ₾' }))
    await waitFor(() => expect(changes[0]).toMatchObject({ method: 'POST', body: { same: true } }))
    expect(changes[0].url).toMatch(/\/api\/shops\/targets\/\d+\/look$/)
    await waitFor(() => expect(screen.queryByRole('form', { name: /^Look again/ })).toBeNull())
  })

  test('two things are compared in one chart and one table', async () => {
    const user = userEvent.setup()
    renderApp('/my-list')
    await user.click(await screen.findByRole('button', { name: 'Compare' }))
    expect(await screen.findByRole('heading', { name: 'Compare' })).toBeTruthy()
    const rows = within((await screen.findAllByRole('table')).at(-1)!).getAllByRole('row')
    expect(rows).toHaveLength(3)
  })
})

describe('the tabs of Buy to resell', () => {
  test('wrap on a narrow screen instead of hiding one', async () => {
    renderApp('/resell')
    const tabs = await screen.findByRole('navigation', { name: 'Buy to resell' })
    expect(tabs.className).toContain('flex-wrap')
    expect(tabs.className).not.toContain('overflow-x-auto')
  })

  test('with the USA on, My purchases is one of the four that show, and the rest are under More (PLAN_0.12 5.4)', async () => {
    renderApp('/resell')
    const tabs = within(await screen.findByRole('navigation', { name: 'Buy to resell' }))
    await tabs.findByRole('button', { name: 'More' }, { timeout: 10_000 })
    expect(tabs.getAllByRole('link').map((x) => x.textContent)).toEqual(['Spend my budget', 'Ideas', 'My purchases', 'Niches'])
  })
})

describe('ideas to resell', () => {
  test.each([
    ['kind=phones&money=2000&sort=pct', 'Ideas, Mobile phones, up to 2,000 ₾, Largest difference in %'],
    ['evidence=ownHistory&min=50', 'Ideas, It cost more while we watched, Difference at least 50 ₾'],
  ])('the proposed name of a search says its filters: %s', async (filters, proposed) => {
    const user = userEvent.setup()
    renderApp(`/resell?${filters}`)
    await user.click(await screen.findByRole('button', { name: 'Save search' }))
    const name = within(await screen.findByRole('dialog')).getByLabelText<HTMLInputElement>('Name')
    // With normal spaces, as a person types them.
    expect(name.value).toBe(proposed)
  })

  test('are called differences, with what speaks against them', async () => {
    renderApp('/resell')
    expect(await main().findByRole('heading', { name: 'Other shops ask more now' })).toBeTruthy()
    expect(main().getByText('These are differences between prices, not profit. You must find the buyer.')).toBeTruthy()
    expect(main().getAllByText('A buyer can buy at the sale price too.', { exact: false }).length).toBeGreaterThan(0)
    expect(main().queryByText(/you (make|earn|win)/i)).toBeNull()
  })

  test('the filters stand in the address and go to the app', async () => {
    const user = userEvent.setup()
    const asked: string[] = []
    renderApp('/resell', 'full', (url) => void (url.startsWith('/api/resell/ideas') && asked.push(url)))
    await user.selectOptions(await screen.findByLabelText('Why'), 'It cost more while we watched')
    await user.type(screen.getByLabelText('Money for one piece'), '200')
    await waitFor(() => expect(asked.at(-1)).toMatch(/evidence=ownHistory/))
    await waitFor(() => expect(new URL(asked.at(-1)!, 'http://x').searchParams.get('money')).toBe('200'))
  })

  test('too little money names the next one', async () => {
    const user = userEvent.setup()
    renderApp('/resell?money=20')
    expect(await screen.findByText(/^No idea for 20/, {}, { timeout: 10_000 })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: /^Show ideas up to/ }))
    expect((await screen.findAllByRole('heading', { name: /Other shops ask more now|It was more expensive before/ }, { timeout: 10_000 })).length).toBeGreaterThan(0)
  })

  test('a difference that is too large is a question first, and the answer takes it away', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell')
    await user.click(await screen.findByRole('button', { name: 'Show' }))
    const before = screen.getAllByRole('button', { name: /It is something else/ })
    await user.click(before[0])
    await waitFor(() => expect(changes).toHaveLength(1))
    await waitFor(() => expect(screen.getAllByRole('button', { name: /It is something else/ })).toHaveLength(before.length - 1))
  })
})

const openPlan = async (path = '/resell') => {
  const user = userEvent.setup()
  const app = renderApp(path)
  await user.click((await screen.findAllByRole('button', { name: /^Plan: Tamashi One/ }))[0])
  return { user, ...app, dialog: within(await screen.findByRole('dialog')) }
}

describe('a purchase', () => {
  test('Enter in a field adds a purchase, not a plan', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/flips')
    await user.click(await screen.findByRole('button', { name: 'Add purchase' }))
    const dialog = within(await screen.findByRole('dialog'))
    await user.type(dialog.getByRole('combobox', { name: 'What it is' }), 'Test lamp')
    await user.type(dialog.getByLabelText(/^Price/), '100')
    await dialog.findByText('You must sell it for at least')
    await user.type(dialog.getByLabelText('Notes'), '{Enter}')
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({ method: 'POST', url: '/api/flips', body: { title: 'Test lamp', planned: false } })
  })

  test('can be saved as a plan, and what is missing is named first', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/flips')
    await user.click(await screen.findByRole('button', { name: 'Add purchase' }))
    const dialog = within(await screen.findByRole('dialog'))
    await user.click(dialog.getByRole('button', { name: 'Save as a plan' }))
    expect((await dialog.findAllByText('Fill this in')).length).toBeGreaterThan(0)
    expect(changes).toHaveLength(0)
    await user.type(dialog.getByRole('combobox', { name: 'What it is' }), 'Test lamp')
    await user.type(dialog.getByLabelText(/^Price/), '100')
    await dialog.findByText('You must sell it for at least')
    await user.click(dialog.getByRole('button', { name: 'Save as a plan' }))
    await waitFor(() => expect(changes[0]).toMatchObject({ body: { title: 'Test lamp', planned: true } }))
  })
})

describe('a plan', () => {
  test('the fee can be emptied, and then it is 0', async () => {
    const { user, dialog, changes } = await openPlan()
    const fee = dialog.getByLabelText<HTMLInputElement>('Fee when selling')
    await user.type(fee, '5')
    await user.clear(fee)
    expect(fee.value).toBe('')
    await user.type(fee, '7')
    expect(fee.value).toBe('7')
    await user.clear(fee)
    await waitFor(() => expect(dialog.getByRole<HTMLButtonElement>('button', { name: 'Save as a plan' }).disabled).toBe(false))
    await user.click(dialog.getByRole('button', { name: 'Save as a plan' }))
    await waitFor(() => expect(changes[0]?.body).toMatchObject({ sellingFeePct: 0 }))
  })

  test('a shop that sells it for less than you need is a warning', async () => {
    const user = userEvent.setup()
    renderApp('/resell', 'full', (url, answer) => {
      const sum = answer as { breakEven?: number; shopsNow?: unknown[] }
      if (url.startsWith('/api/resell/') && sum && typeof sum.breakEven === 'number') sum.shopsNow = [{ shopName: 'Topsport', price: 499, seenOn: '2026-12-04' }, { shopName: 'Dressup', price: 520, seenOn: '2026-12-04' }]
    })
    await user.click((await screen.findAllByRole('button', { name: /^Plan: Tamashi One/ }))[0])
    const dialog = within(await screen.findByRole('dialog'))
    expect(await dialog.findByText(/^Topsport sells it for 499 ₾, less than the .* you need\. A buyer will likely buy it there\.$/)).toBeTruthy()
  })

  test('a shop at just what you need is no warning: without costs that is the shop where you buy', async () => {
    const user = userEvent.setup()
    renderApp('/resell', 'full', (url, answer) => {
      const sum = answer as { breakEven?: number; shopsNow?: unknown[] }
      if (url.startsWith('/api/resell/') && sum && typeof sum.breakEven === 'number') Object.assign(sum, { breakEven: 499, shopsNow: [{ shopName: 'Topsport', price: 499, seenOn: '2026-12-04' }] })
    })
    await user.click((await screen.findAllByRole('button', { name: /^Plan: Tamashi One/ }))[0])
    const dialog = within(await screen.findByRole('dialog'))
    expect(await dialog.findByText('You must sell it for at least')).toBeTruthy()
    expect(dialog.queryByText(/sells it for/)).toBeNull()
  })

  test('begins without a hoped price and never names a profit', async () => {
    const { user, dialog } = await openPlan()
    const hoped = dialog.getByLabelText<HTMLInputElement>('I hope to sell each for')
    expect(hoped.value).toBe('')
    expect(await dialog.findByText('You must sell it for at least')).toBeTruthy()
    expect(dialog.queryByText(/left over/)).toBeNull()
    await user.type(hoped, '1430')
    expect(await dialog.findByText(/If you sell each for 1,430 ₾: 140 ₾ left over\./)).toBeTruthy()
    expect(dialog.getByText(/This is your number, not a forecast/)).toBeTruthy()
    expect(screen.getByRole('dialog').textContent).not.toMatch(/profit/i)
  })

  test('counts pieces, costs and the fee as the app says', async () => {
    const { user, dialog } = await openPlan()
    const pieces = dialog.getByLabelText('Pieces')
    await user.clear(pieces)
    await user.type(pieces, '2')
    expect(await dialog.findByText('2,580 ₾')).toBeTruthy()
    const fee = dialog.getByLabelText('Fee when selling')
    await user.clear(fee)
    await user.type(fee, '10')
    expect(await dialog.findByText(/^1,433\.3/)).toBeTruthy() // 1290 / 0.9
  })

  test('is saved as a plan, not as a purchase', async () => {
    const { user, dialog, changes } = await openPlan()
    await user.click(dialog.getByRole('button', { name: 'Save as a plan' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({ method: 'POST', url: '/api/flips', body: { hopedPriceGel: null, pieces: 1 } })
    expect(changes[0].body).toMatchObject({ planned: true })
  })

  test('becomes a purchase, is sold in parts, and a sale can be taken back', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/flips')
    expect(await screen.findByRole('heading', { name: 'Plans (1)' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: /^I bought it/ }))
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Add purchase' }))
    await waitFor(() => expect(screen.queryByRole('heading', { name: /^Plans/ })).toBeNull())
    expect(changes[0].url).toMatch(/\/api\/flips\/\d+\/buy$/)

    expect(screen.getByRole('heading', { name: 'To sell (4)' })).toBeTruthy()
    await user.click(screen.getAllByRole('button', { name: /^I sold some/ })[0])
    const dialog = within(await screen.findByRole('dialog'))
    const many = dialog.getByLabelText('How many')
    await user.clear(many)
    await user.type(many, '1')
    await user.type(dialog.getByLabelText(/^Money you got/), '1500')
    await user.click(dialog.getByRole('button', { name: 'Save the sale' }))
    await waitFor(() => expect(changes).toHaveLength(2))
    expect(changes[1]).toMatchObject({ method: 'POST', body: { pieces: 1 } })
    const undo = await screen.findAllByRole('button', { name: /^Undo the sale/ })
    await user.click(undo[0])
    await waitFor(() => expect(changes[2]).toMatchObject({ method: 'DELETE' }))
  })
})

describe('when to buy', () => {
  test('describes the past in a table too, and reminds in the cheap month', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/when?view=official')
    expect(await screen.findByText('Lowest in June, 24% below December')).toBeTruthy()
    expect(within(screen.getAllByRole('table', { hidden: true })[0]).getAllByRole('cell', { hidden: true }).map((x) => x.textContent)).toContain('76')
    await user.click(screen.getAllByRole('button', { name: /Egg: Remind me in June/ })[0])
    await waitFor(() => expect(changes[0]).toMatchObject({ method: 'POST', url: '/api/shops/targets', body: { kindCode: 'eggs', remindMonth: 6 } }))
    expect((await screen.findAllByText('We remind you in June')).length).toBeGreaterThan(0)
  })
})

describe('settings', () => {
  test('Undo takes back only its own change', async () => {
    // The message with Undo goes after 8 s; on a busy machine the steps to another page take longer. It stays here so the test checks the undo, not the clock.
    const wait = globalThis.setTimeout
    vi.spyOn(globalThis, 'setTimeout').mockImplementation(((run: () => void, ms?: number) => wait(run, ms === 8000 ? 600_000 : ms)) as typeof setTimeout)
    onTestFinished(() => {
      vi.restoreAllMocks()
    })
    const user = userEvent.setup()
    let now: ShopSettings | undefined
    const { changes } = renderApp('/settings/shops', 'full', (url, answer) => void (url === '/api/shops/settings' && (now = answer as ShopSettings)))
    await user.click(await screen.findByRole('button', { name: 'Alcohol' }))
    await screen.findByRole('button', { name: 'Undo' })
    const words = now!.hiddenWords
    // Something else is saved on another page while the message is still there.
    await user.click(screen.getAllByRole('link', { name: 'Shops' })[0])
    await user.click(await main().findByRole('link', { name: /^Food/ }))
    await user.selectOptions(await screen.findByLabelText('Order'), 'Lowest price')
    await waitFor(() => expect(now!.orders).toContainEqual({ group: 'food', order: 'price', full: false }))
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(now!.hiddenWords).not.toEqual(words))
    expect((changes.at(-1)!.body as ShopSettings).orders).toContainEqual({ group: 'food', order: 'price', full: false })
  })

  test('a removed search comes back to its place, and nothing else goes back', async () => {
    const user = userEvent.setup()
    let now: ShopSettings | undefined
    const { changes } = renderApp('/shops', 'full', (url, answer) => void (url === '/api/shops/settings' && (now = answer as ShopSettings)))
    const before = await main().findAllByRole('button', { name: /^Remove "/ }).then(() => structuredClone(now!))
    await user.click(main().getAllByRole('button', { name: /^Remove "/ })[0])
    await screen.findByRole('button', { name: 'Undo' })
    await waitFor(() => expect(now!.savedSearches).toHaveLength(before.savedSearches.length - 1))
    now!.hintClosed = !before.hintClosed
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(changes).toHaveLength(2))
    expect((changes[1].body as ShopSettings).savedSearches).toEqual(before.savedSearches)
    expect((changes[1].body as ShopSettings).blocks).toEqual(before.blocks)
  })

  test('from when on a difference counts', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/money')
    const smallest = await screen.findByLabelText('Smallest difference of an idea to resell')
    await user.clear(smallest)
    await user.type(smallest, '25{Enter}')
    await waitFor(() => expect(changes[0]?.body).toMatchObject({ goodPricePct: 10, smallestDifferenceGel: 25 }))
  })

  test('a link asks before it throws away what was typed', async () => {
    const user = userEvent.setup()
    renderApp('/settings/watch/1')
    await user.type(await screen.findByLabelText('Name on your watch list'), '!')
    await user.click(screen.getByRole('link', { name: 'Watch list' }))
    await user.click(within(await screen.findByRole('dialog', { name: 'Leave without saving?' })).getByRole('button', { name: 'Cancel' }))
    expect(screen.getByLabelText<HTMLInputElement>('Name on your watch list').value).toMatch(/!$/)
    await user.click(screen.getByRole('link', { name: 'Watch list' }))
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Leave' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Watch list' })).toBeTruthy()
  })

  test('makers can be chosen before anything was read', async () => {
    const user = userEvent.setup()
    renderApp('/settings/watch/3', 'empty')
    await user.type(await screen.findByLabelText('Brand'), 'hua')
    expect(await screen.findByRole('option', { name: /Huawei/ })).toBeTruthy()
  })
})

const theme = (saved: string | null, systemIsDark: boolean) => {
  if (saved) localStorage.setItem('theme', saved)
  document.head.innerHTML = '<meta name="theme-color" content="">'
  delete document.documentElement.dataset.theme
  vi.stubGlobal('matchMedia', () => ({ matches: systemIsDark, addEventListener: () => {} }))
  // oxlint-disable-next-line no-new-func
  new Function('applyTheme', `${readFileSync('public/theme.js', 'utf8').replace('window.applyTheme =', 'applyTheme =')}`)()
  return [document.documentElement.dataset.theme, document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')!.content]
}

describe('the look', () => {
  test.each([
    ['dark', false, ['dark', '#000000']], ['light', true, ['light', '#f5f5f7']], [null, true, [undefined, '#000000']], [null, false, [undefined, '#f5f5f7']],
  ] as const)('is set before the first paint: saved %s, system dark %s', (saved, systemIsDark, expected) => {
    expect(theme(saved, systemIsDark)).toEqual(expected)
    // In the head and without "defer", so no light page is seen first.
    expect(readFileSync('index.html', 'utf8')).toMatch(/<script src="\/theme\.js"><\/script>[\s\S]*<\/head>/)
  })
})

describe('second-hand price', () => {
  test('an idea of a phone says what private ads ask, as a line and never as the reference', async () => {
    renderApp('/resell?kind=phones')
    // The note is seen, not only a tooltip.
    expect(await main().findByText(/^Private ads ask 520 ₾ to 610 ₾ \(middle half of 14 ads at Yarmarka\)\. Careful selling price 494 ₾\. Asked prices, not what they sold for\.$/)).toBeTruthy()
    // Too few or too widely spread ads are said nowhere on the list of ideas.
    expect(main().queryByText(/^Not enough used prices/)).toBeNull()
    expect(main().queryByText('Used prices spread too widely to say.')).toBeNull()
  })

  test('the calculator offers what private ads ask, careful', async () => {
    const user = userEvent.setup()
    renderApp('/resell?kind=phones')
    const line = await main().findByText(/^Private ads ask 520 ₾/)
    await user.click(within(line.closest('li')!).getByRole('button', { name: /^Plan: / }))
    const dialog = within(await screen.findByRole('dialog'))
    await user.click(await dialog.findByRole('button', { name: /^494\s₾, what private ads ask, careful$/ }))
    expect(dialog.getByLabelText<HTMLInputElement>('I hope to sell each for').value).toBe('494')
  })

  test('a purchase says the price to ask, the careful price and what each leaves, or that we cannot say', async () => {
    renderApp('/flips')
    expect(await main().findByText(/^Price to ask: about 560 ₾ \(the middle of 14 private ads\)\. It is 1,041 ₾ short of what you put in, after your fee, if they sell for that\.$/)).toBeTruthy()
    expect(main().getByText(/^Careful price 494 ₾ \(the lower quarter less 5%, as in Spend my budget\): it is 1,166.40 ₾ short of what you put in\.$/)).toBeTruthy()
    expect(main().getByText('Shops sell used ones with a warranty from 575 ₾ (2 at Meore Xeli).')).toBeTruthy()
    expect(main().getAllByText(/^We cannot say what to ask\./).length).toBeGreaterThan(0)
    // First what decides: break-even, shops now and the price to ask. The careful price and the shop-used ones are under "More prices", closed.
    const ask = main().getByText(/^Price to ask: about 560 ₾/)
    const card = ask.closest('li')!
    const order = [...card.querySelectorAll('p')].map((x) => x.textContent!)
    const at = (start: RegExp) => order.findIndex((x) => start.test(x))
    const [need, shops, price] = [at(/^Sell each for at least/), at(/^Shops now from 899/), at(/^Price to ask/)]
    expect(need >= 0 && need < shops && shops < price).toBe(true)
    expect(ask.closest('details')).toBeNull()
    const more = main().getByText(/^Careful price 494/).closest('details')!
    expect([more.open, within(more).getByText('More prices').tagName]).toEqual([false, 'SUMMARY'])
    expect(within(more).getByText(/^Shops sell used ones with a warranty from 575/)).toBeTruthy()
  })

  test('the price to ask can leave something after the fee', async () => {
    renderApp('/flips', 'full', (url, answer) => {
      const flips = answer as FlipsDto
      if (!url.startsWith('/api/flips') || !flips.summary) return
      const one = flips.items.find((x) => x.askGel != null)!
      flips.items = [{ ...one, pieces: 1, piecesLeft: 1, askGel: 765, askLeftOverGel: 116.75, carefulLeftOverGel: 35.29, secondHand: { ...one.secondHand!, price: 679.25, negotiationPct: 5, count: 12 } }]
    })
    expect(await main().findByText('Price to ask: about 765 ₾ (the middle of 12 private ads). It leaves 116.75 ₾ after your fee if it sells for that.')).toBeTruthy()
    expect(main().getByText('Careful price 679.25 ₾ (the lower quarter less 5%, as in Spend my budget): it leaves 35.29 ₾.')).toBeTruthy()
    expect(main().queryByText(/profit/i)).toBeNull()
  })

  test.each([
    [{ state: 'tooFew', count: 7 }, 'Not enough used prices: 7 of 12.'],
    [{ state: 'spread', count: 14 }, 'Used prices spread too widely to say.'],
  ] as const)('a purchase without a price to ask says why: %o', async (why, text) => {
    renderApp('/flips', 'full', (url, answer) => {
      const flips = answer as FlipsDto
      if (!url.startsWith('/api/flips') || !flips.summary) return
      const one = flips.items.find((x) => x.askGel != null)!
      flips.items = [{ ...one, askGel: null, askLeftOverGel: null, carefulLeftOverGel: null, secondHand: { ...one.secondHand!, ...why, needed: 12, low: null, middle: null, high: null, price: null } }]
    })
    expect(await main().findByText(/^We cannot say what to ask\./)).toBeTruthy()
    expect(main().getByText(text)).toBeTruthy()
  })
})

describe('hold or sell', () => {
  const hold = { boughtDayPrice: 1_049, line: 1_049, belowLine: false, lowestSinceBought: false, direction: 'steady', from: 1_049, to: 1_049, judgeOn: null, daysLeft: 30, daysHeld: 10, tiedUpLeft: 2_138, order: 1 } as const

  test('purchases to sell are in the order of the server, with facts and their day and no advice', async () => {
    renderApp('/flips', 'full', (url, answer) => {
      const flips = answer as FlipsDto
      if (!url.startsWith('/api/flips') || !flips.summary) return
      const one = flips.items.find((x) => !x.planned && x.piecesLeft > 0 && x.shopNow)!
      const now = { ...one.shopNow!, price: 999, shopName: 'Gorgia' }
      flips.items = [
        { ...one, id: 101, title: 'LEGO Icons', shopNow: { ...now, price: 400 }, sellBy: '2027-03-01', hold: { ...hold, direction: 'tooEarly', from: null, to: 400, lowestSinceBought: true, judgeOn: '2026-12-18', daysLeft: 58, order: 3 } },
        { ...one, id: 102, title: 'iPhone 15 128GB', shopNow: now, breakEvenGel: 1_125.27, sellBy: '2027-02-01', hold: { ...hold, belowLine: true, lowestSinceBought: true, direction: 'falling', to: 999, daysLeft: 22, order: 2 } },
        { ...one, id: 103, title: 'Dreame Styler', shopNow: null, sellBy: '2027-02-01', hold: { ...hold, to: null, from: null, direction: 'tooEarly', daysLeft: -1, daysHeld: 44, order: 1 } },
      ]
    })
    await main().findByText('Facts, not advice. We see prices and stock, not sales.')
    expect(main().getAllByRole('heading', { level: 3 }).map((x) => x.textContent)).toEqual(['Dreame Styler', 'iPhone 15 128GB', 'LEGO Icons'])
    expect(main().getByText(/^Past the day you gave \(.+\), 2,138 ₾ tied up for 44 days$/)).toBeTruthy()
    expect(main().getByText('Shops now from 999 ₾ (Gorgia), below your break-even 1,125.27 ₾ and below the 1,049 ₾ of the day you bought')).toBeTruthy()
    expect(main().getByText('Falling: 1,049 ₾ → 999 ₾ in 14 days · lowest since you bought')).toBeTruthy()
    expect(main().getByText('Shops now from 400 ₾ (Gorgia)')).toBeTruthy()
    expect(main().getByText(/^Direction: too early to say, judge on 18 Dec.* · lowest since you bought$/)).toBeTruthy()
    expect(main().getAllByText(/^The day you gave: .+\. (22|58) days left\.$/)).toHaveLength(2)
    expect(main().queryByText(/sell now|\bhold\b|will rise|will fall/i)).toBeNull()
  })

  test('the home block To sell follows the line and the order of hold or sell', async () => {
    const one = (createMock('full').handle('GET', '/api/flips').body as FlipsDto).items.find((x) => !x.planned && x.piecesLeft > 0 && x.shopNow)!
    const now = { ...one.shopNow!, price: 1_049, shopName: 'Gorgia' }
    renderApp('/', 'full', (url, answer) => {
      if (url === '/api/shops/settings') (answer as ShopSettings).blocks = [{ code: 'toSell', value: null, shown: true, rows: 5 }]
      if (url !== '/api/shops/home') return
      // In the order of the server. Day 0: he bought at the cheapest shop, below his break-even, and that is no news.
      const flips = [
        { ...one, id: 201, title: 'Bought today', shopNow: now, breakEvenGel: 1_125.27, belowBreakEven: true, hold: { ...hold, daysHeld: 0, order: 2 } },
        { ...one, id: 202, title: 'Cheaper now', shopNow: { ...now, price: 999 }, breakEvenGel: 1_125.27, belowBreakEven: true, hold: { ...hold, belowLine: true, order: 1 } },
      ]
      ;(answer as { blocks: object[] }).blocks = [{ code: 'toSell', value: null, rows: 5, total: 2, lines: [], targets: [], newYear: null, ideas: [], flips }]
    })
    const section = within((await main().findByRole('heading', { name: /^To sell/ })).closest('section')!)
    expect(section.getByRole('link', { name: 'Bought today' }).getAttribute('href')).toBe('/resell/purchases#flip-201')
    expect(section.getAllByText(/less than you need/).map((x) => x.textContent)).toEqual([expect.stringMatching(/^Shops ask less than you need: 999\s₾ \(Gorgia\)$/)])
  })

  test('a message about a purchase opens My purchases', async () => {
    renderApp('/settings/alerts')
    const link = await main().findByRole('link', { name: 'Toyota Prius 2015' })
    expect(link.getAttribute('href')).toBe('/resell/purchases#flip-1')
    expect(main().getByText('Past the day you gave')).toBeTruthy()
    expect(main().getByText(/^Shops now ask 899 ₾, less than your break-even 1,107.90 ₾/)).toBeTruthy()
    expect(main().getByText('Below your break-even')).toBeTruthy()
  })

  test('the made-up purchases carry every state of the facts', () => {
    const flips = createMock('full').handle('GET', '/api/flips').body as FlipsDto
    const holds = flips.items.flatMap((x) => (x.hold ? [x.hold] : []))
    expect(holds.map((h) => h.order).toSorted()).toEqual(holds.map((_, i) => i + 1))
    expect(holds.some((h) => h.daysLeft !== null && h.daysLeft < 0)).toBe(true)
    expect(holds.some((h) => h.belowLine)).toBe(true)
    expect(holds.some((h) => h.direction === 'tooEarly' && h.judgeOn)).toBe(true)
    expect(flips.items.filter((x) => x.planned || x.piecesLeft === 0).every((x) => !x.hold)).toBe(true)
  })
})
