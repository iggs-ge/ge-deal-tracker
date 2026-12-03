// The category tree and the search of the mock. The tree itself is the real one, so a new category shows up here by itself.
import seeds from '../../src/GeDeals.Core/Catalog/category-tree.json' with { type: 'json' }
import type { CatalogDto, CategoryNodeDto, ChecklistItemDto, FilterValue, ItemSize, ListingSummaryDto, ProductQuery, SourceDto } from '../src/api/types'
import { normalize } from '../src/lib/latin'

interface Seed {
  code: string
  ka: string
  en: string
  category?: string
  size?: string
  words?: string[]
  names?: Record<string, string[]>
  sites?: Record<string, string[]>
  children?: Seed[]
}

interface Place {
  seed: Seed
  parent: Place | null
  category: string
  size: ItemSize
  below: Place[]
}

const SITES: Record<string, string[]> = { cars: ['myauto', 'autopapa'], real_estate: ['myhome', 'ssge'], electronics: ['mymarket'], parts: ['myparts'], general: ['mymarket'] }

const places: Place[] = []
function add(seed: Seed, parent: Place | null): Place {
  const place: Place = { seed, parent, category: seed.category ?? parent?.category ?? 'general', size: (seed.size ?? parent?.size ?? 'medium') as ItemSize, below: [] }
  places.push(place)
  place.below = (seed.children ?? []).flatMap((child) => {
    const own = add(child, place)
    return [own, ...own.below]
  })
  return place
}
for (const seed of seeds as unknown as Seed[]) add(seed, null)

const placeOf = (code: string) => places.find((x) => x.seed.code === code)

/** The codes of a place and of everything below it. */
export const codesBelow = (code: string) => {
  const place = placeOf(code)
  return new Set(place ? [place, ...place.below].map((x) => x.seed.code) : [])
}
export const sizeOf = (code: string) => placeOf(code)!.size
export const kindOf = (code: string) => placeOf(code)?.category ?? 'general'
export const labelOf = (code: string) => placeOf(code)?.seed.en ?? code

export function makeNodes(sources: SourceDto[], listings: ListingSummaryDto[], off: ReadonlySet<string>): CategoryNodeDto[] {
  return places.map((place) => {
    const all = [place, ...place.below]
    const codes = new Set(all.map((x) => x.seed.code))
    const here = listings.filter((l) => l.status === 'active' && codes.has(l.categoryCode ?? ''))
    const known = (source: string) => all.some((x) => x.seed.sites?.[source]) || (place.parent !== null && Boolean(place.parent.seed.sites?.[source]))
    const sites = [...new Set(all.flatMap((x) => SITES[x.category]))].map((sourceCode) => {
      const source = sources.find((s) => s.code === sourceCode)!
      const read = here.some((l) => l.sourceCode === sourceCode)
      const stopped = source.health === 'blocked' || source.health === 'off'
      return {
        sourceCode,
        health: source.health,
        categoryKnown: known(sourceCode),
        pagesCovered: read ? 20 : 0,
        totalPages: read ? 178 : null,
        totalCount: read ? 5_321 : null,
        percent: read ? 11.2 : null,
        daysForFullPass: read && !stopped ? 15 : null,
        lastReadAt: read ? here.map((l) => l.lastSeen).toSorted().at(-1)! : null,
        lastFullPassAt: null,
        widerCode: null,
      }
    })
    return {
      code: place.seed.code,
      parentCode: place.parent?.seed.code ?? null,
      category: place.category,
      labelKa: place.seed.ka,
      labelEn: place.seed.en,
      size: place.size,
      mixed: place.below.some((x) => x.category !== place.category),
      sight: here.length > 0 ? 'partly' : 'notYet',
      listingCount: here.length,
      goodDealCount: here.filter((l) => l.valuation?.verdict === 'buy').length,
      checkFirstCount: here.filter((l) => l.valuation?.verdict === 'checkFirst').length,
      lastNewListingAt: here.map((l) => l.firstSeen).toSorted().at(-1) ?? null,
      rotationEnabled: !off.has(place.seed.code),
      sites,
    }
  })
}

// ---- what a customer means by a few words: the idea of SearchChoices.cs, shorter ----

const FILLERS = new Set(['i', 'want', 'to', 'buy', 'a', 'the', 'for', 'in', 'cheap', 'room', 'rooms'])

export function searchTree(text: string, catalog: CatalogDto): { choices: ProductQuery[]; codes: string[] } {
  const words = normalize(text).split(' ').filter((x) => x.length > 1 && !FILLERS.has(x))
  if (words.length === 0) return { choices: [], codes: [] }
  const nouns = (p: Place) => [p.seed.ka, p.seed.en, ...(p.seed.words ?? [])].flatMap((x) => normalize(x).split(' '))
  const names = (p: Place) => Object.entries(p.seed.names ?? {}).flatMap(([name, spellings]) => [name, ...spellings]).map(normalize)
  const isName = (p: Place, word: string) => names(p).includes(word)
  const hits = (p: Place) => words.filter((w) => isName(p, w) || nouns(p).some((n) => n.startsWith(w))).length
  const codes = places
    .filter((p) => hits(p) > 0)
    .toSorted((a, b) => hits(b) - hits(a))
    .slice(0, 8)
    .map((p) => p.seed.code)

  const choices: ProductQuery[] = []
  for (const place of places.filter((p) => words.some((w) => isName(p, w))).slice(0, 3)) {
    const filters: Record<string, FilterValue> = {}
    const fields = catalog.categories.find((c) => c.code === place.category)!.fields
    const rest = words.filter((word) => {
      if (place.category === 'cars' && /^(19|20)\d\d$/.test(word)) {
        filters.year = { min: Number(word), max: Number(word) }
        return false
      }
      for (const key of ['make', 'brand', 'model']) {
        const option = fields.find((x) => x.key === key)?.options.find((o) => normalize(o.value) === word)
        if (!option) continue
        filters[key] = { in: [option.value] }
        if (option.parentValue) filters.make = { in: [option.parentValue] }
        return false
      }
      return !nouns(place).includes(word)
    })
    if (rest.length > 0) filters.title = { contains: rest.join(' ') }
    choices.push({ categoryCode: place.seed.code, filters })
  }
  return { choices, codes }
}

// ---- checklists: the points of Checklists.cs that the screens need ----

const item = (code: string, labelKa: string, labelEn: string, url: string | null = null): ChecklistItemDto => ({ code, labelKa, labelEn, url, result: null, checkedAt: null })
const noPrepay = item('noPrepay', 'ნახვამდე ფულს არ ვრიცხავ', 'I send no money before I see it')

export function checklistFor(category: string, categoryCode: string | null): ChecklistItemDto[] {
  if (category === 'cars')
    return [
      item('vin', 'VIN კოდი მანქანაზე და საბუთებში ერთნაირია', 'The VIN on the car and in the papers is the same'),
      item('customs', 'განბაჟება შემოწმებულია', 'Customs clearance is checked', 'https://www.rs.ge'),
      item('mileage', 'გარბენი ჰგავს მანქანის მდგომარეობას', 'The mileage fits the condition of the car'),
      noPrepay,
    ]
  if (category === 'real_estate')
    return [
      item('owner', 'ამონაწერში მესაკუთრე ის არის, ვინც ყიდის', 'The owner in the registry extract is the person who sells', 'https://napr.gov.ge'),
      ...(categoryCode === 'land' ? [item('use', 'ვიცი, რისი აშენება შეიძლება', 'I know what may be built there', 'https://maps.gov.ge')] : [item('condition', 'რემონტის მდგომარეობა და ღირებულება ვიცი', 'I know the condition and what the repair will cost')]),
      noPrepay,
    ]
  if (categoryCode === 'tires' || categoryCode === 'rims') return [item('size', 'ზომა ჩემს მანქანას ერგება', 'The size fits the car'), item('count', 'ვიცი, ფასი ერთის არის თუ კომპლექტის', 'I know if the price is for one or for the set'), noPrepay]
  return [item('seen', 'ნივთი თვითონ ვნახე', 'I have seen the item myself'), item('defects', 'ნაკლი შევამოწმე', 'I have checked it for defects'), noPrepay]
}
