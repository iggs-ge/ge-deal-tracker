import { useState } from 'react'
import { api } from '../api/client'
import { useAction, useCostProfiles, useFlips, useResaleSum, useShops, useStatus } from '../api/hooks'
import type { ActualCost, CostItem, FlipBuyInputDto, FlipDto, FlipInputDto, FlipSaleInputDto, ListingSummaryDto, ResaleSumDto } from '../api/types'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { romanize } from '../lib/latin'
import { resaleCategory } from '../lib/shops'
import { useDomain } from './domain'
import { NumberField, RemoveButton, SelectField, Switch, TextField } from './forms'
import { Icon } from './icons'
import { useReasonWords } from './Resell'
import { PlaceField, ProductNameField, SuggestField } from './SuggestField'
import { useToast } from './toast'
import { ActionError, Button, Dialog, linkClass } from './ui'

interface CostDraft {
  name: string
  amountGel: number | null
}

interface Draft extends Omit<FlipInputDto, 'buyPriceGel' | 'actualCosts' | 'sellingFeePct'> {
  /** For all pieces. */
  buyPriceGel: number | null
  /** Null: those that are saved for the category, until the customer changes a line. */
  actualCosts: CostDraft[] | null
  /** Null: the saved one. */
  sellingFeePct: number | null
}

export const emptyFlip = (category: string): Draft => ({
  listingId: null,
  title: '',
  category,
  buyPriceGel: null,
  boughtAt: today(),
  boughtWhere: null,
  actualCosts: null,
  sellPriceGel: null,
  soldAt: null,
  soldWhere: null,
  notes: null,
  shopProductId: null,
  planned: false,
  hopedPriceGel: null,
  sellBy: null,
  sellingFeePct: null,
})

export const flipFromListing = (listing: ListingSummaryDto, name: string, site: string): Draft => ({
  ...emptyFlip(listing.category),
  listingId: listing.id,
  title: name,
  buyPriceGel: listing.priceGel === null ? null : Math.round(listing.priceGel),
  boughtWhere: [site, listing.city].filter(Boolean).join(', '),
})

/** What was paid besides the price: the costs of this item, or else those saved for its category, as in the advice. Null while they are loading. */
export function useBuyingCosts(category: string, own: CostItem[] | null | undefined, item: Pick<ListingSummaryDto, 'priceGel' | 'areaM2'> & { propertyType: string | null }) {
  const profiles = useCostProfiles()
  if (own) return paidWhenBuying(own, item)
  if (profiles.isPending) return null
  // Costs per m² are for the repair of homes, not for land.
  return paidWhenBuying(profiles.data?.find((p) => p.category === category && p.costsSet)?.costs.filter((c) => c.type !== 'perM2' || item.propertyType !== 'land'), item)
}

/** What selling costs is not known yet. */
const paidWhenBuying = (costs: CostItem[] | undefined, { priceGel, areaM2 }: Pick<ListingSummaryDto, 'priceGel' | 'areaM2'>): ActualCost[] =>
  (costs ?? [])
    .filter((c) => c.type !== 'percentOfSell' && !c.sellSourceCode)
    .map((c) => ({ name: c.name, amountGel: Math.round(c.type === 'fixed' ? c.value : c.type === 'perM2' ? c.value * (areaM2 ?? 0) : (c.value / 100) * (priceGel ?? 0)) }))

const cents = (value: number) => Math.round(value * 100) / 100

/** Where the customer bought or sold before. */
const usePlaces = (of: 'boughtWhere' | 'soldWhere') =>
  [...new Set((useFlips().data?.items ?? []).flatMap((x) => [x[of], ...(of === 'soldWhere' ? x.sales.map((s) => s.where) : [])]).flatMap((x) => (x ? [romanize(x)] : [])))]

const USUAL_COSTS = ['transport', 'fee', 'repair', 'packing', 'delivery', 'cleaning', 'registration', 'customs', 'notary', 'agent', 'tax'] as const

/** The name of a cost: what the customer wrote before, then the usual ones. */
export function CostNameField({ value, onChange, required = true, hideLabel = false }: { value: string; onChange: (name: string) => void; required?: boolean; hideLabel?: boolean }) {
  const { t } = useI18n()
  const own = [...(useFlips().data?.items ?? []).flatMap((x) => x.actualCosts), ...(useCostProfiles().data ?? []).flatMap((x) => x.costs)].map((x) => x.name)
  const usual = USUAL_COSTS.map((x) => t(`costs.suggest.${x}`))
  const q = value.trim().toLowerCase()
  const options = (names: string[]) => [...new Set(names)].filter((x) => x.toLowerCase().includes(q) && x.toLowerCase() !== q).map((x) => ({ key: x, text: x, onPick: () => onChange(x) }))
  return (
    <SuggestField
      label={t('costs.name')}
      hideLabel={hideLabel}
      placeholder={hideLabel ? t('costs.name') : undefined}
      value={value}
      onChange={onChange}
      required={required}
      maxLength={100}
      groups={[
        { title: t('suggest.mine'), options: options(own.filter((x) => !usual.includes(x))) },
        { title: t('costs.usual'), options: options(usual) },
      ]}
    />
  )
}

/**
 * Plans a purchase, adds one, or changes it. All sums come from the server, so that the plan, the purchase and the result say the same.
 * The hoped price begins empty: it is a number of the customer, and the app has no forecast to put there.
 */
export function FlipDialog({ id = null, initial, onClose }: { id?: number | null; initial: Draft | FlipDto; onClose: () => void }) {
  const { t, f } = useI18n()
  const status = useStatus().data
  const inLari = status?.usdRateValidFrom && status.usdRate !== null ? t('flips.inLari', { rate: f.num(status.usdRate, 4), date: f.day(status.usdRateValidFrom) }) : undefined
  const { categories } = useDomain()
  const kinds = useShops().data?.kinds ?? []
  const boughtPlaces = usePlaces('boughtWhere')
  const soldPlaces = usePlaces('soldWhere')
  const toast = useToast()
  const sales = 'sales' in initial ? initial.sales : []
  const [draft, setDraft] = useState<Draft>(() => ({
    listingId: initial.listingId,
    title: initial.title,
    category: initial.category,
    buyPriceGel: initial.buyPriceGel,
    boughtAt: initial.boughtAt,
    boughtWhere: romanize(initial.boughtWhere ?? ''),
    actualCosts: initial.actualCosts,
    sellPriceGel: initial.sellPriceGel,
    soldAt: initial.soldAt,
    soldWhere: romanize(initial.soldWhere ?? ''),
    notes: initial.notes,
    shopProductId: initial.shopProductId,
    planned: initial.planned,
    hopedPriceGel: initial.hopedPriceGel,
    sellBy: initial.sellBy,
    sellingFeePct: initial.sellingFeePct,
  }))
  const before = initial.pieces ?? 1
  const eachBefore = initial.buyPriceGel === null ? null : cents(initial.buyPriceGel / before)
  const [pieces, setPieces] = useState<number | null>(before)
  const [each, setEach] = useState(eachBefore)
  const [sold, setSold] = useState(initial.soldAt !== null)
  const [track, setTrack] = useState(true)
  // An empty fee counts as 0, but the field stays empty.
  const [noFee, setNoFee] = useState(false)
  const change = (part: Partial<Draft>) => setDraft((current) => ({ ...current, ...part }))
  const save = useAction((input: FlipInputDto) => (id === null ? api.post('/flips', input) : api.put(`/flips/${id}`, input)))

  const complete = each !== null && each > 0 && pieces !== null && Number.isInteger(pieces) && pieces >= 1
  const ownCosts = draft.actualCosts?.every((c) => c.amountGel !== null) ? cents(draft.actualCosts.reduce((all, c) => all + c.amountGel!, 0)) : null
  const sum = useResaleSum(
    complete && (draft.actualCosts === null || ownCosts !== null)
      ? {
          shopProductId: draft.shopProductId ?? null,
          category: draft.category,
          pieces,
          priceEachGel: each,
          costsGel: ownCosts,
          sellingFeePct: draft.sellingFeePct,
          hopedPriceGel: draft.hopedPriceGel,
          buyOn: draft.boughtAt || null,
          sellBy: draft.sellBy || null,
        }
      : null,
  )
  const costs: CostDraft[] = draft.actualCosts ?? sum.data?.costs ?? []
  const changeFee = (fee: number | null) => {
    setNoFee(fee === null)
    change({ sellingFeePct: fee ?? 0 })
  }
  const changeCost = (index: number, part: Partial<CostDraft>) => change({ actualCosts: costs.map((c, i) => (i === index ? { ...c, ...part } : c)) })
  // The saved costs are worked out on the server. Without them the purchase would be saved as if it had none.
  const waits = (draft.actualCosts === null || draft.sellingFeePct === null) && complete && !sum.isError && (sum.data === undefined || sum.isPlaceholderData)
  const wrongDates = sold && draft.soldAt !== null && draft.soldAt < draft.boughtAt
  const planning = id === null && draft.planned === true
  const inFuture = draft.boughtAt > today()

  function submit(planned: boolean) {
    if (wrongDates || waits || (!planned && inFuture)) return
    const isSold = sold && !planned
    // The form is valid here, so the required numbers are filled in.
    save.mutate(
      {
        ...draft,
        title: draft.title.trim(),
        // 100 ₾ for 3 pieces stay 100 ₾ when neither was changed.
        buyPriceGel: pieces === before && each === eachBefore ? initial.buyPriceGel! : cents(each! * pieces!),
        pieces: pieces!,
        planned,
        actualCosts: costs as ActualCost[],
        sellingFeePct: draft.sellingFeePct ?? sum.data?.sellingFeePct ?? 0,
        boughtWhere: draft.boughtWhere?.trim() || null,
        sellPriceGel: isSold ? draft.sellPriceGel : null,
        soldAt: isSold ? draft.soldAt : null,
        soldWhere: isSold ? draft.soldWhere?.trim() || null : null,
        sellBy: draft.sellBy || null,
        notes: draft.notes?.trim() || null,
        ...(id === null && { evidence: initial.evidence ?? null, track: draft.shopProductId != null && track }),
      },
      {
        onSuccess: () => {
          toast({ text: t(id !== null ? 'common.saved' : planned ? 'plan.saved' : 'flips.added') })
          onClose()
        },
      },
    )
  }

  return (
    <Dialog title={t(planning ? 'plan.new' : id === null ? 'flips.add' : draft.planned ? 'plan.edit' : 'flips.edit')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          const button = (e.nativeEvent as SubmitEvent).submitter
          submit(button instanceof HTMLButtonElement ? button.value === 'plan' : draft.planned === true)
        }}
      >
        {draft.listingId !== null && id === null && <p className="text-sm text-muted">{t('flips.fromListing')}</p>}
        {draft.shopProductId != null ? (
          <div>
            <p className="font-medium break-words">{draft.title}</p>
            {id === null && !planning && (
              <Button kind="plain" className="-ml-2" onClick={() => change({ shopProductId: null })}>
                {t('track.another')}
              </Button>
            )}
          </div>
        ) : (
          <ProductNameField
            label={t('flips.item')}
            value={draft.title}
            onChange={(title) => change({ title })}
            onProduct={(x) => {
              change({ title: x.name, shopProductId: x.productId, category: resaleCategory(kinds, x.kindCode), boughtWhere: draft.boughtWhere || x.shopName })
              if (each === null) setEach(x.price)
            }}
            required
          />
        )}
        <div className="grid gap-5 sm:grid-cols-2">
          <NumberField label={t('plan.pieces')} value={pieces} onChange={setPieces} min={1} max={10_000} integer required />
          <NumberField label={t('flips.buyPrice')} hint={inLari} value={each} onChange={setEach} min={0.01} required unit="₾" />
          <PlaceField label={t('flips.boughtWhere')} value={draft.boughtWhere ?? ''} onChange={(boughtWhere) => change({ boughtWhere })} own={boughtPlaces} />
          <TextField
            label={t('flips.boughtAt')}
            type="date"
            value={draft.boughtAt}
            onChange={(boughtAt) => change({ boughtAt })}
            max={draft.planned ? undefined : today()}
            required
            hint={planning && inFuture ? t('plan.future') : undefined}
          />
          {draft.shopProductId == null && (
            <SelectField
              label={t('common.category')}
              hint={draft.category === 'general' ? t('common.otherGoods') : undefined}
              value={draft.category}
              onChange={(category) => change({ category })}
              options={categories.map((c) => ({ value: c.code, label: c.label }))}
            />
          )}
        </div>

        <fieldset className="space-y-3">
          <legend className="text-sm font-medium">{t('flips.costs')}</legend>
          {costs.length === 0 && <p className="text-sm text-muted">{t('plan.noCosts')}</p>}
          {costs.map((cost, i) => (
            // Rows have no identity of their own and are only edited in place.
            // eslint-disable-next-line react/no-array-index-key
            <div key={i} className="flex items-start gap-2">
              <div className="min-w-0 flex-1">
                <CostNameField hideLabel value={cost.name} onChange={(name) => changeCost(i, { name })} />
              </div>
              <div className="w-28 sm:w-32">
                <NumberField hideLabel label={t('costs.amount')} placeholder={t('costs.amount')} value={cost.amountGel} onChange={(amountGel) => changeCost(i, { amountGel })} min={0} required unit="₾" />
              </div>
              <RemoveButton label={t('costs.remove', { name: cost.name })} onClick={() => change({ actualCosts: costs.filter((_, n) => n !== i) })} />
            </div>
          ))}
          <Button onClick={() => change({ actualCosts: [...costs, { name: '', amountGel: null }] })}>
            <Icon name="plus" className="size-4" />
            {t('costs.add')}
          </Button>
        </fieldset>

        <div className="grid gap-5 sm:grid-cols-2">
          <NumberField label={t('plan.fee')} hint={t('plan.feeHint')} value={noFee ? null : (draft.sellingFeePct ?? sum.data?.sellingFeePct ?? null)} onChange={changeFee} min={0} max={50} unit="%" />
          {!sold && <TextField label={t('plan.sellBy')} type="date" value={draft.sellBy ?? ''} onChange={(sellBy) => change({ sellBy: sellBy || null })} min={draft.boughtAt} />}
          {!sold && <NumberField label={t('plan.hoped')} hint={t('plan.hopedHint')} value={draft.hopedPriceGel ?? null} onChange={(hopedPriceGel) => change({ hopedPriceGel })} min={0.01} unit="₾" />}
        </div>
        {!sold && <Choices sum={sum.data} onChoose={(hopedPriceGel) => change({ hopedPriceGel })} />}
        {complete && sum.data && !sold && <Result sum={sum.data} hoped={draft.hopedPriceGel ?? null} pieces={pieces} each={each} />}
        <ActionError error={sum.error} />

        {!draft.planned && sales.length === 0 && (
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
                <NumberField label={t('flips.sellPrice')} hint={inLari} value={draft.sellPriceGel} onChange={(sellPriceGel) => change({ sellPriceGel })} min={0} required unit="₾" />
                <TextField
                  label={t('flips.soldAt')}
                  type="date"
                  value={draft.soldAt ?? ''}
                  onChange={(soldAt) => change({ soldAt: soldAt || null })}
                  max={today()}
                  required
                  error={wrongDates ? t('flips.wrongDates') : undefined}
                />
                <PlaceField label={t('flips.soldWhere')} value={draft.soldWhere ?? ''} onChange={(soldWhere) => change({ soldWhere })} own={soldPlaces} />
              </div>
            )}
          </div>
        )}
        <TextField label={t('flips.notes')} value={draft.notes ?? ''} onChange={(notes) => change({ notes })} />
        {id === null && draft.shopProductId != null && <Switch showLabel checked={track} onChange={setTrack} label={t('plan.track')} />}

        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          {/* Enter in a field presses the first button that sends the form. That must be the main one. */}
          {id === null && draft.listingId === null && !sold && (
            <Button type={planning ? 'submit' : 'button'} value="plan" kind={planning ? 'primary' : 'secondary'} busy={save.isPending} disabled={waits} onClick={planning ? undefined : (e) => e.currentTarget.form!.reportValidity() && submit(true)}>
              {t('plan.save')}
            </Button>
          )}
          <Button type="submit" value={id !== null && draft.planned ? 'plan' : 'buy'} kind={planning ? 'secondary' : 'primary'} busy={save.isPending} disabled={waits || (planning && inFuture)}>
            {t(id !== null ? 'common.save' : planning ? 'plan.bought' : 'flips.add')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/** Prices that were seen, each with its source. One click takes it. */
function Choices({ sum, onChoose }: { sum: ResaleSumDto | undefined; onChoose: (price: number) => void }) {
  const { t, f } = useI18n()
  const reason = useReasonWords()
  if (!sum || sum.choices.length === 0) return null
  return (
    <div className="flex flex-wrap items-center gap-2 text-sm">
      <span className="text-muted">{t('plan.choose')}</span>
      {sum.choices.map((x) => (
        <Button key={x.code} className="max-w-full text-left whitespace-normal" onClick={() => onChoose(x.amountGel!)}>
          {/* Of the calculator, "used" is what private ads ask, careful (docs/PLAN_0.9.md, section 5.3). */}
          {x.code === 'used' ? t('plan.choiceSecondHand', { price: f.price(x.amountGel!) }) : reason(x)}
        </Button>
      ))}
    </div>
  )
}

function Result({ sum, hoped, pieces, each }: { sum: ResaleSumDto; hoped: number | null; pieces: number; each: number }) {
  const { t, f } = useI18n()
  const { sourceName } = useDomain()
  const below = sum.shopsNow.filter((x) => x.price < sum.breakEven).toSorted((a, b) => a.price - b.price)
  const next = sum.shopsNow.find((x) => x.price > sum.breakEven && x.price > each)
  return (
    <section aria-label={t('plan.result')} aria-live="polite" className="space-y-3 rounded-xl bg-well p-4">
      <dl className="grid gap-3 sm:grid-cols-2">
        <div>
          <dt className="text-sm text-muted">{t('plan.tiedUp')}</dt>
          <dd className="text-xl font-semibold tabular-nums">{f.price(sum.tiedUp)}</dd>
          {sum.days !== null && sum.days >= 0 && <dd className="text-sm text-muted">{t('plan.days', { n: sum.days })}</dd>}
        </div>
        <div>
          <dt className="text-sm text-muted">{t(pieces > 1 ? 'plan.breakEvenEach' : 'plan.breakEven')}</dt>
          <dd className="text-xl font-semibold tabular-nums">{f.price(sum.breakEven)}</dd>
          <dd className="text-sm text-muted">{t('plan.loseNothing')}</dd>
        </div>
      </dl>
      {hoped !== null && sum.leftOver !== null && (
        <p>
          {t(sum.leftOver >= 0 ? 'plan.left' : 'plan.loss', { price: f.price(hoped), left: f.price(Math.abs(sum.leftOver)) })} {t('plan.yourNumber')}
        </p>
      )}
      <div className="space-y-1 text-sm empty:hidden">
        {next && <p>{t('plan.shopsNow', { price: f.price(next.price), shop: next.shopName })}</p>}
        {below.length > 0 && <p className="font-medium">{t('plan.shopsBelow', { shops: below[0].shopName, price: f.price(below[0].price), need: f.price(sum.breakEven) })}</p>}
        {sum.notCounted.length > 0 && (
          <p className="text-muted">
            {t('plan.notCounted', { costs: sum.notCounted.map((x) => (x.sellSourceCode ? t('plan.onlyOn', { name: x.name, site: sourceName(x.sellSourceCode) }) : t('plan.perM2', { name: x.name }))).join(', ') })}
          </p>
        )}
        {!sum.costsSet && (
          <p className="text-muted">
            {t('plan.costsNotSet')}{' '}
            {/* In a new tab, because this form would be lost. */}
            <a href="/flips?tab=costs" target="_blank" rel="noreferrer" className={linkClass}>
              {t('costs.enter')}
            </a>
          </p>
        )}
      </div>
    </section>
  )
}

/** A plan becomes a purchase. */
export function BuyDialog({ flip, onClose }: { flip: FlipDto; onClose: () => void }) {
  const { t } = useI18n()
  const toast = useToast()
  const planned = cents(flip.buyPriceGel / flip.pieces)
  const [day, setDay] = useState(today())
  const [each, setEach] = useState<number | null>(planned)
  const [where, setWhere] = useState(romanize(flip.boughtWhere ?? ''))
  const [track, setTrack] = useState(true)
  const places = usePlaces('boughtWhere')
  const save = useAction((input: FlipBuyInputDto) => api.post(`/flips/${flip.id}/buy`, input))
  return (
    <Dialog title={t('plan.bought')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          save.mutate(
            { day, buyPriceGel: each === planned ? null : cents(each! * flip.pieces), where: where.trim() || null, track: flip.shopProductId !== null && track },
            {
              onSuccess: () => {
                toast({ text: t('flips.added') })
                onClose()
              },
            },
          )
        }}
      >
        <p className="font-medium break-words">{flip.title}</p>
        <div className="grid gap-5 sm:grid-cols-2">
          <NumberField label={t('flips.buyPrice')} hint={flip.pieces > 1 ? t('flips.pieces', { n: flip.pieces }) : undefined} value={each} onChange={setEach} min={0.01} required unit="₾" />
          <TextField label={t('flips.boughtAt')} type="date" value={day} onChange={setDay} max={today()} required />
          <PlaceField label={t('flips.boughtWhere')} value={where} onChange={setWhere} own={places} />
        </div>
        {flip.shopProductId !== null && <Switch showLabel checked={track} onChange={setTrack} label={t('plan.track')} />}
        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" kind="primary" busy={save.isPending}>
            {t('flips.add')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/** Some of the pieces, or all that are left. */
export function SaleDialog({ flip, onClose }: { flip: FlipDto; onClose: () => void }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const [pieces, setPieces] = useState<number | null>(flip.piecesLeft)
  const [amount, setAmount] = useState<number | null>(null)
  const [day, setDay] = useState(today())
  const [where, setWhere] = useState('')
  const places = usePlaces('soldWhere')
  const save = useAction((input: FlipSaleInputDto) => api.post(`/flips/${flip.id}/sales`, input))
  const several = flip.piecesLeft > 1
  return (
    <Dialog title={t(several ? 'sale.some' : 'sale.one')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          save.mutate(
            { day, pieces: pieces!, amountGel: amount!, where: where.trim() || null },
            {
              onSuccess: () => {
                toast({ text: t('sale.saved') })
                onClose()
              },
            },
          )
        }}
      >
        <div>
          <p className="font-medium break-words">{flip.title}</p>
          <p className="text-sm text-muted">{t(flip.pieces > 1 ? 'plan.needEach' : 'plan.need', { price: f.price(flip.breakEvenGel) })}</p>
        </div>
        <div className="grid gap-5 sm:grid-cols-2">
          {several && <NumberField label={t('sale.pieces')} hint={t('sale.left', { n: flip.piecesLeft })} value={pieces} onChange={setPieces} min={1} max={flip.piecesLeft} integer required />}
          <NumberField label={t(several ? 'sale.amountAll' : 'sale.amount')} hint={flip.sellingFeePct > 0 ? t('sale.beforeFee', { pct: f.pct(flip.sellingFeePct) }) : undefined} value={amount} onChange={setAmount} min={0} required unit="₾" />
          <TextField label={t('flips.soldAt')} type="date" value={day} onChange={setDay} min={flip.boughtAt} max={today()} required />
          <PlaceField label={t('flips.soldWhere')} value={where} onChange={setWhere} own={places} />
        </div>
        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" kind="primary" busy={save.isPending}>
            {t('sale.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
