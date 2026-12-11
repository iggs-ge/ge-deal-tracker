import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { api, ApiError } from '../api/client'
import { useAction, useBudget, useSaveShopSettings, useShopSettings } from '../api/hooks'
import type { BudgetDto, BudgetLineDto, BudgetPlansDto, BudgetPlansInputDto, BudgetUsaDto, NicheChoices, ResellEvidence, ShopChances } from '../api/types'
import { ChoicesCard, MONEY, useSaveChoices } from '../components/Choices'
import { emptyFlip, FlipDialog } from '../components/FlipDialog'
import { ResellFrame, SecondHandLines, useReasonWords } from '../components/Resell'
import { ShopFacts, SiteTitle } from '../components/shops'
import { useToast } from '../components/toast'
import { SelectField, Switch } from '../components/forms'
import { SpeedTag } from '../components/Gone'
import { ActionError, Button, Card, EmptyState, linkClass, Loaded, Notice } from '../components/ui'
import { useI18n } from '../i18n'
import { Idea } from './ImportIdeasPage'

/** "Spend my budget" (docs/PLAN_0.9.md, section 4): one answer for one amount of money. Differences between asked prices, never a forecast. */
export function BudgetPage() {
  const { t } = useI18n()
  const [without, setWithout] = useState<number[]>([])
  const budget = useBudget(without)
  return (
    <ResellFrame lead={t('budget.lead')}>
      <Loaded query={budget}>
        {(data) => (
          <div className="space-y-6">
            <Choices data={data} />
            <Mix data={data} onLeaveOut={(id) => setWithout([...without, id])} onBringBack={() => setWithout([])} />
            <Chances />
          </div>
        )}
      </Loaded>
    </ResellFrame>
  )
}

/**
 * The answer first: its heading, then the choices as one line, "2,000 ₾ · sell in 60 days · Careful · Change". Change opens the form in place, not as a
 * dialog. On the first visit the saved defaults answer at once (docs/PLAN_0.12.md, section 6, finding 9).
 */
function Choices({ data }: { data: BudgetDto }) {
  const { t, f } = useI18n()
  const [open, setOpen] = useState(false)
  const { choices } = data
  const parts = [
    f.price(choices.money),
    t('budget.sellIn', { n: choices.days }),
    t(`niche.risk.${choices.risk}`),
    choices.kinds.length > 0 && t('budget.kindsChosen', { n: choices.kinds.length }),
    data.usa !== null && choices.includeUsa && t('budget.usa'),
  ].filter(Boolean)
  return (
    <div className="space-y-4">
      <h3 className="text-lg font-semibold">{t('budget.answer')}</h3>
      <p className="flex flex-wrap items-center gap-x-2 gap-y-1">
        <span>{parts.join(' · ')}</span>
        <span aria-hidden="true" className="text-muted">
          ·
        </span>
        <Button kind="plain" className="-ml-2 max-lg:min-h-11" aria-expanded={open} aria-controls="budget-choices" onClick={() => setOpen(!open)}>
          {t('budget.change')}
        </Button>
      </p>
      {open && (
        <div id="budget-choices">
          <ChoicesCard choices={choices} budget={{ boards: data.boards, usa: data.usa !== null }} />
        </div>
      )}
    </div>
  )
}

function Mix({ data, onLeaveOut, onBringBack }: { data: BudgetDto; onLeaveOut: (productId: number) => void; onBringBack: () => void }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const client = useQueryClient()
  const choices = useSaveChoices()
  const [changed, setChanged] = useState(false)
  // The mix that was saved last: the same mix is not saved twice by a second click.
  const [savedMix, setSavedMix] = useState<string | null>(null)
  const undo = useAction((mix: string) => api.delete(`/resell/budget/plans/${mix}`))
  const save = useAction((input: BudgetPlansInputDto) => api.post<BudgetPlansDto>('/resell/budget/plans', input))
  const { lines: georgian, choices: chosen } = data
  const usa = data.usa?.lines ?? []
  // The sum line counts the lines from the USA too.
  const lines = [...georgian, ...usa]
  const pieces = lines.reduce((a, x) => a + x.pieces, 0)
  const risk = t(`niche.risk.${chosen.risk}`)

  const picks = [
    ...georgian.map((x) => ({ itemId: x.idea.line.price.itemId, offerId: null, pieces: x.pieces, price: x.idea.line.price.price, sell: x.sell })),
    ...usa.map((x) => ({ itemId: 0, offerId: x.idea.offer.id, pieces: x.pieces, price: x.idea.landed.totalGel ?? 0, sell: x.sell })),
  ]
  const mixKey = JSON.stringify(picks)

  function saveAll() {
    setChanged(false)
    save.mutate({ choices: chosen, lines: picks, without: data.without }, {
      onSuccess: (saved) => {
        setSavedMix(mixKey)
        if (saved.flipIds.length === 0) return toast({ text: t('budget.already') })
        const removed = () => {
          setSavedMix(null)
          toast({ text: t('budget.undone') })
        }
        toast({
          text: saved.already > 0 ? t('budget.savedSome', { n: saved.flipIds.length, already: saved.already }) : t('budget.saved', { n: saved.flipIds.length }),
          actions: [{ label: t('common.undo'), run: () => undo.mutate(saved.mix, { onSuccess: removed }) }],
        })
      },
      onError: (error) => {
        // The server worked the mix out again, and it differs: the page shows the mix of now.
        if (error instanceof ApiError && error.status === 409) {
          setChanged(true)
          void client.invalidateQueries({ queryKey: ['/resell/budget'] })
        }
      },
    })
  }

  return (
    <div className="space-y-6">
      <div className="max-w-[75ch] space-y-1 text-sm text-muted">
        {!data.costsSet && (
          <p>
            {t('budget.noCosts')}{' '}
            <Link to="/resell/costs" className={linkClass}>
              {t('budget.setCosts')}
            </Link>
          </p>
        )}
        <p>{t(`budget.risk.${chosen.risk}`, { pct: f.pct(data.negotiationPct, 0) })}</p>
        <p>{t('budget.rule')}</p>
      </div>
      {changed && <Notice tone="warn">{t('budget.changed')}</Notice>}

      {lines.length === 0 ? (
        <Empty data={data} />
      ) : (
        <>
          <p className="font-medium">
            {t('budget.sum', { lines: lines.length, pieces, tiedUp: f.price(data.tiedUp), left: f.price(data.leftOver), notPlaced: f.price(data.notPlaced) })}
          </p>
          <ul className="space-y-4">
            {georgian.map((x) => (
              <li key={x.idea.line.productId}>
                <Line line={x} onLeaveOut={() => onLeaveOut(x.idea.line.productId)} />
              </li>
            ))}
          </ul>
        </>
      )}
      {data.usa?.included && <Usa usa={data.usa} onLeaveOut={onLeaveOut} />}

      {lines.length > 0 && data.notPlaced > 0 && <NotPlaced data={data} />}
      {lines.length > 0 && data.more.length > 0 && <More data={data} />}
      {data.without.length > 0 && (
        <p className="text-sm text-muted">
          {t('budget.leftOut', { n: data.without.length })}{' '}
          <button type="button" className={linkClass} onClick={onBringBack}>
            {t('budget.bringBack')}
          </button>
        </p>
      )}
      <p className="max-w-[75ch] text-sm text-muted">{t('budget.days')}</p>
      {data.ofGoods > 0 && <p className="max-w-[75ch] text-sm text-muted">{t('budget.coverage', { compared: f.num(data.compared), all: f.num(data.ofGoods) })}</p>}

      {lines.length > 0 && (
        <div className="flex flex-wrap items-center gap-3">
          <Button kind="primary" busy={save.isPending} disabled={savedMix === mixKey} onClick={saveAll}>
            {t(savedMix === mixKey ? 'budget.savedDone' : 'budget.save')}
          </Button>
          <span className="text-sm text-muted">{t('budget.saveHint', { risk })}</span>
        </div>
      )}
      <ActionError error={save.error instanceof ApiError && save.error.status === 409 ? null : save.error} />
      <ActionError error={undo.error ?? choices.error} />
    </div>
  )
}

/**
 * "Include the USA" (docs/PLAN_0.11.md, section 8.2): goods bought in the USA, each line one parcel, and those that would arrive too late. The sums above
 * count them.
 */
function Usa({ usa, onLeaveOut }: { usa: BudgetUsaDto; onLeaveOut: (productId: number) => void }) {
  const { t, f } = useI18n()
  return (
    <section className="space-y-4" aria-label={t('budget.usa.title')}>
      {(usa.lines.length > 0 || usa.late.length > 0) && <h3 className="text-lg font-semibold">{t('budget.usa.title')}</h3>}
      {usa.lines.length > 0 && (
        <ul className="space-y-4">
          {usa.lines.map((x) => (
            <li key={x.idea.limit.productId} className="space-y-2">
              <Idea idea={{ ...x.idea, landed: x.parcel, sellFor: x.sell, sellLessPct: x.sellLessPct, breakEven: x.breakEven, leftOver: x.leftOver, ratio: x.ratio }} pieces={x.pieces} />
              <p className="text-sm text-muted">
                {t('budget.usa.at', { source: x.idea.offer.sourceName, pieces: x.pieces })} {t('budget.tiedUp', { day: f.dayMonth(x.sellBy) })}: {f.price(x.tiedUp)}{' '}
                <button type="button" className={linkClass} onClick={() => onLeaveOut(x.idea.limit.productId)} aria-label={t('budget.leaveOutFor', { name: x.idea.limit.name })}>
                  {t('budget.leaveOut')}
                </button>
              </p>
            </li>
          ))}
        </ul>
      )}
      {usa.late.length > 0 && (
        <ul className="space-y-1 text-sm">
          {usa.late.map((x) => (
            <li key={x.productId}>
              <Link to={`/shops/products/${x.productId}`} className={linkClass}>
                {x.name}
              </Link>
              {': '}
              {t('budget.usa.late', { day: f.dayMonth(x.arrives), latest: f.dayMonth(x.latest) })}
            </li>
          ))}
        </ul>
      )}
      {usa.tooDear.length > 0 && (
        <ul className="space-y-1 text-sm">
          {usa.tooDear.map((x) => (
            <li key={x.productId}>
              <Link to={`/shops/products/${x.productId}`} className={linkClass}>
                {x.name}
              </Link>
              {': '}
              {t('budget.usa.tooDear', { cost: f.price(x.onePiece), money: f.price(x.money) })}
            </li>
          ))}
        </ul>
      )}
      {usa.rateDay === null ? (
        <Notice tone="warn">{t('offers.noRate')}</Notice>
      ) : (
        <p className="max-w-[75ch] text-sm text-muted">{t('budget.usa.coverage', { compared: f.num(usa.compared), paired: f.num(usa.paired) })}</p>
      )}
    </section>
  )
}

/** One good: what, where, how many, what it must bring and from whom, for and against, and the day. */
function Line({ line, onLeaveOut }: { line: BudgetLineDto; onLeaveOut: () => void }) {
  const { t, f } = useI18n()
  const reason = useReasonWords()
  const doubt = useDoubts()
  const [open, setOpen] = useState(false)
  const { idea } = line
  const { price } = idea.line
  const early = price.verdict === 'tooEarly' && line.judgeOn
  // A used one that costs less than the selling price argues against the line, not for it (BudgetMix.Doubts says so under Against).
  const below = (x: ResellEvidence) => x.code === 'used' && x.amountGel !== null && x.amountGel < line.sell
  return (
    <article className="space-y-3 rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <header className="flex flex-wrap items-start justify-between gap-x-6 gap-y-2">
        <div className="min-w-0 space-y-1">
          <h3 className="text-lg leading-snug font-semibold break-words">
            {line.pieces} ×{' '}
            <Link to={`/shops/products/${idea.line.productId}`} className="hover:text-link">
              {idea.line.name}
            </Link>
          </h3>
          <SpeedTag speed={idea.speed} />
          <SiteTitle of={idea.line} />
          <p className="text-sm text-muted">{t('budget.at', { price: f.price(price.price), shop: price.shopName })}</p>
          <ShopFacts price={price} />
        </div>
        <p className="sm:text-right">
          <span className="block text-xl font-semibold tabular-nums">{f.price(line.tiedUp)}</span>
          <span className="block text-sm text-muted">{t('budget.tiedUp', { day: f.dayMonth(line.sellBy) })}</span>
        </p>
      </header>
      <p>{t('budget.sellFor', { price: f.price(line.sell), from: sellFrom(line, { t, f }) })}</p>
      <p className="text-sm">
        {t('budget.breakEven', { price: f.price(line.breakEven) })} · {t('budget.leftOver', { amount: f.price(line.leftOver), pct: f.pct(line.ratio) })}
      </p>
      <dl className="grid gap-x-4 gap-y-2 text-sm sm:grid-cols-[6rem_minmax(0,1fr)]">
        <dt className="font-semibold text-good">{t('niche.for')}</dt>
        <dd>
          <ul className="space-y-1">
            {idea.evidence.map((x, i) => !below(x) && <li key={`${x.code}-${i}`}>{reason(x)}</li>)}
          </ul>
        </dd>
        {idea.against.length > 0 && (
          <>
            <dt className="font-semibold text-warn">{t('niche.against')}</dt>
            <dd>
              <ul className="space-y-1">
                {idea.against.map((x) => (
                  <li key={x.code}>{doubt(x.code, x.days)}</li>
                ))}
              </ul>
            </dd>
          </>
        )}
      </dl>
      <div className="space-y-1">
        {idea.evidence.filter(below).map((x, i) => (
          <p key={i} className="text-sm text-muted">
            {reason(x)}
          </p>
        ))}
        <SecondHandLines value={idea.secondHand} onlyKnown />
      </div>
      {early && <p className="text-sm text-muted">{t('budget.early', { day: f.dayMonth(line.judgeOn!) })}</p>}
      <div className="flex flex-wrap gap-2 border-t border-line pt-4">
        <Button onClick={() => setOpen(true)} aria-label={t('budget.changeFor', { name: idea.line.name })}>
          {t('budget.change')}
        </Button>
        <Button kind="plain" onClick={onLeaveOut} aria-label={t('budget.leaveOutFor', { name: idea.line.name })}>
          {t('budget.leaveOut')}
        </Button>
      </div>
      {open && (
        <FlipDialog
          initial={{
            ...emptyFlip(idea.category), title: idea.line.name, shopProductId: idea.line.productId, pieces: line.pieces, buyPriceGel: line.pieces * price.price, boughtWhere: price.shopName,
            planned: true, hopedPriceGel: line.sell, sellBy: line.sellBy, evidence: idea.evidence[0],
            // The costs and fee that the line counted, with the board of "I sell on" too.
            actualCosts: [{ name: t('budget.costs'), amountGel: line.costsGel }], sellingFeePct: line.sellingFeePct,
          }}
          onClose={() => setOpen(false)}
        />
      )}
    </article>
  )
}

function useDoubts() {
  const { t } = useI18n()
  return (code: BudgetLineDto['idea']['against'][number]['code'], days: number | null) => (code === 'priceOld' ? t('doubt.priceOld', { n: days ?? 0 }) : t(`doubt.${code}`))
}

/** The selling price always names its source. From private ads: how the number is made, as the second-hand price does it (SecondHandPrices.Rule). */
function sellFrom({ sellFrom: x, sellLessPct: less, idea }: BudgetLineDto, { t, f }: ReturnType<typeof useI18n>) {
  const values = { shop: x.source ?? '', price: x.amountGel === null ? '' : f.price(x.amountGel), pct: f.pct(less, 0) }
  if (x.code === 'used') return t('budget.from.used', { n: idea.secondHand?.count ?? 0, pct: f.pct(idea.secondHand?.negotiationPct ?? 0, 0) })
  const key = x.code === 'otherShop' ? (x.source === null ? 'budget.from.lowest' : 'budget.from.shop') : x.code === 'ownHistory' ? 'budget.from.history' : 'budget.from.seenBefore'
  return less > 0 ? t('budget.from.less', { what: t(key, values), pct: values.pct }) : t(key, values)
}

/** Money that no line takes, with its reasons. A good held back by a limit is never hidden without a word. */
function NotPlaced({ data }: { data: BudgetDto }) {
  const { t, f } = useI18n()
  const save = useSaveChoices()
  const { choices } = data
  const limited = data.notPlacedWhy.some((x) => x.code === 'kind' || x.code === 'shop')
  const reasons = data.notPlacedWhy.map((x) =>
    x.code === 'money'
      ? t('budget.why.money', { from: f.price(x.from) })
      : t(`budget.why.${x.code}`, { n: x.count, pct: f.pct(x.code === 'kind' ? choices.mostKindPct : choices.mostShopPct, 0), from: f.price(x.from) }),
  )
  return (
    <div className="space-y-2">
      <p>
        <span className="font-medium">{t('budget.notPlaced', { amount: f.price(data.notPlaced) })}</span>{' '}
        {reasons.length > 0 ? reasons.join(' ') : t('budget.why.none', { risk: t(`niche.risk.${choices.risk}`) })}
      </p>
      {limited && <Button onClick={() => save.mutate({ ...choices, mostKindPct: 100, mostShopPct: 100 })}>{t('budget.allow')}</Button>}
      <ActionError error={save.error} />
    </div>
  )
}

/** What other choices would add. Each button sets the choice. */
function More({ data }: { data: BudgetDto }) {
  const { t, f } = useI18n()
  const save = useSaveChoices()
  const change = (part: Partial<NicheChoices>) => save.mutate({ ...data.choices, ...part })
  return (
    <ul className="space-y-2 text-sm">
      {data.more.map((x) => (
        <li key={x.code} className="flex flex-wrap items-center gap-x-3 gap-y-1">
          <Button onClick={() => change(x.code === 'noLimits' ? { mostKindPct: 100, mostShopPct: 100 } : { risk: x.code })}>{t(`budget.more.${x.code}`, { n: x.count })}</Button>
          <span className="text-muted">{x.examples.map((e) => t('budget.example', { name: e.name, price: f.price(e.price), shop: e.shop })).join(', ')}</span>
        </li>
      ))}
      <ActionError error={save.error} />
    </ul>
  )
}

/** No line: the next amount, another risk, or nothing today with the day when our own history can help. Never a weaker line. */
function Empty({ data }: { data: BudgetDto }) {
  const { t, f } = useI18n()
  const save = useSaveChoices()
  const { choices, next } = data
  const risk = t(`niche.risk.${choices.risk}`)
  if (!data.anyIdea)
    // A day that is past is not named: the server sends none then.
    return (
      <EmptyState title={t('budget.nothingToday')}>
        {data.earlyFrom ? t('budget.historyFrom', { day: f.dayMonth(data.earlyFrom) }) : data.historySince ? null : t('budget.noPrices')}
      </EmptyState>
    )
  const money = next && (MONEY.find((x) => x >= next.money) ?? next.money)
  return (
    <EmptyState
      title={t('budget.nothingWithin', { money: f.price(choices.money), risk })}
      action={
        <>
          {next && money !== null && (
            <Button kind="primary" onClick={() => save.mutate({ ...choices, money })}>
              {t('budget.withMoney', { money: f.price(money) })}
            </Button>
          )}
          {data.more.map((x) => (
            <Button key={x.code} onClick={() => save.mutate({ ...choices, ...(x.code === 'noLimits' ? { mostKindPct: 100, mostShopPct: 100 } : { risk: x.code }) })}>
              {t(`budget.more.${x.code}`, { n: x.count })}
            </Button>
          ))}
        </>
      }
    >
      {next ? t('budget.next', { n: next.count, money: f.price(next.money) }) : t('budget.noneAtRisk', { risk })}
    </EmptyState>
  )
}

const CHANCES_OFF: ShopChances = { on: false, mostADay: 3, smallestLeftGel: 30, checkedAt: null, onSince: null }
const A_DAY = [1, 3, 5]
const SMALLEST_LEFT = [10, 30, 50, 100]

/**
 * New chances (docs/PLAN_0.9.md, section 7): a message when a new idea fits the choices above. Off at first. The choices of the budget are the criteria,
 * so there is nothing else to set but how many a day and the smallest left-over.
 */
function Chances() {
  const { t, f } = useI18n()
  const settings = useShopSettings()
  const save = useSaveShopSettings()
  if (!settings.data) return null
  const chances = settings.data.chances ?? CHANCES_OFF
  const change = (part: Partial<ShopChances>) => save.mutate((now) => ({ chances: { ...(now.chances ?? CHANCES_OFF), ...part } }))
  return (
    <Card className="space-y-4 p-5 sm:p-6">
      <div className="flex flex-wrap items-center gap-3">
        <Switch checked={chances.on} onChange={(on) => change({ on })} label={t('chances.title')} showLabel />
      </div>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <SelectField label={t('chances.mostADay')} value={String(chances.mostADay)} onChange={(x) => change({ mostADay: Number(x) })} options={A_DAY.map((n) => ({ value: String(n), label: t('chances.aDay', { n }) }))} />
        <SelectField
          label={t('chances.smallest')}
          value={String(chances.smallestLeftGel)}
          onChange={(x) => change({ smallestLeftGel: Number(x) })}
          options={SMALLEST_LEFT.map((x) => ({ value: String(x), label: f.price(x) }))}
        />
      </div>
      <p className="max-w-[75ch] text-sm text-muted">{chances.on ? t('chances.on', { n: chances.mostADay }) : t('chances.off')}</p>
      <ActionError error={save.error} />
    </Card>
  )
}
