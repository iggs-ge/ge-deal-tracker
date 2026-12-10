import { Fragment, lazy, Suspense, useState } from 'react'
import { Link, Navigate, useLocation } from 'react-router'
import { api } from '../api/client'
import { useDiscover, useResellIdeas, useSaveShopSettings, useSearch, useShopHome, useShopNewYear, useShopPrices, useShops, useShopSearch, useShopSettings } from '../api/hooks'
import type { FlipDto, SearchDto, ShopHomeBlockDto, ShopHomeDto, ShopSettings } from '../api/types'
import { BlockEditor } from '../components/BlockEditor'
import { Meta, Offers } from '../components/domain'
import { IdeaRow } from '../components/Resell'
import { ShopSearch } from '../components/SearchForm'
import { firstPath, isAddress, isNothing, SecondHandResults } from '../components/SecondHandSearch'
import { DidYouMean, hasAnswer, KindTiles, ShopResults } from '../components/ShopKinds'
import { JudgeDates, NoPricesYet, ShopLines } from '../components/shops'
import { TargetLines } from '../components/ShopTargets'
import { TrackSomething } from '../components/TellMeDialog'
import { GLANCE, Glance, LookAtThese } from '../components/Today'
import { UnknownLink } from '../components/UnknownLink'
import { ActionError, Button, ButtonLink, EmptyState, linkClass, Loaded, Notice, Page, RowList, Section, Skeleton } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { priceFilters } from '../lib/priceFilters'
import { ALL_PRICES, ideasQuery, kindPath, newYearKey, partKey, PRICES } from '../lib/shops'
import { useFilterParams } from '../lib/useParams'

/** The block of Data health loads with its page: the health tables and site answers stay out of the first load (docs/PLAN_0.12.md, section 7.5). */
const DataToday = lazy(async () => ({ default: (await import('../components/DataHealth')).DataToday }))

/**
 * "Today": the first question of every customer, then four tiles that answer "what should I look at today", then the blocks he chose, in his order
 * (docs/PLAN_0.12.md, section 5.2). The tiles and "Look at these" have small answers of their own and never wait for the slow answer of the blocks.
 */
export function HomePage() {
  const { t, f } = useI18n()
  const { search: address } = useLocation()
  const { get } = useFilterParams()
  const settings = useShopSettings().data
  const [changing, setChanging] = useState(false)
  const q = get('q').trim()
  // Until 0.6 this was the page of the second-hand deals, and its filters are in bookmarks.
  if (!q && (get('budget') || get('city') || get('size'))) return <Navigate replace to={`/second-hand${address}`} />
  const blocks = q.length <= 1
  return (
    <Page
      title={t('home.today')}
      lead={t('home.todayLead', { day: f.weekDay(today()) })}
      actions={
        blocks &&
        settings && (
          <Button aria-expanded={changing} onClick={() => setChanging(!changing)}>
            {t(changing ? 'home.changeDone' : 'home.change')}
          </Button>
        )
      }
    >
      {blocks && changing && settings && <BlockEditor settings={settings} />}
      <Search q={q} />
      {blocks && <Blocks />}
    </Page>
  )
}

/** One question to both markets. They are two lists, because new and used things are two decisions. */
function Search({ q }: { q: string }) {
  const { t } = useI18n()
  const shops = useShopSearch(q)
  const used = useSearch(q)
  const nothingUsed = used.data !== undefined && isNothing(used.data)
  const nothingNew = shops.data !== undefined && !hasAnswer(shops.data)
  return (
    <>
      {/* With answers from shops Enter never jumps to something second-hand, and never to an offer that only has the words. */}
      <ShopSearch results="/" otherwise={(asked) => api.get<SearchDto>('/search', { q: asked }).then((data) => firstPath(asked, { ...data, listings: [] }), () => null)} />
      {q.length > 1 && <DidYouMean q={q} results="/" />}
      {q.length > 1 &&
        (isAddress(q) ? (
          <Loaded query={used} rows={2}>
            {(data) => (data.link ? <SecondHandResults q={q} data={data} /> : shops.data && hasAnswer(shops.data) ? <ShopResults q={q} data={shops.data} /> : <UnknownLink url={q} />)}
          </Loaded>
        ) : nothingUsed && nothingNew ? (
          <div className="space-y-6">
            <EmptyState
              title={t('search.nothingTitle', { q })}
              action={
                <>
                  <ButtonLink kind="primary" to={`/shops/add?q=${encodeURIComponent(q)}`}>
                    {t('typed.add')}
                  </ButtonLink>
                  <ButtonLink to="/check">{t('home.checkUsed')}</ButtonLink>
                </>
              }
            >
              {t('shopSearch.nothing')}
            </EmptyState>
            <KindTiles />
          </div>
        ) : (
          <div className="space-y-10">
            <Section title={t('shopSearch.inShops')}>
              <Loaded query={shops} rows={2}>
                {(data) => (hasAnswer(data) ? <ShopResults q={q} data={data} /> : <p className="text-muted">{t('shopSearch.noneInShops')}</p>)}
              </Loaded>
            </Section>
            <Section title={t('nav.secondHand')}>
              <Loaded query={used} rows={2}>
                {(data) => (isNothing(data) ? <p className="text-muted">{t('shopSearch.noneUsed')}</p> : <SecondHandResults q={q} data={data} />)}
              </Loaded>
            </Section>
          </div>
        ))}
    </>
  )
}

/** Blocks of Home that show at most so many rows, each with "See all" (docs/PLAN_0.12.md, section 5.2). */
const MOST_ROWS = 5

const fewer = (block: ShopHomeBlockDto): ShopHomeBlockDto => ({
  ...block,
  rows: Math.min(block.rows, MOST_ROWS),
  lines: block.lines.slice(0, MOST_ROWS),
  targets: block.targets.slice(0, MOST_ROWS),
  ideas: block.ideas.slice(0, MOST_ROWS),
  flips: block.flips.slice(0, MOST_ROWS),
})

/** The tiles and "Look at these" ask answers of their own, quicker than /shops/home. */
const isFast = (code: string) => code === GLANCE || code === 'brief'

/**
 * In the order of the settings. The tiles and "Look at these" have fast answers of their own; each other place shows its block of /shops/home, found by
 * its code (and the value of a kind or a saved search), with a skeleton where the first of them stands until it answers. Found, not counted: the server
 * leaves out blocks with nothing to show, sends "brief" as an empty block, and gives "ideas" the money of the niches as its value.
 */
function Blocks() {
  const { t } = useI18n()
  const home = useShopHome()
  const settings = useShopSettings()
  const hasPrices = useShops().data?.shops.some((s) => s.priceCount > 0)
  if (!settings.data) return <Loaded query={settings}>{() => null}</Loaded>
  const data = home.data
  const shown = settings.data.blocks.filter((x) => x.shown)
  const firstSlow = shown.findIndex((x) => !isFast(x.code))
  /** Where the slow part begins: its notes, or its skeleton or error. */
  const slowStart = !data ? (
    <Loaded query={home}>{() => null}</Loaded>
  ) : (
      <>
        <NoPricesYet reading={data.reading} />
        {/* Above the parts: when the choice hides everything, there are none. */}
        {data.filtered && hasPrices && (
          <p className="flex flex-wrap items-baseline gap-x-4 text-sm text-muted">
            {t('mine.onlyHere')} {seeAll(`${ALL_PRICES}&mine=0`, t('mine.all'))} {seeAll('/settings/shops', t('mine.change'))}
          </p>
        )}
      </>
    )
  return (
    <div className="space-y-10">
      {shown.map((x, i) => {
        const key = x.code + (x.value ?? '')
        if (x.code === GLANCE) return <Glance key={key} />
        if (x.code === 'brief') return <LookAtThese key={key} />
        const block = data?.blocks.find((b) => b.code === x.code && (!x.value || b.value === x.value))
        return (
          <Fragment key={key}>
            {i === firstSlow && slowStart}
            {block && <Block block={fewer(block)} home={data!} />}
          </Fragment>
        )
      })}
      {firstSlow === -1 && slowStart}
      {data && data.reading.firstDay === null && <KindTiles />}
      {data && !data.hintClosed && <Hint />}
    </div>
  )
}

const seeAll = (to: string, text: string) => (
  <Link to={to} className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
    {text}
  </Link>
)

function Block({ block, home }: { block: ShopHomeBlockDto; home: ShopHomeDto }) {
  const { t, f } = useI18n()
  switch (block.code) {
    case 'myList':
      return (
        <Section title={t('nav.myList')} actions={block.targets.length > 0 && seeAll('/my-list', t('home.openMyList'))}>
          {block.targets.length > 0 ? (
            <TargetLines targets={block.targets} />
          ) : (
            <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
              <p className="text-muted">{t('home.myListEmpty')}</p>
              <TrackSomething kind="secondary" />
            </div>
          )}
        </Section>
      )
    case 'newYear':
      return (
        block.newYear && (
          <Section title={t(newYearKey())} actions={seeAll('/shops/new-year', t('common.seeAll'))}>
            <ul className="grid grid-cols-2 gap-2 sm:grid-cols-4 sm:gap-3">
              {block.newYear.parts.map((part) => (
                <li key={part.code}>
                  <Link to={`/shops/new-year/${part.code}`} className="block h-full rounded-xl bg-surface px-4 py-3 shadow-card transition-colors hover:bg-well">
                    <span className="block font-medium">{t(partKey(part.code))}</span>
                    <span className="block text-sm text-muted">{part.priceCount > 0 ? t('count.prices', { n: part.priceCount, count: f.num(part.priceCount) }) : t('kinds.empty')}</span>
                  </Link>
                </li>
              ))}
            </ul>
          </Section>
        )
      )
    case 'worthALook':
      return (
        <Section title={t('home.worthALook')} actions={seeAll(ALL_PRICES, t('common.seeAll'))}>
          <div className="space-y-3">
            {!block.lines.some((x) => x.price.verdict === 'goodPrice') && <p className="max-w-[70ch] text-sm">{t('home.noGoodPrice')}</p>}
            <JudgeDates reading={home.reading} />
            <ShopLines lines={block.lines} />
          </div>
        </Section>
      )
    case 'endsSoon':
      return (
        <Section title={t('home.endsSoon')} actions={seeAll(`${PRICES}?order=ends`, t('common.seeAll'))}>
          <ShopLines lines={block.lines} />
        </Section>
      )
    case 'secondHand':
      return <SecondHand rows={block.rows} />
    case 'dataToday':
      return (
        <Suspense fallback={<Skeleton />}>
          <DataToday home />
        </Suspense>
      )
    case 'ideas': {
      const resell = block.value ? `/resell?money=${block.value}` : '/resell'
      return (
        <Section
          title={block.value ? t('home.ideasUpTo', { money: f.price(Number(block.value)) }) : t('home.ideas')}
          hint={block.ideas.length > 0 && t('resell.lead')}
          actions={seeAll(resell, t('common.seeAll'))}
        >
          {block.ideas.length > 0 ? (
            <RowList>
              {block.ideas.map((x) => (
                <IdeaRow key={x.line.price.itemId} idea={x} short />
              ))}
            </RowList>
          ) : home.filtered ? (
            // "What I want to see" may hide them all.
            <p className="flex flex-wrap items-baseline gap-x-4 text-muted">
              {t('home.noneChosen')} {seeAll(resell, t('mine.all'))}
            </p>
          ) : (
            <p className="text-muted">{t('home.noIdeas')}</p>
          )}
        </Section>
      )
    }
    case 'toSell':
      return (
        <Section title={t('home.toSell')} actions={seeAll('/resell/purchases', t('resell.plans'))}>
          {block.flips.length > 0 ? <ToSellLines flips={block.flips} /> : <p className="text-muted">{t('home.nothingToSell')}</p>}
        </Section>
      )
    case 'cheaper':
      return (
        <Section title={t('home.cheaper')} actions={seeAll('/my-list', t('home.openMyList'))}>
          {block.targets.length > 0 ? <TargetLines targets={block.targets} /> : <p className="text-muted">{t('home.nothingCheaper')}</p>}
        </Section>
      )
    case 'kind':
      return <KindBlock block={block} />
    case 'search':
      return <SearchBlock name={block.value!} rows={block.rows} />
    default:
      return null
  }
}

function KindBlock({ block }: { block: ShopHomeBlockDto }) {
  const { t } = useI18n()
  const kind = useShops().data?.kinds.find((k) => k.code === block.value)
  if (!kind) return null
  return (
    <Section title={kind.name} actions={seeAll(kindPath(kind.code), t('common.seeAll'))}>
      {block.lines.length > 0 ? (
        <ShopLines lines={block.lines} />
      ) : kind.priceCount > 0 ? (
        // There are prices, but "What I want to see" hides them here.
        <p className="flex flex-wrap items-baseline gap-x-4 text-muted">
          {t('home.noneChosen')} {seeAll(kindPath(kind.code), t('mine.all'))}
        </p>
      ) : (
        <p className="text-muted">{t('kinds.empty')}</p>
      )}
    </Section>
  )
}

/** A saved list, asked again with the same filters as on its own page. */
function SearchBlock({ name, rows }: { name: string; rows: number }) {
  const settings = useShopSettings().data
  const saved = settings?.savedSearches.find((x) => x.name === name)
  if (!settings || !saved) return null
  const [path, search = ''] = saved.path.split('?')
  const get = (key: string) => new URLSearchParams(search).get(key) ?? ''
  return path === '/resell' ? <SavedIdeas name={name} path={saved.path} rows={rows} get={get} /> : <SavedPrices name={name} path={saved.path} rows={rows} get={get} settings={settings} />
}

interface SavedProps {
  name: string
  path: string
  rows: number
  get: (key: string) => string
}

function SavedIdeas({ name, path, rows, get }: SavedProps) {
  const { t } = useI18n()
  const found = useResellIdeas(ideasQuery(get))
  return (
    <Section title={name} actions={seeAll(path, t('common.seeAll'))}>
      <Loaded query={found} rows={1}>
        {(data) =>
          data.ideas.length > 0 ? (
            <RowList>
              {data.ideas.slice(0, rows).map((x) => (
                <IdeaRow key={x.line.price.itemId} idea={x} short />
              ))}
            </RowList>
          ) : (
            <p className="text-muted">{t('home.noIdeas')}</p>
          )
        }
      </Loaded>
    </Section>
  )
}

function SavedPrices({ name, path, rows, get, settings }: SavedProps & { settings: ShopSettings }) {
  const { t } = useI18n()
  const shops = useShops().data
  const [, , place, code] = path.split('?')[0].split('/')
  const kind = place === 'kind' ? shops?.kinds.find((k) => k.code === code) : undefined
  const season = useShopNewYear(get('mine') === '0', place === 'new-year').data
  const part = place === 'new-year' ? (code ?? season?.firstPart) : undefined
  const { query } = priceFilters(get, { kind, part, validOn: season?.validOn, offers: place === 'offers', kinds: shops?.kinds ?? [], settings })
  const found = useShopPrices(query, shops !== undefined && (place !== 'new-year' || season !== undefined))
  return (
    <Section title={name} actions={seeAll(path, t('common.seeAll'))}>
      <Loaded query={found} rows={1}>
        {(data) => (data.lines.length > 0 ? <ShopLines lines={data.lines.slice(0, rows)} byUnit={query.order === 'unit'} /> : <p className="text-muted">{t('home.searchEmpty')}</p>)}
      </Loaded>
    </Section>
  )
}

function ToSellLines({ flips }: { flips: FlipDto[] }) {
  const { t, f } = useI18n()
  return (
    <RowList>
      {flips.map((x) => (
        <li key={x.id} className="grid gap-x-5 px-4 py-3 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-baseline sm:px-5">
          <div className="min-w-0">
            <h3 className="font-medium break-words">
              <Link to={`/resell/purchases#flip-${x.id}`} className="inline-flex min-h-6 items-center hover:text-link">
                {x.title}
              </Link>
            </h3>
            <Meta items={[x.pieces > 1 && t('flips.piecesLeft', { left: x.piecesLeft, n: x.pieces }), x.sellBy && t('flips.sellBy', { day: f.day(x.sellBy) })]} />
          </div>
          <p className="text-sm">
            {t(x.pieces > 1 ? 'plan.needEach' : 'plan.need', { price: f.price(x.breakEvenGel) })}
            {x.shopNow && <span className={`block ${x.hold?.belowLine ? 'font-medium' : 'text-muted'}`}>{t(x.hold?.belowLine ? 'flips.shopsAskLess' : 'flips.shopsAsk', { price: f.price(x.shopNow.price), shop: x.shopNow.shopName })}</span>}
          </p>
        </li>
      ))}
    </RowList>
  )
}

function SecondHand({ rows }: { rows: number }) {
  const { t } = useI18n()
  const found = useDiscover({})
  if (found.isPending) return <Skeleton rows={1} />
  const deals = found.data?.goodDeals ?? []
  if (deals.length === 0) return null
  return (
    <Section title={t('home.secondHand')} hint={t('deals.hint')} actions={seeAll('/second-hand', t('common.seeAll'))}>
      <Offers listings={deals.slice(0, rows)} />
    </Section>
  )
}

/** One line that leads to the settings. Closed once, it never comes back. */
function Hint() {
  const { t } = useI18n()
  const save = useSaveShopSettings()
  return (
    <Notice>
      {t('home.hint')}{' '}
      <span className="inline-flex flex-wrap gap-x-4">
        <Link to="/settings/shops" className={`inline-flex min-h-6 items-center ${linkClass}`}>
          {t('want.title')}
        </Link>
        <button type="button" className={linkClass} disabled={save.isPending} onClick={() => save.mutate(() => ({ hintClosed: true }))}>
          {t('home.hintClose')}
        </button>
      </span>
      <ActionError error={save.error} />
    </Notice>
  )
}
