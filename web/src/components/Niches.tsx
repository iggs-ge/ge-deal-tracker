import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction } from '../api/hooks'
import type { NicheChoices, NicheDoubt, NicheDto, NicheIdea, NicheSign } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { FACT } from '../lib/finds'
import { PlanButton } from './Resell'
import { useToast } from './toast'
import { SpeedTag } from './Gone'
import { ActionError, Button, ExternalLink, linkClass, Tag } from './ui'

/** The choices that decide whether a sign counts. */
export type SignChoices = Pick<NicheChoices, 'risk' | 'days'>
/** As the server counts it: Careful counts metCareful only, and a season counts when it comes within the days of the customer. */
export const isFor = (x: NicheSign, choices: SignChoices) => (choices.risk === 'careful' ? x.metCareful : x.met) && !(x.code === 'season' && x.days !== null && x.days > choices.days)

export const SIGN: Record<NicheSign['code'], Key> = {
  otherShops: 'niche.sign.otherShops', fewSellers: 'niche.sign.fewSellers', soldOut: 'niche.sign.soldOut', stockFalls: 'niche.sign.stockFalls',
  adsGo: 'niche.sign.adsGo', usedKeeps: 'niche.sign.usedKeeps', season: 'niche.sign.season', lowestRises: 'niche.sign.lowestRises',
  fromUsa: 'niche.sign.fromUsa',
}

/** One sentence for each sign, with its numbers. Never "sells well", never "will". */
export function useSignWords() {
  const { t, f } = useI18n()
  return (x: NicheSign) =>
    t(SIGN[x.code], {
      count: f.num(x.count), of: f.num(x.of), n: x.count,
      amount: x.amount === null ? '' : x.code === 'stockFalls' ? f.num(x.amount) : f.price(x.amount),
      pct: x.percent === null ? '' : f.pct(x.percent, 0), days: x.days ?? 0,
    })
}

export function useDoubtWords() {
  const { t, f } = useI18n()
  return (x: NicheDoubt, first: NicheIdea | undefined) =>
    x === 'buyerCanToo' && first ? t('niche.doubt.buyerCanTooAt', { shop: first.shop, price: f.price(first.price) }) : t(`niche.doubt.${x}`)
}

/** The goods of a niche on the page of finding. */
export function nicheFindPath(niche: NicheDto) {
  const params = new URLSearchParams({ kind: niche.kindCode })
  if (niche.brand) params.set('brand', niche.brand)
  // Conditions are never mixed: without it the page would also show opened and used goods.
  params.set('condition', niche.condition)
  for (const [code, value] of Object.entries(niche.facts)) params.set(FACT + code, value)
  return `/shops/find?${params}`
}

export const nichePath = (key: string) => `/resell/niches/${encodeURIComponent(key)}`

/** For, against, and what one can do about it. `all`: on its own page, with every idea. */
export function NicheCard({ niche, choices, all = false }: { niche: NicheDto; choices: SignChoices; all?: boolean }) {
  const { t, f } = useI18n()
  const sign = useSignWords()
  const doubt = useDoubtWords()
  const pro = niche.signs.filter((x) => isFor(x, choices))
  const later = niche.signs.filter((x) => !isFor(x, choices) && x.from !== null)
  const first = niche.ideas[0]
  const ideas = all ? niche.ideas : niche.ideas.slice(0, 1)
  return (
    <article className="space-y-4 rounded-2xl bg-surface p-5 shadow-card sm:p-6">
      <header className="flex flex-wrap items-start justify-between gap-x-6 gap-y-2">
        <div className="min-w-0 space-y-1">
          <h3 className="text-lg leading-snug font-semibold break-words">
            {all ? niche.name : (
              <Link to={nichePath(niche.key)} className="hover:text-link">
                {niche.name}
              </Link>
            )}
          </h3>
          <SpeedTag speed={niche.speed} />
          <p className="text-sm text-muted">
            <Link to={nicheFindPath(niche)} className={linkClass}>
              {t('niche.goods', { n: niche.goods, count: f.num(niche.goods), sellers: niche.sellers })}
            </Link>
            {niche.followed && <span> · {t('niche.following')}</span>}
          </p>
        </div>
        {niche.begin !== null && (
          <p className="sm:text-right">
            <span className="block text-sm text-muted">{t('niche.toBegin')}</span>
            <span className="text-xl font-semibold tabular-nums">{f.price(niche.begin)}</span>
            {niche.beginCount > 1 && <span className="block text-sm text-muted">{t('niche.beginCount', { n: niche.beginCount })}</span>}
          </p>
        )}
      </header>

      <dl className="grid gap-x-4 gap-y-2 text-sm sm:grid-cols-[6rem_minmax(0,1fr)]">
        {pro.length > 0 && (
          <>
            <dt className="font-semibold text-good">{t('niche.for')}</dt>
            <dd>
              <ul className="space-y-1">
                {pro.map((x) => (
                  <li key={x.code}>{sign(x)}</li>
                ))}
              </ul>
            </dd>
          </>
        )}
        {niche.against.length > 0 && (
          <>
            <dt className="font-semibold text-warn">{t('niche.against')}</dt>
            <dd>
              <ul className="space-y-1">
                {niche.against.map((x) => (
                  <li key={x}>{doubt(x, first)}</li>
                ))}
              </ul>
            </dd>
          </>
        )}
        {later.length > 0 && (
          <>
            <dt className="font-semibold text-muted">{t('niche.later')}</dt>
            <dd className="text-muted">
              <ul className="space-y-1">
                {later.map((x) => (
                  <li key={x.code}>{t('niche.from', { sign: t(`niche.name.${x.code}`), day: f.dayMonth(x.from!) })}</li>
                ))}
              </ul>
            </dd>
          </>
        )}
      </dl>

      {ideas.length > 0 ? (
        <div className="space-y-3 border-t border-line pt-4">
          <h4 className="text-sm font-semibold">{all ? t('niche.ideas', { n: niche.ideas.length }) : t('niche.beginWith')}</h4>
          <ul className="space-y-4">
            {ideas.map((x) => (
              <li key={x.productId}>
                <Idea idea={x} niche={niche} />
              </li>
            ))}
          </ul>
          {!all && niche.ideas.length > 1 && (
            <Link to={nichePath(niche.key)} className={`text-sm ${linkClass}`}>
              {t('niche.moreIdeas', { n: niche.ideas.length - 1 })}
            </Link>
          )}
        </div>
      ) : (
        <div className="space-y-1 border-t border-line pt-4 text-sm">
          <h4 className="font-semibold">{t('niche.mayPay')}</h4>
          <p>{niche.mostToPay !== null && niche.lowest !== null ? t('niche.mayPayText', { lowest: f.price(niche.lowest), most: f.price(niche.mostToPay) }) : t('niche.cannotSay')}</p>
        </div>
      )}

      {niche.links.length > 0 && (
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
          <span className="text-muted">{t(niche.ideas.length > 0 ? 'niche.alsoLook' : 'niche.lookYourself')}</span>
          {niche.links.slice(0, all ? undefined : 3).map((x) => (
            <ExternalLink key={x.host} href={x.link}>
              {x.host}
            </ExternalLink>
          ))}
          {niche.ideas.length === 0 && (
            <Link to={`/shops/add?q=${encodeURIComponent(niche.name)}`} className={linkClass}>
              {t('niche.typePrice')}
            </Link>
          )}
        </div>
      )}
      <Marks niche={niche} />
    </article>
  )
}

/** One thing that can be bought now. All sums come from the server. */
function Idea({ idea, niche }: { idea: NicheIdea; niche: NicheDto }) {
  const { t, f } = useI18n()
  return (
    <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-2 text-sm">
      <div className="min-w-0 space-y-0.5">
        <p>
          <Link to={`/shops/products/${idea.productId}`} className="font-medium hover:text-link">
            {idea.title}
          </Link>
          <span className="text-muted"> · {t('niche.at', { price: f.price(idea.price), shop: idea.shop })}</span>
        </p>
        <p>{ideaReference(idea, { t, f })}</p>
        <p className="text-muted">{t('niche.leavesNothing', { price: f.price(idea.leavesNothing) })}</p>
      </div>
      <PlanButton
        productId={idea.productId}
        name={idea.title}
        kind={niche.kindCode}
        price={idea.price}
        shopName={idea.shop}
        evidence={{ code: idea.reason, amountGel: idea.reference, source: idea.referenceShop, day: idea.day ?? null, until: idea.until ?? null, niche: niche.key }}
      />
    </div>
  )
}

/** Says "asks" only for another shop. The old price of the same shop is in the past: it sells cheaper there now. */
function ideaReference(idea: NicheIdea, { t, f }: ReturnType<typeof useI18n>) {
  const values = { price: f.price(idea.reference), shop: idea.referenceShop ?? idea.shop, now: f.price(idea.price), left: f.price(idea.leftOver) }
  if (idea.reason === 'ownHistory') return idea.day && idea.until ? t('niche.askedDays', { ...values, day: f.dayMonth(idea.day), until: f.dayMonth(idea.until) }) : t('niche.asked', values)
  return t(idea.reason === 'otherShop' && idea.referenceShop && idea.referenceShop !== idea.shop ? 'niche.othersAsk' : 'niche.wasBefore', values)
}

/** Follow, hide, and back. Hiding is for good, so it can be taken back at once. */
function Marks({ niche }: { niche: NicheDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const mark = useAction((action: 'follow' | 'unfollow' | 'hide' | 'show') => api.post(`${nichePath(niche.key)}/${action}`, {}))
  return (
    <div className="flex flex-wrap items-center gap-2 border-t border-line pt-4">
      {niche.hidden ? (
        <Button onClick={() => mark.mutate('show', { onSuccess: () => toast({ text: t('niche.shown') }) })}>{t('niche.show')}</Button>
      ) : (
        <>
          <Button aria-pressed={niche.followed} onClick={() => mark.mutate(niche.followed ? 'unfollow' : 'follow', { onSuccess: () => toast({ text: t(niche.followed ? 'niche.unfollowed' : 'niche.followedText') }) })}>
            {t(niche.followed ? 'niche.unfollow' : 'niche.follow')}
          </Button>
          <Button kind="plain" onClick={() => mark.mutate('hide', { onSuccess: () => toast({ text: t('niche.hiddenText'), actions: [{ label: t('common.undo'), run: () => mark.mutate('show') }] }) })}>
            {t('niche.hide')}
          </Button>
        </>
      )}
      {niche.condition !== 'new' && <Tag>{t(`cond.${niche.condition}`)}</Tag>}
      <ActionError error={mark.error} />
    </div>
  )
}
