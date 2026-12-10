import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { useI18n } from '../i18n'
import { isThousandsWithPoints, parseNumber } from '../lib/format'
import { found, normalize, romanize } from '../lib/latin'
import { Combobox } from './Combobox'
import { Icon } from './icons'

export const inputClass =
  'min-h-10 w-full rounded-lg border border-edge bg-surface px-3 py-1.5 text-ink placeholder:text-muted aria-invalid:border-bad'

export interface FieldProps {
  label: string
  hint?: ReactNode
  error?: string
  hideLabel?: boolean
}

export function FieldShell({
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
 * Blocks the form with our own text. A wrong value is named when the user leaves the field, an empty one only
 * after a try to send: a message on leaving would move the button that is being clicked.
 */
export function useValidity<T extends HTMLInputElement>(message: string) {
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
  secret = false,
  ...field
}: FieldProps & {
  value: string
  onChange: (value: string) => void
  required?: boolean
  type?: 'text' | 'date' | 'search' | 'password'
  /** A key: no browser or password manager is asked to remember it (it is kept only in the secrets file). */
  secret?: boolean
  placeholder?: string
  min?: string
  max?: string
}) {
  const { t, f } = useI18n()
  const id = useId()
  const { ref, shown, ...events } = useValidity(required && !value.trim() ? t('form.required') : '')
  const error = field.error || shown
  // The browser writes a day in the order of its own language, "12/08/2026" can be either; the written day next to it never misleads (DESIGN.md, Inputs).
  const written = type === 'date' && /^\d{4}-\d{2}-\d{2}$/.test(value) ? f.day(value) : null
  const input = (describedBy: string | undefined) => (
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
      aria-required={required || undefined}
      aria-invalid={Boolean(error) || undefined}
      aria-describedby={describedBy}
      className={type === 'date' ? `${inputClass} max-w-48` : inputClass}
      {...(secret && { autoComplete: 'off', 'data-1p-ignore': '', 'data-lpignore': 'true', 'data-form-type': 'other' })}
      {...events}
    />
  )
  return (
    <FieldShell id={id} {...field} error={error}>
      {(describedBy) =>
        type === 'date' ? (
          <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
            {input(describedBy)}
            {written && <span className="text-sm whitespace-nowrap text-muted">{written}</span>}
          </span>
        ) : (
          input(describedBy)
        )
      }
    </FieldShell>
  )
}

/**
 * Accepts 10000, 10 000 and 10,000. "140.000" has two meanings, so it asks. Only an engine has three digits after the point. Gives null for an
 * empty field and for everything that is wrong, also outside a form, so half a number or a number that cannot be is never used.
 */
export function NumberField({
  value,
  onChange,
  min,
  max,
  tooHigh,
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
  /** What is wrong above the maximum, when the number alone does not say it. */
  tooHigh?: string
  integer?: boolean
  required?: boolean
  unit?: string
  placeholder?: string
  large?: boolean
}) {
  const { t, f } = useI18n()
  const id = useId()
  const [text, setText] = useState(value === null ? '' : String(value))
  const [sent, setSent] = useState(value)
  // Follow a value that changed outside this field, but never rewrite what is being typed.
  if (value !== sent) {
    setSent(value)
    setText(value === null ? '' : String(value))
  }

  function problemOf(typed: string) {
    const number = parseNumber(typed)
    if (number === null) return ''
    if (unit !== 'l' && isThousandsWithPoints(typed)) {
      const plain = typed.replace(/[\s.]/g, '')
      return t('form.thousands', { plain, comma: f.num(Number(plain)) })
    }
    if (Number.isNaN(number) || (integer && !Number.isInteger(number))) return t(integer ? 'form.integer' : 'form.number')
    if (min !== undefined && number < min) return t('form.min', { min: f.num(min, 2) })
    return max !== undefined && number > max ? (tooHigh ?? t('form.max', { max: f.num(max, 2) })) : ''
  }
  const problem = required && !text.trim() ? t('form.required') : problemOf(text)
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
              const typed = e.target.value
              const next = problemOf(typed) ? null : parseNumber(typed)
              setText(typed)
              setSent(next)
              if (next !== value) onChange(next)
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
          className="relative rounded-tab px-3 py-1.5 text-sm font-medium text-ink/80 transition-colors hover:text-ink has-checked:bg-raised has-checked:font-semibold has-checked:text-ink has-checked:shadow-sm has-focus-visible:outline-3 has-focus-visible:-outline-offset-3 has-focus-visible:outline-series"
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
  describedBy,
}: {
  checked: boolean
  onChange: (checked: boolean) => void
  label: string
  showLabel?: boolean
  disabled?: boolean
  /** The id of a text that says why it cannot be switched. */
  describedBy?: string
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      aria-describedby={describedBy}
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

export interface PickerOption extends Choice<string> {
  /** Small, at the right: how many there are. */
  note?: string
  /** Steps below the first level of a tree. */
  depth?: number
  /** A heading. The options of one group stand together. */
  group?: string
}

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
  onlyKnown,
  empty,
  all = false,
  examples = false,
  own,
}: {
  label: string
  values: string[]
  onChange: (values: string[]) => void
  options: PickerOption[]
  hint?: string
  /** Only one value: choosing another one replaces it. */
  single?: boolean
  required?: boolean
  /** No own values. The note says what to do when nothing fits, and other words can stand for a value: "prius" for cars. */
  onlyKnown?: { note: string; alsoFits?: string[]; onType?: (text: string) => void }
  /** Stands in the field while nothing is chosen. */
  empty?: string
  /** A list that everybody can look through, however long it is. */
  all?: boolean
  /** The options only help with typing. Another value is as good, so nothing is said about it. */
  examples?: boolean
  /** A value typed by hand is taken, also when the list has none like it; the note says what that means ("the answer is weaker"). */
  own?: string
}) {
  const { t } = useI18n()
  const id = useId()
  const [text, setText] = useState('')
  const { ref, shown: missing, onInvalid, onBlur: onLeave } = useValidity<HTMLInputElement>(required && values.length === 0 ? t(text.trim() ? 'form.chooseFromList' : 'form.required') : '')

  const query = text.trim()
  const free = options.filter((o) => !values.includes(o.value))
  const fits = query ? free.filter((o) => found(`${o.label} ${o.value}`, query) || onlyKnown?.alsoFits?.includes(o.value)) : free
  const exactly = (o: Choice<string>) => normalize(o.label) === normalize(query) || normalize(o.value) === normalize(query)
  const begins = (o: Choice<string>) => normalize(o.label).startsWith(normalize(query))
  // The main word of an English name is its last one: "phon" puts Mobile phones before Phone cases, "lap" Laptops before Laptop bags.
  const mainWord = (o: Choice<string>) => normalize(o.label).split(' ').at(-1)!.startsWith(normalize(query))
  const matches = query
    ? fits.toSorted((a, b) => Number(exactly(b)) - Number(exactly(a)) || Number(mainWord(b)) - Number(mainWord(a)) || Number(begins(b)) - Number(begins(a)))
    : fits
  const unknown = options.length > 0 && !examples ? values.filter((v) => !options.some((o) => normalize(o.value) === normalize(v))) : []
  const shown = all ? matches : matches.slice(0, MAX_SUGGESTIONS)
  const labelOf = (value: string) => options.find((o) => o.value === value)?.label ?? romanize(value)
  // While something is typed, the best one is first, whatever its place in a tree is.
  const titles = query ? [''] : [...new Set(shown.map((o) => o.group ?? ''))]

  function type(next: string) {
    setText(next)
    onlyKnown?.onType?.(next)
  }

  function add(value: string) {
    if (onlyKnown && !options.some((o) => o.value === value)) return
    if (value && !values.includes(value)) onChange(single ? [value] : [...values, value])
    type('')
  }

  function leave() {
    onLeave()
    if (!query) return
    const known = options.find(exactly)
    // Without any known values there is nothing to choose from, so the text itself is the value.
    if (known || options.length === 0 || examples || own) add(known?.value ?? query)
  }

  const note =
    missing ||
    (query && options.length > 0 && !options.some(exactly) ? examples ? t('form.enterValue', { value: query }) : matches.length > 0 ? t('form.chooseFromList') : (own ?? onlyKnown?.note ?? t('form.enterAnyway')) : '') ||
    (unknown.length > 0 ? (own ?? t('form.unknownValue', { value: unknown.map(labelOf).join(', ') })) : '') ||
    hint

  return (
    <div className="min-w-0">
      <label htmlFor={id} className="mb-1 block text-sm font-medium">
        {label}
      </label>
      <Combobox
        id={id}
        label={label}
        text={text}
        onText={type}
        groups={titles.map((title) => ({
          title,
          options: shown
            .filter((o) => query || (o.group ?? '') === title)
            .map((o) => ({ key: o.value, text: o.label, note: o.note, depth: query ? 0 : o.depth, onPick: () => add(o.value) })),
        }))}
        more={matches.length > shown.length ? t('form.typeToNarrow', { n: matches.length - shown.length }) : undefined}
        onEnter={() => {
          // Enter takes only what begins with the words: "mil" is no pipe (მილი), whatever the search finds. Anything else leaves the list open.
          // With own values Enter keeps what is typed, as Tab does: "iPhone 14" is not "iPhone 14 Pro".
          const best = examples ? shown.find(exactly) : shown.find((o) => exactly(o) || begins(o) || normalize(o.value).startsWith(normalize(query)))
          if (query && (best || examples || own || matches.length === 0)) add(own ? (shown.find(exactly)?.value ?? query) : (best?.value ?? query))
          return query !== ''
        }}
        onLeave={leave}
        // With one value there is nothing more to choose. On a phone an open list would cover the next field.
        stayOpen={!single}
        boxClass="flex min-h-10 flex-wrap items-center gap-1.5 rounded-lg border border-edge bg-surface px-2 py-1.5 has-aria-invalid:border-bad has-[input:focus-visible]:outline-3 has-[input:focus-visible]:outline-offset-2 has-[input:focus-visible]:outline-series"
        before={values.map((value) => (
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
        inputRef={ref}
        aria-describedby={note ? `${id}-note` : undefined}
        aria-required={required || undefined}
        aria-invalid={Boolean(missing) || undefined}
        placeholder={values.length > 0 ? '' : (empty ?? (single ? t(options.length > 0 ? 'form.pickOne' : 'form.typeOne') : t(options.length > 0 ? 'form.pickAny' : 'form.typeAny')))}
        onInvalid={onInvalid}
        onKeyDown={(e) => {
          if (e.key === 'Backspace' && text === '' && values.length > 0) onChange(values.slice(0, -1))
        }}
        className="min-w-20 flex-1 bg-transparent px-1 outline-none placeholder:text-muted"
      />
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
