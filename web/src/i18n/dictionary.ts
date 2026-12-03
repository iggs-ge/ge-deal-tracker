import { en } from './en'
import { ka } from './ka'

export type Lang = 'en' | 'ka'
export type Key = keyof typeof en
export type Params = Record<string, string | number>

const dictionaries: Record<Lang, Record<Key, string>> = { en, ka }

/** Fills {name} and picks the English plural in {name|day|days}. */
export function translate(lang: Lang, key: Key, params: Params = {}) {
  const text = dictionaries[lang][key].replace(/\{(\w+)(?:\|([^|}]*)\|([^}]*))?\}/g, (whole, name: string, one?: string, many?: string) => {
    const value = params[name]
    if (value === undefined) return whole
    if (one !== undefined && many !== undefined) return String(value) === '1' ? one : many
    return String(value)
  })
  // "17 200 ₾-ზე": a word joiner keeps the Georgian ending on the line of its number.
  return lang === 'ka' ? text.replace(/-(?=[ა-ჰ])/g, '-\u2060') : text
}
