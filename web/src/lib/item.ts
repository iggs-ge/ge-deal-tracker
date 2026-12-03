import type { CategoryDto, CategoryNodeDto, DealCheckInputDto, FieldDto, ListingAttributes, ProductQuery } from '../api/types'
import type { Filters } from './filters'
import { fieldsFor, PROPERTY_TYPE } from './products'

/** What the customer says about one item. The price is still missing while they type. */
export interface ItemDraft extends Omit<DealCheckInputDto, 'price' | 'url' | 'vin' | 'costs'> {
  price: number | null
}

export const noAttributes: ListingAttributes = {
  make: null,
  model: null,
  year: null,
  engine: null,
  fuel: null,
  gearbox: null,
  mileage: null,
  customsCleared: null,
  rightHandDrive: null,
  propertyType: null,
  district: null,
  rooms: null,
  floor: null,
  totalFloors: null,
  buildingStatus: null,
  partType: null,
  subcategory: null,
  brand: null,
  storageGb: null,
  condition: null,
  size: null,
  quantity: null,
}

/** Fields that describe the item itself, not the offer. */
export const itemFields = (node: CategoryNodeDto, category: CategoryDto): FieldDto[] =>
  fieldsFor(node.code, category).filter((x) => !['price', 'sellerType', 'title'].includes(x.key))

const NEEDED: Record<string, string[]> = {
  cars: ['make', 'model', 'year', 'fuel'],
  real_estate: ['propertyType', 'city', 'district', 'area'],
  electronics: ['brand', 'model', 'condition'],
  parts: ['partType', 'make', 'model'],
}

/** Without these nothing can be compared (docs/TECHNICAL.md, section 7.1). */
export const isNeeded = (key: string, node: CategoryNodeDto) =>
  Boolean(NEEDED[node.category]?.includes(key)) || (node.code === 'flats' && ['rooms', 'floor', 'totalFloors'].includes(key))

const DECIDING: Record<string, string[]> = { cars: ['engine', 'gearbox', 'customsCleared'], parts: ['condition'], general: ['condition', 'size'] }

/** Fields the customer left empty although similar ones cost more or less because of them (docs/TECHNICAL.md, section 7.1). */
export function missingDetails(node: CategoryNodeDto, category: CategoryDto, { attributes }: Pick<ItemDraft, 'attributes'>): FieldDto[] {
  const deciding = ['phones', 'tablets', 'laptops'].includes(node.code) ? ['storageGb'] : (DECIDING[node.category] ?? [])
  return itemFields(node, category).filter(
    (x) => deciding.includes(x.key) && (attributes[x.key as keyof ListingAttributes] ?? null) === null && !(x.key === 'engine' && attributes.fuel === 'electric'),
  )
}

export const asksQuantity = (category: string) => category === 'electronics' || category === 'parts' || category === 'general'

/** One tire and a set of four are both usual, so for these nobody may guess. */
export function needsQuantity(node: CategoryNodeDto, nodes: CategoryNodeDto[]): boolean {
  if (node.code === 'tires' || node.code === 'rims') return true
  const parent = nodes.find((x) => x.code === node.parentCode)
  return parent ? needsQuantity(parent, nodes) : false
}

type Value = string | number | boolean | null

export function getValue(draft: ItemDraft, key: string): Value {
  if (key === 'city') return draft.city
  if (key === 'area') return draft.areaM2
  return draft.attributes[key as keyof ListingAttributes]
}

export function setValue(draft: ItemDraft, key: string, value: Value): ItemDraft {
  if (key === 'city') return { ...draft, city: value as string | null }
  if (key === 'area') return { ...draft, areaM2: value as number | null }
  return { ...draft, attributes: { ...draft.attributes, [key]: value } }
}

/** The item as a choice, for its name and for options that depend on others (the models of a make). */
export function toQuery(draft: ItemDraft, category: CategoryDto): ProductQuery {
  const filters: Filters = {}
  for (const field of category.fields) {
    const value = getValue(draft, field.key) ?? null
    if (value === null) continue
    filters[field.key] = typeof value === 'string' ? { in: [value] } : typeof value === 'boolean' ? { is: value } : { min: value, max: value }
  }
  return { categoryCode: draft.categoryCode, filters }
}

/** The thing that was checked, without its price. Only goods have a title of their own, the others are named by their fields. */
export const fromCheck = ({ categoryCode, title, attributes, city, areaM2, currency }: DealCheckInputDto): ItemDraft => ({ categoryCode, title, attributes, city, areaM2, price: null, currency })

/** The next one of the same kind. What every single item has for itself is asked again: a wrong area makes a wrong price per m². */
export const nextOfKind = (draft: ItemDraft): ItemDraft => ({ ...draft, price: null, areaM2: null, attributes: { ...draft.attributes, mileage: null, floor: null, totalFloors: null } })

/** Takes over what a choice says about exactly one item: "Prius" and "2016", but not "2015 to 2018". */
export function fromQuery({ categoryCode, filters }: ProductQuery, node: CategoryNodeDto, category: CategoryDto): ItemDraft {
  let draft: ItemDraft = {
    categoryCode,
    title: node.category === 'general' ? (filters.title?.contains ?? '') : '',
    attributes: { ...noAttributes, propertyType: PROPERTY_TYPE[node.code] ?? null },
    city: null,
    areaM2: null,
    price: null,
    currency: node.category === 'cars' || node.category === 'real_estate' ? 'USD' : 'GEL',
  }
  for (const field of itemFields(node, category)) {
    const value = filters[field.key]
    if (!value) continue
    if (value.in?.length === 1) draft = setValue(draft, field.key, value.in[0])
    else if (value.min != null && value.min === value.max) draft = setValue(draft, field.key, value.min)
    else if (value.is != null) draft = setValue(draft, field.key, value.is)
  }
  return draft
}
