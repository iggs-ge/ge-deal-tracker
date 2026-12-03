import { useEffect, useId, useRef, useState, type KeyboardEvent, type ReactNode } from 'react'
import { useI18n } from '../i18n'
import { parseNumber } from '../lib/format'
import { found, normalize } from '../lib/latin'
import { Icon } from './icons'

export const inputClass =
  'min-h-10 w-full rounded-lg border border-edge bg-surface px-3 py-1.5 text-ink placeholder:text-muted aria-invalid:border-bad'

interface FieldProps {
  label: string
  hint?: ReactNode
  error?: string
  hideLabel?: boolean
}

function FieldShell({
  id,
  label,
  hint,
  error,
  hideLabel,
  children,
}: FieldProps & { id: string; children: (describedBy: string | undefined) => ReactNode }) {
  return (
    <div className="min-w-0">
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'mb-1 block text-sm font-medium'}>
        {label}
      </label>
      {children(hint || error ? `${id}-note` : undefined)}
      {(error || hint) && (
        <p id={`${id}-note`} className={`mt-1 text-sm ${error ? 'text-bad' : 'text-muted'}`}>
          {error || hint}
        </p>
      )}
    </div>
  )
}

/**
 * Blocks the form with our own text in the chosen language. A wrong value is named when the user leaves the field, an empty one only
 * after a try to send: a message on leaving would move the button that is being clicked.
 */
function useValidity<T extends HTMLInputElement>(message: string) {
  const ref = useRef<T>(null)
  const [touched, setTouched] = useState(false)
  useEffect(() => ref.current?.setCustomValidity(message), [message])
  return { ref, shown: touched ? message : '', onBlur: () => ref.current?.value.trim() && setTouched(true), onInvalid: () => setTouched(true) }
}

export function TextField({
  value,
  onChange,
  required = false,
  type = 'text',
  placeholder,
  max,
  min,
  list,
  ...field
}: FieldProps & {
  value: string
  onChange: (value: string) => void
  required?: boolean
  type?: 'text' | 'date' | 'search'
  placeholder?: string
  min?: string
  max?: string
  list?: string[]
}) {
  const { t } = useI18n()
  const id = useId()
  const { ref, shown, ...events } = useValidity(required && !value.trim() ? t('form.required') : '')
  const error = field.error || shown
  return (
    <FieldShell id={id} {...field} error={error}>
      {(describedBy) => (
        <>
          <input
            ref={ref}
            id={id}
            type={type}
            value={value}
            onChange={(e) => onChange(e.target.value)}
            placeholder={placeholder}
            maxLength={type === 'date' ? undefined : 200}
            min={min}
            max={max}
            list={list && `${id}-list`}
            aria-required={required || undefined}
            aria-invalid={Boolean(error) || undefined}
            aria-describedby={describedBy}
            className={inputClass}
            {...events}
          />
          {list && (
            <datalist id={`${id}-list`}>
              {list.map((x) => (
                <option key={x}>{x}</option>
              ))}
            </datalist>
          )}
        </>
      )}
    </FieldShell>
  )
}

/** Accepts 10000, 10 000 and 10,000. Gives null for an empty field and blocks the form for anything else. */
export function NumberField({
  value,
  onChange,
  min,
  max,
  integer = false,
  required = false,
  unit,
  placeholder,
  large = false,
  ...field
}: FieldProps & {
  value: number | null
  onChange: (value: number | null) => void
  min?: number
  max?: number
  integer?: boolean
  required?: boolean
  unit?: string
  placeholder?: string
  large?: boolean
}) {
  const { t, f } = useI18n()
  const id = useId()
  const [text, setText] = useState(value === null ? '' : String(value))
  const parsed = parseNumber(text)
  // Follow a value that changed outside this field, but never rewrite what is being typed.
  if (!Number.isNaN(parsed) && parsed !== value) setText(value === null ? '' : String(value))

  let problem = ''
  if (parsed === null) problem = required ? t('form.required') : ''
  else if (Number.isNaN(parsed) || (integer && !Number.isInteger(parsed))) problem = t(integer ? 'form.integer' : 'form.number')
  else if (min !== undefined && parsed < min) problem = t('form.min', { min: f.num(min, 2) })
  else if (max !== undefined && parsed > max) problem = t('form.max', { max: f.num(max, 2) })
  const { ref, shown, ...events } = useValidity(problem)
  const error = field.error || shown

  return (
    <FieldShell id={id} {...field} error={error}>
      {(describedBy) => (
        <div className="relative">
          <input
            ref={ref}
            id={id}
            type="text"
            inputMode="decimal"
            autoComplete="off"
            value={text}
            placeholder={placeholder}
            onChange={(e) => {
              setText(e.target.value)
              const next = parseNumber(e.target.value)
              if (!Number.isNaN(next)) onChange(next)
            }}
            aria-required={required || undefined}
            aria-invalid={Boolean(error) || undefined}
            aria-describedby={describedBy}
            className={`${inputClass} ${unit ? 'pr-12' : ''} ${large ? 'min-h-14 text-2xl font-semibold' : ''}`}
            {...events}
          />
          {unit && (
            <span className={`pointer-events-none absolute inset-y-0 right-3 flex items-center text-muted ${large ? 'text-xl' : 'text-sm'}`}>
              {unit}
            </span>
          )}
        </div>
      )}
    </FieldShell>
  )
}

export interface Choice<T extends string> {
  value: T
  label: string
}

export function SelectField<T extends string>({
  value,
  onChange,
  options,
  ...field
}: FieldProps & { value: T; onChange: (value: T) => void; options: Choice<T>[] }) {
  const id = useId()
  return (
    <FieldShell id={id} {...field}>
      {(describedBy) => (
        <select id={id} value={value} onChange={(e) => onChange(e.target.value as T)} aria-describedby={describedBy} className={inputClass}>
          {options.map((o) => (
            <option key={o.value} value={o.value}>
              {o.label}
            </option>
          ))}
        </select>
      )}
    </FieldShell>
  )
}

/** One choice out of a few, all visible. Native radio buttons, so arrow keys work. */
export function Segmented<T extends string>({
  label,
  value,
  onChange,
  options,
}: {
  label: string
  value: T
  onChange: (value: T) => void
  options: Choice<T>[]
}) {
  const name = useId()
  return (
    <fieldset className="flex w-fit max-w-full min-w-0 flex-wrap gap-0.5 rounded-xl bg-line/70 p-0.5">
      <legend className="sr-only">{label}</legend>
      {options.map((o) => (
        <label
          key={o.value}
          className="relative rounded-[10px] px-3 py-1.5 text-sm font-medium text-ink/80 transition-colors hover:text-ink has-checked:bg-surface has-checked:text-ink has-checked:shadow-sm has-focus-visible:outline-3 has-focus-visible:-outline-offset-3 has-focus-visible:outline-series"
        >
          <input
            type="radio"
            name={name}
            value={o.value}
            checked={o.value === value}
            onChange={() => onChange(o.value)}
            className="absolute inset-0 cursor-pointer opacity-0"
          />
          {o.label}
        </label>
      ))}
    </fieldset>
  )
}

export function Switch({
  checked,
  onChange,
  label,
  showLabel = false,
  disabled,
}: {
  checked: boolean
  onChange: (checked: boolean) => void
  label: string
  showLabel?: boolean
  disabled?: boolean
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={() => onChange(!checked)}
      className="inline-flex items-center gap-2.5 rounded-full text-left text-sm disabled:opacity-50"
    >
      <span className={`relative h-[26px] w-11 shrink-0 rounded-full transition-colors ${checked ? 'bg-accent' : 'bg-edge'}`}>
        <span className={`absolute top-0.5 left-0.5 size-[22px] rounded-full bg-white shadow transition-transform ${checked ? 'translate-x-[18px]' : ''}`} />
      </span>
      {showLabel && label}
    </button>
  )
}

export function Checkbox({
  checked,
  onChange,
  disabled,
  children,
}: {
  checked: boolean
  onChange: (checked: boolean) => void
  disabled?: boolean
  children: ReactNode
}) {
  return (
    <label className="flex items-start gap-2.5 py-1">
      <input
        type="checkbox"
        checked={checked}
        disabled={disabled}
        onChange={(e) => onChange(e.target.checked)}
        className="mt-0.5 size-4.5 shrink-0 accent-accent"
      />
      <span className="min-w-0">{children}</span>
    </label>
  )
}

const MAX_SUGGESTIONS = 60

/**
 * Pick from the known values, or type your own. Leaving the field takes only a value that is known exactly, so half a word never
 * becomes a filter. Enter takes the first suggestion, and an own value when nothing fits.
 */
export function MultiPicker({
  label,
  values,
  onChange,
  options,
  hint,
  single = false,
  required = false,
}: {
  label: string
  values: string[]
  onChange: (values: string[]) => void
  options: Choice<string>[]
  hint?: string
  /** Only one value: choosing another one replaces it. */
  single?: boolean
  required?: boolean
}) {
  const { t } = useI18n()
  const id = useId()
  const [text, setText] = useState('')
  const { ref, shown: missing, onInvalid, onBlur: onLeave } = useValidity<HTMLInputElement>(required && values.length === 0 ? t(text.trim() ? 'form.chooseFromList' : 'form.required') : '')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)

  const query = text.trim()
  const free = options.filter((o) => !values.includes(o.value))
  const fits = query ? free.filter((o) => found(`${o.label} ${o.value}`, query)) : free
  const exactly = (o: Choice<string>) => normalize(o.label) === normalize(query) || normalize(o.value) === normalize(query)
  const matches = query ? fits.toSorted((a, b) => Number(exactly(b)) - Number(exactly(a)) || Number(normalize(b.label).startsWith(normalize(query))) - Number(normalize(a.label).startsWith(normalize(query)))) : fits
  const unknown = options.length > 0 ? values.filter((v) => !options.some((o) => o.value === v)) : []
  const shown = matches.slice(0, MAX_SUGGESTIONS)
  const labelOf = (value: string) => options.find((o) => o.value === value)?.label ?? value
  const expanded = open && shown.length > 0

  function add(value: string) {
    if (value && !values.includes(value)) onChange(single ? [value] : [...values, value])
    setText('')
    setActive(-1)
    // Nothing more to choose. On a phone an open list would cover the next field.
    if (single) setOpen(false)
  }

  function leave() {
    setOpen(false)
    onLeave()
    if (!query) return
    const known = options.find(exactly)
    // Without any known values there is nothing to choose from, so the text itself is the value.
    if (known || options.length === 0) add(known?.value ?? query)
  }

  function onKeyDown(e: KeyboardEvent) {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault()
      setOpen(true)
      if (shown.length > 0) setActive((i) => (e.key === 'ArrowDown' ? (i + 1) % shown.length : (i <= 0 ? shown.length : i) - 1))
    } else if (e.key === 'Enter') {
      if (query || active >= 0) {
        e.preventDefault()
        add(shown[Math.max(0, active)]?.value ?? query)
      }
    } else if (e.key === 'Escape' && expanded) {
      e.preventDefault()
      setOpen(false)
    } else if (e.key === 'Backspace' && text === '' && values.length > 0) {
      onChange(values.slice(0, -1))
    }
  }

  const note =
    missing ||
    (query && options.length > 0 && !options.some(exactly) ? t(matches.length > 0 ? 'form.chooseFromList' : 'form.enterAnyway') : '') ||
    (unknown.length > 0 ? t('form.unknownValue', { value: unknown.join(', ') }) : '') ||
    hint

  return (
    <div className="min-w-0">
      <label htmlFor={id} className="mb-1 block text-sm font-medium">
        {label}
      </label>
      <div className="relative">
        <div className="flex min-h-10 flex-wrap items-center gap-1.5 rounded-lg border border-edge bg-surface px-2 py-1.5 has-aria-invalid:border-bad has-[input:focus-visible]:outline-3 has-[input:focus-visible]:outline-offset-2 has-[input:focus-visible]:outline-series/60">
          {values.map((value) => (
            <span key={value} className="inline-flex max-w-full items-center gap-1 rounded-md bg-well py-0.5 pr-1 pl-2 text-sm">
              <span className="truncate">{labelOf(value)}</span>
              <button
                type="button"
                aria-label={t('form.removeValue', { value: labelOf(value) })}
                onClick={() => onChange(values.filter((v) => v !== value))}
                className="grid size-6 place-items-center rounded text-muted hover:text-ink"
              >
                <Icon name="close" className="size-3" />
              </button>
            </span>
          ))}
          <input
            ref={ref}
            id={id}
            role="combobox"
            aria-expanded={expanded}
            aria-controls={`${id}-list`}
            aria-autocomplete="list"
            aria-activedescendant={expanded && active >= 0 ? `${id}-${active}` : undefined}
            aria-describedby={note ? `${id}-note` : undefined}
            aria-required={required || undefined}
            aria-invalid={Boolean(missing) || undefined}
            autoComplete="off"
            value={text}
            placeholder={values.length > 0 ? '' : single ? t(options.length > 0 ? 'form.pickOne' : 'form.typeOne') : t(options.length > 0 ? 'form.pickAny' : 'form.typeAny')}
            onChange={(e) => {
              setText(e.target.value)
              setActive(-1)
              setOpen(true)
            }}
            onFocus={() => setOpen(true)}
            onClick={() => setOpen(true)}
            onBlur={leave}
            onInvalid={onInvalid}
            onKeyDown={onKeyDown}
            className="min-w-28 flex-1 bg-transparent px-1 outline-none placeholder:text-muted"
          />
        </div>
        {expanded && (
          <div
            id={`${id}-list`}
            role="listbox"
            aria-label={label}
            className="absolute z-20 mt-1 max-h-64 w-full overflow-y-auto rounded-xl border border-line bg-surface p-1 shadow-xl"
          >
            {shown.map((o, i) => (
              // Keyboard choice happens in the input, which points here with aria-activedescendant.
              // eslint-disable-next-line jsx-a11y/click-events-have-key-events
              <div
                key={o.value}
                id={`${id}-${i}`}
                role="option"
                tabIndex={-1}
                aria-selected={i === active}
                ref={(node) => {
                  if (i === active) node?.scrollIntoView({ block: 'nearest' })
                }}
                onMouseDown={(e) => e.preventDefault()}
                onClick={() => add(o.value)}
                className={`cursor-pointer rounded-lg px-2.5 py-1.5 text-sm ${i === active ? 'bg-accent text-white' : 'hover:bg-well'}`}
              >
                {o.label}
              </div>
            ))}
            {matches.length > shown.length && (
              <div role="presentation" className="px-2.5 py-1.5 text-sm text-muted">
                {t('form.typeToNarrow', { n: matches.length - shown.length })}
              </div>
            )}
          </div>
        )}
      </div>
      {note && (
        <p id={`${id}-note`} className={`mt-1 text-sm ${missing ? 'text-bad' : 'text-muted'}`}>
          {note}
        </p>
      )}
    </div>
  )
}

export function RemoveButton({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <button type="button" aria-label={label} onClick={onClick} className="grid size-10 shrink-0 place-items-center rounded-full text-muted hover:bg-well hover:text-bad">
      <Icon name="close" className="size-4" />
    </button>
  )
}
