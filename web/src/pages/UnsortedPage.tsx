import { api } from '../api/client'
import { useAction, useUnsorted } from '../api/hooks'
import type { SiteKindInputDto, UnsortedDto } from '../api/types'
import { KindPicker } from '../components/ShopKinds'
import { useToast } from '../components/toast'
import { ActionError, BackLink, EmptyState, Loaded, Page } from '../components/ui'
import { useI18n } from '../i18n'

/** Categories of shops whose goods are in no kind yet. One choice moves all of them, also those that come later. */
export function UnsortedPage() {
  const { t } = useI18n()
  const unsorted = useUnsorted()
  return (
    <>
      <BackLink to="/settings/sites">{t('nav.sites')}</BackLink>
      <Page title={t('unsorted.title')} lead={t('unsorted.lead')}>
        <Loaded query={unsorted}>
          {(items) =>
            items.length === 0 ? (
              <EmptyState title={t('unsorted.none')}>{t('unsorted.noneText')}</EmptyState>
            ) : (
              <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
                {items.map((x) => (
                  <li key={`${x.source}-${x.siteKind}`}>
                    <Category category={x} />
                  </li>
                ))}
              </ul>
            )
          }
        </Loaded>
      </Page>
    </>
  )
}

function Category({ category }: { category: UnsortedDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const sort = useAction((input: SiteKindInputDto) => api.put(`/shops/unsorted/${encodeURIComponent(category.source)}`, input))
  const choose = (kind: string | null) =>
    sort.mutate({ siteKind: category.siteKind, kind }, { onSuccess: () => toast({ text: kind ? t('unsorted.moved', { n: category.goods }) : t('unsorted.back'), actions: [{ label: t('common.undo'), run: () => sort.mutate({ siteKind: category.siteKind, kind: category.chosen }) }] }) })
  return (
    <div className="grid gap-x-8 gap-y-3 px-4 py-4 sm:px-5 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="min-w-0 space-y-1">
        <p className="font-medium">
          <span lang={/[ა-ჿ]/.test(category.siteKind) ? 'ka' : undefined}>{category.siteKind}</span>
          <span className="font-normal text-muted"> · {category.sourceName}</span>
        </p>
        <p className="text-sm text-muted">{t('unsorted.now', { n: category.goods, count: f.num(category.goods), kind: category.kindName })}</p>
        <ul className="space-y-0.5 text-sm">
          {category.titles.map((x) => (
            <li key={x} className="truncate" lang={/[ა-ჿ]/.test(x) ? 'ka' : undefined}>
              {x}
            </li>
          ))}
        </ul>
      </div>
      <div className="space-y-2">
        <KindPicker label={t('unsorted.kind')} value={category.chosen} onChange={choose} hint={category.chosen ? t('unsorted.chosen') : undefined} />
        <ActionError error={sort.error} />
      </div>
    </div>
  )
}
