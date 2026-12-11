import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import type { AppSettings, DashboardTodayDto, DataHealthDto, SourceDto } from '../src/api/types'
import { today } from '../src/lib/format'
import { renderApp } from './renderApp'

// Data health (docs/PLAN_0.10.md, section 8): the line of the whole database, the backups, and one action for each site.

const main = () => within(screen.getByRole('main'))
const DAY = 86_400_000

describe('Settings, Data', () => {
  test('the line of the whole database says how fresh it is and whether the backups are safe', async () => {
    renderApp('/settings/data')
    const line = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect(await line.findByText(/^[0-9,]+ shop prices from [0-9]+ sites and [0-9,]+ second-hand ads\.$/)).toBeTruthy()
    expect(line.getByText(/seen in the last 7 days\. History since .* \(\d+ days\): long enough for a usual price\./)).toBeTruthy()
    expect(line.getByText(/ in 2 or more shops \([0-9.]+%\)\.$/)).toBeTruthy()
    expect(line.getByText(/^last checked restore: .*, all rows there$/)).toBeTruthy()
    expect(line.getByText(/^second copy missing since /).className).toContain('text-warn')
    // The words and counts of the Home tile (docs/PLAN_0.12.md, section 5.1), never the "need you" of 0.11 that adds both.
    expect((await line.findByRole('link', { name: /^\d+ need a fix$/ })).getAttribute('href')).toBe('/dashboards/data?show=needsFix')
    expect(line.getByRole('link', { name: /^\d+ to decide$/ }).getAttribute('href')).toBe('/dashboards/data?show=toDecide')
    expect(line.queryByText(/need you/)).toBeNull()
  })

  test('with the real mix the line says 33 need a fix and 26 to decide, as the tile does', async () => {
    renderApp('/settings/data', 'full', (url, answer) => {
      if (url === '/api/dashboards/today') Object.assign((answer as DashboardTodayDto).data, { needFix: 33, newSinceYesterday: 5, toDecide: 26 })
    })
    const line = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect(await line.findByRole('link', { name: '33 need a fix' })).toBeTruthy()
    expect(line.getByRole('link', { name: '26 to decide' })).toBeTruthy()
  })

  test('without data it says so, and nothing was checked or copied', async () => {
    renderApp('/settings/data', 'empty')
    const line = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect(await line.findByText(/^No shop prices yet/)).toBeTruthy()
    expect(line.getByText('no checked restore yet')).toBeTruthy()
    expect(line.getByText('second copy: none')).toBeTruthy()
    expect(await main().findByText('Not checked yet. The first check runs on Sunday at 05:00, or now.')).toBeTruthy()
  })

  test('the newest backup is checked on a button, and the page says while it runs', async () => {
    const user = userEvent.setup()
    const { changes, client } = renderApp('/settings/data')
    const backups = within((await main().findByRole('heading', { level: 2, name: 'Backups' })).closest('section')!)
    expect(await backups.findByText(/was restored, all rows there\.$/)).toBeTruthy()
    await user.click(backups.getByRole('button', { name: 'Check the newest backup now' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: '/api/data/restore-check', body: {} }]))
    expect(await backups.findByText('Checking the newest backup… The app goes on reading meanwhile.')).toBeTruthy()
    expect((backups.getByRole('button', { name: 'Check the newest backup now' }) as HTMLButtonElement).disabled).toBe(true)
    await client.refetchQueries({ queryKey: ['/data/health'] })
    expect(await backups.findByText(/^Checked .*: ge_deals-.*\.dump was restored, all rows there\.$/)).toBeTruthy()
  })

  test('a failed or skipped check names its problem', async () => {
    renderApp('/settings/data', 'today')
    expect(await main().findByText('Not checked: not enough free disk space (needs 1.1 GB).')).toBeTruthy()
  })

  test('a backup without counts was restored but not compared, and that is no failure', async () => {
    renderApp('/settings/data', 'full', (url, answer) => {
      if (url === '/api/data/health')
        Object.assign((answer as DataHealthDto).lastRestoreCheck!, {
          ok: false,
          problem: 'Restored, but not compared: this backup has no counts. It was made before version 0.10, or the tables could not be counted then.',
        })
    })
    const line = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    const text = await line.findByText(/^last checked restore: .*, restored, nothing to compare with yet$/)
    expect(text.className).not.toContain('text-warn')
    const backups = within(main().getByRole('heading', { level: 2, name: 'Backups' }).closest('section')!)
    expect(await backups.findByText(/^Checked .*: ge_deals-.*\.dump was restored\. Its rows could not be compared: it has no counts \(backups made before version 0\.10 have none\)\.$/)).toBeTruthy()
    expect(backups.getByText(/shop prices, .* second-hand ads and .* purchases in the restored copy\.$/)).toBeTruthy()
    expect(main().queryByText(/failed/)).toBeNull()
  })

  test('the second copy is chosen from the drives of this PC, and a missing drive is told', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/data')
    const field = await main().findByLabelText('Second copy of the backups')
    // The chosen drive F: is not in the list of this PC, so it is missing: never a drive that is there.
    await waitFor(() =>
      expect(within(field).getAllByRole('option').map((x) => x.textContent)).toEqual(['None', 'D:\\ Data, 383.7 GB free', 'E:\\ USB stick (removable), 26.5 GB free', 'F:\\ (not connected now)']),
    )
    expect((field as HTMLSelectElement).value).toBe('F:\\')
    expect(await main().findByText(/^Second copy missing since .*: Drive F: is not connected\. It is tried again at the next backup\.$/)).toBeTruthy()
    await user.selectOptions(field, 'D:\\')
    await waitFor(() => expect(changes).toHaveLength(1))
    expect(changes[0]).toMatchObject({ method: 'PUT', url: '/api/settings' })
    expect((changes[0].body as AppSettings).backupCopyFolder).toBe('D:\\')
    expect(await screen.findByText('Saved. The next daily backup is copied to D:\\.')).toBeTruthy()
    // A drive that was just chosen has no copy yet (docs/PLAN_0.10.md, section 8.7), and it is not missing.
    expect(await main().findByText('The first copy is made after the next daily backup.')).toBeTruthy()
    expect(main().queryByText(/^Second copy missing/)).toBeNull()
  })

  test('a chosen drive that is not connected stays in the list', async () => {
    renderApp('/settings/data', 'full', (url, answer) => {
      if (url === '/api/data/drives') (answer as unknown[]).length = 0
    })
    const field = await main().findByLabelText('Second copy of the backups')
    await waitFor(() => expect(within(field).getAllByRole('option').map((x) => x.textContent)).toEqual(['None', 'F:\\ (not connected now)']))
  })
})

describe('Home', () => {
  test('"Data today" is a block of its own that leads to the page Data', async () => {
    renderApp('/')
    const block = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect(await block.findByText(/shop prices from/)).toBeTruthy()
    expect(block.getByRole('link', { name: 'Data and backups' }).getAttribute('href')).toBe('/settings/data')
  })

  test('"Data today" says how many pairs of "Same product?" wait, and leads to them', async () => {
    renderApp('/')
    const block = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect((await block.findByRole('link', { name: '3 pairs of "Same product?" to check' })).getAttribute('href')).toBe('/settings/sites/unsorted?tab=same')
  })

  test('"Data today" also says how many pairs of "Same in the USA?" wait while the USA is on', async () => {
    const json = { 'Content-Type': 'application/json' }
    const { client } = renderApp('/settings/data')
    const settings = (await (await fetch('/api/settings')).json()) as AppSettings
    await fetch('/api/settings', { method: 'PUT', headers: json, body: JSON.stringify({ ...settings, approvals: { 'ebay-us': { state: 'approved', on: '2026-12-01' } } }) })
    await fetch('/api/keys/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ fields: { AppId: 'app', CertId: 'cert' } }) })
    await fetch('/api/sources/ebay-us', { method: 'PUT', headers: json, body: JSON.stringify({ enabled: true, dailyPageLimit: 400 }) })
    await client.invalidateQueries()
    const block = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect((await block.findByRole('link', { name: '2 pairs of "Same in the USA?" to check' }, { timeout: 10_000 })).getAttribute('href')).toBe('/settings/sites/unsorted?tab=usa')
  })

  test('with no pair to check, "Data today" says nothing of them', async () => {
    renderApp('/settings/data', 'empty')
    const block = within((await main().findByRole('heading', { level: 2, name: 'Data today' })).closest('section')!)
    expect(await block.findByText(/^No shop prices yet/)).toBeTruthy()
    expect(block.queryByText(/to check/)).toBeNull()
  })
})

describe('Settings, Sites', () => {
  test('the pairs that wait are named beside "Not sorted", not only behind it', async () => {
    renderApp('/settings/sites')
    expect((await main().findByRole('link', { name: '3 pairs to check' }, { timeout: 10_000 })).getAttribute('href')).toBe('/settings/sites/unsorted?tab=same')
    expect(main().getByRole('link', { name: 'Not sorted' }).getAttribute('href')).toBe('/settings/sites/unsorted')
  })
})

/** A shop site with one trouble, made from the first shop of the mock. */
const site = (base: SourceDto, code: string, part: Partial<SourceDto>): SourceDto => ({
  ...base, code, name: `${code}.example`, enabled: true, blockedAt: null, blockedKind: null, needsYou: null, offBecause: null, moved: [], troubleSince: null, termsUrl: null, ...part,
})
const blockedAt = new Date(Date.now() - DAY).toISOString()
const TROUBLES: [string, Partial<SourceDto>, RegExp, string[]][] = [
  ['rules', { needsYou: 'readRules', enabled: false, termsUrl: 'https://rules.example/terms' }, /^Read its rules before it is read: rules page\(opens in a new tab\)\.$/, ['They allow it', 'They forbid it', 'I am not sure']],
  ['robots', { needsYou: 'noRobots', troubleSince: today() }, /^No robots\.txt\. Read its rules: rules page\(opens in a new tab\)\.$/, ['Yes, read it', 'No']],
  ['changed', { needsYou: 'pageChanged', troubleSince: today(Date.now() - 2 * DAY), lastSeenOn: today(Date.now() - 2 * DAY) }, /^Its pages changed on .*\. The reader needs a fix; prices stay current until .*\.$/, []],
  ['changedold', { needsYou: 'pageChanged', troubleSince: today(Date.now() - 9 * DAY), lastSeenOn: today(Date.now() - 9 * DAY) }, /; its prices were current until /, []],
  ['moved', { needsYou: 'moved', moved: [{ list: 'gifts', to: 'https://other.ge/sale', at: blockedAt, otherSite: true }] }, /^Its list gifts sends us to other\.ge\.$/, ['Leave it out']],
  // A moved list stands beside another trouble (8.2): both texts, and its one button.
  ['changedmoved', { needsYou: 'pageChanged', troubleSince: today(Date.now() - 2 * DAY), lastSeenOn: today(Date.now() - 2 * DAY), moved: [{ list: 'gifts', to: 'https://other.ge/sale', at: blockedAt, otherSite: true }] }, /^Its pages changed on .*\. The reader needs a fix; prices stay current until .*\.$/, ['Leave it out']],
  ['refused', { needsYou: 'stopped', blockedAt, blockedKind: 'refused' }, /^It refused us on .*\. Save single pages with the extension\.$/, []],
  ['limited', { needsYou: 'stopped', blockedAt, blockedKind: 'rateLimited' }, /^It asked us to slow down on .*\.$/, ['Continue reading']],
  ['soldout', { needsYou: 'soldOut' }, /^Almost nothing in stock: its prices are not compared\.$/, []],
  ['shopify', { enabled: false, offBecause: 'shopify' }, /^Its site asks shopping programs to say who they are/, ['Switch on']],
  // A plain error: what failed, and that the app tries again.
  ['failing', { health: 'error', lastRun: { error: 'robots.txt: HTTP 302.' } as SourceDto['lastRun'] }, /^Last read failed: robots\.txt: HTTP 302\. Nothing to do: the app tries again at its next round\.$/, []],
  ['fine', {}, /^–$/, []],
]

const withTroubles = (url: string, answer: unknown) => {
  if (url !== '/api/sources') return
  const all = answer as SourceDto[]
  const base = all.find((x) => x.group === 'shop')!
  all.splice(0, all.length, ...TROUBLES.map(([code, part]) => site(base, code, part)))
}
/** The row of a site; the table has pages of 25 sites, so it goes on to the next page until the site is there. */
const rowNamed = async (name: string) => {
  for (;;) {
    const table = await main().findByRole('table', { name: 'Data health of each site' })
    const row = within(table).getAllByRole('row').find((x) => x.querySelector('td')?.textContent === name)
    if (row) return within(row)
    const section = within(table.closest('section')!)
    const next = section.getByRole('button', { name: 'Next' }) as HTMLButtonElement
    if (next.disabled) throw new Error(`no row ${name}`)
    await userEvent.click(next)
  }
}
const rowOf = (code: string) => rowNamed(`${code}.example`)

describe('Settings, Sites, Data health', () => {
  test.each(TROUBLES)('%s: its own text and only its buttons', async (code, _, text, buttons) => {
    renderApp('/settings/sites?view=health', 'full', withTroubles)
    const row = await rowOf(code)
    const cells = row.getAllByRole('cell')
    const action = within(cells[1]) // second, so that it is seen without scrolling
    expect(cells[1].querySelector('p')!.textContent).toMatch(text)
    expect(action.queryAllByRole('button').map((x) => x.textContent)).toEqual(buttons)
    if (code === 'refused') expect(action.getByRole('link', { name: 'How' }).getAttribute('href')).toBe('/save-page')
    if (code === 'rules') expect(action.getByRole('link', { name: /rules page/ }).getAttribute('href')).toBe('https://rules.example/terms')
    if (code === 'changedmoved') expect(action.getByText(/^Its list gifts sends us to other\.ge\.$/)).toBeTruthy()
  })

  test('the buttons send the answer of the owner and nothing else', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?view=health', 'full', withTroubles)
    await user.click((await rowOf('rules')).getByRole('button', { name: 'They allow it' }))
    await user.click((await rowOf('robots')).getByRole('button', { name: 'No' }))
    await user.click((await rowOf('moved')).getByRole('button', { name: 'Leave it out' }))
    await user.click((await rowOf('limited')).getByRole('button', { name: 'Continue reading' }))
    await waitFor(() => expect(changes).toHaveLength(3)) // a stopped site continues only after the owner confirmed it
    const dialog = within(await screen.findByRole('dialog', { name: 'Continue reading limited.example?' }))
    expect(changes).toHaveLength(3)
    await user.click(dialog.getByRole('button', { name: 'Continue reading' }))
    await waitFor(() => expect(changes).toHaveLength(4))
    expect(changes.map((x) => `${x.method} ${x.url} ${JSON.stringify(x.body)}`)).toEqual([
      'POST /api/sources/rules/rules {"answer":"read"}',
      'POST /api/sources/robots/no-robots {"yes":false}',
      'POST /api/sources/moved/lists/gifts/leave-out {}',
      'POST /api/sources/limited/resume {}',
    ])
  })

  test('sites that need the owner come first, and the filter is chosen from a list', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites?view=health')
    const table = await main().findByRole('table', { name: 'Data health of each site' })
    const first = within(table).getAllByRole('row')[1]
    expect(within(first).getAllByRole('cell')[1].textContent).not.toBe('–')
    await user.selectOptions(main().getByLabelText('Which sites'), 'slow')
    const rows = within(await main().findByRole('table', { name: 'Data health of each site' })).getAllByRole('row').slice(1)
    expect(rows.length).toBeGreaterThan(0)
    for (const row of rows) expect(within(row).getAllByRole('cell')[5].textContent).toMatch(/^([7-9]|[1-9][0-9]) days$/)
  })

  test('a number of the site that is below ours is "not known"', async () => {
    renderApp('/settings/sites?view=health&show=all')
    const row = await rowNamed('ekalata.gov.ge')
    expect(row.getByText('not known')).toBeTruthy()
    expect(row.getByText(/cannot be used/)).toBeTruthy()
  })

  test('what is there only for screen readers stays inside the table, so the page does not scroll sideways', async () => {
    renderApp('/settings/sites?view=health')
    const region = await main().findByRole('region', { name: 'Data health of each site' })
    expect(region.className.split(' ')).toEqual(expect.arrayContaining(['relative', 'overflow-x-auto']))
    expect(within(region).getAllByRole('columnheader').map((x) => x.textContent).slice(0, 2)).toEqual(['Site', 'What you can do'])
  })

  test('on a phone each site is a stack of "label: value" lines, not a table wider than the screen', async () => {
    renderApp('/dashboards/data')
    const region = await main().findByRole('region', { name: 'Data health of each site' })
    const table = region.querySelector('table')!
    expect(table.className).toContain('max-sm:block')
    expect(table.querySelector('thead')!.className).toContain('max-sm:hidden')
    const cells = within(within(region).getAllByRole('row')[1]).getAllByRole('cell')
    expect(cells.map((x) => x.getAttribute('data-label')).slice(0, 2)).toEqual(['Site', 'What you can do'])
    expect(cells[1].className).toContain('max-sm:before:content-[attr(data-label)]')
  })

  test('the view is chosen from a list: the health table is on Data health now, and the cards stay as before', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites')
    await user.selectOptions(await main().findByLabelText('Show'), 'health')
    expect(await main().findByRole('table', { name: 'Data health of each site' })).toBeTruthy()
    expect(screen.getByRole('heading', { level: 2, name: 'Data health' })).toBeTruthy()
  })

  test('the cards of the sites stay as before', async () => {
    renderApp('/settings/sites')
    expect(await main().findByLabelText('Show')).toBeTruthy()
    expect(main().queryByRole('table', { name: 'Data health of each site' })).toBeNull()
  })
})
