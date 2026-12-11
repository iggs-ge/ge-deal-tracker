import { useState } from 'react'
import { Link } from 'react-router'
import { useUsaBoard } from '../../api/hooks'
import type { DashboardUsaDto, LandedDto, UsaRowDto } from '../../api/types'
import { UsShopSeen } from '../../components/AbroadOffers'
import { Age, Pager } from '../../components/domain'
import { ImportCostForm, lari } from '../../components/Landed'
import { Button, ButtonLink, Card, EmptyState, ExternalLink, FilterRow, linkClass, Loaded, Notice, RowList, Section, StatTile, Tag } from '../../components/ui'
import { useI18n } from '../../i18n'
import { GROUP_OF, GROUPS, groupsOf, type LandedGroup } from '../../lib/landedGroups'
import { today } from '../../lib/format'
import { daysSince } from '../../lib/shops'
import { useFilterParams } from '../../lib/useParams'

const USES = ['resell', 'own'] as const
/** US shops first (docs/PLAN_0.14.md, section 7.5); Best Buy's copy is for display only. */
const SOURCES = ['us-shops', 'ebay-us', 'bestbuy'] as const
type Source = (typeof SOURCES)[number]
/** Fixed order, never by rank (DESIGN.md, The Fixed Order Rule): the validated series 1 to 4. */
const GROUP_FILL: Record<LandedGroup, string> = {
  price: 'bg-series',
  transport: 'bg-series2',
  taxes: 'bg-series3',
  fees: 'bg-series4',
}

/**
 * Dashboards, USA vs Georgia (docs/PLAN_0.12.md, section 12): each Georgian product with a paired eBay offer, in eBay's own order, its landed price in
 * Tbilisi against the cheapest current Georgian shop, every part shown. A live snapshot of short copies: no US line over time, no US number kept. While the
 * USA is off or eBay has no key, Cost of a US price stands in its place, which needs no key.
 */
export function UsaView() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const use = get('use') === 'own' ? 'own' : 'resell'
  const kind = get('kind') || ''
  const page = Math.max(1, Number(get('page')) || 1)
  const source: Source = SOURCES.find((x) => x === get('source')) ?? 'us-shops'
  const answer = useUsaBoard({
    source: source === 'us-shops' ? undefined : source,
    use: use === 'resell' ? undefined : use,
    kind: kind || undefined,
    page: page === 1 ? undefined : page,
  })
  const kinds = answer.data?.kinds ?? []
  // The chosen kind stays a choice while its answer loads or when it has no row now.
  const kindOptions = [
    { value: '', label: t('usaBoard.allKinds') },
    ...kinds.map((x) => ({
      value: x.code,
      label: t('usaBoard.kindCount', { name: x.name, count: x.count }),
    })),
    ...(kind && !kinds.some((x) => x.code === kind) ? [{ value: kind, label: kind }] : []),
  ]
  // Kind and use choose among rows: with the USA off, no key or no rate there are none, and Cost of a US price has its own choices.
  const now = answer.data
  // The source stays a choice when eBay has no key, so that the owner can go back to US shops.
  const compares = now !== undefined && now.marketOn && now.rateDay !== null
  return (
    <>
      {compares && (
        <FilterRow
          label={t('usaBoard.choices')}
          filters={[
            {
              key: 'source',
              label: t('usaBoard.source'),
              initial: 'us-shops',
              options: SOURCES.map((x) => ({ value: x, label: t(`usaBoard.source.${x}`) })),
            },
            {
              key: 'kind',
              label: t('usaBoard.kind'),
              initial: '',
              as: 'select',
              options: kindOptions,
            },
            {
              key: 'use',
              label: t('usaBoard.use'),
              initial: 'resell',
              options: USES.map((x) => ({
                value: x,
                label: t(`landed.use.${x}`),
              })),
            },
          ]}
        />
      )}
      <Loaded query={answer} rows={4}>
        {(data) => <Board data={data} onPage={(x) => set({ page: x === 1 ? '' : String(x) })} onAllKinds={() => set({ kind: '', page: '' })} />}
      </Loaded>
    </>
  )
}

/** "Cost of a US price": one price the owner saw himself, for both uses. Nothing is read and nothing is kept. */
function CostOfAUsPrice({ folded = false }: { folded?: boolean }) {
  const { t } = useI18n()
  return (
    <Section title={t('usaBoard.costTitle')} hint={folded ? t('usaBoard.costHint') : undefined} folded={folded}>
      <Card>
        <ImportCostForm />
      </Card>
    </Section>
  )
}

function Board({ data, onPage, onAllKinds }: { data: DashboardUsaDto; onPage: (page: number) => void; onAllKinds: () => void }) {
  const { t, f } = useI18n()
  if (!data.marketOn || (data.source === 'ebay-us' && !data.ebay.key.set)) {
    const off = !data.marketOn
    return (
      <div className="space-y-8">
        <EmptyState
          title={t(off ? 'usaBoard.off' : 'usaBoard.noKey')}
          action={<ButtonLink to={off ? '/settings' : '/settings/sites?market=US'}>{t(off ? 'usaBoard.toMarkets' : 'usaBoard.toKey')}</ButtonLink>}
        >
          <span className="block">{t(off ? 'usaBoard.offText' : 'usaBoard.noKeyText')}</span>
          <span className="mt-1 block">{t('usaBoard.meanwhile')}</span>
        </EmptyState>
        <CostOfAUsPrice />
      </div>
    )
  }
  if (data.rateDay === null)
    return (
      <div className="space-y-8">
        <Notice tone="warn">{t('offers.noRate')}</Notice>
        <CostOfAUsPrice />
      </div>
    )
  const { counts } = data
  const unset = counts.noTotal + counts.noGeorgia
  const usShops = data.source === 'us-shops'
  // Calendar days in Tbilisi, as the age stamp of each price counts them.
  const days = (at: string | null) => (at === null ? 0 : Math.max(0, daysSince(today(Date.parse(at)), today(Date.parse(data.at)))))
  return (
    <div className="space-y-8">
      <div>
        <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <li className="grid">
            <StatTile
              label={t('usaBoard.paired')}
              value={f.num(counts.paired)}
              change={
                <span className="text-sm">
                  {usShops
                    ? t('usaBoard.pairedShops', { n: data.shops, count: f.num(data.shops) })
                    : t(data.source === 'bestbuy' ? 'usaBoard.pairedOfBestBuy' : 'usaBoard.pairedOf', {
                        n: data.compared,
                        count: f.num(data.compared),
                      })}
                </span>
              }
              age={t('usaBoard.asOf', { time: f.time(Date.parse(data.at)) })}
            />
          </li>
          <li className="grid">
            <StatTile
              label={t('usaBoard.ages')}
              value={data.newestAt === null ? '–' : days(data.newestAt) === days(data.oldestAt) ? t('usaBoard.agesOne', { n: days(data.newestAt) }) : t('usaBoard.agesRange', { from: days(data.newestAt), to: days(data.oldestAt) })}
              change={<span className="text-sm">{t('usaBoard.agesWhat')}</span>}
            />
          </li>
          <li className="grid">
            <StatTile label={t('usaBoard.cheaperUsa')} value={f.num(counts.cheaper)} change={<span className="text-sm">{t('usaBoard.ofPaired', { count: f.num(counts.paired) })}</span>} />
          </li>
          <li className="grid">
            <StatTile label={t('usaBoard.cheaperGeorgia')} value={f.num(counts.dearer)} change={<span className="text-sm">{t('usaBoard.ofPaired', { count: f.num(counts.paired) })}</span>} />
          </li>
        </ul>
        {unset > 0 && <p className="mt-2 text-sm text-muted">{t('usaBoard.notSet', { count: f.num(unset) })}</p>}
      </div>
      {data.rows.length > 0 ? (
        <Rows data={data} onPage={onPage} />
      ) : data.total > 0 ? (
        // A kept address past the last page: eBay offers may be shown only for hours, so there can be fewer pages now.
        <EmptyState title={t('usaBoard.pastEnd')} action={<Button onClick={() => onPage(1)}>{t('usaBoard.firstPage')}</Button>}>
          {t('usaBoard.pastEndText')}
        </EmptyState>
      ) : data.kind ? (
        <EmptyState title={t('usaBoard.noneOfKind')} action={<Button onClick={onAllKinds}>{t('usaBoard.allKinds')}</Button>} />
      ) : (
        <None data={data} />
      )}
      <div className="max-w-[70ch] space-y-1 text-sm text-muted">
        <p>{t('usaBoard.honest.diff')}</p>
        <p>{t(usShops ? 'usaBoard.noHistory.shops' : 'usaBoard.noHistory')}</p>
        <p>{t('usaBoard.honest.estimate')}</p>
      </div>
      <CostOfAUsPrice folded />
    </div>
  )
}

/** Why there is no row: eBay is not read (and why), or nothing it shows now is paired, which the owner's "Same" answers. */
function None({ data }: { data: DashboardUsaDto }) {
  const { t, f } = useI18n()
  if (data.source === 'us-shops') {
    const reading = data.usShops?.on ?? false
    return (
      <EmptyState title={t('usaBoard.noneShops')}>
        <span>
          {reading ? t('usaBoard.noneShopsPaired', { n: data.usShops?.kept ?? 0, count: f.num(data.usShops?.kept ?? 0) }) : t('usaBoard.shopsOff')}{' '}
          <Link to={reading ? '/settings/sites/unsorted?tab=usa' : '/settings#us-shops'} className={linkClass}>
            {t(reading ? 'usaBoard.answerSame' : 'usaBoard.toShops')}
          </Link>
        </span>
      </EmptyState>
    )
  }
  if (data.source === 'bestbuy') return <EmptyState title={t('usaBoard.none')}>{t('usaBoard.noneBestBuy')}</EmptyState>
  // The words of the eBay card in Settings (keyNote of Abroad.tsx), from the key state alone.
  const { key } = data.ebay
  const why = key.waits ? t(`abroad.wait.${key.waits}`, { name: 'eBay' }) : key.lastError ? t('abroad.keyRefused', { name: 'eBay', error: key.lastError }) : null
  return (
    <EmptyState title={t('usaBoard.none')}>
      {!data.ebay.on ? (
        <span>
          {t('usaBoard.ebayOff')}{' '}
          <Link to="/settings/sites?market=US" className={linkClass}>
            {t('usaBoard.toKey')}
          </Link>
        </span>
      ) : why ? (
        <span>
          {t('usaBoard.ebayNotRead', { why })}{' '}
          <Link to="/settings/sites?market=US" className={linkClass}>
            {t('usaBoard.toKey')}
          </Link>
        </span>
      ) : (
        <span>
          {t('usaBoard.nonePaired')}{' '}
          <Link to="/settings/sites/unsorted?tab=usa" className={linkClass}>
            {t('usaBoard.answerSame')}
          </Link>
        </span>
      )}
    </EmptyState>
  )
}

function Rows({ data, onPage }: { data: DashboardUsaDto; onPage: (page: number) => void }) {
  const { t } = useI18n()
  return (
    <section aria-labelledby="usa-rows" className="space-y-3">
      <div>
        <h3 id="usa-rows" className="text-lg font-semibold">
          {t(data.use === 'own' ? 'usaBoard.title.own' : 'usaBoard.title.resell')}
        </h3>
        <p className="mt-0.5 max-w-[65ch] text-sm text-muted">{t(data.source === 'us-shops' ? 'usaBoard.note.shops' : data.source === 'bestbuy' ? 'usaBoard.note.bestBuy' : 'usaBoard.note')}</p>
        <ul aria-label={t('chart.legend')} className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-muted">
          <li className="flex items-center gap-2">
            <span aria-hidden="true" className="size-3 rounded-full bg-series" />
            {t('usaBoard.landed')}
          </li>
          <li className="flex items-center gap-2">
            <span aria-hidden="true" className="size-3 rounded-full bg-edge" />
            {t('usaBoard.georgia')}
          </li>
          {GROUPS.map((x) => (
            <li key={x} className="flex items-center gap-2">
              <span aria-hidden="true" className={`h-2 w-4 rounded-full ${GROUP_FILL[x]}`} />
              {t(`usaBoard.group.${x}`)}
            </li>
          ))}
        </ul>
      </div>
      <RowList>
        {data.rows.map((x) => (
          <Row key={x.productId} row={x} />
        ))}
      </RowList>
      <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={onPage} />
    </section>
  )
}

/** One product: the difference in words, a dumbbell of the two prices on one lari scale, the landed parts as a thin bar under it, and every part in a table. */
function Row({ row }: { row: UsaRowDto }) {
  const { t, f } = useI18n()
  const { landed, georgia, offer } = row
  const total = landed?.totalGel ?? null
  const diff =
    row.differenceGel === null || row.differencePct === null
      ? null
      : row.differenceGel === 0
        ? t('usaBoard.same')
        : t(row.differenceGel < 0 ? 'usaBoard.less' : 'usaBoard.more', {
            gel: lari(Math.abs(row.differenceGel)),
            // Whole percents (DESIGN.md, Wording), one decimal only under 1%.
            pct: f.changePct(row.differencePct),
          })
  return (
    <li className="space-y-3 px-5 py-5 sm:px-6">
      <div className="flex flex-wrap items-baseline justify-between gap-x-6 gap-y-1">
        <h4 className="min-w-0 text-base font-semibold [overflow-wrap:anywhere]">
          <Link to={`/shops/products/${row.productId}`} className="hover:text-link">
            {row.name}
          </Link>
        </h4>
        {diff && <p className="font-medium">{diff}</p>}
      </div>
      <p className="text-sm text-muted">
        {row.kindName} · {t('usaBoard.shops', { n: row.shops, count: f.num(row.shops) })}
        {row.why && <> · {row.why}</>}
      </p>
      {row.checkFirst && <Tag tone="warn">{t('usaBoard.checkFirst')}</Tag>}
      <div className="grid gap-x-8 gap-y-4 lg:grid-cols-[minmax(0,1fr)_minmax(0,22rem)]">
        <div className="space-y-3">
          {total === null ? (
            <Notice tone="warn">
              {t('usaBoard.noTotal', {
                why: landed?.missing ?? t('offers.noRate'),
              })}
            </Notice>
          ) : (
            <Scale row={row} landed={landed!} total={total} />
          )}
          <ul className="space-y-1.5 text-sm">
            {total !== null && (
              <li className="flex gap-2">
                <span aria-hidden="true" className="mt-1.5 size-2.5 shrink-0 rounded-full bg-series" />
                <span>
                  <span className="font-medium">{t('usaBoard.landedAmount', { gel: lari(total) })}</span>
                  <span className="block text-muted">
                    {offer.shop ? (
                      <UsShopSeen offer={offer} />
                    ) : (
                      t(offer.source === 'bestbuy' ? 'usaBoard.bestBuySeen' : 'usaBoard.ebaySeen', {
                        usd: f.usdAmount(offer.priceUsd),
                        when: f.relative(offer.seenAt),
                        until: f.dateTime(offer.shownUntil),
                      })
                    )}
                  </span>
                  {offer.attribution && <span className="block font-medium">{offer.attribution}</span>}
                </span>
              </li>
            )}
            <li className="flex gap-2">
              <span aria-hidden="true" className="mt-1.5 size-2.5 shrink-0 rounded-full bg-edge" />
              {georgia ? (
                <span>
                  <span className="font-medium">
                    {t('usaBoard.georgiaAmount', {
                      gel: f.price(georgia.price),
                      shop: georgia.shopName,
                    })}
                  </span>
                  <span className="block">
                    <Age day={georgia.seenOn} at={georgia.seenAt ?? null} oldNote />
                  </span>
                </span>
              ) : (
                <span className="text-muted">{t('usaBoard.noGeorgia')}</span>
              )}
            </li>
          </ul>
        </div>
        {landed && <Parts landed={landed} />}
      </div>
      <p className="flex flex-wrap items-center gap-x-5 gap-y-1 text-sm">
        <ExternalLink href={offer.url}>{t(offer.shop ? 'usShow.open' : 'offers.open', { source: offer.sourceName })}</ExternalLink>
        <Link to="/settings/import#rules" className={`inline-flex min-h-6 items-center ${linkClass}`}>
          {t('landed.howWeCount')}
        </Link>
      </p>
    </li>
  )
}

/**
 * The dumbbell: both prices on one scale from 0 ₾ to the higher one, joined by a 2 px line; the landed parts under it as a thin bar on the same scale, so
 * they add up to the landed dot (dataviz: dumbbell; thin segmented bar, 8 px, no text). Both amounts are written beside it, so the figure is one image with
 * one name.
 */
function Scale({ row, landed, total }: { row: UsaRowDto; landed: LandedDto; total: number }) {
  const { t, f } = useI18n()
  const georgia = row.georgia?.price ?? null
  const max = Math.max(total, georgia ?? 0)
  const share = (value: number) => (max > 0 ? (value / max) * 100 : 0)
  const groups = groupsOf(landed)
  const name = t('usaBoard.rowName', {
    name: row.name,
    landed: lari(total),
    georgia: georgia === null ? '–' : f.price(georgia),
  })
  const dot = 'absolute top-1/2 size-3.5 -translate-x-1/2 -translate-y-1/2 rounded-full ring-2 ring-surface'
  return (
    <div role="img" aria-label={name} className="px-2">
      <div className="relative h-6">
        <div className="absolute inset-x-0 top-1/2 h-px -translate-y-1/2 bg-line" />
        {georgia !== null && (
          <div
            className="absolute top-1/2 h-0.5 -translate-y-1/2 bg-edge"
            style={{
              left: `${share(Math.min(total, georgia))}%`,
              width: `${share(Math.abs(total - georgia))}%`,
            }}
          />
        )}
        {georgia !== null && <span className={`${dot} bg-edge`} style={{ left: `${share(georgia)}%` }} />}
        <span className={`${dot} bg-series`} style={{ left: `${share(total)}%` }} />
      </div>
      <div className="mt-1 flex h-2 gap-0.5" style={{ width: `${share(total)}%` }}>
        {groups
          .filter((x) => x.gel > 0)
          .map((x) => (
            <span key={x.group} className={`min-w-0.5 rounded-full ${GROUP_FILL[x.group]}`} style={{ flexGrow: x.gel, flexBasis: 0 }} />
          ))}
      </div>
      <p className="mt-1 flex justify-between text-caption text-muted tabular-nums" aria-hidden="true">
        <span>0 ₾</span>
        <span>{georgia !== null && georgia >= total ? f.price(georgia) : lari(total)}</span>
      </p>
    </div>
  )
}

/**
 * Every part of the landed price: the groups of the bar with their sums, and behind "Every part" each part with its amount and where it comes from,
 * "estimate" where one is (on its group while folded). Folded, a row is about as tall as its figure.
 */
function Parts({ landed }: { landed: LandedDto }) {
  const { t } = useI18n()
  const [every, setEvery] = useState(false)
  const groups = groupsOf(landed)
  return (
    <div className="space-y-1.5 self-start">
      <table className="w-full text-sm">
        <caption className="mb-1 text-left font-medium">{t('usaBoard.parts')}</caption>
        <thead className="sr-only">
          <tr>
            <th scope="col">{t('landed.part')}</th>
            <th scope="col">₾</th>
            <th scope="col">{t('landed.from')}</th>
          </tr>
        </thead>
        {groups.map((g) => (
          <tbody key={g.group}>
            <tr className="border-t border-line">
              <th scope="rowgroup" colSpan={3} className="pt-2 pb-0.5 text-left font-medium">
                <span className="inline-flex items-center gap-2">
                  <span aria-hidden="true" className={`h-2 w-4 rounded-full ${GROUP_FILL[g.group]}`} />
                  {t(`usaBoard.group.${g.group}`)} <span className="font-normal text-muted tabular-nums">{lari(g.gel)}</span>
                  {!every && g.estimate && <Tag tone="warn">{t('landed.estimate')}</Tag>}
                </span>
              </th>
            </tr>
            {every &&
              landed.parts
                .filter((p) => GROUP_OF[p.part] === g.group)
                .map((p) => (
                  <tr key={p.part} className="align-top">
                    <th scope="row" className="py-0.5 pr-2 pl-6 text-left font-normal">
                      {p.name}
                    </th>
                    <td className="py-0.5 pr-2 text-right whitespace-nowrap tabular-nums">{lari(p.gel)}</td>
                    <td className="py-0.5">{p.estimate ? <Tag tone="warn">{t('landed.estimate')}</Tag> : <span className="text-muted">{t(`landed.source.${p.from}`)}</span>}</td>
                  </tr>
                ))}
          </tbody>
        ))}
        <tfoot>
          <tr className="border-t border-line font-semibold">
            <th scope="row" className="pt-1.5 pr-2 text-left">
              {t(landed.use === 'resell' ? 'landed.total.resell.short' : 'landed.total.own.short')}
            </th>
            <td className="pt-1.5 pr-2 text-right whitespace-nowrap tabular-nums">{landed.totalGel === null ? '–' : lari(landed.totalGel)}</td>
          </tr>
        </tfoot>
      </table>
      <Button kind="plain" aria-expanded={every} onClick={() => setEvery((x) => !x)}>
        {t('usaBoard.every')}
      </Button>
    </div>
  )
}
