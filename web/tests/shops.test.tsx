import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import type {
  FindsDto, ShopHistoryDto, ShopNewYearDto, ShopPriceDto, ShopPricesDto, ShopProductDto, ShopSettings, ShopsDto, ShopTargetDto } from '../src/api/types'
import { linesOf, pointsOf } from '../src/lib/history'
import { parseSize, sizeText } from '../src/lib/shops'
import { renderApp } from './renderApp'

// The screens of the shops. Every screen in every scenario is also in screens.test.tsx.

const SEARCH = { name: 'What do you want to buy?' }
const GOOD_PRICE = 'when it is a good price'
const EACH = 'when it costs an amount or less'
const PER_LITRE = 'when it costs an amount or less per litre'
const MILK = 1
const COLA = 16
const TOO_CHEAP = 20
const main = () => within(screen.getByRole('main'))
/** The addresses that were asked, in their order. */
const asking = (part: string) => {
  const asked: URLSearchParams[] = []
  return { asked, adapt: (url: string) => void (url.startsWith(part) && asked.push(new URL(url, 'http://x').searchParams)) }
}
const parts = () => within(screen.getByRole('navigation', { name: 'Parts of New Year' }))
const lastOf = <T,>(list: T[]) => list.at(-1)!

describe('home', () => {
  test('the parts stand in the order of the customer, and a hidden one is not there', async () => {
    // As the server: the blocks of /shops/home are the shown ones of the settings, in their order.
    const order = ['endsSoon', 'myList']
    renderApp('/', 'full', (url, answer) => {
      if (url === '/api/shops/settings') {
        const settings = answer as ShopSettings
        settings.blocks = settings.blocks.map((x) => ({ ...x, shown: x.shown && (order.includes(x.code) || x.code === 'glance' || x.code === 'brief') }))
        settings.blocks.sort((a, b) => order.indexOf(a.code) - order.indexOf(b.code))
      }
      if (url !== '/api/shops/home') return
      const home = answer as { blocks: { code: string }[] }
      home.blocks = order.map((code) => home.blocks.find((x) => x.code === code)!)
    })
    await main().findByRole('heading', { name: 'My list' })
    const titles = main().getAllByRole('heading', { level: 2 }).map((x) => x.textContent)
    expect(titles.indexOf('Ends in the next 3 days')).toBeLessThan(titles.indexOf('My list'))
    expect(titles).not.toContain('New Year')
    expect(titles).not.toContain('Worth a look in shops')
  })

  test('"Change this page" saves at once and keeps the focus', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/')
    await user.click(await screen.findByRole('button', { name: 'Change this page' }))
    const up = await screen.findByRole('button', { name: 'Move "Ends in the next 3 days" up' })
    up.focus()
    await user.keyboard('{Enter}')
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Move "Ends in the next 3 days" up' })))
    const codes = () => (lastOf(changes).body as ShopSettings).blocks.map((x) => x.code)
    expect(codes()).toEqual(['glance', 'brief', 'myList', 'newYear', 'ideas', 'endsSoon', 'worthALook', 'secondHand', 'toSell', 'cheaper', 'dataToday'])
    for (let i = 0; i < 5; i++) await user.keyboard('{Enter}')
    // It is the first one now, so "Up" is off and the other button has the focus.
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Move "Ends in the next 3 days" down' })))
    expect(codes()[0]).toBe('endsSoon')
    expect(changes.every((x) => x.method === 'PUT' && x.url === '/api/shops/settings')).toBe(true)
  })

  test.each(['/?budget=25000', '/?city=Tbilisi'])('an old bookmark of the second-hand deals still works: %s', async (path) => {
    renderApp(path)
    expect((await screen.findAllByRole('link', { name: 'Second-hand', current: 'page' })).length).toBeGreaterThan(0)
  })

  test('one search answers for shops and second-hand, and Enter opens the first answer', async () => {
    const user = userEvent.setup()
    renderApp('/')
    await user.type(await screen.findByRole('combobox', SEARCH), 'cola{Enter}')
    expect(await screen.findByRole('heading', { level: 1, name: /Cola/ })).toBeTruthy()
  })

  test('Enter shows the list when shops have something but nothing is exactly that', async () => {
    const user = userEvent.setup()
    renderApp('/', 'full', (url, answer) => {
      if (url.startsWith('/api/shops/search')) Object.assign(answer as object, { kinds: [{ code: 'toys', name: 'Toys', priceCount: 3, brand: null, noReader: false }], firstAnswer: null })
    })
    await user.type(await screen.findByRole('combobox', SEARCH), 'prius{Enter}')
    expect(await main().findByRole('heading', { name: 'In shops' })).toBeTruthy()
    expect(await main().findByRole('heading', { name: 'Second-hand' })).toBeTruthy()
    expect(screen.queryByRole('heading', { level: 1, name: 'Toyota Prius' })).toBeNull()
  })

  test('a price that is gone says since when', async () => {
    renderApp('/shops/kind/cola', 'full', (url, answer) => {
      if (!url.startsWith('/api/finds?')) return
      const [first, second] = (answer as FindsDto).lines
      Object.assign(first.price, { state: 'gone', goneOn: '2026-12-09', current: false, verdict: null })
      Object.assign(second.price, { verdict: 'lowestSeen', facts: [{ code: 'lowestSeen', price: 100, percent: 10, count: 16, day: null, shop: null }] })
    })
    expect(await screen.findByText(/^Not in the offers any more since 9 Dec/)).toBeTruthy()
    expect(screen.getByText('Lowest price we have seen')).toBeTruthy()
    expect(screen.getByText(/^10% below the reduced price of 100.* that it had for 16 days$/)).toBeTruthy()
  })

  test('says that it is filtered, also when the choice leaves no part', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (url === '/api/shops/home') Object.assign(answer as object, { filtered: true, blocks: [] })
    })
    expect(await screen.findByText(/^Only what you want to see/)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Show everything' }).getAttribute('href')).toBe('/shops/offers?offers=0&mine=0')
  })

  test('ideas to resell say up to which money, and open with it', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (url !== '/api/shops/home') return
      const home = answer as { blocks: object[] }
      home.blocks = [{ code: 'ideas', value: '500', rows: 5, total: 0, lines: [], targets: [], newYear: null, ideas: [], flips: [] }]
    })
    const section = within((await main().findByRole('heading', { name: /^Ideas to resell, up to 500/ })).closest('section')!)
    expect(section.getByRole('link', { name: /^See all/ }).getAttribute('href')).toBe('/resell?money=500')
  })

  test.each([
    [true, 'None at the shops and sizes you chose.'],
    [false, 'No idea today.'],
  ])('no idea when the choice hides some (%s) says why', async (filtered, text) => {
    renderApp('/', 'full', (url, answer) => {
      if (url !== '/api/shops/home') return
      Object.assign(answer as object, { filtered, blocks: [{ code: 'ideas', value: '2000', rows: 5, total: 0, lines: [], targets: [], newYear: null, ideas: [], flips: [] }] })
    })
    const section = within((await main().findByRole('heading', { name: /^Ideas to resell, up to 2,000/ })).closest('section')!)
    expect(section.getByText(text, { exact: false })).toBeTruthy()
    expect(section.queryAllByRole('link', { name: 'Show everything' }).map((x) => x.getAttribute('href'))).toEqual(filtered ? ['/resell?money=2000'] : [])
  })

  test('a kind whose prices the choice hides says so, and not that there are none', async () => {
    renderApp('/', 'full', (url, answer) => {
      if (url === '/api/shops/settings') (answer as ShopSettings).blocks.push({ code: 'kind', shown: true, rows: 5, value: 'milk' })
      if (url !== '/api/shops/home') return
      const home = answer as { blocks: object[] }
      home.blocks = [{ code: 'kind', value: 'milk', rows: 5, total: 0, lines: [], targets: [], newYear: null, ideas: [], flips: [] }]
    })
    const section = within((await main().findByRole('heading', { name: 'Milk' })).closest('section')!)
    expect(section.getByText(/^None at the shops and sizes you chose\./)).toBeTruthy()
    expect(section.getByRole('link', { name: 'Show everything' }).getAttribute('href')).toBe('/shops/kind/milk')
    expect(section.queryByText('No prices yet')).toBeNull()
  })

  test('words that fit nothing lead to a price of the customer, with the words in it', async () => {
    const user = userEvent.setup()
    renderApp('/?q=zzzz')
    await user.click(await screen.findByRole('link', { name: 'Add a price yourself' }))
    expect(await screen.findByLabelText<HTMLInputElement>('What is it?')).toHaveProperty('value', 'zzzz')
  })

  test('says when reading is off, and promises nothing', async () => {
    renderApp('/', 'empty')
    expect(await screen.findByText('Reading is switched off')).toBeTruthy()
    expect(screen.queryByText(/The first prices come in a minute/)).toBeNull()
  })

  test('says from when prices can be judged', async () => {
    renderApp('/', 'early')
    expect(await screen.findByText(/^We began on .* From .* we can judge prices that fall from then on/)).toBeTruthy()
  })
})

describe('prices of a kind', () => {
  test('a filter goes into the address and to the app, and can be taken away', async () => {
    const user = userEvent.setup()
    const { asked, adapt } = asking('/api/shops/prices')
    renderApp('/shops/kind/milk?brand=Alazani&offers=1', 'full', adapt)
    await screen.findByRole('checkbox', { name: 'Offers only', checked: true })
    await waitFor(() => expect(lastOf(asked).get('brand')).toBe('Alazani'))
    expect(Object.fromEntries(lastOf(asked))).toMatchObject({ kind: 'milk', offers: 'true', order: 'unit' })
    await user.click((await screen.findAllByRole('button', { name: /^Remove .*Alazani/ }))[0])
    await waitFor(() => expect(lastOf(asked).get('brand')).toBeNull())
    await user.selectOptions(screen.getByLabelText('Order'), 'price')
    await waitFor(() => expect(lastOf(asked).get('order')).toBe('price'))
  })

  test('an opened kind shows everything, offers only what the customer wants to see', async () => {
    const user = userEvent.setup()
    const kind = asking('/api/finds')
    const { unmount } = renderApp('/shops/kind/milk', 'full', kind.adapt)
    await waitFor(() => expect(kind.asked.length).toBeGreaterThan(0))
    expect(lastOf(kind.asked).get('mine')).toBeNull()
    unmount()
    const { asked, adapt } = asking('/api/shops/prices')
    renderApp('/shops/offers', 'full', (url, answer) => {
      adapt(url)
      if (url.startsWith('/api/shops/prices')) (answer as ShopPricesDto).hiddenByMine = 3
    })
    expect(await screen.findByText(/3 prices are hidden/)).toBeTruthy()
    expect(lastOf(asked).get('mine')).toBe('true')
    await user.click(screen.getByRole('button', { name: 'Show everything' }))
    await waitFor(() => expect(lastOf(asked).get('mine')).toBe('false'))
    expect(await screen.findByText(/Everything is shown/)).toBeTruthy()
  })

  test('the sizes of the customer are chosen, and "Any" can be', async () => {
    const user = userEvent.setup()
    const { asked, adapt } = asking('/api/finds?')
    renderApp('/shops/kind/jackets', 'full', (url, answer) => {
      adapt(url)
      if (url === '/api/shops/settings') (answer as ShopSettings).sizes = [{ audience: 'women', type: 'clothes', names: ['M', '38'] }, { audience: 'men', type: 'shoes', names: ['43'] }]
    })
    const size = await screen.findByLabelText<HTMLSelectElement>('Size')
    await waitFor(() => expect(size.selectedOptions[0].textContent).toBe('My sizes (M, 38)')) // not the one of shoes
    expect(lastOf(asked).get('size')).toBe('my')
    await user.selectOptions(size, 'Any')
    await waitFor(() => expect(lastOf(asked).get('size')).toBeFalsy())
  })

  test('says for whom, and that a cheaper shop does not have the size', async () => {
    renderApp('/shops/offers?offers=0&kind=jackets&size=M&shop=fexi')
    expect(await screen.findByText('Modis Saxli asks 189 ₾, but not in the size you chose')).toBeTruthy()
    expect(main().queryByText('Cheaper elsewhere')).toBeNull()
    expect(main().getByText('for men')).toBeTruthy()
  })

  test('New Year with "Show everything" counts everything, also in the next part', async () => {
    const user = userEvent.setup()
    renderApp('/shops/new-year/tree')
    await screen.findByRole('navigation', { name: 'Parts of New Year' })
    const full = parts().getAllByRole('link').map((x) => x.textContent)
    cleanup()
    renderApp('/shops/new-year/tree?mine=0', 'full', (url, answer) => {
      // What the server says without it.
      if (url === '/api/shops/new-year') (answer as ShopNewYearDto).parts.forEach((x) => (x.priceCount = 0))
    })
    await screen.findByRole('navigation', { name: 'Parts of New Year' })
    expect(parts().getAllByRole('link').map((x) => x.textContent)).toEqual(full)
    await user.click(parts().getByRole('link', { name: /^Table/ }))
    expect(await screen.findByText(/Everything is shown/)).toBeTruthy()
    expect(parts().getAllByRole('link').map((x) => x.textContent)).toEqual(full)
  })

  test('the sizes of the customer fit nothing: says so, and one button lifts them', async () => {
    const user = userEvent.setup()
    renderApp('/shops/kind/jackets', 'full', (url, answer) => {
      if (url === '/api/shops/settings') (answer as ShopSettings).sizes = [{ audience: 'women', type: 'clothes', names: ['XS'] }]
      if (url.startsWith('/api/finds?') && url.includes('size=my')) Object.assign(answer as FindsDto, { lines: [], total: 0 })
    })
    expect(await screen.findByText('Nothing with: your sizes (XS)')).toBeTruthy()
    expect(screen.queryByText('No prices here yet')).toBeNull()
    expect(screen.queryByText(/We read this kind at/)).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Without "your sizes (XS)"' }))
    await waitFor(() => expect(screen.queryByText(/^Nothing with/)).toBeNull())
    expect(screen.getByLabelText<HTMLSelectElement>('Size').selectedOptions[0].textContent).toBe('Any')
  })

  test.each(['/shops/offers', '/shops/new-year/warm'])('the wishes of the customer hide everything: %s says so', async (path) => {
    const user = userEvent.setup()
    renderApp(path, 'full', (url, answer) => {
      if (url.startsWith('/api/shops/prices') && url.includes('mine=true')) Object.assign(answer as ShopPricesDto, { lines: [], total: 0, priceCount: 0, hiddenByMine: 3 })
    })
    const title = await screen.findByText('Everything here is hidden by what you want to see')
    expect(screen.queryByText('No prices here yet')).toBeNull()
    await user.click(screen.getAllByRole('button', { name: 'Show everything' }).at(-1)!)
    await waitFor(() => expect(title.isConnected).toBe(false))
    expect(screen.getByText(/Everything is shown/)).toBeTruthy()
  })

  test('no offers is not "no prices"', async () => {
    renderApp('/shops/offers', 'full', (url, answer) => {
      if (url.startsWith('/api/shops/prices') && url.includes('offers=true')) Object.assign(answer as ShopPricesDto, { lines: [], total: 0, priceCount: 0, hiddenByMine: 0 })
    })
    expect(await screen.findByText('Nothing with: Offers only')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Without "Offers only"' })).toBeTruthy()
  })

  test('Shops says that the offers are filtered, also when none is left', async () => {
    renderApp('/shops', 'full', (url, answer) => {
      if (url.startsWith('/api/shops/prices')) Object.assign(answer as ShopPricesDto, { lines: [], total: 0, hiddenByMine: 9 })
    })
    expect(await screen.findByText(/9 prices are hidden/)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Show everything' }).getAttribute('href')).toBe('/shops/offers?mine=0')
  })

  test('names the verdict in words and never the discount of the shop alone', async () => {
    renderApp('/shops/kind/milk')
    expect((await main().findAllByText('Good price')).length).toBeGreaterThan(0)
    for (const says of main().queryAllByText(/^The shop says it was/)) {
      const line = says.closest('li')!.textContent!
      expect(line).toMatch(/Good price|Check it first|Cheaper elsewhere|Above its usual price|Normal price|Too early to say|Offer ended|Old price|Sold out/)
    }
  })

  test('sorted by litre, prices without a size stand apart', async () => {
    renderApp('/shops/offers?offers=0&kind=milk', 'full', (url, answer) => {
      if (!url.startsWith('/api/shops/prices')) return
      const prices = answer as ShopPricesDto
      Object.assign(lastOf(prices.lines), { section: 'noSize' })
      prices.noSizeCount = 1
    })
    expect(await main().findByText('Size not known (1)')).toBeTruthy()
  })

  test.each([
    ['/shops/kind/medicines', 'full', 'No shop lets us read this kind'],
    ['/shops/kind/cola', 'running', 'No shop price for this'],
    ['/shops/kind/milk?brand=Nope', 'full', 'Nothing with: Nope'],
  ] as const)('says why %s is empty: %s', async (path, scenario, title) => {
    renderApp(path, scenario)
    expect(await screen.findByText(title)).toBeTruthy()
  })

  test('when the settings cannot be read, it says so and does not wait for ever', async () => {
    renderApp('/shops/offers', 'error')
    await waitFor(() => expect(main().getAllByRole('alert').length).toBeGreaterThan(0))
    expect(screen.queryByText('Loading')).toBeNull()
  })
})

describe('a product', () => {
  // Wrong data put right (docs/PLAN_0.10.md, section 5).
  const DEAR_LAPTOP = 95, DRILL = 96, NEVER_IN_STOCK = 97, SOLD_OUT_MILK = 9

  test('a price far from its kind is a question, with the middle of the kind', async () => {
    renderApp(`/shops/products/${DEAR_LAPTOP}`)
    expect(await screen.findByText('Far from others of its kind (middle price 1,849 ₾). Check it first: it may be another thing or a wrong price.')).toBeTruthy()
    expect((await screen.findAllByText('Check it first', {}, { timeout: 10_000 })).length).toBeGreaterThan(0)
  })

  // Its own test: under load the kind page took longer than one shared timeout after the product page and its cleanup.
  test('a price far from its kind is a question on the page of its kind too', async () => {
    renderApp('/shops/kind/laptops')
    expect(await screen.findByRole('heading', { level: 1, name: 'Laptops' }, { timeout: 20_000 })).toBeTruthy()
    await waitFor(() => expect(screen.getAllByText(/^Far from others of its kind/).length).toBe(2), { timeout: 20_000 })
  })

  test('an old price of the shop more than 5 times this one is not shown', async () => {
    renderApp(`/shops/products/${DRILL}`)
    const says = (await screen.findByText('What the shop says')).closest('div')!
    expect(says.textContent).toContain("The shop's old price is more than 5 times this one, so it is not shown.")
    expect(screen.queryByText(/899/)).toBeNull()
  })

  test('a sold-out product says since when, and one never in stock says nothing about a sale', async () => {
    renderApp(`/shops/products/${SOLD_OUT_MILK}`)
    expect(await screen.findByText(/^Sold out at Kalaki Market since .+. Last price 3.49 ₾.$/)).toBeTruthy()
    cleanup()
    renderApp(`/shops/products/${NEVER_IN_STOCK}`)
    // The newest price, which the shop may have set after that day.
    const said = await screen.findByText(/^Sold out when we first saw it on .+. Last price 175 ₾.$/)
    expect(said.textContent).not.toMatch(/since|sells|sold out at/i)
    expect(screen.getByRole('heading', { name: 'Price over time' })).toBeTruthy()
  })

  test('answers with three voices that are never mixed', async () => {
    renderApp(`/shops/products/${MILK}`)
    for (const voice of ['What we saw', 'What other shops ask', 'What the shop says']) expect(await screen.findByText(voice)).toBeTruthy()
    const says = screen.getByText('What the shop says').closest('div')!
    expect(says.textContent).toMatch(/The shop says it was/)
    expect(screen.getByText('What we saw').closest('div')!.textContent).not.toContain('The shop says')
  })

  test('the middle of two other shops lies between them, as in the real app', async () => {
    renderApp(`/shops/products/${COLA}`)
    expect((await screen.findAllByText(/24% below the middle of 2 other shops \(2\.60 ₾\)/)).length).toBeGreaterThan(0)
  })

  test('"to resell" names no difference before the question is clear', async () => {
    renderApp(`/shops/products/${TOO_CHEAP}`)
    expect((await screen.findAllByText('Check it first')).length).toBeGreaterThan(0)
    expect(screen.getByText(/^First the question above/)).toBeTruthy()
    expect(await screen.findByRole('heading', { name: 'To resell' })).toBeTruthy()
    expect(screen.queryByText(/Between the two/)).toBeNull()
  })

  test('a lower price that is a question stands at the top, in the list, and nobody says "about the same"', async () => {
    const { unmount } = renderApp(`/shops/products/${TOO_CHEAP}`)
    const question = 'Bazari Plus asks 0.95 ₾. Check it first: is it the same thing?'
    expect((await screen.findByText(question)).closest('dl')).toBeNull()
    expect(screen.queryByText(/About the same/)).toBeNull()
    expect(screen.getByText(/^Look at the question above first/)).toBeTruthy()
    unmount()
    renderApp('/shops/kind/cola')
    expect(await screen.findByText(/^57% less than at Kalaki Market .*Is it the same thing/)).toBeTruthy()
  })

  test('a price that was saved by mistake can be deleted, also below another price of the shop', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/christmas-trees')
    await user.click(await screen.findByRole('link', { name: /Sochi Design/ }))
    await user.click(await screen.findByRole('button', { name: 'Delete the saved price' }))
    expect(await screen.findByText('The saved price is deleted')).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Delete the saved price' })).toBeNull())
    expect(changes).toEqual([{ method: 'DELETE', url: expect.stringMatching(/^\/api\/shops\/typed\/\d+$/), body: undefined }])
  })

  test('only what the customer saved has the button below another price of the shop', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp(`/shops/products/${COLA}`, 'full', (url, answer) => {
      if (!url.startsWith('/api/shops/products/')) return
      const [price] = (answer as ShopProductDto).prices
      const other = { price: 1.5, priceFor: 'piece', state: 'current', seenOn: price.seenOn, offerUntil: null, url: null, linkTo: 'none' } as const
      price.otherSites = [{ ...other, itemId: 77, place: 'chainOffer' }, { ...other, itemId: 78, place: 'saved' }]
    })
    await user.click(await screen.findByRole('button', { name: 'Delete the saved price' }))
    await waitFor(() => expect(changes.map((x) => x.url)).toEqual(['/api/shops/typed/78']))
  })

  test('a link to a shop tells the shop nothing about us', async () => {
    renderApp(`/shops/products/${COLA}`)
    const links = await screen.findAllByRole('link', { name: /^Open (at the shop|on)/ })
    for (const link of links) expect(link.getAttribute('rel')).toContain('noreferrer')
  })
})

/** Types a price of something that no shop has, up to the answer. */
async function typeWalnuts(user: ReturnType<typeof userEvent.setup>, name = 'Walnuts from the market') {
  await user.type(await screen.findByLabelText('What is it?'), name)
  await user.type(screen.getByLabelText('Kind'), 'Fruit and vegetables{Enter}')
  await user.type(screen.getByLabelText('Price'), '18')
  await user.type(screen.getByLabelText('Shop'), 'Bazari')
  await user.click(screen.getByRole('button', { name: 'Save the price' }))
  await screen.findByText('Your price is saved')
}

describe('something that only the customer knows', () => {
  test('is called as they called it: in the answer, on its page, in the dialog, on the list and on Home', async () => {
    const user = userEvent.setup()
    renderApp('/shops/add', 'empty')
    for (const name of ['Walnuts', 'Tomatoes']) {
      await typeWalnuts(user, name)
      expect(screen.getByText(`You wrote: ${name}`)).toBeTruthy()
      await user.click(screen.getByRole('link', { name: 'Open the product' }))
      await user.click(await screen.findByRole('button', { name: 'Tell me when' }))
      const dialog = within(screen.getByRole('dialog'))
      expect(await dialog.findByText(`You wrote: ${name}`)).toBeTruthy()
      await user.click(dialog.getByRole('radio', { name: GOOD_PRICE }))
      await user.click(dialog.getByRole('button', { name: 'Track it' }))
      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
      expect(screen.queryByText(/^Title on the site/)).toBeNull()
      await user.click(screen.getByRole('link', { name: 'I saw another price' }))
      expect(await main().findByText(`You wrote: ${name}`)).toBeTruthy()
      await user.click(screen.getAllByRole('link', { name: 'Shops' })[0])
      await user.click((await screen.findAllByRole('link', { name: 'Add a price yourself' }))[0])
    }
    await user.click(screen.getAllByRole('link', { name: 'My list' })[0])
    expect(await screen.findByRole('switch', { name: 'Look out for Walnuts' })).toBeTruthy()
    for (const name of ['Walnuts', 'Tomatoes']) expect(main().getByText(`You wrote: ${name}`)).toBeTruthy()
    await user.click(screen.getAllByRole('link', { name: 'Home' })[0])
    const list = within((await main().findByRole('heading', { level: 2, name: 'My list' })).closest('section')!)
    for (const name of ['Walnuts', 'Tomatoes']) expect(list.getByText(`You wrote: ${name}`)).toBeTruthy()
  })

  test('is gone with its only price, and the page of the kind says so', async () => {
    const user = userEvent.setup()
    renderApp('/shops/add', 'empty')
    await typeWalnuts(user)
    await user.click(screen.getByRole('link', { name: 'Open the product' }))
    await user.click(await screen.findByRole('button', { name: 'Delete my price' }))
    expect(await screen.findByText('Your price is deleted')).toBeTruthy()
    expect(await screen.findByText('No shop price for this')).toBeTruthy()
    expect(screen.getByRole('heading', { level: 1, name: 'Fruit and vegetables' })).toBeTruthy()
    expect(screen.queryByText(/The latest refresh failed/)).toBeNull()
  })

  test('with prices of shops, its page stays', async () => {
    const user = userEvent.setup()
    renderApp(`/shops/add?product=${COLA}`)
    await user.type(await screen.findByLabelText('Price'), '5')
    await user.type(screen.getByLabelText('Shop'), 'Bazari')
    await user.click(screen.getByRole('button', { name: 'Save the price' }))
    await user.click(await screen.findByRole('link', { name: 'Open the product' }))
    // The words are those of the shop, also next to a price of the customer.
    expect(await screen.findByText(/^Title on the site/)).toBeTruthy()
    await user.click(await screen.findByRole('button', { name: 'Delete my price' }))
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Delete my price' })).toBeNull())
    expect(screen.getByRole('heading', { level: 1, name: /^Cola/ })).toBeTruthy()
  })
})

const tooEarly = (judgeFrom: string, price: Partial<ShopPriceDto> = {}) => (url: string, answer: unknown) => {
  if (url === '/api/shops') (answer as ShopsDto).reading.judgeFrom = judgeFrom
  if (url.startsWith('/api/shops/products/')) Object.assign((answer as ShopProductDto).cheapest!, { verdict: 'tooEarly', ...price })
}

describe('from when on a price can be judged', () => {
  const promise = /^We can judge prices that fall from/

  test('is said before that day', async () => {
    renderApp(`/shops/products/${COLA}`, 'full', tooEarly('2999-01-01'))
    expect(await screen.findByText(promise)).toBeTruthy()
  })

  test('the tag "Too early to say" names the day too, the later of that day and 14 days after the price was first seen', async () => {
    renderApp(`/shops/products/${COLA}`, 'full', tooEarly('2999-01-01', { facts: [{ code: 'sinceDay', price: null, percent: null, count: null, day: '2999-01-10', shop: null, unit: null }] }))
    expect((await screen.findAllByText(/^: from 24 Jan(uary)?( 2999)?$/)).length).toBeGreaterThan(0)
  })

  test.each<[string, string, Partial<ShopPriceDto>]>([
    ['after that day', '2026-11-08', {}],
    ['for a typed price', '2999-01-01', { place: 'typed' }],
    ['for a saved price', '2999-01-01', { place: 'saved', savedOn: '2026-12-04' }],
  ])('is not said %s', async (_, day, price) => {
    renderApp(`/shops/products/${COLA}`, 'full', tooEarly(day, price))
    expect((await screen.findAllByText('Too early to say')).length).toBeGreaterThan(0)
    await expect(screen.findByText(promise, undefined, { timeout: 1000 })).rejects.toThrow()
  })
})

describe('"Tell me when"', () => {
  test('asks what fits before it is saved, and saves what was chosen', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/jackets')
    await user.click(await screen.findByRole('button', { name: 'Track this kind' }))
    const dialog = within(screen.getByRole('dialog'))
    expect(await dialog.findByText(/^We know \d+ prices? now$/)).toBeTruthy()
    await user.click(dialog.getByRole('radio', { name: EACH }))
    await user.type(dialog.getByLabelText('Amount'), '120')
    const size = dialog.getByLabelText<HTMLSelectElement>('Size')
    await user.selectOptions(size, 'M')
    await user.click(dialog.getByRole('button', { name: 'Track it' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toEqual({
      method: 'POST',
      url: '/api/shops/targets',
      body: { productId: null, kindCode: 'jackets', brand: null, sizeAmount: null, sizeUnit: null, sizeName: 'M', forWhom: null, shopCode: null, goodPrice: false, amount: 120, perUnit: false, active: true, anyFall: false, lookAgainDays: null, remindMonth: null },
    })
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  test('without an amount it names the cheapest of all prices, and with a good price it says so', async () => {
    const user = userEvent.setup()
    renderApp('/shops/kind/jackets')
    await user.click(await screen.findByRole('button', { name: 'Track this kind' }))
    const dialog = within(screen.getByRole('dialog'))
    // The overall of a child has no good price, but it is the cheapest one.
    expect(await dialog.findByText(/^The cheapest: .* 99 ₾ at Modis Saxli/)).toBeTruthy()
    await user.click(dialog.getByRole('radio', { name: EACH }))
    await user.click(dialog.getByRole('button', { name: 'Track it' }))
    expect(dialog.getByText(/^The cheapest: .* 99 ₾/)).toBeTruthy()
    await user.click(dialog.getByRole('radio', { name: GOOD_PRICE }))
    expect(await dialog.findByText(/^The cheapest good price: .* 129 ₾/, {}, { timeout: 3000 })).toBeTruthy()
  })

  test('does not say that a price fits when it is above the amount', async () => {
    const user = userEvent.setup()
    renderApp('/shops/kind/jackets')
    await user.click(await screen.findByRole('button', { name: 'Track this kind' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.click(dialog.getByRole('radio', { name: EACH }))
    await user.type(dialog.getByLabelText('Amount'), '50')
    expect(await dialog.findByText(/^The cheapest: .* 99 ₾/)).toBeTruthy()
    expect(dialog.queryByText(/\bfits?\b/)).toBeNull()
  })

  test('takes over for whom the page shows clothes', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/jackets?for=men')
    await user.click(await screen.findByRole('button', { name: 'Track this kind' }))
    const dialog = within(screen.getByRole('dialog'))
    expect(await dialog.findByText(/^The cheapest: .* 189 ₾/)).toBeTruthy()
    expect((await dialog.findByLabelText<HTMLSelectElement>('For')).value).toBe('men')
    await user.click(dialog.getByRole('radio', { name: EACH }))
    await user.type(dialog.getByLabelText('Amount'), '150')
    await user.click(dialog.getByRole('button', { name: 'Track it' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0].body).toMatchObject({ kindCode: 'jackets', forWhom: 'men' })
    await user.click(screen.getAllByRole('link', { name: 'My list' })[0])
    expect((await main().findByRole('link', { name: /^Jackets and coats, for men$/ })).getAttribute('href')).toBe('/shops/kind/jackets?for=men')
  })

  test.each(['/my-list', '/'])('%s says "Check it first" at a price that is a question', async (path) => {
    renderApp(path, 'full', (url, answer) => {
      const targets = url === '/api/shops/targets' ? (answer as ShopTargetDto[]) : url === '/api/shops/home' ? (answer as { blocks: { targets: ShopTargetDto[] }[] }).blocks.flatMap((x) => x.targets) : []
      for (const x of targets.slice(0, 1)) x.now!.price.verdict = 'checkFirst'
    })
    const list = path === '/' ? within((await main().findByRole('heading', { level: 2, name: 'My list' })).closest('section')!) : main()
    expect((await list.findAllByText(/Check it first/)).length).toBe(1)
  })

  test('says at once when the amount is reached already', async () => {
    const user = userEvent.setup()
    renderApp('/shops/kind/milk?brand=Alazani') // milk alone is tracked in the full scenario: its page links to that line
    await user.click(await screen.findByRole('button', { name: 'Track this kind' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.click(dialog.getByRole('radio', { name: PER_LITRE }))
    await user.type(dialog.getByLabelText('Amount'), '100')
    expect(await dialog.findByText(/^This is reached already/, {}, { timeout: 3000 })).toBeTruthy()
  })

  test('a pasted link of a product that we know chooses that product', async () => {
    const user = userEvent.setup()
    const { createMock } = await import('../dev/mock')
    const mock = createMock('full')
    const known = [...Array(40).keys()].map((id) => mock.handle('GET', `/api/shops/products/${id + 1}`).body as ShopProductDto | undefined)
      .find((x) => x?.prices?.some((p) => p.place === 'online' && p.url))!
    renderApp('/my-list')
    await user.click(await screen.findByRole('button', { name: 'Track something' }))
    const dialog = within(await screen.findByRole('dialog'))
    await user.click(dialog.getByRole('combobox', { name: 'What?' }))
    await user.paste(known.prices.find((p) => p.place === 'online' && p.url)!.url!)
    expect(await dialog.findByText(known.name)).toBeTruthy()
    expect(dialog.getByRole('button', { name: 'Choose something else' })).toBeTruthy()
  })

  test('"Where" offers only the shops that have the kind, with their prices', async () => {
    const user = userEvent.setup()
    renderApp('/my-list')
    await user.click(await screen.findByRole('button', { name: 'Track something' }))
    const dialog = within(await screen.findByRole('dialog'))
    await user.type(dialog.getByRole('combobox', { name: 'What?' }), 'milk')
    await user.click(await dialog.findByRole('option', { name: /^Milk/ }))
    const where = await dialog.findByLabelText<HTMLSelectElement>('Where')
    await waitFor(() => expect(where.options.length).toBeGreaterThan(1))
    const shops = [...where.options].slice(1).map((x) => x.textContent ?? '')
    expect(shops.every((x) => /\(\d[\d,]*\)$/.test(x))).toBe(true)
  })

  test('a line of the list can be paused and removed', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/my-list')
    await user.click((await screen.findAllByRole('switch', { name: /^Look out for/ }))[0])
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({ method: 'PUT', body: { active: false } })
  })
})

describe('a price of the customer', () => {
  test('is saved with its size, and answered at once', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/add')
    await user.type(await screen.findByLabelText('What is it?'), 'Milk Alazani')
    const kind = screen.getByLabelText('Kind')
    await waitFor(() => expect(screen.getByLabelText('Kind')).toBeTruthy())
    await user.type(kind, 'Milk')
    await user.keyboard('{Enter}')
    await user.type(screen.getByLabelText('Size'), '930')
    await user.selectOptions(screen.getByLabelText('In'), 'ml')
    await user.type(screen.getByLabelText('Price'), '3.1')
    await user.type(screen.getByLabelText('Shop'), 'kalaki market')
    await user.click(screen.getByRole('button', { name: 'Save the price' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({
      method: 'POST',
      url: '/api/shops/typed',
      body: { productId: null, name: 'Milk Alazani', kindCode: 'milk', sizeAmount: 0.93, sizeUnit: 'l', price: 3.1, priceFor: 'piece', shopCode: 'kalaki', shopName: null, offerUntil: null, url: null },
    })
    expect(await screen.findByText('Your price is saved')).toBeTruthy()
    expect(screen.getByText(/^We could not match it with another current price/)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Look at Milk' }).getAttribute('href')).toBe('/shops/kind/milk')
    expect(screen.queryByText(/^Perhaps one of these is the same/)).toBeNull()
  })

  test('without a match, shows what has the same words', async () => {
    const user = userEvent.setup()
    renderApp('/shops/add')
    await user.type(await screen.findByLabelText('What is it?'), 'cola')
    await user.type(screen.getByLabelText('Kind'), 'Cola{Enter}')
    await user.type(screen.getByLabelText('Price'), '9')
    await user.type(screen.getByLabelText('Shop'), 'Bazari')
    await user.click(screen.getByRole('button', { name: 'Save the price' }))
    const same = (await screen.findByText(/^Perhaps one of these is the same/)).parentElement!
    expect(within(same).getAllByRole('link').some((x) => x.getAttribute('href')!.startsWith('/shops/products/'))).toBe(true)
    expect(screen.queryByText(/^We could not match it/)).toBeNull()
  })

  test('its name says the kind, until the customer says it', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/add')
    const name = await screen.findByLabelText('What is it?')
    await user.type(name, 'Milk from the village')
    expect(await screen.findByRole('button', { name: 'Remove Milk' }, { timeout: 3000 })).toBeTruthy()
    expect(screen.getByLabelText<HTMLSelectElement>('In').value).toBe('l')
    await user.click(screen.getByRole('button', { name: 'Remove Milk' }))
    await user.type(name, ' cheese')
    await new Promise((done) => setTimeout(done, 600))
    expect(screen.queryByRole('button', { name: /^Remove/ })).toBeNull() // it was taken away, so it stays away
    await user.type(screen.getByLabelText('Kind'), 'Cheese{Enter}')
    await user.type(screen.getByLabelText('Price'), '12')
    await user.type(screen.getByLabelText('Shop'), 'Bazari')
    await user.click(screen.getByRole('button', { name: 'Save the price' }))
    await waitFor(() => expect(changes[0].body).toMatchObject({ kindCode: 'cheese' }))
  })

  test('the unit follows the kind, until the customer chooses one', async () => {
    const user = userEvent.setup()
    renderApp('/shops/add')
    const kind = await screen.findByLabelText('Kind')
    const unit = screen.getByLabelText<HTMLSelectElement>('In')
    expect(unit.value).toBe('piece')
    for (const [name, expected] of [['Milk', 'l'], ['Cheese', 'kg'], ['Toilet paper', 'piece']]) {
      await user.type(kind, `${name}{Enter}`)
      await waitFor(() => expect(unit.value).toBe(expected)) // the list of kinds can come late on a busy machine
    }
    await user.selectOptions(unit, 'g')
    await user.type(kind, 'Milk{Enter}')
    expect(unit.value).toBe('g')
  })

  test('boots have no litres', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/add')
    await user.type(await screen.findByLabelText('What is it?'), 'Nike black 43')
    await user.type(screen.getByLabelText('Size'), '43') // before the kind is known
    await user.type(screen.getByLabelText('Kind'), 'Boots{Enter}')
    expect(screen.queryByLabelText('Size')).toBeNull()
    await user.type(screen.getByLabelText('Price'), '199')
    await user.type(screen.getByLabelText('Shop'), 'Bazari')
    await user.click(screen.getByRole('button', { name: 'Save the price' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0].body).toMatchObject({ kindCode: 'boots', sizeAmount: null, sizeUnit: null })
  })
})

describe('settings', () => {
  test('"What I want to see" is saved without touching the order of the home page', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/shops')
    await user.click(await screen.findByRole('checkbox', { name: 'Children' }))
    await user.type(screen.getByLabelText('Women, shoes'), '38{Enter}')
    await user.type(screen.getByLabelText('Words I do not want'), 'fur{Enter}')
    await waitFor(() => expect(changes).toHaveLength(3))
    const body = changes[2].body as ShopSettings
    expect(body).toMatchObject({ audiences: ['women', 'men'], sizes: [{ audience: 'women', type: 'shoes', names: ['38'] }], hiddenWords: ['ბეწვი'] })
    expect(body.blocks).toHaveLength(11)
    await user.click(screen.getAllByRole('button', { name: 'Undo' }).at(-1)!)
    await waitFor(() => expect(changes).toHaveLength(4))
    expect(changes[3].body).toMatchObject({ audiences: ['women', 'men'], hiddenWords: [] })
  })

  test('values with commas between them are several', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/shops')
    await user.type(await screen.findByLabelText('Women, clothes'), 'S, M;S,{Enter}')
    await user.type(screen.getByLabelText('Words I do not want'), 'betsvi, only, x{Enter}')
    await waitFor(() => expect(changes).toHaveLength(2))
    expect(changes[1].body).toMatchObject({ sizes: [{ audience: 'women', type: 'clothes', names: ['S', 'M'] }], hiddenWords: ['betsvi', 'only'] })
  })

  test('sizes are suggested for each of women, men and children', async () => {
    const asked: string[] = []
    renderApp('/settings/shops', 'full', (url) => void (url.startsWith('/api/shops/suggest') && asked.push(url)))
    await screen.findByLabelText('Women, shoes')
    await waitFor(() => expect(asked.some((x) => /kind=shoes/.test(x) && /whom=children/.test(x))).toBe(true))
    expect(asked.some((x) => /kind=clothes/.test(x) && /whom=women/.test(x))).toBe(true)
  })

  test('Enter in a picker takes only what begins with the words', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/shops')
    const kinds = await screen.findByLabelText('Kinds')
    await user.type(kinds, 'mil{Enter}')
    await waitFor(() => expect(changes).toHaveLength(1))
    expect((changes[0].body as ShopSettings).kinds).toEqual(['milk'])
    // Now only words in other letters fit "mil", as მილი, a pipe. Enter leaves the list open.
    await user.type(kinds, 'mil{Enter}')
    expect(await screen.findByRole('listbox')).toBeTruthy()
    expect(changes).toHaveLength(1)
  })

  test('a kind is found by the words of the search', async () => {
    const user = userEvent.setup()
    renderApp('/settings/shops')
    await user.type(await screen.findByLabelText('Kinds'), 'რძე')
    expect(await screen.findByRole('option', { name: /^Milk ?[0-9]/ })).toBeTruthy()
  })

  test('how often a shop is read is saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    // A text query: role queries over 300 sites are slow in the test browser.
    await user.click((await screen.findByText('kalaki.example', { selector: 'button span' })).closest('button')!)
    const often = (await screen.findAllByLabelText<HTMLSelectElement>('How often'))[0]
    await user.selectOptions(often, 'Once a week')
    await user.click(within(often.closest('form')!).getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0].body).toMatchObject({ readEveryDays: 7 })
  })

  test('the files of the shops have no category of second-hand', async () => {
    const user = userEvent.setup()
    renderApp('/settings/data')
    // The page loads when it is first opened: the search of the header is there before it.
    const choice = await waitFor(() => {
      const found = screen.getAllByRole<HTMLSelectElement>('combobox').find((x) => x instanceof HTMLSelectElement && [...x.options].some((o) => o.value === 'shop_prices'))
      if (!found) throw new Error('The page is not there yet')
      return found
    })
    await user.selectOptions(choice, 'shop_prices')
    const link = screen.getAllByRole('link').map((x) => x.getAttribute('href')!).find((x) => x.includes('/export'))!
    expect(link).toContain('shop_prices')
    expect(link).not.toContain('category')
  })
})

const period = (firstDay: string, lastDay: string, price: number, priceFor = 'piece') => ({ firstDay, lastDay, price, priceFor })

describe('sizes and history', () => {
  test.each([
    ['930 ml', 0.93, 'l'],
    ['2 l', 2, 'l'],
    ['400 g', 0.4, 'kg'],
    ['10 pieces', 10, 'piece'],
    ['1 piece', 1, 'piece'],
  ])('%s', (text, sizeAmount, sizeUnit) => {
    expect(parseSize(text)).toEqual({ sizeAmount, sizeUnit })
    expect(sizeText(sizeAmount, sizeUnit)).toBe(text)
  })
  test('a size of clothes is no amount', () => expect(['M', '38', '43 1/3'].map(parseSize)).toEqual([null, null, null]))

  test('a day without a look is a gap, and prices for another amount are left out', () => {
    const history = [
      { itemId: 1, shopName: 'A', periods: [period('2026-12-01', '2026-12-02', 3), period('2026-12-04', '2026-12-04', 2), period('2026-12-03', '2026-12-03', 1, 'kg')] },
      { itemId: 2, shopName: 'B', periods: [period('2026-11-01', '2026-12-04', 9, 'kg')] },
    ] as unknown as ShopHistoryDto[]
    const lines = linesOf(history, 'piece')
    expect(lines.map((x) => x.name)).toEqual(['A'])
    expect(pointsOf(lines).map((x) => [x.day, ...x.prices])).toEqual([['2026-12-01', 3], ['2026-12-02', 3], ['2026-12-03', null], ['2026-12-04', 2]])
    expect(pointsOf([])).toEqual([])
  })
})
