import { Link, useParams } from 'react-router'
import { useCategories } from '../api/hooks'
import type { CategoryNodeDto, MarketSight } from '../api/types'
import { Discovery, useChosen } from '../components/Discovery'
import { Freshness, isRefused, useCount } from '../components/domain'
import { Tile } from '../components/Tiles'
import { BackLink, ButtonLink, EmptyState, Loaded, Page, RowList, Section, Tag, type Tone } from '../components/ui'
import { useI18n } from '../i18n'
import { nodePath } from '../lib/products'

/** One part of the market: what is inside it, then what is worth buying there. Without a code: the whole tree. */
export function CategoryPage() {
  const { code } = useParams()
  const tree = useCategories()
  return <Loaded query={tree}>{({ nodes }) => (code ? <Category code={code} nodes={nodes} /> : <Tree nodes={nodes} />)}</Loaded>
}

function Category({ code, nodes }: { code: string; nodes: CategoryNodeDto[] }) {
  const { t } = useI18n()
  const { path } = useChosen()
  const node = nodes.find((x) => x.code === code)
  const children = nodes.filter((x) => x.parentCode === code)
  const parent = nodes.find((x) => x.code === node?.parentCode)

  if (!node) {
    return (
      <Page title={t('error.notFoundTitle')}>
        <EmptyState title={t('tree.unknown')} action={<ButtonLink to="/categories">{t('tree.title')}</ButtonLink>} />
      </Page>
    )
  }
  return (
    <>
      <BackLink to={parent ? path(parent) : '/second-hand'}>{parent ? parent.label : t('nav.secondHand')}</BackLink>
      <Page
        title={node.label}
        actions={
          !node.mixed && (
            <ButtonLink kind="primary" to={path(node)}>
              {t('tree.open')}
            </ButtonLink>
          )
        }
      >
        {children.length > 0 && (
          <section aria-label={t('tree.inside')}>
            <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3 sm:gap-3 xl:grid-cols-6">
              {children.map((child) => (
                <li key={child.code}>
                  <Tile node={child} />
                </li>
              ))}
            </ul>
          </section>
        )}
        <Discovery category={code} />
        <Freshness sites={node.sites} />
      </Page>
    </>
  )
}

const sightTone: Record<MarketSight, Tone> = { visible: 'good', partly: 'warn', notYet: 'neutral' }

/** What we can see of the whole market and what we cannot. */
function Tree({ nodes }: { nodes: CategoryNodeDto[] }) {
  const { t } = useI18n()
  const count = useCount()
  const roots = nodes.filter((x) => x.parentCode === null)
  return (
    <>
      <BackLink to="/second-hand">{t('nav.secondHand')}</BackLink>
      <Page title={t('tree.title')} lead={t('tree.lead')}>
        {roots.map((root) => {
          const children = nodes.filter((x) => x.parentCode === root.code)
          return (
            <Section key={root.code} title={root.label}>
              <RowList>
                {(children.length > 0 ? children : [root]).map((node) => (
                  <li key={node.code} className="flex flex-wrap items-center justify-between gap-x-6 gap-y-1 px-4 py-2.5 sm:px-5">
                    <Link to={nodePath(node)} className="font-medium hover:text-link">
                      {node.label}
                    </Link>
                    <p className="flex flex-wrap gap-x-4 text-sm text-muted">
                      <span>{count(node)}</span>
                      {(node.listingCount > 0 || !isRefused(node)) && <Tag tone={sightTone[node.sight]}>{t(`sight.${node.sight}`)}</Tag>}
                    </p>
                  </li>
                ))}
              </RowList>
            </Section>
          )
        })}
      </Page>
    </>
  )
}
