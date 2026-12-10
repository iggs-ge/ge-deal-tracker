import { useState, type ReactNode } from 'react'
import { useSearch } from '../api/hooks'
import type { CategoryDto, CategoryNodeDto, FieldDto } from '../api/types'
import { useI18n } from '../i18n'
import { asksQuantity, getValue, isNeeded, itemFields, needsQuantity, setValue, toQuery, type ItemDraft } from '../lib/item'
import { optionsFor } from '../lib/filters'
import { useDraft } from '../lib/useParams'
import { useDomain } from './domain'
import { choices } from './FilterField'
import { MultiPicker, NumberField, Segmented, SelectField, TextField } from './forms'

/** Which kind of thing it is. Only places with fields of their own can be chosen. The search knows more words: "prius", "ბინა". */
export function PlacePicker({ value, onChange }: { value: string; onChange: (code: string) => void }) {
  const { t } = useI18n()
  const { nodes } = useDomain()
  const [asked, setAsked] = useState('')
  const [typed, setTyped] = useDraft(asked, setAsked)
  const search = useSearch(asked.trim())
  const meant = asked === typed && asked.trim().length > 1 && !search.isPlaceholderData && search.data ? [...search.data.choices.map((x) => x.categoryCode), ...search.data.categories.map((x) => x.code)] : []
  const usable = nodes.filter((x) => !x.mixed)
  const name = (node: CategoryNodeDto) => {
    const parent = nodes.find((x) => x.code === node.parentCode)
    return parent ? `${node.label} (${parent.label})` : node.label
  }
  return (
    <MultiPicker
      single
      required
      label={t('item.place')}
      hint={t('item.placeHint')}
      values={value ? [value] : []}
      options={usable.map((x) => ({ value: x.code, label: name(x) }))}
      onlyKnown={{ note: t('item.placeUnknown'), alsoFits: meant, onType: setTyped }}
      onChange={([code]) => onChange(code ?? '')}
    />
  )
}

/** Everything that is known about one item. The catalog decides the fields, so a check and an own price always have the same ones. */
export function ItemFields({
  node,
  category,
  draft,
  onChange,
  showMissing,
  priceLabel,
  hint,
}: {
  node: CategoryNodeDto
  category: CategoryDto
  draft: ItemDraft
  onChange: (draft: ItemDraft) => void
  /** After the first try to send the form. */
  showMissing: boolean
  priceLabel: string
  /** What to fill in, when it is not an item to check. */
  hint?: string
}) {
  const { t } = useI18n()
  const { nodes } = useDomain()
  const query = toQuery(draft, category)
  const fields = itemFields(node, category)
  const needed = fields.filter((x) => isNeeded(x.key, node))
  const more = fields.filter((x) => !isNeeded(x.key, node))

  function change(field: FieldDto, value: string | number | boolean | null) {
    let next = setValue(draft, field.key, value)
    // Another make has other models.
    for (const child of category.fields.filter((x) => x.parentKey === field.key)) {
      const chosen = getValue(next, child.key)
      const known = child.options.some((o) => o.value === chosen)
      if (known && !optionsFor(child, toQuery(next, category).filters).some((o) => o.value === chosen)) next = setValue(next, child.key, null)
    }
    onChange(next)
  }

  const input = (field: FieldDto, required: boolean): ReactNode => {
    const name = field.label
    const value = getValue(draft, field.key)
    if (field.type === 'multi')
      return <ItemPicker key={field.key} field={field} query={query.filters} category={category.code} value={typeof value === 'string' ? value : null} required={required} onChange={(next) => change(field, next)} />
    if (field.type === 'bool')
      return (
        <div key={field.key}>
          <p className="mb-1 text-sm font-medium">{name}</p>
          <Segmented
            label={name}
            value={value === null ? '' : String(value)}
            onChange={(choice) => change(field, choice === '' ? null : choice === 'true')}
            options={[
              { value: '', label: t('item.unknown') },
              { value: 'true', label: t('common.yes') },
              { value: 'false', label: t('common.no') },
            ]}
          />
        </div>
      )
    return (
      <NumberField
        key={field.key}
        label={name}
        value={typeof value === 'number' ? value : null}
        onChange={(next) => change(field, next)}
        min={field.key === 'floor' ? -2 : field.key === 'year' ? 1900 : field.key === 'rooms' ? 1 : 0}
        max={field.key === 'year' ? new Date().getFullYear() + 1 : field.key === 'floor' ? (draft.attributes.totalFloors ?? undefined) : undefined}
        tooHigh={field.key === 'floor' ? t('item.floorTooHigh') : undefined}
        integer={['year', 'rooms', 'floor', 'storageGb'].includes(field.key)}
        unit={field.unit ?? undefined}
        required={required}
      />
    )
  }

  return (
    <div className="space-y-6">
      {hint && <p className="text-sm text-muted">{hint}</p>}
      {node.category === 'general' && <TextField label={t('item.title')} hint={t('item.titleHint')} value={draft.title} onChange={(title) => onChange({ ...draft, title })} required />}
      <div className="grid gap-5 sm:grid-cols-2">
        {needed.map((x) => input(x, true))}
        {node.code === 'flats' && (
          <NumberField
            label={t('item.totalFloors')}
            value={draft.attributes.totalFloors}
            onChange={(totalFloors) => onChange({ ...draft, attributes: { ...draft.attributes, totalFloors } })}
            min={1}
            max={200}
            integer
            required
          />
        )}
        {asksQuantity(node.category) && (
          <Quantity
            ask={needsQuantity(node, nodes)}
            value={draft.attributes.quantity}
            showMissing={showMissing}
            onChange={(quantity) => onChange({ ...draft, attributes: { ...draft.attributes, quantity } })}
          />
        )}
        <div className="flex items-start gap-2">
          <div className="min-w-0 flex-1">
            <NumberField label={priceLabel} value={draft.price} onChange={(price) => onChange({ ...draft, price })} min={1} required unit={draft.currency === 'USD' ? '$' : '₾'} />
          </div>
          <div className="w-24">
            <SelectField
              label={t('filter.currency')}
              value={draft.currency}
              onChange={(currency) => onChange({ ...draft, currency })}
              options={[
                { value: 'GEL', label: 'GEL' },
                { value: 'USD', label: 'USD' },
              ]}
            />
          </div>
        </div>
      </div>
      {more.length > 0 && (
        <fieldset>
          <legend className="text-sm font-semibold">{t('item.more')}</legend>
          {!hint && <p className="text-sm text-muted">{t('item.moreHint')}</p>}
          <div className="mt-3 grid gap-5 sm:grid-cols-2">{more.map((x) => input(x, false))}</div>
        </fieldset>
      )}
    </div>
  )
}

function ItemPicker({
  field,
  query,
  category,
  value,
  required,
  onChange,
}: {
  field: FieldDto
  query: Parameters<typeof choices>[1]
  category: string
  value: string | null
  required: boolean
  onChange: (value: string | null) => void
}) {
  const { t } = useI18n()
  // A model that no listing has is taken as typed; the answer says it is weaker (docs/PLAN_0.12.md, section 6, finding 2).
  return (
    <MultiPicker
      single
      required={required}
      label={field.label}
      values={value === null ? [] : [value]}
      options={choices(field, query, category)}
      onChange={([next]) => onChange(next ?? null)}
      own={field.key === 'model' ? t('check.modelOwn') : undefined}
    />
  )
}

/** Four tires for 600 are not one tire for 600. Where both are usual, the customer says which it is. */
function Quantity({ ask, value, showMissing, onChange }: { ask: boolean; value: number | null; showMissing: boolean; onChange: (value: number | null) => void }) {
  const { t } = useI18n()
  const [other, setOther] = useState(value !== null && ![1, 2, 4].includes(value))
  if (!ask) return <NumberField label={t('item.quantity')} hint={t('item.quantityHint')} value={value} onChange={onChange} min={1} max={1000} integer placeholder="1" />
  return (
    <div className="space-y-2">
      <p className="text-sm font-medium">{t('item.quantity')}</p>
      <Segmented
        label={t('item.quantity')}
        value={other ? 'other' : String(value ?? '')}
        onChange={(choice) => {
          setOther(choice === 'other')
          onChange(choice === 'other' ? null : Number(choice))
        }}
        options={[...['1', '2', '4'].map((n) => ({ value: n, label: n })), { value: 'other', label: t('item.quantityOther') }]}
      />
      {other && <NumberField hideLabel label={t('item.quantity')} value={value} onChange={onChange} min={1} max={1000} integer required />}
      {showMissing && value === null && !other && (
        <p role="alert" className="text-sm text-bad">
          {t('item.quantityMissing')}
        </p>
      )}
    </div>
  )
}
