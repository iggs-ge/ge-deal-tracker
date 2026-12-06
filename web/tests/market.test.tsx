import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, test } from 'vitest'
import shopSites from '../../src/GeDeals.Core/Shops/shop-sites.json' with { type: 'json' }
import type { FindCoverageDto, FindsDto, NicheDoubt, NicheDto, NicheSign, NichesDto, ShopProductDto, SourcesUpdateDto } from '../src/api/types'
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
    expect(await screen.findByText('Nothing found here')).toBeTruthy()
    expect(await screen.findByText('Who sells such things')).toBeTruthy()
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
    await waitFor(() => expect(screen.getByRole('region', { name: 'Pets' })).toBeTruthy())
    expect(screen.queryByRole('region', { name: 'Toys, children' })).toBeNull()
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

  test('the summary counts as the filter of states does', async () => {
    renderApp('/settings/sites')
    const summary = (await screen.findByText(/ need you · /)).textContent!
    const options = [...(await screen.findByLabelText<HTMLSelectElement>('State')).options].map((x) => x.textContent!)
    const of = (label: string) => options.find((x) => x.startsWith(label))!.match(/\((\d+)\)$/)![1]
    expect(summary).toContain(`${of('Needs you')} need you · ${of('Stopped')} stopped · `)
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
