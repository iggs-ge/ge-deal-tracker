import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useShopPrices, useShopProduct, useShops, useShopSuggest, useShopTargetPreview, useShopTargets, useStatus } from '../api/hooks'
import type { ShopAudience, ShopTargetDto, ShopTargetInputDto } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { daysSince, parseSize, sizeText, toTargetInput, WHOM } from '../lib/shops'
import { useLater } from '../lib/useParams'
import { NumberField, SelectField } from './forms'
import { Icon } from './icons'
import { ShopTitle, ShopVerdictTag, useShopWords } from './shops'
import { SuggestField, useProductOption } from './SuggestField'
import { useToast } from './toast'
import { ActionError, Button, Dialog, linkClass, Notice } from './ui'
import { NoTelegram } from './WatchDialog'

/** What the dialog begins with. `id`: a line that is already on the list. */
export interface TellMeAbout extends Partial<ShopTargetInputDto> {
  id?: number
}

const MIN_AMOUNT = 0.05
const MAX_AMOUNT = 1_000_000
type Costs = 'anyFall' | 'goodPrice' | 'each' | 'perUnit' | 'nothing'
const LESS = [5, 10, 20]
const MONTHS = Array.from({ length: 12 }, (_, i) => i + 1)

const first = (about: TellMeAbout): Costs => (about.perUnit ? 'perUnit' : about.goodPrice ? 'goodPrice' : about.amount ? 'each' : about.anyFall || !about.id ? 'anyFall' : 'nothing')

/** "Track something" and "Tell me when" are one thing: what it is, and what is worth a message. Shows what fits now, before anything is saved. */
export function TellMeDialog({ about, onClose }: { about: TellMeAbout; onClose: () => void }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const toast = useToast()
  const shops = useShops().data
  const telegram = useStatus().data?.telegramConnected
  const [productId, setProduct] = useState(about.productId ?? null)
  const product = useShopProduct(productId === null ? '' : String(productId)).data
  const [kindCode, setKind] = useState(about.kindCode ?? null)
  const [brand, setBrand] = useState(about.brand ?? '')
  const [size, setSize] = useState(about.sizeName ?? (about.sizeAmount && about.sizeUnit ? sizeText(about.sizeAmount, about.sizeUnit) : ''))
  const [whom, setWhom] = useState<ShopAudience | ''>(about.forWhom ?? '')
  const [shopCode, setShop] = useState(about.shopCode ?? '')
  const [costs, setCosts] = useState<Costs>(() => first(about))
  const [amount, setAmount] = useState(about.amount ?? null)
  const [lookAgain, setLookAgain] = useState(about.lookAgainDays ?? null)
  const [remind, setRemind] = useState(about.remindMonth ?? null)
  const open = about.productId == null && about.kindCode == null
  const save = useAction((input: ShopTargetInputDto) => (about.id ? api.put<ShopTargetDto>(`/shops/targets/${about.id}`, input) : api.post<ShopTargetDto>('/shops/targets', input)))

  const kind = shops?.kinds.find((k) => k.code === (kindCode ?? product?.kind))
  const forWhom = kindCode !== null && kind?.sized ? whom || null : null
  const options = useShopPrices({ kind: kindCode, for: forWhom }, kindCode !== null).data
  const measured = kindCode !== null && !kind?.sized ? parseSize(size) : null
  const asksAmount = costs === 'each' || costs === 'perUnit'
  const complete = (productId !== null || kindCode !== null) && (!asksAmount || (amount !== null && amount >= MIN_AMOUNT && amount <= MAX_AMOUNT))
  const input: ShopTargetInputDto = {
    productId,
    kindCode,
    brand: kindCode ? brand || null : null,
    sizeAmount: measured?.sizeAmount ?? null,
    sizeUnit: measured?.sizeUnit ?? null,
    sizeName: kind?.sized ? size || null : null,
    forWhom,
    shopCode: shopCode || null,
    goodPrice: costs === 'goodPrice',
    amount: asksAmount ? amount : null,
    perUnit: costs === 'perUnit',
    active: about.active ?? true,
    anyFall: costs === 'anyFall',
    lookAgainDays: lookAgain,
    remindMonth: remind,
  }
  // What fits is worth knowing before the amount is there. The lowest one asks for the same, and it is the cheapest of all prices.
  const question = useLater(productId === null && kindCode === null ? null : complete ? input : { ...input, goodPrice: false, anyFall: false, amount: MIN_AMOUNT })
  const found = useShopTargetPreview(question).data
  const sizes = kind?.sized && product ? [...new Set(product.prices.flatMap((p) => p.sizes.map((s) => s.name)))].map((name) => ({ value: name, label: name })) : (options?.sizes ?? []).map((x) => ({ value: x.value, label: x.name }))
  const any = { value: '', label: t('common.any') }
  const withChosen = (list: { value: string; label: string }[], value: string) => [any, ...list, ...(value && !list.some((x) => x.value === value) ? [{ value, label: value }] : [])]
  const reading = shops?.reading
  // Only the customer can look at what was typed or saved.
  const ownOnly = product !== undefined && product.prices.every((x) => x.place === 'typed' || x.place === 'saved')
  const middle = found && [found.lowest, found.middle, found.highest]
  // Only shops that have it, with their prices, as the find page shows them. Not 260 names.
  const where = kindCode !== null
    ? (options?.shops ?? []).map((x) => ({ value: x.value, label: t('filter.option', { name: x.name, n: f.num(x.count) }) }))
    : product
      ? [...new Map(product.prices.map((x) => [x.shopCode, x.shopName])).entries()].map(([value, label]) => ({ value, label }))
      : (shops?.shops ?? []).map((x) => ({ value: x.code, label: x.name }))

  function choose(next: { productId?: number; kindCode?: string; brand?: string | null }) {
    setProduct(next.productId ?? null)
    setKind(next.kindCode ?? null)
    setBrand(next.brand ?? '')
    setSize('')
    setShop('')
    if (costs === 'perUnit') setCosts('each')
  }

  return (
    <Dialog title={t(open ? 'track.title' : 'tellMe.title')} onClose={onClose}>
      <form
        className="space-y-5"
        onSubmit={(e) => {
          e.preventDefault()
          if (!complete) return
          save.mutate(input, {
            onSuccess: () => {
              toast({ text: t(about.id ? 'common.saved' : 'tellMe.done') })
              onClose()
            },
          })
        }}
      >
        {productId !== null ? (
          <div>
            <p className="font-medium break-words">{product?.name ?? ' '}</p>
            {product && <ShopTitle of={product} />}
          </div>
        ) : kind ? (
          <p className="font-medium break-words">{kind.name}</p>
        ) : (
          <WhatField onChoose={choose} onClose={onClose} />
        )}
        {open && (productId !== null || kindCode !== null) && (
          <Button kind="plain" className="-mt-4 -ml-2" onClick={() => choose({})}>
            {t('track.another')}
          </Button>
        )}
        {productId !== null || kindCode !== null ? (
          <>
        <div className="grid gap-4 sm:grid-cols-2">
          {kindCode !== null && <SelectField label={t('filter.brand')} value={brand} onChange={setBrand} options={withChosen((options?.brands ?? []).map((x) => ({ value: x.value, label: x.name })), brand)} />}
          {(kindCode !== null || (kind?.sized && sizes.length > 0)) && <SelectField label={t('filter.sizeLabel')} value={size} onChange={setSize} options={withChosen(sizes, size)} />}
          {kindCode !== null && kind?.sized && <SelectField label={t('filter.for')} value={whom} onChange={(next) => setWhom(next as ShopAudience | '')} options={[any, ...WHOM.map((x) => ({ value: x as string, label: t(`whom.${x as 'women'}`) }))]} />}
          <SelectField label={t('tellMe.where')} value={shopCode} onChange={setShop} options={[{ value: '', label: t('tellMe.anyShop') }, ...withChosen(where, shopCode).slice(1)]} />
        </div>
        <fieldset className="space-y-2">
          <legend className="mb-1 text-sm font-medium">{t('tellMe.costs')}</legend>
          {(['anyFall', 'goodPrice', 'each', ...(kindCode !== null && kind?.unit ? ['perUnit'] : []), 'nothing'] as Costs[]).map((x) => (
            <label key={x} className="flex items-start gap-2.5 py-0.5">
              <input type="radio" name="costs" checked={costs === x} onChange={() => setCosts(x)} className="mt-0.5 size-4.5 shrink-0 accent-accent" />
              {x === 'perUnit' ? t('tellMe.perUnit', { unit: words.per(kind?.unit ?? null) }) : t(`tellMe.${x}`)}
            </label>
          ))}
          {asksAmount && (
            <div className="space-y-2 pl-7">
              <div className="w-44">
                <NumberField label={t('tellMe.amount')} value={amount} onChange={setAmount} min={MIN_AMOUNT} max={MAX_AMOUNT} unit="₾" required />
              </div>
              {middle?.every((x) => x !== null) && (
                <>
                  <p className="flex flex-wrap gap-1.5">
                    {[0, ...LESS].map((pct) => {
                      const value = Math.round(middle[0]! * (100 - pct)) / 100
                      return (
                        <Button key={pct} aria-pressed={amount === value} onClick={() => setAmount(value)}>
                          {pct === 0 ? t('tellMe.lowest', { price: f.price(value) }) : t('tellMe.less', { pct })}
                        </Button>
                      )
                    })}
                  </p>
                  <p className="text-sm text-muted">{t('tellMe.range', { from: f.price(middle[0]!), to: f.price(middle[2]!), middle: f.price(middle[1]!) })}</p>
                </>
              )}
            </div>
          )}
        </fieldset>
        {costs === 'goodPrice' && reading?.judgeFrom && daysSince(reading.judgeFrom) < 0 && <p className="text-sm text-muted">{t('tellMe.judgeFrom', { day: f.dayMonth(reading.judgeFrom) })}</p>}
        {found && (
          <div role="status">
            <Notice title={found.now ? t('tellMe.fits', { n: found.priceCount, count: f.num(found.priceCount) }) : t('tellMe.nothingFits')}>
              {found.now ? (
                <p>
                  {t(question?.goodPrice && found.reached ? 'tellMe.nowGood' : 'tellMe.now', { name: found.now.name, price: f.price(found.now.price.price), shop: found.now.price.shopName })}{' '}
                  {found.now.price.verdict === 'checkFirst' && <ShopVerdictTag price={found.now.price} />}
                </p>
              ) : (
                <p>{t('tellMe.nothingFitsText')}</p>
              )}
              {complete && found.reached && <p className="font-medium text-ink">{t('tellMe.reached')}</p>}
              {kindCode !== null && !brand && found.brands.length > 1 && <p>{t('tellMe.oneBrand', { brands: found.brands.slice(0, 5).join(', ') })}</p>}
            </Notice>
          </div>
        )}
            <div className="grid gap-4 sm:grid-cols-2">
              {ownOnly && (
                <SelectField
                  label={t('track.look')}
                  hint={t('track.lookHint')}
                  value={String(lookAgain ?? 7)}
                  onChange={(x) => setLookAgain(Number(x))}
                  options={[3, 7, 14].map((n) => ({ value: String(n), label: t('track.lookDays', { n }) }))}
                />
              )}
              <SelectField
                label={t('track.month')}
                value={String(remind ?? '')}
                onChange={(x) => setRemind(x ? Number(x) : null)}
                options={[{ value: '', label: t('track.noMonth') }, ...MONTHS.map((n) => ({ value: String(n), label: f.month(n) }))]}
              />
            </div>
          </>
        ) : null}
        {telegram === false && <NoTelegram />}
        <div className="flex flex-wrap items-center justify-end gap-3">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button kind="primary" type="submit" busy={save.isPending} disabled={productId === null && kindCode === null}>
            {t(about.id ? 'common.save' : 'track.do')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/** A name of a product, a kind, a kind with its brand, or a link. */
function WhatField({ onChoose, onClose }: { onChoose: (what: { productId?: number; kindCode?: string; brand?: string | null }) => void; onClose: () => void }) {
  const { t, f } = useI18n()
  const [text, setText] = useState('')
  const found = useShopSuggest(text, 'search').data
  const option = useProductOption()
  const q = text.trim()
  const unknownLink = found?.isLink && found.link === null && q !== ''
  // A link of a product that we know is that product, as Enter in the search opens it.
  const linked = found?.isLink && q !== '' ? found.link : null
  useEffect(() => {
    if (linked !== null) onChoose({ productId: linked })
  }, [linked, onChoose])
  const nothing = q.length > 1 && found && !found.isLink && found.kinds.length + found.products.length === 0
  return (
    // The list opens inside the dialog, so it needs room.
    <div className="min-h-[28rem] space-y-2">
      <SuggestField
        label={t('track.what')}
        hint={t('track.whatHint')}
        value={text}
        onChange={setText}
        maxLength={2000}
        groups={
          found
            ? [
                { title: found.didYouMean ? t('suggest.didYouMean', { q: found.didYouMean }) : q ? t('suggest.kinds') : t('suggest.examples'), options: found.kinds.map((x) => ({ key: `${x.code}-${x.brand}`, text: x.brand ? `${x.name}, ${x.brand}` : x.name, note: t('count.prices', { n: x.priceCount, count: f.num(x.priceCount) }), onPick: () => onChoose({ kindCode: x.code, brand: x.brand }) })) },
                { title: t('suggest.products'), options: found.products.map((x) => option(x, () => onChoose({ productId: x.productId }))) },
              ]
            : []
        }
      />
      {(unknownLink || nothing) && (
        <div role="status">
          <Notice title={t(unknownLink ? 'link.title' : 'track.unknown')}>
            <p>{t('track.unknownText')}</p>
            <p className="flex flex-wrap gap-x-4">
              <Link to="/save-page" onClick={onClose} className={linkClass}>
                {t('link.save')}
              </Link>
              <Link to={unknownLink ? `/shops/add?url=${encodeURIComponent(q)}` : `/shops/add?q=${encodeURIComponent(q)}`} onClick={onClose} className={linkClass}>
                {t('link.type')}
              </Link>
            </p>
          </Notice>
        </div>
      )}
    </div>
  )
}

export function TrackSomething({ kind = 'primary' }: { kind?: 'primary' | 'secondary' }) {
  return <TellMeButton about={{}} kind={kind} label="track.title" />
}

/**
 * One click, and the price is followed. What is worth a message can be changed right after. `withWords`: a button, not a quiet link in a row; `primary`:
 * the main action of the product page (docs/PLAN_0.12.md, section 6, finding 4).
 */
export function TrackButton({ productId, name, price, withWords = false, primary = false }: { productId: number; name: string; price: number | null; withWords?: boolean; primary?: boolean }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const targets = useShopTargets().data
  const [editing, setEditing] = useState<ShopTargetDto | null>(null)
  const add = useAction(() => api.post<ShopTargetDto>('/shops/targets', { ...EMPTY, productId }))
  const remove = useAction((id: number) => api.delete(`/shops/targets/${id}`))
  const tracked = targets?.find((x) => x.productId === productId)
  const quiet = 'inline-flex min-h-9 items-center gap-1 text-sm'
  return (
    <>
      {tracked ? (
        <Link to="/my-list" aria-label={t('track.isTracked', { name })} className={`${quiet} text-muted hover:text-link`}>
          <Icon name="check" className="size-4" />
          {t('track.tracked')}
        </Link>
      ) : (
        <Button
          kind={primary ? 'primary' : withWords ? 'secondary' : 'plain'}
          className={withWords ? 'max-lg:min-h-11' : '-mr-2'}
          busy={add.isPending}
          aria-label={t('track.track', { name })}
          onClick={() =>
            add.mutate(undefined, {
              onSuccess: (target) =>
                toast({
                  text: price === null ? t('track.begun') : t('track.begunAt', { price: f.price(price) }),
                  actions: [
                    { label: t('common.undo'), run: () => remove.mutate(target.id) },
                    { label: t('track.tellMe'), run: () => setEditing(target) },
                  ],
                }),
              onError: () => toast({ text: t('track.failed') }),
            })
          }
        >
          <Icon name="track" className="size-4" />
          {t(withWords ? 'track.price' : 'track.short')}
        </Button>
      )}
      {editing && <TellMeDialog about={{ ...toTargetInput(editing), id: editing.id }} onClose={() => setEditing(null)} />}
    </>
  )
}

const EMPTY: ShopTargetInputDto = { productId: null, kindCode: null, brand: null, sizeAmount: null, sizeUnit: null, sizeName: null, forWhom: null, shopCode: null, goodPrice: false, amount: null, perUnit: false, active: true, anyFall: true }

/** The button on a product or kind. When it is on the list already, it leads there. */
export function TellMeButton({ about, targetId = null, kind = 'primary', label }: { about: TellMeAbout; targetId?: number | null; kind?: 'primary' | 'secondary'; label?: Key }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  if (targetId !== null)
    return (
      <Link to="/my-list" className={linkClass}>
        {t('tellMe.already')}
      </Link>
    )
  return (
    <>
      <Button kind={kind} onClick={() => setOpen(true)}>
        {t(label ?? 'tellMe.title')}
      </Button>
      {open && <TellMeDialog about={about} onClose={() => setOpen(false)} />}
    </>
  )
}
