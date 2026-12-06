import type { ShopKindDto, ShopSettings } from '../api/types'
import { parseNumber } from './format'
import { pathOf } from './shops'

export const ORDERS = ['best', 'unit', 'price', 'ends', 'difference', 'discount'] as const
export type Order = (typeof ORDERS)[number]
export const MAX_PRICE = 1_000_000
/** Stands between several brands or shops in the address, as the server reads them. */
export const OR = '|'
export const several = (value: string) => value.split(OR).filter(Boolean)

/** People like other orders for food than for clothes. */
export const groupOf = (kinds: ShopKindDto[], kind: ShopKindDto | undefined) => {
  const top = kind && pathOf(kinds, kind.code)[0]?.code
  return top === 'food' || top === 'household' ? 'food' : top === 'fashion' ? 'clothes' : 'rest'
}

/** What a list shows, from its address and from what the customer likes. The same for the page and for a saved search on Home. */
export function priceFilters(
  get: (key: string) => string,
  { kind, part, validOn, offers, kinds, settings }: { kind?: ShopKindDto; part?: string; validOn?: string; offers?: boolean; kinds: ShopKindDto[]; settings: ShopSettings | undefined },
) {
  const chosen = kind ?? kinds.find((k) => k.code === get('kind'))
  const collection = !kind && !get('q')
  const own = kind?.sized ? (settings?.sizes ?? []).filter((x) => x.type === kind.sized && x.names.length > 0) : []
  const sizeInUse = get('size') === 'any' ? '' : get('size') || (own.length > 0 ? 'my' : '')
  const offersOnly = offers ? get('offers') !== '0' : get('offers') === '1'
  const all = get('mine') === '0'
  const amount = (key: 'min' | 'max') => {
    const value = parseNumber(get(key))
    return value !== null && value > 0 && value <= MAX_PRICE ? value : null
  }
  const [min, max] = [amount('min'), amount('max')]
  const normal: Order = chosen?.unit ? 'unit' : 'best'
  const liked = settings?.orders.find((x) => x.group === groupOf(kinds, chosen))
  const possible = (wanted: string | null | undefined) => ORDERS.find((x) => x === wanted && (x !== 'unit' || chosen?.unit))
  const order = possible(get('order')) ?? possible(liked?.order) ?? normal
  const page = Math.max(1, Math.trunc(Number(get('page'))) || 1)
  return {
    chosen, collection, ownSizes: [...new Set(own.flatMap((x) => x.names))].join(', '), sizeInUse, offersOnly, all, min, max, order, normal, full: liked?.full ?? false,
    query: {
      kind: chosen?.code, part, q: get('q').trim(), shop: get('shop'), brand: get('brand'), size: sizeInUse, for: get('for'), priceFor: get('priceFor'), min, max,
      offers: offersOnly || null, validOn: validOn && get('valid') ? validOn : null, mine: collection ? !all : null, order, page,
    },
  }
}
