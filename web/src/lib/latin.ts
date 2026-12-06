// The same table as src/GeDeals.Core/Catalog/SearchText.cs, so that "Vake" finds "ვაკე" in pickers and lists too.
const LATIN: Record<string, string> = {
  ა: 'a', ბ: 'b', გ: 'g', დ: 'd', ე: 'e', ვ: 'v', ზ: 'z', თ: 't', ი: 'i', კ: 'k', ლ: 'l', მ: 'm', ნ: 'n', ო: 'o', პ: 'p', ჟ: 'zh', რ: 'r',
  ს: 's', ტ: 't', უ: 'u', ფ: 'p', ქ: 'k', ღ: 'gh', ყ: 'q', შ: 'sh', ჩ: 'ch', ც: 'ts', ძ: 'dz', წ: 'ts', ჭ: 'ch', ხ: 'kh', ჯ: 'j', ჰ: 'h',
}

const toLatin = (text: string) => text.replace(/[ა-ჰ]/g, (letter) => LATIN[letter] ?? letter)

/** Lower-case Latin letters, single spaces. */
export const normalize = (text: string) => toLatin(text.toLowerCase()).replace(/\s+/g, ' ').trim()

/** Every word of the query is somewhere in the text, in either alphabet. */
export function found(text: string, query: string) {
  const where = normalize(text)
  return normalize(query).split(' ').every((word) => where.includes(word))
}

/** Countries and other values of myauto.ge that nobody understands letter by letter. */
const ENGLISH: Record<string, string> = {
  საქართველო: 'Georgia', გერმანია: 'Germany', ჰოლანდია: 'Netherlands', აშშ: 'USA', იაპონია: 'Japan', 'გზაში საქ.-სკენ': 'On the way to Georgia', სხვა: 'Other',
  რუსეთი: 'Russia', საზღვარგარეთი: 'Abroad', 'რუსთავის ავტობაზრობა': 'Rustavi car market', ინგლისი: 'England', ევროპა: 'Europe', დუბაი: 'Dubai', იტალია: 'Italy',
  ირლანდია: 'Ireland', საფრანგეთი: 'France', ესპანეთი: 'Spain', 'სამხ. კორეა': 'South Korea', უკრაინა: 'Ukraine', ჩინეთი: 'China', კანადა: 'Canada', თურქეთი: 'Turkey',
  პოლონეთი: 'Poland', სომხეთი: 'Armenia', 'ფოთის გეზ-ი': 'Poti free zone', 'ბათუმის გეზ-ი': 'Batumi free zone', 'კავკასიის ავტომარკეტი': 'Caucasus Auto Market',
}

/** How a Georgian place name is written in English: "დიდი დიღომი" is "Didi Dighomi". */
export const romanize = (text: string) => text.split(', ').map((part) => ENGLISH[part] ?? capitals(part)).join(', ')

const capitals = (text: string) => toLatin(text.replace(/(^|[\s-])([ა-ჰ])/g, (_, before: string, letter: string) => before + (LATIN[letter] ?? letter).replace(/^./, (x) => x.toUpperCase())))
