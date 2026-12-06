import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { useCatalog, useMarketGroup, useMarketGroups } from '../api/hooks'
import type { MarketGroupDetailDto, MarketGroupDto } from '../api/types'
import { Meta, Pager, useDomain, useGroupPrice, useSureness } from '../components/domain'
import { Segmented, SelectField, TextField } from '../components/forms'
import { LazyChart } from '../components/LazyChart'
import { PriceFacts, PriceScale } from '../components/price'
import { BackLink, Button, ButtonLink, Card, EmptyState, Loaded, Notice, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { useDraft, useFilterParams } from '../lib/useParams'

/** What similar things normally cost, and how that changed. */
export function MarketPage() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const category = get('category')
  const page = Math.max(1, Number(get('page')) || 1)
  const [q, setQ] = useDraft(get('q'), (value) => set({ q: value }))
  const groups = useMarketGroups({ category, q: get('q').trim(), page, pageSize: 50 })
  const categories = useCatalog().data?.categories ?? []

  return (
    <Page title={t('market.title')} lead={t('market.lead')}>
      <div className="flex flex-wrap items-end gap-4">
        <div className="w-full max-w-80">
          <TextField type="search" label={t('market.search')} value={q} onChange={setQ} placeholder="Prius 2016" />
        </div>
        <SelectField
          label={t('common.category')}
          hint={category === 'general' ? t('common.otherGoods') : undefined}
          value={category}
          onChange={(value) => set({ category: value })}
          options={[{ value: '', label: t('common.all') }, ...categories.map((c) => ({ value: c.code, label: c.label }))]}
        />
      </div>
      <Loaded query={groups} rows={5}>
        {(data) =>
          data.items.length === 0 ? (
            <EmptyState
              title={t(category || get('q') ? 'market.emptyFiltered' : 'market.empty')}
              action={
                category || get('q') ? (
                  <Button onClick={() => set({ category: '', q: '' })}>{t('common.clearFilters')}</Button>
                ) : (
                  <ButtonLink kind="primary" to="/check">
                    {t('nav.check')}
                  </ButtonLink>
                )
              }
            >
              {!category && !get('q') && t('market.emptyText')}
            </EmptyState>
          ) : (
            <>
              <RowList>
                {data.items.map((group) => (
                  <li key={group.id}>
                    <GroupRow group={group} />
                  </li>
                ))}
              </RowList>
              <Pager
                page={data.page}
                pageSize={data.pageSize}
                total={data.total}
                onPage={(next) => {
                  set({ page: String(next) })
                  window.scrollTo(0, 0)
                }}
              />
            </>
          )
        }
      </Loaded>
    </Page>
  )
}

function GroupRow({ group }: { group: MarketGroupDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const price = useGroupPrice()(group)
  return (
    <div className="grid gap-x-6 gap-y-1 px-4 py-3.5 sm:grid-cols-[minmax(0,1fr)_17rem] sm:px-5">
      <div className="min-w-0">
        <h2 className="font-semibold break-words">
          <Link to={`/market/${group.id}`} className="hover:text-link">
            {domain.groupName(group.name)}
          </Link>
        </h2>
        <Meta items={[domain.categoryLabel(group.category), t('count.listings', { n: group.listingCount, count: f.num(group.listingCount) })]} />
      </div>
      <div className="text-sm sm:text-right">
        <p className={price ? 'text-base font-semibold' : 'text-muted'}>{price ?? domain.whyNot(group.notEnoughReason, group.comparables)}</p>
        {price && group.latest?.confidence === 'low' && <p className="text-muted">{t('sure.lowShort')}</p>}
        {group.trend.state === 'ok' && <p className="text-muted">{domain.trend(group.trend)}</p>}
        {group.resaleTime.state === 'ok' && <p className="text-muted">{t('discover.time', { time: domain.resale(group.resaleTime) })}</p>}
      </div>
    </div>
  )
}

/** Noon in Tbilisi stands for the whole day. */
const noon = (day: string) => new Date(`${day}T12:00:00+04:00`).getTime()

const PERIODS = ['30', '90', '180', '365'] as const

export function MarketGroupPage() {
  const { t } = useI18n()
  const { groupId = '' } = useParams()
  const [days, setDays] = useState<(typeof PERIODS)[number]>('180')
  const group = useMarketGroup(groupId, Number(days))
  return (
    <>
      <BackLink to="/market">{t('nav.market')}</BackLink>
      <Loaded query={group}>
        {(data) => (
          <GroupDetail
            data={data}
            period={
              <Segmented label={t('market.period')} value={days} onChange={setDays} options={PERIODS.map((value) => ({ value, label: t(`market.days.${value}`) }))} />
            }
          />
        )}
      </Loaded>
    </>
  )
}

function GroupDetail({ data, period }: { data: MarketGroupDetailDto; period: ReactNode }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const { group, points } = data
  const sureness = useSureness()
  const latest = group.latest
  const perM2 = points.some((p) => p.medianPerM2Gel !== null) || latest?.medianPerM2Gel != null
  const low = perM2 ? latest?.p25PerM2Gel : latest?.p25Gel
  const high = perM2 ? latest?.p75PerM2Gel : latest?.p75Gel
  const typical = perM2 ? latest?.medianPerM2Gel : latest?.medianGel
  const show = (text: string) => (perM2 ? t('listing.perM2', { price: text }) : text)

  return (
    <Page
      title={domain.groupName(group.name)}
      lead={[domain.categoryLabel(group.category), group.city && f.place(group.city)].filter(Boolean).join(', ')}
      actions={
        <ButtonLink kind="primary" to={`/listings?groupId=${group.id}`}>
          {t('market.listings', { n: group.listingCount })}
        </ButtonLink>
      }
    >
      {latest && typical != null ? (
        <Card className="space-y-5 p-5 sm:p-7">
          <PriceScale large values={{ low, high }} />
          <PriceFacts
            items={[
              ...(low != null && high != null ? [{ label: t('normal.title'), value: show(f.gelRange(low, high)), mark: 'band' as const }] : []),
              { label: t('normal.typical'), value: show(f.gel(typical)), note: !perM2 && latest.medianUsd !== null ? f.money(latest.medianUsd, 'USD') : undefined },
              ...(group.resaleTime.state === 'ok' ? [{ label: t('market.time'), value: domain.resale(group.resaleTime), note: t('market.timeNote') }] : []),
              ...(group.trend.state === 'ok' ? [{ label: t('market.trend'), value: domain.trend(group.trend) }] : []),
            ]}
          />
          <p className="text-sm text-muted">
            {sureness(latest.confidence, latest.comparables)} {t('normal.half')} {latest.basis === 'adjacent' && t('market.adjacent')}
          </p>
        </Card>
      ) : (
        <Notice title={t('normal.none')}>{domain.whyNot(group.notEnoughReason, group.comparables)}</Notice>
      )}

      <Section title={t(perM2 ? 'market.chartM2' : 'market.chart')} hint={t('market.chartHint')} actions={period}>
        <Card>
          <LazyChart
            title={t(perM2 ? 'market.chartM2' : 'market.chart')}
            points={points.map((p) => ({
              time: noon(p.day),
              value: perM2 ? p.medianPerM2Gel : p.medianGel,
              band: perM2 ? (p.p25PerM2Gel !== null && p.p75PerM2Gel !== null ? [p.p25PerM2Gel, p.p75PerM2Gel] : null) : p.p25Gel !== null && p.p75Gel !== null ? [p.p25Gel, p.p75Gel] : null,
            }))}
            format={f.gel}
            valueLabel={t('normal.typical')}
            bandLabel={t('market.band')}
            single={(p) => t('market.single', { price: f.gel(p.value), date: f.date(p.time) })}
          />
        </Card>
      </Section>
    </Page>
  )
}
