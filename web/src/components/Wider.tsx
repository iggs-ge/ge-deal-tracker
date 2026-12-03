import type { CategorySiteDto, ProductQuery } from '../api/types'
import { useI18n } from '../i18n'
import { productPath } from '../lib/products'
import { canRead, isStopped, useDomain } from './domain'
import { ButtonLink } from './ui'

/** The beginning that all forms of a Georgian name share: სკამები, სკამი. Not where the word changes inside (სავარძლები, სავარძელი). */
const STEM = /^(\S*[აეიოუ][^\sაეიოუ])ები$/

/**
 * Where to look when no site can be read for this place, but one has it inside a wider category: gancxadebebi.ge has chairs only
 * together with all furniture. Null when the place itself can be read, or when there is no such category.
 */
export function useWider({ categoryCode, filters }: ProductQuery, sites: CategorySiteDto[]) {
  const { t, label } = useI18n()
  const domain = useDomain()
  const site = canRead(sites) ? undefined : sites.find((s) => !isStopped(s) && s.widerCode)
  const node = domain.node(site?.widerCode ?? null)
  if (!site || !node) return null
  const wider = label(node)
  const word = filters.title ? undefined : STEM.exec(domain.node(categoryCode)?.labelKa ?? '')?.[1]
  return {
    wider,
    text: t('wider.text', { site: domain.sourceName(site.sourceCode), wider }),
    links: (
      <>
        <ButtonLink kind="primary" to={productPath({ categoryCode: node.code, filters })}>
          {t('wider.open', { wider })}
        </ButtonLink>
        {word && <ButtonLink to={productPath({ categoryCode: node.code, filters: { ...filters, title: { contains: word } } })}>{t('wider.word', { wider, word })}</ButtonLink>}
      </>
    ),
  }
}
