import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { IPHONE_ID } from '../dev/mockShops'
import type { AppSettings, LimitsDto } from '../src/api/types'
import { today } from '../src/lib/format'
import { renderApp } from './renderApp'

/** The books (docs/PLAN_0.13.md, sections 8.1 and 8.6): his own numbers by month, other costs, receipts as files and the limits note. */

const main = () => within(screen.getByRole('main'))
const cellsOf = (row: HTMLElement) => [...row.querySelectorAll('td')].map((x) => x.textContent)
const year = today().slice(0, 4)
/** "−102.50 ₾" as a number: the pages write the real minus sign. */
const amount = (text: string | null) => Number(text!.replace('−', '-').replace(/[^\d.-]/g, ''))
/** The mock's own sales are far from any limit: these tests play a year near the VAT limit (72,400 ₾ in 12 months) through the answer. */
const nearVat = (url: string, answer: unknown) => {
  const limits = answer as LimitsDto
  if (url !== '/api/books/limits' || limits.status === 'vat') return
  limits.salesLast12Gel = 72_400
  limits.notes.unshift({ code: 'vat', warn: false, folded: false, salesGel: 72_400, limitGel: 100_000, rules: ['G13'] })
}

afterEach(() => {
  vi.useRealTimers()
})

describe('Resell, Books', () => {
  test('empty: "Nothing in the books yet", with My purchases and Add a cost', async () => {
    renderApp('/resell/books', 'empty')
    const empty = within((await main().findByText('Nothing in the books yet')).parentElement!)
    expect(empty.getByRole('link', { name: 'My purchases' }).getAttribute('href')).toBe('/resell/purchases')
    expect(empty.getByRole('button', { name: 'Add a cost' })).toBeTruthy()
  })

  test('full: the year line of the months is the tiles, and the table of the chart has the same months', async () => {
    renderApp('/resell/books', 'full')
    const months = await main().findByRole('table', { name: 'Months' })
    const rows = within(months).getAllByRole('row').slice(1)
    // Eleven columns are wider than the card: the cut edge shows a shadow (DESIGN.md, never a cut without a cue).
    expect(months.parentElement!.classList.contains('scroll-cue')).toBe(true)
    const yearRow = cellsOf(rows.at(-1)!)
    expect(yearRow[0]).toBe('Year')
    const tile = (label: string) => main().getByText(label).nextElementSibling!.textContent
    expect(tile('Money in from sales')).toBe(yearRow[4])
    expect(tile('Result on what sold')).toBe(yearRow[7])
    // Money out is bought + item costs + other costs.
    expect(amount(tile('Money out'))).toBeCloseTo(amount(yearRow[1]) + amount(yearRow[2]) + amount(yearRow[3]), 0)
    // The year is the sum of its months.
    const result = rows.slice(0, -1).reduce((sum, row) => sum + amount(cellsOf(row)[7]), 0)
    expect(result).toBeCloseTo(amount(yearRow[7]), 0)
    // The chart's table twin: the same months with the same numbers.
    const card = main().getByRole('heading', { name: `Result per month, ${year}` }).closest('figure')!
    const twin = within(card).getByRole('table')
    expect(within(twin).getAllByRole('row').slice(1).map(cellsOf)).toEqual(rows.slice(0, -1).map((row) => [cellsOf(row)[0], cellsOf(row)[7]]))
    // One column per month with something, each named for the keyboard.
    expect(within(card).getAllByRole('img').map((x) => x.getAttribute('aria-label'))).toHaveLength(rows.length - 1)
    // The word is Result, never profit. The folded notes quote the law ("aimed at profit") and load on their own time, so they are left out: without
    // this the test passed or failed by which answer came first.
    const page = screen.getByRole('main').cloneNode(true) as HTMLElement
    page.querySelectorAll('details').forEach((x) => x.remove())
    expect(page.textContent).not.toMatch(/\bprofit\b/i)
  })

  test('the limits notice at 72,400 ₾ reads its article and day, and we are not tax advisers', async () => {
    renderApp('/resell/books', 'full', nearVat)
    const title = await main().findByText('Your sales are near the VAT limit')
    const notice = title.parentElement!
    expect(notice.textContent).toMatch(/72,400\s₾/)
    expect(notice.textContent).toContain('Tax Code Art. 165(1), 166')
    expect(notice.textContent).toContain('read on 10 Dec 2026')
    expect(notice.textContent).toContain('Your sales as you typed them, not income as the law counts it.')
    expect(notice.textContent).toContain('We are not tax advisers. Ask the Revenue Service (rs.ge) or an accountant.')
    expect(within(notice).getByRole('link', { name: /Tax Code Art\. 165/ }).getAttribute('href')).toBe('https://matsne.gov.ge/ka/document/download/1043717/248/ge/pdf')
    // "Is this a business?" and the filing days are always there, folded.
    expect(main().getByRole('heading', { name: 'Is this a business?' }).closest('details')!.open).toBe(false)
    expect(main().getByRole('heading', { name: 'Filing days' }).closest('details')).toBeTruthy()
  })

  test('with sales typed last month and no status chosen, the filing day of this month is said unfolded', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-11T08:00:00Z'))
    renderApp('/resell/books', 'full')
    const notice = (await main().findByText('A filing day this month')).parentElement!
    expect(notice.textContent).toContain('You typed sales in November. If the rule below applies to you, its day is 15 Dec.')
    expect(notice.textContent).toContain('We are not tax advisers.')
    expect(notice.closest('details')).toBeNull()
  })

  test('this month has its own line above the year tiles', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-11T08:00:00Z'))
    renderApp('/resell/books', 'full')
    const months = await main().findByRole('table', { name: 'Months' })
    const december = within(months).getAllByRole('row').find((x) => x.querySelector('td')?.textContent === 'December')!
    expect(main().getByText('This month so far (December): result').textContent).toContain(cellsOf(december)[7]!)
  })

  test('My purchases says its result leaves the other costs to Books, and links there', async () => {
    renderApp('/resell/purchases', 'full')
    const label = await main().findByText('Result of purchases, their costs and fees taken off')
    const tile = label.parentElement!
    expect(within(tile).getByRole('link', { name: 'After other costs: see Books' }).getAttribute('href')).toBe('/resell/books')
  })

  test('the status is chosen from a list, and VAT payer takes the VAT note away', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/books', 'full', nearVat)
    await main().findByText('Your sales are near the VAT limit')
    await user.selectOptions(main().getByRole('combobox', { name: 'Your status' }), 'VAT payer')
    await waitFor(() => expect(main().queryByText('Your sales are near the VAT limit')).toBeNull())
    expect(changes).toContainEqual({ method: 'PUT', url: '/api/books/status', body: { status: 'vat' } })
  })

  test('Add a cost: the kind from a list, the day as a date field with the day written, then the cost is in the list', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/books', 'full')
    await user.click(await main().findByRole('button', { name: 'Add a cost' }))
    const dialog = within(screen.getByRole('dialog'))
    const kind = dialog.getByRole('combobox', { name: 'Kind' })
    expect(kind.tagName).toBe('SELECT')
    expect([...(kind as HTMLSelectElement).options].map((x) => x.textContent)).toEqual(['Transport', 'Fees and commissions', 'Ads', 'Packaging', 'Phone and internet', 'Other'])
    const day = dialog.getByLabelText('Day') as HTMLInputElement
    expect(day.type).toBe('date')
    await user.clear(day)
    await user.type(day, `${year}-01-04`)
    expect(dialog.getByText(`4 Jan ${year}`)).toBeTruthy()
    await user.selectOptions(kind, 'Packaging')
    await user.type(dialog.getByRole('textbox', { name: /Amount/ }), '14.5')
    expect(dialog.getByText(/No names or phone numbers/)).toBeTruthy()
    await user.click(dialog.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(changes).toContainEqual({ method: 'POST', url: '/api/books/entries', body: { day: `${year}-01-04`, kind: 'packaging', amountGel: 14.5, note: null } }))
    expect(await main().findByText(`Packaging, 4 Jan ${year}`)).toBeTruthy()
  })

  test('the year summary: sales by kind and by place, receipts, how long to keep them, and the CSV', async () => {
    renderApp(`/resell/books/${year}`, 'full')
    expect(await main().findByRole('heading', { name: `Year ${year}` })).toBeTruthy()
    expect(main().getByRole('link', { name: 'Download CSV' }).getAttribute('href')).toBe(`/api/books/${year}.csv`)
    expect(main().getByText(`Keep receipts of ${year} until the end of ${Number(year) + 3}.`)).toBeTruthy()
    expect(main().getByText(/\d+ receipts?, \d+ purchases? of \d+ without one\./)).toBeTruthy()
    expect(main().getByRole('heading', { name: 'Sales by kind of thing' })).toBeTruthy()
    expect(main().getByRole('heading', { name: 'Sales by where sold' })).toBeTruthy()
    // This year is not over: the pieces are the ones held today.
    expect(main().getByText('Pieces held now')).toBeTruthy()
    expect(main().queryByText('Pieces held at year end')).toBeNull()
    await waitFor(() => expect(document.title).toBe(`Books ${year} – GE Deal Tracker`))
  })
})

describe('receipts', () => {
  test('a purchase takes PDF, JPG or PNG, and deleting it asks to delete its receipts too', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/purchases', 'full')
    const inputs = await main().findAllByLabelText(/^Add a receipt to /)
    for (const x of inputs) expect(x.getAttribute('accept')).toBe('.pdf,.jpg,.jpeg,.png')
    expect(main().getAllByText('Your own papers; we never read inside them. PDF, JPG or PNG, at most 10 MB.').length).toBe(inputs.length)

    // The purchase of the mock with a receipt: its file is listed, and Delete asks about it.
    const file = await main().findByText('honda-fit-contract.pdf')
    const row = file.closest('li[id^="flip-"]') as HTMLElement
    expect(within(row).getByRole('link', { name: 'Open honda-fit-contract.pdf' }).getAttribute('href')).toMatch(/^\/api\/receipts\/\d+$/)
    await user.click(within(row).getByRole('button', { name: 'Delete' }))
    const dialog = within(screen.getByRole('dialog'))
    expect(dialog.getByText(/Delete its 1 receipt too\? The copies in your backups stay\./)).toBeTruthy()
    await user.click(dialog.getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(changes.some((x) => x.method === 'DELETE' && /\/api\/flips\/\d+\?withReceipts=true$/.test(x.url))).toBe(true))
  })

  test('adding a receipt sends the file as a form', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/books', 'full')
    const input = (await main().findAllByLabelText(/^Add a receipt to /))[0] as HTMLInputElement
    await user.upload(input, new File(['%PDF-1.7'], 'ticket.pdf', { type: 'application/pdf' }))
    await waitFor(() => expect(changes.some((x) => x.method === 'POST' && x.url === '/api/receipts')).toBe(true))
    expect(await main().findByText('ticket.pdf')).toBeTruthy()
  })
})

describe('landed cost into a purchase', () => {
  test('a US idea opens a planned purchase with the item as its price and the other landed parts as its costs', async () => {
    const user = userEvent.setup()
    const { client } = renderApp('/resell/usa', 'full')
    // The USA and eBay on, and the owner's "Same" for the made-up iPhone, as in usa-ideas.test.tsx.
    const json = { 'Content-Type': 'application/json' }
    const settings = (await (await fetch('/api/settings')).json()) as AppSettings
    await fetch('/api/settings', { method: 'PUT', headers: json, body: JSON.stringify({ ...settings, markets: ['GE', 'US'], approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } } }) })
    await fetch('/api/sources/ebay-us/rules', { method: 'POST', headers: json, body: JSON.stringify({ answer: 'read' }) })
    await fetch('/api/keys/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ fields: { AppId: 'app', CertId: 'cert' } }) })
    await fetch('/api/sources/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ enabled: true, dailyPageLimit: 400 }) })
    await fetch('/api/abroad/same/join', { method: 'POST', headers: json, body: JSON.stringify({ productId: IPHONE_ID, usKey: 'device:apple|phones|15|memory=128' }) })
    await client.invalidateQueries()
    const add =(await main().findAllByRole('button', { name: 'Add as a purchase' }, { timeout: 10_000 }))[0]
    await user.click(add)
    const dialog = within(await screen.findByRole('dialog'))
    expect((dialog.getAllByRole('textbox').find((x) => (x as HTMLInputElement).value.length > 0) as HTMLInputElement).value).not.toBe('')
    expect(dialog.getAllByDisplayValue(/US shipping|Freight|Duty|VAT/).length).toBeGreaterThan(0)
  })
})
