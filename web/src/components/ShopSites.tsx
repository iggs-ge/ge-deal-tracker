import { useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { api } from '../api/client'
import { useAction, useSamePairs, useSaveShopSettings, useShopSettings } from '../api/hooks'
import type { NoRobotsDto, RulesAnswer, SourceDto, SourcesUpdateDto, SourceStateDto } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { hostOf, SHOP_GROUPS } from '../lib/shops'
import { useRecent } from '../lib/recent'
import { SelectField, Switch, TextField } from './forms'
import { Icon } from './icons'
import { useToast } from './toast'
import { ActionError, Button, ButtonLink, chipClass, ExternalLink, linkClass, Notice, Section, Tag, type Tone } from './ui'

/** A price that is older does not count any more, so a longer round is not "in time". */
const CURRENT_DAYS = 7
const OWN = 'own'
/** Lists of offers and other sites that are not one shop. */
const OTHER = 'other'
const FIRST_ROWS = 5
/** Sites that wait for an answer: the first ones, then "Show more" (docs/PLAN_0.12.md, section 6, finding 10: the page fits in fewer screens). */
const FIRST_ASKED = 3
export const SITE_STATES = ['needsYou', 'rules', 'stopped', 'off', 'never', 'ok'] as const
export type SiteState = (typeof SITE_STATES)[number]

/** One state for each shop site, the most urgent one. */
export const stateOf = (x: SourceDto): SiteState =>
  x.blockedAt ? 'stopped' : x.needsYou === 'readRules' ? 'rules' : x.needsYou ? 'needsYou' : !x.enabled ? 'off' : x.health === 'neverRun' ? 'never' : 'ok'
const OFF_BECAUSE: Record<string, Key> = { shopify: 'sites.offBecause.shopify', adults: 'sites.offBecause.adults', noRobots: 'sites.offBecause.noRobots' }
const STATE_TONE: Record<SiteState, Tone> = { needsYou: 'warn', rules: 'warn', stopped: 'bad', off: 'neutral', never: 'neutral', ok: 'good' }
const inTime = (x: SourceDto) => stateOf(x) === 'ok' && x.roundDays !== null && x.roundDays <= CURRENT_DAYS
/** "Need you" with the rule of Data health and of "Data today": a trouble in needsYou. A site that is off and stopped is stopped, but needs nothing now. */
const needYou = (sites: SourceDto[]) => {
  const needs = sites.filter((x) => x.needsYou !== null).length
  const rules = sites.filter((x) => x.needsYou === 'readRules').length
  const stopped = sites.filter((x) => x.needsYou === 'stopped').length
  return { needs, rules, stopped, other: needs - rules - stopped }
}
/** A group that this web app does not know yet keeps its code. */
function useGroupName() {
  const { t } = useI18n()
  return (g: string) => (g === OWN || g === OTHER || SHOP_GROUPS.includes(g) ? t(`group.${g}` as Key) : g)
}
/** Off until the customer switches this one on by itself. */
const waitsForYou = (x: SourceDto) => !x.enabled && x.offBecause !== null
const groupOf = (x: SourceDto) => (x.own ? OWN : (x.shopGroup ?? OTHER))
const CLASSES = ['needsYou', 'errors', 'fine'] as const
/** Stopped, or failing: an error. A trouble that waits for an answer: needs you. All the rest is no trouble, also a site not read yet or off by choice; its line counts those. */
const classOf = (x: SourceDto): (typeof CLASSES)[number] => (x.blockedAt || x.health === 'error' ? 'errors' : x.needsYou ? 'needsYou' : 'fine')

/**
 * Up to 300 shop sites as rows, filtered by group, state and words, and changed many at once with Undo. `card` opens the settings of one.
 */
export function ShopSites({ sites, card }: { sites: SourceDto[]; card: (site: SourceDto) => ReactNode }) {
  const { t, f } = useI18n()
  const pairs = useSamePairs(1).data?.total ?? 0
  const [params, setParams] = useSearchParams()
  const toast = useToast()
  const groupName = useGroupName()
  const [chosen, setChosen] = useState<string[]>([])
  const [open, setOpen] = useState<string | null>(null)
  const [wide, setWide] = useState<string[]>([])
  /** No trouble as the owner opened or closed it; until then it is open only for a filter. */
  const [fold, setFold] = useState<boolean | null>(null)
  const group = params.get('group') ?? ''
  const state = SITE_STATES.find((x) => x === params.get('state')) ?? ''
  const words = (params.get('site') ?? '').trim().toLowerCase()
  const filter = (key: string, value: string) =>
    setParams((now) => {
      const next = new URLSearchParams(now)
      if (value) next.set(key, value)
      else next.delete(key)
      return next
    }, { replace: true })
  const change = useAction((input: SourcesUpdateDto) => api.put<SourceStateDto[]>('/sources', input), 'sources')
  const shown = sites.filter((x) => (!group || groupOf(x) === group || x.sells.includes(group)) && (!state || stateOf(x) === state) && (!words || `${x.name} ${x.baseUrl}`.toLowerCase().includes(words)))
  const count = (s: SiteState) => sites.filter((x) => stateOf(x) === s).length
  // Without a filter each group shows its first rows, so that 300 sites stay one page that can be read; a filter shows all it finds.
  const filtered = Boolean(group || state || words)
  const goodOpen = fold ?? filtered
  const classes = CLASSES.map((c) => {
    const own = shown.filter((x) => classOf(x) === c)
    const cut = !filtered && !wide.includes(c) && own.length > FIRST_ROWS
    return { c, own, cut, rows: cut ? own.slice(0, FIRST_ROWS) : own }
  })
  /** "Choose these" chooses only the sites on screen: a switch never changes a site that is folded away or behind "Show more". */
  const onScreen = classes.flatMap((x) => (x.c === 'fine' && !goodOpen ? [] : x.rows))

  /** Undo sets each site back as it was, in at most four changes. */
  function undo(before: SourceStateDto[]) {
    for (const enabled of [true, false])
      for (const firstForMe of [true, false]) {
        const codes = before.filter((x) => x.enabled === enabled && x.firstForMe === firstForMe).map((x) => x.code)
        if (codes.length > 0) change.mutate({ codes, enabled, firstForMe })
      }
  }
  function many(part: Omit<SourcesUpdateDto, 'codes'>, done: Key) {
    // A site that is off for a decision of the owner (offBecause) is switched on only by its own switch.
    const decide = part.enabled ? sites.filter((x) => chosen.includes(x.code) && waitsForYou(x)).map((x) => x.code) : []
    const codes = chosen.filter((x) => !decide.includes(x))
    change.mutate(
      { codes, ...part },
      {
        onSuccess: (before) => {
          setChosen([])
          const skipped = codes.length - before.length
          toast({
            text: [t(done, { n: before.length }), skipped > 0 && t('sites.many.skipped', { n: skipped }), decide.length > 0 && t('sites.many.decide', { n: decide.length })].filter(Boolean).join(' '),
            actions: [{ label: t('common.undo'), run: () => undo(before) }],
          })
        },
      },
    )
  }

  return (
    <div className="space-y-6">
      <p className="max-w-[80ch] text-sm text-muted">
        {t('sites.summary', { on: sites.filter((x) => x.enabled).length, inTime: sites.filter(inTime).length, never: count('never'), ...needYou(sites) })}
      </p>
      {/* Filter first (docs/PLAN_0.12.md, section 6, finding 10). */}
      <div className="grid gap-3 sm:grid-cols-3">
        <SelectField label={t('sites.filter.group')} value={group} onChange={(x) => filter('group', x)} options={[{ value: '', label: t('common.any') }, ...[...SHOP_GROUPS, OTHER, OWN].map((x) => ({ value: x, label: groupName(x) }))]} />
        <SelectField label={t('sites.filter.state')} value={state} onChange={(x) => filter('state', x)} options={[{ value: '', label: t('common.any') }, ...SITE_STATES.map((x) => ({ value: x, label: t('sites.stateCount', { state: t(`sites.state.${x}`), n: count(x) }) }))]} />
        <TextField label={t('sites.filter.words')} value={params.get('site') ?? ''} onChange={(x) => filter('site', x)} />
      </div>
      <FirstQuestion sites={sites} />
      <ReadRules sites={sites.filter((x) => stateOf(x) === 'rules')} />
      <NoRobots sites={sites.filter((x) => x.needsYou === 'noRobots' && !x.blockedAt)} />
      <MovedAway sites={sites.filter((x) => x.enabled && !x.blockedAt)} />
      <div className="sticky top-14 z-20 flex flex-wrap items-center gap-2 rounded-2xl bg-surface/95 px-4 py-2.5 shadow-card backdrop-blur lg:top-2" aria-live="polite">
        <span className="mr-2 text-sm text-muted">{chosen.length > 0 ? t('sites.many.chosen', { n: chosen.length }) : t('sites.many.none')}</span>
        <Button disabled={chosen.length === 0} busy={change.isPending} onClick={() => many({ enabled: true, firstForMe: null }, 'sites.many.onDone')}>
          {t('sites.many.on')}
        </Button>
        <Button disabled={chosen.length === 0} busy={change.isPending} onClick={() => many({ enabled: false, firstForMe: null }, 'sites.many.offDone')}>
          {t('sites.many.off')}
        </Button>
        <Button disabled={chosen.length === 0} busy={change.isPending} onClick={() => many({ enabled: null, firstForMe: true }, 'sites.many.firstDone')}>
          {t('sites.many.first')}
        </Button>
        {onScreen.length > 0 && (
          <Button kind="plain" onClick={() => setChosen(chosen.length === onScreen.length ? [] : onScreen.map((x) => x.code))}>
            {chosen.length === onScreen.length ? t('sites.many.clear') : t('sites.many.all', { n: onScreen.length })}
          </Button>
        )}
        <ActionError error={change.error} />
      </div>
      {shown.length === 0 && <p className="text-muted">{t('sites.noneFits')}</p>}
      {/* Three groups by what they need, each with its count; No trouble is folded until a filter asks for it (docs/PLAN_0.12.md, section 6, finding 10). */}
      {classes.map(({ c, own, cut, rows: first }) => {
        if (own.length === 0) return null
        const name = t(`sites.class.${c}`)
        const rows = (
          <>
            <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
              {first.map((x) => (
                <li key={x.code}>
                  <Row
                    site={x}
                    group={groupName(groupOf(x))}
                    chosen={chosen.includes(x.code)}
                    onChoose={(on) => setChosen(on ? [...chosen, x.code] : chosen.filter((code) => code !== x.code))}
                    open={open === x.code}
                    onOpen={() => setOpen(open === x.code ? null : x.code)}
                  />
                  {open === x.code && <div className="bg-well/50 p-4 sm:p-5">{card(x)}</div>}
                </li>
              ))}
            </ul>
            {cut && (
              <Button kind="plain" className="mt-1" onClick={() => setWide([...wide, c])}>
                {t('cover.showMore', { n: own.length - FIRST_ROWS })}
              </Button>
            )}
          </>
        )
        const heading = (
          <>
            <span className="whitespace-nowrap">{name}</span>{' '}
            <span className="text-sm font-normal text-muted">
              {c === 'fine'
                ? t('sites.fineCount', { n: own.length, inTime: own.filter(inTime).length, never: own.filter((x) => stateOf(x) === 'never').length, off: own.filter((x) => stateOf(x) === 'off').length })
                : t('sites.groupCount', { n: own.length, inTime: own.filter(inTime).length })}
            </span>
          </>
        )
        return (
          <section key={c} aria-label={name}>
            {c === 'fine' ? (
              <details className="group" open={goodOpen || undefined} onToggle={(e) => setFold(e.currentTarget.open)}>
                <summary className="mb-2 inline-flex min-h-11 cursor-pointer items-center gap-1.5 font-semibold">
                  <Icon name="forward" className="size-3.5 text-muted transition-transform group-open:rotate-90" />
                  {heading}
                </summary>
                {rows}
              </details>
            ) : (
              <>
                <h3 className="mb-2 flex flex-wrap items-baseline gap-x-2 font-semibold">{heading}</h3>
                {rows}
              </>
            )}
          </section>
        )
      })}
      <p className="flex flex-wrap gap-x-5 text-sm">
        <Link to="/settings/sites/unsorted" className={linkClass}>
          {t('unsorted.title')}
        </Link>
        {pairs > 0 && (
          <Link to="/settings/sites/unsorted?tab=same" className={linkClass}>
            {t('pairs.count', { n: pairs, count: f.num(pairs) })}
          </Link>
        )}
        <span className="text-muted">{t('sites.ofSites', { n: f.num(sites.length) })}</span>
      </p>
    </div>
  )
}

/** Two lines on a phone, one on a wide screen. */
function Row({ site, group, chosen, onChoose, open, onOpen }: { site: SourceDto; group: string; chosen: boolean; onChoose: (on: boolean) => void; open: boolean; onOpen: () => void }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const save = useAction((enabled: boolean) => api.put(`/sources/${encodeURIComponent(site.code)}`, { enabled, minSecondsBetweenRequests: site.minSecondsBetweenRequests, dailyPageLimit: site.dailyPageLimit, readEveryDays: null }))
  const state = stateOf(site)
  const goods = site.siteGoods !== null && site.siteGoods > site.goods ? t('sites.goodsOf', { n: f.num(site.goods), all: f.num(site.siteGoods) }) : t('cover.goods', { n: site.goods, count: f.num(site.goods) })
  return (
    <div className="grid grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1 px-4 py-3 sm:px-5 md:grid-cols-[auto_minmax(10rem,1.2fr)_minmax(8rem,1fr)_minmax(8rem,1fr)_minmax(10rem,1.3fr)_auto]">
      <label className="grid size-6 shrink-0 cursor-pointer place-items-center">
        <input type="checkbox" checked={chosen} onChange={(e) => onChoose(e.target.checked)} aria-label={t('sites.choose', { name: site.name })} className="size-5 accent-accent" />
      </label>
      <button type="button" aria-expanded={open} onClick={onOpen} className="flex min-w-0 items-center gap-1.5 text-left font-medium hover:text-link">
        <Icon name="forward" className={`size-3.5 shrink-0 text-muted transition-transform ${open ? 'rotate-90' : ''}`} />
        <span className="truncate">{site.name}</span>
        {site.firstForMe && <span className="shrink-0 text-xs font-normal text-muted">{t('sites.firstForMe')}</span>}
      </button>
      <span className="col-start-2 row-start-2 text-sm text-muted tabular-nums md:col-start-auto md:row-start-auto">
        {group} · {goods}
      </span>
      <span className="col-start-2 row-start-3 text-sm text-muted md:col-start-auto md:row-start-auto">
        {waitsForYou(site)
          ? t((site.offBecause && OFF_BECAUSE[site.offBecause]) || 'sites.offBecause.other')
          : [site.roundDays !== null && t('sites.round', { n: site.roundDays }), site.nextOn && t('sites.next', { day: f.dayMonth(site.nextOn) })].filter(Boolean).join(' · ') || '–'}
      </span>
      <span className="col-start-2 row-start-4 text-sm md:col-start-auto md:row-start-auto">
        <Tag tone={STATE_TONE[state]}>{state === 'needsYou' && site.needsYou ? t(`trouble.${site.needsYou}`) : t(`sites.state.${state}`)}</Tag>
      </span>
      <span className="col-start-3 row-span-2 row-start-1 md:col-start-auto md:row-span-1 md:row-start-auto">
        <Switch
          checked={site.enabled}
          disabled={save.isPending || state === 'rules'}
          onChange={(on) => save.mutate(on, { onSuccess: () => toast({ text: t(on ? 'sites.switchedOn' : 'sites.switchedOff', { name: site.name }), actions: [{ label: t('common.undo'), run: () => save.mutate(!on) }] }) })}
          label={t('sites.enabledLabel', { name: site.name })}
        />
      </span>
    </div>
  )
}

/** Sites that stay off until the customer read their rules. The largest first, each with its link and three answers. */
function ReadRules({ sites }: { sites: SourceDto[] }) {
  const { t, f } = useI18n()
  const [all, setAll] = useState(false)
  if (sites.length === 0) return null
  const sorted = sites.toSorted((a, b) => (b.siteGoods ?? 0) - (a.siteGoods ?? 0))
  return (
    <Section title={t('sites.rules.title', { n: sites.length })} hint={t('sites.rules.hint')} folded>
      <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
        {(all ? sorted : sorted.slice(0, FIRST_ASKED)).map((x) => (
          <li key={x.code} className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4 py-3.5 sm:px-5">
            <div className="min-w-0">
              <p className="font-medium">{x.name}</p>
              <p className="text-sm text-muted">
                {x.siteGoods !== null && <span>{t('cover.goods', { n: x.siteGoods, count: f.num(x.siteGoods) })} · </span>}
                {x.termsUrl ? <ExternalLink href={x.termsUrl}>{t('sites.rules.open')}</ExternalLink> : <ExternalLink href={x.baseUrl}>{t('sites.open')}</ExternalLink>}
              </p>
            </div>
            <RulesAnswers site={x} />
          </li>
        ))}
      </ul>
      {sorted.length > FIRST_ASKED && (
        <Button kind="plain" className="mt-2" onClick={() => setAll(!all)}>
          {all ? t('common.showLess') : t('cover.showMore', { n: sorted.length - FIRST_ASKED })}
        </Button>
      )}
    </Section>
  )
}

/** The three answers about the rules of a site, on its card and in the table of Data health. */
export function RulesAnswers({ site }: { site: SourceDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const answer = useAction((value: RulesAnswer) => api.post(`/sources/${encodeURIComponent(site.code)}/rules`, { answer: value }))
  // A source abroad stays off after "They allow it": its key comes next (ShopLooker).
  const done = (value: RulesAnswer) => (site.abroad && value === 'read' ? 'sites.rules.done.readAbroad' : (`sites.rules.done.${value}` as const))
  const send = (value: RulesAnswer) => answer.mutate(value, { onSuccess: () => toast({ text: t(done(value), { name: site.name }) }) })
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button kind="primary" busy={answer.isPending} onClick={() => send('read')}>
        {t('sites.rules.read')}
      </Button>
      <Button busy={answer.isPending} onClick={() => send('forbidden')}>
        {t('sites.rules.forbidden')}
      </Button>
      <Button kind="plain" busy={answer.isPending} onClick={() => send('notSure')}>
        {t('sites.rules.notSure')}
      </Button>
      <ActionError error={answer.error} />
    </div>
  )
}

/** Shops whose robots.txt is a page of the shop. Nothing is read there until the customer has read their rules and said Yes or No. */
function NoRobots({ sites }: { sites: SourceDto[] }) {
  const { t } = useI18n()
  const [all, setAll] = useState(false)
  if (sites.length === 0) return null
  return (
    <Section title={t('sites.noRobots.title', { n: sites.length })} hint={t('sites.noRobots.hint')} folded>
      <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
        {(all ? sites : sites.slice(0, FIRST_ASKED)).map((x) => (
          <li key={x.code} className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4 py-3.5 sm:px-5">
            <div className="min-w-0 max-w-[60ch]">
              <p className="font-medium">{x.name}</p>
              <p className="text-sm text-muted">{t('sites.noRobots.text', { name: x.name })}</p>
              <p className="flex flex-wrap gap-x-4 text-sm">
                {x.termsUrl && <ExternalLink href={x.termsUrl}>{t('sites.rules.open')}</ExternalLink>}
                <ExternalLink href={x.baseUrl}>{t('sites.noRobots.home')}</ExternalLink>
              </p>
            </div>
            <NoRobotsAnswers site={x} />
          </li>
        ))}
      </ul>
      {sites.length > FIRST_ASKED && (
        <Button kind="plain" className="mt-2" onClick={() => setAll(!all)}>
          {all ? t('common.showLess') : t('cover.showMore', { n: sites.length - FIRST_ASKED })}
        </Button>
      )}
    </Section>
  )
}

export function NoRobotsAnswers({ site }: { site: SourceDto }) {
  const { t } = useI18n()
  const toast = useToast()
  const answer = useAction((yes: boolean) => api.post(`/sources/${encodeURIComponent(site.code)}/no-robots`, { yes } satisfies NoRobotsDto))
  const send = (yes: boolean) => answer.mutate(yes, { onSuccess: () => toast({ text: t(yes ? 'sites.noRobots.done.yes' : 'sites.noRobots.done.no', { name: site.name }) }) })
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button kind="primary" busy={answer.isPending} onClick={() => send(true)}>
        {t('sites.noRobots.yes')}
      </Button>
      <Button busy={answer.isPending} onClick={() => send(false)}>
        {t('sites.noRobots.no')}
      </Button>
      <ActionError error={answer.error} />
    </div>
  )
}

/** Lists that a shop sends to another site. The app never follows it there; the other lists of the shop go on. */
function MovedAway({ sites }: { sites: SourceDto[] }) {
  const { t } = useI18n()
  const lists = sites.flatMap((site) => site.moved.filter((x) => x.otherSite).map((moved) => ({ site, moved })))
  if (lists.length === 0) return null
  return (
    <Section title={t('sites.moved.title', { n: lists.length })} hint={t('sites.moved.hint')} folded>
      <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
        {lists.map(({ site, moved }) => (
          <li key={`${site.code} ${moved.list}`} className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2 px-4 py-3.5 sm:px-5">
            <div className="min-w-0 max-w-[60ch]">
              <p className="font-medium">{site.name}</p>
              <p className="text-sm text-muted">{t('sites.moved.text', { list: moved.list, host: hostOf(moved.to) })}</p>
            </div>
            <LeaveOut site={site} list={moved.list} />
          </li>
        ))}
      </ul>
    </Section>
  )
}

function LeaveOut({ site, list }: { site: SourceDto; list: string }) {
  const { t } = useI18n()
  const toast = useToast()
  const leave = useAction(() => api.post(`/sources/${encodeURIComponent(site.code)}/lists/${encodeURIComponent(list)}/leave-out`, {}))
  const again = useAction(() => api.post(`/sources/${encodeURIComponent(site.code)}/lists/${encodeURIComponent(list)}/read-again`, {}))
  const busy = leave.isPending || again.isPending
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button busy={busy} onClick={() => leave.mutate(undefined, { onSuccess: () => toast({ text: t('sites.moved.done', { list, name: site.name }) }) })}>
        {t('sites.moved.leaveOut')}
      </Button>
      <Button busy={busy} onClick={() => again.mutate(undefined, { onSuccess: () => toast({ text: t('sites.moved.readAgainDone', { list, name: site.name }) }) })}>
        {t('sites.moved.readAgain')}
      </Button>
      <ActionError error={leave.error ?? again.error} />
    </div>
  )
}

/** Asked once, while many shops were never read: which groups come first. Skipping is fine, then all groups take turns. */
function FirstQuestion({ sites }: { sites: SourceDto[] }) {
  const { t } = useI18n()
  const settings = useShopSettings().data
  const groupName = useGroupName()
  const save = useSaveShopSettings()
  const skipped = useRecent('first-groups')
  const [groups, setGroups] = useState<string[]>([])
  const waiting = sites.filter((x) => stateOf(x) === 'never').length
  if (!settings || settings.firstGroups.length > 0 || waiting < 10 || skipped.values.length > 0) return null
  return (
    <Notice title={t('sites.first.title')}>
      <p>{t('sites.first.text', { n: waiting })}</p>
      {/* The 16 kinds are folded: on a phone they are a long column (docs/PLAN_0.12.md, section 6, finding 10). */}
      <details className="group mt-2">
        <summary className="inline-flex min-h-11 cursor-pointer items-center gap-1.5 font-medium">
          <Icon name="forward" className="size-3.5 text-muted transition-transform group-open:rotate-90" />
          {t('sites.first.choose')}
        </summary>
      <div className="mt-1 flex flex-wrap gap-2" role="group" aria-label={t('sites.first.title')}>
        {SHOP_GROUPS.map((g) => (
          <button
            key={g}
            type="button"
            aria-pressed={groups.includes(g)}
            onClick={() => setGroups(groups.includes(g) ? groups.filter((x) => x !== g) : [...groups, g])}
            className={`${chipClass} ${groups.includes(g) ? 'bg-accent text-white' : 'bg-surface text-ink shadow-card hover:bg-well'}`}
          >
            {groupName(g)}
          </button>
        ))}
      </div>
      <div className="mt-3">
        <Button kind="primary" disabled={groups.length === 0} busy={save.isPending} onClick={() => save.mutate(() => ({ firstGroups: groups }))}>
          {t('sites.first.save')}
        </Button>
      </div>
      </details>
      <Button kind="plain" className="mt-1" onClick={() => skipped.add('skipped')}>
        {t('sites.first.skip')}
      </Button>
      <ActionError error={save.error} />
    </Notice>
  )
}

export function AddShopLink() {
  const { t } = useI18n()
  return (
    <ButtonLink kind="primary" to="/settings/sites/add">
      {t('look.add')}
    </ButtonLink>
  )
}
