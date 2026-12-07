/*
 * The window of the extension. Opening it is the click: it reads the open page once (page.js, or shop-page.js for one product of a shop), asks the app what it would store, and stores it
 * only after "Save". The app on this PC is the only address it calls. Everything from a page or from the app is shown as text, never as HTML.
 */
const APP = 'http://127.0.0.1:5080'
const SITES = ['myauto.ge', 'mymarket.ge', 'myparts.ge', 'myhome.ge', 'ss.ge', 'autopapa.ge']
/** Which sites forbid it, refused our program or have only second-hand things. The app has the same file. */
const RULES = 'shop-rules.json'
/** The app takes no more at once. */
const MAX_LISTINGS = 200
/** Minutes. An older page shows the prices of then, and they would be stored as the ones of now. */
const MAX_AGE = 30
/** The folder of the project, kept for the day when the app does not run. */
const FOLDER = 'folder'
/** As in README.md. */
const START = 'powershell -ExecutionPolicy Bypass -File scripts\\start.ps1'

const TEXTS = {
  reading: 'Reading the open page…',
  saving: 'Saving…',
  otherSite: 'This page cannot be saved',
  otherSiteText: 'Open the page of one product in a shop, or the results of a search on one of these sites, and click again:',
  notRead: 'We could not read this page',
  notReadText: 'We found no listings here, so nothing was stored. Open a list of search results, press F5 and try again.',
  notReadLinks: 'If a list is open, the site looks different from what we know. Its links look like this:',
  appOff: 'The app is not running',
  appOffText: 'After each restart of the PC the app must be started again. Open PowerShell in the folder of the project, run this, then click the extension again:',
  oldPage: 'This page is old',
  oldPageText: 'It was opened more than half an hour ago, and the prices can be different now. Nothing was stored. Press F5 and click the extension again.',
  refused: 'The app refused',
  refusedText: 'Install the extension again from the folder of the project. The page "Save a page" in the app must show the same ID as Chrome.',
  failed: 'That did not work',
  failedText: 'The app could not accept this page. Nothing was stored.',
  tooBig: 'There is too much data on this page. Nothing was stored.',
  noRate: 'The app has no exchange rate yet. Wait a minute and click again.',
  busy: 'The app is saving the same listings right now. Try again.',
  mismatch: 'The app and the extension do not fit together. Start the app again first. Then open chrome://extensions and reload GE Deal Tracker there.',
  lost: 'The app stopped answering, so we do not know whether it was saved. Click the extension again: it shows what is new.',
  found: 'Listings found: {n}',
  nothing: 'There is nothing to save',
  notStored: 'Nothing is stored yet. Compare the prices with the page.',
  tooMany: 'The first {n} can be saved at once.',
  counts: 'New: {added}. Price changed: {changed}. Unchanged: {same}.',
  siteTitle: 'Title on the site: {title}',
  floor: 'floor {floor}/{floors}',
  km: '{km} km',
  before: 'was {price}',
  noPriceBefore: 'had no price',
  savedAs: 'saved as {price}',
  skipped: 'Left out: {n}',
  notInList: '{n}: not part of the results, probably advertisements. If they belong to your search, press F5 and click again',
  reload: '{n}: the page shows something different from what it loaded. Press F5 and click again',
  noPrice: '{n}: no price',
  severalPrices: '{n}: two or more prices',
  unclearPrice: '{n}: the price is not clear',
  rate: '{n}: the price is per month or day',
  notForSale: '{n}: not for sale',
  unknownModel: '{n}: we do not know this model',
  otherLanguage: '{n}: the site is in another language. Switch it to Georgian',
  unreadable: '{n}: we could not read it',
  leftOut: 'Titles on the site: {titles}',
  question: 'Did you sort or filter this page by price or discount?',
  yes: 'Yes',
  no: 'No',
  detected: 'We see that this page is sorted or filtered by price.',
  priceNote: 'We will say which of them are cheap. They do not change the normal price. For that, also save a page that is not sorted by price.',
  priceNoteSome: 'We will say which of them are cheap. Already counted for the normal price: {n}. They were on an earlier page that was not sorted by price.',
  wrong: 'I answered wrong: it was sorted or filtered by price',
  wrongBefore: 'I answered wrong before: that page was sorted by price too ({n})',
  wrongNote: 'Then these listings do not count for the normal price any more. They stay saved.',
  takenBack: 'Corrected. The app calculates again. That takes a few seconds.',
  stillCount: 'This save is corrected. From an earlier save, {n} still count for the normal price. Was that page sorted or filtered by price too? Then correct that save as well.',
  wrongEarlier: 'Yes, correct the earlier save too ({n})',
  forSale: 'Save only things that are for sale. The list on myauto.ge does not show whether they are.',
  save: 'Save ({n})',
  saved: 'Saved: {n}',
  advice: 'In a few seconds the app says whether the prices are good.',
  open: 'Open the app',
  // One product of a shop
  forbidden: 'The rules of this site do not allow it, so we did not read the page.',
  refusedUs: 'This site refused our program, so we did not read the page.',
  onlySecondHand: 'This site has second-hand things. We cannot save it from here.',
  typeIt: 'You can type the price yourself. That works for everything.',
  type: 'Type a price',
  noProduct: 'We found no product with a price on this page. Open the page of one product, press F5 and try again.',
  severalProducts: 'This page has several products. Open the page of one of them.',
  noProductPrice: 'The page does not say a price in a form that we can read.',
  twoPrices: 'The page says two different prices, and we cannot know which one is right.',
  otherCurrency: 'The price is not in GEL.',
  used: 'This looks second-hand.',
  notVisible: 'The price in the data of the page is not the main price that stands on it. Press F5 and try once more.',
  notKept: 'The app does not keep prices of such goods.',
  notAnswered: 'Choose the kind, and say what the price is for.',
  rulesNotSeen: 'Look at the rules of this shop first.',
  productNotStored: 'Nothing is stored yet. Compare it with the page.',
  shop: 'Shop',
  brand: 'Brand',
  size: 'Size',
  barcode: 'Barcode',
  makerCode: 'Code of the maker',
  privateUse: 'The rules of this shop allow it for your own shopping only.',
  kind: 'Kind',
  priceFor: 'The price is for',
  choose: 'Choose',
  piece: 'One piece',
  kg: '1 kg',
  litre: '1 litre',
  m2: '1 m²',
  set: 'A set',
  rulesSeen: 'I looked at the rules of this shop. They do not forbid it.',
  openShop: 'Open the shop',
  saveOne: 'Save',
  savedOne: 'Saved',
  keeps: 'We do not look at this page again. After 7 days it is an old price. Save it again when you are there.',
  wrongSave: 'Is something wrong? You can delete this price on the page of the product.',
  openProduct: 'See it in the app',
  track: 'Track this price',
  notTracked: 'The price is saved, but it is not tracked. Open it in the app and track it there.',
  tracked: 'Tracked. It is in "My list" in the app.',
}

/** The answer and its reason, in the words of the app (web/src/i18n/en.ts). */
const VERDICTS = {
  goodPrice: 'Good price', checkFirst: 'Check it first', cheaperElsewhere: 'Cheaper elsewhere', lowestSeen: 'Lowest price we have seen', aboveUsual: 'Above its usual price', normal: 'Normal price', tooEarly: 'Too early to say',
}
const FACTS = {
  checkShop: '{pct} less than at {shop} ({price}). Is it the same thing and the same size?',
  checkUsual: '{pct} below its usual price of {price}. Is it the same thing and the same size?',
  checkEarlier: '{pct} less than the {price} that pricechek.ge saw before. Is it the same thing and the same size?',
  cheaperAt: '{shop} asks {price}, that is {pct} less',
  belowUsual: '{pct} below its usual price of {price}, from {n} days',
  belowShops: '{pct} below the middle of {n} other shops ({price})',
  usual: 'Its usual price is {price}, from {n} days',
  lowestSeen: '{pct} below the reduced price of {price} that it had for {n} days',
  sinceDay: 'We have known this price since {day}',
  alreadyReduced: 'It was already reduced when we began on {day}',
  cheapestOf: 'Cheapest of {n} shops, the next one asks {price}',
  unitBelowKind: 'Per {unit} {pct} less than the middle of {n} of this kind',
  sawFall: 'We saw it fall: {price} until {day}',
  raisedBefore: 'It was raised to {price} for some days, until {day}. It is not below its usual price now',
  shopSays: 'The shop says it was {price} (−{pct})',
  doubtfulOther: '{shop} asks {price}. Check it first: is it the same thing?',
  farFromKind: 'Far from others of its kind (middle price {price}). Check it first: it may be another thing or a wrong price.',
  farFromKindUnit: 'Far from others of its kind (middle price {price} per {unit}). Check it first: it may be another thing or a wrong price.',
}

/** Why the app cannot save a page of a shop, and the text for it. */
const SHOP_PROBLEMS = {
  forbidden: 'forbidden', refused: 'refusedUs', secondHand: 'onlySecondHand', noProduct: 'noProduct', severalProducts: 'severalProducts', noPrice: 'noProductPrice', severalPrices: 'twoPrices',
  otherCurrency: 'otherCurrency', used: 'used', notVisible: 'notVisible', notKept: 'notKept', notAnswered: 'notAnswered', rulesNotSeen: 'rulesNotSeen',
}

/** Draws what is shown now. Called again when something changed. */
let view = () => [element('p', t('reading'))]

const t = (key, values) => fill(TEXTS[key], values)

function fill(text, values = {}) {
  return text.replace(/\{(\w+)\}/g, (_, name) => values[name])
}

function element(tag, text = '', properties = {}, children = []) {
  const result = Object.assign(document.createElement(tag), properties)
  if (text) result.textContent = text
  result.append(...children)
  return result
}

function show(next) {
  view = next
  document.getElementById('main').replaceChildren(...view())
}

const message = (title, ...texts) => () => [element('h1', t(title)), ...texts.map((text) => element('p', t(text)))]

show(view)
void safely(start)

/** An answer that this window does not understand comes from another version of the app. It must not look as if something is still going on. */
function safely(work) {
  return work().catch(() => show(message('failed', 'mismatch')))
}

async function start() {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true })
  if (!isSite(tab?.url)) {
    if (isPublic(tab?.url)) return startShop(tab)
    return show(() => [element('h1', t('otherSite')), element('p', t('otherSiteText')), element('ul', '', {}, SITES.map((site) => element('li', site)))])
  }
  const page = await read(tab, 'page.js')
  if (!page?.items.length) {
    const links = page?.links ?? []
    return show(() => [
      element('h1', t('notRead')),
      element('p', t('notReadText')),
      ...(links.length > 0 ? [element('p', t('notReadLinks'), { className: 'small muted' }), element('ul', '', { className: 'small muted' }, links.map((link) => element('li', link)))] : []),
    ])
  }
  if (!(page.age <= MAX_AGE)) return show(message('oldPage', 'oldPageText'))
  const items = page.items.slice(0, MAX_LISTINGS)
  const body = { url: page.url, store: false, pricePage: null, items }
  const preview = await send('/api/page-imports', body)
  if (!preview) return
  showPreview(body, preview, page.items.length > items.length)
  await keepFolder()
}

async function keepFolder() {
  const status = await fetch(`${APP}/api/status`).then((x) => x.json()).catch(() => null)
  if (status?.extensionFolder) localStorage.setItem(FOLDER, status.extensionFolder.replace(/[\\/]extension[\\/]?$/, ''))
}

/** Null: the tab was closed, or Chrome does not allow it here. */
async function read(tab, file) {
  try {
    const [injected] = await chrome.scripting.executeScript({ target: { tabId: tab.id }, files: [file] })
    return injected.result
  } catch {
    return null
  }
}

function isSite(address) {
  try {
    const { protocol, hostname, port } = new URL(address)
    return protocol === 'https:' && port === '' && SITES.some((site) => hostname === site || hostname.endsWith(`.${site}`))
  } catch {
    return false
  }
}

/** The address of a website. The app checks it again. */
function isPublic(address) {
  try {
    const { protocol, hostname, port } = new URL(address)
    return protocol === 'https:' && port === '' && /\.[a-z][a-z0-9-]+$/i.test(hostname)
  } catch {
    return false
  }
}

/** Null: it did not work, and the window says why. */
async function send(path, body, isChange = false) {
  let response
  try {
    response = await fetch(APP + path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
    if (response.ok) return await response.json()
  } catch {
    show(isChange ? message('failed', 'lost') : () => [...message('appOff', 'appOffText')(), ...(localStorage.getItem(FOLDER) ? [element('code', `cd "${localStorage.getItem(FOLDER)}"`)] : []), element('code', START)])
    return null
  }
  const code = response.status === 409 || response.status === 400 ? (await response.json().catch(() => ({}))).code : null
  if (Object.hasOwn(SHOP_PROBLEMS, code ?? '')) show(noShopPage(SHOP_PROBLEMS[code]))
  else if (response.status === 403) show(message('refused', 'refusedText'))
  else show(message('failed', response.status === 413 ? 'tooBig' : code === 'noRate' || code === 'busy' ? code : 'failedText'))
  return null
}

function showPreview(body, answer, isCut) {
  let pricePage = answer.pricePageDetected ? true : null
  let saving = false
  const count = answer.listings.length
  show(() => {
    if (count === 0) return [element('h1', t('nothing')), ...skipped(answer, body)]
    const save = element('button', t(saving ? 'saving' : 'save', { n: count }), { type: 'button', className: 'primary', disabled: saving || pricePage === null })
    const note = priceNote(answer, !pricePage)
    const answerQuestion = (value) => {
      pricePage = value
      note.hidden = !value
      save.disabled = false
    }
    save.addEventListener('click', () => safely(async () => {
      saving = true
      show(view)
      const saved = await send('/api/page-imports', { ...body, store: true, pricePage }, true)
      if (saved) showSaved(body, saved)
    }))
    return [
      element('h1', t('found', { n: count })),
      element('p', t('notStored')),
      ...(isCut ? [element('p', t('tooMany', { n: MAX_LISTINGS }), { className: 'warn' })] : []),
      ...(answer.sourceCode === 'myauto' ? [element('p', t('forSale'), { className: 'small' })] : []),
      ...skipped(answer, body),
      ...listings(answer, body),
      element('footer', '', {}, [answer.pricePageDetected ? element('p', t('detected')) : question(pricePage, answerQuestion), note, save]),
    ]
  })
}

/** Nothing is preselected: a wrong answer would make the normal price wrong. */
function question(value, onChange) {
  const choice = (key, choiceValue) => {
    const input = element('input', '', { type: 'radio', name: 'pricePage', checked: value === choiceValue })
    input.addEventListener('change', () => onChange(choiceValue))
    return element('label', '', {}, [input, t(key)])
  }
  return element('fieldset', '', {}, [element('legend', t('question')), element('div', '', { className: 'choice' }, [choice('yes', true), choice('no', false)])])
}

/** After "No" the customer can take the answer back, now or when one of these listings is saved again. */
function showSaved(body, answer, isTakenBack = false) {
  const wrong = answer.listings.map((item) => item.counts).filter((x) => x.savedAt !== null)
  let sending = false
  show(() => {
    const again = isTakenBack && wrong.length > 0
    const button = element('button', t(again ? 'wrongEarlier' : answer.pricePage ? 'wrongBefore' : 'wrong', { n: wrong.length }), { type: 'button', className: 'link', disabled: sending })
    button.addEventListener('click', () => safely(async () => {
      sending = true
      show(view)
      const now = await send('/api/page-imports/take-back', { url: body.url, items: wrong.map((x) => ({ id: x.externalId, savedAt: x.savedAt })) }, true)
      if (!now) return
      const counts = new Map(now.map((x) => [x.externalId, x]))
      showSaved(body, { ...answer, pricePage: true, listings: answer.listings.map((item) => ({ ...item, counts: counts.get(item.externalId) ?? item.counts })) }, true)
    }))
    return [
      element('h1', t('saved', { n: answer.listings.length })),
      element('p', t(again ? 'stillCount' : isTakenBack ? 'takenBack' : 'advice', { n: wrong.length })),
      ...(answer.pricePage && !again ? [priceNote(answer)] : []),
      ...(wrong.length > 0 ? [element('p', '', {}, [button]), element('p', t('wrongNote'), { className: 'small muted' })] : []),
      element('p', '', {}, [link(t('open'), '/')]),
      ...skipped(answer, body),
      ...listings(answer, body),
    ]
  })
}

/** Some of the listings can count for the normal price from before. */
function priceNote(answer, hidden = false) {
  const n = answer.listings.filter((item) => item.counts.counts).length
  return element('p', t(n > 0 ? 'priceNoteSome' : 'priceNote', { n }), { className: 'small muted', hidden })
}

function listings({ listings: items, stored }, body) {
  const number = (state) => items.filter((item) => item.state === state).length
  return [
    ...(number('new') === items.length ? [] : [element('p', t('counts', { added: number('new'), changed: number('changed'), same: number('unchanged') }), { className: 'muted' })]),
    // Changed prices are what the customer wants to see.
    element('ul', '', { className: 'listings' }, items.toSorted((a, b) => Number(b.state === 'changed') - Number(a.state === 'changed')).map((item) => {
      const source = body.items.find((x) => x.id === item.externalId)
      const onPage = pagePrice(item, source)
      return element('li', '', {}, [
        element('strong', onPage ?? money(item.price, item.currency), { className: 'price' }),
        element('span', details(source, item.name), { className: 'details' }),
        stored && item.id !== null ? link(item.name, `/listings/${item.id}`) : element('span', item.name, { className: 'title' }),
        ...(onPage ? [element('span', t('savedAs', { price: money(item.price, item.currency) }), { className: 'note' })] : []),
        ...(item.state === 'changed' ? [element('span', item.oldPrice === null ? t('noPriceBefore') : t('before', { price: money(item.oldPrice, item.oldCurrency) }), { className: 'note changed' })] : []),
        ...(item.name === item.title || isHome(item.name) ? [] : [element('span', t('siteTitle', { title: item.title }), { className: 'site' })]),
      ])
    })),
  ]
}

/** The app keeps the price in the currency it knows. The customer compares with the page, so the price of the page comes first. */
function pagePrice(item, source) {
  const shown = source?.shown.filter((x) => x.amount !== null && x.per === null) ?? []
  return shown.length === 0 || shown.some((x) => x.currency === item.currency) ? null : money(shown[0].amount, shown[0].currency)
}

/** "2-room flat, 61 m², Vake" says enough. Everything else is found on the page by its title there. */
const isHome = (name) => name.includes('m²')

/** What tells two flats or cars with the same name apart. */
function details(source, name = '') {
  const { data, facts } = source ?? {}
  const [area, floor, floors] = [data?.totalArea ?? data?.area, data?.floorNumber ?? data?.floor, data?.totalAmountOfFloor ?? data?.total_floors]
  const km = facts?.mileage ?? data?.mileageFromOdometer?.value
  return [area && !isHome(name) && `${area} m²`, floor && floors && t('floor', { floor, floors }), km && t('km', { km: Number(km).toLocaleString('en-US') })].filter(Boolean).join(', ')
}

function skipped({ skipped: reasons, listings: kept }, body) {
  const rows = Object.entries(reasons)
  if (rows.length === 0) return []
  // Homes have the same few titles, so their area and floor are there too.
  const titles = [...new Set(body.items.filter((x) => !kept.some((item) => item.externalId === x.id)).flatMap((x) => {
    const title = x.facts?.title ?? x.data?.title ?? x.data?.dynamic_title ?? x.data?.name
    return title ? [[title, details(x)].filter(Boolean).join(', ')] : []
  }))]
  // Advertisements are on every page. Everything else the customer should see at once.
  const isUsual = kept.length > 0 && rows.every(([reason]) => reason === 'notInList')
  return [
    element('details', '', { open: !isUsual }, [
      element('summary', t('skipped', { n: rows.reduce((sum, [, n]) => sum + n, 0) }), { className: isUsual ? 'muted' : 'warn' }),
      element('ul', '', { className: 'small' }, rows.map(([reason, n]) => element('li', t(reason in TEXTS ? reason : 'unreadable', { n })))),
      ...(titles.length > 0 ? [element('p', t('leftOut', { titles: titles.join('; ') }), { className: 'small muted long' })] : []),
    ]),
  ]
}

function link(text, path) {
  return element('a', text, { href: APP + path, target: '_blank', rel: 'noreferrer', className: 'title' })
}

/** As in the app: "$120,000", "9,320 ₾", "100 EUR". */
function money(amount, currency) {
  const text = amount.toLocaleString('en-US', { maximumFractionDigits: 2 })
  return currency === 'USD' ? `$${text}` : `${text} ${currency === 'GEL' ? '₾' : currency}`
}

// ---- one product of a shop ----

async function startShop(tab) {
  const rules = await fetch(RULES).then((x) => x.json())
  const { hostname, origin } = new URL(tab.url)
  const problem = ['forbidden', 'refused', 'secondHand'].find((rule) => rules[rule].some((host) => hostname === host || hostname.endsWith(`.${host}`)))
  if (problem) return show(noShopPage(SHOP_PROBLEMS[problem])) // the page is not read
  const page = await read(tab, 'shop-page.js')
  if (!page) return show(noShopPage('noProduct'))
  if (!(page.age <= MAX_AGE)) return show(message('oldPage', 'oldPageText'))
  const { url, items, meta, shown } = page
  const body = { url, store: false, items, meta, shown, kindCode: null, priceFor: null, rulesSeen: false }
  const found = await send('/api/page-imports/shop', body)
  if (!found) return
  const { kinds, shops } = await fetch(`${APP}/api/shops`).then((x) => x.json())
  showProduct(body, found, kinds, shops, origin)
  await keepFolder()
}

const noShopPage = (key) => () => [...message('otherSite', key)(), ...(key === 'onlySecondHand' ? [] : [element('p', t('typeIt')), element('p', '', {}, [link(t('type'), '/shops/add')])])]

function showProduct(body, found, kinds, shops, origin) {
  const answers = { kindCode: found.kindCode, priceFor: found.priceFor, rulesSeen: false }
  const isReady = () => Boolean(answers.kindCode && answers.priceFor && (answers.rulesSeen || !found.newShop))
  let saving = false
  show(() => {
    const save = element('button', t(saving ? 'saving' : 'saveOne'), { type: 'button', className: 'primary', disabled: saving || !isReady() })
    const set = (change) => {
      Object.assign(answers, change)
      save.disabled = !isReady()
    }
    save.addEventListener('click', () => safely(async () => {
      saving = true
      show(view)
      const input = { ...body, ...answers, store: true }
      const saved = await send('/api/page-imports/shop', input, true)
      if (saved) showSavedProduct(input, saved, await verdictOf(saved, shops))
    }))
    const groups = kinds.filter((kind) => kind.parent === null).map((top) => element('optgroup', '', { label: top.name }, below(kinds, top).map((kind) => option(kind.code, kind.name))))
    const amounts = ['piece', 'kg', 'litre', 'm2', 'set'].map((code) => option(code, t(code)))
    return [
      ...product(found),
      element('p', t('productNotStored')),
      ...(found.privateUse ? [element('p', t('privateUse'), { className: 'small warn' })] : []),
      element('div', '', { className: 'fields' }, [
        choice('kind', groups, answers.kindCode, (kindCode) => set({ kindCode })),
        choice('priceFor', answers.priceFor ? amounts : [option('', t('choose')), ...amounts], answers.priceFor, (priceFor) => set({ priceFor: priceFor || null })),
      ]),
      element('footer', '', {}, [...(found.newShop ? [rulesQuestion(answers.rulesSeen, origin, (rulesSeen) => set({ rulesSeen }))] : []), save]),
    ]
  })
}

/** As in the app: "3.50 ₾", "21 ₾". */
function shopPrice(amount) {
  return `${amount.toLocaleString('en-US', { minimumFractionDigits: Number.isInteger(amount) ? 0 : 2, maximumFractionDigits: 2 })} ₾`
}

/** A kind and everything below it. */
function below(kinds, kind) {
  return [kind, ...kinds.filter((x) => x.parent === kind.code).flatMap((x) => below(kinds, x))]
}

const option = (value, text) => element('option', text, { value })

function choice(key, options, value, onChange) {
  const select = element('select', '', {}, options)
  select.value = value ?? ''
  select.addEventListener('change', () => onChange(select.value))
  return element('label', '', { className: 'field' }, [element('span', t(key)), select])
}

function rulesQuestion(checked, origin, onChange) {
  const input = element('input', '', { type: 'checkbox', checked })
  input.addEventListener('change', () => onChange(input.checked))
  return element('div', '', { className: 'rules' }, [
    element('label', '', { className: 'check' }, [input, element('span', t('rulesSeen'))]),
    element('a', t('openShop'), { href: origin, target: '_blank', rel: 'noreferrer' }),
  ])
}

/** What the app understood, so that the customer can compare it with the page. */
function product(found) {
  const facts = [
    ['shop', found.shopName], ['brand', found.brand], ['size', found.sizeAmount && `${found.sizeAmount} ${({ m2: 'm²', piece: 'pieces' })[found.sizeUnit] ?? found.sizeUnit}`],
    ['barcode', found.barcode], ['makerCode', found.makerCode],
  ].filter(([, value]) => value)
  return [
    element('h1', found.name),
    element('p', shopPrice(found.price), { className: 'price main' }),
    ...(found.title === found.name ? [] : [element('p', t('siteTitle', { title: found.title }), { className: 'small muted long' })]),
    element('dl', '', { className: 'small' }, facts.flatMap(([key, value]) => [element('dt', t(key)), element('dd', value)])),
  ]
}

/** "Is it a good price?", answered at once. Empty when the app does not say it: the price is saved all the same. */
async function verdictOf(saved, shops) {
  const page = await fetch(`${APP}/api/shops/products/${saved.productId}`).then((x) => x.json()).catch(() => null)
  const price = page?.prices?.find((x) => x.place === 'saved' && x.shopName === saved.shopName && x.price === saved.price)
  if (!price || !Object.hasOwn(VERDICTS, price.verdict ?? '')) return []
  return [element('p', VERDICTS[price.verdict], { className: 'verdict' }), ...price.facts.filter((x) => Object.hasOwn(FACTS, x.code)).map((x) => element('p', reason(x, price, shops)))]
}

function reason(fact, price, shops) {
  return fill(FACTS[fact.code === 'farFromKind' && fact.unit ? 'farFromKindUnit' : fact.code], {
    price: fact.price === null ? '' : shopPrice(fact.price),
    pct: `${Math.round(fact.percent ?? 0)}%`,
    n: fact.count,
    day: fact.day && new Date(fact.day).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' }),
    shop: shops.find((x) => x.code === fact.shop)?.name ?? fact.shop,
    unit: { l: 'litre', kg: 'kilo', m2: 'm²' }[fact.unit ?? price.unit] ?? 'piece',
  })
}

/** Tracking sends the same page once more. The app keeps one price of a day, so nothing is stored twice. */
function showSavedProduct(input, saved, verdict) {
  let tracking = false
  let tracked = null
  const draw = () => {
    const track = element('button', t('track'), { type: 'button', className: 'primary', disabled: tracking })
    track.addEventListener('click', () => safely(async () => {
      tracking = true
      show(view)
      tracked = Boolean(await send('/api/page-imports/shop', { ...input, track: true }, true))
      show(draw) // also after a problem: the price is saved all the same
    }))
    return [
      element('h1', t('savedOne')),
      element('p', `${saved.name}, ${shopPrice(saved.price)}`),
      ...verdict,
      tracked === null ? element('p', '', {}, [track]) : element('p', t(tracked ? 'tracked' : 'notTracked'), { role: 'status' }),
      element('p', '', {}, [link(t('openProduct'), `/shops/products/${saved.productId}`)]),
      element('p', t('keeps'), { className: 'small muted' }),
      element('p', t('wrongSave'), { className: 'small muted' }),
    ]
  }
  show(draw)
}
