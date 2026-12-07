import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { api } from '../api/client'
import { useAction, useShopProduct, useShops } from '../api/hooks'
import type { ShopCondition, ShopFact, ShopPlace, ShopPriceDto, ShopProductDto, ShopVariantDto, UpdateDto } from '../api/types'
import { Meta } from '../components/domain'
import { LazyShopHistory } from '../components/LazyChart'
import { Answers, PlanButton } from '../components/Resell'
import { ConditionNote, factsOf, ShopFacts, ShopLines, ShopLink, ShopVerdictTag, useShopWords, type Voice } from '../components/shops'
import { KindPicker } from '../components/ShopKinds'
import { TellMeButton, TrackButton } from '../components/TellMeDialog'
import { useToast } from '../components/toast'
import { ItemUpdate, UpdateButton, useAskedUpdate } from '../components/UpdateNow'
import { ActionError, BackLink, Button, ButtonLink, Card, linkClass, Loaded, Notice, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { unlike } from '../lib/history'
import { daysSince, kindPath } from '../lib/shops'

/** One product: what it costs where, and whether that is a good price. */
export function ShopProductPage() {
  const product = useShopProduct(useParams().id ?? '')
  return <Loaded query={product}>{(data) => <Product key={data.id} product={data} />}</Loaded>
}

function Product({ product }: { product: ShopProductDto }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const { cheapest } = product
  const { update, onAsked } = useAskedUpdate((x) => x.scope === 'product' && x.productId === product.id)
  // Without a current price the newest old one is shown, and said to be old.
  const price = cheapest ?? product.prices[0]
  const details: [string, string | null][] = [
    [t('product.brand'), product.brand],
    [t('product.model'), product.modelCode],
    [t('product.colour'), product.colour],
    [t('filter.for'), product.forWhom && t(`whom.${product.forWhom}`)],
    [t('product.barcode'), product.barcode],
  ]
  return (
    <>
      <BackLink to={kindPath(product.kind)}>{product.kindName}</BackLink>
      <Page title={product.name} lead={words.title(product)}>
        <ConditionNote condition={product.condition} />
        <Card className="space-y-5 p-5 sm:p-7">
          {price && (
            <div className="flex flex-wrap items-start justify-between gap-x-8 gap-y-4">
              <div>
                <p className={`text-[2.5rem] leading-none font-semibold tabular-nums ${cheapest ? '' : 'text-muted'}`}>
                  {price.priceFrom && <span className="text-lg font-normal text-muted">{t('shop.from')} </span>}
                  {f.price(price.price)}
                </p>
                <p className="mt-1.5 text-muted">
                  {[words.priceFor(price), price.unitPrice !== null && price.priceFor === 'piece' && price.unit !== null && words.unitPrice(price.unitPrice, price.unit)].filter(Boolean).join(', ')}
                </p>
                {price.checkSize && <p className="text-sm text-warn">{t('shop.checkSizeText')}</p>}
                <div className="mt-2">
                  <ShopFacts price={price} />
                </div>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <ShopLink price={price} button />
                {/* Always there: its message can still open a dialog. When tracked, it is the link to the list. */}
                <TrackButton productId={product.id} name={product.name} price={price.price} withWords />
                {product.targetId === null && <TellMeButton about={{ productId: product.id }} kind="secondary" />}
                <ButtonLink to={`/shops/add?product=${product.id}`}>{t('typed.another')}</ButtonLink>
                <UpdateButton input={{ scope: 'product', productId: product.id, find: null, source: null, kind: null, tomorrow: false }} name={product.name} onAsked={onAsked} />
              </div>
            </div>
          )}
          {price ? <Answer price={price} shopCount={product.shopCount} /> : <p className="text-muted">{t('product.noPrice')}</p>}
        </Card>

        {product.prices.length > 0 && (
          <Section title={t('product.where')} hint={product.joinedByTitles ? `${t('prices.branch')} ${t('product.joinedByTitles')}` : t('prices.branch')}>
            <RowList>
              {product.prices.map((x) => (
                <li key={x.itemId}>
                  <Where price={x} cheapest={cheapest} condition={product.condition} title={product.title} onlyPriceOf={product.prices.length === 1 && x.otherSites.length === 0 ? product.kind : null} update={update} />
                </li>
              ))}
            </RowList>
          </Section>
        )}

        <Section title={t('shopHistory.title')} hint={unlike(product.history, price?.priceFor ?? 'piece') > 0 ? `${t('shopHistory.hint')} ${t('shopHistory.unlike')}` : t('shopHistory.hint')}>
          <Card>
            <SoldOut product={product} />
            {(product.history.length > 0 || product.soldOutSince === null) && (
              <LazyShopHistory title={t('shopHistory.title')} history={product.history} priceFor={price?.priceFor ?? 'piece'} />
            )}
          </Card>
        </Section>

        <div className="grid gap-x-10 gap-y-8 lg:grid-cols-2">
          <Resell product={product} />
          <Store product={product} />
          <Used product={product} />
          <Averages product={product} />
        </div>

        <Variants title={t('product.colours')} items={product.colours} byColour />
        <Variants title={t('product.otherSizes')} items={product.otherSizes} />

        <PerhapsSame product={product} />

        <dl className="flex flex-wrap gap-x-8 gap-y-2 text-sm">
          {[...details, ...product.facts.map((x): [string, string] => [x.name, x.text])].map(
            ([label, value]) =>
              value && (
                <div key={label} className="flex gap-1.5">
                  <dt className="text-muted">{label}</dt>
                  <dd className="font-medium break-all">{value}</dd>
                </div>
              ),
          )}
        </dl>
        <KindChoice product={product} />
      </Page>
    </>
  )
}

/**
 * A sold-out item has no price period on purpose, so its history can be empty. Sold out when we first saw it says nothing about a sale
 * (docs/PLAN_0.10.md, section 5.3).
 */
function SoldOut({ product }: { product: ShopProductDto }) {
  const { t, f } = useI18n()
  const soldOut = product.prices.find((x) => x.state === 'soldOut')
  if (product.soldOutSince === null || !soldOut) return null
  const values = { shop: soldOut.shopName, day: f.dayMonth(product.soldOutSince), price: f.price(soldOut.price) }
  return <p className="p-5 text-muted">{t(product.soldOutWhenFirstSeen ? 'shop.soldOutFirstSeen' : 'shop.soldOutSince', values)}</p>
}

const VOICES: Voice[] = ['saw', 'others', 'says']
/** Another shop asks less, and somebody must look. It stands at the top, so it is not said again below. */
const isDoubt = (x: ShopFact) => x.code === 'doubtfulOther'

/**
 * The answer, and under it three voices that never speak for each other: what we saw, what other shops ask, what the shop says. A voice with
 * nothing to say says so, because "nobody knows it yet" is the most frequent truth here.
 */
function Answer({ price, shopCount }: { price: ShopPriceDto; shopCount: number }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const reading = useShops().data?.reading
  const question = [...factsOf(price, 'question'), ...price.facts.filter(isDoubt)]
  const isRead = price.place !== 'typed' && !price.savedOn
  const nothing: Record<Voice, string> = {
    question: '',
    saw: t(isRead ? 'voice.saw.nothing' : 'voice.saw.notRead'),
    others: t(shopCount <= 1 ? 'voice.others.nothing' : question.length > 0 ? 'voice.others.question' : 'voice.others.same'),
    says: t(price.oldNotShown ? 'shop.oldNotShown' : 'voice.says.nothing'),
  }
  return (
    <section aria-labelledby="answer" className="space-y-3 border-t border-line pt-5">
      <h2 id="answer" className="flex flex-wrap items-center gap-x-4 gap-y-1 text-lg font-semibold">
        {t('product.good')}
        <ShopVerdictTag price={price} />
      </h2>
      {question.map((x) => (
        <Notice key={x.code + x.shop} tone="warn">
          <span className="text-ink">{words.fact(x, price)}</span>
        </Notice>
      ))}
      {price.verdict === 'checkFirst' && <Answers itemId={price.itemId} name={price.shopName} />}
      {price.answer === 'right' && <TakeBack itemId={price.itemId} />}
      <dl className="grid gap-x-8 gap-y-3 md:grid-cols-3">
        {VOICES.map((voice) => {
          const facts = factsOf(price, voice).filter((x) => !isDoubt(x))
          return (
            <div key={voice} className="min-w-0">
              <dt className="text-sm text-muted">{t(`voice.${voice as 'saw' | 'others' | 'says'}`)}</dt>
              {facts.length > 0 ? (
                facts.map((x) => (
                  <dd key={x.code} className={`mt-1 ${voice === 'says' ? 'text-muted' : ''}`}>
                    {words.fact(x, price)}
                  </dd>
                ))
              ) : (
                <dd className="mt-1 text-muted">{nothing[voice]}</dd>
              )}
            </div>
          )
        })}
      </dl>
      {price.verdict === 'tooEarly' && isRead && reading?.judgeFrom && daysSince(reading.judgeFrom) < 0 && <p className="text-sm text-muted">{t('voice.later', { day: f.dayMonth(reading.judgeFrom) })}</p>}
    </section>
  )
}

/** The customer looked and said that it is right. That can be a mistake too. */
function TakeBack({ itemId }: { itemId: number }) {
  const { t } = useI18n()
  const save = useAction(() => api.post(`/shops/items/${itemId}/answer`, { answer: 'undo' }))
  return (
    <p className="flex flex-wrap items-center gap-x-3 text-sm text-muted">
      {t('idea.youLooked')}
      <button type="button" className={`min-h-9 ${linkClass}`} disabled={save.isPending} onClick={() => save.mutate()}>
        {t('idea.askAgain')}
      </button>
      <ActionError error={save.error} />
    </p>
  )
}

/**
 * One shop. All places that name a price of it stand together.
 * onlyPriceOf: the kind of a product without any other price. Such a product is deleted together with its price.
 */
/** @param title Of the product: a shop whose own title is another one says it (docs/PLAN_0.10.md, section 9.3). */
function Where({ price, cheapest, condition, title, onlyPriceOf, update }: { price: ShopPriceDto; cheapest: ShopPriceDto | null; condition: ShopCondition; title: string; onlyPriceOf: string | null; update: UpdateDto | null }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const sizes = price.sizes.filter((s) => s.inStock).map((s) => s.name)
  const unsure = price.sizes.filter((s) => s.inStock === null).map((s) => s.name)
  return (
    <div className={`grid grid-cols-[minmax(0,1fr)_auto] gap-x-5 px-4 py-3.5 sm:px-5 ${price.current ? '' : 'text-muted'}`}>
      <div className="min-w-0 space-y-0.5">
        <ShopFacts price={price} link />
        {price.title && price.title !== title && price.place !== 'typed' && <p className="text-sm text-muted break-words">{t('product.shopTitle', { title: price.title })}</p>}
        <ItemUpdate update={update} itemId={price.itemId} price={price.price} seenAt={price.seenAt} />
        {price.itemId !== cheapest?.itemId && (
          <p className="flex flex-wrap items-center gap-x-3 text-sm">
            <ShopVerdictTag price={price} />
            {factsOf(price, 'question').map((x) => (
              <span key={x.code}>{words.fact(x, price)}</span>
            ))}
          </p>
        )}
        {price.itemId !== cheapest?.itemId && factsOf(price, 'says').map((x) => (
          <p key={x.code} className="text-sm text-muted">
            {words.fact(x, price)}
          </p>
        ))}
        {price.sizes.length > 0 && unsure.length < price.sizes.length && <p className="text-sm">{sizes.length > 0 ? t('shop.sizes', { sizes: sizes.join(', ') }) : t('shop.noSizes')}</p>}
        {unsure.length > 0 && <p className="text-sm text-muted">{t('shop.sizesNotSure', { sizes: unsure.join(', ') })}</p>}
        {price.condition !== condition && <ConditionNote condition={price.condition} />}
        {price.otherSites.map((x) => (
          <div key={`${x.place}-${x.url}`} className="text-sm">
            <Meta
              items={[
                t('shop.also', { price: f.price(x.price) }),
                t(`place.${x.place}`),
                x.offerUntil && t('shop.until', { day: f.dayMonth(x.offerUntil) }),
                t('shop.seen', { when: words.seen(x.seenOn) }),
                <ShopLink key="link" price={x} />,
              ]}
            />
            <DeletePrice itemId={x.itemId} place={x.place} onlyPriceOf={null} />
          </div>
        ))}
        <DeletePrice itemId={price.itemId} place={price.place} onlyPriceOf={onlyPriceOf} />
      </div>
      <div className="text-right whitespace-nowrap tabular-nums">
        <p className="text-lg leading-snug font-semibold">
          {price.priceFrom && <span className="text-sm font-normal text-muted">{t('shop.from')} </span>}
          {f.price(price.price)}
        </p>
        {words.priceFor(price) && <p className="text-sm text-muted">{words.priceFor(price)}</p>}
        {price.unitPrice !== null && price.priceFor === 'piece' && price.unit !== null && <p className="text-sm text-muted">{words.unitPrice(price.unitPrice, price.unit)}</p>}
        <PriceNotes price={price} />
      </div>
    </div>
  )
}

/** For a mistake: what the customer typed, or saved with the extension. What the app read stays. */
function DeletePrice({ itemId, place, onlyPriceOf }: { itemId: number; place: ShopPlace; onlyPriceOf: string | null }) {
  const { t } = useI18n()
  const toast = useToast()
  const navigate = useNavigate()
  const remove = useAction(() => api.delete(`/shops/typed/${itemId}`))
  if (place !== 'typed' && place !== 'saved') return null
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button
        kind="danger"
        className="-ml-2"
        busy={remove.isPending}
        onClick={() =>
          remove.mutate(undefined, {
            onSuccess: () => {
              toast({ text: t(`${place}.deleted`) })
              if (onlyPriceOf) void navigate(kindPath(onlyPriceOf), { replace: true })
            },
          })
        }
      >
        {t(`${place}.delete`)}
      </Button>
      <ActionError error={remove.error} />
    </div>
  )
}

/** For somebody who wants to sell it on: what the next shop asks, and what to look at. No profit and no amount to buy. */
function Resell({ product }: { product: ShopProductDto }) {
  const { t, f } = useI18n()
  const { resell, resellState } = product
  if (product.cheapest === null) return null
  return (
    <Section title={t('resell.title')}>
      <div className="max-w-[60ch] space-y-2">
        {resell && resellState === 'ok' ? (
          <p>{t('resell.ok', { next: f.price(resell.next), shop: resell.nextShop, gel: f.price(resell.differenceGel), pct: f.pct(resell.differencePct, 0) })}</p>
        ) : (
          <p>{t(`resell.${resellState === 'ok' ? 'oneShop' : resellState}`)}</p>
        )}
        {resellState === 'ok' && <p className="text-sm text-muted">{t('resell.check')}</p>}
        {resellState !== 'question' && resellState !== 'privateUse' && (
          <PlanButton
            withWords
            productId={product.id}
            name={product.name}
            kind={product.kind}
            price={product.cheapest.price}
            shopName={product.cheapest.shopName}
            evidence={resell && resellState === 'ok' ? { code: 'otherShop', amountGel: resell.next, source: resell.nextShop, day: today(), until: null } : null}
          />
        )}
      </div>
    </Section>
  )
}

/** Only for what keeps. Milk never gets this. */
function Store({ product }: { product: ShopProductDto }) {
  const { t, f } = useI18n()
  const { store, storeState, usual, cheapest } = product
  if (storeState === 'doesNotKeep' || storeState === 'noPrice' || cheapest === null) return null
  const says = factsOf(cheapest, 'says').find((x) => x.price !== null)
  return (
    <Section title={t('store.title')}>
      <div className="max-w-[60ch] space-y-2">
        {store && usual ? (
          <p>
            {t('store.ok', { saved: f.price(store.saved), usual: f.price(usual.price) })} {store.until && t('store.until', { day: f.dayMonth(store.until) })}
          </p>
        ) : (
          <p>
            {t(storeState === 'notCheaper' ? 'store.notCheaper' : 'store.noUsualPrice')} {storeState === 'noUsualPrice' && says && t('fact.shopSays', { price: f.price(says.price!), pct: f.pct(says.percent ?? 0, 0) })}
          </p>
        )}
      </div>
    </Section>
  )
}

/** The same model with a warranty, but used. */
function Used({ product }: { product: ShopProductDto }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  if (product.used.length === 0) return null
  return (
    <Section title={t('used.title')} hint={t('used.hint')}>
      <RowList>
        {product.used.map((x) => (
          <li key={x.productId} className="flex items-baseline justify-between gap-5 px-4 py-3 sm:px-5">
            <div className="min-w-0">
              <Link to={`/shops/products/${x.productId}`} className="font-medium break-words hover:text-link">
                {x.title}
              </Link>
              <Meta items={[x.shop, t('shop.seen', { when: words.seen(x.seenOn) })]} />
            </div>
            <p className="font-semibold whitespace-nowrap tabular-nums">{f.price(x.price)}</p>
          </li>
        ))}
      </RowList>
    </Section>
  )
}

/** Only to compare. It is another quality and another shop, so it never decides whether a price is good. */
function Averages({ product }: { product: ShopProductDto }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  if (product.averages.length === 0) return null
  return (
    <Section title={t('average.title')} hint={t('average.hint')}>
      <dl className="space-y-1">
        {product.averages.map((x) => (
          <div key={x.name} className="flex flex-wrap gap-x-2">
            <dt>{x.name}:</dt>
            <dd className="font-medium">
              {words.unitPrice(x.price, x.unit)} <span className="font-normal text-muted">({f.monthOf(x.month)})</span>
            </dd>
          </div>
        ))}
      </dl>
    </Section>
  )
}

function Variants({ title, items, byColour = false }: { title: string; items: ShopVariantDto[]; byColour?: boolean }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  if (items.length === 0) return null
  return (
    <Section title={title}>
      <ul className="flex flex-wrap gap-2">
        {items.map((x) => (
          <li key={x.productId}>
            <Link to={`/shops/products/${x.productId}`} className="block rounded-xl bg-surface px-4 py-2.5 text-sm shadow-card hover:bg-well">
              <span className="block font-medium">{(byColour && x.colour) || x.name}</span>
              <span className="text-muted">
                {x.price === null ? t('product.noPriceShort') : f.price(x.price)}
                {x.unitPrice !== null && x.unit !== null && `, ${words.unitPrice(x.unitPrice, x.unit)}`}
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </Section>
  )
}


/** A converted price and the pieces that the shop names. Never compared: a converted price can be days behind the rate. */
function PriceNotes({ price }: { price: ShopPriceDto }) {
  const { t, f } = useI18n()
  return (
    <>
      {price.priceFrom && <p className="text-sm text-muted">{t('shop.fromText')}</p>}
      {price.askedIn && price.asked !== null && <p className="text-sm text-muted">{t('shop.askedText', { amount: f.num(price.asked, 2), currency: price.askedIn })}</p>}
      {price.stockCount !== null && price.current && <p className="text-sm text-muted">{t('shop.pieces', { n: price.stockCount })}</p>}
    </>
  )
}

/** Things of the same brand, model and facts whose price is far away. Only the customer can say whether they are the same. */
function PerhapsSame({ product }: { product: ShopProductDto }) {
  const { t } = useI18n()
  const navigate = useNavigate()
  const toast = useToast()
  const answer = useAction(({ other, same }: { other: number; same: boolean }) => api.put<ShopProductDto>(`/shops/products/${product.id}/same/${other}`, { same }))
  if (product.perhapsSame.length === 0) return null
  const send = (other: number, same: boolean) =>
    answer.mutate({ other, same }, {
      onSuccess: (stays) => {
        toast({ text: t(same ? 'same.joined' : 'same.apart') })
        if (stays.id !== product.id) void navigate(`/shops/products/${stays.id}`, { replace: true })
      },
    })
  return (
    <Section title={t('same.title')} hint={t('same.hint')}>
      <ul className="space-y-3">
        {product.perhapsSame.map((x) => (
          <li key={x.productId} className="space-y-2">
            <ShopLines lines={[x]} />
            <div className="flex flex-wrap gap-2">
              <Button busy={answer.isPending} onClick={() => send(x.productId, true)}>
                {t('same.yes')}
              </Button>
              <Button kind="plain" busy={answer.isPending} onClick={() => send(x.productId, false)}>
                {t('same.no')}
              </Button>
            </div>
          </li>
        ))}
      </ul>
      <ActionError error={answer.error} />
    </Section>
  )
}

/** Kinds by words make mistakes. The customer corrects one thing, and it stays so after the next reading. */
function KindChoice({ product }: { product: ShopProductDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const choose = useAction((kind: string | null) => api.put<ShopProductDto>(`/shops/products/${product.id}/kind`, { kind }))
  // The picker asks the server while typing, so it is there only when it is open.
  const [open, setOpen] = useState(false)
  return (
    <details className="max-w-md text-sm" onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary className="cursor-pointer text-link">{t(product.kindChosen ? 'kindChoice.chosen' : 'kindChoice.wrong', { kind: product.kindName })}</summary>
      {open && (
        <div className="mt-3 space-y-2">
          <KindPicker label={t('kindChoice.label')} value={product.kind} onChange={(kind) => kind !== product.kind && choose.mutate(kind, { onSuccess: () => toast({ text: t('kindChoice.done') }) })} />
          {product.kindChosen && (
            <Button kind="plain" className="-ml-2" busy={choose.isPending} onClick={() => choose.mutate(null, { onSuccess: () => toast({ text: t('kindChoice.back') }) })}>
              {t('kindChoice.auto')}
            </Button>
          )}
          <ActionError error={choose.error} />
        </div>
      )}
    </details>
  )
}
