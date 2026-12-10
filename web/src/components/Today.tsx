import { useId, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useBrief, useDashboardToday } from '../api/hooks'
import type { BriefDto, DashboardTodayDto } from '../api/types'
import { useI18n } from '../i18n'
import { today, withLariSign } from '../lib/format'
import { HoldingFact } from './Brief'
import { useDoubtWords } from './Resell'
import { linkClass, Loaded, RowList, Section, StatTile, Tag } from './ui'

/** The code of the tiles among the blocks of Home (ShopSettings.Glance). */
export const GLANCE = 'glance'
/** The job that finds changes runs every 30 minutes: 2 hours means that it stopped or fails (docs/PLAN_0.12.md, section 5.2). */
const LATE_AFTER = 2 * 3_600_000
export const isLate = (asOf: string) => Date.now() - Date.parse(asOf) > LATE_AFTER
/** "Look at these" holds so many rows. */
const MOST_LOOKS = 5

/** Words in place of a number ("Nothing tracked yet") are smaller than a number, so that they fit two tiles in a row on a phone. */
const Words = ({ children }: { children: ReactNode }) => <span className="block text-lg leading-snug">{children}</span>

/** "▼ 1 down": the arrow wears the direction colour, the words stay ink (DESIGN.md, The Direction Is Not a Verdict Rule). */
export function Arrow({ down, children }: { down: boolean; children: ReactNode }) {
  return (
    <span className="whitespace-nowrap">
      <span aria-hidden="true" className={down ? 'text-down' : 'text-up'}>
        {down ? '▼' : '▲'}
      </span>{' '}
      {children}
    </span>
  )
}

/** "as of 14:30" today, "as of 7 Dec 2026, 14:30" on another day. */
export function useAsOf() {
  const { t, f } = useI18n()
  return (time: string) => t('tile.asOf', { time: today(Date.parse(time)) === today() ? f.time(Date.parse(time)) : f.dateTime(time) })
}

/** The four tiles of Home: what should I look at today (docs/PLAN_0.12.md, section 5.2). Each is a link, and each number is the number of rows it opens. */
export function Glance() {
  const { t } = useI18n()
  const id = useId()
  const answer = useDashboardToday()
  return (
    <section aria-labelledby={id}>
      <h2 id={id} className="sr-only">
        {t('home.glance')}
      </h2>
      <Loaded query={answer} rows={1}>
        {(data) => (
          <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
            <li className="grid">
              <ChangesTile data={data} />
            </li>
            <li className="grid">
              <ListTile data={data} />
            </li>
            <li className="grid">
              <MoneyTile data={data} />
            </li>
            <li className="grid">
              <SitesTile data={data} />
            </li>
          </ul>
        )}
      </Loaded>
    </section>
  )
}

/** Found, not made: a site is read every 3 to 6 days, so a change found today may be days old. Shop offers starting or ending are counted apart. */
function ChangesTile({ data: { changes } }: { data: DashboardTodayDto }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  const count = changes.down + changes.up
  const offers = changes.offers > 0 && t('tile.offers', { n: changes.offers, count: f.num(changes.offers) })
  const late = changes.asOf !== null && isLate(changes.asOf)
  return (
    <StatTile
      label={t('tile.changes')}
      to="/dashboards/changes?days=1"
      value={changes.asOf === null ? <Words>{t('tile.changesNotYet')}</Words> : count === 0 ? <Words>{t('tile.changesNone')}</Words> : f.num(count)}
      change={
        changes.asOf === null ? (
          <span className="text-sm">{t('tile.changesNotYetNote')}</span>
        ) : (
          (count > 0 || offers) && (
            <span className="text-sm">
              {count > 0 && (
                <>
                  <Arrow down>{t('tile.down', { count: f.num(changes.down) })}</Arrow> · <Arrow down={false}>{t('tile.up', { count: f.num(changes.up) })}</Arrow>
                  {offers && ' · '}
                </>
              )}
              {offers}
            </span>
          )
        )
      }
      age={changes.asOf !== null && (late ? <Tag tone="warn">{t('tile.changesLate', { time: f.time(Date.parse(changes.asOf)) })}</Tag> : asOf(changes.asOf))}
    />
  )
}

function ListTile({ data: { myList, at } }: { data: DashboardTodayDto }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  const empty = myList.tracked === 0
  return (
    <StatTile
      label={t('nav.myList')}
      to="/my-list"
      value={empty ? <Words>{t('tile.nothingTracked')}</Words> : t('tile.cheaper', { count: f.num(myList.cheaper) })}
      change={
        <span className="text-sm">
          {empty
            ? t('tile.trackHint')
            : [t('tile.tracked', { count: f.num(myList.tracked) }), myList.reached > 0 && t('tile.reached', { count: f.num(myList.reached) })].filter(Boolean).join(' · ')}
        </span>
      }
      age={asOf(at)}
    />
  )
}

/** What is tied up and what came of what was sold. Plans are in neither (they are not bought). */
function MoneyTile({ data: { money, at } }: { data: DashboardTodayDto }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  const empty = money.open === 0 && money.sold === 0
  return (
    <StatTile
      label={t('tile.money')}
      to="/dashboards/money"
      value={empty ? <Words>{t('tile.nothingBought')}</Words> : f.price(money.tiedUp)}
      change={
        <span className="text-sm">
          {empty
            ? t('tile.moneyHint')
            : [money.open > 0 ? t('tile.inOpen', { n: money.open, count: f.num(money.open) }) : t('tile.noneOpen'), (money.sold > 0 || money.result !== 0) && t('tile.result', { money: f.signedPrice(money.result) })]
                .filter(Boolean)
                .join(' · ')}
        </span>
      }
      age={asOf(at)}
    />
  )
}

/** Sites that need a fix, and apart from them the new sites that wait for a decision: nothing is broken there (docs/PLAN_0.12.md, section 5.1). */
function SitesTile({ data: { data, at } }: { data: DashboardTodayDto }) {
  const { t, f } = useI18n()
  const asOf = useAsOf()
  return (
    <StatTile
      label={t('tile.sites')}
      to="/dashboards/data?show=needsFix"
      value={data.needFix === 0 ? <Words>{t('tile.sitesFine')}</Words> : f.num(data.needFix)}
      change={data.needFix > 0 && <span className="text-sm">{t('tile.sitesNew', { count: f.num(data.newSinceYesterday) })}</span>}
      more={
        data.toDecide > 0 && (
          <Link to="/dashboards/data?show=toDecide" className={`inline-flex min-h-6 items-center ${linkClass}`}>
            {t('tile.toDecide', { n: data.toDecide, count: f.num(data.toDecide) })}
          </Link>
        )
      }
      age={asOf(at)}
    />
  )
}

/**
 * Made from the money brief of the day, in its place on Home (docs/PLAN_0.12.md, section 5.2): messages of My list, then what he holds below its
 * line or past its day, then new chances. At most 5 rows, each with why it is here. The rest of the brief stays on its page.
 */
export function LookAtThese() {
  const { t, f } = useI18n()
  const brief = useBrief('day')
  return (
    <Section
      title={t('home.look')}
      hint={brief.data && t('home.lookMade', { when: f.relative(brief.data.madeAt) })}
      actions={
        <Link to="/brief" className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
          {t('home.lookAll')}
        </Link>
      }
    >
      <Loaded query={brief} rows={2}>
        {(data) => {
          const rows = data.empty ? [] : looks(data).slice(0, MOST_LOOKS)
          return rows.length === 0 ? <p className="text-muted">{t('home.lookNone')}</p> : <RowList>{rows}</RowList>
        }}
      </Loaded>
    </Section>
  )
}

function looks(brief: BriefDto): ReactNode[] {
  return [
    ...brief.list.map((x) => {
      const [name, ...rest] = withLariSign(x.text).split('\n')
      return <Look key={`list-${x.alertId}`} why="look.list" name={name} to={x.shopProductId === null ? null : `/shops/products/${x.shopProductId}`} reason={rest[0]} />
    }),
    ...brief.holdings.map((x) => <Look key={`hold-${x.flipId}`} why="look.holding" name={x.title} to={`/resell/purchases#flip-${x.flipId}`} reason={<HoldingFact holding={x} />} />),
    ...brief.chances.map((x) => <ChanceLook key={`chance-${x.productId}`} chance={x} />),
  ]
}

function ChanceLook({ chance: x }: { chance: BriefDto['chances'][number] }) {
  const { t, f } = useI18n()
  const doubt = useDoubtWords()
  return (
    <Look
      why="look.chance"
      name={x.title}
      to={`/shops/products/${x.productId}`}
      reason={
        <>
          {t(x.costsSet ? 'brief.chance' : 'brief.chanceBefore', { price: f.price(x.price), shop: x.shop, left: f.price(x.leftOver), sell: f.price(x.sell) })}
          {/* As on the brief: an old price says how old it is. */}
          {x.doubt && <span className="block text-muted">{doubt(x.doubt)}</span>}
        </>
      }
    />
  )
}

function Look({ why, name, to, reason }: { why: 'look.list' | 'look.holding' | 'look.chance'; name: string; to: string | null; reason: ReactNode }) {
  const { t } = useI18n()
  return (
    <li className="px-4 py-3 sm:px-5">
      <p className="text-caption text-muted">{t(why)}</p>
      <h3 className="font-medium break-words">
        {to === null ? (
          name
        ) : (
          <Link to={to} className="inline-flex min-h-6 items-center hover:text-link">
            {name}
          </Link>
        )}
      </h3>
      {reason && <p className="text-sm">{reason}</p>}
    </li>
  )
}
