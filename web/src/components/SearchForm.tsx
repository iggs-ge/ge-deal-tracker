import { useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { api } from '../api/client'
import { useShopSettings, useShopSuggest } from '../api/hooks'
import type { ShopSearchDto, ShopSuggestDto } from '../api/types'
import { useI18n } from '../i18n'
import { ALL_PRICES, kindPath } from '../lib/shops'
import { useDraft, useFilterParams } from '../lib/useParams'
import { Combobox, type ComboGroup } from './Combobox'
import { Icon } from './icons'
import { useProductOption, useRecentGroup } from './SuggestField'

const MAX_LINK = 2000

function Frame({ label, small = false, onSubmit, children }: { label: string; small?: boolean; onSubmit: () => void; children: (input: { id: string; type: 'search'; maxLength: number; className: string; 'aria-label': string }) => ReactNode }) {
  const id = small ? 'top-search' : 'page-search'
  return (
    <form
      role="search"
      className={small ? 'relative w-full max-w-sm' : 'relative -mt-3'}
      onSubmit={(e) => {
        e.preventDefault()
        onSubmit()
      }}
    >
      <Icon name="search" className={`pointer-events-none absolute z-1 -translate-y-1/2 text-muted ${small ? 'top-4.5 left-3 size-4' : 'top-6.5 left-4 size-5'}`} />
      {children({
        id, type: 'search', maxLength: MAX_LINK, 'aria-label': label,
        className: small ? 'min-h-9 w-full rounded-full border border-edge/60 bg-surface pr-3 pl-9 text-sm placeholder:text-muted' : 'min-h-13 w-full rounded-2xl border border-edge bg-surface pr-4 pl-12 text-lg shadow-card placeholder:text-muted',
      })}
    </form>
  )
}

/** The search of the second-hand market. The results follow while typing, and the words stay in the address. Enter opens the first answer. */
export function SearchForm({ placeholder, firstAnswer }: { placeholder: string; firstAnswer: string | null }) {
  const { t } = useI18n()
  const navigate = useNavigate()
  const { get, set } = useFilterParams()
  const [draft, setDraft] = useDraft(get('q'), (value) => set({ q: value }))
  const recent = useRecentGroup('used', setDraft)
  return (
    <Frame
      label={t('home.title')}
      onSubmit={() => {
        recent.add(draft)
        // While it is still being looked for, the list appears by itself.
        if (firstAnswer && draft.trim() === get('q').trim()) void navigate(firstAnswer)
      }}
    >
      {(input) => <Combobox {...input} label={t('home.title')} text={draft} onText={setDraft} groups={draft.trim() ? [] : recent.groups} placeholder={placeholder} onLeave={() => recent.add(draft)} />}
    </Frame>
  )
}

/**
 * The search of the shops. While typing it only helps. Enter opens what was typed exactly, else the results. `results` is the page that shows
 * them, and `otherwise` answers Enter when shops have nothing, not even for a better spelling.
 */
export function ShopSearch({ results, small = false, otherwise }: { results: string; small?: boolean; otherwise?: (q: string) => Promise<string | null> }) {
  const { t, f } = useI18n()
  const navigate = useNavigate()
  const client = useQueryClient()
  const { get } = useFilterParams()
  const address = small ? '' : get('q')
  const [text, setText] = useState(address)
  const [seen, setSeen] = useState(address)
  if (address !== seen) {
    setSeen(address)
    setText(address)
  }
  const q = text.trim()
  const found = useShopSuggest(q, 'search').data
  const saved = useShopSettings().data?.savedSearches ?? []
  const option = useProductOption()
  const open = (path: string) => void navigate(path)
  const list = (words: string) => open(`${results}?q=${encodeURIComponent(words.trim())}`)

  const recent = useRecentGroup('search', (value) => {
    setText(value)
    void search(value)
  })

  async function search(words: string) {
    const asked = words.trim()
    if (asked.length < 2) return
    recent.add(asked)
    // The words decide, not what happens to stand in the list.
    const answer = await client.fetchQuery({ queryKey: ['/shops/search', asked], queryFn: () => api.get<ShopSearchDto>('/shops/search', { q: asked }) }).catch(() => null)
    let path = answer?.firstAnswer ?? null
    if (otherwise && answer && !path && answer.kinds.length + answer.products.length === 0) {
      const query = { q: asked, for: 'search' }
      const help = await client.fetchQuery({ queryKey: ['/shops/suggest', query], queryFn: () => api.get<ShopSuggestDto>('/shops/suggest', query) }).catch(() => null)
      if (help && !help.didYouMean && help.kinds.length + help.brands.length + help.products.length === 0) path = await otherwise(asked)
    }
    if (path) open(path)
    else list(asked)
    if (small) setText('')
  }
  const prices = (n: number) => t('count.prices', { n, count: f.num(n) })
  const go = (path: string) => () => {
    if (q) recent.add(q)
    if (small) setText('')
    open(path)
  }
  const kindOf = (x: { code: string; name: string; brand: string | null; priceCount: number; noReader: boolean }) => ({
    key: `kind-${x.code}`,
    text: x.brand ? `${x.name}, ${x.brand}` : x.name,
    note: x.priceCount > 0 ? prices(x.priceCount) : t(x.noReader ? 'kinds.noReaderShort' : 'kinds.empty'),
    onPick: go(kindPath(x.code, { brand: x.brand })),
  })

  const groups: ComboGroup[] = !found
    ? []
    : !q
      ? [
          ...recent.groups,
          { title: t('saved.title'), options: saved.map((x) => ({ key: `saved-${x.name}`, text: x.name, onPick: go(x.path) })) },
          { title: t('suggest.examples'), options: found.kinds.map(kindOf) },
        ]
      : found.isLink
        ? [
            { title: t('suggest.ourLink'), options: found.products.map((x) => option(x, go(`/shops/products/${x.productId}`))) },
            { title: '', options: found.link === null ? [{ key: 'link', text: t('suggest.unknownLink'), onPick: () => list(q) }] : [] },
          ]
        : [
            {
              title: '',
              options: [
                ...(found.didYouMean ? [{ key: 'better', text: t('suggest.didYouMean', { q: found.didYouMean }), onPick: () => {
                  setText(found.didYouMean!)
                  void search(found.didYouMean!)
                } }] : []),
                ...(found.understood && (found.understood.brand || found.understood.size)
                  ? [{ key: 'understood', text: [found.understood.kindName, found.understood.brand, found.understood.size].filter(Boolean).join(', '), note: prices(found.understood.priceCount), onPick: go(found.understood.path) }]
                  : []),
              ],
            },
            { title: t('suggest.kinds'), options: found.kinds.map(kindOf) },
            { title: t('suggest.brands'), options: found.brands.map((x) => ({ key: `brand-${x.value}`, text: x.name, note: prices(x.count), onPick: go(`${ALL_PRICES}&brand=${encodeURIComponent(x.value)}`) })) },
            { title: t('suggest.products'), options: found.products.map((x) => option(x, go(`/shops/products/${x.productId}`))) },
            {
              title: '',
              options: q.length < 2 ? [] : [
                { key: 'all', text: t('suggest.all', { q }), onPick: () => {
                  recent.add(q)
                  list(q)
                  if (small) setText('')
                } },
                { key: 'used', text: t('suggest.used', { q }), onPick: go(`/second-hand?q=${encodeURIComponent(q)}`) },
              ],
            },
          ]

  return (
    <Frame label={t(small ? 'suggest.anywhere' : 'home.title')} small={small} onSubmit={() => void search(text)}>
      {(input) => <Combobox {...input} label={t('home.title')} text={text} onText={setText} groups={groups} placeholder={t(small ? 'suggest.anywhere' : 'shops.placeholder')} />}
    </Frame>
  )
}
