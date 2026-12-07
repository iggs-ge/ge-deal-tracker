import type { PriceFor, ShopAudience, ShopBlock, ShopKindDto, ShopTargetDto, ShopTargetInputDto } from '../api/types'
import type { Key } from '../i18n'
import { parseNumber, today } from './format'

export const kindPath = (code: string, filters: Record<string, string | null | undefined> = {}) => {
  const params = new URLSearchParams(Object.entries(filters).filter((x): x is [string, string] => Boolean(x[1])))
  return `/shops/kind/${code}${params.size ? `?${params}` : ''}`
}

/** The groups of shops of shop-sites.json, in its order. A test keeps both the same. */
export const SHOP_GROUPS = ['electronics', 'computers', 'furniture', 'building', 'fashion', 'beauty', 'toys', 'books', 'sport', 'bicycles', 'car', 'food', 'pets', 'garden']

/** Prices of all kinds. Offers only, when nothing else is said. */
export const PRICES = '/shops/offers'
export const ALL_PRICES = `${PRICES}?offers=0`

const PARTS: Record<string, Key> = { tree: 'newYear.tree', table: 'newYear.table', presents: 'newYear.presents', warm: 'newYear.warm' }
/** The name of a part of New Year. */
export const partKey = (code: string): Key => PARTS[code] ?? 'newYear.title'

/** Days between two days without a time zone. */
export const daysSince = (day: string, now = today()) => Math.round((Date.parse(now) - Date.parse(day)) / 86_400_000)

/** For whom clothes and shoes can be chosen. */
export const WHOM: ShopAudience[] = ['women', 'men', 'children']

/** Those that the customer can choose. */
export const PRICE_FOR: Exclude<PriceFor, 'notSaid'>[] = ['piece', 'kg', 'litre', 'm2', 'set']

/** What a person writes, and how it is stored. */
export const AMOUNT_UNITS = { l: ['l', 1], ml: ['l', 0.001], kg: ['kg', 1], g: ['kg', 0.001], piece: ['piece', 1] } as const
export type AmountUnit = keyof typeof AMOUNT_UNITS

export const toSize = (amount: number, unit: AmountUnit) => ({ sizeAmount: Number((amount * AMOUNT_UNITS[unit][1]).toPrecision(12)), sizeUnit: AMOUNT_UNITS[unit][0] as string })

/** "930 ml", "2 l", "10 pieces", as the server writes an amount (ShopSize.Text). Null for a size of clothes. */
export function parseSize(text: string) {
  const match = /^(\d+(?:\.\d+)?) (ml|l|g|kg|pieces?)$/.exec(text)
  return match && toSize(Number(match[1]), match[2].replace('pieces', 'piece') as AmountUnit)
}

/** The same the other way. */
export function sizeText(amount: number, unit: string) {
  const small = amount < 1 && (unit === 'l' || unit === 'kg')
  const number = Number((small ? amount * 1000 : amount).toFixed(3))
  return `${number} ${small ? (unit === 'l' ? 'ml' : 'g') : unit === 'piece' && number !== 1 ? 'pieces' : unit}`
}

/** The kind and everything above it, the highest first. */
export function pathOf(kinds: ShopKindDto[], code: string | null): ShopKindDto[] {
  const kind = kinds.find((k) => k.code === code)
  return kind ? [...pathOf(kinds, kind.parent), kind] : []
}

export const childrenOf = (kinds: ShopKindDto[], code: string | null) => kinds.filter((k) => k.parent === code)

/** Those with prices first, otherwise in the order of the tree. */
export const withPricesFirst = (kinds: ShopKindDto[]) => kinds.toSorted((a, b) => Number(b.priceCount > 0) - Number(a.priceCount > 0))

export const toTargetInput = (x: ShopTargetDto): ShopTargetInputDto => ({
  productId: x.productId,
  kindCode: x.kindCode,
  brand: x.brand,
  sizeAmount: x.sizeAmount,
  sizeUnit: x.sizeUnit,
  sizeName: x.sizeName,
  forWhom: x.forWhom,
  shopCode: x.shopCode,
  goodPrice: x.goodPrice,
  amount: x.amount,
  perUnit: x.perUnit,
  active: x.active,
  anyFall: x.anyFall,
  lookAgainDays: x.lookAgainDays,
  remindMonth: x.remindMonth,
})

/** One step up or down. */
export function moved(blocks: ShopBlock[], index: number, step: -1 | 1) {
  const next = [...blocks]
  ;[next[index], next[index + step]] = [next[index + step], next[index]]
  return next
}

export const CHECK_ANSWERS = ['right', 'other'] as const
export const EVIDENCE = ['otherShop', 'ownHistory', 'seenBefore'] as const
export const IDEA_SORTS = ['best', 'difference', 'pct', 'price'] as const

/** The filters of "Buy to resell" out of an address. The same for the page and for a saved search on Home. */
export function ideasQuery(get: (key: string) => string) {
  const amount = (key: string) => {
    const value = parseNumber(get(key))
    return value !== null && value > 0 && value <= 1_000_000 ? value : null
  }
  return {
    money: amount('money'), kind: get('kind') || null, evidence: EVIDENCE.find((x) => x === get('evidence')) ?? null, min: amount('min'),
    sort: IDEA_SORTS.find((x) => x === get('sort')) ?? 'best', page: Math.max(1, Math.trunc(Number(get('page'))) || 1),
  }
}

/** Where a purchase of this kind belongs, and whose costs count. The same as ResellIdeas.CategoryOf on the server. */
export function resaleCategory(kinds: ShopKindDto[], kind: string) {
  const top = pathOf(kinds, kind)[0]?.code ?? ''
  return ['tech', 'appliances'].includes(top) ? 'electronics' : top === 'car' ? 'parts' : 'general'
}

/** From 2 January on it is no news any more, but what is left is cheaper. */
export const newYearKey = (): Key => (today().slice(5) >= '01-02' && today().slice(5) < '02' ? 'newYear.leftovers' : 'newYear.title')

/** Words of titles in Georgian shops that many people want to hide, with what they mean. */
export const HIDDEN_WORDS = {
  alcohol: { ლუდი: 'hide.beer', ღვინო: 'hide.wine', არაყი: 'hide.vodka', ვისკი: 'hide.whisky', კონიაკი: 'hide.brandy' },
  tobacco: { სიგარეტი: 'hide.cigarettes', თამბაქო: 'hide.tobaccoWord' },
  pork: { ღორი: 'hide.porkWord', ბეკონი: 'hide.bacon', ლორი: 'hide.ham' },
  fur: { ბეწვი: 'hide.furWord', ტყავი: 'hide.leather' },
  pets: { ძაღლი: 'hide.dog', კატა: 'hide.cat' },
} satisfies Record<string, Record<string, Key>>

/** The host of an address on another site, or the whole address when it is not https. */
export function hostOf(address: string) {
  try {
    const url = new URL(address)
    return url.protocol === 'https:' ? url.host : address
  } catch {
    return address
  }
}

/** A path with its letters as they are: "/ka/მაცივრები" and not "%E1%83%9B…". Without the query, which only the reader needs, such as its "?page=1". */
export function addressPath(address: string) {
  try {
    const url = new URL(address)
    return decodeURIComponent(url.pathname)
  } catch {
    return address
  }
}

/** A price is current for 7 days (ShopQueries.CurrentDays). The last day on which one seen on this day still counts. */
export const currentUntil = (day: string) => new Date(Date.parse(day) + 7 * 86_400_000).toISOString().slice(0, 10)
