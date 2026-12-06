import type { ReactNode } from 'react'
import { useSources } from '../api/hooks'
import type { CategorySiteDto, EmptyReason, ProductQuery } from '../api/types'
import { useI18n } from '../i18n'
import { checkPath } from '../lib/products'
import { isStopped, SaveLink, useDomain } from './domain'
import { ButtonLink, EmptyState, ExternalLink } from './ui'
import { useWider } from './Wider'

/**
 * The one answer to "there is nothing here": the true reason, then what works now. It never says that something is in progress
 * when nothing runs.
 */
export function Nothing({
  reason,
  name,
  sites,
  query,
  withoutWords,
  actions,
}: {
  reason: EmptyReason
  name: string
  sites: CategorySiteDto[]
  query: ProductQuery
  /** How many there would be without the words in the title. */
  withoutWords: number
  actions?: ReactNode
}) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const sources = useSources().data
  const named = sites.filter((s) => isStopped(s) === (reason === 'siteStopped'))
  const other = useWider(query, sites)
  // What is hidden by a filter is here, not somewhere else.
  const wider = reason === 'nothingFound' ? null : other
  return (
    <EmptyState
      title={wider ? t('wider.title', { name, wider: wider.wider }) : t(`empty.${reason}.title`, { name })}
      action={
        <>
          {wider?.links}
          <ButtonLink kind={wider ? 'secondary' : 'primary'} to={checkPath(query)}>
            {t('nav.check')}
          </ButtonLink>
          <SaveLink button sources={sites.filter(isStopped).map((s) => s.sourceCode)} />
          {actions}
        </>
      }
    >
      <p>{wider?.text ?? t(`empty.${reason}`, { sites: domain.siteNames(named.map((s) => s.sourceCode)) || t('empty.anySite') })}</p>
      {withoutWords > 0 && <p>{t('empty.withoutWords', { n: withoutWords, count: f.num(withoutWords) })}</p>}
      <p className="mt-3">{t('empty.now')}</p>
      <p className="mt-3 flex flex-wrap justify-center gap-x-4 gap-y-1 text-sm">
        {sites.map((site) => {
          const source = sources?.find((s) => s.code === site.sourceCode)
          return (
            source && (
              <ExternalLink key={site.sourceCode} href={source.baseUrl}>
                {t('empty.lookYourself', { site: source.name })}
              </ExternalLink>
            )
          )
        })}
      </p>
    </EmptyState>
  )
}
