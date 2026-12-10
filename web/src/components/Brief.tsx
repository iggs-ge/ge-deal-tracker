import type { ReactNode } from 'react'
import { Link } from 'react-router'
import type { BriefDto, BriefHoldingDto, BriefJudgedDto, BriefNicheDto, NicheState } from '../api/types'
import { useI18n } from '../i18n'
import { withLariSign } from '../lib/format'
import { linkClass } from './ui'

/** Our own usual price judges 14 days after the first price that we read (BriefService.cs). */
const DAYS_TO_JUDGE = 14

function addDays(day: string, n: number) {
  const date = new Date(`${day}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + n)
  return date.toISOString().slice(0, 10)
}

/**
 * The money brief (docs/PLAN_0.9.md, section 8). It only puts together what other pages say, with their words, and adds no judgement. Home shows
 * "Look at these" from it (Today.tsx).
 */
export function Brief({ brief }: { brief: BriefDto }) {
  const { t, f } = useI18n()
  if (brief.empty)
    return (
      <div className="space-y-2">
        <p>{t('brief.empty', { day: f.dayMonth(brief.since) })}</p>
        {brief.season && (
          <Part title={t('brief.season')}>
            <li>
              <SeasonLine brief={brief} />
            </li>
          </Part>
        )}
      </div>
    )
  return (
    <div className="space-y-5">
      <p className="text-sm text-muted">{t(brief.period === 'week' ? 'brief.sinceWeek' : 'brief.since', { day: f.dayMonth(brief.since) })}</p>
      {brief.chances.length > 0 && (
        <Part
          title={t('brief.chances', { money: f.price(brief.money), n: brief.chances.length + brief.moreChances })}
          action={<Link to="/resell/budget" className={`inline-flex min-h-6 items-center ${linkClass}`}>{t('budget.title')}</Link>}
        >
          {brief.chances.map((x) => (
            <li key={x.productId}>
              <Link to={`/shops/products/${x.productId}`} className="inline-flex min-h-6 items-center font-medium hover:text-link">
                {x.title}
              </Link>
              <span className="block text-sm text-muted">
                {t(x.costsSet ? 'brief.chance' : 'brief.chanceBefore', { price: f.price(x.price), shop: x.shop, left: f.price(x.leftOver), sell: f.price(x.sell) })}
              </span>
              {x.doubt && <span className="block text-sm text-muted">{x.doubt.code === 'priceOld' ? t('doubt.priceOld', { n: x.doubt.days ?? 0 }) : t(`doubt.${x.doubt.code}`)}</span>}
            </li>
          ))}
          {brief.moreChances > 0 && (
            <li className="text-sm">
              <Link to="/resell/budget" className={`inline-flex min-h-6 items-center ${linkClass}`}>
                {t('brief.moreChances', { n: brief.moreChances })}
              </Link>
            </li>
          )}
        </Part>
      )}
      {brief.holdings.length > 0 && (
        <Part title={t('brief.holdings', { n: brief.holdings.length })}>
          {brief.holdings.map((x) => (
            <li key={x.flipId}>
              <Link to={`/resell/purchases#flip-${x.flipId}`} className="inline-flex min-h-6 items-center font-medium hover:text-link">
                {x.title}
              </Link>
              <span className="block text-sm">
                <HoldingFact holding={x} />
              </span>
            </li>
          ))}
        </Part>
      )}
      {brief.niches.length > 0 && (
        <Part title={t('brief.niches', { n: brief.niches.length })}>
          {brief.niches.map((x) => (
            <li key={x.key}>
              <Link to={`/resell/niches/${encodeURIComponent(x.key)}`} className="inline-flex min-h-6 items-center font-medium hover:text-link">
                {x.name}
              </Link>
              <span className="block text-sm">
                <NicheChange niche={x} since={brief.since} />
              </span>
            </li>
          ))}
        </Part>
      )}
      {brief.list.length > 0 && (
        <Part title={t('brief.list', { n: brief.list.length })} action={<Link to="/my-list" className={`inline-flex min-h-6 items-center ${linkClass}`}>{t('home.openMyList')}</Link>}>
          {brief.list.map((x) => {
            const [name, ...rest] = withLariSign(x.text).split('\n')
            return (
              <li key={x.alertId}>
                {x.shopProductId === null ? (
                  <span className="font-medium">{name}</span>
                ) : (
                  <Link to={`/shops/products/${x.shopProductId}`} className="inline-flex min-h-6 items-center font-medium hover:text-link">
                    {name}
                  </Link>
                )}
                {rest[0] && <span className="block text-sm">{rest[0]}</span>}
              </li>
            )
          })}
        </Part>
      )}
      {brief.judgedToday.length > 0 && (
        <Part title={t('brief.judged')}>
          {brief.judgedToday.map((x) => (
            <li key={`${x.what}-${x.sign}-${x.day}`}>
              <JudgedLine judged={x} />
            </li>
          ))}
        </Part>
      )}
      {brief.stopped > 0 && (
        <Part title={t('brief.stopped', { n: brief.stopped })} action={<Link to="/settings/sites" className={`inline-flex min-h-6 items-center ${linkClass}`}>{t('brief.sites')}</Link>}>
          <li>
            {brief.stopped > brief.stoppedNames.length
              ? t('brief.stoppedMore', { names: brief.stoppedNames.join(', '), n: brief.stopped - brief.stoppedNames.length })
              : t('brief.stoppedNames', { names: brief.stoppedNames.join(', ') })}
          </li>
        </Part>
      )}
      {brief.season && (
        <Part title={t('brief.season')}>
          <li>
            <SeasonLine brief={brief} />
          </li>
        </Part>
      )}
    </div>
  )
}

function Part({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) {
  return (
    <section className="grid gap-x-6 gap-y-1 sm:grid-cols-[14rem_minmax(0,1fr)]">
      <h3 className="font-semibold">
        {title}
        {action && <span className="ml-3 text-sm font-normal">{action}</span>}
      </h3>
      <ul className="space-y-2">{children}</ul>
    </section>
  )
}

/** The words of "Hold or sell" (hold.* of the page of purchases). */
export function HoldingFact({ holding: x }: { holding: BriefHoldingDto }) {
  const { t, f } = useI18n()
  if (x.hold.daysLeft !== null && x.hold.daysLeft < 0 && x.sellBy) return t('hold.past', { day: f.day(x.sellBy), money: f.price(x.hold.tiedUpLeft), n: x.hold.daysHeld })
  if (x.hold.belowLine && x.shopNow)
    return t('hold.below', { price: f.price(x.shopNow.price), shop: x.shopNow.shopName, breakEven: f.price(x.breakEvenGel), bought: f.price(x.hold.boughtDayPrice) })
  return t('hold.falling', { from: f.price(x.hold.from ?? 0), to: f.price(x.hold.to ?? 0) })
}

function NicheChange({ niche: x, since }: { niche: BriefNicheDto; since: string }) {
  const { t, f } = useI18n()
  const group = (state: NicheState | null) => t(`brief.group.${state ?? 'none'}`)
  const parts = [
    ...(x.was !== x.now ? [t('brief.moved', { was: group(x.was), now: group(x.now) })] : []),
    ...x.gained.map((s) => t('brief.gained', { sign: t(`niche.name.${s}`), day: f.dayMonth(since) })),
    ...x.lost.map((s) => t('brief.lost', { sign: t(`niche.name.${s}`) })),
  ]
  return parts.join('; ')
}

function JudgedLine({ judged: x }: { judged: BriefJudgedDto }) {
  const { t, f } = useI18n()
  if (x.what === 'ownUsual') return t('brief.judged.ownUsual', { day: f.dayMonth(addDays(x.day, -DAYS_TO_JUDGE)) })
  if (x.what === 'pricechekAll') return t('brief.judged.pricechekAll')
  return t('brief.judged.nicheSign', { sign: x.sign ? t(`niche.name.${x.sign}`) : '', n: x.niches })
}

function SeasonLine({ brief }: { brief: BriefDto }) {
  const { t, f } = useI18n()
  const s = brief.season!
  return t(s.buyNow ? 'brief.seasonLow' : 'brief.seasonHigh', {
    kind: s.season.kindName, lowest: f.month(s.season.lowest), highest: f.month(s.season.highest), pct: f.pct(s.season.pct), years: s.season.years,
  })
}
