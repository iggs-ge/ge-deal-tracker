import { useState } from 'react'
import { useParams, useSearchParams } from 'react-router'
import { useImportIdeas, useNiche, useNiches } from '../api/hooks'
import type { NicheDto, NichesDto } from '../api/types'
import { ChoicesCard, useSaveChoices } from '../components/Choices'
import { Coverage } from '../components/Coverage'
import { lari } from '../components/Landed'
import { isFor, NicheCard, nicheFindPath, useSignWords, type SignChoices } from '../components/Niches'
import { ResellFrame } from '../components/Resell'
import { ActionError, BackLink, Button, ButtonLink, EmptyState, linkClass, Loaded, Notice, Page, Section } from '../components/ui'
import { useI18n } from '../i18n'

/** Groups of goods where prices or stock speak for buying to resell. Signs, never a forecast. */
export function NichesPage() {
  const { t } = useI18n()
  const [params, setParams] = useSearchParams()
  const hidden = params.get('hidden') === '1'
  const niches = useNiches(hidden)
  return (
    <ResellFrame lead={t('niche.lead')}>
      <Loaded query={niches}>
        {(data) => (
          <div className="space-y-8">
            <ChoicesCard choices={data.choices} />
            {hidden ? (
              <Section
                title={t('niche.hiddenTitle', { n: data.begin.length + data.watch.length + data.early.length })}
                actions={<Button onClick={() => setParams({}, { replace: true })}>{t('niche.backToShown')}</Button>}
              >
                <Cards items={[...data.begin, ...data.watch, ...data.early]} choices={data.choices} />
              </Section>
            ) : (
              <Groups data={data} />
            )}
            {!hidden && data.hidden > 0 && (
              <p className="text-sm text-muted">
                {t('niche.hiddenCount', { n: data.hidden })}{' '}
                <button type="button" className={linkClass} onClick={() => setParams({ hidden: '1' }, { replace: true })}>
                  {t('common.show')}
                </button>
              </p>
            )}
          </div>
        )}
      </Loaded>
    </ResellFrame>
  )
}

/** "You can begin" always first. Nothing to show is an answer, with what would be possible. */
function Groups({ data }: { data: NichesDto }) {
  const { t, f } = useI18n()
  const save = useSaveChoices()
  const [early, setEarly] = useState(false)
  const { more } = data
  const hasAny = data.begin.length + data.watch.length > 0
  return (
    <div className="space-y-8">
      <p className="max-w-[70ch] text-sm text-muted">
        {t('niche.signsOnly')} {data.calculatedOn ? t('niche.calculated', { day: f.dayMonth(data.calculatedOn) }) : t('niche.notYet')}
      </p>
      {data.begin.length > 0 ? (
        <Section title={t('niche.begin', { n: data.begin.length })} hint={t('niche.beginHint')}>
          <Cards items={data.begin} choices={data.choices} />
        </Section>
      ) : (
        <EmptyState
          title={t('niche.nothingToBegin')}
          action={
            <>
              {more.money !== null && more.withMoney > 0 && (
                <Button kind="primary" onClick={() => save.mutate({ ...data.choices, money: more.money! })}>
                  {t('niche.withMoney', { money: f.price(more.money), n: more.withMoney })}
                </Button>
              )}
              {more.withNormal > 0 && <Button onClick={() => save.mutate({ ...data.choices, risk: 'normal' })}>{t('niche.withNormal', { n: more.withNormal })}</Button>}
              {more.withNormal === 0 && more.withOpen > 0 && <Button onClick={() => save.mutate({ ...data.choices, risk: 'open' })}>{t('niche.withOpen', { n: more.withOpen })}</Button>}
            </>
          }
        >
          {[data.watch.length > 0 && t('niche.watchCount', { n: data.watch.length }), !hasAny && data.early.length === 0 && t('niche.nothingText')].filter(Boolean).join(' ')}
        </EmptyState>
      )}
      {data.watch.length > 0 && (
        <Section title={t('niche.watch', { n: data.watch.length })} hint={t('niche.watchHint')}>
          <Cards items={data.watch} choices={data.choices} />
        </Section>
      )}
      {data.early.length > 0 && (
        <Section
          title={t('niche.early', { n: data.early.length })}
          hint={data.earlyFrom ? t('niche.earlyHint', { day: f.dayMonth(data.earlyFrom) }) : undefined}
          actions={
            <Button aria-expanded={early} onClick={() => setEarly(!early)}>
              {t(early ? 'common.hide' : 'common.show')}
            </Button>
          }
        >
          {early && <Cards items={data.early} choices={data.choices} />}
        </Section>
      )}
      <ActionError error={save.error} />
    </div>
  )
}

const Cards = ({ items, choices }: { items: NicheDto[]; choices: SignChoices }) => (
  <ul className="space-y-4">
    {items.map((x) => (
      <li key={x.key}>
        <NicheCard niche={x} choices={choices} />
      </li>
    ))}
  </ul>
)

/** One niche: its signs with the goods behind them, every idea, and who sells such things. */
export function NichePage() {
  const { t } = useI18n()
  const key = useParams().key ?? ''
  const niche = useNiche(key)
  // Until the choices are there, the strictest ones: a sign counts for less, never for more.
  const choices = useNiches(false).data?.choices ?? STRICT
  return (
    <>
      <BackLink to="/resell/niches">{t('niche.tab')}</BackLink>
      <Loaded query={niche}>{(data) => <Niche niche={data} choices={choices} />}</Loaded>
    </>
  )
}

const STRICT: SignChoices = { risk: 'careful', days: 0 }

function Niche({ niche, choices }: { niche: NicheDto; choices: SignChoices }) {
  const { t, f } = useI18n()
  const sign = useSignWords()
  return (
    <Page
      title={niche.name}
      lead={t('niche.since', { day: f.dayMonth(niche.firstShownOn), calculated: f.dayMonth(niche.calculatedOn) })}
      actions={<ButtonLink to={nicheFindPath(niche)}>{t('niche.allGoods', { n: niche.goods })}</ButtonLink>}
    >
      <p className="max-w-[70ch] text-sm text-muted">{t('niche.signsOnly')}</p>
      {niche.hidden && <Notice>{t('niche.isHidden')}</Notice>}
      <NicheCard niche={niche} choices={choices} all />
      {niche.signs.length > 0 && (
        <Section title={t('niche.signs')} hint={t('niche.signsHint')}>
          <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
            {niche.signs.map((x) => (
              <li key={x.code} className="space-y-1 px-5 py-4 text-sm">
                <p className="font-semibold">
                  {t(`niche.name.${x.code}`)}
                  <span className="ml-2 font-normal text-muted">{isFor(x, choices) ? t('niche.met') : x.from ? t('niche.fromDay', { day: f.dayMonth(x.from) }) : t('niche.notMet')}</span>
                </p>
                <p>{sign(x)}</p>
                {x.sources.length > 0 && <p className="text-muted">{t('niche.sources', { sources: x.sources.join(', ') })}</p>}
                {x.code === 'fromUsa' && <UsaOffers nicheKey={niche.key} />}
              </li>
            ))}
          </ul>
        </Section>
      )}
      <Coverage q={null} kind={niche.kindCode} />
    </Page>
  )
}

/**
 * Sign I (docs/PLAN_0.11.md, section 8.3): the US offers of the niche's import ideas, asked when the page is opened. A niche keeps no US offer or price
 * (section 6.3), so each comes with its age and goes when eBay no longer allows showing it.
 */
function UsaOffers({ nicheKey }: { nicheKey: string }) {
  const { t, f } = useI18n()
  const ideas = useImportIdeas({ risk: 'normal', money: null, kind: null, page: 1, niche: nicheKey })
  return (
    <Loaded query={ideas}>
      {(data) =>
        data.ideas.length === 0 ? (
          <p className="text-muted">{t('niche.usaNone')}</p>
        ) : (
          <ul className="space-y-0.5 text-muted">
            {data.ideas.slice(0, 5).map(({ offer, landed, limit }) => (
              <li key={limit.productId}>
                {t('niche.usaLine', { source: offer.sourceName, title: offer.title, gel: lari(landed.totalGel ?? 0), when: f.relative(offer.seenAt), until: f.dateTime(offer.shownUntil) })}
              </li>
            ))}
          </ul>
        )
      }
    </Loaded>
  )
}
