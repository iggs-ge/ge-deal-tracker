import { createContext, useContext, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useShops } from '../api/hooks'
import type { AlertDto, ShopCondition, ShopFact, ShopFactCode, ShopLineDto, ShopPriceDto, ShopReadingDto, ShopSection, ShopVerdict } from '../api/types'
import { useI18n } from '../i18n'
import { withLariSign } from '../lib/format'
import { isWebUrl } from '../lib/listing'
import { daysSince } from '../lib/shops'
import { Age, Meta, useAgeWords } from './domain'
import type { IconName } from './icons'
import { TrackButton } from './TellMeDialog'
import { ExternalLink, linkClass, Notice, RowList, Tag, type Tone } from './ui'

/**
 * Three things can be true about a price, and no screen mixes them: what we saw, what other shops ask, and what the shop says
 * (docs/PRODUCT_SHOPS.md, section 4).
 */
export type Voice = 'question' | 'saw' | 'others' | 'says'

const VOICES: Record<ShopFactCode, Voice> = {
  checkShop: 'question', checkUsual: 'question', checkEarlier: 'question', farFromKind: 'question',
  belowUsual: 'saw', usual: 'saw', lowestSeen: 'saw', sawFall: 'saw', raisedBefore: 'saw', sinceDay: 'saw', alreadyReduced: 'saw', offerEnded: 'saw',
  cheaperAt: 'others', cheaperNotInSize: 'others', belowShops: 'others', cheapestOf: 'others', unitBelowKind: 'others', doubtfulOther: 'others',
  earlierOnPricechek: 'others', shopSays: 'says',
}

export const factsOf = (price: ShopPriceDto, voice: Voice) => price.facts.filter((x) => VOICES[x.code] === voice)

/**
 * Worth a line in a list. "It was already reduced" would stand in all of them. A lower price that is a question comes first: it is in no other
 * line and in no order.
 */
const IN_LISTS: ShopFactCode[] = ['farFromKind', 'checkShop', 'checkUsual', 'checkEarlier', 'doubtfulOther', 'cheaperAt', 'cheaperNotInSize', 'belowUsual', 'belowShops', 'lowestSeen', 'sawFall', 'raisedBefore', 'earlierOnPricechek', 'cheapestOf', 'unitBelowKind', 'offerEnded']
const FACTS_IN_LISTS = 2

type Titled = Pick<ShopLineDto, 'name' | 'ownWords'> & { title: string | null }

/** All sentences about prices in shops. */
export function useShopWords() {
  const { t, f } = useI18n()
  const shops = useShops().data?.shops
  const shopName = (code: string) => shops?.find((s) => s.code === code)?.name ?? code
  const per = (unit: string | null) => (unit === 'l' || unit === 'kg' || unit === 'm2' ? t(`unit.${unit}`) : t('unit.piece'))
  const ages = useAgeWords()
  const seen = ages.seen

  /** "3 minutes ago", "today at 01:12", "yesterday", "5 days ago". The time only where the app read the price itself. */
  const age = (price: Pick<ShopPriceDto, 'seenOn' | 'seenAt'>, now = Date.now()) => ages.age(price.seenOn, price.seenAt, now)

  return {
    shopName,
    /** Below a name that is made of facts, when it says more. Walnuts and tomatoes are both "Fruit and vegetables". */
    title: ({ name, title, ownWords }: Titled) => (title === null || title === name ? null : t(ownWords ? 'typed.youWrote' : 'listing.siteTitle', { title })),
    /** "litre" */
    per,
    seen,
    age,
    unitPrice: (price: number, unit: string | null) => t('shop.perUnit', { price: f.price(price), unit: per(unit) }),
    /** "for 1 m²". Nothing for one piece. */
    priceFor: (price: Pick<ShopPriceDto, 'priceFor'>) => (price.priceFor === 'piece' ? '' : t(`priceFor.short.${price.priceFor}`)),
    /** Where the price counts. The name of the shop stands before it, or is inside it. */
    place: (price: ShopPriceDto) => (price.savedOn ? t('place.saved', { day: f.dayMonth(price.savedOn) }) : t(`place.${price.place}`)),
    fact(x: ShopFact, price: ShopPriceDto) {
      const values = {
        price: x.price === null ? '' : f.price(x.price),
        pct: x.percent === null ? '' : f.pct(x.percent, 0),
        n: x.count ?? 0,
        day: x.day === null ? '' : f.dayMonth(x.day),
        shop: x.shop === null ? '' : shopName(x.shop),
        unit: per(x.unit ?? price.unit),
      }
      return t(x.code === 'sinceDay' && price.verdict === 'tooEarly' ? 'fact.knownSince' : x.code === 'farFromKind' && x.unit ? 'fact.farFromKindUnit' : `fact.${x.code}`, values)
    },
  }
}

const verdictTone: Record<ShopVerdict, Tone> = { goodPrice: 'good', checkFirst: 'warn', cheaperElsewhere: 'neutral', lowestSeen: 'neutral', aboveUsual: 'neutral', normal: 'neutral', tooEarly: 'neutral' }
const verdictIcon: Partial<Record<ShopVerdict, IconName>> = { tooEarly: 'clock', cheaperElsewhere: 'forward', aboveUsual: 'up' }

const EARLY_DAYS = 14
const plusDays = (day: string, days: number) => new Date(Date.parse(`${day}T00:00:00Z`) + days * 86_400_000).toISOString().slice(0, 10)

/**
 * "Too early to say" names its day: the later of the day the app can judge any price and 14 days after this price was first seen (the rule of
 * BudgetService and ChanceService). Null when that day has passed: then too few looks hold it back, and nobody knows when.
 */
export function judgeDay(price: Pick<ShopPriceDto, 'facts'>, judgeFrom: string | null) {
  const since = price.facts.find((x) => x.code === 'sinceDay' || x.code === 'alreadyReduced')?.day
  const days = [judgeFrom, since ? plusDays(since, EARLY_DAYS) : null].filter((x): x is string => x !== null)
  const day = days.toSorted().at(-1)
  return day && daysSince(day) < 0 ? day : null
}

/** Our answer. A price that does not count has none, and then this says why. */
export function ShopVerdictTag({ price }: { price: ShopPriceDto }) {
  const { t, f } = useI18n()
  const judgeFrom = useShops().data?.reading.judgeFrom ?? null
  if (price.verdict) {
    const from = price.verdict === 'tooEarly' ? judgeDay(price, judgeFrom) : null
    return (
      <Tag tone={verdictTone[price.verdict]} icon={verdictIcon[price.verdict]}>
        <span>{t(`shopVerdict.${price.verdict}`)}</span>
        {from && <span>{t('shopVerdict.from', { day: f.dayMonth(from) })}</span>}
      </Tag>
    )
  }
  return <Tag icon="clock">{price.state === 'soldOut' ? t('shopState.soldOut', { shop: price.shopName }) : price.state === 'ended' ? t('shopState.ended') : price.state === 'gone' ? t('shopState.gone', { day: f.dayMonth(price.goneOn!) }) : t('shopState.old', { day: f.dayMonth(price.seenOn) })}</Tag>
}

export function ShopTitle({ of }: { of: Titled }) {
  const title = useShopWords().title(of)
  return title && <p className="line-clamp-2 text-sm break-words text-muted">{title}</p>
}

/** The title as the site writes it. In lists without more words: that it is from there is said by its letters. */
export function SiteTitle({ of }: { of: Titled }) {
  if (of.ownWords) return <ShopTitle of={of} />
  return of.title && of.title !== of.name && <p lang={languageOf(of.title)} className="truncate text-sm text-muted">{of.title}</p>
}
const languageOf = (title: string) => (/[ა-ჿ]/.test(title) ? 'ka' : undefined)

/** Only what the shop says. Never in red, never crossed out. */
export function ShopSays({ price }: { price: ShopPriceDto }) {
  const { t } = useI18n()
  const words = useShopWords()
  return [
    ...factsOf(price, 'says').map((x) => (
      <p key={x.code} className="text-sm text-muted">
        {words.fact(x, price)}
      </p>
    )),
    price.oldNotShown && (
      <p key="oldNotShown" className="text-sm text-muted">
        {t('shop.oldNotShown')}
      </p>
    ),
  ]
}

/** It says where it leads. */
export function ShopLink({ price, button }: { price: Pick<ShopPriceDto, 'url' | 'linkTo'>; button?: boolean }) {
  const { t } = useI18n()
  if (price.url === null || price.linkTo === 'none') return null
  return (
    <ExternalLink href={price.url} button={button}>
      {t(`shopLink.${price.linkTo}`)}
    </ExternalLink>
  )
}

/** What is said once above a list, and then in no row. */
const SaidAbove = createContext({ early: false, branches: false, titles: new Set<string>(), full: true, kinds: false })

/** Shop, where its price counts, last day, and how old our look is. */
export function ShopFacts({ price, link = false }: { price: ShopPriceDto; link?: boolean }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const { branches } = useContext(SaidAbove)
  return (
    <Meta
      items={[
        <span key="shop" className="font-medium text-ink">
          {price.shopName}
        </span>,
        price.place !== 'chainOffer' && words.place(price),
        price.offerUntil && price.state !== 'ended' && t('shop.until', { day: f.dayMonth(price.offerUntil) }),
        !price.savedOn && <Age key="age" day={price.seenOn} at={price.seenAt} />,
        price.stock === 'low' && price.current && t('shop.low'),
        price.privateUse && t('shop.privateUse'),
        // A whole sentence, so it stands last.
        price.place === 'chainOffer' && !branches && words.place(price),
        link && <ShopLink key="link" price={price} />,
      ]}
    />
  )
}

export function ShopPriceLine({ line, byUnit = false }: { line: ShopLineDto; byUnit?: boolean }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const { early, titles, full, kinds } = useContext(SaidAbove)
  const { price } = line
  // Seven hundred times "New Year decoration" says nothing. The title on the site does.
  const byTitle = titles.has(line.name)
  const facts = IN_LISTS.flatMap((code) => price.facts.filter((x) => x.code === code)).slice(0, FACTS_IN_LISTS)
  return (
    <div className={`grid grid-cols-[minmax(0,1fr)_auto] gap-x-5 px-4 py-3.5 sm:px-5 ${price.current ? '' : 'text-muted'}`}>
      <div className="min-w-0 space-y-0.5">
        <h3 className="leading-snug font-semibold break-words">
          <Link to={line.listingId !== null ? `/listings/${line.listingId}` : `/shops/products/${line.productId}`} className="hover:text-link">
            {byTitle ? <span lang={languageOf(line.title)}>{line.title}</span> : line.name}
          </Link>
          {/* A name is brand and model; in a list of several kinds the kind says what it is (docs/PLAN_0.12.md, section 6, finding 7). */}
          {kinds && !line.name.startsWith(line.kindName) && <span className="ml-2 text-sm font-normal text-muted">{line.kindName}</span>}
          {line.forWhom && <span className="ml-2 text-sm font-normal text-muted">{t(`whom.for.${line.forWhom}`)}</span>}
          {line.colours > 1 && <span className="ml-2 text-sm font-normal text-muted">{t('shop.colours', { n: line.colours })}</span>}
        </h3>
        <ConditionNote condition={line.condition} sizeSure={line.sizeSure} />
        <ShopFacts price={price} />
        <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 text-sm">
          {/* "Cheaper elsewhere" does not help when it is not there in this size. */}
          {!facts.some((x) => x.code === 'cheaperNotInSize') && !(early && price.verdict === 'tooEarly') && <ShopVerdictTag price={price} />}
          {facts.map((x) => (
            <span key={x.code + x.shop}>{words.fact(x, price)}</span>
          ))}
        </div>
        {full && <ShopSays price={price} />}
        {byTitle ? <p className="text-sm text-muted">{line.name}</p> : full ? <ShopTitle of={line} /> : <SiteTitle of={line} />}
      </div>
      <div className="text-right whitespace-nowrap tabular-nums">
        <p className="text-lg leading-snug font-semibold">
          {line.priceFrom && <span className="text-sm font-normal text-muted">{t('shop.from')} </span>}
          {f.price(price.price)}
        </p>
        {line.askedIn && line.asked !== null && <p className="text-sm text-muted">{t('shop.asked', { amount: f.num(line.asked, 2), currency: line.askedIn })}</p>}
        {words.priceFor(price) && <p className="text-sm text-muted">{words.priceFor(price)}</p>}
        {price.unitPrice !== null && price.priceFor === 'piece' && price.unit !== null && (
          <p className={`text-sm ${byUnit && price.current ? 'font-medium' : 'text-muted'}`}>{words.unitPrice(price.unitPrice, price.unit)}</p>
        )}
        {price.checkSize && <p className="text-sm text-warn">{t('shop.checkSize')}</p>}
        {price.current && line.listingId === null && <TrackButton productId={line.productId} name={line.name} price={price.price} />}
      </div>
    </div>
  )
}

const CONDITION_TONE: Partial<Record<ShopCondition, Tone>> = { copy: 'warn', notSaid: 'warn' }

/** New goods say nothing. All others say what they are, and copies and goods of an unknown condition are never compared. */
export function ConditionNote({ condition, sizeSure = null }: { condition: ShopCondition; sizeSure?: boolean | null }) {
  const { t } = useI18n()
  if (condition === 'new' && sizeSure !== false) return null
  return (
    <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 text-sm">
      {condition !== 'new' && <Tag tone={CONDITION_TONE[condition] ?? 'neutral'}>{t(`cond.${condition}`)}</Tag>}
      {condition !== 'new' && <span className="text-muted">{t(`cond.${condition}.note`)}</span>}
      {sizeSure === false && <span className="text-muted">{t('shop.sizeNotSure')}</span>}
    </div>
  )
}

/** Lines in the order of the server. What cannot be compared stands below, under a heading that says why. */
export function ShopLines({ lines, byUnit = false, noSizeCount = 0, full = false }: { lines: ShopLineDto[]; byUnit?: boolean; noSizeCount?: number; full?: boolean }) {
  const { t } = useI18n()
  const sections = [...new Set(lines.map((x) => x.section))]
  const heading = (section: ShopSection) => (section === 'noSize' ? t('section.noSize', { n: noSizeCount }) : section === 'current' ? '' : t(`section.${section}`))
  const early = lines.length > 1 && lines.every((x) => x.price.verdict === 'tooEarly')
  const branches = [...new Set(lines.filter((x) => x.price.place === 'chainOffer').map((x) => x.price.shopName))]
  const names = lines.map((x) => x.name)
  const titles = new Set(names.filter((x, i) => names.indexOf(x) !== i))
  return (
    <SaidAbove value={{ early, branches: branches.length > 0, titles, full, kinds: new Set(lines.map((x) => x.kind)).size > 1 }}>
    <div className="space-y-6">
      {(early || branches.length > 0) && (
        <div className="max-w-[70ch] space-y-1 text-sm text-muted">
          {early && <p>{t('lines.early')}</p>}
          {branches.length > 0 && <p>{t('lines.branches', { shops: branches.join(', ') })}</p>}
        </div>
      )}
      {sections.map((section) => (
        <section key={section} aria-label={heading(section) || t('section.current')}>
          {heading(section) && <h2 className="mb-2 font-semibold">{heading(section)}</h2>}
          <RowList>
            {lines
              .filter((x) => x.section === section)
              .map((line) => (
                <li key={`${line.productId}-${line.price.itemId}`}>
                  <ShopPriceLine line={line} byUnit={byUnit} />
                </li>
              ))}
          </RowList>
        </section>
      ))}
    </div>
    </SaidAbove>
  )
}

/** Before the first price: whether it comes by itself, or what to do. */
export function NoPricesYet({ reading, children }: { reading: ShopReadingDto; children?: ReactNode }) {
  const { t } = useI18n()
  if (reading.firstDay !== null && reading.on) return null
  return (
    <Notice title={t(reading.on ? 'reading.first' : 'reading.off')}>
      <p>{reading.on ? (reading.running ? t('reading.running', { site: reading.running }) : t('reading.soon')) : t('reading.offText')}</p>
      {children}
    </Notice>
  )
}

/** From when on our own history can judge. Both days are computed, and after a month nobody needs them. */
export function JudgeDates({ reading }: { reading: ShopReadingDto }) {
  const { t, f } = useI18n()
  if (!reading.showDates || reading.firstDay === null || reading.judgeFrom === null) return null
  return <p className="max-w-[70ch] text-sm text-muted">{t(daysSince(reading.judgeFrom) < 0 ? 'reading.dates' : 'reading.datesOver', { first: f.dayMonth(reading.firstDay), judge: f.dayMonth(reading.judgeFrom) })}</p>
}

export function TypePriceLink({ q }: { q?: string }) {
  const { t } = useI18n()
  return (
    <Link to={q ? `/shops/add?q=${encodeURIComponent(q)}` : '/shops/add'} className={linkClass}>
      {t('typed.add')}
    </Link>
  )
}

/** A message about a price, as it was sent. What the price is today stands on the page of the product. */
export function ShopMessage({ alert }: { alert: AlertDto }) {
  const { t } = useI18n()
  // AlertTexts.cs. "Please look again" and "You wanted to look in December" stand before the name.
  const ask = alert.code === 'look' || alert.code === 'month'
  // ShopPrice: sometimes a verdict, then the name, the price, the place, the title on the site and the link.
  const lines = withLariSign(alert.text).split('\n').filter((x) => !isWebUrl(x))
  const verdict = /^(Good price|Check it first)/.test(lines[0]) ? lines[0] : null
  const [name, price, ...rest] = verdict || ask ? lines.slice(1) : lines
  return (
    <>
      <h3 className="font-semibold break-words">
        {alert.code === 'brief' ? (
          // The money brief: the first line of each part, and the whole on its page.
          <Link to="/brief" className="hover:text-link">
            {name}
          </Link>
        ) : alert.flipId != null ? (
          <Link to={`/resell/purchases#flip-${alert.flipId}`} className="hover:text-link">
            {name}
          </Link>
        ) : alert.shopProductId === null ? (
          name
        ) : (
          <Link to={`/shops/products/${alert.shopProductId}`} className="hover:text-link">
            {name}
          </Link>
        )}
      </h3>
      <p>{price}</p>
      {ask && <Tag icon="clock">{lines[0]}</Tag>}
      {alert.code === 'fall' && <Tag tone="good" icon="down">{t('alerts.shopFall')}</Tag>}
      {/* New chances: a new idea that fits the choices of the budget. A difference of asked prices, so no tone of good. */}
      {alert.code === 'chance' && <Tag icon="clock">{t('alerts.chance')}</Tag>}
      {alert.code === 'brief' && <Tag icon="clock">{t('alerts.brief')}</Tag>}
      {/* Hold or sell: about a purchase. Facts, so no tone of good or bad. */}
      {alert.flipId != null && (alert.code === 'breakEven' || alert.code === 'sellBy') && <Tag icon="clock">{t(alert.code === 'breakEven' ? 'alerts.breakEven' : 'alerts.sellBy')}</Tag>}
      {verdict && <Tag tone={verdict.startsWith('Good') ? 'good' : 'warn'}>{verdict.startsWith('Good') ? t('shopVerdict.goodPrice') : verdict}</Tag>}
      {rest.map((x) => (
        <p key={x} className="text-sm break-words text-muted">
          {x}
        </p>
      ))}
    </>
  )
}
