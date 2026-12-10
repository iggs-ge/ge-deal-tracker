import { useState } from 'react'
import { api } from '../api/client'
import { useAction, useImportRules, useSettings } from '../api/hooks'
import type { AppSettings, ImportRulesDto, ImportSettings, ParcelSize, TaxesFor } from '../api/types'
import { Segmented, SelectField } from '../components/forms'
import { boxText, ImportCostForm } from '../components/Landed'
import { KindPicker } from '../components/ShopKinds'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, Card, ExternalLink, Loaded, Page, RowList, Section, Tag } from '../components/ui'
import { useI18n } from '../i18n'

const OTHER = 'other'
const AS_FORWARDER = ''
const NO_BOX = ''
const TAXES_FOR: TaxesFor[] = ['both', 'resell', 'own']

/** Import costs (docs/PLAN_0.11.md, section 5.1): the forwarder, the US side, weights per kind; "Cost of a US price"; and "How we count". All from lists. */
export function ImportPage() {
  const { t } = useI18n()
  const rules = useImportRules()
  const settings = useSettings().data
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('import.title')} lead={t('import.lead')}>
        <Loaded query={rules}>
          {(data) =>
            settings ? (
              <div className="space-y-10">
                <Section title={t('import.cost.title')} hint={t('import.cost.lead')}>
                  <Card>
                    <ImportCostForm />
                  </Card>
                </Section>
                <Choices settings={settings} rules={data} />
                <Weights settings={settings} rules={data} />
                <HowWeCount rules={data} />
              </div>
            ) : null
          }
        </Loaded>
      </Page>
    </>
  )
}

function useSaveImport(settings: AppSettings) {
  const { t } = useI18n()
  const toast = useToast()
  const save = useAction((input: AppSettings) => api.put<AppSettings>('/settings', input))
  const change = (part: Partial<ImportSettings>) => save.mutate({ ...settings, import: { ...settings.import, ...part } }, { onSuccess: () => toast({ text: t('common.saved') }) })
  return { save, change }
}

function Choices({ settings, rules }: { settings: AppSettings; rules: ImportRulesDto }) {
  const { t, f } = useI18n()
  const { save, change } = useSaveImport(settings)
  const mine = settings.import
  const forwarder = rules.forwarders.find((x) => x.code === mine.forwarder) ?? rules.forwarders[0]
  return (
    <Section title={t('import.choices')} hint={t('import.choicesHint')}>
      <Card>
        <div className="grid gap-4 sm:grid-cols-2">
          <SelectField
            label={t('import.forwarder')}
            hint={forwarder.usdPerKg !== null ? t('import.forwarderHint', { usd: f.num(forwarder.usdPerKg, 2), day: forwarder.asOf ? f.day(forwarder.asOf) : '' }) : undefined}
            value={mine.forwarder}
            onChange={(code) => change({ forwarder: code, otherUsdPerKg: code === OTHER ? (mine.otherUsdPerKg ?? 9) : null })}
            options={rules.forwarders.map((x) => ({ value: x.code, label: x.code === OTHER ? t('import.forwarder.other') : x.name }))}
          />
          {mine.forwarder === OTHER && (
            <SelectField
              label={t('import.perKg')}
              value={String(mine.otherUsdPerKg ?? 9)}
              onChange={(value) => change({ otherUsdPerKg: Number(value) })}
              options={rules.perKg.map((x) => ({ value: String(x), label: `${x.toFixed(2)} USD` }))}
            />
          )}
          <SelectField
            label={t('import.state')}
            value={mine.usState ?? AS_FORWARDER}
            onChange={(value) => change({ usState: value === AS_FORWARDER ? null : value, salesTaxPct: value === OTHER ? mine.salesTaxPct : 0 })}
            options={[
              { value: AS_FORWARDER, label: t('import.state.forwarder', { state: forwarder.state }) },
              { value: 'DE', label: t('import.state.de') },
              { value: 'OR', label: t('import.state.or') },
              { value: OTHER, label: t('import.state.other') },
            ]}
          />
          {mine.usState === OTHER && (
            <SelectField
              label={t('import.salesTax')}
              value={String(mine.salesTaxPct)}
              onChange={(value) => change({ salesTaxPct: Number(value) })}
              options={rules.salesTaxPct.map((x) => ({ value: String(x), label: f.pct(x, 2) }))}
            />
          )}
          <SelectField
            label={t('import.shipping')}
            hint={t('import.shippingHint')}
            value={String(mine.usShippingUsd)}
            onChange={(value) => change({ usShippingUsd: Number(value) })}
            options={rules.shippingUsd.map((x) => ({ value: String(x), label: x === 0 ? t('import.cost.free') : `${f.num(x, 2)} USD` }))}
          />
          <SelectField
            label={t('import.insurance')}
            value={String(mine.insurancePct)}
            onChange={(value) => change({ insurancePct: Number(value) })}
            options={rules.insurancePct.map((x) => ({ value: String(x), label: x === 0 ? t('import.insurance.none') : t('import.insurance.pct', { pct: f.num(x) }) }))}
          />
        </div>
        <div className="mt-4 space-y-1">
          <p className="text-sm font-medium">{t('import.taxesFor')}</p>
          <Segmented label={t('import.taxesFor')} value={mine.taxesFor} onChange={(value) => change({ taxesFor: value })} options={TAXES_FOR.map((x) => ({ value: x, label: t(`import.taxesFor.${x}`) }))} />
          <p className="text-sm text-muted">{t('import.taxesForHint')}</p>
        </div>
        <ActionError error={save.error} />
      </Card>
    </Section>
  )
}

/** Our guess of each kind's parcel, and the owner's own weight and box instead. */
function Weights({ settings, rules }: { settings: AppSettings; rules: ImportRulesDto }) {
  const { t, f } = useI18n()
  const { save, change } = useSaveImport(settings)
  const [kind, setKind] = useState<string | null>(null)
  const set = (code: string, size: ParcelSize | null) => {
    const weights = { ...settings.import.weights }
    if (size) weights[code] = size
    else delete weights[code]
    change({ weights })
  }
  const kgOptions = rules.kgList.map((x) => ({ value: String(x), label: `${f.num(x, 2)} kg` }))
  const boxOptions = [{ value: NO_BOX, label: t('import.noBox') }, ...rules.boxes.map((x) => ({ value: x.join('x'), label: boxText(x) }))]
  return (
    <Section title={t('import.weights')} hint={t('import.weightsHint')}>
      <RowList>
        {rules.weights.map((w) => {
          const size = w.yours ?? w.default
          return (
            <li key={w.kind} className="grid gap-3 px-4 py-3.5 sm:grid-cols-[1fr_10rem_12rem_auto] sm:items-end sm:px-5">
              <div className="min-w-0">
                <p className="font-medium">{w.name}</p>
                <p className="text-sm text-muted">
                  {w.yours ? t('import.weight.yours') : <Tag tone="warn">{t('import.weight.guess')}</Tag>}
                  {w.default && ` ${t('import.weight.ourGuess', { kg: f.num(w.default.kg, 2), box: w.default.boxCm ? boxText(w.default.boxCm) : t('import.noBox') })}`}
                  {w.note && ` ${w.note}`}
                </p>
              </div>
              <SelectField
                label={t('import.weight.kg', { kind: w.name })}
                value={size ? String(size.kg) : ''}
                onChange={(value) => set(w.kind, { kg: Number(value), boxCm: size?.boxCm ?? null })}
                options={size ? kgOptions : [{ value: '', label: t('import.cost.weightChoose') }, ...kgOptions]}
              />
              <SelectField
                label={t('import.weight.box', { kind: w.name })}
                value={size?.boxCm ? size.boxCm.join('x') : NO_BOX}
                onChange={(value) => size && set(w.kind, { kg: size.kg, boxCm: value === NO_BOX ? null : value.split('x').map(Number) })}
                options={boxOptions}
              />
              {w.yours ? (
                <Button kind="plain" onClick={() => set(w.kind, null)}>
                  {t(w.default ? 'import.weight.back' : 'import.weight.remove')}
                </Button>
              ) : (
                <span />
              )}
            </li>
          )
        })}
      </RowList>
      <div className="mt-4 flex flex-wrap items-end gap-3">
        <div className="w-full max-w-sm">
          <KindPicker label={t('import.weight.add')} value={kind} onChange={setKind} />
        </div>
        <Button
          disabled={kind === null || rules.weights.some((w) => w.kind === kind)}
          onClick={() => {
            if (kind) set(kind, { kg: 1, boxCm: null })
            setKind(null)
          }}
        >
          {t('import.weight.addButton')}
        </Button>
      </div>
      <ActionError error={save.error} />
    </Section>
  )
}

/** Every rule with its source and the day it was read; the forwarders as their own pages say; what is not counted. */
function HowWeCount({ rules }: { rules: ImportRulesDto }) {
  const { t, f } = useI18n()
  return (
    <div id="rules" className="scroll-mt-20 space-y-10">
      <Section title={t('import.rules')} hint={t('import.rulesHint', { day: f.day(rules.read) })}>
        <RowList>
          {rules.rules.map((r) => (
            <li key={r.code} className="space-y-1 px-4 py-3.5 sm:px-5">
              <p className="flex flex-wrap items-center gap-2 font-medium">
                {r.topic}
                <Tag tone={r.official ? 'good' : 'warn'}>{t(r.official ? 'import.official' : 'import.notOfficial')}</Tag>
              </p>
              <p>{r.says}</p>
              <p className="text-sm text-muted">
                {r.url ? <ExternalLink href={r.url}>{r.source}</ExternalLink> : r.source} · {t('import.checked', { day: f.day(r.checked) })}
              </p>
            </li>
          ))}
        </RowList>
      </Section>
      <Section title={t('import.forwarders')} hint={t('import.forwardersHint')}>
        <RowList>
          {rules.forwarders
            .filter((x) => x.code !== OTHER)
            .map((x) => (
              <li key={x.code} className="space-y-1 px-4 py-3.5 sm:px-5">
                <p className="font-medium">
                  {x.name} {x.usdPerKg !== null && <span className="text-muted">· {f.num(x.usdPerKg, 2)} USD/kg</span>}
                </p>
                <p className="text-sm">{t('import.forwarder.state', { state: x.state })}</p>
                <p className="text-sm">{x.weighs}</p>
                <p className="text-sm">
                  {x.fees} · {t('import.forwarder.days', { days: x.days })}
                </p>
                <p className="text-sm text-muted">
                  {x.url ? <ExternalLink href={x.url}>{x.source}</ExternalLink> : x.source}
                  {x.asOf && ` · ${t('import.checked', { day: f.day(x.asOf) })}`}
                </p>
              </li>
            ))}
        </RowList>
      </Section>
      <Section title={t('import.duties')} hint={t('import.dutiesHint', { pct: f.num(rules.uncheckedDutyPct) })}>
        <RowList>
          {rules.duties.map((d) => (
            <li key={d.kind} className="flex flex-wrap justify-between gap-x-6 px-4 py-2.5 sm:px-5">
              <span>{d.name}</span>
              <span className="text-muted">
                HS {d.hs} · {f.pct(d.dutyPct, 0)}
              </span>
            </li>
          ))}
        </RowList>
      </Section>
      <Section title={t('import.notCounted')}>
        <ul className="list-disc space-y-1 pl-5">
          {rules.notCounted.map((x) => (
            <li key={x}>{x}</li>
          ))}
          <li>{t('import.holidays', { years: rules.holidayYears.join(', ') })}</li>
        </ul>
      </Section>
    </div>
  )
}
