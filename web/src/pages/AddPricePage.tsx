import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useShopKindOf, useShopProduct, useShops } from '../api/hooks'
import type { PriceFor, ShopProductDto, ShopSuggestedDto, ShopTypedDto, ShopTypedInputDto } from '../api/types'
import { NumberField, SelectField, TextField } from '../components/forms'
import { KindPicker } from '../components/ShopKinds'
import { ShopFacts, ShopLines, ShopTitle, ShopVerdictTag, useShopWords } from '../components/shops'
import { BrandField, PlaceField, ProductNameField } from '../components/SuggestField'
import { ActionError, BackLink, Button, ButtonLink, Card, linkClass, Loaded, Page } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { AMOUNT_UNITS, kindPath, PRICE_FOR, toSize, type AmountUnit } from '../lib/shops'
import { useFilterParams, useLater } from '../lib/useParams'

const OLDEST_DAYS = 60
const DAY = 86_400_000

/** "I saw another price": for everything, also for what no program may read. */
export function AddPricePage() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const id = get('product')
  const product = useShopProduct(id)
  const [answer, setAnswer] = useState<ShopTypedDto | null>(null)
  const [again, setAgain] = useState(false)
  return (
    <>
      <BackLink to={id ? `/shops/products/${id}` : '/shops'}>{product.data?.name ?? t('nav.shops')}</BackLink>
      <Page title={t(id ? 'typed.another' : 'typed.add')} lead={t('typed.lead')}>
        {answer ? (
          <Answer
            answer={answer}
            onNext={() => {
              setAgain(true)
              setAnswer(null)
            }}
          />
        ) : id ? (
          <Loaded query={product}>{(data) => <Form key={data.id} product={data} url={get('url')} onDone={setAnswer} />}</Loaded>
        ) : (
          <Form product={null} name={again ? '' : get('q')} url={again ? '' : get('url')} onProduct={(x) => set({ product: String(x.productId), q: '' })} onDone={setAnswer} />
        )}
      </Page>
    </>
  )
}

function Form({ product, name: first = '', url: link, onProduct = () => {}, onDone }: { product: ShopProductDto | null; name?: string; url: string; onProduct?: (product: ShopSuggestedDto) => void; onDone: (answer: ShopTypedDto) => void }) {
  const { t } = useI18n()
  const shops = useShops().data
  const [name, setName] = useState(first)
  // Undefined: not chosen yet, so the name says it.
  const [ownKind, setKind] = useState<string | null>()
  const guess = useShopKindOf(useLater(product || ownKind !== undefined ? '' : name.trim())).data
  const kindCode = ownKind !== undefined ? ownKind : name.trim().length > 1 ? (guess?.code ?? null) : null
  const [amount, setAmount] = useState<number | null>(null)
  const [ownUnit, setUnit] = useState<AmountUnit | null>(null)
  const [price, setPrice] = useState<number | null>(null)
  const [priceFor, setPriceFor] = useState<PriceFor>(product?.prices[0]?.priceFor ?? 'piece')
  const [shop, setShop] = useState('')
  const [day, setDay] = useState(() => today())
  const [oldest] = useState(() => today(Date.now() - OLDEST_DAYS * DAY))
  const [brand, setBrand] = useState('')
  const [barcode, setBarcode] = useState('')
  const [offerUntil, setUntil] = useState('')
  const [url, setUrl] = useState(link)
  const save = useAction((input: ShopTypedInputDto) => api.post<ShopTypedDto>('/shops/typed', input))
  const known = shops?.shops.find((s) => s.name.toLowerCase() === shop.trim().toLowerCase())
  const kind = shops?.kinds.find((k) => k.code === kindCode)
  const unit = ownUnit ?? (kind?.unit === 'l' || kind?.unit === 'kg' ? kind.unit : 'piece')
  // 43 of a shoe is no amount.
  const size = amount === null || kind?.sized ? null : toSize(amount, unit)
  // The server takes these from the product when there is one.
  const what = product
    ? { productId: product.id, name: null, kindCode: null, sizeAmount: null, sizeUnit: null, brand: null, barcode: null }
    : { productId: null, name: name.trim(), kindCode, sizeAmount: size?.sizeAmount ?? null, sizeUnit: size?.sizeUnit ?? null, brand: brand.trim() || null, barcode: barcode.trim() || null }

  return (
    <form
      className="max-w-3xl"
      onSubmit={(e) => {
        e.preventDefault()
        if (price === null) return
        save.mutate(
          { ...what, price, priceFor, shopCode: known?.code ?? null, shopName: known ? null : shop.trim(), day, offerUntil: offerUntil || null, url: url.trim() || null },
          { onSuccess: onDone },
        )
      }}
    >
      <Card className="space-y-5 p-5 sm:p-7">
        {product ? (
          <div>
            <p className="text-lg font-semibold break-words">{product.name}</p>
            <ShopTitle of={product} />
          </div>
        ) : (
          <>
            <ProductNameField label={t('typed.name')} hint={t('typed.nameHint')} value={name} onChange={setName} onProduct={onProduct} required />
            <div className="grid gap-5 sm:grid-cols-2">
              <KindPicker label={t('typed.kind')} required value={kindCode} onChange={setKind} />
              {kind?.sized ? (
                <p className="text-sm text-muted sm:pt-8">{t('typed.sizeInName')}</p>
              ) : (
                <div className="grid grid-cols-[minmax(0,1fr)_8rem] gap-3">
                  <NumberField label={t('typed.size')} hint={t('typed.sizeHint')} value={amount} onChange={setAmount} min={0.001} max={100_000} />
                  <SelectField label={t('typed.unit')} value={unit} onChange={setUnit} options={(Object.keys(AMOUNT_UNITS) as AmountUnit[]).map((x) => ({ value: x, label: t(`typed.unit.${x}`) }))} />
                </div>
              )}
            </div>
          </>
        )}
        <div className="grid items-start gap-5 sm:grid-cols-2">
          <NumberField label={t('typed.price')} value={price} onChange={setPrice} min={0.05} max={1_000_000} unit="₾" required />
          <SelectField label={t('filter.priceFor')} value={priceFor} onChange={setPriceFor} options={PRICE_FOR.map((x) => ({ value: x, label: t(`priceFor.${x}`) }))} />
          <PlaceField label={t('filter.shop')} hint={t('typed.shopHint')} value={shop} onChange={setShop} required />
          <TextField label={t('typed.day')} type="date" value={day} onChange={setDay} min={oldest} max={today()} required />
        </div>
        <details open={link !== ''}>
          <summary className={`w-fit ${linkClass}`}>{t('typed.more')}</summary>
          <div className="mt-4 grid items-start gap-5 sm:grid-cols-2">
            {!product && (
              <>
                <BrandField label={t('filter.brand')} value={brand} onChange={setBrand} kind={kindCode} />
                <TextField label={t('product.barcode')} value={barcode} onChange={setBarcode} />
              </>
            )}
            <TextField label={t('typed.until')} type="date" value={offerUntil} onChange={setUntil} min={day} />
            <TextField label={t('typed.link')} hint={t('typed.linkHint')} value={url} onChange={setUrl} />
          </div>
        </details>
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" kind="primary" busy={save.isPending}>
            {t('typed.save')}
          </Button>
          <ActionError error={save.error} />
        </div>
      </Card>
    </form>
  )
}

/** "Is that a lot?", answered at once. */
function Answer({ answer, onNext }: { answer: ShopTypedDto; onNext: () => void }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const { product, perhapsSame } = answer
  const price = product.prices.find((x) => x.itemId === answer.typedItemId)
  const others = product.prices.some((x) => x.itemId !== answer.typedItemId && x.current)
  return (
    <div role="status">
      <Card className="max-w-3xl space-y-4 p-5 sm:p-7">
        <h2 className="text-xl font-semibold">{t('typed.done')}</h2>
        {price && (
          <div className="space-y-1">
            <p className="font-medium break-words">
              {product.name}, {[f.price(price.price), words.priceFor(price)].filter(Boolean).join(' ')}
            </p>
            <ShopTitle of={product} />
            <ShopFacts price={price} />
            <ShopVerdictTag price={price} />
            {price.facts.map((x) => (
              <p key={x.code}>{words.fact(x, price)}</p>
            ))}
          </div>
        )}
        {!others && perhapsSame.length > 0 && (
          <div className="space-y-2">
            <p>{t('typed.perhapsSame')}</p>
            <ShopLines lines={perhapsSame} />
          </div>
        )}
        {!others && perhapsSame.length === 0 && (
          <p className="text-muted">
            {t('typed.onlyOne')}{' '}
            <Link to={kindPath(product.kind)} className={linkClass}>
              {t('typed.seeKind', { kind: product.kindName })}
            </Link>
          </p>
        )}
        <p className="text-sm text-muted">{t('typed.keeps')}</p>
        <div className="flex flex-wrap items-center gap-3">
          <ButtonLink kind="primary" to={`/shops/products/${product.id}`}>
            {t('typed.open')}
          </ButtonLink>
          <Button onClick={onNext}>{t('typed.next')}</Button>
          <Link to="/shops" className={linkClass}>
            {t('nav.shops')}
          </Link>
        </div>
      </Card>
    </div>
  )
}
