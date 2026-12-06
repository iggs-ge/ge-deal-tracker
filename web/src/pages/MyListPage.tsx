import { useState } from 'react'
import { useFocusTargets, useShopTargets, useStatus } from '../api/hooks'
import type { ShopTargetDto } from '../api/types'
import { CompareTracked } from '../components/CompareTracked'
import { SelectField } from '../components/forms'
import { TargetCard, useTargetWords } from '../components/ShopTargets'
import { TrackSomething } from '../components/TellMeDialog'
import { Button, buttonClass, ButtonLink, EmptyState, Loaded, Page, Section } from '../components/ui'
import { NoTelegram } from '../components/WatchDialog'
import { useI18n } from '../i18n'
import { WatchList } from './WatchPage'

const SORTS = ['changed', 'newest', 'name'] as const
type Sort = (typeof SORTS)[number]

/** How far its price is from the first one, in either direction. Without a change it is the last one. */
const moved = (x: ShopTargetDto) => (x.now && x.productId !== null && x.startPrice ? Math.abs(x.now.price.price / x.startPrice - 1) : 0)
const isCheaper = (x: ShopTargetDto) => x.now !== null && x.productId !== null && x.startPrice !== null && x.now.price.price < x.startPrice
const needsMe = (x: ShopTargetDto) => x.active && x.state === 'youMustLook'

/** Everything the customer waits for: goods in shops, and below them the watch list of second-hand with its own rules. */
export function MyListPage() {
  const { t } = useI18n()
  const targets = useShopTargets()
  const watched = useFocusTargets()
  const telegram = useStatus().data?.telegramConnected
  return (
    <Page title={t('nav.myList')} lead={t('myList.lead')} actions={<ButtonLink to="/new">{t('new.title')}</ButtonLink>}>
      <Section title={t('shopSearch.inShops')} actions={targets.data && targets.data.length > 0 && <TrackSomething />}>
        <div className="space-y-4">
          <Loaded query={targets}>
            {(items) =>
              items.length === 0 ? (
                <EmptyState title={t('myList.empty')} action={<TrackSomething />}>
                  {t('myList.emptyText')}
                </EmptyState>
              ) : (
                <Tracked targets={items} />
              )
            }
          </Loaded>
          {telegram === false && <NoTelegram />}
        </div>
      </Section>
      <Section title={t('nav.secondHand')} actions={watched.data && watched.data.length > 0 && <ButtonLink to="/second-hand">{t('watch.choose')}</ButtonLink>}>
        <WatchList />
      </Section>
    </Page>
  )
}

function Tracked({ targets }: { targets: ShopTargetDto[] }) {
  const { t } = useI18n()
  const words = useTargetWords()
  const [sort, setSort] = useState<Sort>('changed')
  const [comparing, setComparing] = useState(false)
  const sorted = targets.toSorted((a, b) =>
    sort === 'name' ? words.name(a).localeCompare(words.name(b)) : sort === 'newest' ? b.createdAt.localeCompare(a.createdAt) : Number(needsMe(b)) - Number(needsMe(a)) || moved(b) - moved(a) || b.createdAt.localeCompare(a.createdAt),
  )
  const cheaper = targets.filter(isCheaper).length
  const mine = targets.filter(needsMe).length
  const products = sorted.filter((x) => x.points.length > 0)
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-end justify-between gap-x-6 gap-y-3">
        <p>{[t('myList.tracked', { n: targets.length }), cheaper > 0 && t('myList.cheaper', { n: cheaper }), mine > 0 && t('myList.needsYou', { n: mine })].filter(Boolean).join(' ')}</p>
        <div className="flex flex-wrap items-end gap-2">
          {products.length > 1 && (
            <Button aria-expanded={comparing} onClick={() => setComparing(!comparing)}>
              {t(comparing ? 'compare.close' : 'compare.title')}
            </Button>
          )}
          {/* A file, not a page of the app. */}
          <a href="/api/export/shop_prices.csv?tracked=true" download className={buttonClass('secondary')}>
            {t('myList.download')}
          </a>
          {targets.length > 1 && (
            <div className="w-44">
              <SelectField label={t('myList.sort')} value={sort} onChange={setSort} options={SORTS.map((value) => ({ value, label: t(`myList.sort.${value}`) }))} />
            </div>
          )}
        </div>
      </div>
      {comparing && <CompareTracked targets={products} name={words.name} />}
      <ul className="grid grid-cols-1 items-start gap-4 lg:grid-cols-2">
        {sorted.map((target) => (
          <li key={target.id}>
            <TargetCard target={target} />
          </li>
        ))}
      </ul>
    </div>
  )
}
