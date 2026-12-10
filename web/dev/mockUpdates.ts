import type {
  FindsDto,
  ShopOptionDto,
  ShopPlace,
  SourceDto,
  UpdateDto,
  UpdateInputDto,
  UpdateNotNowDto,
  UpdatePlanDto,
  UpdateReason,
  UpdateRefusedDto,
  UpdateSiteDto,
  UpdateSiteStateDto,
} from '../src/api/types'
import type { MockResponse, Scenario } from './mock'
import type { Item } from './mockShops'

/**
 * "Update now" (docs/PLAN_0.10.md, section 7), made up. The pages of a site are read one after the other, about 6 seconds apart; sites side by side.
 * Every state is there: a shop with pages left, one whose last pages are kept for updates, one with no page left today (ekalata), a stopped one
 * (fexi in the full scenario), one whose pages changed (modis), a typed price, a product that is not on its page any more, and one update that is
 * read when the app opens (running).
 */
export interface UpdateShops {
  items: Item[]
  sources: () => SourceDto[]
  placeOf: (x: Item) => ShopPlace
  nameOf: (code: string) => string
  kindName: (code: string) => string
  find: (query: URLSearchParams) => FindsDto
  /** The time at which an update read an item. */
  readAt: Map<number, string>
}

const SECONDS_A_PAGE = 6
const MOST_OPEN = 5
const SAME_AGAIN = 10 * 60_000
const DAY = 86_400_000
/** As in DailyPages.ReservedUntilHour. */
const RESERVED_UNTIL = 20

const iso = (ms: number) => new Date(ms).toISOString()
const tbilisiHour = (ms: number) => new Date(ms + 4 * 3_600_000).getUTCHours()
/** The hour in Tbilisi now: a test that needs the pages kept for updates pins it. */
export const mockClock = { hour: () => tbilisiHour(Date.now()) }
const dayIn = (days: number) => new Date(Date.now() + 4 * 3_600_000 + days * DAY).toISOString().slice(0, 10)
const nextMidnight = () => Date.parse(`${dayIn(1)}T00:00:00+04:00`)

interface Kept {
  dto: UpdateDto
  key: string
  startedAt: number
  /** Items that a site does not find on their page. */
  notThere: Set<string>
}

export function createUpdates(scenario: Scenario, shops: UpdateShops) {
  const updates: Kept[] = []
  let nextId = 1

  const sourceOf = (x: Item): string | null => {
    const place = shops.placeOf(x)
    if (x.typed || place === 'typed' || place === 'saved') return null
    if (place === 'chainOffer') return 'ekalata'
    if (place === 'seenOnPricechek') return 'pricechek'
    return shops.sources().some((s) => s.code === x.offer.shop) ? x.offer.shop : null
  }

  /** What stops a site today, as ShopReader.WhyNot says it. */
  function whyNot(source: SourceDto): [UpdateReason, string | null] | null {
    if (!source.enabled) return ['off', null]
    if (source.blockedAt) return [source.blockedKind === 'forbidden' ? 'forbidden' : 'refused', source.blockedAt.slice(0, 10)]
    if (source.needsYou === 'pageChanged') return ['pageChanged', source.troubleSince]
    if (free(source).free === 0) return ['noPages', dayIn(1)]
    return null
  }

  function free(source: SourceDto) {
    // In the full scenario mtkvari has used all but its last page: the round leaves it for updates.
    const used = scenario === 'full' && source.code === 'mtkvari' ? source.dailyPageLimit - 1 : source.pagesToday
    const left = Math.max(0, source.dailyPageLimit - used)
    const reserved = mockClock.hour() >= RESERVED_UNTIL ? 0 : Math.floor(source.dailyPageLimit / 20)
    return { free: left, reserved: Math.min(left, reserved), limit: source.dailyPageLimit }
  }

  function sitePlan(source: SourceDto, pages: number, items: number[]): UpdateSiteDto {
    const { free: left, reserved, limit } = free(source)
    return { source: source.code, name: source.name, pages, free: left, reserved, limit, seconds: pages * SECONDS_A_PAGE, items }
  }

  function plan(input: UpdateInputDto): UpdatePlanDto {
    const sources = shops.sources()
    const sites: UpdateSiteDto[] = []
    const notNow: UpdateNotNowDto[] = []
    const not = (source: string | null, name: string, reason: UpdateReason, day: string | null, items: number[]) => {
      const known = notNow.find((x) => x.source === source && x.reason === reason && x.name === name)
      if (known) known.items.push(...items)
      else notNow.push({ source, name, reason, day, items })
    }
    let kinds: ShopOptionDto[] = []

    if (input.scope === 'site') {
      const source = sources.find((s) => s.code === input.source)
      const own = shops.items.filter((x) => sourceOf(x) === input.source)
      kinds = [...new Set(own.map((x) => x.spec.kind))].map((kind) => ({ value: kind, name: shops.kindName(kind), count: own.filter((x) => x.spec.kind === kind).length }))
      const why = source ? whyNot(source) : (['broken', null] as const)
      if (!source || why) not(input.source, source?.name ?? input.source ?? '', why![0], why![1], [])
      else {
        const lists = input.kind ? Math.max(1, kinds.find((k) => k.value === input.kind)?.count ?? 1) : 20
        sites.push(sitePlan(source, Math.min(20, lists, free(source).free), []))
      }
    } else {
      const products = input.scope === 'product' ? [input.productId!] : [...new Set(shops.find(new URLSearchParams(input.find ?? '')).lines.filter((x) => x.listingId === null).map((x) => x.productId))].slice(0, 20)
      const items = shops.items.filter((x) => products.includes(x.productId) && x.offer.gone === undefined)
      const planned = new Map<string, number[]>()
      for (const x of items) {
        const code = sourceOf(x)
        const source = sources.find((s) => s.code === code)
        if (code === null) not(null, shops.nameOf(x.offer.shop), 'notRead', null, [x.id])
        else if (!source) not(code, shops.nameOf(x.offer.shop), 'broken', null, [x.id])
        else if (whyNot(source)) not(code, source.name, whyNot(source)![0], whyNot(source)![1], [x.id])
        else planned.set(code, [...(planned.get(code) ?? []), x.id])
      }
      const ordered = [...planned].toSorted((a, b) => b[1].length - a[1].length || a[0].localeCompare(b[0]))
      for (const [code, ids] of ordered) {
        const source = sources.find((s) => s.code === code)!
        if (input.scope === 'search' && sites.length >= 10) {
          not(code, source.name, 'limit', null, ids)
          continue
        }
        const most = Math.min(input.scope === 'search' ? 3 : ids.length, free(source).free)
        if (ids.length > most) not(code, source.name, input.scope === 'search' ? 'limit' : 'noPages', input.scope === 'search' ? null : dayIn(1), ids.slice(most))
        sites.push(sitePlan(source, most, ids.slice(0, most)))
      }
    }
    const productOf = (id: number) => shops.items.find((x) => x.id === id)?.productId
    return {
      sites, notNow, pages: sites.reduce((sum, x) => sum + x.pages, 0), seconds: Math.max(0, ...sites.map((x) => x.seconds)), goods: new Set(sites.flatMap((x) => x.items.map(productOf))).size, kinds,
    }
  }

  const keyOf = (input: UpdateInputDto) => JSON.stringify([input.scope, input.productId, input.find, input.source, input.kind || null])
  const isOpen = (x: Kept) => x.dto.state === 'waiting' || x.dto.state === 'reading'

  /** Moves an update on by the time that has passed. */
  function advance(x: Kept) {
    if (!isOpen(x)) return
    const now = Date.now()
    if (x.dto.notBefore && Date.parse(x.dto.notBefore) > now) return
    const elapsed = (now - x.startedAt) / 1000
    for (const site of x.dto.sites.filter((s) => s.state === 'waiting' || s.state === 'reading')) {
      site.read = Math.min(site.pages, Math.floor(elapsed / SECONDS_A_PAGE))
      site.state = site.read >= site.pages ? 'done' : 'reading'
      if (site.state === 'done') {
        if (x.notThere.has(site.source)) Object.assign(site, { reason: 'notThere', day: dayIn(2) })
        else {
          site.found = site.items
          for (const id of site.items) shops.readAt.set(id, iso(now))
        }
      }
    }
    if (x.dto.sites.every((s) => !(s.state === 'waiting' || s.state === 'reading'))) {
      x.dto.state = x.dto.sites.every((s) => s.state === 'done') ? 'done' : x.dto.sites.some((s) => s.read > 0) ? 'partly' : 'nothing'
      x.dto.finishedAt = iso(now)
    } else x.dto.state = 'reading'
  }

  function ask(input: UpdateInputDto, name: string, at = Date.now()): MockResponse {
    const key = keyOf(input)
    const earlier = updates.findLast((x) => x.key === key && at - Date.parse(x.dto.askedAt) < SAME_AGAIN)
    if (earlier) return refuse({ problem: 'same', id: earlier.dto.id, askedAt: earlier.dto.askedAt })
    if (updates.filter(isOpen).length >= MOST_OPEN) return refuse({ problem: 'full', id: null, askedAt: null })
    const planned = plan(input)
    if (planned.sites.length === 0 && !input.tomorrow) return refuse({ problem: 'nothing', id: null, askedAt: null })
    const sites = planned.sites.map((s): UpdateSiteStateDto => ({ source: s.source, name: s.name, state: 'waiting', pages: s.pages, read: 0, reason: null, day: null, items: s.items, found: [] }))
    const dto: UpdateDto = {
      id: nextId++, scope: input.scope, state: 'waiting', sites, notNow: planned.notNow, askedAt: iso(at), finishedAt: null, notBefore: input.tomorrow ? iso(nextMidnight()) : null,
      productId: input.productId, find: input.find, source: input.source, kind: input.kind || null, name, goods: planned.goods, seconds: planned.seconds,
    }
    // The second shop of a product does not have it on its page any more.
    const notThere = new Set(input.scope === 'product' && scenario === 'full' && sites.length >= 2 ? [sites[1].source] : [])
    updates.push({ dto, key, startedAt: at, notThere })
    return { status: 202, body: dto }
  }

  const refuse = (body: UpdateRefusedDto): MockResponse => ({ status: 409, body })

  function nameOf(input: UpdateInputDto) {
    if (input.scope === 'site') return shops.sources().find((s) => s.code === input.source)?.name ?? input.source ?? ''
    if (input.scope === 'search') return new URLSearchParams(input.find ?? '').get('q') || shops.kindName(new URLSearchParams(input.find ?? '').get('kind') ?? '') || 'Search'
    return shops.items.find((x) => x.productId === input.productId)?.spec.title ?? ''
  }

  // An update that is read when the app opens.
  if (scenario === 'running') {
    const first = shops.items.find((x) => sourceOf(x) === 'kalaki')
    if (first) ask({ scope: 'product', productId: first.productId, find: null, source: null, kind: null, tomorrow: false }, nameOf({ scope: 'product', productId: first.productId, find: null, source: null, kind: null, tomorrow: false }), Date.now() - 2_000)
  }

  function handle(method: string, path: string, body: unknown): MockResponse | null {
    if (!path.startsWith('/shops/updates')) return null
    const [, , , id, action] = path.split('/')
    for (const x of updates) advance(x)
    const found = updates.find((x) => x.dto.id === Number(id))
    if (method === 'POST' && id === 'estimate') return { status: 200, body: plan(body as UpdateInputDto) }
    if (method === 'POST' && id === undefined) return ask(body as UpdateInputDto, nameOf(body as UpdateInputDto))
    if (method === 'GET' && id === undefined) return { status: 200, body: updates.filter(isOpen).map((x) => x.dto) }
    if (!found) return { status: 404, body: { title: 'Not found', status: 404 } }
    if (method === 'GET') return { status: 200, body: found.dto }
    if (method === 'POST' && action === 'stop') {
      if (isOpen(found)) {
        // A site that is read now ends after its page, and keeps what it read.
        for (const site of found.dto.sites.filter((s) => s.state === 'waiting' || s.state === 'reading')) Object.assign(site, { state: site.read > 0 ? 'partly' : 'nothing', reason: 'stopped' })
        found.dto.state = found.dto.sites.some((s) => s.read > 0) ? 'partly' : 'nothing'
        found.dto.finishedAt = iso(Date.now())
      }
      return { status: 200, body: found.dto }
    }
    return { status: 404, body: { title: 'Not found', status: 404 } }
  }

  return { handle }
}
