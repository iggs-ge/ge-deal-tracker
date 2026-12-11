// Niches of "Buy to resell" and the sites of the shops page that the customer changes: made up, for `npm run dev:mock` and the tests.
import type { LookDto, NicheChoices, NicheDto, NicheSign, NichesDto, NoRobotsDto, RulesAnswer, SourceDto, SourceStateDto, SourcesUpdateDto } from '../src/api/types'
import type { MockResponse, Scenario } from './mock'
import { speedOf } from './mockGone'
import { dayIn, type createShops } from './mockShops'

type Inside = ReturnType<typeof createShops>['inside']

const sign = (code: NicheSign['code'], part: Partial<NicheSign> = {}): NicheSign => ({
  code, met: false, metCareful: false, count: 0, of: 0, amount: null, percent: null, days: null, from: null, sources: [], goods: [], ...part,
})

export function createNiches(scenario: Scenario, inside: Inside) {
  let choices: NicheChoices = { money: 2000, days: 60, large: false, kinds: [], risk: 'careful', condition: null, mostPieces: 2, mostKindPct: 40, mostShopPct: 50, sellAt: null, includeUsa: false }
  const marks = new Map<string, { followed?: boolean; hidden?: boolean }>()
  const idOf = (title: string) => inside.items.find((x) => x.spec.title === title)?.productId ?? 1

  function all(): NicheDto[] {
    if (scenario === 'empty' || scenario === 'error') return []
    const early = scenario === 'early'
    const base = (key: string, name: string, kindCode: string, part: Partial<NicheDto>): NicheDto => ({
      key, name, kindCode, condition: 'new', brand: null, facts: {}, goods: 0, sellers: 0, signs: [], against: [], begin: null, beginCount: 0, leftOver: null, leavesNothing: null, mostToPay: null, lowest: null,
      lowestProductId: null, ideas: [], links: [], followed: marks.get(key)?.followed ?? false, hidden: marks.get(key)?.hidden ?? false, earlyUntil: null, firstShownOn: dayIn(-6), calculatedOn: dayIn(0), speed: speedOf(scenario, kindCode), ...part,
    })
    const later = (code: NicheSign['code'], days: number) => sign(code, { from: dayIn(days) })
    const sets = base('construction-sets|new|Kubi', 'Construction sets, Kubi', 'construction-sets', {
      brand: 'Kubi', goods: 4, sellers: 3,
      signs: early
        ? [later('otherShops', 0), later('stockFalls', 13)]
        : [
            sign('otherShops', { met: true, metCareful: true, count: 3, of: 4, amount: 38, sources: ['kalaki.example', 'pricechek.ge'], goods: [idOf('კონსტრუქტორი Kubi City 512 დეტალი')] }),
            sign('soldOut', { met: true, metCareful: true, count: 1, of: 3, days: 14, sources: ['pricechek.ge'] }),
            sign('usedKeeps', { met: true, metCareful: true, count: 1, of: 1, amount: 110, percent: 85, sources: ['meore.example'] }),
            // I: made up, as if eBay offers of 3 sets had been paired; never met with Careful.
            sign('fromUsa', { met: true, metCareful: false, count: 3, of: 4 }), // counts only: its US offers are asked live (/resell/import?niche=)
            later('stockFalls', 9),
          ],
      against: ['buyerCanToo', 'oneSeller'], begin: 129, beginCount: 1, leftOver: 22, leavesNothing: 147,
      ideas: early ? [] : [{ productId: idOf('კონსტრუქტორი Kubi City 512 დეტალი'), title: 'Kubi City 512 pieces', shop: 'Kalaki Market', price: 129, reference: 169, reason: 'otherShop', referenceShop: 'Sportis Saxli', leftOver: 22, leavesNothing: 147 }],
      links: [{ host: 'mega-bazari.example', reason: 'forbidden', link: 'https://mega-bazari.example/search?q=Kubi' }, { host: 'saxlshi.example', reason: 'consent', link: 'https://saxlshi.example/search?q=Kubi' }],
      earlyUntil: early ? dayIn(13) : null,
    })
    const sofas = base('sofas|new|Rbili', 'Sofas, Rbili, 240 cm', 'sofas', {
      brand: 'Rbili', facts: { 'furniture-width': '240' }, goods: 2, sellers: 2,
      signs: early ? [later('otherShops', 0)] : [sign('otherShops', { met: true, metCareful: true, count: 1, of: 1, amount: 260, sources: ['modis.example', 'pricechek.ge'] }), sign('fewSellers', { met: true, metCareful: false, count: 2, of: 14 })],
      against: ['large', 'warranty'], begin: 1890, beginCount: 1, leftOver: 95, leavesNothing: 2040, lowest: 1890, mostToPay: 1960,
      ideas: early ? [] : [{ productId: idOf('კუთხის დივანი 240 სმ'), title: 'Corner sofa 240 cm', shop: 'Modis Saxli', price: 1890, reference: 2150, reason: 'otherShop', referenceShop: 'Ostati', leftOver: 95, leavesNothing: 2040 }],
      earlyUntil: early ? dayIn(13) : null,
    })
    const phones = base('phones|used|Qari', 'Phones, Qari, used', 'phones', {
      condition: 'used', brand: 'Qari', goods: 2, sellers: 1,
      signs: [sign('usedKeeps', { met: !early, metCareful: !early, count: 2, of: 1, amount: 608, percent: 68, sources: ['meore.example'] }), later('adsGo', early ? 30 : 16)],
      against: ['newerComes', 'warranty'], lowest: 575, mostToPay: 540,
      links: [{ host: 'mega-bazari.example', reason: 'forbidden', link: 'https://mega-bazari.example/search?q=Qari%20X12' }, { host: 'ufasi.example', reason: 'refused', link: 'https://ufasi.example/search?q=Qari%20X12' }],
      earlyUntil: early ? dayIn(30) : null,
    })
    const guitars = base('guitars|new|Simi', 'Guitars, Simi', 'guitars', {
      brand: 'Simi', goods: 1, sellers: 1, signs: [sign('fewSellers', { met: false, metCareful: false, count: 1, of: 6 }), later('season', 20)], against: ['fewGoods'], earlyUntil: dayIn(20),
    })
    return [sets, sofas, phones, guitars]
  }

  const isEarly = (x: NicheDto) => x.signs.every((s) => !s.met && !s.metCareful)
  const meets = (x: NicheDto) => x.signs.filter((s) => (choices.risk === 'careful' ? s.metCareful : s.met)).length >= (choices.risk === 'open' ? 1 : 2) || (choices.risk !== 'careful' && x.signs.some((s) => s.met))
  const fits = (x: NicheDto, c: NicheChoices) => (c.large || !x.against.includes('large')) && (c.kinds.length === 0 || c.kinds.includes(x.kindCode)) && (!c.condition || x.condition === c.condition)

  function list(hidden: boolean): NichesDto {
    const niches = all().filter((x) => fits(x, choices))
    const shown = niches.filter((x) => x.hidden === hidden)
    const begin = shown.filter((x) => !isEarly(x) && meets(x) && x.ideas.length > 0 && (x.begin ?? 0) <= choices.money)
    const watch = shown.filter((x) => !isEarly(x) && !begin.includes(x))
    const early = shown.filter(isEarly)
    return {
      begin, watch, early, earlyFrom: early.map((x) => x.earlyUntil).filter((x) => x !== null).toSorted()[0] ?? null,
      more: { withNormal: 0, withOpen: 0, money: begin.length === 0 && watch.length > 0 ? 5000 : null, withMoney: begin.length === 0 && watch.length > 0 ? 1 : 0 },
      hidden: niches.filter((x) => x.hidden).length, calculatedOn: scenario === 'empty' ? null : dayIn(0), choices,
    }
  }

  function handle(method: string, resource: string, id: string | undefined, action: string | undefined, part: string | undefined, query: URLSearchParams, body: unknown): MockResponse | null {
    if (resource !== 'resell' || id !== 'niches') return null
    if (method === 'POST' && action && part) return markNiche(decodeURIComponent(action), part)
    const ok = (value: unknown): MockResponse => (value == null ? { status: 404, body: { title: 'Not found', status: 404 } } : { status: 200, body: value })
    if (method === 'GET' && !action) return ok(list(query.get('hidden') === 'true'))
    if (method === 'PUT' && action === 'choices') {
      choices = body as NicheChoices
      return ok(choices)
    }
    const key = decodeURIComponent(action ?? '')
    return method === 'GET' ? ok(all().find((x) => x.key === key)) : null
  }

  function markNiche(key: string, what: string): MockResponse {
    const now = marks.get(key) ?? {}
    marks.set(key, { ...now, ...(what === 'follow' ? { followed: true } : what === 'unfollow' ? { followed: false } : what === 'hide' ? { hidden: true } : { hidden: false }) })
    return { status: 204 }
  }

  return { handle, choices: () => choices }
}

/** Many sites at once, the answers about rules, and "Add a shop". All in the browser, nothing is asked. */
export function createSiteChanges(sources: SourceDto[]) {
  const looks = new Map<string, LookDto>()

  function many(input: SourcesUpdateDto): SourceStateDto[] {
    const before: SourceStateDto[] = []
    for (const x of sources.filter((s) => input.codes.includes(s.code) && !(input.enabled && s.needsYou === 'readRules'))) {
      before.push({ code: x.code, enabled: x.enabled, firstForMe: x.firstForMe })
      if (input.enabled !== null) x.enabled = input.enabled
      if (input.firstForMe !== null) x.firstForMe = input.firstForMe
    }
    return before
  }

  function rules(code: string, answer: RulesAnswer) {
    const x = sources.find((s) => s.code === code)
    if (!x) return null
    if (answer === 'read') Object.assign(x, { needsYou: null, enabled: true })
    if (answer === 'forbidden') Object.assign(x, { needsYou: null, enabled: false, blockedAt: new Date().toISOString(), blockedKind: 'refused', blockedReason: 'Its rules forbid programs' })
    return x
  }

  /** Addresses with "refuse" or "byhand" in them show those answers. Every look waits for the rules first. */
  function start(address: string): MockResponse {
    if (!/^https?:\/\/[^\s/]+\.[^\s/]+/.test(address)) return { status: 400, body: { title: 'This is not the address of a site.', status: 400, errors: { address: ['Give its start page, beginning with https://.'] } } }
    const host = new URL(address).host
    if (sources.some((s) => s.baseUrl.includes(host))) return { status: 409, body: { title: `${host} is in the list already.`, status: 409, code: 'known' } }
    const code = host.replace(/\W/g, '-')
    const step = host.includes('refuse') ? 'refused' : host.includes('byhand') ? 'byHand' : 'rules'
    const made: LookDto = {
      code, baseUrl: `https://${host}`, step, asked: step === 'rules' ? 3 : 1, most: 6, since: dayIn(0), problem: step === 'refused' ? 'HTTP 403 on the start page.' : null, answer: null,
      rulesUrl: step === 'rules' ? `https://${host}/pages/terms` : null, links: step === 'rules' ? [`https://${host}/pages/terms`, `https://${host}/pages/privacy`] : [],
      sentences: step === 'rules' ? ['You may not use any robot, spider or other automatic device to copy content without our written permission.'] : [], system: null, goods: null, pages: null, preview: [],
    }
    looks.set(code, made)
    return { status: 201, body: made }
  }

  function answerRules(code: string, value: RulesAnswer): LookDto | null {
    const now = looks.get(code)
    if (!now) return null
    const next: LookDto = value === 'read'
      ? { ...now, answer: value, step: 'ready', asked: 5, system: 'Shopify', goods: 1240, pages: 52, preview: [{ title: 'Made-up kettle 1.7 l', price: 79, currency: 'GEL', oldPrice: 99, from: false, code: 'K-17' }, { title: 'Made-up lamp, several colours', price: 45, currency: 'GEL', oldPrice: null, from: true, code: null }, { title: 'Made-up chair', price: 39, currency: 'USD', oldPrice: null, from: false, code: null }] }
      : { ...now, answer: value, step: value === 'forbidden' ? 'byHand' : 'rules' }
    looks.set(code, next)
    return next
  }

  function handle(method: string, resource: string, id: string | undefined, action: string | undefined, part: string | undefined, body: unknown): MockResponse | null {
    if (resource !== 'sources') return null
    const ok = (value: unknown): MockResponse => (value == null ? { status: 404, body: { title: 'Not found', status: 404 } } : { status: 200, body: value })
    if (method === 'PUT' && !id) return ok(many(body as SourcesUpdateDto))
    if (id === 'looks') {
      if (method === 'POST' && !action) return start((body as { address: string }).address)
      if (method === 'POST' && action && part) return saveLook(action, part, body)
      return ok(method === 'GET' ? looks.get(action ?? '') : null)
    }
    if (method === 'POST' && action === 'rules') return ok(rules(id ?? '', (body as { answer: RulesAnswer }).answer))
    if (method === 'POST' && action === 'no-robots') return noRobots(id ?? '', (body as NoRobotsDto).yes)
    // leave-out and read-again: both take the list out of the question
    if (method === 'POST' && action === 'lists' && part) return leaveOut(id ?? '', decodeURIComponent(part))
    return null
  }

  /** As the server: only a site that waits for the answer, else 409. */
  function noRobots(code: string, yes: boolean): MockResponse {
    const x = sources.find((s) => s.code === code)
    if (!x) return { status: 404, body: { title: 'Not found', status: 404 } }
    if (x.needsYou !== 'noRobots') return { status: 409, body: { title: 'This site has a robots.txt, or you answered already.', status: 409, code: 'noRobots' } }
    Object.assign(x, yes ? { needsYou: null, troubleSince: null } : { needsYou: null, troubleSince: null, enabled: false, offBecause: 'noRobots' })
    return { status: 200, body: x }
  }

  function leaveOut(code: string, list: string): MockResponse {
    const x = sources.find((s) => s.code === code)
    if (!x) return { status: 404, body: { title: 'Not found', status: 404 } }
    if (!x.moved.some((m) => m.list === list && m.otherSite)) return { status: 409, body: { title: 'This list does not send us to another site.', status: 409, code: 'notMoved' } }
    x.moved = x.moved.filter((m) => m.list !== list)
    if (x.needsYou === 'moved' && !x.moved.some((m) => m.otherSite)) x.needsYou = null
    return { status: 200, body: x }
  }

  /** The answer about its rules, or saving it as a site. */
  function saveLook(code: string, what: string, body: unknown): MockResponse {
    if (what === 'rules') {
      const next = answerRules(code, (body as { answer: RulesAnswer }).answer)
      return next ? { status: 200, body: next } : { status: 404, body: { title: 'Not found', status: 404 } }
    }
    const x = looks.get(code)
    if (!x) return { status: 404, body: { title: 'Not found', status: 404 } }
    const host = x.baseUrl.replace('https://', '')
    sources.push({ ...sources.find((s) => s.group === 'shop')!, code, name: host, baseUrl: x.baseUrl, own: true, shopGroup: null, health: 'neverRun', goods: 0, siteGoods: x.goods, needsYou: null, enabled: true, blockedAt: null, firstForMe: false })
    looks.delete(code)
    return { status: 200, body: sources.at(-1) }
  }

  return { handle }
}
