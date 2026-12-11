import type { ReactNode } from 'react'
import { useSources, useStatus } from '../api/hooks'
import { SAVE_SITES, useDomain } from '../components/domain'
import { TypePriceLink } from '../components/shops'
import { useToast } from '../components/toast'
import { BackLink, Button, Card, ExternalLink, Loaded, Notice, Page, Section } from '../components/ui'
import { useI18n } from '../i18n'

/** Chrome makes it from the key in extension/manifest.json. The app accepts pages from this extension only. */
export const EXTENSION_ID = 'fmiggcdhcliimlcegbnhjnpogjgbnmic'

/** Where the terms are, as far as we know (docs/research/new-sources.md). The user reads them, the app never opens them. */
const TNET_RULES = 'https://auth.tnet.ge/en/rules'
const RULES: Record<string, string> = {
  ssge: 'https://ss.ge/ka/home/help', myhome: TNET_RULES, myauto: 'https://www.myauto.ge/en/rules', mymarket: TNET_RULES, myparts: TNET_RULES, autopapa: 'https://autopapa.ge/ge/page/public-agreement',
}

/** "Save this page": how to get the extension, what it does, and where it works. */
export function SavePage() {
  const { t, f } = useI18n()
  const domain = useDomain()
  const sources = useSources()
  const folder = useStatus().data?.extensionFolder
  return (
    <>
      <BackLink to="/second-hand">{t('nav.secondHand')}</BackLink>
      <Page title={t('save.title')} lead={t('save.lead')}>
        {/* Server mode (docs/PLAN_0.13.md, section 11): the extension talks only to the app on this PC. */}
        {folder === '' && <Notice tone="warn">{t('save.notOnServer')}</Notice>}
        <Notice tone="warn">{t('save.notTried')}</Notice>
        <div className="grid gap-5 lg:grid-cols-2">
          <Section title={t('save.install')}>
            <Steps
              items={[
                t('save.install.1'),
                t('save.install.2'),
                <Copy key="folder" text={t('save.install.3')} value={folder} button={t('save.copyFolder')} done={t('save.copiedFolder')} />,
                <Value key="id" text={t('save.install.4')} value={EXTENSION_ID} />,
                t('save.install.5'),
              ]}
            />
          </Section>
          <Section title={t('save.use')}>
            <Steps items={[t('save.use.1'), t('save.use.2'), t('save.use.3'), t('save.use.4')]} />
            <p className="mt-3 text-sm text-muted">{t('save.useNote')}</p>
            <p className="mt-3 text-sm text-muted">
              <Copy text={t('save.start')} value={folder && `powershell -ExecutionPolicy Bypass -File "${folder.replace(/extension$/, 'scripts')}\\start.ps1"`} button={t('save.copyStart')} done={t('save.copiedStart')} />
            </p>
          </Section>
        </div>
        <Section title={t('save.sites')} hint={t('save.sitesHint')}>
          <Loaded query={sources}>
            {(items) => (
              <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
                {items
                  .filter((s) => SAVE_SITES.includes(s.code))
                  .map((s) => (
                    <li key={s.code}>
                      <Card className="space-y-1 p-5 text-sm">
                        <h3 className="text-base font-semibold">{s.name}</h3>
                        <p className="text-muted">{s.categories.map(domain.categoryLabel).join(', ')}</p>
                        <p>{s.savedAt ? t('save.last', { when: f.relative(s.savedAt) }) : t('save.never')}</p>
                        <p className="flex flex-wrap gap-x-4 gap-y-1">
                          <ExternalLink href={s.baseUrl}>{t('save.open', { site: s.name })}</ExternalLink>
                          <ExternalLink href={RULES[s.code]}>{t('save.rules', { site: s.name })}</ExternalLink>
                        </p>
                      </Card>
                    </li>
                  ))}
              </ul>
            )}
          </Loaded>
        </Section>
        <Section title={t('save.shops')} hint={t('save.shopsHint')}>
          <div className="max-w-[70ch] space-y-3">
            <Points items={[t('save.shops.1'), t('save.shops.2'), t('save.shops.3'), t('save.shops.4')]} />
            <p className="text-sm text-muted">{t('save.shopsNotTried')}</p>
            <p className="text-sm">
              <TypePriceLink />
            </p>
          </div>
        </Section>
        <Section title={t('save.price')}>
          <p className="max-w-[70ch]">{t('save.priceText')}</p>
        </Section>
        <div className="grid gap-5 sm:grid-cols-2">
          <Section title={t('save.does')}>
            <Points items={[t('save.does.1'), t('save.does.2'), t('save.does.3')]} />
          </Section>
          <Section title={t('save.doesNot')}>
            <Points items={[t('save.doesNot.1'), t('save.doesNot.2'), t('save.doesNot.3')]} />
          </Section>
        </div>
        <p className="max-w-[70ch] text-sm text-muted">{t('save.later')}</p>
      </Page>
    </>
  )
}

function Steps({ items }: { items: ReactNode[] }) {
  return (
    <ol className="list-decimal space-y-2.5 pl-5">
      {items.map((item, i) => (
        // eslint-disable-next-line react/no-array-index-key
        <li key={i}>{item}</li>
      ))}
    </ol>
  )
}

const Points = ({ items }: { items: string[] }) => (
  <ul className="list-disc space-y-1.5 pl-5">
    {items.map((item) => (
      <li key={item}>{item}</li>
    ))}
  </ul>
)

/**
 * A path of this PC, to copy. It is never shown: it holds the Windows user name (docs/PLAN_0.12.md, section 6, finding 17). The button writes it to the
 * clipboard, and says so.
 */
function Copy({ text, value, button, done }: { text: string; value: string | undefined; button: string; done: string }) {
  const { t } = useI18n()
  const toast = useToast()
  return (
    <>
      {text}
      {value && (
        <span className="mt-1.5 block">
          <Button
            onClick={() =>
              void navigator.clipboard.writeText(value).then(
                () => toast({ text: done }),
                () => toast({ text: t('save.copyFailed') }),
              )
            }
          >
            {button}
          </Button>
        </span>
      )}
    </>
  )
}

/** Something to compare. */
function Value({ text, value }: { text: string; value: string | undefined }) {
  return (
    <>
      {text}
      {value && <code className="mt-1 block w-fit rounded-lg bg-well px-2.5 py-1.5 text-sm break-all select-all">{value}</code>}
    </>
  )
}
