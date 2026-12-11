import { useParams } from 'react-router'
import { useBooksYear } from '../api/hooks'
import type { BookGroupDto, BooksYearDto } from '../api/types'
import { Table } from '../components/domain'
import { ResellFrame } from '../components/Resell'
import { BackLink, buttonClass, EmptyState, ExternalLink, Loaded, Section, StatTile } from '../components/ui'
import { useI18n } from '../i18n'
import { today } from '../lib/format'
import { MonthTable, ResultChart } from './BooksPage'

/**
 * The summary of one year (docs/PLAN_0.13.md, section 8.1): its totals and months, sales by kind and by place, what was held at its end, the receipts
 * and how long to keep them, and the CSV.
 */
export function BooksYearPage() {
  const year = Number(useParams().year)
  const answer = useBooksYear(year)
  const { t } = useI18n()
  return (
    <ResellFrame lead={t('books.lead')} docTitle={t('books.docYear', { year })}>
      <BackLink to={`/resell/books?year=${year}`}>{t('books.back')}</BackLink>
      <Loaded query={answer} rows={4}>
        {(data) => <Year data={data} />}
      </Loaded>
    </ResellFrame>
  )
}

function Year({ data }: { data: BooksYearDto }) {
  const { t, f } = useI18n()
  const s = data.totals
  const csv = `/api/books/${data.year}.csv`
  return (
    <div className="space-y-8">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <h3 className="text-title font-semibold">{t('books.yearTitle', { year: data.year })}</h3>
        <div className="space-y-1 text-right max-sm:text-left">
          <a href={csv} download={`books-${data.year}.csv`} className={buttonClass('secondary')}>
            {t('books.download')}
          </a>
          <p className="text-sm text-muted">{t('books.downloadHint')}</p>
        </div>
      </div>
      {data.empty ? (
        <EmptyState title={t('books.yearEmpty', { year: data.year })} />
      ) : (
        <>
          <ul className="grid grid-cols-2 gap-3 lg:grid-cols-4">
            <li className="grid">
              <StatTile label={t('books.tileIn')} value={f.price(s.soldGel)} change={<span className="text-sm text-muted">{t('books.tileInHint', { n: s.piecesSold })}</span>} />
            </li>
            <li className="grid">
              <StatTile label={t('books.tileOut')} value={f.price(s.moneyOutGel)} change={<span className="text-sm text-muted">{t('books.tileOutHint')}</span>} />
            </li>
            <li className="grid">
              <StatTile label={t('books.tileResult')} value={f.signedPrice(s.resultGel)} change={<span className="text-sm text-muted">{t('books.tileResultHint')}</span>} />
            </li>
            <li className="grid">
              <StatTile label={t(data.year === Number(today().slice(0, 4)) ? 'books.tileHeldNow' : 'books.tileHeldEnd')} value={f.num(data.piecesHeld)} change={<span className="text-sm text-muted">{t('books.tileHeldCost', { amount: f.price(data.heldCostGel) })}</span>} />
            </li>
          </ul>
          <ResultChart year={data.year} months={data.months} />
          <Section title={t('books.months')} hint={t('books.monthsHint')}>
            <MonthTable months={data.months} totals={s} caption={t('books.months')} />
          </Section>
          <Groups title={t('books.byKind')} groups={data.byKind} year={data.year} />
          <Groups title={t('books.byWhere')} groups={data.byWhere} year={data.year} places />
        </>
      )}
      <div className="max-w-[70ch] space-y-1.5 rounded-2xl bg-surface p-5 text-sm shadow-card sm:p-6">
        <p>{t('books.heldAt', { day: f.day(data.heldOn), n: data.piecesHeld, amount: f.price(data.heldCostGel) })}</p>
        <p>{t('books.receiptsLine', { n: data.receipts, without: data.purchasesWithoutReceipt, purchases: data.purchases })}</p>
        <p>
          {t('books.keep', { year: data.year, until: data.keepUntilYear })}{' '}
          <span className="text-muted">
            <ExternalLink href={data.keepRule.link}>{data.keepRule.articles}</ExternalLink>,{' '}
            {data.keepRule.stale ? t('books.readOld') : t('books.readOn', { day: f.day(data.keepRule.checked) })}.
          </span>
        </p>
        <p className="text-muted">{t('books.advisers')}</p>
      </div>
    </div>
  )
}

/** `places`: names as the sites write them, in Latin letters as everywhere (FlipRow). */
function Groups({ title, groups, year, places = false }: { title: string; groups: BookGroupDto[]; year: number; places?: boolean }) {
  const { t, f } = useI18n()
  return (
    <Section title={title}>
      {groups.length === 0 ? (
        <p className="text-sm text-muted">{t('books.noSales', { year })}</p>
      ) : (
        <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
          <Table
            caption={title}
            stack
            head={[t('books.col.name'), t('books.col.sold'), t('books.col.piecesSold'), t('books.col.resultBefore')]}
            rows={groups.map((x) => ({ key: x.name, cells: [<span key="name" className="font-medium">{places ? f.place(x.name) : x.name}</span>, f.price(x.soldGel), f.num(x.piecesSold), f.signedPrice(x.resultGel)] }))}
          />
        </div>
      )}
    </Section>
  )
}
