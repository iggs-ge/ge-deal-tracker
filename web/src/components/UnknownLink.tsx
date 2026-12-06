import { Link } from 'react-router'
import { useI18n } from '../i18n'
import { Icon } from './icons'
import { TrackSomething } from './TellMeDialog'
import { RowList, Section } from './ui'

/** A link that we do not know. The app opens no link by itself, so this says what the customer can do. */
export function UnknownLink({ url }: { url: string }) {
  const { t } = useI18n()
  const ways = [
    { to: '/save-page', title: t('link.save'), text: t('link.saveText') },
    { to: `/shops/add?url=${encodeURIComponent(url)}`, title: t('link.type'), text: t('link.typeText') },
    { to: '/check', title: t('link.used'), text: t('link.usedText') },
  ]
  return (
    <Section title={t('link.title')} hint={t('link.text')}>
      <RowList>
        {ways.map((x) => (
          <li key={x.to}>
            <Link to={x.to} className="flex items-center justify-between gap-4 px-4 py-3.5 hover:bg-well sm:px-5">
              <span className="min-w-0">
                <span className="block font-medium">{x.title}</span>
                <span className="block text-sm text-muted">{x.text}</span>
              </span>
              <Icon name="forward" className="size-4 text-muted" />
            </Link>
          </li>
        ))}
        <li className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 px-4 py-3.5 sm:px-5">
          <span className="min-w-0">
            <span className="block font-medium">{t('link.kind')}</span>
            <span className="block text-sm text-muted">{t('link.kindText')}</span>
          </span>
          <TrackSomething kind="secondary" />
        </li>
      </RowList>
    </Section>
  )
}
