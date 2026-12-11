import { useEffect, useRef, useState } from 'react'
import { Link, useLocation } from 'react-router'
import { useCostProfiles, useFocusTargets, useMe, useSaveShopSettings, useShopSettings, useSignOut, useStatus } from '../api/hooks'
import type { ShopSettings } from '../api/types'
import { useDomain } from '../components/domain'
import { NumberField } from '../components/forms'
import { Icon } from '../components/icons'
import { MarketsSection } from '../components/Abroad'
import { UsShopsSection } from '../components/UsShops'
import { PhoneSection } from '../components/Phone'
import { Preferences } from '../components/Preferences'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, Card, Loaded, Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'

interface Line {
  to: string
  title: string
  note?: string | false
}

/** Everything that is needed now and then. Each line says how things stand, so most visits end here. */
export function SettingsPage() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const status = useStatus().data
  const targets = useFocusTargets().data
  const want = useShopSettings().data
  const costs = useCostProfiles().data
  const withCosts = costs?.filter((x) => x.costsSet).length
  const forMe: Line[] = [
    {
      to: '/settings/shops',
      title: t('want.title'),
      note: want && t([want.kinds, want.shops, want.hiddenWords, want.sizes].some((x) => x.length > 0) || want.audiences.length < 3 ? 'want.some' : 'want.all'),
    },
    { to: '/settings/watch', title: t('nav.watch'), note: targets && t('settings.watch', { n: targets.filter((x) => x.active).length }) },
  ]
  const money: Line[] = [
    { to: '/resell/costs', title: t('costs.title'), note: withCosts === undefined ? undefined : withCosts === 0 ? t('settings.costsNone') : t('settings.costsSet', { n: withCosts, all: costs!.length }) },
    { to: '/settings/money', title: t('money.from'), note: want && t('settings.money', { pct: f.pct(want.goodPricePct, 0), gel: f.price(want.smallestDifferenceGel) }) },
    { to: '/settings/alerts', title: t('nav.alerts'), note: status && t(status.telegramConnected ? 'telegram.isConnected' : 'telegram.isNotConnected') },
  ]
  const app: Line[] = [
    { to: '/settings/sites', title: t('nav.sites'), note: status && (status.blockedSources.length > 0 ? t('status.stopped', { sites: domain.siteNames(status.blockedSources) }) : t('settings.sitesOk')) },
    { to: '/save-page', title: t('save.title'), note: t('settings.save') },
    { to: '/settings/data', title: t('nav.data'), note: status && t('status.listings', { n: status.listingCount, count: f.num(status.listingCount) }) },
  ]
  return (
    <Page title={t('nav.settings')}>
      <Section title={t('settings.forMe')}>
        <div className="space-y-4">
          <Card className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3 px-4 py-3.5 sm:px-5">
            <h3 className="font-medium">{t('settings.look')}</h3>
            <Preferences />
          </Card>
          <Lines lines={forMe} />
        </div>
      </Section>
      <Section title={t('settings.moneyGroup')}>
        <Lines lines={money} />
      </Section>
      <PhoneSection />
      <MarketsSection />
      <UsShopsSection />
      <Section title={t('settings.app')}>
        <div className="space-y-4">
          <Lines lines={app} />
          {/* No page of its own: a guide to read once, kept with the project. */}
          <Card className="space-y-1 px-4 py-3.5 sm:px-5">
            <h3 className="font-medium">{t('settings.server')}</h3>
            <p className="max-w-[65ch] text-sm text-muted">
              {t('settings.serverText')} <code className="rounded bg-well px-1 py-0.5 text-caption break-all text-ink">docs/guide/server.md</code>
            </p>
          </Card>
        </div>
      </Section>
      <SignInSection />
    </Page>
  )
}

/** Server mode only (docs/PLAN_0.13.md, section 11.1): who is signed in, and Sign out. On this PC there is no login and nothing shows. */
function SignInSection() {
  const { t } = useI18n()
  const user = useMe().data?.user
  const signOut = useSignOut()
  const { hash } = useLocation()
  const place = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (user && hash === '#sign-in') place.current?.scrollIntoView?.({ block: 'start' })
  }, [user, hash])
  if (!user) return null
  return (
    <div id="sign-in" ref={place} className="scroll-mt-20">
      <Section title={t('signIn.section')}>
        <Card className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3 px-4 py-3.5 sm:px-5">
          <span className="min-w-0">
            <span className="block font-medium">{t('signIn.as', { user })}</span>
            <span className="block text-sm text-muted">{t('signIn.outNote')}</span>
          </span>
          <Button busy={signOut.isPending} onClick={() => signOut.mutate()}>
            {signOut.isPending ? t('signIn.outBusy') : t('signIn.out')}
          </Button>
        </Card>
        <ActionError error={signOut.error} />
      </Section>
    </div>
  )
}

const Lines = ({ lines }: { lines: Line[] }) => (
  <RowList>
    {lines.map((x) => (
      <li key={x.to}>
        <Link to={x.to} className="flex items-center justify-between gap-4 px-4 py-3.5 hover:bg-well sm:px-5">
          <span className="min-w-0">
            <span className="block font-medium">{x.title}</span>
            {x.note && <span className="block text-sm text-muted">{x.note}</span>}
          </span>
          <Icon name="forward" className="size-4 text-muted" />
        </Link>
      </li>
    ))}
  </RowList>
)

/** From which difference on the app says something. */
export function MoneySettingsPage() {
  const { t } = useI18n()
  const settings = useShopSettings()
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('money.from')} lead={t('money.lead')}>
        <Loaded query={settings}>{(data) => <MoneyForm settings={data} />}</Loaded>
      </Page>
    </>
  )
}

function MoneyForm({ settings }: { settings: ShopSettings }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const [goodPricePct, setGood] = useState<number | null>(settings.goodPricePct)
  const [smallestDifferenceGel, setSmallest] = useState<number | null>(settings.smallestDifferenceGel)
  const save = useSaveShopSettings()
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        // Both are required, so a valid form has no null.
        save.mutate(() => ({ goodPricePct: goodPricePct!, smallestDifferenceGel: smallestDifferenceGel! }), { onSuccess: () => toast({ text: t('common.saved') }) })
      }}
    >
      <Card className="max-w-2xl space-y-6 p-5 sm:p-7">
        <div className="grid gap-5 sm:grid-cols-2">
          <NumberField label={t('want.goodPrice')} hint={t('want.goodPriceHint', { pct: f.pct(goodPricePct ?? settings.goodPricePct, 0) })} value={goodPricePct} onChange={setGood} min={5} max={40} integer required unit="%" />
          <NumberField label={t('money.smallest')} hint={t('money.smallestHint')} value={smallestDifferenceGel} onChange={setSmallest} min={0} max={10_000} required unit="₾" />
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" kind="primary" busy={save.isPending} disabled={goodPricePct === settings.goodPricePct && smallestDifferenceGel === settings.smallestDifferenceGel}>
            {t('common.save')}
          </Button>
          <ActionError error={save.error} />
        </div>
      </Card>
    </form>
  )
}
