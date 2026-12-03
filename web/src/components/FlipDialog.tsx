import { useState } from 'react'
import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { ActualCost, CostItem, FlipDto, FlipInputDto, ListingSummaryDto } from '../api/types'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { useDomain } from './domain'
import { NumberField, RemoveButton, SelectField, Switch, TextField } from './forms'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, Button, Dialog } from './ui'

interface Draft extends Omit<FlipInputDto, 'buyPriceGel' | 'actualCosts'> {
  buyPriceGel: number | null
  actualCosts: { name: string; amountGel: number | null }[]
}

export const emptyFlip = (category: string): Draft => ({
  listingId: null,
  title: '',
  category,
  buyPriceGel: null,
  boughtAt: today(),
  boughtWhere: null,
  actualCosts: [],
  sellPriceGel: null,
  soldAt: null,
  soldWhere: null,
  notes: null,
})

export const flipFromListing = (listing: ListingSummaryDto, site: string): Draft => ({
  ...emptyFlip(listing.category),
  listingId: listing.id,
  title: listing.title,
  buyPriceGel: listing.priceGel === null ? null : Math.round(listing.priceGel),
  boughtWhere: [site, listing.city].filter(Boolean).join(', '),
})

/** The costs of one item that are paid when buying it. What selling costs is not known yet. */
export const paidWhenBuying = (costs: CostItem[] | null | undefined, { priceGel, areaM2 }: Pick<ListingSummaryDto, 'priceGel' | 'areaM2'>): ActualCost[] =>
  (costs ?? [])
    .filter((c) => c.type !== 'percentOfSell' && c.sellSourceCode === null)
    .map((c) => ({ name: c.name, amountGel: Math.round(c.type === 'fixed' ? c.value : c.type === 'perM2' ? c.value * (areaM2 ?? 0) : (c.value / 100) * (priceGel ?? 0)) }))

/** Adds a purchase, changes it, or records its sale. */
export function FlipDialog({ id = null, initial, onClose }: { id?: number | null; initial: Draft | FlipDto; onClose: () => void }) {
  const { t, label } = useI18n()
  const { categories } = useDomain()
  const toast = useToast()
  const [draft, setDraft] = useState<Draft>(() => ({
    listingId: initial.listingId,
    title: initial.title,
    category: initial.category,
    buyPriceGel: initial.buyPriceGel,
    boughtAt: initial.boughtAt,
    boughtWhere: initial.boughtWhere,
    actualCosts: initial.actualCosts,
    sellPriceGel: initial.sellPriceGel,
    soldAt: initial.soldAt,
    soldWhere: initial.soldWhere,
    notes: initial.notes,
  }))
  const [sold, setSold] = useState(initial.soldAt !== null)
  const change = (part: Partial<Draft>) => setDraft((current) => ({ ...current, ...part }))
  const changeCost = (index: number, part: Partial<Draft['actualCosts'][number]>) =>
    change({ actualCosts: draft.actualCosts.map((c, i) => (i === index ? { ...c, ...part } : c)) })
  const save = useAction((input: FlipInputDto) => (id === null ? api.post('/flips', input) : api.put(`/flips/${id}`, input)))
  const wrongDates = sold && draft.soldAt !== null && draft.soldAt < draft.boughtAt

  function submit() {
    if (wrongDates) return
    // The form is valid here, so the required numbers are filled in.
    save.mutate(
      {
        ...draft,
        title: draft.title.trim(),
        buyPriceGel: draft.buyPriceGel!,
        actualCosts: draft.actualCosts as ActualCost[],
        boughtWhere: draft.boughtWhere?.trim() || null,
        sellPriceGel: sold ? draft.sellPriceGel : null,
        soldAt: sold ? draft.soldAt : null,
        soldWhere: sold ? draft.soldWhere?.trim() || null : null,
        notes: draft.notes?.trim() || null,
      },
      {
        onSuccess: () => {
          toast({ text: t(id === null ? 'flips.added' : 'common.saved') })
          onClose()
        },
      },
    )
  }

  return (
    <Dialog title={t(id === null ? 'flips.add' : 'flips.edit')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          submit()
        }}
      >
        {draft.listingId !== null && id === null && <p className="text-sm text-muted">{t('flips.fromListing')}</p>}
        <TextField label={t('flips.item')} value={draft.title} onChange={(title) => change({ title })} required />
        <div className="grid gap-5 sm:grid-cols-2">
          <SelectField
            label={t('common.category')}
            value={draft.category}
            onChange={(category) => change({ category })}
            options={categories.map((c) => ({ value: c.code, label: label(c) }))}
          />
          <TextField label={t('flips.boughtWhere')} value={draft.boughtWhere ?? ''} onChange={(boughtWhere) => change({ boughtWhere })} />
          <NumberField label={t('flips.buyPrice')} value={draft.buyPriceGel} onChange={(buyPriceGel) => change({ buyPriceGel })} min={0} required unit="₾" />
          <TextField label={t('flips.boughtAt')} type="date" value={draft.boughtAt} onChange={(boughtAt) => change({ boughtAt })} max={today()} required />
        </div>

        <fieldset className="space-y-3">
          <legend className="text-sm font-medium">{t('flips.costs')}</legend>
          {draft.actualCosts.map((cost, i) => (
            // Rows have no identity of their own and are only edited in place.
            // eslint-disable-next-line react/no-array-index-key
            <div key={i} className="flex items-start gap-2">
              <div className="flex-1">
                <TextField hideLabel label={t('costs.name')} placeholder={t('costs.name')} value={cost.name} onChange={(name) => changeCost(i, { name })} required />
              </div>
              <div className="w-32">
                <NumberField hideLabel label={t('costs.amount')} placeholder={t('costs.amount')} value={cost.amountGel} onChange={(amountGel) => changeCost(i, { amountGel })} min={0} required unit="₾" />
              </div>
              <RemoveButton label={t('costs.remove', { name: cost.name })} onClick={() => change({ actualCosts: draft.actualCosts.filter((_, n) => n !== i) })} />
            </div>
          ))}
          <Button onClick={() => change({ actualCosts: [...draft.actualCosts, { name: '', amountGel: null }] })}>
            <Icon name="plus" className="size-4" />
            {t('costs.add')}
          </Button>
        </fieldset>

        <div className="space-y-4 border-t border-line pt-5">
          <Switch
            showLabel
            checked={sold}
            onChange={(on) => {
              setSold(on)
              if (on && draft.soldAt === null) change({ soldAt: today() })
            }}
            label={t('flips.isSold')}
          />
          {sold && (
            <div className="grid gap-5 sm:grid-cols-2">
              <NumberField label={t('flips.sellPrice')} value={draft.sellPriceGel} onChange={(sellPriceGel) => change({ sellPriceGel })} min={0} required unit="₾" />
              <TextField
                label={t('flips.soldAt')}
                type="date"
                value={draft.soldAt ?? ''}
                onChange={(soldAt) => change({ soldAt: soldAt || null })}
                max={today()}
                required
                error={wrongDates ? t('flips.wrongDates') : undefined}
              />
              <TextField label={t('flips.soldWhere')} value={draft.soldWhere ?? ''} onChange={(soldWhere) => change({ soldWhere })} />
            </div>
          )}
        </div>
        <TextField label={t('flips.notes')} value={draft.notes ?? ''} onChange={(notes) => change({ notes })} />

        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button kind="primary" type="submit" busy={save.isPending}>
            {t(id === null ? 'flips.add' : 'common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
