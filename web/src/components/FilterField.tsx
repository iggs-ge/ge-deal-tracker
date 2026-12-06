import { useState } from 'react'
import type { CategoryDto, FieldDto, FilterValue } from '../api/types'
import { useI18n } from '../i18n'
import { isReversed, optionLabel, optionsFor, wellKnown, type Filters } from '../lib/filters'
import { useDomain } from './domain'
import { MultiPicker, NumberField, Segmented, SelectField, TextField } from './forms'

/** The values of a field as they are shown. The same value stands only once. Where we have seen few, well-known ones follow. */
export const choices = (field: FieldDto, filters: Filters, category: string) => [
  ...new Map([...optionsFor(field, filters).map((o) => ({ value: o.value, label: optionLabel(field, o.value) })), ...(wellKnown(category, field.key) ?? [])].toReversed().map((o) => [o.value, o])).values(),
].toReversed()

/** One input per field type. The catalog decides which fields a category has. */
export function FilterField({
  field,
  filters,
  sites,
  category,
  onChange,
}: {
  field: FieldDto
  filters: Filters
  /** Sites that are read here. The field says when one of them does not give all values. */
  sites: string[]
  category: string
  onChange: (value: FilterValue) => void
}) {
  const { t } = useI18n()
  const domain = useDomain()
  const name = field.label
  const value = filters[field.key] ?? {}
  // Kept here too: a currency without a limit is not a filter yet.
  const [currency, setCurrency] = useState(value.currency ?? 'GEL')

  if (field.type === 'multi') {
    const known = choices(field, filters, category)
    const incompleteOn = domain.siteNames(sites.filter((code) => field.incompleteOn.includes(code)))
    return (
      <MultiPicker
        label={name}
        values={value.in ?? []}
        onChange={(values) => onChange({ in: values })}
        options={known}
        hint={known.length === 0 ? t('filter.freeText') : incompleteOn ? t('filter.incomplete', { sites: incompleteOn }) : undefined}
      />
    )
  }
  if (field.type === 'text') {
    return <TextField label={t('filter.title')} value={value.contains ?? ''} onChange={(contains) => onChange({ contains })} />
  }
  if (field.type === 'bool') {
    return (
      <div>
        <p className="mb-1 text-sm font-medium">{name}</p>
        <Segmented
          label={name}
          value={value.is == null ? '' : String(value.is)}
          onChange={(choice) => onChange({ is: choice === '' ? null : choice === 'true' })}
          options={[
            { value: '', label: t('common.any') },
            { value: 'true', label: t('common.yes') },
            { value: 'false', label: t('common.no') },
          ]}
        />
      </div>
    )
  }

  const isPrice = field.type === 'price'
  // The currency stands below the price: six digits need the room.
  const unit = field.unit ?? undefined
  const extra = isPrice ? { currency } : {}
  return (
    <fieldset>
      <legend className="mb-1 text-sm font-medium">{name}</legend>
      <div className="flex items-start gap-2">
        <NumberField hideLabel label={`${name}: ${t('filter.min')}`} placeholder={t('filter.min')} value={value.min ?? null} min={0} unit={unit} onChange={(min) => onChange({ ...value, ...extra, min })} />
        <NumberField hideLabel label={`${name}: ${t('filter.max')}`} placeholder={t('filter.max')} value={value.max ?? null} min={0} unit={unit} onChange={(max) => onChange({ ...value, ...extra, max })} />
      </div>
      {isPrice && (
        <div className="mt-2 w-24">
          <SelectField
            hideLabel
            label={t('filter.currency')}
            value={currency}
            onChange={(next) => {
              setCurrency(next)
              onChange({ ...value, currency: next })
            }}
            options={[
              { value: 'GEL', label: 'GEL' },
              { value: 'USD', label: 'USD' },
            ]}
          />
        </div>
      )}
      {isReversed(value) && <p className="mt-1 text-sm text-bad">{t('filter.reversed')}</p>}
    </fieldset>
  )
}

export const hasReversed = (filters: Filters, category: CategoryDto) => category.fields.some((x) => isReversed(filters[x.key]))
