import type { Key, Params } from '../i18n/dictionary'
import { romanize } from './latin'

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
const WEEKDAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat']
const LONG_MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']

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

/** "140.000" is a hundred and forty thousand for some people and a hundred and forty for others. */
export const isThousandsWithPoints = (text: string) => /^-?[1-9]\d{0,2}(\.\d{3})+$/.test(text.replace(/\s/g, ''))

/** Reads what people type: "10 000", "10,000", "1.5" and "1,5". Null when empty, NaN when it is not a number. */
export function parseNumber(text: string): number | null {
  let value = text.replace(/\s/g, '')
  if (value === '') return null
  value = /^-?\d{1,3}(,\d{3})+(\.\d+)?$/.test(value) ? value.replaceAll(',', '') : value.replace(',', '.')
  return /^-?(\d+\.?\d*|\.\d+)$/.test(value) ? Number(value) : Number.NaN
}

const signed = (value: number, text: string) => (value > 0 ? `+${text}` : text)

function num(value: number, maxDigits = 0) {
  const text = Math.abs(value).toLocaleString('en-US', { maximumFractionDigits: maxDigits })
  return value < 0 && /[1-9]/.test(text) ? `−${text}` : text
}

function money(value: number, currency: string) {
  // Small amounts keep their tetri and cents, large ones do not need them.
  const text = num(value, Math.abs(value) < 100 ? 2 : 0)
  if (currency === 'USD') return text.startsWith('−') ? `−$${text.slice(1)}` : `$${text}`
  return `${text} ${currency === 'GEL' ? '₾' : currency}`
}

const gel = (value: number) => money(value, 'GEL')

/** A price in a shop: 3.90, 1,399.95 and 40. It is compared with the shop, so no tetri is rounded away. */
const price = (value: number) => `${value < 0 ? '−' : ''}${Math.abs(value).toLocaleString('en-US', Number.isInteger(value) ? {} : { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₾`

/** A dollar price: two decimals, or none when whole ("52.50", "47"). */
const usdAmount = (value: number) =>
  `${value < 0 ? '−' : ''}${Math.abs(value).toLocaleString('en-US', Number.isInteger(value) ? {} : { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`

function date(value: string | number) {
  const p = inTbilisi(new Date(value))
  return `${Number(p.day)} ${MONTHS[Number(p.month) - 1]} ${p.year}`
}

export type Format = ReturnType<typeof createFormat>

export function createFormat(t: (key: Key, params?: Params) => string) {
  return {
    area: (m2: number) => `${num(m2, 1)} m²`,
    /** Cities and districts are stored as the Georgian sites write them. */
    place: romanize,
    num,
    money,
    gel,
    price,
    /** A dollar price of a US offer: "52.50 $", "47 $". Two decimals, or none when whole. */
    usd: (value: number) => `${usdAmount(value)} $`,
    /** The same without the sign, for lines that write "$" themselves. */
    usdAmount,
    /** An amount said with "about": an estimate has no tetri. "1,934 ₾". */
    aboutGel: (value: number) => `${num(Math.round(value))} ₾`,
    /** A timestamp as "11 Dec, 23:23" this year, "11 Dec 2025, 23:23" otherwise (DESIGN.md, Wording). */
    dateTimeNear(value: string | number) {
      const p = inTbilisi(new Date(value))
      return `${Number(p.day)} ${MONTHS[Number(p.month) - 1]}${p.year === today().slice(0, 4) ? '' : ` ${p.year}`}, ${p.time}`
    },
    /** Two amounts with one currency sign. */
    gelRange: (low: number, high: number) => `${num(low, Math.abs(low) < 100 ? 2 : 0)}–${gel(high)}`,
    /** A price in a shop, with its sign. */
    signedPrice: (value: number) => signed(value, price(value)),
    signedGel: (value: number) => signed(value, gel(value)),
    pct: (value: number, maxDigits = 1) => `${num(value, maxDigits)}%`,
    signedPct: (value: number) => signed(value, `${num(value, 1)}%`),
    /** A change in percent with its sign: whole percents, one decimal only under 1% (DESIGN.md, Wording). */
    changePct: (value: number) => signed(value, `${num(value, Math.abs(value) < 1 ? 1 : 0)}%`),
    /** A timestamp as a Tbilisi date. */
    date,
    dateTime: (value: string | number) => `${date(value)}, ${inTbilisi(new Date(value)).time}`,
    /** A YYYY-MM-DD day, without any time zone. */
    day(value: string) {
      const [year, month, day] = value.split('-').map(Number)
      return `${day} ${MONTHS[month - 1]} ${year}`
    },
    /** A YYYY-MM-DD day near today: "8 December". */
    dayMonth(value: string) {
      const [, month, day] = value.split('-').map(Number)
      return `${day} ${LONG_MONTHS[month - 1]}`
    },
    /** A YYYY-MM-DD day, short: "8 Dec". */
    dayShort(value: string) {
      const [, month, day] = value.split('-').map(Number)
      return `${day} ${MONTHS[month - 1]}`
    },
    /** "8 Dec" this year, "8 Dec 2026" otherwise (DESIGN.md, Wording). */
    dayNear(value: string) {
      const [year, month, day] = value.split('-').map(Number)
      return `${day} ${MONTHS[month - 1]}${String(year) === today().slice(0, 4) ? '' : ` ${year}`}`
    },
    /** A YYYY-MM-DD day with its weekday: "Tue 8 Dec". */
    weekDay(value: string) {
      const [year, month, day] = value.split('-').map(Number)
      return `${WEEKDAYS[new Date(Date.UTC(year, month - 1, day)).getUTCDay()]} ${day} ${MONTHS[month - 1]}`
    },
    /** 1 is January. */
    month: (month: number) => LONG_MONTHS[month - 1],
    shortMonth: (month: number) => MONTHS[month - 1],
    /** "2026-11" */
    monthOf: (value: string) => `${LONG_MONTHS[Number(value.slice(5, 7)) - 1]} ${value.slice(0, 4)}`,
    shortDay(time: number) {
      const p = inTbilisi(time)
      return `${Number(p.day)} ${MONTHS[Number(p.month) - 1]}`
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

/** A text of the server, as messages are sent ("1,399 GEL"), with the sign of the pages: "1,399 ₾". */
export const withLariSign = (text: string) => text.replace(/(\d) GEL\b/g, '$1 ₾')

export const isPast = (time: string) => new Date(time).getTime() <= Date.now()
