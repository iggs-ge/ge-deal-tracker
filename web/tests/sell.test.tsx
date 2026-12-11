import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test, vi } from 'vitest'
import type { SellDto } from '../src/api/types'
import { renderApp } from './renderApp'

/** "Help me sell" (docs/PLAN_0.13.md, sections 9.1 and 9.4): an asking price with ages, the ad text to copy, the sites, and nothing posted anywhere. */

const main = () => within(screen.getByRole('main'))
/** The purchase of the mock that is a phone: 2 pieces, a shop price now and used ads. */
const PHONE = '/resell/purchases/6/sell'

describe('Resell, Help me sell', () => {
  test('My purchases opens it from each purchase with pieces left, under the My purchases tab', async () => {
    renderApp('/resell/purchases', 'full')
    const links = await main().findAllByRole('link', { name: /^Help me sell / })
    expect(links.map((x) => x.getAttribute('href'))).toEqual(expect.arrayContaining(['/resell/purchases/1/sell', PHONE]))
    await userEvent.click(links.find((x) => x.getAttribute('href') === PHONE)!)
    expect(await main().findByRole('heading', { name: 'Help me sell' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'My purchases', current: 'page' })).toBeTruthy()
    expect(document.title).toMatch(/^Help me sell: /)
  })

  test('below the break-even: no range, and the words say holding may be better; the reasons carry their ages', async () => {
    renderApp(PHONE, 'full')
    const tile = { textContent: (await main().findByText('Suggested asking price')).parentElement!.textContent!.replace(/\s/g, ' ') }
    expect(tile.textContent).toContain('No range')
    expect(main().getByText(/^At today’s asking prices this goes below what you need \(1,108\s₾\)\. Holding may be better/)).toBeTruthy()
    expect(main().getByText(/This is a suggestion, not a forecast\./)).toBeTruthy()
    // Every line with a price that was seen says when; his own numbers say they are his.
    const lines = within(main().getByTestId('sell-reasons')).getAllByRole('listitem').map((x) => x.textContent!.replace(/\s/g, ' '))
    const seen = lines.filter((x) => /Cheapest new|new price in a shop|Used ads of the same model/.test(x))
    expect(seen).toHaveLength(2)
    for (const line of seen) expect(line).toMatch(/seen/)
    expect(lines).toContain('What you need to break even: 1,108 ₾ each (bought 2,097 ₾ for 2 + 8 ₾ costs + 5% fee).')
    expect(lines).toContain('Your hoped price: 1,100 ₾.')
  })

  test('a range: from the break-even to the shop price, where to start and how much less people offer', async () => {
    renderApp(PHONE, 'full', (url, answer) => {
      if (url !== '/api/flips/6/sell') return
      const price = (answer as SellDto).price
      Object.assign(price, { top: 1_299, start: 1_299, below: false, shop: { ...price.shop!, price: 1_299 } })
    })
    const tile = { textContent: (await main().findByText('Suggested asking price')).parentElement!.textContent!.replace(/\s/g, ' ') }
    expect(tile.textContent).toContain('1,108 to 1,299 ₾')
    expect(tile.textContent).toContain('Start at 1,299 ₾; people often offer about 5% less.')
    expect(main().queryByText(/goes below what you need/)).toBeNull()
  })

  test('every choice is a list, a segmented control, a chip or a switch; only the note is typed', async () => {
    renderApp(PHONE, 'full')
    await main().findByText('Ad text')
    expect(main().getAllByRole('group').length).toBeGreaterThanOrEqual(4)
    expect(main().getByRole('radio', { name: 'Used, like new' })).toBeTruthy()
    expect(main().getByRole('combobox', { name: 'City' })).toBeTruthy()
    expect(main().getByRole('button', { name: 'Charger', pressed: false })).toBeTruthy()
    expect(main().getByRole('switch', { name: 'Also in Georgian' })).toBeTruthy()
    expect(main().getAllByRole('textbox').map((x) => x.getAttribute('id') && document.querySelector(`label[for="${x.id}"]`)?.textContent)).toEqual(['Your note'])
  })

  test('a choice saves, the text follows it, and Copy puts exactly the shown text on the clipboard', async () => {
    const { changes } = renderApp(PHONE, 'full')
    const user = userEvent.setup()
    const writeText = vi.spyOn(navigator.clipboard, 'writeText').mockResolvedValue()
    const english = await main().findByTestId('sell-text-en')
    expect(english.textContent).toMatch(/, new, sealed\n/)
    await user.click(main().getByRole('radio', { name: 'Used, like new' }))
    await user.click(main().getByRole('button', { name: 'Charger', pressed: false }))
    await waitFor(() => expect(main().getByTestId('sell-text-en').textContent).toContain('Included: charger.'))
    expect(main().getByTestId('sell-text-en').textContent).toMatch(/^.+, used, like new\nCondition: used, like new\. With box\. No warranty\./)
    expect(main().getByRole('button', { name: 'Charger', pressed: true })).toBeTruthy()

    await user.click(main().getByRole('button', { name: 'Copy the English text' }))
    expect(writeText).toHaveBeenCalledWith(main().getByTestId('sell-text-en').textContent)
    expect(await screen.findByText('Text copied')).toBeTruthy()
    // Only his choices were sent, and only to the app.
    expect(changes.length).toBeGreaterThan(0)
    expect(changes.every((x) => x.method === 'PUT' && x.url === '/api/flips/6/sell-facts')).toBe(true)
  })

  test('Georgian on: the Georgian text with its own Copy and a word to check it; a warranty asks for its month', async () => {
    renderApp(PHONE, 'full')
    const user = userEvent.setup()
    await user.click(await main().findByRole('switch', { name: 'Also in Georgian' }))
    const georgian = await main().findByTestId('sell-text-ka')
    expect(georgian.textContent).toMatch(/^ტელეფონი .+, ახალი, შეფუთული/)
    expect(georgian.getAttribute('lang')).toBe('ka')
    expect(main().getByText('Check the Georgian text before you post it.')).toBeTruthy()
    expect(main().getByRole('button', { name: 'Copy the Georgian text' })).toBeTruthy()

    await user.click(main().getByRole('radio', { name: 'Shop warranty' }))
    const until = main().getByRole('combobox', { name: 'Until' }) as HTMLSelectElement
    await user.selectOptions(until, until.options[5].value)
    await waitFor(() => expect(main().getByTestId('sell-text-en').textContent).toContain(`Shop warranty until ${until.options[5].text.slice(0, 3)}`))
    expect(main().getByTestId('sell-text-ka').textContent).toMatch(/მაღაზიის გარანტია \d\d\.\d{4}-მდე\./)
  })


  test('beside the text to copy: a warning when its price is above a new one in a shop, and "each" with 2 pieces left', async () => {
    renderApp(PHONE, 'full')
    const user = userEvent.setup()
    await user.click(await main().findByRole('radio', { name: 'Used, like new' }))
    await waitFor(() => expect(main().getByTestId('sell-text-en').textContent).toContain('1,100'))
    const warning = await waitFor(() => Array.from(document.querySelectorAll('main [role="status"], main p, main div')).find((x) => x.textContent!.startsWith('The price in the text'))!)
    expect(warning.textContent!.replace(/\s/g, ' ')).toMatch(/^The price in the text \(1,100 ₾\) is above a new one in a shop: 899 ₾ at .+, seen /)
    expect(main().getByTestId('sell-text-en').textContent).toContain('Price: 1,100 ₾ each (')
  })

  test('the Georgian text names the kind once, in Georgian, and says the note is not translated', async () => {
    renderApp(PHONE, 'full')
    const user = userEvent.setup()
    await user.click(await main().findByRole('switch', { name: 'Also in Georgian' }))
    const georgian = await main().findByTestId('sell-text-ka')
    expect(georgian.textContent!.split('\n')[0]).not.toMatch(/[A-Za-z]+ phones/)
    await user.type(main().getByRole('textbox', { name: 'Your note' }), 'Battery 91%, call me 555 12 34 56, screen perfect')
    await waitFor(() => expect(main().getByTestId('sell-text-ka').textContent).toMatch(/\nBattery 91%, call me, screen perfect$/), { timeout: 3000 })
    expect(main().getByText('Check the Georgian text before you post it. Your note is copied as you typed it, not translated.')).toBeTruthy()
  })

  test('a phone number in the note is taken out, and he is told so', async () => {
    renderApp(PHONE, 'full')
    const user = userEvent.setup()
    await user.type(await main().findByRole('textbox', { name: 'Your note' }), 'call 555 12 34 56 after six')
    expect(await main().findByText('We took a phone number out of your note. Add your phone on the site.', {}, { timeout: 3000 })).toBeTruthy()
    expect(main().getByTestId('sell-text-en').textContent).toMatch(/\ncall after six$/)
    expect(main().getByTestId('sell-text-en').textContent).not.toContain('555')
  })

  test('the note keeps the space he typed when it is saved between two words', async () => {
    renderApp(PHONE, 'full')
    const user = userEvent.setup()
    const note = (await main().findByRole('textbox', { name: 'Your note' })) as HTMLInputElement
    await user.type(note, 'Works ')
    await waitFor(() => expect(main().getByTestId('sell-text-en').textContent).toMatch(/\nWorks$/), { timeout: 3000 })
    await user.type(note, 'fine')
    expect(note.value).toBe('Works fine')
    await waitFor(() => expect(main().getByTestId('sell-text-en').textContent).toMatch(/\nWorks fine$/), { timeout: 3000 })
    expect(note.value).toBe('Works fine')
  })

  test('a car starts used, has no box and offers only papers and other things', async () => {
    renderApp('/resell/purchases/1/sell', 'full')
    await main().findByText('Ad text')
    expect((main().getByRole('radio', { name: 'Used, like new' }) as HTMLInputElement).checked).toBe(true)
    expect(main().queryByRole('radio', { name: 'With box' })).toBeNull()
    const chips = within(main().getByRole('group', { name: 'Included' })).getAllByRole('button').map((x) => x.textContent)
    expect(chips).toEqual(['Papers', 'Other'])
    expect(main().getByTestId('sell-text-en').textContent).toMatch(/^.+, used, like new\nCondition: used, like new\. No warranty\./)
  })

  test.each([
    ['usedLikeNew', true],
    ['newSealed', false],
  ] as const)('with too few used ads, "how much less a used one asks" shows only for a used condition (%s)', async (condition, shown) => {
    renderApp(PHONE, 'full', (url, answer) => {
      if (url !== '/api/flips/6/sell') return
      const sell = answer as SellDto
      sell.facts = { ...sell.facts, condition }
      Object.assign(sell.price, { basis: 'shop', usedFrom: null, usedTo: null, used: { ...sell.price.used!, state: 'tooFew', count: 2, middle: null } })
    })
    expect(await main().findByText(/^Too few used ads to say/)).toBeTruthy()
    expect(main().queryByText(/So we cannot say how much less a used one asks\./) !== null).toBe(shown)
  })

  test('the sites: most ads first, a site we cannot read last and marked, each a link to its home page', async () => {
    renderApp(PHONE, 'full')
    const section = (await main().findByRole('heading', { name: 'Where to post' })).closest('section')!
    expect(within(section).getByText(/Ads we saw, not buyers\./)).toBeTruthy()
    const rows = within(section).getAllByRole('listitem')
    expect(rows.at(-1)!.textContent).toContain('We cannot read it now')
    expect(rows[0].textContent).not.toContain('We cannot read it now')
    for (const link of within(section).getAllByRole('link')) expect(link.getAttribute('href')).toMatch(/^https:\/\//)
  })

  test('a purchase without a shop price: only the break-even, and the text without a price line says so', async () => {
    renderApp('/resell/purchases/1/sell', 'full')
    expect(await main().findByText('No range')).toBeTruthy()
    expect(main().getByText('We have no current price to compare.')).toBeTruthy()
    expect(main().getByText('No current shop price.')).toBeTruthy()
    expect(main().getByText('No price in the text: add it on the site.')).toBeTruthy()
  })

  test('a plan has nothing to sell', async () => {
    renderApp('/resell/purchases/4/sell', 'full')
    expect(await main().findByRole('alert')).toBeTruthy()
  })
})
