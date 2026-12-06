import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useAlerts, useFocusTargets, useRules, useSaveShopSettings, useShopSettings, useStatus } from '../api/hooks'
import type { AlertDto, AlertStatus, BriefWhen, RuleCondition, RuleDto, RuleInputDto, RuleSignal } from '../api/types'
import { useDomain } from '../components/domain'
import { NumberField, RemoveButton, Segmented, SelectField, Switch, TextField } from '../components/forms'
import { Icon } from '../components/icons'
import { ShopMessage } from '../components/shops'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, ButtonLink, Card, ConfirmDialog, Dialog, EmptyState, linkClass, Loaded, Page, RowList, Section, Tag, type Tone } from '../components/ui'
import { useI18n } from '../i18n'
import { describeReason, describeRule, newCondition, SIGNALS } from '../lib/rules'

/** How the app tells the customer about finds, and the rules behind it. */
export function AlertsPage() {
  const { t } = useI18n()
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('nav.alerts')} lead={t('alerts.lead')}>
        <Telegram />
        <BriefWhenChoice />
        <Alerts />
        <Rules />
      </Page>
    </>
  )
}

function Rules() {
  const { t } = useI18n()
  const rules = useRules()
  const [editing, setEditing] = useState<RuleDto | 'new' | null>(null)
  const add = <Button onClick={() => setEditing('new')}>{t('rules.new')}</Button>
  return (
    <Section title={t('rules.title')} hint={t('rules.lead')} actions={add}>
      <Loaded query={rules} rows={1}>
        {(items) =>
          items.length === 0 ? (
            <EmptyState title={t('rules.emptyTitle')}>{t('rules.emptyText')}</EmptyState>
          ) : (
            <RowList>
              {items.map((rule) => (
                <li key={rule.id}>
                  <RuleRow rule={rule} onEdit={() => setEditing(rule)} />
                </li>
              ))}
            </RowList>
          )
        }
      </Loaded>
      {editing && <RuleDialog rule={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </Section>
  )
}

function RuleRow({ rule, onEdit }: { rule: RuleDto; onEdit: () => void }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const targets = useFocusTargets().data
  const [confirming, setConfirming] = useState(false)
  const { match, conditions, channel } = rule
  const name = rule.isDefault ? t('rules.default') : rule.name
  const setEnabled = useAction((enabled: boolean) => api.put(`/rules/${rule.id}`, { name: rule.name, match, conditions, channel, enabled } satisfies RuleInputDto))
  const remove = useAction(() => api.delete(`/rules/${rule.id}`))

  return (
    <div className="flex items-start justify-between gap-5 px-5 py-4">
      <div className="min-w-0 space-y-1">
        <h3 className="font-semibold break-words">{name}</h3>
        <p className="text-sm">{describeRule(rule, t, f)}</p>
        <p className="text-sm text-muted">
          {rule.focusTargetIds.length === 0 ? (
            <>
              {t('rules.unused')}{' '}
              <Link to="/settings/watch" className={linkClass}>
                {t('rules.attach')}
              </Link>
            </>
          ) : (
            t('rules.usedBy', { names: rule.focusTargetIds.map((id) => targets?.find((x) => x.id === id)?.name ?? `#${id}`).join(', ') })
          )}
        </p>
        <p className="text-sm text-muted">
          {t(`rules.channel.${channel}`)}. {t('rules.dealCount', { n: rule.dealCount, count: f.num(rule.dealCount) })}
        </p>
        <div className="-ml-2 flex flex-wrap">
          <Button kind="plain" onClick={onEdit}>
            {t('common.edit')}
          </Button>
          {/* "Watch this" needs the default rule. It can be switched off. */}
          {!rule.isDefault && (
            <Button kind="danger" onClick={() => setConfirming(true)}>
              {t('common.delete')}
            </Button>
          )}
        </div>
        <ActionError error={setEnabled.error} />
      </div>
      <Switch checked={rule.enabled} disabled={setEnabled.isPending} onChange={(enabled) => setEnabled.mutate(enabled)} label={t('rules.enabledLabel', { name })} />
      {confirming && (
        <ConfirmDialog
          title={t('rules.deleteTitle', { name })}
          text={t('rules.deleteText', { n: rule.dealCount, count: f.num(rule.dealCount) })}
          confirm={t('common.delete')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => toast({ text: t('rules.deleted') }) })}
          onClose={() => setConfirming(false)}
        />
      )}
    </div>
  )
}

function RuleDialog({ rule, onClose }: { rule: RuleDto | null; onClose: () => void }) {
  const { t } = useI18n()
  const toast = useToast()
  const [draft, setDraft] = useState<RuleInputDto>(() =>
    rule
      ? { name: rule.name, match: rule.match, conditions: rule.conditions, channel: rule.channel, enabled: rule.enabled }
      : { name: '', match: 'all', conditions: [newCondition('belowMarketPct')], channel: 'telegram', enabled: true },
  )
  const save = useAction((input: RuleInputDto) => (rule ? api.put(`/rules/${rule.id}`, input) : api.post('/rules', input)))
  const change = (part: Partial<RuleInputDto>) => setDraft((current) => ({ ...current, ...part }))
  const setCondition = (index: number, next: RuleCondition) => change({ conditions: draft.conditions.map((c, i) => (i === index ? next : c)) })

  return (
    <Dialog title={rule ? t('rules.edit') : t('rules.new')} onClose={onClose}>
      <form
        className="space-y-6"
        onSubmit={(e) => {
          e.preventDefault()
          save.mutate(
            { ...draft, name: draft.name.trim() },
            {
              onSuccess: () => {
                toast({ text: t('common.saved') })
                onClose()
              },
            },
          )
        }}
      >
        <TextField label={t('rules.name')} value={draft.name} onChange={(name) => change({ name })} required placeholder={t('rules.namePlaceholder')} />

        <fieldset className="space-y-4">
          <legend className="mb-2 text-sm font-medium">{t('rules.conditions')}</legend>
          {draft.conditions.length > 1 && (
            <Segmented
              label={t('rules.match')}
              value={draft.match}
              onChange={(match) => change({ match })}
              options={[
                { value: 'all', label: t('rules.match.all') },
                { value: 'any', label: t('rules.match.any') },
              ]}
            />
          )}
          {draft.conditions.map((condition, i) => (
            // Rows have no identity of their own; the signal resets the number inputs.
            // eslint-disable-next-line react/no-array-index-key
            <div key={`${i}-${condition.signal}`} className="flex items-start gap-2 rounded-xl bg-well p-3">
              <ConditionFields condition={condition} onChange={(next) => setCondition(i, next)} />
              {draft.conditions.length > 1 && (
                <RemoveButton label={t('rules.removeCondition', { n: i + 1 })} onClick={() => change({ conditions: draft.conditions.filter((_, n) => n !== i) })} />
              )}
            </div>
          ))}
          <Button onClick={() => change({ conditions: [...draft.conditions, newCondition('priceDropCount')] })}>
            <Icon name="plus" className="size-4" />
            {t('rules.addCondition')}
          </Button>
        </fieldset>

        <SelectField
          label={t('rules.channel')}
          hint={t('rules.channelHint')}
          value={draft.channel}
          onChange={(channel) => change({ channel })}
          options={[
            { value: 'telegram', label: t('rules.channel.telegram') },
            { value: 'app', label: t('rules.channel.app') },
          ]}
        />

        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button kind="primary" type="submit" busy={save.isPending}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

function ConditionFields({ condition, onChange }: { condition: RuleCondition; onChange: (next: RuleCondition) => void }) {
  const { t } = useI18n()
  const inputs = SIGNALS[condition.signal]
  return (
    <div className="grid min-w-0 flex-1 grid-cols-1 gap-3 sm:grid-cols-2">
      <div className="sm:col-span-2">
        <SelectField
          hideLabel
          label={t('rules.signal')}
          value={condition.signal}
          onChange={(signal) => onChange(newCondition(signal))}
          options={(Object.keys(SIGNALS) as RuleSignal[]).map((value) => ({ value, label: t(`signal.${value}`) }))}
        />
      </div>
      {inputs.value && (
        <NumberField
          label={t(condition.signal === 'maxDaysOnMarket' || condition.signal === 'firstSeenWithinHours' ? 'rules.atMost' : 'rules.atLeast')}
          value={condition.value ?? null}
          onChange={(value) => onChange({ ...condition, value })}
          min={inputs.value.min}
          max={inputs.value.max}
          integer={inputs.value.unit === 'count'}
          unit={t(`unit.${inputs.value.unit}`)}
          required
        />
      )}
      {inputs.days && (
        <NumberField label={t('rules.within')} value={condition.days ?? null} onChange={(days) => onChange({ ...condition, days })} min={1} max={365} integer unit={t('unit.days')} required />
      )}
      {inputs.seller && (
        <SelectField
          label={t('listings.seller')}
          hint={t('rules.sellerHint')}
          value={condition.seller ?? 'private'}
          onChange={(seller) => onChange({ ...condition, seller })}
          options={[
            { value: 'private', label: t('seller.private') },
            { value: 'dealer', label: t('seller.dealer') },
          ]}
        />
      )}
    </div>
  )
}

function Telegram() {
  const { t } = useI18n()
  const status = useStatus()
  const connected = status.data?.telegramConnected
  return (
    <Section title={t('telegram.title')}>
      <Loaded query={status} rows={1}>
        {() => (
          <Card className="space-y-4 p-5 sm:p-6">
            <Tag tone={connected ? 'good' : 'neutral'}>{t(connected ? 'telegram.connected' : 'telegram.notConnected')}</Tag>
            <p className="max-w-[65ch] text-muted">{t(connected ? 'telegram.connectedText' : 'telegram.notConnectedText')}</p>
            {!connected && (
              <details>
                <summary className={`w-fit ${linkClass}`}>{t('telegram.how')}</summary>
                <ol className="mt-3 max-w-[70ch] list-decimal space-y-2 pl-5 text-sm">
                  <li>{t('telegram.step1')}</li>
                  <li>{t('telegram.step2')}</li>
                  <li>{t('telegram.step3')}</li>
                  <li>
                    {t('telegram.step4')}
                    <pre className="mt-2 overflow-x-auto rounded-lg bg-well p-3 text-xs">{'"Telegram": {\n  "BotToken": "…",\n  "ChatId": "…"\n}'}</pre>
                  </li>
                  <li>{t('telegram.step5')}</li>
                </ol>
              </details>
            )}
          </Card>
        )}
      </Loaded>
    </Section>
  )
}

const alertTone: Record<AlertStatus, Tone> = { sent: 'good', notSent: 'neutral', failed: 'bad' }

function Alerts() {
  const { t } = useI18n()
  const alerts = useAlerts()
  return (
    <Section title={t('alerts.title')} hint={t('alerts.hint')}>
      <Loaded query={alerts} rows={1}>
        {(items) =>
          items.length === 0 ? (
            <EmptyState title={t('alerts.empty')} action={<ButtonLink to="/new">{t('new.title')}</ButtonLink>}>
              {t('alerts.emptyText')}
            </EmptyState>
          ) : (
            <RowList>
              {items.map((alert) => (
                <AlertRow key={alert.id} alert={alert} />
              ))}
            </RowList>
          )
        }
      </Loaded>
    </Section>
  )
}

const CODES = ['refused', 'rateLimited', 'forbidden', 'failed', 'empty'] as const
const isCode = (code: string | null): code is (typeof CODES)[number] => CODES.some((x) => x === code)

/** `text` is the Telegram message. Here the sentence is written from the facts. */
function AlertRow({ alert }: { alert: AlertDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const site = alert.sourceCode ? domain.sourceName(alert.sourceCode) : ''
  const detail =
    alert.statusDetail === 'telegram_not_connected' ? t('alerts.notConnected') : alert.statusDetail === 'limit_reached' ? t('alerts.limit') : alert.statusDetail
  // The message begins with the answer and its doubt. Like the price of that day they stand nowhere else.
  const lines = alert.text.split('\n')
  const answer = /^(Good deal|Cheap, check it first)/.test(lines[0]) ? lines[0] : ''
  const signals = new Set(alert.reasons.map((r) => r.signal))
  const reasons = alert.reasons.filter(
    (r) => !(r.signal === 'goodDeal' && (signals.has('belowMarketPct') || signals.has('belowM2MedianPct'))) && !(r.signal === 'belowM2MedianPct' && signals.has('belowMarketPct')),
  )
  return (
    <li className="grid gap-x-6 gap-y-2 px-5 py-4 sm:grid-cols-[minmax(0,1fr)_14rem]">
      <div className="min-w-0 space-y-1">
        {alert.kind === 'shopPrice' ? <ShopMessage alert={alert} /> : <h3 className="font-medium break-words">
          {alert.listingId === null ? (
            alert.kind === 'health' && !alert.sourceCode ? t('alerts.backup') : isCode(alert.code) ? t(`alerts.code.${alert.code}`, { site }) : t('alerts.code.other', { site })
          ) : (
            <Link to={`/listings/${alert.listingId}`} className="hover:text-link">
              {alert.listingName ?? t('alerts.openListing')}
            </Link>
          )}
        </h3>}
        {answer && <p className="text-sm">{[answer, lines.find((x) => x.startsWith('Price: '))].filter(Boolean).join('. ')}</p>}
        {reasons.length > 0 && <p className="text-sm">{reasons.map((r) => describeReason(r, t, f)).join('. ')}</p>}
        <p className="text-sm text-muted">{f.relative(alert.createdAt)}</p>
      </div>
      <div className="text-sm">
        <Tag tone={alertTone[alert.status]}>{t(`alerts.status.${alert.status}`)}</Tag>
        {detail && <p className="text-muted">{detail}</p>}
      </div>
    </li>
  )
}

/** The money brief as a message (docs/PLAN_0.9.md, section 8.1). The page and the block on Home work whatever is chosen here. */
function BriefWhenChoice() {
  const { t } = useI18n()
  const settings = useShopSettings().data
  const save = useSaveShopSettings()
  if (!settings) return null
  return (
    <Section title={t('brief.when')} hint={t('brief.whenHint')} actions={<Link to="/brief" className={`text-sm ${linkClass}`}>{t('brief.open')}</Link>}>
      <Segmented<BriefWhen>
        label={t('brief.when')}
        value={settings.brief ?? 'day'}
        onChange={(brief) => save.mutate(() => ({ brief }))}
        options={(['off', 'day', 'week'] as const).map((value) => ({ value, label: t(`brief.when.${value}`) }))}
      />
      <ActionError error={save.error} />
    </Section>
  )
}
