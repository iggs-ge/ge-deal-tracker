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

/** How a Georgian place name is written in English: "დიდი დიღომი" is "Didi Dighomi". */
export const romanize = (text: string) => toLatin(text.replace(/(^|[\s-])([ა-ჰ])/g, (_, before: string, letter: string) => before + (LATIN[letter] ?? letter).replace(/^./, (x) => x.toUpperCase())))
