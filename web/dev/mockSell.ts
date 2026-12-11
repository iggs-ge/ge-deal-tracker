// "Help me sell" (docs/PLAN_0.13.md, section 9) worked out from the purchases of the mock as the server does it (SellHelper): the range between break-even
// and the shop or used price, the ad text from fixed phrases, and the sites with made-up counts of ads. Nothing is posted anywhere.
import type { FlipDto, SellCity, SellCondition, SellDto, SellFactsDto, SellPriceDto, SellSiteDto, SourceDto } from '../src/api/types'
import { type MockResponse, problem } from './mock'
import { dayIn } from './mockShops'

const START: SellFactsDto = { condition: 'newSealed', withBox: true, warranty: 'none', warrantyUntil: null, included: [], city: 'tbilisi', canTalk: true, georgian: false, note: null }
const CONDITIONS: Record<SellCondition, [string, string]> = {
  newSealed: ['new, sealed', 'ახალი, შეფუთული'],
  newOpened: ['new, box opened', 'ახალი, ყუთი გახსნილია'],
  usedLikeNew: ['used, like new', 'მეორადი, როგორც ახალი'],
  usedWorn: ['used, signs of wear', 'მეორადი, ხმარების კვალით'],
}
const CITIES_KA: Partial<Record<SellCity, string>> = { tbilisi: 'თბილისი', batumi: 'ბათუმი', kutaisi: 'ქუთაისი', rustavi: 'რუსთავი', zugdidi: 'ზუგდიდი', gori: 'გორი' }
const INCLUDED: Record<string, [string, string]> = {
  charger: ['charger', 'დამტენი'], cable: ['cable', 'კაბელი'], case: ['case', 'ქეისი'], papers: ['papers', 'დოკუმენტები'], earphones: ['earphones', 'ყურსასმენები'],
  remote: ['remote', 'პულტი'], bag: ['bag', 'ჩანთა'], mouse: ['mouse', 'მაუსი'], stand: ['stand', 'სადგამი'], other: ['other things', 'სხვა აქსესუარები'],
}
const GENERAL = ['charger', 'cable', 'case', 'papers', 'earphones', 'remote', 'other']
/** As the server: cars, car parts and real estate are not packed goods. */
const LOOSE = ['papers', 'other']
const boxedOf = (category: string) => !['cars', 'parts', 'real_estate'].includes(category)
const PHONES = ['charger', 'cable', 'case', 'earphones', 'papers', 'other']
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
/** As the server: 9 or more digits with a few signs between them. */
const PHONE = /\+?\d(?:(?!,\s*\+)[^\p{L}\d]{0,5}\d){8,}/gu

/** The places and the sites of the server's tree for the purchases of the mock, with made-up ads. */
const PLACES: Record<string, { place: string; sites: [string, number, number][] }> = {
  cars: { place: 'Cars', sites: [['myauto', 412, 0], ['autopapa', 96, 6]] },
  phones: { place: 'Phones and tablets', sites: [['gancxadebebi', 23, 4], ['mymarket', 0, 0], ['ssge', 7, 9]] },
  electronics: { place: 'Phones and electronics', sites: [['gancxadebebi', 120, 5], ['mymarket', 0, 0]] },
  general: { place: 'Other goods', sites: [['gancxadebebi', 412, 0], ['mymarket', 0, 0]] },
}

const lari = (x: number) => `${x.toLocaleString('en-US', Number.isInteger(x) ? {} : { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₾`
const breakEvenOf = (x: FlipDto) => Math.ceil((100 * (x.buyPriceGel + x.totalCostsGel)) / x.pieces / (1 - x.sellingFeePct / 100)) / 100

export function cleanNote(note: string | null) {
  const removed = note !== null && new RegExp(PHONE.source, 'u').test(note)
  const clean = note?.replace(PHONE, ' ').replace(/\s+/g, ' ').replace(/\s+([,.;:!?])/g, '$1').trim() ?? ''
  return { note: clean === '' ? null : clean, removed }
}

function textOf(facts: SellFactsDto, name: string, kindKa: string | null, price: number | null, removed: boolean, boxed: boolean, piecesLeft: number) {
  // As the server: a name that starts with the English kind ("Mobile phones, Qari") takes the Georgian kind word in its place.
  const nameKa = kindKa ? name.replace(/^Mobile phones, /, '') : name
  const [en, ka] = CONDITIONS[facts.condition]
  const month = facts.warrantyUntil && facts.warranty !== 'none' ? facts.warrantyUntil.split('-').map(Number) : null
  const included = facts.included.filter((x) => x in INCLUDED)
  const note = cleanNote(facts.note).note
  const city = facts.city === 'other' ? '' : ` ${facts.city[0].toUpperCase()}${facts.city.slice(1)}.`
  const english = [
    `${name}, ${en}`,
    `Condition: ${en}. ${!boxed ? '' : facts.withBox ? 'With box. ' : 'Without box. '}${month ? `${facts.warranty === 'shop' ? 'Shop' : 'Maker'} warranty until ${MONTHS[month[1] - 1]} ${month[0]}.` : 'No warranty.'}`,
    included.length ? `Included: ${included.map((x) => INCLUDED[x][0]).join(', ')}.` : null,
    price === null ? null : `Price: ${lari(price)}${piecesLeft > 1 ? ' each' : ''} (${facts.canTalk ? 'can be talked over' : 'fixed price'}).${city}`,
    note,
  ]
  const georgian = [
    `${kindKa ? `${kindKa} ` : ''}${nameKa}, ${ka}`,
    `მდგომარეობა: ${ka}. ${!boxed ? '' : facts.withBox ? 'ყუთით. ' : 'ყუთის გარეშე. '}${month ? `${facts.warranty === 'shop' ? 'მაღაზიის' : 'მწარმოებლის'} გარანტია ${String(month[1]).padStart(2, '0')}.${month[0]}-მდე.` : 'გარანტიის გარეშე.'}`,
    included.length ? `კომპლექტში: ${included.map((x) => INCLUDED[x][1]).join(', ')}.` : null,
    price === null ? null : `${piecesLeft > 1 ? 'ერთი ცალის ფასი' : 'ფასი'}: ${lari(price)} (${facts.canTalk ? 'შესაძლებელია შეთანხმება' : 'ფასი საბოლოოა'}).${CITIES_KA[facts.city] ? ` ${CITIES_KA[facts.city]}.` : ''}`,
    note,
  ]
  const join = (lines: (string | null)[]) => lines.filter((x): x is string => x !== null).join('\n')
  return { en: join(english), ka: facts.georgian ? join(georgian) : null, price, removedPhone: removed }
}

export function createSell(flips: () => FlipDto[], sources: () => SourceDto[]) {
  const saved = new Map<number, SellFactsDto>()

  function answer(flip: FlipDto, removed = false): SellDto {
    const boxed = boxedOf(flip.category)
    const facts = saved.get(flip.id) ?? (boxed ? START : { ...START, condition: 'usedLikeNew', withBox: false })
    const used = flip.secondHand ?? null
    const phone = used !== null && used.state !== 'notComparable'
    const bottom = Math.ceil(breakEvenOf(flip))
    const shop = flip.shopNow ? { price: flip.shopNow.price, shopName: flip.shopNow.shopName, seenAt: `${flip.shopNow.seenOn}T05:12:00Z`, current: flip.shopNow.seenOn >= dayIn(-7) } : null
    const a = shop?.current ? shop.price : null
    const b = used?.state === 'known' ? used.middle : null
    const isNew = facts.condition === 'newSealed' || facts.condition === 'newOpened'
    const [top, basis] = !isNew && b !== null ? [b, 'used' as const] : a !== null ? [a, 'shop' as const] : [null, 'none' as const]
    const below = top !== null && top < bottom
    const price: SellPriceDto = {
      top, bottom, start: below ? null : top, basis, below, firstOfferPct: 5, shop, used, usedFrom: b === null ? null : dayIn(-9), usedTo: b === null ? null : dayIn(-1),
      breakEven: breakEvenOf(flip), buyPriceGel: flip.buyPriceGel, costsGel: flip.totalCostsGel, sellingFeePct: flip.sellingFeePct, pieces: flip.pieces, hoped: flip.hopedPriceGel,
    }
    const where = PLACES[phone ? 'phones' : flip.category] ?? PLACES.general
    const sites: SellSiteDto[] = where.sites
      .map(([code, ads, days]) => {
        const source = sources().find((s) => s.code === code)
        return { code, name: source?.name ?? `${code}.ge`, url: source?.baseUrl ?? `https://${code}.ge`, ads, lastSeen: ads === 0 ? null : new Date(Date.parse(dayIn(-days)) + 6 * 3_600_000).toISOString(), canRead: source ? source.enabled && !source.blockedAt : true }
      })
      .toSorted((x, y) => Number(y.canRead) - Number(x.canRead) || y.ads - x.ads || x.name.localeCompare(y.name))
    return {
      flipId: flip.id, title: flip.title, name: flip.title, place: where.place, piecesLeft: flip.piecesLeft, facts, includedChoices: !boxed ? LOOSE : phone ? PHONES : GENERAL, boxed, price,
      text: textOf(facts, flip.title, phone ? 'ტელეფონი' : null, price.start ?? flip.hopedPriceGel, removed, boxed, flip.piecesLeft), sites,
    }
  }

  function handle(method: string, path: string, body: unknown): MockResponse | null {
    const sell = /^\/flips\/(\d+)\/(sell|sell-facts)$/.exec(path)
    if (!sell) return null
    const flip = flips().find((x) => x.id === Number(sell[1]))
    if (!flip) return problem(404, 'Not found')
    if (flip.planned || flip.piecesLeft <= 0) return problem(409, 'Nothing of this is left to sell.', undefined, 'nothingToSell')
    if (method === 'GET' && sell[2] === 'sell') return { status: 200, body: answer(flip) }
    if (method === 'PUT' && sell[2] === 'sell-facts') {
      const input = body as SellFactsDto
      if ((input.note?.length ?? 0) > 200) return problem(400, 'One or more validation errors occurred.', { note: ['Use up to 200 characters.'] })
      if (!input.included.every((x) => x in INCLUDED)) return problem(400, 'One or more validation errors occurred.', { included: ['Choose from the list.'] })
      if (input.warranty !== 'none' && !/^\d{4}-\d{2}$/.test(input.warrantyUntil ?? '')) return problem(400, 'One or more validation errors occurred.', { warrantyUntil: ['Choose the month the warranty ends.'] })
      const { note, removed } = cleanNote(input.note)
      saved.set(flip.id, { ...input, note, warrantyUntil: input.warranty === 'none' ? null : input.warrantyUntil, included: [...new Set(input.included)] })
      return { status: 200, body: answer(flip, removed) }
    }
    return null
  }

  return { handle }
}
