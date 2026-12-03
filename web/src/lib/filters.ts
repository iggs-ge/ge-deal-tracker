import type { CategoryDto, FieldDto, FilterValue, OptionDto } from '../api/types'
import type { Translate } from '../i18n'
import type { Format } from './format'

export type Filters = Record<string, FilterValue>
type Label = (item: { labelKa: string; labelEn: string }) => string

const PLACES = new Set(['city', 'district'])

export const optionLabel = (field: FieldDto, value: string, label: Label, f: Format) => {
  const option = field.options.find((o) => o.value === value)
  const text = option ? label(option) : value
  return PLACES.has(field.key) ? f.place(text) : text
}

/** Options that fit the chosen parent values (models of the chosen makes). */
export function optionsFor(field: FieldDto, filters: Filters): OptionDto[] {
  const parents = field.parentKey ? filters[field.parentKey]?.in : null
  if (!parents?.length) return field.options
  return field.options.filter((o) => !o.parentValue || parents.includes(o.parentValue))
}

const isEmpty = (value: FilterValue) =>
  !value.in?.length && value.min == null && value.max == null && value.is == null && !value.contains?.trim()

/** Sets or clears one filter. Values that no longer fit a changed parent (a Toyota model after choosing BMW) are removed. */
export function setFilter(filters: Filters, key: string, value: FilterValue, category: CategoryDto): Filters {
  let next: Filters = { ...filters, [key]: value }
  if (isEmpty(value)) delete next[key]
  for (const child of category.fields.filter((f) => f.parentKey === key)) {
    const chosen = next[child.key]?.in ?? []
    const allowed = new Set(optionsFor(child, next).map((o) => o.value))
    const known = new Set(child.options.map((o) => o.value))
    const kept = chosen.filter((v) => allowed.has(v) || !known.has(v))
    if (kept.length < chosen.length) next = setFilter(next, child.key, { in: kept }, category)
  }
  return next
}

/** True when a range has its limits the wrong way round. */
export const isReversed = (value?: FilterValue) => value?.min != null && value.max != null && value.min > value.max

/** One readable line per filter, in the order of the category's fields. */
export function describeFilters(filters: Filters, category: CategoryDto, t: Translate, f: Format, label: Label) {
  return category.fields.flatMap((field) => {
    const value = filters[field.key]
    if (!value || isEmpty(value)) return []
    return [{ key: field.key, label: label(field), text: describeValue(field, value, t, f, label) }]
  })
}

function describeValue(field: FieldDto, value: FilterValue, t: Translate, f: Format, label: Label) {
  if (field.type === 'multi') return (value.in ?? []).map((v) => optionLabel(field, v, label, f)).join(', ')
  if (field.type === 'bool') return t(value.is ? 'common.yes' : 'common.no')
  if (field.type === 'text') return `“${value.contains}”`
  const show = (n: number) =>
    field.type === 'price' ? f.money(n, value.currency ?? 'GEL') : `${field.key === 'year' ? n : f.num(n, 1)}${field.unit ? ` ${f.unit(field.unit)}` : ''}`
  if (value.min != null && value.max != null) return value.min === value.max ? show(value.min) : `${show(value.min)}–${show(value.max)}`
  return value.min != null ? t('filter.from', { value: show(value.min) }) : t('filter.upTo', { value: show(value.max!) })
}
