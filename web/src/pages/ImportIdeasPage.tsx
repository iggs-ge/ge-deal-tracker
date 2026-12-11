import { useState } from 'react'
import { Link } from 'react-router'
import { useImportIdeas, useSources, useUsShopsSummary } from '../api/hooks'
import type { ImportIdeaDto, ImportIdeasDto, NicheRisk } from '../api/types'
import { keyNote } from '../components/Abroad'
import { useUsaOn } from '../components/AbroadPairs'
import { Estimates, UsShopSeen } from '../components/AbroadOffers'
import { MONEY } from '../components/Choices'
import { Pager } from '../components/domain'
import { Segmented, SelectField } from '../components/forms'
import { AddAsPurchase, LandedBreakdown, lari } from '../components/Landed'
import { ResellFrame, SecondHandLines } from '../components/Resell'
import { KindsPicker } from '../components/ShopKinds'
import { Button, ButtonLink, Card, Dialog, EmptyState, ExternalLink, linkClass, Loaded, Notice, Tag } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { useFilterParams } from '../lib/useParams'

const RISKS: NicheRisk[] = ['careful', 'normal', 'open']

/**
 * "From the USA" (docs/PLAN_0.11.md, section 8.1): Georgian products with a US offer paired with them, where the landed cost to resell is clearly below the
 * cheapest current Georgian shop. Differences between asking prices with estimated costs, never a profit. Only while the USA is on.
 */
export function ImportIdeasPage() {
  const { t } = useI18n()
  const usaOn = useUsaOn()
  const { get, set } = useFilterParams()
  const risk = (RISKS as string[]).includes(get('risk') ?? '') ? (get('risk') as NicheRisk) : 'normal'
  const money = Number(get('money')) || null
  const kind = get('kind') || null
  const page = Math.max(1, Number(get('page')) || 1)
  const ideas = useImportIdeas({ risk, money, kind, page }, usaOn)
  return (
    <ResellFrame lead={t('usaIdeas.lead')}>
      {!usaOn ? (
        <EmptyState title={t('usaPairs.off')} action={<ButtonLink to="/settings">{t('usaPairs.toSettings')}</ButtonLink>}>
          {t('usaIdeas.offText')}
        </EmptyState>
      ) : (
        <>
          <Card className="grid gap-5 p-5 sm:grid-cols-2 lg:grid-cols-3">
            <div className="space-y-1.5">
              <p className="text-sm font-medium">{t('niche.risk')}</p>
              <Segmented label={t('niche.risk')} value={risk} onChange={(x) => set({ risk: x === 'normal' ? '' : x, page: '' })} options={RISKS.map((x) => ({ value: x, label: t(`niche.risk.${x}`) }))} />
            </div>
            <SelectField
              label={t('usaIdeas.money')}
              value={money === null ? '' : String(money)}
              onChange={(x) => set({ money: x, page: '' })}
              options={[{ value: '', label: t('common.any') }, ...MONEY.map((x) => ({ value: String(x), label: lari(x) }))]}
            />
            <KindsPicker label={t('resell.kind')} values={kind ? [kind] : []} onChange={([next]) => set({ kind: next ?? '', page: '' })} single />
          </Card>
          <Loaded query={ideas}>{(data) => <Found data={data} onPage={(x) => set({ page: x === 1 ? '' : String(x) })} />}</Loaded>
        </>
      )}
    </ResellFrame>
  )
}

/**
 * Why no US offer is paired: while US shops are read, the way to "Same in the USA?", where the owner's answer makes the pairs; with no eBay offer compared,
 * the reason why eBay is not read (Best Buy is for display).
 */
function NonePaired({ compared }: { compared: number }) {
  const { t, f } = useI18n()
  const ebay = useSources().data?.find((x) => x.code === 'ebay-us')
  const usShops = useUsShopsSummary().data
  const reading = usShops?.on ? usShops.readNow : 0
  const answer = (
    <Link to="/settings/sites/unsorted?tab=usa" className={linkClass}>
      {t('usaIdeas.answerSame')}
    </Link>
  )
  if (compared > 0 || reading > 0)
    return (
      <span>
        {reading > 0 ? t('usaIdeas.usShopsFirst', { n: reading, count: f.num(reading) }) : t('usaIdeas.nonePaired')} {answer}
      </span>
    )
  if (!ebay?.abroad) return null
  const reads = ebay.enabled && ebay.abroad.key.set && ebay.abroad.key.waits === null && !ebay.abroad.key.lastError && !ebay.blockedAt
  return reads ? (
    <span>
      {t('usaIdeas.noEbayOffers')}{' '}
      <Link to="/settings/abroad" className={linkClass}>
        {t('markets.abroadLink')}
      </Link>
    </span>
  ) : (
    <span>
      {t('usaIdeas.ebayNotRead', { why: keyNote(ebay, t, f) })}{' '}
      <Link to="/settings/sites?market=US" className={linkClass}>
        {t('usaIdeas.ebayCard')}
      </Link>
    </span>
  )
}

function Found({ data, onPage }: { data: ImportIdeasDto; onPage: (page: number) => void }) {
  const { t, f } = useI18n()
  return (
    <div className="space-y-6">
      <div className="max-w-[75ch] space-y-1 text-sm text-muted">
        <p>{t('usaIdeas.rule')}</p>
        {!data.costsSet && (
          <p>
            {t('budget.noCosts')}{' '}
            <Link to="/resell/costs" className={linkClass}>
              {t('budget.setCosts')}
            </Link>
          </p>
        )}
      </div>
      {data.rateDay === null && <Notice tone="warn">{t('offers.noRate')}</Notice>}
      {data.risk === 'careful' && <Notice>{t('usaIdeas.careful')}</Notice>}
      {data.ideas.length === 0 ? (
        <EmptyState title={t('usaIdeas.none')}>{data.paired === 0 && data.rateDay !== null ? <NonePaired compared={data.compared} /> : null}</EmptyState>
      ) : (
        <ul className="space-y-4">
          {data.ideas.map((x) => (
            <li key={x.limit.productId}>
              <Idea idea={x} />
            </li>
          ))}
        </ul>
      )}
      <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={onPage} />
      {data.fellOut.length > 0 && (
        <div className="max-w-[75ch] text-sm text-muted">
          <p className="font-medium text-ink">{t('usaIdeas.fellOut')}</p>
          <ul className="list-disc pl-5">
            {data.fellOut.map((x) => (
              <li key={x.code}>{t(`usaIdeas.fell.${x.code}`, { n: x.count, count: f.num(x.count) })}</li>
            ))}
          </ul>
        </div>
      )}
      {/* Without a rate nothing is counted, so no zero is said. */}
      {data.rateDay !== null && <p className="max-w-[75ch] text-sm text-muted">{t('usaIdeas.coverage', { compared: f.num(data.compared), paired: f.num(data.paired) })}</p>}
    </div>
  )
}

/**
 * One idea: the Georgian product, the US offer with its condition, age and landed cost, the cap of the cheapest Georgian shop, for and against, the arrival.
 * With <code>pieces</code> (a line of the budget) <code>idea.landed</code> is the parcel of so many pieces, and the line and its parts say so.
 */
export function Idea({ idea, pieces }: { idea: ImportIdeaDto; pieces?: number }) {
  const { t, f } = useI18n()
  const { limit, offer, landed } = idea
  // US shop prices are kept from the day the first was read: before then there is nothing to judge a US price by.
  const usStart = useUsShopsSummary().data?.oldestAt ?? null
  return (
    <article className="space-y-3 rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <header className="flex flex-wrap items-start justify-between gap-x-6 gap-y-2">
        <div className="min-w-0 space-y-1">
          <h3 className="text-lg leading-snug font-semibold break-words">
            {pieces !== undefined && `${pieces} × `}
            <Link to={`/shops/products/${limit.productId}`} className="hover:text-link">
              {limit.name}
            </Link>
          </h3>
          <p className="text-sm text-muted">{t('usaIdeas.way', { why: idea.why ?? '', source: offer.sourceName, title: offer.title })}</p>
        </div>
        <p className="sm:text-right">
          <span className="block text-xl font-semibold tabular-nums">{f.price(idea.leftOver)}</span>
          <span className="block text-sm text-muted">{t('usaIdeas.leftOver', { pct: f.pct(idea.ratio, Math.abs(idea.ratio) < 1 ? 1 : 0) })}</span>
        </p>
      </header>
      <div className="space-y-1 text-sm">
        <p className="flex flex-wrap items-center gap-2">
          <Tag tone="neutral">{t(`abroad.condition.${offer.condition}`)}</Tag>
          <span>{t(pieces === undefined ? 'usaIdeas.buy' : 'usaIdeas.buyParcel', { pieces: pieces ?? 1, usd: f.usdAmount(offer.priceUsd), gel: f.aboutGel(landed.totalGel ?? 0), source: offer.sourceName })}</span>
          <Estimates offer={offer} />
        </p>
        {offer.shop ? <UsShopSeen offer={offer} /> : <p className="text-muted">{t('offers.seen', { when: f.relative(offer.seenAt), source: offer.sourceName, until: f.dateTime(offer.shownUntil) })}</p>}
        <p>{t('usaIdeas.limit', { price: f.price(limit.price.price), shop: limit.price.shopName, when: limit.price.seenAt ? f.relative(limit.price.seenAt) : f.dayMonth(limit.price.seenOn) })}</p>
        <p>
          {t(idea.sellFrom === 'secondHand' ? 'usaIdeas.sellUsed' : idea.sellLessPct > 0 ? 'usaIdeas.sellLess' : 'usaIdeas.sell', { price: f.price(idea.sellFor), pct: f.pct(idea.sellLessPct, 0) })}
          {' · '}
          {t('budget.breakEven', { price: f.price(idea.breakEven) })}
        </p>
        <p className="text-muted">{t('usaIdeas.arrives', { from: f.dayMonth(idea.arrives.from), to: f.dayMonth(idea.arrives.to) })}</p>
      </div>
      <dl className="grid gap-x-4 gap-y-2 text-sm sm:grid-cols-[6rem_minmax(0,1fr)]">
        <dt className="font-semibold text-warn">{t('niche.against')}</dt>
        <dd>
          <ul className="space-y-1">
            {idea.against.map((x) => (
              <li key={x}>{x}</li>
            ))}
          </ul>
        </dd>
      </dl>
      <SecondHandLines value={idea.secondHand} onlyKnown />
      {idea.judgeOn && <p className="text-sm text-muted">{t('usaIdeas.early', { day: f.dayMonth(idea.judgeOn) })}</p>}
      <p className="text-sm text-muted">
        {offer.shop && usStart ? t('usaIdeas.lowForUsaShops', { day: f.dayNear(today(Date.parse(usStart))) }) : t('usaIdeas.lowForUsa')}
      </p>
      <div className="flex flex-wrap items-center gap-3 border-t border-line pt-4">
        <IdeaCost idea={idea} pieces={pieces} />
        <AddAsPurchase landed={landed} title={limit.name} category={idea.category} pieces={pieces ?? 1} />
        <ExternalLink href={offer.url}>{t('offers.open', { source: offer.sourceName })}</ExternalLink>
        {offer.attribution && <Tag>{offer.attribution}</Tag>}
      </div>
    </article>
  )
}

/** Every part of the landed cost of the idea as it is counted: one piece, or the parcel of a budget line. No second request: the idea carries it. */
function IdeaCost({ idea, pieces }: { idea: ImportIdeaDto; pieces?: number }) {
  const { t } = useI18n()
  const [open, setOpen] = useState(false)
  const { offer } = idea
  return (
    <>
      <Button kind="plain" onClick={() => setOpen(true)}>
        {t('landed.howWeCount')}
      </Button>
      {open && (
        <Dialog title={offer.title} onClose={() => setOpen(false)}>
          <div className="space-y-3">
            {offer.attribution && <p className="text-sm font-medium">{offer.attribution}</p>}
            {pieces !== undefined && <p className="text-sm">{t('usaIdeas.parcel', { pieces })}</p>}
            <LandedBreakdown landed={idea.landed} />
            <p className="text-sm text-muted">{t(offer.shop ? 'usaBoard.noHistory.shops' : 'offers.noHistory')}</p>
          </div>
        </Dialog>
      )}
    </>
  )
}
