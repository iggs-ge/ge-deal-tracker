import { useId, type ReactNode, type Ref } from 'react'
import { useShopSuggest } from '../api/hooks'
import type { ShopOptionDto, ShopSuggestedDto } from '../api/types'
import { useI18n } from '../i18n'
import { useRecent } from '../lib/recent'
import { Combobox, type ComboGroup, type ComboOption } from './Combobox'
import { FieldShell, inputClass, useValidity, type FieldProps } from './forms'

/** A field for any text that helps with typing. For a choice out of known values there is `MultiPicker`. */
export function SuggestField({
  value,
  onChange,
  groups,
  recent,
  required = false,
  maxLength = 200,
  onLeave,
  ...field
}: FieldProps & {
  value: string
  onChange: (value: string) => void
  groups: ComboGroup[]
  /** Under this name the last values are kept. They stand in the empty field. */
  recent?: string
  required?: boolean
  maxLength?: number
  placeholder?: string
  onLeave?: () => void
}) {
  const { t } = useI18n()
  const id = useId()
  const last = useRecentGroup(recent, onChange)
  const { ref, shown, onInvalid, onBlur } = useValidity<HTMLInputElement>(required && !value.trim() ? t('form.required') : '')
  const { placeholder, ...shell } = field
  const error = field.error || shown
  return (
    <FieldShell id={id} {...shell} error={error}>
      {(describedBy) => (
        <Combobox
          id={id}
          label={field.label}
          text={value}
          onText={onChange}
          groups={[...(value.trim() ? [] : last.groups), ...groups]}
          onLeave={() => {
            onBlur()
            last.add(value)
            onLeave?.()
          }}
          inputRef={ref as Ref<HTMLInputElement>}
          type="text"
          maxLength={maxLength}
          placeholder={placeholder}
          aria-required={required || undefined}
          aria-invalid={Boolean(error) || undefined}
          aria-describedby={describedBy}
          onInvalid={onInvalid}
          className={inputClass}
        />
      )}
    </FieldShell>
  )
}

/** What was typed into a field before, and the line that forgets it. */
export function useRecentGroup(field: string | undefined, pick: (value: string) => void) {
  const { t } = useI18n()
  const recent = useRecent(field ?? '')
  const groups: ComboGroup[] =
    field && recent.values.length > 0
      ? [
          {
            title: t('suggest.recent'),
            options: [...recent.values.map((x): ComboOption => ({ key: `recent-${x}`, text: x, onPick: () => pick(x) })), { key: 'recent-clear', text: <span className="opacity-80">{t('suggest.clear')}</span>, onPick: recent.clear }],
          },
        ]
      : []
  return { groups, add: (value: string) => field && recent.add(value) }
}

export function useProductOption() {
  const { t, f } = useI18n()
  return (x: ShopSuggestedDto, onPick: () => void): ComboOption => ({
    key: `product-${x.productId}`,
    text: <Lines first={x.name} second={x.title === x.name ? x.kindName : `${x.kindName} · ${x.title}`} />,
    note: x.price === null ? t('suggest.noPrice') : <Lines first={f.price(x.price)} second={x.shopName} />,
    onPick,
  })
}

const Lines = ({ first, second }: { first: ReactNode; second: ReactNode }) => (
  <>
    <span className="block">{first}</span>
    {second && <span className="line-clamp-1 text-caption opacity-80">{second}</span>}
  </>
)

/** Names of goods that shops have. One that is chosen brings everything that is known about it. */
export function ProductNameField({ onProduct, ...field }: { label: string; value: string; onChange: (value: string) => void; onProduct: (product: ShopSuggestedDto) => void; hint?: ReactNode; required?: boolean; placeholder?: string }) {
  const { t } = useI18n()
  const option = useProductOption()
  const found = useShopSuggest(field.value, 'name', { enabled: field.value.trim().length > 1 }).data
  const products = field.value.trim().length > 1 ? (found?.products ?? []) : []
  return (
    <SuggestField
      {...field}
      groups={[
        { title: found?.didYouMean ? t('suggest.didYouMean', { q: found.didYouMean }) : t('suggest.products'), options: products.map((x) => option(x, () => onProduct(x))) },
      ]}
    />
  )
}

/** Where something is sold: places that the customer named before, then shops. They are found in Georgian and in English. */
export function PlaceField({ own = [], onShop, ...field }: { label: string; value: string; onChange: (value: string) => void; own?: string[]; onShop?: (shop: ShopOptionDto) => void; hint?: ReactNode; required?: boolean }) {
  const { t, f } = useI18n()
  const shops = useShopSuggest(field.value, 'shop').data?.shops ?? []
  const q = field.value.trim().toLowerCase()
  const mine = [...new Set(own)].filter((x) => x.toLowerCase().includes(q) && x.toLowerCase() !== q).slice(0, 8)
  return (
    <SuggestField
      {...field}
      maxLength={100}
      groups={[
        { title: t('suggest.mine'), options: mine.map((x) => ({ key: `own-${x}`, text: x, onPick: () => field.onChange(x) })) },
        {
          title: t('suggest.shops'),
          options: shops.filter((x) => !mine.includes(x.name)).map((x) => ({ key: x.value, text: x.name, note: x.count > 0 && f.num(x.count), onPick: () => (onShop ? onShop(x) : field.onChange(x.name)) })),
        },
      ]}
    />
  )
}

export function BrandField({ kind, ...field }: { label: string; value: string; onChange: (value: string) => void; kind?: string | null; hint?: ReactNode }) {
  const { t, f } = useI18n()
  const brands = useShopSuggest(field.value, 'brand', { kind }).data?.brands ?? []
  return <SuggestField {...field} maxLength={100} groups={[{ title: t('suggest.brands'), options: brands.map((x) => ({ key: x.value, text: x.name, note: f.num(x.count), onPick: () => field.onChange(x.name) })) }]} />
}
