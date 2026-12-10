import type { ShopAudience, ShopTargetDto, ShopTargetInputDto } from '../api/types'
import { OR } from './priceFilters'
import { WHOM } from './shops'

/** What a tracked line can hold of a list: one kind, with one brand, shop, size and for whom (`ShopTargetInputDto`). The size is as the address has it. */
export interface ListTarget {
  kindCode: string
  brand: string | null
  shopCode: string | null
  size: string | null
  forWhom: ShopAudience | null
}

/** Parts of an address that change only how a list is shown, not what is in it. */
const SHOWN = ['order', 'page']
const HELD = ['brand', 'shop', 'size', 'for']

/**
 * The tracked line that a saved search can be, or null (docs/PLAN_0.12.md, section 6, finding 13): a shop list of one kind (`/shops/kind/:code`, or
 * `/shops/find` with `kind` and no words) whose filters are only brand, shop, size and for whom, each with one value. Everything else is a search a line
 * cannot hold: words, prices, offers, second-hand and resell lists.
 */
export function targetOf(path: string): ListTarget | null {
  const url = new URL(path, 'http://app')
  const query = url.searchParams
  const kind = /^\/shops\/kind\/([^/]+)$/.exec(url.pathname)?.[1] ?? (url.pathname === '/shops/find' ? query.get('kind') : null)
  if (!kind) return null
  if ([...query.keys()].some((key) => !HELD.includes(key) && !SHOWN.includes(key) && !(key === 'kind' && url.pathname === '/shops/find'))) return null
  const one = (key: string) => {
    const value = query.get(key)?.trim() ?? ''
    return value === '' ? null : value
  }
  if (HELD.some((key) => one(key)?.includes(OR))) return null
  const size = one('size')
  // "My sizes" are several sizes; "any" is none.
  if (size === 'my') return null
  const forWhom = one('for')
  if (forWhom !== null && !WHOM.includes(forWhom as ShopAudience)) return null
  return { kindCode: decodeURIComponent(kind), brand: one('brand'), shopCode: one('shop'), size: size === 'any' ? null : size, forWhom: forWhom as ShopAudience | null }
}

/** What a tracked line of a kind holds. */
type Line = Partial<Pick<ShopTargetInputDto, 'kindCode' | 'brand' | 'shopCode' | 'sizeName' | 'sizeAmount' | 'sizeUnit' | 'forWhom'>>

const same = (a: string | number | null | undefined, b: string | number | null | undefined) => String(a ?? '').toLowerCase() === String(b ?? '').toLowerCase()

/** The tracked line of a kind that holds the same things, if there is one: a second one would send each message twice (review of 0.12, round 2). */
export function lineFor(targets: ShopTargetDto[] | undefined, line: Line): ShopTargetDto | undefined {
  return targets?.find(
    (x) =>
      x.productId === null &&
      same(x.kindCode, line.kindCode) &&
      same(x.brand, line.brand) &&
      same(x.shopCode, line.shopCode) &&
      same(x.sizeName, line.sizeName) &&
      same(x.sizeAmount, line.sizeAmount) &&
      same(x.sizeUnit, line.sizeUnit) &&
      same(x.forWhom, line.forWhom),
  )
}
