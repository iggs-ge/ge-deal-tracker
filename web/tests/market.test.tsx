import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import shopSites from '../../src/GeDeals.Core/Shops/shop-sites.json' with { type: 'json' }
import type { CollectionRunDto, FindCoverageDto, FindsDto, NicheDoubt, NicheDto, NicheSign, NichesDto, SameCandidateDto, SameCandidatesDto, ShopProductDto, SourceDto, SourcesUpdateDto } from '../src/api/types'
import { LATER, OUTSIDE } from '../src/components/Coverage'
import { isFor, nicheFindPath, SIGN } from '../src/components/Niches'
import type { Key } from '../src/i18n/dictionary'
import { en } from '../src/i18n/en'
import { findQuery, toggleCondition, toRange, withNotSaid, withoutUnderstood } from '../src/lib/finds'
import { SHOP_GROUPS } from '../src/lib/shops'
import { createMock } from '../dev/mock'
import { renderApp } from './renderApp'

// The whole market: finding, who is in a list, the 300 shop sites, niches and the page of one thing (docs/PLAN_MARKET.md, section 11 D).

const main = () => within(screen.getByRole('main'))
const asking = (part: string) => {
  const asked: URLSearchParams[] = []
  return { asked, adapt: (url: string) => void (url.startsWith(part) && asked.push(new URL(url, 'http://x').searchParams)) }
}
const lastOf = <T,>(list: T[]) => list.at(-1)!
const query = (address: string, mySizes = false) => findQuery(new URLSearchParams(address), 'phones', mySizes)
/** The product of some words, as the mock has it. */
const find = (words: string, condition = 'new|opened|used|notSaid|copy') => async () => {
  const data = createMock('full').handle('GET', `/api/finds?q=${encodeURIComponent(words)}&condition=${condition}`).body as FindsDto
  return data.lines[0].productId
}

describe('finding, the rules of the address', () => {
  test('a condition is switched, and the normal choice is no filter', () => {
    expect(toggleCondition('', 'notSaid')).toBe('new|opened|used|notSaid')
    expect(toggleCondition('new|opened|used|notSaid', 'notSaid')).toBe('')
    expect(toggleCondition('', 'used')).toBe('new|opened')
    expect(toggleCondition('new', 'new')).toBe('')
  })

  test('the kind of the route wins, and my sizes are asked unless "any"', () => {
    expect(query('kind=tvs&f.memory=256&max=900&page=2')).toMatchObject({ kind: 'phones', 'f.memory': '256', max: 900, page: 2, size: null })
    expect(query('', true).size).toBe('my')
    expect(query('size=any', true).size).toBeNull()
    expect(query('max=-5&order=nonsense')).toMatchObject({ max: null, order: null })
  })

  test('a range starts at the smallest value when only the end is chosen', () => {
    const values = [{ value: '128', name: '128 GB', count: 2 }, { value: '64', name: '64 GB', count: 1 }]
    expect(toRange('', '256', values)).toBe('64-256')
    expect(toRange('128', '', values)).toBe('128-')
    expect(toRange('128', '128', values)).toBe('128')
    expect(toRange('', '', values)).toBe('')
    expect(withNotSaid('128|256', true)).toBe('128|256|?')
    expect(withNotSaid('128|?', false)).toBe('128')
  })

  test('a filter read in the words can go, the others become filters', () => {
    const data = { words: 'black', understood: [{ filter: 'kind', value: 'phones', name: 'Phones' }, { filter: 'brand', value: 'Qari', name: 'Qari' }] }
    expect(withoutUnderstood(data, 'brand')).toEqual({ q: 'black', kind: 'phones' })
  })

  test('words read as two kinds keep both when another filter goes', () => {
    const data = { words: 'black', understood: [{ filter: 'kind', value: 'phones', name: 'Phones' }, { filter: 'kind', value: 'tablets', name: 'Tablets' }, { filter: 'brand', value: 'Qari', name: 'Qari' }] }
    expect(withoutUnderstood(data, 'brand')).toEqual({ q: 'black' })
  })
})

describe('the page of finding', () => {
  test('filters stand in the address, are asked from it, and a tick changes it', async () => {
    const user = userEvent.setup()
    const { asked, adapt } = asking('/api/finds?')
    renderApp('/shops/kind/phones?f.memory=256&condition=new|opened', 'full', adapt)
    expect((await main().findAllByText('სმარტფონი Qari X12 256GB')).length).toBeGreaterThan(0)
    expect(Object.fromEntries(lastOf(asked))).toMatchObject({ kind: 'phones', 'f.memory': '256', condition: 'new|opened' })
    expect(main().getByRole('button', { name: /^Opened/, pressed: true })).toBeTruthy()
    await user.click(main().getByRole('button', { name: /^Opened/, pressed: true }))
    await waitFor(() => expect(lastOf(asked).get('condition')).toBe('new'))
    expect(main().getByRole('button', { name: /^Opened/, pressed: false })).toBeTruthy()
  })

  test('a filter that leaves nothing can be taken away with one button', async () => {
    const user = userEvent.setup()
    const { asked, adapt } = asking('/api/finds?')
    renderApp('/shops/kind/phones?brand=Nope', 'full', adapt)
    expect(await main().findByText('Nothing with: Nope')).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Without "Nope"' }))
    await waitFor(() => expect(lastOf(asked).get('brand')).toBeNull())
  })

  test('goods that do not say a fact are counted, and "Show them" adds them', async () => {
    const user = userEvent.setup()
    const { asked, adapt } = asking('/api/finds?')
    renderApp('/shops/kind/phones?f.memory=256', 'full', adapt)
    expect(await main().findByText(/^\d+ do not say their memory\./)).toBeTruthy()
    await user.click(main().getByRole('button', { name: 'Show them' }))
    await waitFor(() => expect(lastOf(asked).get('f.memory')).toBe('256|?'))
  })

  test('a "from" price and a converted one say what they are', async () => {
    renderApp('/shops/find?q=Simi')
    await main().findByRole('link', { name: /Simi/ })
    expect(main().getByText(/^149(.00)? USD, converted$/)).toBeTruthy()
    renderApp('/shops/kind/drills')
    expect((await screen.findAllByText('from')).length).toBeGreaterThan(0)
  })
})

const coverageOf = (part: Partial<FindCoverageDto>) => (url: string, answer: unknown) => {
  if (url.startsWith('/api/finds/coverage')) Object.assign(answer as FindCoverageDto, part)
}
const site = (name: string, reason: string) => ({ name, source: null, reason, goods: 0, allGoods: null, ofAll: null, seenOn: null, nextOn: null, home: null, link: null, georgianLink: null })

describe('small words of the find page', () => {
  test('"from" stands apart from its price', async () => {
    renderApp('/shops/kind/phones', 'full', (url, answer) => {
      if (url.startsWith('/api/finds?')) (answer as FindsDto).lines[0].price.priceFrom = true
    })
    // Copied or read aloud, "from" and the price are two words.
    const from = await main().findByText((_, el) => el?.tagName === 'SPAN' && el.textContent === 'from ')
    expect(from.parentElement!.textContent).toMatch(/^from \d/)
  })

  test.each([['milk', false], ['jackets', true]])('"For" is a filter of %s: %s', async (kind, shown) => {
    renderApp(`/shops/kind/${kind}`, 'full', (url, answer) => {
      if (url.startsWith('/api/finds?')) Object.assign(answer as FindsDto, { sizes: [{ value: '1 l', name: '1 l', count: 3 }] })
    })
    await screen.findByLabelText('Brand')
    expect(screen.queryByLabelText('For') !== null).toBe(shown)
  })
})

describe('who is in a list', () => {
  test('outside sites open with the words filled in, never with our address', async () => {
    renderApp('/shops/kind/phones')
    const out = await screen.findByText('Its rules do not allow programs.')
    const row = within(out.closest('div')!)
    const search = row.getByRole('link', { name: /^Search there/ })
    expect(search.getAttribute('rel')).toContain('noreferrer')
    expect(search.getAttribute('target')).toBe('_blank')
    const georgian = row.getByRole('link', { name: /^Search for ტელეფონი/ })
    expect(georgian.getAttribute('href')).toBe(`https://mega-bazari.example/search?q=${encodeURIComponent('ტელეფონი')}`)
    expect(georgian.querySelector('[lang="ka"]')?.textContent).toBe('ტელეფონი')
  })

  test('a search link that does not work gives way to the start page', async () => {
    const user = userEvent.setup()
    renderApp('/shops/kind/phones')
    const row = within((await screen.findByText('Its rules do not allow programs.')).closest('div')!)
    await user.click(row.getByRole('button', { name: 'This link does not work' }))
    expect(row.getByRole('link', { name: /^Open the site/ }).getAttribute('href')).toBe('https://mega-bazari.example')
    expect(row.queryByRole('link', { name: /^Search/ })).toBeNull()
  })

  test('a site that waits for its rules leads to them', async () => {
    renderApp('/shops/kind/phones')
    const later = await screen.findByText('waits until you read its rules.')
    expect(within(later.closest('p')!).getByRole('link', { name: 'Read its rules' }).getAttribute('href')).toBe('/settings/sites?state=rules')
  })

  test.each([...Object.entries(LATER), ...Object.entries(OUTSIDE)])('the reason %s has its sentence', (_, key) => {
    expect(en[key].length).toBeGreaterThan(5)
  })

  test('every reason the server names has a sentence', () => {
    // The reasons of CoverageSiteDto.
    expect(Object.keys(LATER).toSorted()).toEqual(['next', 'notBuilt', 'off', 'rules', 'stopped'])
    expect(Object.keys(OUTSIDE).toSorted()).toEqual(['consent', 'forbidden', 'noList', 'others', 'personal', 'programs', 'refused', 'rulesNotRead'])
  })

  test('nothing found shows where else to look', async () => {
    renderApp('/shops/kind/phones', 'full', (url, answer) => {
      if (url.startsWith('/api/finds?')) Object.assign(answer as FindsDto, { lines: [], total: 0 })
    })
    expect(await screen.findByText('No shop price for this')).toBeTruthy()
    expect(await screen.findByText('Who sells such things')).toBeTruthy()
  })

  // The results come first, also when they are few; who sells such things is folded under them (task test of 0.12, task 9, finding F19).
  test.each([
    [2, false],
    [5, false],
  ])('%i lines: who sells such things stands above them: %s', async (count, first) => {
    let id = 0
    renderApp('/shops/kind/phones', 'full', (url, answer) => {
      if (!url.startsWith('/api/finds?')) return
      const found = answer as FindsDto
      Object.assign(found, { lines: found.lines.slice(0, count), total: count })
      id = found.lines[0].productId
    })
    const cover = await screen.findByText('Who sells such things')
    expect(cover.closest('details')!.open).toBe(false)
    const line = (await screen.findAllByRole('link')).find((x) => x.getAttribute('href') === `/shops/products/${id}`)!
    expect(Boolean(cover.compareDocumentPosition(line) & Node.DOCUMENT_POSITION_FOLLOWING)).toBe(first)
  })

  test('a link that we do not know shows what can be done, and no sellers of "such things"', async () => {
    const link = 'https://www.zoommer.ge/en/made-up-product-p99999'
    renderApp(`/shops/find?q=${encodeURIComponent(link)}`, 'full', (url, answer) => {
      if (url.startsWith('/api/finds?')) Object.assign(answer as FindsDto, { lines: [], total: 0 })
    })
    expect(await screen.findByRole('heading', { name: 'We do not have this one' })).toBeTruthy()
    expect(screen.getByRole('link', { name: /^Type its price/ }).getAttribute('href')).toBe(`/shops/add?url=${encodeURIComponent(link)}`)
    expect(screen.queryByText('Who sells such things')).toBeNull()
  })

  test('nothing found with words that were read shows them, and each can be taken away', async () => {
    const user = userEvent.setup()
    const { asked, adapt } = asking('/api/finds?')
    renderApp('/shops/find?q=lego%20technic', 'full', (url, answer) => {
      adapt(url)
      if (url.startsWith('/api/finds?') && new URL(url, 'http://x').searchParams.get('q') === 'lego technic')
        Object.assign(answer as FindsDto, { lines: [], total: 0, words: '', understood: [{ filter: 'kind', value: 'construction-sets', name: 'Construction sets' }, { filter: 'f.theme', value: 'technic', name: 'Theme: Technic' }] })
    })
    expect(await screen.findByLabelText('We read:')).toBeTruthy()
    await user.click(await screen.findByRole('button', { name: 'Without "Theme: Technic"' }))
    await waitFor(() => expect(lastOf(asked).get('kind')).toBe('construction-sets'))
    expect(lastOf(asked).get('f.theme')).toBeNull()
  })

  test.each([[[{ code: 'tvs', name: 'TVs' }], 'TVs'], [[{ code: 'phones', name: 'Mobile phones' }], 'mobile phones']])('the kind keeps its spelling in the sentence: %#', async (kinds, what) => {
    renderApp('/shops/kind/phones', 'full', coverageOf({ kinds: kinds as FindCoverageDto['kinds'], known: 5, canBeRead: 3, read: 1 }))
    expect(await screen.findByText(new RegExp(`^We know 5 sellers of ${what}. 3 can be read, and we read 1 of them. Your filters can leave fewer`))).toBeTruthy()
  })

  test('on the first days, sellers not read yet are no refusal', async () => {
    renderApp('/shops/kind/phones', 'full', coverageOf({ in: [], later: ['a', 'b', 'c', 'd', 'e'].map((x) => site(`${x}.example`, 'next')), outside: [], known: 5, canBeRead: 5, read: 0 }))
    expect(await screen.findByText(/^We know 5 sellers/)).toBeTruthy()
    expect(document.body.textContent).not.toMatch(/do not let programs/)
  })

  test('sellers that refuse programs are named', async () => {
    renderApp('/shops/kind/phones', 'full', coverageOf({ in: [], later: [site('a.example', 'off')], outside: [site('b.example', 'forbidden'), site('c.example', 'noList')], known: 3, canBeRead: 1, read: 0 }))
    expect(await screen.findByText(/One of them does not let programs read it: b\.example\./)).toBeTruthy()
  })

  test('with no site known it says so and nothing more', async () => {
    renderApp('/shops/kind/phones', 'full', (url, answer) => {
      if (url.startsWith('/api/finds/coverage')) Object.assign(answer as FindCoverageDto, { in: [], later: [], outside: [], known: 0, canBeRead: 0, read: 0 })
    })
    expect(await screen.findByText('Who sells such things')).toBeTruthy()
    expect(screen.queryByText('None.')).toBeNull()
    expect(screen.queryByText(/^We know 0 sellers/)).toBeNull()
    expect(screen.getByText(/^There are more sellers than we know/)).toBeTruthy()
  })
})

describe('words that would promise too much', () => {
  const TOO_MUCH = /\b(every|everything|all shops|all prices|complete|the cheapest in georgia)\b/i
  // The keys of the new pages, and the keys of older parts that these pages show.
  const keys = (Object.keys(en) as Key[]).filter((x) => /^(find|cover|niche|cond|sites\.rules|sites\.offBecause|sites\.many)\.|^prices\.(nothing|noReader)|^shop\.(from|askedText)$/.test(x))
  test.each(keys)('%s', (key) => {
    expect(en[key]).not.toMatch(TOO_MUCH)
  })
})

describe('the shop sites', () => {
  test('the groups of the page are the groups of shop-sites.json', () => {
    expect(SHOP_GROUPS).toEqual(Object.keys(shopSites.groups))
    for (const group of [...SHOP_GROUPS, 'other', 'own']) expect(en[`group.${group}` as Key]).toBeTruthy()
  })

  test('300 sites are filtered by group, state and name', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites')
    expect(await screen.findByText(/^\d+ shop sites in the app\./)).toBeTruthy()
    await user.selectOptions(screen.getByLabelText('Kind of shop'), 'Pets')
    // Each row names its kind of shop; the groups are what the sites need (docs/PLAN_0.12.md, section 6, finding 10).
    await waitFor(() => expect(screen.getAllByText(/^Pets · /).length).toBeGreaterThan(0))
    expect(screen.queryByText(/^Toys, children · /)).toBeNull()
    await user.selectOptions(screen.getByLabelText('Kind of shop'), '')
    await user.type(screen.getByLabelText('Name of a site'), 'kubi')
    await waitFor(() => expect(screen.getByText('No site fits these filters.')).toBeTruthy())
  })

  test('the state in the address shows only those sites', async () => {
    renderApp('/settings/sites?state=rules')
    expect((await screen.findAllByText('Read its rules')).length).toBeGreaterThan(0)
    expect(screen.queryByText('Not read yet')).toBeNull()
  })

  test('many at once, and Undo sets each back as it was', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?group=pets&state=never')
    await user.click(await screen.findByRole('button', { name: /^Choose these \d+$/ }))
    await user.click(screen.getByRole('button', { name: 'Switch off' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    const off = changes[0].body as SourcesUpdateDto
    expect(off).toMatchObject({ enabled: false, firstForMe: null })
    expect(off.codes.length).toBeGreaterThan(1)
    expect(await screen.findByText(`${off.codes.length} switched off.`)).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(changes).toHaveLength(2))
    expect(changes[1].body).toMatchObject({ codes: off.codes, enabled: true, firstForMe: false })
  })

  test.each(['/settings/sites', '/settings/sites?state=needsYou', '/settings/sites?state=never'])('%s: "Choose these" counts the sites on screen, and a filter shows all it finds', async (path) => {
    renderApp(path)
    const all = await screen.findByRole('button', { name: /^Choose these \d+$/ }, { timeout: 5000 })
    const boxes = screen.getAllByRole('checkbox', { name: /^Choose / }).filter((x) => !x.closest('details:not([open])'))
    expect(Number(all.textContent!.match(/\d+/)![0])).toBe(boxes.length)
    if (path.includes('?'))
      for (const name of ['Needs you', 'Errors', 'No trouble']) {
        const group = screen.queryByRole('region', { name })
        if (group) expect(within(group).queryByRole('button', { name: /^Show \d+ more$/ })).toBeNull()
      }
  })

  test('a site off for a decision says why, and is not switched on with others', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites?state=off')
    expect((await screen.findAllByText(/^Its site asks shopping programs to say who they are\./)).length).toBeGreaterThan(0)
    expect(screen.getAllByText('Goods for adults. Off until you switch it on.').length).toBeGreaterThan(0)
    const shown = Number((await screen.findByRole('button', { name: /^Choose these \d+$/ })).textContent?.match(/\d+/)?.[0])
    await user.click(screen.getByRole('button', { name: /^Choose these \d+$/ }))
    await user.click(screen.getByRole('button', { name: 'Switch on' }))
    await waitFor(() => expect(changes).toHaveLength(1))
    const on = changes[0].body as SourcesUpdateDto
    expect(on.codes.length).toBeLessThan(shown)
    expect(await screen.findByText(new RegExp(`${shown - on.codes.length} stay off\\. Switch each of them on by itself\\.`))).toBeTruthy()
  })

  test('the first question is asked once, and its answer is saved', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    expect(await screen.findByText('What do you look for first?')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Toys, children', pressed: false }))
    await user.click(screen.getByRole('button', { name: 'These first' }))
    await waitFor(() => expect(changes.some((x) => (x.body as { firstGroups?: string[] }).firstGroups?.includes('toys'))).toBe(true))
  })

  test('the summary counts as the filter of states does, and "need you" counts as Data health does', async () => {
    renderApp('/settings/sites')
    const summary = (await screen.findByText(/ need you: /)).textContent!
    const options = [...(await screen.findByLabelText<HTMLSelectElement>('State')).options].map((x) => x.textContent!)
    const of = (label: string) => Number(options.find((x) => x.startsWith(label))!.match(/\((\d+)\)$/)![1])
    expect(summary).toMatch(/^Shops: /)
    expect(summary).toContain(` · ${of('Not read yet')} wait for their first reading · `)
    // "Need you" with the rule of Data health and of "Data today" (a trouble in needsYou), for the shops of this part.
    const shops = (createMock('full').handle('GET', '/api/sources').body as SourceDto[]).filter((x) => x.group === 'shop')
    const by = (trouble?: string) => shops.filter((x) => (trouble ? x.needsYou === trouble : x.needsYou !== null)).length
    const rules = by('readRules'), stopped = by('stopped')
    expect(summary).toContain(` · ${by()} need you: ${rules} for their rules, ${stopped} stopped, ${by() - rules - stopped} for another trouble.`)
  })

  test('rules are answered by the customer, with a link to them', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    const title = await screen.findByRole('heading', { name: /^Read their rules/ })
    const part = within(title.closest('section')!)
    // Personal use only is no permission for an app that helps to resell.
    expect(part.getByText(/Rules for personal use only, or against programs or copying, mean: They forbid it./)).toBeTruthy()
    expect(part.getAllByRole('link', { name: /^Open its rules/ })[0].getAttribute('rel')).toContain('noreferrer')
    await user.click(part.getAllByRole('button', { name: 'They forbid it' })[0])
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: expect.stringMatching(/^\/api\/sources\/site-\d+\/rules$/), body: { answer: 'forbidden' } }]))
  })

  // Broken sites back (docs/PLAN_0.10.md, section 4).
  test('a robots.txt that is a web page is answered with Yes or No, after a look at the rules', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    const title = await screen.findByRole('heading', { name: /^No robots\.txt \(\d+\)$/ })
    const part = within(title.closest('section')!)
    expect(part.getAllByText(/has no robots\.txt: its address shows a page of the shop\. Read its rules first\. Read it without a robots\.txt\?$/).length).toBeGreaterThan(0)
    expect(part.getAllByRole('link', { name: /^Open its rules/ }).length).toBeGreaterThan(0)
    expect(part.getAllByRole('link', { name: /^Open the shop/ }).length).toBeGreaterThan(0)
    await user.click(part.getAllByRole('button', { name: 'Yes, read it' })[0])
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: expect.stringMatching(/^\/api\/sources\/site-\d+\/no-robots$/), body: { yes: true } }]))
    expect(await screen.findByText(/ is read without a robots\.txt\.$/)).toBeTruthy()
    await user.click(part.getAllByRole('button', { name: 'No' })[0])
    await waitFor(() => expect(changes.at(-1)?.body).toEqual({ yes: false }))
  })

  test('a list sent to another site is left out with one click', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    const title = await screen.findByRole('heading', { name: 'Lists sent to another site (1)' })
    const part = within(title.closest('section')!)
    expect(part.getByText('Its list sachuqrebi sends us to gifts.example. Leave it out, or read it again?')).toBeTruthy()
    await user.click(part.getByRole('button', { name: 'Leave it out' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: '/api/sources/mtkvari/lists/sachuqrebi/leave-out', body: {} }]))
    expect(await screen.findByText('sachuqrebi of mtkvari.example is left out. Its prices keep their history.')).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('heading', { name: /^Lists sent to another site/ })).toBeNull())
  })

  test('a list sent to another site can be read again, for a site that was away only for a while', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites')
    const title = await screen.findByRole('heading', { name: 'Lists sent to another site (1)' })
    await user.click(within(title.closest('section')!).getByRole('button', { name: 'Read it again' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: '/api/sources/mtkvari/lists/sachuqrebi/read-again', body: {} }]))
    expect(await screen.findByText('sachuqrebi of mtkvari.example is asked again in its next round.')).toBeTruthy()
  })

  test('changed pages promise a day only for prices that exist and that nothing else keeps fresh', async () => {
    const user = userEvent.setup()
    const run: CollectionRunDto = {
      id: 1, kind: 'shop', sourceCode: 'modis', focusTargetId: null, focusTargetName: null, categoryCode: null, startedAt: '2026-12-06T08:00:00Z', finishedAt: '2026-12-06T08:05:00Z',
      status: 'ok', stopReason: null, firstPage: 1, lastPage: 1, pagesFetched: 1, totalPages: null, itemsSeen: 24, newCount: 0, changedCount: 0, removedCount: 0, complete: true, error: null,
    }
    const look = async (change: Partial<SourceDto>) => {
      const { unmount } = renderApp('/settings/sites?site=modis', 'full', (url, answer) => {
        if (url.startsWith('/api/sources') && Array.isArray(answer)) Object.assign((answer as SourceDto[]).find((x) => x.code === 'modis') ?? {}, change)
      })
      await user.click(await screen.findByRole('button', { name: 'modis.example' }))
      const line = (await screen.findByText(/^Its pages changed on \d+ \w+\./)).textContent
      unmount()
      return line?.replace(/^Its pages changed on \d+ \w+\. /, '')
    }
    expect(await look({ shopItemCount: 0, goods: 0, lastSeenOn: null })).toBe('No prices from this site yet.')
    expect(await look({ lastRun: run })).toBe('Its other lists are still read.')
    expect(await look({ lastSeenOn: '2026-11-01' })).toBe('Its prices were current until 8 November and are grey now.')
  })

  test('a site says where its list moved, and how long the prices of changed pages count', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites?site=mtkvari')
    await user.click(await screen.findByRole('button', { name: 'mtkvari.example' }))
    expect(await screen.findByText(/^Moved on \d+ \w{3}: \/ka\/mobiluri-telefonebi-c855\. Read there since\.$/)).toBeTruthy()
    expect(screen.getByText(/^Its list sachuqrebi sends us to gifts\.example since \d+ \w{3}\. It is not read until you decide\.$/)).toBeTruthy()

    renderApp('/settings/sites?site=modis')
    await user.click(await screen.findByRole('button', { name: 'modis.example' }))
    expect(await screen.findByText(/^Its pages changed on \d+ \w+\. Its prices stay current until \d+ \w+, then turn grey\.$/)).toBeTruthy()
  })

  test('a shop is added only after the customer answered about its rules', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings/sites/add')
    await user.type(await screen.findByLabelText('Address of the shop'), 'https://new-shop.example')
    await user.click(screen.getByRole('button', { name: 'Look at it' }))
    expect(await screen.findByText(/^You may not use any robot/)).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Save and read it' })).toBeNull()
    await user.click(screen.getByRole('button', { name: 'They allow it' }))
    expect(await screen.findByText('A Shopify shop with about 1,240 goods')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Save and read it' }))
    await waitFor(() => expect(changes.map((x) => x.url)).toEqual(['/api/sources/looks', '/api/sources/looks/new-shop-example/rules', '/api/sources/looks/new-shop-example/save']))
  })

  test('a shop that refused is not asked again', async () => {
    const user = userEvent.setup()
    renderApp('/settings/sites/add')
    await user.type(await screen.findByLabelText('Address of the shop'), 'https://refuse.example')
    await user.click(screen.getByRole('button', { name: 'Look at it' }))
    expect(await screen.findByText('refuse.example refused')).toBeTruthy()
    expect(screen.getByText(/^We do not ask it again/)).toBeTruthy()
  })

  test('a category without a kind is sorted once for all its goods', async () => {
    const user = userEvent.setup()
    const { changes, unmount } = renderApp('/settings/sites/unsorted')
    const row = within((await screen.findByText('Garden — misc.')).closest('li')!)
    expect(row.getByText('12 goods, now in Other goods')).toBeTruthy()
    await user.type(row.getByLabelText('Their kind'), 'Milk{Enter}')
    await waitFor(() => expect(changes).toEqual([{ method: 'PUT', url: '/api/shops/unsorted/ostati', body: { siteKind: 'Garden — misc.', kind: 'milk' } }]))
    expect(await screen.findByText('12 goods moved.')).toBeTruthy()
    unmount()
    renderApp('/settings/sites/unsorted', 'empty')
    expect(await screen.findByText('Everything has a kind')).toBeTruthy()
  })

  // The product before its accessories (docs/PLAN_0.10.md, section 6.3).
  test('title and site disagree: one click says who was right, and the line goes', async () => {
    const user = userEvent.setup()
    const { changes, unmount } = renderApp('/settings/sites/unsorted?tab=disagree')
    expect(await screen.findByText('4 products to check')).toBeTruthy()
    expect((screen.getByRole('radio', { name: 'Title and site disagree' }) as HTMLInputElement).checked).toBe(true)
    const hub = within((await screen.findByText('Qari USB-C hub 6 in 1, HDMI, docking station')).closest('li')!)
    expect(hub.getByText('Teqnopolisi files it under ლეპტოპები, which is Laptops')).toBeTruthy()
    expect(hub.getByText('Now in Laptop accessories')).toBeTruthy()

    const strap = within(screen.getByText('Silicone strap for Saati Fit 3').closest('li')!)
    expect(strap.getByText('Now in Electronics')).toBeTruthy()
    await user.click(strap.getByRole('button', { name: 'The site was right' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'PUT', url: '/api/shops/products/9104/kind', body: { kind: 'phones' } }]))
    expect(await screen.findByText('Moved to Mobile phones.')).toBeTruthy()
    expect(await screen.findByText('3 products to check')).toBeTruthy()
    expect(screen.queryByText('Silicone strap for Saati Fit 3')).toBeNull()

    await user.click(hub.getByRole('button', { name: 'Right' }))
    await waitFor(() => expect(changes.at(-1)).toEqual({ method: 'PUT', url: '/api/shops/products/9101/kind', body: { kind: 'laptop-accessories' } }))
    expect(await screen.findByText('It stays in Laptop accessories.')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Undo' }))
    await waitFor(() => expect(changes.at(-1)).toEqual({ method: 'PUT', url: '/api/shops/products/9101/kind', body: { kind: null } }))
    expect(await screen.findByText('3 products to check')).toBeTruthy()

    await user.click(screen.getByRole('radio', { name: 'Categories' }))
    expect(await screen.findByText('Garden — misc.')).toBeTruthy()
    unmount()
    renderApp('/settings/sites/unsorted?tab=disagree', 'empty')
    expect(await screen.findByText('Nothing to check')).toBeTruthy()
  })

  // The same product in several shops (docs/PLAN_0.10.md, sections 9.2 and 9.3).
  test('same product: a pair shows both shops, and Same, Not the same and Skip each end it', async () => {
    const user = userEvent.setup()
    const { changes, unmount } = renderApp('/settings/sites/unsorted?tab=same')
    expect(await screen.findByText('3 pairs to check')).toBeTruthy()
    expect((screen.getByRole('radio', { name: 'Same product?' }) as HTMLInputElement).checked).toBe(true)
    const phone = within(screen.getByText(/^Same model by the titles: Qari X12, 128 GB\. Same product\?/).closest('li')!)
    expect(phone.getByRole('link', { name: 'Qari X12 128 GB Midnight Dual SIM' })).toBeTruthy()
    expect(phone.getByText('and 2 more shops')).toBeTruthy()
    const barcode = within(screen.getByText(/^Same barcode, other size in the title/).closest('li')!)
    expect(barcode.getByText('Size 200 ml')).toBeTruthy()
    expect(barcode.getByText('Size 200 g')).toBeTruthy()
    expect(barcode.getByText('3.50 ₾')).toBeTruthy() // a shop price keeps its tetri, as on the other pages

    await user.click(phone.getByRole('button', { name: 'Same' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'POST', url: '/api/shops/same/join', body: { a: expect.any(Number), b: expect.any(Number) } }]))
    expect(await screen.findByText('Joined. It cannot be taken apart again.')).toBeTruthy()
    expect(await screen.findByText('2 pairs to check')).toBeTruthy()

    const game = within(screen.getByText(/^Same model by the titles: Tamashi One, 1 TB. /).closest('li')!)
    await user.click(game.getByRole('button', { name: 'Not the same' }))
    await waitFor(() => expect(changes.at(-1)?.url).toBe('/api/shops/same/not'))
    expect(await screen.findByText('This pair is not asked again.')).toBeTruthy()
    await user.click(within(screen.getByText(/^Same barcode/).closest('li')!).getByRole('button', { name: 'Skip' }))
    await waitFor(() => expect(changes.at(-1)?.url).toBe('/api/shops/same/skip'))
    expect(await screen.findByText('Nothing to check')).toBeTruthy()
    unmount()
    renderApp('/settings/sites/unsorted?tab=same', 'empty')
    expect(await screen.findByText('When two shops seem to sell the same new product, the pair stands here.')).toBeTruthy()
  })

  test('same product: answering the only pair of the last page goes back to the pairs that wait', async () => {
    const user = userEvent.setup()
    // Two pairs a page, so that the third stands alone on page 2. Page 1 of the mock holds all open pairs; the answered one is the last of them.
    let open: SameCandidateDto[] = []
    renderApp('/settings/sites/unsorted?tab=same', 'full', (url, answer) => {
      if (!url.startsWith('/api/shops/same?')) return
      const list = answer as SameCandidatesDto
      if (list.page === 1) open = list.lines
      list.pageSize = 2
      list.lines = open.slice((list.page - 1) * 2, Math.min(list.page * 2, list.total))
    })
    expect(await screen.findByText('3 pairs to check')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Next' }))
    await user.click(await screen.findByRole('button', { name: 'Skip' }))
    expect(await screen.findByText('2 pairs to check')).toBeTruthy()
    expect(await screen.findByText(/^Same model by the titles: Qari X12/)).toBeTruthy()
    expect(screen.getByText(/^Same model by the titles: Tamashi One/)).toBeTruthy()
  })

  test('a product joined by titles shows each shop title and says that the careful budget leaves it out', async () => {
    const id = await find('Dila Barista')()
    renderApp(`/shops/products/${id}`)
    expect(await screen.findByText('Its title there: Coffee machine Dila Barista 20 bar')).toBeTruthy()
    expect(screen.getByText(/the Careful budget does not count them\.$/)).toBeTruthy()
  })
})

describe('niches', () => {
  const DOUBTS: NicheDoubt[] = ['buyerCanToo', 'sameEverywhere', 'smallDifference', 'bestBefore', 'large', 'newerComes', 'oftenCopied', 'warranty', 'permit', 'fewGoods', 'oneSeller']

  test.each(Object.keys(SIGN) as NicheSign['code'][])('the sign %s has its sentence and its name', (code) => {
    expect(en[SIGN[code]]).toBeTruthy()
    expect(en[`niche.name.${code}` as Key]).toBeTruthy()
  })

  test.each(DOUBTS)('the doubt %s has its sentence', (doubt) => {
    expect(en[`niche.doubt.${doubt}` as Key]).toBeTruthy()
  })

  test('a sign counts as the server counts it', () => {
    const shops: NicheSign = { code: 'otherShops', met: true, metCareful: false, count: 3, of: 4, amount: 38, percent: null, days: null, from: null, sources: [], goods: [] }
    expect(isFor(shops, { risk: 'careful', days: 60 })).toBe(false)
    expect(isFor(shops, { risk: 'normal', days: 60 })).toBe(true)
    expect(isFor({ ...shops, met: false, metCareful: true }, { risk: 'normal', days: 60 })).toBe(false)
    const season: NicheSign = { ...shops, code: 'season', metCareful: true, days: 40 }
    expect(isFor(season, { risk: 'careful', days: 60 })).toBe(true)
    expect(isFor(season, { risk: 'careful', days: 30 })).toBe(false)
  })

  test('the goods of a niche of new things are only new ones', () => {
    const niche = { kindCode: 'phones', brand: 'Qari', condition: 'new', facts: { memory: '256' } } as unknown as NicheDto
    expect(new URLSearchParams(nicheFindPath(niche).split('?')[1]).get('condition')).toBe('new')
    expect(new URLSearchParams(nicheFindPath({ ...niche, condition: 'used' }).split('?')[1]).get('condition')).toBe('used')
  })

  test('both groups, each sign with its numbers, and never a promise', async () => {
    renderApp('/resell/niches')
    expect(await screen.findByRole('heading', { name: 'You can begin (1)' })).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Worth watching (1)' })).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Too early to say (1)' })).toBeTruthy()
    expect(screen.getByText(/^Shops ask different prices: for 3 of the 4 goods/)).toBeTruthy()
    expect(screen.getByText('Kubi City 512 pieces')).toBeTruthy()
    expect(screen.getByText(/^Sold for less than 147/)).toBeTruthy()
    expect(screen.getByText(/We see prices and stock, not sales\./)).toBeTruthy()
    expect(document.body.textContent).not.toMatch(/\b(will sell|profit of|guaranteed|sells well)\b/i)
  })

  test('an old price of the same shop is in the past, and the buyer can buy it there too', async () => {
    renderApp('/resell/niches', 'full', (url, answer) => {
      if (url.startsWith('/api/resell/niches')) {
        const idea = (answer as NichesDto).begin[0].ideas[0]
        Object.assign(idea, { reason: 'ownHistory', referenceShop: idea.shop, reference: 200, price: 160, leftOver: 40, day: '2026-08-01', until: '2026-12-03' })
      }
    })
    expect(await screen.findByText(/^Kalaki Market asked 200.* from 1 August to 3 December\. It asks 160.* now, and a buyer can buy it there too\./)).toBeTruthy()
    expect(screen.queryByText(/Kalaki Market asks/)).toBeNull()
  })

  test('without "You can begin" it says what more money would show', async () => {
    renderApp('/resell/niches', 'full', (url, answer) => {
      if (url.startsWith('/api/resell/niches?') || url === '/api/resell/niches') Object.assign(answer as NichesDto, { begin: [], more: { withNormal: 0, withOpen: 0, money: 5000, withMoney: 2 } })
    })
    expect(await screen.findByText('Nothing to begin with today')).toBeTruthy()
    expect(screen.getByRole('button', { name: /^With 5,000.*: 2 more$/ })).toBeTruthy()
  })

  test('50 ₾ is the smallest money to choose', async () => {
    renderApp('/resell/niches')
    const money = await screen.findByLabelText<HTMLSelectElement>('Money to begin with')
    expect(money.options[0].value).toBe('50')
  })

  test('a choice is saved, and the list is asked again', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/niches')
    await screen.findByRole('heading', { name: 'You can begin (1)' })
    await user.click(screen.getAllByRole('radio', { name: 'Open' })[0])
    await waitFor(() => expect(changes).toEqual([{ method: 'PUT', url: '/api/resell/niches/choices', body: expect.objectContaining({ risk: 'open' }) }]))
  })

  test('hidden for good, but Undo and "Hidden" bring it back', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/resell/niches')
    const card = within((await screen.findByRole('link', { name: 'Construction sets, Kubi' })).closest('article')!)
    await user.click(card.getByRole('button', { name: 'Hide' }))
    expect(await screen.findByText('Hidden for good.')).toBeTruthy()
    await waitFor(() => expect(screen.getByText(/^Hidden: 1\./)).toBeTruthy())
    await user.click(within(screen.getByText(/^Hidden: 1./)).getByRole('button', { name: 'Show' }))
    expect(await screen.findByRole('heading', { name: 'Hidden (1)' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Show it again' }))
    await waitFor(() => expect(changes.map((x) => x.url)).toEqual(['/api/resell/niches/construction-sets%7Cnew%7CKubi/hide', '/api/resell/niches/construction-sets%7Cnew%7CKubi/show']))
  })

  test('one niche has its signs, its goods and the sellers we do not read', async () => {
    renderApp(`/resell/niches/${encodeURIComponent('construction-sets|new|Kubi')}`)
    expect(await screen.findByRole('heading', { level: 1, name: 'Construction sets, Kubi' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'See its 4 goods' }).getAttribute('href')).toBe('/shops/find?kind=construction-sets&brand=Kubi&condition=new')
    expect(screen.getByRole('heading', { name: 'Signs' })).toBeTruthy()
    const link = screen.getAllByRole('link', { name: /^mega-bazari\.example/ })[0]
    expect(link.getAttribute('rel')).toContain('noreferrer')
  })

  test('with no prices yet it is an answer, not an error', async () => {
    renderApp('/resell/niches', 'empty')
    expect(await screen.findByText('Nothing to begin with today')).toBeTruthy()
    expect(screen.getByText(/^Price history began/)).toBeTruthy()
  })
})

describe('the page of one thing', () => {

  test('an opened one says so, with its facts, its "from" price and its pieces', async () => {
    const id = await find('Ostati', 'opened')()
    renderApp(`/shops/products/${id}`)
    expect(await screen.findByText('Opened box or shown in the shop. Never compared with new ones.')).toBeTruthy()
    expect(screen.getAllByText('The cheapest of its variants. Others cost more.')).toHaveLength(1)
    expect(screen.getAllByText('3 pieces in stock, says the shop').length).toBeGreaterThan(0)
    expect(screen.getByText('18 V')).toBeTruthy()
  })

  test('a condition that the shop does not say is named too', async () => {
    const id = await find('Mze 64GB', 'notSaid')()
    renderApp(`/shops/products/${id}`)
    expect(await screen.findByText('The shop says new or used on its page only. Never compared.')).toBeTruthy()
  })

  test('sizes that may not be there are not called "in stock"', async () => {
    const id = await find('Fexi Trek')()
    renderApp(`/shops/products/${id}`)
    expect(await screen.findByText('In its list: 40, 41, 42, 43. Whether they are there is not said.')).toBeTruthy()
    expect(screen.queryByText(/^In stock: /)).toBeNull()
  })

  test('"Perhaps the same" is answered by the customer', async () => {
    const user = userEvent.setup()
    const id = await find('ტელევიზორი 55')()
    const { changes } = renderApp(`/shops/products/${id}`)
    expect(await screen.findByRole('heading', { name: 'Perhaps the same' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Not the same' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'PUT', url: expect.stringMatching(new RegExp(`^/api/shops/products/${id}/same/\\d+$`)), body: { same: false } }]))
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Perhaps the same' })).toBeNull())
  })

  test('a wrong kind is corrected by the customer', async () => {
    const user = userEvent.setup()
    const id = await find('Ostati', 'opened')()
    const { changes } = renderApp(`/shops/products/${id}`, 'full', (url, answer) => {
      if (url === `/api/shops/products/${id}`) (answer as ShopProductDto).kindChosen = false
    })
    await user.click(await screen.findByText(/^Not Drills and screwdrivers\?/))
    await user.type(screen.getByLabelText('Kind'), 'Guitars{Enter}')
    await waitFor(() => expect(changes).toEqual([{ method: 'PUT', url: `/api/shops/products/${id}/kind`, body: { kind: 'guitars' } }]))
  })
})
