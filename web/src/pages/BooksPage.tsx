import { useId, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { useAction, useBooks, useLimits } from '../api/hooks'
import type { BookMonthDto, BookSumsDto, BooksDto, LimitNoteDto, LimitsDto, MoneyEntryDto, MoneyEntryInputDto, SellerRuleDto, SellerStatus } from '../api/types'
import { ChartCard } from '../components/ChartCard'
import { Table } from '../components/domain'
import { NumberField, SelectField, TextField } from '../components/forms'
import { Receipts } from '../components/Receipts'
import { ResellFrame } from '../components/Resell'
import { useToast } from '../components/toast'
import { ActionError, Button, ButtonLink, ConfirmDialog, Dialog, EmptyState, ExternalLink, FilterRow, linkClass, Loaded, Notice, Section, StatTile } from '../components/ui'
import { useI18n, type Key } from '../i18n'
import { today } from '../lib/format'
import { useFilterParams } from '../lib/useParams'

export const COST_KINDS = ['transport', 'fees', 'ads', 'packaging', 'phone', 'other'] as const
export const STATUSES: SellerStatus[] = ['unknown', 'notRegistered', 'individual', 'micro', 'small', 'vat']
const NOTE_MAX = 80

/**
 * Resell, Books (docs/PLAN_0.13.md, section 8.1): his own numbers by month for one year, the costs that belong to no thing with their receipts, his
 * status and the limit notes. "Result", never "profit"; we are not tax advisers.
 */
export function BooksPage() {
  const { t } = useI18n()
  const { get } = useFilterParams()
  const year = /^\d{4}$/.test(get('year')) ? get('year') : today().slice(0, 4)
  const show = get('show') === 'year' ? 'year' : 'months'
  const books = useBooks(year)
  return (
    <ResellFrame lead={t('books.lead')}>
      <Loaded query={books} rows={4}>
        {(data) => <Books data={data} show={show} />}
      </Loaded>
    </ResellFrame>
  )
}

function Books({ data, show }: { data: BooksDto; show: 'months' | 'year' }) {
  const { t, f } = useI18n()
  const [adding, setAdding] = useState(false)
  const thisYear = data.year === Number(today().slice(0, 4))
  if (data.empty)
    return (
      <div className="space-y-8">
        <EmptyState
          title={t('books.emptyTitle')}
          action={
            <>
              <ButtonLink to="/resell/purchases">{t('books.toPurchases')}</ButtonLink>
              <Button onClick={() => setAdding(true)}>{t('books.addCost')}</Button>
            </>
          }
        >
          <p>{t('books.emptyText')}</p>
        </EmptyState>
        <Status status={data.status} />
        {adding && <CostDialog onClose={() => setAdding(false)} />}
      </div>
    )
  const s = data.totals
  // What he made this month so far, without reading the wide table.
  const thisMonth = thisYear ? data.months.find((m) => m.month === Number(today().slice(5, 7))) : undefined
  return (
    <div className="space-y-8">
      <FilterRow
        label={t('books.choices')}
        filters={[
          { key: 'year', label: t('books.year'), initial: today().slice(0, 4), as: 'select', options: data.years.map((x) => ({ value: String(x), label: String(x) })) },
          {
            key: 'show',
            label: t('books.show'),
            initial: 'months',
            options: [
              { value: 'months', label: t('books.show.months') },
              { value: 'year', label: t('books.show.year') },
            ],
          },
        ]}
      />
      <div className="space-y-4">
        <Limits />
        <FilingDay data={data} />
        {thisMonth && (
          <p className="text-sm text-muted">
            {t('books.thisMonth', { month: f.month(thisMonth.month) })} <span className="font-medium text-ink tabular-nums">{f.signedPrice(thisMonth.sums.resultGel)}</span>
          </p>
        )}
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
            <StatTile
              label={t(thisYear ? 'books.tileHeldNow' : 'books.tileHeldEnd')}
              value={f.num(data.piecesHeld)}
              change={<span className="text-sm text-muted">{t('books.tileHeldCost', { amount: f.price(data.heldCostGel) })}</span>}
              to="/resell/purchases"
            />
          </li>
        </ul>
      </div>
      {show === 'months' ? <Months data={data} /> : <WholeYear data={data} />}
      <Costs data={data} onAdd={() => setAdding(true)} />
      <Status status={data.status} />
      <Folded />
      {adding && <CostDialog onClose={() => setAdding(false)} />}
    </div>
  )
}

function useColumns() {
  const { t, f } = useI18n()
  const head = [
    t('books.col.month'),
    t('books.col.bought'),
    t('books.col.itemCosts'),
    t('books.col.otherCosts'),
    t('books.col.sold'),
    t('books.col.fees'),
    t('books.col.costOfSold'),
    t('books.col.result'),
    t('books.col.piecesBought'),
    t('books.col.piecesSold'),
    t('books.col.days'),
  ]
  const cells = (name: string, s: BookSumsDto) => [
    <span key="name" className="font-medium">
      {name}
    </span>,
    f.price(s.boughtGel),
    f.price(s.itemCostsGel),
    f.price(s.otherCostsGel),
    f.price(s.soldGel),
    f.price(s.feesGel),
    f.price(s.costOfSoldGel),
    <span key="result" className="font-medium">
      {f.signedPrice(s.resultGel)}
    </span>,
    f.num(s.piecesBought),
    f.num(s.piecesSold),
    s.medianDaysHeld === null ? '' : f.num(s.medianDaysHeld, 1),
  ]
  return { head, cells }
}

/** The months of the year as a table, with the year's line at the end (the sum of the months, as the tiles). */
export function MonthTable({ months, totals, caption }: { months: BookMonthDto[]; totals: BookSumsDto; caption: string }) {
  const { t, f } = useI18n()
  const { head, cells } = useColumns()
  return (
    <div className="overflow-hidden rounded-2xl bg-surface shadow-card">
      <Table
        caption={caption}
        stack
        cue
        head={head}
        rows={[...months.map((m) => ({ key: String(m.month), cells: cells(f.month(m.month), m.sums) })), { key: 'year', cells: cells(t('books.total'), totals) }]}
      />
    </div>
  )
}

function Months({ data }: { data: BooksDto }) {
  const { t } = useI18n()
  return (
    <>
      <ResultChart year={data.year} months={data.months} />
      <Section title={t('books.months')} hint={t('books.monthsHint')} actions={<YearLink year={data.year} />}>
        <MonthTable months={data.months} totals={data.totals} caption={t('books.months')} />
      </Section>
    </>
  )
}

function YearLink({ year }: { year: number }) {
  const { t } = useI18n()
  return (
    <Link to={`/resell/books/${year}`} className={`inline-flex min-h-6 items-center text-sm ${linkClass}`}>
      {t('books.yearLink')}
    </Link>
  )
}

function WholeYear({ data }: { data: BooksDto }) {
  const { t, f } = useI18n()
  const s = data.totals
  const lines: [Key, string][] = [
    ['books.col.bought', f.price(s.boughtGel)],
    ['books.col.itemCosts', f.price(s.itemCostsGel)],
    ['books.col.otherCosts', f.price(s.otherCostsGel)],
    ['books.col.sold', f.price(s.soldGel)],
    ['books.col.fees', f.price(s.feesGel)],
    ['books.col.costOfSold', f.price(s.costOfSoldGel)],
    ['books.col.result', f.signedPrice(s.resultGel)],
    ['books.col.piecesBought', f.num(s.piecesBought)],
    ['books.col.piecesSold', f.num(s.piecesSold)],
  ]
  if (s.medianDaysHeld !== null) lines.push(['books.col.days', f.num(s.medianDaysHeld, 1)])
  return (
    <Section title={t('books.yearTitle', { year: data.year })} hint={t('books.monthsHint')} actions={<YearLink year={data.year} />}>
      <dl className="grid max-w-xl grid-cols-[1fr_auto] gap-x-6 rounded-2xl bg-surface px-5 py-4 text-sm shadow-card sm:px-6">
        {lines.map(([key, value]) => (
          <div key={key} className="col-span-2 grid grid-cols-subgrid border-b border-line py-2 last:border-0">
            <dt className="text-muted">{t(key)}</dt>
            <dd className={`text-right tabular-nums ${key === 'books.col.result' ? 'font-semibold' : ''}`}>{value}</dd>
          </div>
        ))}
      </dl>
    </Section>
  )
}

/**
 * The result of each month as a column on one zero line (dataviz: one series, polarity by position, not by colour): `series` for every month, a
 * hairline at 0, a month with nothing stays empty. The highest month and every month under 0 carry their amount; every column tells it on hover and focus.
 */
export function ResultChart({ year, months }: { year: number; months: BookMonthDto[] }) {
  const { t, f } = useI18n()
  // The twin holds what is drawn: the result of each month (the whole months are the table under the chart).
  const title = t('books.chart', { year })
  const results = months.map((m) => m.sums.resultGel)
  const top = Math.max(0, ...results)
  const bottom = Math.max(0, ...results.map((x) => -x))
  const span = top + bottom || 1
  const best = results.length > 0 ? Math.max(...results) : null
  return (
    <ChartCard
      title={title}
      note={t('books.chartNote')}
      table={{ caption: title, head: [t('books.col.month'), t('books.col.result')], rows: months.map((m) => ({ key: String(m.month), cells: [f.month(m.month), f.signedPrice(m.sums.resultGel)] })) }}
    >
      {months.length === 0 ? (
        <p className="text-sm text-muted">{t('books.noMonths', { year })}</p>
      ) : (
        // Room above and below the plot for the amounts of the highest month and of a month under 0, clear of the month names.
        <div className="relative pt-6">
          <div className="relative grid h-44 grid-cols-12 gap-1 sm:gap-2">
            {/* The zero line, across all months. */}
            <span aria-hidden="true" className="pointer-events-none absolute inset-x-0 h-px bg-edge" style={{ top: `${(top / span) * 100}%` }} />
            {Array.from({ length: 12 }, (_, i) => {
              const month = months.find((m) => m.month === i + 1)
              if (!month) return <span key={i} aria-hidden="true" />
              const r = month.sums.resultGel
              const label = r < 0 || r === best
              return <Column key={i} month={i + 1} result={r} top={top} span={span} label={label} />
            })}
          </div>
          <div aria-hidden="true" className={`${bottom > 0 ? 'mt-7' : 'mt-2'} grid grid-cols-12 gap-1 text-center text-caption text-muted sm:gap-2`}>
            {Array.from({ length: 12 }, (_, i) => (
              <span key={i}>{f.shortMonth(i + 1).slice(0, 3)}</span>
            ))}
          </div>
        </div>
      )}
    </ChartCard>
  )
}

function Column({ month, result, top, span, label }: { month: number; result: number; top: number; span: number; label: boolean }) {
  const { t, f } = useI18n()
  const tip = useId()
  const said = t('books.barName', { month: f.month(month), amount: f.signedPrice(result) })
  const size = (Math.abs(result) / span) * 100
  const up = result >= 0
  return (
    <div className="group relative h-full">
      {/* eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- the keyboard reaches what a pointer sees */}
      <div role="img" tabIndex={0} aria-label={said} aria-describedby={tip} className="absolute inset-0 rounded">
        <span
          aria-hidden="true"
          className={`absolute inset-x-[15%] mx-auto block max-w-6 bg-series ${up ? 'rounded-t' : 'rounded-b'}`}
          style={up ? { bottom: `${100 - (top / span) * 100}%`, height: `max(${size}%, 2px)` } : { top: `${(top / span) * 100}%`, height: `max(${size}%, 2px)` }}
        />
        {label && (
          <span
            aria-hidden="true"
            className="absolute inset-x-0 text-center text-caption font-medium whitespace-nowrap tabular-nums max-sm:hidden"
            style={up ? { bottom: `calc(${100 - (top / span) * 100 + size}% + 2px)` } : { top: `calc(${(top / span) * 100 + size}% + 2px)` }}
          >
            {f.signedPrice(result)}
          </span>
        )}
      </div>
      <span
        id={tip}
        role="tooltip"
        className="pointer-events-none absolute top-1/2 left-1/2 z-10 hidden w-max max-w-60 -translate-x-1/2 rounded-xl border border-line bg-surface px-3 py-2 text-sm shadow-xl group-hover:block group-has-[:focus-visible]:block"
      >
        {said}
      </span>
    </div>
  )
}

// ---- other costs ----

function Costs({ data, onAdd }: { data: BooksDto; onAdd: () => void }) {
  const { t } = useI18n()
  return (
    <Section
      title={t('books.costs')}
      hint={t('books.costsHint')}
      actions={
        <Button onClick={onAdd}>
          {t('books.addCost')}
        </Button>
      }
    >
      {data.entries.length === 0 ? (
        <p className="text-sm text-muted">{t('books.costsNone', { year: data.year })}</p>
      ) : (
        <ul className="divide-y divide-line overflow-hidden rounded-2xl bg-surface shadow-card">
          {data.entries.map((x) => (
            <CostRow key={x.id} entry={x} />
          ))}
        </ul>
      )}
    </Section>
  )
}

function CostRow({ entry }: { entry: MoneyEntryDto }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const [dialog, setDialog] = useState<'edit' | 'delete' | null>(null)
  const kind = t(`books.kind.${entry.kind}` as Key)
  const remove = useAction(() => api.delete(`/books/entries/${entry.id}${entry.receipts.length > 0 ? '?withReceipts=true' : ''}`))
  return (
    <li className="grid gap-x-6 gap-y-2 px-4 py-4 sm:grid-cols-[minmax(0,1fr)_auto] sm:px-5">
      <div className="min-w-0 space-y-1">
        <p className="font-medium">{t('books.costLine', { kind, day: f.day(entry.day) })}</p>
        {entry.note && <p className="text-sm break-words text-muted">{entry.note}</p>}
        <Receipts owner={{ entryId: entry.id }} name={`${kind}, ${f.day(entry.day)}`} receipts={entry.receipts} />
      </div>
      <div className="flex flex-wrap items-start gap-2 sm:flex-col sm:items-end">
        <p className="text-lg font-semibold tabular-nums">{f.price(entry.amountGel)}</p>
        <div className="flex gap-2">
          <Button kind="plain" onClick={() => setDialog('edit')}>
            {t('common.edit')}
          </Button>
          <Button kind="danger" onClick={() => setDialog('delete')}>
            {t('common.delete')}
          </Button>
        </div>
      </div>
      {dialog === 'edit' && <CostDialog entry={entry} onClose={() => setDialog(null)} />}
      {dialog === 'delete' && (
        <ConfirmDialog
          title={t('books.deleteCost')}
          text={[t('books.deleteCostText', { kind, amount: f.price(entry.amountGel), day: f.day(entry.day) }), entry.receipts.length > 0 && t('books.deleteWithReceipts', { n: entry.receipts.length })]
            .filter(Boolean)
            .join(' ')}
          confirm={t('common.delete')}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => toast({ text: t('books.costDeleted') }) })}
          onClose={() => setDialog(null)}
        />
      )}
    </li>
  )
}

/** Add or change one cost: the kind from a list, the day as a date field with the day written beside it. */
export function CostDialog({ entry, onClose }: { entry?: MoneyEntryDto; onClose: () => void }) {
  const { t } = useI18n()
  const toast = useToast()
  const [day, setDay] = useState(entry?.day ?? today())
  const [kind, setKind] = useState<string>(entry?.kind ?? 'transport')
  const [amount, setAmount] = useState<number | null>(entry?.amountGel ?? null)
  const [note, setNote] = useState(entry?.note ?? '')
  const save = useAction((input: MoneyEntryInputDto) => (entry ? api.put(`/books/entries/${entry.id}`, input) : api.post('/books/entries', input)))
  const tooLong = note.trim().length > NOTE_MAX
  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (amount === null || amount <= 0 || tooLong || !day) return
    save.mutate(
      { day, kind, amountGel: amount, note: note.trim() || null },
      {
        onSuccess: () => {
          toast({ text: t('books.costSaved') })
          onClose()
        },
      },
    )
  }
  return (
    <Dialog title={t(entry ? 'books.editCost' : 'books.addCost')} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextField type="date" label={t('books.day')} value={day} onChange={setDay} max={today()} min="2000-01-01" required />
        <SelectField label={t('books.kind')} value={kind} onChange={setKind} options={COST_KINDS.map((x) => ({ value: x, label: t(`books.kind.${x}`) }))} />
        <NumberField label={t('books.amount')} value={amount} onChange={setAmount} min={0.01} max={1_000_000_000} unit="₾" required />
        <TextField label={t('books.note')} value={note} onChange={setNote} hint={t('books.noteHint')} error={tooLong ? t('books.noteHint') : undefined} />
        <div className="flex items-center justify-end gap-2 pt-2">
          <ActionError error={save.error} />
          <Button onClick={onClose}>{t('common.cancel')}</Button>
          <Button kind="primary" type="submit" busy={save.isPending}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

// ---- status and limits ----

function Status({ status }: { status: SellerStatus }) {
  const { t } = useI18n()
  const toast = useToast()
  const save = useAction((next: SellerStatus) => api.put('/books/status', { status: next }))
  return (
    <Section title={t('books.status')}>
      <div className="max-w-sm space-y-2">
        <SelectField
          label={t('books.status')}
          hideLabel
          hint={t('books.statusHint')}
          value={status}
          onChange={(next) => save.mutate(next, { onSuccess: () => toast({ text: t('books.statusSaved') }) })}
          options={STATUSES.map((x) => ({ value: x, label: t(`books.status.${x}`) }))}
        />
        <ActionError error={save.error} />
      </div>
    </Section>
  )
}

/** The notes that apply, above the tiles. Only rules read on matsne.gov.ge, with their article, link and day. */
function Limits() {
  const limits = useLimits().data
  if (!limits) return null
  return (
    <>
      {limits.notes
        .filter((x) => !x.folded)
        .map((x) => (
          <LimitNotice key={x.code} note={x} limits={limits} />
        ))}
    </>
  )
}

function LimitNotice({ note, limits }: { note: LimitNoteDto; limits: LimitsDto }) {
  const { t, f } = useI18n()
  const amounts = { sales: f.price(note.salesGel ?? 0), limit: f.price(note.limitGel ?? 0), from: f.day(limits.last12From) }
  return (
    <Notice tone={note.warn ? 'warn' : 'neutral'} title={t(`books.note.${note.code}` as Key)}>
      <p className="text-ink">{t(`books.note.${note.code}Text` as Key, amounts)}</p>
      <NoteEnd note={note} limits={limits} />
    </Notice>
  )
}

/** The rules a note rests on and the two lines every note ends with. */
function NoteEnd({ note, limits }: { note: LimitNoteDto; limits: LimitsDto }) {
  const { t } = useI18n()
  const rules = note.rules.map((id) => limits.rules.find((r) => r.id === id)).filter((r): r is SellerRuleDto => r !== undefined)
  return (
    <>
      <ul className="mt-2 space-y-1.5">
        {rules.map((r) => (
          <Rule key={r.id} rule={r} />
        ))}
      </ul>
      <p className="mt-2">{t('books.typed')}</p>
      <p className="font-medium text-ink">{t('books.advisers')}</p>
    </>
  )
}

function Rule({ rule }: { rule: SellerRuleDto }) {
  const { t, f } = useI18n()
  return (
    <li>
      <span className="text-ink">{rule.rule}</span>{' '}
      <ExternalLink href={rule.link}>{rule.articles}</ExternalLink>,{' '}
      {rule.stale ? <span className="font-medium text-ink">{t('books.readOld')}</span> : t('books.readOn', { day: f.day(rule.checked) })}. {t('books.readIn', { place: rule.readIn })}
    </li>
  )
}

/**
 * The filing day that comes next, tied to his own numbers: with no status chosen or not registered, and sales typed last month, the 15th of this month
 * (the rule of the folded "Filing days", with its article). Only until that day; the rule may not apply to him, and we are not tax advisers.
 */
function FilingDay({ data }: { data: BooksDto }) {
  const { t, f } = useI18n()
  const limits = useLimits().data
  const now = today()
  const [year, month, day] = now.split('-').map(Number)
  const last = month === 1 ? { year: year - 1, month: 12 } : { year, month: month - 1 }
  const filing = limits?.notes.find((x) => x.code === 'filing')
  const sold = data.year === last.year && (data.months.find((m) => m.month === last.month)?.sums.soldGel ?? 0) > 0
  if (!limits || !filing || day > 15 || !sold || (data.status !== 'unknown' && data.status !== 'notRegistered')) return null
  const due = `${now.slice(0, 8)}15`
  return (
    <Notice tone="neutral" title={t('books.filingNow')}>
      <p className="text-ink">{t('books.filingNowText', { month: f.month(last.month), day: f.dayShort(due) })}</p>
      <NoteEnd note={filing} limits={limits} />
    </Notice>
  )
}

/** "Is this a business?" and the filing days: always there, folded. */
function Folded() {
  const { t } = useI18n()
  const limits = useLimits().data
  if (!limits) return null
  return (
    <>
      {limits.notes
        .filter((x) => x.folded)
        .map((x) => (
          <Section key={x.code} title={t(`books.note.${x.code}` as Key)} folded>
            <div className="max-w-[70ch] space-y-1 rounded-2xl bg-surface p-5 text-sm text-muted shadow-card sm:p-6">
              <p className="text-ink">{t(`books.note.${x.code}Text` as Key)}</p>
              <NoteEnd note={x} limits={limits} />
            </div>
          </Section>
        ))}
    </>
  )
}
