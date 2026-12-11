import type { UseQueryResult } from '@tanstack/react-query'
import { useEffect, useId, useRef, useState, type ButtonHTMLAttributes, type ReactNode } from 'react'
import { Link, type LinkProps } from 'react-router'
import { ApiError } from '../api/client'
import { useI18n } from '../i18n'
import { isWebUrl } from '../lib/listing'
import { useFilterParams } from '../lib/useParams'
import { Segmented, SelectField, type Choice } from './forms'
import { Icon, type IconName } from './icons'

// ---- buttons and links ----

type ButtonKind = 'primary' | 'secondary' | 'plain' | 'danger'

const buttonBase =
  'inline-flex min-h-9 items-center justify-center gap-1.5 rounded-full py-1.5 text-sm font-medium transition-colors disabled:cursor-not-allowed disabled:opacity-50'
const buttonKinds: Record<ButtonKind, string> = {
  // The main action of a view is at least 44px tall on a phone (DESIGN.md, Buttons).
  primary: 'bg-accent px-4 text-white hover:bg-accent-press max-lg:min-h-11',
  secondary: 'bg-press px-4 text-ink hover:bg-press-more',
  plain: 'px-2 text-link hover:underline',
  danger: 'px-2 text-bad hover:underline',
}

/** For the few links that are not routes of the app. */
export const buttonClass = (kind: ButtonKind) => `${buttonBase} ${buttonKinds[kind]}`

export function Button({
  kind = 'secondary',
  busy = false,
  className = '',
  disabled,
  ...rest
}: ButtonHTMLAttributes<HTMLButtonElement> & { kind?: ButtonKind; busy?: boolean }) {
  return (
    <button
      type="button"
      disabled={disabled || busy}
      aria-busy={busy || undefined}
      className={`${buttonBase} ${buttonKinds[kind]} ${className}`}
      {...rest}
    />
  )
}

export function ButtonLink({ kind = 'secondary', className = '', ...rest }: LinkProps & { kind?: ButtonKind }) {
  return <Link className={`${buttonBase} ${buttonKinds[kind]} ${className}`} {...rest} />
}

export const linkClass = 'text-link hover:underline'

/**
 * The shape of a chip: a pill, 36px tall, 44px on a phone (DESIGN.md, Segmented control and chips; docs/PLAN_0.12.md, section 6, finding 15). Its
 * colours are its own.
 */
export const chipClass = 'inline-flex min-h-9 items-center rounded-full px-3.5 text-sm font-medium max-lg:min-h-11'

/** A link to the original site. */
export function ExternalLink({
  href,
  children,
  button = false,
  onClick,
}: {
  href: string
  children: ReactNode
  button?: boolean
  onClick?: () => void
}) {
  const { t } = useI18n()
  if (!isWebUrl(href)) return null
  return (
    <a
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      onClick={onClick}
      className={button ? `${buttonBase} ${buttonKinds.secondary}` : `inline-flex items-center gap-1 ${linkClass}`}
    >
      {children}
      <Icon name="external" className="size-4" />
      <span className="sr-only">{t('common.newTab')}</span>
    </a>
  )
}

// ---- page structure ----

/** `docTitle`: the title of the document when it is not the `h1`, as on a page of a tab bar, whose `h1` they all share (DESIGN.md, Typography). */
export function Page({ title, docTitle = title, lead, actions, children }: { title: string; docTitle?: string; lead?: ReactNode; actions?: ReactNode; children: ReactNode }) {
  useEffect(() => {
    document.title = `${docTitle} – GE Deal Tracker`
  }, [docTitle])
  return (
    <>
      <header className="mb-7 flex flex-wrap items-end justify-between gap-x-6 gap-y-4">
        <div className="min-w-0">
          <h1 className="text-title font-semibold break-words sm:text-title-lg">{title}</h1>
          {lead && <div className="mt-1.5 max-w-[65ch] text-muted">{lead}</div>}
        </div>
        {actions && <div className="flex flex-wrap gap-2">{actions}</div>}
      </header>
      <div className="space-y-8">{children}</div>
    </>
  )
}

/** `folded`: closed until opened, with the heading in the line that opens it. `onOpen`: told each time it is opened, so it can load then. */
export function Section({ title, hint, actions, folded, onOpen, children }: { title: string; hint?: ReactNode; actions?: ReactNode; folded?: boolean; onOpen?: () => void; children: ReactNode }) {
  const id = useId()
  if (folded)
    return (
      <section aria-labelledby={id}>
        <details className="group" onToggle={(e) => e.currentTarget.open && onOpen?.()}>
          <summary className="inline-flex min-h-11 cursor-pointer items-center gap-1.5">
            <Icon name="forward" className="size-4 text-muted transition-transform group-open:rotate-90" />
            <h2 id={id} className="text-xl font-semibold">
              {title}
            </h2>
          </summary>
          <div className="mt-1 mb-3 flex flex-wrap items-end justify-between gap-x-4 gap-y-2">
            {hint && <p className="max-w-[70ch] text-sm text-muted">{hint}</p>}
            {actions}
          </div>
          {children}
        </details>
      </section>
    )
  return (
    <section aria-labelledby={id}>
      <div className="mb-3 flex flex-wrap items-end justify-between gap-x-4 gap-y-2">
        <div>
          <h2 id={id} className="text-xl font-semibold">
            {title}
          </h2>
          {hint && <p className="mt-0.5 max-w-[70ch] text-sm text-muted">{hint}</p>}
        </div>
        {actions}
      </div>
      {children}
    </section>
  )
}

export function Card({ children, className = 'p-5 sm:p-6' }: { children: ReactNode; className?: string }) {
  return <div className={`rounded-2xl bg-surface shadow-card ${className}`}>{children}</div>
}

/** Rows on one surface, separated by hairlines. */
export function RowList({ children }: { children: ReactNode }) {
  return <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">{children}</ul>
}

export function BackLink({ to, children }: { to: string; children: ReactNode }) {
  return (
    <Link to={to} className={`mb-3 inline-flex items-center gap-0.5 text-sm ${linkClass}`}>
      <Icon name="back" className="size-4" />
      {children}
    </Link>
  )
}

// ---- small pieces ----

export type Tone = 'neutral' | 'good' | 'warn' | 'bad'

const toneText: Record<Tone, string> = { neutral: 'text-muted', good: 'text-good', warn: 'text-warn', bad: 'text-bad' }
const toneIcon: Record<Tone, IconName> = { neutral: 'minus', good: 'check', warn: 'warning', bad: 'close' }

/** A state: always icon plus words, never color alone. */
export function Tag({ tone = 'neutral', icon = toneIcon[tone], children }: { tone?: Tone; icon?: IconName; children: ReactNode }) {
  return (
    <span className={`inline-flex items-center gap-1 text-sm font-medium ${toneText[tone]}`}>
      <Icon name={icon} className="size-4" />
      {children}
    </span>
  )
}

/** One number with its name. `small` is for values that are words. */
export function Stat({ label, value, note, small = false }: { label: string; value: ReactNode; note?: ReactNode; small?: boolean }) {
  return (
    <div className="min-w-0">
      <dt className="text-sm text-muted">{label}</dt>
      <dd className={`mt-0.5 font-semibold ${small ? 'text-base' : 'text-2xl'}`}>{value}</dd>
      {note && <dd className="text-sm text-muted">{note}</dd>}
    </div>
  )
}

/**
 * One small card that answers one question with one number (DESIGN.md, Stat tile): label, value, an optional change ("▼ 12 ₾ (−8%) since 1 Dec")
 * and its age in words ("as of today 06:00"). With `to` the whole tile is one link, named by its label, value and change. KPI rows hold 2 to 4.
 * `more`: a second link under the change, such as "26 new sites to decide". A link cannot sit in a link, so then the first one covers the tile from below.
 */
export function StatTile({ label, value, change, age, to, more }: { label: string; value: ReactNode; change?: ReactNode; age?: ReactNode; to?: string; more?: ReactNode }) {
  const head = (
    <>
      <span className="block text-sm text-muted">{label}</span>{' '}
      <span className="mt-1 block text-stat font-semibold">{value}</span>
      {change && (
        <>
          {' '}
          <span className="mt-1 block">{change}</span>
        </>
      )}
    </>
  )
  const ageLine = age && (
    <>
      {' '}
      <span className="mt-1.5 flex items-center gap-1 text-caption text-muted">
        <Icon name="clock" className="size-3.5" />
        {age}
      </span>
    </>
  )
  const body = (
    <>
      {head}
      {ageLine}
    </>
  )
  const box = 'block min-w-0 rounded-2xl bg-surface px-5 py-4 shadow-card'
  if (to && more)
    return (
      // The ring of the first link goes round the whole card, as on a tile without `more`.
      <div className={`${box} relative transition-colors hover:bg-well has-[>a:focus-visible]:outline-3 has-[>a:focus-visible]:outline-offset-2 has-[>a:focus-visible]:outline-series`}>
        <Link to={to} className="block after:absolute after:inset-0 after:rounded-2xl focus-visible:outline-none">
          {head}
        </Link>
        <span className="relative mt-1 block text-sm">{more}</span>
        {ageLine}
      </div>
    )
  return to ? (
    <Link to={to} className={`${box} transition-colors hover:bg-well`}>
      {body}
    </Link>
  ) : (
    <div className={box}>{body}</div>
  )
}

/**
 * "Too early to say: from 3 Jan." It always names its day, so the type asks for it. `year`: "12 Mar 2027" when the day is in another year.
 * `history`: "Not enough history yet: from 3 Jan." (When to buy, from our prices).
 */
export function TooEarly({ day, year = false, history = false, children }: { day: string; year?: boolean; history?: boolean; children?: ReactNode }) {
  const { t, f } = useI18n()
  return (
    <Notice>
      {t(history ? 'tooEarly.history' : 'tooEarly.from', { day: year ? f.dayNear(day) : f.dayShort(day) })}
      {children && <> {children}</>}
    </Notice>
  )
}

export function Notice({ tone = 'neutral', title, children }: { tone?: Tone; title?: string; children: ReactNode }) {
  return (
    <div className="flex gap-3 rounded-xl bg-well px-4 py-3 text-sm">
      <Icon name={tone === 'neutral' ? 'clock' : toneIcon[tone]} className={`mt-0.5 size-4.5 ${toneText[tone]}`} />
      <div className="min-w-0 space-y-1">
        {title && <p className="font-semibold">{title}</p>}
        <div className="text-muted">{children}</div>
      </div>
    </div>
  )
}

// ---- loading, empty, error ----

export function EmptyState({ title, children, action }: { title: string; children?: ReactNode; action?: ReactNode }) {
  return (
    <div className="rounded-2xl bg-surface px-5 py-6 sm:px-6 sm:py-10 text-center shadow-card">
      <p className="text-lg font-semibold">{title}</p>
      {children && <div className="mx-auto mt-1.5 max-w-[56ch] text-muted">{children}</div>}
      {action && <div className="mt-5 flex flex-wrap justify-center gap-2">{action}</div>}
    </div>
  )
}

export function Skeleton({ rows = 3 }: { rows?: number }) {
  const { t } = useI18n()
  return (
    <div role="status" className="space-y-3">
      <span className="sr-only">{t('common.loading')}</span>
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="h-24 animate-pulse rounded-2xl bg-surface shadow-card" />
      ))}
    </div>
  )
}

const CONFLICTS = ['readingOff', 'noSite', 'checkRunning', 'resultsGone', 'targetRunning', 'olderPrice', 'notAPair', 'georgiaOff'] as const

export function useErrorText() {
  const { t } = useI18n()
  return (error: unknown) => {
    if (error instanceof TypeError || (error instanceof ApiError && error.status === 502)) return t('error.offline')
    if (error instanceof ApiError && error.status === 404) return t('error.notFound')
    if (error instanceof ApiError) {
      const conflict = CONFLICTS.find((x) => x === error.problem?.code)
      if (conflict) return t(`error.conflict.${conflict}`)
      const errors = Object.entries(error.problem?.errors ?? {})
      if (errors.length > 0) return errors.flatMap(([, texts]) => texts).join(' ')
      return error.problem?.detail ?? t('error.server', { status: error.status })
    }
    return t('error.unexpected')
  }
}

export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { t } = useI18n()
  const text = useErrorText()
  const missing = error instanceof ApiError && error.status === 404
  return (
    <div role="alert" className="rounded-2xl bg-surface px-6 py-10 text-center shadow-card">
      <h2 className="text-lg font-semibold">{t(missing ? 'error.notFoundTitle' : 'error.title')}</h2>
      <p className="mx-auto mt-1.5 max-w-[56ch] text-muted">{text(error)}</p>
      {onRetry && !missing && (
        <Button kind="primary" className="mt-5" onClick={onRetry}>
          {t('common.retry')}
        </Button>
      )}
    </div>
  )
}

/** What went wrong with a change the user asked for. */
export function ActionError({ error }: { error: unknown }) {
  const text = useErrorText()
  if (!error) return null
  return (
    <p role="alert" className="text-sm text-bad">
      {text(error)}
    </p>
  )
}

/** Shows a query: skeleton, error with retry, or the data (kept on screen while it refreshes). */
export function Loaded<T>({ query, rows, children }: { query: UseQueryResult<T>; rows?: number; children: (data: T) => ReactNode }) {
  const { t } = useI18n()
  if (query.data === undefined) {
    return query.isError ? <ErrorState error={query.error} onRetry={() => void query.refetch()} /> : <Skeleton rows={rows} />
  }
  return (
    <>
      {query.isError && (
        <div className="mb-4">
          <Notice tone="warn">
            {t('error.stale')}{' '}
            <button type="button" className={linkClass} onClick={() => void query.refetch()}>
              {t('common.retry')}
            </button>
          </Notice>
        </div>
      )}
      <div className={query.isPlaceholderData ? 'opacity-60 transition-opacity' : undefined}>{children(query.data)}</div>
    </>
  )
}

// ---- dialog ----

export function Dialog({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  const { t } = useI18n()
  const ref = useRef<HTMLDialogElement>(null)
  const body = useRef<HTMLDivElement>(null)
  const id = useId()

  useEffect(() => {
    const dialog = ref.current
    if (!dialog || dialog.open) return
    dialog.showModal()
    // The browser begins at the close button. With a form the customer wants to type.
    body.current?.querySelector<HTMLElement>('input:not([type=radio], [type=checkbox]), select, textarea')?.focus()
  }, [])

  return (
    <dialog
      ref={ref}
      aria-labelledby={id}
      onClose={onClose}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[min(40rem,calc(100vw-2rem))] overflow-y-auto rounded-2xl bg-surface p-5 text-left text-base font-normal whitespace-normal text-ink shadow-2xl ring-1 ring-press sm:p-7"
    >
      <div className="mb-5 flex items-start justify-between gap-4">
        <h2 id={id} className="text-xl font-semibold">
          {title}
        </h2>
        <button
          type="button"
          onClick={() => ref.current?.close()}
          aria-label={t('common.close')}
          className="-mt-1 -mr-1 grid size-8 place-items-center rounded-full bg-well text-muted hover:text-ink"
        >
          <Icon name="close" className="size-4" />
        </button>
      </div>
      <div ref={body}>{children}</div>
    </dialog>
  )
}

export function ConfirmDialog({
  title,
  text,
  confirm,
  busy,
  error,
  onConfirm,
  onClose,
}: {
  title: string
  text: string
  confirm: string
  busy: boolean
  error: unknown
  onConfirm: () => void
  onClose: () => void
}) {
  const { t } = useI18n()
  return (
    <Dialog title={title} onClose={onClose}>
      <p className="text-muted">{text}</p>
      <div className="mt-6 flex items-center justify-end gap-2">
        <ActionError error={error} />
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <Button kind="danger" busy={busy} onClick={onConfirm}>
          {confirm}
        </Button>
      </div>
    </Dialog>
  )
}

// ---- tabs and filters ----

export interface TabLink {
  to: string
  label: string
}

/** Up to 6 tabs all show. From 7 the first 4 show and the rest are under More (DESIGN.md, Tabs and the More menu). */
const MOST_TABS = 6
const BEFORE_MORE = 4

const tabClass = (current: boolean) =>
  `shrink-0 rounded-tab px-2.5 py-1.5 whitespace-nowrap sm:px-3 text-sm transition-colors ${current ? 'bg-raised font-semibold shadow-sm' : 'font-medium text-ink/80 hover:text-ink'}`

/**
 * The pages of one part of the app, as links, so each one has an address. The open one is raised and in weight 600: in dark mode the fill alone is
 * 1.24:1 against the bar. On a phone the tabs wrap to a second line: a cut tab gives no sign that the bar scrolls.
 */
export function TabBar({ label, tabs, current }: { label: string; tabs: TabLink[]; current: string }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  const box = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)
  const listId = useId()
  const split = tabs.length > MOST_TABS
  const shown = split ? tabs.slice(0, BEFORE_MORE) : tabs
  const rest = split ? tabs.slice(BEFORE_MORE) : []
  const here = rest.find((x) => x.to === current)

  useEffect(() => {
    if (!open) return
    const away = (e: PointerEvent) => {
      if (!box.current?.contains(e.target as Node)) setOpen(false)
    }
    // Escape closes it from the button or from a link in it, and the focus goes back to the button.
    const escape = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || !box.current?.contains(document.activeElement)) return
      setOpen(false)
      button.current?.focus()
    }
    document.addEventListener('pointerdown', away)
    document.addEventListener('keydown', escape)
    return () => {
      document.removeEventListener('pointerdown', away)
      document.removeEventListener('keydown', escape)
    }
  }, [open])

  return (
    // Relative: on a phone the list of More opens under the whole bar, so it never runs off the screen.
    <nav aria-label={label} className="relative flex w-fit max-w-full flex-wrap gap-0.5 rounded-xl bg-line/70 p-0.5">
      {shown.map((x) => (
        <Link key={x.to} to={x.to} aria-current={x.to === current ? 'page' : undefined} className={tabClass(x.to === current)}>
          {x.label}
        </Link>
      ))}
      {rest.length > 0 && (
        <div
          ref={box}
          className="sm:relative"
          // The keyboard left it: it would cover the field that has the focus. Not when the focus goes nowhere (Safari does not focus on a click).
          onBlur={(e) => {
            if (e.relatedTarget && !box.current?.contains(e.relatedTarget)) setOpen(false)
          }}
        >
          <button ref={button} type="button" aria-expanded={open} aria-controls={listId} onClick={() => setOpen(!open)} className={`inline-flex items-center gap-1 ${tabClass(here !== undefined)}`}>
            {here ? t('tabs.moreAt', { tab: here.label }) : t('tabs.more')}
            <Icon name="down" className="size-4" />
          </button>
          {open && (
            <ul id={listId} className="absolute top-full left-0 z-20 mt-1 w-max max-w-full min-w-48 sm:right-0 sm:left-auto sm:max-w-[calc(100vw-2rem)] rounded-xl bg-float p-1 shadow-card ring-1 ring-press">
              {rest.map((x) => (
                <li key={x.to}>
                  <Link
                    to={x.to}
                    aria-current={x.to === current ? 'page' : undefined}
                    onClick={() => setOpen(false)}
                    className={`flex min-h-11 items-center rounded-lg px-3 text-sm sm:min-h-9 ${x.to === current ? 'bg-well font-semibold' : 'font-medium hover:bg-well'}`}
                  >
                    {x.label}
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </nav>
  )
}

export interface Filter {
  /** Its name in the address. */
  key: string
  label: string
  options: Choice<string>[]
  /** Used when the address has none; it is not written into the address. */
  initial: string
  /** A segmented control for 2 to 5 short choices, a select for more. */
  as?: 'segmented' | 'select'
}

/** One wrapping row of choices above a view. Each choice writes the address, so every view can be kept, sent and reloaded. */
export function FilterRow({ label, filters }: { label: string; filters: Filter[] }) {
  const { get, set } = useFilterParams()
  return (
    <div role="group" aria-label={label} className="flex flex-wrap items-end gap-x-4 gap-y-3">
      {filters.map((x) => {
        const value = x.options.some((o) => o.value === get(x.key)) ? get(x.key) : x.initial
        const change = (next: string) => set({ [x.key]: next === x.initial ? '' : next })
        return x.as === 'select' ? (
          <div key={x.key} className="w-full sm:w-56">
            <SelectField label={x.label} value={value} onChange={change} options={x.options} />
          </div>
        ) : (
          <div key={x.key} className="min-w-0">
            {/* The same visible label as a select beside it. The group is named by its own legend. */}
            <p aria-hidden="true" className="mb-1 text-sm font-medium">
              {x.label}
            </p>
            <Segmented label={x.label} value={value} onChange={change} options={x.options} />
          </div>
        )
      })}
    </div>
  )
}
