import type { UseQueryResult } from '@tanstack/react-query'
import { useEffect, useId, useRef, type ButtonHTMLAttributes, type ReactNode } from 'react'
import { Link, type LinkProps } from 'react-router'
import { ApiError } from '../api/client'
import { useI18n } from '../i18n'
import { isWebUrl } from '../lib/listing'
import { Icon, type IconName } from './icons'

// ---- buttons and links ----

type ButtonKind = 'primary' | 'secondary' | 'plain' | 'danger'

const buttonBase =
  'inline-flex min-h-9 items-center justify-center gap-1.5 rounded-full py-1.5 text-sm font-medium transition-colors disabled:cursor-not-allowed disabled:opacity-50'
const buttonKinds: Record<ButtonKind, string> = {
  primary: 'bg-accent px-4 text-white hover:bg-accent-press',
  secondary: 'bg-ink/8 px-4 text-ink hover:bg-ink/14',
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

export function Page({ title, lead, actions, children }: { title: string; lead?: ReactNode; actions?: ReactNode; children: ReactNode }) {
  useEffect(() => {
    document.title = `${title} – GE Deal Tracker`
  }, [title])
  return (
    <>
      <header className="mb-7 flex flex-wrap items-end justify-between gap-x-6 gap-y-4">
        <div className="min-w-0">
          <h1 className="text-[1.75rem] leading-tight font-semibold break-words sm:text-[2.125rem]">{title}</h1>
          {lead && <div className="mt-1.5 max-w-[65ch] text-muted">{lead}</div>}
        </div>
        {actions && <div className="flex flex-wrap gap-2">{actions}</div>}
      </header>
      <div className="space-y-8">{children}</div>
    </>
  )
}

export function Section({ title, hint, actions, children }: { title: string; hint?: ReactNode; actions?: ReactNode; children: ReactNode }) {
  const id = useId()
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

const FIELDS = ['name', 'title', 'price', 'url', 'vin', 'city', 'costs', 'filters', 'categoryCode', 'refreshMinutes', 'dailyPageLimit', 'seenOn'] as const

/** The server answers in English. In Georgian the fields are named and the rest is said in our own words. */
export function useErrorText() {
  const { t, lang } = useI18n()
  return (error: unknown) => {
    if (error instanceof TypeError || (error instanceof ApiError && error.status === 502)) return t('error.offline')
    if (error instanceof ApiError && error.status === 404) return t('error.notFound')
    if (error instanceof ApiError) {
      const errors = Object.entries(error.problem?.errors ?? {})
      if (lang === 'ka') {
        const names = FIELDS.filter((x) => errors.some(([key]) => key.toLowerCase().includes(x.toLowerCase())))
        if (errors.length > 0) return names.length > 0 ? t('error.fields', { fields: names.map((x) => t(`error.field.${x}`)).join(', ') }) : t('error.invalid')
        if (error.status < 500) return t(error.status === 409 ? 'error.conflict' : 'error.invalid')
        return t('error.server', { status: error.status })
      }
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
  const id = useId()

  useEffect(() => {
    const dialog = ref.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  return (
    <dialog
      ref={ref}
      aria-labelledby={id}
      onClose={onClose}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[min(40rem,calc(100vw-2rem))] overflow-y-auto rounded-2xl bg-surface p-5 text-ink shadow-2xl sm:p-7"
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
      {children}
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
