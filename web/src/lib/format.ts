import type { Key, Lang, Params } from '../i18n/dictionary'
import { romanize } from './latin'

const MONTHS: Record<Lang, string[]> = {
  en: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'],
  ka: ['იან', 'თებ', 'მარ', 'აპრ', 'მაი', 'ივნ', 'ივლ', 'აგვ', 'სექ', 'ოქტ', 'ნოე', 'დეკ'],
}

const UNITS_KA: Record<string, string> = { 'm²': 'მ²', km: 'კმ', l: 'ლ' }

const tbilisiParts = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Asia/Tbilisi',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})

function inTbilisi(time: Date | number) {
  const parts = Object.fromEntries(tbilisiParts.formatToParts(time).map((p) => [p.type, p.value]))
  return { year: parts.year, month: parts.month, day: parts.day, time: `${parts.hour}:${parts.minute}` }
}

/** Today in Tbilisi as YYYY-MM-DD. */
export function today(now = Date.now()) {
  const p = inTbilisi(now)
  return `${p.year}-${p.month}-${p.day}`
}

/** Reads what people type: "10 000", "10,000", "1.5" and "1,5". Null when empty, NaN when it is not a number. */
export function parseNumber(text: string): number | null {
  let value = text.replace(/\s/g, '')
  if (value === '') return null
  value = /^-?\d{1,3}(,\d{3})+(\.\d+)?$/.test(value) ? value.replaceAll(',', '') : value.replace(',', '.')
  return /^-?(\d+\.?\d*|\.\d+)$/.test(value) ? Number(value) : Number.NaN
}

const signed = (value: number, text: string) => (value > 0 ? `+${text}` : text)

export type Format = ReturnType<typeof createFormat>

// Own number and month formatting: browsers do not all ship Georgian locale data.
export function createFormat(lang: Lang, t: (key: Key, params?: Params) => string) {
  function num(value: number, maxDigits = 0) {
    const text = Math.abs(value).toLocaleString('en-US', { maximumFractionDigits: maxDigits })
    const local = lang === 'ka' ? text.replace(/[,.]/g, (mark) => (mark === ',' ? ' ' : ',')) : text
    return value < 0 && /[1-9]/.test(text) ? `−${local}` : local
  }

  function money(value: number, currency: string) {
    // Small amounts keep their tetri and cents, large ones do not need them.
    const text = num(value, Math.abs(value) < 100 ? 2 : 0)
    if (currency === 'USD') return text.startsWith('−') ? `−$${text.slice(1)}` : `$${text}`
    return `${text} ${currency === 'GEL' ? '₾' : currency}`
  }

  const gel = (value: number) => money(value, 'GEL')

  function date(value: string | number) {
    const p = inTbilisi(new Date(value))
    return `${Number(p.day)} ${MONTHS[lang][Number(p.month) - 1]} ${p.year}`
  }

  return {
    /** A unit of the catalog in the current language. */
    unit: (unit: string) => (lang === 'ka' ? (UNITS_KA[unit] ?? unit) : unit),
    area: (m2: number) => `${num(m2, 1)} ${lang === 'ka' ? 'მ²' : 'm²'}`,
    /** Cities and districts are stored as the Georgian sites write them. */
    place: (name: string) => (lang === 'en' ? romanize(name) : name),
    num,
    money,
    gel,
    /** Two amounts with one currency sign. */
    gelRange: (low: number, high: number) => `${num(low, Math.abs(low) < 100 ? 2 : 0)}–${gel(high)}`,
    signedGel: (value: number) => signed(value, gel(value)),
    pct: (value: number, maxDigits = 1) => `${num(value, maxDigits)}%`,
    signedPct: (value: number) => signed(value, `${num(value, 1)}%`),
    /** A timestamp as a Tbilisi date. */
    date,
    dateTime: (value: string | number) => `${date(value)}, ${inTbilisi(new Date(value)).time}`,
    /** A YYYY-MM-DD day, without any time zone. */
    day(value: string) {
      const [year, month, day] = value.split('-').map(Number)
      return `${day} ${MONTHS[lang][month - 1]} ${year}`
    },
    shortDay(time: number) {
      const p = inTbilisi(time)
      return `${Number(p.day)} ${MONTHS[lang][Number(p.month) - 1]}`
    },
    time: (time: number) => inTbilisi(time).time,
    /** "5 min ago", "in 20 min". Older than a week: the date. */
    relative(value: string, now = Date.now()) {
      const minutes = Math.round((new Date(value).getTime() - now) / 60_000)
      const size = Math.abs(minutes)
      if (size < 1) return t('time.now')
      if (size > 7 * 1440) return date(value)
      const direction = minutes < 0 ? 'ago' : 'in'
      if (size < 60) return t(`time.min.${direction}`, { n: size })
      if (size < 1440) return t(`time.hour.${direction}`, { n: Math.round(size / 60) })
      return t(`time.day.${direction}`, { n: Math.round(size / 1440) })
    },
    /** 15 -> "15 min", 120 -> "2 hours". */
    interval(minutes: number) {
      if (minutes % 1440 === 0) return t('time.day', { n: minutes / 1440 })
      if (minutes % 60 === 0) return t('time.hour', { n: minutes / 60 })
      return t('time.min', { n: minutes })
    },
  }
}

export const isPast = (time: string) => new Date(time).getTime() <= Date.now()
