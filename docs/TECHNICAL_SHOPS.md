# Shops: technical design

> For version **0.7**, 2026-12-04. All three parts are built. It does not run on port 5080 yet. Where the work found a better way, this text says what is built. What and why: [PRODUCT_SHOPS.md](PRODUCT_SHOPS.md) (**P**, with its section). Sites: [research/shops.md](research/shops.md) (**R**). The code of today: [TECHNICAL.md](TECHNICAL.md) (**T**), whose rules stay. Status: [HANDOFF.md](HANDOFF.md).
> "(unverified)" = never seen on a real answer.

> **Version 0.8** adds section 21. Where it says something else than the sections before it, section 21 is right. Plan: [PLAN_0.8.md](PLAN_0.8.md).

> **The whole market** adds section 23, and it is right where it differs from all sections before it. Plan: [PLAN_MARKET.md](PLAN_MARKET.md). Sites: [research/market.md](research/market.md).

Contents: 1 Decisions · 2 Parts of the code · 3 Database · 4 Kinds, size, unit price · 5 Which product is it · 6 Prices and history · 7 Verdicts · 8 Reading · 9 The sites · 10 My list and messages · 11 Type a price, save a page · 12 Search · 13 Settings · 14 HTTP API · 15 Web app · 16 Extension · 17 Tests · 18 Upgrade and way back · 19 The three parts of the work · 20 Open points · 21 Version 0.8 · 22 Version 0.8: web app · 23 All shops, part A · 24 All shops, part B · 25 All shops, part C

---

## 1. Decisions

| # | Decision | Reason |
|---|---|---|
| 1 | Shops get **their own tables**. `listings`, `products`, `own_prices`, rules and valuation are not touched | P 5: nothing of a shop may reach second-hand numbers. Separate tables make this true without a filter that somebody can forget |
| 2 | All new names begin with `Shop`. | `Product`, `IProductService`, `/products` are taken by second-hand |
| 3 | History belongs to the **shop item** (one thing at one shop on one site), not to the product | A better matching rule later moves items between products and breaks no history. So the facts that were read (barcode, code, brand, size, kind) stand at the item too |
| 4 | One row in `shop_prices` = **one period with the same price**. A look with the same price only moves its end | "Only on change" keeps the table small. The period still knows first look, last look and number of days with a look, which the verdicts need |
| 5 | Kinds of shops are a file in the code, `shop-kinds.json`, **not** rows of `category_nodes` | About 15 places read that table. "All 17 kinds", live checks and the placing of site categories would change |
| 6 | Reading uses the **same** `SiteClient`, limiter, daily count and stops, with a new `RunKind.Shop`. robots.txt is checked inside `SiteClient` | One door to the sites. No reader can forget the check |
| 7 | HTML is read with generated regexes, like `GancxadebebiConnector` | No new package. The samples can be read this way |
| 8 | The answer of a shop is not kept in `data/raw` | Pages have pictures and descriptions, up to 4.3 MB. We keep facts only |
| 9 | Verdicts are computed and stored, not worked out for each screen | Lists are sorted by them. They change only with a reading, a setting, or the day |
| 10 | "Current" is counted in **Tbilisi days**: seen today or on one of the 7 days before | Then time alone changes a verdict only at midnight, and one calculation a day is enough |
| 11 | Shop settings have their own column and address | `PUT /settings` replaces everything and computes second-hand again |
| 12 | Prices are in lari only. A shop needs no exchange rate | All ten sites name lari. Another currency is refused |
| 13 | Adding a shop by its address is **not built** (P 7.3). The safe check of an address is, because typed links and saved pages need it (11.3) | The rules for a later version are written there too |
| 14 | No raw SQL engine, no search index, no new service. Lists are filtered from light rows in memory | About 20,000 items are expected. Measure before anything bigger |

**Where this design is stricter or different from a plain reading of the plan**

| Point | What is built |
|---|---|
| `6x0.5 l` | The size is 0.5 l, the 6 is a box and is ignored (P 3.2). If it was a real pack of six, its price per litre comes out too high. That can hide a good price, but it can never make a wrong "cheapest" |
| Same barcode, different known size | Not the same. Both lines stay. One of the two facts is wrong and we do not know which |
| A higher price that stays 30 days | Is normal too. Otherwise "Above its usual price" would never end |
| robots.txt and "1 page a day" for ekalata | robots.txt has its own count, at most 4 requests a day (two tries with their retry), outside the pages of the day. Normal is 1. So ekalata gets its page |
| Shops of one pricechek page | Are one product, because the site says so. The place words name the site, and a difference over 40% is a question as always |

**What part 1 changed in this design**

| Point | What is built, and why |
|---|---|
| Kinds have up to three levels and no "other" below each group | What the words do not decide stays in the group itself. An "other" for each group would be the same list with one more name |
| Order of the search for a kind | 4.1. The category of the site first, then the longest entry of words. Never a guess between two |
| Comparison per unit in a kind | Only for kinds with a unit and without the mark `mixed` (sweets, meat and sausage are many things) |
| `unitBelowKind` | From 10% below the middle. Without a limit half of all lines would have this fact |
| `sawFall` | Only when the present price began at most 30 days ago and we had looked at most 7 days before |
| Questions | The two that need only the item itself (earlier price of pricechek, own usual price) come before the comparison of the shops. Else a wrong price would first make another one doubtful |
| The middle of a kind | Each product counts once, with its cheapest price. Typed prices do not count |
| A line of My list | Has `size_name` too ("42", "M"). P 6.7 asks for jackets in a size, and a size of clothes is no amount |
| `PUT /sources`: `readEveryDays` | Null = it stays, so a window that does not know it changes nothing |
| Phone numbers | The forms live in `Core/Catalog/PhoneNumbers.cs`. `Scrubber` and `ItemInput` use them from there, with the same results as before |
| `ShopSettings` | In `Core/Model/Shops.cs`, with the enums of shops |
| Storing a page | One transaction with one lock (`pg_advisory_xact_lock`), so a typed price and a reading cannot make the same product twice |

---

## 2. Parts of the code

```text
GeDeals.Core/Shops/        kinds, size, identity, storing a draft, safe addresses    (no site, no verdict)
GeDeals.Collectors/Shops/  robots.txt, 8 readers, what to read next, standard product data
GeDeals.Valuation/Shops/   verdicts, lists, product page, My list
GeDeals.Api                endpoints, the Shops job
web/, extension/           screens, one more window
```

Collectors and Valuation do not know each other (as today). What both need is in Core.

| File (new) | Content |
|---|---|
| `Core/Shops/shop-kinds.json`, `ShopKinds.cs` | Tree of kinds, words, marks, categories of the sites (4.1) |
| `Core/Shops/shop-brands.json`, `ShopBrands.cs` | Spellings of brands: `["Coca-Cola", "coca cola", "კოკა კოლა"]`. Those seen, and large ones for coffee, sweets and household whose name is no other word. Their Georgian spellings were not seen on a site |
| `Core/Shops/ShopText.cs` | Words of a title without signs (4.1) |
| `Core/Shops/ShopSize.cs` | Size from a title (4.2) |
| `Core/Shops/Barcode.cs` | Real barcode or not |
| `Core/Shops/ShopDraft.cs` | What a reader hands over (8.5) |
| `Core/Shops/ShopFinder.cs` | Which shop is it (3.1) |
| `Core/Shops/ShopIdentity.cs` | Keys of a product (5) |
| `Core/Shops/ShopIngestor.cs` | Draft → item, product, price period (6) |
| `Core/Shops/PublicAddress.cs` | Safe address or not (11.3) |
| `Core/Entities/Shops.cs`, `Core/Dtos/ShopDtos.cs` | Tables, contract |
| `Valuation/Shops/UsualPrice.cs`, `ShopVerdicts.cs` | Pure functions, no database |
| `Valuation/Shops/ShopPriceService.cs` | Loads, computes, stores the verdicts |
| `Valuation/Shops/ShopViewService.cs` | Home, lists, product page, search |
| `Valuation/Shops/ShopTargetService.cs` | My list |
| `Collectors/Http/Robots.cs`, `Collectors/Shops/ShopConnector.cs`, `ShopPlan.cs`, `ShopReader.cs`, `Cards.cs` (what the readers of HTML share), one file for each reader | 8, 9 |
| `Collectors/Shops/StandardProduct.cs`, `ShopPageImporter.cs` | 11.2 |
| `Api/Endpoints/ShopEndpoints.cs` | 14 |

Interfaces in `Core/Contracts/Services.cs`:

```csharp
public interface IShopReader           { Task<bool> IsDueAsync(CancellationToken ct); Task<ShopReadResult> ReadNextAsync(CancellationToken ct); /* RoundsAsync for /sources, PlannedAsync for a kind without prices */ }
public interface IShopPriceService     { Task RecalculateAsync(IReadOnlyCollection<long>? productIds, CancellationToken ct); }   // null = all
public interface IShopViewService      { /* one method for each GET of section 14 */ }
public interface IShopTargetService    { Task<ShopTargetPreviewDto> PreviewAsync(ShopTargetInputDto input, CancellationToken ct); Task EvaluateAsync(CancellationToken ct); /* list, add, change, delete */ }
public interface IShopPageImportService{ Task<ShopPageResult> ImportAsync(ShopPageInputDto input, CancellationToken ct); }

/// <param name="RunId">Null: nothing was due any more.</param>
public sealed record ShopReadResult(int? RunId, IReadOnlyCollection<long> ProductIds);
```

---

## 3. Database

One migration, `Shops`. **It creates tables and adds columns that are empty or have a default. It changes no row of `listings`, `listing_snapshots`, `daily_market_prices` or any other history.** Style as today: snake_case, enums as text, `numeric(14,2)` for money, `Json(...)` for jsonb, `timestamptz` in UTC.

### 3.1 New tables

**`shops`**: who sells. A chain is one row, whatever site shows it.

| Column | Type | |
|---|---|---|
| `code` PK | text | `2nabiji`, `nikora`, `alta`, or the host for a saved page (`icrshop.ge`) |
| `name` | text | "2 Nabiji" |
| `url` | text null | Start page. Its host joins saved pages with this shop (below) |
| `own_source_code` | text null → `sources` | The site of the shop itself. It wins over ekalata and pricechek |
| `private_use` | bool | Never in "To resell" |
| `rules_seen_at` | timestamptz null | The tick "I looked at the rules of this shop" |

Seeded: the 10 sites' own shops and the 16 chains of ekalata. Four of them are the same chain and so the same row: `ori-nabiji` → `2nabiji`, `europroduct`, `zgapari`, and later `agrohub`. Also seeded, because R names their sites: Alta (`alta`, alta.ge), Kontakt Home (`kontakt-home`, kontakt.ge), Zoommer (`zoommer`, zoommer.ge), and the `url` of the chains that the sample of ekalata names itself (Agrohub, Ambari, Daily, Goodwill, Libre, Magniti, Nikora, Spar and others). Carrefour, Gvirila, Kalata and Universami have none there, and nobody has looked for it.

**Which shop is it?** One function, `ShopFinder`, for readers, typed prices and saved pages. A wrong second shop would make "Cheapest of 2 shops" out of one chain.
1. A saved page: the shop whose `url` has this host. `www.` is ignored, and one host may be a subdomain of the other (`zgapari.ge` and `online.zgapari.ge`).
2. A name (pricechek, typed): the shop whose code or name has the same letters and digits. "2 Nabiji" is `2nabiji`, not a new `2-nabiji`.
3. None: a new shop. Code = the host, or the words of the name (`ShopText`) with `-` between them: `ispace-apple`.

**`shop_products`**: one thing with one identity.

| Column | Type | |
|---|---|---|
| `id` PK | bigint | |
| `barcode` | text null, unique when not null | Only a real one (5.1) |
| `code_key` | text null, unique when not null | `nike:io1058010`, or `pricechek:v641645284315` |
| `name_key` | text null, index | Brand, kind, size and all words (5.3) |
| `model_key` | text null, index | Same model in other colours |
| `kind_code` | text, index | Code of `shop-kinds.json`. No foreign key, the file is in the code |
| `brand`, `model_code`, `colour` | text null | As shown |
| `detail` | text null | What separates it from its neighbours: "3.2%", "without sugar" |
| `size_amount`, `size_unit` | numeric(12,4) null, text null | In l, kg, piece or m² |
| `for_whom` | text null | `Women`, `Men`, `Children`, `Unisex` |
| `search_text` | text | Titles of its items, brand, code, words of its kind, through `ShopText.Words`, one space between them |
| `created_at` | timestamptz | |

**`shop_items`**: this product at this shop, read in this place.

| Column | Type | |
|---|---|---|
| `id` PK | bigint | |
| `product_id` → `shop_products` | bigint, index | Can change when the matching gets better |
| `shop_code` → `shops` | text, index | |
| `read_on` | text | Code of the source, or `saved`, or `typed` |
| `external_id` | text | Unique together with `read_on` |
| `list_key` | text null | The list it was found in. Lists with watched goods are read first |
| `title`, `url` | text, text null | Title as on the site, cut at 300 characters, phone numbers removed, see below |
| `barcode`, `maker_code`, `brand`, `size_amount`, `size_unit`, `kind_code` | as in `shop_products`, all null when not known | **As read from this item.** `shop_products` is worked out from them (5.4). Raw pages are not kept, so they could not be found again |
| `place` | text | `Online`, `OnlineOnly`, `BranchOnly`, `ChainOffer`, `SeenOnPricechek`, `Saved`, `Typed` (words of P 3.4) |
| `stock` | text | `Unknown`, `InStock`, `Low`, `SoldOut` |
| `sizes` | jsonb | `[{ "name": "M", "inStock": true }]`. Empty = not known |
| `first_seen_at`, `seen_at`, `seen_on` | timestamptz, timestamptz, date | `seen_on` is the Tbilisi day, index |
| `price`, `price_for` | numeric(14,2), text | `Piece`, `Kg`, `Litre`, `M2`, `Set` |
| `old_price` | numeric null | Only when higher than `price`. On pricechek it is the earlier price that the site saw |
| `offer_from`, `offer_until` | date null | Last day of the offer, inclusive |
| `unit_price`, `unit` | numeric(14,4) null, text null | Ours (4.3) |
| `check_size` | bool | Below a quarter of the middle of its kind |
| `verdict` | text | `CheckFirst`, `CheaperElsewhere`, `GoodPrice`, `AboveUsual`, `Normal`, `TooEarly` |
| `facts` | jsonb | `List<ShopFact>`: the reasons of the verdict and the facts of P 4.2 |
| `rank`, `rank_pct` | smallint, numeric(6,2) | Order "Best first" |

**Phone numbers in titles.** `Scrubber.RedactPhones` removes every 9 digits with signs between them. For shops this is too much: it makes "საახალწლო ნაძვის ხე 9150-12 240 სმ" (a Christmas tree, 240 cm) to "[...] სმ", and it hits 3 of the 12 cards of the pricechek sample. So:

| Title | Filter |
|---|---|
| Read from one of the ten shops, or typed by the customer | `Scrubber.RedactMobile`, new: only a Georgian mobile number (9 digits from 5 on, in the usual groups, with or without 995) |
| Saved with the extension | `Scrubber.RedactPhones` as today, after barcode and maker code were taken out. Such a page can be of anybody, so the strict one stays, also if it costs a size |

The number forms exist already as `ItemInput.Mobile`. They move to `Scrubber`, and `ItemInput.CleanUrl` uses them from there with the same result. Its exception for a number behind `/` or `=` is for addresses only: a title has none, because "/599123456" in a title is a phone number. `ItemInput.Clean` does not change.

Price, offer, seen and verdict stand here so that a list needs one table and its product. The truth about the past is in `shop_prices`.

**`shop_prices`**: periods. Never deleted, never changed except the end of the newest one.

| Column | Type | |
|---|---|---|
| `id` PK | bigint | |
| `item_id` → `shop_items` | bigint, index with `first_seen_at` | `Restrict` |
| `price`, `price_for`, `old_price` | as above | `old_price`: the latest claim in this period |
| `reduced` | bool | Had a higher old price |
| `offer_from`, `offer_until` | date null | The latest |
| `first_offer_until` | date null | The last day that the shop named when we first saw this price. Never changed |
| `first_seen_at`, `last_seen_at` | timestamptz | |
| `look_days` | int | Different Tbilisi days with a look |

**`shop_lists`**: where we are in each list of pages (8.3).

| Column | Type | |
|---|---|---|
| `source_code` + `key` PK | text | `2nabiji` + `kola` |
| `kind_code` | text null | What it mostly brings |
| `next_page` | int | 1 at the beginning |
| `total_pages` | int null | As the site says |
| `round_done_on` | date null | When its last page was read last |
| `failed_at` | timestamptz null | Try again an hour later |
| `left_out` | int | So many pages one after the other did not work and were left out (8.3) |
| `cut` | bool | A 2 Nabiji page with exactly 24 products: probably more exist |

**`shop_targets`**: the lines of My list.

| Column | Type | |
|---|---|---|
| `id` PK | int | |
| `product_id` null, `kind_code` null | | Exactly one is set (check constraint) |
| `brand`, `size_amount`, `size_unit`, `size_name`, `for_whom`, `shop_code` | null | Null = any. `size_name`: a size of clothes or shoes that is in stock. `for_whom`: `Women`, `Men` or `Children`, only for clothes and shoes. Unisex goods fit women and men, as in the filter of a list |
| `good_price` | bool | Else `amount` |
| `amount`, `per_unit` | numeric null, bool | "3 ₾ or less", each or per litre |
| `active`, `created_at` | | |
| `told` | jsonb, default `[]` | `[{ "itemId": 7, "price": 1.99, "at": "…" }]`: what was told, or was there when the line was made. One entry for each item, the newest. `price` is in the measure of the line (each or per unit) |
| `reached` | bool | At the last evaluation |

### 3.2 New columns

| Table | Column | |
|---|---|---|
| `sources` | `read_every_days` int, default 1 | 1, 2 or 7. Only shops use it |
| `sources` | `robots_text` text null, `robots_read_at`, `robots_failed_at` timestamptz null | Text kept for a day, at most 100 KB. `robots_failed_at` = last try without a usable answer, null after a good one (8.2) |
| `settings` | `shops` jsonb, default `{}` | `ShopSettings` (13) |
| `alerts` | `shop_target_id` int null, `shop_item_id` bigint null | `SetNull` for the target: a deleted line leaves its old messages |
| `alerts` | `seen_at` timestamptz null | Only shop finds use it, for the number at the top right |

New enum values are text, so they need no migration: `RunKind.Shop`, `RunKind.Robots`, `StopKind.Forbidden`, `AlertKind.ShopPrice`.

### 3.3 Views for CSV

`AnalyticsViews.Create` is used by the old migration `WholeMarket` and **must not change**. A new constant `CreateShops`, run by the new migration, adds two views:

| View | Columns | Day |
|---|---|---|
| `analytics.shop_products` | One row for each item: product, kind, brand, size, barcode, shop, read on, title, price, price for, unit price, old price, offer days, stock, verdict, link, `seen_day` | `seen_day` |
| `analytics.shop_prices` | One row for each period: item, product, shop, title, price, price for, reduced, old price, offer days, `first_day`, `last_day`, `look_days` | `last_day`, so a price that began long ago is in the file |

Both go into `DayColumns`, so `GET /export/{name}.csv` works for them without new code. Its `category` filter is for second-hand: with a shop view it answers 400.

### 3.4 Size

Expected: 20,000 items, 1 to 4 periods each in a month. Under 50 MB. `pg_dump` and the 14 daily copies stay small.

---

## 4. Kinds, size, unit price

### 4.1 Kinds

`shop-kinds.json`, embedded like `category-tree.json`:

```json
{ "code": "milk", "parent": "food", "en": "Milk", "words": ["milk", "რძე"], "not": ["კოქტეილი", "შოკოლადი"],
  "unit": "l", "keeps": false, "sites": { "ekalata": ["milk"], "2nabiji": ["skhva-rdzis-natsarmi"], "europroduct": [] } }
```

| Field | Use |
|---|---|
| `words` | Search, and finding the kind in a title. English and Georgian. Compared by `ShopText.Words` (below), whole words |
| `not` | A title with such a word is not of this kind. The sample has "რძის კოქტეილი" (milkshake) in the milk category of 2 Nabiji. "Other soft drinks and juice" has `კოლა` and `cola` here, because Zgapari writes `გაზ.სასმელი` (fizzy drink) before every cola too |
| `unit` | `l`, `kg`, `piece`, `m2` or none: the unit in which the kind is compared |
| `byWeight` | A title of exactly 1 kg without a real barcode has the price for 1 kg (4.2). Only fruit and vegetables, meat and sausage, fish |
| `keeps` | May say "To store" (P 5), and stands in the New Year table before 24 December |
| `sized` | `clothes` or `shoes`: has sizes and groups |
| `newYear` | `tree`, `table`, `presents`, `warm` |
| `noReader` | A kind that no shop lets us read (tires, medicines, pet food), for the text of P 9 |

| `marks` | Brands that are this kind by themselves: Pepsi and iCola are cola without the word |
| `fixed` | Words that say nothing more inside this kind (5.3) |
| `mixed` | Many different things with one unit. No comparison per unit with the rest of the kind |
| `rest` | A lowest kind that only says "not recognised" |

Top kinds: Food and drinks, Household and body care, New Year, Presents, Clothes and shoes, Electronics, Appliances, Home, Tools and building, Kids, Sport, Books, Other. The children of the first four are those of P 8. The others **reuse the codes of `category-tree.json`** (`toys`, `books`, `tvs`, `laptops`, `shoes` …) and take their English name from there. New below Clothes: `jackets`, `dresses`, `trousers`, `sweaters`, `t-shirts`, `underwear`, and `boots` below Shoes. A test checks that every reused code exists and that no new code is used there.

**`ShopText.Words(text)`**: every sign that is no letter and no digit becomes a space, except a point or comma between two digits, which becomes a point. Then `SearchText.Words`. Shops need this because their titles glue signs to words, and `SearchText` splits only at spaces:

| Title on the site | `SearchText.Words` | `ShopText.Words` |
|---|---|---|
| `გაზ.სასმელი /RC კოლა/0.5ლ პეტი` | `gaz.sasmeli`, `/rc`, `kola/0.5l`, `peti` | `gaz`, `sasmeli`, `rc`, `kola`, `0.5l`, `peti` |
| `წყალი/საირმის ნაკადული/ 1ლ პეტი` | `tsqali/sairmis` … | `tsqali`, `sairmis` … |

It is used for everything of shops that compares words: kinds, `not` words, brands, `name_key`, `search_text`, the question of a search, hidden words. `SearchText` is not changed, second-hand uses it. `ShopSize` reads the title as it is, before the signs are gone.

**Which kind has a draft?** In this order:
1. The category of the site: its code in `sites`, else the words of its name. A lowest kind ends the search, unless the title has one of its `not` words. Then its parent is the group.
2. The words of the title. The longest entry wins, a lowest kind goes before a group. When step 1 found a group, only what is below it is tried.
3. The group itself. With no group: `other`.

Never a guess between two. How many items of a site ended in step 3 is counted from the table and shown in Sites ("not recognised").

**Tobacco is dropped** before storing: the three slugs of R and `eleqtro-sigareti-103` are not in the lists, and a title with a tobacco word is skipped.

### 4.2 Size from a title

`ShopSize.Parse(title) → (Amount, Unit)?`, pure, generated regexes. A field of the site is used before the title only for ekalata (`quantity` and `unit`), and only when the title does not say something else.

| Title | Result | Rule |
|---|---|---|
| `2 ლ`, `2,0ლ`, `1ლ.`, `2 l` | 2 l, 2 l, 1 l, 2 l | Comma or point. Space or none |
| `930მლ`, `1000მლ` | 0.93 l, 1 l | |
| `900 გრ`, `350 გ.`, `530გრ`, `500 g` | 0.9 kg, 0.35 kg … | |
| `1კგ`, `(ქართული)1კგ` | 1 kg | When the kind is `byWeight`, the title says exactly 1 kg, and there is no real barcode (5.1): the price is for 1 kg (`PriceFor.Kg`). Else it is a pack of 1 kg (`Piece`). The vegetables by weight in the sample of 2 Nabiji all have a number that begins with 2, the packed mushrooms have a real barcode |
| `6x0.5 l`, `6*750მლ.`, `20*0.5 ლ` | 0.5 l, 0.75 l, 0.5 l | The first number is a box and is ignored |
| `150 მლ x 24`, `500 მლ*20`, `1ლ. (6ც.)` | 0.15 l, 0.5 l, 1 l | The same box, written behind |
| `10ც`, `24 ცალი`, `3 pcs` | 10, 24, 3 pieces | Only without a litre or weight |
| `3,2%`, `5%/115გრ`, `4.9 %` | nothing, 0.115 kg, nothing | Percent is no size |
| `28x36სმ`, `9/2500 მმ`, `20-25მ²`, `6.8 სმ` | nothing | Length and area are no size |
| `/0,33` | nothing | No unit. We do not guess litres |
| Two different sizes in one title | nothing | `1ლ + 0.5ლ` can be a present |
| `1 კგ 1000 გრ` | 1 kg | The same size twice is one size |

`x`, `*`, `×` and the Cyrillic `х` are the same sign. The rules for litre, weight and box were tried with a script on 34 titles of the samples of 2 Nabiji, Europroduct and Zgapari: 32 gave the right size, and the two without a readable size gave nothing. Part 1 repeats this as a test with the titles in it.

**Trap**: ekalata has tea with `quantity` 20 and unit `g`, the title says `20ც`. The title wins. When title and field are in different units, the size is the one of the title. When the title has none and the field says less than 5 g or 5 ml, the size is unknown.

### 4.3 Unit price

```text
PriceFor Kg / Litre / M2      unit_price = price
PriceFor Piece, kind unit l   unit_price = price / litres        (kg: kilos)
                kind unit piece (eggs, tea bags, nappies, paper): price / pieces
                size in another unit than the kind, or none: no unit_price
PriceFor Set                  no unit_price
```

- A list is sorted within one unit. The unit of the kind comes first, then other units under their own heading, then "Size not known".
- `check_size`: at least 5 current prices in the same kind and unit, and the price is below a quarter of their middle. The middle is computed with all of them.
- The middle of a kind is in the unit of the kind. A price in another unit (ayran per litre among matsoni per kilo) is not compared with it: no `check_size`, no `unitBelowKind`.

---

## 5. Which product is it

A wrong match says "cheapest" about another thing. So every doubt means: not the same.

### 5.1 Real barcode
8, 12 or 13 digits, right check digit, first digit not 2. A 12-digit code is stored with a 0 in front, so it equals its 13-digit form. Sources: `barCode` (2 Nabiji), picture name (Europroduct), end of the title (Zgapari), `gtin*` (saved pages), and the maker code at Dressup when it is a real barcode: the sample has `5010993733941` there.

### 5.2 Code of the maker
Brand (through `ShopBrands`) plus code without signs, lower case. The code needs at least 5 characters and a digit. A brand must be known, because `2050351` alone can be anything.
- Topsport `IO1058-010` and Dressup `10349777 Light Grey` contain the colour, so a colour is its own product. `model_key` is the part before the colour: `nike:io1058`, `veromoda:10349777`.
- pricechek: always the number in its address, `pricechek:v641645284315`. The site has already put its shops together. **Never a code from the name**: "APPLE MacBook Neo 13\"Z1TS00022/Indigo, 8GB" and "…Z1TN00021/Silver, 8GB" end with the memory, and `apple:256gb` would make one product of many. No other reader of 0.7 brings codes of electronics, so little is lost: only a page saved with the extension does not join them.
- Gorgia, Domino: their number is a number of the shop. It is never a key.

### 5.3 Name
Only when brand, kind and size are known. `name_key` = brand, kind, size, then **all other words and numbers** (`ShopText.Words`), sorted. Left out: the brand itself, the size, the box, and the fixed words of the kind (`რძე` in milk, `გამაგრილებელი სასმელი` in cola). So `3.2%` and `2.5%` differ, and "ბლექი" (Black) keeps Pepsi apart.

### 5.4 The steps
For one draft, in a transaction, at every look:

1. **Barcode** known: the product with it. If the size of another **read** item of this product is known, and the size of the draft is known and different: alone. A typed size separates no shops, and the first read item also replaces the `name_key` that came from the typed text. What we read earlier from the same item does not count here, or a corrected size rule would push an item out of its own product. No such product: exactly one product with the same `name_key` and no barcode gets this barcode; else a new product.
2. **Maker code** known: the product with this `code_key`, else a new one.
3. **Name**: exactly one product with this `name_key` **that has no other item with the same `read_on` and the same `shop_code`**. No product with this `name_key`: a new one with it. Products without an item do not count. A product for which only this item was read is used again, so its number, its page, its line of "My list" and the prices typed there stay. The one exception: the product has a barcode that was typed, and this item does not have it.
   - Two numbers in one shop with one name are two things that the name cannot separate. So the second one goes to step 4.
   - `read_on` alone is not enough: ekalata is one site with 16 chains, and the name is its only way to match. Pepsi 1.5 l at Carrefour and at Nikora is one product with two shops.
4. Else alone: a new product with no key, which nothing can join. At the next look the item keeps it, because `shop_items` is found first by `read_on` and `external_id`.

- The steps run again at each look. So when a second barcode with the same name appears, the item that was joined by name leaves at its next look.
- An item that moves takes a target on the old product with it, when the old product has no read item left. A typed price stays on the old product. Empty products stay, without harm, and are not shown.
- **A number that begins to mean another thing**: the old item is kept under `external_id~<id>` and a new item begins, so its history is not mixed. This happens only when the title changed **and** a known real barcode or a known size became another known one. From nothing to a value, or back, is no change. The same title with another size means that our rules got better, and the same title with another barcode that the maker has a new one: the facts of the item are written new and its history goes on. With a new barcode the steps above run as always. So it keeps its product when nothing else is there. When other shops still have the old barcode, it leaves them, and a line of "My list" stays with the others.
- The facts of a product (size, brand, kind, and from the title the detail) come from the fact columns of its items: the item with the most known facts. The site of the shop itself wins a draw. They are worked out again when an item comes, leaves or changes its facts.

### 5.5 One chain is one shop
For each product and shop one price counts: a current one of the shop's own site, else the cheapest current one of the others. The others are shown below it with their place words and count as no second shop. Without a match both lines stay (P 3.1).

---

## 6. Prices and history

`ShopIngestor.ApplyAsync(source, listKey, drafts, now)`. One page is one transaction.

| Case | What happens |
|---|---|
| New item | Item and first period, `look_days` 1 |
| Same price, same `price_for`, same reduced or not, last look at most 7 days ago | `last_seen_at`, latest claim and offer days. `look_days` + 1 when it is another Tbilisi day |
| One of these three changed | New period |
| The period began today without an old price, and another page of the same day names one for the same price | The same period, it is `reduced` now |
| A page that never names an old price (`SaysNoOldPrice`: the page of one product at pricechek.ge) has the same price, at most 7 days after the last look | The old price of the item stays, and the period goes on. With another price it is gone |
| Last look more than 7 days ago | New period, also with the same price: we do not know what was between. Since 0.8 the customer can say "same price as before", and then the period goes on for up to 21 days without a look |
| Not in the list | Nothing. Missing is not sold out |
| The site says it is sold out | `stock` only. The period gets no look, because nobody can buy for this price |

- **No fixed rows for "still the same".** Second-hand writes one each 24 hours. Here the end of the period does this.
- A draft without a price, with a price of 0, over 1,000,000 ₾, or below 0.05 ₾ is skipped and counted.
- `old_price` is kept only when it is higher than the price. `loyaltyDiscount` is never read.
- **Offer days belong to an offer.** Without a higher old price `offer_from` and `offer_until` are not stored. ekalata gives a last day for normal prices too: bread for 1.10 ₾ until 31 December. Else it would stand in "Ends in the next 3 days" and in "valid on 31 December". If today is outside the days of such a normal price, the draft is skipped, and an item that exists stays as it is. The rule is here once, for all readers. A typed price keeps the last day that the customer named.
- **An offer that has not begun** (`offer_from` later than today) is skipped, also with an old price. The item keeps the price that is valid today (only `seen_at` moves, because it is not gone), and the offer begins with the first look on or after its first day. Stored at once, it would hide the normal price and write days into the history on which nobody could buy for it.
- **Current** = `seen_on` ≥ today − 7, `offer_until` not before today, not `SoldOut`. One expression, `ShopQueries.Current(today)`, used everywhere.

---

## 7. Verdicts

`ShopVerdicts.Judge(prices of one product, periods, today, goodPricePct) → verdict, facts, rank for each`. Pure, with all numbers as named constants at the top. Only prices with the same `price_for` are compared, and for `Piece` the product has one size.

### 7.1 Usual price

`UsualPrice.Of(periods, today)`. *Present* = the newest period. *Began* = its first day. *Days* of a period = first to last look, both included.

1. Take the earlier periods, cut to the 60 days before *began*.
2. Leave out periods that are `reduced`, unless they lasted more than 30 days and their last look is after `first_offer_until`.
3. At least 14 days and 3 looks (`look_days`) together: the usual price is the middle of the days (each day counts once).
4. Else, when the present period is not `reduced`, has 14 days and 3 looks: the usual price is the present price.
5. When the present period has lasted more than 30 days, and its `first_offer_until` is over: the usual price is the present price. This goes before 3. It is the sentence "It has cost this since 4 December".
6. Else none.

Looks of the same item at most 7 days apart are one period (6), so "unchanged between two looks" is already in the data.

### 7.2 The verdict

Input: for each shop its one price (5.5). Typed prices are judged, but are no input for others.

```text
1  Questions first, from the lowest price up:
     below 0.6 × the next cheapest shop                        -> CheckFirst, and out of the list for the others
       (then the next lowest is tried the same way)
     below 0.6 × the earlier price of pricechek                -> CheckFirst, out of the list
     below 0.6 × its own usual price, and look_days < 2        -> CheckFirst, out of the list
2  For each one left, among those left:
     another shop asks ≤ 0.95 × its price                      -> CheaperElsewhere (shop and price)
     price ≤ (1 − g) × usual, or ≤ (1 − g) × middle of ≥ 2 other shops  -> GoodPrice      g = setting, 10%
     price ≥ 1.10 × usual                                      -> AboveUsual
     a usual price is known                                    -> Normal
     else                                                      -> TooEarly
```

- A typed price: the same steps, against the read ones.
- `check_size` takes a price out of the comparison per unit and out of rank 4. The comparison of the same product between shops is by piece and stays.
- The second look clears only the third reason (P 4.1). It needs a look on a later day with the same price and unit, which is `look_days` ≥ 2 in the present period.

### 7.3 Facts and order

`ShopFact(Code, Price?, Percent?, Count?, Day?, Shop?)`. The web app writes the sentence. Codes: `checkShop`, `checkUsual`, `checkEarlier`, `cheaperAt`, `belowUsual`, `belowShops`, `usual`, `sinceDay`, `alreadyReduced`, `cheapestOf`, `unitBelowKind` (at least 8 current prices in kind and unit, and 10% or more below their middle), `sawFall`, `raisedBefore`, `earlierOnPricechek`, `shopSays`, `doubtfulOther` ("Zgapari asks 0.60 ₾. Check it first: is it the same thing?"), `offerEnded`.

- `doubtfulOther` names every lower price of another shop that is a question, whatever the reason is. It is the price of no line and in no order, so without this nobody would see it. It stands first in lists and at the top of the product page. `storeState` is then `noPrice` and not `notCheaper`.
- `cheaperNotInSize` is never stored. `GET /shops/prices` puts it in the place of `cheaperAt` when a size is chosen, and the known sizes of the other shop do not have it in stock. `doubtfulOther` is left out then. Without known sizes both stay.

| `rank` | Has | `rank_pct` |
|---|---|---|
| 1 | GoodPrice | Percent below |
| 2 | `sawFall` or `earlierOnPricechek`, and the usual price is not known or the price is below it | Fall in percent, but not more than the percent below the usual price |
| 3 | `cheapestOf` | Distance to the next |
| 4 | `unitBelowKind`, not `check_size` | Percent below the middle |
| 5 | The rest | 0 |
| 6 | CheckFirst | 0 |

A shop that raises its price for some days and then "reduces" it gets no rank 2 by this. When the price is not below the usual one, the page says `raisedBefore` ("It was raised to 24.90 ₾ for some days") and not `sawFall`, which would sound like a reason to buy. It needs a usual price from before the present period.

### 7.4 When it is computed

- After each page: the products of the page (`RecalculateAsync(ids)`), then the targets.
- Once a day after midnight in Tbilisi, and after the start, for all products: offers end and prices get old. It works with `-NoCollect` too, because it calls no site.
- After `goodPricePct` was changed: all.
- The middle of a kind changes with each page. It is computed for the kinds of the changed products. The other items of the kind get their new `unitBelowKind` with the daily run. This is said here so that nobody looks for a mistake.

### 7.5 To resell, to store

Computed for the product page, not stored.
- **To resell**: the one price of each shop that is current, not typed, not a question, and whose shop is not `private_use`. Two or more: cheapest, next, difference in ₾ and percent. But not when a cheaper shop has a question ("Check it first") for the same unit, because a buyer can perhaps go there. The order "Largest difference" uses the same function.
- **To store**: kind has `keeps`, and a usual price is known: usual minus price, and `offer_until`.

---

## 8. Reading

### 8.1 What of T 4.1 is the same

| Rule | For shops |
|---|---|
| Only through `SiteClient`, GET, no cookies, no redirects, 30 s | The same. A redirect is an error for this page. One to a login is a refusal, as today |
| One at a time for each site, pause × 1 to 1.5 | The pause is **5 seconds or more**. Seeded 5, `PUT /sources` refuses less for a shop. `SiteLimiter` gets no second minimum: the number is in the row |
| Name | `SiteValues.GetAsReader`: `PersonalPriceReader/1.0`, no contact data |
| Counted in `source_usage` before sending | The same, kind `Shop`. `DailyPages.Quota` already gives a kind that it does not know the whole day, and no other kind asks these sites |
| One retry after 10 s on 5xx or timeout | The same, counted |
| 401, 403, 429, challenge | `BlockAsync`: stopped until the user continues. Texts and buttons as today |
| `-NoCollect` | No shop is asked |
| Compression | On already. `MaxResponseContentBufferSize` becomes 10 MB for the named client. The largest answer seen is 4.3 MB |

Shops are known by a fixed list `SourceCodes.Shops`, like `SourceCodes.WithDirectChecks`. `StatusDto.blockedSources` leaves them out, because P 9 wants no banner.

### 8.2 robots.txt

Checked in `SiteClient.SendAsync` when the kind is `Shop`, before the limiter. `Robots` is a pure class with the text, the address is the only question.

1. `robots_read_at` older than 24 hours or empty: `GET /robots.txt` of the site with `RunKind.Robots`. It goes through the same limiter and stops. Its own quota is 4 a day, whatever the limit of the source is. `DailyPages.Free` does not count this kind as a page of the others, and not the pages of the others for this kind.
2. Answer:

| Answer | Meaning |
|---|---|
| 200 | Kept in `sources.robots_text`. Over 100 KB or HTML instead of text: an error |
| 404, 410 | No rules. Kept as empty text (Zgapari and Biblusi) |
| 401, 403, 429, challenge (below), also a captcha as a web page in its place | A refusal, the site is stopped |
| 5xx, timeout, redirect, other | `robots_failed_at` = now, the run ends as failed. **Nothing is read** until robots.txt answers. See "No answer" below |

   **No answer.** `SiteClient` tries a 5xx or a timeout again after 10 seconds, so one try can cost 2 of the 4 requests. `ShopPlan` has the rule for the next one, because only there it keeps the job from starting: a source whose text is missing or older than 24 hours is due **only when a `Robots` request is left today and `robots_failed_at` is empty or at least an hour ago**. Without this rule the source would stay due with all its pages, each run would end at once with `DailyLimit` (which is `Ok`, not failed), and Focus and the daily calculation would never come.
3. Rules (RFC 9309): the groups whose name up to `/` is `PersonalPriceReader`, in large or small letters, all of them together. A part of the name (`Reader`) is another program; if none, the groups of `*`. The longest rule that fits wins, `Allow` wins a draw. `*` and `$` work. Path and query are compared, percent signs in the same form on both sides, so Georgian letters fit. Unknown lines are ignored.
4. **Forbidden**: the request is not sent. The source is stopped with `StopKind.Forbidden` and the reason "robots.txt does not allow /ka/products/…". One address is enough: a changed file is a sign that a person should look. "Continue reading" clears `robots_text`, `robots_read_at` and `robots_failed_at`, so the file is read again first. If the 4 requests of the day are used, reading goes on tomorrow.
5. `Crawl-delay` of our group higher than the pause: the pause of the source is raised in its row, so Sites shows it. Over 600 s: stopped as forbidden.
6. **The message says what happened.** Today `AlertService.CheckHealthAsync` calls every stop that is not `RateLimited` "refused", and that would be untrue here. New code `forbidden` for `StopKind.Forbidden`, with the text in `AlertTexts.Health`: "The rules of {site} for programs (robots.txt) do not allow our reading any more." and the sentence `Stopped` as for the others. The same code goes into `CODES` of `AlertsPage.tsx`, and `SitesPage.tsx` gets its own words for `forbidden`.

**Challenge and captcha.** `SiteClient` stops a source at once, for all sources, with: status 202, 401, 403 or 429; the headers `cf-mitigated: challenge`, `x-amzn-waf-action` or `sg-captcha`; a redirect to an address with `captcha` or `challenge`, or to a login; a page "Just a moment". The words `g-recaptcha`, `h-captcha`, `cf-turnstile`, `_Incapsula_Resource`, `DDoS-Guard` and "Attention Required! | Cloudflare" in the text count only when the answer is not 200, 404 or 410, or when the reader of a shop cannot read the page (`FormatException`), or when a page has no goods, no next page and no numbers of pages (a later page without goods is else the end of the list), because a normal page can have a form with a captcha. Tried only with made-up answers.

The six old marketplaces and the other sources are not changed in anything else.

### 8.3 Lists and rounds

A connector names its lists. `shop_lists` says where each one is.

```csharp
/// <summary>One list of a shop. Where its reading is, stands in shop_lists.</summary>
/// <param name="Key">Stays the same for ever: the part of the address that names it.</param>
/// <param name="Kind">What it mostly brings, a code of shop-kinds.json. Null: everything.</param>
/// <param name="Rank">Order on the first days. Lower is earlier.</param>
/// <param name="LastPage">More is not read.</param>
/// <param name="Daily">Again every day, before the others go on.</param>
/// <param name="EveryDays">It is not due again earlier.</param>
/// <param name="OnlyWhenChosen">Nobody reads it without a wish of the customer. All such lists of a site share its pages.</param>
internal sealed record ShopList(
    string Key, string? Kind, int Rank, int LastPage = 1, int FirstPage = 1, bool Daily = false, int EveryDays = 1, bool OnlyWhenChosen = false);
```

**What is read next** (`ShopPlan`, pure: lists, rows, settings, targets, usage, now → source and list):

1. Usable sources of `SourceCodes.Shops` with pages left today. Not one whose last 3 runs of today failed one after the other (without any price), and not one that waits for its robots.txt (8.2, "No answer").
2. **A reading day**: `read_every_days` is 1, or the source was asked today, or the last day with usage is at least so many days ago.
3. Lists that are due: not finished today (or in the last `EveryDays` days), and no `failed_at` in the last hour. A list that failed goes to the end of the order **for this day only**, so it does not hold the others up. From the next day on it has its normal place: most sites have more due pages than pages a day, so at the end it would never be read again. After a failed run also the lists that failed on earlier days wait behind the others. So the next run begins with a list that works, and lists that never work do not end the day of the site with 3 failed runs. **A page after the first one that fails when the list has failed on an earlier day too is left out in this round**, and the list goes on with the next page. The run says so. After 3 such pages one after the other, or when it was the last page, the round ends and the list begins again, so the pages that work keep current prices. 404 and 410 end its round with a note in the run: the shop has removed the category.
4. Order within a source: a list with watched goods (below) → `Daily` → the one that is in the middle of its round → never read, by `Rank` → oldest `round_done_on`.
5. Between sources: the lowest rank of their first list while nothing was read yet, then the source whose last run is longest ago.

**Watched goods**: lists whose `kind_code` is in a target or in "Kinds" of the settings, or that brought an item of a target (`list_key`). They are read **daily, as far as the full round still fits in 6 days**: pages for them = pages of the day − daily lists − (pages of the other lists ÷ 6, rounded up). What does not fit is read first in the round instead of daily. Today this leaves about 1 page a day at 2 Nabiji, 6 at Gorgia, and none at Dressup and Europroduct. Sites says it, and more pages a day change it.

A slice is **up to 5 pages of one source**, then the job ends and the worker looks again. A page and its place in `shop_lists` are stored in one transaction. After the last page (`total_pages`, `LastPage`, or no next link) `round_done_on` = today, `next_page` = first.

**Length of a round** for Sites: pages of all lists (known total or the limit), minus the daily ones which are added for each day, divided by the pages of the day, times `read_every_days`. Over 7 days: the warning of P 6.8. Null: the daily lists alone use up the pages of the day, so there is no full round.

### 8.4 In the worker

- `JobKind.Shops`. It `GivesWay` to a live check and `ReadsSites`. Cut off, it comes back by itself, like `Rotation`, and is not queued again. What it stored before it gave way is judged by a queued `ShopVerdicts`.
- Place in `NextAsync`: **after the queued work and before Focus**, when `IShopReader.IsDueAsync`. It does not need a rate. All pages of a day are about 240 requests in short slices, so Focus waits minutes on one day, not hours. With the sites of today nothing else comes before it except the copy of the day, the rates and the catalog. The first answer is ekalata, so the first prices are there within 2 minutes.
- `JobKind.ShopVerdicts`: once a day and after the start, next to `Valuation` (7.4).
- After `Shops`: `CheckHealthAsync([run])`, `RecalculateAsync(products)`, `EvaluateAsync()` of the targets. A failure in one of the last two is logged and the prices stay.
- `PageReader.RunAsync` asks for an exchange rate first. Shops skip this one line (`if (run.Kind != RunKind.Shop)`), the rest of the run handling is used as it is.

### 8.5 A reader

```csharp
/// <param name="TotalPages">As the page says it.</param>
/// <param name="Skipped">Cards without a price or with a form that cannot be read.</param>
internal sealed record ShopPage(IReadOnlyList<ShopDraft> Drafts, bool HasNext = false, int? TotalPages = null, int Skipped = 0)
{
    /// <summary>The page is full and there is no next one, so there is probably more.</summary>
    public bool Cut { get; init; }
    /// <summary>The site does not filter here, so the next pages are asked without it.</summary>
    public bool NoFilter { get; init; }
    /// <summary>Pages in the shops themselves, by the name of the shop. When given, only prices of shops that we know are stored.</summary>
    public IReadOnlyDictionary<string, string?>? ShopLinks { get; init; }
    /// <summary>Lists that this page taught us.</summary>
    public IReadOnlyList<ShopList> NewLists { get; init; } = [];
}

/// <summary>What one shop needs. A draft has no field for a picture, a description or a person, so none can be stored.</summary>
internal interface IShopConnector
{
    string SourceCode { get; }

    IReadOnlyList<ShopList> Lists { get; }

    /// <summary>Its pages name more lists, see <see cref="ShopPage.NewLists"/>. They are kept in shop_lists.</summary>
    bool Learns => false;

    /// <summary>The list of one product that the customer watches. Null: the site has none.</summary>
    /// <param name="url">Of the product on this site.</param>
    ShopList? ListOf(string url) => null;

    /// <summary>Begins with "/". The host is the one of the source.</summary>
    string PathOf(ShopList list, int page);

    /// <summary>Throws FormatException when the form of the page is not known.</summary>
    ShopPage Read(ShopList list, int page, string body);
}

/// <param name="SiteKind">Category of the site: its slug or its name.</param>
public sealed record ShopDraft(string ExternalId, string ShopCode, string? ShopName, string Title, string? Url, decimal Price, PriceFor PriceFor)
{
    public decimal? OldPrice; public DateOnly? OfferFrom, OfferUntil; public string? SiteKind, Brand, MakerCode, Barcode;
    public decimal? SizeAmount; public string? SizeUnit; public ShopPlace Place; public ShopStock Stock; public ShopAudience? ForWhom;
    public IReadOnlyList<ShopItemSize> Sizes;       // init properties in the code
}
```

- **No card on page 1 of a list = `FormatException`**: "The page has changed". Page 2 or later without cards ends the list. The exception is a page that says itself that it is empty (Topsport, and the JSON of 2 Nabiji).
- More than half of the cards unreadable: the page is an error and nothing of it is stored.
- The link of a card must be on the host of the source, else the link is left out.
- Addresses are taken from the page or built from slugs, then encoded once. `HtmlDecode` first: `&amp;page=2`.
- A connector returns only `ShopDraft`. There is no field for a picture, a description, a review or a person, so none can be stored.
- 2 Nabiji and topsport lists that were learned are stored in `shop_lists` (key and kind) and come from there at the next start.

---

## 9. The sites

Codes of the sources and the seeded limits (`NewSource(code, name, url, level, dailyPages, 5)`):

| Code | Base address | Pages a day | Reader | Full round |
|---|---|---|---|---|
| `ekalata` | https://ekalata.gov.ge | 2: one page, and one more only after an error | `EkalataConnector` | 1 day |
| `2nabiji` | https://2nabiji.ge | 40 | `NabijiConnector` | 6 days: 9 daily, 178 others |
| `dressup` | https://dressup.ge | 30 | `DressupConnector` | 6 days, 180 pages |
| `europroduct` | https://europroduct.ge | 30 | `ProductCardConnector` | 6 days |
| `zgapari` | https://online.zgapari.ge | 20 | the same | 4 days |
| `domino` | https://www.domino.com.ge | 20 | `CsCartConnector` | 2 days |
| `gorgia` | https://gorgia.ge | 20 | the same | 1 day |
| `pricechek` | https://pricechek.ge | 20 | `PricechekConnector` | 1 day |
| `topsport` | https://topsport.ge | 30 | `TopsportConnector` | 3 to 4 days |
| `biblusi` | https://biblusi.ge | 25 | `BiblusiConnector` | 4 days |
| `babyhouse` (0.8) | https://babyhouse.ge | 25 | `BabyhouseConnector` | 3 days |
| `breezy` (0.8) | https://breezy.ge | 15 | `BreezyConnector` | 3 days, 36 pages |
| `alta` (0.8) | https://alta.ge | 30 | `AltaConnector` | none: the site refused, it starts as stopped |

The numbers of pages that nobody has seen are limits, not facts. Sites shows the real ones after the first round.

### 9.1 ekalata.gov.ge
- `GET /ka`, one list, rank 0.
- Join the texts of all `self.__next_f.push([1,"…"])` (each is a JSON string), find the line with `"allProducts"`, take the fourth element of its array. Keys seen: `stores, categories, locale, dealCounts, totalDeals, saleSum, currentMonth, allProducts`.
- `allProducts.length` must be `totalDeals`. Else an error: a part is missing.
- `price_new` price, `price_old` old price (equal = no offer), `valid_from` (can be null) and `valid_date` as offer days (only kept with a higher old price, 6: 224 of the 734 rows have none), `brand_ka`/`brand_en`, `name_ka` title, `quantity`/`unit` after 4.2, `category_slug` kind, `store_slug` shop. Never `base_*`, `price_per_unit`, `additional_schedules`.
- **`external_id` = store, brand, name, quantity and unit**, normalized, not the `id`. Nobody has seen that the `id` stays when a new offer begins (P 14). The name does. Rows with the same key in one answer: the `id` is added to **all** of them. With the plain key for the first one, two histories would be mixed when the site changes the order. Whether the real list has such rows is not known.
- Kind from `category_slug`: `milk`, `egg`, `butter`, `white_bread`, `matsoni`, `sour_cream`, `sunflower_oil`, `pasta`, `rice`, `flour`, `sugar`, `buckwheat`, `instant_coffee`, `black_tea`, `beer_pet`, `toilet_paper` and so on. `other` and `other_nonfood` by words (Pepsi is in `other`).
- Place `ChainOffer`, link `/ka/stores/<store_slug>`, stock `Unknown`.

### 9.2 2nabiji.ge
- `GET /ge/category/<nameSlug>`, `__NEXT_DATA__` (`Json.ParseNextData`), `props.pageProps.products`. No second page.
- Daily: `skhva-rdzis-natsarmi`, `thethri`, `shavi`, `kverсkhi` (with the Cyrillic `с`), `karaqi-52`, `kola`, `bostneuli`, `matsoni-50`, `arazhani-49`. That is 9 of the 40 pages.
- The other lists come from `pageProps.categories` of the first answer: collect all rows at all depths, join by `_id`, lowest = nobody's `parent`. 191 in the sample. Without the four tobacco slugs.
- `discount` null: price `stock.price`. Else price `discount.price`, old price `stock.price`, last day = `dateTo` in Tbilisi time **minus one second** (`2026-12-08T20:00:00Z` → 8 December). `isOnlineOnly` → `OnlineOnly`. `loyaltyDiscount` is not read.
- `barCode` (5.1), brand in quotes of the title, size from the title only, `totalStock` ≤ 0 → `SoldOut`.
- Exactly 24 products: `cut` = true, Sites counts such lists.
- `external_id` = `_id`, link `/ge/product/<nameSlug>`, place `Online`.

### 9.3 dressup.ge
`GET /ka/<category>?ფასდაკლებული=1`, then `&page=N`. The round of P 8:

| List | Category | Pages |
|---|---|---|
| Women's coats | `22-ქურთუკი-პალტო` | 10 |
| Men's coats | `1518-ქურთუკი-პალტო` | 10 |
| Women's shoes | `10-kalis-fexsacmeli` | 20 |
| Men's shoes | `11-kacis-fexsacmeli` | 20 |
| Children's clothes | `9-bavshvis-tansacmeli` | 25 |
| Children's shoes | `12-bavshvis-fexsacmeli` | 15 |
| Toys | `1403-სათამაშოები` | 15 |
| New Year, all goods, no filter | `30328-ახალი-წელი` | 30 |
| Chosen kinds, together | `7-qalis-tansacmeli`, `8-კაცის-ტანსაცმელი`, `54-qalis-chanta`, `6265-sakhli`, `7767-sunamo` | 35 |

- The chosen ones have `OnlyWhenChosen`. Without a choice nobody reads them. They share 35 pages in equal parts, so the sum stays 180. That other lists give up pages for them is not built: one chosen kind gets all 35 already.
- **Is the filter there?** Seen for women's coats, pages 1 to 5 of 9. On page 1 of the others: fewer than half of the cards have an old price → the reader takes the same category without the filter, in the same limit, and the run notes it. `shop_lists.key` gets `:all`, so the next round does not ask twice.
- Cards: cut `#js-product-list` by `<article`. `data-id-product`; `.product-title a`; `.product-price` attribute `content` (`99.95`); `.regular-price` (`159,95 ₾`); `.product-brand`; `.product-reference` (code, then colour); `.product-category-name` (kind); `.iqitsizeguide-avaiable-sizes span`, class `unavailable-size` = not in stock. `ერთი ზომა` (one size) is no size.
- `for_whom` from the list, kind from `.product-category-name` (`ქურთუკი ნაჭრის` → jackets, `პალტო` → coats).
- Last page: the highest number in the page list, and `a[rel=next]` (it exists twice on the page, the address with `&amp;`).
- All sizes unavailable → `SoldOut`.

### 9.4 europroduct.ge and online.zgapari.ge
One class with a small record for what differs:

| | europroduct.ge | online.zgapari.ge |
|---|---|---|
| Offers | `/products?Promo=1`, `/products/page-N?Promo=1`, 50 pages | `/products?Promo=1`, `/products/page-N/?Promo=1`, 7 pages, daily |
| Categories | `pcat_idIn` with the limit of pages: 135 (5), 132 (10), 139 (29), 152 (10), 126 (20), 143 (10), 147 (10), 145 (10), 130 (5), 140 (10), 146 (10). Together with the offers 179 | soft drinks (13), dairy (20), eggs (2), washing (15), with the numbers of R |
| Barcode | Last 8, 12 or 13 digits of the picture name before the point. With 14 digits the last one is the number of the picture (8 of 8 that were seen had a right check digit without it) | Last number of the title, taken off the shown title |

- Card from `js-product-item`: name and link `.product-name a`; price in `.product-price`: one `span`, or `span.new` and `span.old`. In the sample the two prices stand next to each other in one block, so they are read by class, never by order.
- Only the **name** of the picture file is read, for the barcode. It is not stored.
- `external_id` = last part of `/products/product/<id>`. Last page = highest `page-N` in the `<ul>` after the cards, not in the category links at the side.
- A category without a kind of its own (126 groceries) gets its kinds by words.

### 9.5 domino.com.ge and gorgia.ge
Both CS-Cart. A card begins at `<div class="ut2-gl__item`.

| | www.domino.com.ge | gorgia.ge |
|---|---|---|
| Lists | Offers `/index.php?dispatch=products.on_sale&items_per_page=128&page=N` (10). New Year `/products/ახალი-წელი-2026-ka/`, `/page-N/` (20) | Sale `/ka/sales/`, `?page=N` (4), daily. Festive `/ka/sayofacxovrebo/sadgesaswaulo-nivtebi/`, `/page-N/` (10), daily |
| Price | `#sec_discounted_price_ID` `1649,00` | The same id, tetri in `<sup>`: remove tags **without** a space |
| Old price | `#sec_list_price_ID` | The same |
| Unit | `.domino_unit`: `/ც` piece, `/მ2` m², `/ნაკრ` set. Another text: the card is skipped | Not in the cards. Piece. **No floor and tile lists** |
| Stock | `.gp_amount_product` > 0 | `მარაგშია`, `მარაგი იწურება` (low). `მხოლოდ ფილიალში` → `BranchOnly` |
| Kind | `data-cpga-cm` and the list | Words and the list |
| Brand | `data-cpga-brand`, without "Domino" and "Domino Christmas" as a maker | None |
| Next page | Page list. It shows about 15 pages ahead, so the last number is known only near the end (16 on page 1, 20 on page 5) | `<link rel="next">` |

A Gorgia title with a floor or tile word (`ლამინატი`, `ფილა`, `პარკეტი`) is skipped: its unit is not known. The sale list can contain such goods.

### 9.6 pricechek.ge
- Daily: `GET /en/c/discounts`. `a.card`, section by `<section>` and its `h2`. "Biggest discounts" repeats others: join by address and shop.
- `.store-name` shop, `.card-title` name (**missing on some cards of the sample**: skipped and counted), `.price` `2,399 ₾` (comma = thousands, point = tetri), `.card-was` `was 829 ₾` → `old_price`, meaning "earlier price, says pricechek.ge".
- `external_id` = the last part of the address (`v641645284315`) + `|` + shop. Place `SeenOnPricechek`.
- Watched products: `GET /en/p/<slug>`, JSON-LD `Product`, `offers.offers[]` with `price` and `seller.name`. Here the "seller" is a shop. Only names that are known as a shop, or whose offer has a page on a site of its own, are stored (0.8): another name can be one of a person. The offer also has the address of the product in the shop: its host becomes the `url` of a shop that has none, when no other shop has this host. One product is one list with the key `p/<slug>`, see 21.8 for how many a day. This page never names an earlier price, so it takes none away (6).
- Categories for normal prices are not read at first: laptops alone have 131 pages.

### 9.7 topsport.ge
- `GET /ka/products/<slug>`, first 18 products. **Never an address with a question mark.** A category can be empty: then it has `wire:key="no-products-message"` and no card. Without both the page has changed.
- Ten slugs from R are in the code. The others are learned from the links on `GET /` once a week, as a list of its own without cards (unverified: no sample of the home page is kept).
- Card from `wire:key="prd-ID"`: `h2`, `.product-price span`, `span.old-price`, `item_id:'IO1058-010'`. Thousands with a space, also a no-break one: `4 399,00 ₾`.
- The title has the model **and** the words for men, women, children: `მამაკაცის`, `ქალის`, `ბავშვის`. The code is the key (5.2).

### 9.8 biblusi.ge
- `GET /discounts?page=N`. Two lists: pages 1 to 5 daily, pages 6 to 80 in turn.
- Card: `a[href^="/products/"]` with the number, `acronym[title]` name, `.text-primary.font-weight-700` price, `.__discount-text` old price (`1499.95`, a point).
- Last page from the page list. If the cards do not have it: until a page without cards.
- `window.__NUXT__` is **never run** and not read in 0.7. No last day, stock `Unknown`.
- Kind by words (`საახალწლო` → decoration, `თოჯინა` → toys, books by the shop's words), else "Other presents".

### 9.9 babyhouse.ge, breezy.ge and alta.ge (0.8)
- What the pages look like is in [research/shops.md](research/shops.md), Build 10 to 12.
- Babyhouse: `GET /categories/<list>?page=N`. The number of pages is the highest link to the same list. A title that begins with "LEGO" has its last number as the code of the maker.
- Breezy: `GET /en/<kind>/vendor=<maker>[/series=<series>]`, never with a question mark. `external_id` = model and memory + `|` + grade. A card without a price is normal. A list is cut only when every card has a price and the list has more.
- Alta: `__NEXT_DATA__` of a category and of `/promotions/1`. `external_id` = `id`, so `ShopRef` of pricechek.ge (`alta:<id>` from the end of the address) joins both.

---

## 10. My list and messages

`EvaluateAsync` goes over the active lines after each reading, after the daily calculation and after a setting.

```text
fits    = current prices that the app read (no typed, no saved), not check_size,
          product or kind with its children, brand, size (equal), shop
          one for each shop (5.5), chosen after the typed and saved ones were left out
          good_price: only verdict GoodPrice      amount: price, or unit_price when per_unit (never without one)
best    = lowest price of these          good_price: lowest among the good ones
is now  = best exists and (good_price or best ≤ amount)

tell when  is now  and  ( not reached before  or  best < price of the newest entry in told )
      and  not the same offer again
```

**The same offer again**: `told` has an entry for the item of `best` with the same price, and since its `at` there is no period of this item with a higher price. So a site that could not be read for 8 days sends nothing new, and a price that went up and came down again does.

`told` keeps every item, not only the last one. Example: shop A is told at 1.99, then shop B at 1.89. The offer of B ends while A cannot be read, so the line is not reached. Then A is read again, still 1.99: nothing is sent.

- When the line is made or its fields change, the same evaluation runs without a message: `reached` is set, and `told` begins again with the best offer of now. So "reached already" sends nothing. Switching a paused line on again does the same.
- `reached` becomes false when nothing fits or the best is above the amount.
- A line on a kind and a line on a product have the same code: the product is only a narrower filter.
- `good_price` for a price that was told with an amount: two lines, two messages. Nobody has both by accident.

**Message.** `Alert { Kind = ShopPrice, ShopTargetId, ShopItemId, Text }`, sent by `AlertDispatcher.SaveAndSendAsync` with the daily limit of today, saved before it is sent. Text in English like today: product, price, shop with the place words, last day, "Check it first" when that is the verdict, link. `told` is saved in the same transaction. A line gives at most one message for each evaluation.

**The number at the top right**: `StatusDto.newDealCount` stays as it is. `StatusDto.newShopFindCount` is new: shop alerts without `seen_at`. The app shows the sum. `/new` shows "In shops" and "Second-hand"; opening it sends `POST /shops/finds/seen`.

`GET /alerts` gets the shop alerts too: `AlertDto` gets `shopProductId`. The page of the messages shows the text.

---

## 11. Type a price, save a page

### 11.1 Type a price
`POST /shops/typed`. Fields of P 7.1, checked by `Validation`: name 2 to 200 characters, price 0.05 to 1,000,000, day not in the future and not older than 60 days, shop name up to 60, barcode real or empty, link by 11.3. The name goes through `Scrubber.RedactMobile` (3.1).

- It becomes a `ShopDraft` with `read_on` = `typed`, place `Typed`. From "I saw another price" the product is given and the steps of 5.4 are skipped. `external_id` = shop + product, so typing it again makes the next period. Without a product given and without a barcode, "again" means the same words, brand, kind and size. Upper and lower case of the brand do not matter. No brand is not the same as a known one.
- A day in the past may be before the newest period of this item. Then 409 `olderPrice`: history goes forward only.
- The answer is the product page (`ShopProductDto`) plus `typedItemId` and `perhapsSame[]`: up to 5 other products with a current price, all words of the typed name (12, with the other spellings) and no other size, the cheapest first. Only shown when the product has no other current price. It matches nothing and changes no verdict. The verdict and `cheaperAt` are the answer to the customer.
- `DELETE /shops/typed/{itemId}` for a mistake. Only typed and saved items (11.2) can be deleted, with their periods. The product is then described again from what is left, loses a barcode that only this item had, and its prices are judged again.
- `GET /shops/kind-of?name=` gives the kind that the words of a name say, or null. The form fills it in until the customer has chosen or taken away a kind.
- It is shown as "Your price", is never the "cheapest" in the head of a page when a read price exists, gives no message, and is no input for another verdict. A product that has only typed prices is found and shown.

### 11.2 Save this page: the reader of standard product data
`StandardProduct.Read(page, items, meta, shown)` in C#, pure, for the extension now and for shops by address later. It knows three forms:

| Form | Read |
|---|---|
| JSON-LD `Product` | Object, array or inside `@graph`. `@type` as `Product`, `http://schema.org/Product`, or a list with it. `name`, `brand.name` or text, `gtin8/12/13/14/gtin`, `mpn`, `sku`, `offers` (object or list): `price` or `lowPrice` = `highPrice`, `priceCurrency`, `availability`, `itemCondition`, `url` |
| JSON-LD `ItemList` | Nothing. The lists that were seen have only names and addresses |
| OpenGraph | `product:price:amount`, `product:price:currency`, `og:title`, `product:brand`, `product:retailer_item_id`. Only when there is no JSON-LD product |

Rules:
- Exactly one price for a product. Several offers with different prices: refused, `severalPrices`. With sizes as separate offers and one price: one product, without the sizes. **One product a page**: with several the answer is `severalProducts`, because no list that was seen has prices in its standard data.
- **The price must be the one that stands on the page.** The extension sends each amount with ₾, ლარი or GEL that stands visibly there, as `{ amount, monthly, crossedOut, letterSize }`: the mark for a monthly rate (`თვეში`, `/თვე`, `თვიდან`), the mark for a line through it, and the height of its letters in pixels. The app decides: without rates, crossed-out amounts and 0 (an empty basket), the amounts with the **largest letters** are the main price. Two different ones: `severalPrices`. Another one than in the data: `notVisible`, because the data of some shops still has the price of before. Smaller amounts (delivery, other goods) do no harm. Not tried on real pages: where a larger amount stands on a page, nothing is saved and the price can be typed.
- Currency GEL in large or small letters, else refused. `itemCondition` is new as `NewCondition` or `new`, with or without the address. Anything else: "This looks second-hand".
- A price as text: `1299.00`, `1299,00` and `1,299.00`. `1,299` can mean two things and is no price.
- `brand` that equals the seller, the host or a company form (`შპს`, `LLC`) is dropped. Europroduct has the importer there.
- `sku` is not read. It is a number of the shop, or the code of the maker with a size at its end (`GK9224-S`). Only `mpn` is a maker code.
- Never read: `seller`, `author`, `review`, `aggregateRating`, `description`, `image`.
- The kind is a guess from words, the customer confirms it. **What the price is for has no guess for building goods**: it must be answered. The samples of Domino and Gorgia give 1 m² as a bare number. The same for a title without a size when its kind is compared per kilo or litre, or when the kind was not recognised: "ყველი იმერული" for 18.90 ₾ can be a kilo.

`POST /page-imports/shop` with `store: false` (look) or `true`. As in T 4.15: the same code in a transaction that is rolled back, so the preview cannot differ from the save. Limits of today: 512 KB, 200 items, texts 300 characters, nothing of the body in the log. Needs the origin of the extension, which `LocalOnly` already asks for below `/api/page-imports`. `read_on` = `saved`, shop by `ShopFinder` (3.1): first a shop that we know with this host, only then a new one, `external_id` = address without `#`, without `utm_*`, `fbclid`, `gclid`.

A saved price is current for 7 days like the others and counts in comparisons. It gives no message.

**Which sites**: one file, `extension/shop-rules.json`, read by the extension and embedded in `GeDeals.Core`:

```json
{ "forbidden": ["kiabi.ge", "petfood.ge", "psp.ge", "gpc.ge", "bigdeal.ge", "wissol.ge", "carrefour.ge", "veli.store", "extra.ge", "amboli.ge"],
  "refused":   ["superstore.ge", "shop.aversi.ge", "gulf.ge", "referenceprice.moh.gov.ge"],
  "privateUse":["jysk.ge", "lcwaikiki.ge", "voulez-vous.ge"],
  "secondHand":["myauto.ge", "mymarket.ge", "myparts.ge", "myhome.ge", "ss.ge", "autopapa.ge", "gancxadebebi.ge"] }
```

A host fits with its subdomains. `forbidden` and `refused` are refused in both places: in the extension before the page is read, and in the app. `privateUse`: one product, no list, shop with `private_use`. `secondHand` goes the old way. For a new shop the save needs `rulesSeen: true`, which is kept in `shops.rules_seen_at`.

### 11.3 Safe addresses
`PublicAddress.TryParse(text) → Uri?`, for links of typed prices, saved pages and shop links:
- `https`, default port, no user name, at most 500 characters.
- A host **name** with a dot and a letter in its last part. No address of numbers in any form (IPv4, IPv6, one number, hex), not `localhost`, not `.local`, `.internal`, `.lan`, `.home.arpa`, `.test`, `.localhost`.

**The app never opens these addresses.** They are only stored and shown as a link with `rel="noreferrer noopener"`.

**For a later version that reads a shop by its address** (P 7.3). These rules belong to it, and nothing of it is built now:
- The same check, then the name is looked up **once**. Every address it gives must be public: not private, loopback, link-local (169.254…), shared (100.64/10), multicast, reserved, `fc00::/7`, `fe80::/10`, or IPv4 inside IPv6. The connection goes to exactly the address that was checked (`SocketsHttpHandler.ConnectCallback`), so a second lookup cannot change it.
- Port 443 only. No redirect is followed, also not to another page of the same shop. GET only, 2 MB, 10 seconds, no cookies.
- robots.txt, 5 seconds, 10 pages a day and the stops as for every shop, plus a tick for the terms, because robots.txt is not the permission.

---

## 12. Search

`GET /shops/search?q=`. Second-hand `GET /search` is not changed. The web app asks both and shows "In shops" and "Second-hand".

1. `ShopText.Words(q)`: Georgian becomes Latin, signs are gone. `რძე`, `rdze` → the same word.
2. Brands of `ShopBrands` are taken out first: "coca cola" and "კოკა კოლა" are the brand Coca-Cola, not the kind cola with a rest. A brand that has no price in the kind that was found is no brand here: "apple juice" is juice.
3. **Kinds**: all words of one entry of `words` are in the question. The longest entry wins, "winter jacket" → Jackets. A long word also fits without its ending, with the same length rules as `ProductService.Forms` (move this small function to `SearchText` so that both use it; its results must stay the same).
4. **Products**: every word, or one of its forms, **begins a word** of `search_text`: look for `" " + form` in `" " + search_text`. In the middle of a word it does not count, because "chocolate" contains "cola" and `შოკოლადი` (`shokoladi`) contains `kola`. `q` of `GET /shops/prices` uses the same function. **A size in the question is an amount, not a word**: "milk 1 l" finds `1000მლ`. `ShopSize.Parse` reads it, and it is compared with `size_amount` and `size_unit`. When nothing with the other words has this size, it is a word as before ("galaxy 5g"). First current ones by rank, then the others. 20 at most.
5. Answer: `kinds` (with the number of current prices and, when a brand was named, the brand for the filter), `products`, `firstAnswer` (address that Enter opens; since 0.8 only for what was typed exactly, see [PLAN_0.8.md](PLAN_0.8.md), 5.2). Nothing: empty lists, and the screen shows the kinds and "Add a price yourself".

**Other spellings.** Only when a question finds nothing, it is asked again with the letters that people also use (`SearchText.Spellings`): q for ქ, y for ყ, x for ხ, w and c for წ and ც, j for ჟ, f for ფ, and then also k for ყ. So `qurtuki`, `yveli`, `kveli`, `wyali`, `telefoni` and "nadzvis xe" are found. `q` of `GET /shops/prices` does the same. The search of second-hand does not.

`search_text` holds the words of the kind in English and Georgian. So "milk" finds `რძე "ატენა"`, and "cola" finds iCola, which is in the kind cola.

---

## 13. Settings

`settings.shops`, class `ShopSettings` in `Core/Model/Shops.cs`:

| Field | Type | Default |
|---|---|---|
| `kinds`, `shops`, `hiddenWords` | text lists | empty = everything. At most 50 words, 2 to 40 characters |
| `audiences` | list of `Women`, `Men`, `Children` | all three. Empty is refused |
| `sizes` | `{ audience, type: Clothes or Shoes, names[] }[]` | empty |
| `goodPricePct` | int | 10, from 5 to 40 |
| `blocks` | `{ code, shown }[]` | `myList, newYear, worthALook, endsSoon, secondHand`, all shown |
| `hintClosed` | bool | false |

- `GET` and `PUT /shops/settings`. A changed `goodPricePct` queues `ShopVerdicts`. A changed kind changes what is read next, by itself.
- An unknown block code is dropped, a missing one is added at the end, so a later version can bring new blocks.
- **Where the filter works**: Home, New Year, "Offers now". Not in search, not in a kind that is opened, not in comparisons. One function, `ShopFilter.Mine(settings)`, and `mine=false` in the address of a list lifts it.
- Sizes: an item of a `sized` kind is hidden when its group has names for its type and none of them is in stock. Unisex takes the names of women and men. No known sizes: hidden and counted ("38 have no size we know"). Goods for a group that is switched off in `audiences` are hidden too, also by `size=my` in a kind that is opened.
- Hidden words go through `ShopText.Words` and are compared with `search_text`, by whole words without their Georgian ending (`-i`, `-is`, `-it`, `-iani`, `-ebi`, `-ebis`, `-ebit`, when at least 4 Latin letters stay). So "ბეწვი" fits "ბეწვის". The forms of the search are not used: there "Milka" also finds "milk", and would hide all milk. Short words ("ლუდი") fit only as they are written, and so do other changes inside a word.
- The page splits what is typed at commas and semicolons: "S, M" are two sizes.
- `hiddenByMine` also counts what `size=my` hides in a kind that is opened. The screen needs it to tell "your sizes hide everything" from "no prices yet".

`PUT /sources/{code}` gets `readEveryDays` (1, 2, 7, or null: it stays). For shops `minSecondsBetweenRequests` is 5 to 600.

---

## 14. HTTP API

All below `/api`, only from this PC (`LocalOnly`), errors as today (400 with fields, 404, 409 with `code`).

| Method and path | Answer |
|---|---|
| `GET /shops` | `ShopsDto`: kinds with numbers, shops with the age of their prices, reading state, dates |
| `GET /shops/home` | `ShopHomeDto`: the blocks with at most 5 lines each, in the order of the settings. Empty ones are left out |
| `GET /shops/new-year` | `ShopNewYearDto`: shown or not, first part, number in each part and kind. With `mine=false` everything is counted, for "Show everything" |
| `GET /shops/prices` | `ShopPricesDto`, the one list of all screens |
| `GET /shops/products/{id}` | `ShopProductDto` |
| `GET /shops/search?q=` | `ShopSearchDto` |
| `GET /shops/kind-of?name=` | `ShopKindOfDto` |
| `POST /shops/typed`, `DELETE /shops/typed/{itemId}` | `ShopTypedDto`, 204. The second one also for a saved price |
| `GET /shops/targets`, `POST`, `PUT /{id}`, `DELETE /{id}` | `ShopTargetDto` |
| `POST /shops/targets/preview` | `ShopTargetPreviewDto`: what fits now, number of prices. Stores nothing |
| `POST /shops/finds/seen` | 204 |
| `GET /shops/settings`, `PUT` | `ShopSettings` |
| `POST /page-imports/shop` | `ShopPageDto`, only for the extension |
| `GET /sources`, `PUT /sources/{code}` | With the fields below |
| `GET /export/shop_products.csv`, `shop_prices.csv` | 3.3 |
| `GET /status` | + `newShopFindCount`, `shopPriceCount` |

**`GET /shops/prices`**: `kind`, `part` (New Year: tree, table, presents, warm), `q`, `shop`, `brand`, `size`, `for` (women …), `priceFor`, `min`, `max`, `offers`, `validOn` (a day), `mine`, `model`, `order` (`best`, `unit`, `price`, `ends`, `difference`, `discount`), `page`, 50 lines a page. `order` empty = `unit` when the kind has one, else `best`. `mine` empty = true when neither `kind`, `q` nor `model` is given. `size=my` = the sizes of the settings. Offers, `validOn` and lists without a kind show current prices only.

```jsonc
// ShopPricesDto
{ "kind": { "code": "milk", "name": "Milk", "parent": "food", "unit": "l" },
  "total": 41, "shopCount": 9, "lastSeenOn": "2026-12-04",
  "lines": [ /* ShopLineDto */ ],
  "noSizeCount": 3, "oldCount": 6, "withoutKnownSizes": 38, "hiddenByMine": 0,
  "valid": { "until": 64, "endsBefore": 210, "noDay": 90 },     // null when no offer names a day
  "shops": [], "brands": [], "sizes": [],                       // what can be chosen, with numbers
  "planned": { "shop": "2 Nabiji", "on": "2026-12-07" } }       // when a kind has no prices yet
```

`ShopLineDto`: one product or one model, with its cheapest price under these filters. `section` is `current`, `otherUnit`, `noSize`, `old` or `soldOut`: `productId, name, title, ownWords, kind, brand, sizeAmount, sizeUnit, colours, section, price (ShopPriceDto), shopCount, differencePct`.

`ShopPriceDto`, the same everywhere: `itemId, shopCode, shopName, privateUse, price, priceFor, unitPrice, unit, checkSize, shopSaysOld, earlierOnPricechek, offerFrom, offerUntil, seenOn, savedOn, current, state (current, ended, old, soldOut), place, stock, sizes, verdict, facts, url, linkTo (shop, ekalata, pricechek, none), otherSites[]`. `shopSaysOld` and `earlierOnPricechek` are two fields, so that no screen can mix them up.

A price that is not current has no `verdict`. `total` counts the lines, `priceCount` the current prices in them.

`ShopProductDto`: facts of the product, `cheapest`, `prices[]`, `history[] { itemId, shopName, periods[] { price, priceFor, firstDay, lastDay, reduced } }`, `usual { price, days } | null`, `resell { next, differenceGel, differencePct } | null` with `resellState` (`ok`, `oneShop`, `question`, `privateUse`), `store { saved, until } | null` with `storeState` (`ok`, `doesNotKeep`, `noUsualPrice`, `notCheaper`, `noPrice`), `colours[]`, `otherSizes[]`, `targetId`.

`ShopsDto.reading`: `on` (false with `-NoCollect`), `firstDay` (day of the first shop price, null = none yet), `judgeFrom` (+14 days; the page of a product names it only before that day, and never for a typed or saved price), `showDates` (until +30), `running` (name of the shop).

`SourceDto` gets: `group` (`shop`, `secondHand`, `other`), `readEveryDays`, `shopItemCount`, `notRecognisedCount`, `roundDays`, `roundDoneOn`, `cutLists`. `StopKind` gets `forbidden`. **Part 1 has the first four of them.** The other three, `forbidden`, `RunKind.Robots` and the value of `planned` (null until then) belong to the reading and come with part 2.

**Contract**: `ContractTests` compares every public type of `Core.Dtos` and `Core.Model` with `web/src/api/types.ts`. So **`types.ts` is written in part 1 together with the DTOs**.

### Behaviour the JSON does not show
- `name` is made of facts: kind, brand, detail, size ("Milk, Atena, 3.2%, 1 l"). Without a brand and detail: kind and size. The title of the site always stands beside it.
- `ownWords` says that no site has this title and the customer typed it ("You wrote"). A price typed on the page of a product takes its title over, so it is `false` there. It is in `ShopLineDto`, `ShopProductDto` and `ShopTargetDto`. A line of My list for a kind has no `title`.
- `DELETE /shops/typed/{itemId}` also deletes a product without any other price, and its line of My list. The page then goes to the kind.
- "Worth a look" on Home begins with at most 2 lines of one kind and 2 of one shop, in their order. Others come only when there is room left in the 5.
- A line with `offerUntil` before today is `ended`, has no verdict and stands with the old ones.
- The filter "Still valid on 31 December" is a day in the address, `validOn=2026-12-31`. The app computes the year from the New Year period (1 December to 14 January).
- `planned` is an estimate: the place of the list in the plan divided by the pages of a day.

---

## 15. Web app

Same tools, components and style. No new package. All text in `i18n/en.ts`, no Georgian outside "Title on the site".

### 15.1 Routes

| Route | Page | |
|---|---|---|
| `/` | `HomePage` (new content) | Blocks of P 6.2. With `?budget`, `?city` or `?size` it moves to `/second-hand` with the same address values |
| `/shops` | `ShopsPage` | Tiles, "Offers now", shops |
| `/shops/kind/:code` | `ShopKindPage` | Filters in the address with `useFilterParams` |
| `/shops/offers` | the same component without a kind | |
| `/shops/new-year`, `/shops/new-year/:part` | `NewYearPage` | |
| `/shops/products/:id` | `ShopProductPage` | |
| `/shops/add` | `AddPricePage` | "Type a price", with `?product=` or `?q=` |
| `/my-list` | `MyListPage` | Targets, below them the targets of second-hand (the list of `WatchPage`, as a component) |
| `/second-hand` | `SecondHandPage` | The content of today's `HomePage`, moved, with links to Check a price, Prices, My purchases |
| `/settings/shops` | `WantToSeePage` | P 6.7 |
| `/settings/sites` | `SitesPage` | Three groups, new fields |
| `/new`, `/settings/data`, `/save-page` | | One more part each |

Menu: Home, Shops, Second-hand, My list, Settings. All other routes stay: `/check`, `/market`, `/flips`, `/settings/watch`, the `Moved` redirects. The links to `/` that mean "good deals" (`CategoryPage`, `ListingsPage`, `FlipsPage`, `NewFindsPage`, `WatchPage`, `SavePage`, the two `Moved to="/"`) go to `/second-hand`. The search of second-hand `?q=` opens the new home page with both parts.

### 15.2 Components (`web/src/components`)

| File | What |
|---|---|
| `shops.tsx` | `ShopPriceLine` (name, price, price per unit, shop, place, until, verdict, "The shop says it was") and `ShopLines` with the headings of the sections, used by all lists. `useShopWords`: each `ShopFact`, place and unit as a sentence, one place for the words of P 4 and P 10. `ShopSays`: the three voices. `ShopLink`, `NoPricesYet`, `JudgeDates`, `ShopMessage` |
| `PriceList.tsx` | Filters that fit the kind, the list and its empty states. Used by the kind, the offers and New Year |
| `ShopKinds.tsx` | Tiles, the field that chooses a kind, the answers of the search, "New ones in shops" on a page of second-hand |
| `TellMeDialog.tsx`, `ShopTargets.tsx` | Form with the preview, asked again 400 ms after a change, and the lines of My list. Before there is a valid amount the preview asks with the lowest one (0.05), so it names the cheapest of all prices |
| `BlockEditor.tsx` | "Change this page": `Switch`, "Up", "Down", saved at once by `PUT /shops/settings`. After "Up" the focus stays on the same block, at the end of the list on the other button |
| `ShopHistory.tsx`, `lib/history.ts` | `TimeChart` is for one line. This is a small new chart in `LazyChart`: one step line for each place where the price was read, `null` between periods makes the gap, at most 5, the same numbers as a table. One day: a sentence instead. Five colours in `index.css`, checked for colour-blind people and contrast in light and dark |
| `SearchForm.tsx`, `SecondHandSearch.tsx` | The search field and the answers of second-hand, moved out of the old home page, because two pages use them now |

- `useGet` hooks for each address of section 14, `useAction` for changes. `POST /shops/targets/preview` only asks: it is in `QUESTIONS` of `renderApp.tsx`.
- "See all" of "Worth a look" is `/shops/offers?offers=0`: the best prices, also without an offer.
- A list of everything waits for the settings of the customer, because they filter it. When the settings cannot be read, it asks all the same and shows the error.
- While `firstDay` is null and reading is on: `GET /shops` every 5 seconds, then every minute like `/status` today.
- The list "New finds" (`/new`, before: "New on your watch list") has the parts "In shops" and "Second-hand".

### 15.3 Mock data
`web/dev/mockShops.ts`, used by `mock.ts`: kinds from the real `shop-kinds.json`, about 65 made-up goods in 11 made-up shops with 24 days of history, names in Latin letters and titles in Georgian. It has one of each: every verdict, price per m² and set, check size, sold out, ended, old, online only, branch only, ekalata, pricechek, typed, saved, private use, three colours, sizes, no size, lines of My list that are reached, waiting and paused, a stopped shop. Scenarios: `empty` = nothing read and reading off, `early` = the first day only, `today` and `full` = with verdicts, `running` = first minute, `error` as today. The usual and old prices are written by hand, and a small function gives verdicts and facts from them, so a typed price and a filter get a true answer. It is not the rule of the server.

---

## 16. Extension

- `popup.js` decides by the address: one of the sites of today → exactly the way of today. A host of `shop-rules.json` that is forbidden or refused → the reason and the link "Type a price", **the page is not read**. gancxadebebi.ge → "This site has second-hand things". Any other `https` address with a name → `shop-page.js`.
- `shop-page.js`: a function like `page.js`, run with `activeTab` and `scripting`. It returns `{ url, age, items, meta, shown }`. `items` = the products of `script[type="application/ld+json"]`, also in a list, in `@graph` or as `mainEntity`, each as a new object with **only the named fields** of 11.2. `meta` = the six tags of OpenGraph. A long number in a name that can be a phone is replaced.
- `shown` = visible amounts in GEL. The text is read by blocks. A sign in a block of its own belongs to the number next to it. "99" with a small "95" is 99.95 and has the letters of its largest part (`font-size` as the browser computed it). `crossedOut`: the text or something around it has `line-through` or is `del`, `s` or `strike`. `monthly`: a word for a rate before or after it, also on a line of its own, or "x 12". "-5 ₾" is a discount and left out. The largest letters first, at most 200.
- **An amount that cannot be read is never jumped over**: for a range ("10 - 20 ₾") or "5 99 ₾" it and everything in smaller letters is left out. Otherwise a smaller old price could be taken for the price. Then the app answers `notVisible`.
- The sign of the currency must be text. A shop that draws it as a picture cannot be saved. Not tried on real pages.
- The window shows what the app answered to the look: name, price, title on the site, shop, brand, size, codes. Questions: kind (with the guess, in groups), "The price is for" (piece, kg, litre, m², set), for a new shop the tick with a link to its start page. "Save" is off until they are answered. Then "Saved" with the verdict, its reasons (from `GET /shops/products/{id}`, in the words of the app, compared by a test) and the link to the product, where the price can be deleted. The kinds come from `GET /shops`.
- Every refusal of the app has its own text in the window and the link "Type a price". A test compares both lists.
- A page that is older than 30 minutes: "Reload the page first", as today.
- **"Track this price"** (1.2) after "Saved": sends the same input once more with `track: true`. The app keeps one price of a day, so nothing is stored twice. When it fails, the window says that the price is saved and not tracked.
- `manifest.json`: new version number, no new permission.
- The page `/save-page` has the part "A shop", and until a person has tried one real page: "Not tried on a real shop page yet".

---

## 17. Tests

**Fixtures** are the cut samples, copied to `tests/GeDeals.Collectors.Tests/Fixtures/shops/`, at most 200 KB each, after a look that no name of a person, phone, picture address with a name, or token is inside. `ekalata` gets `totalDeals` = 9 in the test, in code, with a comment. Nothing in a test calls a site: `SiteHarness` and `FakeSites` fail on an unexpected request.

| Where | What |
|---|---|
| Core has no test project of its own. Its tests go into `GeDeals.Collectors.Tests/Shops/`: `ShopSizeTests` | The table of 4.2 and 30 real titles. 1 kg of cucumbers with `2102285000008` is per kg, 1 kg with a real barcode is a piece, 1 kg of sugar is a piece |
| `BarcodeTests`, `ShopIdentityTests` | Check digits, first digit 2, 12 = 13 digits. 2.5% and 3.2% are two. Cola and cola black are two. Same barcode with two sizes are two, but not because of a typed size. Two numbers of one shop never join by name. **The same ekalata name in two chains is one product with two shops, two rows of one chain stay apart.** The two MacBooks of the pricechek sample, and two names that end in ", 256GB", are separate products. A second barcode with the same name separates again. Colours share a model |
| `ShopKindsTests` | Every code once, every parent exists, reused codes exist in the tree, milkshake is not milk, Pepsi from `other` is cola, no tobacco. The Zgapari titles of the sample: RC and Coca-Cola are cola, `წყალი/საირმის` is water, `წვენი/ჰეფი` is "other soft drinks and juice" |
| `ShopTitleTests` | "9150-12 240 სმ" keeps its 240 cm, `6601133615A` stays, `599 12 34 56`, `+995 599123456` and `/599123456` go. The old tests of `Scrubber` and of typed addresses are green without a change |
| `ShopFinderTests` (database) | The own site, the row of ekalata, a saved page of `www.2nabiji.ge` and a typed "2 Nabiji" are one shop. `zgapari.ge` is Zgapari. A saved page of alta.ge is the Alta of pricechek. An unknown host is a new shop |
| `ShopIngestorTests` (database) | All rows of 6. Same page twice on one day = one period, one look day. 8 days between = new period. A number that becomes another thing: another barcode or another size with another title begins a new item. The same title with another size or another barcode, and a barcode that was not known before, go on with the same item, product and history. The bread of ekalata (1.10 and 1.10 until 31 December) has no offer days, the Pepsi (2.49, was 3.65) has them |
| `PublicAddressTests` | `http`, port, user, `127.0.0.1`, `2130706433`, `0x7f.1`, `[::1]`, `10.0.0.1`, `localhost`, `printer.local`, `a.test` refused, a normal shop accepted |
| `Valuation`: `UsualPriceTests`, `ShopVerdictTests` | Every row of P 4.1. The milk: 18 December, 31 December, 14 days later. Offer since the first look: day 20 too early, day 31 normal. Raised for 5 days, then "reduced": not good, and not before real differences. Half price: question, next day good. 1.00 and 2.00: question, the other not "cheaper elsewhere". m² against piece: nothing. Own site and ekalata: one shop. Setting 20: 15% below is normal |
| `ShopTargetTests` (database, in `GeDeals.Valuation.Tests`) | Every sentence of P 6.6 and slice 4: reached already, fall, same price next day, unknown product, first price of a line, 8 days without reading, also with another shop told in between, up and down again, question, typed, sold out. A typed price on a product without keys cuts its line off from nothing |
| `ShopViewTests` (database) | Orders, sections, sizes of P 6.7, hidden word, "valid on 31 December" counts, "cola" and "კოლა" bring no chocolate, resell with private use, clock on 15 January |
| `Collectors`: one class for each reader | All cards of each sample: number, and 3 cards with every field. A page without cards is an error. A card without a price is skipped |
| `RobotsTests` | Groups, longest rule, `*`, `$`, draw, query, Georgian letters, the real rules of dressup (`order=`), topsport (`?`), 2nabiji (`/ru/`) as written in R |
| `ShopReaderTests` (harness) | robots.txt before the first page and once a day. Forbidden: no request, stopped. 404: reads. 500: reads nothing, `IsDueAsync` is false for an hour and after the second try for the rest of the day, while the other sources and jobs run, and no empty runs are written. `Forbidden` gives the alert `forbidden`. 403: stopped, no second request to this site, the others go on. Never two requests within 5 seconds. Page limit. A list that failed is read the next day, also with fewer pages than due lists, and lists that never work do not end the day of the others. One 502 at ekalata does not cost its day. A watched product of pricechek has one history from two pages. Order of the first day. Watched lists never make a round longer than 6 days. Every second day. Round of each shop ≤ 6 days, Dressup ≤ 180 pages (pure test on `Lists`) |
| `StandardProductTests` | The product samples: Domino, Europroduct (importer is no brand), Dressup, Topsport (array, size in `sku`), LC Waikiki, ICR (OpenGraph), pricechek list (nothing). Instalment, two prices, not visible, crossed out, smaller than another price, used, dollar, usual ways to write a price |
| `Api`: `ShopEndpointTests` | Every address, every refusal. `PUT /settings` keeps `shops` and the other way. Import only with the origin of the extension, the look stores nothing. CSV with Georgian letters |
| `WorkerTests` | `shops` stands after queued work and before `focus`, gives way, not with `-NoCollect`. `HostTests`, `DatabaseTests`: 20 sources instead of 10. `SiteHarness` truncates the new tables and has shops switched off unless a test wants them |
| **Second-hand unchanged** | `ShopIsolationTests`: the same seeded listings, valuation with and without 200 shop items → equal normal prices, verdicts, deals, search and categories |
| `ShopMigrationTests` (new, `GeDeals.Api.Tests`) | A database at `WholeMarket` and later migrations with listings, snapshots and purchases, then `Shops`: every old row is equal (hash of each table). `Down`, then `Up` again |
| Web: `screens.test.tsx`, `logic.test.ts`, new `shops.test.tsx` | All new pages × scenarios: no Georgian outside titles, no `undefined`, no `NaN`. Words: no "Good price" for a question, pricechek always named. Filters in the address. Old home address with a budget. Order of the blocks, keyboard |
| `extension.test.ts` | The old bodies are byte for byte the same. New bodies in `tests/Shared/PageImport/shop-*.json`, read by .NET too. A page with a seller, reviews and a description: none of it in the body. A forbidden host: nothing is read |

---

## 18. Upgrade and way back

**The steps with all commands are in [HANDOFF.md](HANDOFF.md#upgrade-to-07).** Here is what happens and why.

**Before**: `%USERPROFILE%\ge-deal-tools\backups\before-shops` has the project and a dump of the database from 2026-12-04, 00:07. Nobody changes it. **The copy of the project is not complete: `src/GeDeals.Core/Data` is missing** (`AppDbContext`, the seeder, all migrations), so version 0.6 cannot be built from it alone. The dump is complete and was restored. The older copies in `backups` lack it too. A folder named "data" was probably left out when they were made (unverified). Before the upgrade, copy the folders `bin` of the running version 0.6: they are the old program.

**Upgrade**
1. Everything is tested on a **copy** of the database first: `createdb ge_deals_shops_trial`, `pg_restore` of the dump, the app on another port with its own `web/dist` folder (`WebDist`) and its own output folder. Never `ge_deals`, never `web/dist`, never `src/*/bin` while the app of the user runs.
2. `scripts\stop.ps1 -KeepDatabase`, then `scripts\start.ps1` **without `-NoCollect`**. With this option no shop is ever read. It also lets the app read gancxadebebi.ge again, at most 30 pages a day, as before.
3. `DatabaseStart` makes `before-update-*.dump`, runs the migration, adds the ten sources and the shops. If the dump fails, nothing is changed and the app does not start, as today.
4. `chrome://extensions`: reload GE Deal Tracker. The old extension keeps working with the new app, because the old address is not changed. The new one cannot save shop pages with an old app: it gets 404 and shows a general error.

**Stop reading shops without going back**: Sites, switch off each one. Or start with `-NoCollect`.

**Way back to 0.6**: the old program cannot read the new words in old columns (`Shop` in `collection_runs` and `source_usage`, `ShopPrice` in `alerts`), so it must not run on the new database. Two ways:

| Way | What is lost |
|---|---|
| Restore `before-update-*.dump` into a **new** database, change its name in `.secrets`, start the copied old program with it ([HANDOFF.md](HANDOFF.md#way-back-to-06)) | Everything since the upgrade |
| `Down` of the migration on a copy: it deletes shop alerts, `Shop` and `Robots` rows in `collection_runs` and `source_usage`, the ten sources, then the new columns, views and tables | Only shop data. Second-hand keeps what came after the upgrade |

`Down` never runs on `ge_deals` itself. First a copy, then the name in `.secrets` is changed.

---

## 19. The three parts of the work

One developer after the other. Each part ends with a green `dotnet test GeDeals.sln`, and `npm test`, `npm run lint`, `npm run build` (into another folder while the app runs: `npx vite build --outDir <lab>`). Nobody reads a real site in part 1 and 3. If time is short: the order of P 11, and the history is stored first.

### Part 1: backend core
**Builds**: sections 3, 4, 5, 6, 7, 10, 11.1, 11.3, 12, 13, 14 without `/page-imports/shop`. `types.ts`.

Order of work, so that something can be used early:
1. Entities, migration, seeder (sources **and** shops, all ten), `ShopMigrationTests`, `ShopIsolationTests`.
2. `ShopText`, `ShopKinds`, `ShopSize`, `Barcode`, `ShopFinder`, `ShopIdentity`, `ShopIngestor`, `Scrubber.RedactMobile`.
3. `UsualPrice`, `ShopVerdicts`, `ShopPriceService`.
4. `ShopViewService`, DTOs, `types.ts`, endpoints, search, settings, typed price, CSV.
5. Targets and messages.

**Hands over**: `ShopIngestor.ApplyAsync(drafts)`, `IShopPriceService`, `IShopTargetService`, and a test helper `ShopData` in `tests/Shared` that stores made-up drafts for given days.

| Done means | How to see it |
|---|---|
| Old data is the same | `ShopMigrationTests` on made-up data, and on a restored copy of the dump: numbers of rows and hashes before and after |
| Second-hand is the same | All old tests are green without changed numbers, except the 10 → 20 sources. `ShopIsolationTests` |
| The rules of P 4.1 and 6.6 | One test for each sentence in section 17 |
| "milk", "რძე", "rdze", "cola", "winter jacket", "coca cola" lead to the right kind | `ShopViewTests` |
| Contract | `ContractTests` green |

Until part 2 the ten sources are seeded but nothing reads them: there is no job yet. `JobKind.ShopVerdicts` is there: once a day, and only when there are prices of shops.

### Part 2: connectors and reading
**Builds**: sections 8, 9, 11.2, the job in the worker, the new fields of `/sources`, `POST /page-imports/shop`, `extension/shop-rules.json`.

1. `Robots`, the check in `SiteClient`, `RunKind.Robots`, the alert `forbidden`, 5 seconds, 10 MB.
2. `ShopPlan`, `ShopReader`, `JobKind.Shops`, with a made-up connector in the tests.
3. ekalata, 2 Nabiji, Dressup → a first real reading.
4. Domino and Gorgia, Biblusi. 5. Europroduct and Zgapari, pricechek. 6. `StandardProduct`, import. 7. Topsport.

**Done on 2026-12-04.** All of this is built. The first real reading answered for all ten sites and nobody refused: results in `research/shops.md`, "First reading by the app". Four things were wrong and are fixed with tests: some barcodes of Europroduct had a digit too many, an empty category of Topsport was taken for a changed page, some New Year goods, trench coats and raincoats had no kind, and a category of the site that its own words exclude (New Year lights under "lighting") now gives way to the words of the title.

**The first real reading**: on a copy of the database, only after all tests of a reader are green. robots.txt and one page for each site, then the first list. **At most 6 requests to a site on that day, robots.txt included**, 5 seconds apart, stop at the first refusal and write it down. Never a site that is stopped or not in section 9. Compare five prices by looking at the page that was read, not with new requests. `source_usage` of a copy does not know what the app of the user asked: count both by hand on the day of the upgrade.

| Done means | How to see it |
|---|---|
| Each sample is read right | Reader tests |
| Politeness | `ShopReaderTests`, and the log of the first real reading: times, numbers, robots.txt first |
| First prices within 2 minutes | Start on a copy, look at `shop_items` |
| Nothing personal | Search the new tables and the log of the trial for phone numbers, picture addresses and the word "seller" |
| A full round ≤ 6 days for each shop | Test on `Lists`. The real answer needs a week |

### Part 3: web app and extension
**Builds**: sections 15 and 16, the texts, the mocks, `README.md`, `OVERVIEW.md`, `TECHNICAL.md` (a link and the new sources), `HANDOFF.md`.

1. Mock data. 2. Move today's home page to `/second-hand`, menu, old addresses. 3. `ShopPriceLine`, kind page, Shops, search with two parts. 4. Product page with the chart. 5. Home with blocks, New Year. 6. My list and "Tell me when". 7. "What I want to see", Sites, Data. 8. Type a price, the extension, `/save-page`.

| Done means | How to see it |
|---|---|
| Every screen of P 6 and every empty state of P 9 | `screens.test.tsx`, and screenshots of the mock in light and dark, at 390 and 1280 px |
| Second-hand pages look and work as before | Old screen tests with only the new routes changed |
| Works with the keyboard | By hand on Home, kind page, "Tell me when", "Change this page" |
| Old saves of the extension work | `extension.test.ts`: old bodies unchanged |
| With the real server | The app on a copy of `ge_deals`: a price typed, four made-up shop pages saved through the window, a line on My list, the settings. No shop was read in this part, so the five lines of Milk by hand are still open |

---

## 20. Open points

**Not seen on a real answer (unverified)**
- The filter of Dressup in other categories than women's coats. Without it the reader asks without the filter (9.3).
- The home page of Topsport was not asked by the app. The same kind of links stands on its category pages, and there the pattern finds them.
- The number of pages of most categories of Europroduct and Zgapari. The festive list of Gorgia has more than 5 pages, the New Year list of Domino at least the 20 that we read.
- A page of one product at pricechek (for watched products) was read only from the sample.
- Whether numbers of a shop stay the same for months. For ekalata the name is used instead.
- Which unit other texts of Domino than `/ც`, `/მ2`, `/ნაკრ` mean. Such cards are skipped.
- How the sites behave after a week. Each can refuse.

**To look at with real data**
- How many products match. If few, only the history gives verdicts, and that is said in the app.
- "Not recognised" for each site. The words of the kinds come from 10 samples and need a second round after the first days.
- The size of `search_text` searches without an index. Above 100,000 items a `pg_trgm` index is the next step.
- Cut lists of 2 Nabiji (exactly 24).
- A chain whose site we do not know (most of the 16 of ekalata) becomes a second shop when the customer saves a page of its site. The way out is its `url` in the seeder.

**Decided here without asking**
1. One forbidden address stops the whole site until a person looks.
2. The items of ekalata are known by name, so a corrected name begins a new history.
3. Watched goods are read daily only as far as the round of 6 days allows. P 6.6 says "read first each day". For Dressup both together do not fit into 30 pages, and old prices in all other kinds would be worse. There a watched kind is read first in each round, so a message can come some days late. "When we last looked" stands on the line.
4. pricechek: only the discounts and watched products, no categories.
5. "Save this page" saves one product of a shop, never a list (11.2).
6. A shop is added by saving one of its pages or by typing a price. A program that reads any address the customer types is not built (P 7.3): its terms would be looked at by nobody.
7. Raw pages of shops are not kept, so a reader that was wrong cannot be run again over old pages. The prices of that day are then lost, not repaired.

---

## 21. Version 0.8: backend

What and why is in [PLAN_0.8.md](PLAN_0.8.md). Here is where it is, and what was decided while it was built.

### 21.1 Parts

| Part | File |
|---|---|
| Sizes, kinds, brands, barcodes | `ShopSize`, `ShopKinds` (groups of each source), `ShopBrands`, `Barcode.OfMaker` in `Core/Shops` |
| One recalculation of stored goods | `Core/Shops/ShopRepair`, called by `DatabaseStart` after the seeder |
| Help with typing, links, Enter | `Core/Shops/ShopSuggest`; `ShopWords` keeps the vocabulary in memory until a price is read |
| A look at a price we know | `ShopIngestor.LookAsync`: only price, stock and day |
| Ideas | `Valuation/Shops/ResellIdeas`, `ResellService`; sums in `ResaleMath`, results in `FlipResults` |
| Season | `Valuation/Shops/ShopSeasons`, empty until the numbers of Geostat are stored |
| Line and state of a tracked product | `Valuation/Shops/TrackHistory` |
| Addresses | `ResellEndpoints`, `FlipEndpoints`, `ShopEndpoints` |

### 21.2 What a round proves (8.3)

- `round_began_at`, `whole_began_at` and `proof_began_at` as in the plan, 3.2. They are set in `ShopReader.StoreAsync` in the transaction of the page.
- A page with a card that cannot be read breaks the proof, but not the page: its other prices are stored. So does a page without goods that the known number of pages includes.
- `seen_at` of an item is when it was last on a page, `seen_on` the day of the last look at its price. They differ only while an offer has not begun.
- `ShopList.Partial`: a list that shows only a part by its nature. `ShopList.GoesOn`: the same pages go on in another list, so it is not cut.
- `ShopState.Gone` stands between `ended` and `old`. Sold out is still not gone.
- `GET /shops/prices` has `cut`: which lists of this kind we do not read to their end.

### 21.3 Verdicts (7.2)

- `LowestSeen` stands between `GoodPrice` and `AboveUsual`. It is said only where it would be `TooEarly`: at least 14 days and 3 looks, no usual price, nothing lower seen, and `goodPricePct` below the middle of the earlier days.
- "Check it first" is lifted by: the same barcode or maker code and an old price of the shop within 10% of the other shop; other shops on the same page of pricechek.ge, when the price is at least 60% of the next one; or the answer of the customer for exactly this price.
- **The other shops of pricechek.ge count for 21 days**, not 7, both here and as the limit of an idea. Their pages are read again after 14 days. With 7 the question would come back every week.
- `left_out` ("something else") takes this price out of every comparison, out of ideas and out of the line of a followed product. Undo brings it back, and another price asks again.
- A price per unit of more than 20 times, or less than 8% of, the middle of its kind sets `check_size`. Only lists per unit and lines for a kind leave it out. A line for this product keeps it.

### 21.4 My list (10)

- `POST /shops/targets` for a product that is followed already gives the same line with 200. A new goal is put onto it, "Track" takes none away. "Look again" and the month stay when the request does not name them. Only `PUT` clears them.
- Undo of a deleted line sends its `createdAt` and `startPrice` with the `POST`. Only a new line takes them. What was told before is not kept, so a price that was told once can be told again.
- Another shop, size or measure (`PUT`) begins with its own first price: the first day since the line began on which we know one. When that is later, the line begins on this day. With a size and no shop it begins today, because nobody knows which shop had it before.
- One click ("Track", the extension, a purchase) sets `any_fall`. What only the customer typed or saved also gets "look again" after 7 days.
- Messages have a `code`: `fall`, `look`, `month`. "Any fall" compares with everything since the start and is said at most once a day. "Look again" is said once for each look, the month once a year and not in the month in which it was set.
- The line of a product is the cheapest price of each day, a new point only where it changes, and the last day.

### 21.5 Purchases

- `buy_price_gel` and the costs are for all pieces. `sales` decides as soon as it is not empty. `sell_price_gel`, `sold_at` and `sold_where` are then only written for exports.
- A plan is in no sum, no result and no accuracy. `POST /flips/{id}/buy` makes it a purchase.
- The evidence is stored once, when the plan or purchase is made.

### 21.6 Upgrade

- Migration `Version08` only adds columns and two indexes. The way back drops them.
- `ShopRepair` runs at the first start, once (`settings.shops_repaired`), in one transaction with the lock of the ingestor. It changes kinds, sizes, brands and codes of goods by the named rules and joins what is one product now. Prices, days and periods stay as they are. There is no way back from it other than the backup.
- Measured on a copy of the real database of 4 December 2026 (5,338 items): 245 kinds, 45 sizes, 176 brands, 7 codes, 16 products joined, 16 seconds. `shop_prices` had the same content before and after.

### 21.7 Pages of single products

- `ListOf` of a connector gives the page of one product as a list with `OfProduct`. Dressup, Topsport, Gorgia, Domino and Europroduct have it since 0.8, with `OnlyPrice`: `ProductPage` reads one JSON-LD `Product` with one price in GEL and the address that is stored, and `LookAsync` changes price, stock and day, nothing else. Another product, two prices or another currency: nothing is stored, the run has a note, and the page waits until tomorrow.
- **`SiteClient.AllowsAsync`** asks the stored robots.txt before such a page is planned. A forbidden one is never sent and does not stop the site: the customer chose this address, not the site. The card then says `NotAllowed`.
- 404 or 410: `proof_began_at` of the row in `shop_lists` is the first such day, `PageGone` is shown from then on, until the page or a list has the product again. On a second day `gone_on` of the item is set, and the page is not asked again.
- These rows are never a list: they count in no round and no proof, and are not learned.

### 21.8 The plan of a day (8.3)

- Order: pages of tracked goods, daily lists, pages of ideas (only pricechek.ge), the other lists. A tracked product whose list comes today anyway has no page of its own.
- **After a failed run** (HTTP 5xx, no answer) the order is: a list, then ideas, then tracked goods. So pages of products that never work do not end the day of the lists with 3 failed runs. A page that failed, also one that moved (301) or is about another product, goes behind the others: what counts is the last day with a price or a failed try. An idea that failed comes with those that are read again.
- Tracked: at most 5 a day and a fifth of the limit, and only so many that a round is at most one day longer. From a limit of 5 pages a day one is always there. Below that no page of a tracked product is read, only the lists. `ShopRound.Looks` has the next day of each.
- Ideas: at most 14 a day. First those where another shop decides and 5 days are over, then those that were never read (the doubtful ones last, the largest fall first), then the others after 14 days. `ShopRound.IdeasDoneOn`, the day when each was tried once, is `lookedAllOn` of `GET /resell/ideas`.

### 21.9 Geostat (TECHNICAL.md, 4.14)

- `EvidenceCollector` and `ConsumerPrices`. Three kinds of runs at one source, told apart by `category_code`: none (homes, as before), `country-changes`, `country-prices`.
- `external_facts`, `cpi:<name>`: one row for each name with all its months since 2011, replaced as a whole when a new month is there. `prices:country`: one row for each month since 2020, `"Egg|10 piece"` = price.
- The averages need 84 requests once. The limit of 30 a day makes three days of it, the newest month first. After that the previous month is looked for every third day until it is there. A start of the app asks nothing twice on one day.
- The pause of Geostat is 5 seconds now. `ShopRepair` raises it once where it was lower.
- `ShopSeasons` uses the changes of kinds that can be stored. `CountryPrices` gives `averages` of a product when the unit is the same.

### 21.10 Used goods

- Kinds below `used` have `"used": true`. `ShopKinds.Of` never gives them by words of a title, only by the category of Breezy. They are in no idea.
- `UsedGoods`: the same model has all words and the memory of the used one, and none of "pro, max, plus, …" more. It gives `used` of a product and the line `used` of an idea.

### 21.11 Left to the next part

- Done in the web app (22): `used`, `averages`, `PageGone`, `NotAllowed`, `lookedAllOn` and the seasons.
- Not built: the line of used goods on the page of a second-hand listing. No address of the API gives it.
- Pages of products, pages of ideas and a round of Breezy were not read from the real sites by the app ([research/shops.md](research/shops.md), "Second reading by the app").

---

## 22. Version 0.8: web app

It adds to section 15. The words of the rules are in [PLAN_0.8.md](PLAN_0.8.md).

### 22.1 Routes

| Route | Page |
|---|---|
| `/resell` | `ResellPage`: ideas with filters in the address (`money`, `kind`, `min`, `evidence`, `sort`, `page`) |
| `/resell/when` | `WhenToBuyPage` |
| `/flips` | `FlipsPage`: plans, to sell, sold. `?tab=costs` is the tab Costs |
| `/settings/money` | `MoneySettingsPage`: good price in %, smallest difference |

### 22.2 Components

| File | What |
|---|---|
| `Combobox.tsx`, `SuggestField.tsx`, `lib/recent.ts` | One list with its keys. Free text with suggestions and the last 8 values of the field, which stay in this browser |
| `SearchForm.tsx` | `ShopSearch` on Home, Shops and in the header. On a phone the header has a link to Home instead |
| `lib/priceFilters.ts` | Address + settings → filters. Used by `PriceList` and by the block of a saved search on Home, so both show the same |
| `SaveSearch.tsx` | Name and path, at most 30, each name once |
| `useSaveShopSettings` in `api/hooks.ts` | The only way to save `/shops/settings`. It reads the newest ones and changes only its own part, so an old "Undo" takes nothing else back |
| `TellMeDialog.tsx` | Also `TrackButton` (one click, Undo, "Tell me when…") and `TrackSomething` |
| `ShopTargets.tsx`, `StepLine.tsx`, `CompareTracked.tsx` | The card of a followed price with its line, how it stays current, "look again", 2 to 5 things in one chart and one table |
| `Resell.tsx`, `FlipDialog.tsx` | Idea rows and reasons. Plan, purchase and sale. **All sums come from `POST /resell/calculate`**, the page computes none |
| `LeaveGuard.tsx` | Asks before a link or a closed tab takes away changes |
| `public/theme.js` | Sets light or dark before the first paint |

### 22.3 Mock

`dev/mockShops.ts` and `dev/mockResell.ts`: up to five months of history, lines of My list in every state, ideas of each reason and some to look at first, a plan, purchases with part sales, seasons. Everything is made up, and the page says so.

### 22.4 Contrasts, measured

On the page, on a card, and in a grey field on a card. Text needs 4.5:1, edges and lines 3:1.

| | Light | Dark |
|---|---|---|
| Text | 15.5, 16.8, 15.1 | 19.3, 15.6, 12.8 |
| Grey text | 5.2, 5.7, 5.1 | 8.2, 6.6, 5.4 |
| Links | 5.1, 5.6, 5.0 | 8.0, 6.5, 5.3 |
| Green, "Good price" | 5.0, 5.4, 4.8 | 11.6, 9.4, 7.7 |
| Yellow, warnings | 5.6, 6.1, 5.5 | 12.2, 9.9, 8.1 |
| Red | 5.4, 5.8, 5.2 | 8.3, 6.7, 5.5 |
| Edges of fields | 3.3, 3.6, 3.2 | 5.1, 4.1, 3.4 |
| First line of a chart, ring of the focus | 4.3, 4.7, 4.2 | 7.0, 5.6, 4.6 |

White on the blue button: 4.7. Grey text on a second button would have 4.0 in dark, so counts there are 75% of the text colour. The five colours of charts pass the check for lightness, colour blindness next to each other and 3:1, in light on #ffffff and in dark.

---

## 23. All shops, part A

Plan: [PLAN_MARKET.md](PLAN_MARKET.md), part A of section 11. What was found out about the sites: [research/market.md](research/market.md). Here stands how it is built and what is different. Part B (facts, finding) is section 24. Parts C (niches) and D (screens) are not built. **It is not to be upgraded alone**: the lists still load all current goods into memory.

### 23.1 Where it is

| File | What |
|---|---|
| `Core/Shops/shop-sites.json`, `ShopSites.cs` | One row for each of the 252 shops, and what the rows of one system have in common. 217 are on, 35 begin switched off: 23 until somebody read their rules, 11 Shopify shops (D1), 1 for adults. A row that cannot be used is left out with its reason (`Broken`), and the others work |
| `Core/Shops/shop-census.json`, `ShopCensus.cs` | 171 hosts that a program may never ask: 103 forbid it, 24 refused, 44 can only be read by hand. A test fails when one of them is a row |
| `Collectors/Shops/ShopSystemConnector.cs`, `ShopCard.cs`, `Money.cs` | The two readers. JSON from an answer or from inside a page, and HTML cards (AngleSharp, the only new package) |
| `Core/Shops/ShopConditions.cs` | New, opened, used, copy, ad, auction or not said: one rule for all shops |
| `Core/Shops/ShopIngestor.cs` | Storing, with one question for all goods of a page |
| `Collectors/Shops/ShopPlan.cs`, `ShopReader.cs` | Which site is next, and up to 20 pages of it |
| `Api/Worker/ShopLanes.cs` | Up to 8 sites side by side, and one lane for looks |
| `Collectors/Shops/ShopLooker.cs`, `RulesPage.cs` | "Add a shop" and the words of rules. No screen yet |
| `Collectors/Http/SafeAddresses.cs` | Connects only to public addresses, for all sites |

### 23.2 A row

A place is a CSS selector, with `@name` for an attribute, or a path in JSON.

| Written | Means |
|---|---|
| `a ?? b` | The first one that has a value |
| `a =~ (\d+)` | The part in brackets |
| `a.*.b` | Of all things of a list |
| `/product/{slug}` | A text with values in it |
| `=GEL` | This word itself |

Systems of the second part: `woo-html` reads the pages of a WooCommerce shop whose open list is closed or missing. `shopify` reads `/products.json`, and a thing is sold out only when all its variants are. A list whose address counts goods (`{start}`) has pages like one with `{n}`. "$undefined" in the data of a React page is no value.

`pages` is the whole round, over all lists, with the highest number of the record. It sets the pages of a day and how often a round begins. Nobody knows it: `daily`.

**The kind of a list that the row names wins over the words of its key** ("Food-For-Soft" is hair care). `"sells": ["other"]` is for shops whose kinds do not exist yet, such as car parts. There neither a category nor a title says a kind of other goods: a mirror is no decor. Part B gives them their kinds. Everywhere else the name of a category may say any kind, also outside `sells`, because `sells` names only the main groups.

A new shop of a known system needs the host, the name, the group, what it sells and its list. Then a cut answer in `tests/GeDeals.Collectors.Tests/Fixtures/sites/<host>` and what must be read from it in `expected.txt`. The test `Write_expected` writes that file when `SITES_EXPECTED` names one, **and a person has to compare it with the sample**.

### 23.3 What is stored

- **A price is compared** only when it is in GEL, for a known unit, not a "from" price, and not of a copy or of a thing whose condition nobody says (`ShopItem.Compares`). The shop must count as evidence too. All others are shown.
- **Currency**: `asked` and `asked_in` are what the shop says, `price` is worked out on the day of the look. The history has what was asked, so a new rate is no new price. Without a rate there is no price.
- **Variants** are goods of their own when their prices are different. The parent is then not shown beside them. Its mark is `variant_of` = its own number.
- **Copies, used, opened, not said** get no key from barcode or code, so they are never the same product as the new one.
- **`price_from` and `condition` of a price period**: what they were at that time. A change of one of them begins a new period, and only periods like the present one are its history (`ShopPrice.IsLike`). So "from 200" is never the usual price of one exact size, and a used price never that of a new thing.
- **`gap_days`**: with rare looks the same price goes on in the same period. Nothing is concluded from days that nobody saw.
- **`shop_stock`**: a row only on a day on which the stock changed. Kept for two years.
- **A page is refused as a whole** with at least 10 known goods, when half of the changed prices changed by the same factor of 10 or 100, when most known prices are missing or in another currency, or when more than a fifth of its numbers mean other goods now.

### 23.4 Reading side by side

- `ShopBoard` knows which sites are busy. A lane takes the next site, reads up to 20 pages, and then its prices are judged. Judging and the storing of one page have one common lock in the database, held for one page or one part of the judging.
- The daily copy closes the lanes first and opens them again. The next page of each site stands in `shop_lists`, so nothing is lost.
- Order: daily lists of sites that work, then sites that were never read, then the one that waits longest. On the first day the groups take turns, chosen groups (`FirstGroups`) two for one, and `first_for_me` before all.
- Rows with the same word in `lane` are never read together. All Shopify shops have `shopify`.
- Once in 30 days the rules of a shop are read again. More words about programs, copying or personal use than before: the site stops until a person has looked.
- Health is `sources.trouble`: a few words of `SiteTrouble`, shown as `needsYou` by `GET /sources`.

### 23.5 Add a shop

A look is a row in `sources` with `look`. `IShopLookService` does it in steps: robots.txt, start page, rules, **then it waits for the customer**, then two pages of goods, then Save. Six requests for everything, counted in the database before each one. Systems: WooCommerce, CS-Cart and Wix. All others are "only by hand".

### 23.6 Different from the plan

| Plan | Built, and why |
|---|---|
| Columns of section 9 | Four more: `sources.trouble`, `sources.trouble_since`, `shop_lists.round_cards`, `shop_lists.whole_cards`. Without them "fewer than half of the last round" and "for 14 days" cannot be known after a restart |
| `Down()` leaves what was read | It takes the new sites, their goods and their shops away, because the version before knows none of them. Their prices are lost, as the plan says |
| Two small classes for gamatech, and for ee.ge and zoommer.ge | Rows were enough |
| Groups by goods of their size | By sites that have begun. With several lanes a large site says nothing until its end |
| The customer can type the address of the rules | Not built. All links are shown, and the customer opens them |
| "They forbid it" can be answered again | It is final. "I am not sure" can be answered again |
| Six shop systems in a look | Three. The others need places that nobody can guess from a start page |
| `JobKind.Shops` | Is gone, the lanes do it. `JobKind.ShopDay` judges once a day what changes by time alone |

### 23.7 Good to know of single shops

- **Only in part**: thermocenter, mandarina, imart, beon, myo, myredberry, primeshop, gigant, pc, ee and zoommer. zoommer.ge gives the first 28 goods of each category.
- **Lists that are learned from links**: the outdoor shops, asbshop, ee, zoommer, itworks, happyday, gn, ultra, iptech, shopmania, kontakt. Nobody has followed these links to the end, so whether every category is found is not known.
- **handcraft.ge** is read only in part. **happyday.ge** counts as in part too: that one page holds a whole category was seen with 87 goods only. After the first reading, compare a category with several hundred goods, and take `partial` away when it is whole.
- **itworks.ge** has `pages` 300 and **ultra.ge** 200, the highest estimates. Nobody counted **gn.ge**, so it has 100 pages a day. **bodybuilding.ge** is read once in 6 days: its home page has 390 goods, and its lists have 25 pages and more.
- **cosmetics.ge**: all goods are body care. The titles are Russian, and the kinds have no Russian words yet.
- **enex.ge**: the record names the mark of the old price, the sample has no reduced thing.
- **gtlpalace.ge**: porcelain with a size such as 60x120 is a tile, so its unit is not said. No tile is in the sample, so how the shop writes the titles is not known.
- **Prices are shown and nothing is concluded from them** (`evidence: false`): topautoparts, collectors, partsclub, elitesport, ebuy, pos, bodybuilding, craftbox, satevzao, storex, besides those of the first part.
- **collectors.ge, giftoy.ge**: no field names the currency. The record says lari. At giftoy a smallest number of pieces may apply.
- **gredmoto.ge**: the name of its list in the page was not seen, so any name is taken.
- **kontakt.ge** belongs to "Kontakt Home", which is known from ekalata.
- **gamatech.ge**: the state of a thing stands only in a text that we do not take, so all is `NotSaid`. **pet-me.ge**: its old prices are not taken. **newparts.ge**: titles without the car. **olma.ge**: the site cuts its titles.
- **surneli.ge, aromati.ge**: the category is the brand. **scootscoot.ge** needs two lists.
- **monadire.ge** keeps clothes, bags, accessories and fishing. Never weapons.
- **"Replica"** is a design of helmets in motorcycle shops (`replicaIsDesign`), and a copy everywhere else.

- **The four Wix shops and geohub.ge** are read with one address that has a high page number, because it brings all goods up to that page. The number has about a quarter to spare. When a Wix shop still grows past it, its list counts as cut: nothing is gone, and the sites page says so. geohub.ge names no total, so there only the spare pages help. **A number above the last page was not tried at any of the five.** If such a page is refused or empty, take the proven numbers: esox 78, petsup 14, hikers 4, georidersshop 86, geohub 6.
- **kidlykids.ge, brickline.ge, bastion.ge, amtile.ge** list each thing once for each language. One is kept, by its address. The number of goods that such a shop names counts all copies, so ours stays.

### 23.8 Samples that are not exactly the answer

All are cut. In thermocenter.ge and provider.ge the form around each card was added by hand, because the record has only the inside. The outlet goods of ee.ge and "reduced" of georidersshop.ge were brought into the form of their list. esox.ge was cut to whole goods. Six samples end in a cut card, which counts as "not read": liloshop, beon, altex, bookland, holst, provider. In the second part these were repaired by hand where the cutting broke them: the first or the last card of mhouse, myvelo, bukinistebi, valorem, mira, itworks, partsclub, elitesport, vlad, mstore, cosmetics and pinskdrev. The data of geekprime, badagi, happyday, matrasebi, gtlpalace, gn, royalmedical, baristo, alldigital, legkostore, gredmoto, elitlight and mikiri were put back into the form in which the record says that the page holds them. Pictures and descriptions were taken out. **So these rows are only as good as the samples. No site was asked for this part.**

### 23.9 Measured on 2026-12-05

| What | Result |
|---|---|
| Storing a page of 100 cards among 500,000 goods (`ShopSpeedTests`, started by hand) | 305 to 503 ms, the first page 560 ms. Judging it: 55 to 232 ms |
| Migrations `Version08` and `AllShops` on a restored copy of `ge_deals` (8,578 goods) | All 37 old tables have the same content after the upgrade, and after the way back |
| The same copy after one start of the new program, with the first 165 rows, without reading, and the way back | The 165 sites and their shops are gone. Goods and price periods are complete. Different are only tables that the first start of 0.8 writes |
| `GET /sources` with 188 sites on that copy | 619 ms the first time, then 67 ms |

### 23.10 Open

- **No site was read by the new readers.** The first real reading must be compared with the pages by eye, at least ten shops of different systems.
- A page that the guards of 23.3 refuse is refused until a person looks. There is no button that says "this is right". A shop that really changes its currency stays silent until then.
- The numbers of the giants, the load on the first day and the memory of the lists with 100,000 and more goods were not tried.
- The chart of a product still shows "from" prices and prices of another condition like all others. It can say so in part D.
- A followed product whose exact price becomes a "from" price can be told as a fall. The line of its history leaves such days out.
- There is no screen for looks, rules, many at once and health. That is part D. Until then the sites page is a long list.

## 24. All shops, part B

Plan: [PLAN_MARKET.md](PLAN_MARKET.md), part B of section 11 (kinds, facts, the same product, finding, coverage). Part A is section 23, part C (niches) section 25. Part D (screens) is not built: the new endpoints have no screen yet. **It is not to be upgraded alone**: parts A and B share the migration `AllShops`.

### 24.1 Where it is

| File | What |
|---|---|
| `Core/Shops/shop-kinds.json`, `ShopKinds.cs` | 345 kinds in English, Georgian and Russian words, with `marks`, `not`, the categories of sites (`sites`) and `same` |
| `Core/Shops/shop-facts.json`, `ShopFacts.cs` | About 110 facts for more than 125 kinds from at least 14 groups (a test counts them), each with examples and traps that a test reads |
| `Core/Shops/ShopSorter.cs` | The job `Facts`: kind, facts and keys of all products again when `FactsVersion` changed, in blocks of 1,000; a choice of the customer for one product or one category of a shop |
| `Core/Shops/FindSql.cs`, `FindWriter.cs` | The table `finds`: its SQL, and writing it in the same transaction that judges |
| `Valuation/Shops/FindService.cs`, `FindCoverage.cs` | `GET /finds`, `GET /finds/coverage` |
| `Core/Shops/ShopCensus.cs`, `shop-census.json` | 491 hosts: 288 can be read, 117 forbid it, 35 refused, 51 only by hand. Host, verdict, what it sells, reason code, goods, link for words. No texts of records |
| `Api/Endpoints/FindEndpoints.cs` | `/finds`, `/finds/coverage`, `POST /finds/build`, `/shops/unsorted`, `PUT /shops/products/{id}/kind`, `PUT /shops/products/{id}/same/{other}` |
| `Api/DatabaseStart.cs` | First start of part B: sorting and building `finds` once, when `FindsVersion` is null |

### 24.2 Kinds
- 345 kinds, not 280: a kind is one thing people choose among, and the 1,051 titles of the samples needed them. The test `Most_titles_of_the_market_have_a_kind` demands at least 85% at the lowest level and at most 2% in `other` (the plan: 80% and 5%). The 200 titles with a right answer in the test file were labelled while building, **not by the owner** (the plan wanted a person): at most 4 may be wrong.
- Georgian endings: the genitive (`სკამის`) is not cut away; where it is needed, the kind has it as a word of its own. Words of one letter must be equal. Words of two letters begin a word, as in 0.7 (`ShopText.Has`, which the search of `/shops/prices` and the suggestions still use after the SQL). Plan 6.2 said they must be equal; that would make two screens disagree, so the plan is corrected.
- Real-data copy: 398 of 8,443 goods (4.6%) stay in `other`.
- `/shops/prices?kind=` shows only new goods: a used phone is no cheaper phone. Words show all conditions. The group `used` is gone, the condition says it.

### 24.3 Facts and the same product
- Non-number kinds: all known facts are in `fact_key`, not only those of `same`. Kinds with `number`: the facts of `same` are in the key, and any other fact that both know and that differs keeps them apart.
- Joining by title is lazy: the first of two numbers of one shop keeps the key, the other gets none.
- A fact that two values contradict is not known. "36 ⅔", "36⅔" and "36 2/3" are one size (also ⅓, ½).
- Kinds with `number`: a word anywhere after the number joins the key when it is one of pro, max, plus, ultra, mini, lite, fe, se, anc, wifi. "Buds3 Pro", "Buds3 Silver Pro", "AirPods4 with ANC" and "Charge5 Blue Wi-Fi" are each another thing than the base model. Words before the number do not count: in "LaserJet Pro M404dn" the word names a series. "80 Plus" is a standard and no "plus". Not the whole `apart` list of phones: "digital", "oled" and "neo" name the kind or the panel of pianos, TVs and cameras, and would split one product of two shops. Missed joins that are allowed: "Buds3Pro" against "Buds3 Pro", and a title with "Pro" after the number of a printer series.
- `ShopFacts.Version` is the hash of the three data files plus `KeyRule` (now 2). Raise `KeyRule` with every code change of `FactKey` or `NameKey`: then the job `Facts` writes the keys of stored goods again. The hash alone misses such changes.
- A "+" between spaces ("GPS + Cellular") is no "plus" of the model; "S24+" is.
- The 70 pairs of 5.3 are a test (10 pairs added in two reviews: traps of headphones and speakers with the variant word not right after the number, and a piano and a TV that must stay one): 0 wrong joins. `f.tv-screen` is the code of the TV screen (the plan said `f.screen`, which laptops have too).
- "Perhaps the same" is answered with `PUT /shops/products/{id}/same/{other}` `{same: true|false}`.

### 24.4 The table `finds`
- More columns than the plan: `gone`, `offer_pct` (in place of `offer`), `prices` (current prices of the product), `model_key` (the colours of one model are one line), `sizes_sure`. Ads without a price (285 on the real-data copy) are not in it, and an ad that loses its price leaves it at the next writing.
- Indexes added for speed: (`gap_gel` desc, `id`) where `gap_gel > 0`, (`offer_until`) where `offer_pct is not null`, and `shop_items (first_seen_at)`.
- `/finds` counts goods without a current price in `OldCount`; a fact that a shop does not say is "?" in `NotSaid`.
- A kind that is not here yet is understood with 0 hits ("samsung tv" is TVs, not a phone case with "TVC" in its title). "iphone 256" is memory: a bare number of at least 64 after a word with a memory fact.
- Above 50,000 hits `/finds` and `/shops/prices` count no filters and count lines in place of products. Above 3,000 goods `/shops/prices` is answered from SQL and counts offers per product, not per price: on the real-data copy 4 of 349 answers differ from 0.8 by this (6,628 against 6,624 offers; 99 against 92 valid until New Year's Eve; 53 against 52 in a block of Home). The other 345 are equal. Average time 107 ms before, 52 ms now.
- Lists of target rows read at most 2,000 rows of `finds` (preview 10,000).
- "Build the search again" is `POST /finds/build`: 202, the job `ShopVerdicts` does it.

### 24.5 Coverage
- "In it" = has goods of the kind now. A shop that sells the group without such goods stands in "Later" (`next`, `off`, `rules`, `stopped`, `notBuilt`). "Outside": `forbidden`, `refused`, `consent`, `personal`, `rulesNotRead`, `programs`, `others`, `noList`, with the link for the words and one with the Georgian name of the kind.
- Without a kind, coverage uses the kinds the words mean, else the two kinds with most hits.
- The test for the words "every", "all shops", "complete" and "the cheapest in Georgia" and "This link does not work" belong to the texts of part D. The search links were mostly never opened.

### 24.6 Speed with 500,000 goods
`ShopSpeedTests.Finding_among_all_goods`, started by hand: `SHOP_SPEED=500000 dotnet test tests/GeDeals.Valuation.Tests --filter "FullyQualifiedName~Finding_among_all_goods"`. It copies the goods of the test data until there are so many, prints the times and fails when one is over 500 ms. The numbers are in PLAN_MARKET.md, 6.2. **It fails today**: everything, a large group, two letters, coverage, `/shops/prices` over 40,000 goods, `/shops/home` and `/shops` take 500 to 1,000 ms on this PC, which had other programs running. Each reads most of the rows. **Part B is not done against acceptance 9 of the plan:** do not upgrade until this test passes, or the owner accepts these numbers. Ways that were not tried: counts per kind kept in a small table that `FindWriter` updates, or a narrow covering index (one on `kind_code, seen_on` with the counted columns took counts of a kind from 980 to 116 ms in a trial).

### 24.7 Weak points that are known
- "jaket" found cardigans in `/finds`. Fixed after the review, see 26.6.
- "მანქანის საბურავი" (car tyre) is not understood as a kind.
- The first question after a start builds the words in memory: about 5 s with 500,000 goods.

## 25. All shops, part C: the niche finder

Plan: [PLAN_MARKET.md](PLAN_MARKET.md), section 8 and part C of section 11. Built: the calculation, the table `niches`, the choices, the marks, the messages and the endpoints. **No screen yet** (part D). Like parts A and B, it is not to be upgraded alone.

### 25.1 Where it is

| File | What |
|---|---|
| `Valuation/Shops/NicheSigns.cs` | The signs of 8.2, each from plain numbers. No database |
| `Valuation/Shops/NicheKey.cs` | The key of a niche, and which keys a thing belongs to |
| `Valuation/Shops/NicheFinder.cs` | Kind after kind from `finds`, `shop_items` and `shop_stock`; writes `niches` in one transaction at the end; messages |
| `Valuation/Shops/NicheService.cs` | `NicheView`: risk, groups, narrow before wide, links. `NicheService`: the endpoints |
| `Core/Dtos/NicheDtos.cs`, `Model/Shops.cs` (`NicheChoices`, `NicheRisk`) | The contract, also in `web/src/api/types.ts` |
| `Api/Endpoints/ResellEndpoints.cs`, `Api/Worker/JobRunner.cs` (`JobKind.Niches`) | Endpoints, and the job |

### 25.2 How a niche is found

- **Groups**: each kind that may be resold, new and used apart. Alone, with the brand, with one or two of its main facts, and with both. Main facts are the first two facts of the kind in `shop-facts.json` that are words, models or numbers with few values (`only`), never the colour. So "Phones, Apple, 15, 128 GB, used" is one group. The plan said one fact; two are needed for U (model and memory). At least 8 current goods and 2 sellers.
- **Only niches with a strong sign are stored** (G, N or U met, or N waiting for its days). F, O and W never make a niche alone, so a group without a strong sign is no row.
- **What the risk needs is decided when the page asks**, not when it is calculated. So are the money, the days (for W), large things, kinds and new or used. The table holds what does not depend on them.
- **G** uses `ShopRow.Resell()` and the costs of the customer. With "Careful" a good counts only when both compared items have the barcode or the code of the maker of their product themselves (`MetCareful`). A product can get a code from one shop while another shop joined it by title or facts; that join is not sure. The number of a product of pricechek.ge is no such code: it only says that this site put the prices together.
- **O** counts products in at least 3 shops whose items have the code of the product themselves, at shops that are evidence, also sold-out ones, which are not in `finds`. Sold out now, or sold out on a day of the last 14 days after a look with "in stock" or "few left". Sold out since the first look is no change.
- **Which prices count**: a row of `finds` counts only when its price is the price of an item that the app read, at a shop with `evidence` and without `private_use`. Its sellers are only such shops. So used goods of a shop that is no evidence give no U and no "most to pay", and a typed or saved price counts for nothing. One query for all kinds finds the rows that differ (`ApartAsync`): with 50,000 goods the niches took 2.2 s with it and 2.0 s without it. A first version that asked `shop_items` for each kind took 8.1 s.
- **Keys**: a group whose key does not read back (`NicheKey.Parse`) is not stored. A stored key that no longer reads back after a new data file is left out of the pages and the messages until the next calculation, and `/resell/ideas?niche=` with it gives no idea.
- **N** reads `shop_stock`: the looks of the last 14 days and the one before them. One thing at one shop is one good.
- **U** only when the group names everything that makes the same thing (`same` of the kind, without what `notNeeded` says for the brand): phones by model and memory, tablets, smart watches. Laptops have `same: part`, so they have no U yet.
- **W** comes from the clear seasons of Geostat for the kind: the first of the next 11 months that is at least 8% higher. `Days` says when that month begins, and the page compares it with the days of the customer.
- **"You can begin"** are the ideas of 0.8 (`ResellIdeas.FindAsync`) for the goods of the group, the cheapest first, at most 50. "To begin with" is the cheapest three within the money, or the cheapest one. Used goods are never an idea, so U + F and N + F without an idea are always "Worth watching".
- **Most to pay**: used: the cheapest of at least 3 of the same model. New: the cheapest price of the thing that most shops sell. Floor of `lowest × (1 − fee) − costs` to 0.01.
- **Against**, at most 4: BuyerCanToo (with G, or when the first idea is another shop), SameEverywhere, SmallDifference, BestBefore, Large, NewerComes, OftenCopied, Warranty, Permit, FewGoods, OneSeller.
- **Narrow before wide**, on each of the three lists: a narrower one replaces a wider one with a G difference 25% larger, or a sign more. Otherwise only the wider one stays.
- **More**: how many more each risk would show, and the next amount of the money steps of 0.8 with which more could begin, and how many.

### 25.3 The kinds

- `"resell": false` (for everything below too): jewellery (its price follows the metal), adult, hunting, medicines. Tobacco has no kind. Weapons are never read (monadire drops them). Shops of hunting goods are not marked as a whole: their clothes may be a niche.
- `"large": true`: furniture, large appliances, garden machines and furniture, pools, doors and windows, baths, building materials, floors, children's furniture, ride-on cars, treadmills, bicycles, e-scooters, boats, tyres, rims, wheels, cars, motorcycles, quads, pianos, drums. Both change `ShopFacts.Version`, so the job `Facts` runs once at the first start, which it does anyway.

### 25.4 Table, job, messages

- `niches` got two more columns in `AllShops` (nobody uses it yet): `ideas jsonb` (the ideas of 25.2) and `lowest_product_id`. `facts` holds the facts as most goods write them, and `brand`.
- The job `Niches` runs after a start, then again after 4 hours when something was read since, or on a new day. It reads, then deletes and writes the table in one transaction. `first_shown_on` is kept. Marks are never touched.
- **Follow** forgets what was told, and the next calculation remembers what is true then. Later a message says which signs are met or no longer met, and when one of its goods costs less than all since following. At most one a day for a niche and 3 a day for all, with the saved choices. A message is an alert of kind `ShopPrice` with code `niche`: the first line is the name, the last "We see prices and stock, not sales."
- 0.8 ideas whose reason is another shop now have `BuyerCanToo` first, in place of `SaleIsOn`.
- A plan made from a niche keeps it in `flips.evidence.niche`. `POST /flips` refuses a niche that is not in the table.

### 25.5 Endpoints

| Request | Answer |
|---|---|
| `GET /resell/niches?money&days&large&kinds&risk&condition` | `NichesDto`. What is not given comes from the saved choices. `kinds` with commas, `condition` new, used or both |
| `GET /resell/niches/{key}` | `NicheDto` with all its ideas, or 404. The key has `|` and `=`, so it is sent encoded |
| `PUT /resell/niches/choices` | Saves `NicheChoices`. `PUT /shops/settings` never changes them |
| `POST /resell/niches/{key}/follow`, `/unfollow`, `/hide`, `/show` | 204, or 404 for a key that is neither a niche nor marked |
| `GET /resell/ideas?niche=` | The ideas of 0.8 of one niche. 400 when the niche is not in the table |

### 25.6 Different from the plan, and not built

| Plan | Built, and why |
|---|---|
| Signs A and R | **Not built.** A has no source before D2 (legkostore and autospot are off). R needs 30 days of looks. The plan allows to cut both first. `NicheSignCode` has their names, so they can be added without a change of the contract |
| `SellAt[]`, "Where people sell such things" | Not built. The census does not mark which sites are boards. `Links` has the sellers that we do not read for the kind, with the words of the niche, the largest first, at most 6 |
| "How the signs changed since it was first shown" | Only `firstShownOn`. Signs of earlier days are not kept |
| "Money tied up for longer than the customer gave" as a doubt | Not built: we see no sales, so we do not know how long it takes |
| `NicheDto.DaysTo` | `From` of each sign: the day from which it can be judged |
| `EarlyFrom`, "Too early to say" | Groups without enough signs and with a sign that waits. Narrowed like the others |
| Changing the costs | The ideas of a niche are worked out with the costs of the calculation, at most 4 hours old while something is read |

### 25.7 Checked

- `NicheSignsTests`: each example of 8.2 with its numbers (G 4 of 9 and 120 ₾, F 2 of 11, O 4 of 22, N 9, 7, 7, 12, 10 and 13 of 41 pieces, the cups that do not pass, U 75%, W 18% in August and nothing in December), the risks, a key, narrow before wide.
- `NicheFinderTests` with the database: 1,146.32 ₾ and 50.05 ₾ of the example, `BuyerCanToo` first, 50 ₾ gives an empty answer that names 200 ₾; U + F of used iPhones is "Worth watching" with any risk and says 1,337.50 ₾; N is too early on day 13 with the right day, and met on day 14; a hidden niche stays hidden after the next calculation; a followed one tells once a day that its sign is lost; nothing of jewellery, medicines, copies or shops that are no evidence; used goods at a shop that is no evidence or for private use make no niche; a code that only one shop names is not "Careful"; sold out since the first look is no O, sold out after "in stock" is; a key that no longer reads back breaks no page and no message.
- `NicheEndpointTests`: wrong choices, saved choices, 404, follow, hide, show, a plan with its niche, ideas by niche.
- With 500,000 goods: see 25.8.
- **Not checked**: real data. On the real database most groups are too small or have no strong sign yet: G needs goods that join, N and O need 14 days. The plan expects "Careful" to be empty for 2 to 6 weeks.

### 25.8 Speed

`ShopSpeedTests.Finding_among_all_goods` (by hand, `SHOP_SPEED=500000`) also works out all niches at the end. On 2026-12-05 it took 34.5 s with 500,205 goods. A search of `/finds` during it took 986 ms. Since round 1 of the review the test fails when that search takes more than 500 ms, or when no niche is written. The first version needed 64.9 s, because it asked `shop_items` and `shop_stock` once for each of 345 kinds. Now both are asked once for all kinds. About 10 s go to loading the rows of goods at two or more shops (for G), 9 s to the first questions, and 7 s to `finds`, kind after kind.
In that run the made-up goods gave no niche, so writing niches was not measured. Now every fourth copy costs a quarter less at gorgia, so that G is met and niches are written. On this machine other pages of the same test take more than the 500 ms that the test wants (for example `/shops` 1.1 s); that was so before part C.

## 26. All shops, part D: the screens

Part D of section 11 of [PLAN_MARKET.md](PLAN_MARKET.md), built on 2026-12-05. Only the web app and four small changes of the server.

### 26.1 Where it is

| Screen | Address | Code |
|---|---|---|
| Finding, with conditions, facts and "Who is in this list" | `/shops/kind/:code` and `/shops/find?q=` | `pages/FindPage.tsx`, `components/Coverage.tsx`, `lib/finds.ts`; the list of offers is `pages/OffersPage.tsx` |
| Shop sites: rows by group, filters, many at once, first question, "Read their rules" | `/settings/sites` (part "Shops") | `components/ShopSites.tsx` |
| Add a shop | `/settings/sites/add` (`?look=` while it is looked at) | `pages/AddShopPage.tsx` |
| Not sorted | `/settings/sites/unsorted` | `pages/UnsortedPage.tsx` |
| Niches, and one niche | `/resell/niches`, `/resell/niches/:key` (first tab of "Buy to resell") | `pages/NichesPage.tsx`, `components/Niches.tsx` |
| One thing: condition, facts, "Perhaps the same", "from", converted, pieces, sizes not sure, a wrong kind | `/shops/products/:id` | `pages/ShopProductPage.tsx`, `ConditionNote` in `components/shops.tsx` |

### 26.2 Changes of the server

- `SourceDto.ShopGroup`: the group of shop-sites.json, so that the page can sort 300 sites. Null for sites that are not in the file.
- `SourceDto.OffBecause` (`Source.OffBecause`): `shopify` (decision D1) or `adults`, from `off` of shop-sites.json. The row says why it is off, and "Switch on" for many at once leaves such a site out while it is off; only its own switch turns it on. The server does not refuse it in `PUT /sources`, because Undo after "Switch off" must be able to switch it on again.
- `GET /resell/niches?hidden=true`: only the hidden niches, so that "Hidden (n)" can bring one back. `INicheService.GetAsync(choices, hidden, ct)`.
- `ShopPriceDto` has `PriceFrom`, `Asked`, `AskedIn`, `StockCount`, `Condition`; `ShopPeriodDto` has `PriceFrom` and `Condition`. Before, only the list lines had them.
- The chart of a product leaves out periods of another kind than the newest one of that place (a "from" price, another condition), and says so (`lib/history.ts`, `unlike`).

### 26.3 Different from the plan, and not built

| Plan | Built, and why |
|---|---|
| Kind and search lead to the find page | The page of a kind is now the find page (`/finds`). Old addresses of a kind with `offers`, `valid`, `priceFor`, `mine` or `part` go to `/shops/offers?kind=`, where the list of offers still answers them. Enter in the search of Shops opens `/shops/find?q=`; Home keeps its own answer for shops and second-hand together, and its "all prices" link opens the find page |
| Filters of the list of offers | The find page has no "cut lists" notes, no "planned reading" note and no full or short rows; these stay on the list of offers. The order that the customer chose for food, clothes or the rest is remembered here too |
| A kind that the words gave as a filter that can be removed | The kind is chosen in "Kind" instead; brand and others that the words gave are removable. When the words gave several kinds, removing another filter leaves the kind empty (the address holds one kind): the answer gets wider, never narrower |
| "The large sellers refuse programs" before the list | Said only when sites outside refuse, forbid, ask for consent or allow personal use only, and they are named (at most three). On the first days, when sellers are only not read yet, nothing is said about refusing |
| "This link does not work" | A button beside "Search there". It hides the search links of that site in this browser (`localStorage`, the last 8 sites, as other remembered choices) and shows "Open the site" |
| Coverage heading | "Who is in this list": the words "complete", "every" and "all shops" are not used. A test checks all texts of finding, coverage, conditions and niches, and the texts of other parts that these pages show. The find page without kind and words is called "Prices" |
| 300 sources in a table | Rows grouped by the groups of shop-sites.json, then "Lists of offers" (ekalata, pricechek) and "Added by you". Without a filter each group shows its first 5 rows and "Show n more"; a filter shows all. The card of a site opens under its row |
| Many at once with Undo | `PUT /sources` returns the states before; Undo sends them back in at most four calls. Sites that wait for their rules are not switched on, and the message says how many |
| First question | Shown while at least 10 shop sites were never read and no group was chosen. "Skip" is remembered in this browser only |
| "Read their rules" | The largest first, 5 and "Show more". The three answers go to `POST /sources/{code}/rules` |
| Niches: Home block | **Not built** (the plan allows to cut it). The niches page is the first tab of "Buy to resell" |
| For and against of a niche | The web app counts a sign as `NicheView.Met` does: with Careful only `metCareful`, otherwise `met`, and a season only when it comes within the days of the customer. "See its goods" always puts the condition of the niche in the address, also `condition=new` |
| "Where people sell such things" | Not built, as in 25.6: the links of a niche are the sellers that we do not read |
| Product page: "Perhaps the same" | Shown with the lines of `perhapsSame`; "It is the same" and "Not the same" call `PUT /shops/products/{id}/same/{other}` |
| By eye at 768 px, keyboard only, text at 200% | Not done. Looked at 390 and 1280 px, light and dark, with the scenarios full, early and empty |

### 26.4 Mock

`dev/mockShops.ts` has 15 more made-up goods with facts, conditions (opened, not said, copy, used), "from" prices, a price in USD, pieces in stock and sizes that are not sure; `/finds`, `/finds/coverage` with made-up sites for every reason, `/shops/unsorted`, the kind and "same" answers, and 290 made-up shop sites (`*.example`) in all 14 groups, some waiting for their rules. `dev/mockNiches.ts` has four niches (one to begin, one to watch, one too early, one hidden by "Large things"), the choices, follow and hide, many sites at once, the answers about rules and "Add a shop" (an address with "refuse" or "byhand" shows those answers). Nothing is asked of any site.

### 26.5 Checked

- `web/tests/market.test.tsx`: the rules of the address (`toggleCondition`, `findQuery`, `toRange`, `withNotSaid`, `withoutUnderstood`); filters from the address and a tick; a filter that leaves nothing taken away; "do not say it" and "Show them"; "from" and converted prices; outside links with `noreferrer`, the words and the Georgian word; each reason and each sign and doubt has its sentence; the words that promise too much; the groups equal shop-sites.json; 300 sites filtered by group, state and name; many at once with Undo; the first question; rules answered; adding a shop only after the rules; a refused shop; not sorted; niches in their groups, more money, a choice saved, hide with Undo and "Hidden", one niche, the empty answer; the product page with condition, "from", pieces, sizes not sure, "Perhaps the same" and a wrong kind.
- Older tests of the page of a kind that test the list of offers (sizes of the customer, "Size not known", cut lists, for whom) now open `/shops/offers?offers=0&kind=`.
- Some tests of the web app take 2 to 4 s alone and can run out of their 5 s when all run at once on this machine; in the last full run all passed.

### 26.6 Fixes after the review of 2026-12-05

| Found | Decision |
|---|---|
| Enter on a word with a typing mistake took 0.3 to 2.3 s | `ShopSuggest.AnswerAsync` worked out the spelling correction once for each of 345 kinds. Now once. `ShopSpeedTests` also asks `/shops/search` for "qwertyuiop" and "jaket" |
| `/shops/find?q=jaket` showed cardigans (ჟაკეტი), `?q=mlik` showed nothing | `/finds` and its coverage take the corrected words when the list under the search field does: when all new words are words of kinds (`ShopSuggest.Meant`). Words for whom are never corrected. Enter itself still opens no page for a typing mistake: it asks "Did you mean", as before |
| "kids boots" filtered by the size KIDS | A short word is a size only when it can be one: a number, or S, M, L with X before them. "mens" and "womens" are words for whom, and the "for" of "boots for children" is left out |
| A hair dryer stored by 0.7 stayed a washing machine | Goods stored without the category of the site keep their old kind only when no not-word of it is in the title (`ShopKinds.IsNot`). Else the sorter works the kind out again, from the title and the list |
| "Perhaps at another shop" only with the same `fact_key` | When the facts have a model, only brand, kind and facts count (`ResellIdeas.Model`): the words that are left say nothing about the phone. Without a model the whole key counts, as before |
| The plan warned of the shop where you buy, at the same price | Only a shop that asks less than you need is named |
| Home, "Ideas to resell": "No idea today" when "What I want to see" hid all | It says "None at the shops and sizes you chose" with "Show everything", as the block of a kind |
| `/flips`: "0 sold" after a part sale | When a purchase is partly sold, the summary counts pieces: "2 of 3 pieces sold" |
| Enter on "fan" opens the find page with "Nothing found here" (fans, 0 prices) | Not changed: it is honest, and "Coolers and fans for computers" stays in the list under the field |

## 27. Version 0.9

Plan: [PLAN_0.9.md](PLAN_0.9.md). Only what was built differently from the plan, or what it left open, is written here.

### 27.1 BUDGET: Spend my budget

| Part | Where |
|---|---|
| The mix, pure | `Valuation/Shops/BudgetMix.cs` (`BudgetCandidate`, `BudgetLimits`, `BudgetMix.Make`, `One`, `Line`, `Next`) |
| On the ideas of 0.8 | `Valuation/Shops/BudgetService.cs` (`IBudgetService`), on `ResellIdeas.FindAsync` exactly as `/resell/ideas` |
| One rule "sure key" | `ShopRow.Sure`, moved from `NicheFinder` |
| API | `GET /resell/budget`, `POST /resell/budget/plans`, `DELETE /resell/budget/plans/{mix}` in `ResellEndpoints`; DTOs in `Core/Dtos/BudgetDtos.cs` |
| Choices | `NicheChoices.MostPieces`, `MostKindPct`, `MostShopPct`, `SellAt` (jsonb, no migration). `ResellEvidence.Mix`, `Exit` (jsonb). `ResellDoubt.FarApart`, `SameShopNow` (the reason is own history: the same shop sells it for this price now) and `UsedBelow` (a known second-hand price or a shop-used one below the selling price), all in `BudgetMix.Doubts` |
| Web | `/resell/budget`, first tab (`pages/BudgetPage.tsx`); the choices of Niches and Budget are one component (`components/Choices.tsx`). Mock: `web/dev/mockBudget.ts` |
| Tests | `BudgetMixTests` (pure, every case of 4.9 that needs no database), `BudgetEndpointTests` (cases 1, 2, 6, 7, 9, 10, 11 with the database), `web/tests/budget.test.tsx` |

Built differently or decided here:

| Plan | Built |
|---|---|
| "Sure" for Careful | The reason is `OtherShop` and both the bought item and an item of the named shop at the named price carry the barcode or maker code (`ShopRow.Sure`). `OwnHistory` passes Careful too, at most 40% apart |
| Why money is not placed | A good that could not take one piece gets the rule that it broke (`Money`, `Kind`, `Shop`). A line that took pieces and could not take one more only counts when money ran out, and then as `MorePieces` ("cannot take one more piece"), never as an idea that was left: case 4b says `MorePieces`, and case 1 does not name the second monitor |
| Order | The most left over for each lari first, but lines more than 40% apart after all others: the widest gaps are the most likely to be a stale price or another thing. A doubt for a past year in a title was not added: a year in a title is often a model year |
| Rows read | `BudgetService.FindAsync` reads only goods whose cheapest price (`finds.price`) fits the money, before the 3,000 rows of `ResellIdeas.MostRows`; with no line, the goods above the money are read too, for the next amount |
| Limits count what is tied up | Price and costs of each piece, as the sums of 4.9 ("940 ₾ into LEGO") |
| `GET /resell/budget` | Values in the address override the saved choices for this answer only; the page saves each change with `PUT /resell/niches/choices` and asks without them. `sellAt=none` means "Not said". A saved `SellAt` whose cost was removed since then counts as "Not said" |
| `BudgetDto` | Also `Choices`, `Boards` (sites with a cost of their own), `Without`, `NegotiationPct` (of the general costs, for the sentence of Careful) and `AnyIdea` (false: "Nothing to buy today") |
| `BudgetLineDto` | `SellLessPct`, `CostsGel` and `SellingFeePct` in place of a `SecondHand` member: the idea of the line carries `SecondHand` (27.2). `BudgetService` fills `BudgetCandidate.SecondHand`; `Exit = secondHand` when it decides. The pure tests cover case 3 with a made-up second-hand price |
| Save | 409 when the lines (item, pieces, price) differ from the mix of now, also when a product was left out on the page (`Without` is sent along). Every saved plan tracks its product (`ShopEndpoints.TrackAsync`). Undo (`DeletePlansAsync`) also removes the following that the save started: a target of the product made at or after the plans, when no other purchase has the product. One that was there before stays. A line that is already a plan of a mix of today, with the same pieces and price, is not saved again (`BudgetPlansDto.Already`); when nothing is new the answer is 200 with the earlier mix, and the page shows "Saved as plans" until the mix changes |
| `ShopSpeedTests` with the budget | Added: it times `resell/budget` (Normal) and reports, it is no gate. It has no used ads, so the second-hand price is not timed |
| "Tell me when a new one fits these choices" | Built with `CHANCES` (27.4): the card `Chances` at the end of `BudgetPage.tsx` |

### 27.2 SELLPRICE: second-hand price

| Part | Where |
|---|---|
| Same model, pool and shop-used line | `Valuation/Shops/UsedGoods.cs`: `UsedOffer`, `Of` (shop-used, condition `Used`), `Ads` (private ads, condition `Ad`), `Comparable`. Loaded once per request as in 0.8 |
| The rule, pure | `Valuation/Shops/SecondHandPrices.cs`: `Rule` (12 ads, middle half at most 40% of the median, `MarketMath.Percentile`), `For`, `Ask` (price to ask and careful price of a purchase) |
| API | `GET /resell/secondhand/{productId}` (404 unknown); `SecondHand` in `ResellIdeaDto` (phones, tablets, watches only, else null); `SecondHand`, `AskGel`, `AskLeftOverGel`, `CarefulLeftOverGel` in `FlipDto`; a `Used` choice in `POST /resell/calculate`. `IResellService.SecondHandAsync`, `SecondHandsAsync`. DTOs `SecondHandDto`, `SecondHandState`, `ShopUsedLineDto` in `Core/Dtos/ResellDtos.cs` |
| Budget | `BudgetCandidate.SecondHand` is the careful price of a `Known` idea; `BudgetMix` already took the lower one for Careful |
| Web | `SecondHandLines`, `ShopUsedLine` in `components/Resell.tsx` (Ideas: the sentence when `Known`); `PriceToAsk` in `pages/FlipsPage.tsx`; the calculator choice in `components/FlipDialog.tsx`. Mock: `secondHand` in `web/dev/mockResell.ts` (known, too few, spread, none) |
| Tests | `SecondHandPriceTests` (pure, cases 1 to 4, 6, 7, 8 of 5.5), `UsedGoodsTests` (database, cases 5 and 7, ideas, calculator), `ResellEndpointTests.A_tv_has_no_second_hand_price_and_an_unknown_product_is_not_found`, `web/tests/resell.test.tsx` ("second-hand price") |

Built differently or decided here:

| Plan | Built |
|---|---|
| Same model | Colour words are all words of the values of `colour` in `shop-facts.json` plus alpine, sierra, titanium, natural, except stainless and inox: these are model words (a stainless watch is a dearer tier than an aluminium one, so neither takes the ads of the other). The brand of the new one is also left out of the used title (an ad without a brand that writes "Apple"). The memory rule holds for shop-used ones too, so "Apple iPhone 15" new no longer gets a used one with a memory, and a used one without memory no longer counts for a new one with memory |
| Not in 5.1: **ads asked far above the new price** | When even the lower quarter of the ads asks more than twice the cheapest current new price (`SecondHandPrices.AnotherThing`), the answer is `NotComparable`. A new one merely cheaper than the ads is the gap he looks for and keeps its price (review fix: the first build compared with the new price itself, so a known price could only ever be below the shop price). Reason (measured, see below): phone cases are of the kind phones in shops, and "Celly COVER IPHONE 18 PRO MAX/17 PRO MAX" has every word of the ads of an iPhone 17 Pro Max: it got a "second-hand price" of 2,802.50 ₾ for a 45 ₾ case. Without a current new price (a purchase whose product is gone) there is no such check |
| Which ads count | Each current item of an `Ad` product (seen in the last 7 days), so two ads that joined into one product still count twice; shop-used ones one per shop as in 0.8. Not sold out, not typed or saved, shop with `evidence` and without `private_use` (this also holds for the 0.8 line "Used ones with a warranty cost …") |
| `SecondHandDto` | `Low`, `Middle`, `High`, `Price` are null unless `Known`. `Count` is the number of ads also for `TooFew` and `Spread` |
| `FlipDto` | Also `CarefulLeftOverGel`, so that the page shows both numbers without working out money itself. Ask and careful are for the pieces that are left, with the costs and fee stored on the purchase |
| The title of a product | The cheapest current shop title (typed only without another). Ideas use the title of the item to buy |
| Calculator | The `Used` choice is offered whenever the price is known, also below the buying price, so that a loss shows before buying |
| "I sell on" | No new field on the calculator: costs with a `SellSourceCode` count where a plan was saved with "I sell on" (budget), and are listed under "Not counted" otherwise, as in 0.8 (case 8 is a pure test on `ResaleMath.Saved`) |
| `BudgetLineDto.SecondHand` | Not added: the idea of the line carries it |
| Breezy through `BreezyConnector` (case 5) | The connector's `Used` is tested in `ShopConnectorTests`; `UsedGoodsTests` reads a Breezy draft with `Used` |

**Count on real data (Part 1, step 2).** 2026-12-06, GET `/api/finds?kind=…&condition=…` of port 5080 (running 0.8; one line per product, so ads joined into one product count once), with the rule ported to a script (not the C# code itself): 1,345 phone ads, 125 tablet ads, 52 watch ads; 1,613 new phones, 123 tablets, 154 watches. 364 new products have at least one ad of the same model, 325 of them fewer than 12. 39 would be `Known` without the new-price check; 21 of these were cases, covers and stickers, and 6 were Breezy used phones that 0.8 stores as new. With the first check (lower quarter above the new price itself, since changed to twice the new price, not counted again): **12 products, 7 models, all iPhones**: iPhone 13 (43 ads, careful 522.50 ₾), iPhone 13 Pro (15, 741 ₾), iPhone 15 (14, 902.50 ₾), iPhone 16 (29, 1,235 ₾), iPhone 17 (17, 1,662.50 ₾), iPhone 15 Pro Max 256GB (14, 1,294.38 ₾), iPhone 17 Pro Max 256GB (12 to 13, 2,755 ₾). No tablet and no watch. The first five name no memory, so they take ads without memory (the rule); the "iPhone 13" of Gadget at 1,100 ₾ is likely refurbished (unverified). Nothing came out `Spread`. Count again after the upgrade, through the finished pages.

### 27.3 HOLD: hold or sell

| Part | Where |
|---|---|
| The facts, pure | `Valuation/Shops/FlipHold.cs`: `FlipHold.Of` (line, below the line, lowest since bought, direction, judge on, days left, days held, tied up), `DirectionOf`, `Ranked` (the order of 6.1), `BreakEven` and `SellBy` (the two messages) |
| Daily cheapest price | `ShopDays` in the same file, on `TrackHistory.Of` of 0.8 (all items of the product, from the first own price), and `TrackHistory.Of` from 14 days ago for the looks |
| Service | `FlipService` (`IFlipService`: `ListAsync`, `OneAsync`, `TellAsync`). All `/flips` endpoints answer through it |
| Messages | `TellAsync` after each judging of shop prices (`JobRunner.JudgeShopsAsync`, `ShopLanes`) and after the niches job, which runs at least once on a new day, so `sellBy` comes also without reading. Kind `ShopPrice`, codes `breakEven` and `sellBy`, `alerts.flip_id` set, Telegram as all alerts |
| API | `FlipDto.Hold: FlipHoldDto?`, `HoldDirection`; `AlertDto.FlipId` |
| Database | Migration `20261205234402_Version09`: `alerts.flip_id` (int, null), index, foreign key to `flips` on delete set null. Only this; `briefs` of `BRIEF` is not in it |
| Web | `HoldFacts` in `pages/FlipsPage.tsx`; "To sell" ordered by `hold.order`, hint "Facts, not advice"; `ShopMessage` links a message of a purchase to `/flips#flip-<id>` with a tag. Mock: `holdOf` and `ranked` in `web/dev/mockResell.ts`, two messages in `web/dev/mockShops.ts` |
| Tests | `FlipHoldTests` (database: cases 0, 1, 1b, 3, 4, 6 of 6.5; pure: 2 and 5), `ShopMigrationTests.Version_0_9_adds_the_purchase_of_a_message_and_nothing_else` (case 6), `ResellEndpointTests` (the hold of a bought plan), `web/tests/resell.test.tsx` ("hold or sell") |

Built differently or decided here:

| Plan | Built |
|---|---|
| `FlipHoldDto(ShopNow, …)` | No `ShopNow` in it: `FlipDto.ShopNow` has it. Added `BoughtDayPrice`, `Line`, `BelowLine`, so the page and the message use the line of 6.2 and do not work it out |
| Daily cheapest price | From `TrackHistory` as planned, so it counts every item of the product that 0.8 follows (also a shop without `evidence`); "Shops now" and the line test use `ResellService.ShopsNowAsync(..., evidence: true)`: the cheapest current price at a shop with `evidence` and without `private_use` (the 0.8 `ShopNow` alone does not filter on them, and the calculator still uses it so). A day without a reading takes the last known price |
| Lowest since bought | Today's daily cheapest is below that of the day of the purchase and not above any day since. On the day of the purchase it is never "lowest" |
| Judge on | First own price + 14 days. With 14 days but fewer than 3 looks nobody knows the day: "too early to say, shops of it were read too seldom". A purchase without a product of shops (a listing, or typed by hand) shows no direction at all |
| `breakEven` again | Only when a day after the last message and before today had a daily cheapest price at or above the line (from `ShopDays`), and never twice on one day |
| `sellBy` | Once for each purchase, also for one without a product of shops. Days held and tied up are of the day of the message |
| Old `BelowBreakEven` | Stays in `FlipDto` (plans use it). The page and the Home block "To sell" (`FlipService.ToSellAsync`: in `Order`, `hold.belowLine`, links to `/flips#flip-<id>`) show the hold facts instead for a purchase with pieces left |
| One migration `Version09` | Holds `alerts.flip_id` only. `BRIEF` added its own migration `Brief` (27.5) |
| Order in the list | The server sends `Order`; `GET /flips` keeps its order (newest first) and the page sorts "To sell" by it |

### 27.4 CHANCES: new chances that fit my choices

| Part | Where |
|---|---|
| The rule, pure | `BudgetMix.Chance` in `Valuation/Shops/BudgetMix.cs`: `One` (risk, reason, stock, smallest difference, smallest ratio) with one piece, at least the chosen left-over, tied up within the money, within the kind limit (unless one kind is chosen) and the shop limit. No exception for the first line |
| Service | `ChanceService` (`IChanceService.TellAsync`) in `Valuation/Shops/ChanceService.cs`, on `BudgetService.FindAsync` (now `internal`), so the candidates, exclusions, costs and fee are those of the budget |
| When | After each judging of shop prices (`JobRunner.JudgeShopsAsync`, `ShopLanes.JudgeAsync`), right after `IFlipService.TellAsync`. It does nothing when off or when the last check was less than an hour ago |
| New | The newest price period of the item to buy (`shop_prices.first_seen_at`) began after `CheckedAt`, or the item of the other shop that the reason names was first seen after it (`BudgetService.Found.Ideas.OtherSeenAt`). Each check writes `CheckedAt`; a check skipped by the hour does not, so nothing new is lost |
| Settings | `ShopSettings.Chances` (`ShopChances`: `On`, `MostADay` 1/3/5, `SmallestLeftGel` 10/30/50/100, `CheckedAt`) in the jsonb, no migration. `PUT /shops/settings` checks the two lists (field `chances`) and keeps `CheckedAt` of the server; switching from off to on sets it to now |
| Messages | Kind `ShopPrice`, code `chance`, `shop_item_id` of the item to buy. One per item in 14 days (on `alerts`), at most `MostADay` a Tbilisi day, the largest left-over first, then the product id |
| Web | `Chances` in `pages/BudgetPage.tsx` under the mix: a switch "Tell me when a new one fits these choices" and the lists "At most" and "Smallest left-over", saved with `useSaveShopSettings`. `ShopMessage` shows the tag "New chance within your budget". Types `ShopChances`, `ShopSettings.chances?`. Mock: settings and one message in `web/dev/mockShops.ts` |
| Tests | `BudgetMixTests.A_chance_is_one_piece_that_the_budget_would_take_alone` (pure), `ChanceAlertTests` (database: cases 1, 2, 3, 4, 5, 5a and 6 of 7.4, costs not set, once an hour, the choices of the settings), `web/tests/budget.test.tsx` (the switch and lists, the message) |

Built differently or decided here:

| Plan | Built |
|---|---|
| Text "New within 2,000 ₾: <title>, 500 ₾ at Megasmart. …" | The name stands on the first line, as in all messages of shops, so the web app links it to the product. Then "New within 2,000 GEL: 500 GEL at Megasmart.", "<Shop> asks 640 GEL now. Left over 98 GEL after your costs and fee if it sells for 640 GEL.", "A buyer can buy at Megasmart too." (only with that doubt) and "We see prices and stock, not sales." With Careful the price names its cut: "if it sells for 380 GEL (5% less)". Other sources: "Another shop asks …", "It cost … at <shop> before.", "pricechek.ge saw it for … before.", "Used ones are asked about …" |
| Costs not set | Per category of the good: "Left over 140 GEL before costs (no costs set)" |
| The brief counts the rest ("4 more chances today") | The brief finds them again with `ChanceService.NewSinceAsync` (the rule of `BudgetMix.Chance`) over its own period, also when the switch is off (27.5) |
| One message per item in 14 days | Counted on the item to buy, whatever its price now |

### 27.5 BRIEF: the money brief

| Part | Where |
|---|---|
| Service | `Valuation/Shops/BriefService.cs` (`IBriefService`: `GetAsync(period)`, `SendAsync`). It reads what the other features say: `ChanceService.NewSinceAsync` (new chances, also when the switch is off), `FlipService.ToSellAsync` (Hold or sell), `NicheService.GetAsync` with the saved choices, alerts of My list, `sources.trouble_since`, `ShopSeasons.LoadAsync`, `IShopReader.RoundsAsync` (pricechek.ge) |
| When | `JobKind.Brief` in `JobRunner`: once a day, the first run from 08:00 Tbilisi time, after the niches of the day, only when there are goods or purchases. `SendAsync` also drops briefs older than 60 days |
| API | `GET /brief?period=day|week` (400 for another period); `ShopSettings.Brief` (`BriefWhen`: `Off`, `Day`, `Week`, default `Day`) in `PUT /shops/settings`; Home block `brief`, hidden at first. DTOs in `Core/Dtos/BriefDtos.cs` |
| Database | Migration `20261206030254_Brief`: table `briefs` (`day`, `period`, `made_at`, `content` jsonb), key (`day`, `period`). Only this |
| Message | Kind `ShopPrice`, code `brief`, the first line of each part (`BriefService.Text`). Not on an empty day, once a day, `Week` on Monday only, never when `Off` |
| Web | `components/Brief.tsx` (the parts, `short` for Home), `pages/BriefPage.tsx` (`/brief`, day or last 7 days), the block in `HomePage.tsx`, the choice in `AlertsPage.tsx` ("Money brief as a message": Off, Every morning, Monday morning), the tag and link in `ShopMessage`. Mock: `web/dev/mockBrief.ts`, a block and a message in `web/dev/mockShops.ts` |
| Tests | `BriefTests` (database: cases 1 to 7 of 8.4, before 08:00, the home block), `ShopMigrationTests.The_brief_adds_its_table_and_nothing_else`, `web/tests/brief.test.tsx` |

Built differently or decided here:

| Plan | Built |
|---|---|
| `BriefDto(Day, Since, Chances[], MoreChances, Holdings[], Niches[], List[], JudgedToday[], Stopped, StoppedNames[], Season)` | Also `Period`, `MadeAt`, `Money` (for "New chances within …") and `Empty`. Parts are structured (`BriefChanceDto`, `BriefHoldingDto` with `FlipHoldDto`, `BriefNicheDto`, `BriefListDto`, `BriefJudgedDto`, `BriefSeasonDto`); the web app writes the sentences with the words of the other pages, the server writes the message |
| Period | Day: since the `made_at` of the last day brief (at most 7 days back), else since yesterday. Week: always the last 7 days. "Since" is the day of the last brief, also in the empty sentence |
| A brief before 08:00 | `GET /brief` before 08:00 builds one and shows it without storing it, because the prices of the night and the niches of the morning still come. From 08:00 it builds and stores the brief of the day, and the job then sends that one. Two requests at once: the second reads the first |
| New chances | New after the last brief less the 2 hours of `ChanceService.Behind`; items named by the last brief are not named again. Costs per category as on the Budget page |
| Niches | Compared with the memory in the last brief of the same period: for every niche of the choices (not hidden), its group (Begin, Watch, Early or none) and the signs met with the saved risk. Only niches that are or were in one of the three groups. No memory (first brief): no niche lines |
| Can be judged from today | `OwnUsual` (first own price + 14 days), `PricechekAll` (`IdeasDoneOn` of pricechek.ge, remembered from the last brief, because it is null once reached) and `NicheSign` for every sign `From` (sign N included) that falls in the period, remembered from the last brief because the next calculation of niches clears it. A day is in the period when it is after "Since" and not after today |
| Sites that stopped | Sources with a `trouble` whose `trouble_since` is on or after "Since" |
| Season | Of the clear seasons, the largest whose lowest month is this or the next; else the largest at its highest now |
| Empty | No chance, purchase, niche, list message, judged day or stopped site. The season does not count |
| Link in the message | The app has no public address, so the Telegram text names no link; in the app the message links to `/brief` |
| Not counted again on real data | The brief was not built against the running app; with today's data (0 purchases, empty My list, niches "Too early to say") it will mostly show chances, sites that stopped and "Can be judged from today" on 18 and 19 December |

## 28. Version 0.10

Plan: [PLAN_0.10.md](PLAN_0.10.md). Built in the working folder, not running.

### 28.1 RIGHT: prices far from their kind, measured

Counted on 2026-12-06 at about 20:30 (+04) with read-only `psql` against `ge_deals` (the running 0.9): the rule of `ShopPriceService.PiecesAsync` and `ShopVerdicts.FarFromKind` written in SQL, not the C# code. Judged are the current items that the verdicts judge: 179,438, of them 178,903 with a piece price and 4,311 with a price per unit of a kind that is compared by unit. 287 kinds have 30 or more things with a piece price; 41 of them are "other", "presents" or a kind with kinds below it (`ShopKinds.IsRest`). Each sample of 50 was drawn at random from the flagged lines and judged by eye: "real" is a real good in its right kind at a believable price, which the band should not flag. The plan allows at most 10 real ones in 50 (5.5).

| Band | Flagged | Share of judged | Real in the sample |
|---|---|---|---|
| Pieces, 30 times, all kinds (as built first) | 4,767 | 2.7% | Review: 29 of 40, 25 of them in rest kinds |
| Pieces, 30 times, without rest kinds | 1,835 | 1.0% | 16 of 50 (with 2 lines of the unit band) |
| Pieces, 50 times, without rest kinds | 994 | 0.6% | 14 of 50 (with 5 lines of the unit band) |
| **Pieces, 100 times, without rest kinds (built)** | **357** | **0.2%** | **8 of 50** |
| Per unit, 10 times | 64 | 1.5% of the unit prices | About 30 of all 64 |
| **Per unit (built)** | **dropped** | | |

- **Rest kinds** have no middle to be far from: "other" (1,666 flags at 30 times, middle 36 ₾), tech (320, 129 ₾), toys (167, 24 ₾), appliances (94, 571 ₾), tools-building (91), furniture (74), home-garden (59), sport (49). The middle of a BEKO washer-dryer and of insulating tape says nothing about either. `PiecesAsync` leaves them out.
- **30 and 50 times** still flagged real goods of kinds whose goods differ a lot: pens at 0.15 ₾ in school (middle 6 ₾), a pipe elbow at 0.24 ₾, a dowel at 0.15 ₾, a 40 cm Christmas tree at 3.99 ₾ (middle 220 ₾), a Shimano reel at 380 ₾ in fishing (middle 11 ₾), Lobmeyr glasses at 2,574 ₾, a paper cup at 0.28 ₾.
- **At 100 times** the real ones were a Nescafe sachet at 0.49 ₾ in coffee, an M6 nut at 0.10 ₾, a BNC connector at 0.20 ₾, a 15 cm tree at 0.90 ₾, a Fox sleep system at 1,300 ₾ in fishing, an 11 kW car charger in chargers-cables, the Armani Casa floor lamp at 14,454 ₾ and the Pramac generator at 833,257 ₾ that the plan names. The rest were accessories in device kinds (notebooks for school, bags, power adapters and coolers among the 100 flags of laptops), batteries in ups (37), wrong prices (a camera at 883,234 ₾, a pump at 99,999 ₾, a "system unit" at 1 ₾) and goods in a wrong kind. Flags by kind at 100 times: laptops 100 (middle 3,319 ₾), ups 37, building-materials 18, hand-tools 13, screws 13, salon 11, security-cameras 9, chargers-cables 9, phones 8.
- **The unit band was dropped.** Its middles are themselves pulled by the mix of a kind: shampoo 97 ₾/l, flour 19.25 ₾/kg (vanilla, yeast and cinnamon sold as flour). So its cheap side, which is the side that decides "cheapest", was nearly all real goods: 15 ordinary shampoos at 5 to 10 ₾/l, 5 ordinary flours at 1 to 2 ₾/kg, a 5 l Georgian wine at 3 ₾/l, avocado and sesame oils. Its dear side named goods in a wrong kind, which sort last by unit price anyway. Its 20 times would have been at the limit (3 real of 15). `ShopFact.Unit` stays in the contract but is no longer set; the band can be measured again after `KINDS` has moved goods out of wrong kinds.
- Both together now flag 0.2% of the judged items, below the ceiling of 3%.

### 28.2 RIGHT: fixes after the review of 2026-12-06

| Finding | Change | Test |
|---|---|---|
| The piece band flagged real goods, mostly in rest kinds | Rest kinds out of `PiecesAsync`; 100 times; no unit band (28.1) | `ShopRightTests.A_kind_of_the_rest_has_no_middle_to_be_far_from`, `ShopVerdictTests.A_piece_price_100_times_…`, `…A_unit_price_far_from_the_middle_of_its_kind_is_no_question` |
| Finds rows got other contents but the version stayed "1", so nothing was judged again | `FindWriter.Version` "2": the job `ShopVerdicts` judges every product once and writes the finds again on the first day of 0.10 | `ShopRightTests.The_finds_of_0_9_are_written_again` |
| Stale ads still counted as on sale outside `/status` | Left out of the counts of products (`ValuationService.CountProductsAsync`, the "N listings" of search and Discovery), of market groups (`AdvisorService`), of the groups of the product page and the live check (`ProductService`), and of the category tree (`CategoryCoverage`). `StaleSince` is now also set in the lists of the product page, live check, Discovery (`RankedOffers.LoadAsync`) and search | `ProductServiceTests.An_ad_of_a_stopped_site_not_seen_for_3_days_is_shown_with_its_day_and_not_counted` |
| A removed ad of a stopped site showed "stopped us" | `ListingStale.Since` only for active ads | `EndpointTests.An_ad_of_a_stopped_site_is_stale_after_3_days_…` |
| An answer on the real item turned its twin back into a normal row | `AnswerAsync` leaves twins (`ShopQueries.NoTwin`) alone | `ShopEndpointTests.An_answer_leaves_a_twin_as_it_is` |
| An old price that is not believed could still answer "Check it first" | `IsSurelySame` uses `ShopQueries.BelievableOld` | `ShopVerdictTests.The_same_code_and_the_same_old_price_are_the_same_thing` |
| "Its price then" named the newest price | "Sold out when we first saw it on {day}. Last price {price}." | `web/tests/shops.test.tsx` |
| "never a good deal" depends on the setting "check directly after" (1 to 365 days) | The notice says only "It may be gone. It is not counted as seen now." | `web/tests/screens.test.tsx` |

Not changed: `MarketPrice.ActiveCount` (`Markets.Row`), the stored daily row of a group, still counts stale ads. No screen shows it (`MarketPointDto.activeCount` is read by no component); the visible "N listings" of a group comes from the counts above. The comparables (`Markets.Closest`) and a deal of a rule carry no `StaleSince`.

### 28.3 KINDS: the product before its accessories

Plan: [PLAN_0.10.md, section 6](PLAN_0.10.md#6-kinds-the-product-before-its-accessories); what was built differently: [6.6](PLAN_0.10.md#66-what-was-built-differently-2026-12-06-in-the-working-folder-not-running).

| Part | Where | Tests |
|---|---|---|
| Rules A and B (no rule C, see below), the exception for a device that comes with its accessory, a hub, dock or band that a named device has (a band also with a mark), a device list that gives no device to something for it (but keeps one that a word of its kind names at the price of the device), `ShopKindAnswer` with the kind of the site that the title overruled | `ShopKinds.Judge` (and `Of`), `Excludes` (`Features`, `Band`), `Named`, `ComesWith`, `PartsOf` | `ShopKindsTests` (`A_part_is_no_device`, `A_list_of_phones_gives_no_phone_to_something_for_it`, `A_list_of_laptops_keeps_a_laptop_that_names_its_ram`, `A_device_that_comes_with_its_accessory_stays_a_device`, `A_device_keeps_its_hub_dock_or_band`, `A_used_watch_of_breezy_keeps_its_band`, `A_category_of_accessories_gives_no_device`, `The_title_says_what_it_is_within_the_category`, `One_word_of_another_group_does_not_overrule_the_category`, `A_move_names_the_kind_of_the_site`, `Parts_and_devices_fit_together`) |
| Keys `part`, `deviceFrom`, `parts`; kind `laptop-accessories`; new words | `shop-kinds.json` (its hash is `ShopFacts.Version`, so the Facts job sorts all stored goods again) | as above |
| The price and the overruled kind at a reading and when sorting again | `ShopIngestor.Read` (`PieceGel`), `ShopSorter.SortAsync`/`KindOf` | `ShopEndpointTests.Title_and_site_disagree_lists_what_moved_and_an_answer_ends_it` |
| Far too cheap last, for a price of one piece or one whose unit the site does not say (`PriceFor.NotSaid`, perhaps for a metre) | `FindWriter` (`IsCheapForKind`, `Version` "3"), `ShopPriceService` passes the piece middles, `FindService.OrderOf("best")`; in memory `ShopViewService.Order` (`Line.Cheap`, read by `CheapAsync` from finds) | `FindTests.Far_too_cheap_for_its_kind_comes_last`, `ShopViewTests.Far_too_cheap_for_its_kind_comes_last_on_home_and_in_the_kind` |
| Parts after devices without a kind; kinds counted over the words | `FindService.GetAsync` | `FindTests.Macbook_finds_the_laptops_and_names_the_rest_in_the_kinds` |
| `GET /shops/unsorted?tab=disagree&page` → `UnsortedDisagreeDto` | `FindEndpoints.DisagreeAsync` | `ShopEndpointTests` as above |
| Migration `Version010Kinds`: `finds.cheap_for_kind`, `shop_items.overruled_kind`, two indexes | `AppDbContext` | `ShopMigrationTests.The_kinds_of_0_10_add_two_columns_and_nothing_else` |
| Tab "Title and site disagree" on `/settings/sites/unsorted?tab=disagree`: Right, The site was right, another kind from the list, Undo, pages of 50 | `web/src/pages/UnsortedPage.tsx`, `useDisagree`, `en.ts` (`disagree.*`, `unsorted.tab*`), mock `dev/mockShops.ts` (4 lines in "full", none otherwise) | `web/tests/market.test.tsx` "title and site disagree …" |

**Measured on real data (2026-12-07, after the review of 2026-12-06).** All 221,271 stored shop goods, exported read-only with `scripts/measure-kinds/export.sql` and sorted again with `scripts/measure-kinds` (`dotnet run -c Release -- items.jsonl [changes.tsv]`) exactly as `ShopSorter.KindOf` does, against the kind they have in 0.9. Sells come from `shop-sites.json`, not from a row the owner added.

- Before the fixes: 3,801 goods change kind; 1,770 of them move into another top group by rule C, with vestashop.ge 229 of 2,699 (8.5%), mireli.ge 88 of 518 (17.0%), carp.ge 58 of 652 (8.9%), myjumanji.ge 37 of 507 (7.3%), kubiki.ge 65 of 1,107 (5.9%). Largest wrong pairs: school → paint 210, baths-sinks → tables 71, cheese → guitar-accessories 32, fishing → rice 26 and blenders-mixers 27, ups → car-batteries 18, vitamins → tablets 12, hair-care → air-conditioners 12, dog-food → cheese 14. Rule C was dropped.
- After the fixes of the first review: 1,520 goods change kind. After the second review (2026-12-07): **1,505** goods change kind, 499 of them into another top group; 3,742 keep the kind of their site as the overruled kind ("Title and site disagree" counts their products).
- The second review found two moves that 0.9 did not make and that are wrong, and both are fixed: 8 Apple watches of technoshop.ge ("Apple Watch Series 8 (MNP13RB/A) 45mm Midnight Aluminium/Midnight Band", 599 to 1,299 ₾) went from Smart watches to Electronics, because "band" counted as an accessory word when only a mark ("apple watch") names the kind; and 5 laptops of beon.ge ("ნოუთბუქი Lenovo IdeaPad Slim 5 … 16GB RAM, 512GB SSD", 2,699 to 4,289 ₾) went from Laptops to Electronics, because the rule "a device list gives no device to something for it" also took a `not` word of the kind ("ram"). Now a band counts as the watch's own when a mark names it at the price of the device (smart-watches `deviceFrom` is 200 ₾, above the 149 ₾ of "Apple Watch Sport Band 45mm"; on the stored goods no other good moves because of it), a hub or dock still needs a word of the kind ("Insta360 X4 Fast Charge Hub" for 169 ₾ stays a hub), and a `not` word that is no accessory word does not take a device from its list when a word of the kind names it at the price of the device. Narrowed that way, the list rule changes 7 goods compared with before: the 5 laptops, and 2 Ezviz Wi-Fi cameras of alldigital.ge that stay in Cameras, as in 0.9. Without a `not` word in the rule at all, it would have kept 223 good moves from happening (watch straps, Blackview tablets and toy robots in pc.ge's and gadget.ge's phones), so that was not done. To check against 0.9 itself and not only against the stored kinds, the 0.9 program (a copy of its `GeDeals.Core.dll`) sorted the same export again: it gives the stored kind for all but 1 of 221,271 goods.
- Sites with at least 100 goods where more than 2% move: kamerebi.ge 62 of 326 (19.0%), pc.ge 270 of 2,233 (12.1%), gadget.ge 204 of 1,848 (11.0%), alldigital.ge 160 of 2,348 (6.8%), pcshop.ge 91 of 1,643 (5.5%), chita.ge 418 of 8,000 (5.2%), gstore.ge 11 of 302 (3.6%), intellcom.ge 17 of 812 (2.1%). beon.ge is 2 of 276 now (0.7%).
- **Looked at by eye, as 6.5 asks (2026-12-07):** 50 moves of each of these sites (all of them where there are fewer) and 50 of the top group tech, a seeded random sample of the changes file. "Wrong": the new kind does not fit the thing (counted also when the old one did not fit either). "Coarse": it fits, but a finer kind exists. kamerebi.ge 7 wrong of 50 (CCTV junction boxes, connectors and 12 V power adapters in Photo accessories), 11 coarse (Hikvision kits and cameras in Electronics, not Security cameras); pc.ge 0 wrong, 6 coarse (Blackview tablets, a kids' watch, Redmi Buds in Electronics); gadget.ge 1 wrong (Insta360 X4 Mic Adapter in Chargers and cables), 1 coarse; alldigital.ge 1 wrong (a Genius graphics tablet in Phone accessories), 5 coarse (CCTV cameras in Electronics); pcshop.ge 2 wrong (Kingston laptop RAM in Laptop accessories, a Baseus car wiper in Phone accessories); chita.ge 0 wrong; gstore.ge 2 wrong of 11 (Apple Watch Ultra 3 for 2,299 ₾ in Electronics, by rule B: its category is "აქსესუარები"); intellcom.ge 0 wrong of 17, 6 coarse (wireless microphones and intercoms in Electronics); the tech group 5 wrong of 50 (the mic adapter, 2 PlayStation games of yarmarka.ge, a junction box, and a 2013 MacBook Air for 280 ₾ that yarmarka.ge files under "Аксессуары для ноутбуков", rule B). No site and no group has more than 10 wrong, so no rule was narrowed further. Before the fix, beon.ge had 5 wrong of its 7.
- Per top group of the kind now: tech 1,092 of 41,935 (2.6%), other 282 of 21,542 (1.3%), appliances 84 of 18,421 (0.5%), fashion 20, tools-building 14, kids 3, home-garden 3, food 3, sport 2, car 1, music 1.
- Largest pairs: other → school 217, cameras → tech 202, phones → tech 201, tech → laptop-accessories 89, laptops → school 87, hair-dryers → school 79, phones → phone-holders 77, phones → audio 77 (earphone cases).
- Goals of 6.5: phones with case, cover, hub, adapter or ქეისი 118 → 0 (goal at most 10); laptops under 30 ₾ 103 → 8 (goal at most 10; 5 notebook power supplies of alldigital.ge, 2 stands of yarmarka.ge, 1 mouse pad); expensive monitors that leave Monitors 47 → 22, all into Electronics: 18 Dahua monitors of innotech.ge and absecurity.ge whose site category says accessories (rule B: innotech.ge "Accessories", absecurity.ge "cctv-accessories"), and 4 floor mounts and stands of pc.ge.
- Of the 23 Apple watches and AirPods over 300 ₾ with case, band or strap, 18 are in Smart watches (14) or Headphones (4). Not met for 5: 2 gstore.ge Ultra 3 stand in its "აქსესუარები" (rule B), 2 AirPods "with … Charging Case" go to Chargers and cables, 1 to Audio. The owner can choose their kind on the product page. Breezy's used watches ("… Black Sport Band, S/M", category smartwatch) are not in the export (82 goods of breezy.ge, no watch among them); `ShopKindsTests.A_used_watch_of_breezy_keeps_its_band` covers their kind of title.
- Far too cheap last (rule D) also takes a price whose unit the site does not say (`NotSaid`: a size in mm or m, perhaps for a metre). Counted read-only with SQL on `ge_deals` (2026-12-07, kinds of 0.9, the piece middle as in `ShopPriceService.PiecesAsync`): in Bicycles all 45 lines under 10 ₾ now go last (42 for one piece, 3 not said, such as "Brakes inner cable end cap 1,6mm" for 0.50 ₾); before, the 3 stood first. Over all kinds (each product once, with its cheapest line, rest kinds left out) 191 products go last for a not-said price, beside 6,167 for a price of one piece; 147 of the 191 are cables sold by the metre in Chargers and cables (113) and Smart home (34), whose price is not that of one thing. In Bicycle parts (middle 55 ₾) 17 lines between 5.50 and 10 ₾ stay where they are, so a search that shows bicycle parts can still have lines under 10 ₾ on its first page (not measured with the finished search).
- Seen and left for later: 19 PlayStation games of yarmarka.ge ("Игра для Playstation 5 - Deathloop", category "Консольные игры") go from Video games to Console accessories.

### 28.4 NOW: update now

Plan: [PLAN_0.10.md, section 7](PLAN_0.10.md#7-now-update-now); what was built differently: [7.7](PLAN_0.10.md#77-what-was-built-differently-2026-12-07-in-the-working-folder-not-running).

| Part | Where | Tests |
|---|---|---|
| The estimate and the plan of an update, which ask no site | `ShopReader.PlanUpdateAsync` (`ShopReader.Updates.cs`) | `ShopUpdateTests` 1, 5, 6, 10 |
| Reading it in the shop lanes, before the round; stored through `ShopIngestor.ApplyAsync` only | `ShopReader.NextUpdateAsync`, `ReadUpdateAsync`, `ReadStepAsync` | `ShopUpdateTests` 2, 3, 7, 8, 11, 12 |
| The round's own sightings | `shop_items.round_seen_at`, set by `ShopReader.StoreAsync` (`round: true`); used by `WasSeenAsync` and the whole check | `ShopUpdateTests` 13, 13b |
| The reserve for updates until 20:00 Tbilisi | `DailyPages.Reserved`, `DailyPages.Free` | `ShopUpdateTests.The_round_leaves_pages_for_updates_until_eight_in_the_evening`, 4 |
| At most 5 open, the same not again within 10 minutes, stop, kept 30 days | `ShopUpdates` (`IShopUpdateService`) | `ShopUpdateTests` 9, 12; `UpdateEndpointTests` |
| `POST /shops/updates/estimate`, `POST /shops/updates` (202, or 409 `UpdateRefusedDto`: same, full, nothing, off), `GET /shops/updates`, `GET /shops/updates/{id}`, `POST /shops/updates/{id}/stop` | `UpdateEndpoints` | `UpdateEndpointTests` |
| Migration `Version010Now` | `AppDbContext` | the whole suite runs on it |
| Update now on the product page (each shop says Reading…, Read again. or why not), above the results of a search, on the card of a shop site (all lists or one kind, chosen from a list); the badge of open updates in the top bar; the age of every price | `web/src/components/UpdateNow.tsx`, `useShopWords().age` | `web/tests/update-now.test.tsx` |
| Made-up updates for `npm run dev:mock` | `web/dev/mockUpdates.ts` | as above |

### 28.5 HEALTH: how complete, fresh and safe the data is

Plan: [PLAN_0.10.md, section 8](PLAN_0.10.md#8-health-how-complete-fresh-and-safe-the-data-is); what was built differently: [8.7](PLAN_0.10.md#87-what-was-built-differently-2026-12-07-in-the-working-folder-not-running).

| Part | Where | Tests |
|---|---|---|
| `App:Port` (default 5080) for Kestrel and the allowed origins; `App:Database` replaces only the database name of the connection string | `AppHost` (`GeDeals.Core/Config`), `LocalOnly`, `Program` | `CopyTests` |
| Start guard: `ge_deals` on another port than 5080 stops before any connection, dump or migration | `AppHost.Refusal`, first line of `DatabaseStart` | `CopyTests.Ge_deals_belongs_to_port_5080`, `A_copy_on_ge_deals_does_not_start_and_touches_nothing` |
| A copy sends no Telegram message, it writes it to the log | `CopyTelegram` (`TelegramSender.cs`), `ValuationRegistration` | `AlertServiceTests.A_copy_on_another_port_sends_nothing_to_Telegram` |
| The line of the whole database; `GET /data/health` | `DataEndpoints` | `DataHealthTests`; web `data-health.test.tsx` |
| Shares of each site (seen in 2 days, stock unknown, not recognised, share of the site's own number when it is trusted); new and gone since yesterday | `SourceEndpoints.ToDtosAsync`, `SourceDays` | `DataHealthTests` 1 to 6 |
| `source_days`, one row a site and day from 06:00 Tbilisi | `SourceDays.WriteAsync`, job `SourceDays` of `JobRunner` | `DataHealthTests.Source_days_…`, `The_worker_writes_the_day_after_six_and_not_before` |
| Counts before and after each daily dump (`<dump>.counts.json`); the checked restore into `<database>_restorecheck`, Sundays from 05:00 and on `POST /data/restore-check` (202, 409 while one runs) | `Backup`, `BackupChecker` | `DataHealthTests` 7 to 11; `StartTests` |
| The second copy to `<drive>\ge-deal-tracker-backups`, the last 14 and the first of each month; `GET /data/drives`; `backupCopyFolder` in `PUT /settings`, only from that list | `Backup.CopyTo`, `BackupChecker.CopyAsync`, `IDisks`, `SystemEndpoints` | `DataHealthTests` 12 to 14 |
| Migration `Version010Health` (`source_days`, `backup_checks`; adds only) | `AppDbContext` | `ShopMigrationTests.The_health_of_0_10_adds_two_tables_and_nothing_else` |
| Settings, Data: the line, Backups (the button, the drive list); Home block "Data today"; Settings, Sites: the view Data health with its filter and one action a row | `web/src/components/DataHealth.tsx`, `DataPage`, `SitesPage`, `HomePage` | `web/tests/data-health.test.tsx` |
| Made-up health for `npm run dev:mock` | `web/dev/mockHealth.ts` | as above |
| A copy beside the app: README, `GEDEALS_API` for the web proxy | `README.md`, `web/vite.config.ts` | — |

### 28.6 SAME: the same product in several shops

Plan: [PLAN_0.10.md, section 9](PLAN_0.10.md#9-same-the-same-product-in-several-shops); what was built differently: [9.6](PLAN_0.10.md#96-what-was-built-differently-2026-12-07-in-the-working-folder-not-running).

| Part | Where | Tests |
|---|---|---|
| Device model keys of new phones, tablets, smart-watches and consoles from the facts `model` and `memory` (`watch-case`); marks, synonyms and words that give no key in `shop-models.json` | `ShopModels.Of` (`GeDeals.Core/Shops`), `shop-models.json` | `ShopModelTests` |
| `shop_products.device_key`, written for every product that is described (reading, sorting, joins); not `model_key`, so finds keep their lines | `ShopIngestor.Describe`; `ShopFacts.Version` includes `shop-models.json`, so the job "Facts" writes all keys once | `ShopSameTests.Three_shops_of_one_phone_…` |
| The pairs: same kind, both new with a current price, other shops, not apart, not said, at most 1.5 times apart; by model key, then split barcode (doubt `otherSize`), then words (75%, same brand and size); the kinds of "What I want to see" and dearer pairs first | `ShopSame.PairsAsync`, `JudgeAsync` | `ShopSameTests` |
| Not the same (never again) and Skip (again after 7 days) | `ShopSame.SayAsync`, table `shop_not_same` | `ShopSameTests.Not_the_same_never_comes_again_…` |
| Same: joins a pair only when it passes the rules now, without the condition of one `fact_key`; the answers of the product that goes stay with the one that stays | `ShopSorter.JoinAsync` (shares `JoinTwoAsync` with `AnswerAsync`) | `ShopSameTests.A_pair_joins_without_a_common_fact_key_…`, `Another_kind_a_used_one_…`, `What_the_owner_said_…` |
| `GET /shops/same?page` (30 a page), `POST /shops/same/join` (200 `SameJoinedDto`, 404, 409 `notAPair`), `POST /shops/same/not`, `POST /shops/same/skip` | `FindEndpoints` | `ShopEndpointTests.Same_product_…` |
| Each shop's own title on the product page, and "the Careful budget does not count them" when a shop is there by its title | `ShopPriceDto.Title`, `ShopProductDto.JoinedByTitles` (`ShopViewService`) | `ShopEndpointTests.Same_product_offers_pairs_…`; web `market.test.tsx` |
| Migration `Version010Same` (adds a column and a table) | `AppDbContext` | `ShopMigrationTests.The_same_product_of_0_10_adds_a_column_and_a_table_and_nothing_else` |
| Sorting, third tab "Same product?" (`?tab=same`): both titles, shops, prices and sizes side by side, Same, Not the same, Skip | `web/src/pages/UnsortedPage.tsx` | web `market.test.tsx` |
| Made-up pairs for `npm run dev:mock` | `web/dev/mockShops.ts` | as above |

## 30. Version 0.12

Plan: [PLAN_0.12.md](PLAN_0.12.md); what was built differently: [section 20](PLAN_0.12.md#20-what-was-built-differently). Filled in part by part. (There is no section 29: 0.11 is recorded in [PLAN_0.11.md, section 19](PLAN_0.11.md#19-what-was-built-differently).)

### 30.1 Product prices (D1)

| Part | Where | Tests |
|---|---|---|
| `GapDays` (int) at the end of `ShopPeriodDto`, from `shop_prices.gap_days` | `GeDeals.Core/Dtos/ShopDtos.cs`, `ShopViewService` | `ShopViewTests`, `ContractTests` |
| A period with looks more than 7 days apart is known only on its first and last day; a gap stays a gap | `web/src/lib/history.ts` (`pointsOf`), `web/src/lib/priceStats.ts` (`isKnownOn`, `knownOf`) | `web/tests/dashboards.test.tsx` |
| Cheapest now, change in lari and %, lowest, highest, the day of each; one day only: "after the next look", no day promised; over 40%: "Check it first" (`isBigChange`); the chart and the board run to today (`pointsOf` and `lowestByDay` take `to`) | `web/src/lib/priceStats.ts` (`priceStats`, `lowestByDay`) | same |
| Price over time: period, condition and shops in the address, 4 tiles, the chart, the table per shop and "Every price we saw" (stacked and open at first on a phone) | `web/src/components/PriceOverTime.tsx`, `PriceChart.tsx` (lazy, with Recharts), `ChartCard.tsx`, `periodTable.ts` (shared with `ShopHistory.tsx`) | same; `screens.test.tsx` |
| Dashboards, Product prices: one product, or My list as a board (12 a page) and the lists to choose from | `web/src/pages/dashboards/PricesView.tsx`, `web/src/lib/recentProducts.ts` | same |

### 30.3 My money (D4)

| Part | Where | Tests |
|---|---|---|
| `GET /api/dashboards/money?days=30\|90\|all` (400 with `days` otherwise): the flips of `IFlipService.ListAsync` (with Hold or sell), `NicheChoices.Money` of the settings, the categories with saved costs | `GeDeals.Api/Endpoints/DashboardEndpoints.cs` (`MoneyAsync`) | `tests/GeDeals.Api.Tests/DashboardMoneyTests.cs`, `ContractTests` |
| The numbers: tied up, plans apart, rest of the budget choice, result of the period, points per sale day, waiting after the fee, holdings in the order of Hold or sell | `GeDeals.Valuation/MoneyBoard.cs`; DTOs `DashboardMoneyDto`, `MoneyPointDto`, `MoneyHoldingDto` in `GeDeals.Core/Dtos/DashboardDtos.cs` | `tests/GeDeals.Valuation.Tests/MoneyBoardTests.cs` |
| Dashboards, My money: period, 4 tiles, the tall bar of 2 parts with its table, the result line (lazy `TimeChart`, `daily`), the holdings with a meter and tags; empty state | `web/src/pages/dashboards/MoneyView.tsx`, `useMoneyBoard` in `web/src/api/hooks.ts`, `web/src/components/charts.tsx` (`daily`) | `web/tests/dashboards.test.tsx` (My money), `screens.test.tsx` (`/dashboards/money`, `?days=30`) |
| The mock works the numbers out as the server does, from its own `/flips`, budget choice and cost profiles | `web/dev/mockDashboards.ts` (`moneyOf`), `web/dev/mock.ts` | `web/tests/dashboards.test.tsx` |

### 30.4 Data health (D5)

| Part | Where | Tests |
|---|---|---|
| `GET /api/dashboards/health?days=14\|30\|90&market=GE\|US&show=all\|needsFix\|toDecide\|needsYou\|errors\|stopped\|slow&page=` (400 with the field otherwise): every day of the period from `source_days` (share seen in 2 days weighted by goods), the state of the sites with the rule of the page Sites (`SourceEndpoints.TroublesAsync`, which now also gives the code and whether a list moved away), `SourceHealthAsync` for errors, `IShopReader.RoundsAsync` for slow rounds, the first shop price (`KindIndex.HistoryStartAsync`); 25 sites a page, the worst first, each with one action. No migration | `GeDeals.Api/Endpoints/HealthDashboard.cs`; DTOs `DashboardHealthDto`, `HealthDayDto`, `HealthNowDto`, `HealthCountsDto`, `HealthSiteDto`, `HealthCellDto`, enum `HealthAction` in `GeDeals.Core/Dtos/DashboardDtos.cs` | `tests/GeDeals.Api.Tests/DashboardHealthTests.cs`, `ContractTests`, `DashboardTodayTests` |
| Dashboards, Data health: market, days and which sites in one filter row; 4 tiles; the share per day (lazy `TimeChart` with a fixed 0 to 100% axis, gaps kept); the heatmap of sites × days with one action per row and its table; the health table of 0.11 under it (its own picker hidden). The USA: 4 count tiles and a table per day, then the table of each source | `web/src/pages/dashboards/HealthView.tsx`, `web/src/components/HealthMap.tsx`, `useHealthBoard` in `web/src/api/hooks.ts`, `heatStep`/`HEAT` in `web/src/lib/health.ts`, `charts.tsx` (`range`, `gapLabel`, a dot for a lone point), `DataHealth.tsx` (`picker`, `siteRowId`) | `web/tests/dashboards.test.tsx` (Data health), `data-health.test.tsx`, `usa-health.test.tsx`, `screens.test.tsx` |
| The mock makes rows per site and day from each site's share today (20 days in full with one day missing, 3 in today and running, 1 in early, none in empty) with the server's rules | `web/dev/mockDashboards.ts` (`healthOf`), `web/dev/mock.ts` | `web/tests/dashboards.test.tsx` |

### 30.5 USA vs Georgia (D6)

| Part | Where | Tests |
|---|---|---|
| `GET /api/dashboards/usa?use=resell\|own&kind=&page=` (400 with `use`, `kind` or `page` otherwise): eBay's switch and key state, then the board of `IImportService.GetBoardAsync`. No migration, nothing written | `GeDeals.Api/Endpoints/DashboardEndpoints.cs` (`UsaAsync`); `UsaQuery` and `GetBoardAsync` in `GeDeals.Core/Contracts/Services.cs`; DTOs `DashboardUsaDto`, `UsaEbayDto`, `UsaKindDto`, `UsaCountsDto`, `UsaRowDto` in `GeDeals.Core/Dtos/DashboardDtos.cs` | `tests/GeDeals.Api.Tests/DashboardUsaTests.cs`, `ContractTests` |
| Every product of `ImportIdeas.FindAsync` with its first paired eBay offer, in eBay's order (search, rank, id), the landed price for the chosen use (`ImportChoice.OwnOf` for own use), the cheapest current new Georgian shop | `GeDeals.Valuation/Abroad/ImportIdeas.cs` (`ImportService.GetBoardAsync`) | same |
| The numbers: difference in lari and percent of the Georgian price; the tiles (cheaper, dearer, the same, no landed total, no Georgian price) | `GeDeals.Valuation/Abroad/UsaBoard.cs` | `tests/GeDeals.Valuation.Tests/UsaBoardTests.cs` |
| Dashboards, USA vs Georgia: kind and use, 3 tiles, a row per product with the dumbbell, the parts bar in 4 groups and the table of every part; "The USA is off" / "No key yet" with Cost of a US price | `web/src/pages/dashboards/UsaView.tsx`, `web/src/lib/landedGroups.ts`, `useUsaBoard` in `web/src/api/hooks.ts`, `web/src/pages/DashboardsPage.tsx` | `web/tests/usa-board.test.tsx`, `screens.test.tsx` (`/dashboards/usa`, `?use=own&kind=phones`), `nav.test.tsx` |
| The mock board, with the same rules | `web/dev/mockAbroad.ts` (`usaBoard`) | `web/tests/usa-board.test.tsx` |
