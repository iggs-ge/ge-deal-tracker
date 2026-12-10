import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test, vi } from 'vitest'
import type { BudgetDto, ShopSettings } from '../src/api/types'
import { renderApp } from './renderApp'

// "Spend my budget" (docs/PLAN_0.9.md, sections 4.1 to 4.6) with the made-up shops.

const main = () => within(screen.getByRole('main'))
const LEAD = 'These are differences between prices we see, not sales and not profit.'
const isBudget = (url: string) => url.startsWith('/api/resell/budget') && !url.includes('/plans')
const empty = (budget: BudgetDto, part: Partial<BudgetDto>) => Object.assign(budget, { lines: [], tiedUp: 0, leftOver: 0, notPlaced: budget.choices.money, notPlacedWhy: [], more: [], next: null }, part)

describe('spend my budget', () => {
  test('is the first tab of "Buy to resell", and every choice is a list', async () => {
    renderApp('/resell/budget')
    // One h1 for the tab bar; the tab's name is the h2 and the title of the document (docs/PLAN_0.12.md, section 5.4).
    expect(await screen.findByRole('heading', { level: 1, name: 'Buy to resell' })).toBeTruthy()
    expect(screen.getByRole('heading', { level: 2, name: 'Spend my budget' })).toBeTruthy()
    expect(document.title).toBe('Spend my budget – GE Deal Tracker')
    const tabs = within(screen.getByRole('navigation', { name: 'Buy to resell' })).getAllByRole('link')
    expect(tabs[0].textContent).toBe('Spend my budget')
    expect(tabs[0].getAttribute('aria-current')).toBe('page')
    // The answer first, the choices as one line; Change opens them in place (docs/PLAN_0.12.md, section 6, finding 9).
    const answer = await main().findByRole('heading', { level: 3, name: 'What to buy now' })
    expect(main().getByText('2,000 ₾ · sell in 60 days · Careful')).toBeTruthy()
    expect(main().queryByRole('combobox', { name: 'Money' })).toBeNull()
    const change = main().getByRole('button', { name: 'Change' })
    expect(change.getAttribute('aria-expanded')).toBe('false')
    await userEvent.setup().click(change)
    expect(change.getAttribute('aria-expanded')).toBe('true')
    expect(Boolean(answer.compareDocumentPosition(main().getByRole('combobox', { name: 'Money' })) & Node.DOCUMENT_POSITION_FOLLOWING)).toBe(true)
    expect(screen.queryByRole('dialog')).toBeNull()
    for (const name of ['Money', 'Sell by', 'At most of one thing', 'Most of the money in one kind', 'Most of the money in one shop', 'I sell on'])
      expect((await main().findByRole('combobox', { name })).tagName).toBe('SELECT')
    expect(main().queryByRole('spinbutton')).toBeNull()
    expect(main().getByRole('radio', { name: 'Careful' })).toBeTruthy()
    // Only new goods are ideas, so "New or used" of the niches is not here.
    expect(main().queryByRole('group', { name: 'New or used' })).toBeNull()
  })

  test('each line says what, where, how many, what it must bring and from whom, and the day', async () => {
    renderApp('/resell/budget')
    const first = (await main().findAllByRole('article'))[0]
    const line = within(first)
    expect(line.getByRole('heading', { level: 3 }).textContent).toMatch(/^2 × Power tools, Ostati$/)
    // The kind and brand do not say which one to buy: the title of the shop does.
    expect(line.getByText('კუთხსახეხი 125მმ 900W').getAttribute('lang')).toBe('ka')
    expect(line.getByText(/^Sell for .+ each: what .+, less 5%\.$|^Sell for .+ each: what it cost at Ostati before, less 5%\.$/)).toBeTruthy()
    expect(line.getByText(/^Break-even /)).toBeTruthy()
    expect(line.getByText('For')).toBeTruthy()
    expect(main().getByText(/^Careful here: only goods joined by barcode or maker code, or with a price history of their own shop, at most 40% apart, sold for 5% less/)).toBeTruthy()
    // Own history: the same shop sells it for this price now, to everybody.
    expect(line.getByText('Against').nextElementSibling!.textContent).toMatch(/^A buyer can buy it at this shop for this price now too\./)
    expect(main().getByText('We cannot say how fast any of this sells. The day is yours.')).toBeTruthy()
    // The made-up prices began 160 days ago: no line names a judging day that is past.
    expect(main().queryByText(/judge on/)).toBeNull()
    expect(main().getByText(/^No costs set yet: transport and fees make every number below smaller\./)).toBeTruthy()
    expect(main().getByText(/^6 goods, 11 pieces, .+ tied up · .+ left over if each sells at the price shown · .+ not placed$/)).toBeTruthy()
    // The money not placed is named with its reason.
    expect(main().getByText(/not placed:$/).parentElement!.textContent).toMatch(/the ideas left cost more \(from /)
    // We see prices, not sales: "profit" is said only to say what this is not.
    expect(screen.getByRole('main').textContent!.replace(LEAD, '')).not.toMatch(/profit/i)
  })

  test('a limit that holds a good back is named, with the button that lifts it', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/budget', 'full', (url, answer) => {
      if (isBudget(url)) (answer as BudgetDto).notPlacedWhy = [{ code: 'kind', count: 2, from: 1309 }]
    })
    expect(await main().findByText(/2 ideas need more than 40% of the money in one kind \(from 1,309/)).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Allow 100% in one kind and one shop' }))
    await waitFor(() => expect(changes.some((x) => x.url === '/api/resell/niches/choices')).toBe(true))
    const saved = changes.find((x) => x.url === '/api/resell/niches/choices')!.body as BudgetDto['choices']
    expect([saved.mostKindPct, saved.mostShopPct]).toEqual([100, 100])
  })

  test('a changed choice is saved for the niches too', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/budget')
    await user.click(await main().findByRole('button', { name: 'Change' }))
    await user.selectOptions(await main().findByRole('combobox', { name: 'At most of one thing' }), '3')
    await waitFor(() => expect((changes.find((x) => x.url === '/api/resell/niches/choices')?.body as BudgetDto['choices'] | undefined)?.mostPieces).toBe(3))
  })

  test('two choices changed before the answer comes are both saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/budget')
    await main().findAllByRole('article')
    await user.click(main().getByRole('button', { name: 'Change' }))
    // The answers of the server come late: the second change is made before the page has the first.
    const real = globalThis.fetch
    const waiting: (() => void)[] = []
    vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
      if ((init.method ?? 'GET') === 'GET') await new Promise<void>((done) => waiting.push(done))
      return real(url, init)
    })
    await user.click(main().getByRole('radio', { name: 'Normal' }))
    await user.selectOptions(main().getByRole('combobox', { name: 'Money' }), '50')
    await waitFor(() => expect(changes.filter((x) => x.url === '/api/resell/niches/choices')).toHaveLength(2))
    const [first, second] = changes.filter((x) => x.url === '/api/resell/niches/choices').map((x) => x.body as BudgetDto['choices'])
    expect([first.risk, second.risk, second.money]).toEqual(['normal', 'normal', 50])
    // What he picked shows at once.
    expect((main().getByRole('radio', { name: 'Normal' }) as HTMLInputElement).checked).toBe(true)
    expect((main().getByRole('combobox', { name: 'Money' }) as HTMLSelectElement).value).toBe('50')
    vi.stubGlobal('fetch', real)
    waiting.forEach((done) => done())
  })

  test('too little money says so, with the next amount, and shows nothing weaker', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/budget', 'full', (url, answer) => {
      if (!isBudget(url)) return
      const budget = answer as BudgetDto
      budget.choices.money = 50
      empty(budget, { next: { money: 200, count: 12 }, more: [{ code: 'normal', count: 1, examples: [] }] })
    })
    expect(await main().findByText('Nothing to buy within 50 ₾ with Careful.')).toBeTruthy()
    expect(main().getByText('12 ideas from 200 ₾.')).toBeTruthy()
    expect(main().queryByRole('article')).toBeNull()
    expect(main().queryByRole('button', { name: 'Save all as plans' })).toBeNull()
    await user.click(main().getByRole('button', { name: /^With 200/ }))
    await waitFor(() => expect((changes.at(-1)!.body as BudgetDto['choices']).money).toBe(200))
    expect(main().getByRole('button', { name: 'With "Normal": 1 more' })).toBeTruthy()
  })

  test('nothing at all today names the day when our own history can help', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (isBudget(url)) empty(answer as BudgetDto, { anyIdea: false, earlyFrom: '2026-12-18' })
    })
    expect(await main().findByText('Nothing to buy today.')).toBeTruthy()
    expect(main().getByText('Own price history can add ideas from 18 December.')).toBeTruthy()
  })

  test('a judging day that is past is never named', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (isBudget(url)) empty(answer as BudgetDto, { anyIdea: false, historySince: '2026-11-01', earlyFrom: null })
    })
    expect(await main().findByText('Nothing to buy today.')).toBeTruthy()
    expect(main().queryByText(/^Own price history can add ideas from /)).toBeNull()
    expect(main().queryByText('No prices of shops yet.')).toBeNull()
  })

  test('each line names its own judging day, and none when it can be judged', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (!isBudget(url)) return
      const [first, second] = (answer as BudgetDto).lines
      first.idea.line.price.verdict = 'tooEarly'
      first.judgeOn = '2026-12-30'
      second.idea.line.price.verdict = 'tooEarly'
      second.judgeOn = null
    })
    const [first, second] = await main().findAllByRole('article')
    expect(within(first).getByText('Own price history: too early to say, judge on 30 December.')).toBeTruthy()
    expect(within(second).queryByText(/judge on/)).toBeNull()
  })

  test('one more piece of a line is not called an idea that was left, and a lowered reference names no shop', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (!isBudget(url)) return
      const budget = answer as BudgetDto
      budget.notPlacedWhy = [{ code: 'kind', count: 1, from: 160 }, { code: 'morePieces', count: 1, from: 310 }]
      budget.lines[0].sellFrom = { code: 'otherShop', amountGel: 380, source: null, day: null, until: null }
      budget.lines[0].sellLessPct = 5
    })
    const reasons = (await main().findByText(/not placed:$/)).parentElement!.textContent!
    expect(reasons).toMatch(/1 idea needs more than 40% of the money in one kind \(from 160\s₾\)\. 1 good above cannot take one more piece with the money left \(from 310\s₾\)\.$/)
    expect(reasons).not.toMatch(/the ideas left cost more/)
    // "Allow 100% ..." is for the kind limit only.
    expect(main().getAllByRole('button', { name: 'Allow 100% in one kind and one shop' })).toHaveLength(1)
    const first = within((await main().findAllByRole('article'))[0])
    expect(first.getByText(/^Sell for .+ each: the lowest price that another shop asks, less 5%\.$/)).toBeTruthy()
  })

  test('an empty app says so', async () => {
    renderApp('/resell/budget', 'empty')
    expect(await main().findByText('Nothing to buy today.')).toBeTruthy()
    expect(main().getByText('No prices of shops yet.')).toBeTruthy()
  })

  test('all is saved as plans, and Undo removes them', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/budget')
    await user.click(await main().findByRole('button', { name: 'Save all as plans' }))
    expect(await screen.findByText('6 plans saved in My purchases.')).toBeTruthy()
    // The same mix cannot be saved twice by a second click.
    expect((await main().findByRole('button', { name: 'Saved as plans' })).hasAttribute('disabled')).toBe(true)
    const post = changes.find((x) => x.url === '/api/resell/budget/plans')!
    expect((post.body as { lines: unknown[] }).lines).toHaveLength(6)
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(changes.some((x) => x.method === 'DELETE' && /^\/api\/resell\/budget\/plans\/\d{4}-\d{2}-\d{2}\/1$/.test(x.url))).toBe(true))
    expect(await screen.findByText('The plans of this mix are removed.')).toBeTruthy()
    expect((await main().findByRole('button', { name: 'Save all as plans' })).hasAttribute('disabled')).toBe(false)
  })

  test('lines that are plans already are not saved twice', async () => {
    const user = userEvent.setup()
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (url === '/api/resell/budget/plans') Object.assign(answer as object, { flipIds: [], already: 6 })
    })
    await user.click(await main().findByRole('button', { name: 'Save all as plans' }))
    expect(await screen.findByText('These lines are plans of today already. Nothing was saved twice.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Undo' })).toBeNull()
  })

  test('what private ads ask stands on the line, and used ones below the selling price speak against it', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (!isBudget(url)) return
      const line = (answer as BudgetDto).lines[0]
      line.idea.secondHand = { state: 'known', count: 14, needed: 12, sources: ['Yarmarka'], low: 100, middle: 110, high: 120, price: 95, negotiationPct: 5, shopUsed: null }
      line.idea.evidence = [line.idea.evidence[0], { code: 'used', amountGel: 90, source: 'Meore Xeli', day: null, until: null }]
    })
    const line = within((await main().findAllByRole('article'))[0])
    expect(line.getByText(/^Private ads ask 100.+ to 120.+ \(middle half of 14 ads at Yarmarka\)/)).toBeTruthy()
    // Not under For: it argues against the line.
    expect(line.getByText('For').nextElementSibling!.textContent).not.toMatch(/Meore Xeli/)
    expect(line.getByText(/Meore Xeli/)).toBeTruthy()
  })

  test('a selling price from private ads says how it is made', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (!isBudget(url)) return
      const line = (answer as BudgetDto).lines[0]
      line.idea.secondHand = { state: 'known', count: 14, needed: 12, sources: ['Yarmarka'], low: 520, middle: 560, high: 610, price: 494, negotiationPct: 5, shopUsed: null }
      line.sellFrom = { code: 'used', amountGel: 494, source: null, day: null, until: null }
      line.sellLessPct = 0
    })
    const line = within((await main().findAllByRole('article'))[0])
    expect(line.getByText(/^Sell for .+ each: the lower quarter of 14 private ads, less 5%\.$/)).toBeTruthy()
  })

  test('a price that changed before the click saves nothing and shows the mix of now', async () => {
    const user = userEvent.setup()
    let first = true
    const { changes } = renderApp('/resell/budget', 'full', (url, answer) => {
      // The page still shows an older price.
      if (isBudget(url) && url.startsWith('/api/resell/budget') && first) {
        first = false
        ;(answer as BudgetDto).lines[0].idea.line.price.price -= 1
      }
    })
    await user.click(await main().findByRole('button', { name: 'Save all as plans' }))
    expect(await main().findByText('Prices changed. Here is the mix of now.')).toBeTruthy()
    expect(changes.filter((x) => x.url === '/api/resell/budget/plans')).toHaveLength(1)
    expect(screen.queryByText(/plans saved/)).toBeNull()
  })

  test('a selling price that changed before the click saves nothing either', async () => {
    const user = userEvent.setup()
    let first = true
    const { changes } = renderApp('/resell/budget', 'full', (url, answer) => {
      // Only the other shop moved: the page still shows the older selling price.
      if (isBudget(url) && first) {
        first = false
        ;(answer as BudgetDto).lines[0].sell += 1
      }
    })
    await user.click(await main().findByRole('button', { name: 'Save all as plans' }))
    expect(await main().findByText('Prices changed. Here is the mix of now.')).toBeTruthy()
    const lines = (changes.find((x) => x.url === '/api/resell/budget/plans')!.body as { lines: { sell: number }[] }).lines
    expect(lines.every((x) => typeof x.sell === 'number')).toBe(true)
    expect(screen.queryByText(/plans saved/)).toBeNull()
  })

  test('a line can be left out and brought back', async () => {
    const user = userEvent.setup()
    renderApp('/resell/budget')
    await user.click(await main().findByRole('button', { name: 'Leave out Power tools, Ostati' }))
    expect(await main().findByText('1 left out of this mix.')).toBeTruthy()
    expect(main().queryByRole('heading', { name: /Power tools, Ostati$/ })).toBeNull()
    await user.click(main().getByRole('button', { name: 'Bring back' }))
    expect(await main().findByRole('heading', { name: /Power tools, Ostati$/ })).toBeTruthy()
  })

  test('Change opens the calculator with the line', async () => {
    const user = userEvent.setup()
    renderApp('/resell/budget')
    await user.click(await main().findByRole('button', { name: 'Change Power tools, Ostati' }))
    const dialog = within(await screen.findByRole('dialog'))
    expect(dialog.getByText('Power tools, Ostati')).toBeTruthy()
  })

  test('Change starts from the costs and fee of the line, as "I sell on" counted them', async () => {
    const user = userEvent.setup()
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (!isBudget(url)) return
      // A board with its own costs and fee: the saved ones of the category would give other numbers.
      const line = (answer as BudgetDto).lines.find((x) => x.idea.line.name === 'Power tools, Ostati')!
      line.costsGel = Math.round((line.costsGel + 30) * 100) / 100
      line.sellingFeePct = 12
      line.tiedUp = Math.round((line.pieces * line.idea.line.price.price + line.costsGel) * 100) / 100
      line.breakEven = Math.ceil(Math.round(((100 * line.tiedUp) / line.pieces / (1 - 12 / 100)) * 1000) / 1000) / 100
    })
    const article = (await main().findByRole('heading', { name: /Power tools, Ostati$/ })).closest('article')!
    const breakEven = within(article).getByText(/^Break-even /).textContent!.split(' · ')[0].replace('Break-even ', '')
    await user.click(within(article).getByRole('button', { name: 'Change Power tools, Ostati' }))
    const dialog = within(await screen.findByRole('dialog'))
    const label = await dialog.findByText(/^You must sell (each )?for at least$/)
    expect(label.nextElementSibling!.textContent).toBe(breakEven)
    expect((dialog.getByLabelText(/^Fee when selling/) as HTMLInputElement).value).toBe('12')
  })

  test('more than 40% apart is said right after "a buyer can buy it there too"', async () => {
    renderApp('/resell/budget', 'full', (url, answer) => {
      if (isBudget(url)) (answer as BudgetDto).lines[1].idea.against = [{ code: 'buyerCanToo', days: null }, { code: 'farApart', days: null }]
    })
    const second = within((await main().findAllByRole('article'))[1])
    const doubts = second.getByText('Against').nextElementSibling!.textContent!
    expect(doubts).toBe('A buyer can buy it at the cheaper shop too.More than 40% apart: check that it is the same thing.')
  })

  // New chances (docs/PLAN_0.9.md, section 7).
  test('"Tell me when a new one fits these choices" is a switch with two lists, saved in the settings', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/budget', 'empty')
    const toggle = await main().findByRole('switch', { name: 'Tell me when a new one fits these choices' })
    expect(toggle.getAttribute('aria-checked')).toBe('false')
    expect(main().getByText('Off. When you switch it on, only what is new from then on is told, not the ideas of today.')).toBeTruthy()
    const most = main().getByRole('combobox', { name: 'At most' })
    expect([most.tagName, [...most.querySelectorAll('option')].map((x) => x.textContent)]).toEqual(['SELECT', ['1 a day', '3 a day', '5 a day']])
    expect((most as HTMLSelectElement).value).toBe('3')
    const smallest = main().getByRole('combobox', { name: 'Smallest left-over' }) as HTMLSelectElement
    expect([smallest.querySelectorAll('option').length, smallest.value]).toEqual([4, '30'])

    await user.click(toggle)
    await waitFor(() => expect(main().getByRole('switch', { name: 'Tell me when a new one fits these choices' }).getAttribute('aria-checked')).toBe('true'))
    expect(main().getByText(/^On\. A message when a price that is new since the last check fits your money.+At most 3 a day/)).toBeTruthy()
    const saved = changes.filter((x) => x.url === '/api/shops/settings').at(-1)!.body as ShopSettings
    expect(saved.chances).toEqual({ on: true, mostADay: 3, smallestLeftGel: 30, checkedAt: null, onSince: null })
    // The other settings are sent as they were.
    expect(saved.lanes).toBe(8)

    await user.selectOptions(main().getByRole('combobox', { name: 'At most' }), '1')
    await waitFor(() => expect((changes.filter((x) => x.url === '/api/shops/settings').at(-1)!.body as ShopSettings).chances!.mostADay).toBe(1))
    // The time of the check is the server's: switching on started from now.
    expect((changes.filter((x) => x.url === '/api/shops/settings').at(-1)!.body as ShopSettings).chances!.checkedAt).not.toBeNull()
  })

  test('a message of a new chance opens the product, and says what it is', async () => {
    renderApp('/settings/alerts')
    const tag = await main().findByText('New chance within your budget')
    const message = tag.parentElement!
    expect(within(message).getByRole('link').getAttribute('href')).toMatch(/^\/shops\/products\/\d+$/)
    // The pages say ₾; the message as sent says GEL.
    expect(within(message).getByText(/^New within 2,000 ₾: .+ ₾ at .+\.$/)).toBeTruthy()
    expect(within(message).getByText('We see prices and stock, not sales.')).toBeTruthy()
    expect(message.textContent).not.toMatch(/profit/i)
  })
})
