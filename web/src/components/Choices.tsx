import { useState, type ReactNode } from 'react'
import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { BudgetBoardDto, NicheChoices, NicheRisk } from '../api/types'
import { useI18n } from '../i18n'
import { Segmented, SelectField } from './forms'
import { KindsPicker } from './ShopKinds'
import { ActionError, Card } from './ui'

export const MONEY = [50, 100, 200, 500, 1000, 2000, 5000, 10_000, 20_000]
const DAYS = [14, 30, 60, 90, 180]
const RISKS: NicheRisk[] = ['careful', 'normal', 'open']
const PIECES = [1, 2, 3, 5]
const KIND_PCT = [25, 40, 60, 100]
const SHOP_PCT = [25, 50, 100]

/** A saved value that is not in the list stays choosable. */
const withValue = (list: number[], value: number) => (list.includes(value) ? list : [...list, value].toSorted((a, b) => a - b))
const number = (list: number[], value: number, label: (x: number) => string) => withValue(list, value).map((x) => ({ value: String(x), label: label(x) }))

/** Saves the choices of niches and of the budget: one set, remembered on the server, so the pages and the messages use the same. */
export const useSaveChoices = () => useAction((next: NicheChoices) => api.put('/resell/niches/choices', next), 'niche-choices')

/**
 * What the customer wants, all from lists. The niches and "Spend my budget" share it. `budget`: the page of the budget, with its limits, and without
 * "New or used", because only new goods are ideas.
 */
export function ChoicesCard({ choices: saved, budget }: { choices: NicheChoices; budget?: { boards: BudgetBoardDto[]; usa?: boolean } }) {
  const { t, f } = useI18n()
  const save = useSaveChoices()
  // What he picked, at once: a second change before the answer of the first builds on it, not on the older answer of the server.
  const [picked, setPicked] = useState(saved)
  const [from, setFrom] = useState(saved)
  if (!save.isPending && (from !== saved || (save.isError && picked !== saved))) {
    setFrom(saved)
    setPicked(saved)
  }
  const change = (part: Partial<NicheChoices>) => {
    const next = { ...picked, ...part }
    setPicked(next)
    save.mutate(next)
  }
  const choices = picked
  return (
    <Card className="space-y-4 p-5 sm:p-6">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <SelectField label={t(budget ? 'budget.money' : 'niche.money')} value={String(choices.money)} onChange={(x) => change({ money: Number(x) })} options={number(MONEY, choices.money, f.price)} />
        <SelectField
          label={t(budget ? 'budget.sellBy' : 'niche.days')}
          value={String(choices.days)}
          onChange={(x) => change({ days: Number(x) })}
          options={number(DAYS, choices.days, (x) => t(budget ? 'budget.inDays' : 'niche.within', { n: x }))}
        />
        <div className="sm:col-span-2">
          <KindsPicker label={t('niche.kinds')} values={choices.kinds} onChange={(kinds) => change({ kinds })} />
        </div>
      </div>
      {budget && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <SelectField label={t('budget.mostPieces')} value={String(choices.mostPieces)} onChange={(x) => change({ mostPieces: Number(x) })} options={number(PIECES, choices.mostPieces, (x) => t('budget.pieces', { n: x }))} />
          <SelectField label={t('budget.kindPct')} value={String(choices.mostKindPct)} onChange={(x) => change({ mostKindPct: Number(x) })} options={number(KIND_PCT, choices.mostKindPct, (x) => f.pct(x, 0))} />
          <SelectField label={t('budget.shopPct')} value={String(choices.mostShopPct)} onChange={(x) => change({ mostShopPct: Number(x) })} options={number(SHOP_PCT, choices.mostShopPct, (x) => f.pct(x, 0))} />
          <SelectField
            label={t('budget.sellAt')}
            value={choices.sellAt ?? ''}
            onChange={(x) => change({ sellAt: x === '' ? null : x })}
            options={[{ value: '', label: t('budget.notSaid') }, ...budget.boards.map((x) => ({ value: x.code, label: x.name }))]}
          />
        </div>
      )}
      <div className="flex flex-wrap items-start gap-x-8 gap-y-4">
        <Choice label={t('niche.risk')} hint={budget ? undefined : t(`niche.risk.${choices.risk}.hint`)}>
          <Segmented label={t('niche.risk')} value={choices.risk} onChange={(risk) => change({ risk })} options={RISKS.map((x) => ({ value: x, label: t(`niche.risk.${x}`) }))} />
        </Choice>
        {!budget && (
          <Choice label={t('niche.condition')}>
            <Segmented
              label={t('niche.condition')}
              value={choices.condition ?? 'both'}
              onChange={(x) => change({ condition: x === 'both' ? null : x })}
              options={[{ value: 'both', label: t('niche.both') }, { value: 'new', label: t('cond.new') }, { value: 'used', label: t('cond.used') }] as { value: 'both' | 'new' | 'used'; label: string }[]}
            />
          </Choice>
        )}
        <Choice label={t('niche.large')}>
          <Segmented label={t('niche.large')} value={choices.large ? 'yes' : 'no'} onChange={(x) => change({ large: x === 'yes' })} options={[{ value: 'no', label: t('common.no') }, { value: 'yes', label: t('common.yes') }]} />
        </Choice>
        {budget?.usa && (
          <Choice label={t('budget.usa')} hint={t('budget.usa.hint')}>
            <Segmented label={t('budget.usa')} value={choices.includeUsa ? 'yes' : 'no'} onChange={(x) => change({ includeUsa: x === 'yes' })} options={[{ value: 'no', label: t('common.no') }, { value: 'yes', label: t('common.yes') }]} />
          </Choice>
        )}
      </div>
      <ActionError error={save.error} />
    </Card>
  )
}

function Choice({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return (
    <div className="min-w-0 space-y-1.5">
      <p className="text-sm font-medium">{label}</p>
      {children}
      {hint && <p className="max-w-[40ch] text-sm text-muted">{hint}</p>}
    </div>
  )
}
