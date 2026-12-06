import type { CategoryDto, CategoryNodeDto, FieldDto, ProductQuery } from '../api/types'
import type { Translate } from '../i18n'
import { describeFilters, type Filters } from './filters'
import type { Format } from './format'
import { normalize } from './latin'

/** The address of a product page holds the whole choice, so it can be kept and shared. */
export function productPath({ categoryCode, filters }: ProductQuery) {
  const params = new URLSearchParams({ c: categoryCode })
  if (Object.keys(filters).length > 0) params.set('f', JSON.stringify(filters))
  return `/products?${params}`
}

/** "Check a price" with what is already known about the product. */
export const checkPath = (query: ProductQuery) => productPath(query).replace('/products', '/check')

/** A place that holds different kinds of things has no product page: it shows what is inside. */
export const nodePath = (node: CategoryNodeDto, filters: Filters = {}) =>
  node.mixed ? `/categories/${node.code}` : productPath({ categoryCode: node.code, filters })

/** The filters of an address. Somebody may have changed it by hand. */
export function readFilters(text: string | null): Filters {
  try {
    const value: unknown = JSON.parse(text || '{}')
    return value && typeof value === 'object' && !Array.isArray(value) ? (value as Filters) : {}
  } catch {
    return {}
  }
}

/** Places for one type of property. The type is decided there, so nobody is asked for it again. */
export const PROPERTY_TYPE: Record<string, string> = { flats: 'flat', houses: 'house', cottages: 'cottage', land: 'land', commercial: 'commercial', hotels: 'hotel' }

const NOT_THERE: Record<string, string[]> = {
  land: ['rooms', 'floor', 'buildingStatus'],
  houses: ['floor'],
  cottages: ['floor'],
  commercial: ['rooms'],
  hotels: ['rooms', 'floor'],
}

/** The fields that make sense at this place. The place itself already says the subcategory and the type of property. */
export const fieldsFor = (nodeCode: string, category: CategoryDto): FieldDto[] =>
  category.fields.filter(
    (x) => x.key !== 'subcategory' && !(x.key === 'propertyType' && PROPERTY_TYPE[nodeCode]) && !NOT_THERE[nodeCode]?.includes(x.key),
  )

/**
 * A word for the titles of a wider category, in Latin letters: "skam" is in სკამები and in სკამი. Empty where the word changes inside
 * (სავარძლები, სავარძელი).
 */
export const titleWord = (node: CategoryNodeDto | undefined) => normalize(/^(\S*[აეიოუ][^\sაეიოუ])ები$/.exec(node?.labelKa ?? '')?.[1] ?? '')

/** What a choice is called ("Toyota Prius 2016", "Flats, Vake, 2 rooms") and the filters that are not in the name. */
export function queryName(query: ProductQuery, node: CategoryNodeDto, category: CategoryDto | undefined, t: Translate, f: Format, nodes: CategoryNodeDto[] = []) {
  const all = category ? describeFilters(query.filters, { ...category, fields: fieldsFor(node.code, category) }, t, f) : []
  const title = query.filters.title?.contains ?? ''
  const alone = node.category === 'cars' || node.category === 'electronics'
  // Nobody has to read "skam" where it stands for chairs.
  const inside = title && nodes.find((x) => x.parentCode === node.code && titleWord(x) === title)?.label
  const text = (key: string) => (key === 'title' ? (inside ? (alone ? inside : inside.toLowerCase()) : title) : (all.find((x) => x.key === key)?.text ?? ''))
  const kind = node.label
  const inName = new Set(
    node.category === 'real_estate' ? ['district', 'rooms', ...(query.filters.district ? [] : ['city'])] : ['partType', 'make', 'brand', 'model', 'title', ...(node.category === 'cars' ? ['year'] : [])],
  )
  const words =
    node.category === 'real_estate'
      ? [text('district') || text('city'), text('rooms') && t('listing.rooms', { n: text('rooms') })].filter(Boolean).join(', ')
      : [text('partType'), text('make'), text('brand'), text('model'), text('title'), node.category === 'cars' ? text('year') : ''].filter(Boolean).join(' ')
  return { name: !words ? kind : alone ? words : `${kind}, ${words}`, kind, rest: all.filter((x) => !inName.has(x.key)) }
}

/** What the customer calls it in the watch list: the name and everything else that was chosen. */
export function fullName(...args: Parameters<typeof queryName>) {
  const { name, rest } = queryName(...args)
  return [name, ...rest.map((x) => `${x.label} ${x.text}`)].join(', ').slice(0, 200)
}
