import { useMutation } from '@tanstack/react-query'
import { lazy, Suspense, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useImportRules, useSettings, useShops } from '../api/hooks'
import type { ImportCostDto, ImportCostInputDto, LandedDto, LandedUse, ShopPriceDto } from '../api/types'
import { useI18n } from '../i18n'
import { emptyFlip } from '../lib/flipDraft'
import { pathOf, resaleCategory } from '../lib/shops'
import { NumberField, Segmented, SelectField } from './forms'
import { KindPicker } from './ShopKinds'
import { useShopWords } from './shops'
import { ActionError, Button, Dialog, linkClass, Notice, Tag } from './ui'

/** Lari with their tetri, always: a breakdown is added up by eye. */
export const lari = (value: number) => `${value.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₾`

export const boxText = (box: number[]) => box.join(' × ') + ' cm'

/**
 * The landed price in Tbilisi part by part (docs/PLAN_0.11.md, section 5.3): every part names where it comes from, and the estimates say so.
 * Never a total alone: the parts, the rate with its day and what is not counted are always beside it.
 */
export function LandedBreakdown({ landed }: { landed: LandedDto }) {
  const { t, f } = useI18n()
  return (
    <div className="space-y-4">
      {landed.totalGel === null ? (
        <Notice tone="warn">{landed.missing}</Notice>
      ) : (
        <p className="text-sm text-muted">{t('landed.estimates', { n: landed.estimates, count: f.num(landed.estimates), all: landed.parts.length })}</p>
      )}
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{t(landed.use === 'resell' ? 'landed.caption.resell' : 'landed.caption.own')}</caption>
          <thead>
            <tr className="text-left text-muted">
              <th scope="col" className="py-1 pr-3 font-medium">{t('landed.part')}</th>
              <th scope="col" className="py-1 pr-3 text-right font-medium">₾</th>
              <th scope="col" className="py-1 font-medium">{t('landed.from')}</th>
            </tr>
          </thead>
          <tbody>
            {landed.parts.map((part) => (
              <tr key={part.part} className="border-t border-line align-top">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                  {part.name}
                </th>
                <td className="py-1.5 pr-3 text-right tabular-nums">{lari(part.gel)}</td>
                <td className="py-1.5">
                  <span className="mr-2">{part.why}</span>
                  {part.estimate ? <Tag tone="warn">{t('landed.estimate')}</Tag> : <span className="text-muted">{t(`landed.source.${part.from}`)}</span>}
                </td>
              </tr>
            ))}
          </tbody>
          {landed.totalGel !== null && landed.customsValueGel !== null && (
            <tfoot>
              <tr className="border-t border-line text-muted">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">{t('landed.customsValue')}</th>
                <td className="py-1.5 pr-3 text-right tabular-nums">{lari(landed.customsValueGel)}</td>
                <td className="py-1.5">{t('landed.customsValue.what')}</td>
              </tr>
              <tr className="border-t border-line font-semibold">
                <th scope="row" className="py-1.5 pr-3 text-left">{t(landed.use === 'resell' ? 'landed.total.resell.short' : 'landed.total.own.short')}</th>
                <td className="py-1.5 pr-3 text-right tabular-nums">{lari(landed.totalGel)}</td>
                <td className="py-1.5 font-normal text-muted">{t('landed.rate', { rate: landed.rate.toFixed(4), day: f.day(landed.rateDay) })}</td>
              </tr>
            </tfoot>
          )}
        </table>
      </div>
      <p className="text-sm">{landed.exemptWhy}</p>
      {landed.arrives && (
        <p className="text-sm">
          {t('landed.arrives', { day: f.day(landed.arrives.to), from: f.day(landed.arrives.from) })}
        </p>
      )}
      <ul className="list-disc space-y-1 pl-5 text-sm text-muted">
        {landed.notes.map((x) => (
          <li key={x}>{x}</li>
        ))}
      </ul>
      <p className="text-sm">
        <Link to="/settings/import#rules" className={linkClass}>
          {t('landed.howWeCount')}
        </Link>
      </p>
    </div>
  )
}

/** The cheapest current Georgian price of the product that the cost was asked from. */
/** "doubt": a lower price to check first, left out, so the sentence says so (one rule for "cheapest" on a page). */
type Against = Pick<ShopPriceDto, 'price' | 'shopName' | 'seenOn' | 'seenAt'> & { doubt?: Pick<ShopPriceDto, 'price' | 'shopName'> | null }

/** Both uses of one price: the one shown is chosen, the other total stays beside it (section 5.3). On a product, set against its cheapest Georgian price. */
export function ImportCostAnswer({ cost, against = null, plan = null }: { cost: ImportCostDto; against?: Against | null; plan?: { title: string; kind: string } | null }) {
  const { t } = useI18n()
  const [use, setUse] = useState<LandedUse>(cost.show === 'own' ? 'own' : 'resell')
  const shown = cost.show === 'both' ? use : cost.show
  const total = (landed: LandedDto) => (landed.totalGel === null ? t('landed.noTotal') : lari(landed.totalGel))
  return (
    <div className="space-y-3" aria-live="polite">
      <p className="text-lg">
        {cost.show !== 'own' && (
          <>
            <span className="font-semibold">{t('landed.total.resell', { gel: total(cost.resell) })}</span>
            {cost.show === 'both' && ' · '}
          </>
        )}
        {cost.show !== 'resell' && <span className={cost.show === 'own' ? 'font-semibold' : 'text-muted'}>{t('landed.total.own', { gel: total(cost.own) })}</span>}
      </p>
      {cost.show === 'both' && (
        <Segmented
          label={t('landed.show')}
          value={use}
          onChange={setUse}
          options={(['resell', 'own'] as const).map((x) => ({ value: x, label: t(`landed.use.${x}`) }))}
        />
      )}
      {against && <AgainstGeorgia landed={shown === 'own' ? cost.own : cost.resell} against={against} />}
      <LandedBreakdown landed={shown === 'own' ? cost.own : cost.resell} />
      {plan && cost.resell.totalGel !== null && (
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-line pt-3">
          <AddAsPurchase landed={cost.resell} title={plan.title} kind={plan.kind} />
          <span className="text-sm text-muted">{t('landed.addPurchaseHint')}</span>
        </div>
      )}
    </div>
  )
}

/** "Is it cheaper than here?", where it is asked: the landed price beside the cheapest Georgian shop of this product, with its age. */
function AgainstGeorgia({ landed, against }: { landed: LandedDto; against: Against }) {
  const { t, f } = useI18n()
  const { age } = useShopWords()
  if (landed.totalGel === null) return null
  const diff = Math.round((landed.totalGel - against.price) * 100) / 100
  const params = { shop: against.shopName, price: f.price(against.price), seen: age(against), use: t(`landed.against.use.${landed.use}`), diff: lari(Math.abs(diff)) }
  return (
    <p>
      {t(diff > 0 ? 'landed.against.more' : diff < 0 ? 'landed.against.less' : 'landed.against.same', params)}
      {against.doubt && ` ${t('landed.against.doubt', { shop: against.doubt.shopName, price: f.price(against.doubt.price) })}`}
    </p>
  )
}

const DEFAULT = ''

/**
 * "Cost of a US price" (docs/PLAN_0.11.md, section 5.1): the owner opened a US shop himself and gives the dollar price, the only number typed.
 * The rest is chosen from lists. Nothing is read and nothing is stored.
 */
export function ImportCostForm({ kind: kindOfProduct = null, against = null }: { kind?: string | null; against?: Against | null }) {
  const { t, f } = useI18n()
  const settings = useSettings().data
  const rules = useImportRules().data
  const kinds = useShops().data?.kinds ?? []
  const [price, setPrice] = useState<number | null>(null)
  const [shipping, setShipping] = useState<string>(DEFAULT)
  const [kind, setKind] = useState<string | null>(kindOfProduct)
  const [weight, setWeight] = useState<string>(DEFAULT)
  const [box, setBox] = useState<string>(DEFAULT)
  const count = useMutation({ mutationFn: (input: ImportCostInputDto) => api.post<ImportCostDto>('/import/landed', input) })
  if (!settings || !rules) return null

  // As the server: the owner's weight of the kind or the nearest kind above it, else our guess of it or the nearest above.
  const up = (kind ? pathOf(kinds, kind).map((k) => k.code).toReversed() : []).map((code) => rules.weights.find((x) => x.kind === code))
  const yours = up.find((w) => w?.yours)?.yours ?? null
  const ofKind = yours ?? up.find((w) => w?.default)?.default ?? null
  const ready = price !== null && price > 0 && kind !== null && (weight !== DEFAULT || ofKind !== null)
  return (
    <div className="space-y-5">
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          if (!ready) return
          count.mutate({
            priceUsd: price,
            shippingUsd: shipping === DEFAULT ? null : Number(shipping),
            kind,
            weightKg: weight === DEFAULT ? null : Number(weight),
            boxCm: weight !== DEFAULT && box !== DEFAULT ? box.split('x').map(Number) : null,
          })
        }}
      >
        <div className="grid gap-4 sm:grid-cols-2">
          <NumberField label={t('import.cost.price')} hint={t('import.cost.priceHint')} value={price} onChange={setPrice} min={0.01} max={1000000} unit="USD" required />
          <SelectField
            label={t('import.cost.shipping')}
            value={shipping}
            onChange={setShipping}
            options={[
              { value: DEFAULT, label: t('import.cost.shippingDefault', { usd: f.num(settings.import.usShippingUsd, 2) }) },
              ...rules.shippingUsd.map((x) => ({ value: String(x), label: x === 0 ? t('import.cost.free') : `${f.num(x, 2)} USD` })),
            ]}
          />
          <KindPicker
            label={t('import.cost.kind')}
            value={kind}
            onChange={(code) => {
              setKind(code)
              setWeight(DEFAULT)
              setBox(DEFAULT)
            }}
            required
          />
          {/* Short options; the box and "estimate" are a note under the field (docs/PLAN_0.12.md, section 6, finding 19). */}
          <SelectField
            label={t('import.cost.weight')}
            hint={
              weight === DEFAULT && ofKind
                ? t(yours ? 'import.cost.boxYours' : 'import.cost.boxGuess', { box: ofKind.boxCm ? boxText(ofKind.boxCm) : t('import.noBox') })
                : undefined
            }
            value={weight}
            onChange={(value) => {
              setWeight(value)
              if (value === DEFAULT) setBox(DEFAULT)
            }}
            options={[
              {
                value: DEFAULT,
                label: ofKind ? t(yours ? 'import.cost.weightYours' : 'import.cost.weightGuess', { kg: f.num(ofKind.kg, 2) }) : t('import.cost.weightChoose'),
              },
              ...rules.kgList.map((x) => ({ value: String(x), label: `${f.num(x, 2)} kg` })),
            ]}
          />
          {weight !== DEFAULT && (
            <SelectField
              label={t('import.cost.box')}
              value={box}
              onChange={setBox}
              options={[{ value: DEFAULT, label: t('import.noBox') }, ...rules.boxes.map((x) => ({ value: x.join('x'), label: boxText(x) }))]}
            />
          )}
        </div>
        {kind !== null && weight === DEFAULT && ofKind === null && <Notice tone="warn">{t('import.cost.needWeight')}</Notice>}
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" kind="primary" disabled={!ready} busy={count.isPending}>
            {t('import.cost.count')}
          </Button>
          <span className="text-sm text-muted">{t('import.cost.nothingRead')}</span>
        </div>
        <ActionError error={count.error} />
      </form>
      {count.data && <ImportCostAnswer cost={count.data} against={against} plan={kind === null ? null : { title: kinds.find((x) => x.code === kind)?.name ?? kind, kind }} />}
    </div>
  )
}

/**
 * On a Georgian product while the USA is on: what a US price of it would cost in Tbilisi, set against its cheapest Georgian price. The Georgian lines
 * above stay as they are.
 */
export function ImportCostButton({ kind, cheapest = null }: { kind: string; cheapest?: Against | null }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  const usOn = useSettings().data?.markets.includes('US') ?? false
  if (!usOn) return null
  return (
    <>
      <Button onClick={() => setOpen(true)}>{t('import.cost.button')}</Button>
      {open && (
        <Dialog title={t('import.cost.title')} onClose={() => setOpen(false)}>
          <p className="mb-4 text-muted">{t('import.cost.lead')}</p>
          <ImportCostForm kind={kind} against={cheapest} />
        </Dialog>
      )}
    </>
  )
}

/** Loaded when a purchase is first made from a landed cost. */
const FlipDialog = lazy(() => import('./FlipDialog').then((m) => ({ default: m.FlipDialog })))

/**
 * "Add as a purchase" (docs/PLAN_0.13.md, section 8.1): a planned purchase whose buy price is the item and whose cost lines are the other landed parts
 * (US tax, US shipping, freight, duty, VAT, fees), so the books count each once. He can change every line before saving.
 */
export function AddAsPurchase({ landed, title, kind = '', category, pieces = 1 }: { landed: LandedDto; title: string; kind?: string; category?: string; pieces?: number }) {
  const { t } = useI18n()
  const kinds = useShops().data?.kinds ?? []
  const [open, setOpen] = useState(false)
  if (landed.totalGel === null) return null
  const item = landed.parts.find((x) => x.part === 'item')
  const costs = landed.parts.filter((x) => x !== item && x.gel > 0).map((x) => ({ name: x.name, amountGel: x.gel }))
  return (
    <>
      <Button onClick={() => setOpen(true)}>
        {t('landed.addPurchase')}
      </Button>
      {open && (
        <Suspense>
          <FlipDialog
            initial={{ ...emptyFlip(category ?? resaleCategory(kinds, kind)), title, pieces, planned: true, buyPriceGel: item?.gel ?? landed.totalGel, actualCosts: costs }}
            onClose={() => setOpen(false)}
          />
        </Suspense>
      )}
    </>
  )
}
