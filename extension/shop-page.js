/*
 * Reads one product of a shop on the page that is open, once, after the click. It asks the site for nothing and changes nothing on the page.
 * Its value (the last expression) goes to popup.js. The app decides what can be stored: docs/TECHNICAL_SHOPS.md, sections 11.2 and 16.
 *
 * The data inside the page can be older than the page, so the amounts that a person can see go along with it and the app compares them.
 */
(() => {
  // ---- what is taken ----

  // "~" marks free text. Seller, author, reviews, description and pictures are not here, so they stay on the page.
  const PRODUCT = ['@type', 'name~', 'gtin13', 'gtin', 'gtin12', 'gtin14', 'gtin8', 'mpn', 'category~', 'itemCondition']
  const OFFER = ['@type', 'price', 'lowPrice', 'highPrice', 'priceCurrency', 'availability', 'itemCondition']
  const TAGS = ['og:title', 'product:brand', 'product:price:amount', 'product:price:currency', 'product:availability', 'product:condition']

  const SIGN = '(?:₾|(?<!\\p{L})(?:ლარი|GEL)(?!\\p{L}))'
  const NUMBER = "\\d(?:[\\d\\s.,'’]*\\d)?"
  const AMOUNT = new RegExp(`(?<a>${NUMBER})\\s*${SIGN}|${SIGN}\\s*(?<b>${NUMBER})`, 'giu')
  const ONLY_SIGN = new RegExp(`^\\s*${SIGN}\\s*$`, 'iu')
  const ONLY_NUMBER = new RegExp(`^\\s*${NUMBER}\\s*$`, 'u')
  /** "თვეში", "/თვე", "თვიდან", "თვიური", "x 12". */
  const MONTHLY = /თვეში|\/\s*თვე|თვიდან|თვიურ|per month|monthly|\/\s*mo(?!\p{L})|^\s*[x×*]\s*\d/iu
  const MAX = 200
  const MAX_AMOUNT = 1_000_000

  const products = [...document.querySelectorAll('script[type="application/ld+json"]')].flatMap((script) => found(parsed(script.textContent)))
  const age = (Date.now() - performance.timeOrigin) / 60_000 // minutes since the site sent the page
  return { url: location.href.split('#')[0], age, items: products.slice(0, MAX), meta: tags(), shown: shown() }

  // ---- data inside the page ----

  /** Products in a list, in "@graph" or as the subject of the page, each as a new object. */
  function found(node) {
    if (Array.isArray(node)) return node.flatMap(found)
    if (node === null || typeof node !== 'object') return []
    if ([node['@type']].flat().some((type) => String(type).split('/').at(-1) === 'Product')) return [product(node)]
    return [...found(node['@graph']), ...found(node.mainEntity)]
  }

  function product(node) {
    const brand = [node.brand].flat()[0]
    const name = brand !== null && typeof brand === 'object' ? brand.name : brand
    return {
      ...keep(node, PRODUCT),
      ...(typeof name === 'string' && { brand: { name: short(clean(name)) } }),
      offers: offers(node.offers),
    }
  }

  function offers(node) {
    return [node].flat().filter((x) => x !== null && typeof x === 'object').slice(0, MAX).map((offer) => {
      const price = [offer.priceSpecification].flat()[0]
      return {
        ...keep(offer, OFFER),
        ...(price !== null && typeof price === 'object' && { priceSpecification: keep(price, ['price', 'priceCurrency']) }),
        ...(offer.offers && { offers: offers(offer.offers) }),
      }
    })
  }

  /** Only the named values, never whole objects. */
  function keep(source, fields) {
    const result = {}
    for (const field of fields) {
      const name = field.replace('~', '')
      const value = source[name]
      if (typeof value === 'string') result[name] = short(field.endsWith('~') ? clean(value) : value)
      else if (typeof value === 'number') result[name] = value
      else if (name === '@type' && Array.isArray(value)) result[name] = value.slice(0, 10).map((type) => short(String(type)))
    }
    return result
  }

  function tags() {
    const result = {}
    for (const name of TAGS) {
      const value = document.querySelector(`meta[property="${name}"], meta[name="${name}"]`)?.getAttribute('content')
      if (value) result[name] = short(clean(value))
    }
    return result
  }

  function parsed(json) {
    try {
      return JSON.parse(json.replace(/[\u0000-\u001f]+/g, ' ')) // some shops write line breaks into their texts
    } catch {
      return null
    }
  }

  // ---- what a person can see ----

  /** Amounts in GEL, the largest letters first. Where one cannot be read, the smaller ones could be taken for the price, so they stay out. */
  function shown() {
    const all = amounts().sort((a, b) => b.letterSize - a.letterSize || Number(a.amount !== null) - Number(b.amount !== null))
    const unclear = all.findIndex((x) => x.amount === null && !x.monthly && !x.crossedOut)
    return (unclear < 0 ? all : all.slice(0, unclear)).filter((x) => x.amount !== null && x.amount <= MAX_AMOUNT).slice(0, MAX)
  }

  function amounts() {
    const lines = joined(textLines())
    return lines.flatMap((line, i) => {
      const matches = [...line.text.matchAll(AMOUNT)]
      return matches.flatMap((match, n) => {
        const start = match.index
        const end = start + match[0].length
        const before = line.text.slice(n === 0 ? 0 : matches[n - 1].index + matches[n - 1][0].length, start)
        const after = line.text.slice(end, matches[n + 1]?.index)
        const isRange = /\d\s*[-–—−]\s*$/u.test(before)
        if (/[-–—−]\s*$/u.test(before) && !isRange) return [] // "-50 ₾" is a discount
        const around = [before, after, matches.length === 1 ? words(lines[i - 1]) : '', n === matches.length - 1 && !lines[i + 2]?.text.match(AMOUNT) ? words(lines[i + 1]) : '']
        // The parts of the line that hold its digits: "99" and a small ".95" are one amount.
        const parts = line.parts.filter((part) => part.start < end && part.end > start && /\d/.test(line.text.slice(Math.max(part.start, start), Math.min(part.end, end))))
        return [{
          amount: isRange ? null : number(match.groups.a ?? match.groups.b),
          monthly: around.some((text) => MONTHLY.test(text)),
          crossedOut: parts.some((part) => isCrossedOut(part.element)),
          letterSize: Math.max(...parts.map((part) => part.size)),
        }]
      })
    })
  }

  /** A line of its own without a number, as "თვეში" below a rate. */
  function words(line) {
    return line && !/\d/.test(line.text) && line.text.length <= 40 ? line.text : ''
  }

  /** The visible text by blocks, with the element and the size of each part. */
  function textLines() {
    const lines = []
    let block = null
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT)
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
      const element = node.parentElement
      if (!node.data.trim() || element.closest('script, style, noscript, template, select, textarea') || !isVisible(element)) {
        if (lines.length > 0 && !node.data.trim()) add(lines.at(-1), ' ', null, 0)
        continue
      }
      const own = blockOf(element)
      if (own !== block || lines.length === 0) lines.push({ text: '', parts: [] })
      block = own
      const size = Number.parseFloat(getComputedStyle(element).fontSize) || 0
      const line = lines.at(-1)
      const last = line.parts.at(-1)
      const isSmallEnd = /^\s*\d\d(?!\d)/.test(node.data) && last && size < last.size && /\d\s*$/.test(line.text) && !/[.,]\s*\d+\s*$/.test(line.text)
      if (isSmallEnd) line.text = line.text.trimEnd() + '.' // "99" with a small "95"
      add(line, isSmallEnd ? node.data.trimStart() : node.data, element, size)
    }
    return lines
  }

  function add(line, text, element, size) {
    const start = line.text.length
    line.text += text.replace(/\s+/g, ' ')
    if (element) line.parts.push({ start, end: line.text.length, element, size })
  }

  /** The sign is often a block of its own: "1 299" and "₾". Only when it is clear which number it belongs to. */
  function joined(lines) {
    const result = []
    for (let i = 0; i < lines.length; i++) {
      const [last, next] = [result.at(-1), lines[i + 1]]
      const isSign = ONLY_SIGN.test(lines[i].text)
      if (isSign && last && ONLY_NUMBER.test(last.text)) result.push(together(result.pop(), lines[i]))
      else if (isSign && next && ONLY_NUMBER.test(next.text)) result.push(together(lines[i], lines[++i]))
      else result.push(lines[i])
    }
    return result
  }

  function together(a, b) {
    const shift = a.text.length + 1
    return { text: `${a.text} ${b.text}`, parts: [...a.parts, ...b.parts.map((part) => ({ ...part, start: part.start + shift, end: part.end + shift }))] }
  }

  function blockOf(element) {
    let block = element
    while (block !== document.body && getComputedStyle(block).display.startsWith('inline')) block = block.parentElement
    return block
  }

  function isVisible(element) {
    const { width, height } = element.getBoundingClientRect()
    return width > 0 && height > 0 && element.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true })
  }

  function isCrossedOut(element) {
    for (let e = element; e && e !== document.body; e = e.parentElement) {
      if (e.matches('del, s, strike') || getComputedStyle(e).textDecorationLine.includes('line-through')) return true
    }
    return false
  }

  /** "1 299", "1,299.00", "1 299,00", "99,95". Null for what can mean two things, as "1.299" or "5 99". */
  function number(text) {
    const plain = text.replace(/\s/g, ' ')
    if (/^\d{1,3}([ ,'’])\d{3}(\1\d{3})*(\.\d{1,2})?$/.test(plain)) return Number(plain.replace(/[ ,'’]/g, ''))
    if (/^\d{1,3}( \d{3})+,\d{1,2}$/.test(plain) || /^\d+([.,]\d{1,2})?$/.test(plain)) return Number(plain.replaceAll(' ', '').replace(',', '.'))
    return null
  }

  // ---- text ----

  /** As Scrubber.RedactPhones: 9 or more digits with up to five characters between them that are not letters. */
  function clean(text) {
    return text.replace(/\d(?:(?!,\s*\+)[^\p{L}\d]{0,5}\d){8,}/gu, '[...]')
  }

  /** The app refuses longer texts and broken letters. */
  function short(text) {
    return text.replaceAll('\0', '').trim().slice(0, 300).toWellFormed()
  }
})()
