/*
 * Reads the listings on the page that is open, once, after the click. It asks the site for nothing and changes nothing on the page.
 * Its value (the last expression) goes to popup.js. The app decides what can be stored: docs/TECHNICAL.md, section 4.15.
 *
 * A listing counts only when a person can see its card. The data inside the page can be old, because these sites change the list without
 * loading the page again, so it goes along with the amounts on the card and the app compares them.
 */
(() => {
  // ---- words and signs ----

  const TOKENS = /(?<number>\d(?:[\d\s.,'’]*\d)?)|(?<sign>US\$|[₾$€]|(?<!\p{L})(?:GEL|USD|EUR)(?!\p{L})|ლარი|ლ(?!\p{L}))|(?<space>\s+)|(?<other>.)/giu
  const IS_NUMBER = /^\d(?:[\d ,.'’]*\d)?$/
  const IS_SIGN = /^(US\$|[₾$€]|GEL|USD|EUR|ლარი|ლ)$/i
  const M2 = /^\s*\/?\s*(1\s*)?(მ²|m²|მ2|m2|კვ\.?\s?მ)/i
  const M2_ALONE = /^\/?\s*(1\s*)?(მ²|m²|მ2|m2|კვ\.?\s?მ)\.?$/i
  /** ss.ge writes "მ² - 3,127 ₾". Only at the start of the line: in "60 მ² 38 000 $" it is the area. */
  const M2_BEFORE = /^(1\s*)?(მ²|m²|მ2|m2|კვ\.?\s?მ)\.?\s*[-–—:]\s*$/i
  const TIME_AFTER = /^\s*(\/\s*(თვე|თვ|დღე|month|mo|day)|[/-]?\s*(თვეში|(ყოველ)?თვიურ\p{L}*|დღეში|(ყოველ)?დღიურ\p{L}*|monthly|daily|per month|per day))(?!\p{L})/iu
  const TIME_BEFORE = /(?<!\p{L})(თვეში|(ყოველ)?თვიურ\p{L}*|დღეში|(ყოველ)?დღიურ\p{L}*|monthly|daily|per month|per day)\s*:?\s*$/iu
  const PERIOD = /(?<!\p{L})(თვე|(ყოველ)?(თვიურ|დღიურ|კვირ)|month|week|(დღე|დღეში|day|daily)(?!\p{L}))/iu // "დღეს" is today
  // On a site without data nothing else says the price. An amount is sure only when its line has nothing else but this and other amounts.
  const ONLY_PRICE = /^\s*((ფასი|price)(?!\p{L}))?[\s:.,/|·•()]*$/iu
  /** A next line that changes the amount: "$ 12" and "ათასი". */
  const UNCLEAR_NEXT = /^([-–—]?\s*(დან|მდე)|k|m|mln|ათ|ათას\p{L}*|მლნ|მილიონ\p{L}*|thousand|million)(?![\p{L}\d²])/iu
  /** A line before or after that says that the amount is something else: customs, a down payment, a discount, instalments ("x 48", "48 თვე"), or the other side of a switch. */
  const NOT_THE_PRICE = /განბაჟებ(?!ულ)|შენატან|ავანს|დეპოზიტ|გირაო|ფასდაკლ|გაიაფ|დაკლებ|დაზღვევ|საკომისიო|ტრანსპორტირ|რეგისტრაც|გადასახად|სესხ|ლიზინგ|განვადებ|customs(?! (not )?cleared)|deposit|down payment|discount|insurance|(?<!\p{L})(fee|tax|loan)|shipping|leasing|instal?lment|დოლარ|ევრო(?!\p{L})|^([x×*]\s*\d+|\d+\s*[x×*])$|^([x×*]\s*)?\d+\s*(თვე|თვით|months?)$/iu
  /** A number on its own that can be another price. "2016" is a year. */
  const OTHER_PRICE = /^(\d{1,3}([ ,'’]\d{3})+|(?!(19|20)\d\d$)\d{4,6})$/
  /** Without a space between them "9500" and "9000" are one number, and nobody can tell "2" and "380 000" from "2 380 000". */
  const TWO_IN_ONE = /^(\d{7}|\d \d{3} \d{3})/
  const RENTAL = /ქირავ|(?<!\p{L})rent/iu
  // The words of the app (CategoryCatalog) and of autopapa.ge. Which ones myauto.ge uses is (unverified).
  const FUELS = {
    ბენზინი: 'petrol', ბენზინზე: 'petrol', petrol: 'petrol', დიზელი: 'diesel', დიზელზე: 'diesel', diesel: 'diesel', ჰიბრიდი: 'hybrid', hybrid: 'hybrid',
    'დატენვადი ჰიბრიდი': 'plugin_hybrid', 'plug-in hybrid': 'plugin_hybrid', ელექტრო: 'electric', electric: 'electric', 'თხევადი გაზი': 'lpg', lpg: 'lpg',
    'ბუნებრივი გაზი': 'cng', 'natural gas': 'cng', წყალბადი: 'hydrogen', hydrogen: 'hydrogen', 'ბენზინი/გაზი': 'other',
  }
  const GEARBOXES = {
    მექანიკა: 'manual', manual: 'manual', ავტომატიკა: 'automatic', automatic: 'automatic', ტიპტრონიკი: 'tiptronic', tiptronic: 'tiptronic', ვარიატორი: 'variator', cvt: 'variator',
  }
  const CUSTOMS = { განბაჟებული: true, 'customs cleared': true, განუბაჟებელი: false, 'customs not cleared': false }
  const STEERING = {
    მარჯვენა: true, 'მარჯვენა საჭე': true, 'საჭე: მარჯვენა': true, 'right-hand drive': true, მარცხენა: false, 'მარცხენა საჭე': false, 'საჭე: მარცხენა': false, 'left-hand drive': false,
  }
  /** What can stand alone on the line before a price. Every other line without a number can be the name of the amount: "განბაჟება", "ავანსი". */
  const NO_LABELS = { ...FUELS, ...GEARBOXES, ...CUSTOMS, ...STEERING, ფასი: true, price: true }

  // ---- what each site looks like ----

  // "a.b" goes into objects and lists, "~" marks free text. The same names as "Fields" of the connectors in src/GeDeals.Collectors/Sites.
  const sites = {
    'ss.ge': {
      id: 'applicationId',
      link: /^\/ka\/udzravi-qoneba\/.*-(\d+)\/?$/,
      data: nextData,
      fields: [
        'applicationId', 'status', 'title~', 'type', 'dealType', 'totalArea', 'totalAmountOfFloor', 'floorNumber', 'numberOfBedrooms',
        'address.cityId', 'address.cityTitle~', 'address.districtId', 'address.districtTitle~', 'address.subdistrictId', 'address.subdistrictTitle~',
        'price.priceGeo', 'price.priceUsd', 'price.currencyType',
        'orderDate', 'createDate', 'vipStatus', 'isMovedUp', 'isHighlighted', 'isUrgent', 'landType', 'commercialRealEstateType',
        'userInfo.userType',
      ],
      extra: (item) => ({ detailUrl: address(item.detailUrl) }),
    },
    'myhome.ge': {
      id: 'id',
      also: 'dynamic_title',
      link: /^\/udzravi-qoneba\/.*-(\d+)\/?$/,
      data: nextData,
      fields: [
        'id', 'deal_type_id', 'real_estate_type_id', 'status_id', 'dynamic_title~', 'area', 'area_type_id', 'room~', 'bedroom',
        'floor', 'total_floors', 'city_id', 'city_name~', 'district_id', 'district_name~', 'urban_id', 'urban_name~',
        'price.1.price_total', 'price.2.price_total', 'price.3.price_total', 'price_negotiable', 'currency_id', 'statement_currency_id',
        'last_updated', 'is_vip', 'is_vip_plus', 'is_super_vip', 'is_promoted', 'has_color',
        'user_type.type',
      ],
      extra: (item) => ({ dynamic_slug: address(item.dynamic_slug) }),
    },
    // The fields are the ones of the site's API. That the page has the same ones is (unverified).
    'mymarket.ge': {
      id: 'product_id',
      link: /\/product\/(\d+)(\/|$)/,
      data: nextData,
      fields: [
        'product_id', 'title~', 'price', 'old_price', 'discount', 'currency_id', 'order_date', 'views', 'loc_id', 'cond_type_id',
        'has_cond_type', 'adtype_id', 'vip', 'color', 'brand_id', 'brand_title~', 'model_id', 'model_title~', 'quantity',
        'category_tree.cat_id', 'category_tree.title~',
      ],
      extra: (item) => ('shop_id' in item ? { shop_id: item.shop_id ? 1 : null } : {}), // only whether it is a shop, not which one
    },
    // As above (unverified).
    'myparts.ge': {
      id: 'product_id',
      link: /\/pr\/(\d+)(\/|$)/,
      data: streamedData,
      fields: [
        'product_id', 'pr_type_id', 'cond_type_id', 'order_date', 'vip', 'color', 'title~', 'subtitle~', 'city~',
        'price.currency.GEL', 'price.currency.USD', 'manufacturers.id', 'manufacturers.name~',
        'manufacturers.models.id', 'manufacturers.models.name~', 'manufacturers.models.year', 'manufacturers.models.year_to',
      ],
      extra: () => ({}),
    },
    'autopapa.ge': {
      id: 'id',
      also: 'url',
      anchor: 'a[data-car-link]',
      link: /\/(\d+)$/,
      data: autopapaData,
      fields: [
        'id', 'cleared', 'rightHand', 'top', 'city~', 'name~', 'url', 'brand.name~', 'model~', 'vehicleModelDate', 'mileageFromOdometer.value',
        'vehicleEngine.engineDisplacement.value', 'fuelType~', 'vehicleTransmission~', 'offers.price', 'offers.priceCurrency',
      ],
      extra: () => ({}),
    },
    // Only what stands on the visible cards. This address of a listing is the one the app knows, the cards were never seen (unverified).
    'myauto.ge': { link: /\/pr\/(\d+)(\/|$)/ },
  }

  const onSite = (name, host) => name === host || name.endsWith(`.${host}`)
  const host = Object.keys(sites).find((h) => onSite(location.hostname, h))
  const site = sites[host]
  if (!site) return { url: '', items: [], links: [] }

  const data = site.data ? listings(site.data()) : new Map()
  const links = [...document.querySelectorAll(site.anchor ?? 'a[href]')].map((a) => [a, target(a)]).filter(([, url]) => url)
  const idOf = new Map(links.map(([a, url]) => [a, listingId(url)]))
  const items = cards().map(([id, card, own]) => {
    const lines = textLines(card)
    const source = data.get(id)
    return {
      id,
      shown: amounts(lines, site.data ? null : heading(own)),
      data: source ? { ...keep(source, site.fields), ...site.extra(source) } : null,
      facts: site.data ? null : facts(own, lines),
    }
  })
  const age = (Date.now() - performance.timeOrigin) / 60_000 // minutes since the site sent the page
  return { url: location.href.split('#')[0], age, items, links: items.length > 0 ? [] : linkForms() }

  // ---- cards ----

  function target(a) {
    try {
      const url = new URL(a.getAttribute('href'), location.href)
      return /^https?:$/.test(url.protocol) && onSite(url.hostname, host) ? url : null
    } catch {
      return null
    }
  }

  function listingId(url) {
    return (url.pathname.match(/\d+/g) ?? []).find((number) => data.has(number)) ?? url.pathname.match(site.link)?.[1] ?? null
  }

  /** Every visible listing once, in the order of the page: its number, its card, its links. */
  function cards() {
    const found = new Map()
    for (const [a] of links) {
      const id = idOf.get(a)
      if (!id || found.has(id) || !only(a, id)) continue
      let card = a
      while (card.parentElement && !card.parentElement.matches('main, body, html') && only(card.parentElement, id)) card = card.parentElement
      if (isVisible(a) || isVisible(card)) found.set(id, [id, card, links.map(([link]) => link).filter((link) => idOf.get(link) === id && card.contains(link))])
    }
    return [...found.values()]
  }

  /** The element has links to this listing and to no other one. */
  function only(element, id) {
    return [element, ...element.querySelectorAll('a[href]')].every((a) => (idOf.get(a) ?? id) === id)
  }

  function isVisible(element) {
    const { width, height } = element.getBoundingClientRect()
    return width > 0 && height > 0 && element.checkVisibility({ checkVisibilityCSS: true })
  }

  function textLines(element) {
    return element.innerText.split('\n').map((line) => line.replace(/\s+/g, ' ').trim()).filter(Boolean)
  }

  // ---- amounts on a card ----

  /** Up to 10 different ones. An amount that can be read in two ways is null, never a guess. */
  function amounts(text, name) {
    const lines = joined(site.data ? text : text.filter((line) => /[\p{L}\p{N}₾$€]/u.test(line)))
    const rental = !site.data && lines.some((line) => RENTAL.test(line)) // the data of the other sites says it
    const found = new Map()
    // "12 500 ₾" and "$" on a line of its own: a switch, and nobody knows which currency is on.
    const signs = lines.map((line) => [...line.matchAll(TOKENS)]).filter((line) => line.every((t) => t.groups.sign || !/[\p{L}\p{N}]/u.test(t[0])))
      .flatMap((line) => line.filter((t) => t.groups.sign).map((t) => currencyOf(t[0])))
    lines.forEach((line, i) => {
      const isSure = site.data || isPrice(lines, i, name)
      for (const { start, end, currency, value } of pairs(line)) {
        const [before, after] = [line.slice(0, start), line.slice(end)]
        // A range, a discount, or a number that is part of a word is no price.
        const isPart = /\d\s*[-–—]\s*$|[\p{L}\p{N}]$|[-–—−]$/u.test(before)
        const next = after.trim() ? '' : (lines[i + 1] ?? '')
        const isTime = rental || TIME_AFTER.test(after) || TIME_BEFORE.test(before) || (PERIOD.test(line) && (!site.data || pairs(line).length === 1))
          || isPeriod(lines[i - 1]) || (isPeriod(next) && pairs(lines[i + 2] ?? '').length === 0)
        const per = M2.test(after) || M2_BEFORE.test(before) || M2_ALONE.test(next) ? 'm2' : isTime ? 'time' : null
        const isUnclear = !site.data && ((!isSure && !per) || signs.some((sign) => sign !== currency) || TWO_IN_ONE.test(/\d.*/.exec(line.slice(start, end))[0]))
        const amount = isPart || isUnclear ? null : value
        found.set([amount, currency, per].join(), { amount, currency, per })
      }
    })
    return [...found.values()].slice(0, 10)
  }

  /** For a site without data: the amounts of this line can be nothing but the price. */
  function isPrice(lines, i, name) {
    const rest = pairs(lines[i]).reduceRight((text, { start, end }) => text.slice(0, start) + text.slice(end), lines[i])
    const around = [lines[i - 1] ?? '', lines[i + 1] ?? '']
    const label = lines.slice(0, i).findLast((line) => /\p{L}/u.test(line))
    return ONLY_PRICE.test(rest) && !around.some((line) => OTHER_PRICE.test(line) || NOT_THE_PRICE.test(line)) && !UNCLEAR_NEXT.test(around[1])
      && (label === undefined || label === name || /\d/.test(label) || label.split(/[·•|,]/).every((word) => Object.hasOwn(NO_LABELS, word.trim().replace(/[.:]$/, '').toLowerCase())))
  }

  /** "თვიური გადასახადი:" on a line of its own, not "2 კვირის წინ". */
  function isPeriod(line = '') {
    return PERIOD.test(line) && !/\d/.test(line)
  }

  /** Numbers with the currency sign next to them: "38 000 $ 98 000 ₾" or "$38 000 ₾98 000". Of "5 $500" nobody knows which number it is. */
  function pairs(line) {
    const groups = [[]]
    for (const match of line.matchAll(TOKENS)) {
      const token = { start: match.index, end: match.index + match[0].length, ...match.groups }
      const last = groups.at(-1).at(-1)
      // A litre is no lari: "1.8 ლ" is an engine.
      const isLitre = token.sign === 'ლ' && !(last?.number && last.end <= token.start && !line.slice(last.end, token.start).trim() && !last.number.includes('.') && number(last.number) >= 10)
      if (token.other || isLitre) groups.push([])
      else if (!token.space) groups.at(-1).push(token)
    }
    return groups.filter((group) => group.some((t) => t.sign) && group.some((t) => t.number)).flatMap((group) => {
      const isClear = group.length % 2 === 0 && group.every((t, i) => Boolean(t.number) === Boolean(group[i % 2].number)) && Boolean(group[0].number) !== Boolean(group[1].number)
      if (!isClear) return group.filter((t) => t.sign).map((t) => ({ start: group[0].start, end: group.at(-1).end, currency: currencyOf(t.sign), value: null }))
      return group.filter((_, i) => i % 2 === 0).map((first, i) => {
        const [a, b] = [first, group[2 * i + 1]]
        return { start: a.start, end: b.end, currency: currencyOf(a.sign ?? b.sign), value: number(a.number ?? b.number) }
      })
    })
  }

  /** "38 000", "38,000", "38 000.50". Null for "38.000", "38,00" and "2016 12 500". */
  function number(text) {
    return text.length <= 16 && /^(\d+|\d{1,3}([ ,'’])\d{3}(\2\d{3})*)(\.\d{1,2})?$/.test(text) ? Number(text.replace(/[ ,'’]/g, '')) : null
  }

  function currencyOf(sign) {
    return { '₾': 'GEL', ლარი: 'GEL', ლ: 'GEL', $: 'USD', US$: 'USD', '€': 'EUR' }[sign] ?? sign.toUpperCase()
  }

  /** The sign is often an element of its own: "38 000" and "$" on two lines. Only when it is clear which number it belongs to. */
  function joined(lines) {
    const result = []
    for (let i = 0; i < lines.length; i++) {
      const [before, after] = [IS_NUMBER.test(result.at(-1) ?? ''), IS_NUMBER.test(lines[i + 1] ?? '')]
      if (!IS_SIGN.test(lines[i]) || (!before && !after)) result.push(lines[i])
      else if (before && after) result.push([result.pop(), lines[i], lines[++i]].join(' '))
      else if (before) result.push([result.pop(), lines[i]].join(' '))
      else result.push([lines[i], lines[++i]].join(' '))
    }
    return result
  }

  // ---- facts on a card ----

  /** Only lines that are completely such a value. All other text of the card stays on the page: names, phones and descriptions can be there. */
  function facts(own, lines) {
    const values = lines.flatMap((line) => line.split(/[·•|]/)).map((value) => value.trim().replace(/[.,]$/, ''))
    const one = (read) => {
      const said = new Set(values.map(read).filter((value) => value !== undefined && value !== null))
      return said.size === 1 ? [...said][0] : null
    }
    const word = (words) => one((value) => known(words, value.toLowerCase()))
    // "1.8 ლ", "1.8 ჰიბრიდი", "1.8 ლ, ჰიბრიდი". "4.8" alone can also be the stars of a seller.
    const engine = values.map((value) => /^(\d\.\d)(\s*(?:ლ|l)\.?)?(?:[\s,]+(.+))?$/i.exec(value)).filter((m) => m && (m[3] ? known(FUELS, m[3].toLowerCase()) : m[2]))
    values.push(...engine.map((m) => m[3]).filter(Boolean))
    const litres = new Set(engine.map((m) => Number(m[1])).filter((l) => l > 0 && l <= 10))
    return {
      title: title(own),
      year: one((value) => Number(/^(19[5-9]\d|20\d\d)(\s*(წ|წელი))?$/.exec(value)?.[1]) || null),
      mileage: one((value) => {
        const km = number(/^(\d[\d ,'’]*)\s*(კმ|km)$/i.exec(value)?.[1]?.trim() ?? '')
        return km !== null && km <= 2_000_000 ? km : null
      }),
      engine: litres.size === 1 ? [...litres][0] : null,
      fuel: word(FUELS),
      gearbox: word(GEARBOXES),
      customsCleared: word(CUSTOMS),
      rightHandDrive: word(STEERING),
    }
  }

  function title(own) {
    const line = heading(own)
    return line ? short(clean(line), 120) : null
  }

  /** The first line of a heading of the link, or of the link itself. */
  function heading(own) {
    const texts = [...own.flatMap((a) => [...a.querySelectorAll('h1, h2, h3, h4, h5, h6'), a.closest('h1, h2, h3, h4, h5, h6')]).filter(Boolean), ...own]
    return texts.flatMap((element) => textLines(element).slice(0, 1)).find((text) => /\p{L}/u.test(text))
  }

  function known(words, text) {
    return Object.hasOwn(words, text) ? words[text] : null
  }

  // ---- data inside the page ----

  function nextData() {
    return parsed(document.getElementById('__NEXT_DATA__')?.textContent)
  }

  /** self.__next_f.push([1,"..."]): the strings together are lines "id:JSON". They are read as text and never run. */
  function streamedData() {
    const pushes = [...document.scripts].map((script) => parsed(/^\s*self\.__next_f\.push\((\[.*\])\)\s*;?\s*$/s.exec(script.textContent)?.[1]))
    const stream = pushes.map((push) => (push?.[0] === 1 && typeof push[1] === 'string' ? push[1] : '')).join('')
    return stream.split('\n').map((line) => parsed(/^[0-9a-f]+:([[{].*)$/.exec(line)?.[1]))
  }

  /** The list of cars, with what only the card says. */
  function autopapaData() {
    const list = [...document.querySelectorAll('script[type="application/ld+json"]')].flatMap((s) => parsed(s.textContent)?.mainEntity?.itemListElement ?? [])
    return list.map(({ item }) => {
      const id = String(item?.url ?? '').split('/').at(-1)
      const card = /^\d+$/.test(id) && document.querySelector('article.result[data-car-id="' + id + '"]')
      if (!card) return null
      const texts = [...card.querySelectorAll('*')].map((element) => element.textContent.trim().toLowerCase()) // the site writes a capital "Გ"
      return {
        ...item,
        id,
        top: card.querySelector('[class*="badge-top"]') !== null,
        cleared: texts.includes('განბაჟებული') ? true : texts.includes('განუბაჟებელი') ? false : null,
        rightHand: known(STEERING, card.querySelector('li[title="საჭე"]')?.textContent.trim().toLowerCase() ?? ''),
        city: card.querySelector('.result__meta')?.firstChild?.textContent.split('·')[1]?.replace('(AUTOPAPA)', '').trim() ?? '',
      }
    })
  }

  /** Every object of a listing in the data, by its number. */
  function listings(root) {
    const found = new Map()
    const waiting = [root]
    while (waiting.length > 0) {
      const node = waiting.pop()
      if (node === null || typeof node !== 'object') continue
      if (!Array.isArray(node) && site.id in node && (site.also ?? 'price') in node && !found.has(String(node[site.id]))) found.set(String(node[site.id]), node)
      for (const child of Object.values(node).reverse()) waiting.push(child)
    }
    return found
  }

  /** Only the named values, never whole objects. As Scrubber.Keep in the app, which does it again. */
  function keep(source, fields) {
    const result = {}
    for (const field of fields) copy(source, result, field.replace('~', '').split('.'), field.endsWith('~'))
    return result
  }

  function copy(source, target, [name, ...rest], isText) {
    if (!Object.hasOwn(source, name)) return
    const value = source[name]
    if (rest.length === 0) {
      if (value === null || typeof value !== 'object') target[name] = typeof value === 'string' ? short(isText ? clean(value) : value, 300) : value
    } else if (Array.isArray(value)) {
      target[name] ??= value.map(() => ({}))
      value.forEach((item, i) => item !== null && typeof item === 'object' && copy(item, target[name][i], rest, isText))
    } else if (value !== null && typeof value === 'object') {
      copy(value, (target[name] ??= {}), rest, isText)
    }
  }

  function parsed(json) {
    try {
      return JSON.parse(json)
    } catch {
      return null // also when there is none
    }
  }

  /** As Scrubber.RedactPhones: 9 or more digits with up to five characters between them that are not letters. */
  function clean(text) {
    return text.replace(/\d(?:(?!,\s*\+)[^\p{L}\d]{0,5}\d){8,}/gu, '[...]')
  }

  /** The app refuses longer texts and broken letters. */
  function short(text, length) {
    return text.replaceAll('\0', '').slice(0, length).toWellFormed()
  }

  /** The words of a link. Null when it is unusual or has a phone number. */
  function address(text) {
    return typeof text === 'string' && /^[a-z0-9-]{1,300}$/.test(text) && clean(text.replace(/-\d+$/, '')) === text.replace(/-\d+$/, '') ? text : null
  }

  // ---- when nothing was recognised ----

  /** How the links of the page look, most frequent first: "/ka/pr/#". Words that could be names are *. Shown to the user, sent nowhere. */
  function linkForms() {
    const count = new Map()
    for (const [, url] of links) {
      const form = '/' + url.pathname.split('/').filter(Boolean).slice(0, 3).map((part) => (/^\d+$/.test(part) ? '#' : /^[a-z]{1,8}$/.test(part) ? part : '*')).join('/')
      count.set(form, (count.get(form) ?? 0) + 1)
    }
    return [...count].sort((a, b) => b[1] - a[1]).slice(0, 5).map(([form, n]) => form + ' (' + n + ')')
  }
})()
