import { useState } from 'react'
import { Link } from 'react-router'
import { isRunning, useLiveChecks, useSearch } from '../api/hooks'
import type { CategoryNodeDto, LiveCheckDto } from '../api/types'
import { Discovery } from '../components/Discovery'
import { isRefused, SAVE_SITES, SaveLink, useDomain } from '../components/domain'
import { SearchForm } from '../components/SearchForm'
import { checkWordsPath, firstPath, Hit, SecondHandResults } from '../components/SecondHandSearch'
import { Tile, withListingsFirst } from '../components/Tiles'
import { Button, ButtonLink, linkClass, Loaded, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { useFilterParams } from '../lib/useParams'

/** Used things: what is worth buying, and the pages that belong to it. */
export function SecondHandPage() {
  const { t } = useI18n()
  const q = useFilterParams().get('q').trim()
  const search = useSearch(q)

  return (
    <Page
      title={t('nav.secondHand')}
      actions={
        <>
          <ButtonLink to={checkWordsPath(q)}>{t('nav.check')}</ButtonLink>
          <ButtonLink to="/market">{t('nav.market')}</ButtonLink>
          <ButtonLink to="/resell/purchases">{t('nav.flips')}</ButtonLink>
        </>
      }
    >
      <SearchForm placeholder={t('home.placeholder')} firstAnswer={search.data && !search.isPlaceholderData ? firstPath(q, search.data) : null} />
      {q.length > 1 ? (
        <Loaded query={search} rows={2}>
          {(data) => <SecondHandResults q={q} data={data} />}
        </Loaded>
      ) : (
        <>
          <MyChecks />
          <div className="space-y-2">
            <Places />
            <WhatWeSee />
          </div>
          <Discovery />
        </>
      )}
    </Page>
  )
}

const DAY = 86_400_000
const isRecent = (check: LiveCheckDto) => isRunning(check) || Date.now() - new Date(check.createdAt).getTime() < DAY

/** A check goes on when the customer leaves it, so this is the way back. Saved ones are on the watch list after a day. */
function MyChecks() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const checks = (useLiveChecks().data ?? []).filter(isRecent)
  if (checks.length === 0) return null
  const row = (check: LiveCheckDto) => {
    const node = domain.node(check.query.categoryCode)
    return (
      <Hit
        key={check.id}
        to={`/checks/${check.id}`}
        name={node ? domain.fullName(check.query, node) : check.name}
        note={[t(`live.status.${check.status}`), !isRunning(check) && check.expiresAt !== null && t('live.expires', { when: f.dateTime(check.expiresAt) })]}
      />
    )
  }
  return (
    <Section title={t('live.yours')}>
      <RowList>{checks.slice(0, 2).map(row)}</RowList>
      {checks.length > 2 && (
        <details className="mt-3">
          <summary className={`w-fit text-sm ${linkClass}`}>{t('live.older', { n: checks.length - 2 })}</summary>
          <div className="mt-3">
            <RowList>{checks.slice(2).map(row)}</RowList>
          </div>
        </details>
      )}
    </Section>
  )
}

const FEW = 6
const NAMED = 4

function Places() {
  const { t } = useI18n()
  const domain = useDomain()
  const [all, setAll] = useState(false)
  const places = domain.children(null)
  const sorted = all ? places : withListingsFirst(places)
  return (
    <section aria-label={t('home.places')}>
      <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3 sm:gap-3 xl:grid-cols-6">
        {(all ? sorted : sorted.slice(0, FEW)).map((node, i) => (
          // On a phone the good deals have to fit on the first screen too.
          <li key={node.code} className={!all && i >= 4 ? 'max-sm:hidden' : undefined}>
            <Tile node={node} />
          </li>
        ))}
      </ul>
      {places.length > FEW && (
        <Button kind="plain" className="mt-1" aria-expanded={all} onClick={() => setAll(!all)}>
          {all ? t('home.fewer') : t('home.all', { n: places.length })}
        </Button>
      )}
    </section>
  )
}

/** Where we never knew the place on the site, nothing has stopped. */
const isLost = (node: CategoryNodeDto) => isRefused(node) && node.sites.some((s) => s.health === 'blocked' && s.categoryKnown)

/** So that nobody takes our picture for the whole market, or an empty list for "no offers". */
function WhatWeSee() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const places = domain.children(null)
  if (places.length === 0) return null
  // A whole part of the market, or what is refused inside it.
  const stopped = places.flatMap((x) => (isLost(x) ? [x] : domain.children(x.code).filter(isLost))).map((x) => x.label)
  const named = stopped.slice(0, NAMED).join(', ')
  const seen = places.filter((x) => x.listingCount > 0)
  const listings = seen.reduce((sum, x) => sum + x.listingCount, 0)
  return (
    <div className="max-w-[70ch] space-y-1 text-sm text-muted">
      {stopped.length > 0 && (
        <p>
          {t('home.stopped', { places: stopped.length > NAMED ? t('home.stoppedMore', { places: named, n: stopped.length - NAMED }) : named })}{' '}
          <Link to="/settings/sites" className={linkClass}>
            {t('noDeal.sites')}
          </Link>{' '}
          <SaveLink sources={SAVE_SITES} />
        </p>
      )}
      <p>
        {seen.length === 0 ? t('home.seeNothing') : t('home.see', { count: f.num(listings), n: seen.length, total: places.length })}{' '}
        <Link to="/categories" className={linkClass}>
          {t('home.seeLink')}
        </Link>
      </p>
    </div>
  )
}
