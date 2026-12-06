import type { CategorySiteDto, ProductQuery } from '../api/types'
import { useI18n } from '../i18n'
import { productPath, titleWord } from '../lib/products'
import { canRead, isStopped, useDomain } from './domain'
import { ButtonLink } from './ui'

/**
 * Where to look when no site can be read for this place, but one has it inside a wider category: gancxadebebi.ge has chairs only
 * together with all furniture. Null when the place itself can be read, or when there is no such category.
 */
export function useWider({ categoryCode, filters }: ProductQuery, sites: CategorySiteDto[]) {
  const { t } = useI18n()
  const domain = useDomain()
  const site = canRead(sites) ? undefined : sites.find((s) => !isStopped(s) && s.widerCode)
  const node = domain.node(site?.widerCode ?? null)
  if (!site || !node) return null
  const wider = node.label
  const word = filters.title ? '' : titleWord(domain.node(categoryCode))
  return {
    wider,
    text: t('wider.text', { site: domain.sourceName(site.sourceCode), wider }),
    links: (
      <>
        <ButtonLink kind="primary" to={productPath({ categoryCode: node.code, filters })}>
          {t('wider.open', { wider })}
        </ButtonLink>
        {word && <ButtonLink to={productPath({ categoryCode: node.code, filters: { ...filters, title: { contains: word } } })}>{t('wider.word', { wider, name: domain.nodeLabel(categoryCode).toLowerCase() })}</ButtonLink>}
      </>
    ),
  }
}
