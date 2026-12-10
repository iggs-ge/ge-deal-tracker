import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import type { AbroadSourceHealthDto, DataHealthDto, SourceDto, SourceUpdateDto } from '../src/api/types'
import { renderApp } from './renderApp'

// Data today and Data health of the USA (docs/PLAN_0.11.md, section 9). The mock "full": the USA on, Best Buy read with a working key (12 calls, 5
// offers held, 4 may be shown, 3 deleted today), eBay waiting for its approval. "running": the same, with a forwarder tariff older than 90 days.

const main = () => within(screen.getByRole('main'))
const dataToday = async () => within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)

/** Changes one source row of the USA in /data/health before the app gets it. */
const withRow = (code: string, change: Partial<AbroadSourceHealthDto>) => (url: string, answer: unknown) => {
  if (url === '/api/data/health') Object.assign((answer as DataHealthDto).markets[0].sources.find((x) => x.code === code)!, change)
}

describe('Data today', () => {
  test('has a line of the USA: its sources, offers, calls, the dollar rate and the tariff, each with its day', async () => {
    renderApp('/settings/data')
    const line = await dataToday()
    expect(await line.findByText("USA: 1 of 2 sources read (Best Buy); eBay waits for its approval.")).toBeTruthy()
    expect(line.getByText('5 offers held, 4 may be shown now. 3 deleted today: past the hours their licences allow, or their listing ended. Calls today: Best Buy 12 of 300.')).toBeTruthy()
    expect(line.getByText(/^Dollar rate of \d{1,2} [A-Z][a-z]{2} \(2 days old\)\./)).toBeTruthy()
    const tariff = line.getByText(/^Tariff of USA2Georgia of \d{1,2} [A-Z][a-z]{2}\.$/)
    expect(tariff.className).not.toContain('text-warn')
    expect(line.getByRole('link', { name: 'Each source of the USA' }).getAttribute('href')).toBe('/dashboards/data?market=US')
  })

  test('warns when the tariff of the forwarder is older than 90 days', async () => {
    renderApp('/settings/data', 'running')
    const line = await dataToday()
    const tariff = await line.findByText(/^Tariff of USA2Georgia of .*: 95 days old, it may have changed\. Check it on its site\.$/)
    expect(tariff.className).toContain('text-warn')
  })

  test('says how many eBay offers are paired, and without a dollar rate that there is no landed price', async () => {
    renderApp('/settings/data', 'full', (url, answer) => {
      if (url !== '/api/data/health') return
      const usa = (answer as DataHealthDto).markets[0]
      Object.assign(usa.sources.find((x) => x.code === 'ebay-us')!, { reads: true, action: 'nothing', paired: 23, callsToday: 41, limit: 400 })
      Object.assign(usa, { rateDay: null, rateDaysOld: null })
    })
    const line = await dataToday()
    expect(await line.findByText(/Calls today: eBay 41 of 400, Best Buy 12 of 300\. 23 eBay offers paired with a Georgian product\.$/)).toBeTruthy()
    expect(line.getByText('USA: 2 of 2 sources read (eBay, Best Buy).')).toBeTruthy()
    expect(line.getByText('No dollar rate yet, so no landed price.').className).toContain('text-warn')
  })

  test('has no line of the USA while it is off, as in 0.10', async () => {
    renderApp('/settings/data', 'today')
    const line = await dataToday()
    expect(await line.findByText(/shop prices from/)).toBeTruthy()
    expect(line.queryByText(/^USA:/)).toBeNull()
    expect(line.queryByText(/Dollar rate of/)).toBeNull()
  })

  test('a source that used all calls of today is not counted as read, and waits for 00:00', async () => {
    renderApp('/settings/data', 'full', withRow('bestbuy', { action: 'callsUsed', reads: false, callsToday: 300 }))
    const line = await dataToday()
    expect(await line.findByText('USA: none of its 2 sources is read yet; eBay waits for its approval; Best Buy used all calls of today, it reads again after 00:00.')).toBeTruthy()
    expect(line.getByText(/Calls today: Best Buy 300 of 300\.$/)).toBeTruthy()
  })

  test('is on Home too', async () => {
    renderApp('/')
    expect(await (await dataToday()).findByText(/^USA: 1 of 2 sources read/)).toBeTruthy()
  })
})

describe('Settings, Sites, Data health of the USA', () => {
  test('one row per source with its key, calls, offers and one action', async () => {
    renderApp('/settings/sites?market=US&view=health')
    const table = within(await main().findByRole('region', { name: 'Data health of each source abroad' }))
    const rows = table.getAllByRole('row').slice(1)
    expect(rows.map((x) => within(x).getAllByRole('cell')[0].textContent)).toEqual(['eBay', 'Best Buy'])
    const [ebay, bestBuy] = rows.map((x) => within(x))
    expect(bestBuy.getByText('Nothing to do: it is read.')).toBeTruthy()
    expect(bestBuy.getByText('12 of 300 (it allows 50,000)')).toBeTruthy()
    expect(bestBuy.getByText('5 · 4 · 3')).toBeTruthy()
    expect(bestBuy.getByText('Shown only: its licence allows no other use')).toBeTruthy()
    expect(ebay.getByText("Needs eBay's approval. When eBay approves you, say so on its card.")).toBeTruthy()
    expect(ebay.getByRole('link', { name: 'Its card' }).getAttribute('href')).toBe('/settings/sites?market=US')
    expect(ebay.getByText('3 due, 3 overdue')).toBeTruthy() // the paused line is not counted
    expect(bestBuy.getByText('1 due, 0 overdue')).toBeTruthy()
    expect(ebay.getByText('0')).toBeTruthy() // paired: eBay's offers may be paired, none are
    expect(bestBuy.getByText(/^They allow it, \d{1,2} [A-Z][a-z]{2}$/)).toBeTruthy() // the rules answered, with the day
  })

  test('on a phone each source is a stack of "label: value" lines, not a table wider than the screen', async () => {
    renderApp('/settings/sites?market=US&view=health')
    const region = await main().findByRole('region', { name: 'Data health of each source abroad' })
    const table = region.querySelector('table')!
    expect(table.className).toContain('max-sm:block')
    expect(table.querySelector('thead')!.className).toContain('max-sm:hidden')
    const cells = within(within(region).getAllByRole('row')[1]).getAllByRole('cell')
    expect(cells.map((x) => x.getAttribute('data-label'))).toEqual(['Source', 'What you can do', 'Key', 'Rules', 'Calls today', 'Last success, last failure', 'Lines due to read', 'Offers held, may be shown, deleted today', 'Paired'])
    expect(cells[2].className).toContain('max-sm:before:content-[attr(data-label)]')
  })

  test('rules not answered yet say so in the column of the rules', async () => {
    renderApp('/settings/sites?market=US&view=health', 'full', withRow('ebay-us', { action: 'readRules', rules: null, rulesOn: null }))
    const row = within((await main().findByText(/^Read its rules before it is read:/)).closest('tr')!)
    expect(row.getByText('Not answered yet')).toBeTruthy()
  })

  test('a source that used all calls of today says it reads again after 00:00', async () => {
    renderApp('/settings/sites?market=US&view=health', 'full', withRow('bestbuy', { action: 'callsUsed', reads: false, callsToday: 300 }))
    const row = within((await main().findByText('All calls of today are used. It reads again after 00:00 Tbilisi time.')).closest('tr')!)
    expect(row.getByText('300 of 300 (it allows 50,000)')).toBeTruthy()
    expect(row.queryByText('Nothing to do: it is read.')).toBeNull()
  })

  test('after "No" about its robots.txt the row does not ask again: switching it on does', async () => {
    renderApp('/settings/sites?market=US&view=health', 'full', (url, answer) => {
      withRow('bestbuy', { action: 'switchOn', reads: false })(url, answer)
      if (url.startsWith('/api/sources') && Array.isArray(answer)) Object.assign(answer.find((x: SourceDto) => x.code === 'bestbuy')!, { enabled: false, offBecause: 'noRobots' })
    })
    const row = within((await main().findByText('You said No to reading it without a robots.txt. Switching it on asks again.')).closest('tr')!)
    expect(row.getByRole('button', { name: 'Switch on' })).toBeTruthy()
    expect(row.queryByRole('button', { name: 'No' })).toBeNull()
  })

  test('a source without a key says "Add your key" and leads to its card', async () => {
    renderApp('/settings/sites?market=US&view=health', 'full', withRow('bestbuy', { action: 'addKey', reads: false, key: { set: false, workedAt: null, lastError: null, waits: null } }))
    const row = within((await main().findByText('Needs your key.')).closest('tr')!)
    expect(row.getByRole('link', { name: 'Add your key' }).getAttribute('href')).toBe('/settings/sites?market=US')
  })

  test('a refused key names the day and the answer of the source', async () => {
    renderApp('/settings/sites?market=US&view=health', 'full', withRow('bestbuy', { action: 'addKey', reads: false, keyRefusedOn: '2026-12-08', key: { set: true, workedAt: null, lastError: 'HTTP 403', waits: null } }))
    expect(await main().findByText('Best Buy refused your key on 8 Dec: HTTP 403.')).toBeTruthy()
  })

  test('"Switch on" switches only that source on, with its own limits', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?market=US&view=health', 'full', withRow('bestbuy', { action: 'switchOn', reads: false }))
    const row = within((await main().findByText('Your key works. Switch it on to read it.')).closest('tr')!)
    await user.click(row.getByRole('button', { name: 'Switch on' }))
    await waitFor(() => expect(changes.map((x) => x.url)).toEqual(['/api/sources/bestbuy']))
    expect(changes[0].body).toEqual({ enabled: true, minSecondsBetweenRequests: 3, dailyPageLimit: 300, readEveryDays: null } satisfies SourceUpdateDto)
  })

  test('rules not read are answered in the row, with the same three answers as on the card', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?market=US&view=health', 'full', withRow('ebay-us', { action: 'readRules', rules: null }))
    const row = within((await main().findByText(/^Read its rules before it is read:/)).closest('tr')!)
    expect(row.getByRole('button', { name: 'They forbid it' })).toBeTruthy()
    await user.click(row.getByRole('button', { name: 'They allow it' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: '/api/sources/ebay-us/rules', body: { answer: 'read' } }]))
  })

  test('a stopped source is continued only after a question', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?market=US&view=health', 'full', withRow('bestbuy', { action: 'resume', reads: false }))
    const row = within(within(await main().findByRole('region', { name: 'Data health of each source abroad' })).getAllByRole('row')[2])
    await user.click(await row.findByRole('button', { name: 'Continue reading' }))
    expect(changes).toEqual([])
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Continue reading' }))
    await waitFor(() => expect(changes.map((x) => x.url)).toEqual(['/api/sources/bestbuy/resume']))
  })

  test('with the USA off every row says so and leads to Settings', async () => {
    renderApp('/settings/sites?market=US&view=health', 'today')
    expect(await main().findByText('The USA is switched off: nothing of it is read or shown.')).toBeTruthy()
    expect(main().getAllByText('The USA is switched off.')).toHaveLength(2)
    expect(main().getAllByRole('link', { name: 'Switch it on' })[0].getAttribute('href')).toBe('/settings')
  })

  test('the view and the market stay when the other one is chosen', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites?market=US')
    await user.selectOptions(await main().findByLabelText('Show'), 'health')
    expect(await main().findByRole('region', { name: 'Data health of each source abroad' })).toBeTruthy()
    await user.selectOptions(main().getByLabelText('Market'), 'GE')
    expect(await main().findByRole('region', { name: 'Data health of each site' })).toBeTruthy()
  })
})
