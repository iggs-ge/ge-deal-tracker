import type { CategoryDto, ListingAttributes, ListingSummaryDto, SnapshotDto } from '../api/types'
import type { Lang, Translate } from '../i18n'
import { optionLabel } from './filters'
import type { Format } from './format'

type Label = (item: { labelKa: string; labelEn: string }) => string

export interface Fact {
  key: string
  label: string
  value: string
}

/** Known attributes as label and value, in the order of the category's fields. */
export function attributeFacts(attributes: ListingAttributes, category: CategoryDto | undefined, t: Translate, f: Format, label: Label): Fact[] {
  const facts = (category?.fields ?? []).flatMap((field) => {
    const raw = attributes[field.key as keyof ListingAttributes]
    if (raw === null || raw === undefined) return []
    let value: string
    if (typeof raw === 'boolean') value = t(raw ? 'common.yes' : 'common.no')
    else if (typeof raw === 'string') value = optionLabel(field, raw, label, f)
    else if (field.key === 'year') value = String(raw)
    else if (field.key === 'floor' && attributes.totalFloors !== null) value = `${raw}/${attributes.totalFloors}`
    else value = `${f.num(raw, 1)}${field.unit ? ` ${f.unit(field.unit)}` : ''}`
    return [{ key: field.key, label: label(field), value }]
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
export function shortFacts(listing: ListingSummaryDto, category: CategoryDto | undefined, t: Translate, f: Format, label: Label): string[] {
  const facts = attributeFacts(listing.attributes, category, t, f, label)
  return (SHORT_FACTS[listing.category] ?? []).flatMap((key) => {
    const fact = facts.find((x) => x.key === key)
    if (!fact) return []
    if (key === 'floor') return [t('listing.floor', { n: fact.value })]
    if (key === 'quantity') return [t('listing.pieces', { n: fact.value })]
    return [fact.value]
  })
}

/**
 * What a listing is called here. Titles of property ads are nearly all the same text, so a flat is named by what differs:
 * "2-room flat, 61 m², Vake". Everything else keeps the title of the site.
 */
export function listingName(listing: ListingSummaryDto, category: CategoryDto | undefined, t: Translate, f: Format, label: Label): string {
  const { propertyType, rooms, district } = listing.attributes
  const type = category?.fields.find((x) => x.key === 'propertyType')
  if (listing.category !== 'real_estate' || !propertyType || !type || listing.areaM2 === null) return listing.title
  const kind = optionLabel(type, propertyType, label, f)
  const place = district ?? listing.city
  return [rooms === null ? kind : t('group.rooms', { rooms: f.num(rooms), type: kind.toLowerCase() }), f.area(listing.areaM2), place && f.place(place)].filter(Boolean).join(', ')
}

/** The server writes the names of kinds in English. The fixed words become the labels of the catalog; the rest is as the site writes it. */
export function groupName(name: string, category: CategoryDto | undefined, lang: Lang, t: Translate, f: Format): string {
  const parts = name.split(', ')
  if (lang === 'en') return category?.code === 'real_estate' ? parts.map(f.place).join(', ') : name
  const labels = new Map((category?.fields ?? []).flatMap((x) => x.options).map((o) => [o.value.replaceAll('_', ' '), o.labelKa]))
  const translated = (part: string) => {
    if (part === 'customs cleared') return t('group.cleared')
    if (part === 'customs not cleared') return t('group.notCleared')
    if (part === 'first floor') return t('group.firstFloor')
    if (part === 'low building') return t('group.lowBuilding')
    if (part === 'right-hand drive') return t('group.rightHand')
    if (part === 'number of pieces not said') return t('group.piecesNotSaid')
    const [, pieces] = /^(\d+) pieces?$/.exec(part) ?? []
    if (pieces) return t('group.pieces', { n: Number(pieces) })
    const [, rooms, type] = /^(\d+)-room (.+)$/.exec(part) ?? []
    if (rooms) return t('group.rooms', { rooms, type: labels.get(type) ?? type })
    const [, engine] = /^([\d.]+) l$/.exec(part) ?? []
    return engine ? t('group.engine', { engine }) : (labels.get(part) ?? part.replace('m²', f.unit('m²')))
  }
  return parts.map(translated).join(', ')
}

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
