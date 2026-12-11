import { useId, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useUsShops, useUsShopSettings, useUsShopsSummary } from '../api/hooks'
import type { UsGroupSetting, UsImportResultDto, UsLaneMode, UsShopRowDto, UsShopSettings, UsShopsInputDto, UsShopState, UsShopsSummaryDto } from '../api/types'
import { Pager, Table } from './domain'
import { Checkbox, SelectField, Switch, TextField } from './forms'
import { Icon } from './icons'
import { KindsPicker } from './ShopKinds'
import { useToast } from './toast'
import { ActionError, Button, buttonClass, Card, Dialog, linkClass, Loaded, Notice, RowList, Section, StatTile, Tag, type Tone } from './ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'

// US shops read by the shop reader (docs/PLAN_0.14.md, sections 5, 6.5, 7.6 and 9): the switch in Settings, and the block in Data health.

const MOST = [0, 100, 300, 500, 1000, 2000]
const STATES: UsShopState[] = ['ok', 'waiting', 'refused', 'passwordPage', 'robotsForbids', 'notShopify', 'notDollars', 'notUsa', 'tooSmall', 'groupFull', 'otherGoods', 'neverRead', 'moved']
/** States whose name says it all; the others show the shop's answer under it. */
const SHOW_REASON: UsShopState[] = ['refused', 'notShopify', 'notDollars', 'notUsa', 'tooSmall', 'moved']
/** A file of hosts, at most (docs/PLAN_0.14.md, section 9). */
const MAX_BYTES = 10 * 1024 * 1024
const addHosts = ({ file, shopifyOnly }: { file: File; shopifyOnly: boolean }) => api.upload<UsImportResultDto>('/us-shops/import', { shopifyOnly: String(shopifyOnly) }, file)
const save = (input: UsShopsInputDto) => api.put<UsShopSettings>('/settings/us-shops', input)
const stop = (id: number) => api.post<UsShopRowDto>(`/us-shops/${id}/off`, {})
const again = (id: number) => api.post<UsShopRowDto>(`/us-shops/${id}/on`, {})

const stateTone = (state: UsShopState): Tone =>
  state === 'ok' ? 'good' : state === 'refused' || state === 'passwordPage' || state === 'robotsForbids' || state === 'neverRead' ? 'bad' : 'neutral'

function useLaneText() {
  const { t, f } = useI18n()
  return (s: Pick<UsShopsSummaryDto, 'lane' | 'laneUntil' | 'laneWhy' | 'stoppedOn' | 'marketOn' | 'on'>) => {
    const mode: UsLaneMode = s.lane
    if (mode === 'off') return s.stoppedOn ? t('usShops.lane.stoppedOn', { day: f.day(s.stoppedOn) }) : !s.marketOn ? t('usShops.lane.usaOff') : t('usShops.lane.off')
    if ((mode === 'waiting' || mode === 'paused') && s.laneUntil) return t(`usShops.lane.${mode}`, { when: f.dateTime(s.laneUntil) })
    return t(`usShops.lane.${mode}`, { when: '' })
  }
}

/** "Checked 4,210 of 20,000 · 980 kept · about 11 days left": the check of the owner's files. Null before any file. */
function useCheckText() {
  const { t, f } = useI18n()
  return (s: UsShopsSummaryDto) =>
    s.listHosts === 0
      ? null
      : [
          t('usShops.check.done', { n: f.num(s.checked), of: f.num(s.listHosts) }),
          t('usShops.check.kept', { n: f.num(s.kept) }),
          s.checkDaysLeft != null ? t('usShops.check.left', { n: f.num(s.checkDaysLeft) }) : s.checked < s.listHosts ? t('usShops.check.noShare') : t('usShops.check.over'),
        ].join(' · ')
}

/** Settings, Markets: "Read US shops", what it means in numbers, and the groups. */
export function UsShopsSection() {
  const { t, f } = useI18n()
  const toast = useToast()
  const settings = useUsShopSettings().data
  const summary = useUsShopsSummary().data
  const put = useAction(save)
  const lane = useLaneText()
  const checkText = useCheckText()
  const [asking, setAsking] = useState(false)
  const offId = useId()
  if (!settings || !summary) return null

  const send = (next: Partial<UsShopsInputDto>, done?: string) =>
    put.mutate(
      { on: settings.on, groups: settings.groups, leftOutKinds: settings.leftOutKinds, ...next },
      {
        onSuccess: () => {
          setAsking(false)
          if (done) toast({ text: done })
        },
      },
    )
  const group = (code: string, change: Partial<UsGroupSetting>) => {
    const own = summary.groups.find((g) => g.code === code)!
    const done = change.on === undefined ? undefined : t(change.on ? 'usShops.groupSaved.on' : 'usShops.groupSaved.off', { name: own.name })
    send({ groups: { ...settings.groups, [code]: { on: own.on, most: own.most, ...change } } }, done)
  }

  return (
    <Section title={t('usShops.title')} hint={t('usShops.hint')}>
      <div className="space-y-4">
        <RowList>
          <li className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4 py-3.5 sm:px-5">
            <div className="min-w-0">
              <p className="font-medium">{t('usShops.switch')}</p>
              <p className="text-sm text-muted">
                {lane(summary)}
                {summary.lane !== 'off' && ` ${t('usShops.readNow', { count: f.num(summary.readNow) })}`}
              </p>
              {!settings.on && summary.items > 0 && <p className="text-sm text-muted">{t('usShops.offKeeps')}</p>}
              {!summary.marketOn && (
                <p id={offId} className="text-sm text-muted">
                  {t('usShops.needsUsa')}
                </p>
              )}
            </div>
            <Switch
              checked={settings.on}
              disabled={put.isPending || (!summary.marketOn && !settings.on)}
              describedBy={!summary.marketOn ? offId : undefined}
              onChange={(on) => (on ? setAsking(true) : send({ on: false }, t('usShops.saved.off')))}
              label={t('usShops.switch')}
            />
          </li>
          <li className="space-y-1 px-4 py-3.5 text-sm sm:px-5">
            <p>{t('usShops.limits', { gap: summary.gapSeconds, pages: summary.pagesAShop, hour: f.num(summary.hourLimit), day: f.num(summary.dayLimit), reach: f.num(summary.reachADay), round: summary.roundDays })}</p>
            <p className="text-muted">{t('usShops.name', { agent: summary.userAgent })}</p>
            <p className="text-muted">{summary.neverRead}.</p>
            <p className="text-muted">{t('usShops.terms')}</p>
            {checkText(summary) && <p>{t('usShops.check.line', { text: checkText(summary)! })}</p>}
            <p>
              <Link to="/dashboards/data?market=US#us-shops" className={linkClass}>
                {t('usShops.healthLink', { n: f.num(summary.shops) })}
              </Link>
            </p>
          </li>
        </RowList>
        <ActionError error={asking ? null : put.error} />
        <AddHosts />
        <details className="group rounded-2xl bg-surface shadow-card">
          <summary className="flex min-h-11 cursor-pointer items-center px-4 py-3 font-medium sm:px-5">{t('usShops.groups')}</summary>
          <p className="max-w-[65ch] px-4 pb-2 text-sm text-muted sm:px-5">{t('usShops.groupsHint')}</p>
          <ul className="divide-y divide-line border-t border-line">
            {summary.groups.map((g) => (
              <li key={g.code} className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4 py-2.5 sm:px-5">
                <div className="min-w-0">
                  <p className="font-medium">{g.name}</p>
                  <p className="text-sm text-muted">{g.on ? t('usShops.groupKept', { n: f.num(g.kept), most: f.num(g.most) }) : t('usShops.groupOff', { n: f.num(g.kept) })}</p>
                </div>
                <div className="flex items-center gap-4">
                  <div className="w-44">
                    <SelectField
                      label={t('usShops.most', { name: g.name })}
                      hideLabel
                      value={String(g.most)}
                      onChange={(value) => group(g.code, { most: Number(value) })}
                      options={[...new Set([...MOST, g.defaultMost])].toSorted((a, b) => a - b).map((m) => ({ value: String(m), label: m === g.defaultMost ? t('usShops.mostDefault', { n: f.num(m) }) : t('usShops.mostN', { n: f.num(m) }) }))}
                    />
                  </div>
                  <Switch checked={g.on} disabled={put.isPending} onChange={(on) => group(g.code, { on })} label={t('usShops.groupSwitch', { name: g.name })} />
                </div>
              </li>
            ))}
          </ul>
        </details>
        <details className="group rounded-2xl bg-surface shadow-card">
          <summary className="flex min-h-11 cursor-pointer items-center px-4 py-3 font-medium sm:px-5">
            {settings.leftOutKinds.length === 0 ? t('usShops.leftOut') : t('usShops.leftOutN', { n: f.num(settings.leftOutKinds.length) })}
          </summary>
          <div className="max-w-xl px-4 pb-4 sm:px-5">
            <KindsPicker
              label={t('usShops.leftOutLabel')}
              hint={t('usShops.leftOutHint')}
              values={settings.leftOutKinds}
              onChange={(codes) => send({ leftOutKinds: codes }, t('usShops.saved.kinds'))}
            />
          </div>
        </details>
      </div>
      {asking && (
        <Dialog title={t('usShops.askTitle')} onClose={() => setAsking(false)}>
          <div className="space-y-2 text-muted">
            <p>{t('usShops.ask.what')}</p>
            <p>{t('usShops.ask.limits', { gap: summary.gapSeconds, pages: summary.pagesAShop, hour: f.num(summary.hourLimit), day: f.num(summary.dayLimit), reach: f.num(summary.reachADay), round: summary.roundDays })}</p>
            <p>{t('usShops.ask.honest', { agent: summary.userAgent })}</p>
            <p>{t('usShops.ask.never')}</p>
            <p>{t('usShops.terms')}</p>
            <p>{t('usShops.ask.risk')}</p>
            <p>{t('usShops.ask.prices')}</p>
          </div>
          <div className="mt-6 flex items-center justify-end gap-2">
            <ActionError error={put.error} />
            <Button onClick={() => setAsking(false)}>{t('common.cancel')}</Button>
            <Button kind="primary" busy={put.isPending} onClick={() => send({ on: true }, t('usShops.saved.on'))}>
              {t('usShops.ask.on')}
            </Button>
          </div>
        </Dialog>
      )}
    </Section>
  )
}

/** Add hosts: a file of host names from the owner. Only the names are kept; nothing is asked of a shop until the check, one at a time. */
function AddHosts() {
  const { t, f } = useI18n()
  const toast = useToast()
  const add = useAction(addHosts)
  const [file, setFile] = useState<File | null>(null)
  const [shopifyOnly, setShopifyOnly] = useState(false)
  const [result, setResult] = useState<UsImportResultDto | null>(null)
  const hint = useId()
  const tooBig = file != null && file.size > MAX_BYTES
  const dropped = result
    ? (
        [
          ['notUs', result.notUs], ['neverRead', result.neverRead], ['known', result.known], ['duplicate', result.duplicate], ['myShopify', result.myShopify],
          ['noHost', result.noHost], ['tooMany', result.tooMany],
        ] as const
      ).filter(([, n]) => n > 0)
    : []
  return (
    <details className="group rounded-2xl bg-surface shadow-card">
      <summary className="flex min-h-11 cursor-pointer items-center px-4 py-3 font-medium sm:px-5">{t('usShops.add.title')}</summary>
      <div className="space-y-3 px-4 pb-4 sm:px-5">
        <p id={hint} className="max-w-[65ch] text-sm text-muted">
          {t('usShops.add.hint')}
        </p>
        <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
          {/* A real file input under a button look, so the keyboard and screen readers reach the browser's own chooser. */}
          <label className={`${buttonClass('secondary')} relative cursor-pointer has-focus-visible:outline-3 has-focus-visible:outline-offset-2 has-focus-visible:outline-series`}>
            <Icon name="plus" className="size-4" />
            {t('usShops.add.choose')}
            <input
              type="file"
              accept=".txt,.csv,text/plain,text/csv"
              aria-describedby={hint}
              className="sr-only"
              onChange={(e) => {
                setFile(e.target.files?.[0] ?? null)
                setResult(null)
                e.target.value = ''
              }}
            />
          </label>
          <span className="min-w-0 text-sm break-all text-muted">{!file ? t('usShops.add.none') : file.size < 1_000_000 ? t('usShops.add.chosenKb', { name: file.name, size: f.num(Math.max(1, Math.ceil(file.size / 1000))) }) : t('usShops.add.chosen', { name: file.name, size: f.num(file.size / 1_000_000, 1) })}</span>
        </div>
        <Checkbox checked={shopifyOnly} onChange={setShopifyOnly}>
          <span className="font-medium">{t('usShops.add.shopifyOnly')}</span>
          <span className="block text-sm text-muted">{t('usShops.add.shopifyOnlyHint')}</span>
        </Checkbox>
        {tooBig && <p className="text-bad">{t('usShops.add.tooBig')}</p>}
        <div className="flex flex-wrap items-center gap-3">
          <Button
            kind="primary"
            disabled={!file || tooBig}
            busy={add.isPending}
            onClick={() =>
              file &&
              add.mutate(
                { file, shopifyOnly },
                {
                  onSuccess: (done) => {
                    setResult(done)
                    setFile(null)
                    toast({ text: t('usShops.add.done', { n: f.num(done.kept) }) })
                  },
                },
              )
            }
          >
            {t('usShops.add.add')}
          </Button>
          <ActionError error={add.error} />
        </div>
        {result && (
          <Notice>
            <span className="block">{t(result.dnsCheck ? 'usShops.add.keptDns' : 'usShops.add.kept', { n: f.num(result.kept) })}</span>
            {dropped.length > 0 && (
              <span className="block">{t('usShops.add.dropped', { list: dropped.map(([key, n]) => t(`usShops.add.drop.${key}`, { n: f.num(n) })).join(', ') })}</span>
            )}
          </Notice>
        )}
      </div>
    </details>
  )
}

const megabytes = (bytes: number) => bytes / 1_000_000

/** Data health, USA: the US shops at a glance, then the paged table of every host with its one action. */
export function UsShopsHealth() {
  const { t, f } = useI18n()
  const summary = useUsShopsSummary()
  const lane = useLaneText()
  const checkText = useCheckText()
  return (
    <section id="us-shops" aria-labelledby="us-shops-title" className="scroll-mt-20 space-y-4">
      <h2 id="us-shops-title" className="text-section font-semibold">
        {t('usShops.title')}
      </h2>
      <Loaded query={summary} rows={3}>
        {(s) =>
          s.shops === 0 ? (
            <Notice>{t('usShops.none')}</Notice>
          ) : (
            <>
              <p className="max-w-[65ch] text-muted">
                {t('usShops.summary', {
                  shops: f.num(s.shops), kept: f.num(s.kept), read: f.num(s.readIn7Days), refused: f.num(s.refused), password: f.num(s.passwordPage), robots: f.num(s.robotsForbids),
                  waiting: f.num(s.waiting), other: f.num(s.other), off: f.num(s.offByYou),
                })}
              </p>
              <Notice tone={s.lane === 'paused' || s.stoppedOn ? 'warn' : 'neutral'}>
                {lane(s)}
                {s.laneWhy && ` ${s.laneWhy}`}
              </Notice>
              <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
                <li className="grid">
                  <StatTile label={t('usShops.tile.today')} value={f.num(s.sentToday)} change={t('usShops.tile.of', { n: f.num(s.dayLimit) })} />
                </li>
                <li className="grid">
                  <StatTile label={t('usShops.tile.hour')} value={f.num(s.sentThisHour)} change={t('usShops.tile.of', { n: f.num(s.hourLimit) })} />
                </li>
                <li className="grid">
                  <StatTile label={t('usShops.tile.data')} value={t('usShops.tile.mb', { n: f.num(megabytes(s.bytesToday), megabytes(s.bytesToday) < 10 ? 1 : 0) })} />
                </li>
                <li className="grid">
                  <StatTile
                    label={t('usShops.tile.items')}
                    value={s.itemsAbout ? t('usShops.tile.about', { n: f.num(s.items) }) : f.num(s.items)}
                    change={t('usShops.tile.from', { n: f.num(s.itemShops) })}
                    age={s.newestAt ? t('usShops.tile.newest', { when: f.relative(s.newestAt) }) : undefined}
                  />
                </li>
              </ul>
              {checkText(s) && <p className="text-sm">{t('usShops.check.line', { text: checkText(s)! })}</p>}
              <p className="text-sm text-muted">{t('usShops.round', { days: s.roundDays, oldest: s.oldestAt ? f.dayNear(today(Date.parse(s.oldestAt))) : '–' })}</p>
              <ShopTable groups={s.groups.map((g) => ({ value: g.code, label: g.name }))} off={s.groups.filter((g) => !g.on).map((g) => g.code)} />
            </>
          )
        }
      </Loaded>
    </section>
  )
}

function ShopTable({ groups, off }: { groups: { value: string; label: string }[]; off: string[] }) {
  const { t, f } = useI18n()
  const [state, setState] = useState('')
  const [group, setGroup] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const rows = useUsShops({ state: state || undefined, group: group || undefined, q: q.trim() || undefined, page: page === 1 ? undefined : page })
  const choose = (set: (value: string) => void) => (value: string) => {
    set(value)
    setPage(1)
  }
  return (
    <div className="space-y-3">
      <div className="grid gap-3 sm:grid-cols-3">
        <SelectField
          label={t('usShops.filter.state')}
          value={state}
          onChange={choose(setState)}
          options={[{ value: '', label: t('usShops.filter.all') }, { value: 'off', label: t('usShops.state.off') }, ...STATES.map((x) => ({ value: x, label: t(`usShops.state.${x}`) }))]}
        />
        <SelectField label={t('usShops.filter.group')} value={group} onChange={choose(setGroup)} options={[{ value: '', label: t('usShops.filter.allGroups') }, ...groups]} />
        <TextField label={t('usShops.filter.q')} value={q} onChange={choose(setQ)} />
      </div>
      <Loaded query={rows} rows={5}>
        {(data) =>
          data.rows.length === 0 ? (
            <Notice>{t('usShops.noRows')}</Notice>
          ) : (
            <div className={rows.isPlaceholderData ? 'opacity-60' : undefined}>
              <Card className="p-0">
                <Table
                  stack
                  cue
                  caption={t('usShops.tableTitle')}
                  head={[t('usShops.col.shop'), t('usShops.col.state'), t('usShops.col.read'), t('usShops.col.items'), t('usShops.col.pages'), t('usShops.col.action')]}
                  rows={data.rows.map((r) => ({
                    key: String(r.id),
                    cells: [
                      <span key="host" className="flex flex-col">
                        <span className="font-medium">{r.host}</span>
                        {r.groupName && <span className="text-caption text-muted">{r.groupName}</span>}
                      </span>,
                      <span key="state" className="inline-flex min-w-32 max-w-52 flex-col whitespace-normal">
                        <Tag tone={r.offByOwner ? 'neutral' : stateTone(r.state)}>{r.offByOwner ? t('usShops.state.off') : t(`usShops.state.${r.state}`)}</Tag>
                        {r.reason && SHOW_REASON.includes(r.state) && <span className="text-caption text-muted">{r.reason}</span>}
                        {r.onlyFirstPage && <span className="text-caption text-muted">{t('usShops.onlyFirst')}</span>}
                        {r.state === 'ok' && !r.offByOwner && r.group !== null && off.includes(r.group) && <span className="text-caption text-muted">{t('usShops.typeOff')}</span>}
                      </span>,
                      r.lastReadAt ? f.relative(r.lastReadAt) : t('usShops.never'),
                      f.num(r.items),
                      f.num(r.pagesToday),
                      <ShopAction key="action" row={r} />,
                    ],
                  }))}
                />
              </Card>
              <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={setPage} />
            </div>
          )
        }
      </Loaded>
    </div>
  )
}

/** Stop reading, or Read again. A shop that refused has no button: it is never asked again. */
function ShopAction({ row }: { row: UsShopRowDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const off = useAction(stop)
  const on = useAction(again)
  if (row.offByOwner && row.canReadAgain)
    return (
      <span className="inline-flex flex-col gap-1">
        <Button busy={on.isPending} onClick={() => on.mutate(row.id, { onSuccess: () => toast({ text: t('usShops.readAgainDone', { host: row.host }) }) })} aria-label={t('usShops.readAgainFor', { host: row.host })}>
          {t('usShops.readAgain')}
        </Button>
        <ActionError error={on.error} />
      </span>
    )
  if (row.state !== 'ok' && row.state !== 'waiting') return <span className="text-muted">–</span>
  return (
    <span className="inline-flex flex-col gap-1">
      <Button busy={off.isPending} onClick={() => off.mutate(row.id, { onSuccess: () => toast({ text: t('usShops.stopDone', { host: row.host }) }) })} aria-label={t('usShops.stopFor', { host: row.host })}>
        {t('usShops.stop')}
      </Button>
      <ActionError error={off.error} />
    </span>
  )
}
