import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useFindCoverage } from '../api/hooks'
import type { CoverageSiteDto, FindCoverageDto } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { useRecent } from '../lib/recent'
import { Icon } from './icons'
import { TypePriceLink } from './shops'
import { ExternalLink, linkClass, Section } from './ui'

const FEW = 6
/** Reasons of sites outside that do not let programs read them. */
const REFUSE = ['forbidden', 'refused', 'consent', 'personal']

/** Reasons that the server names, and their sentence. A reason that is new to this page says only that it is outside. */
export const LATER: Record<string, Key> = { next: 'cover.later.next', off: 'cover.later.off', rules: 'cover.later.rules', stopped: 'cover.later.stopped', notBuilt: 'cover.later.notBuilt' }
export const OUTSIDE: Record<string, Key> = {
  forbidden: 'cover.out.forbidden', refused: 'cover.out.refused', consent: 'cover.out.consent', personal: 'cover.out.personal', rulesNotRead: 'cover.out.rulesNotRead',
  programs: 'cover.out.programs', others: 'cover.out.others', noList: 'cover.out.noList',
}

/**
 * Who is in a list, who is not yet, and who never can be, with one click to search there. It never says that it knows every seller:
 * there are more than we know.
 */
export function Coverage({ q, kind, folded = false }: { q: string | null; kind: string | null; folded?: boolean }) {
  const { t } = useI18n()
  const coverage = useFindCoverage(q, kind).data
  if (!coverage) return null
  // Under an empty answer it is the third thing to read, so it is folded (docs/PLAN_0.12.md, section 6, finding 11).
  const Frame = folded ? Folded : Section
  if (coverage.known === 0)
    return (
      <Frame title={t('cover.title')}>
        <p className="text-sm text-muted">{t('cover.more')}</p>
      </Frame>
    )
  return (
    <Frame title={t('cover.title')} hint={<Summary coverage={coverage} />}>
      <div className="grid gap-x-10 gap-y-6 rounded-2xl bg-surface p-5 shadow-card sm:p-6 lg:grid-cols-2">
        <Part title={t('cover.in', { n: coverage.in.length })} sites={coverage.in} row={(x) => <InRow site={x} />} />
        <Part title={t('cover.later', { n: coverage.later.length })} sites={coverage.later} row={(x) => <LaterRow site={x} />} />
        <div className="lg:col-span-2">
          <Part title={t('cover.out', { n: coverage.outside.length })} hint={t('cover.outHint')} sites={coverage.outside} row={(x) => <OutRow site={x} georgian={coverage.georgian} />} wide />
        </div>
        <div className="space-y-2 border-t border-line pt-4 text-sm text-muted lg:col-span-2">
          <p>{t('cover.more')}</p>
          <p className="flex flex-wrap items-center gap-x-4 gap-y-1">
            <span>{t('cover.found')}</span>
            <Link to="/save-page" className={linkClass}>
              {t('cover.save')}
            </Link>
            <TypePriceLink q={q ?? undefined} />
          </p>
        </div>
      </div>
    </Frame>
  )
}

function Folded({ title, hint, children }: { title: string; hint?: ReactNode; children: ReactNode }) {
  return (
    <details className="group">
      <summary className="inline-flex min-h-11 cursor-pointer items-center gap-1.5 text-lg font-semibold">
        <Icon name="forward" className="size-4 text-muted transition-transform group-open:rotate-90" />
        {title}
      </summary>
      {hint && <p className="mb-3 max-w-[70ch] text-sm text-muted">{hint}</p>}
      {children}
    </details>
  )
}

function Summary({ coverage }: { coverage: FindCoverageDto }) {
  const { t } = useI18n()
  // "Mobile phones" is written small inside a sentence, "TVs" as it is.
  const what = coverage.kinds.map((x) => (/^\p{Lu}\p{Ll}/u.test(x.name) ? x.name[0].toLowerCase() + x.name.slice(1) : x.name)).join(', ') || t('cover.such')
  // Only when it is so: on the first days most sellers are only not read yet.
  const refuse = coverage.outside.filter((x) => x.reason !== null && REFUSE.includes(x.reason)).map((x) => x.name)
  return (
    <>
      {t('cover.summary', { known: coverage.known, what, canBeRead: coverage.canBeRead, read: coverage.read })}
      {coverage.read <= 1 && coverage.known > 1 && refuse.length > 0 && ` ${t('cover.badly', { sites: refuse.slice(0, 3).join(', '), n: refuse.length })}`}
    </>
  )
}

function Part({ title, hint, sites, row, wide = false }: { title: string; hint?: string; sites: CoverageSiteDto[]; row: (site: CoverageSiteDto) => ReactNode; wide?: boolean }) {
  const { t } = useI18n()
  const [all, setAll] = useState(false)
  const shown = all ? sites : sites.slice(0, FEW)
  return (
    <div className="min-w-0 space-y-2">
      <h3 className="font-semibold">{title}</h3>
      {hint && <p className="text-sm text-muted">{hint}</p>}
      {sites.length === 0 ? (
        <p className="text-sm text-muted">{t('cover.none')}</p>
      ) : (
        <ul className={`text-sm ${wide ? 'grid gap-x-8 gap-y-2.5 md:grid-cols-2' : 'space-y-2'}`}>
          {shown.map((x) => (
            <li key={x.name} className="min-w-0">
              {row(x)}
            </li>
          ))}
        </ul>
      )}
      {sites.length > FEW && (
        <button type="button" className={`text-sm ${linkClass}`} aria-expanded={all} onClick={() => setAll(!all)}>
          {all ? t('common.showLess') : t('cover.showMore', { n: sites.length - FEW })}
        </button>
      )}
    </div>
  )
}

function InRow({ site }: { site: CoverageSiteDto }) {
  const { t, f } = useI18n()
  return (
    <p className="flex flex-wrap justify-between gap-x-3">
      <span className="font-medium">{site.name}</span>
      <span className="text-muted tabular-nums">
        {[
          t('cover.goods', { n: site.goods, count: f.num(site.goods) }),
          site.allGoods !== null && site.ofAll !== null && site.allGoods < site.ofAll && t('cover.ofAll', { read: f.num(site.allGoods), all: f.num(site.ofAll) }),
          site.seenOn && t('cover.seen', { day: f.dayMonth(site.seenOn) }),
        ]
          .filter(Boolean)
          .join(' · ')}
      </span>
    </p>
  )
}

function LaterRow({ site }: { site: CoverageSiteDto }) {
  const { t, f } = useI18n()
  const reason = site.reason && LATER[site.reason]
  return (
    <p>
      <span className="font-medium">{site.name}</span>
      <span className="text-muted">
        {' '}
        {reason ? t(reason, { day: site.nextOn ? f.dayMonth(site.nextOn) : '' }) : t('cover.later.other')}
      </span>
      {site.reason === 'rules' && (
        <>
          {' '}
          <Link to="/settings/sites?state=rules" className={linkClass}>
            {t('sites.readRules')}
          </Link>
        </>
      )}
    </p>
  )
}

/** Search links were mostly never opened. One that does not work is hidden in this browser, and the start page is shown. */
function OutRow({ site, georgian }: { site: CoverageSiteDto; georgian: string | null }) {
  const { t } = useI18n()
  const broken = useRecent('broken-links')
  const reason = site.reason && OUTSIDE[site.reason]
  const search = broken.values.includes(site.name) ? null : site.link
  const link = search ?? site.home
  return (
    <div className="space-y-0.5">
      <p>
        <span className="font-medium">{site.name}</span> <span className="text-muted">{reason ? t(reason) : t('cover.out.other')}</span>
      </p>
      <p className="flex flex-wrap gap-x-4">
        {link && <ExternalLink href={link}>{search ? t('cover.searchThere') : t('cover.openThere')}</ExternalLink>}
        {search && site.georgianLink && georgian && site.georgianLink !== site.link && (
          <ExternalLink href={site.georgianLink}>
            <span>
              {t('cover.searchGeorgian')} <span lang="ka">{georgian}</span>
            </span>
          </ExternalLink>
        )}
        {search && (
          <button type="button" className="text-muted hover:text-link" onClick={() => broken.add(site.name)}>
            {t('cover.linkBroken')}
          </button>
        )}
      </p>
    </div>
  )
}
