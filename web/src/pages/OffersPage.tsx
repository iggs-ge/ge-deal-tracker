import { PriceList } from '../components/PriceList'
import { KindPicker } from '../components/ShopKinds'
import { BackLink, Page } from '../components/ui'
import { useI18n } from '../i18n'
import { useFilterParams } from '../lib/useParams'

/** Prices of all kinds: offers at first, and everything that has some words. */
export function OffersPage() {
  const { t } = useI18n()
  const { get, set } = useFilterParams()
  const offersOnly = get('offers') !== '0'
  const q = get('q').trim()
  return (
    <>
      <BackLink to="/shops">{t('nav.shops')}</BackLink>
      <Page title={q ? t('offers.words', { q }) : t(offersOnly ? 'offers.title' : 'offers.allPrices')}>
        <div className="-mt-2 sm:max-w-sm">
          <KindPicker label={t('typed.kind')} value={get('kind') || null} onChange={(kind) => set({ kind: kind ?? '', brand: '', size: '' })} />
        </div>
        <PriceList offers />
      </Page>
    </>
  )
}
