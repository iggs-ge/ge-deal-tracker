import { useState } from 'react'
import { Link, useLocation } from 'react-router'
import { api } from '../api/client'
import { useAbroadSearches, useAction, useImportRules, useMarkets, useSettings, useUsShopsSummary } from '../api/hooks'
import type { AbroadSearchDto, AbroadSearchInputDto, AppSettings, ApprovalState, KeyTestDto, MarketDto, SourceDto } from '../api/types'
import { Switch, SelectField, TextField } from './forms'
import { useToast } from './toast'
import { ActionError, Button, ConfirmDialog, Dialog, ExternalLink, linkClass, Notice, RowList, Section, Tag } from './ui'
import { useI18n, type Key } from '../i18n'
import { today } from '../lib/format'

const GEORGIA = 'GE'
const USA = 'US'
const APPROVALS: ApprovalState[] = ['notApplied', 'waiting', 'approved']

const saveSettings = (input: AppSettings) => api.put<AppSettings>('/settings', input)

/** Georgia and the USA switched on and off (docs/PLAN_0.11.md, section 4.5). Turning the USA on the first time says what it needs; Georgia off is confirmed. */
/** "76 US shops read", for the lines of the USA while US shops are read; null for another market or while they are not. */
export function useUsShopsRead(market: string) {
  const { t, f } = useI18n()
  const summary = useUsShopsSummary().data
  if (market !== USA || !summary?.marketOn || !summary.on || summary.readNow === 0) return null
  return t('usShops.usShopsRead', { n: summary.readNow, count: f.num(summary.readNow) })
}

export function MarketsSection() {
  const { t, f } = useI18n()
  const toast = useToast()
  const markets = useMarkets().data
  const settings = useSettings().data
  const save = useAction(saveSettings)
  const [asking, setAsking] = useState<'first' | 'georgiaOff' | null>(null)
  const [forwarder, setForwarder] = useState<string | null>(null)
  const forwarders = useImportRules(asking === 'first').data?.forwarders
  const usShopsRead = useUsShopsRead(USA)
  if (!markets || !settings) return null

  const set = (market: MarketDto, on: boolean) =>
    save.mutate(
      {
        ...settings,
        markets: on ? [...settings.markets, market.code] : settings.markets.filter((x) => x !== market.code),
        // The first time the USA goes on, the forwarder is chosen with it (docs/PLAN_0.11.md, section 5.1).
        import: forwarder && forwarder !== settings.import.forwarder ? { ...settings.import, forwarder, otherUsdPerKg: forwarder === 'other' ? (settings.import.otherUsdPerKg ?? 9) : null } : settings.import,
      },
      {
        onSuccess: () => {
          setAsking(null)
          toast({ text: t(on ? 'markets.saved.on' : 'markets.saved.off', { name: market.name }) })
        },
      },
    )
  const georgia = markets.find((x) => x.code === GEORGIA)!
  const usa = markets.find((x) => x.code === USA)!
  const flip = (market: MarketDto, on: boolean) => {
    if (market.code === GEORGIA && !on) setAsking('georgiaOff')
    // The first time: no source of the USA has a key yet.
    else if (market.code === USA && on && market.keysSet === 0) setAsking('first')
    else set(market, on)
  }

  return (
    <Section title={t('markets.title')} hint={t('markets.hint')}>
      <RowList>
        {markets.map((market) => (
          <li key={market.code} className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4 py-3.5 sm:px-5">
            <div className="min-w-0">
              <p className="font-medium">
                {market.name} <span className="text-muted">{market.currency}</span>
              </p>
              <p className="text-sm text-muted">
                {[market.home && t('markets.home'), t('markets.sources', { on: market.sourcesOn, all: market.sources }), !market.home && t('markets.keys', { n: market.keysSet, count: f.num(market.keysSet) }), market.code === USA && usShopsRead]
                  .filter(Boolean)
                  .join(' · ')}
              </p>
              {!market.home && (
                <p className="flex flex-wrap gap-x-4 text-sm">
                  <Link to="/settings/abroad" className={linkClass}>
                    {t('markets.abroadLink')}
                  </Link>
                  <Link to="/settings/sites?market=US" className={linkClass}>
                    {t('markets.sitesLink')}
                  </Link>
                  <Link to="/settings/import" className={linkClass}>
                    {t('markets.importLink')}
                  </Link>
                </p>
              )}
            </div>
            <Switch checked={market.on} disabled={save.isPending} onChange={(on) => flip(market, on)} label={t('markets.switch', { name: market.name })} />
          </li>
        ))}
      </RowList>
      <ActionError error={asking ? null : save.error} />
      {asking === 'first' && (
        <Dialog title={t('markets.firstTitle')} onClose={() => setAsking(null)}>
          {/* Three short lines and the one choice; the long text about keys is on the page of the US sources (docs/PLAN_0.12.md, section 6, finding 12). */}
          <div className="space-y-2 text-muted">
            {(['markets.first.short', 'markets.first.noKeyShort', 'markets.first.4'] as const).map((x) => (
              <p key={x}>{t(x)}</p>
            ))}
            <p>
              <Link to="/settings/sites?market=US#keys" className={linkClass}>
                {t('markets.first.more')}
              </Link>
            </p>
          </div>
          {forwarders && (
            <div className="mt-4">
              <SelectField
                label={t('markets.first.forwarder')}
                hint={t('markets.first.forwarderHint')}
                value={forwarder ?? settings.import.forwarder}
                onChange={setForwarder}
                options={forwarders.map((x) => ({ value: x.code, label: x.code === 'other' ? t('import.forwarder.other') : x.name }))}
              />
            </div>
          )}
          <div className="mt-6 flex items-center justify-end gap-2">
            <ActionError error={save.error} />
            <Button onClick={() => setAsking(null)}>{t('common.cancel')}</Button>
            <Button kind="primary" busy={save.isPending} onClick={() => set(usa, true)}>
              {t('markets.first.on')}
            </Button>
          </div>
        </Dialog>
      )}
      {asking === 'georgiaOff' && (
        <ConfirmDialog
          title={t('markets.georgiaOffTitle')}
          text={t('markets.georgiaOffText')}
          confirm={t('markets.georgiaOff')}
          busy={save.isPending}
          error={save.error}
          onConfirm={() => set(georgia, false)}
          onClose={() => setAsking(null)}
        />
      )}
    </Section>
  )
}

/** The long text about keys, on the page of the US sources: the switch of the USA links here (docs/PLAN_0.12.md, section 6, finding 12). */
/** Folded to its first line, so the cards come first; open when "More about keys" leads here (task test of 0.12, task 10). */
export function AboutKeys() {
  const { t } = useI18n()
  const { hash } = useLocation()
  return (
    <section id="keys" aria-labelledby="keys-title" className="scroll-mt-20 space-y-2 rounded-xl bg-well px-4 py-3 text-sm text-muted">
      <h2 id="keys-title" className="text-base font-semibold text-ink">
        {t('markets.keysTitle')}
      </h2>
      <p>{t('markets.first.1')}</p>
      <details open={hash === '#keys'} className="space-y-2">
        <summary className={`inline-flex min-h-6 cursor-pointer items-center ${linkClass}`}>{t('markets.keysMore')}</summary>
        {(['markets.first.2', 'markets.first.ebay', 'markets.first.bestbuy', 'markets.first.noKey', 'markets.first.3'] as const).map((x) => (
          <p key={x} className="mt-2">
            {t(x)}
          </p>
        ))}
      </details>
    </section>
  )
}

/** What to check when a source refused the key (docs/PLAN_0.11.md, section 4.4). */
export const CHECK_KEY: Record<string, Key> = { 'ebay-us': 'abroad.check.ebay', bestbuy: 'abroad.check.bestbuy' }

/** "Needs your key", "Needs eBay's approval" and the like: what a source abroad waits for, or how its key stands. */
export function keyNote(source: SourceDto, t: ReturnType<typeof useI18n>['t'], f: ReturnType<typeof useI18n>['f']) {
  const { key } = source.abroad!
  const name = source.name
  if (key.waits) return t(`abroad.wait.${key.waits}`, { name })
  if (!key.set) return t('abroad.needsKey')
  if (key.lastError)
    return source.troubleSince ? t('abroad.keyRefusedOn', { name, day: f.day(source.troubleSince), error: key.lastError }) : t('abroad.keyRefused', { name, error: key.lastError })
  return key.workedAt ? t('abroad.keyWorked', { when: f.relative(key.workedAt) }) : t('abroad.keySet')
}

/** The part of a card of a source abroad: its access, approval, key and the steps to get one (docs/PLAN_0.11.md, section 4.1). The key is never shown again. */
export function AbroadPart({ source }: { source: SourceDto }) {
  const { t, f } = useI18n()
  const abroad = source.abroad!
  const ready = abroad.key.set && !abroad.key.waits && !abroad.key.lastError
  // A stop because of the key says what to check in its notice above (SitesPage).
  const check = abroad.key.set && !abroad.key.waits && abroad.key.lastError && !source.blockedAt ? CHECK_KEY[source.code] : undefined
  return (
    <div className="space-y-3 text-sm">
      <div className="flex flex-wrap gap-2">
        <Tag tone="neutral">{t(`abroad.access.${abroad.access}`)}</Tag>
        <Tag tone={ready ? 'good' : 'warn'}>{keyNote(source, t, f)}</Tag>
      </div>
      {check && <p>{t(check)}</p>}
      {/* Its state and its next step first; what the source says, its calls and how long offers stay are under Details (docs/PLAN_0.12.md, section 6, finding 12). */}
      {abroad.needsApproval && <ApprovalField source={source} />}
      {(abroad.key.waits === null || abroad.key.waits === 'stopped') && <KeyForm source={source} />}
      <details className="rounded-xl bg-well px-3 py-2">
        <summary className="min-h-6 cursor-pointer font-medium">{t('abroad.details')}</summary>
        <div className="mt-2 space-y-1">
          <p className="text-muted">{abroad.says}</p>
          <p>{t('abroad.quota', { quota: abroad.quota })}</p>
          <p>{t('abroad.calls', { n: f.num(abroad.callsToday), limit: f.num(source.dailyPageLimit) })}</p>
          <p className="text-muted">{t('abroad.reads', { hours: abroad.readEveryHours, shown: abroad.shownHours, kept: abroad.keptHours })}</p>
        </div>
      </details>
      <details className="rounded-xl bg-well px-3 py-2">
        <summary className="cursor-pointer font-medium">{t('abroad.steps')}</summary>
        <ol className="mt-2 list-decimal space-y-1 pl-5">
          {abroad.howTo.map((step) => (
            <li key={step}>{step}</li>
          ))}
        </ol>
        <p className="mt-2 flex flex-wrap gap-x-4">
          {abroad.links.map((x) => (
            <ExternalLink key={x.url} href={x.url}>
              {x.label}
            </ExternalLink>
          ))}
        </p>
      </details>
    </div>
  )
}

/** What the owner says about the approval: chosen from the list, with the day it came. */
function ApprovalField({ source }: { source: SourceDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const settings = useSettings().data
  const save = useAction(saveSettings)
  const approval = source.abroad!.approval ?? { state: 'notApplied' as const, on: null }
  const [on, setOn] = useState(approval.on ?? today())
  if (!settings) return null
  const send = (state: ApprovalState, day: string | null) =>
    save.mutate(
      { ...settings, approvals: { ...settings.approvals, [source.code]: { state, on: state === 'approved' ? day : null } } },
      { onSuccess: () => toast({ text: t('common.saved') }) },
    )
  return (
    <div className="space-y-2">
      <SelectField
        label={t('abroad.approval')}
        value={approval.state}
        onChange={(state) => send(state, on)}
        options={APPROVALS.map((x) => ({ value: x, label: t(`abroad.approval.${x}`, { name: source.name }) }))}
      />
      {approval.state === 'approved' && (
        // The field writes the day next to it, as every date field does.
        <TextField label={t('abroad.approvedOn')} type="date" value={on} max={today()} onChange={(day) => (setOn(day), day && send('approved', day))} required />
      )}
      <ActionError error={save.error} />
    </div>
  )
}

/** Password fields: what is typed goes to the secrets file and is not shown again. Saving tries the key with 1 call. */
function KeyForm({ source }: { source: SourceDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const abroad = source.abroad!
  const [fields, setFields] = useState<Record<string, string>>({})
  const [removing, setRemoving] = useState(false)
  const [result, setResult] = useState<KeyTestDto | null>(null)
  const done = (answer: KeyTestDto) => {
    setResult(answer)
    setFields({})
  }
  const saveKey = useAction(() => api.put<KeyTestDto>(`/keys/${source.code}`, { fields }))
  const test = useAction(() => api.post<KeyTestDto>(`/keys/${source.code}/test`, {}))
  const remove = useAction(() => api.delete(`/keys/${source.code}`))
  const complete = abroad.keyFields.every((x) => (fields[x.name] ?? '').trim().length > 0)
  return (
    <form
      className="space-y-3"
      onSubmit={(e) => {
        e.preventDefault()
        saveKey.mutate(undefined, { onSuccess: done })
      }}
    >
      <p className="font-medium">{t('abroad.keyTitle')}</p>
      {abroad.keyFields.map((x) => (
        <TextField key={x.name} label={x.label} type="password" secret value={fields[x.name] ?? ''} onChange={(value) => setFields((d) => ({ ...d, [x.name]: value }))} />
      ))}
      <p className="text-muted">{t('abroad.keyHint')}</p>
      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" kind="primary" disabled={!complete} busy={saveKey.isPending}>
          {t('abroad.saveKey')}
        </Button>
        {abroad.key.set && (
          <>
            <Button busy={test.isPending} onClick={() => test.mutate(undefined, { onSuccess: done })}>
              {t('abroad.tryKey')}
            </Button>
            <Button kind="plain" onClick={() => setRemoving(true)}>
              {t('abroad.removeKey')}
            </Button>
          </>
        )}
      </div>
      {result && (
        <Notice tone={result.outcome === 'works' ? 'good' : 'warn'}>
          {t(`abroad.test.${result.outcome}`)} {result.message !== t(`abroad.test.${result.outcome}`) && result.message}
        </Notice>
      )}
      <ActionError error={saveKey.error ?? test.error} />
      {removing && (
        <ConfirmDialog
          title={t('abroad.removeTitle', { name: source.name })}
          text={t('abroad.removeText', { name: source.name })}
          confirm={t('abroad.removeKey')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() =>
            remove.mutate(undefined, {
              onSuccess: () => {
                setRemoving(false)
                setResult(null)
                toast({ text: t('common.saved') })
              },
            })
          }
          onClose={() => setRemoving(false)}
        />
      )}
    </form>
  )
}

/** On a product: look for it in the USA. Its line stays when it is no idea any more. */
export function LookInUsaButton({ productId }: { productId: number }) {
  const { t } = useI18n()
  const toast = useToast()
  const usOn = useSettings().data?.markets.includes('US') ?? false
  const searches = useAbroadSearches('US', usOn).data
  const add = useAction(() => api.post<AbroadSearchDto>('/abroad/searches', { productId, kind: null, brand: null, words: null, conditions: null, maxUsd: null, source: null } satisfies AbroadSearchInputDto))
  if (!usOn || !searches?.marketOn) return null
  const line = searches.searches.find((x) => x.productId === productId && x.madeBy !== 'ideas')
  if (line)
    return (
      <Link to="/settings/abroad" className={`${linkClass} text-sm`}>
        {t('abroad.looking')}
      </Link>
    )
  return (
    <>
      <Button busy={add.isPending} onClick={() => add.mutate(undefined, { onSuccess: () => toast({ text: t('abroad.added') }) })}>
        {t('abroad.look')}
      </Button>
      <ActionError error={add.error} />
    </>
  )
}
