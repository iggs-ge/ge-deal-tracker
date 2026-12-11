// Made-up shops, goods and offers for `npm run dev:mock` and the tests. Only the kinds are the real ones. No shop, brand or price here exists.
import kindSeeds from '../../src/GeDeals.Core/Shops/shop-kinds.json' with { type: 'json' }
import type {
  AlertDto,
  FlipDto,
  PriceFor,
  ResellIdeasDto,
  ShopAnswerInputDto,
  ShopAudience,
  ShopCondition,
  ShopDto,
  ShopFact,
  ShopFactCode,
  ShopHomeDto,
  ShopItemSize,
  ShopKindDto,
  ShopLineDto,
  ShopLookInputDto,
  ShopNewYearDto,
  ShopPeriodDto,
  ShopPlace,
  ShopPriceDto,
  ShopPricesDto,
  ShopProductDto,
  ShopReadingDto,
  ShopSearchDto,
  ShopSuggestDto,
  ShopSuggestedDto,
  ShopsDto,
  ShopSettings,
  ShopPointDto,
  ShopSizeType,
  ShopTargetDto,
  ShopTargetInputDto,
  ShopTypedInputDto,
  ShopVariantDto,
  ShopVerdict,
  SourceDto,
  FindFactDto,
  FindsDto,
  FindCoverageDto,
  CoverageSiteDto,
  ShopOptionDto,
  SameCandidateDto,
  SameCandidatesDto,
  SamePairInputDto,
  SiteKindInputDto,
  UnsortedDisagreeDto,
  UnsortedDto,
  TrackState,
} from '../src/api/types'
import { found as hasWords } from '../src/lib/latin'
import { conditionsOf, FACT, NOT_SAID } from '../src/lib/finds'
import { several } from '../src/lib/priceFilters'
import { kindPath, SHOP_GROUPS, sizeText } from '../src/lib/shops'
import type { MockResponse, Scenario } from './mock'
import { withHealth } from './mockHealth'
import { labelOf } from './mockTree'
import { createUpdates } from './mockUpdates'

interface KindSeed { code: string; parent?: string; en?: string; words?: string[]; unit?: string; sized?: string; newYear?: string; noReader?: boolean; keeps?: boolean }

const DAY = 86_400_000
export const dayIn = (days: number) => new Date(Date.now() + 4 * 3_600_000 + days * DAY).toISOString().slice(0, 10)
const ago = (ms: number) => new Date(Date.now() - ms).toISOString()

// ---- shops ----

/** code, name, its own site. Those without one are known from a list of offers, or were saved or typed. */
const SHOPS: [string, string, string | null][] = [
  ['kalaki', 'Kalaki Market', 'kalaki'],
  ['mtkvari', 'Mtkvari Foods', 'mtkvari'],
  ['bazari', 'Bazari Plus', null],
  ['kutxe', 'Kutxe', null],
  ['modis', 'Modis Saxli', 'modis'],
  ['fexi', 'Fexi', 'fexi'],
  ['ostati', 'Ostati', 'ostati'],
  ['teqno', 'Teqnopolisi', null],
  ['ekrani', 'Ekrani', null],
  ['tsigni', 'Tsignis Taro', 'tsigni'],
  ['naperi', 'Naperi', null],
  ['meore', 'Meore Xeli', 'meore'],
  ['sporti', 'Sportis Saxli', null],
]
const PRIVATE = 'naperi'
const GROUP_OF: Record<string, string> = { kalaki: 'food', mtkvari: 'food', modis: 'furniture', fexi: 'fashion', ostati: 'building', tsigni: 'books', meore: 'electronics' }
const CENSUS_WORDS = ['tsodna', 'mze', 'qari', 'mta', 'zgva', 'veli', 'xidi', 'kari', 'suli', 'ezo', 'baga', 'tba', 'kldis']
/** Names and units of the facts that the made-up goods use, as in shop-facts.json. */
const FACT_NAMES: Record<string, [string, string]> = {
  memory: ['Memory', ' GB'], colour: ['Colour', ''], 'drill-type': ['Type', ''], 'tool-volts': ['Volts', ' V'], 'furniture-width': ['Width', ' cm'], material: ['Material', ''],
  'perfume-ml': ['Volume', ' ml'], 'guitar-type': ['Type', ''], strings: ['Strings', ''], details: ['Pieces', ''], age: ['Age from', ' years'],
}
const SITES: Record<string, [string, number, Partial<SourceDto>]> = {
  // The site says 1 good: its own number cannot be used (docs/PLAN_0.10.md, section 8.2).
  ekalata: ['ekalata.gov.ge', 2, { roundDays: 1, siteGoods: 1 }],
  kalaki: ['kalaki.example', 40, { roundDays: 3, notRecognisedCount: 41, cutLists: 4 }],
  // Broken sites back (docs/PLAN_0.10.md, section 4): one list moved on its own site, one to another site.
  mtkvari: ['mtkvari.example', 30, { roundDays: 5, notRecognisedCount: 12, needsYou: 'moved', moved: [{ list: 'telefonebi', to: 'https://mtkvari.example/ka/mobiluri-telefonebi-c855?page=1', at: ago(2 * DAY), otherSite: false }, { list: 'sachuqrebi', to: 'https://gifts.example/sale', at: ago(9 * 3_600_000), otherSite: true }] }],
  modis: ['modis.example', 30, { roundDays: 6, needsYou: 'pageChanged', troubleSince: dayIn(-1), lastSeenOn: dayIn(-2) }],
  fexi: ['fexi.example', 10, { roundDays: 10, notRecognisedCount: 3 }],
  ostati: ['ostati.example', 20, { roundDays: 4, cutLists: 1 }],
  pricechek: ['pricechek.ge', 20, { roundDays: 2 }],
  tsigni: ['tsigni.example', 25, { roundDays: 7 }],
  meore: ['meore.example', 10, { roundDays: 7 }],
}

// ---- goods ----

export interface Offer {
  shop: string
  price: number
  /** What the shop says it was. On pricechek: what that site saw. */
  old?: number
  /** Days from today. */
  until?: number
  /** Its usual price, as our history would give it. */
  usual?: number
  /** We saw another price until so many days ago. */
  fell?: [number, number]
  /** All its prices: since so many days ago it cost so much. The last one is the price of today. */
  path?: [number, number][]
  /** The site does not offer it any more, since so many days. */
  gone?: number
  place?: ShopPlace
  seen?: number
  soldOut?: boolean
  low?: boolean
  sizes?: string[]
  priceFor?: PriceFor
  online?: 'onlineOnly' | 'branchOnly'
  /** The cheapest of its variants. */
  from?: boolean
  /** Asked in another money: amount and currency. The price is converted. */
  asked?: [number, string]
  /** Pieces in stock, as the shop says. */
  stock?: number
  /** The shop lists its sizes but does not say which are there. */
  sizesUnsure?: boolean
  /** Far from the middle price of its kind: that middle, and its unit when it is a price per unit (docs/PLAN_0.10.md, section 5.2). */
  far?: [number, string?]
  /** Sold out since so many days. Without it: since the first day. */
  soldOutFor?: number
  /** Never in stock when we looked. */
  neverInStock?: boolean
  /** The shop's own title, when the owner joined it by "Same product?" (docs/PLAN_0.10.md, section 9.3). */
  title?: string
  /** Nobody looked from so many days ago to so many days ago: the price before and after are periods of their own (docs/PLAN_0.12.md, section 8). */
  hole?: [number, number]
  /** Its oldest price was looked at only so many days apart: only the first and last day of that period are known. */
  sparse?: number
}
export interface Spec {
  kind: string
  brand?: string
  detail?: string
  size?: [number, string]
  title: string
  colour?: string
  model?: string
  code?: string
  forWhom?: ShopAudience
  checkSize?: boolean
  used?: boolean
  condition?: ShopCondition
  /** Facts of the kind (shop-facts.json): code and value. */
  facts?: Record<string, string>
  offers: Offer[]
}

const GEORGIAN = /[ა-ჰ]/
const MODEL_WORD = /^(?:[A-Za-z]*[a-z][A-Za-z]*|\d{1,3})$/
const MODEL_NAME = /^(?:[A-Za-z]*[a-z][A-Za-z]*|\d{1,3})(?: (?:[A-Za-z]*[a-z][A-Za-z]*|\d{1,3}))*$/
/** The model words right after the brand in a title, at most 4, up to the first word that is none (ShopNames.ModelAfter). */
function modelAfter(brand: string, title: string) {
  const at = title.toLowerCase().indexOf(brand.toLowerCase())
  const before = at > 0 ? title[at - 1] : ' '
  if (at < 0 || /[\p{L}\d]/u.test(before)) return null
  const words: string[] = []
  for (const w of title.slice(at + brand.length).split(' ').filter(Boolean)) {
    if (!MODEL_WORD.test(w) || words.length === 4) break
    words.push(w)
  }
  return words.some((w) => !/^\d/.test(w)) ? words.join(' ') : null
}

const g = (kind: string, brand: string, title: string, size: [number, string] | null, offers: Offer[], more: Partial<Spec> = {}): Spec => ({ kind, brand, title, ...(size && { size }), offers, ...more })
const coat = (brand: string, title: string, colour: string, forWhom: ShopAudience, offers: Offer[], more: Partial<Spec> = {}) => g('jackets', brand, title, null, offers, { colour, forWhom, ...more })

const GOODS: Spec[] = [
  // milk and bread
  g('milk', 'Alazani', 'რძე ალაზანი 3.2% 1ლ', [1, 'l'], [{ shop: 'kalaki', price: 2.99, old: 3.9, until: 4, usual: 3.9, sparse: 12 }, { shop: 'mtkvari', price: 3.75, usual: 3.75, hole: [12, 9] }, { shop: 'bazari', price: 3.6, until: 5 }], { detail: '3.2%' }),
  g('milk', 'Mtis Dila', 'რძე მთის დილა 2.5% 930მლ', [0.93, 'l'], [{ shop: 'kutxe', price: 3.99, until: 5, old: 4.6 }], { detail: '2.5%' }),
  g('milk', 'Kalaki', 'რძე კალაქი 2.2% 1ლ', [1, 'l'], [{ shop: 'kalaki', price: 2.75, usual: 2.75 }], { detail: '2.2%' }),
  g('milk', 'Zghapari', 'რძე ზღაპარი 3.2% 1ლ', [1, 'l'], [{ shop: 'mtkvari', price: 4.45, usual: 3.95, fell: [3.95, 9] }], { detail: '3.2%' }),
  g('milk', 'Alazani', 'რძე ალაზანი 3.2% 2ლ', [2, 'l'], [{ shop: 'kalaki', price: 6.4, usual: 6.5 }], { detail: '3.2%' }),
  g('milk', 'Kaxuri', 'რძე კახური უცხიმო 1ლ', [1, 'l'], [{ shop: 'bazari', price: 3.2, until: -1 }]),
  g('milk', 'Mtis Dila', 'რძე მთის დილა 3.2% 1ლ', [1, 'l'], [{ shop: 'mtkvari', price: 3.85, seen: 11 }], { detail: '3.2%' }),
  g('milk', 'Soflis Ezo', 'რძე სოფლის ეზო', null, [{ shop: 'kutxe', price: 3.4, until: 6 }]),
  g('milk', 'Zghapari', 'რძე ზღაპარი 3.2% 900მლ', [0.9, 'l'], [{ shop: 'kalaki', price: 3.49, soldOut: true, soldOutFor: 2 }], { detail: '3.2%' }),
  g('bread', 'Tone', 'პური თონე თეთრი 400გ', [0.4, 'kg'], [{ shop: 'mtkvari', price: 1.2, usual: 1.2 }, { shop: 'bazari', price: 1.35, until: 2 }]),
  g('bread', 'Puris Saxli', 'პური ჭვავის დაჭრილი 350გ', [0.35, 'kg'], [{ shop: 'kalaki', price: 2.1, old: 2.6, until: 3 }]),
  g('bread', 'Tone', 'ტოსტის პური 500გ', [0.5, 'kg'], [{ shop: 'kalaki', price: 2.95, usual: 2.9 }]),
  g('butter', 'Alazani', 'კარაქი ალაზანი 82.5% 200გ', [0.2, 'kg'], [{ shop: 'kalaki', price: 6.95, old: 9.2, until: 12, usual: 8.4 }, { shop: 'mtkvari', price: 8.3 }]),
  g('cheese', 'Svanuri', 'სულგუნი სვანური 1კგ', [1, 'kg'], [{ shop: 'mtkvari', price: 18.9, priceFor: 'kg', usual: 19.5 }]),
  g('eggs', 'Dilis Kvercxi', 'კვერცხი 10 ც', [10, 'piece'], [{ shop: 'kalaki', price: 4.6, usual: 5.4, until: 8, old: 5.9 }, { shop: 'kutxe', price: 5.2, until: 3 }]),
  // drinks
  g('cola', 'Iverka', 'კოლა ივერკა 2ლ', [2, 'l'], [{ shop: 'kalaki', price: 1.99, old: 2.9, until: 27, usual: 2.6 }, { shop: 'bazari', price: 2.45, until: 5 }, { shop: 'mtkvari', price: 2.75, fell: [2.8, 12] }]),
  g('cola', 'Iverka', 'კოლა ივერკა 0.5ლ', [0.5, 'l'], [{ shop: 'kalaki', price: 0.99, usual: 1.15, old: 1.6, until: 35 }, { shop: 'mtkvari', price: 1.25 }, { shop: 'bazari', price: 1.3, until: 6 }]),
  g('cola', 'Rustava Cola', 'რუსთავა კოლა 1.5ლ', [1.5, 'l'], [{ shop: 'mtkvari', price: 2.85, usual: 2.9 }]),
  g('cola', 'Kolkheti', 'კოლხეთი კოლა 24x330მლ', [0.33, 'l'], [{ shop: 'kutxe', price: 0.35, until: 9 }], { checkSize: true }),
  g('cola', 'Kolkheti', 'კოლხეთი კოლა 1ლ', [1, 'l'], [{ shop: 'bazari', price: 0.95, until: 4 }, { shop: 'kalaki', price: 2.2, usual: 2.2 }]),
  g('soft-drinks', 'Tarkhuna', 'ლიმონათი ტარხუნა 1ლ', [1, 'l'], [{ shop: 'kalaki', price: 1.85, old: 2.4, until: 29 }]),
  g('water', 'Nabeglari', 'წყალი ნაბეღლარი 6x1.5ლ', [9, 'l'], [{ shop: 'mtkvari', price: 6.9, usual: 7.2 }]),
  g('wine', 'Kvevris Guli', 'ღვინო საფერავი 0.75ლ', [0.75, 'l'], [{ shop: 'kalaki', price: 14.9, old: 22, until: 28, usual: 19.5 }, { shop: 'mtkvari', price: 18.5 }, { shop: 'kutxe', price: 21, until: 30 }]),
  g('wine', 'Tetri Cxeni', 'ცქრიალა ღვინო ბრუტი 0.75ლ', [0.75, 'l'], [{ shop: 'bazari', price: 16.4, old: 19.9, until: 29 }]),
  // what keeps
  g('chocolate', 'Ramina', 'შოკოლადის ნაკრები რამინა 250გ', [0.25, 'kg'], [{ shop: 'kalaki', price: 11.5, old: 15.9, until: 32, fell: [15.9, 3] }, { shop: 'mtkvari', price: 14.2 }]),
  g('cookies', 'Tafli Cookies', 'ორცხობილა თაფლით 500გ', [0.5, 'kg'], [{ shop: 'mtkvari', price: 5.6, old: 7.2 }]),
  g('instant-coffee', 'Dila', 'ყავა დილა ხსნადი 190გ', [0.19, 'kg'], [{ shop: 'kalaki', price: 16.9, old: 24.5, until: 14, usual: 21.9, path: [[160, 20.5], [131, 18.9], [124, 20.5], [88, 21.9], [47, 19.9], [40, 21.9], [6, 16.9]] }, { shop: 'bazari', price: 19.95, until: 5 }, { shop: 'mtkvari', price: 22.4 }]),
  g('tea', 'Guria', 'ჩაი გურია შავი 100 პაკეტი', [100, 'piece'], [{ shop: 'mtkvari', price: 6.3, usual: 6.3 }]),
  g('canned', 'Zghva', 'თევზის კონსერვი 240გ', [0.24, 'kg'], [{ shop: 'kutxe', price: 3.3, until: 11, old: 4.5 }]),
  g('oil', 'Mzis Oil', 'მზესუმზირის ზეთი 1ლ', [1, 'l'], [{ shop: 'kalaki', price: 4.95, usual: 6.1, old: 6.5, until: 1 }, { shop: 'bazari', price: 5.6, until: 2 }]),
  g('rice', 'Samegrelo', 'ბრინჯი 900გ', [0.9, 'kg'], [{ shop: 'mtkvari', price: 3.2, usual: 3.3 }]),
  g('washing-gel', 'Suptali', 'სარეცხი გელი სუფთალი 2.6ლ', [2.6, 'l'], [{ shop: 'kalaki', price: 21.9, old: 34.5, until: 7, usual: 29.9, path: [[160, 28.9], [102, 24.5], [95, 29.9], [4, 21.9]] }, { shop: 'mtkvari', price: 27.5 }]),
  g('toilet-paper', 'Rbili', 'ტუალეტის ქაღალდი 8 ც', [8, 'piece'], [{ shop: 'bazari', price: 6.4, until: 2, old: 8.2 }]),
  g('shampoo', 'Nami', 'შამპუნი ნამი 400მლ', [0.4, 'l'], [{ shop: 'kalaki', price: 8.9 }]),
  // New Year
  g('christmas-trees', 'Sochi Design', 'ნაძვის ხე ხელოვნური 180სმ', null, [{ shop: 'ostati', price: 149, old: 199 }, { shop: 'kalaki', price: 169 }, { shop: 'naperi', price: 189, place: 'saved', seen: 2 }]),
  g('christmas-trees', 'Tovlis Nadzvi', 'ნაძვის ხე თოვლიანი 120სმ', null, [{ shop: 'ostati', price: 79.9, low: true }]),
  g('christmas-trees', 'Bakuriani', 'ცოცხალი ნაძვი ქოთანში', null, [{ shop: 'ostati', price: 65, online: 'branchOnly' }]),
  g('christmas-lights', 'Varskvlavi', 'გირლიანდა LED 10მ თბილი', null, [{ shop: 'ostati', price: 12.5, old: 18, fell: [18, 2] }, { shop: 'kalaki', price: 15.9 }]),
  g('christmas-lights', 'Varskvlavi', 'გარე განათება ყინულის ლოლუები 3მ', null, [{ shop: 'ostati', price: 34 }]),
  g('christmas-decoration', 'Sochi Design', 'სათამაშოების ნაკრები 24 ც', null, [{ shop: 'ostati', price: 19.9, old: 29.9, priceFor: 'set' }]),
  g('christmas-decoration', 'Tovlis Babua', 'თოვლის ბაბუა დეკორატიული 60სმ', null, [{ shop: 'kalaki', price: 42, old: 60, until: 21, online: 'onlineOnly' }]),
  // clothes and shoes
  coat('Nord Kari', 'ქურთუკი ქალის დათბილული შავი', 'Black', 'women', [{ shop: 'modis', price: 129, old: 219, sizes: ['S', 'M', 'L'], usual: 149 }], { model: 'nk-11', code: 'NK-1104' }),
  coat('Nord Kari', 'ქურთუკი ქალის დათბილული ლურჯი', 'Blue', 'women', [{ shop: 'modis', price: 139, old: 219, sizes: ['M', 'XL'] }], { model: 'nk-11', code: 'NK-1104' }),
  coat('Nord Kari', 'ქურთუკი ქალის დათბილული მწვანე', 'Green', 'women', [{ shop: 'modis', price: 139, old: 219, sizes: ['S'] }], { model: 'nk-11', code: 'NK-1104' }),
  coat('Tusheti', 'ქურთუკი კაცის ზამთრის', 'Grey', 'men', [{ shop: 'modis', price: 189, sizes: ['L', 'XL'] }, { shop: 'fexi', price: 239, old: 299, sizes: ['M', 'L'] }], { code: 'TS-880' }),
  coat('Tusheti', 'პალტო კაცის შალის', 'Black', 'men', [{ shop: 'modis', price: 259, old: 320 }]),
  coat('Ciciqo', 'ბავშვის კომბინეზონი ზამთრის', 'Red', 'children', [{ shop: 'modis', price: 99, old: 145, sizes: ['104', '110', '128'] }]),
  g('sweaters', 'Matkli', 'სვიტერი შალის ქალის', null, [{ shop: 'modis', price: 69.5, old: 99, sizes: ['S', 'M'] }], { forWhom: 'women', colour: 'White' }),
  g('dresses', 'Matkli', 'კაბა საღამოს', null, [{ shop: 'modis', price: 115, sizes: ['36', '38'] }], { forWhom: 'women', colour: 'Red' }),
  g('boots', 'Gzis Pexi', 'ჩექმა კაცის ტყავის', null, [{ shop: 'fexi', price: 199, old: 289, sizes: ['42', '43', '44'], usual: 245 }], { forWhom: 'men', code: 'GP-311' }),
  g('boots', 'Gzis Pexi', 'ჩექმა ქალის თბილი', null, [{ shop: 'fexi', price: 175, sizes: ['37', '38'] }], { forWhom: 'women', code: 'GP-420' }),
  // presents
  g('toys', 'Kubiki', 'სათამაშო კონსტრუქტორი 320 დეტალი', null, [{ shop: 'tsigni', price: 59.9, old: 79.9 }, { shop: 'kalaki', price: 74.5 }]),
  g('toys', 'Datuna', 'რბილი დათვი 40სმ', null, [{ shop: 'kalaki', price: 24.9, old: 35, until: 20 }]),
  g('books', 'Taro', 'ქართული ზღაპრები ილუსტრირებული', null, [{ shop: 'tsigni', price: 28, old: 35 }]),
  g('books', 'Taro', 'სამზარეულოს წიგნი', null, [{ shop: 'tsigni', price: 42 }]),
  g('smart-watches', 'Saati', 'სმარტ საათი Saati Fit 3', null, [{ shop: 'teqno', price: 199, old: 259, place: 'seenOnPricechek', path: [[150, 259], [60, 239], [12, 199]] }, { shop: 'ekrani', price: 229, place: 'seenOnPricechek', path: [[150, 269], [80, 249], [20, 229]] }], { code: 'SF3-BK' }),
  g('audio', 'Xma', 'უკაბელო ყურსასმენი Xma Buds 2', null, [{ shop: 'ekrani', price: 89, old: 179, place: 'seenOnPricechek' }], { code: 'XB2' }),
  // large things and building goods
  g('tvs', 'Ekrani', 'ტელევიზორი 55" 4K Smart', null, [{ shop: 'teqno', price: 1399, old: 1699, place: 'seenOnPricechek', usual: 1629, path: [[160, 1749], [118, 1699], [71, 1629], [9, 1399]] }, { shop: 'ekrani', price: 1599, place: 'seenOnPricechek', path: [[160, 1799], [96, 1699], [40, 1599]] }, { shop: 'kalaki', price: 1649, path: [[140, 1649]] }], { code: 'EK55U7' }),
  g('fridges', 'Kinuli', 'მაცივარი 320ლ No Frost', null, [{ shop: 'ekrani', price: 1249, old: 1390, place: 'seenOnPricechek' }], { code: 'KN-320' }),
  g('vacuum-cleaners', 'Suptali', 'მტვერსასრუტი ვერტიკალური', null, [{ shop: 'teqno', price: 449, place: 'seenOnPricechek', seen: 9 }], { code: 'SV-9' }),
  g('power-tools', 'Ostati', 'დრელი აკუმულატორული 18V', null, [{ shop: 'ostati', price: 139, old: 189 }, { shop: 'teqno', price: 165, place: 'seenOnPricechek' }], { code: 'OD-18' }),
  g('floors', 'Muxa', 'ლამინატი მუხა 8მმ', null, [{ shop: 'ostati', price: 24.9, priceFor: 'm2', old: 31.5 }], { detail: '8 mm' }),
  g('floors', 'Fila', 'კერამიკული ფილა 60x60', null, [{ shop: 'ostati', price: 32, priceFor: 'm2' }]),
  g('furniture', 'Saxli', 'სამზარეულოს მაგიდა და 4 სკამი', null, [{ shop: 'ostati', price: 549, priceFor: 'set', online: 'branchOnly' }]),
  g('other', 'Nebismieri', 'სხვადასხვა საქონელი', null, [{ shop: 'kalaki', price: 9.9 }]),
  // worth a thought for somebody who sells them on
  g('phones', 'Qari', 'სმარტფონი Qari X12 128GB', null, [{ shop: 'teqno', price: 899, old: 1099, place: 'seenOnPricechek', path: [[158, 1199], [120, 1099], [45, 999], [8, 899]] }, { shop: 'ekrani', price: 1049, place: 'seenOnPricechek', path: [[158, 1199], [66, 1099], [21, 1049]] }, { shop: 'kalaki', price: 1099, path: [[90, 1149], [31, 1099]] }], { code: 'QX12-128', detail: '128 GB' }),
  g('phones', 'Qari', 'Qari X12 128GB, used, grade A', null, [{ shop: 'meore', price: 640 }], { used: true, code: 'QX12-128', detail: '128 GB, grade A' }),
  g('phones', 'Qari', 'Qari X12 128GB, used, grade B', null, [{ shop: 'meore', price: 575 }], { used: true, code: 'QX12-128', detail: '128 GB, grade B' }),
  g('game-consoles', 'Tamashi', 'სათამაშო კონსოლი Tamashi One 1TB', null, [{ shop: 'ekrani', price: 1290, old: 1490, place: 'seenOnPricechek', path: [[155, 1490], [30, 1390], [6, 1290]] }, { shop: 'teqno', price: 1449, place: 'seenOnPricechek', path: [[155, 1499], [50, 1449]] }], { code: 'TM-1000' }),
  g('small-appliances', 'Dila', 'ყავის აპარატი Dila Barista', null, [{ shop: 'kalaki', price: 389, old: 529, path: [[150, 499], [90, 479], [11, 389]] }, { shop: 'ekrani', price: 519, place: 'seenOnPricechek', path: [[150, 529], [40, 519]], title: 'Coffee machine Dila Barista 20 bar' }], { code: 'DB-20' }),
  g('heaters', 'Kinuli', 'ელექტრო გამათბობელი 2000W', null, [{ shop: 'ostati', price: 119, old: 165, path: [[145, 129], [85, 165], [5, 119]] }, { shop: 'kalaki', price: 155, path: [[60, 149], [33, 155]] }], { code: 'KH-2000' }),
  g('power-tools', 'Ostati', 'კუთხსახეხი 125მმ 900W', null, [{ shop: 'ostati', price: 95, usual: 129, path: [[150, 129], [7, 95]] }], { code: 'OG-125' }),
  g('hand-tools', 'Ostati', 'ხელსაწყოების ნაკრები 108 ც', null, [{ shop: 'ostati', price: 129, old: 189, path: [[150, 179], [14, 129]] }, { shop: 'sporti', price: 175, place: 'seenOnPricechek' }], { code: 'OT-108' }),
  g('bicycles', 'Mtis Gza', 'ველოსიპედი Mtis Gza 27.5', null, [{ shop: 'sporti', price: 690, place: 'seenOnPricechek', path: [[158, 950], [95, 890], [48, 790], [16, 690]] }, { shop: 'kalaki', price: 849, path: [[158, 949], [64, 849]] }], { code: 'MG-275' }),
  g('winter-sport', 'Gudauri', 'სათხილამურო ჩაფხუტი Gudauri Pro', null, [{ shop: 'sporti', price: 149, old: 219, place: 'seenOnPricechek', path: [[150, 139], [60, 199], [9, 149]] }], { code: 'GP-HL' }),
  g('strollers', 'Ciciqo', 'საბავშვო ეტლი Ciciqo City', null, [{ shop: 'naperi', price: 520, place: 'saved', seen: 1 }, { shop: 'kalaki', price: 560, old: 690, path: [[150, 690], [23, 560]] }, { shop: 'ekrani', price: 649, place: 'seenOnPricechek' }], { code: 'CC-01' }),
  g('laptops', 'Ekrani', 'ლეპტოპი Ekrani Book 15 16/512', null, [{ shop: 'teqno', price: 699, old: 1899, place: 'seenOnPricechek', path: [[120, 1899], [3, 699]] }, { shop: 'ekrani', price: 1799, place: 'seenOnPricechek', path: [[158, 1999], [73, 1799]] }], { code: 'EB15-512' }),
  g('tablets', 'Qari', 'პლანშეტი Qari Tab 11', null, [{ shop: 'ekrani', price: 459, gone: 4, path: [[120, 549], [52, 459]] }], { code: 'QT-11' }),
  g('laptops', 'Qari', 'ლეპტოპი Qari Air 14 8/256', null, [{ shop: 'teqno', price: 1249, place: 'seenOnPricechek', seen: 3, path: [[154, 1399], [101, 1349], [58, 1299], [17, 1249]] }, { shop: 'ekrani', price: 1199, place: 'seenOnPricechek', seen: 2, path: [[154, 1449], [77, 1299], [26, 1199]] }], { code: 'QA14-256' }),
  // the whole market: facts, conditions, "from" and converted prices
  g('phones', 'Qari', 'სმარტფონი Qari X12 256GB', null, [{ shop: 'teqno', price: 1049, place: 'seenOnPricechek' }, { shop: 'ekrani', price: 1179, stock: 2 }], { code: 'QX12-256', facts: { memory: '256', colour: 'black' } }),
  g('phones', 'Qari', 'Qari X12 256GB, opened box', null, [{ shop: 'ekrani', price: 949, stock: 1 }], { condition: 'opened', code: 'QX12-256', facts: { memory: '256' } }),
  g('phones', 'Mze', 'სმარტფონი Mze M5', null, [{ shop: 'kalaki', price: 379, from: true }, { shop: 'teqno', price: 429, place: 'seenOnPricechek' }], { code: 'MZ-M5' }),
  g('phones', 'Mze', 'Mze M5 phone, 64GB', null, [{ shop: 'bazari', price: 310 }], { condition: 'notSaid', facts: { memory: '64' } }),
  g('drills', 'Ostati', 'ბურღი-სახრახნისი 18V, ღია შეფუთვა', null, [{ shop: 'ostati', price: 119, from: true, stock: 3 }], { condition: 'opened', code: 'OD-18', facts: { 'drill-type': 'cordless', 'tool-volts': '18' } }),
  g('sofas', 'Rbili', 'კუთხის დივანი 240 სმ', null, [{ shop: 'modis', price: 1890, old: 2290 }, { shop: 'ostati', price: 2150, place: 'seenOnPricechek' }], { code: 'RB-240', facts: { 'furniture-width': '240', material: 'fabric' } }),
  g('sofas', 'Rbili', 'დივანი 180 სმ', null, [{ shop: 'modis', price: 990 }], { code: 'RB-180', facts: { 'furniture-width': '180' } }),
  g('perfume', 'Suni', 'Suni Noir 50 ml, copy', null, [{ shop: 'bazari', price: 35 }], { condition: 'copy', facts: { 'perfume-ml': '50' } }),
  g('perfume', 'Suni', 'სუნამო Suni Noir 50 მლ', null, [{ shop: 'kalaki', price: 189, old: 229 }], { code: 'SN-50', facts: { 'perfume-ml': '50' } }),
  g('guitars', 'Simi', 'აკუსტიკური გიტარა Simi A1', null, [{ shop: 'tsigni', price: 402, asked: [149, 'USD'] }], { code: 'SA-1', facts: { 'guitar-type': 'acoustic', strings: '6' } }),
  g('construction-sets', 'Kubi', 'კონსტრუქტორი Kubi City 512 დეტალი', null, [{ shop: 'kalaki', price: 129, stock: 4 }, { shop: 'sporti', price: 169, place: 'seenOnPricechek' }, { shop: 'teqno', price: 175, place: 'seenOnPricechek', soldOut: true }], { code: 'KC-512', facts: { details: '512', age: '6' } }),
  g('construction-sets', 'Kubi', 'Kubi City 512, used, complete', null, [{ shop: 'meore', price: 110 }], { used: true, code: 'KC-512', facts: { details: '512' } }),
  g('boots', 'Fexi', 'ზამთრის ფეხსაცმელი Fexi Trek', null, [{ shop: 'fexi', price: 189, sizes: ['40', '41', '42', '43'], sizesUnsure: true }], { forWhom: 'men' }),
  g('tvs', 'Ekrani', 'Ekrani EK55 UHD Smart TV', null, [{ shop: 'kalaki', price: 1890 }]),
  // wrong data put right: far from its kind, an old price that nobody believes, sold out since a day or since the first look
  g('laptops', 'Qari', 'Qari laptop sleeve 15.6', null, [{ shop: 'teqno', price: 39, far: [1849] }], { code: 'QS-156' }),
  g('laptops', 'Ekrani', 'ლეპტოპი Ekrani Pro 16', null, [{ shop: 'ekrani', price: 88353, far: [1849] }], { code: 'EP-16' }),
  g('hand-tools', 'Ostati', 'ბურღი Ostati 18V', null, [{ shop: 'ostati', price: 179, old: 899 }], { code: 'OT-18V' }),
  g('construction-sets', 'Kubi', 'კონსტრუქტორი Kubi Space 300', null, [{ shop: 'kalaki', price: 175, soldOut: true, neverInStock: true }], { code: 'KS-300' }),
  // the same product in several shops (docs/PLAN_0.10.md, section 9): other products until the owner says Same
  g('phones', 'Qari', 'Qari X12 128 GB Midnight Dual SIM', null, [{ shop: 'bazari', price: 949 }], { facts: { memory: '128', colour: 'black' } }),
  g('game-consoles', 'Tamashi', 'Tamashi One 1TB Edition', null, [{ shop: 'teqno', price: 1340 }]),
  g('sauces', 'Sloboda', 'მაიონეზი Sloboda 200 მლ', [0.2, 'l'], [{ shop: 'kalaki', price: 3.5 }]),
  g('sauces', 'Sloboda', 'მაიონეზი Sloboda 200 გ', [0.2, 'kg'], [{ shop: 'mtkvari', price: 3.7 }]),
  // The goods that the mock of the USA pairs with US offers (mockAbroad.ts): one set by its maker's number, one phone by its model.
  g('construction-sets', 'LEGO', "LEGO Disney Maleficent's Dragon Form 43240", null, [{ shop: 'tsigni', price: 299 }, { shop: 'kalaki', price: 320, seen: 1 }], { code: '43240', detail: 'set 43240' }),
  g('phones', 'Apple', 'Apple iPhone 15 128GB Black', null, [{ shop: 'teqno', price: 2399, place: 'seenOnPricechek' }], { code: 'IP15-128', detail: 'iPhone 15, 128 GB', facts: { memory: '128', colour: 'black' } }),
  // Used phones of a model that no listing has, for "Used ones in shops" under a check (docs/PLAN_0.12.md, section 6, finding 2).
  g('phones', 'Apple', 'Apple iPhone 13 128GB, used', null, [{ shop: 'ekrani', price: 1199, stock: 1 }], { condition: 'used', code: 'IP13-128-U', facts: { memory: '128' } }),
  g('phones', 'Apple', 'iPhone 13 mini 128GB, used', null, [{ shop: 'teqno', price: 999 }], { condition: 'used', facts: { memory: '128' } }),
]

/** Product numbers of the goods that the mock of the USA pairs (mockAbroad.ts). */
export const LEGO_ID = GOODS.findIndex((x) => x.brand === 'LEGO') + 1
export const IPHONE_ID = GOODS.findIndex((x) => x.brand === 'Apple') + 1

// ---- the mock ----

export interface Item { spec: Spec; id: number; productId: number; offer: Offer; until: string | null; typed?: string }

export const below = (a: number, b: number) => Math.round((1 - a / b) * 1000) / 10
const middleOf = (values: number[]) => {
  const sorted = values.toSorted((a, b) => a - b)
  return Math.round(50 * sorted[Math.floor((sorted.length - 1) / 2)] + 50 * sorted[Math.floor(sorted.length / 2)]) / 100
}
export const round = (value: number) => Math.round(value * 100) / 100
const fact = (code: ShopFactCode, part: Partial<ShopFact> = {}): ShopFact => ({ code, price: null, percent: null, count: null, day: null, shop: null, ...part })

/** today, full: 40 days of prices. early: the first day. running: reading has just begun. empty: nothing, and reading is off. */
export function createShops(scenario: Scenario) {
  const hasPrices = scenario === 'full' || scenario === 'today' || scenario === 'early'
  const early = scenario === 'early'
  const days = early ? 0 : scenario === 'full' ? 160 : 40
  const goods = hasPrices ? [...GOODS] : []
  let settings: ShopSettings = {
    kinds: [], shops: [], hiddenWords: [], audiences: ['women', 'men', 'children'], sizes: [], goodPricePct: 10,
    // The money brief is hidden at first, as on the server; the full scenario shows it.
    blocks: ['glance', 'brief', 'myList', 'newYear', 'ideas', 'worthALook', 'endsSoon', 'secondHand', 'toSell', 'cheaper', 'dataToday'].map((code) => ({ code, shown: !['toSell', 'cheaper'].includes(code) && (code !== 'dataToday' || scenario === 'full'), rows: 3, value: null })), hintClosed: scenario === 'today',
    savedSearches: scenario === 'full' ? [{ name: 'Winter boots in 42', path: '/shops/kind/boots?size=42&order=price' }, { name: 'Milk up to 3 ₾', path: '/shops/kind/milk?max=3' }, { name: 'iPhone 15 in shops', path: '/shops/find?kind=phones&q=iphone%2015' }, { name: 'Consoles and phones', path: '/shops/find?kind=game-consoles|phones&max=2000' }, { name: 'Cheap ski gear', path: '/shops/kind/winter-sport?max=300' }, { name: 'Prius in Tbilisi', path: '/products?c=cars&q=prius' }] : [], orders: [], smallestDifferenceGel: 10, lanes: 8, firstGroups: [],
    // The money brief as a message (docs/PLAN_0.9.md, section 8): every morning, as for a new customer.
    brief: 'day',
    // New chances (docs/PLAN_0.9.md, section 7): on in the full scenario, so the Budget page shows the switch on.
    chances: { on: scenario === 'full', mostADay: 3, smallestLeftGel: 30, checkedAt: scenario === 'full' ? ago(20 * 60_000) : null, onSince: scenario === 'full' ? ago(3 * 86_400_000) : null },
  }
  let finds = scenario === 'full' ? 2 : 0
  // After the numbers of the made-up goods and their items, which reach 1000 with 100 goods.
  let nextId = 5000

  const items: Item[] = goods.flatMap((spec, i) => spec.offers.map((offer, j) => ({ spec, offer, id: (i + 1) * 10 + j, productId: i + 1, until: offer.until === undefined ? null : dayIn(offer.until) })))
  // Something that the customer typed, and nobody has looked at since.
  if (scenario === 'full')
    items.push({ spec: { kind: 'winter-sport', brand: 'Gudauri', title: 'Skates, size 38, in the window of the shop at the station', offers: [] }, offer: { shop: 'sporti', price: 85, seen: 12, path: [[34, 99], [12, 85]] }, id: 900, productId: 900, until: null, typed: dayIn(-12) })
  /** What the customer said to "Check it first". */
  const answers = new Map<number, ShopPriceDto['answer']>()
  /** When an update read an item (docs/PLAN_0.10.md, section 7). */
  const readAt = new Map<number, string>()

  // ---- kinds and shops ----

  const seeds = kindSeeds as KindSeed[]
  const seedOf = (code: string) => seeds.find((k) => k.code === code)
  function inherited<K extends 'sized' | 'newYear' | 'keeps'>(code: string, key: K): KindSeed[K] | undefined {
    const seed = seedOf(code)
    return seed?.[key] ?? (seed?.parent ? inherited(seed.parent, key) : undefined)
  }
  const kindsBelow = (code: string): string[] => [code, ...seeds.filter((k) => k.parent === code).flatMap((k) => kindsBelow(k.code))]
  const stateOf = (x: Item): ShopPriceDto['state'] => (x.offer.gone !== undefined ? 'gone' : x.offer.soldOut ? 'soldOut' : x.until !== null && x.until < dayIn(0) ? 'ended' : (x.offer.seen ?? 0) > 7 ? 'old' : 'current')
  const isCurrent = (x: Item) => stateOf(x) === 'current'
  const kindName = (code: string) => seedOf(code)?.en ?? labelOf(code)
  const kindDto = (k: KindSeed, from = items): ShopKindDto => {
    const codes = new Set(kindsBelow(k.code))
    return {
      code: k.code, name: kindName(k.code), parent: k.parent ?? null, unit: k.unit ?? null, sized: (inherited(k.code, 'sized') ?? null) as ShopSizeType | null, newYear: inherited(k.code, 'newYear') ?? null,
      noReader: k.noReader ?? false, priceCount: from.filter((x) => codes.has(x.spec.kind) && isCurrent(x)).length,
    }
  }
  const extraShops: ShopDto[] = []
  const nameOf = (code: string) => SHOPS.find((x) => x[0] === code)?.[1] ?? extraShops.find((x) => x.code === code)?.name ?? code
  const shops = (): ShopDto[] => [
    ...SHOPS.map(([code, name, sourceCode]): ShopDto => {
      const own = items.filter((x) => x.offer.shop === code)
      return { code, name, url: `https://${code}.example`, privateUse: code === PRIVATE, sourceCode, priceCount: own.filter(isCurrent).length, seenOn: own.length > 0 ? dayIn(-Math.min(...own.map((x) => x.offer.seen ?? 0))) : null }
    }),
    ...extraShops,
  ]
  const reading: ShopReadingDto = {
    on: scenario !== 'empty', firstDay: hasPrices ? dayIn(-days) : null, judgeFrom: hasPrices ? dayIn(14 - days) : null, showDates: early, running: scenario === 'running' ? 'kalaki.example' : null,
  }

  // ---- one price ----

  const unitOf = (spec: Spec, offer: Offer) => (offer.priceFor === 'm2' ? 'm2' : offer.priceFor === 'kg' ? 'kg' : (spec.size?.[1] ?? null))
  const unitPrice = (x: Item) => (x.offer.priceFor === 'm2' || x.offer.priceFor === 'kg' ? x.offer.price : x.spec.size ? round(x.offer.price / x.spec.size[0]) : null)
  const sameProduct = (x: Item) => items.filter((o) => o.productId === x.productId)
  const others = (x: Item) =>
    sameProduct(x)
      .filter((o) => o.id !== x.id && isCurrent(o) && !o.typed && answers.get(o.id) !== 'other' && (o.offer.priceFor ?? 'piece') === (x.offer.priceFor ?? 'piece'))
      .toSorted((a, b) => a.offer.price - b.offer.price)

  function judge(x: Item): { verdict: ShopVerdict | null; facts: ShopFact[] } {
    const { price, old, fell, place } = x.offer
    const usual = early ? undefined : x.offer.usual
    const first = dayIn(-days)
    if (!isCurrent(x)) return { verdict: null, facts: stateOf(x) === 'ended' ? [fact('offerEnded', { day: x.until })] : [] }
    const rest = others(x)
    const doubt = answers.get(x.id) !== 'right' && rest.length > 0 && price < 0.6 * rest[0].offer.price
    const facts: ShopFact[] = []
    let verdict: ShopVerdict
    const reliable = rest.filter((o) => !(others(o).length > 0 && o.offer.price < 0.6 * others(o)[0].offer.price))
    const far = x.offer.far && answers.get(x.id) !== 'right' ? fact('farFromKind', { price: x.offer.far[0], count: 40, unit: x.offer.far[1] ?? null }) : null
    const question = far ?? (doubt ? fact('checkShop', { price: rest[0].offer.price, percent: below(price, rest[0].offer.price), shop: rest[0].offer.shop })
      : answers.get(x.id) !== 'right' && place === 'seenOnPricechek' && old && price < 0.6 * old ? fact('checkEarlier', { price: old, percent: below(price, old) }) : null)
    if (question) {
      verdict = 'checkFirst'
      facts.push(question)
    } else if (reliable.length > 0 && reliable[0].offer.price <= 0.95 * price) {
      verdict = 'cheaperElsewhere'
      facts.push(fact('cheaperAt', { price: reliable[0].offer.price, percent: below(reliable[0].offer.price, price), shop: reliable[0].offer.shop }))
    } else {
      const middle = reliable.length > 1 ? middleOf(reliable.map((o) => o.offer.price)) : null
      const limit = 1 - settings.goodPricePct / 100
      if (usual && price <= limit * usual) facts.push(fact('belowUsual', { price: usual, percent: below(price, usual), count: 24 }))
      if (middle && price <= limit * middle) facts.push(fact('belowShops', { price: middle, percent: below(price, middle), count: reliable.length }))
      verdict = facts.length > 0 ? 'goodPrice' : !usual ? 'tooEarly' : price >= 1.1 * usual ? 'aboveUsual' : 'normal'
    }
    if (x.typed) return { verdict, facts }
    if (usual && !facts.some((f) => f.code === 'belowUsual')) facts.push(fact('usual', { price: usual, count: 24 }))
    if (!usual && !question) facts.push(old && !fell ? fact('alreadyReduced', { day: first }) : fact('sinceDay', { day: fell && !early ? dayIn(1 - fell[1]) : first }))
    for (const o of rest.filter((r) => !reliable.includes(r) && r.offer.price < price)) facts.push(fact('doubtfulOther', { price: o.offer.price, shop: o.offer.shop }))
    if (!question && reliable.length > 0 && reliable[0].offer.price > price) facts.push(fact('cheapestOf', { price: reliable[0].offer.price, percent: below(price, reliable[0].offer.price), count: reliable.length + 1, shop: reliable[0].offer.shop }))
    if (x.spec.kind === 'milk' && unitPrice(x) !== null && unitPrice(x)! < 3.1) facts.push(fact('unitBelowKind', { price: 3.75, percent: below(unitPrice(x)!, 3.75), count: 9 }))
    if (fell && !early) facts.push(fact('sawFall', { price: fell[0], percent: Math.max(0, below(price, fell[0])), day: dayIn(-fell[1]) }))
    if (old && question?.code !== 'checkEarlier' && (place === 'seenOnPricechek' || old <= 5 * price)) facts.push(fact(place === 'seenOnPricechek' ? 'earlierOnPricechek' : 'shopSays', { price: old, percent: below(price, old) }))
    return { verdict, facts: facts.filter((f) => f.code !== 'sawFall' || f.percent! > 0) }
  }

  const placeOf = (x: Item): ShopPlace => x.offer.place ?? (x.typed ? 'typed' : x.offer.online ?? (SHOPS.find((s) => s[0] === x.offer.shop)?.[2] ? 'online' : 'chainOffer'))
  /** When the app read it: today some minutes or hours ago, on other days at some time of that day. A typed or saved price has no time. */
  function seenAtOf(x: Item, place: ShopPlace, seenOn: string) {
    if (x.typed || place === 'typed' || place === 'saved') return null
    const read = readAt.get(x.id)
    if (read) return read
    const midnight = Date.parse(`${seenOn}T00:00:00+04:00`)
    return new Date(Math.max(midnight, Math.min(midnight + ((x.id * 37) % 1200) * 60_000, Date.now() - (3 + (x.id % 50)) * 60_000))).toISOString()
  }

  function priceDto(x: Item): ShopPriceDto {
    const { offer, spec } = x
    const place = placeOf(x)
    const onPricechek = place === 'seenOnPricechek'
    const seenOn = x.typed ?? dayIn(-(offer.seen ?? 0))
    return {
      itemId: x.id, shopCode: offer.shop, shopName: nameOf(offer.shop), privateUse: offer.shop === PRIVATE, price: offer.price, priceFor: offer.priceFor ?? 'piece', unitPrice: unitPrice(x), unit: unitOf(spec, offer), checkSize: spec.checkSize ?? false,
      shopSaysOld: onPricechek || (offer.old ?? 0) > 5 * offer.price ? null : (offer.old ?? null), earlierOnPricechek: onPricechek ? (offer.old ?? null) : null, offerFrom: null, offerUntil: x.until, seenOn, savedOn: place === 'saved' ? seenOn : null, current: isCurrent(x), state: stateOf(x), place,
      stock: offer.soldOut ? 'soldOut' : offer.low ? 'low' : place === 'chainOffer' ? 'unknown' : 'inStock', sizes: (offer.sizes ?? []).map((name): ShopItemSize => ({ name, inStock: offer.sizesUnsure ? null : true })), ...judge(x),
      priceFrom: offer.from ?? false, asked: offer.asked?.[0] ?? null, askedIn: offer.asked?.[1] ?? null, stockCount: offer.stock ?? null, condition: conditionOf(spec), oldNotShown: !onPricechek && (offer.old ?? 0) > 5 * offer.price,
      url: place === 'typed' ? null : place === 'chainOffer' ? 'https://ekalata.gov.ge' : onPricechek ? 'https://pricechek.ge' : `https://${offer.shop}.example/${x.id}`, linkTo: place === 'typed' ? 'none' : place === 'chainOffer' ? 'ekalata' : onPricechek ? 'pricechek' : 'shop',
      seenAt: seenAtOf(x, place, seenOn), title: offer.title ?? spec.title,
      goneOn: offer.gone === undefined ? null : dayIn(-offer.gone), answer: answers.get(x.id) ?? null, otherSites: x.id === 160 ? [{ itemId: 9000, price: 2.1, priceFor: 'piece', place: 'chainOffer', state: 'current', seenOn: dayIn(-1), offerUntil: dayIn(2), url: 'https://ekalata.gov.ge', linkTo: 'ekalata' }] : [],
    }
  }

  // ---- lists ----

  const conditionOf = (spec: Spec): ShopCondition => spec.condition ?? (spec.used ? 'used' : 'new')
  const factsOf = (spec: Spec): FindFactDto[] =>
    Object.entries(spec.facts ?? {}).map(([code, value]) => ({ code, name: FACT_NAMES[code]?.[0] ?? code, value, text: `${value}${FACT_NAMES[code]?.[1] ?? ''}` }))
  /** Kinds that the customer chose, and pairs that are not the same. */
  const chosenKinds = new Set<number>()
  const originalKinds = new Map<number, string>()
  const apart = new Set<string>()
  function perhapsSameOf(id: number): ShopLineDto[] {
    const own = items.find((x) => x.productId === id)
    if (!own || own.spec.kind !== 'tvs' || own.spec.used) return []
    return items.filter((x) => x.productId !== id && x.spec.kind === 'tvs' && x.spec.brand === own.spec.brand && !x.spec.code && !apart.has(`${id}-${x.productId}`) && isCurrent(x)).map((x) => lineDto(x, 1, false))
  }

  /** The name of 0.11 (ShopNames.Of): kind, brand and facts. */
  const plainName = (spec: Spec) => [kindName(spec.kind), spec.brand, spec.detail, spec.colour, spec.size && sizeText(spec.size[0], spec.size[1])].filter(Boolean).join(', ')
  /**
   * As ShopNames.Display on the server (docs/PLAN_0.12.md, section 6, finding 7), without its list of phone models: brand and model, from a model code
   * made of words or from the Latin words after the brand in a Georgian title, then the size; a Latin title of a thing that is no food is its own name.
   */
  const nameOfProduct = (spec: Spec) => {
    const food = seedOf(spec.kind)?.unit != null
    const brand = spec.brand?.trim()
    if (food || !brand) return plainName(spec)
    const code = spec.code?.trim()
    let name = code && MODEL_NAME.test(code) ? (code.toLowerCase().startsWith(`${brand.toLowerCase()} `) ? code : `${brand} ${code}`) : null
    if (!name && GEORGIAN.test(spec.title)) {
      const words = modelAfter(brand, spec.title)
      if (words) name = `${brand} ${words}`
    }
    if (!name) return !GEORGIAN.test(spec.title) && /[A-Za-z]{3}/.test(spec.title) ? spec.title : plainName(spec)
    return spec.size ? `${name}, ${sizeText(spec.size[0], spec.size[1])}` : name
  }
  const isOwnWords = (productId: number) => items.filter((x) => x.productId === productId).every((x) => x.typed)
  const rank: Record<ShopVerdict, number> = { goodPrice: 0, lowestSeen: 1, tooEarly: 2, normal: 3, cheaperElsewhere: 4, aboveUsual: 5, checkFirst: 6 }
  const rankOf = (x: ShopLineDto) => (x.price.verdict === null ? 9 : x.price.facts.some((f) => f.code === 'sawFall' || f.code === 'earlierOnPricechek') && x.price.verdict !== 'checkFirst' ? Math.min(1, rank[x.price.verdict]) : rank[x.price.verdict])
  const SECTIONS = ['current', 'otherUnit', 'noSize', 'old', 'soldOut'] as const

  function lineDto(x: Item, colours: number, byUnit: boolean): ShopLineDto {
    const { spec } = x
    const price = priceDto(x)
    const kind = seedOf(spec.kind)!
    const current = sameProduct(x).filter(isCurrent)
    const next = others(x)[0]
    return {
      productId: x.productId, name: nameOfProduct(spec), title: spec.title, ownWords: isOwnWords(x.productId), kind: spec.kind, kindName: kindName(spec.kind), brand: spec.brand ?? null, sizeAmount: spec.size?.[0] ?? null, sizeUnit: spec.size?.[1] ?? null, forWhom: spec.forWhom ?? null, modelKey: spec.model ?? null, colours,
      section: price.state === 'soldOut' ? 'soldOut' : !price.current ? 'old' : byUnit && kind.unit && price.unitPrice === null ? 'noSize' : byUnit && kind.unit && price.unit !== kind.unit ? 'otherUnit' : 'current',
      price, shopCount: current.length, differencePct: next && price.verdict !== 'checkFirst' && next.offer.price > x.offer.price ? round(((next.offer.price - x.offer.price) / x.offer.price) * 100) : null,
      condition: conditionOf(spec), facts: factsOf(spec), priceFrom: x.offer.from ?? false, asked: x.offer.asked?.[0] ?? null, askedIn: x.offer.asked?.[1] ?? null, sizeSure: x.offer.sizesUnsure ? false : null, listingId: null,
    }
  }

  const mineHides = (x: Item) => {
    const { spec, offer } = x
    if (settings.kinds.length > 0 && !settings.kinds.some((k) => kindsBelow(k).includes(spec.kind))) return true
    if (settings.shops.length > 0 && !settings.shops.includes(offer.shop)) return true
    const words = `${nameOfProduct(spec)} ${spec.title}`.toLowerCase().split(/[\s,]+/)
    if (settings.hiddenWords.some((w) => words.includes(w.toLowerCase()))) return true
    if (spec.forWhom && spec.forWhom !== 'unisex' && !settings.audiences.includes(spec.forWhom)) return true
    const type = inherited(spec.kind, 'sized')
    const own = settings.sizes.find((s) => s.audience === spec.forWhom && s.type === type)
    return Boolean(own && own.names.length > 0 && !offer.sizes?.some((s) => own.names.includes(s)))
  }
  const textOf = (x: Item) => `${nameOfProduct(x.spec)} ${x.spec.title} ${(seedOf(x.spec.kind)?.words ?? []).join(' ')} ${nameOf(x.offer.shop)}`.toLowerCase()
  const partOf = (code: string) => items.filter((x) => inherited(x.spec.kind, 'newYear') === code && (code !== 'table' || inherited(x.spec.kind, 'keeps')))

  function count<T extends string>(values: [T, string][]) {
    const byValue = new Map<T, { value: T; name: string; count: number }>()
    for (const [value, name] of values) byValue.set(value, { value, name, count: (byValue.get(value)?.count ?? 0) + 1 })
    return [...byValue.values()].toSorted((a, b) => b.count - a.count || a.name.localeCompare(b.name))
  }

  function prices(query: URLSearchParams): ShopPricesDto {
    const get = (key: string) => query.get(key) ?? ''
    const seed = seedOf(get('kind'))
    const codes = seed && new Set(kindsBelow(seed.code))
    const collection = get('part') !== '' || (!seed && !get('q'))
    const mine = get('mine') === '' ? collection : get('mine') === 'true'
    let found = (get('part') ? partOf(get('part')) : items).filter((x) => !codes || (codes.has(x.spec.kind) && !x.spec.used))
    if (collection || get('offers') === 'true') found = found.filter(isCurrent)
    if (get('q')) found = found.filter((x) => get('q').toLowerCase().split(/\s+/).every((w) => textOf(x).includes(w)))
    const all = found
    const size = get('size')
    if (get('shop')) found = found.filter((x) => get('shop').split('|').includes(x.offer.shop))
    if (get('brand')) found = found.filter((x) => get('brand').split('|').includes(x.spec.brand ?? ''))
    if (get('for')) found = found.filter((x) => x.spec.forWhom === get('for') || x.spec.forWhom === 'unisex')
    if (get('priceFor')) found = found.filter((x) => (x.offer.priceFor ?? 'piece') === get('priceFor'))
    if (get('min')) found = found.filter((x) => x.offer.price >= Number(get('min')))
    if (get('max')) found = found.filter((x) => x.offer.price <= Number(get('max')))
    if (get('offers') === 'true') found = found.filter((x) => x.offer.old !== undefined || x.until !== null)
    const offersHere = found.filter((x) => x.offer.old !== undefined || x.until !== null)
    if (get('validOn')) found = found.filter((x) => x.until !== null && x.until >= get('validOn'))
    let withoutKnownSizes = 0
    const fits = found
    if (size) {
      const sized = found.filter((x) => inherited(x.spec.kind, 'sized'))
      withoutKnownSizes = sized.filter((x) => !x.offer.sizes).length
      found = found.filter((x) =>
        inherited(x.spec.kind, 'sized')
          ? x.offer.sizes?.some((s) => (size === 'my' ? settings.sizes.filter((o) => o.audience === x.spec.forWhom && o.type === inherited(x.spec.kind, 'sized')).every((o) => o.names.includes(s)) : s === size))
          : x.spec.size && sizeText(...x.spec.size) === size)
    }
    const hidden = size === 'my' ? fits.filter((x) => !found.includes(x) && x.offer.sizes) : found.filter(mineHides)
    if (mine) found = found.filter((x) => !mineHides(x))

    // One line for each product, and one for all colours of a model.
    const order = get('order') || (seed?.unit ? 'unit' : 'best')
    const groups = new Map<string, Item[]>()
    for (const x of found) groups.set(x.spec.model ?? String(x.productId), [...(groups.get(x.spec.model ?? String(x.productId)) ?? []), x])
    const byUnit = order === 'unit' && Boolean(seed?.unit)
    // A cheaper shop does not help without the size.
    const inSize = (line: ShopLineDto): ShopLineDto => {
      const without = (f: ShopFact) => Boolean(size) && size !== 'my' && items.some((i) => i.productId === line.productId && i.offer.shop === f.shop && i.offer.sizes && !i.offer.sizes.includes(size))
      return { ...line, price: { ...line.price, facts: line.price.facts.map((f) => (f.code === 'cheaperAt' && without(f) ? { ...f, code: 'cheaperNotInSize' } : f)) } }
    }
    const lines = [...groups.values()].map((same) => {
      const asks = (x: Item) => Number(judge(x).verdict === 'checkFirst')
      const best = same.toSorted((a, b) => Number(isCurrent(b)) - Number(isCurrent(a)) || asks(a) - asks(b) || a.offer.price - b.offer.price)[0]
      return lineDto(best, new Set(same.map((x) => x.productId)).size, byUnit)
    })
    const value = (x: ShopLineDto): number | string =>
      order === 'unit' ? (x.price.checkSize ? 1e9 : (x.price.unitPrice ?? 1e8)) : order === 'price' ? x.price.price : order === 'ends' ? (x.price.offerUntil ?? '9') : order === 'difference' ? -(x.differencePct ?? -1) : order === 'discount' ? -(x.price.facts.find((f) => f.code === 'shopSays')?.percent ?? -1) : rankOf(x)
    lines.sort((a, b) => SECTIONS.indexOf(a.section) - SECTIONS.indexOf(b.section) || (value(a) < value(b) ? -1 : value(a) > value(b) ? 1 : a.productId - b.productId))
    const page = Number(get('page') || 1)
    const validDay = `${dayIn(0).slice(0, 4)}-12-31`
    const current = found.filter(isCurrent)
    const empty = !items.some((x) => !codes || codes.has(x.spec.kind))
    return {
      kind: seed ? kindDto(seed) : null, total: lines.length, priceCount: current.length, shopCount: new Set(current.map((x) => x.offer.shop)).size, lastSeenOn: current.length > 0 ? dayIn(-Math.min(...current.map((x) => x.offer.seen ?? 0))) : null,
      lines: lines.slice((page - 1) * 50, page * 50).map(inSize), page, pageSize: 50, noSizeCount: lines.filter((x) => x.section === 'noSize').length, oldCount: lines.filter((x) => x.section === 'old' || x.section === 'soldOut').length,
      withoutKnownSizes, hiddenByMine: mine || size === 'my' ? hidden.length : 0,
      valid: offersHere.some((x) => x.until !== null) ? { day: validDay, until: offersHere.filter((x) => x.until !== null && x.until >= validDay).length, endsBefore: offersHere.filter((x) => x.until !== null && x.until < validDay).length, noDay: offersHere.filter((x) => x.until === null).length } : null,
      shops: count(all.map((x) => [x.offer.shop, nameOf(x.offer.shop)])), brands: count(all.flatMap((x) => (x.spec.brand ? [[x.spec.brand, x.spec.brand] as [string, string]] : []))),
      sizes: count(all.flatMap((x) => (x.offer.sizes ?? (x.spec.size ? [sizeText(...x.spec.size)] : [])).map((s) => [s, s] as [string, string]))),
      planned: empty && seed && !seed.noReader && reading.on ? { shop: 'Kalaki Market', on: dayIn(3) } : null, cut: scenario === 'full' && seed?.code === 'shoes' ? [{ shop: 'Fexi', pagesRead: 20, total: 39 }] : [],
    }
  }

  // ---- one product ----

  /** The periods with the holes and sparse looks of the offer: a site is read every 3 days or so. */
  function periods(x: Item): ShopPeriodDto[] {
    const all = readPeriods(x)
    const { hole, sparse } = x.offer
    if (sparse && all.length > 1) all[0] = { ...all[0], gapDays: sparse, lookDays: 2 }
    if (!hole) return all
    const [from, to] = [dayIn(-hole[0]), dayIn(-hole[1])]
    return all.flatMap((p) => [
      ...(p.firstDay < from ? [{ ...p, lastDay: p.lastDay < from ? p.lastDay : dayIn(-hole[0] - 1) }] : []),
      ...(p.lastDay > to ? [{ ...p, firstDay: p.firstDay > to ? p.firstDay : dayIn(-hole[1] + 1) }] : []),
    ])
  }

  function readPeriods(x: Item): ShopPeriodDto[] {
    const { price, old, fell, seen = 0, usual } = x.offer
    const priceFor = x.offer.priceFor ?? 'piece'
    const period = (value: number, first: number, last: number, reduced = false): ShopPeriodDto => ({ price: value, priceFor, firstDay: dayIn(-first), lastDay: dayIn(-last), reduced, shopSaysOld: reduced && old !== undefined && old <= 5 * value ? old : null, lookDays: Math.max(1, Math.round((first - last) / 2)), priceFrom: x.offer.from ?? false, condition: conditionOf(x.spec), gapDays: Math.min(3, first - last) })
    if (x.typed) return x.offer.path?.map(([since, value]) => period(value, since, since)) ?? [{ ...period(price, 0, 0), firstDay: x.typed, lastDay: x.typed }]
    if (early) return [period(price, 0, 0, old !== undefined)]
    if (x.offer.path) return x.offer.path.filter(([since], i, all) => since <= days || all[i + 1]?.[0] < days).map(([since, value], i, all) => period(value, Math.min(days, since), i + 1 < all.length ? all[i + 1][0] + 1 : seen, i + 1 === all.length && old !== undefined))
    if (fell) return [period(fell[0], days, fell[1]), period(price, fell[1] - 1, seen, old !== undefined)]
    if (usual && usual !== price) return [period(usual, days, 27), period(usual, 21, 8), period(price, 7, seen, old !== undefined)]
    return [period(price, days, seen, old !== undefined)]
  }

  /** No shop has a price now: since when the first sold-out one is so (docs/PLAN_0.10.md, section 5.3). */
  function soldOut(sorted: Item[]): Pick<ShopProductDto, 'soldOutSince' | 'soldOutWhenFirstSeen'> {
    const first = sorted.find((x) => stateOf(x) === 'soldOut')
    if (sorted.some(isCurrent) || !first) return { soldOutSince: null, soldOutWhenFirstSeen: false }
    return first.offer.neverInStock ? { soldOutSince: dayIn(-days), soldOutWhenFirstSeen: true } : { soldOutSince: dayIn(-(first.offer.soldOutFor ?? days)), soldOutWhenFirstSeen: false }
  }

  function product(id: number): ShopProductDto | null {
    const own = items.filter((x) => x.productId === id)
    if (own.length === 0) return null
    const { spec } = own[0]
    const sorted = own.toSorted((a, b) => Number(isCurrent(b)) - Number(isCurrent(a)) || Number(Boolean(a.typed)) - Number(Boolean(b.typed)) || a.offer.price - b.offer.price)
    const all = sorted.map(priceDto)
    const cheapest = all.find((x) => x.current && x.verdict !== 'checkFirst' && x.place !== 'typed') ?? all.find((x) => x.current) ?? null
    const read = sorted.filter((x) => isCurrent(x) && !x.typed)
    const question = all.some((x) => x.verdict === 'checkFirst')
    const usable = read.filter((x) => x.offer.shop !== PRIVATE)
    const usual = early || !cheapest ? undefined : own.find((x) => x.id === cheapest.itemId)!.offer.usual
    const keeps = inherited(spec.kind, 'keeps')
    const variant = (x: Item): ShopVariantDto => ({ productId: x.productId, name: nameOfProduct(x.spec), colour: x.spec.colour ?? null, price: isCurrent(x) ? x.offer.price : null, unitPrice: isCurrent(x) ? unitPrice(x) : null, unit: unitOf(x.spec, x.offer) })
    const resell = !question && usable.length > 1 && usable[1].offer.price > usable[0].offer.price
    const next = usable[1]
    const variants = (fits: (other: Spec) => boolean) => [...new Map(items.filter((x) => x.productId !== id && fits(x.spec)).toReversed().map((x) => [x.productId, x])).values()].map(variant)
    return {
      id, name: nameOfProduct(spec), title: spec.title, ownWords: isOwnWords(id), kind: spec.kind, kindName: kindName(spec.kind), brand: spec.brand ?? null, modelCode: spec.code ?? null, colour: spec.colour ?? null, detail: spec.detail ?? null, barcode: spec.kind === 'cola' ? '4860000000017' : null,
      sizeAmount: spec.size?.[0] ?? null, sizeUnit: spec.size?.[1] ?? null, forWhom: spec.forWhom ?? null, cheapest, shopCount: read.length, prices: all, history: sorted.map((x) => ({ itemId: x.id, shopCode: x.offer.shop, shopName: nameOf(x.offer.shop), place: placeOf(x), periods: periods(x) })),
      usual: usual ? { price: usual, days: 24 } : null,
      resell: resell ? { next: next.offer.price, nextShop: nameOf(next.offer.shop), differenceGel: round(next.offer.price - usable[0].offer.price), differencePct: round(((next.offer.price - usable[0].offer.price) / usable[0].offer.price) * 100) } : null,
      resellState: resell ? 'ok' : question ? 'question' : read.length > 1 && usable.length < 2 ? 'privateUse' : 'oneShop',
      store: keeps && usual && cheapest && usual > cheapest.price ? { saved: round(usual - cheapest.price), until: cheapest.offerUntil } : null, storeState: !keeps ? 'doesNotKeep' : !cheapest ? 'noPrice' : !usual ? 'noUsualPrice' : usual > cheapest.price ? 'ok' : 'notCheaper',
      colours: variants((o) => spec.model !== undefined && o.model === spec.model), otherSizes: variants((o) => spec.size !== undefined && o.kind === spec.kind && o.brand === spec.brand && o.detail === spec.detail),
      targetId: targets.find((x) => x.productId === id)?.id ?? null, privateUse: sorted.some((x) => x.offer.shop === PRIVATE),
      used: spec.used || !spec.code ? [] : items.filter((x) => x.spec.code === spec.code && x.spec.used && isCurrent(x)).toSorted((a, b) => a.offer.price - b.offer.price).map((x) => ({ productId: x.productId, title: x.spec.title, price: x.offer.price, shop: nameOf(x.offer.shop), seenOn: dayIn(0) })),
      averages: spec.kind === 'milk' ? [{ name: 'Manufactured milk', price: 5, unit: 'l', month: dayIn(-30).slice(0, 7) }] : [],
      condition: conditionOf(spec), facts: factsOf(spec), kindChosen: chosenKinds.has(id), perhapsSame: perhapsSameOf(id), joinedByTitles: own.some((x) => x.offer.title !== undefined),
      ...soldOut(sorted),
    }
  }

  // ---- my list ----

  const fitting = (x: ShopTargetInputDto) =>
    items.filter((i) =>
      isCurrent(i) && !i.typed && !i.spec.checkSize && (x.productId !== null ? i.productId === x.productId : kindsBelow(x.kindCode!).includes(i.spec.kind)) && (!x.brand || i.spec.brand === x.brand) && (!x.shopCode || i.offer.shop === x.shopCode)
      && (!x.forWhom || i.spec.forWhom === x.forWhom || (x.forWhom !== 'children' && i.spec.forWhom === 'unisex')) && (!x.sizeName || i.offer.sizes?.includes(x.sizeName)) && (x.sizeAmount === null || (i.spec.size?.[0] === x.sizeAmount && i.spec.size[1] === x.sizeUnit)))
  const worth = (x: ShopTargetInputDto, i: Item) => (x.perUnit ? (unitPrice(i) ?? Infinity) : i.offer.price)
  function preview(x: ShopTargetInputDto) {
    const fits = fitting(x).toSorted((a, b) => worth(x, a) - worth(x, b))
    const good = fits.filter((i) => judge(i).verdict === 'goodPrice')
    const now = (x.goodPrice ? good[0] : undefined) ?? fits[0]
    const all = fits.map((i) => worth(x, i)).filter(Number.isFinite)
    return { lowest: all[0] ?? null, middle: all[Math.floor((all.length - 1) / 2)] ?? null, highest: all.at(-1) ?? null, priceCount: fits.length, now: now ? lineDto(now, 1, false) : null, reached: x.goodPrice ? good.length > 0 : now !== undefined && x.amount !== null && worth(x, now) <= x.amount, brands: count(fits.flatMap((i) => (i.spec.brand ? [[i.spec.brand, i.spec.brand] as [string, string]] : []))).map((b) => b.name) }
  }
  const targetInput = (part: Partial<ShopTargetInputDto>): ShopTargetInputDto => ({ productId: null, kindCode: null, brand: null, sizeAmount: null, sizeUnit: null, sizeName: null, forWhom: null, shopCode: null, goodPrice: false, amount: null, perUnit: false, active: true, ...part })
  const tv = GOODS.findIndex((x) => x.kind === 'tvs') + 1
  const idOf = (code: string, kind?: string) => GOODS.findIndex((x) => x.code === code && (!kind || x.kind === kind)) + 1
  /** How long it is followed, and how it stays current when that is not the usual way. */
  interface Followed { days: number; state?: TrackState }
  const followed: [Partial<ShopTargetInputDto>, Followed][] =
    scenario === 'full'
      ? [
          [{ kindCode: 'cola', sizeAmount: 2, sizeUnit: 'l', amount: 3 }, { days: 2 }],
          [{ productId: tv, amount: 1299 }, { days: 152 }],
          [{ kindCode: 'milk', amount: 2.5, perUnit: true }, { days: 4 }],
          [{ kindCode: 'boots', sizeName: '46', goodPrice: true }, { days: 5 }],
          [{ kindCode: 'instant-coffee', goodPrice: true, active: false }, { days: 6 }],
          [{ productId: idOf('QX12-128', 'phones'), anyFall: true }, { days: 148 }],
          [{ productId: idOf('QA14-256') }, { days: 120, state: 'waiting' }],
          [{ productId: idOf('MG-275'), anyFall: true, remindMonth: 2 }, { days: 96, state: 'onlyInLists' }],
          [{ productId: 900, lookAgainDays: 7 }, { days: 34, state: 'youMustLook' }],
          [{ productId: GOODS.findIndex((x) => x.kind === 'milk' && x.offers[0].until === -1) + 1, anyFall: true }, { days: 21, state: 'notInOffers' }],
          [{ productId: idOf('QT-11'), anyFall: true }, { days: 88, state: 'pageGone' }],
          [{ productId: idOf('SV-9') }, { days: 60, state: 'siteStopped' }],
          [{ productId: GOODS.findIndex((x) => x.kind === 'instant-coffee') + 1, anyFall: true }, { days: 0 }],
        ]
      : early ? [[{ kindCode: 'jackets', sizeName: 'M', amount: 120 }, { days: 2 }], [{ productId: tv, anyFall: true }, { days: 0 }]] : []
  let targets: (ShopTargetInputDto & Followed & { id: number; createdAt: string })[] = followed.map(([input, more], i) => ({ ...targetInput(input), ...more, id: i + 1, createdAt: ago(more.days * DAY) }))

  /** The cheapest price of each day since then, with a point where it changes and one for today. */
  function pointsOf(productId: number, since: number, shop: string | null): ShopPointDto[] {
    const own = items.filter((x) => x.productId === productId && (!shop || x.offer.shop === shop)).map((x) => ({ last: dayIn(x.typed ? 0 : -(x.offer.seen ?? x.offer.gone ?? 0)), periods: periods(x) }))
    const points: ShopPointDto[] = []
    let before: ShopPointDto | null = null
    for (let i = since; i >= 0; i--) {
      const day = dayIn(-i)
      const seen = own.filter((x) => day <= x.last).flatMap((x) => x.periods.filter((p) => p.firstDay <= day).at(-1)?.price ?? [])
      if (seen.length === 0) continue
      const price = Math.min(...seen)
      // As TrackHistory: after days nobody looked, the last day before them and the next one, marked (docs/PLAN_0.12.md, section 4.2).
      if (before && before.day !== dayIn(-i - 1)) {
        if (points.at(-1)!.day !== before.day) points.push(before)
        points.push({ day, price, afterGap: true })
      } else if (points.at(-1)?.price !== price || i === 0) points.push({ day, price, afterGap: false })
      before = { day, price, afterGap: false }
    }
    return points
  }
  function targetDto(x: (typeof targets)[number]): ShopTargetDto {
    const { now, reached, lowest } = preview(x)
    const own = items.find((i) => i.productId === x.productId)
    const points = x.productId === null ? [] : pointsOf(x.productId, x.days, x.shopCode)
    const by = (better: (a: number, b: number) => boolean) => points.reduce<ShopPointDto | null>((best, p) => (best && !better(p.price, best.price) ? best : p), null)
    const [low, high] = [by((a, b) => a < b), by((a, b) => a > b)]
    const { productId, kindCode, brand, sizeAmount, sizeUnit, sizeName, forWhom, shopCode, goodPrice, amount, perUnit, active, id, createdAt } = x
    const state = productId === null ? null : (x.state ?? 'readToday')
    return {
      id, productId, kindCode, name: own ? nameOfProduct(own.spec) : kindName(kindCode ?? ''), title: own?.spec.title ?? null, ownWords: productId !== null && isOwnWords(productId), brand, sizeAmount, sizeUnit, sizeName, forWhom, shopCode, shopName: shopCode && nameOf(shopCode), goodPrice, amount, perUnit,
      unit: kindCode ? (seedOf(kindCode)?.unit ?? null) : null, active, createdAt, now: now ?? (own?.typed ? lineDto(own, 1, false) : null), reached, lastSeenOn: now?.price.seenOn ?? (own ? (own.typed ?? dayIn(-(own.offer.seen ?? own.offer.gone ?? 1))) : null),
      anyFall: x.anyFall ?? false, lookAgainDays: x.lookAgainDays ?? null, remindMonth: x.remindMonth ?? null, startPrice: points[0]?.price ?? lowest, lowest: low?.price ?? null, lowestOn: low?.day ?? null, highest: high?.price ?? null, highestOn: high?.day ?? null,
      daysSeen: points.length === 0 ? 0 : own?.typed ? (own.offer.path?.length ?? 1) : Math.max(1, Math.round((x.days + 1) * 0.8)), points, state, nextOn: state === 'readToday' ? dayIn(1) : state === 'waiting' || state === 'onlyInLists' ? dayIn(4) : state === 'youMustLook' ? dayIn(-5) : null,
    }
  }

  // ---- pages ----

  const month = Number(dayIn(0).slice(5, 7))
  const inSeason = true // The mock always plays December, so the page can be seen in summer too.
  const newYear = (mine = true): ShopNewYearDto => ({
    shown: inSeason, validOn: `${month === 1 ? Number(dayIn(0).slice(0, 4)) - 1 : dayIn(0).slice(0, 4)}-12-31`, firstPart: 'tree',
    parts: ['tree', 'table', 'presents', 'warm'].map((code) => {
      const own = partOf(code).filter((x) => isCurrent(x) && !(mine && mineHides(x)))
      return { code, priceCount: own.length, kinds: seeds.filter((k) => own.some((x) => x.spec.kind === k.code)).map((k) => kindDto(k, own)) }
    }),
  })
  /** Comes from mockResell.ts, which is made later. */
  let later: { ideas: (query: URLSearchParams) => ResellIdeasDto; toSell: () => FlipDto[] }
  function home(): ShopHomeDto {
    const all = prices(new URLSearchParams('order=best&mine=true')).lines
    const ends = prices(new URLSearchParams('order=ends&mine=true&offers=true')).lines.filter((x) => x.price.offerUntil !== null && x.price.offerUntil <= dayIn(3))
    const season = newYear()
    const blocks = settings.blocks.filter((x) => x.shown).flatMap(({ code, value, rows }): ShopHomeDto['blocks'] => {
      const block = (total: number, part: Partial<ShopHomeDto['blocks'][number]> = {}) => [{ code, value, rows, total, lines: [], targets: [], newYear: null, ideas: [], flips: [], ...part }]
      switch (code) {
        case 'myList': return block(targets.length, { targets: targets.slice(0, rows).map(targetDto) })
        case 'newYear': return block(season.parts.reduce((sum, x) => sum + x.priceCount, 0), { newYear: season })
        case 'ideas': {
          const best = later.ideas(new URLSearchParams())
          return block(best.total, { ideas: best.ideas.slice(0, rows) })
        }
        case 'worthALook': return block(all.length, { lines: all.slice(0, rows) })
        case 'endsSoon': return block(ends.length, { lines: ends.slice(0, rows) })
        case 'toSell': return block(later.toSell().length, { flips: later.toSell().slice(0, rows) })
        case 'cheaper': {
          const cheaper = targets.map(targetDto).filter((x) => x.now && x.startPrice !== null && x.productId !== null && x.now.price.price < x.startPrice)
          return block(cheaper.length, { targets: cheaper.slice(0, rows) })
        }
        case 'kind': {
          const lines = prices(new URLSearchParams({ kind: value!, order: 'best' })).lines.filter((x) => x.price.current)
          return block(lines.length, { lines: lines.slice(0, rows) })
        }
        default: return block(0)
      }
    }).filter((x) => !['newYear', 'worthALook', 'endsSoon'].includes(x.code) || x.total > 0)
    const filtered = [settings.kinds, settings.shops, settings.hiddenWords, settings.sizes].some((x) => x.length > 0) || settings.audiences.length < 3
    return { blocks, reading, filtered, hintClosed: settings.hintClosed }
  }
  // ---- search and suggestions ----

  const wordsOf = (text: string) => text.toLowerCase().split(/[\s,]+/).filter(Boolean)
  const wordsOfKind = (k: KindSeed) => wordsOf(`${kindName(k.code)} ${(k.words ?? []).join(' ')}`)
  const brandsHere = () => [...new Set(items.flatMap((x) => x.spec.brand ?? []))]
  const currentOf = (code: string) => items.filter((x) => kindsBelow(code).includes(x.spec.kind) && isCurrent(x))
  /** One letter changed, missing or extra, or two swapped. */
  const isNear = (a: string, b: string) => {
    if (Math.abs(a.length - b.length) > 1 || a === b) return false
    let i = 0
    while (i < a.length && a[i] === b[i]) i++
    const [x, y] = [a.slice(i), b.slice(i)]
    return x.slice(1) === y || x === y.slice(1) || x.slice(1) === y.slice(1) || (x[0] === y[1] && x[1] === y[0] && x.slice(2) === y.slice(2))
  }
  const isLink = (q: string) => /^https?:\/\//i.test(q.trim())
  const linked = (q: string) => items.find((x) => priceDto(x).url === q.trim().split('?')[0] && placeOf(x) !== 'chainOffer' && placeOf(x) !== 'seenOnPricechek')?.productId ?? null

  function understand(q: string): ShopSuggestDto['understood'] {
    let rest = ` ${q.toLowerCase().trim()} `
    const brand = brandsHere().find((b) => rest.includes(` ${b.toLowerCase()} `)) ?? null
    if (brand) rest = rest.replace(brand.toLowerCase(), '')
    const measured = /(\d+(?:[.,]\d+)?) ?(l|ml|kg|g)\b/.exec(rest)
    const sized = measured ? null : /\b(\d{2,3}|x{0,3}[sl]|m)\b/.exec(rest)
    if (measured || sized) rest = rest.replace((measured ?? sized)![0], '')
    const name = rest.trim()
    const kind = seeds.find((k) => name !== '' && (kindName(k.code).toLowerCase() === name || k.words?.includes(name)))
    if (!kind) return null
    const size = measured ? `${measured[1].replace(',', '.')} ${measured[2]}` : sized ? sized[1].toUpperCase() : null
    const own = currentOf(kind.code).filter((x) => (!brand || x.spec.brand === brand) && (!size || x.offer.sizes?.includes(size) || (x.spec.size && sizeText(...x.spec.size) === size)))
    return own.length === 0 ? null : { kindCode: kind.code, kindName: kindName(kind.code), brand, size, priceCount: own.length, path: kindPath(kind.code, { brand, size }) }
  }

  function kindHits(words: string[]) {
    const brand = brandsHere().find((b) => words.join(' ').includes(b.toLowerCase())) ?? null
    const rest = words.filter((w) => !brand?.toLowerCase().split(' ').includes(w))
    return seeds
      .filter((k) => rest.length > 0 && rest.every((w) => wordsOfKind(k).some((x) => x === w || (w.length > 2 && x.startsWith(w)))))
      .map((k) => {
        const own = currentOf(k.code)
        const branded = own.filter((x) => x.spec.brand === brand)
        return { code: k.code, name: kindName(k.code), priceCount: branded.length || own.length, brand: branded.length > 0 ? brand : null, noReader: k.noReader ?? false }
      })
      .toSorted((a, b) => Number(rest.join(' ') === b.name.toLowerCase()) - Number(rest.join(' ') === a.name.toLowerCase()) || Number(b.priceCount > 0) - Number(a.priceCount > 0))
  }

  function suggested(x: Item): ShopSuggestedDto {
    const best = sameProduct(x).filter(isCurrent).toSorted((a, b) => a.offer.price - b.offer.price)[0]
    const { spec } = x
    return {
      productId: x.productId, name: nameOfProduct(spec), title: spec.title, kindCode: spec.kind, kindName: kindName(spec.kind), brand: spec.brand ?? null, sizeAmount: spec.size?.[0] ?? null, sizeUnit: spec.size?.[1] ?? null,
      price: best?.offer.price ?? null, priceFor: best ? (best.offer.priceFor ?? 'piece') : null, shopName: best ? nameOf(best.offer.shop) : null,
    }
  }

  function suggest(question: string, what: string, kind: string): ShopSuggestDto {
    const empty: ShopSuggestDto = { didYouMean: null, kinds: [], brands: [], products: [], shops: [], sizes: [], isLink: false, link: null, understood: null }
    const q = question.trim()
    if (isLink(q)) {
      const id = linked(q)
      return { ...empty, isLink: true, link: id, products: items.filter((x) => x.productId === id).slice(0, 1).map(suggested) }
    }
    const inKind = kind ? currentOf(kind) : items.filter(isCurrent)
    if (what === 'size') return { ...empty, sizes: count(inKind.flatMap((x) => (x.offer.sizes ?? []).map((s) => [s, s] as [string, string]))) }
    if (what === 'brand' || what === 'shop') {
      const all = what === 'brand' ? count(inKind.flatMap((x) => (x.spec.brand ? [[x.spec.brand, x.spec.brand] as [string, string]] : []))) : shops().map((x) => ({ value: x.code, name: x.name, count: x.priceCount })).toSorted((a, b) => b.count - a.count)
      const fits = all.filter((x) => hasWords(x.name, q)).slice(0, 12)
      return { ...empty, [what === 'brand' ? 'brands' : 'shops']: fits }
    }
    if (!q) {
      const top = seeds.filter((k) => !seeds.some((x) => x.parent === k.code)).map((k) => ({ code: k.code, name: kindName(k.code), priceCount: currentOf(k.code).length, brand: null, noReader: k.noReader ?? false })).filter((k) => k.priceCount > 0)
      return { ...empty, kinds: top.toSorted((a, b) => b.priceCount - a.priceCount).slice(0, what === 'search' ? 4 : 12) }
    }
    const answer = (words: string[]): ShopSuggestDto => {
      const products = [...new Map(items.filter((x) => words.every((w) => textOf(x).includes(w))).map((x) => [x.productId, x])).values()]
      return {
        ...empty, kinds: what === 'name' || what === 'brand' ? [] : kindHits(words).slice(0, 4), products: what === 'kind' ? [] : products.slice(0, 6).map(suggested),
        brands: what === 'search' ? count(items.filter(isCurrent).flatMap((x) => (x.spec.brand && hasWords(x.spec.brand, words.join(' ')) ? [[x.spec.brand, x.spec.brand] as [string, string]] : []))).slice(0, 3) : [],
        understood: what === 'search' ? understand(words.join(' ')) : null,
      }
    }
    const first = answer(wordsOf(q))
    if (first.kinds.length + first.products.length + first.brands.length > 0) return first
    const known = [...new Set([...seeds.flatMap(wordsOfKind), ...brandsHere().flatMap(wordsOf)])]
    const better = wordsOf(q).map((w) => (w.length < 4 || known.includes(w) ? w : (known.find((x) => isNear(w, x)) ?? w)))
    return better.join(' ') === wordsOf(q).join(' ') ? first : { ...answer(better), didYouMean: better.join(' ') }
  }

  /** Enter opens only what was typed exactly: a kind with prices, alone or with a brand or size, or a product. */
  function search(q: string): ShopSearchDto {
    const words = wordsOf(q)
    if (isLink(q)) {
      const id = linked(q)
      const products = items.filter((x) => x.productId === id).slice(0, 1).map((x) => lineDto(x, 1, false))
      return { kinds: [], products, firstAnswer: id === null ? null : `/shops/products/${id}` }
    }
    const products = words.length > 0 ? prices(new URLSearchParams({ q: words.join(' '), order: 'best' })).lines.slice(0, 10) : []
    const exact = items.find((x) => [nameOfProduct(x.spec), x.spec.title].some((n) => n.toLowerCase() === q.trim().toLowerCase()))
    return { kinds: kindHits(words).slice(0, 5), products, firstAnswer: understand(q)?.path ?? (exact ? `/shops/products/${exact.productId}` : null) }
  }
  const dto = (): ShopsDto => ({ kinds: seeds.map((k) => kindDto(k)), shops: shops(), reading, newYear: inSeason })

  function typed(input: ShopTypedInputDto): MockResponse {
    const code = input.shopCode ?? `typed-${nextId}`
    if (!input.shopCode) extraShops.push({ code, name: input.shopName!, url: null, privateUse: false, sourceCode: null, priceCount: 1, seenOn: input.day })
    const offer: Offer = { shop: code, price: input.price, priceFor: input.priceFor }
    const known = items.find((x) => x.productId === input.productId)
    const spec: Spec = known?.spec ?? { kind: input.kindCode!, title: input.name!, brand: input.brand ?? undefined, size: input.sizeAmount && input.sizeUnit ? [input.sizeAmount, input.sizeUnit] : undefined, offers: [offer] }
    const item: Item = { spec, offer, id: nextId++, productId: input.productId ?? nextId++, until: input.offerUntil, typed: input.day }
    const perhapsSame = known ? [] : search(spec.title).products.filter((x) => x.price.current && (!spec.size || x.sizeAmount === null || (x.sizeAmount === spec.size[0] && x.sizeUnit === spec.size[1]))).slice(0, 5)
    items.push(item)
    return { status: 200, body: { product: product(item.productId), typedItemId: item.id, perhapsSame } }
  }

  /** "I looked again": a new price of today, or the same one. */
  function look(id: number, input: ShopLookInputDto): MockResponse {
    const target = targets.find((x) => x.id === id)
    const item = items.find((x) => x.productId === target?.productId && x.typed)
    if (!target || !item) return { status: 404, body: { title: 'Not found', status: 404 } }
    const price = input.same ? item.offer.price : input.price!
    item.offer = { ...item.offer, price, seen: 0, path: [...(item.offer.path ?? [[12, item.offer.price]]), [0, price]] }
    item.typed = dayIn(0)
    target.state = undefined
    return { status: 200, body: targetDto(target) }
  }

  // ---- what the rest of the mock needs ----

  const sources = (): SourceDto[] => [...read(), ...census()]
  const read = (): SourceDto[] =>
    Object.entries(SITES).map(([code, [name, limit, part]], i): SourceDto => {
      const stopped = scenario === 'full' && code === 'fexi'
      const own = items.filter((x) => x.offer.shop === code || (code === 'ekalata' && placeOf(x) === 'chainOffer') || (code === 'pricechek' && placeOf(x) === 'seenOnPricechek')).length
      return withHealth({
        code, name, baseUrl: `https://${name}`, connectorLevel: 1, categories: [], enabled: true, minSecondsBetweenRequests: 5, blockedAt: stopped ? ago(DAY) : null, blockedReason: stopped ? 'HTTP 403' : null,
        blockedKind: stopped ? 'refused' : null, retryAfter: null, dailyPageLimit: limit, pagesToday: hasPrices ? Math.min(limit, 4 + i * 3) : 0, watchedPagesPerDay: 0, health: stopped ? 'blocked' : hasPrices ? 'ok' : 'neverRun', listingCount: 0, lastRun: null,
        lastSuccessAt: hasPrices ? ago((i + 1) * 3_600_000) : null, savedAt: null, errorsLast24h: 0, group: 'shop', readEveryDays: 1, shopItemCount: own * 60, notRecognisedCount: 0, roundDays: null, roundDoneOn: hasPrices && !early ? dayIn(-i) : null, cutLists: 0,
        market: 'GE', abroad: null, reader: null, own: false, sells: [], siteGoods: null, goods: own * 60, nextOn: hasPrices ? dayIn(1) : null, needsYou: null, termsUrl: null, firstForMe: false, shopGroup: GROUP_OF[code] ?? null, offBecause: null, troubleSince: null, moved: [], lastSeenOn: own > 0 ? dayIn(0) : null, ...(hasPrices ? part : {}),
      })
    })
  /** The many shops of shop-sites.json, made up: most wait for their first reading, some for their rules. */
  const census = (): SourceDto[] =>
    Array.from({ length: 290 }, (_, i): SourceDto => {
      const group = SHOP_GROUPS[i % SHOP_GROUPS.length]
      const name = `${CENSUS_WORDS[i % CENSUS_WORDS.length]}-${group}-${Math.floor(i / SHOP_GROUPS.length) + 1}.example`
      const rules = i % 9 === 4
      const isRead = hasPrices && !early && i % 5 === 0
      const off = i % 23 === 7
      // Its robots.txt is a page of the shop: it waits for the owner (docs/PLAN_0.10.md, section 4.2).
      const noRobots = hasPrices && !rules && !off && i % 37 === 11
      const siteGoods = 200 + ((i * 337) % 9000)
      return withHealth({
        code: `site-${i}`, name, baseUrl: `https://${name}`, connectorLevel: 1, categories: [], enabled: !rules && !off, minSecondsBetweenRequests: 5, blockedAt: null, blockedReason: null, blockedKind: null, retryAfter: null,
        dailyPageLimit: 20, pagesToday: isRead ? 6 : 0, watchedPagesPerDay: 0, health: isRead ? 'ok' : 'neverRun', listingCount: 0, lastRun: null, lastSuccessAt: isRead ? ago((i % 20) * 3_600_000) : null, savedAt: null, errorsLast24h: 0,
        group: 'shop', readEveryDays: 1, shopItemCount: isRead ? Math.round(siteGoods * 0.8) : 0, notRecognisedCount: 0, roundDays: isRead ? 3 + (i % 9) : null, roundDoneOn: isRead ? dayIn(-(i % 4)) : null, cutLists: 0,
        market: 'GE', abroad: null, reader: 'shopify', own: false, sells: [], siteGoods, goods: isRead ? Math.round(siteGoods * 0.8) : 0, nextOn: rules || off || noRobots ? null : dayIn(1 + (i % 6)), needsYou: rules ? 'readRules' : noRobots ? 'noRobots' : null,
        termsUrl: rules || noRobots ? `https://${name}/pages/terms` : null, firstForMe: false, shopGroup: group, offBecause: off ? (i % 2 === 0 ? 'adults' : 'shopify') : null,
        troubleSince: noRobots ? dayIn(0) : null, moved: [], lastSeenOn: isRead ? dayIn(-(i % 4)) : null,
      })
    })
  const message = (id: number, hours: number, productId: number, status: AlertDto['status']): AlertDto => {
    const x = items.filter((i) => i.productId === productId).toSorted((a, b) => a.offer.price - b.offer.price)[0]
    const lari = (value: number) => `${Number.isInteger(value) ? value.toLocaleString('en-US') : value.toFixed(2)} GEL`
    const text = ['Good price', nameOfProduct(x.spec), lari(x.offer.price) + (x.until ? `, until ${new Date(x.until).toLocaleDateString('en-GB', { day: 'numeric', month: 'long' })}` : ''), `${nameOf(x.offer.shop)}, online price`, `Title on the site: ${x.spec.title}`, `https://${x.offer.shop}.example/${x.id}`].join('\n')
    return { id, createdAt: ago(hours * 3_600_000), kind: 'shopPrice', channel: 'telegram', status, statusDetail: status === 'sent' ? null : 'telegram_not_connected', code: null, listingId: null, listingName: null, sourceCode: null, reasons: [], text, sentAt: null, shopProductId: productId }
  }
  // Hold or sell: about a purchase of My plans and purchases (dev/mockResell.ts, purchases 1 and 6).
  const hold = (id: number, hours: number, flipId: number, code: 'breakEven' | 'sellBy', text: string): AlertDto => ({
    id, createdAt: ago(hours * 3_600_000), kind: 'shopPrice', channel: 'telegram', status: 'notSent', statusDetail: 'telegram_not_connected', code, listingId: null, listingName: null, sourceCode: null, reasons: [], text, sentAt: null, shopProductId: null, flipId,
  })
  // New chances: a new idea that fits the choices of the budget, as the server writes it (ChanceService.Text), without costs.
  const chance = (id: number, hours: number, productId: number): AlertDto | null => {
    const [x, next] = items.filter((i) => i.productId === productId).toSorted((a, b) => a.offer.price - b.offer.price)
    if (!x || !next || next.offer.price <= x.offer.price) return null
    const lari = (value: number) => `${Number.isInteger(value) ? value.toLocaleString('en-US') : value.toFixed(2)} GEL`
    const text = [
      nameOfProduct(x.spec),
      `New within 2,000 GEL: ${lari(x.offer.price)} at ${nameOf(x.offer.shop)}.`,
      `${nameOf(next.offer.shop)} asks ${lari(next.offer.price)} now. Left over ${lari(next.offer.price - x.offer.price)} before costs (no costs set) if it sells for ${lari(next.offer.price)}.`,
      `A buyer can buy at ${nameOf(x.offer.shop)} too.`,
      'We see prices and stock, not sales.',
    ].join('\n')
    return { id, createdAt: ago(hours * 3_600_000), kind: 'shopPrice', channel: 'telegram', status: 'notSent', statusDetail: 'telegram_not_connected', code: 'chance', listingId: null, listingName: null, sourceCode: null, reasons: [], text, sentAt: null, shopProductId: productId }
  }
  const alerts = (): AlertDto[] =>
    scenario === 'full'
      ? [
          ...[chance(16, 0.5, tv)].filter((x) => x !== null),
          hold(14, 1, 1, 'sellBy', 'Toyota Prius 2015\nThe day you gave was ' +new Date(Date.now() - 3 * 86_400_000).toLocaleDateString('en-GB', { day: 'numeric', month: 'long' }) + '. 1 left, 16,170 GEL tied up for 12 days.'),
          hold(15, 5, 6, 'breakEven', 'Qari X12 128GB\nShops now ask 899 GEL, less than your break-even 1,107.90 GEL and less than on the day you bought (999 GEL). 2 left.'),
          message(11, 2, 16, 'notSent'),
          // The money brief of this morning, as BriefService.Text writes it.
          {
            id: 17, createdAt: ago(3 * 3_600_000), kind: 'shopPrice', channel: 'telegram', status: 'notSent', statusDetail: 'telegram_not_connected', code: 'brief', listingId: null, listingName: null,
            sourceCode: null, reasons: [], sentAt: null, shopProductId: null,
            text: [
              'Money brief, today',
              'Since yesterday. We see prices and stock, not sales.',
              'New chances within 2,000 GEL (3): Samsung 55" Crystal UHD TV, 1,269 GEL at Megasmart, 228 GEL left over before costs (no costs set) if it sells for 1,600 GEL.',
              'What you hold (1): Qari X12 128GB: shops now 899 GEL, below your break-even 1,107.90 GEL and the 999 GEL of the day you bought.',
            ].join('\n'),
          },
          message(12, 7, 27, 'notSent'),
          message(13, 60, tv, 'notSent'),
        ]
      : []

  // ---- the whole market: finding, who is in it, not sorted ----

  const factOf = (x: Item, code: string, value: string) => {
    const own = x.spec.facts?.[code]
    const parts = several(value)
    if (own === undefined) return parts.includes(NOT_SAID)
    return parts.some((v) => {
      if (v === own) return true
      const [from, to] = v.split('-')
      return v.includes('-') && Number(own) >= Number(from) && (!to || Number(own) <= Number(to))
    })
  }
  const options = (values: [string, string][]): ShopOptionDto[] => count(values).map(({ value, name, count: n }) => ({ value, name, count: n }))

  function findPrices(query: URLSearchParams): FindsDto {
    const get = (key: string) => query.get(key) ?? ''
    const q = get('q').trim()
    const understood = q && !get('kind') ? understand(q) : null
    const kindCode = get('kind') || understood?.kindCode || ''
    const words = understood ? '' : q
    const conditions = conditionsOf(get('condition'))
    const asked = [...query].filter(([key, value]) => key.startsWith(FACT) && value).map(([key, value]) => [key.slice(FACT.length), value] as const)
    const base = items.filter((x) => !x.typed && (!kindCode || kindsBelow(kindCode).includes(x.spec.kind)) && (!words || hasWords(textOf(x), words)) && (!understood?.brand || x.spec.brand === understood.brand))
    const fits = (x: Item, skip = '') =>
      (skip === 'brand' || !get('brand') || several(get('brand')).includes(x.spec.brand ?? '')) && (skip === 'shop' || !get('shop') || several(get('shop')).includes(x.offer.shop))
      && (!get('max') || x.offer.price <= Number(get('max'))) && (!get('min') || x.offer.price >= Number(get('min'))) && asked.every(([code, value]) => skip === code || factOf(x, code, value))
    const current = base.filter(isCurrent)
    const old = get('old') === '1'
    const chosen = (old ? base.filter((x) => !isCurrent(x)) : current).filter((x) => conditions.includes(conditionOf(x.spec)) && fits(x))
    const cheapest = [...new Map(chosen.toSorted((a, b) => b.offer.price - a.offer.price).map((x) => [x.productId, x])).values()]
    const order = get('order')
    // As FindService.OrderOf: best first puts a price far below its kind last.
    const farBelow = (x: Item) => Number((order === '' || order === 'best') && x.offer.far !== undefined && x.offer.price < x.offer.far[0] && answers.get(x.id) !== 'right')
    const sorted = cheapest.toSorted((a, b) => farBelow(a) - farBelow(b) || (order === 'ends' ? (a.until ?? '9').localeCompare(b.until ?? '9') : a.offer.price - b.offer.price))
    const page = Math.max(1, Number(get('page')) || 1)
    const pageSize = 24
    const codes = [...new Set(base.flatMap((x) => Object.keys(x.spec.facts ?? {})))]
    return {
      kind: kindCode && seedOf(kindCode) ? kindDto(seedOf(kindCode)!) : null,
      understood: understood ? [{ filter: 'kind', value: understood.kindCode, name: understood.kindName }, ...(understood.brand ? [{ filter: 'brand', value: understood.brand, name: understood.brand }] : [])] : [],
      words,
      lines: sorted.slice((page - 1) * pageSize, page * pageSize).map((x) => lineDto(x, 1, order === 'unit')),
      total: sorted.length, page, pageSize, sellers: new Set(chosen.map((x) => x.offer.shop)).size,
      oldCount: old ? 0 : new Set(base.filter((x) => !isCurrent(x) && fits(x)).map((x) => x.productId)).size,
      notSaid: Object.fromEntries(asked.map(([code]) => [code, current.filter((x) => x.spec.facts?.[code] === undefined && fits(x, code)).length])),
      filters: kindCode ? codes.map((code) => ({ code, name: FACT_NAMES[code]?.[0] ?? code, isNumber: Boolean(FACT_NAMES[code]?.[1]), values: options(current.flatMap((x) => (x.spec.facts?.[code] ? [[x.spec.facts[code], x.spec.facts[code] + (FACT_NAMES[code]?.[1] ?? '')] as [string, string]] : []))) })) : [],
      conditions: Object.fromEntries(count(current.filter((x) => fits(x)).map((x) => [conditionOf(x.spec), ''])).map((x) => [x.value, x.count])),
      kinds: kindCode ? [] : options(current.map((x) => [x.spec.kind, kindName(x.spec.kind)])),
      brands: options(current.filter((x) => fits(x, 'brand') && x.spec.brand).map((x) => [x.spec.brand!, x.spec.brand!])),
      shops: options(current.filter((x) => fits(x, 'shop')).map((x) => [x.offer.shop, nameOf(x.offer.shop)])),
      sizes: options(current.flatMap((x) => (x.offer.sizes ?? []).map((size): [string, string] => [size, size]))),
      tooMany: false,
    }
  }

  /** Who sells such things: in the list, later, and outside. Made-up sites only. */
  function coverage(q: string, kind: string): FindCoverageDto {
    const fit = items.filter((x) => !x.typed && (!kind || kindsBelow(kind).includes(x.spec.kind)) && (!q || hasWords(textOf(x), q)))
    const ins = [...new Set(fit.map((x) => x.offer.shop))].filter((code) => SITES[code]).map((code): CoverageSiteDto => {
      const own = fit.filter((x) => x.offer.shop === code).length
      return { name: SITES[code][0], source: code, reason: null, goods: own, allGoods: own * 3, ofAll: own * 2, seenOn: dayIn(-1), nextOn: null, home: `https://${SITES[code][0]}`, link: null, georgianLink: null }
    })
    const words = encodeURIComponent(q || kindName(kind))
    const georgian = (kind && seedOf(kind)?.words?.find((w) => /[ა-ჿ]/.test(w))) ?? null
    const site = (name: string, reason: string, size = 0, searchable = true): CoverageSiteDto => ({
      name, source: null, reason, goods: size, allGoods: null, ofAll: null, seenOn: null, nextOn: reason === 'next' ? dayIn(2) : null, home: `https://${name}`,
      link: searchable ? `https://${name}/search?q=${words}` : null, georgianLink: searchable && georgian ? `https://${name}/search?q=${encodeURIComponent(georgian)}` : null,
    })
    if (scenario === 'empty') return { kinds: [], known: 0, canBeRead: 0, read: 0, in: [], later: [], outside: [], georgian: null }
    const notYet = [site('didi-saxli.example', 'next', 1200, false), site('tbilisi-tech.example', 'rules', 800, false), site('fexi.example', 'stopped', 0, false), site('kompi.example', 'notBuilt', 0, false)]
    const outside = [site('mega-bazari.example', 'forbidden'), site('ufasi.example', 'refused'), site('saxlshi.example', 'consent'), site('gamarjoba-shop.example', 'personal'), site('saidumlo.example', 'rulesNotRead', 0, false), site('instagram-shop.example', 'others', 0, false)]
    return { kinds: [], known: ins.length + notYet.length + outside.length, canBeRead: ins.length + notYet.length, read: ins.length, in: ins, later: notYet, outside, georgian }
  }

  let unsorted: UnsortedDto[] = scenario === 'full'
    ? [
        { source: 'kalaki', sourceName: 'Kalaki Market', siteKind: 'სხვადასხვა საოჯახო', goods: 41, titles: ['ჩანთა საყიდლებისთვის', 'სანთელი არომატული', 'ქილა 1ლ'], kind: 'other', kindName: 'Other goods', chosen: null },
        { source: 'ostati', sourceName: 'Ostati', siteKind: 'Garden — misc.', goods: 12, titles: ['Garden hose 20 m', 'Plant pot 30 cm'], kind: 'other', kindName: 'Other goods', chosen: null },
        { source: 'mtkvari', sourceName: 'Mtkvari Foods', siteKind: 'აქცია', goods: 7, titles: ['ზეთი 1ლ', 'შაქარი 1კგ'], kind: 'groceries', kindName: 'Groceries', chosen: 'groceries' },
      ]
    : []
  // Title and site disagree (docs/PLAN_0.10.md, section 6.3): what the rules took away from the kind of its site category. An answer chooses a kind.
  const moved = (productId: number, title: string, source: string, siteCategory: string, siteKind: string, kind: string, price: number) =>
    ({ productId, title, source, sourceName: SHOPS.find((x) => x[0] === source)?.[1] ?? source, siteCategory, siteKind, siteKindName: kindName(siteKind), kind, kindName: kindName(kind), price })
  const disagree = scenario === 'full'
    ? [
        moved(9101, 'Qari USB-C hub 6 in 1, HDMI, docking station', 'teqno', 'ლეპტოპები', 'laptops', 'laptop-accessories', 92),
        moved(9102, 'NVMe M.2 SSD 512 GB for Qari Air', 'teqno', 'ლეპტოპები', 'laptops', 'drives', 280),
        moved(9103, 'Silicone case for Ekrani Buds', 'teqno', 'ყურსასმენები', 'headphones', 'audio', 15),
        moved(9104, 'Silicone strap for Saati Fit 3', 'kalaki', 'მობილურები', 'phones', 'tech', 12),
      ]
    : []
  const answered = new Set<number>()
  const disagreeDto = (page: number): UnsortedDisagreeDto => {
    const open = disagree.filter((x) => !answered.has(x.productId))
    return { lines: open.slice((page - 1) * 50, page * 50), total: open.length, page, pageSize: 50 }
  }

  // The same product in several shops (docs/PLAN_0.10.md, section 9.2): pairs of other products, models first, then split barcodes, then words.
  const side = (title: string) => {
    const own = items.filter((x) => x.spec.title === title && isCurrent(x)).toSorted((a, b) => a.offer.price - b.offer.price)
    const spec = own[0].spec
    return { productId: own[0].productId, title, shopName: nameOf(own[0].offer.shop), shopCount: new Set(own.map((x) => x.offer.shop)).size, price: own[0].offer.price, size: spec.size ? sizeText(spec.size[0], spec.size[1]) : null }
  }
  const samePairs: SameCandidateDto[] = scenario === 'full'
    ? [
        { a: side('სმარტფონი Qari X12 128GB'), b: side('Qari X12 128 GB Midnight Dual SIM'), reason: 'model', score: 50, model: 'Qari X12, 128 GB', doubt: null, kind: 'phones', kindName: kindName('phones') },
        { a: side('სათამაშო კონსოლი Tamashi One 1TB'), b: side('Tamashi One 1TB Edition'), reason: 'model', score: 60, model: 'Tamashi One, 1 TB', doubt: null, kind: 'game-consoles', kindName: kindName('game-consoles') },
        { a: side('მაიონეზი Sloboda 200 მლ'), b: side('მაიონეზი Sloboda 200 გ'), reason: 'barcode', score: 100, model: null, doubt: 'otherSize', kind: 'sauces', kindName: kindName('sauces') },
      ]
    : []
  const sameAnswered = new Set<string>()
  const pairKey = (input: SamePairInputDto) => [input.a, input.b].toSorted((x, y) => x - y).join('-')
  const sameDto = (page: number): SameCandidatesDto => {
    const open = samePairs.filter((x) => !sameAnswered.has(pairKey({ a: x.a.productId, b: x.b.productId })))
    return { lines: open.slice((page - 1) * 30, page * 30), total: open.length, page, pageSize: 30 }
  }

  // ---- routes ----

  const updates = createUpdates(scenario, { items, sources, placeOf, nameOf, kindName, find: findPrices, readAt })

  function handle(method: string, path: string, query: URLSearchParams, body: unknown): MockResponse | null {
    const update = updates.handle(method, path, body)
    if (update) return update
    const [, resource, part, id, part2, other] = path.split('/')
    const ok = (value: unknown): MockResponse => (value === null || value === undefined ? { status: 404, body: { title: 'Not found', status: 404 } } : { status: 200, body: value })
    if (resource === 'finds' && method === 'GET') return part === 'coverage' ? ok(coverage(query.get('q') ?? '', query.get('kind') ?? '')) : ok(findPrices(query))
    if (resource !== 'shops') return null
    if (part === 'unsorted' && method === 'GET' && query.get('tab') === 'disagree') return ok(disagreeDto(Number(query.get('page') ?? 1)))
    if (part === 'same' && method === 'GET') return ok(sameDto(Number(query.get('page') ?? 1)))
    if (part === 'same' && method === 'POST') {
      const input = body as SamePairInputDto
      const pair = samePairs.find((x) => pairKey({ a: x.a.productId, b: x.b.productId }) === pairKey(input))
      if (!pair) return ok(null)
      if (sameAnswered.has(pairKey(input))) return { status: 409, body: { title: 'These two are no pair of the list now.', status: 409, code: 'notAPair' } }
      sameAnswered.add(pairKey(input))
      // The mock keeps both products: joining them is the server's work.
      return id === 'join' ? ok({ id: Math.min(input.a, input.b) }) : { status: 200 }
    }
    if (part === 'products' && part2 === 'kind' && method === 'PUT' && disagree.some((x) => x.productId === Number(id))) {
      const line = disagree.find((x) => x.productId === Number(id))!
      const kind = (body as { kind: string | null }).kind
      if (kind) answered.add(line.productId)
      else answered.delete(line.productId)
      return ok({ productId: line.productId, kind: kind ?? line.kind, kindChosen: kind !== null })
    }
    if (part === 'unsorted' && method === 'GET') return ok(unsorted.filter((x) => x.chosen === null || x.chosen !== x.kind))
    if (part === 'unsorted' && method === 'PUT') {
      const input = body as SiteKindInputDto
      unsorted = unsorted.map((x) => (x.source === id && x.siteKind === input.siteKind ? { ...x, chosen: input.kind } : x))
      return { status: 204 }
    }
    if (part === 'products' && part2 === 'kind' && method === 'PUT') {
      const own = items.filter((x) => x.productId === Number(id))
      const kind = (body as { kind: string | null }).kind
      if (own.length === 0) return ok(null)
      originalKinds.set(Number(id), originalKinds.get(Number(id)) ?? own[0].spec.kind)
      own[0].spec.kind = kind ?? originalKinds.get(Number(id))!
      if (kind) chosenKinds.add(Number(id))
      else chosenKinds.delete(Number(id))
      return ok(product(Number(id)))
    }
    if (part === 'products' && part2 === 'same' && method === 'PUT') {
      const { same } = body as { same: boolean }
      apart.add(`${id}-${other}`)
      if (same) for (const x of items.filter((i) => i.productId === Number(other))) x.productId = Number(id)
      return ok(product(Number(id)))
    }
    switch (`${method} ${part ?? ''}`) {
      case 'GET ': return ok(dto())
      case 'GET home': return ok(home())
      case 'GET new-year': return ok(newYear(query.get('mine') !== 'false'))
      case 'GET kind-of': {
        const name = (query.get('name') ?? '').toLowerCase().split(/\s+/)
        return ok({ code: seeds.find((k) => k.words?.some((w) => name.includes(w)))?.code ?? null })
      }
      case 'GET prices': return ok(prices(query))
      case 'GET products': return ok(product(Number(id)))
      case 'GET search': return ok(search(query.get('q') ?? ''))
      case 'GET suggest': return ok(suggest(query.get('q') ?? '', query.get('for') ?? 'search', query.get('kind') ?? ''))
      case 'POST items': {
        const x = items.find((i) => i.id === Number(id))
        const { answer } = body as ShopAnswerInputDto
        if (!x) return ok(null)
        answers.set(x.id, answer === 'undo' ? null : answer)
        return ok(product(x.productId))
      }
      case 'GET settings': return ok(settings)
      case 'PUT settings': {
        // The times of the last check and of switching on are the server's: switching on starts from now.
        const next = body as ShopSettings
        const was = settings.chances
        const on = next.chances?.on && !was?.on
        settings = {
          ...next,
          chances: next.chances && {
            ...next.chances,
            checkedAt: on ? ago(0) : (was?.checkedAt ?? null),
            onSince: on ? ago(0) : (was?.onSince ?? null),
          },
        }
        return ok(settings)
      }
      case 'GET targets': return ok(targets.map(targetDto))
      case 'POST targets':
        if (id === 'preview') return ok(preview(body as ShopTargetInputDto))
        if (part2 === 'look') return look(Number(id), body as ShopLookInputDto)
        if ((body as ShopTargetInputDto).productId !== null && targets.some((x) => x.productId === (body as ShopTargetInputDto).productId)) return ok(targetDto(targets.find((x) => x.productId === (body as ShopTargetInputDto).productId)!))
        {
          const input = body as ShopTargetInputDto
          const createdAt = input.createdAt ?? ago(0)
          targets = [...targets, { ...input, id: nextId++, createdAt, days: Math.round((Date.parse(ago(0)) - Date.parse(createdAt)) / DAY) }]
        }
        return { status: 201, body: targetDto(targets.at(-1)!) }
      case 'PUT targets':
        targets = targets.map((x) => (x.id === Number(id) ? { ...x, ...(body as ShopTargetInputDto), createdAt: x.createdAt } : x))
        return ok(targets.filter((x) => x.id === Number(id)).map(targetDto)[0])
      case 'DELETE targets': targets = targets.filter((x) => x.id !== Number(id)); return { status: 204 }
      case 'POST typed': return typed(body as ShopTypedInputDto)
      case 'DELETE typed':
        items.splice(items.findIndex((x) => x.id === Number(id)), 1)
        targets = targets.filter((x) => x.productId === null || items.some((i) => i.productId === x.productId))
        return { status: 204 }
      case 'POST finds': finds = 0; return { status: 204 }
      default: return ok(null)
    }
  }

  return {
    handle, sources, alerts, newFinds: () => finds, priceCount: () => items.filter(isCurrent).length,
    connect(resell: typeof later) { later = resell },
    /** For "Buy to resell". */
    inside: {
      items, judge, others, isCurrent, lineDto, nameOf, nameOfProduct, inherited, kindsBelow, kindName, reading, settings: () => settings, isTracked: (productId: number) => targets.some((x) => x.productId === productId && x.active),
      track(productId: number) {
        if (!targets.some((x) => x.productId === productId)) targets = [...targets, { ...targetInput({ productId, anyFall: true }), id: nextId++, createdAt: ago(0), days: 0 }]
      },
    },
  }
}
