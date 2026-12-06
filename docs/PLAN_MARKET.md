# The whole market: find any product, know what is missing, find niches
> Plan of 2026-12-04. Parts A, B, C and D are built and not upgraded (2026-12-05). It is built directly after the three parts of [PLAN_0.8.md](PLAN_0.8.md) and goes into the same version, before anything is upgraded. Where the two differ, this one decides. What was built differently stands in [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), sections 23 to 26.
> Data: [research/market.md](research/market.md) has the numbers and the verdict of each site. The long document (`MARKET.md`), the wishes (`WISHES.md`) and the complete records (`sites.json`) are in `%USERPROFILE%/ge-deal-tools/whole-market/`. Numbers called "measured" were measured for this plan on a throwaway database or on the stored samples. No site was asked.
> Prices in sketches and examples show the form, unless a source is named.

## 1. In short
1. **One search for any product**: new, opened, used, ads, typed. Kinds that are fine enough, and the facts people choose by as filters.
2. **Facts come from a data file.** A new kind or a new fact needs no code.
3. **Shops come from a data file.** Two readers (JSON and HTML), a ready setting for each shop system, one row for each shop.
4. **Honest coverage** under each result: who is in it, how fresh, who cannot be in it and why, and one click to search there.
5. **Niche finder** inside "Buy to resell".
6. **A page for 300 sources**, and "add a shop by its address".

**What the customer gets, and when** (computed from the records, 8 sites side by side, PC on). Part A must bring 165 shops, and 151 of them are on at delivery (3.4). The last column needs all rows, and a yes to D1 and D2:

| When | The 151 shops: complete | Goods | All 286: complete | Goods |
|---|---|---|---|---|
| after about 15 minutes of reading | 112 | 69,000 | 160 | 77,000 |
| end of day 1 (45 minutes of reading, with all shops 2 hours) | 119 | 144,000 | 196 | 238,000 |
| day 3 | 138 | 209,000 | 241 | 402,000 |
| day 5 | 150 | 235,000 | 279 | 505,000 |
| day 17 | 151 | 264,000 | 284 | 648,000 |
| day 42 | 151 | 264,000 | 286 | 819,000, with imart.ge and primeshop.ge |

Goods are the numbers of the records, with sold-out ones. 300,400 of the 819,000 are the two giants, about 120,000 are ads and auction lots. All rows built and no decision made: 245 shops, 427,000 goods. ee.ge and zoommer.ge do not say how many goods they have, so they add shops here and no goods. pc.ge counts on the left only with its phones and laptops (about 1,500 goods, taken as 100 pages). Where a record has no number of requests, 20 goods a page or 100 pages were taken.

**What it can never be.** The largest places for used goods, cars, car parts and tyres (mymarket, myauto, myparts, Tegeta) refuse programs. Facebook, markets and phone sales are not in any list. The app therefore says "23 of 41 sellers that we know", and never "every".

## 2. What the code can do today, and what must change
Looked up in the code on 2026-12-04, after part 2 of 0.8.

| Today | With 300 sites and 500,000 goods | Decision |
|---|---|---|
| `SourceCodes.Shops`, `ShopReader.Sites` and the seeder name 13 shops in code | Each new shop would be code | Rows in `shop-sites.json` (3.1). The 13 readers stay as they are |
| `JobRunner` does one job after the other, so one site at a time | Day 1 would need 15 hours | `ShopLanes`: 8 sites side by side (4.2) |
| `ShopReader.LoadAsync` loads all sites and lists after each page | 300 sites after each of 3,500 pages | Once for each run of a site |
| `GetPricesAsync`, `GetHomeAsync`, ideas and suggestions load products with items into memory and filter there | Hundreds of megabytes for each click | A table `finds`, one row for each product, asked by SQL (6.2) |
| `ShopSuggest` keeps all products in memory | The same | Only words, brands and kinds. Products come from `finds` |
| `RecalculateAsync(null)` judges everything once a day | Many minutes a day | Only what was read, and what becomes old or ends today (4.5) |
| `ApplyAsync` asks several questions for each card, one at a time under one lock | The lock would be the narrow place of all sites | All keys of a page in one question. Goal: 100 cards in 0.5 s (4.4) |
| `NameKey` needs a size | Phones, TVs and tools never join by name | `fact_key` (5.3) |
| A shop without a unit is left out (tiles at Gorgia) | Goods could not be found | Shown as "unit not said", never compared |
| Kinds below `used` are copies of other kinds | A search for phones must show both | `condition` on the item, the group `used` is dropped. `UsedGoods`, `ResellIdeas.FindAsync` (`Kind.Used`), `ShopVerdicts` and the used line of `ShopViewService` must then ask `condition` (part B). The real database has no such goods yet |
| The code takes every price as GEL | Euro, dollars and roubles would be compared as GEL | Currency is proved or converted (3.3, 2) |
| 147 kinds with words in English and Georgian | **Measured: 52% of 1,051 titles from 200 shops get a kind** (title or category of the site, rules of `ShopKinds` copied into a script). Whether each is right was not checked | More kinds, more words, also Russian, and a correction by the customer (5.2) |

`SiteClient` gets two things, and no second client stands beside it: a check of the address at the connection, and the budget of a look (both 3.5). Not changed: `Robots`, refusal stops a source, `source_usage`, how periods of a price are kept, what a round proves, verdicts, My list, purchases.

## 3. Sources from a data file
### 3.1 One row for one shop
`src/GeDeals.Core/Shops/shop-sites.json`, embedded like `shop-kinds.json`:
```json
{ "host": "kubiki.ge", "name": "Kubiki", "system": "woo", "pause": 10, "pages": 12, "sells": ["toys"], "kind": "construction-sets",
  "code": { "from": "sku", "strip": "^LEGO-", "is": "maker" }, "terms": "https://kubiki.ge/terms_and_conditions/", "looked": "2026-12-04" },
{ "host": "www.protools.ge", "name": "Protools", "system": "html", "pages": 424, "sells": ["tools-building"],
  "lists": [{ "path": "/ka/products?page={n}" }],
  "card": "div.product-card", "link": "a[href^='/ka/']", "price": "span.tabular-nums", "old": ".line-through" }
```
| Field | Meaning |
|---|---|
| `host`, `name`, `system` | The host is also the code of the source and of the shop, unless `shops.url` has this host already (Zoommer, Kontakt, Agrohub) |
| `lists` | Paths with `{n}`. Missing: the one of the system. `from`, `last`, `kind`, `every` for one list |
| `card, id, title, link, price, old, stock, brand, category, next` | Where a value stands: a CSS selector with an optional `@attribute`, or a path in JSON. Only what differs from the system. `price` may be a list of places: the first one with an amount above 0 counts (satevzao.ge: `salePrice`, then `price`) |
| `attributes` | Where names and values of short fields stand (acoustic.ge: the pairs in `product_data_features_update_*`). WooCommerce has them in `attributes[]` |
| `sells` | Groups of kinds that this shop has. Words of a title are looked for only there. It takes the place of the dictionary `Groups` in `ShopKinds` |
| `kind` | Where its goods go when nothing better is known. Often the group, for a book shop `books` |
| `code` | What its code is: `maker`, `barcode`, `isbn`, `own` (default, joins nothing). With `strip` |
| `condition` | `new` (default, only for shops that sell nothing else), `opened`, `used`, `ad`, `auction`, `notSaid`, or `attribute`: the shop says it for each thing, and **a thing without it is `notSaid`, never new** (gamers.ge, acoustic.ge, gstore.ge, mylaptop.ge). An attribute that says the condition is read in **every** shop (3.3, 8). This field only says what is true without one. Also for one list: at myline.ge phones, tablets, laptops and watches are `notSaid`, TVs and appliances new; at ispace.ge the list `open-box` is `opened` |
| `copy` | How a shop marks copies, where the words of 3.3, 8 are not enough. corners.ge: attribute `თამაშის ხარისხი`, original is only `ორიგინალი`, every other value is a copy, a missing one is `notSaid`. ciel.ge: the category `რეპლიკა სუნამოები`, or `inspired` in a choice |
| `variants` | `true`: the variants have a list of their own, with a price for each one (3.3, 5) |
| `currency` | `GEL`: the record proves it, although the data has no code or sign (gamatech, adashop, geohub, interiorismo …). `EUR`, `USD`: bellemaison.ge, myautohome.ge. Missing: each price must say it (3.3, 2). `gel`: where the GEL price stands beside another one (denim.ge: in `price_html`; yarmarka.ge: `.price-alt`) |
| `days` | Days of a round, when the next one begins at once (4.1) |
| `unit` | `said:<selector>`, or `m2, m, kg` for named categories |
| `drop` | Rows that are none: goods in three languages (brickline.ge), "test product", wanted ads |
| `traps` | `lowestOfVariants`, `zeroIsNoPrice` (always on), `decimals`, `lowerIsPrice` (of two amounts above 0 the lower one is the price and the higher one the crossed-out price; all Wix shops) |
| `evidence` | `false`: shown, but never a reason or a reference. For shops whose originals are in doubt in the records, where the site itself works out the GEL price (buyauto.ge, perhaps denim.ge), and gadget.ge, whose list goes back for years and never says what is sold out |
| `lane` | Sites with the same word are never read at the same time. All Shopify shops have `shopify` |
| `pause, pages, terms, looked, off` | Seconds, pages of a round, the rules, the day somebody looked, and why it starts switched off |

A wrong file stops the tests, never the app: a row that cannot be read is left out, and the sources page says so.
### 3.2 Two readers
`ShopSystemConnector : IShopConnector` is made from a row. It turns a page into `ShopDraft`s, and everything after that is the code of today.

- **`JsonGoods`**: a JSON answer, or JSON inside of a page (`__NEXT_DATA__`, joined `self.__next_f` texts, a named script). One mapping of paths.
- **`HtmlGoods`**: cards by selector. It needs a real HTML parser. **One new package: AngleSharp**, only in `GeDeals.Collectors`. This is an exception from "no new packages" in 0.8: patterns for 100 different themes by hand would be more code and more wrong prices. Take the newest stable version and write it into the file.

| System | Reader | Ready setting | Shops that can be read |
|---|---|---|---|
| `woo` | JSON | `/wp-json/wc/store/v1/products?per_page=100&page={n}`, end from `x-wp-totalpages`, price by `currency_minor_unit` **of each answer** | 106 |
| `woo-html` | HTML | `li.product`, `ins` before `del` | 9 |
| `cs-cart` | HTML | `.ut2-gl__item`, `#sec_discounted_price_*`, whole list or categories | 30 |
| `next` | JSON | Only the mapping is in the row | 32 |
| `shopify` | JSON | `/products.json?limit=250&page={n}`, one line for each price of a variant | 12, off until decision D1 |
| `wix` | JSON | One page with a number above the last one holds all. Fewer goods than its total: the list is cut. `lowerIsPrice` | 4 |
| `opencart`, `nop` | HTML | The cards of both systems | 7 and 3 |
| `html` | HTML | Everything in the row | 70 and about 13 others |

**Limits of a program in a data file.** A row has no code, no loop and no conditions. What needs them gets a small class. In part A two: one for gamatech, and one for ee.ge and zoommer.ge, which have the same form and whose pages name their categories (`ShopPage.NewLists` exists for this). With the later rows: baristo and royalmedical (the class of gamatech), and eauction.ge (its address is coded). Nothing else.

**A card without a price is no error.** In the samples 28 of 682 WooCommerce goods have the price 0, at klg.ge 5 of 16, and many ads say "by agreement". A card that was understood (number, title, link) but has no usable price is handed over as a draft with price 0 and is **not** counted in `ShopPage.Skipped`. `ShopIngestor.StoreAsync` then does the right thing already: `SeenAt` moves, no price is stored, an unknown thing is not created. One addition there: a known thing that says "sold out" on such a card gets this stock (sign O needs it). `Skipped` is only for cards that could not be understood, because `ShopReader` throws a page away when they are more than half, and one of them ends the proof of the round.

**Never taken**, also when it is in the answer: pictures, descriptions, names, phones, messages, user numbers. `ShopDraft` has no field for them. Titles of ads go through `PhoneNumbers.RedactAll`, as with saved pages.
### 3.3 Traps that the reader knows for all shops
1. 0, empty, "ask for the price", "soon": no price. The card counts as seen (3.2).
2. **Currency, always on.** The code (`currency_code`, `priceCurrency`) or the sign beside the number decides. No code and no sign: only a row with `"currency": "GEL"` is believed, else there is no price. Another currency:
   - The GEL price stands beside it: that one is taken (`gel`). It is missing on a card: no price.
   - A single EUR or USD price: `asked` = 1,200 and `asked_in` = EUR are kept, and `shop_items.price` is worked out with the NBG rate of the day of each look (`ExchangeRates` has both already). `shop_prices` keeps the **asked** amount with its currency, so a change of the rate is no change of price. A crossed-out price in another currency is left out. The line says "about 3,700 ₾, converted from 1,200 €". Such a thing is never a reference, a reason, an idea or a niche. No rate stored: no price.
   - Anything else (roubles without GEL): no price.
3. A monthly rate beside the price is no price. Classes and words of it are in the settings of the systems.
4. `1.999 ₾` and `1,999` are 1999, and `9.90` is 9.9: a sign followed by exactly three digits is for thousands, except when `decimals` says otherwise. **`<sup>` is looked at before the tags go**, because `Cards.Text` would make 50,000 of `500<sup>00</sup>`. Exactly two digits in it are tetri, with or without a point (`9<sup>.90</sup>`, `1.250<sup>00</sup>` = 1,250.00; so at acoustic, netis, 4pets, comfo and primeshop). Exactly three are thousands (grandel.ge). `&zwj;` between digits is removed.
5. Goods with variants **whose prices differ**: `price_from` = true. Shown as "from 110 ₾". Never compared, no idea, no niche. WooCommerce: only when `prices.price_range` is there with two different amounts. 127 of the 682 goods have variants and 38 of them such a range: paradisi, myshoes, comode and size.ge have one price for all sizes, and that is a normal price. Other systems: only when the page says "from" or "-დან", or the variants in the data cost different amounts.
   - **`variants`**: the same open list with `&type=variation` gives every variant with its own price, 100 in a request (`parent`, `variation`, `prices`). Proven for aromati.ge (5,465 in 55 requests), surneli.ge (475 in 5) and camellia.ge (4 in 1), and only these rows have it at first. The parents are read first. A variant whose parent has two different prices becomes a thing of its own: title of the parent + `variation`, brand and category of the parent, facts from `variation`. Then the parent is not shown beside it. All other variants are skipped, so colours with one price make no doubles. win-win.ge also answers, but its 2,053 variants are colours and models, so its 21 requests are not spent.
   - otogeorgia.ge (batteries with or without exchange, oil cans) and rusagro.ge (sizes of packs) get it when somebody has opened that address once in the browser and it answers in the same way (14, D2). Until then they have "from" prices.
6. Metre, m², kilo, litre, set, box. A floor, tile, cable, hose or cloth without a said unit gets `PriceFor.NotSaid`.
7. Crossed-out prices are stored as words of the shop, as today.
8. **Condition, one rule for all shops.** It is read from an attribute named `Condition, pa_condition, მდგომარეობა, pa_mdgomareoba` or `состояние`, and from the title. When they differ, the first of this list counts:
   - **Copy**: `replica, რეპლიკა, реплика, (copy)`, and what the row says in `copy`. "Copy" only in brackets: copy paper is none, and `(Копировать)` at needshop.ge is a page that the shop doubled.
   - **Used**: `used, USED (A), like new, ახალივით, მეორადი, მეორადი/კარგი, ნახმარი, б/у`.
   - **Opened**: `open box, outlet, აუთლეტი, refurbished, tray, RMA` (at ee.ge `-RMA` stands in the code).
   - **New**: only when the whole value is `new, ახალი` or `новый`. Any other word in such an attribute is `notSaid`.

   Words of copies and used goods also count in the name of a category, except when the same category names new ones too. This matters: three of the five goods in the sample of gamers.ge are used, and no title says so.
9. **A whole page with wrong numbers**: when at least 10 known goods of a page have a new price and half of them changed by the same factor of 10 or 100, nothing of the page is stored. "The prices of this shop look wrong since today." The same when at least 10 known goods had a price at their last look and more than half of them have none now, or another currency: then the selector is wrong, and not the shop.
10. **Sizes**: WooCommerce names the sizes, but not which are there. `ShopItemSize.InStock` becomes `bool?`, null = not said. Names of the field in the samples: `ზომა, Size, size, Size | ზომა, Shoe Size, ფეხსაცმლის ზომა, აირჩიეთ ზომა`. The same names also mean a bed, a screen or millilitres, so they are sizes only in kinds of clothes and shoes. `36 ⅔` is 36.67 for searching and stays as it is for showing.
### 3.4 Which sites are in the first version
- **Must**, in part A, 165 rows with about 629,000 goods, the two giants included: `woo` 106, `cs-cart` 30, `wix` 4, and these **25 single rows**, chosen so that every shop of 4.3 and 12 is among them, or is read by 0.8 already: absecurity, newparts, interiorismo, bellemaison, geohub, bazariara, myjumanji, pet-me, outdoors, holst, myline, mobilecorner, gamatech, asbshop, protools, adashop, olma, bookland, autospot, moedani, and five for phones, TVs and computers, which would be weak without them:
  - **ee.ge**: 272 categories, phones, TVs (220) and laptops first. **ispace.ge**: the main lists, about 80 pages. **gadget.ge**: 170 pages, phones and what belongs to them.
  - **zoommer.ge**: the first 28 goods of each of 209 categories, because its second page repeats the first. The coverage says "in part", with the numbers: 28 of 460 phones.
  - **pc.ge**: the categories that its record names, `/phones`, `/laptops`, `/monitors`, `/components`, `/video-cards`, also "in part". Where one repeats another, the number of the product decides.
- **Built on 2026-12-05: 252 rows, 217 of them on.** Off are 23 of the 25 below (ulu and iapi have no row), 11 Shopify shops and shop69. The 34 hosts without a row stand with their reason in [research/market.md](research/market.md#can-be-read-but-no-row-34). The tables of this plan still count with the first 165.
- **Then rows without code**, by goods for a request: the others of `next`, `opencart`, `nop`, `html`. Each row comes with a test on its stored sample.
- **Rules not read completely: off at delivery. One rule for all sites**: when the record says that a linked page of terms or privacy was not read, or only a part of it, the row has `"off": "rules"`. Pages about delivery, payment and returns do not count. The same when the record leaves open what a sentence forbids. These are 25: **imart, primeshop, moedani, autospot, legkostore**, ulu, iapi, vlad, gmart, size, gravida, kenari, myshoes, goliati, axl, agro-trade, pinskdrev, baristo, elitlight, newlight, liva, **kontakt** (the sentence about copyright is not quoted, and "any material" would be a ban), **storex** (first half read), **myline** (protects an open list, "and other material", with a fine of 1,000 ₾; whether use is forbidden is not quoted), **aromati** (its page `/confidentiality/`). mireli.ge and supta.ge have a similar open list, but their records found no ban on copying data, so they are on. For moedani the document says only that there is a privacy page. The card has the link to the page and the three answers of 3.5, and "They do not forbid it" switches the site on. So each needs a few minutes of a person, best before the upgrade (D2). No program reads these pages before.
- **So 151 of the 165 are on at delivery.** Off are 13 of these 25 (moedani, autospot, size, myline, imart, newlight, gmart, liva, primeshop, myshoes, gravida, agro-trade, aromati), and shop69.
- **Also off, with the reason on the card** (on the row of Settings, Sites, since part D; "Switch on" for many at once leaves them out): Shopify (D1); ulu.ge has a second reason (it repeats ekalata, and the only rows seen are of Carrefour, which we may not use); shop69.ge (goods for adults, can be switched on); avtoxma.ge (no valid https); giordano.ge and wella.ge (one page for each product).
- **Last in the queue**, when they are on: imart.ge and primeshop.ge. So many goods speak for goods on order. The card says: "Probably much of it is ordered first."
- Hosts marked "forbidden", "refuses" and "only by hand" never get a reader. A test compares `shop-sites.json` with the census and with `extension/shop-rules.json`.
- **robots.txt again before the first page**, as `SiteClient` does it. If it forbids the path by now, the site stops with that reason.
- **Terms**: the address is in the row. It must be on the host of the shop (with or without `www`), and it is asked through `SiteClient` with the same robots.txt, pause and limit. Rules on another host are only opened by the customer. Once in 30 days the app reads that page and counts words about robots, programs, copying and personal use in three languages. **More of them than before: the site stops** until a person looked. No terms page: nothing to read.
### 3.5 Add a shop by its address
TECHNICAL_SHOPS.md, 20, decided against it, because nobody would look at the terms. Now the customer does, **before the app reads any goods**.
```
Add a shop      Address [ https://example-shop.ge/ ]   [Look]
1 Address       a public site, not one of those that forbid programs
2 robots.txt    read. It allows the list of products
3 Its rules     https://example-shop.ge/terms  [Open]     No sentence about programs or copying was found. Please read them yourself.
                ( ) I read them. They do not forbid programs, copying, or use that is not personal
                ( ) They forbid it      ( ) I am not sure                                        [Go on]
4 Shop system   WooCommerce, 430 goods in 5 pages
5 Preview       10 goods as we would store them, prices in GEL                  [These are wrong]
                What does it sell? [ Tools v ]   Codes are [ its own v ]   New or used [ Only new v ]   [Save]
```
1. `PublicAddress.Parse` (https, usual port, a name and no number). **Before any request** the host is looked up in the census and in `sources`: forbidden, refused, known as only by hand, or read already → the answer comes from there.
   **A look is a row in `sources` from the start**, because `SiteClient` asks only for a source that exists and is on, and keeps robots.txt in it. The code is the host without `www`, `enabled` is true, and `look` (jsonb) holds the step, what was found, and `asked`. While `look` is there, the source has no lists, and neither `ShopLanes` nor a job takes it. Save writes `reader_row` and empties `look`. A refusal, "They forbid it" and "not sure" switch the row off and leave it there: **these rows are the census of the customer**. They cannot be deleted, and not be switched on with others. "Not sure" can be answered again, a refusal stays. After a restart a look waits where it was, with what is left of its requests.
2. **Safe addresses for all sources, not only for this look.** The handler of the client `sites` (`CollectorsRegistration`) gets a `ConnectCallback` that asks for the addresses of the name, refuses it when one of them is private, local or reserved, and connects to exactly the address that was checked. `UseProxy = false`, so that it sees the real target. So a name that is moved to this PC or the home network after the shop was saved is refused as well. No redirect is followed, except once to the same name with or without `www`. GET, 10 MB, no cookies.
3. **At most 6 requests for the whole look, 5 seconds apart.** `SiteClient` counts each one in `look.asked` before it is sent, also robots.txt, a redirect and one that fails, and also over midnight. The second try after an error is not made in a look. A new look at the same host goes on with the same six for 30 days. The order: robots.txt, the start page, the rules, then the look **waits for the answer of the customer**. Only after "They do not forbid it" come the address of the system and its second page. A refusal or a challenge ends it, and the host is remembered as refusing.
4. Rules: the links of the start page whose text or path speaks of rules, terms, conditions, privacy or `წესები`, `პირობები`, `правила`, `условия`. The first one on the host of the shop is read, if robots.txt allows it, and the word counter of 3.4 shows the sentences it found. Found some: "I am not sure" is chosen. All other links are named to be opened. No link found: the app says so, and the customer looks for them and confirms what was found. (An address of rules cannot be typed.) The app never says that a shop allows it.
5. "They forbid it" and "not sure" are kept with the link to the rules, and no program asks the host again. "They forbid it" is final.
6. The system is found by marks in the start page (`woocommerce`, `cdn.shopify.com`, `wixstores`, `ut2-gl` or `dispatch=`, `route=product`, `data-productid`). Other pages: "We cannot read this one by ourselves. Save its pages with the browser button, or type prices." No learning of selectors.
7. The limit of such a shop is 40 pages a day. What it sells, what its codes are, and new or used are asked, never guessed ("both" = `notSaid`). Its row is in `sources.reader_row`, and can be deleted as long as its prices are not in My list or a purchase. Otherwise it is only switched off.

## 4. Reading
### 4.1 How much, for each site
- One request at a time for each host, pause 5 to 7.5 seconds (longer where the row or robots.txt says it), as today.
- **Pages a day** = a fifth of its full round, at least 40, at most 100. imart.ge and primeshop.ge 200. 255 of the 286 sites have 40. The customer can change it. Above 100 the card asks "really?".
- **How often again**: up to 3 pages every day (85 sites), up to 20 pages every third day (82), all others once in 6 days (119). autospot.ge and legkostore.ge have `days` = 2: 76 and 75 pages a day, and the next round begins at once, because sign A needs it. A price is current for 7 days, so nothing gets old while the PC runs.
- **Rounds that cannot fit into 6 days**: giordano 8 days, yarmarka 10, goodbuild 17, primeshop 38, imart 42. There the lists of the kinds that the customer follows get half of the day and come every 6 days. All others roll. Their prices are shown as "seen 3 November", grey, and count for nothing, as today.
- A day is a Tbilisi day. robots.txt each 24 hours has its own 4 requests.
### 4.2 Side by side
`ShopLanes` is a background service of its own with **8 lanes**. Each one takes the next due site that no other lane has and whose `lane` word is free, opens its own scope, and reads up to 20 pages of it. `ShopPlan` still decides which list comes next **in** a site. The old job `JobKind.Shops` is dropped, so second-hand does not wait for shops any more.

- An error, a refusal, a page that has changed, or a slow answer ends the run of this site. The other lanes do not notice. Test: one made-up site throws, one hangs, one refuses, and five others finish.
- All lanes stop for the daily copy of the database and when the app closes. Cut off in the middle, the next page stands in `shop_lists`.
- The customer can choose 1, 2, 4 or 8 lanes. It is the number of sites, never of requests to one site.
### 4.3 Order, and the first day
1. Daily lists and tracked goods, as today.
2. Sites that were never read, **by group in turn**: the group with the fewest goods so far gets its best next site (goods for a request). So the first 14 sites come from 14 groups.
3. Groups that the customer named as "first for me" have two turns for one of the others.
4. Then the site that waits longest.

| Group | First sites, with their requests |
|---|---|
| Phones, TV, appliances | apollo 8, terracom 6, flashmarket 15, technoshop 21. Over 2 to 5 days: ispace 80, gadget 170, zoommer 209, ee 272, with phones and TVs first |
| Computers, security | absecurity 2, provider 12, bedishop 13, klg 47, then laptops and phones of pc.ge 63 |
| Furniture, light, home | interiorismo 1, chillout 3, exposhop 6, bellemaison 12 (in euro, converted) |
| Building and tools | bastion 3, gardenshop 7, holst 28, jaokeni 40 |
| Clothes, shoes, jewellery | silver925 1, comode 4, sportmaster 18, paradisi 17 |
| Beauty, health | surneli 7 (with variants), betterskin 7, ciel 12, organika 13 |
| Toys, children | kubiki 12, brickline 16, sulakauri 19, kiwo 29 |
| Books, music | mireli 13, sulakauri 19, geovoice 25, then olma and bookland over days |
| Sport, camping, fishing | esox 1, oge 14, outdoors 15, sportmaster 18 |
| Bicycles, motorcycles | georidersshop 1, scootscoot 2, allbikes 9, veloplus 4 |
| Car: parts, batteries, tyres | newparts 2, otogeorgia 5, apgparts 7. autospot 151 over 2 days and moedani 485 over 5 days, from the day on which somebody has read their privacy pages |
| Food, wine, coffee | geohub 1, bazariara 1, ktwbatumiwine 1, coffeehub 10, and the four of 0.7 |
| Pets | petsup 1, myjumanji 1, pet-me 1, vethub 4 |
| Garden, flowers | rusagro 3, chillout 3, lovelyroses 6 |

Not complete on the first day, and the page says so: the large phone shops, large tool shops (protools 424), and most books.
### 4.4 Load
| | Day 1, at delivery (151) | Later (151) | Day 1, all 286 | From day 7 on, all 286 |
|---|---|---|---|---|
| Requests of all sites together | 2,500 | 1,200 | 6,500 | 3,700 |
| Longest single site (8.25 s each) | 14 min | 14 min | 28 min (200 pages) | 28 min |
| Hours with 8 side by side, without the time to store | 0.7 | 0.3 | 1.9 | 1.1 |
| With 4 | 1.4 | 0.7 | 3.7 | 2.1 |
| Data, estimated: 0.8 MB a page, about 8:1 when packed | 0.25 GB | 0.12 GB a day, about **43 GB a year** | 0.65 GB | 0.37 GB a day, about **135 GB a year** |

- **A PC that is off at night loses nothing.** The plan counts days, not hours. One and a half hours with the app open are enough for a normal day. With less time the sites that wait longest come first on the next day, and after a pause of 8 days all prices are grey until they are read again. The app then says: "The PC was off for 8 days. Reading again takes about 5 days."
- `_fields` makes a WooCommerce answer much smaller: 1.35 MB became 53 KB at kubiki.ge. It is used where the record proves that it works.
- **Storing**: the lock `OneAtATime` stays, and is held for one page. All items, codes, barcodes and keys of the page are asked in one question each. 6,500 pages at 0.5 s are 54 minutes spread over day 1. If a page needs more than 1 s in the test with 500,000 goods, part A is not finished.

**Rows and megabytes after a year** (sizes measured with 500,000 made-up goods in the form of `finds`, `shop_items`, `shop_prices`, indexes included):

| Table | Measured | For 819,000 goods |
|---|---|---|
| `finds` | 510 bytes a row | 420 MB |
| `shop_items` | 500 bytes | 410 MB, more with attributes |
| `shop_products` | not measured | about 300 MB |
| `shop_prices` | 124 bytes a period | 4.1 million periods = 510 MB, **if a price changes 4 times a year, which nobody knows yet** |
| `shop_stock`, niches, runs | not measured | about 150 MB |
| Together, with free space inside | | **about 2.5 GB** |

A daily copy (`pg_dump`, packed) of 750 MB measured took 15 seconds and 100 MB. So a copy is about 250 to 350 MB after a year, and 14 daily and 12 monthly copies are 7 to 9 GB. Settings show the size, and the number of daily copies can be chosen (3, 7, 14).

**Only changes are stored**, as today: a look with the same price moves the end of its period. New: `shop_prices.gap_days`, the longest time without a look. For goods of rolling rounds the same price after 42 days goes on with its period and `gap_days` = 42, in place of a new row. `UsualPrice` and `OwnHistory` do not count a period with a gap of more than 7 days, so the history never claims days that nobody saw. Without this the two giants alone would write 2.4 million rows a year.
### 4.5 Every day
- `ShopVerdicts` judges what was read today and what changes today by time alone: last seen 8 days ago, an offer that ended yesterday, a "look again" that is due. Everything else was judged at its last look, at most 6 days ago.
- Goods that nobody saw for 60 days leave `finds`. Their history and their product page stay.
### 4.6 A shop that breaks or changes
| What happens | What the app does |
|---|---|
| 401, 403, 429, challenge | Stops for good until "Continue reading", as today |
| No card where there were some | Page is an error, 3 such runs end the day. Health "The page has changed" |
| Fewer than half of the cards of the last whole round, with or without a price | Stored, but the round proves nothing, nobody is gone. Health "Check this" |
| Numbers or currency look wrong, or the prices are missing (3.3, 9) | Nothing of the page is stored |
| After its first whole round fewer than a fifth of the goods are in stock, where the shop says the stock (feared for megamart.ge) | `evidence` = false, and one line in "Needs you": "Is this shop still kept up to date?" |
| Same numbers now mean other goods | `IsOtherThing` exists. If more than a fifth of a page is concerned, nothing is stored |
| It closes | After 14 days without an answer: "Probably closed", asked once a week |

Its old prices turn grey by age. Nothing else depends on a single shop.

## 5. Kinds, facts, same product
### 5.1 Facts: one general way
`src/GeDeals.Core/Shops/shop-facts.json`:
```json
{ "units": { "gb": ["gb", "гб", "გბ", "გიგაბაიტი", "гигабайт"], "tb": { "as": "gb", "times": 1024, "write": ["tb", "тб", "ტბ", "ტერაბაიტი", "терабайт"] },
             "inch": ["\"", "″", "”", "inch", "დიუმი", "დიუმიანი", "дюйм"], "kg": ["kg", "კგ", "кг"], "ah": ["ah", "a/h", "ач", "а/ч", "ა/ს"] },
  "facts": {
    "memory": { "en": "Memory", "type": "number", "unit": "gb", "only": [16, 32, 64, 128, 256, 512, 1024, 2048],
                "read": ["{ram}/{n}", "{ram}+{n}", "{n} gb"], "field": ["Storage", "მეხსიერება", "pa_storage"], "show": "{n} GB", "filter": "choice" },
    "laptop-ram": { "en": "RAM", "type": "number", "unit": "gb", "only": [4, 8, 12, 16, 18, 24, 32, 36, 48, 64], "drop": ["{x} gb nvidia|geforce|radeon|rtx|gtx", "rtx|gtx {x} {x} gb"],
                "read": ["{n} gb ram", "{n} gb[,/| ]{drive}", "{n}/{drive}"], "field": ["RAM", "pa_ram-ddr4"], "show": "{n} GB", "filter": "choice" },
    "tv-screen": { "en": "Screen", "type": "number", "unit": "inch", "only": [24, 32, 40, 42, 43, 48, 50, 55, 58, 65, 70, 75, 77, 83, 85, 86, 98, 100], "read": ["{n} inch", "model:{n}"], "show": "{n} inch" },
    "model": { "en": "Model", "type": "model", "out": ["e-sim only", "esim only", "esim", "dual sim", "5g", "4g", "lte"], "apart": ["pro", "max", "plus", "ultra", "mini", "air", "fe", "lite", "fold", "flip", "se", "xl", "edge"] },
    "amp-hours": { "en": "Capacity", "type": "number", "unit": "ah", "from": 4, "to": 250, "read": ["{n} ah"], "field": ["Ah"], "show": "{n} Ah" },
    "tyre": { "en": "Tyre size", "type": "parts", "parts": { "width": [115, 355], "height": [25, 85], "diameter": [12, 24] },
              "read": ["{width}/{height} r{diameter}", "{width}/{height}/r{diameter}", "{width}/{height} zr{diameter}"], "show": "{width}/{height} R{diameter}" },
    "season": { "en": "Season", "type": "word", "values": { "winter": ["winter", "m+s", "ზამთრის", "зимние"], "summer": ["summer", "ზაფხულის", "летние"] } } },
  "kinds": { "phones": { "facts": ["model", "memory", "ram", "colour"], "same": ["model", "memory", "ram"], "notNeeded": { "ram": ["apple"] }, "main": ["model", "memory", "colour"] },
             "tires": { "facts": ["tyre", "season", "pieces", "year"], "same": ["tyre", "season", "pieces"], "main": ["tyre", "season"] } } }
```
**Types**: `number` (choice or from–to), `word` (a list with its spellings), `parts` (one text with several numbers), `yes`, `model`. Sizes of clothes and `for_whom` exist already and are shown as facts.

**How a fact is found, without guessing**
1. A field of the shop, when its name is in `field`. Then the title. Nothing else, never the price or the picture.
2. Only facts of **the kind that the thing has**. This solves most mistakes. Seen in the real titles: `Motor Oil 5W – 40` is no power of 5 W, `Ray-Ban RX2223V 2144 54 W` no 54 W, `205/50 R17 93V` no 93 volts, `RX 5500 XT GAMING 8G` no 8 grams.
3. `only` or `from–to` must hold, else the fact is not known.
4. The patterns of `read` are tried in their order, and the first that fits decides. **Two different values of one pattern: not known.** `30ml • 50ml • 100ml` is three goods with one price.
   - **Laptops and desktops have `ram` and `drive`** (written like `ram` above), and not `memory`: `16GB, 512GB`, `16GB/512GB`, `16/1TB`, `16 გიგაბაიტი, 1 ტერაბაიტი`. A pair counts only when the first is at most 64 and the second at least 128. A number directly before or after the name of a graphics card is taken out first (`drop`; `8GB NVIDIA GeForce RTX 5050 … 16GB 512GB`). Tried on the 23 laptop titles of klg, gstore, mylaptop, beon, ispace and pc.ge: 20 right, 3 have no size in the title. With one pattern for all it was 8 of 26.
   - **TVs**: the shops write the size in the model number. `model:{n}` is the weakest form, only for TVs: the first group of exactly two digits in the first word with letters and digits, when it is in `only`. Used when neither a field nor an inch sign says it, and shown as "from the model number". Tried on 20 TVs of alta, ee.ge and apollo, most of which say no inches: 19 right (`UE32F6000FUXRU`, `H55S85GUX`, `K-85XR70M2`), and `FTV-WHF1300` stays unknown.
   - **`model`** for phones, tablets, smart watches and consoles: the words after the brand up to the first other fact, with the words of `apart` ("S24+" is "s24 plus"). **The words of `out` are taken away before**, because shops write them anywhere: `Apple iPhone 18 Pro 512GB Black E-sim Only` is "18 pro", `Apple iPhone 18 Pro Max E-sim Only 256GB - Burgundy` is "18 pro max", `Motorola RAZR Fold 5G 16/512GB` is "razr fold" and `Realme 11 4G 8/256GB` is "11". In the key they stay and separate (5.3). The rules are those of `UsedGoods`, which then uses this fact. "iPhone 13" is never 13 Pro, 13 mini or 13 Pro Max. No brand, no number and no known series: not known.
   - **Car batteries**: `Accumulator AKBAT 75 12V 75Ah 640A (EN)`, `Polo Expert 70 A/H  630a` and `Polo Expert 100 A/H 800 a R+` have 75, 70 and 100 Ah. `A` or `a` alone is the current, never the capacity. The exchange is the attribute `price with change`, also written `price whith change`.
5. A part alone is stored alone: `235/55` has a width and a height, and no diameter.
6. Not known stays empty. The filter then has the line "212 do not say it", with a switch to show them. They are never mixed in silently.

Stored: `shop_products.facts` = `{"memory":256,"colour":"black"}`, and at the item `attributes`, the short fields of the shop as they were read (at most 15, names and values up to 60 letters, none that look like a description, name or phone). So a better file can be used for old goods **without asking a site again**: the job `Facts` works in blocks of 1,000 when the version of the file has changed, and the app stays usable.

**`same` is a promise**: things of one brand with the same `same` facts are the same product. A kind without it is never joined by title (5.3).

**A new kind** is a line in `shop-kinds.json` and, if it has facts, one in `shop-facts.json`. Tests check that each name exists, that each `read` finds its own examples, and that no pattern can take long.
### 5.2 Kinds
Built: 345 kinds, of them more than 125 with facts (section 24 of TECHNICAL_SHOPS.md). The plan said: 147 today. About 130 are added, so that one kind is one thing people choose among. **Bold** = new. Each row of the first column is one large group. **A code that exists is never renamed**: tyres have the code `tires` already. It moves from `other` to the car group and loses `noReader`, and keeps its Geostat link. The costs of car parts (`ResellIdeas.CategoryOf`, and the same rule in `web/src/lib/shops.ts`) then count for the whole car group.

| Group | Kinds with facts in the first version (facts) | More new kinds, without facts of their own |
|---|---|---|
| Phones | phones (model, memory, ram, colour), tablets (model, screen, memory, colour), smart watches (model, case mm, colour), **power banks** (mAh, W), **chargers and cables** (W, plug, length) | cases, screen protectors, holders |
| Computers | laptops (screen, ram, drive, processor, graphics), desktops (ram, drive, processor, graphics), monitors (screen, resolution, Hz), **graphics cards** (chip, GB), **memory modules** (GB, DDR, laptop or desktop), **SSD and drives** (GB, form), **power supplies** (W) | processors, mainboards, coolers, keyboards and mice, routers, cartridges |
| TV and sound | tvs (screen, resolution), **headphones** (wireless, in or over ear), **speakers** (W, portable), cameras (type, MP), **lenses** (mm, mount), **projectors** (resolution) | soundbars, drones, projector screens |
| Appliances | washing machines (kg, depth), **dryers** (kg), fridges (litres, height), **freezers** (litres), dishwashers (places, width), cookers and **hobs** (width, gas or electric), **ovens** (litres), **microwaves** (litres), vacuum cleaners (type, W), air conditioners (BTU, m², inverter), **water heaters** (litres), **boilers** (kW), **coffee machines** (type), heaters (W) | air fryers, mixers, irons, sewing machines, hoods |
| Furniture | **sofas**, **corner sofas**, **sofa beds** (width, material, colour; sofa beds also the bed size), **beds** (mattress size), **mattresses** (size, firmness), **wardrobes** (width, doors), **tables** (size, folding), **chairs** (material, colour), **office chairs** (colour), **shelves** (width) | armchairs, chests, shoe racks, kitchens, garden furniture |
| Home | **curtains** (size), **rugs** (size), **bed linen** (size), **pots and pans** (litres, diameter), **bulbs** (base, W, light colour), **lamps** (type, colour) | cups, plates, knives, mirrors, boxes |
| Building | **drills and screwdrivers** (V, battery included), **grinders** (disc mm, W), **saws** (type, W or V), **generators** (kW, fuel), **paint** (litres or kg, colour), **cable** (wires × mm², unit), **pipes** (diameter), **tiles** (size, unit), **laminate** (class, mm, unit), **baths and sinks** (size), doors (size) | hand tools, screws, taps, sockets, breakers, ladders, locks |
| Clothes | jackets, trousers, dresses, t-shirts, sweaters, **suits** (all: size, for whom, colour, season, material), boots, **sneakers**, **sandals** (size, for whom, colour), bags (type, colour), **suitcases** (litres, size) | belts, scarves, socks, umbrellas |
| Beauty, health | perfume (ml, EDP or EDT, for whom, tester, filled by the shop), **face care** (ml, SPF), shampoo (ml, hair), **make-up** (shade), **vitamins** (pieces), **protein** (kg) | nail care, tattoo ink, medical devices |
| Children | **construction sets** (pieces, age, number), **dolls**, **toy cars** (scale), **board games** (players, age, language), strollers (type), car seats (group), nappies (size, pieces) | puzzles, children's clothes, school |
| Books, music | books (language, cover, ISBN), **guitars** (type, strings), **pianos** (keys), **drums** (type) | comics, stationery, microphones |
| Sport, outdoors | bicycles (wheel inch, frame), e-scooters (km, kg), **treadmills** (kg), **dumbbells** (kg), **tents** (people), **sleeping bags** (°C), **rucksacks** (litres), **fishing rods** (length, weight), **reels** (size) | balls, skis, boats, knives, hunting goods |
| Car, motorcycle | tyres (size, season, pieces, year), **rims** (diameter, bolts, offset, pieces), **complete wheels** (tyre and rim facts), **car batteries** (Ah, V, with or without exchange), **engine oil** (viscosity, litres), **body parts** (make, model, years, side), **motorcycles** (cc), **quads** (cc) | car radios, filters, car care, helmets |
| Food, drinks | the kinds of 0.7 (litres, kilos, pieces), coffee (form, system, pieces), wine (colour, sweetness, year, litres) | honey, churchkhela, Asian food |
| Pets, garden | **cat food**, **dog food** (kg, dry or wet, age), **litter** (litres or kg), **lawn mowers** (power, fuel), **hoses** (diameter, length, unit) | aquarium, collars, seeds, fertiliser |
| Games, used | game consoles (model, memory), video games (platform), **trading cards** (pack or single) | collections, antiques |

More than 100 kinds with facts. The test of part B demands at least 40 from at least 14 groups with their examples, and the list above is the goal.

**`same`: which kinds may join by title.** `number` is the model number in the title (5.3), `set` the pieces or what is in the box.

| Kinds | `same` |
|---|---|
| Phones, tablets · smart watches · consoles | model, memory, ram · model, case · model, memory |
| Laptops, desktops, mainboards | number, only a full part number |
| TVs, monitors, projectors, headphones, speakers, cameras, power supplies, and the appliances with facts | number, set |
| Drills, grinders, saws, mowers, generators | number, volts, battery included, set. With a cable: number, set |
| Tyres · car batteries · engine oil | size, season, pieces · Ah, volts, exchange · viscosity, litres |
| Perfume | ml, EDP or EDT, tester, filled by the shop. At surneli, aromati and perfumepoint all is "filled by the shop" that is no full bottle (`სრული ფლაკონი` in the variant, or the category `Full Sealed Perfumes`). 10 ml filled from a bottle are never the 10 ml bottle |
| Food, coffee, household, nappies | as today (`NameKey`) |
| **All others** | none. They join only by barcode, ISBN or the code of the maker |

**Tyres, rims and complete wheels** are three kinds: `R17` with a tyre size is a tyre, `R17 5x112` without one a rim, both together a complete wheel. A bicycle tyre (`28x1.5`) is none of them.

**Where a thing belongs**, the first that answers:
1. What the customer said about this category of this shop (`site_kinds`).
2. The category in `shop-kinds.json` (`sites`), then words of the category, then words of the title. Only in the groups that the shop sells. Between two kinds nothing is guessed.
3. The kind of the list, then `kind` of the row: at least the group. 135 of the 286 shops sell only one group, so the group is always right there.
4. `other`.

The words get Georgian endings (`სკამის` is `სკამი`, with `GeorgianEnding` of `ShopFilter`) and Russian words: yarmarka, moedani, olma, biblionas and legkostore write Russian. A Russian title is found through its kind, so "sofa" finds `диван`.

**The share that stays unsorted** is measured, not hoped for:
- The 1,051 titles of the stored samples (with their categories) become a test file without prices. Goal after part B: at least 80% in a kind at the lowest level, at most 5% in `other`. Today it is 52%.
- 200 of them are looked at by a person. At most 4 may be wrong. A wrong kind is worse than none.

**Not sorted**, a page with one line for each category of a shop, the largest first: "asbshop.ge, სამაგრები, 412 goods, now in Building. [Choose a kind v]". One choice counts for all goods of this category, also later ones. Change and undo at any time. A single product can be corrected on its page (exists for typed goods, now for all). Nothing is sent anywhere.
### 5.3 The same product in 100 shops
A wrong join says "cheapest" about another thing. So every doubt means: not joined.

| Key, strongest first | When | How often |
|---|---|---|
| Barcode, ISBN | 13 or 8 digits with a right check digit (exists). Row says `barcode` or `isbn`, or it stands in title or address where the record proves it | About 20 shops have real ones, several only for a part: miniso, organika, sulakauri, bookland, olma, giftoy, ktwbatumiwine … |
| Brand + code of the maker | `code.is` = `maker`. **Codes of shops are never used** | LEGO numbers (kubiki, brickline, geekprime, babyhouse), gardenshop |
| Brand + model in the title, new | Kinds with `number` in `same`. One token of at least 5 signs with letters and digits. **All `same` facts of the kind must be known, and they are part of the key.** Never a token that fits a fact of the kind or a measure (`3200mt`, `125cc`, `105Ah`, `900x800`), that stands behind Core, Ryzen, Ultra, RTX, GTX or Radeon or is itself a processor (`i9-14900HX`, `275HX`), or is a common one (`SPF50+`, `LGA1155`, `20-Core`, `13-inch`, `2-in-1`, `IP67`). **Laptops, desktops and mainboards: only a full part number**, one group with a hyphen and at least 5 signs before it and 4 behind (`M1502UA-BQ059W`, `FX610JH-TU083W`). `15IWC11` is a series with several memories, and `B760-PLUS` is written on two boards | 244 of 1,051 titles have a token before these exclusions, 205 exactly one. After them it is fewer, part B counts it |
| `fact_key`, new | Kinds with a `same` list without `number`. Brand + kind + all facts of `same` + all other words, sorted, without the words of other known facts. **No `same` list, or an empty one: no key.** One `same` fact not known: no key. Nothing left that names the thing, no model and no word besides brand, kind and facts (the rule of `NameKey` today): no key. `notNeeded`: Apple never says the RAM, and the model fixes it | Phones without a code, tyres, perfume |
| `NameKey` | Exists, for food and household | |

**A `Copy` and a `NotSaid` get no key at all, not even by barcode**: at corners.ge the code of a copy can be the barcode of the original.

**What always separates**: another condition; 4G against 5G, and "eSIM only" or "dual SIM" against a title without it; a price that was converted; another `same` fact; another barcode; `pro, max, plus, ultra, mini, lite, fe, se, air` (with a model number: anywhere after it, without `air`, also `anc` and `wifi`; "80 Plus" is a standard); a set against one; "for …" and accessories; `price_from`; another unit. Ads, auctions and single used things are never joined with anything. They are lines of their own below "Similar".

**After joining**, what exists stays: more than 40% below the next shop is "Check it first". New: for a join by title, when the dearest price is more than twice the cheapest at the moment of joining, they are **not** joined and stand under "Perhaps the same", where the customer can say yes or no. The history belongs to the item, so a better rule can part them again without losing a day.

Test with 60 pairs from the samples and by hand, half of them traps (all titles of the model row above, for example two HP laptops with an i9-14900HX, and IdeaPad 15IWC11 with 512 GB and with 1 TB; S26 and S26 Ultra; `Fuchsia/MYYX3ZM/A` and its black one; i5-12400F boxed and tray; KitchenAid 4.3 l and 4.8 l; two `Washing machine Samsung 9 kg`; two `მისაღების TV კედელი – TV Stands` of dekor.ge; a game of corners.ge and its replica with the same barcode; 10 ml filled by surneli.ge and a 10 ml bottle; a set of 4 and one tyre; three languages of brickline). **0 wrong joins.** A missed join is allowed.

## 6. Finding
### 6.1 The page
```
[ corner sofa                                       ]   Corner sofas · 214 prices at 19 sellers
Condition [x] New 196  [x] Opened 3  [x] Used 10  [ ] Not said 5  [ ] Copies  [ ] Ads 88  [ ] Auctions
Width [ from v ][ to v ]   Material [ v ]   Colour [ v ]   Brand [ v ]   Shop [ v ]   Price [   –   ]
                                                                      Order: price v      [Save] [Track]
  Corner sofa Verona, 265 cm, grey            2,190 ₾   chillout.ge     seen today
  ...
  31 do not say their width                                                                   [Show them]
--------------------------------------------------------------------------------------------------------
How complete is this?   We know 47 sellers of furniture. 33 can be read, 24 of them are read so far.
  In it: bellemaison.ge, all 1,300 goods, today · gtlpalace.ge, 2,200 of 4,446, tomorrow more · …            [All 24]
  Not in it: 14 sellers. Search there yourself, your words are filled in:
    mymarket.ge      refuses programs. The largest place for used goods         [Search there]
    jysk.ge          its rules allow personal use only                          [Search there]
    …                                             Found something? [Save it with the browser button] [Type a price]
  There are more sellers than we know: shops on Facebook, markets, small sites.
```
- **One page for words, a kind, or both.** `/shops/kind/:code` and the results of a search become the same page with the same address form. Old links and saved searches keep working.
- The first filters are the `main` facts of the kind, the others are under "More". Each value has its count, values without goods are grey. From–to fields offer the values that exist.
- Words that are facts become filters that can be removed: "iphone 256 black", "winter tyres 205/55 r16", "drill 18v", "sofa bed 160x200". Only when such goods exist (rule of 0.8, 5.2).
- **Goods whose condition nobody says** have their own tick, off at first, with their count. They are never compared, never a reference, no idea, and count for no sign of a niche. myline.ge: "New or used is said on its page only. The price is the one of the lowest grade." **Copies** follow the same rule, with the word "copy" beside the title.
- **Sizes**: a filter for size 38 finds goods that have 38 in stock, and goods that only name it. These say: "The shop has 38 in its list. Whether it is there is not said."
- **Conditions are never mixed in a comparison.** Ads are off at first, with their count. They say "Private ad, seen 2 December, dated 28 November. The price can be for a set."
- Listings of second-hand (cars, parts, electronics, general goods) stand in the same list and open their own page. Flats and houses stay in Second-hand, because a price per m² has other rules.
- Typed and saved goods are in it with "typed by you".
### 6.2 How it stays quick
Table **`finds`**: one row for each product or listing that is worth showing, with everything that lists ask:

`product_id` or `listing_id` (exactly one), `kind_code`, `condition`, `brand`, `shops text[]`, `sizes text[]`, `for_whom`, `price`, `unit_price`, `unit`, `price_from`, `asked`, `asked_in`, `rank`, `rank_pct`, `seen_on`, `offer_until`, `facts jsonb`, `words tsvector`, `gap_gel`, `gap_pct`, `gap_reason`.

`sizes` holds the sizes that are in stock or not said (`InStock` is not `false`), and `sizes_sure bool` says whether the shop tells. `ShopFilter.SizeOf` and `ShopSuggest` do the same. A message of My list needs a sure yes (`ShopTargetService`: `InStock == true`).

Written by the same transaction that stores or judges. It can be built again completely from the other tables ("Build the search again" in Settings, also for tests). Screens read `finds`, take 50 numbers, and load only those 50 with the code of today (`ShopRow.LoadAsync`).
- **Words**: `array_to_tsvector` of the words of `ShopText`, and a question `'word':*` for each word with its shortest form. This is the rule of today, "begins a word". It needs no language setting, and Georgian and Russian were tested with the setting `C`. Words of 1 letter must be equal. Words of 2 letters begin a word, like every longer word: this is the rule of 0.7 (`ShopText.Has`), which some screens still apply after the SQL, and two rules would make two screens disagree (decided in the review of part B).
- Indexes: GIN on `words`, GIN on `shops`, B-tree on (`kind_code`, `price`), (`kind_code`, `rank`, `rank_pct`), (`rank`, `rank_pct`, `price`, `id`). Added while building part B: (`gap_gel` desc, `id`) where `gap_gel > 0` for ideas and "the biggest difference", (`offer_until`) where `offer_pct is not null` for "ends soon", and `shop_items (first_seen_at)` for the first day of reading. Each took a question of 250 to 380 ms down to under 20 ms.
- Columns added while building: `gone`, `offer_pct` (in place of `offer`), `prices` (current prices of the product), `model_key` (colours of one model are one line), `sizes_sure`. A listing without a price is not in `finds`.
- Facts need no index of their own: the kind has cut the rows down before.

**Measured** with PostgreSQL 17.12 of this PC, 500,000 made-up goods with words of real titles, 280 kinds, second run:

| Question | Hits | Time |
|---|---|---|
| A word, cheapest 50 | 20,900 | 23 ms |
| Two words and a fact | few | 22 ms |
| The largest kind with a fact, 50 rows **and all counts** for brand, shop and facts | 47,000 before the fact | 218 ms |
| A group of 12 kinds, 50 rows and all counts | 127,000 | 485 ms |
| A two-letter beginning, 50 rows and all counts | 138,000 | 579 ms |
| Everything, best first, 50 rows | 500,000 | 1 ms |
| Counts of all kinds | 500,000 | 81 ms |

**Measured again after part B** (`ShopSpeedTests.Finding_among_all_goods`, started by hand with `SHOP_SPEED=500000`): 500,205 goods in `finds` and 610,015 prices made from the real goods, words of real titles, 345 kinds, the whole server code with the database, second run. This PC had other programs running, and times of the same question changed by up to 50% between runs.

| Question | Hits | Time |
|---|---|---|
| A word, cheapest first | 7,321 | 190 ms |
| Two words and a fact | 2,441 | 100 ms |
| Winter tyres 205/55 R16 | 2,441 | 80 ms |
| Wheels | 12,203 | 198 ms |
| The largest kind with a fact | 4,882 | 140 ms |
| A kind with a range and a price | 2,440 | 136 ms |
| Boots 42 | 9,760 | 200 ms |
| A group: tech | 41,482 | **602 ms** |
| A group with a brand | 34 | 336 ms |
| Two letters | 131,763, only kinds counted | **520 ms** |
| No hit at all | 0 | 480 ms |
| Everything, best first / page 20 / in my sizes | 500,205, only kinds counted | **654 / 775 / 986 ms** |
| Coverage: wheels / iphone / qwertyuiop | 59 / 78 / 39 sellers | **504** / 463 / **796 ms** |
| `/shops/prices`: everything / offers / group home | 500,205 / 134,202 / 39,546 | **753 / 768 / 613 ms** |
| `/shops/prices`: phones / a brand / a word | 6,591 / 0 / 7,321 | 152 / 94 / 194 ms |
| `/shops/home` / `/shops` / New Year | | **652 / 737** / 225 ms |
| Search and suggestions | | 7 to 179 ms |
| One product / ideas | | 184 / 368 ms |
| Judging and writing 100 products | | 524 ms |
| Words in memory, first question after a start | | 4,790 ms once |

Before the fixes of part B the same run had `/shops/prices` everything 3,102 ms, offers 3,128 ms, `/shops/home` 2,952 ms, `/shops` 2,812 ms, ideas 1,019 ms, everything in `/finds` 1,244 ms. Fixed: `/shops/prices` counts everything in one pass and, like `/finds`, above 50,000 goods has no counts for filters and counts lines in place of products; the kind counts only its own kinds; sellers are counted over the distinct lists of shops; the three indexes above. **The goal "nothing over 500 ms" is not reached** for questions over the whole table or a large group: these read most of the 500,000 rows, 100 to 200 ms each pass on this PC. With today's 8,500 goods every answer is under 100 ms.

The last two wide ones are at the limit. So: above 50,000 hits only the kinds have counts, and the filters say "Choose a kind to see more filters". This answer needs a part of the work only, and the goal for every answer of the server is **under 300 ms, with nothing over 500 ms**.

**`pg_trgm` is in this PostgreSQL** (creating it worked) **and is not used.** It finds parts of words, which we do not want, and it is poor at swapped letters in short words: "mlik" and "milk" are 11% alike, "ipohne" and "iphone" 27%. "Did you mean" stays with the function of 0.8, over the words of all titles that occur at least twice and have no digits. They are kept in memory, built again at most once an hour.

Home, New Year, ideas, suggestions and exports read `finds` too. The settings "What I want to see" become conditions in SQL, one function, with the tests of today.
### 6.3 Coverage
`shop-census.json`, made from `sites.json` and the table "Known from `docs/research`" of MARKET.md: host, name, kinds, verdict, reason code, link for a search, size. No texts of the records.

For a kind or for words (through the kinds that were understood, else through the kinds of the hits):

| Part | From |
|---|---|
| **In it** | Sources that are read and have goods of this kind, or `sells` its group. With "n of m goods" (m: the count that the shop says itself, else "about" from pages), last reading, next reading |
| **Not yet** | Can be read and is not complete, switched off, stopped, broken. With the day or the button |
| **Not in it** | `forbidden`, `refuses`, `only by hand`, with the reason in one sentence and the link |
| **Always** | The sentence about the sellers that nobody knows |

- **One click**: 94 of these sites have a link for words, the others open their start page and the app says "search there yourself". `{q}` is filled with the words, as they were typed. If they name a kind, a second button uses the Georgian name of it, because most shops find only that. The link opens in the browser of the customer with `rel="noreferrer"`. The app itself never asks it.
- Links were mostly never opened. "This link does not work" hides it and shows the start page.
- **Saving what is found there**: the extension as it is, one product for each click. Where the rules forbid copying, it says so, and typing one price by hand stays possible. No list of another site is ever saved for the shops.
- **The app does not say "every", "all shops", "complete" or "the cheapest in Georgia"** on these pages. A test looks for such words in the texts of `find`, `coverage` and `niche`. Allowed is: "the cheapest of the 19 sellers here".
- The number of a kind that is badly covered is shown before the list: "Tyres: we read 1 shop and 2 boards. The large sellers refuse programs."

## 7. Sources page, for 300 sites
```
Sources        245 on · 230 read in time · 12 wait for their first reading · 3 need you · 25 wait until you have read their rules   [+ Add a shop]
Today: 1,640 of about 2,600 pages. Full picture about 10 December. The PC should be on for about 1 hour a day.
Group [ All v ]  State [ Needs you v ]  [ search a site ]              14 chosen: [Switch on] [Switch off] [First for me]
Tools and building (21)                                                                  19 in time    [x] all on
  [ ] protools.ge     10,165 goods    round 5 days     read today      next page 212 of 424       OK            [on ]
  [ ] asbshop.ge      7,063 goods     –                Refused on 12 December (HTTP 403)          [Read more]   [off]
```
- A table and no cards. A row opens the settings that exist now (pause, pages a day, how often), the rules, what was skipped, and its unsorted categories. On a small screen each site is two lines.
- Groups are those of 5.2, by `sells`. A shop with several groups stands under the largest, and the filter finds it in all.
- "Read their rules": the sites of 3.4, the largest first, each with its link and the three answers.
- "Needs you": refused, rules changed, page changed, numbers look wrong. These are also the only messages: one a day for all together, never one for each shop.
- Many at once: on, off, first for me. With Undo.
- The first start asks one question: "What do you look for first?" with the groups as buttons. Skipping is fine, then all groups come in turn.
- Below: sellers that are never read, by reason, searchable, with those that the customer looked at and left out (3.5).

## 8. Niche finder
### 8.1 What it is
"Buy to resell" judges single products. A **niche** is one level higher: *a kind, narrowed by one or two facts*, for example "Construction sets, LEGO Technic" or "Phones, iPhone, 128 GB, used". Tabs of `/resell`: **Niches**, Ideas, My plans and purchases, When to buy.
```
You can begin (2)                             These are signs from prices and stock. We do not see sales.
Money [ 2,000 ₾ v ]  Sold within [ 2 months v ]  Large things [ No v ]  Kinds I know [ + ]  Risk [ Normal v ]  New or used [ Both v ]

  Robot vacuum cleaners, Dreame                              to begin with about 1,050 ₾          [Follow] [Hide]
  FOR   Shops ask different prices: for 4 of the 9 goods that several shops have, the next shop asks clearly more. Middle 120 ₾
        Few have them: 3 of the 14 sellers of vacuum cleaners that we read
  AGAINST   A buyer can buy it at sunline.ge for 1,049 ₾ too, and gets the warranty there · new models come out often
  Begin with: DREAME L40 Ultra CE (RLD52SE-BL), 1,049 ₾ at sunline.ge
              Others ask from 1,199 ₾. With 5% fee and 40 ₾ costs 50.05 ₾ are left if you sell for that       [Plan]   3 more ideas >
              Sold for less than 1,146.32 ₾ it loses money. 1,199 ₾ is the price of a shop, with receipt and warranty
  Where people sell such things: [mymarket.ge] [ss.ge] [all 6]           The boards that we read have no ads for it

Worth watching (5)                            Nothing of these can be bought today for a price that leaves something.

  Phones, iPhone 15, 128 GB, used                                                                   [Follow] [Hide]
  FOR   Used ones keep 75% of the new price · few have them: 3 of the 12 sellers of phones that we read
  What you may pay   Used ones are asked for from 1,450 ₾. With 5% fee and 40 ₾ costs you break even at 1,337.50 ₾, so pay less.
  Look for one yourself: [mymarket.ge] [ss.ge] [all 6]                    Found one? [Save it with the browser button] [Type the price]

Too early to say (31)   Used goods and stock: the first answers about 19 December and 4 January.                   [Show]
```
**A cheap shop is no buyer.** Sign G compares what **shops** ask, and everybody else can buy at the cheap one too. So for each niche and each idea whose reason is another shop:
- The first line under AGAINST is always "A buyer can buy it at … for … too". 0.8 says this only while a sale is on (`SaleIsOn`), but a lasting difference is the usual case here. New: `ResellDoubt.BuyerCanToo`, which then takes the place of `SaleIsOn`.
- Beside what is left over stands the price that leaves nothing: `(price + costs) / (1 − fee)`, rounded up to 0.01. In the example a buyer who wants 52.68 ₾ less than the other shop asks takes all of it.
- "Where people sell such things": the boards of 6.3 for this kind, which the customer opens. Where a board that we read has current ads of the same model, their number and lowest price stand there.

**Not a score, not a forecast.** A card shows which signs speak for it, each with its number, its source and how many goods it is based on. "You can begin" always stands first. In a group the order is: number of signs that are met, then what is left over for its best idea.
### 8.2 Which signs the data can carry

| Sign | Carries? | Calculation | From when |
|---|---|---|---|
| **G. Other shops ask more** | **Yes**, for goods with a sure key. Today 70 goods are known in several shops. With 165 and more shops it will be more, how many is not known | Goods of the niche that at least 2 shops sell now, same measure, no doubt, no `evidence: false`. `g` = those where `ShopRow.Resell()` passes `IsLarge` and the break-even (0.8, 4.2). **Met: g ≥ 3 and g ≥ 20% of them.** Shown: g, how many, the middle difference in ₾ | First day |
| **F. Few sellers** | Yes for "few", with the sellers that we read | Shops with at least one in stock. **Met: 2 to 3 shops**, while the kind as a whole has at least 8 that are read. One seller is no proof of a market | First day. The text says "of the sellers we read" |
| **O. Sold out in several shops** | Yes, where a shop keeps sold-out goods in its list | Goods with a sure key in ≥ 3 shops that are `SoldOut` now in ≥ 2, or went from in stock to sold out in the last 14 days. **Met: ≥ 3 goods and ≥ 10%** | 14 days |
| **N. Stock numbers fall** | **Yes, about 30 shops** give a number of pieces, some only when few are left: miniso, adashop, sulakauri, organika, gardenshop, klg, geekprime, ee.ge, brickline, velvet, coffeehub, jinomusic … | For each thing the sum of all falls between two looks. A rise is a delivery and is not taken off. A fall of more than half **and** more than 10 pieces does not count: it can be a correction. **Only pairs of looks that both have a number count**: from "in stock" to "2 left" is no fall. **Met, all four in 14 days: ≥ 10 pieces; ≥ 5 goods; the pieces that went are ≥ 25% of the pieces at the first look; the goods that fell are ≥ 30% of the goods with a number.** Without the shares every wide kind of a large shop would pass (miniso.ge has 3,065 goods) | 14 days |
| **A. Ads disappear quickly** | Later, and only for few kinds. Boards whose whole list we read in 2 days without a pause (`days`, 4.1), and that say when an ad was placed: legkostore, and autospot for ads with a date. **Both are off until their rules were read**, so this sign has no source before D2. moedani (5 days a round, many ads of 2025), partsclub (5 days, no dates), yarmarka (ends ads by itself after about 6 weeks) and axl (264 ads of everything) are no source | Only ads whose first 14 days we watched: at our first look they were at most 2 days old. Two numbers for each ended ad: **shortest** = date of the ad to our last look, **longest** = date of the ad to the end of the round that proves it gone. A round of 2 days needs two whole rounds for that (`ProofBeganAt`), so the two are up to 6 days apart. Ads that vanish within 3 days of the end that the board sets itself (legkostore: 30 days) do not count. **Met: ≥ 12 ended ads, the middle of the longest ≤ 14 days, and ≥ half of all that were placed 14 to 45 days ago have ended** | 30 to 45 days after D2 |
| **U. Used keeps its price** | Yes, for a few iPhones first: breezy, gstore, mobilecorner (105 goods). For laptops mylaptop (109, with sold-out ones), gstore and breezy, hardly ever. **Not**: myline and usmobi (only "from" prices of the lowest grade), gamatech (single pieces, the state is only in a text that we do not take), timecenter (single luxury watches) | Phones: same `model` and memory. Laptops: same full part number or number of Apple (`A2179`), RAM and drive. Middle of ≥ 5 used prices of ≥ 2 sellers, divided by the cheapest new one that is current. `NotSaid` is in neither. **Met: ≥ 70%** | First week, probably for a few iPhones only |
| **W. Season** | Yes, Geostat for about 270 goods (0.8, 4.5). Own history after a year | Level now against the next high: **met when it is at least 8% and the high comes within the time that the customer gave** | First day |
| **R. The lowest price here rises** | Later | Cheapest price of each thing today against 30 days ago, same shops. **Met: ≥ 5 goods, middle +5%** | 30 days with looks |
| **P. Cheaper abroad** | **No source.** No site abroad was cleared for a program, and the customs numbers in our research are not verified. | Nothing is calculated. The calculator accepts a price abroad with its costs, typed by the customer | Never by itself |

**Examples of the calculation**
- **G**: 9 goods in several shops. Differences that pass: 150 ₾ (1,049 and 1,199), 130, 110, 95. `g` = 4, 44%. Middle (130 + 110) / 2 = 120 ₾. With 40 ₾ transport and a fee of 5% the first must bring (1,049 + 40) / 0.95 = 1,146.32 ₾. For 1,199 ₾ there would be 1,199 × 0.95 − 1,089 = 50.05 ₾ left over. The card says this number too, not only 150 ₾.
- **F**: "Guitars, left-handed": 2 of 11 music sellers that we read have one in stock. Met, and "Against: only 8 goods, so nobody may be looking for them".
- **O**: LEGO sets in 4 shops: 22 with a sure key in ≥ 3 shops. 4 are sold out in ≥ 2. 18%. Met.
- **N**: pieces seen at gardenshop: 9, 7, 7, 12, 10. Falls 2 + 2 = 4. The rise from 7 to 12 is a delivery. In the niche 9 goods have a number, together 41 pieces at the first look. 6 of them fell, by 13 pieces: 13 of 41 is 32%, 6 of 9 is 67%. Met: "13 of 41 pieces fewer, at 6 of 9 goods. They can be sold, moved or corrected." **Not met**: "Cups" at a large shop, 300 goods with 2,400 pieces, 45 goods fell by 70 pieces: 3% and 15%.
- **A**: 20 ads of "Laptops, MacBook Air" were placed 14 to 45 days ago, 14 have ended. Shortest: 2, 3, 5, 6, 7, 8, 8, 9, 11, 12, 14, 16, 18, 21 days, middle (8 + 9) / 2 = 8.5. Longest: 7, 8, 9, 11, 12, 12, 13, 14, 15, 17, 19, 21, 22, 26, middle (13 + 14) / 2 = 13.5. 14 of 20 is more than half. Met: "Gone after 8 to 14 days. Gone is not the same as sold."
- **U**: used 1,450, 1,490, 1,500, 1,550, 1,600 ₾ at 3 sellers, new from 1,999 ₾: 1,500 / 1,999 = 75%. Met. What one may pay, from the cheapest of them: 1,450 × 0.95 − 40 = 1,337.50 ₾.
- **W**: man's winter shoes, Geostat: August 83, October 98. `98 / 83 − 1` = 18%. In August with two months: met. In December: not met, and "When to buy" says when.

**Against it** (at most 4, the heaviest first): with G always that a buyer can go to the cheap shop too; the largest part of the goods has the same price within 3% in ≥ 4 shops ("many sell it for the same"); the best difference is under 30 ₾; food that does not keep or has a date; `large` (needs a car); newer models come often; "often copied" (perfume, sneakers, headphones, watches of known brands); warranty; needs a permit or papers (wine and spirits, medical devices); money tied up for longer than the customer gave; based on few goods; all from one shop.
### 8.3 When is it a niche
- **Where they come from**: each lowest kind that may be resold, alone, with a brand or with one `main` fact, and with both. At least 8 goods and 2 sellers, for used goods 8 goods and 2 sellers or boards. With about 280 kinds these are some thousand groups, made by SQL from `finds` once a day and after the first readings of a day.
- **Enough signs**, by risk, and the conditions of the customer hold:

| Risk | Needs |
|---|---|
| Careful (default) | 2 signs, one of them G, N, A or U; G counts only with barcode or code of the maker |
| Normal | 1 of G, N, A, U and any second one, or G alone with ≥ 5 goods |
| Open | 1 of G, N, A, U |

  F, O, W and R alone never make a niche.
- **Two groups, because signs alone are no purchase**:
  1. **You can begin**: at least one thing of it can be bought today, and its difference passes "How large" of 0.8 (4.2) with the break-even, the typed costs and the fee. The reference is what another shop asks, or our own history. Only these have "Begin with" and [Plan].
  2. **Worth watching**: enough signs, and no such thing. The card says the most one may pay: `lowest × (1 − fee) − costs`, rounded down to 0.01. `lowest` = the cheapest current price of the same thing at another seller, for used goods of the same model, memory and condition when there are at least 3 of them, never a "from" or converted price. The customer searches by hand through the links of 6.3, and a price that is typed or saved there goes into the calculator. No comparable price: "We cannot say what you may pay", and no number. A followed niche of this group gives a message when a thing falls below this number.

  U + F, N + F and A + F without a price to buy at are always group 2, also with risk "Open".
- **Narrow before wide**: a narrower group takes the place of the wider one only when its middle difference is at least 25% larger, or it has a sign more. Otherwise the wider one is shown, once.
- **What it costs to begin** (group 1): the cheapest three goods that pass the break-even, or one if three are above the money. Above the money: not shown, but counted: "7 more with 5,000 ₾".
- **Too early**: a sign whose days are not over says from which day on it can be judged: first reading of these goods + the days of the table. A niche without any met sign and with such a sign is "too early", never "not worth it".
- **Nothing to show is an answer**: "Nothing to begin with today. 5 are worth watching. 3 more would be shown with 'Normal'." No weaker things to fill the page.

**Never**: securities, crypto, currencies, gold, silver and other precious metals (jewellery of them too, its price follows the metal), weapons, ammunition and what belongs to them, medicines, tobacco, goods for adults. These kinds have `"resell": false`. Things with the condition `Copy` are never a part of a niche, an idea or a reference either. Hunting shops can be searched, and nothing of them becomes an idea or a niche. Shops with `evidence: false` are no reference, and their goods are no idea. The same for converted prices, "from" prices and goods without a known condition.
### 8.4 What the customer does with it
- **Open a niche**: its signs with the goods behind them (each opens), prices of all sellers, its ideas (the list of 0.8 with this filter), coverage as in 6.3, and how the signs changed since it was first shown.
- **Plan** (group 1, or with a price that the customer found) opens the calculator of 0.8 for the first thing. The reason is stored in `flips.evidence` with the niche, so that later the app can say: "Of 5 bought from this niche, 4 brought more than they cost."
- **Follow**: a message when a sign is met or lost, or when a thing in it gets cheaper than all were. At most one a day for a niche and 3 for all together. **Hide** is for good, and "Hidden (6)" brings it back. Home gets a block "Niches", hidden at first, as 0.8 does with new blocks.
- Chosen values are remembered. Defaults: 2,000 ₾, 2 months, no large things, all kinds, Careful, new and used.

**Words.** Allowed: "signs", "other shops ask more", "pieces fewer", "gone". Not allowed: demand as a fact, "sells well", "profit", "will". The line "We see prices and stock, not sales" is always there.

## 9. Tables: one more migration `AllShops`
After `20261204134536_Version08`, only additions. Read the warning about `dotnet-ef` in TECHNICAL.md, section 11.

| Table | Change |
|---|---|
| `sources` | `reader text null` (name of the system; null = a reader in code), `reader_row jsonb null` (only shops that the customer added), `first_for_me bool default false`, `terms_url text null`, `terms_read_on date null`, `terms_words int null`, `site_goods int null` (count that the shop says), `rules_answer text null` and `rules_answered_on date null` (`Read`, `Forbidden`, `NotSure`), `look jsonb null` (not null: only a look, 3.5) |
| `sources`, added while building | `trouble text null`, `trouble_since date null`: the health of 4.6, also after a restart |
| `shop_lists`, added while building | `round_cards int`, `whole_cards int`: the cards of this round and of the last whole one |
| `shops` | `evidence bool not null default true` |
| `shop_items` | `condition text not null default 'New'`, `price_from bool not null default false`, `variant_of text null` (number of the parent in the shop), `stock_count int null`, `attributes jsonb not null default '{}'`, `published_on date null`, `asked numeric null`, `asked_in text null` (both null: the price is in GEL). In the jsonb `sizes`, `InStock` may be null, old rows stay as they are |
| `shop_products` | `condition text not null default 'New'`, `facts jsonb not null default '{}'`, `fact_key text null` with an index, `kind_chosen bool not null default false` |
| `shop_prices` | `gap_days smallint not null default 0`, `currency text not null default 'GEL'` (of the asked amount), `price_from bool not null default false` and `condition text not null default 'New'` (both of that time, only like is compared with like). `UsualPrice`, `OwnHistory` and all verdicts read GEL only |
| `shop_stock`, new | `item_id, day, stock, stock_count`, key (`item_id`, `day`). Only when it changed. Two years are kept |
| `site_kinds`, new | `source_code, site_kind, kind_code, chosen_at`, key of the first two |
| `finds`, new | Section 6.2. Check: exactly one of `product_id` and `listing_id` |
| `niches`, new | `key` (`construction-sets|brand=lego|theme=technic`), `kind_code, facts, signs jsonb, against jsonb, goods, sellers, begin_gel, left_over_gel, most_to_pay_gel, lowest_gel, state (`Begin`, `Watch`, `Early`), early_until, calculated_on, first_shown_on`. Added while building part C: `ideas jsonb` (what can be bought today), `lowest_product_id`. The state is `Begin` or `Watch`; "too early" depends on the risk and is decided by the page |
| `niche_marks`, new | `key, followed, hidden, told jsonb`. Not touched when niches are calculated again |
| `settings` | `finds_version`, `facts_version` (text), and in the jsonb of `ShopSettings`: `Niches` (the choices), `FirstGroups`, `Lanes` = 8 |

- Enums are stored as names, so `PriceFor.NotSaid` needs no migration. `condition` is `New, Opened, Used, Copy, Ad, Auction, NotSaid`. The default `New` is only for rows of 0.8, whose shops sell new goods. Breezy is set to `Used` by the migration.
- The seeder adds a source and a shop for each row of `shop-sites.json` that is missing. It never changes what the customer set, and it never removes one: a row that is gone switches the source off with a reason.
- First start: migration, seeder, `ShopRepair` of 0.8, then the job `Facts` and building `finds`. With the 5,338 items of today this takes seconds. Reading begins after it.
- `analytics` views: the column list stays. New views `shop_facts` and `niches_now` for exports.

**Way back.** The copy of the database from before the upgrade and the built program in `backups/program-0.7`, as in [HANDOFF.md](HANDOFF.md#way-back-to-07). `backups/before-0.8` holds only the code of 0.7. `Down()` drops the new columns and tables, and takes away the new sites with their shops and goods, because the old program knows none of them. So the way back loses what was read there since the upgrade. Nothing is exported by itself before going back. To keep the prices for the eye, save `/api/export/shop_prices.csv?from=<first day>&to=<today>` by hand first. Purchases have no export: the dump from before the upgrade holds those of then, and later ones must be written down. Switching all new sources off, without going back, is always possible and loses nothing.

## 10. Endpoints
All below `/api`, wrong input gives 400 with the field, `types.ts` together with the DTOs.

| Request | Answer or change |
|---|---|
| `GET /finds?q&kind&condition&brand&shop&min&max&size&for&order&page&f.<fact>=` | `FindsDto(Kind, Understood[], Lines[], Total, Sellers, NotSaid{fact: n}, Filters[], Conditions{}, TooMany)`. `f.memory=256`, `f.screen=50-55`, several with `|`. A line is the `ShopLineDto` with `Condition, Facts[], PriceFrom, Asked, AskedIn, SizeSure, ListingId` |
| `GET /finds/coverage?q&kind` | `FindCoverageDto` (the name `CoverageDto` was taken) `(Known, CanBeRead, Read, In[], Later[], Outside[])`, each with name, reason code, goods, of how many, day, link with the words |
| `GET /shops/prices`, `/shops/search` | Stay for saved links and the extension, answered from `finds` |
| `GET /shops/unsorted`, `PUT /shops/unsorted/{source}` `{siteKind, kind or null}` | The page "Not sorted" |
| `PUT /shops/products/{id}/kind` `{kind or null}` | Correct one thing |
| `PUT /shops/products/{id}/same/{other}` `{same}` | Added while building: answer to "Perhaps the same" |
| `POST /finds/build` | Added while building: "Build the search again", 202, the job `ShopVerdicts` does it |
| `GET /sources` | + `Sells[], Reader, SiteGoods, Goods, RoundDays, NextOn, NeedsYou, TermsUrl, Own` |
| `PUT /sources` `{codes[], enabled?, firstForMe?}` | Many at once, gives the state before for Undo |
| `POST /sources/looks` `{address}`, `GET /sources/looks/{code}`, `POST /sources/looks/{code}/rules` `{answer}`, `POST /sources/looks/{code}/save` | Add a shop (3.5). A look runs in the background, and waits after the rules. Without the answer there is no request for goods |
| `POST /sources/{code}/rules` `{answer}` | For sites that are off with "rules not read completely". `Read` switches the site on, the others keep it off |
| `DELETE /sources/{code}` | Only own ones without things in use, and none that refused, is forbidden or "not sure" |
| `GET /resell/niches?money&days&large&kinds&risk&condition`, `GET /resell/niches/{key}` | `NichesDto(Begin[], Watch[], Early[], EarlyFrom, More)`, `NicheDto(Key, Name, Signs[], Against[], Begin, LeftOver, LeavesNothing, MostToPay, Lowest, Links[], SellAt[], Ideas[], Followed)`. `NicheSign(Code, Count, Of, Amount, Percent, Days, DaysTo, Sources[], From)` |
| `PUT /resell/niches/choices`, `POST /resell/niches/{key}/follow`, `/unfollow` (added while building), `/hide`, `/show` | |
| `GET /resell/ideas` | + `niche`, `LeavesNothing`, `SellAt[]`, from `finds.gap_*`, then the rules of 0.8 for the rows of the page |

## 11. The work
One developer after the other. Each reads this plan, PLAN_0.8.md and the code around it, writes the test first, and writes into TECHNICAL_SHOPS.md what was built differently. Environment: section 11 of PLAN_0.8.md (one heavy thing at a time, own artifacts folder, the app on 5080 is in use, no git commands that change something). **All readers are tested with `C:/Users/giorg/ge-deal-tools/samples-shops` only.** Live looks: at most 5 sites of different systems, robots.txt and 2 pages each, 5 seconds apart, and none of the 164 hosts that got more than 6 requests in the census.
### Part A: sources, readers, reading plan
1. `shop-sites.json` with its checks, `JsonGoods`, `HtmlGoods`, the settings of the systems, the 165 rows of 3.4. Then more rows, as long as time allows.
2. Migration `AllShops` (complete, so that nobody needs another one), seeder, `SourceCodes.Shops` and `ShopReader.Sites` from file and database.
3. `condition` with copies, `price_from`, `variants`, currency, cards without a price, sizes with unknown stock, `NotSaid`, `attributes`, `stock_count`, `shop_stock`, `gap_days` in `ShopDraft` and `ShopIngestor`. Breezy uses `condition`.
4. Storing a page in few questions. `ShopLanes`, limits, order of the first day, health, the guards of 4.6, rules once a month.
5. Safe addresses in the client `sites`. "Add a shop" without a screen, with its budget in `SiteClient`. Answers about rules.

*Useful alone*: the shops are read, and the lists of 0.8 show them. Until part B the old lists work in memory, so **part A is tried with at most 30,000 goods and is not upgraded alone**.
Tests: each row with its sample (price, old price, code, stock, sold out); `1.999 ₾`, `9<sup>.90</sup>`, `500<sup>00</sup>` is 500.00 and `1.250<sup>00</sup>` 1,250.00 (acoustic), `198<sup>00</sup>` 198.00 (netis), grandel's `2<sup>399</sup>` 2,399; georidersshop 26 and not 36, with 36 crossed out; `salePrice` 100 before `price` 130, and `price` when `salePrice` is null (form of satevzao); minor unit 0, 1 and 2; **currency**: denim 145 ₾ and not 56.20, bellemaison 43 € converted and a new rate makes no new price, autospot `100 $` and "by agreement" no price but 1,600 ₾ beside `≈ 618 $`, axl in dollars, yarmarka 94 and not 3,000 (rows only for the test, if theirs are not built), a page that changes to euro stores nothing; **no price**: a page with 60 of 100 goods without a price is no error, and a whole round with such cards still proves what is gone; a page where all known prices are missing is an error; **variants**: paradisi and myshoes are no "from" prices, chillout is; the `100მლ (სრული ფლაკონი)` of surneli costs 229.00 and has no "from" line beside it; **condition**: a product of gstore without `Condition` and a phone of myline are `NotSaid`; **used are** the RX 5500 XT, the PRO X 2 and the Vulcan Z of gamers.ge, the `მეორადი/კარგი` one of acoustic.ge and `USED (A)` of gstore, its `OPEN BOX` is opened; **copies**: `YAMAHA BL (copy)` of jinomusic, the Bianco Latte of ciel, and a row in the form of corners with `რეპლიკა` (made by hand, the sample has only originals), all without a key; the Poker Set of corners without the attribute is `NotSaid`; copy paper is no copy; monthly rates; three languages; page with prices × 100; 8 made-up sites of which 3 misbehave; two Shopify sites never together; pause kept in each lane (with a made-up clock); a day with the app off; order of the first 14 sites; a forbidden host in the file fails the test; each of the 25 sites of 3.4 is off until the answer, and gets no request; looks: localhost, `192.168.1.1`, a name that points to a private address, **a saved shop whose name becomes private later**, a terms address on another host, a redirect to another host, the seventh request (robots.txt, a redirect and an error are among the six), a restart while a look waits, a look that no lane takes, a host that refused and cannot be switched on, no request for goods before the answer about the rules; 100 cards in 0.5 s on a database with 500,000 goods.
### Part B: kinds, facts, finding, coverage
1. Kinds and words (English, Georgian with endings, Russian), `site_kinds`, "Not sorted".
2. `shop-facts.json` with its reader, at least 40 kinds from 14 groups, job `Facts`.
3. Keys of 5.3, with the 60 pairs. `UsedGoods`, `ResellIdeas`, `ShopVerdicts` and `ShopViewService` ask `condition` in place of `Kind.Used`.
4. `finds`: writing, building again, `/finds` with filters. Home, New Year, suggestions, ideas and exports read it. Listings of second-hand in it.
5. Census file and `/finds/coverage`.

*Useful alone*: search and lists of today are quick with all goods and know facts.

**Built** (see TECHNICAL_SHOPS.md, section 24, for what is different from this plan). Not built in part B: the texts of the screens, among them the test for the words "every" and "complete" and "This link does not work" (both built in part D); exports of shop lists (there are none in the code).

Tests: share and correctness of kinds on the 1,051 titles; each fact with its examples and the traps of 5.1; two values = not known; the 23 laptops, 20 TVs, 4 phones and 3 batteries of 5.1; a kind without `same` never gets a key from its title; iPhone 13 is not 13 Pro; a used iPhone stands beside the new one as today, after the group `used` is gone; size 38 in stock, not in stock, not said, and no message without a sure yes; 36 ⅔; a kind added in a test file works without code; the answers of `/shops/prices` before and after are equal on a copy of the real data; all questions of 6.2 with 500,000 goods under 500 ms (a test that is started by hand, with the numbers written down); coverage numbers add up; no word of "every" in the texts; used, opened, new and `NotSaid` never in one comparison.
### Part C: niche finder
1. Signs G, F, W, U (from the first day), then O, N, A, R with made-up histories.
2. Groups, thresholds, "You can begin" and "Worth watching" with the most one may pay, narrow before wide, against, too early, choices, marks, messages.
3. Endpoints, `flips.evidence` with the niche, ideas by niche.

*Useful alone*: the numbers can be read through the endpoint and checked against real goods before a screen shows them.

**Built** (see TECHNICAL_SHOPS.md, section 25, for what is different from this plan). Not built in part C: signs A and R (allowed to be cut first; A has no source before D2, R needs 30 days), `SellAt` (the census does not mark boards; `Links` has the sellers that we do not read), how the signs changed since a niche was first shown, and the doubt "money tied up for longer". The plan said "with one main fact"; U needs model and memory together, so two main facts are used.

Tests: each example of 8.2 with exactly these numbers; a niche and an idea with the reason "another shop" have `BuyerCanToo` first, and 1,146.32 ₾ in the example; a copy and a used card of gamers.ge are never a reference; **U + F, N + F and A + F without a price to buy at are never in "You can begin", with any risk**, and say 1,337.50 ₾ in the example; the wide group "Cups" does not pass N; from no number to 2 is no fall; goods of myline count for nothing; a delivery is no fall; a correction is no fall; an ad that ended with the time of the board does not count; a sign one day too early says the right day; a hidden niche stays hidden after the next calculation; nothing of gold, weapons, medicines or `evidence: false`; a plan from a niche keeps its reason; empty result; the whole calculation for 500,000 goods under 60 seconds and without blocking a page.
### Part D: screens
1. The find page with filters, conditions and coverage. Kind and search lead to it.
2. Sources page, first question, "Read their rules", "Add a shop", "Not sorted".
3. Niches: both groups, one niche, what one may pay with the links, the price that leaves nothing, where to sell, choices, follow, hide, Home block.
4. Product page: facts, condition also when it is not said, "Perhaps the same", stock, sizes that are not sure, "from" and converted prices.
5. Mock data for every state and every empty state, texts in `en.ts`. README, OVERVIEW, HANDOFF.

Tests: filters in the address and back; a removed filter; "do not say it"; links open with `noreferrer` and the right words, also Georgian ones; 300 sources scroll and filter without a jump; many at once with Undo; each reason and each sign has its sentence. By eye: 360, 768, 1280 px, light and dark, keyboard only, text at 200%.

**Built** (see TECHNICAL_SHOPS.md, section 26). Not built in part D: the Home block of niches (allowed to be cut), "where people sell such things" (no such list, see part C). The page of a kind is the find page; old addresses with filters of offers go to the list of offers. By eye only at 390 and 1280 px, light and dark; 768 px, keyboard only and text at 200% were not looked at.

## 12. Acceptance: what a person can try
**Ten products from ten groups, and two more** (TV, car battery), after the first two days of reading, ee.ge after five. For each: the list has at least the sellers named, the filter works, three random rows opened in the shop have the same price (if the shop did not change it since), and the coverage box names the missing sellers.

| Type | Filter | Must be in it, if the shop has it then | Must be named as missing |
|---|---|---|---|
| iphone 256 | Model, memory, colour, new or used | ispace, and ee, zoommer and pc.ge in part; gstore, mobilecorner, breezy and gamatech (used). myline under "Not said", when it is on | mymarket, alta |
| tv 55 inch | Inches, resolution | ee, apollo | alta, extra |
| corner sofa | Width, colour | chillout, interiorismo, exposhop (sofa beds), bellemaison with "converted from €" | jysk |
| washing machine 9 kg | Kilos, depth | flashmarket, apollo, technoshop | extra, veli.store |
| drill 18v | Volts, battery included | protools (in part), asbshop, holst | powertools |
| winter jacket women M | Size, for whom | dressup (sure sizes), topsport, sportmaster ("whether M is there is not said") | lcwaikiki, kiabi |
| lego technic | Pieces, age | kubiki, brickline, babyhouse | piccolatoys |
| winter tyres 205/55 r16 | Size, season, pieces | autospot and moedani as ads, **when their rules were read and they are on**. Else and perhaps anyway no seller at all, and then the page says so and names both with "Read their rules" | myparts, Tegeta, Amboli |
| perfume 100 ml | Millilitres, EDP or EDT | ciel (its replicas only with the tick "Copies"), full bottles of surneli. aromati sells 2 to 14 ml and cannot be here | lessenceparfums |
| cat food | Kilos, dry or wet | myjumanji, pet-me, vethub, 4pets | zoomart |
| guitar | Type | mireli, geovoice, acoustic (used ones apart), jinomusic (its "copy" only with the tick) | musichouse |
| car battery 60 ah | Ah, with or without exchange | otogeorgia, as a "from" price until its variants are read. A battery with the price 0 is not shown as an offer | akumulatori, Tegeta |

Then:
1. First start: choose "Tools" and "Children". After 30 minutes with the PC on, both have goods, and each other large group has at least one shop.
2. Type an ISBN, a LEGO number, "диван", "sopa" and "divani": the right things, or an honest nothing.
3. "used" and "new" of the same phone are two lines with two histories, and no verdict compares them.
4. Under each list: who is in it, how fresh, who is not. One click opens mymarket in the browser with the words. Save one page there with the extension where this is allowed.
5. Sources: filter "Needs you", choose 10, switch them off, Undo. Add a small WooCommerce shop that is not in the list: its rules come first, and its goods only after your answer. Save it. Open a site under "Read their rules", read the page, switch it on. Try `https://192.168.1.1`, `https://localhost`, and `https://bigdeal.ge`: each is refused at once with its own reason, and no request is sent.
6. Not sorted: give the largest category a kind. All its goods move, and the next reading keeps it.
7. Switch the PC off for a night and a day. Nothing is lost, the next day reads on, and the page says what is late.
8. Niches with 2,000 ₾: each card has numbers that open the goods behind them. In "You can begin" the first thing can really be bought for the price, and the calculator gives the same number. In "Worth watching" the calculator gives 0 ₾ left over for the price named there. In the first weeks both can be empty, then "Too early to say" has the days. Choose 50 ₾: an empty answer that says what would be possible. Hide one, come back tomorrow.
9. With all goods inside: no list, filter or search takes longer than half a second on this PC. Not met after part B (6.2): no upgrade until it is, or until the owner accepts the numbers.
10. Cut the cable during reading, and stop one site by hand: all others go on.

## 13. Not built, and why
| Idea | Reason |
|---|---|
| Reading mymarket, myauto, myparts, Tegeta, Facebook, or anything by a browser in place of a refused request | They refuse or forbid it. A person opens them with one click |
| Understanding unknown shops by themselves, learning selectors | Wrong prices without anybody noticing |
| An outside service that sorts goods or reads facts | Our data would leave this PC, many robots.txt files allow use as a reference only, and an answer would not be the same twice |
| Facts from descriptions or pictures | We do not store them |
| Reading each product page for more facts | 819,000 requests. Only tracked goods have their page read, as in 0.8 |
| Sign "only few sizes left" | Today only dressup says the stock of each size. Worth it when at least 5 shops do |
| Prices of the variants in **every** WooCommerce shop | The open list can give them, 100 in a request (3.3, 5), but this was seen only at a few shops, and each new address is asked only after a person looked. The others keep "from" prices. Later it is one word in the row |
| `pg_trgm`, a search server, a second database | Measured: not needed |
| Prices abroad by themselves | No source was cleared, customs numbers are not verified |

## 14. Decisions for the owner, and risks
**Decide before the upgrade. Until then the careful answer is built in.**
- **D1, Shopify** (12 shops, about 10,000 goods: manga, trading cards, office furniture, drones). Some carry a text that asks shopping agents to identify themselves. Until the owner says yes, they are switched off.
- **D2, what a person has to look at.** (a) and (b) are listed at the end of MARKET.md. (a) The 25 sites of 3.4, together 380,000 goods. 13 of them have a row in part A, which waits for the answer. The others get one when it is yes. First moedani and autospot (without them there are nearly no tyres), then kontakt, myline and aromati, then imart, primeshop, legkostore. What the owner has read before the upgrade is on from the first day. (b) Shops that have no row yet, elis.ge (47,251 goods) is the largest. One that was read and forbids nothing becomes a row. (c) One look in the browser, no rules: `https://otogeorgia.ge/wp-json/wc/store/v1/products?type=variation&per_page=100`, and the same at rusagro.ge. If it shows a list with `parent`, `variation` and prices, the row gets `variants`, and car batteries have exact prices.
- **D3, data**: about 0.12 GB a day at delivery, 0.37 GB with all 286. imart and primeshop are 11% of these requests. Leave them off with a limited connection.

**Risks**
- **Nobody has read these shops for more than one day.** Some will refuse, perhaps many. Then the coverage box changes, and nothing else. If more than 30 of 165 refuse in the first week, lower the pages a day for all before adding more.
- **How many goods join is the largest unknown.** Few shops have barcodes, most codes are their own. If little joins, G stays small, and the niche finder lives on N and U, later on A. **With "Careful" the page will most likely be empty for the first 2 to 6 weeks**, except for goods with barcodes and LEGO numbers, and much will stand in "Worth watching" and not in "You can begin". The page must say so on the first day.
- **A difference between two shops is no proof of a buyer.** Perhaps nobody pays a private person the price of the dearer shop. Only purchases that the customer enters can show it (8.4).
- **"Can be read" means that no ban was found**, in robots.txt and in the rules that could be found. It is no permission and no legal advice. The customer also resells, and rules for personal use only were counted as forbidden for this reason.
- **Converted prices are up to 6 days behind the rate**, and a shop may take another rate than the bank. That is why they count for nothing but finding.
- **Kinds by words make mistakes.** The test shows how many on the samples. Real data will have others.
- **Titles of private ads can hold a name.** Phones are removed, names cannot be recognised safely. Ads leave the search after 60 days without a look.
- **The speed was measured with made-up goods**, on this PC, without the app beside it. Part B measures again with real ones.
- **Memory of this PC is nearly full.** 8 pages at once are at most 80 MB. If the app needs more than 600 MB in the test with 500,000 goods, use 4 lanes.

**If time is short, cut in this order**: signs A and R, the rule page once a month, auctions, the Home block for niches, rows beyond the 165 (4.3 and 12 need none of them, but sign A needs legkostore). **Never cut**: the traps of 3.3 with the currency, conditions and copies kept apart, the two groups of 8.3, the first line under AGAINST, the coverage box, "too early to say", safe addresses.
