import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test, vi } from 'vitest'
import { hasModel, modelOf } from '../src/lib/item'
import { Chip } from '../src/components/Chip'
import { buttonClass, chipClass } from '../src/components/ui'
import { targetOf } from '../src/lib/targetOf'
import { renderApp } from './renderApp'

// Each screen easier: the findings of the audit of 0.11 (docs/PLAN_0.12.md, section 6) that have no test file of their own area.

const main = () => within(screen.getByRole('main'))
const shopLine = (name: string, brand: string | null) => ({ name, brand })
const primaries = () => [...screen.getByRole('main').querySelectorAll('a, button, summary')].filter((x) => x.className.includes('bg-accent px-4 text-white'))

describe('a saved search that a tracked line can hold (finding 13)', () => {
  test.each([
    ['/shops/kind/milk', { kindCode: 'milk', brand: null, shopCode: null, size: null, forWhom: null }],
    ['/shops/kind/milk?brand=Alazani&shop=kalaki', { kindCode: 'milk', brand: 'Alazani', shopCode: 'kalaki', size: null, forWhom: null }],
    ['/shops/kind/boots?size=42&for=men', { kindCode: 'boots', brand: null, shopCode: null, size: '42', forWhom: 'men' }],
    ['/shops/find?kind=phones&brand=Apple', { kindCode: 'phones', brand: 'Apple', shopCode: null, size: null, forWhom: null }],
    // The order of a list is no filter: the line holds the same things.
    ['/shops/kind/milk?order=price', { kindCode: 'milk', brand: null, shopCode: null, size: null, forWhom: null }],
    ['/shops/kind/boots?size=any', { kindCode: 'boots', brand: null, shopCode: null, size: null, forWhom: null }],
  ])('%s maps to a line', (path, line) => {
    expect(targetOf(path)).toEqual(line)
  })

  test.each([
    '/shops/find?q=iphone%2013', // words
    '/shops/find?kind=phones&q=iphone', // words with a kind
    '/shops/find', // no kind
    '/shops/offers?kind=milk', // a list of offers
    '/shops/kind/milk?valid=1',
    '/shops/kind/milk?priceFor=kg',
    '/shops/new-year/table', // a part of the New Year
    '/shops/kind/milk?brand=Alazani|Kalaki', // two brands: a line holds one
    '/shops/kind/boots?size=my', // my sizes are several
    '/shops/kind/boots?for=pets', // nobody we know
    '/shops/kind/milk?max=3', // a price limit is a condition of its own
    '/resell?kind=tech',
    '/second-hand?q=prius',
  ])('%s maps to none', (path) => {
    expect(targetOf(path)).toBeNull()
  })
})

describe('Save search with Tell me when (finding 13)', () => {
  test('a kind and a brand offer "Tell me when", and saving makes the tracked line too', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk?brand=Alazani')
    await user.click(await main().findByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    await user.selectOptions(dialog.getByLabelText('Tell me when'), 'goodPrice')
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/shops/targets')).toBe(true))
    expect(changes.find((x) => x.url === '/api/shops/targets')!.body).toMatchObject({ kindCode: 'milk', brand: 'Alazani', goodPrice: true, productId: null })
    expect(changes.some((x) => x.url === '/api/shops/settings')).toBe(true)
    expect(await screen.findByText('Search saved, and tracked')).toBeTruthy()
    expect(screen.queryByRole('dialog', { name: 'Save search' })).toBeNull()
  })

  test('when the tracked line cannot be made, the error stays in the dialog and the search is not saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk?brand=Alazani')
    const mocked = globalThis.fetch
    vi.stubGlobal('fetch', (url: string, init: RequestInit = {}) =>
      url === '/api/shops/targets' && init.method === 'POST' ? Promise.resolve(new Response(JSON.stringify({ status: 400, detail: 'No such kind' }), { status: 400 })) : mocked(url, init))
    await user.click(await main().findByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    await user.selectOptions(dialog.getByLabelText('Tell me when'), 'goodPrice')
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    expect(await dialog.findByText('No such kind')).toBeTruthy()
    expect(screen.getByRole('dialog', { name: 'Save search' })).toBeTruthy()
    expect(changes.some((x) => x.url === '/api/shops/settings')).toBe(false)
    expect(main().getByRole('button', { name: 'Save search' })).toBeTruthy()
  })

  test('a kind already tracked: Save search says it is on your list and makes no second line, and Track this kind is a link to it', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk') // the full scenario tracks milk
    expect(await main().findByRole('link', { name: 'It is on your list' })).toBeTruthy()
    expect(main().queryByRole('button', { name: 'Track this kind' })).toBeNull()
    await user.click(main().getByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    expect(dialog.getByRole('link', { name: 'It is on your list' })).toBeTruthy()
    expect(dialog.queryByLabelText('Tell me when')).toBeNull()
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/shops/settings')).toBe(true))
    expect(changes.some((x) => x.url === '/api/shops/targets')).toBe(false)
  })

  test('once saved and tracked, Track this kind is no longer offered', async () => {
    const user = userEvent.setup()
    renderApp('/shops/kind/milk?brand=Alazani')
    expect(await main().findByRole('button', { name: 'Track this kind' })).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    await user.selectOptions(dialog.getByLabelText('Tell me when'), 'goodPrice')
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    expect(await main().findByRole('link', { name: 'It is on your list' })).toBeTruthy()
    expect(main().queryByRole('button', { name: 'Track this kind' })).toBeNull()
  })

  test('"Tell me when" starts at each new lowest price, as in 0.11, and saving at once makes that line', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk?brand=Alazani')
    await user.click(await main().findByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    expect((dialog.getByLabelText('Tell me when') as HTMLSelectElement).value).toBe('anyFall')
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/shops/settings')).toBe(true))
    expect(changes.find((x) => x.url === '/api/shops/targets')!.body).toMatchObject({ kindCode: 'milk', brand: 'Alazani', anyFall: true })
  })

  test('"never" saves the search alone', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/kind/milk?brand=Alazani')
    await user.click(await main().findByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    await user.selectOptions(dialog.getByLabelText('Tell me when'), 'never')
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/shops/settings')).toBe(true))
    expect(changes.some((x) => x.url === '/api/shops/targets')).toBe(false)
  })

  test('a search with words says why there is no message, and makes no tracked line', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/find?q=cola')
    await user.click(await main().findByRole('button', { name: 'Save search' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Save search' }))
    expect(dialog.getByText('Messages work for one kind, with brand, shop, size or for whom only.')).toBeTruthy()
    expect(dialog.queryByLabelText('Tell me when')).toBeNull()
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/shops/settings')).toBe(true))
    expect(changes.some((x) => x.url === '/api/shops/targets')).toBe(false)
  })
})

describe('Brand and Model from the search words (finding 2)', () => {
  test('the brand that most shop lines of the words have, and the model as the shops write it', () => {
    expect(modelOf('iphone 13', [shopLine('iPhone 13 mini', 'Apple'), shopLine('Apple iphone 13 128GB', 'Apple'), shopLine('Case for iPhone 13', null)])).toEqual({ brand: 'Apple', model: 'iPhone 13' })
  })
  test('the brand is not repeated in the model', () => {
    expect(modelOf('apple iphone 13', [shopLine('iPhone 13 128GB', 'Apple')])).toEqual({ brand: 'Apple', model: 'iPhone 13' })
  })
  test('the spelling may come from the title on the site', () => {
    expect(modelOf('iphone 13', [{ name: 'Mobile phones, Apple', title: 'Apple iPhone 13 128GB', brand: 'Apple' }]).model).toBe('iPhone 13')
  })
  test('without lines the words are the model, and no brand is guessed', () => {
    expect(modelOf('  nokia 3310 ', [])).toEqual({ brand: null, model: 'nokia 3310' })
  })
  test.each([
    ['iPhone 13 128GB', true],
    ['Apple iphone 13, 128 GB, used', true],
    ['iPhone 13 mini', false],
    ['Apple iPhone 13 Pro Max 256GB', false],
    ['iPhone 13 Plus', false],
    ['iPhone 130', false],
    ['iPhone 12', false],
  ])('the model iPhone 13 in "%s": %s', (text, same) => {
    expect(hasModel(text, 'iPhone 13')).toBe(same)
  })
  test('two brands as often: none of them', () => {
    expect(modelOf('galaxy', [shopLine('Galaxy S23', 'Samsung'), shopLine('Galaxy cover', 'Spigen')]).brand).toBeNull()
  })
  test('a brand alone is no model', () => {
    expect(modelOf('samsung', [shopLine('Galaxy S23', 'Samsung'), shopLine('Galaxy A54', 'Samsung')])).toEqual({ brand: 'Samsung', model: null })
  })
  test('the make or brand the search found is not repeated in the model', () => {
    expect(modelOf('toyota prius', [], ['Toyota'])).toEqual({ brand: null, model: 'prius' })
    expect(modelOf('samsung', [], ['Samsung']).model).toBeNull()
  })
})

describe('a name of brand and model says its kind next to it (finding 7)', () => {
  test('in a list of several kinds, a name without its kind has the kind as a label; a name with it has none', async () => {
    renderApp('/shops/find?q=a', 'full', (url, answer) => {
      if (url.startsWith('/api/finds')) (answer as { lines: { name: string }[] }).lines[0].name = 'GN WK150-P3'
    })
    const named = (await main().findByRole('link', { name: 'GN WK150-P3' }, { timeout: 5000 })).closest('h3')!
    expect(named.textContent).toBe('GN WK150-P3Cola')
    expect(main().getByRole('link', { name: 'Cola, Kolkheti, 1 l' }).closest('h3')!.textContent).toBe('Cola, Kolkheti, 1 l')
  })
})

/** The box of a field of the form, taken anew each time. */
const fieldBox = (name: string) => screen.getByRole('combobox', { name }).closest('div')!.parentElement!.parentElement!

describe('Check a price with a model typed by hand (finding 2)', () => {
  test('/check?q=iphone 13 fills Brand Apple and Model iPhone 13, and the typed model is taken with the weaker note', async () => {
    renderApp('/check?q=iphone%2013')
    const model = await screen.findByRole('combobox', { name: 'Model' }, { timeout: 5000 })
    const box = model.closest('div')!.parentElement!.parentElement!
    expect(await within(box).findByText('iPhone 13')).toBeTruthy()
    expect(within(box).getByText('Not in our listings: the answer is weaker.')).toBeTruthy()
    expect(within(screen.getByRole('combobox', { name: 'Brand' }).closest('div')!.parentElement!.parentElement!).getByText('Apple')).toBeTruthy()
  })

  test('"Check a price" from second-hand search results (c and title words in f, no q) fills Brand and Model too, and keeps the place', async () => {
    renderApp(`/check?c=phones&f=${encodeURIComponent(JSON.stringify({ title: { contains: 'iphone 13' } }))}`)
    // The form starts again once Brand and Model are found, so each look takes the boxes anew.
    await waitFor(() => expect(within(fieldBox('Model')).getByText('iPhone 13')).toBeTruthy(), { timeout: 5000 })
    expect(within(fieldBox('Brand')).getByText('Apple')).toBeTruthy()
    expect(screen.getByText('Mobile phones (Phones and tablets)')).toBeTruthy()
  })

  test('/check?q=prius 2012 keeps the model the search found: Prius, from our listings', async () => {
    renderApp('/check?q=prius%202012')
    const model = await screen.findByRole('combobox', { name: 'Model' }, { timeout: 5000 })
    const box = model.closest('div')!.parentElement!.parentElement!
    expect(await within(box).findByText('Prius')).toBeTruthy()
    expect(within(box).queryByText('prius 2012')).toBeNull()
    expect(within(box).queryByText('Not in our listings: the answer is weaker.')).toBeNull()
  })

  test('/check?q=samsung fills Brand Samsung and leaves Model empty', async () => {
    renderApp('/check?q=samsung')
    const brand = await screen.findByRole('combobox', { name: 'Brand' }, { timeout: 5000 })
    expect(await within(brand.closest('div')!.parentElement!.parentElement!).findByText('Samsung')).toBeTruthy()
    const box = screen.getByRole('combobox', { name: 'Model' }).closest('div')!.parentElement!.parentElement!
    expect(within(box).queryByText('samsung')).toBeNull()
    expect(within(box).queryByText('Not in our listings: the answer is weaker.')).toBeNull()
  })

  test('Check a price next to second-hand search words carries the words', async () => {
    const user = userEvent.setup()
    renderApp('/second-hand?q=iphone%2013')
    const link = await main().findByRole('link', { name: 'Check a price' })
    expect(link.getAttribute('href')).toBe('/check?q=iphone%2013')
    await user.click(link)
    const model = await screen.findByRole('combobox', { name: 'Model' }, { timeout: 5000 })
    expect(await within(model.closest('div')!.parentElement!.parentElement!).findByText('iPhone 13')).toBeTruthy()
  })

  test('when second-hand knows nothing of the words, Check a price takes them along', async () => {
    renderApp('/second-hand?q=zzqqxx')
    await main().findByText('We do not know "zzqqxx" yet')
    const links = main().getAllByRole('link', { name: 'Check a price' })
    expect(links.length).toBeGreaterThan(1)
    for (const link of links) expect(link.getAttribute('href')).toBe('/check?q=zzqqxx')
  })

  test('Enter keeps a typed model that is not listed, as Tab does, also when a longer one starts with it', async () => {
    const user = userEvent.setup()
    renderApp('/check?c=phones')
    await user.type(await screen.findByRole('combobox', { name: 'Brand' }), 'Apple{Enter}')
    const model = screen.getByRole('combobox', { name: 'Model' })
    const box = model.closest('div')!.parentElement!.parentElement!
    await user.type(model, 'iPhone 14')
    expect(await screen.findByRole('option', { name: /iPhone 14 Pro/ })).toBeTruthy()
    await user.keyboard('{Enter}')
    expect(within(box).getByText('iPhone 14')).toBeTruthy()
    expect(within(box).queryByText('iPhone 14 Pro')).toBeNull()
  })

  test('while a model is typed that the list has, the note asks to choose, not that the answer is weaker', async () => {
    const user = userEvent.setup()
    renderApp('/check?c=phones')
    await user.type(await screen.findByRole('combobox', { name: 'Brand' }), 'Apple{Enter}')
    const model = screen.getByRole('combobox', { name: 'Model' })
    const box = model.closest('div')!.parentElement!.parentElement!
    await user.type(model, 'iPh')
    expect(await screen.findByRole('option', { name: /iPhone 14 Pro/ })).toBeTruthy()
    expect(within(box).getByText('Choose one from the list')).toBeTruthy()
    expect(within(box).queryByText('Not in our listings: the answer is weaker.')).toBeNull()
  })

  test('a model typed and left is kept, and the answer says it is weaker, with used ones in shops under it', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/check?c=phones')
    await user.type(await screen.findByRole('combobox', { name: 'Brand' }), 'Apple{Enter}')
    await user.type(screen.getByRole('combobox', { name: 'Condition' }), 'used{Enter}')
    const model = screen.getByRole('combobox', { name: 'Model' })
    await user.type(model, 'iPhone 13')
    expect(screen.getAllByText('Not in our listings: the answer is weaker.').length).toBeGreaterThan(0)
    await user.tab()
    await user.type(screen.getByLabelText('They ask'), '1100')
    await user.click(screen.getByRole('button', { name: 'Check a price' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/deal-checks')).toBe(true))
    expect(changes.find((x) => x.url === '/api/deal-checks')!.body).toMatchObject({ attributes: { model: 'iPhone 13' } })
    expect(await screen.findByText('Model iPhone 13 is not in our listings: the answer is weaker.')).toBeTruthy()
    const used = await screen.findByRole('heading', { name: 'Used ones in shops' })
    expect(within(used.closest('section')!).getAllByRole('link').length).toBeGreaterThan(1)
    // Only this model: the words find the iPhone 13 mini too.
    expect(within(used.closest('section')!).getAllByText(/iPhone 13 128GB/).length).toBeGreaterThan(0)
    expect(within(used.closest('section')!).queryByText(/iPhone 13 mini/)).toBeNull()
    // The answer uses the cheapest of them, with its age, also when it has too little to compare.
    expect(await screen.findByText(/^\w+ asks [\d,.]+ ₾ for a used one \(.+\): yours is [\d,.]+ ₾ (more|less)\.$/)).toBeTruthy()
  })
})

describe('each screen in its order (findings 3, 4, 10, 15, 16, 20)', () => {
  test('a product: price, one main action and More, then the price over time before Where', async () => {
    const user = userEvent.setup()
    renderApp('/shops/products/1')
    const history = await main().findByRole('heading', { name: 'Price over time' })
    const where = main().getByRole('heading', { name: 'Where' })
    expect(history.compareDocumentPosition(where) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(primaries()).toHaveLength(1)
    await user.click(main().getByText('More'))
    expect(main().getByRole('button', { name: /^Update now/ })).toBeTruthy()
    expect(main().getByRole('link', { name: 'I saw another price' })).toBeTruthy()
  })

  test('My purchases opens with what is tied up, plans, sold and the result, and a link to My money', async () => {
    renderApp('/resell/purchases', 'full')
    const link = await main().findByRole('link', { name: 'See all of it on My money' }, { timeout: 5000 })
    expect(link.getAttribute('href')).toBe('/dashboards/money')
    expect(main().getByText('Planned, not bought')).toBeTruthy()
    expect(main().getAllByText('Sold').length).toBeGreaterThan(0)
  })

  test('Offers now has one link to all offers', async () => {
    renderApp('/shops')
    expect(await main().findAllByRole('link', { name: 'All offers' })).toHaveLength(1)
    expect(main().queryByRole('link', { name: 'All prices' })).toBeNull()
  })

  test('sites come in three groups with counts, and No trouble is folded and says how many are not read yet or off', async () => {
    renderApp('/settings/sites')
    const good = await screen.findByText('No trouble', { selector: 'summary *, summary' }, { timeout: 5000 })
    expect((good.closest('details') as HTMLDetailsElement).open).toBe(false)
    // Not read and off are no trouble, but they are not "good" either (review, round 2).
    expect(good.closest('summary')!.textContent).toMatch(/^No trouble \d+ sites?: \d+ read in time, [1-9]\d* not read yet, [1-9]\d* off$/)
    expect(screen.queryByText('All good')).toBeNull()
    expect(screen.getByRole('region', { name: 'Needs you' })).toBeTruthy()
    expect(screen.getByRole('region', { name: 'Errors' })).toBeTruthy()
  })

  test('a date field writes the date out next to it', async () => {
    renderApp('/settings/data')
    const from = await screen.findByLabelText('From')
    fireEvent.change(from, { target: { value: '2026-11-03' } })
    expect(await screen.findByText('3 Nov 2026')).toBeTruthy()
  })

  test('chips and main actions are 44px tall on a phone', () => {
    expect(chipClass).toContain('max-lg:min-h-11')
    expect(buttonClass('primary')).toContain('max-lg:min-h-11')
  })

  test('the button that removes a filter chip is 44px on a phone, not only the chip around it', () => {
    render(<Chip text="Apple" onRemove={() => {}} />)
    expect(screen.getByRole('button', { name: 'Remove Apple' }).className).toContain('max-lg:size-11')
  })
})
