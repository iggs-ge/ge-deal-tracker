import { useState } from 'react'
import { Link } from 'react-router'
import { useShops, useShopSearch, useShopSuggest } from '../api/hooks'
import type { ShopKindDto, ShopSearchDto } from '../api/types'
import { useI18n } from '../i18n'
import { childrenOf, kindPath, pathOf, withPricesFirst } from '../lib/shops'
import { Meta } from './domain'
import { MultiPicker, type PickerOption } from './forms'
import { Icon, isIcon } from './icons'
import { ShopLines, TypePriceLink } from './shops'
import { Button, linkClass, RowList } from './ui'

const FEW = 8

/** The large kinds. Those without prices come last and can be opened too: their page says why they are empty. */
export function KindTiles() {
  const { t, f } = useI18n()
  const kinds = useShops().data?.kinds ?? []
  const [all, setAll] = useState(false)
  const tiles = withPricesFirst(childrenOf(kinds, null))
  return (
    <section aria-label={t('home.places')}>
      <ul className="grid grid-cols-2 gap-2 sm:grid-cols-4 sm:gap-3">
        {(all ? tiles : tiles.slice(0, FEW)).map((kind) => (
          <li key={kind.code}>
            <Link to={kindPath(kind.code)} className="flex h-full items-center gap-2.5 rounded-xl bg-surface px-3 py-2.5 shadow-card transition-colors hover:bg-well sm:p-4">
              {isIcon(kind.code) && <Icon name={kind.code} className="size-6 text-link" />}
              <span className="min-w-0">
                <span className="block text-caption leading-tight font-medium break-words sm:text-sm">{kind.name}</span>
                <span className="mt-0.5 block text-xs leading-tight text-muted">{kind.priceCount > 0 ? t('count.prices', { n: kind.priceCount, count: f.num(kind.priceCount) }) : t('kinds.empty')}</span>
              </span>
            </Link>
          </li>
        ))}
      </ul>
      {tiles.length > FEW && (
        <Button kind="plain" className="mt-1" aria-expanded={all} onClick={() => setAll(!all)}>
          {all ? t('home.fewer') : t('home.all', { n: tiles.length })}
        </Button>
      )}
    </section>
  )
}

/** Choose kinds by their names, in any language the search knows. */
export function KindsPicker(props: { label: string; values: string[]; onChange: (codes: string[]) => void; single?: boolean; required?: boolean; hint?: string }) {
  const { t, f } = useI18n()
  const kinds = useShops().data?.kinds ?? []
  const [typed, setTyped] = useState('')
  const also = useShopSuggest(typed, 'kind', { enabled: typed.trim().length > 1 }).data?.kinds.map((k) => k.code) ?? []
  const inTree = (parent: string | null, depth: number): PickerOption[] =>
    childrenOf(kinds, parent).filter((k) => k.priceCount > 0).flatMap((k) => [{ value: k.code, label: k.name, note: f.num(k.priceCount), depth }, ...inTree(k.code, depth + 1)])
  return (
    <MultiPicker
      {...props}
      all
      options={[...inTree(null, 0), ...kinds.filter((k) => k.priceCount === 0).map((k) => ({ value: k.code, label: k.name, group: t('kinds.empty') }))]}
      onlyKnown={{ note: t('kinds.unknown'), alsoFits: also, onType: setTyped }}
    />
  )
}

/** Only one kind. */
export function KindPicker({ value, onChange, ...props }: { label: string; value: string | null; onChange: (code: string | null) => void; required?: boolean; hint?: string }) {
  return <KindsPicker single {...props} values={value ? [value] : []} onChange={([next]) => onChange(next ?? null)} />
}

export const hasAnswer = (data: ShopSearchDto) => data.kinds.length + data.products.length > 0

/** Above the results, whatever they are: a wrong word can find something wrong. `results`: the page that shows them. */
export function DidYouMean({ q, results }: { q: string; results: string }) {
  const { t } = useI18n()
  const { data, isPlaceholderData } = useShopSuggest(q, 'search')
  const better = data?.didYouMean
  if (!better || isPlaceholderData || better === q) return null
  return (
    <p>
      <Link to={`${results}?q=${encodeURIComponent(better)}`} className={`font-medium ${linkClass}`}>
        {t('suggest.didYouMean', { q: better })}
      </Link>
    </p>
  )
}

/** What the shops have for some words. */
export function ShopResults({ q, data }: { q: string; data: ShopSearchDto }) {
  const { t, f } = useI18n()
  const all = useShops().data?.kinds ?? []
  const above = (kind: Pick<ShopKindDto, 'code'>) => pathOf(all, kind.code).slice(0, -1).map((k) => k.name).join(', ')
  return (
    <div className="space-y-4">
      {data.kinds.length > 0 && (
        <RowList>
          {data.kinds.map((kind) => (
            <li key={`${kind.code}-${kind.brand ?? ''}`}>
              <Link to={kindPath(kind.code, { brand: kind.brand })} className="flex items-center justify-between gap-4 px-4 py-3 hover:bg-well sm:px-5">
                <span className="min-w-0">
                  <span className="block font-medium">{kind.brand ? `${kind.name}, ${kind.brand}` : kind.name}</span>
                  <Meta items={[above(kind), kind.priceCount > 0 ? t('count.prices', { n: kind.priceCount, count: f.num(kind.priceCount) }) : t(kind.noReader ? 'kinds.noReaderShort' : 'kinds.empty')]} />
                </span>
                <Icon name="forward" className="size-4 text-muted" />
              </Link>
            </li>
          ))}
        </RowList>
      )}
      {data.products.length > 0 && <ShopLines lines={data.products} />}
      <p className="flex flex-wrap gap-x-5 gap-y-1 text-sm">
        {data.products.length > 0 && (
          <Link to={`/shops/find?q=${encodeURIComponent(q)}`} className={linkClass}>
            {t('shopSearch.all')}
          </Link>
        )}
        <TypePriceLink q={q} />
      </p>
    </div>
  )
}

/** On a second-hand product. Nobody should pay more for a used one than for a new one, so a look is worth it. The two prices are not compared. */
export function NewInShops({ words }: { words: string }) {
  const { t } = useI18n()
  const found = useShopSearch(words).data
  if (!found || found.products.length === 0) return null
  return (
    <p className="text-sm">
      <Link to={`/shops?q=${encodeURIComponent(words)}`} className={linkClass}>
        {t('shopSearch.newOnes')}
      </Link>
    </p>
  )
}
