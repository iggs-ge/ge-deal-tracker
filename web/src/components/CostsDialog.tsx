import { useState } from 'react'
import { api } from '../api/client'
import { useAction, useCostProfiles } from '../api/hooks'
import type { CostItem, CostProfileDto, CostProfileInputDto, CostType } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { translate } from '../i18n/dictionary'
import { NumberField, RemoveButton, SelectField, TextField } from './forms'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, Button, Dialog, Loaded } from './ui'

export interface CostDraft extends Omit<CostItem, 'value'> {
  value: number | null
}

/** Names that are usual for a kind. Never an amount: only the customer knows those. */
const USUAL: Record<string, { name: Key; type: CostType }[]> = {
  cars: [
    { name: 'costs.suggest.transport', type: 'fixed' },
    { name: 'costs.suggest.repair', type: 'fixed' },
    { name: 'costs.suggest.registration', type: 'fixed' },
    { name: 'costs.suggest.customs', type: 'fixed' },
  ],
  real_estate: [
    { name: 'costs.suggest.notary', type: 'fixed' },
    { name: 'costs.suggest.agent', type: 'percentOfSell' },
    { name: 'costs.suggest.repair', type: 'perM2' },
    { name: 'costs.suggest.tax', type: 'percentOfSell' },
  ],
}
const USUAL_GOODS: (typeof USUAL)[string] = [
  { name: 'costs.suggest.delivery', type: 'fixed' },
  { name: 'costs.suggest.repair', type: 'fixed' },
]

export const costTypes = (category: string): CostType[] => (category === 'real_estate' ? ['fixed', 'percentOfBuy', 'percentOfSell', 'perM2'] : ['fixed', 'percentOfBuy', 'percentOfSell'])
export const costUnit = (type: CostType) => (type === 'fixed' ? '₾' : type === 'perM2' ? '₾/m²' : '%')

const FOR_ALL: Record<string, Key> = {
  cars: 'costs.all.cars',
  real_estate: 'costs.all.real_estate',
  electronics: 'costs.all.electronics',
  parts: 'costs.all.parts',
  general: 'costs.all.general',
}

/** Costs where they are needed: next to the answer they change. It always says what the change is for. */
export function CostsDialog({
  category,
  propertyType,
  areaM2,
  current,
  untilLeave = false,
  onlyThis,
  forAll,
  onClose,
}: {
  category: string
  propertyType: string | null
  areaM2: number | null
  /** Costs already entered for this item only. */
  current: CostItem[] | null
  /** Costs for this item only are not stored. */
  untilLeave?: boolean
  /** Uses the costs for this item. Resolves when the new plan is there. */
  onlyThis: (costs: CostItem[]) => Promise<unknown>
  /** The saved costs changed, so the ones for this item only are dropped. */
  forAll: () => Promise<unknown> | void
  onClose: () => void
}) {
  const { t } = useI18n()
  const profiles = useCostProfiles()
  return (
    <Dialog title={t('costs.enter')} onClose={onClose}>
      <Loaded query={profiles} rows={1}>
        {(items) => (
          <CostsForm
            category={category}
            propertyType={propertyType}
            areaM2={areaM2}
            profile={items.find((p) => p.category === category)}
            current={current}
            untilLeave={untilLeave}
            onlyThis={onlyThis}
            forAll={forAll}
            onClose={onClose}
          />
        )}
      </Loaded>
    </Dialog>
  )
}

function CostsForm({
  category,
  propertyType,
  areaM2,
  profile,
  current,
  untilLeave = false,
  onlyThis,
  forAll,
  onClose,
}: {
  category: string
  propertyType: string | null
  areaM2: number | null
  profile: CostProfileDto | undefined
  current: CostItem[] | null
  untilLeave?: boolean
  onlyThis: (costs: CostItem[]) => Promise<unknown>
  /** The saved costs changed, so the ones for this item only are dropped. */
  forAll: () => Promise<unknown> | void
  onClose: () => void
}) {
  const { t, f } = useI18n()
  const toast = useToast()
  const land = propertyType === 'land'
  const [scope, setScope] = useState<'this' | 'all'>('this')
  const [costs, setCosts] = useState<CostDraft[]>(() => {
    const known = current ?? profile?.costs ?? []
    // Saved in one language, it is still the same cost in the other.
    const isKnown = (name: Key) => known.some((k) => (['en', 'ka'] as const).some((lang) => translate(lang, name).toLowerCase() === k.name.toLowerCase()))
    const usual = (USUAL[category] ?? USUAL_GOODS).filter((x) => !(land && x.type === 'perM2') && !isKnown(x.name))
    return [...known, ...usual.map((x): CostDraft => ({ name: t(x.name), type: x.type, value: null, sellSourceCode: null }))]
  })
  const save = useAction(async ({ all, items }: { all: boolean; items: CostItem[] }) => {
    if (!all) return onlyThis(items)
    await api.put(`/cost-profiles/${category}`, { costs: items, negotiationPct: profile!.negotiationPct, minProfitGel: profile!.minProfitGel } satisfies CostProfileInputDto)
    return forAll()
  })
  const change = (index: number, part: Partial<CostDraft>) => setCosts(costs.map((c, i) => (i === index ? { ...c, ...part } : c)))

  return (
    <form
      className="space-y-5"
      onSubmit={(e) => {
        e.preventDefault()
        // A line without an amount is only a suggestion.
        const items = costs.filter((c): c is CostItem => c.value !== null && c.name.trim() !== '').map((c) => ({ ...c, name: c.name.trim() }))
        save.mutate(
          { all: scope === 'all', items },
          {
            onSuccess: () => {
              toast({ text: t(scope === 'all' ? 'costs.saved' : 'costs.used') })
              onClose()
            },
          },
        )
      }}
    >
      <p className="text-sm text-muted">{t('costs.dialogHint')}</p>
      <fieldset className="space-y-3">
        <legend className="sr-only">{t('costs.list')}</legend>
        {costs.map((cost, i) => (
          // Rows have no identity of their own and are only edited in place.
          // eslint-disable-next-line react/no-array-index-key
          <div key={i} className="grid grid-cols-[minmax(0,1fr)_2.5rem] gap-2 rounded-xl bg-well p-2 sm:grid-cols-[minmax(0,1fr)_7rem_11rem_2.5rem]">
            <TextField hideLabel label={t('costs.name')} placeholder={t('costs.name')} value={cost.name} onChange={(name) => change(i, { name })} required={cost.value !== null} />
            <div className="col-start-1 sm:col-start-2">
              <NumberField
                hideLabel
                label={`${cost.name || t('costs.name')}: ${t('costs.amount')}`}
                placeholder={t('costs.amount')}
                value={cost.value}
                onChange={(value) => change(i, { value })}
                min={0}
                max={cost.type === 'fixed' || cost.type === 'perM2' ? undefined : 100}
                unit={costUnit(cost.type)}
              />
            </div>
            <div className="col-start-1 sm:col-start-3">
              <SelectField
                hideLabel
                label={`${cost.name || t('costs.name')}: ${t('costs.type')}`}
                value={cost.type}
                onChange={(type) => change(i, { type })}
                options={costTypes(category).map((value) => ({ value, label: t(`costs.type.${value}`) }))}
              />
            </div>
            <div className="col-start-2 row-start-1 sm:col-start-4">
              <RemoveButton label={t('costs.remove', { name: cost.name })} onClick={() => setCosts(costs.filter((_, n) => n !== i))} />
            </div>
            {cost.type === 'perM2' && cost.value !== null && areaM2 !== null && (
              <p className="col-span-full text-sm text-muted">{t('costs.perM2Total', { perM2: f.num(cost.value), total: f.gel(cost.value * areaM2), area: f.area(areaM2) })}</p>
            )}
            {land && cost.type === 'perM2' && <p className="col-span-full text-sm text-warn">{t('costs.notForLand')}</p>}
          </div>
        ))}
        <Button onClick={() => setCosts([...costs, { name: '', type: 'fixed', value: null, sellSourceCode: null }])}>
          <Icon name="plus" className="size-4" />
          {t('costs.add')}
        </Button>
      </fieldset>

      <fieldset className="space-y-1">
        <legend className="mb-1 text-sm font-medium">{t('costs.scope')}</legend>
        {(['this', 'all'] as const).map((value) => (
          <label key={value} className="flex items-start gap-2.5 py-1">
            <input type="radio" name="costs-scope" value={value} checked={scope === value} onChange={() => setScope(value)} className="mt-0.5 size-4.5 shrink-0 accent-accent" />
            {t(value === 'this' ? 'costs.onlyThis' : (FOR_ALL[category] ?? 'costs.all.general'))}
          </label>
        ))}
        {scope === 'this' && untilLeave && <p className="text-sm text-muted">{t('costs.untilLeave')}</p>}
        {scope === 'all' && profile && <p className="text-sm text-muted">{t('costs.allHint', { pct: f.pct(profile.negotiationPct) })}</p>}
      </fieldset>

      <div className="flex flex-wrap items-center justify-end gap-3">
        <ActionError error={save.error} />
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <Button kind="primary" type="submit" busy={save.isPending}>
          {t('costs.use')}
        </Button>
      </div>
    </form>
  )
}
