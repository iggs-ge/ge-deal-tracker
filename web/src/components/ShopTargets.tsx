import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { ShopTargetDto } from '../api/types'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { daysSince, kindPath, sizeText, toTargetInput } from '../lib/shops'
import { Meta } from './domain'
import { NumberField, Switch } from './forms'
import { Icon } from './icons'
import { ShopTitle, ShopVerdictTag, useShopWords } from './shops'
import { StepLine } from './StepLine'
import { TellMeDialog } from './TellMeDialog'
import { useToast } from './toast'
import { ActionError, Button, Card, RowList, Tag } from './ui'

export function useTargetWords() {
  const { t, f } = useI18n()
  const words = useShopWords()
  return {
    /** "Cola, iCola, 2 l" */
    name: (x: ShopTargetDto) => [x.name, x.brand, x.forWhom && t(`whom.for.${x.forWhom}`), x.sizeName ? t('target.size', { size: x.sizeName }) : x.sizeAmount !== null && x.sizeUnit !== null && sizeText(x.sizeAmount, x.sizeUnit)].filter(Boolean).join(', '),
    wish: (x: ShopTargetDto) =>
      x.anyFall ? t('target.anyFall') : x.goodPrice ? t('target.goodPrice') : x.amount === null ? t('target.onlyTracked') : x.perUnit ? t('target.amountPer', { price: f.price(x.amount), unit: words.per(x.unit) }) : t('target.amount', { price: f.price(x.amount) }),
    path: (x: ShopTargetDto) =>
      x.productId !== null
        ? `/shops/products/${x.productId}`
        : kindPath(x.kindCode!, { brand: x.brand, size: x.sizeName ?? (x.sizeAmount !== null && x.sizeUnit !== null ? sizeText(x.sizeAmount, x.sizeUnit) : null), for: x.forWhom, shop: x.shopCode }),
  }
}

/** Reached, or waiting. Nothing is red: waiting is normal. */
function State({ target }: { target: ShopTargetDto }) {
  const { t } = useI18n()
  if (!target.active) return <Tag>{t('target.paused')}</Tag>
  if (!target.goodPrice && target.amount === null) return target.startPrice !== null && target.now && target.now.price.price < target.startPrice ? <Tag tone="good" icon="down">{t('target.cheaper')}</Tag> : <Tag icon="track">{t('track.tracked')}</Tag>
  return target.reached ? <Tag tone="good">{t('target.reached')}</Tag> : <Tag icon="clock">{t('target.waiting')}</Tag>
}

/** One line for each, for the home page. */
export function TargetLines({ targets }: { targets: ShopTargetDto[] }) {
  const { t, f } = useI18n()
  const words = useTargetWords()
  return (
    <RowList>
      {targets.map((x) => (
        <li key={x.id} className="grid grid-cols-[minmax(0,1fr)_auto] items-baseline gap-x-5 px-4 py-3 sm:px-5">
          <div className="min-w-0">
            <h3 className="font-medium break-words">
              <Link to={words.path(x)} className="hover:text-link">
                {words.name(x)}
              </Link>
            </h3>
            <ShopTitle of={x} />
            <Meta items={[words.wish(x), x.now ? t('target.now', { price: f.price(x.now.price.price), shop: x.now.price.shopName }) : t('target.nothing'), x.now?.price.verdict === 'checkFirst' && t('shopVerdict.checkFirst')]} />
          </div>
          <State target={x} />
        </li>
      ))}
    </RowList>
  )
}

/** How its price stays current, and what the customer can do when it does not. */
function How({ target }: { target: ShopTargetDto }) {
  const { t, f } = useI18n()
  const { state, nextOn, daysSeen } = target
  if (state === null) return null
  const next = nextOn && (daysSince(nextOn) >= 0 ? t('shop.today') : daysSince(nextOn) === -1 ? t('track.tomorrow') : f.dayMonth(nextOn))
  const needs = state === 'youMustLook'
  return (
    <p className={`flex gap-1.5 ${needs ? 'font-medium' : 'text-muted'}`}>
      <Icon name={needs || state === 'pageGone' || state === 'notAllowed' || state === 'siteStopped' ? 'warning' : 'clock'} className={`mt-0.5 size-4 ${needs ? 'text-warn' : ''}`} />
      <span>
        {t(`trackState.${state}`)} {next && !needs && t(state === 'onlyInLists' ? 'track.nextList' : 'track.next', { day: next })} {daysSeen > 0 && t('track.daysSeen', { n: daysSeen })}
      </span>
    </p>
  )
}

/** For what the app cannot read by itself. */
function LookAgain({ target }: { target: ShopTargetDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const [price, setPrice] = useState<number | null>(null)
  const save = useAction((input: { price: number } | { same: true }) => api.post<ShopTargetDto>(`/shops/targets/${target.id}/look`, input))
  const send = (input: { price: number } | { same: true }) =>
    save.mutate(input, {
      onSuccess: () => {
        setPrice(null)
        toast({ text: t('track.looked') })
      },
    })
  const last = target.points.at(-1)
  return (
    <form
      aria-label={t('track.lookAgain', { name: target.title ?? target.name })}
      className="mt-3 flex flex-wrap items-end gap-2 rounded-xl bg-well p-3"
      onSubmit={(e) => {
        e.preventDefault()
        if (price !== null) send({ price })
      }}
    >
      <div className="w-36">
        <NumberField label={t('track.priceNow')} value={price} onChange={setPrice} min={0.05} max={1_000_000} unit="₾" required />
      </div>
      <Button type="submit" busy={save.isPending}>
        {t('common.save')}
      </Button>
      <Button kind="plain" disabled={save.isPending} onClick={() => send({ same: true })}>
        {last ? t('track.sameAs', { price: f.price(last.price) }) : t('track.same')}
      </Button>
      <ActionError error={save.error} />
    </form>
  )
}

/** One product: its line from the first price that we know, marked where the customer began, and what changed since then. */
function Followed({ target }: { target: ShopTargetDto }) {
  const { t, f } = useI18n()
  const { now, startPrice, points, lowest, lowestOn, highest, highestOn, daysSeen } = target
  const price = now?.price.price ?? null
  const change = price === null || startPrice === null ? null : Math.round((price - startPrice) * 100) / 100
  const since = f.date(target.createdAt)
  // The price can be the same since before the customer began.
  const run = points.findLastIndex((p, i) => i === 0 || points[i - 1].price !== p.price)
  const sameSince = run >= 0 && points[run].price === price ? f.date(points[run].day) : since
  return (
    <div className="mt-3 space-y-3">
      <div className="grid grid-cols-[auto_minmax(0,1fr)] items-center gap-x-6">
        <div>
          <p className={`text-2xl leading-tight font-semibold tabular-nums ${price === null ? 'text-muted' : ''}`}>{price === null ? (points.length > 0 ? f.price(points.at(-1)!.price) : '–') : f.price(price)}</p>
          {change !== null && startPrice !== null && (
            <p className="text-sm">
              {change === 0 ? (
                <span className="text-muted">{t('track.sameSince', { day: sameSince })}</span>
              ) : (
                <>
                  <Tag tone={change < 0 ? 'good' : 'neutral'} icon={change < 0 ? 'down' : 'up'}>
                    {t(change < 0 ? 'track.down' : 'track.up', { price: f.price(Math.abs(change)), pct: f.pct((Math.abs(change) / startPrice) * 100, 0) })}
                  </Tag>{' '}
                  <span className="block text-muted">{t('track.since', { day: since })}</span>
                </>
              )}
            </p>
          )}
        </div>
        {points.length > 0 && <StepLine points={points} mark={today(Date.parse(target.createdAt))} />}
      </div>
      <p className="text-sm text-muted">
        {daysSeen < 2
          ? t(points.length === 0 ? 'track.noDay' : 'track.oneDay')
          : lowest !== null && highest !== null && lowestOn && highestOn && (lowest === highest ? t('track.always', { price: f.price(lowest) }) : t('track.range', { lowest: f.price(lowest), lowestOn: f.dayMonth(lowestOn), highest: f.price(highest), highestOn: f.dayMonth(highestOn) }))}
      </p>
    </div>
  )
}

/** One thing the customer waits for, with everything that can be changed about it. */
export function TargetCard({ target }: { target: ShopTargetDto }) {
  const { t, f } = useI18n()
  const words = useTargetWords()
  const shopWords = useShopWords()
  const toast = useToast()
  const [editing, setEditing] = useState(false)
  const save = useAction((active: boolean) => api.put(`/shops/targets/${target.id}`, { ...toTargetInput(target), active }))
  const restore = useAction(() => api.post('/shops/targets', { ...toTargetInput(target), createdAt: target.createdAt, startPrice: target.startPrice }))
  const remove = useAction(() => api.delete(`/shops/targets/${target.id}`))
  const name = words.name(target)
  const product = target.productId !== null
  return (
    <Card className="p-4 sm:p-5">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0 space-y-1">
          <h3 className="text-lg leading-snug font-semibold break-words">
            <Link to={words.path(target)} className="hover:text-link">
              {name}
            </Link>
          </h3>
          <ShopTitle of={target} />
        </div>
        <Switch checked={target.active} disabled={save.isPending} onChange={(active) => save.mutate(active)} label={t('target.activeLabel', { name: target.ownWords ? target.title! : name })} />
      </div>
      {product && <Followed target={target} />}
      <div className="mt-3 space-y-1.5 border-t border-line pt-3 text-sm">
        <Meta items={[words.wish(target), !product || target.shopCode ? (target.shopName ?? t('tellMe.anyShop')) : target.now?.price.shopName, target.remindMonth && t('track.inMonth', { month: f.month(target.remindMonth) })]} />
        {(!target.active || target.goodPrice || target.amount !== null) && <State target={target} />}
        {product ? (
          target.now?.price.verdict === 'checkFirst' && <ShopVerdictTag price={target.now.price} />
        ) : target.now ? (
          <p>
            {t('target.cheapest')}{' '}
            <Link to={`/shops/products/${target.now.productId}`} className="font-medium hover:text-link">
              {target.now.name}
            </Link>
            , <strong className="font-semibold">{f.price(target.now.price.price)}</strong>
            {target.perUnit && target.now.price.unitPrice !== null && ` (${shopWords.unitPrice(target.now.price.unitPrice, target.now.price.unit)})`},{' '}
            {target.now.price.shopName} {target.now.price.verdict === 'checkFirst' && <ShopVerdictTag price={target.now.price} />}
          </p>
        ) : (
          <p>{t('target.nothingText')}</p>
        )}
        {!(target.active && target.state === 'readToday') && <p className="text-muted">{target.lastSeenOn ? t('target.lastSeen', { when: shopWords.seen(target.lastSeenOn) }) : t('target.neverSeen')}</p>}
        {target.active && <How target={target} />}
      </div>
      {target.state === 'youMustLook' && target.active && <LookAgain target={target} />}
      <div className="mt-3 flex flex-wrap items-center gap-2">
        <Button onClick={() => setEditing(true)}>{t('common.edit')}</Button>
        <Button kind="danger" busy={remove.isPending} onClick={() => remove.mutate(undefined, { onSuccess: () => toast({ text: t('target.deleted'), actions: [{ label: t('common.undo'), run: () => restore.mutate(undefined) }] }) })}>
          {t('common.delete')}
        </Button>
        <ActionError error={save.error ?? remove.error} />
      </div>
      {editing && <TellMeDialog about={{ ...toTargetInput(target), id: target.id }} onClose={() => setEditing(false)} />}
    </Card>
  )
}
