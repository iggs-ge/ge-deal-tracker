import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { useLocation } from 'react-router'
import { ApiError, api } from '../api/client'
import { useAction, useShopSettings, useTelegram, useTelegramLink } from '../api/hooks'
import type { PhoneKind, TelegramBotDto, TelegramDto, TelegramKindsDto, TelegramLinkDto, TelegramTestDto } from '../api/types'
import { useI18n } from '../i18n'
import { FACT } from '../lib/finds'
import { Segmented, Switch, TextField } from './forms'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, Button, Card, ConfirmDialog, ExternalLink, Loaded, Notice, Section } from './ui'

// Messages on the phone through Telegram, with a bot the owner makes himself (docs/PLAN_0.13.md, section 7.1). Four steps; each is folded once done.

const KINDS: PhoneKind[] = ['drops', 'chances', 'sites', 'brief', 'hold']
const PER_DAY = ['10', '20', '50'] as const
const BOT_HELP = 'https://core.telegram.org/bots/features#creating-a-new-bot'

/** A saved search can send price drops when it is a search or a kind list of shop goods, with no condition or fact chosen (SavedSearchDrops.QueryOf). */
export function canSendDrops(path: string) {
  if (!/^\/shops\/(find|kind\/[^/?]+)(\?|$)/.test(path)) return false
  const params = new URLSearchParams(path.split('?')[1] ?? '')
  return !params.get('condition')?.trim() && ![...params.keys()].some((x) => x.startsWith(FACT))
}

export function PhoneSection() {
  const { t } = useI18n()
  const telegram = useTelegram()
  const { hash } = useLocation()
  const place = useRef<HTMLDivElement>(null)
  const ready = telegram.data !== undefined
  // The address /settings#phone opens here once the card is there.
  useEffect(() => {
    if (ready && hash === '#phone') place.current?.scrollIntoView?.({ block: 'start' })
  }, [ready, hash])
  return (
    <div id="phone" ref={place} className="scroll-mt-20">
      <Section title={t('phone.title')} hint={t('phone.hint')}>
        <Loaded query={telegram} rows={3}>
          {(data) => <PhoneCard data={data} />}
        </Loaded>
      </Section>
    </div>
  )
}

function PhoneCard({ data }: { data: TelegramDto }) {
  const { t } = useI18n()
  const copyId = useId()
  const linked = data.chatLinked
  const copy = data.isCopy ? copyId : undefined
  return (
    <Card className="p-0">
      {data.isCopy && (
        <div id={copyId} className="px-5 pt-5 sm:px-6">
          <Notice tone="warn">{t('phone.copy')}</Notice>
        </div>
      )}
      <ol className="divide-y divide-line">
        <Step n={1} title={t('phone.make')} done={data.tokenSet || data.oldPlaceSet}>
          <p className="max-w-[65ch]">{t('phone.makeText')}</p>
          <ExternalLink href={BOT_HELP}>{t('phone.makeLink')}</ExternalLink>
        </Step>
        <Step n={2} title={t('phone.token')} done={data.tokenSet} note={data.botName ? `@${data.botName}` : undefined}>
          <TokenForm data={data} copy={copy} />
        </Step>
        <Step n={3} title={t('phone.link')} done={linked}>
          {/* After "Remove Telegram" a link started before is forgotten. */}
          <LinkChat key={String(data.tokenSet)} data={data} copy={copy} />
        </Step>
        <Step n={4} title={t('phone.what')} done={false}>
          <Kinds data={data} copy={copy} />
        </Step>
      </ol>
    </Card>
  )
}

/** One step: open while it is to do, folded with "Done" when it is done. It can be opened again. */
function Step({ n, title, done, note, children }: { n: number; title: string; done: boolean; note?: string; children: ReactNode }) {
  const { t } = useI18n()
  return (
    <li>
      <details open={!done} className="group px-5 py-4 sm:px-6">
        <summary className="flex min-h-11 cursor-pointer list-none items-center gap-3 [&::-webkit-details-marker]:hidden">
          <span
            aria-hidden
            className={`grid size-7 shrink-0 place-items-center rounded-full text-sm font-semibold tabular-nums ${done ? 'bg-accent text-white' : 'bg-well text-ink'}`}
          >
            {done ? <Icon name="check" className="size-4" /> : n}
          </span>
          <span className="min-w-0 flex-1">
            <span className="sr-only">{t('phone.step', { n })}: </span>
            <span className="font-medium">{title}</span>
            {done && <span className="ml-2 text-sm text-muted">{[t('phone.done'), note].filter(Boolean).join(' · ')}</span>}
          </span>
          <Icon name="forward" className="size-4 text-muted transition-transform group-open:rotate-90" />
        </summary>
        <div className="mt-3 space-y-3 pl-10 text-sm">{children}</div>
      </details>
    </li>
  )
}

const codeOf = (error: unknown) => (error instanceof ApiError ? ((error.problem as { code?: string } | null)?.code ?? null) : null)

function TokenForm({ data, copy }: { data: TelegramDto; copy?: string }) {
  const { t } = useI18n()
  const [token, setToken] = useState('')
  const [bot, setBot] = useState<string | null>(null)
  const save = useAction((value: string) => api.put<TelegramBotDto>('/telegram/token', { token: value }))
  const code = codeOf(save.error)
  const refusal = code === 'form' ? t('phone.form') : code === 'refused' ? t('phone.refused') : code === 'unreachable' ? t('phone.unreachable') : null
  return (
    <form
      className="space-y-3"
      onSubmit={(e) => {
        e.preventDefault()
        setBot(null)
        // The field is emptied either way: the token is never kept on the page.
        const value = token
        setToken('')
        save.mutate(value, { onSuccess: (answer) => setBot(answer.botName) })
      }}
    >
      {data.tokenSet && data.botName && !bot && <p className="text-muted">{t('phone.tokenSaved', { bot: data.botName })}</p>}
      <div className="max-w-md">
        <TextField label={t('phone.tokenField')} type="password" secret value={token} onChange={setToken} />
      </div>
      <div className="flex flex-wrap items-center gap-3">
        <Button type="submit" kind="primary" busy={save.isPending} disabled={token.trim().length === 0 || data.isCopy} aria-describedby={copy}>
          {t('phone.check')}
        </Button>
      </div>
      <div aria-live="polite" className="space-y-2">
        {bot && <Notice tone="good">{t('phone.works', { bot })}</Notice>}
        {refusal ? <Notice tone="warn">{refusal}</Notice> : <ActionError error={save.error} />}
      </div>
      <p className="max-w-[65ch] text-muted">{t('phone.where')}</p>
    </form>
  )
}

const clock = (seconds: number) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`

function LinkChat({ data, copy }: { data: TelegramDto; copy?: string }) {
  const { t } = useI18n()
  const toast = useToast()
  const [started, setStarted] = useState<TelegramLinkDto | null>(null)
  const [now, setNow] = useState(() => Date.now())
  const start = useAction(() => api.post<TelegramLinkDto>('/telegram/link', {}))
  const off = useAction(() => api.post('/telegram/webhook-off', {}))
  const client = useQueryClient()
  const state = useTelegramLink(started !== null).data
  const waiting = started !== null && (state === undefined || state.state === 'waiting')
  // Linked: the card asks again, so step 3 folds and the kinds can be switched; the status too, so every "Telegram is connected" is right at once.
  useEffect(() => {
    if (state?.state !== 'linked') return
    void client.invalidateQueries({ queryKey: ['/telegram'] })
    void client.invalidateQueries({ queryKey: ['/status'] })
  }, [state?.state, client])
  useEffect(() => {
    if (!waiting) return
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [waiting])
  const left = started ? Math.max(0, Math.ceil((Date.parse(started.until) - now) / 1000)) : 0
  const begin = () =>
    start.mutate(undefined, {
      onSuccess: (link) => {
        setNow(Date.now())
        setStarted(link)
      },
    })
  const outcome = started && state && state.state !== 'waiting' ? state.state : null
  return (
    <div className="space-y-3">
      {!data.tokenSet && <p className="text-muted">{t('phone.linkFirst')}</p>}
      {waiting ? (
        <div className="space-y-2">
          <p>{t('phone.linkOpen')}</p>
          <p className="break-all">
            <ExternalLink href={started.link}>{started.link}</ExternalLink>
          </p>
          <p className="text-muted" aria-live="polite">
            {t('phone.waiting', { time: clock(left) })}
          </p>
        </div>
      ) : (
        <Button kind={data.chatLinked ? 'secondary' : 'primary'} busy={start.isPending} disabled={!data.tokenSet || data.isCopy} aria-describedby={copy} onClick={begin}>
          {outcome && outcome !== 'linked' ? t('phone.again') : t('phone.link')}
        </Button>
      )}
      <div aria-live="polite" className="space-y-2">
        {outcome === 'linked' && <Notice tone="good">{t('phone.linked')}</Notice>}
        {outcome === 'expired' && <Notice tone="warn">{t('phone.expired')}</Notice>}
        {outcome === 'refused' && <Notice tone="warn">{t('phone.linkRefused')}</Notice>}
        {outcome === 'webhook' && (
          <Notice tone="warn">
            <span className="block">{t('phone.webhook')}</span>
            <Button
              kind="plain"
              className="-ml-2"
              busy={off.isPending}
              onClick={() => off.mutate(undefined, { onSuccess: () => (setStarted(null), toast({ text: t('phone.webhookDone') })) })}
            >
              {t('phone.webhookOff')}
            </Button>
          </Notice>
        )}
        {!outcome && data.chatLinked && !waiting && <p className="text-muted">{t('phone.linked')}</p>}
        <ActionError error={start.error ?? off.error} />
      </div>
    </div>
  )
}

function Kinds({ data, copy }: { data: TelegramDto; copy?: string }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const firstId = useId()
  const searches = useShopSettings().data?.savedSearches
  const [removing, setRemoving] = useState(false)
  const [test, setTest] = useState<TelegramTestDto | null>(null)
  const save = useAction((input: TelegramKindsDto) => api.put<TelegramDto>('/telegram/kinds', input), 'telegram-kinds')
  const send = useAction(() => api.post<TelegramTestDto>('/telegram/test', {}))
  const remove = useAction(() => api.delete('/telegram'))
  const locked = !data.chatLinked || data.isCopy
  const why = data.isCopy ? copy : !data.chatLinked ? firstId : undefined
  const change = (kinds: PhoneKind[], perDay = data.perDay) => save.mutate({ kinds: KINDS.filter((k) => kinds.includes(k)), perDay })
  const can = searches?.filter((s) => canSendDrops(s.path)).length ?? 0
  const cannot = (searches?.length ?? 0) - can
  const savedLine = searches === undefined ? null : searches.length === 0 ? t('phone.savedNone') : cannot === 0 ? t('phone.saved', { can }) : t('phone.savedSome', { can, cannot })
  return (
    <div className="space-y-4">
      {!data.chatLinked && (
        <p id={firstId} className="text-muted">
          {t('phone.whatFirst')}
        </p>
      )}
      <ul className="divide-y divide-line rounded-xl bg-well">
        {KINDS.map((kind) => {
          const hint = kind === 'drops' ? savedLine : t(`phone.hint.${kind}`)
          return (
            <li key={kind} className="flex items-start justify-between gap-4 px-4 py-3">
              <span className="min-w-0">
                <span className="block font-medium text-ink">{t(`phone.kind.${kind}`)}</span>
                {hint && <span className="block text-muted">{hint}</span>}
              </span>
              <Switch
                label={t(`phone.kind.${kind}`)}
                checked={data.kinds.includes(kind)}
                disabled={locked || save.isPending}
                describedBy={why}
                onChange={(on) => change(on ? [...data.kinds, kind] : data.kinds.filter((k) => k !== kind))}
              />
            </li>
          )
        })}
      </ul>
      <div className="space-y-2">
        <p className="font-medium">{t('phone.perDay')}</p>
        {locked ? (
          <p className="text-muted tabular-nums">{data.perDay}</p>
        ) : (
          <Segmented label={t('phone.perDay')} value={String(data.perDay) as (typeof PER_DAY)[number]} onChange={(value) => change(data.kinds, Number(value))} options={PER_DAY.map((x) => ({ value: x, label: x }))} />
        )}
        {data.heldToday > 0 && <p className="text-muted">{t('phone.held', { n: data.heldToday })}</p>}
      </div>
      <ActionError error={save.error} />
      <p className="max-w-[65ch] text-muted">{t('phone.never')}</p>
      {data.oldPlaceSet && <Notice tone="warn">{t('phone.oldPlace')}</Notice>}
      <div className="flex flex-wrap items-center gap-x-3 gap-y-2 border-t border-line pt-4">
        <Button busy={send.isPending} disabled={locked} aria-describedby={why} onClick={() => send.mutate(undefined, { onSuccess: setTest })}>
          {t('phone.test')}
        </Button>
        {(data.tokenSet || data.chatLinked) && (
          <Button kind="danger" disabled={data.isCopy} aria-describedby={copy} onClick={() => setRemoving(true)}>
            {t('phone.remove')}
          </Button>
        )}
      </div>
      <div aria-live="polite" className="space-y-2">
        {test && (test.sent ? <Notice tone="good">{t('phone.testSent')}</Notice> : <Notice tone="warn">{t('phone.testFailed', { error: test.error ?? '' })}</Notice>)}
        <ActionError error={send.error} />
        {!test && data.lastSent && <p className="text-muted">{t('phone.lastSent', { when: f.relative(data.lastSent) })}</p>}
        {!test && data.lastError && <p className="text-muted">{t('phone.lastError', { error: data.lastError })}</p>}
      </div>
      {removing && (
        <ConfirmDialog
          title={t('phone.removeTitle')}
          text={t('phone.removeText')}
          confirm={t('phone.remove')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() =>
            remove.mutate(undefined, {
              onSuccess: () => {
                setRemoving(false)
                setTest(null)
                toast({ text: t('phone.removed') })
              },
            })
          }
          onClose={() => setRemoving(false)}
        />
      )}
    </div>
  )
}
