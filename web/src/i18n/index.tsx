import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { createFormat, type Format } from '../lib/format'
import { translate, type Key, type Lang, type Params } from './dictionary'

export type { Key, Lang } from './dictionary'
export type Translate = (key: Key, params?: Params) => string

interface I18n {
  lang: Lang
  setLang: (lang: Lang) => void
  t: Translate
  f: Format
  /** The label of a catalog item in the current language. */
  label: (item: { labelKa: string; labelEn: string }) => string
}

const Context = createContext<I18n | null>(null)

function initialLang(): Lang {
  const saved = localStorage.getItem('lang')
  if (saved === 'ka' || saved === 'en') return saved
  return navigator.language.startsWith('ka') ? 'ka' : 'en'
}

export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLang] = useState(initialLang)

  useEffect(() => {
    document.documentElement.lang = lang
  }, [lang])

  const value = useMemo<I18n>(() => {
    const t: Translate = (key, params) => translate(lang, key, params)
    return {
      lang,
      setLang(next) {
        localStorage.setItem('lang', next)
        setLang(next)
      },
      t,
      f: createFormat(lang, t),
      label: (item) => (lang === 'ka' ? item.labelKa : item.labelEn),
    }
  }, [lang])

  return <Context value={value}>{children}</Context>
}

export function useI18n() {
  const value = useContext(Context)
  if (!value) throw new Error('I18nProvider is missing')
  return value
}
