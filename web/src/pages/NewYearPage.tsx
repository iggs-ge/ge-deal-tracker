import { Link, NavLink, useParams } from 'react-router'
import { useShopNewYear, useShops } from '../api/hooks'
import type { ShopNewYearDto, ShopPartDto } from '../api/types'
import { PriceList } from '../components/PriceList'
import { JudgeDates } from '../components/shops'
import { BackLink, ButtonLink, EmptyState, linkClass, Loaded, Page } from '../components/ui'
import { useI18n } from '../i18n'
import { newYearKey, partKey } from '../lib/shops'
import { useFilterParams } from '../lib/useParams'

/** What belongs to New Year, in four parts. After the season its goods stay in their kinds. */
export function NewYearPage() {
  const { t } = useI18n()
  const season = useShopNewYear(useFilterParams().get('mine') === '0')
  const reading = useShops().data?.reading
  return (
    <>
      <BackLink to="/shops">{t('nav.shops')}</BackLink>
      <Page title={t(newYearKey())} lead={t(newYearKey() === 'newYear.title' ? 'newYear.lead' : 'newYear.leftoversLead')}>
        {reading && <JudgeDates reading={reading} />}
        <Loaded query={season}>{(data) => (data.shown ? <Season data={data} /> : <EmptyState title={t('newYear.over')} action={<ButtonLink to="/shops">{t('nav.shops')}</ButtonLink>} />)}</Loaded>
      </Page>
    </>
  )
}

function Season({ data }: { data: ShopNewYearDto }) {
  const { t, f } = useI18n()
  const { part } = useParams()
  // "Show everything" goes along to the next part, like the numbers.
  const all = useFilterParams().get('mine') === '0'
  const current = data.parts.find((x) => x.code === part) ?? data.parts.find((x) => x.code === data.firstPart) ?? data.parts[0]
  return (
    <div className="space-y-5">
      <nav aria-label={t('newYear.parts')}>
        <ul className="flex flex-wrap gap-2">
          {data.parts.map((x) => (
            <li key={x.code}>
              <NavLink
                to={`/shops/new-year/${x.code}${all ? '?mine=0' : ''}`}
                aria-current={x.code === current.code ? 'page' : undefined}
                className={`inline-flex items-baseline gap-2 rounded-full px-4 py-2 text-sm font-medium shadow-card ${x.code === current.code ? 'bg-accent text-white' : 'bg-surface hover:bg-well'}`}
              >
                {t(partKey(x.code))}
                <span className={x.code === current.code ? '' : 'text-ink/75'}>{f.num(x.priceCount)}</span>
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
      <Part key={current.code} part={current} validOn={data.validOn} />
    </div>
  )
}

function Part({ part, validOn }: { part: ShopPartDto; validOn: string }) {
  const { t, f } = useI18n()
  const { get, set } = useFilterParams()
  const kinds = part.kinds.filter((k) => k.priceCount > 0)
  return (
    <div className="space-y-5">
      {part.code === 'table' && <p className="max-w-[70ch] text-sm text-muted">{t('newYear.tableNote')}</p>}
      {kinds.length > 1 && (
        <ul aria-label={t('tree.inside')} className="flex flex-wrap gap-2">
          {kinds.map((x) => (
            <li key={x.code}>
              <button
                type="button"
                aria-pressed={get('kind') === x.code}
                onClick={() => set({ kind: get('kind') === x.code ? '' : x.code, brand: '', size: '' })}
                className={`rounded-full px-3.5 py-1.5 text-sm font-medium shadow-card ${get('kind') === x.code ? 'bg-ink text-canvas' : 'bg-surface hover:bg-well'}`}
              >
                {x.name} <span className={get('kind') === x.code ? '' : 'text-ink/75'}>{f.num(x.priceCount)}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
      <PriceList part={part.code} validOn={validOn} />
      {part.code === 'presents' && (
        <p className="text-sm text-muted">
          <Link to="/second-hand" className={linkClass}>
            {t('newYear.secondHand')}
          </Link>
        </p>
      )}
    </div>
  )
}
