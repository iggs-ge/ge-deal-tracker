import { Link } from 'react-router'
import type { CategoryNodeDto } from '../api/types'
import { useI18n } from '../i18n'
import { useChosen } from './Discovery'
import { useCount } from './domain'
import { Icon, isIcon } from './icons'

/** One kind of thing to buy. It says what is there, and nothing when nothing was read. */
export function Tile({ node }: { node: CategoryNodeDto }) {
  const { t, label } = useI18n()
  const count = useCount()
  const { path } = useChosen()
  return (
    <Link
      to={path(node)}
      className="flex h-full items-center gap-2.5 rounded-xl bg-surface px-3 py-2 shadow-card transition-colors hover:bg-well sm:flex-col sm:items-start sm:gap-1.5 sm:p-4"
    >
      {isIcon(node.code) && <Icon name={node.code} className="size-6 shrink-0 text-link" />}
      <span className="min-w-0">
        <span className="block text-[13px] leading-tight font-medium break-words sm:text-sm">{label(node)}</span>
        <span className={`mt-0.5 block text-xs leading-tight text-muted ${node.listingCount === 0 ? 'max-sm:sr-only' : ''}`}>
        {node.goodDealCount > 0
          ? t('count.goodDeals', { n: node.goodDealCount })
          : count(node)}
        </span>
      </span>
    </Link>
  )
}

/** Places with something in them come first, otherwise in the order of the tree. */
export const withListingsFirst = (nodes: CategoryNodeDto[]) => nodes.toSorted((a, b) => Number(b.listingCount > 0) - Number(a.listingCount > 0))
