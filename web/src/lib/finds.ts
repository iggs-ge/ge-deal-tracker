import type { FindFilterDto, FindsDto, ShopCondition } from '../api/types'
import { parseNumber } from './format'
import { MAX_PRICE, OR, several } from './priceFilters'

/** "f.memory=256" in the address and for the server. */
export const FACT = 'f.'
/** A fact that a good does not say. */
export const NOT_SAID = '?'

/** In this order on the page. New, opened and used are shown when nothing is chosen, as the server does. */
export const CONDITIONS: ShopCondition[] = ['new', 'opened', 'used', 'notSaid', 'copy', 'ad', 'auction']
const NORMAL: ShopCondition[] = ['new', 'opened', 'used']

export const FIND_ORDERS = ['best', 'price', 'unit', 'difference', 'discount', 'ends'] as const

/** Old addresses of a kind with these filters are answered by the list of offers, which knows them. */
export const OFFER_FILTERS = ['offers', 'valid', 'priceFor', 'mine', 'part']

export const conditionsOf = (value: string): ShopCondition[] => {
  const chosen = several(value).filter((x): x is ShopCondition => CONDITIONS.includes(x as ShopCondition))
  return chosen.length > 0 ? chosen : NORMAL
}

/** The conditions after one is switched. Back to nothing in the address when it is the normal choice. */
export function toggleCondition(value: string, condition: ShopCondition): string {
  const now = conditionsOf(value)
  const next = now.includes(condition) ? now.filter((x) => x !== condition) : [...now, condition]
  const ordered = CONDITIONS.filter((x) => next.includes(x))
  return ordered.length === 0 || ordered.join(OR) === NORMAL.join(OR) ? '' : ordered.join(OR)
}

/** What /finds is asked, from the address. `kind` of the route wins over the one of the address. */
export function findQuery(params: URLSearchParams, kind: string | null, mySizes: boolean) {
  const get = (key: string) => params.get(key) ?? ''
  const amount = (key: string) => {
    const value = parseNumber(get(key))
    return value !== null && value > 0 && value <= MAX_PRICE ? value : null
  }
  const size = get('size') === 'any' ? '' : get('size') || (mySizes ? 'my' : '')
  const query: Record<string, string | number | boolean | null> = {
    q: get('q').trim() || null,
    kind: kind ?? (get('kind') || null),
    condition: get('condition') || null,
    brand: get('brand') || null,
    shop: get('shop') || null,
    min: amount('min'),
    max: amount('max'),
    size: size || null,
    for: get('for') || null,
    order: FIND_ORDERS.find((x) => x === get('order')) ?? null,
    old: get('old') === '1' || null,
    page: Math.max(1, Math.trunc(Number(get('page'))) || 1),
  }
  for (const [key, value] of params) if (key.startsWith(FACT) && value) query[key] = value
  return query
}

/** The same search as the address that the server reads ("q=iphone&kind=phones&page=1"), for "Update now". */
export const findText = (query: ReturnType<typeof findQuery>) =>
  new URLSearchParams(Object.entries(query).flatMap(([key, value]) => (value === null || value === '' ? [] : [[key, String(value)]]))).toString()

/** "128-512", "128-", or one value. From and to are values that exist. */
export const rangeOf = (value: string) => {
  const [from = '', to = ''] = value.includes('-') && !value.startsWith('-') ? value.split('-') : [value, value]
  return { from, to }
}
export function toRange(from: string, to: string, values: FindFilterDto['values']): string {
  if (!from && !to) return ''
  if (from && from === to) return from
  // The server has no "up to": the smallest value that exists is the beginning.
  const lowest = values.map((x) => Number(x.value)).filter(Number.isFinite).toSorted((a, b) => a - b)[0]
  return `${from || (lowest ?? 0)}-${to}`
}

/** A fact in the address, with or without the goods that do not say it. */
export const withNotSaid = (value: string, on: boolean) => {
  const rest = several(value).filter((x) => x !== NOT_SAID)
  return (on ? [...rest, NOT_SAID] : rest).join(OR)
}

/**
 * Takes a filter away that the server read in the words. The words without it stay as words, and the other filters it read become filters
 * of the address, so the answer stays the same except for this one.
 */
export function withoutUnderstood(data: Pick<FindsDto, 'understood' | 'words'>, filter: string): Record<string, string> {
  const changes: Record<string, string> = { q: data.words }
  for (const x of data.understood) if (x.filter !== filter && x.filter !== 'kind') changes[x.filter] = x.value
  // The address holds one kind. Words read as several kinds leave it empty: the answer gets wider, never narrower.
  const kinds = data.understood.filter((x) => x.filter === 'kind' && filter !== 'kind')
  if (kinds.length === 1) changes.kind = kinds[0].value
  return changes
}

/** Facts of the kind that come first, and the others under "More". The server sends them in the order of the data file. */
export const MAIN_FACTS = 2
