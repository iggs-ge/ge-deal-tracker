import { Link } from 'react-router'
import { useFocusTargets, useStatus } from '../api/hooks'
import { useDomain } from '../components/domain'
import { Icon } from '../components/icons'
import { Preferences } from '../components/Preferences'
import { Page, RowList, Section } from '../components/ui'
import { useI18n } from '../i18n'

/** Everything that is needed now and then. Each line says how things stand, so most visits end here. */
export function SettingsPage() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const status = useStatus().data
  const targets = useFocusTargets().data
  const links = [
    { to: '/settings/watch', title: t('nav.watch'), note: targets && t('settings.watch', { n: targets.filter((x) => x.active).length }) },
    { to: '/settings/alerts', title: t('nav.alerts'), note: status && t(status.telegramConnected ? 'telegram.isConnected' : 'telegram.isNotConnected') },
    {
      to: '/settings/sites',
      title: t('nav.sites'),
      note: status && (status.blockedSources.length > 0 ? t('status.stopped', { sites: domain.siteNames(status.blockedSources) }) : t('settings.sitesOk')),
    },
    { to: '/settings/data', title: t('nav.data'), note: status && t('status.listings', { n: status.listingCount, count: f.num(status.listingCount) }) },
    { to: '/flips?tab=costs', title: t('costs.title'), note: t('settings.costs') },
  ]
  return (
    <Page title={t('nav.settings')}>
      <RowList>
        {links.map((x) => (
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
      <Section title={t('settings.look')}>
        <Preferences />
      </Section>
    </Page>
  )
}
