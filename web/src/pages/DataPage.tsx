import { useState } from 'react'
import { api } from '../api/client'
import { useAction, useCategories, useSettings, useStatus } from '../api/hooks'
import type { AppSettings, CategoryNodeDto, CategorySiteDto } from '../api/types'
import { Backups, DataToday } from '../components/DataHealth'
import { isStopped, SaveLink, useDomain } from '../components/domain'
import { NumberField, SelectField, Switch, TextField } from '../components/forms'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, buttonClass, Card, linkClass, Loaded, Page, RowList, Section, Stat } from '../components/ui'
import { useI18n, type Key } from '../i18n'
import { today } from '../lib/format'

/** What is stored, how much of the market is in it, and how to take it out. */
export function DataPage() {
  const { t } = useI18n()
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('nav.data')} lead={t('data.lead')}>
        <DataToday />
        <Stored />
        <Backups />
        <WholeMarket />
        <Export />
        <details>
          <summary className={`w-fit ${linkClass}`}>{t('settings.title')}</summary>
          <p className="mt-2 mb-4 max-w-[70ch] text-sm text-muted">{t('settings.lead')}</p>
          <FineTuning />
        </details>
      </Page>
    </>
  )
}

function Stored() {
  const { t, f } = useI18n()
  const status = useStatus()
  return (
    <Loaded query={status} rows={1}>
      {(data) => (
        <Card>
          <dl className="grid grid-cols-2 gap-x-8 gap-y-5 lg:grid-cols-5">
            <Stat label={t('data.listings')} value={f.num(data.listingCount)} note={data.collectingSince && t('data.since', { date: f.date(data.collectingSince) })} />
            <Stat label={t('data.prices')} value={f.num(data.snapshotCount)} note={t('data.pricesNote')} />
            <Stat label={t('data.shopPrices')} value={f.num(data.shopPriceCount)} note={t('data.shopPricesNote')} />
            <Stat label={t('data.size')} value={t('data.mb', { n: f.num(data.databaseBytes / 1_048_576, 1) })} />
            <Stat label={t('data.backup')} small value={data.lastBackupAt ? f.dateTime(data.lastBackupAt) : t('data.noBackup')} note={t('data.backupNote')} />
          </dl>
        </Card>
      )}
    </Loaded>
  )
}

function WholeMarket() {
  const { t } = useI18n()
  const tree = useCategories()
  const settings = useSettings().data
  const save = useAction((input: AppSettings) => api.put('/settings', input))
  return (
    <Section title={t('market.whole')} hint={t('market.wholeHint')}>
      <Loaded query={tree}>
        {({ rotationEnabled, nodes }) => (
          <div className="space-y-4">
            <Switch
              showLabel
              checked={rotationEnabled}
              disabled={!settings || save.isPending}
              onChange={(on) => settings && save.mutate({ ...settings, rotationEnabled: on })}
              label={t('market.wholeSwitch')}
            />
            <ActionError error={save.error} />
            <p className="text-sm empty:hidden">
              <SaveLink sources={nodes.flatMap((x) => x.sites.filter(isStopped).map((s) => s.sourceCode))} />
            </p>
            <RowList>
              {nodes
                .filter((x) => x.parentCode === null)
                .map((root) => (
                  <PlaceRow key={root.code} node={root} nodes={nodes} off={!rotationEnabled} />
                ))}
            </RowList>
          </div>
        )}
      </Loaded>
    </Section>
  )
}

/** One place with its switch. The ones inside it can be opened and switched off alone. */
function PlaceRow({ node, nodes, off }: { node: CategoryNodeDto; nodes: CategoryNodeDto[]; off: boolean }) {
  const { t, f } = useI18n()
  const save = useAction((rotationEnabled: boolean) => api.put(`/categories/${node.code}`, { rotationEnabled }))
  const children = nodes.filter((x) => x.parentCode === node.code)
  return (
    <li className="px-4 py-3 sm:px-5">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0 text-sm">
          <h3 className="text-body font-medium">{node.label}</h3>
          <p className="text-muted">{t('count.listings', { n: node.listingCount, count: f.num(node.listingCount) })}</p>
          {node.sites.map((site) => (
            <SiteCoverage key={site.sourceCode} site={site} />
          ))}
          <ActionError error={save.error} />
        </div>
        <Switch checked={node.rotationEnabled} disabled={off || save.isPending} onChange={(on) => save.mutate(on)} label={t('market.readPlace', { name: node.label })} />
      </div>
      {children.length > 0 && (
        <details className="mt-1">
          <summary className={`w-fit text-sm ${linkClass}`}>{t('market.insidePlace', { n: children.length })}</summary>
          <ul className="mt-2 divide-y divide-line border-l border-line pl-1">
            {children.map((child) => (
              <PlaceRow key={child.code} node={child} nodes={nodes} off={off || !node.rotationEnabled} />
            ))}
          </ul>
        </details>
      )}
    </li>
  )
}

function SiteCoverage({ site }: { site: CategorySiteDto }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const name = domain.sourceName(site.sourceCode)
  const text = isStopped(site)
    ? t(site.health === 'off' ? 'cover.off' : 'cover.stopped', { site: name })
    : !site.categoryKnown
      ? domain.unknownAt(site)
      : site.percent === null
        ? t('cover.pages', { site: name, n: site.pagesCovered })
        : t('cover.percent', { site: name, pct: f.pct(site.percent, 0) })
  return (
    <p className="text-muted">
      {text}
      {!isStopped(site) && site.daysForFullPass !== null && `. ${t('cover.days', { n: site.daysForFullPass })}`}
    </p>
  )
}

/** The names of the stable views (docs/TECHNICAL.md, section 3.3). */
const VIEWS = ['price_history', 'daily_market_prices', 'listing_lifetimes', 'listing_changes', 'advice_history', 'shop_products', 'shop_prices'] as const
/** Shops have other kinds, so these two have no category. */
const ofShops = (view: string) => view.startsWith('shop_')

function Export() {
  const { t } = useI18n()
  const { categories } = useDomain()
  const [view, setView] = useState<(typeof VIEWS)[number]>('price_history')
  const [from, setFrom] = useState(() => today(Date.now() - 30 * 86_400_000))
  const [to, setTo] = useState(() => today())
  const [category, setCategory] = useState('')
  const wrong = from === '' || to === '' || from > to
  const query = new URLSearchParams({ from, to, ...(category && !ofShops(view) && { category }) })
  return (
    <Section title={t('export.title')} hint={`${t('export.hint')} ${t('export.places')}`}>
      <Card className="space-y-5 p-5 sm:p-6">
        <div className="grid gap-5 sm:grid-cols-2">
          <SelectField
            label={t('export.what')}
            hint={t(`export.${view}.hint`)}
            value={view}
            onChange={setView}
            options={VIEWS.map((value) => ({ value, label: t(`export.${value}`) }))}
          />
          {!ofShops(view) && <SelectField
            label={t('common.category')}
            hint={category === 'general' ? t('common.otherGoods') : undefined}
            value={category}
            onChange={setCategory}
            options={[{ value: '', label: t('common.all') }, ...categories.map((c) => ({ value: c.code, label: c.label }))]}
          />}
          <TextField label={t('export.from')} type="date" value={from} onChange={setFrom} max={today()} />
          <TextField label={t('export.to')} type="date" value={to} onChange={setTo} max={today()} error={wrong ? t('export.wrong') : undefined} />
        </div>
        {!wrong && (
          <a href={`/api/export/${view}.csv?${query}`} download className={buttonClass('primary')}>
            {t('export.button')}
          </a>
        )}
      </Card>
    </Section>
  )
}

type SettingKey = Exclude<keyof AppSettings, 'rotationEnabled' | 'backupCopyFolder' | 'markets' | 'abroadIdeaProducts' | 'approvals' | 'import' | 'phone' | 'books' | 'usShops'>

/** Limits are the ones the API enforces (docs/TECHNICAL.md section 8). */
const settingGroups: { title: Key; fields: { key: SettingKey; min: number; max: number; pct?: true }[] }[] = [
  {
    title: 'settings.collecting',
    fields: [
      { key: 'sweepPagesPerDay', min: 1, max: 200 },
      { key: 'focusMaxPages', min: 1, max: 20 },
      { key: 'focusStopAfterUnchanged', min: 1, max: 365 },
      { key: 'heartbeatHours', min: 1, max: 365 },
      { key: 'directChecksPerSourcePerDay', min: 0, max: 200 },
      { key: 'directCheckAfterDays', min: 1, max: 365 },
      { key: 'liveCheckMaxPages', min: 1, max: 30 },
    ],
  },
  {
    title: 'settings.valuation',
    fields: [
      { key: 'minComparables', min: 5, max: 100 },
      { key: 'comparableWindowDays', min: 1, max: 365 },
      { key: 'minHistoryDays', min: 1, max: 365 },
      { key: 'minRemovedForResaleTime', min: 1, max: 365 },
      { key: 'firstOfferPct', min: 0, max: 90, pct: true },
      { key: 'suspiciousBelowPct', min: 0, max: 90, pct: true },
      { key: 'marginPct', min: 0, max: 90, pct: true },
      { key: 'oldAdDays', min: 1, max: 365 },
    ],
  },
  { title: 'settings.alerts', fields: [{ key: 'telegramMaxPerRun', min: 1, max: 365 }] },
]

function FineTuning() {
  const settings = useSettings()
  return <Loaded query={settings}>{(data) => <SettingsForm settings={data} />}</Loaded>
}

function SettingsForm({ settings }: { settings: AppSettings }) {
  const { t } = useI18n()
  const toast = useToast()
  const [draft, setDraft] = useState<Record<SettingKey, number | null>>(settings)
  const save = useAction((input: AppSettings) => api.put<AppSettings>('/settings', input))
  const changed = settingGroups.some((g) => g.fields.some((x) => draft[x.key] !== settings[x.key]))

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        // Every field is required, so a valid form has no nulls.
        save.mutate({ ...settings, ...(draft as AppSettings) }, { onSuccess: () => toast({ text: t('common.saved') }) })
      }}
    >
      <Card className="space-y-8 p-5 sm:p-7">
        {settingGroups.map((group) => (
          <fieldset key={group.title}>
            <legend className="mb-4 font-semibold">{t(group.title)}</legend>
            <div className="grid gap-x-8 gap-y-5 sm:grid-cols-2">
              {group.fields.map((x) => (
                <NumberField
                  key={x.key}
                  label={t(`settings.${x.key}`)}
                  hint={t(`settings.${x.key}.hint`)}
                  value={draft[x.key]}
                  onChange={(value) => setDraft((d) => ({ ...d, [x.key]: value }))}
                  min={x.min}
                  max={x.max}
                  integer={!x.pct}
                  unit={x.pct && '%'}
                  required
                />
              ))}
            </div>
          </fieldset>
        ))}
        <div className="flex items-center gap-3">
          <Button type="submit" kind="primary" busy={save.isPending} disabled={!changed}>
            {t('common.save')}
          </Button>
          <ActionError error={save.error} />
        </div>
      </Card>
    </form>
  )
}
