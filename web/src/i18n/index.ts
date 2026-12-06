import { createFormat } from '../lib/format'
import { translate, type Key, type Params } from './dictionary'

export type { Key } from './dictionary'
export type Translate = (key: Key, params?: Params) => string

const texts = { t: translate, f: createFormat(translate) }

/** The texts of the interface and how numbers, dates and places are written. */
export const useI18n = () => texts
