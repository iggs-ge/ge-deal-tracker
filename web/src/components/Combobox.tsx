import { useId, useLayoutEffect, useRef, useState, type InputHTMLAttributes, type KeyboardEvent, type ReactNode, type Ref } from 'react'
import { useI18n } from '../i18n'

export interface ComboOption {
  key: string
  text: ReactNode
  /** Small, at the right: a count or a price. */
  note?: ReactNode
  /** Steps below the first level of a tree. */
  depth?: number
  onPick: () => void
}

export interface ComboGroup {
  /** Empty: no heading. */
  title: string
  options: ComboOption[]
}

/** Smaller than this and nobody can choose from it. */
const LOWEST = 180
const HIGHEST = 400

/**
 * A text field with a list of suggestions (ARIA: combobox with a list). Nothing is chosen at the start, so Enter means what was typed, and
 * `onEnter` decides what that is. All fields with suggestions are made of this.
 */
export function Combobox({
  id,
  label,
  text,
  onText,
  groups,
  more,
  onEnter,
  onLeave,
  stayOpen = false,
  before,
  boxClass = '',
  inputRef,
  onKeyDown,
  ...input
}: {
  id: string
  label: string
  text: string
  onText: (text: string) => void
  groups: ComboGroup[]
  /** A line below the options. */
  more?: ReactNode
  /** Enter without a chosen suggestion. True: the key is used up, and the form is not sent. */
  onEnter?: () => boolean
  onLeave?: () => void
  /** After a choice, when several can be made. */
  stayOpen?: boolean
  /** Stands in the box, before the field. */
  before?: ReactNode
  boxClass?: string
  inputRef?: Ref<HTMLInputElement>
} & Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'list'>) {
  const { t } = useI18n()
  const groupId = useId()
  const box = useRef<HTMLDivElement>(null)
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)
  const [height, setHeight] = useState(HIGHEST)
  const filled = groups.filter((g) => g.options.length > 0)
  const options = filled.flatMap((g) => g.options)
  const expanded = open && options.length > 0
  // The list can get shorter while the answer comes in.
  const at = active < options.length ? active : -1

  // On a phone the keyboard covers half of the page. The list ends above it.
  useLayoutEffect(() => {
    if (!expanded) return
    const view = window.visualViewport
    const measure = () => {
      const bottom = box.current?.getBoundingClientRect().bottom ?? 0
      setHeight(Math.min(HIGHEST, Math.max(LOWEST, (view ? view.offsetTop + view.height : window.innerHeight) - bottom - 12)))
    }
    measure()
    view?.addEventListener('resize', measure)
    return () => view?.removeEventListener('resize', measure)
  }, [expanded])

  function close() {
    setOpen(false)
    setActive(-1)
  }

  function pick(option: ComboOption) {
    option.onPick()
    setActive(-1)
    if (!stayOpen) close()
  }

  function keys(e: KeyboardEvent<HTMLInputElement>) {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault()
      setOpen(true)
      if (options.length > 0) setActive(e.key === 'ArrowDown' ? (at + 1) % options.length : (at <= 0 ? options.length : at) - 1)
    } else if (e.key === 'Enter' && !e.nativeEvent.isComposing) {
      if (expanded && at >= 0) {
        e.preventDefault()
        pick(options[at])
      } else {
        if (onEnter?.()) e.preventDefault()
        if (!stayOpen) close()
      }
    } else if (e.key === 'Escape' && expanded) {
      // Only the list closes: not the dialog around it, and the text stays.
      e.preventDefault()
      e.stopPropagation()
      close()
    } else onKeyDown?.(e)
  }

  return (
    <div ref={box} className="relative">
      <div className={boxClass}>
        {before}
        <input
          {...input}
          ref={inputRef}
          id={id}
          role="combobox"
          aria-expanded={expanded}
          aria-controls={`${id}-list`}
          aria-autocomplete="list"
          aria-activedescendant={expanded && at >= 0 ? `${id}-${at}` : undefined}
          autoComplete="off"
          value={text}
          onChange={(e) => {
            onText(e.target.value)
            setActive(-1)
            setOpen(true)
          }}
          // A field that is filled already, as in a dialog that opens, is not covered by a list. A click or an arrow opens it.
          onFocus={() => text === '' && setOpen(true)}
          onClick={() => setOpen(true)}
          onBlur={() => {
            close()
            onLeave?.()
          }}
          onKeyDown={keys}
        />
      </div>
      <span aria-live="polite" className="sr-only">
        {expanded && t('suggest.count', { n: options.length })}
      </span>
      {expanded && (
        <div
          id={`${id}-list`}
          role="listbox"
          aria-label={label}
          style={{ maxHeight: height }}
          className="absolute inset-x-0 z-20 mt-1 overflow-y-auto overscroll-contain rounded-xl border border-line bg-float p-1 text-left shadow-xl"
        >
          {filled.map((group, g) => {
            const first = filled.slice(0, g).reduce((n, x) => n + x.options.length, 0)
            return (
              <div key={group.title || g} role="group" aria-labelledby={group.title ? `${groupId}-${g}` : undefined} className={g > 0 ? 'mt-1 border-t border-line pt-1' : ''}>
                {group.title && (
                  <div id={`${groupId}-${g}`} role="presentation" className="px-2.5 pt-1.5 pb-0.5 text-caption font-medium text-muted">
                    {group.title}
                  </div>
                )}
                {group.options.map((option, n) => {
                  const i = first + n
                  return (
                    // The keys are in the field, which points here with aria-activedescendant.
                    // eslint-disable-next-line jsx-a11y/click-events-have-key-events
                    <div
                      key={option.key}
                      id={`${id}-${i}`}
                      role="option"
                      tabIndex={-1}
                      aria-selected={i === at}
                      ref={(node) => {
                        if (i === at) node?.scrollIntoView({ block: 'nearest' })
                      }}
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => pick(option)}
                      style={option.depth ? { paddingLeft: `${0.625 + option.depth}rem` } : undefined}
                      className={`flex min-h-11 cursor-pointer items-center justify-between gap-4 rounded-lg px-2.5 py-1.5 text-sm sm:min-h-9 ${i === at ? 'bg-accent text-white' : 'hover:bg-ink/6'}`}
                    >
                      <span className="min-w-0 break-words">{option.text}</span>
                      {option.note && <span className={`shrink-0 text-right text-caption tabular-nums ${i === at ? 'text-white' : 'text-muted'}`}>{option.note}</span>}
                    </div>
                  )
                })}
              </div>
            )
          })}
          {more && (
            <div role="presentation" className="px-2.5 py-1.5 text-sm text-muted">
              {more}
            </div>
          )}
        </div>
      )}
    </div>
  )
}
