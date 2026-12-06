import { createHash } from 'node:crypto'
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, test, vi } from 'vitest'
import { EXTENSION_ID } from '../src/pages/SavePage'

// The extension of "Save this page". page.js and popup.js are run as they are. Everything below that looks like a card is made up: nobody has
// seen the visible cards of these sites except the ones of autopapa.ge (docs/TECHNICAL.md, section 4.15).

const root = resolve(import.meta.dirname, '../..')
const read = (path: string) => readFileSync(resolve(root, path), 'utf8')
const fixture = (name: string) => read(`tests/GeDeals.Collectors.Tests/Fixtures/${name}`)
const manifest = JSON.parse(read('extension/manifest.json')) as Record<string, unknown> & { key: string }

interface Amount {
  amount: number | null
  currency: string
  per: string | null
}
interface Item {
  id: string
  shown: Amount[]
  data: Record<string, unknown> | null
  facts: Record<string, unknown> | null
}
interface Page {
  url: string
  /** Minutes. */
  age?: number
  items: Item[]
  links: string[]
}

// The test browser has no layout: what is not hidden by a style of its own is visible.
const isHidden = (element: Element) => element.closest('[hidden], [style*="display:none"]') !== null
Element.prototype.getBoundingClientRect = function size() {
  return { width: isHidden(this) ? 0 : 100, height: isHidden(this) ? 0 : 20 } as DOMRect
}
Element.prototype.checkVisibility = function visible() {
  return !isHidden(this)
}

function readPage(url: string, html: string, file = 'page.js'): Page {
  ;(window as unknown as { happyDOM: { setURL(url: string): void } }).happyDOM.setURL(url)
  const parsed = new DOMParser().parseFromString(html, 'text/html')
  document.head.innerHTML = parsed.head.innerHTML
  document.body.innerHTML = parsed.body.innerHTML
  // As Chrome does it: the value of the script is the answer, and it must survive a copy.
  // oxlint-disable-next-line no-eval
  return JSON.parse(JSON.stringify((0, eval)(read(`extension/${file}`)))) as Page
}

/** A made-up card with everything a card must not give away: a name, a phone, a description. */
const card = (href: string, title: string, ...lines: string[]) => `
  <div class="card"><a href="${href}"><img alt=""></a><a href="${href}"><h3>${title}</h3></a>
    ${lines.map((line) => `<p>${line}</p>`).join('')}<p>FAKE_NAME</p><p>599001122</p><p>FAKE_TEXT call 599 00 11 22</p><a href="/users/FAKE_USER">FAKE_NAME</a></div>`

const withCards = (html: string, ...cards: string[]) => html.replace('</body>', `<main>${cards.join('')}</main></body>`)
const nextData = (data: unknown) => `<html><body><script id="__NEXT_DATA__" type="application/json">${JSON.stringify({ props: { pageProps: data } }).replaceAll('<', '\\u003c')}</script></body></html>`
const push = (value: unknown) => `<script>self.__next_f.push(${JSON.stringify(value).replaceAll('<', '\\u003c')})</script>`
/** As Next.js streams it, cut in the middle of a line. */
function streamed(data: unknown) {
  const text = `1:"$Sreact.fragment"\n2:I[1,[],"x"]\n5:T4,abcd6:${JSON.stringify(['$', 'div', null, { answer: data }])}\n7:["$","p",null,{}]\n`.replace('abcd6:', 'abcd\n6:')
  const half = Math.floor(text.length / 2)
  return `<html><body><script>(self.__next_f=self.__next_f||[]).push([0])</script>${push([1, text.slice(0, half)])}${push([1, text.slice(half)])}</body></html>`
}

const SITES: Record<string, () => Page> = {
  ssge: () =>
    readPage(
      'https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba?cityIdList=95&order=1#top',
      withCards(
        fixture('ssge-list.html'),
        card('/ka/udzravi-qoneba/iyideba-4-otaxiani-bina-navtlughshi-930001', 'იყიდება 4 ოთახიანი ბინა ნავთლუღში', '95 000 $', '1 030 $ / მ²', '92 მ²'),
        card('/ka/udzravi-qoneba/changed-930002', 'Another price than in the data', '1 $'),
        card('/ka/udzravi-qoneba/not-in-the-data-930099', 'After a click on "next page"', '70 000 $'),
      ),
    ),
  myhome: () =>
    readPage(
      'https://www.myhome.ge/udzravi-qoneba/?deal_types=1',
      withCards(
        fixture('myhome-list.html'),
        card('/udzravi-qoneba/qiravdeba-940001/', 'A rental', '100 ₾ / დღე'),
        card('https://www.myhome.ge/udzravi-qoneba/iyideba-940002/', 'For sale', ...myhomePrice()),
      ),
    ),
  autopapa: () => readPage('https://autopapa.ge/ge/usd/search?order=date_desc&page=2', fixture('autopapa-list.html')),
  mymarket: () =>
    readPage(
      'https://www.mymarket.ge/ka/search/69/mobiluri-telefonebi/',
      withCards(
        nextData({ dehydratedState: { queries: [{ state: { data: JSON.parse(fixture('mymarket-list.json')) } }] } }),
        card('/product/910001/Apple-iPhone', 'Apple iPhone 18 Pro Max 256/512', '3,999 ₾', '4,300 ₾', 'თვეში 125.2 ₾'),
        card('/product/910002/', 'MOTOROLA', '550', '₾'),
      ),
    ),
  myparts: () =>
    readPage(
      'https://myparts.ge/ka/search/nawilebi/manqana',
      withCards(streamed(JSON.parse(fixture('myparts-list.json'))), card('/ka/pr/920001/', 'TOYOTA Prius', '150 ₾'), card('/ka/pr/920002/', 'BMW X6', '1 800 $')),
    ),
  myauto: () =>
    readPage(
      'https://www.myauto.ge/ka/s/iyideba-manqanebi',
      withCards(
        '<html><body></body></html>',
        card('/ka/pr/950001/', 'Toyota Prius', '2016 წ.', '150 000 კმ', '1.8 ლ, ჰიბრიდი', 'ავტომატიკა', 'განბაჟებული', 'მარცხენა საჭე', '31,500 ₾'),
        card('/ka/pr/950002/', 'Toyota Prius 2016', '$ 12 000'),
        card('/ka/pr/950003/', 'Toyota Prius 2016', '31 500 ₾', '12 000 $'),
        card('/ka/pr/950004/', 'Toyota Prius Plus 2016', '31 500 ₾'),
        card('/ka/pr/950005/', 'Toyota Prius 2016', 'ფასი შეთანხმებით'),
        card('/ka/pr/950006/', 'Toyota Prius 2016', '38.000 $'),
        card('/ka/pr/950007/', 'Toyota Prius 2016', '80 ₾ / დღე'),
      ),
    ),
}

function myhomePrice() {
  const data = JSON.parse(/<script id="__NEXT_DATA__"[^>]*>(.*?)<\/script>/s.exec(fixture('myhome-list.html'))![1])
  const list = data.props.pageProps.dehydratedState.queries.find((q: { queryKey: string[] }) => q.queryKey[1] === 'list').state.data.data.data
  const flat = list.find((x: { id: number }) => x.id === 940002)
  const currency = flat.statement_currency_id ?? flat.currency_id
  return [`${flat.price[currency].price_total} ${['', '₾', '$', '€'][currency]}`]
}

describe('what is sent to the app', () => {
  // The .NET tests send the same files, so both sides are tested with the same content.
  test.each(Object.keys(SITES))('%s: exactly the recorded body', (site) => {
    const page = SITES[site]()
    const file = resolve(root, `tests/Shared/PageImport/${site}.json`)
    const text = `${JSON.stringify({ url: page.url, store: false, pricePage: null, items: page.items }, null, 1)}\n`
    if (!existsSync(file)) writeFileSync(file, text) // after a wanted change: delete the file, run, and read the difference
    expect(text).toBe(readFileSync(file, 'utf8').replaceAll('\r\n', '\n'))
  })

  test.each(Object.keys(SITES))('%s: nothing personal', (site) => {
    const text = JSON.stringify({ ...SITES[site](), age: 0 }) // the digits of the time are random, and it is not sent
    for (const secret of ['FAKE', '599', '987654321', '+995', '500 00 00', 'http://', 'photo', 'image', 'descr', 'street', '"user_id"', 'client']) expect(text).not.toContain(secret)
  })

  test('data without a visible card is not sent, a card without data is sent without data', () => {
    const { items, url } = SITES.ssge()
    expect(items.map((x) => [x.id, x.data !== null])).toEqual([['930001', true], ['930002', true], ['930099', false]])
    expect(items[0].shown).toEqual([{ amount: 95000, currency: 'USD', per: null }, { amount: 1030, currency: 'USD', per: 'm2' }])
    expect(url).not.toContain('#')
  })

  test('a phone number in a title or a link is removed before it is sent', () => {
    const page = readPage(
      'https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba',
      withCards(
        nextData({ list: [{ applicationId: 930001, title: 'ბინა 599 00 11 22', price: { priceUsd: 1 }, detailUrl: 'bina-599001122-930001', address: { cityTitle: 'x'.repeat(400) } }] }),
        card('/ka/udzravi-qoneba/bina-930001', 'x', '1 $'),
      ),
    )
    expect(page.items[0].data).toMatchObject({ title: 'ბინა [...]', detailUrl: null, address: { cityTitle: 'x'.repeat(300) } })
  })
})

const myauto = (html: string) => readPage('https://www.myauto.ge/ka/s/', `<html><body><main>${html}</main></body></html>`)

describe('which cards count', () => {
  test('a hidden card, a link to another site and a second card of the same listing do not count', () => {
    const { items } = myauto(
      `<div hidden>${card('/ka/pr/1/', 'Hidden', '1 $')}</div>${card('https://evil.example/ka/pr/2/', 'Foreign', '2 $')}${card('https://notmyauto.ge/ka/pr/6/', 'Foreign', '2 $')}${card('/ka/pr/3/', 'One', '3 $')}${card('/ka/pr/3/', 'Two', '4 $')}${card('/ka/pr/5/', 'x', '5 $')}`,
    )
    expect(items.map((x) => [x.id, x.shown[0].amount])).toEqual([['3', 3], ['5', 5]])
  })

  test('a link around the whole list is no card', () => {
    const list = document.createElement('a')
    list.href = '/ka/pr/9/'
    list.innerHTML = `${card('/ka/pr/1/', 'One', '1 $')}${card('/ka/pr/2/', 'Two', '2 $')}`
    document.body.replaceChildren(list)
    ;(window as unknown as { happyDOM: { setURL(url: string): void } }).happyDOM.setURL('https://www.myauto.ge/ka/s/')
    // oxlint-disable-next-line no-eval
    const { items } = (0, eval)(read('extension/page.js')) as Page
    expect(items.map((x) => [x.id, x.shown.length])).toEqual([['1', 1], ['2', 1]])
  })

  test('a page without listings shows only how its links look, without names', () => {
    const { items, links } = myauto('<a href="/ka/user/giorgi-beridze">x</a><a href="/ka/car/123/x">x</a><a href="/ka/car/456/x">x</a><a href="https://evil.example/a">x</a>')
    expect(items).toEqual([])
    expect(links).toEqual(['/ka/car/# (2)', '/ka/user/* (1)'])
  })

  test('another site is not read at all', () => {
    expect(readPage('https://myauto.ge.evil.example/ka/', card('/ka/pr/1/', 'x', '1 $'))).toEqual({ url: '', items: [], links: [] })
  })
})

const shown = (...lines: string[]) =>
  readPage('https://www.myauto.ge/ka/s/', `<html><body><main>${['1', '2'].map((id) => `<div><a href="/ka/pr/${id}/">x</a>${lines.map((l) => `<p>${l}</p>`).join('')}</div>`).join('')}</main></body></html>`).items[0].shown.map(
    (a) => `${a.amount} ${a.currency}${a.per ? ` ${a.per}` : ''}`,
  )

describe('amounts', () => {
  test.each([
    // thousands behind the number
    [['$12k'], ['null USD']],
    [['$12.5k'], ['null USD']],
    [['$12.5 K'], ['null USD']],
    [['$ 12 ათასი'], ['null USD']],
    [['$ 1.2 მლნ'], ['null USD']],
    [['$ 12', 'ათასი'], ['null USD']],
    [['12 ათასი $'], []],
    // "from" and "up to"
    [['9 000 ₾-დან'], ['null GEL']],
    [['9 000 ლარიდან'], ['null GEL']],
    [['9 000 $ - მდე'], ['null USD']],
    [['from $300'], ['null USD']],
    // one sign for two prices
    [['$ 20 000', '18 000'], ['null USD']],
    [['20 000', '$ 18 000'], ['null USD']],
    [['$', '20 000', '18 000'], ['null USD']],
    [['9500', '9000 $'], ['null USD']],
    [['2016', '9000 $', '2017'], ['9000 USD']],
    // two numbers in one line
    [['2 380 000 $'], ['null USD']],
    [['<span>9500</span><span>9000 $</span>'], ['null USD']],
    [['12 500 $'], ['12500 USD']],
    [['380 000 $'], ['380000 USD']],
    [['2,380,000 $'], ['2380000 USD']],
    // a rate in other words
    [['თვიური 300 ₾'], ['300 GEL time']],
    [['თვიური გადასახადი: 300 ₾'], ['300 GEL time']],
    [['თვიური გადასახადი:', '300 ₾'], ['300 GEL time']],
    [['300 ₾-დან თვეში'], ['300 GEL time']],
    [['ყოველთვიურად 300 ₾'], ['300 GEL time']],
    [['300 ₾ ყოველთვიურად'], ['300 GEL time']],
    [['ყოველთვიურად:', '300 ₾'], ['300 GEL time']],
    [['300 ₾', 'ყოველთვიურად'], ['300 GEL time']],
    [['ყოველკვირეულად 80 ₾'], ['80 GEL time']],
    [['300 ₾ თვე'], ['300 GEL time']],
    [['80 ₾ დღე'], ['80 GEL time']],
    [['300 ₾ month'], ['300 GEL time']],
    [['300 ₾ კვირაში'], ['300 GEL time']],
    [['12 000 $', '2 კვირის წინ'], ['12000 USD']],
    [['12 000 $ დღეს'], ['null USD']],
    // one number and a switch for the currency
    [['12 500', '₾', '$'], ['null GEL']],
    [['12 500', '$', '₾'], ['null USD']],
    [['$', '₾', '12 500'], ['null GEL']],
    [['₾', '12 500', '$'], ['null GEL']],
    [['12 500 ₾', '$'], ['null GEL']],
    [['12 500 ₾', '₾ / $'], ['null GEL']],
    [['12 500', '₾', '|', '$'], ['null GEL']],
    [['$', 'ავტომატიკა', '12 500 ₾'], ['null GEL']],
    [['12 500 $/₾'], ['null USD']],
    [['12 500 ₾ $'], ['null GEL', 'null USD']],
    [['12 500', 'ლარი', 'დოლარი'], ['null GEL']],
    [['12 500 ₾', '₾'], ['12500 GEL']],
    // instalments
    [['350 ₾ x 48'], ['null GEL']],
    [['350 ₾', 'x 48'], ['null GEL']],
    [['48 x', '350 ₾'], ['null GEL']],
    [['350 ₾', '48 თვე'], ['null GEL']],
    // another amount than the price
    [['ფასი შეთანხმებით', 'განბაჟება 3 000 ₾'], ['null GEL']],
    [['ფასი შეთანხმებით', '3 000 ₾'], ['null GEL']],
    [['განბაჟება', '3 000 ₾'], ['null GEL']],
    [['განბაჟება:', '3 000', '₾'], ['null GEL']],
    [['3 000 ₾', 'განბაჟება'], ['null GEL']],
    [['ავანსი 500 $'], ['null USD']],
    [['შენატანი: 3 000 $'], ['null USD']],
    [['შენატანი 20%', '3 000 $'], ['null USD']],
    [['შენატანი', '20%', '3 000 $'], ['null USD']],
    [['გაიაფდა 500 $-ით'], ['null USD']],
    [['a word nobody thought of', '3 000 $'], ['null USD']],
    [['12 500 $', 'customs fee 3 000 ₾'], ['null USD', 'null GEL']],
    // the price
    [['ფასი: 12 500 $'], ['12500 USD']],
    [['ფასი', '12 500 $'], ['12500 USD']],
    [['Price:', '12 500 $ / 33 000 ₾'], ['12500 USD', '33000 GEL']],
    [['განბაჟებული', '12 500 $'], ['12500 USD']],
    [['12 500 $', 'განბაჟებული'], ['12500 USD']],
    [['ავტომატიკა · მარცხენა საჭე', '12 500 $'], ['12500 USD']],
    [['2 კვირის წინ', '12 500 $'], ['12500 USD']],
  ])('%j on a site where only the card says the price', (lines, expected) => {
    expect(shown(...lines)).toEqual(expected)
  })

  test('the card of ss.ge, with the lines seen on 2026-12-03', () => {
    const { items } = readPage(
      'https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba',
      withCards(nextData({ list: [{ applicationId: 930001, price: { priceGeo: 197000 } }] }), card('/ka/udzravi-qoneba/bina-930001', 'SV', 'ყველა ფოტო +(2)', '63 მ²', 'bed', '2', 'stairs', '12/12', '197,000 ₾', 'მ² - 3,127 ₾', 'a title')),
    )
    expect(items[0].shown).toEqual([{ amount: 197000, currency: 'GEL', per: null }, { amount: 3127, currency: 'GEL', per: 'm2' }])
  })

  test('where the data says the price, an amount is not refused for this, only a rate is seen better', () => {
    const { items } = readPage(
      'https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba',
      withCards(nextData({ list: [{ applicationId: 930001, price: { priceUsd: 1 } }] }), card('/ka/udzravi-qoneba/bina-930001', 'x', '2 380 000 $', 'თვიური 300 ₾', '2 500 $ ან 7 000 ₾ თვეში', 'ყოველთვიურად 400 ₾', '60 მ² 38 000 $', '1.8 ლ 12 000 $', 'a word', '41 000 $', '₾')),
    )
    expect(items[0].shown.map((a) => [a.amount, a.per])).toEqual([[2380000, null], [300, 'time'], [2500, null], [7000, 'time'], [400, 'time'], [38000, null], [12000, null], [41000, null]])
  })

  test.each([
    [['38 000 $'], ['38000 USD']],
    [['$38&nbsp;000'], ['38000 USD']],
    [['38&#8239;000 ₾'], ['38000 GEL']],
    [['38,000 GEL'], ['38000 GEL']],
    [['1,234.50 €'], ['1234.5 EUR']],
    [['38 000', '₾'], ['38000 GEL']],
    [['$', '38 000'], ['38000 USD']],
    [['2016', '38 000', '$', 'x'], ['38000 USD']],
    [['38 000 $ / 98 000 ₾'], ['38000 USD', '98000 GEL']],
    [['$38 000 ₾98 000'], ['38000 USD', '98000 GEL']],
    [['38 000 $ 98 000 ₾'], ['38000 USD', '98000 GEL']],
    [['38000 ლარი'], ['38000 GEL']],
    [['38 000 ლ'], ['38000 GEL']],
    [['1.8 ლ'], []],
    [['3 ლ'], []],
    [['1.8 ლ 12 000 $'], ['null USD']],
    [['38.000 $'], ['null USD']],
    [['38,00 $'], ['null USD']],
    [['5 $500'], ['null USD']],
    [['2016 38 000 $'], ['null USD']],
    [['1 000 - 2 000 $'], ['null USD']],
    [['-500 $'], ['null USD']],
    [['A4 500 $'], ['null USD']],
    [['500', '$', '600'], ['null USD']],
    [['38 000'], []],
    [['950 $/მ²'], ['950 USD m2']],
    [['950 $', '/ m²'], ['950 USD m2']],
    // The card of ss.ge, as seen on 2026-12-03.
    [['63 მ²', '12/12', '197,000 ₾', 'მ² - 3,127 ₾'], ['197000 GEL', '3127 GEL m2']],
    [['76,000 $', 'მ² - 1,206 $'], ['76000 USD', '1206 USD m2']],
    [['60 მ² 38 000 $'], ['null USD']],
    [['80 ₾ / დღე'], ['80 GEL time']],
    [['თვეში 250 ₾'], ['250 GEL time']],
    [['900 $', 'თვეში'], ['900 USD time']],
    [['12 000 $', '5 days ago'], ['12000 USD']],
    [['12 000 $', 'დღეს'], ['12000 USD']],
    [['900 $', 'ქირავდება'], ['900 USD time']],
  ])('%j', (lines, expected) => {
    expect(shown(...lines)).toEqual(expected)
  })
})

const facts = (title: string, ...lines: string[]) => readPage('https://www.myauto.ge/ka/s/', withCards('<html><body></body></html>', card('/ka/pr/1/', title, ...lines), card('/ka/pr/2/', 'x'))).items[0].facts

describe('facts of a card of myauto.ge', () => {
  test('whole lines that are such a value', () => {
    expect(facts('Toyota Prius', '2016 წელი', '150 000 კმ.', '1.8 ჰიბრიდი', 'ვარიატორი', 'განუბაჟებელი', 'მარჯვენა')).toEqual({
      title: 'Toyota Prius', year: 2016, mileage: 150000, engine: 1.8, fuel: 'hybrid', gearbox: 'variator', customsCleared: false, rightHandDrive: true,
    })
  })

  test('two values give none, and a value inside a sentence gives none', () => {
    expect(facts('Toyota Prius', 'ბენზინი', 'დიზელი', 'ყიდვის წელი 2016', 'გარბენი 150 000 კმ ნამდვილია', '4.8', 'constructor')).toEqual({
      title: 'Toyota Prius', year: null, mileage: null, engine: null, fuel: null, gearbox: null, customsCleared: null, rightHandDrive: null,
    })
  })

  test('a phone number in the title is removed', () => {
    expect(facts('Toyota 599 00 11 22')?.title).toBe('Toyota [...]')
  })
})

// ---- the window ----

const SAVED_AT = '2026-12-03T09:00:00.123456+00:00'
const NOT_COUNTED = { externalId: '1', counts: false, savedAt: null }
const LISTING = { id: null, externalId: '1', counts: NOT_COUNTED, name: '<b>Flats</b>', title: '<img src=x onerror=alert(1)>', price: 38000, currency: 'USD', state: 'new', oldPrice: null, oldCurrency: null }
const ANSWER = { sourceCode: 'ssge', stored: false, listings: [LISTING], skipped: { reload: 2 }, pricePage: null, pricePageDetected: false }

function openWindow(url: string, reply: (body: { store: boolean; pricePage: boolean | null }) => Response | Promise<Response>, page: Page | null = { url, age: 1, items: [{ id: '1', shown: [], data: null, facts: null }], links: [] }, product: unknown = {}) {
  const executeScript = vi.fn(async () => [{ result: page }])
  const sent: { url: string; body: { store: boolean; pricePage: boolean | null; items?: unknown } }[] = []
  vi.stubGlobal('chrome', { tabs: { query: async () => [{ id: 7, url }] }, scripting: { executeScript } })
  vi.stubGlobal('fetch', async (address: string, init?: RequestInit) => {
    if (address === 'shop-rules.json') return new Response(read('extension/shop-rules.json'))
    if (address === 'http://127.0.0.1:5080/api/shops') return answer({ kinds: KINDS, shops: [{ code: 'kalaki', name: 'Kalaki Market' }] })
    if (address === 'http://127.0.0.1:5080/api/shops/products/12') return answer(product)
    if (!init) return answer(address === 'http://127.0.0.1:5080/api/status' ? { extensionFolder: 'C:\\My apps\\ge-deal-tracker\\extension' } : {})
    const body = JSON.parse(init.body as string)
    sent.push({ url: address, body })
    return reply(body)
  })
  document.body.innerHTML = /<body>(.*)<\/body>/s.exec(read('extension/popup.html'))![1].replace(/<script.*<\/script>/, '')
  // oxlint-disable-next-line no-eval
  ;(0, eval)(`{${read('extension/popup.js')}}`)
  return { executeScript, sent }
}
const text = () => document.getElementById('main')!.textContent
const button = () => document.querySelector<HTMLButtonElement>('button.primary')!
const answer = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const PAGE = 'https://home.ss.ge/ka/udzravi-qoneba/l/bina/iyideba'
const counted = (savedAt: string) => ({ externalId: '1', counts: true, savedAt })
const flat = (id: string, floorNumber: number) => ({ id, shown: [], data: { title: 'იყიდება ბინა', totalArea: 61, floorNumber, totalAmountOfFloor: 9 }, facts: null })
const commands = () => [...document.querySelectorAll('#main code')].map((x) => x.textContent!)

describe('the window', () => {
  test('shows first, stores only after the answer and the click', async () => {
    const { executeScript, sent } = openWindow(PAGE, (body) => answer(body.store ? { ...ANSWER, stored: true, pricePage: body.pricePage, listings: [{ ...LISTING, id: 12 }] } : ANSWER))
    await vi.waitFor(() => expect(text()).toContain('Listings found: 1'))
    expect(executeScript).toHaveBeenCalledExactlyOnceWith({ target: { tabId: 7 }, files: ['page.js'] })
    expect(text()).toContain('$38,000')
    expect(text()).toContain('2: the page shows something different from what it loaded')
    expect(document.querySelector('#main img, #main b')).toBeNull() // names and titles are text
    expect(button().disabled).toBe(true)

    document.querySelectorAll<HTMLInputElement>('input[type=radio]')[1].click()
    expect(button().disabled).toBe(false)
    button().click()
    await vi.waitFor(() => expect(text()).toContain('Saved: 1'))
    expect(sent.map((s) => [s.url, s.body.store, s.body.pricePage])).toEqual([
      ['http://127.0.0.1:5080/api/page-imports', false, null],
      ['http://127.0.0.1:5080/api/page-imports', true, false],
    ])
    expect([...document.querySelectorAll('#main a')].map((a) => a.getAttribute('href'))).toEqual(['http://127.0.0.1:5080/', 'http://127.0.0.1:5080/listings/12'])
  })

  test('a page that the app sees as sorted by price is not asked about', async () => {
    const { sent } = openWindow(PAGE, (body) => answer({ ...ANSWER, stored: body.store, pricePage: true, pricePageDetected: true }))
    await vi.waitFor(() => expect(text()).toContain('We see that this page is sorted or filtered by price.'))
    expect(document.querySelector('input')).toBeNull()
    button().click()
    await vi.waitFor(() => expect(text()).toContain('Saved: 1'))
    expect(sent[1].body.pricePage).toBe(true)
  })

  test('a wrong "No" can be taken back, for exactly these listings', async () => {
    const saved = { externalId: '1', counts: true, savedAt: SAVED_AT }
    const { sent } = openWindow(PAGE, (body) =>
      answer('store' in body ? { ...ANSWER, stored: body.store, pricePage: body.pricePage, listings: [{ ...LISTING, id: body.store ? 12 : null, counts: body.store ? saved : NOT_COUNTED }] } : [NOT_COUNTED]),
    )
    await vi.waitFor(() => expect(text()).toContain('Listings found: 1'))
    document.querySelectorAll<HTMLInputElement>('input[type=radio]')[1].click()
    button().click()
    await vi.waitFor(() => expect(text()).toContain('I answered wrong: it was sorted or filtered by price'))
    document.querySelector<HTMLButtonElement>('#main button')!.click()
    await vi.waitFor(() => expect(text()).toContain('Corrected.'))
    expect(text()).toContain('They do not change the normal price')
    expect(document.querySelector('#main button')).toBeNull()
    expect(sent[2]).toEqual({ url: 'http://127.0.0.1:5080/api/page-imports/take-back', body: { url: PAGE, items: [{ id: '1', savedAt: SAVED_AT }] } })
  })

  test('after a take-back it says what an earlier save still counts, and that one can be corrected too', async () => {
    let takenBack = 0
    const { sent } = openWindow(PAGE, (body) =>
      answer('store' in body ? { ...ANSWER, stored: body.store, pricePage: body.pricePage, listings: [{ ...LISTING, counts: body.store ? counted(SAVED_AT) : NOT_COUNTED }] } : [takenBack++ === 0 ? counted('2026-12-02T09:00:00+00:00') : NOT_COUNTED]),
    )
    await vi.waitFor(() => expect(text()).toContain('Listings found: 1'))
    document.querySelectorAll<HTMLInputElement>('input[type=radio]')[1].click()
    button().click()
    await vi.waitFor(() => expect(text()).toContain('I answered wrong'))
    document.querySelector<HTMLButtonElement>('#main button')!.click()
    await vi.waitFor(() => expect(text()).toContain('From an earlier save, 1 still count for the normal price. Was that page sorted or filtered by price too?'))
    expect(text()).not.toContain('Corrected.')
    const [second, list] = [document.querySelector<HTMLButtonElement>('#main button')!, document.querySelector('.listings')!]
    expect(second.textContent).toBe('Yes, correct the earlier save too (1)')
    expect(second.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy() // not below a long list
    second.click()
    await vi.waitFor(() => expect(text()).toContain('Corrected. The app calculates again.'))
    expect(sent[3].body.items).toEqual([{ id: '1', savedAt: '2026-12-02T09:00:00+00:00' }])
    expect(document.querySelector('#main button')).toBeNull()
  })

  test('changed prices come first, and the left out ones are told apart', async () => {
    openWindow(
      PAGE,
      () => answer({ ...ANSWER, skipped: { noPrice: 3 }, listings: [{ ...LISTING, name: 'First' }, { ...LISTING, externalId: '2', name: 'Second', state: 'changed', oldPrice: 100, oldCurrency: 'EUR' }] }),
      { url: PAGE, age: 1, items: [flat('1', 1), flat('2', 2), flat('3', 3), flat('4', 3), flat('5', 4)], links: [] },
    )
    await vi.waitFor(() => expect(text()).toContain('was 100 EUR'))
    expect([...document.querySelectorAll('.listings span.title')].map((x) => x.textContent)).toEqual(['Second', 'First'])
    expect(text()).toContain('Titles on the site: იყიდება ბინა, 61 m², floor 3/9; იყიდება ბინა, 61 m², floor 4/9')
    expect(document.querySelector('footer button')!.textContent).toBe('Save (2)')
  })

  test('an app of another version is named as the reason, and the window does not stay on "Reading"', async () => {
    openWindow(PAGE, () => answer({ sourceCode: 'ssge', items: [] }))
    await vi.waitFor(() => expect(text()).toContain('The app and the extension do not fit together. Start the app again first.'))
    expect(text()).not.toContain('Reading')
  })

  test('after "Yes" it does not say that nothing counts when something counts from before, and an earlier "No" can be taken back', async () => {
    const counts = [{ externalId: '1', counts: true, savedAt: SAVED_AT }, { externalId: '2', counts: true, savedAt: null }, { externalId: '3', counts: false, savedAt: null }]
    const { sent } = openWindow(PAGE, (body) =>
      answer('store' in body ? { ...ANSWER, stored: body.store, pricePage: true, pricePageDetected: true, listings: counts.map((x) => ({ ...LISTING, externalId: x.externalId, counts: x })) } : [NOT_COUNTED]),
    )
    await vi.waitFor(() => expect(text()).toContain('Already counted for the normal price: 2.'))
    button().click()
    await vi.waitFor(() => expect(text()).toContain('Saved: 3'))
    expect(text()).toContain('Already counted for the normal price: 2.')
    expect(text()).not.toContain('They do not change the normal price')
    expect(text()).toContain('I answered wrong before: that page was sorted by price too (1)')
    document.querySelector<HTMLButtonElement>('#main button')!.click()
    await vi.waitFor(() => expect(text()).toContain('Already counted for the normal price: 1.'))
    expect(text()).toContain('Corrected.')
    expect(sent[2].body.items).toEqual([{ id: '1', savedAt: SAVED_AT }])
  })

  test.each([[31], [60 * 24 * 3], [undefined]])('a page that is %s minutes old sends nothing', async (age) => {
    const { sent } = openWindow(PAGE, () => answer(ANSWER), { url: PAGE, age, items: [{ id: '1', shown: [], data: null, facts: null }], links: [] })
    await vi.waitFor(() => expect(text()).toContain('This page is old'))
    expect(text()).toContain('Press F5')
    expect(sent).toEqual([])
  })

  test('the age is counted from the moment when the site sent the page', () => {
    const now = vi.spyOn(Date, 'now').mockReturnValue(performance.timeOrigin + 45 * 60_000)
    expect(SITES.ssge().age).toBeCloseTo(45)
    now.mockRestore()
  })

  test('says what the page shows in the other currency, and what is left out', async () => {
    openWindow(PAGE, () => answer({ ...ANSWER, listings: [{ ...LISTING, price: 19100, currency: 'GEL', state: 'unchanged' }] }), { url: PAGE, age: 1, items: ['Honda Fit', 'Toyota Prius Plus'].map((title, i) => ({ id: `${i + 1}`, shown: [{ amount: 7500, currency: 'USD', per: null }], data: null, facts: { title } })), links: [] })
    await vi.waitFor(() => expect(text()).toContain('$7,500<b>Flats</b>saved as 19,100 ₾Title on the site: <img src=x onerror=alert(1)>'))
    expect(text()).toContain('Titles on the site: Toyota Prius Plus')
  })

  test('says how to start the app, with the command of the README, and where when it was told once', async () => {
    localStorage.clear()
    openWindow(PAGE, () => Promise.reject(new TypeError('Failed to fetch')))
    await vi.waitFor(() => expect(commands()).toHaveLength(1))
    expect(read('README.md')).toContain(commands()[0])

    openWindow(PAGE, () => answer(ANSWER))
    await vi.waitFor(() => expect(localStorage.length).toBe(1))
    openWindow(PAGE, () => Promise.reject(new TypeError('Failed to fetch')))
    await vi.waitFor(() => expect(commands()).toHaveLength(2))
    expect(commands()[0]).toBe('cd "C:\\My apps\\ge-deal-tracker"')
    expect(read('README.md')).toContain(commands()[1])
  })

  test.each([
    ['http://example.com/', 'This page cannot be saved'],
    ['https://localhost/', 'This page cannot be saved'],
    ['https://192.168.1.1/', 'This page cannot be saved'],
    ['http://home.ss.ge/', 'This page cannot be saved'],
    ['chrome://extensions', 'This page cannot be saved'],
  ])('%s is not read', async (url, expected) => {
    const { executeScript, sent } = openWindow(url, () => answer(ANSWER))
    await vi.waitFor(() => expect(text()).toContain(expected))
    expect(executeScript).not.toHaveBeenCalled()
    expect(sent).toEqual([])
  })

  test.each(['https://notss.ge/', 'https://home.ss.ge.evil.example/'])('%s is no site of listings, only its name looks like one', async (url) => {
    const { executeScript } = openWindow(url, () => answer(ANSWER), null)
    await vi.waitFor(() => expect(text()).toContain('We found no product with a price on this page'))
    expect(executeScript).toHaveBeenCalledExactlyOnceWith({ target: { tabId: 7 }, files: ['shop-page.js'] })
  })

  test('a page that is not recognised sends nothing and shows how its links look', async () => {
    const { sent } = openWindow(PAGE, () => answer(ANSWER), { url: PAGE, age: 1, items: [], links: ['/ka/x/# (20)'] })
    await vi.waitFor(() => expect(text()).toContain('/ka/x/# (20)'))
    expect(sent).toEqual([])
  })

  test.each([
    [() => Promise.reject(new TypeError('Failed to fetch')), 'The app is not running'],
    [() => new Response(null, { status: 403 }), 'The app refused'],
    [() => new Response(null, { status: 413 }), 'too much data'],
    [() => answer({ code: 'noRate' }, 409), 'no exchange rate'],
    [() => answer({ errors: {} }, 400), 'Nothing was stored'],
    [() => answer({ ...ANSWER, listings: [] }), 'There is nothing to save'],
  ])('says what went wrong %#', async (reply, expected) => {
    openWindow(PAGE, reply)
    await vi.waitFor(() => expect(text()).toContain(expected))
    expect(document.querySelector('button.primary')).toBeNull()
  })

  test('a home is named in English, other things also by the title of the site', async () => {
    const data = { totalArea: 61, floorNumber: 3, totalAmountOfFloor: 9 }
    openWindow(
      PAGE,
      () => answer({ ...ANSWER, skipped: {}, listings: [{ ...LISTING, name: '2-room flat, 61 m², Vake', title: 'იყიდება 2 ოთახიანი ბინა' }, { ...LISTING, externalId: '2', name: 'Chairs', title: 'სკამი' }] }),
      { url: PAGE, age: 1, items: [{ id: '1', shown: [], data, facts: null }, { id: '2', shown: [], data: null, facts: null }], links: [] },
    )
    await vi.waitFor(() => expect(text()).toContain('Listings found: 2'))
    expect([...document.querySelectorAll('.listings li')].map((x) => [...x.children].map((y) => y.textContent))).toEqual([
      ['$38,000', 'floor 3/9', '2-room flat, 61 m², Vake'],
      ['$38,000', '', 'Chairs', 'Title on the site: სკამი'],
    ])
  })

  test('the window has no Georgian text of its own', () => {
    for (const file of ['popup.html', 'popup.js', 'popup.css', 'manifest.json']) expect(read(`extension/${file}`), file).not.toMatch(/[ა-ჿ]/)
  })
})

// ---- one product of a shop ----

const KINDS = [
  { code: 'food', name: 'Food', parent: null },
  { code: 'drinks', name: 'Drinks', parent: 'food' },
  { code: 'cola', name: 'Cola', parent: 'drinks' },
  { code: 'tools', name: 'Tools', parent: null },
]
const SHOP = 'https://shop.example/products/cola-1'
interface Shown { amount: number; monthly: boolean; crossedOut: boolean; letterSize: number }
interface ShopPage { url: string; age: number; items: Record<string, unknown>[]; meta: Record<string, string>; shown: Shown[] }
const readShop = (html: string, url = SHOP) => readPage(url, html, 'shop-page.js') as unknown as ShopPage
const jsonLd = (data: unknown) => `<script type="application/ld+json">${JSON.stringify(data)}</script>`
// The test browser does not know that these stand in the line.
const size = (px: number, html: string, tag = 'span') => `<${tag} style="font-size:${px}px;${['p', 'div'].includes(tag) ? '' : 'display:inline'}">${html}</${tag}>`
const prices = (html: string) => readShop(`<html><body>${html}</body></html>`).shown.map((x) => [x.amount, x.monthly ? 'monthly' : x.crossedOut ? 'old' : 'price', x.letterSize])

describe('the page of a product', () => {
  // The .NET tests read the same files, so both sides agree on the form.
  test.each([
    ['shop-domino', `<html><head>${jsonLd({
      '@context': 'https://schema.org', '@type': 'http://schema.org/Product', name: 'ლამინატი Kaindl ET HG მუხა Uptown 1383x159x8 AC4/32', description: 'FAKE_TEXT', image: 'FAKE_IMAGE', sku: 'FAKE_SKU',
      brand: { '@type': 'Brand', name: 'Kaindl', logo: 'FAKE_IMAGE' }, author: { name: 'FAKE_NAME' }, review: [{ author: 'FAKE_NAME', reviewBody: 'FAKE_TEXT' }],
      offers: [{ price: 40, priceCurrency: 'GEL', availability: 'InStock', seller: { name: 'FAKE_NAME', telephone: '599001122' } }],
    })}</head><body>${size(28, '40 ₾', 'p')}${size(16, '68.90 ₾', 'del')}${size(16, '3.50 ₾ თვეში', 'p')}</body></html>`],
    ['shop-icr', `<html><head><meta property="og:title" content="Bata ჩანთა"><meta property="og:description" content="FAKE_TEXT"><meta property="og:image" content="FAKE_IMAGE">
      <meta property="product:brand" content="Bata"><meta property="product:availability" content="in stock"><meta property="product:condition" content="new">
      <meta property="product:price:amount" content="99.0"><meta property="product:price:currency" content="GEL"></head><body>${size(24, '99₾', 'p')}</body></html>`],
  ])('%s gives what the app reads', (name, html) => {
    const file = JSON.parse(read(`tests/Shared/PageImport/${name}.json`)) as ShopPage
    const { age, ...page } = readShop(html, file.url)
    expect(age).toBeGreaterThanOrEqual(0)
    expect(JSON.stringify(page)).not.toContain('FAKE')
    expect(page).toEqual({ url: file.url, items: file.items, meta: file.meta, shown: file.shown })
  })

  test('finds the product in "@graph", in a list, and with line breaks inside its texts', () => {
    const product = { '@type': ['Thing', 'Product'], name: 'Cola', gtin13: '4860000000019', brand: 'Iverka', offers: { '@type': 'AggregateOffer', lowPrice: '2.45', offers: { price: 2.45, priceSpecification: [{ price: 2.45, priceCurrency: 'GEL', name: 'FAKE' }] } } }
    const expected = { '@type': ['Thing', 'Product'], name: 'Cola', gtin13: '4860000000019', brand: { name: 'Iverka' }, offers: [{ '@type': 'AggregateOffer', lowPrice: '2.45', offers: [{ price: 2.45, priceSpecification: { price: 2.45, priceCurrency: 'GEL' } }] }] }
    expect(readShop(jsonLd({ '@graph': [{ '@type': 'Organization', name: 'FAKE' }, product] })).items).toEqual([expected])
    expect(readShop(jsonLd([{ '@type': 'WebPage', mainEntity: product }])).items).toEqual([expected])
    expect(readShop('<script type="application/ld+json">{"@type":"Product","name":"Cola\n2 l","offers":[]}</script><script type="application/ld+json">{broken</script>').items).toEqual([{ '@type': 'Product', name: 'Cola 2 l', offers: [] }])
  })

  test('a phone number in a title stays on the page, a barcode does not', () => {
    expect(readShop(jsonLd({ '@type': 'Product', name: 'Sofa, call 599 00 11 22', gtin: '4860000000019' })).items[0]).toEqual({ '@type': 'Product', name: 'Sofa, call [...]', gtin: '4860000000019', offers: [] })
  })

  test.each([
    ['a small end', `<p>${size(30, '99')}${size(14, '95', 'sup')}${size(20, '₾')}</p>`, [[99.95, 'price', 30]]],
    ['a small end with its point', `<p>${size(30, '99')}${size(14, '.95')} ₾</p>`, [[99.95, 'price', 30]]],
    ['a sign in a block of its own', `${size(30, '1 299', 'div')}${size(20, '₾', 'div')}`, [[1299, 'price', 30]]],
    ['a sign before the number', size(30, '₾ 1,299.50', 'p'), [[1299.5, 'price', 30]]],
    ['words for the sign', `${size(30, '12,50 ლარი', 'p')}${size(20, '3 GEL', 'p')}`, [[12.5, 'price', 30], [3, 'price', 20]]],
    ['the largest letters first', `${size(14, 'მიწოდება 5 ₾', 'p')}${size(30, '20 ₾', 'p')}`, [[20, 'price', 30], [5, 'price', 14]]],
    ['an old price', `${size(30, '20 ₾', 'p')}<div style="text-decoration-line:line-through">${size(30, '30 ₾')}</div>${size(16, '31 ₾', 's')}`, [[20, 'price', 30], [30, 'old', 30], [31, 'old', 16]]],
    ['a rate with its word in another block', `${size(30, '20 ₾', 'p')}<p>და</p>${size(30, '3 ₾', 'p')}<p>თვეში</p>`, [[20, 'price', 30], [3, 'monthly', 30]]],
    ['a rate with its word before', size(30, 'თვიდან 3 ₾', 'p'), [[3, 'monthly', 30]]],
    ['a rate and how often', size(30, '25 ₾ x 12', 'p'), [[25, 'monthly', 30]]],
    ['a discount', `${size(30, '-5 ₾', 'p')}${size(20, '20 ₾', 'p')}`, [[20, 'price', 20]]],
    ['what nobody can see', `<p hidden>9 ₾</p><script>var a = "8 ₾"</script>${size(30, '20 ₾', 'p')}`, [[20, 'price', 30]]],
    ['a range: the smaller amounts are not the price', `${size(30, '10 - 20 ₾', 'p')}${size(20, '10 ₾', 'p')}`, []],
    ['two numbers that could be one', `${size(30, '5 99 ₾', 'p')}${size(20, '99 ₾', 'p')}`, []],
    ['no currency, no price', size(30, '2 l, 4.6 stars, $5', 'p'), []],
  ])('amounts: %s', (_, html, expected) => expect(prices(html)).toEqual(expected))
})

const selects = () => [...document.querySelectorAll<HTMLSelectElement>('#main select')]
function choose(select: HTMLSelectElement, value: string) {
  select.value = value
  select.dispatchEvent(new Event('change'))
}

describe('the window on a page of a shop', () => {
  const PAGE_OF_SHOP = { url: SHOP, age: 1, items: [{ name: 'Cola' }], meta: {}, shown: [{ amount: 2.45, monthly: false, crossedOut: false, letterSize: 30 }] }
  const FOUND = {
    stored: false, shopName: 'shop.example', newShop: true, privateUse: false, name: 'Cola, Iverka, 2 l', title: '<b>კოლა</b> ივერკა 2ლ', brand: 'Iverka', barcode: '4860000000019', makerCode: null,
    sizeAmount: 2, sizeUnit: 'l', price: 2.45, priceFor: 'piece', kindCode: 'cola', kindName: 'Cola', productId: null,
  }
  const open = (reply: Parameters<typeof openWindow>[1], url = SHOP, page: object = PAGE_OF_SHOP, product: unknown = {}) => openWindow(url, reply, page as unknown as Page, product)
  const save = async (product: unknown) => {
    open((body) => answer({ ...FOUND, newShop: false, stored: body.store, productId: body.store ? 12 : null }), SHOP, PAGE_OF_SHOP, product)
    await vi.waitFor(() => expect(button()).not.toBeNull())
    button().click()
    await vi.waitFor(() => expect(document.querySelector('#main h1')!.textContent).toBe('Saved'))
  }
  const fact = { code: 'cheaperAt', price: 1.99, percent: 18.8, count: 3, day: '2026-12-04', shop: 'kalaki' }
  const savedPrice = { place: 'saved', shopName: 'shop.example', price: 2.45, unit: 'l', verdict: 'cheaperElsewhere', facts: [fact, { ...fact, code: 'shopSays' }] }

  test('shows first, asks, and stores after the answers and the click', async () => {
    const { executeScript, sent } = open((body) => answer(body.store ? { ...FOUND, stored: true, productId: 12 } : { ...FOUND, priceFor: null }))
    await vi.waitFor(() => expect(button()).not.toBeNull())
    expect(executeScript).toHaveBeenCalledExactlyOnceWith({ target: { tabId: 7 }, files: ['shop-page.js'] })
    for (const part of ['Cola, Iverka, 2 l', '2.45 ₾', 'Title on the site: <b>კოლა</b> ივერკა 2ლ', '4860000000019', 'Nothing is stored yet']) expect(text()).toContain(part)
    expect(document.querySelector('#main b')).toBeNull()
    const [kind, priceFor] = selects()
    expect([...kind.querySelectorAll('optgroup')].map((x) => [x.label, ...[...x.querySelectorAll('option')].map((o) => o.value)])).toEqual([['Food', 'food', 'drinks', 'cola'], ['Tools', 'tools']])
    expect([kind.value, priceFor.value]).toEqual(['cola', ''])
    expect(kind.labels![0].textContent).toContain('Kind')

    expect(button().disabled).toBe(true)
    choose(priceFor, 'm2')
    expect(button().disabled).toBe(true) // the rules of a new shop
    document.querySelector<HTMLInputElement>('input[type=checkbox]')!.click()
    expect(button().disabled).toBe(false)
    expect(document.querySelector('.rules a')!.getAttribute('href')).toBe('https://shop.example')
    choose(kind, 'drinks')
    button().click()
    await vi.waitFor(() => expect(text()).toContain('Saved'))
    const { age: _, ...page } = PAGE_OF_SHOP
    expect(sent).toEqual([
      { url: 'http://127.0.0.1:5080/api/page-imports/shop', body: { ...page, store: false, kindCode: null, priceFor: null, rulesSeen: false } },
      { url: 'http://127.0.0.1:5080/api/page-imports/shop', body: { ...page, store: true, kindCode: 'drinks', priceFor: 'm2', rulesSeen: true } },
    ])
    expect(document.querySelector('#main a')!.getAttribute('href')).toBe('http://127.0.0.1:5080/shops/products/12')
    expect(text()).toContain('After 7 days it is an old price')
  })

  test('after saving, one click tracks the price with the same page', async () => {
    const { sent } = open((body) => answer({ ...FOUND, newShop: false, stored: body.store, productId: body.store ? 12 : null }))
    await vi.waitFor(() => expect(button()).not.toBeNull())
    button().click()
    await vi.waitFor(() => expect(button().textContent).toBe('Track this price'))
    expect(sent).toHaveLength(2) // saving alone tracks nothing
    button().click()
    expect(button().disabled).toBe(true)
    await vi.waitFor(() => expect(text()).toContain('Tracked. It is in "My list"'))
    expect(sent).toHaveLength(3)
    expect(sent[1].body).not.toHaveProperty('track')
    expect(sent[2]).toEqual({ ...sent[1], body: { ...(sent[1].body as object), track: true } })
    expect(button()).toBeNull()
    expect(text()).toContain('Cola, Iverka, 2 l, 2.45 ₾')
  })

  test('when tracking fails, the window still says that the price is saved', async () => {
    open((body) => ((body as { track?: boolean }).track ? answer({}, 500) : answer({ ...FOUND, newShop: false, stored: body.store, productId: body.store ? 12 : null })))
    await vi.waitFor(() => expect(button()).not.toBeNull())
    button().click()
    await vi.waitFor(() => expect(button().textContent).toBe('Track this price'))
    button().click()
    await vi.waitFor(() => expect(text()).toContain('The price is saved, but it is not tracked'))
    expect(text()).not.toContain('Nothing was stored')
    expect(document.querySelector('#main a')!.getAttribute('href')).toBe('http://127.0.0.1:5080/shops/products/12')
  })

  test('says at once whether it is a good price, with every reason', async () => {
    await save({ prices: [{ ...savedPrice, place: 'online', verdict: 'goodPrice' }, savedPrice] })
    expect(text()).toContain('Cheaper elsewhere')
    expect(text()).toContain('Kalaki Market asks 1.99 ₾, that is 19% less')
    expect(text()).toContain('The shop says it was 1.99 ₾')
    expect(text()).toContain('You can delete this price on the page of the product')
  })

  test('"Too early" also says what another shop asks', async () => {
    const reasons = [{ ...fact, code: 'sinceDay' }, { ...fact, code: 'doubtfulOther' }, { ...fact, code: 'fromTomorrow' }]
    await save({ prices: [{ ...savedPrice, verdict: 'tooEarly', facts: reasons }] })
    expect([...document.querySelectorAll('#main p')].slice(1, 4).map((x) => x.textContent)).toEqual([
      'Too early to say', 'We have known this price since 4 December', 'Kalaki Market asks 1.99 ₾. Check it first: is it the same thing?',
    ])
    expect(text()).not.toContain('fromTomorrow')
  })

  test('an app that does not say it has saved the price all the same', async () => {
    for (const product of [{}, { prices: [] }, { prices: [{ ...savedPrice, verdict: null }] }, { prices: [{ ...savedPrice, verdict: 'new', facts: [] }] }]) {
      await save(product)
      expect(document.querySelector('.verdict')).toBeNull()
    }
  })

  test('every verdict and reason has the words of the app', async () => {
    const types = read('web/src/api/types.ts')
    const codes = (name: string) => [...new RegExp(`export type ${name} =([^;]+?)\\n(?:export|/\\*\\*)`).exec(types)![1].matchAll(/'(\w+)'/g)].map((x) => x[1])
    const { en } = await import('../src/i18n/en')
    const source = read('extension/popup.js')
    const said = (code: string, from = 'const FACTS') => new RegExp(`\\b${code}: '([^']+)'`).exec(source.slice(source.indexOf(from)))?.[1]
    for (const code of codes('ShopVerdict')) expect(said(code, 'const VERDICTS'), code).toBe(en[`shopVerdict.${code}` as keyof typeof en])
    // A saved price is never of pricechek.ge, is always current, and stands in no list with a size.
    for (const code of codes('ShopFactCode').filter((x) => !['earlierOnPricechek', 'offerEnded', 'cheaperNotInSize'].includes(x)))
      expect(said(code), code).toBe(en[(code === 'sinceDay' ? 'fact.knownSince' : `fact.${code}`) as keyof typeof en].replace('{n|day|days}', 'days'))
  })

  test('a known shop needs no look at its rules', async () => {
    open(() => answer({ ...FOUND, newShop: false, privateUse: true }))
    await vi.waitFor(() => expect(button()).not.toBeNull())
    expect(document.querySelector('input')).toBeNull()
    expect(button().disabled).toBe(false)
    expect(text()).toContain('for your own shopping only')
  })

  test.each([
    ['https://www.carrefour.ge/x', 'The rules of this site do not allow it', true],
    ['https://superstore.ge/x', 'This site refused our program', true],
    ['https://shop.aversi.ge/x', 'This site refused our program', true],
    ['https://gancxadebebi.ge/x', 'second-hand things', false],
  ])('%s is not read', async (url, expected, canType) => {
    const { executeScript, sent } = open(() => answer(FOUND), url)
    await vi.waitFor(() => expect(text()).toContain(expected))
    expect(document.querySelector('#main a[href="http://127.0.0.1:5080/shops/add"]') !== null).toBe(canType)
    expect(executeScript).not.toHaveBeenCalled()
    expect(sent).toEqual([])
  })

  test('an old page sends nothing', async () => {
    const { sent } = open(() => answer(FOUND), SHOP, { ...PAGE_OF_SHOP, age: 31 })
    await vi.waitFor(() => expect(text()).toContain('This page is old'))
    expect(sent).toEqual([])
  })

  test('every reason of the app has a text', async () => {
    const codes = [...read('src/GeDeals.Api/Endpoints/PageImportEndpoints.cs').match(/string ShopProblem[^;]+;/)![0].matchAll(/"(\w+)" =>/g)].map((x) => x[1])
    expect(codes).toContain('notVisible')
    for (const code of [...codes, 'noProduct']) {
      open(() => answer({ code, detail: 'x' }, 400))
      await vi.waitFor(() => expect(text(), code).toContain('This page cannot be saved'))
      expect(button(), code).toBeNull()
    }
  })
})

describe('what the extension may do', () => {
  test('exactly the permissions of the design', () => {
    expect(Object.keys(manifest).toSorted()).toEqual(['action', 'description', 'host_permissions', 'key', 'manifest_version', 'minimum_chrome_version', 'name', 'permissions', 'version'])
    expect(manifest).toMatchObject({ manifest_version: 3, permissions: ['activeTab', 'scripting'], host_permissions: ['http://127.0.0.1:5080/*'] })
  })

  test('the key gives the id that the app and the page "Save a page" know', () => {
    const id = createHash('sha256').update(Buffer.from(manifest.key, 'base64')).digest('hex').slice(0, 32).replace(/./g, (digit) => String.fromCodePoint(97 + Number.parseInt(digit, 16)))
    expect(id).toBe(EXTENSION_ID)
    expect(read('src/GeDeals.Api/LocalOnly.cs')).toContain(`"${id}"`)
  })

  test('no address but the app, and no way to run code or HTML of others', () => {
    for (const file of readdirSync(resolve(root, 'extension'))) {
      const source = read(`extension/${file}`)
      expect([...new Set(source.match(/https?:\/\/[^\s'"`/]+/g) ?? [])].filter((x) => x !== 'http://127.0.0.1:5080'), file).toEqual([])
      expect(source, file).not.toMatch(/innerHTML|insertAdjacentHTML|\beval\b|new Function|setInterval|setTimeout|\.cookie|XMLHttpRequest|WebSocket|sendBeacon|scrollTo|scrollBy/)
    }
    for (const file of ['page.js', 'shop-page.js']) expect(read(`extension/${file}`), file).not.toMatch(/fetch|\.click\(|\.submit\(|localStorage|import\(/)
  })
})
