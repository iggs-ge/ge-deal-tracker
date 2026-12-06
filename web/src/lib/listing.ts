import type { CategoryDto, CategoryNodeDto, ListingAttributes, ListingSummaryDto, SnapshotDto } from '../api/types'
import type { Translate } from '../i18n'
import { optionLabel } from './filters'
import type { Format } from './format'
import { romanize } from './latin'

export interface Fact {
  key: string
  label: string
  value: string
}

/** Known attributes as label and value, in the order of the category's fields. */
export function attributeFacts(attributes: ListingAttributes, category: CategoryDto | undefined, t: Translate, f: Format): Fact[] {
  // The subcategory says the same as the place, in the words of the site.
  const facts = (category?.fields ?? []).filter((x) => x.key !== 'subcategory').flatMap((field) => {
    const raw = attributes[field.key as keyof ListingAttributes]
    if (raw === null || raw === undefined) return []
    let value: string
    if (typeof raw === 'boolean') value = t(raw ? 'common.yes' : 'common.no')
    else if (typeof raw === 'string') value = optionLabel(field, raw)
    else if (field.key === 'year') value = String(raw)
    else if (field.key === 'floor' && attributes.totalFloors !== null) value = `${raw}/${attributes.totalFloors}`
    else value = `${f.num(raw, 1)}${field.unit ? ` ${field.unit}` : ''}`
    return [{ key: field.key, label: field.label, value }]
  })
  if (attributes.quantity !== null) facts.push({ key: 'quantity', label: t('item.quantity'), value: f.num(attributes.quantity) })
  return facts
}

/** "Fuel: Hybrid", everything that is not in the name already. */
export const detailFacts = (...args: Parameters<typeof attributeFacts>): string[] =>
  attributeFacts(...args)
    .filter((x) => !['make', 'model', 'brand', 'propertyType'].includes(x.key))
    .map((x) => `${x.label}: ${x.value}`)

const SHORT_FACTS: Record<string, string[]> = {
  cars: ['year', 'mileage', 'engine', 'fuel'],
  real_estate: ['floor', 'buildingStatus'],
  electronics: ['storageGb', 'condition', 'quantity'],
  parts: ['partType', 'condition', 'quantity'],
  general: ['size', 'condition', 'quantity'],
}

/** The few facts that identify a listing in a list. */
export function shortFacts(listing: ListingSummaryDto, category: CategoryDto | undefined, t: Translate, f: Format): string[] {
  const facts = attributeFacts(listing.attributes, category, t, f)
  return (SHORT_FACTS[listing.category] ?? []).flatMap((key) => {
    const fact = facts.find((x) => x.key === key)
    if (!fact) return []
    if (key === 'floor') return [t('listing.floor', { n: fact.value })]
    if (key === 'quantity') return [t('listing.pieces', { n: fact.value })]
    return [fact.value]
  })
}

/**
 * "მაცივრები" is also "მაცივარი" in a title: without its ending, and with the vowel that the plural loses. A place can hold other things too
 * (a case among the phones), so a title without any of these words is only "something in" it.
 */
const nouns = (georgian: string) =>
  georgian
    .split(/, | და /)
    .map((part) => part.split(' ').at(-1)!.replace(/(ები|ი|ა)$/, ''))
    .filter((noun) => noun.length >= 3)
    .map((noun) => noun.replace(/([^აეიოუ])([ლმნრ])$/, '$1[აეო]?$2'))

/**
 * What a listing is called: "2-room flat, 61 m², Vake". Other things keep a title in Latin letters, the rest is named by its category, make,
 * model and size. The same rules as src/GeDeals.Core/Catalog/ListingName.cs.
 */
export function listingName({ category: code, categoryCode, title, city, areaM2, attributes: a }: ListingSummaryDto, nodes: CategoryNodeDto[], category: CategoryDto | undefined, t: Translate, f: Format): string {
  const type = category?.fields.find((x) => x.key === 'propertyType')
  if (code === 'real_estate' && a.propertyType && type && areaM2 !== null) {
    const home = optionLabel(type, a.propertyType)
    return [a.rooms === null ? home : t('group.rooms', { rooms: f.num(a.rooms), type: home.toLowerCase() }), f.area(areaM2), romanize(a.district ?? city ?? '')].filter(Boolean).join(', ')
  }
  if (!/[^\P{L}A-\u024F]/u.test(title)) return title
  const product = romanize([a.make ?? a.brand, a.model, a.year].filter(Boolean).join(' '))
  const place = nodes.find((x) => x.code === categoryCode)
  const isNamed = (words: string[]) => words.some((word) => new RegExp(word).test(title))
  let kind = category?.label ?? code
  if (place && place.code !== 'other') {
    const own = nouns(place.labelKa)
    const named = product || !['electronics', 'general'].includes(code) ? [] : nodes.filter((x) => x.parentCode === place.code && isNamed(nouns(x.labelKa).filter((word) => !own.includes(word))))
    // Several things in one ad are not one of them.
    const inside = named.length === 1 && !/გარნიტურ|კომპლექტ|სამეულ/.test(title) ? named[0] : undefined
    kind = inside || product || !['electronics', 'general'].includes(code) || isNamed(own) ? (inside ?? place).label : t('listing.something', { kind: place.label })
  }
  return [code === 'cars' && product ? '' : kind, product, a.size, a.storageGb && `${a.storageGb} GB`].filter(Boolean).join(', ')
}

/** The title of the site, where the name above does not tell one ad from another. Homes are told apart by their area and place. */
export const siteTitle = ({ category, title, areaM2, attributes }: ListingSummaryDto, name: string) =>
  name === title || (category === 'real_estate' && attributes.propertyType && areaM2 !== null) ? null : title

export interface PricePoint {
  time: number
  price: number | null
}

/** Asking price over time in one currency. The last known price holds until the listing was last seen. */
export function priceSeries(snapshots: SnapshotDto[], lastSeen: string, currency: 'GEL' | 'USD'): PricePoint[] {
  const points = snapshots
    .filter((s) => s.status === 'active')
    .map((s) => ({ time: new Date(s.seenAt).getTime(), price: currency === 'USD' ? s.priceUsd : s.priceGel }))
    .toSorted((a, b) => a.time - b.time)
  const last = points.at(-1)
  const end = new Date(lastSeen).getTime()
  return last && end > last.time ? [...points, { time: end, price: last.price }] : points
}

/** Positions from 0 to 100 on one price line, with some air at both ends. */
export function rulerPositions<K extends string>(values: Partial<Record<K, number | null>>): Partial<Record<K, number>> {
  const known = Object.entries(values).filter((entry): entry is [K, number] => typeof entry[1] === 'number')
  if (known.length === 0) return {}
  const numbers = known.map(([, value]) => value)
  const low = Math.min(...numbers)
  const high = Math.max(...numbers)
  const span = high - low || high || 1
  const start = low - span * 0.15
  return Object.fromEntries(known.map(([key, value]) => [key, ((value - start) / (span * 1.3)) * 100])) as Partial<Record<K, number>>
}

/** Only web addresses may become links. */
export const isWebUrl = (url: string) => /^https?:\/\//i.test(url)
