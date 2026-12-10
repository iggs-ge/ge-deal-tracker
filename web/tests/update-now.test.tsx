import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { mockClock } from '../dev/mockUpdates'
import type { UpdateInputDto, UpdatePlanDto } from '../src/api/types'
import { today } from '../src/lib/format'
import { renderApp } from './renderApp'

// "Update now" (docs/PLAN_0.10.md, section 7): an estimate first, then the lines of the shops, and the age of every price.

const MILK = 1
/** Its two shops are stopped: one refused us, the pages of the other changed. */
const NOTHING_NOW = 45
const main = () => within(screen.getByRole('main'))
const dialog = () => within(screen.getByRole('dialog'))
const asked = (changes: { method: string; url: string; body: unknown }[]) => changes.filter((x) => x.method === 'POST' && x.url === '/api/shops/updates').map((x) => x.body as UpdateInputDto)

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

describe('a product', () => {
  test('the estimate names the pages of each shop and why another is not read; then each shop says what happened', async () => {
    const user = userEvent.setup()
    vi.spyOn(mockClock, 'hour').mockReturnValue(12) // before 20:00 in Tbilisi a few pages are kept for updates
    const { changes, client } = renderApp(`/shops/products/${MILK}`)
    await user.click(await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 }))
    expect(await dialog().findByText('2 sites can be read now, 2 pages, about 1 min.')).toBeTruthy()
    const sites = within(dialog().getByRole('list', { name: 'Update now' }))
    expect(sites.getByText('(33 of 40 pages left today)')).toBeTruthy()
    expect(sites.getByText('(1 of 30 left: kept for updates)')).toBeTruthy()
    expect(within(dialog().getByRole('list', { name: 'Not now' })).getByText('Its pages of today are used. From 00:00 again.')).toBeTruthy()
    expect(changes).toEqual([]) // an estimate changes nothing and asks no site
    expect(dialog().queryByText(/^Until then every price stays/)).toBeNull() // said only when nothing can be read now

    await user.click(dialog().getByRole('button', { name: 'Update now' }))
    await waitFor(() => expect(asked(changes)).toEqual([{ scope: 'product', productId: MILK, find: null, source: null, kind: null, tomorrow: false }]))
    expect((await main().findAllByText(/^(Waiting for its turn…|Reading…)$/)).length).toBe(2)

    // A minute later both shops were read: one has it, the other not on its page any more. Its line says so, and no "Same price." with a check.
    const now = Date.now()
    vi.spyOn(Date, 'now').mockReturnValue(now + 60_000)
    await client.refetchQueries({ queryKey: ['/shops/updates'] }) // without waiting for the next look every 3 seconds
    // Said once the product was read again from our database, with what the update found. The mock reads the same price.
    // Under a full run the second read can come a little later: wait for both lines, as the other tests do.
    expect(await main().findByText('Same price.', {}, { timeout: 10_000 })).toBeTruthy()
    expect(await main().findByText(/^Not read\. Not on its page any more\. Its list is read again on \d+ \w+\.$/, {}, { timeout: 10_000 })).toBeTruthy()
    expect(main().queryByText('Read again.')).toBeNull()
    expect(main().queryByText(/^Same price\. Not on its page/)).toBeNull()
    await waitFor(() => expect(main().getAllByText(/seen less than a minute ago/).length).toBeGreaterThan(0))
  })

  test('the same update is not asked twice within 10 minutes, and the earlier one is followed instead', async () => {
    const user = userEvent.setup()
    renderApp(`/shops/products/${MILK}`)
    await user.click(await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 }))
    await user.click(await dialog().findByRole('button', { name: 'Update now' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    await user.click(main().getByRole('button', { name: 'Update now' }))
    await user.click(await dialog().findByRole('button', { name: 'Update now' }))
    expect(await dialog().findByText('Asked just now: it is the same update.')).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Update now' })).toBeNull()
    await user.click(dialog().getByRole('button', { name: 'See that update' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect((await main().findAllByText(/^(Waiting for its turn…|Reading…)$/)).length).toBe(2)
  })

  test('a price that the app does not read is named by its shop', async () => {
    const user = userEvent.setup()
    renderApp('/shops/products/35')
    await user.click(await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 }))
    const own = (await within(await dialog().findByRole('list', { name: 'Not now' })).findByText('Your own price: not read by the app.')).closest('li')!
    expect(own.querySelector('.font-medium')!.textContent).toBe('Naperi')
  })

  test('when nothing can be read now for reasons that midnight does not end, it says why and offers no tomorrow', async () => {
    const user = userEvent.setup()
    renderApp(`/shops/products/${NOTHING_NOW}`)
    await user.click(await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 }))
    expect(await dialog().findByText('Nothing can be read now.')).toBeTruthy()
    const notNow = within(dialog().getByRole('list', { name: 'Not now' }))
    expect(notNow.getByText(/^Stopped: it refused us on \d+ \w+\.$/)).toBeTruthy()
    expect(notNow.getByText(/^Stopped: its pages changed on \d+ \w+\.$/)).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Update now' })).toBeNull()
    expect(dialog().queryByRole('button', { name: 'Do it first tomorrow' })).toBeNull()
    expect(dialog().getByRole('button', { name: 'Cancel' })).toBeTruthy()
    expect(dialog().getByText('Until then every price stays as it is in our database, with its age.')).toBeTruthy()
  })

  test.each([
    [0, true],
    [1, false], // learned tomorrow, but the update is planned again at 00:00, before the round of that day
    [7, false],
  ])('a page that the round learns in %i days: tomorrow is offered: %s', async (days, offered) => {
    const user = userEvent.setup()
    renderApp(`/shops/products/${NOTHING_NOW}`, 'full', (url, answer) => {
      if (url.endsWith('/shops/updates/estimate'))
        (answer as UpdatePlanDto).notNow.push({ source: 'kalaki', name: 'kalaki.example', reason: 'notLearned', day: today(Date.now() + days * 86_400_000), items: [] })
    })
    await user.click(await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 }))
    expect(await dialog().findByText(/^Its page is learned at the next round, on /)).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Do it first tomorrow' }) !== null).toBe(offered)
  })

  test('when the pages of today are used it waits for midnight, and it can be stopped in the top bar', async () => {
    const user = userEvent.setup()
    // The two stopped shops, and one more whose pages of today are used.
    const { changes } = renderApp(`/shops/products/${NOTHING_NOW}`, 'full', (url, answer) => {
      if (url.endsWith('/shops/updates/estimate'))
        (answer as UpdatePlanDto).notNow.push({ source: 'ekalata', name: 'ekalata.gov.ge', reason: 'noPages', day: today(Date.now() + 86_400_000), items: [] })
    })
    await user.click(await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 }))
    expect(await dialog().findByText('Its pages of today are used. From 00:00 again.')).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Update now' })).toBeNull()
    await user.click(dialog().getByRole('button', { name: 'Do it first tomorrow' }))
    await waitFor(() => expect(asked(changes).map((x) => x.tomorrow)).toEqual([true]))

    await user.click(await screen.findByRole('button', { name: '1 update' }))
    expect(await dialog().findByText(/^Waits until /)).toBeTruthy()
    await user.click(dialog().getByRole('button', { name: 'Stop' }))
    await waitFor(() => expect(changes.at(-1)?.url).toMatch(/^\/api\/shops\/updates\/\d+\/stop$/))
    expect(await dialog().findByText('No update is waiting.')).toBeTruthy()
  })
})

describe('the age of a price', () => {
  test('a price that the app read today says when, and no price says "now"', async () => {
    renderApp(`/shops/products/${MILK}`)
    await main().findByRole('button', { name: 'Update now' }, { timeout: 10_000 })
    const ages = main().getAllByText(/seen (\d+ minutes? ago|today at \d\d:\d\d|less than a minute ago|yesterday|\d+ days ago|today)/)
    expect(ages.length).toBeGreaterThan(0)
    expect(main().queryByText(/seen now/)).toBeNull()
  })
})

describe('a search', () => {
  test('one line above the results says what an update of this page reads', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/shops/find?q=milk')
    const line = await main().findByText(/^Update now: \d+ goods? at \d+ sites?, \d+ pages?, about \d+ min\.$/, {}, { timeout: 10_000 })
    await user.click(within(line.parentElement!).getByRole('button', { name: 'Update now' }))
    expect(await dialog().findByText(/^It reads \d+ goods? of this page again\. Only the first 20 of a page\.$/)).toBeTruthy()
    await user.click(dialog().getByRole('button', { name: 'Update now' }))
    await waitFor(() => expect(asked(changes)).toHaveLength(1))
    expect(asked(changes)[0]).toMatchObject({ scope: 'search', productId: null, source: null })
    expect(new URLSearchParams(asked(changes)[0].find!).get('q')).toBe('milk')
  })
})

describe('a site', () => {
  test('its card updates what the round reads next, or the lists of one kind chosen from a list', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    await user.click(await screen.findByRole('button', { name: 'kalaki.example' }, { timeout: 10_000 }))
    const card = within((await screen.findByRole('heading', { name: 'kalaki.example', level: 2 })).closest('div.flex.h-full')! as HTMLElement)
    await user.click(card.getByRole('button', { name: 'Update now' }))
    expect(await dialog().findByText('1 site can be read now, 20 pages, about 2 min.')).toBeTruthy()
    expect(dialog().getByText('Reads at most 20 pages, never more than are left today.')).toBeTruthy()
    const lists = dialog().getByLabelText<HTMLSelectElement>('What to read')
    expect(lists.options[0].textContent).toBe('What the round reads next')
    await user.selectOptions(lists, lists.options[1].value)
    await waitFor(() => expect(dialog().getByText(/^1 site can be read now, \d+ pages?, about 1 min\.$/)).toBeTruthy())
    await user.click(dialog().getByRole('button', { name: 'Update now' }))
    await waitFor(() => expect(asked(changes)).toEqual([{ scope: 'site', productId: null, find: null, source: 'kalaki', kind: lists.options[1].value, tomorrow: false }]))
    expect(await card.findByText(/^(Waiting for its turn…|Reading…) 0 of \d+ pages? read$/)).toBeTruthy()
  })
})
