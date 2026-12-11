import { Navigate, useParams } from 'react-router'
import { Page, TabBar } from '../components/ui'
import { useI18n, type Key } from '../i18n'
import { ChangesView } from './dashboards/ChangesView'
import { GoneView } from './dashboards/GoneView'
import { HealthView } from './dashboards/HealthView'
import { KindsView } from './dashboards/KindsView'
import { MoneyView } from './dashboards/MoneyView'
import { PricesView } from './dashboards/PricesView'
import { UsaView } from './dashboards/UsaView'

/**
 * Seven views: the first 4 show and the rest are under More (DESIGN.md, Tabs; docs/PLAN_0.13.md, section 4.1). Data health stays one click away from
 * the Home tile and the data line of the menu. Each has an address of its own, and its filters are in the query.
 */
const VIEWS = [
  ['prices', 'dash.prices'],
  ['changes', 'dash.changes'],
  ['kinds', 'dash.kinds'],
  ['money', 'dash.money'],
  ['gone', 'dash.gone'],
  ['data', 'dash.data'],
  ['usa', 'dash.usa'],
] as const satisfies readonly (readonly [string, Key])[]
type View = (typeof VIEWS)[number][0]

/** The line under the name of a view: what it shows, and what it is not. */
const LEAD: Partial<Record<View, Key>> = { data: 'dash.dataLead', money: 'myMoney.lead', usa: 'usaBoard.lead', gone: 'gone.lead' }

/** One `h1` for the seven views; the open view's name is the `h2` and the title of the document. */
export function DashboardsPage() {
  const { t } = useI18n()
  const { view } = useParams()
  const here = VIEWS.find(([code]) => code === view)
  if (!here) return <Navigate replace to="/dashboards/prices" />
  const [code, name] = here
  return (
    <Page title={t('dash.title')} docTitle={t(name)}>
      <div className="space-y-6">
        <TabBar label={t('dash.title')} tabs={VIEWS.map(([to, label]) => ({ to: `/dashboards/${to}`, label: t(label) }))} current={`/dashboards/${code}`} />
        <div>
          <h2 className="text-xl font-semibold">{t(name)}</h2>
          <p className="mt-1 max-w-[65ch] text-muted">{t(LEAD[code] ?? 'dash.lead')}</p>
        </div>
      </div>
      {code === 'data' ? <HealthView /> : code === 'prices' ? <PricesView /> : code === 'changes' ? <ChangesView /> : code === 'kinds' ? <KindsView /> : code === 'money' ? <MoneyView /> : code === 'gone' ? <GoneView /> : <UsaView />}
    </Page>
  )
}
