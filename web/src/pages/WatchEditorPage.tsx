import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { api, ApiError } from '../api/client'
import { useAction, useCatalog, useFocusTarget, useRules, useSources } from '../api/hooks'
import type { CategoryDto, FocusTargetDto, FocusTargetInputDto, RuleDto } from '../api/types'
import { useDomain } from '../components/domain'
import { FilterField, hasReversed } from '../components/FilterField'
import { Checkbox, SelectField, Switch, TextField } from '../components/forms'
import { LeaveGuard } from '../components/LeaveGuard'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, ButtonLink, Card, EmptyState, Loaded, Page } from '../components/ui'
import { REFRESH_CHOICES, TelegramSwitch } from '../components/WatchDialog'
import { useI18n } from '../i18n'
import { setFilter } from '../lib/filters'
import { fieldsFor } from '../lib/products'
import { describeRule } from '../lib/rules'

/** Details of a watched product. A new one starts with "Watch this" on its page. */
export function WatchEditorPage() {
  const { t } = useI18n()
  const { id = '' } = useParams()
  const catalog = useCatalog()
  const target = useFocusTarget(id)
  return (
    <>
      <BackLink to="/settings/watch">{t('nav.watch')}</BackLink>
      <Loaded query={target}>
        {(data) => (
          <Loaded query={catalog}>
            {({ categories }) => {
              const category = categories.find((c) => c.code === data.category)
              return category ? <Editor key={data.id} category={category} target={data} /> : <EmptyState title={t('tree.unknown')} />
            }}
          </Loaded>
        )}
      </Loaded>
    </>
  )
}

function Editor({ category, target }: { category: CategoryDto; target: FocusTargetDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const navigate = useNavigate()
  const toast = useToast()
  const [first] = useState<FocusTargetInputDto>(() => ({
    name: target.name,
    category: target.category,
    categoryCode: target.categoryCode,
    sourceCodes: target.sourceCodes,
    filters: target.filters,
    refreshMinutes: target.refreshMinutes,
    ruleIds: target.ruleIds,
    alertsEnabled: target.alertsEnabled,
    active: target.active,
  }))
  const [draft, setDraft] = useState(first)
  const save = useAction((input: FocusTargetInputDto) => api.put<FocusTargetDto>(`/focus-targets/${target.id}`, input))
  const change = (part: Partial<FocusTargetInputDto>) => setDraft((current) => ({ ...current, ...part }))
  const reversed = hasReversed(draft.filters, category)
  const refreshChoices = REFRESH_CHOICES.includes(draft.refreshMinutes) ? REFRESH_CHOICES : [draft.refreshMinutes, ...REFRESH_CHOICES]
  const blocked = draft.sourceCodes.length === 0 || reversed
  const siteCodes = domain.node(target.categoryCode)?.sites.map((s) => s.sourceCode) ?? category.sourceCodes

  return (
    <Page title={target.name} lead={target.categoryCode ? domain.nodeLabel(target.categoryCode) : domain.categoryLabel(target.category)}>
      <LeaveGuard changed={!save.isSuccess && JSON.stringify(draft) !== JSON.stringify(first)} />
      <form
        className="space-y-6"
        onSubmit={(e) => {
          e.preventDefault()
          if (blocked) return
          save.mutate(
            { ...draft, name: draft.name.trim() },
            {
              onSuccess: () => {
                toast({ text: t('common.saved') })
                void navigate('/settings/watch')
              },
            },
          )
        }}
      >
        <Card className="space-y-6 p-5 sm:p-7">
          <div className="max-w-lg">
            <TextField label={t('watch.name')} value={draft.name} onChange={(name) => change({ name })} required error={fieldError(save.error, 'name', t('error.invalid'))} />
          </div>
          <SitePicker codes={siteCodes} chosen={draft.sourceCodes} onChange={(sourceCodes) => change({ sourceCodes })} />
        </Card>

        <Card className="space-y-5 p-5 sm:p-7">
          <h2 className="text-lg font-semibold">{t('editor.what')}</h2>
          <div className="grid gap-5 sm:grid-cols-2">
            {fieldsFor(target.categoryCode ?? '', category).map((field) => (
              <FilterField category={category.code}
                key={field.key}
                field={field}
                filters={draft.filters}
                sites={draft.sourceCodes}
                onChange={(value) => setDraft((d) => ({ ...d, filters: setFilter(d.filters, field.key, value, category) }))}
              />
            ))}
          </div>
        </Card>

        <Card className="space-y-6 p-5 sm:p-7">
          <h2 className="text-lg font-semibold">{t('editor.alerts')}</h2>
          <RulePicker chosen={draft.ruleIds} onChange={(ruleIds) => change({ ruleIds })} />
          <div className="max-w-64">
            <SelectField
              label={t('watch.often')}
              hint={t('editor.refreshHint')}
              value={String(draft.refreshMinutes)}
              onChange={(value) => change({ refreshMinutes: Number(value) })}
              options={refreshChoices.map((n) => ({ value: String(n), label: f.interval(n) }))}
            />
          </div>
          <div className="flex flex-col items-start gap-3">
            <TelegramSwitch checked={draft.alertsEnabled} onChange={(alertsEnabled) => change({ alertsEnabled })} />
            <Switch showLabel checked={draft.active} onChange={(active) => change({ active })} label={t('editor.active')} />
          </div>
        </Card>

        <div className="flex flex-wrap items-center gap-3">
          <Button kind="primary" type="submit" busy={save.isPending} disabled={blocked}>
            {t('common.save')}
          </Button>
          <ButtonLink to="/settings/watch">{t('common.cancel')}</ButtonLink>
          {draft.sourceCodes.length === 0 && <p className="text-sm text-bad">{t('editor.noSites')}</p>}
          {reversed && <p className="text-sm text-bad">{t('product.reversed')}</p>}
          <ActionError error={save.error} />
        </div>
      </form>
    </Page>
  )
}

/** The field is marked. The whole message stands next to the button. */
function fieldError(error: unknown, field: string, text: string) {
  if (!(error instanceof ApiError)) return undefined
  return Object.keys(error.problem?.errors ?? {}).some((key) => key.toLowerCase() === field) ? text : undefined
}

function SitePicker({ codes, chosen, onChange }: { codes: string[]; chosen: string[]; onChange: (codes: string[]) => void }) {
  const { t } = useI18n()
  const domain = useDomain()
  const sources = useSources().data
  return (
    <fieldset>
      <legend className="mb-1 text-sm font-medium">{t('editor.sites')}</legend>
      {codes.map((code) => {
        const source = sources?.find((s) => s.code === code)
        return (
          <Checkbox key={code} checked={chosen.includes(code)} onChange={(on) => onChange(codes.filter((c) => (c === code ? on : chosen.includes(c))))}>
            {domain.sourceName(code)}
            {source && (source.health === 'blocked' || source.health === 'off') && <span className="ml-2 text-sm text-warn">{t(`health.${source.health}`)}</span>}
          </Checkbox>
        )
      })}
    </fieldset>
  )
}

function RulePicker({ chosen, onChange }: { chosen: number[]; onChange: (ids: number[]) => void }) {
  const { t, f } = useI18n()
  const rules = useRules().data
  const toggle = (rule: RuleDto, on: boolean) => onChange(on ? [...chosen, rule.id] : chosen.filter((x) => x !== rule.id))
  return (
    <fieldset>
      <legend className="text-sm font-medium">{t('editor.rules')}</legend>
      <p className="mb-2 text-sm text-muted">{t('editor.rulesHint')}</p>
      {rules?.map((rule) => (
        <Checkbox key={rule.id} checked={chosen.includes(rule.id)} onChange={(on) => toggle(rule, on)}>
          {rule.isDefault ? t('rules.default') : rule.name}
          {!rule.enabled && <span className="ml-2 text-sm text-warn">{t('rules.off')}</span>}
          <span className="block text-sm text-muted">{describeRule(rule, t, f)}</span>
        </Checkbox>
      ))}
      <ButtonLink kind="plain" className="-ml-2" to="/settings/alerts">
        {t('editor.editRules')}
      </ButtonLink>
    </fieldset>
  )
}
