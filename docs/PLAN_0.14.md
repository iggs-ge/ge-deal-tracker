# Version 0.14: US Shopify shops, read slowly, kept apart

> Plan of 2026-12-11. **Built in the working folder on 2026-12-11 and 12, not running yet, not committed**: what was built differently is in sections 16 to 19; how to upgrade is in [HANDOFF.md, Upgrade to 0.14](HANDOFF.md#upgrade-to-014). The text of sections 1 to 15 is the plan as it was written. It goes on from [PLAN_0.13.md](PLAN_0.13.md) and, for the USA, from [PLAN_0.11.md](PLAN_0.11.md); where they differ, this plan decides for the parts it names. Every screen follows [DESIGN.md](../DESIGN.md). The project rule "No code until the user approves the product doc" holds: the owner's yes to this plan is open (section 14.1).
> Inputs: DESIGN.md, the four guides in `docs/guide/`, HANDOFF, PLAN_0.11, PLAN_0.13, [research/usa-sources.md](research/usa-sources.md) and [research/usa-readable-sources.md](research/usa-readable-sources.md), a read of the code (paths with lines below were read on 2026-12-11), `GET /api/status` on port 5080 and read-only `psql` on `ge_deals` (`default_transaction_read_only=on`). A second research step of 2026-12-11 asked 10 Shopify shops (robots.txt and `/meta.json`, two of them also one `/products.json` page) and the public pages of Common Crawl, HTTP Archive, CrUX, Tranco and shop.app. Nothing was written to `ge_deals`. Numbers called "estimate" were not measured.
> **Port 5080 runs 0.13** (commit a2b9cbc, upgraded on 2026-12-11 at 17:14). The HANDOFF of 0.14 says so.
> The work is done in the working folder only. The running app is not stopped or rebuilt. During the build, requests to US shops are only robots.txt and a small sample: at most 60 shops in all, one `/products.json` page each. The app does the full reading after the upgrade.

## 1. In short

The owner buys to resell, in Georgia and from the USA. Today the app has no US prices: eBay and Best Buy wait for his keys, and the research of 2026-12-11 found only 8 US shops whose terms allow reading. He asked for "much more, 8000 maybe" and decided on 2026-12-11:

> For the USA, read US Shopify shops whose robots.txt allows `/products.json`, slowly, for personal use, even where the standard Shopify terms forbid scraping. That risk is his. Only for the USA; the Georgian rules stay as they are.

0.14 builds three things, in this order:

1. **Read US shops** (`USREAD`): a market on every shop row; US Shopify shops read through the shop reader with their own honest name, one request at a time for all of them, polite limits per shop, per hour and per day, and every refusal skipped and shown. Their prices are kept in dollars in tables of their own, never as Georgian shop prices.
2. **The list of US shops** (`USLIST`): the app checks candidate hosts the owner gives it (at most 3 requests per host, once), keeps the ones that are Shopify, in the USA, in dollars, open by robots.txt and big enough, sorts them into the 12 groups he resells, and refreshes the list each month. The goal is about 8,000 shops.
3. **US shop prices on the screens** (`USSHOW`): US items proposed for Georgian products by LEGO set number, maker code and model, and paired only after the owner says Same; landed cost with the weight from the shop's grams; product pages, search, Same in the USA?, From the USA, the USA vs Georgia dashboard and Data health.

**What it cannot do, and says so.**

- **No list of 8,000 hosts exists yet.** Where the candidates come from is the owner's first decision (14.1). Without it the app can read only the shops it is given.
- **Shopify may say no.** Shopify gives bots without Web Bot Auth its strictest limits, and in November 2026 a Shopify staff member called `/products.json` an API under the API Terms. Every 429 or 430 means that shop is skipped for good. How many of the 8,000 can really be read is unknown until the app runs (14.2).
- **No barcode.** `/products.json` has none. LEGO numbers, maker codes and models only propose a pair; it is made when the owner says Same. Many US items stay unpaired.
- **Asking prices, without US tax or shipping.** A US price is the lowest variant price ("from" when variants differ). US shipping and sales tax per shop are not known: estimates.
- **The 8,000 will be mostly fashion, beauty and home.** Phones, laptops, consoles, tools and cameras stay thin (low hundreds each, estimate), because their big sellers are not on Shopify or are never read.

## 2. What the code and the data carry today

| Fact (read or measured on 2026-12-11) | What it means for 0.14 |
|---|---|
| Database 940 MB: `finds` 367 MB, `shop_items` 323 MB (299,293 rows), `shop_products` 107 MB, `shop_prices` 53 MB (275,555). Disk C: 209 GB free. PostgreSQL 17.12, `shared_buffers` 128MB, `work_mem` 4MB. `pg_trgm` ships in `pgsql/share/extension` but is not installed | US tables of a few GB fit (section 10). The trigram index for search can be made without a new package |
| Yesterday the app sent 803 shop pages and 104 robots.txt requests. `sources` 277 rows, 240 on, 11 with reader `shopify` (all Georgian, off by decision D1). `abroad_offers` 0 rows. USD 2.588 (11 Dec) | The US reading will be about 5 times the Georgian one in requests (section 5.4) |
| A shop row has no market. `shop-sites.json` (embedded, 252 rows) is parsed in a static constructor (`src/GeDeals.Core/Shops/ShopSites.cs:184-192`). The `shopify` system (`shop-sites.json:6`) reads `/products.json?limit=250&page={n}`, sets GEL, the lowest variant price, vendor as brand, `product_type` as category, lane `shopify`. `ShopMoney.Converted` holds EUR and USD (`ShopSites.cs:13`). `ShopSites.Find` is called from 14 places | A US row would today become a Georgian shop with a lari price. The market must be on the row, and the 14 callers checked |
| `SaveShopSitesAsync` makes a `sources` row and a `shops` row for each row (`src/GeDeals.Core/Data/DatabaseSeeder.cs:84-100`) | US shops must never get a `shops` row |
| 8 shop lanes (`src/GeDeals.Api/Worker/ShopLanes.cs:105`), one look lane, one abroad lane. Sites of one lane are never read at once. `SiteLimiter`: one request at a time per source, pause ≥ 5 s (`ShopSites.cs:245`), raised by a robots.txt crawl-delay, blocked over 600 s. robots.txt kept 24 h (`src/GeDeals.Collectors/Http/SiteClient.cs:79`). Pages a day per source 40 to 100 (`ShopSites.cs:157`). No limit over all sources together, no spreading over the day (`src/GeDeals.Core/Config/DailyPages.cs`) | One US lane gives "one at a time" for free. A total per day and per hour is new |
| `RefusalReason` stops a source on 202, 401, 403, 429, challenge headers, a redirect to a login or captcha, or "Just a moment" (`SiteClient.cs:375-395`). Not caught: Shopify's HTTP 430, and its redirect to `/password` | Both must be added |
| Every shop request goes through `SiteValues.GetAsReader`: `PersonalPriceReader/1.0` (`src/GeDeals.Collectors/Sites/SiteConnector.cs:207`), which does not name the app, and `Accept-Language: ka`. The shared HttpClient has a Chrome User-Agent as default (`CollectorsRegistration.cs:19`), used by requests made without `GetAsReader` (RateService, the MyMarket POST). robots.txt is matched for the token `PersonalPriceReader` (`SiteClient.cs:214`) | US requests get their own name and robots.txt token. The Georgian side is not changed (the Chrome default is pre-existing; mentioned, not touched) |
| `ShopReader.NextAsync` returns nothing when Georgia is off (`ShopReader.cs:41-43`). On every pick `LoadAsync` (`:582-620`) loads all shop sources, all lists, today's usage, the watched items and a GroupBy over **all** `collection_runs` ever (2,040 rows since 2 Dec, 334 a day) | With 8,000 more sources this goes from ms to seconds. It must be cut down (5.5) |
| `ShopIngestor` turns a foreign price into lari and keeps the original in `asked`/`asked_in` (`ShopIngestor.cs:397-399`); such an item joins no product (`:307`) and compares with nothing (`Entities/Shops.cs:126`), but it is still a Georgian shop item | US items need their own tables, not `shop_items` |
| `abroad_offers` is a short-copy table per search, deleted by `delete_at`, left out of backups (`Backup.cs:186`). `AbroadCatalog` knows only `ebay-us` and `bestbuy`; `SiteClient` treats any of them as an API | US shop prices are not short copies and need no key: they do not go into `abroad_offers` |
| `market_pairs` keeps an answer per Georgian product and a text `UsKey` (`src/GeDeals.Core/Entities/Abroad.cs:94-104`), for example `gtin:`, `device:` or `<source>:<id>` (`AbroadReader.cs:149`) | Answers for a model already cover any US source. Answers on a LEGO or maker-code proposal of a US shop item use the item's own key `<source>:<id>`, as eBay titles do; no new column |
| `AbroadPairing.HeldAsync` loads every shown offer into memory; the product block takes every offer of the same kind (`AbroadPairEndpoints.cs:61-64`); search uses `ILIKE '%word%'` with no index (`:107-113`); "Same in the USA?" takes every offer of the sources that may be proposed (`:143-146`). eBay pairs took 4 to 80 s for 800 offers (PLAN_0.11, section 19) | These do not work for 3 million items. US shop items get their own SQL queries with a LIMIT and an index (7.3) |
| From the USA uses only offers the owner said are Same (`ImportIdeas.cs:132-149`). USA vs Georgia is fixed to eBay (`DashboardEndpoints.cs:92`). Landed cost takes a weight from the source (`WeightFrom.Source`, `LandedCost.cs:15`) and marks guessed parts | Grams fit straight into the landed cost; the board and ideas are widened to every US source |
| `/products.json` (seen at 2 shops): `id`, `title`, `handle`, `vendor`, `product_type`, `tags`, variants with `price`, `compare_at_price`, `sku`, `available`, `grams`. No barcode, no currency. grams > 0 on 1,110 of 1,111 variants at Fangamer, 134 of 250 at Focus Camera, 0 at Jeffree Star. `/meta.json` (seen at 10): `country`, `currency`, `ships_to_countries`, `published_products_count`, name, and city and province | One `/meta.json` tells Shopify, the USA, dollars and size. City and province may be a sole trader's place: never stored |
| robots.txt of every Shopify shop seen: `# Shopify storefront`, `User-agent: *`, `Allow: /`, no rule against `/products.json`, `/meta.json` or `/collections/`, no Crawl-delay; it links `agents.md`, which asks for Web Bot Auth and to back off on 429 | robots.txt allows the reading. agents.md is a request, not a robots rule; the owner chose not to follow it (decision of 2026-12-11) |
| 23 + 5 migrations, the last `20261210193029_Version013Money`. `ShopMigrationTests` checks that migrations only add | One new migration, only adds (section 8) |

## 3. The owner's decision and where it stops

| Allowed by the decision | Not allowed, ever |
|---|---|
| Reading `/robots.txt`, `/meta.json` and `/products.json?limit=250&page={n}` of US Shopify shops whose robots.txt allows these paths for our token or for `*` | A shop whose robots.txt disallows the path; any 401, 403, 429, 430, challenge, CAPTCHA, password page or login: skipped and marked, never tried again with tricks |
| Ignoring the standard Shopify terms and agents.md for this, for personal use | Rotating User-Agents, proxies, headless browsers, faked headers, other IPs |
| Keeping US shop prices with their history | Seller or customer personal data; `body_html`; city or province from `/meta.json` |
| | Amazon, Walmart, Target, eBay and Best Buy (and their subdomains) read this way |
| | Georgian Shopify shops: they stay off by D1 until the owner decides for Georgia |
| | New markets beyond Georgia and the USA |

Collection pages are not read: `/products.json` lists all published products, so the reader does not need them (13).

## 4. Which features, and which were left out

| Idea | Value / effort | In 0.14? | Why |
|---|---|---|---|
| Market per shop row; US items and prices in dollars apart | high / medium | **Yes, `USREAD`** | Without it, a US price becomes a Georgian one |
| Honest name, one lane, limits per shop, hour and day, refusals | high / small to medium | **Yes, `USREAD`** | Hard rules |
| Check candidate hosts, kinds, monthly refresh | high / medium | **Yes, `USLIST`** | The 8,000 must come from somewhere and stay clean |
| DNS check of a domain list (Shopify addresses) | medium / small | **Yes, `USLIST`**, optional | Marks Shopify hosts without asking the shop |
| Proposals by LEGO number, maker code and model (pairs after your Same), landed with grams, screens | high / medium | **Yes, `USSHOW`** | This is what the owner uses |
| Web Bot Auth | medium / large, unverified | No | Section 5.4.3 |
| Reading variants as separate items | low / medium | No | One "from" price per product is enough to compare; 3 to 10 times the rows |
| Building the host list inside the app from Common Crawl | medium / large | No | About 150 GB per crawl, slow servers (`SlowDown`, 502/504). The owner may give a list made from it |
| Shop app sitemaps (shop.app) as a source of hosts | — | No | Its robots.txt says "Automated scraping ... is not permitted"; its terms answered 429 |
| Paid host lists (Store Leads, BuiltWith, Apify) | — | No, unless the owner gives a file | Terms not read; they carry e-mails and phones. If he gives one, only host names are taken |
| US shipping and sales tax per shop | medium / large | No | Not in `/products.json`; estimates as in 0.11 |
| A chart of US shop prices over time | low now / small | No | History starts on the upgrade day; DESIGN.md "Don't draw a US price as a line over time" stays for 0.14 |

## 5. `USREAD`: the market of a shop row, and reading the USA

### 5.1 Where US shops live

The code report proposed an embedded `us-shops.json` with the hosts. That cannot hold 8,000 hosts that the app itself finds after the upgrade, so this plan splits it:

- **Embedded `src/GeDeals.Core/Shops/us-shops.json`**: no hosts. It holds the system `shopify-us` (the `shopify` system with currency USD, lane `shopify-us`, every 7 days, 20 pages a day, pause 15 s, place `weight` = `variants.0.grams`, see 5.3), the never-read list (5.4.4), the 12 groups and their default number of shops (6.4), and the 8 shops of the earlier research that qualify by their own terms (only the 5 Shopify ones are read by this system).
- **Table `us_shops`** (section 8): every candidate host and its state. A host that passes the check (6.3) gets a `sources` row with `market = 'US'`, reader `shopify-us`, and **never** a `shops` row.
- **`ShopRow.Market`** (`GE` by default, `US`). Georgian rows of `shop-sites.json` do not change. A US row is made at run time from the system `shopify-us` and the `us_shops` row. `ShopSites.Find` looks in the embedded rows first, then in a second dictionary of US rows that is swapped whole when the list changes (no lock on reading). Each of the 14 callers of `ShopSites.Find` and of `ShopSites.All` is checked: Georgian paths take only `Market == GE` rows, and a test proves it (5.6).
- `SaveShopSitesAsync` (`DatabaseSeeder.cs:84-100`) skips any row whose market is not GE.
- Code that already treats every US-market `sources` row as part of the US view, and would pick up all 8,000 shops: `SourceDays.WriteAsync` (`src/GeDeals.Api/Worker/SourceDays.cs:43-60`) writes a `source_days` row for every source, with goods counted from `shop_items` (about 8,000 rows a day of 0 goods); `HealthDashboard` for market US (`src/GeDeals.Api/Endpoints/HealthDashboard.cs:50-62`) loads all US sources, their `source_days`, `SourceEndpoints.TroublesAsync(US)` (`SourceEndpoints.cs:267-276`) and builds one unpaged list. In 0.14 `SourceDays.WriteAsync` skips sources of reader `shopify-us` (their counts live in `us_items` and the us-shops summary), and `HealthDashboard` and `TroublesAsync` for market US take only the abroad API sources (`AbroadCatalog`: eBay, Best Buy); US shops are shown by the paged `/api/us-shops` summary and table (7.6, 9). Test 5.6.23.

### 5.2 Storing US prices

`us_items` and `us_prices` (section 8). One row per product: the lowest variant price in dollars, the old price when `compare_at_price` is above it, `price_from` when variants differ in price, in stock when any variant is available, the grams of the cheapest variant, the shop's `sku` of that variant, vendor as brand, `product_type` as the shop's kind, the condition (below), and the keys used for proposals (`kind_code`, `device_key`, `maker_key`, `lego_set`). A `us_prices` row is written only when the price, the old price or "from" changes (like `shop_prices`). `body_html`, images, tags and options are not kept. No seller or customer field exists.

- **Condition.** `/products.json` has no condition field. The ingestor sets `AbroadCondition` (`src/GeDeals.Core/Entities/Abroad.cs:7`) from the title, `product_type` and the tags (read, then dropped): `refurbished`, `renewed`, `reconditioned`, `certified refurbished` → Refurbished; `used`, `pre-owned`, `preowned`, `pre-loved`, `second hand`, `like new`, `grade a`/`b`/`c` → Used; `open box`, `opened` → Opened; none of these → New. The same words in the shop's name or `/meta.json` description (6.3) mark the whole shop "Sells used goods": its items are New only when the title says `new` or `sealed`, else Used. Only New items are proposed, paired (`AbroadMatch.Never`, `:66-67`) or used in From the USA and the USA board; other items show on the product page with their condition ("Refurbished, says the shop") and are never compared with a new Georgian price. The screens say "Condition from the shop's words".
- An item not seen for 90 days is deleted with its prices (US only), so that disk stays bounded. Georgian rows are never touched by this.
- Prices are never turned into lari when stored. Lari is worked out on screen with the rate of the day, as for eBay.
- Both tables are in the daily and monthly backups (unlike `abroad_offers`).

### 5.3 The reader: a branch, not a new reader

- `ShopReader.NextAsync` gates by the market of each row: a GE row needs Georgia on (as today), a US row needs the USA on **and** "Read US shops" on (7.6). Georgia off no longer stops US shops.
- `ShopReader.StoreAsync` sends US rows to a small `UsShopIngestor`. It judges the kind with `ShopKinds.Judge` using the price in lari (only to judge, not stored), takes the device key from `ShopModels`, the brand from `ShopBrands`, LEGO set numbers as the Georgian side does, and grams through the new row place `weight` (`variants.0.grams`; the ingestor takes the grams of the cheapest variant when the list is there, else variant 0).
- US rows skip every `shop_items` path: `GoneAsync`, `CheckStockAsync`, few cards, disappearances (`GONE`), product joins, and the judging after a run (`RecalculateAsync`). Nothing of a US row reaches `shops`, `shop_items`, `shop_prices`, `finds`, lists, verdicts, ideas of Georgia, Prices by kind or Disappeared.
- Pages: page 1, 2, … until a page has fewer than 250 products, or 20 pages today. The paging state of a US shop is kept on its `us_shops` row (`next_page`, `round_started_on`, `round_done_on`, section 8), never in `shop_lists`: a big shop (Focus Camera, 22,074 products, about 89 pages) goes on the next day from `next_page`, and its round is done only when a page has fewer than 250 products; then `next_page` goes back to 1. Pages can shift between days when the shop adds or removes products, so an item may be read twice (harmless: upsert) or missed in that round (it is read in the next one; it is not marked gone, since US items have no disappearance step, only the 90-day delete). Whether `page` > 1 always works is unverified: if page 2 repeats page 1 or answers empty while `/meta.json` says more than 250 products, the shop is marked "Only the first 250 products can be read" and read that way.

### 5.4 Reading rules

#### 5.4.1 Identification

- US requests use `GetAsUsReader`: `User-Agent: GeDealTracker/0.14 (personal price reader; obeys robots.txt)`, `Accept: application/json` for JSON paths, `Accept-Language: en`. No person, no e-mail, no Windows user name, no browser words. The version number follows the app.
- robots.txt is matched for the token `GeDealTracker` with `Robots.Parse` (the rules for `*` apply when there is no group for it).
- Georgian requests stay as they are (`PersonalPriceReader/1.0`, `ka`).
- A test fails if any request to a US source has another User-Agent, a `Cookie`, a `Referer`, or a browser `sec-*` header.

#### 5.4.2 Rates and limits, in numbers

| Limit | Number | Where |
|---|---|---|
| Requests at once, all US shops together | 1 (one lane `shopify-us`) | `ShopLanes`, `ShopPlan.Next` |
| Gap between any two US requests | at least 15 s (3,600 / 250 = 14.4 s, so the 6,000 of a day are spread over the day and an hour is not used up in 25 minutes); the shop's crawl-delay if longer; over 600 s the shop is blocked (as today) | `SiteLimiter` today keeps one gate per `sourceCode` only (`src/GeDeals.Collectors/Http/SiteLimiter.cs:15-32`). New: every US request (reading, check, refresh) uses the one gate key `lane:shopify-us`, with the gap of the shop being asked |
| Pages a day per shop | 20 (plus 1 robots.txt) | `us-shops.json` system, `DailyPages` |
| Round of one shop | every 7 days | system `everyDays` |
| robots.txt | at most once a day per shop, kept 24 h, read only on a day the shop is asked | `RobotsLast` |
| All US requests in a Tbilisi day, robots.txt and checks included | **6,000** | new `DailyPages.UsADay`, checked in `SiteClient.FreeAsync` |
| All US requests in one clock hour | **250**, so the day is spread (6,000 / 24) | new `DailyPages.UsAnHour`, same place |
| Share of the day for checking candidates (6.3) | what reading leaves: the smallest of 3,000 and 6,000 minus the pages and robots.txt of the shops due today minus the refresh due today (6.6), worked out at 00:00 and again each hour; never below 0. From 20:00 any unused part of the day may go to the check, up to the hour limit | `DailyPages` |

**Who goes first.** All US work is steps of the one lane `shopify-us`: reading the kept shops, `UsRefresh` (6.6) and `UsCheck` (6.3), in that order. Reading the shops due today has first claim on the day; the refresh comes next; the check gets only what is left. With 8,000 kept shops that is about 6,000 − 4,300 − 270 ≈ 1,400 check requests a day (estimate). If reading due ever passes 6,000, the round grows past 7 days and the screens show the real round ("Each shop is read every 9 days"), never 7.

**How a host with no `sources` row is asked.** Today every request goes through `SiteClient.SendAsync`, and `CheckUsableAsync` throws `SourceOffException` when there is no `sources` row (`src/GeDeals.Collectors/Http/SiteClient.cs:285-289`). Candidates have none until they pass. A new `SiteClient` entry for US candidates takes a host instead of a source code and runs the same code as `SendAsync`: the never-read list, robots.txt for `GeDealTracker`, `RefusalReason` with 430 and the password page, the day and hour quotas, the lane back-off and the gate `lane:shopify-us`. It refuses any host that is not in `us_shops`, and it is called only from the lane. No other code path sends to a US host.

What this means: at most 250 requests an hour to all of Shopify from this PC, on average one every 14 s; each shop gets 1 robots.txt and a few pages on its reading day, once a week. Reading 8,000 shops at about 2.5 pages each is about 20,000 pages a round, about 2,900 a day, plus about 1,150 robots.txt: about 4,000 to 4,500 a day (estimate), under the 6,000. The Georgian lanes and limits do not change, and the US counts never use Georgian ones.

Download size: a page of 250 products with `body_html` may be about 0.5 to 1 MB (estimate, not measured), so about 2 to 3 GB a day on the home line. Data health shows the bytes of the day (7.6).

#### 5.4.3 What is skipped, and how it shows

| Answer | Reason shown | What happens |
|---|---|---|
| robots.txt disallows the path for our token or `*` | "robots.txt forbids it" | Not asked; checked again at the monthly refresh |
| 401, 403 | "Refused: HTTP 403" | Shop stopped, never asked again |
| 429, 430 | "Refused: HTTP 429 (too many requests)" | Shop stopped, never asked again; the lane waits Retry-After or 10 minutes, whichever is longer, before the next US request |
| Challenge headers, "Just a moment", CAPTCHA (existing `RefusalReason`) | "Refused: challenge page" | Shop stopped |
| Redirect to `/password`, or a page with a password form where JSON was expected | "Password page: the shop is closed" | Shop stopped |
| Redirect to a login or account page | "Refused: login page" | Shop stopped |
| 3 answers of 429 or 430 from different shops within one hour | "Shopify limits this PC: US reading paused until tomorrow" | The whole US lane stops until the next Tbilisi day |
| The lane paused 3 days in a row | "Shopify limits this PC: US reading stopped. Switch it on again in Settings, Markets." | "Read US shops" is switched off |
| 404 on `/products.json`, or a redirect to another host | "Not a Shopify shop any more" | Shop off; Data health shows it |

Nothing is retried with another name, address or header. 430 and `/password` are added to `RefusalReason` for all sources, because they are refusals in Georgia too; for Georgian sources they now stop the source instead of counting as "HTTP 430" trouble (a small change for Georgia, named here).

US shops have no terms step: `CheckRulesAsync` and `WaitsForRules` are skipped for `market = 'US'` reader `shopify-us`, by the owner's decision of 2026-12-11. The Settings card of a US shop says so ("Read by your decision of 11 Dec 2026; Shopify's terms forbid it").

#### 5.4.4 The never-read list

A host is refused when the row is made and again in `SiteClient` before any request, if any part of its name is `amazon`, `amzn`, `walmart`, `target`, `ebay` or `bestbuy` (by label, so `www.target.com` and `bestbuy.ca` are refused, `targetsports.com` is not). The import (6.2) drops them with "Never read: Amazon, Walmart, Target, eBay, Best Buy".

#### 5.4.5 Why not Web Bot Auth

Not supported in 0.14. Shopify's own crawler signatures are made in a merchant's admin and work only for that merchant's store. A third party signs with its own key and must publish a `Signature-Agent` key directory on a public HTTPS host, which an app on `127.0.0.1` does not have. Shopify staff say registration "only affects traffic limits" and does not allow indexing, and others report signed crawlers still getting 429. The exact requirements were not checked (unverified). If the owner later has a server (0.13 `SERVER`), this can be looked at again.

### 5.5 Making the plan scale

- `LoadAsync` reads `collection_runs` only from the last 14 days (the longest round is 7 days); the index on `(source_code, started_at)` serves it.
- A pick for the US lane loads only US sources and their `us_shops` paging state (5.3); a pick for the 8 GE lanes loads only GE sources and `shop_lists`, as today.
- The US lane keeps the next due shops in memory (refreshed every 10 minutes) instead of loading all 8,000 on every pick.
- `ShopPlan.Next` is timed with 8,000 made-up US sources plus the 277 real ones: under 200 ms a pick, and the GE picks no slower than today (test 5.6).
- Ingest: one page of 250 products is written as one batch (upsert by `(source_code, external_id)`), target under 1 s a page on the copy.

### 5.6 Tests (`UsShopTests`, `SiteAccessTests`, `ShopMigrationTests`; fake handler, saved answers, no live call)

1. A row without market is GE; a US row from `us_shops` has `Market == US`, currency USD, lane `shopify-us`.
2. `SaveShopSitesAsync` with a US row makes a `sources` row with market US and no `shops` row.
3. **No Georgian table changes after reading 1,000 US items**: counts and checksums of `shops`, `shop_items`, `shop_prices`, `shop_products`, `finds`, `shop_lists`, `item_disappearances`, verdicts, before and after; only `us_items`, `us_prices`, `sources`, `source_usage`, `collection_runs`, `us_shops` change.
4. Georgia off, USA on, US shops on: a US row is picked; Georgia on, USA off: no US row is picked.
5. The never-read list: `www.amazon.com`, `shop.target.com`, `bestbuy.ca`, `ebay.co.uk`, `amzn.to` refused at row and at `SiteClient`; `targetsports.com` allowed.
6. Refusals: 430 → stopped "HTTP 430"; 302 to `/password` → "Password page"; 200 HTML with `<form action="/password"` on a JSON path → "Password page"; 302 to `/account/login` → login; each never asked again over 3 simulated days.
7. Lane back-off: 429 from shop A at 10:00 and 430 from B at 10:20 → lane goes on (after the wait); a third from C at 10:50 → no US request until 00:00 Tbilisi; three such days → "Read US shops" off.
8. Retry-After 120 → next US request after 10 min; Retry-After 1800 → after 30 min.
9. Quotas: the 6,001st US request of a day and the 251st of an hour are not sent; GE requests are not counted; robots.txt counts.
10. Gap: two US requests to different shops are at least 15 s apart; crawl-delay 20 → 20 s for that shop; 700 → blocked.
11. User-Agent: every request to a US source carries exactly `GeDealTracker/0.14 (personal price reader; obeys robots.txt)` and `Accept-Language: en`, no cookie or referer; a GE request still carries `PersonalPriceReader/1.0`.
12. robots.txt: `User-agent: GeDealTracker` / `Disallow: /products.json` → not asked; `User-agent: *` / `Allow: /` → asked.
13. Grams: variants `[{price 10, grams 0}, {price 12, grams 500}]` → price 10, from true, grams null (cheapest has 0); `[{price 10, grams 450}]` → grams 450.
14. `compare_at_price` "0.00" or below the price → no old price.
15. A product unchanged on the next round → no new `us_prices` row; price change → one row.
16. 90 days unseen → item and prices deleted; a GE item 90 days unseen → untouched.
17. `ShopPlan.Next` speed with 8,000 made-up sources (under 200 ms, 5 tries, median).
18. Migration `Version014UsShops`: Up and Down; old tables have the same content; `pg_trgm` exists after Up.
19. One sender: with reading, a check and a refresh all waiting, a fake handler records start and end of each US request: never two in flight at once, starts at least 15 s apart, also when the check asks a host with no `sources` row; a candidate host not in `us_shops` is refused by the new entry; the never-read list, robots.txt and a 403 apply to that entry as to `SendAsync`.
20. Budget: 8,000 kept shops (made up, due spread over 7 days) plus 50,000 waiting candidates, a simulated week: every shop due is read within its round; the check never takes a request reading needed; the day stays at or under 6,000 and each hour at or under 250; with reading due set above 6,000 the round shown grows past 7 days.
21. Paging: a shop of 600 products with 20 pages a day allowed but the day's quota used after page 1 → `next_page` 2 is kept, page 2 is read the next day, the round is done after page 3 (fewer than 250), `next_page` back to 1; `shop_lists` unchanged.
22. Condition: "Apple iPhone 13 128GB Refurbished" → Refurbished; "Sony A7 III body, pre-owned" → Used; tag `open-box` → Opened; "Sony A7 III body" → New; a shop marked "Sells used goods" with "Nikon Z6" → Used; only the New ones are proposed.
23. Health: Data health and Sites of market US with 8,000 US shop sources made up give the same eBay and Best Buy rows as with none; `SourceDays.WriteAsync` writes no row for a `shopify-us` source; Georgian health unchanged.

## 6. `USLIST`: the list of US shops

### 6.1 Where the candidates come from

No list of 8,000 US Shopify hosts exists in the repo, and none can be made by the app alone without heavy downloads. The app takes **a file of host names that the owner gives it** (a `.txt` or `.csv`, one host or URL per line, at most 200,000 lines). Only the host is kept; any other column (e-mails, phones, names) is dropped on reading and never stored. Three ways to get the file, for the owner to choose (14.1, decision 1):

| Way | What he does | Gives | Cost | Notes |
|---|---|---|---|---|
| **A. HTTP Archive + CrUX on BigQuery** (best) | Runs one query in his own Google Cloud account (free tier 1 TB a month): home pages whose technologies have Shopify, joined to the US popularity rank of CrUX; exports host, rank, title, description | Tens of thousands of US-popular Shopify hosts, ranked (estimate) | Free tier, cost not measured | Column names are from the docs, the exact query unverified; written in the HANDOFF of 0.14 as a draft he checks. CrUX CC BY 4.0; HTTP Archive licence not stated (forum: free with attribution, unverified) |
| **B. A domain list + DNS check in the app** | Downloads Tranco or the Majestic Million himself and gives it to the app with "Keep only Shopify addresses" | Hosts that resolve to `23.227.38.0/24` or `2620:127:f00f::/48`, ranked by the list | About 1 million DNS lookups at 20 a second, about 14 hours, no request to any shop | Misses Hydrogen and Cloudflare-fronted shops; global ranks, not US; Tranco includes CC BY-NC data (personal use fits) |
| **C. Any other host list** | Gives a file (from Common Crawl, a friend, a paid list) | What the file holds | — | Only hosts are taken |

The app also adds the 5 Shopify shops of the earlier research (5.1).

### 6.2 Offline filter (no request to a shop)

Before any request: drop duplicates and hosts already known; drop the never-read list; drop hosts under a country domain other than the USA (`.ca`, `.co.uk`, `.de`, `.com.au`, … from a fixed list); drop `*.myshopify.com` when the same shop is known by its own domain; optional DNS check (way B). Each dropped host is counted by reason on the import result ("12,040 kept, 3,100 not US by domain, 41 never read, 880 already known").

### 6.3 The check step (job `UsCheck`)

For each candidate, in rank order, at most 3 requests, ever once, as a step of the lane `shopify-us` (never beside it), inside the limits of 5.4.2, with the check share left after reading, through the `SiteClient` entry for hosts without a `sources` row (5.4.2) and with the same name:

1. `/robots.txt`: our token or `*` may read `/meta.json` and `/products.json`. Else "robots.txt forbids it".
2. `/meta.json`: Shopify (the answer has the Shopify fields), `country` US, `currency` USD, `ships_to_countries` has US, `published_products_count` at least 50. Only name, country, currency, product count and "ships to US" are kept; city, province and description are not stored (the description is used once to sort the group and to set "Sells used goods" (5.2), then dropped).
3. `/products.json?limit=250&page=1`: the group (6.4) from `product_type`, `vendor` and titles; the share of variants with grams; prices in a sane range.

Each host ends in one state, shown in Data health: **Ok**, **robots.txt forbids it**, **Refused** (with the code), **Password page**, **Not Shopify**, **Not in dollars**, **Not in the USA**, **Too small** (under 50 products), **Group full**, **Never read**, **Moved** (it sends us to another host, which then waits for the check as a candidate of its own), **Off by you**. A shop whose robots.txt or page fails is asked again only the next day, also in the middle of its round. Any refusal at any step is final (5.4.3). Requests: about 2 for most hosts (robots.txt and `/meta.json`), 3 for those that pass; about 2.2 per host (estimate).

Time: the check gets at most 3,000 a day while few shops are kept, and about 1,400 a day once 8,000 are kept (5.4.2). 20,000 candidates (way A, estimate) take about 15 to 25 days; 60,000 unranked candidates (ways B or C, about 10 to 15% useful, estimated from 8 hosts) take about 2 to 3 months; a 200,000-line file longer still. Reading starts for each shop as soon as it passes, so the number read grows day by day. The screen shows "Checked 4,210 of 20,000 · 980 kept · about 11 days left".

The build tries the check on at most 60 shops in all, one `/products.json` page each (section 12).

### 6.4 Groups and how many shops each

The 12 groups the owner resells. A shop's group is the most common group of its first page (by `ShopKinds.Judge` on title and `product_type`), with the `/meta.json` description words as a tie-break. "Most shops" is chosen from a list (0, 100, 300, 500, 1,000, 2,000). When a group is full, further hosts of that group wait as "Group full" and fill places that free up. Places of a thin group are **not** given to another group: the total may stay under 8,000, and the screen says so.

| Group | Default most shops | Expected US Shopify shops with 100+ products (research estimate, unverified) |
|---|---|---|
| Electronics and accessories | 1,000 | 500 to 1,000 |
| Phones | 300 | 100 to 200 (mostly refurbished or cases) |
| Laptops | 300 | 100 to 200 |
| Cameras | 300 | 100 to 200 |
| Consoles and games | 400 | 200 to 400 (much is merch or retro) |
| Tools | 300 | 150 to 300 |
| Auto parts | 600 | 300 to 600 |
| Toys and LEGO | 600 | 300 to 600 |
| Sneakers and fashion | 1,900 | 2,500+ |
| Cosmetics | 800 | 1,000+ |
| Home | 800 | 1,000+ |
| Sports | 700 | 800+ |
| **Total** | **8,000** | About 6,000 to 8,000 fill (estimate) |

### 6.5 Switching off

- **A group**: a switch per group (Settings, Markets, US shops). Off: its shops are not read; their items stay and grow old with their ages.
- **A shop**: "Stop reading" on its row (Settings, Sites, market USA) → "Off by you"; "Read again" undoes it (a refused shop has no "Read again").
- **Kinds of goods to leave out**: a list of kinds, chosen from the kind list ("T-shirts", "Lapel pins", …); items of those kinds are not stored. Default: none.
- **Read US shops**: one switch for all, off at first. Switching it on opens "Read US shops?": what is read, the limits in numbers, that Shopify's terms forbid it and the risk is his (decision of 11 Dec 2026), that Shopify may limit or block this PC, the download a day (estimate), and that nothing is read from Amazon, Walmart, Target, eBay or Best Buy.

### 6.6 Keeping the list fresh

Monthly job `UsRefresh` (from the 15th, as a step of the lane `shopify-us` after the day's reading, through the same `SiteClient` door and gate): each Ok shop's `/meta.json` again (8,000 a month, about 270 a day); a shop drops out on any refusal, a robots.txt change, a country or currency change, or fewer than 50 products, and the next candidate of its group takes the place. "robots.txt forbids it" and "Too small" hosts are looked at again once after 90 days; refused hosts never. The owner can add a new file at any time (CrUX and HTTP Archive publish monthly).

### 6.7 Tests (`UsListTests`)

1. Import of `hosts.csv` with columns `domain,email,phone`: only hosts stored; no `@` anywhere in `us_shops`.
2. Offline filter: `shop.example.co.uk` dropped "not US by domain"; `www.walmart.com` "Never read"; duplicates once; URL lines become hosts.
3. DNS check: `23.227.38.32` and `2620:127:f00f::1` kept; `2606:4700::1` dropped (fake resolver).
4. Check states from saved answers: Fangamer-like meta (US, USD, 1,305) → Ok; CA/CAD → "Not in the USA"; ES/EUR → "Not in dollars"; 8 products → "Too small"; meta 404 → "Not Shopify"; robots disallow → no further request; 403 at step 2 → "Refused: HTTP 403", no step 3.
5. City and province in `/meta.json` → not stored in any table.
6. Groups: a page of 200 cameras and 50 batteries → Cameras; group full → "Group full", taken when a place frees.
7. The check stays within its share (3,000 a day at most, less what reading and the refresh need) and the hour limit, and stops on the lane back-off.
8. Refresh: currency change to CAD → off, next candidate of the group comes in; a refused host is not asked again.

## 7. `USSHOW`: matching, landed cost and the screens

### 7.1 Matching US items to Georgian products

There is **no barcode** in `/products.json`, so 0.14 pairs by these, strongest first. Each pair says how it was made.

| Way | When | Confidence shown | Used for |
|---|---|---|---|
| Your answer | "Same" in Same product? or Same in the USA? for that key (`market_pairs`, keys `device:`, `<source>:<id>`) | "You said it is the same on 3 Dec" | Everything |
| LEGO set number | The title or sku has a set number and the vendor or title says LEGO, same number as the Georgian product | "Proposed: is it the same? Same LEGO set number 43240" | Only after your "Same" for that item (key `<source>:<id>`), as eBay titles in 0.11 |
| Maker code | The shop's vendor is the brand and the sku or title has the brand's code (`ShopModels` maker key), same as the Georgian product | "Proposed: is it the same? Same maker code SM-S921B" | Only after your "Same" for that item (key `<source>:<id>`) |
| Model by the titles | Same device key (`ShopModels`) | "Proposed: is it the same? Same model by the titles" | Only after your "Same": US versions differ |
| Words | Trigram similarity of titles | Shown only in search, "Like your search", never a pair | Search |

There is **no automatic pair** from a US shop. The 0.11 rule holds unchanged: automatic pairs and the risk level Careful come only from structured code fields (Best Buy `upc`, or `manufacturer` + `modelNumber`; `AbroadMatch.ByCode`, `src/GeDeals.Valuation/Abroad/AbroadMatch.cs:80-84`). A Shopify title and `sku` are free text like an eBay title, so US shop items are a source with `ByCodes = false` and go through `AbroadMatch.Propose` (`:89-100`), which already makes a LEGO number a `PairReason.LegoSet` proposal. An answer "Same" for a LEGO or maker-code proposal is kept for that item's own key, so it never spreads to another item of the same number (for example a light kit). Pairs you said are Same rank as by your answer, never as Careful.

For US shop titles only, a proposal is also never made when the title has one of these words and the Georgian titles do not: `light kit`, `lighting kit`, `led`, `lights`, `display`, `display case`, `stand`, `acrylic`, `frame`, `sticker`, `decal`, `for lego` (added beside `NeverWords`, `:48-52`; eBay is not changed in 0.14). The screens say: "US shops give no barcode: pairs rest on your answers. LEGO numbers, maker codes and models are only proposals."

### 7.2 Landed cost with grams

One helper returns US shop items as the record `AbroadShown.Line` and `LandedCost` already take:

- price in USD, US shipping "not said" → the default of Import costs (an estimate, as in 0.11);
- weight: grams of the cheapest variant when above 0 → `WeightFrom.Source`, shown "0.45 kg, from the shop"; else the weight of its kind → `WeightFrom.Kind`, "estimate"; else "We have no weight for this kind";
- "from" when variants differ: "from 49.99 $ (other versions cost more)".

Every landed price says how many of its parts are estimates, as today.

### 7.3 Product pages and search

All US shop queries run in SQL with an index and a LIMIT; nothing loads all US items into memory.

- **Product page, part "US shops"** (below the eBay and Best Buy parts of "In the USA"): items answered Same, proposals by `lego_set`, `maker_key` and `device_key`, and up to 200 of the same kind within 0.5 to 2 times the Georgian price for proposals; the 5 cheapest landed first. Header: "US shops · from 14 shops". Each line: shop name, title, the dollar price with its age ("Seen in the shop 3 days ago"), how it is paired, about … ₾ landed to resell, for your own use …, the count of estimates, **Open in the shop**. "Asking prices, not sales." Empty: "No US shop item is paired with this product yet."
- **Search**: below the Georgian results, "In US shops": 5 lines by trigram similarity of the title (`pg_trgm`, at least 0.3), with price, age and landed price; "Like your search" on each.
- **Same in the USA?**: US shop proposals by device key and by kind and words, paged in SQL (20 a page, keyed by id), keys first.

### 7.4 From the USA, Spend my budget, Niches

- **From the USA** takes US shop items you said are Same (7.1; as for eBay, `ImportIdeas.cs:132-149`), only those with condition New (5.2), with the same `ImportJudge` as eBay: landed to resell against the cheapest current new Georgian shop. With several US shops for one product, the cheapest landed in stock, seen in the last 8 days, is used, and the line says "The cheapest of 4 US shops (prices 2 to 6 days old)".
- **Spend my budget, Include the USA**: one US shop is one parcel, as one eBay seller is today.
- **Niches, sign I**: counts US shop items paired in the niche.
- Every number says how many shops it rests on.

### 7.5 USA vs Georgia

`DashboardEndpoints.UsaAsync` (`:92`) is widened from eBay to every US source: a choice **US shops / eBay / Best Buy (display only)**, US shops first. The KPI row: paired products, US cheaper landed, shops the numbers rest on, newest and oldest price age. Then its existing chart and table, with "from N shops" per row. Before any chart work in the build, the skill `dataviz` is loaded; the chart kind stays as in 0.12 (no US price line over time).

### 7.6 Settings, Markets and Sites; Data health

- **Settings, Markets, USA**: a new part "US shops": "Read US shops" (6.5), the limits in words ("One request at a time, at least 15 s apart, at most 250 an hour and 6,000 a day, each shop once a week"), **Add hosts** (choose a file, optional "Keep only Shopify addresses"), the groups with their switches and "Most shops", kinds left out, and the never-read line.
- **Settings, Sites**: a market filter (Georgia, USA) and pages of 50; the Georgian table stays as it is. A US shop row: host, group, state, last read with its age, items, pages today, **Stop reading** or **Read again**.
- **Dashboards, Data health, market USA**: one summary line, for example "8,000 US shops: 7,320 read in 7 days, 210 refused, 95 robots.txt forbids it, 40 password page, 335 waiting" (made-up), then the requests of today against 6,000 and of this hour against 250, bytes today, the lane state ("Paused until tomorrow: Shopify limits this PC"), the check progress (6.3), then a filterable, paged table (state, group, host) of 50 rows.
- **Data today** (Home and Settings, Data) gets one line for US shops.
- Every Georgian query over `sources` gets a market filter, so Georgian counts, Data today and Data health of Georgia stay as today.
- The existing Data health of market USA (eBay, Best Buy) keeps its rows and speed: `HealthDashboard`, `TroublesAsync` and `source_days` leave US shops out (5.1); the US shops part above is a separate block fed by `/api/us-shops/summary` and the paged table.

Screens follow DESIGN.md: the age stamp next to every price, "estimate" where guessed, no colour alone for meaning, dark and light, 1280 and 390 px, the keyboard only. The skill `impeccable` is loaded before screen work.

### 7.7 Tests

- `UsShowTests`: a US item with grams 450 → `WeightFrom.Source` 0.45 kg; grams null → `WeightFrom.Kind` with "estimate"; "from" text; "LEGO 75367 Venator" with vendor LEGO → proposal "Same LEGO set number 75367", never an automatic pair and never Careful; after "Same" for that item it is paired, and another shop's item with 75367 is still only a proposal; "LED Light Kit for LEGO 75367" and "Display case for LEGO 75367" → no proposal; maker key with vendor = brand → proposal only; maker key with vendor ≠ brand → no proposal; device key → proposal only; an answer "Not the same" for the item's key hides it; a refurbished or pre-owned item (5.2) → no proposal and no idea.
- `ContractTests`: every new DTO in `web/src/api/types.ts`.
- Web: `screens.test.tsx` `PAGES` gets `/settings#us-shops`, `/settings/sites?market=US`, `/dashboards/data?market=US`, `/dashboards/usa?source=us-shops`; no "undefined/NaN/null", unique titles, no console error; every US price has an age text; `look.test.tsx` covers the new files; wording test: no "profit", "save" or "sold" in the new views.
- Speed (by hand on a copy, section 10).

## 8. Database: one migration `Version014UsShops`, only adds

| Adds | Columns and indexes |
|---|---|
| Extension | `CREATE EXTENSION IF NOT EXISTS pg_trgm` (ships with this PostgreSQL) |
| `sources.market` | Already exists. US shops use `US`; no change |
| `us_shops` | `id`, `host` (unique), `name`, `state`, `reason`, `group_code`, `country`, `currency`, `products_count`, `ships_to_us`, `grams_share`, `rank`, `from_list`, `source_code` (null until Ok), `sells_used`, `off_by_owner`, `added_at`, `checked_on`, `next_check_on`, `next_page` (1 by default), `round_started_on`, `round_done_on`. Indexes `(state, group_code)`, `(next_check_on)`. No city, province, e-mail or phone column |
| `us_items` | `id`, `source_code`, `external_id`, `url`, `title`, `brand`, `site_kind`, `kind_code`, `sku`, `device_key`, `maker_key`, `lego_set`, `condition`, `grams` (null), `price_usd`, `old_usd`, `price_from`, `in_stock`, `first_seen_at`, `seen_at`, `seen_on`, `gone_on`. Unique `(source_code, external_id)`; indexes `device_key`, `maker_key`, `lego_set`, `(kind_code, price_usd)`, `seen_on`, GIN trigram on `title` |
| `us_prices` | `id`, `us_item_id`, `price_usd`, `old_usd`, `price_from`, `first_seen_at`, `first_day`, `last_day`; index `(us_item_id, first_day)` |

New settings only in the existing `AppSettings` jsonb: `UsShops { On, Groups { code: most, on }, LeftOutKinds, PausedUntil, PausedDays }`. Backups keep all three new tables. `ShopMigrationTests` gets the case for this migration.

## 9. Endpoints

| Endpoint | What |
|---|---|
| `GET /api/us-shops/summary` | The summary line, requests of today and of this hour, bytes, lane state, check progress |
| `GET /api/us-shops?state=&group=&q=&page=` | The paged table (50) |
| `POST /api/us-shops/import` | A host file (multipart, at most 10 MB), `shopifyOnly` (DNS); returns kept and dropped by reason |
| `POST /api/us-shops/{id}/off`, `/on` | Stop reading, Read again |
| `PUT /api/settings/us-shops` | On, groups, kinds left out |
| `GET /api/products/{id}/us-shops` | The product part (5 lines, from N shops) |
| `GET /api/search/us-shops?q=` | 5 lines |
| Changed: `GET /api/dashboards/usa?source=` | `us-shops`, `ebay-us`, `bestbuy` |
| Changed: Same in the USA?, From the USA, budget, niches | Include US shop items as in 7.3 and 7.4 |

All changes go through the existing same-origin and localhost checks.

## 10. Speed and disk at 8,000 shops

| Number | Value | Basis |
|---|---|---|
| US items | about 3 million (8,000 × about 400) | estimate from 3 Shopify samples; Focus Camera alone has 22,074 |
| `us_items` with indexes | about 2.5 to 3 GB; trigram index about 0.3 to 0.6 GB of that | estimate, 0.8 to 1 KB a row |
| `us_prices`, first year | about 0.5 to 1 GB | estimate, from Georgian 0.2 KB a period |
| `us_shops` | under 50 MB for 200,000 candidates | estimate |
| Daily dump | from 46 MB to about 150 to 300 MB; 14 dailies plus monthlies a few GB | estimate |
| Disk free | 209 GB | measured |
| Requests | about 4,000 to 4,500 a day, never above 6,000, never above 250 an hour | section 5.4.2 |
| Ingest | about 2,900 pages × 250 products a day; target under 1 s a page | not measured |
| Picks | `ShopPlan.Next` under 200 ms | to measure (5.6, test 17) |
| Screens | product part, search, From the USA, USA dashboard, Data health table each under 500 ms on 3 million rows | to measure |

Measured in the build on a copy (`ge_deals_copy` restored from the newest daily dump, port 5081, reading off) with 3 million made-up `us_items` and 1 million `us_prices`: table and index sizes, the dump size and time, the restore check time, each endpoint 5 times. Numbers go into "What was built differently". PostgreSQL settings are not changed; if the trigram index build or the first round needs more memory, that is reported, not tuned in this version.

## 11. Task test after

From Home at 1280 px with made-up data (mock); a step is one click, one choice or one typed field.

| # | Task | Target | Path |
|---|---|---|---|
| 18 | Turn on reading of US shops | 4 | Settings → Markets → US shops → Read US shops → Read US shops (in the dialog) |
| 19 | Add a file of candidate hosts | 5 | Settings → Markets → US shops → Add hosts → choose file → Add |
| 20 | What do US shops ask for this LEGO set, landed in Tbilisi | 3 | Search → type → open the product (part "US shops") |
| 21 | Which US shops are read, and which refused | 4 | Dashboards → More → Data health → USA |
| 22 | Stop reading cosmetics shops | 4 | Settings → Markets → US shops → Cosmetics switch |
| 23 | Ideas from US shops | 3 | Resell → More → From the USA |

The 17 tasks of 0.12 and 0.13 take the same steps or fewer. Done means the answer is on screen with its ages, at 1280 and 390 px, light and dark, keyboard only. Screenshots under `%USERPROFILE%\ge-deal-tools\ui014\<step>\`, never in OneDrive.

## 12. The work

Three parts, each test first, each ending with its tests and a review of its own changes:

1. **`USREAD`**: migration; `ShopRow.Market`, the US row dictionary and the 14 callers; seeder skip; `GetAsUsReader` and the token; refusals 430 and password; quotas per day and hour with reading first, the one gate `lane:shopify-us`, the `SiteClient` entry for candidate hosts, and back-off; never-read list; `UsShopIngestor` with condition and the skipped paths; paging state on `us_shops`; `SourceDays`, `HealthDashboard` and `TroublesAsync` without US shops; `LoadAsync` and the US lane; tests 5.6.
2. **`USLIST`**: import, offline filter, DNS check, job `UsCheck`, groups, switches, job `UsRefresh`; tests 6.7. Then the **sample on the real web**: at most 60 US shops in all (the 5 known Shopify shops and hosts from a small list), robots.txt, `/meta.json` and one `/products.json` page each, through the new door with the new name, written into a scratch database only; how many 429 or 430 answers came is written down.
3. **`USSHOW`**: the helper, product part, search, Same in the USA?, From the USA, budget, niches, the USA board, Data health, Settings, mock data; the skills `impeccable` and `dataviz` (before the chart) loaded; the web tests.

Then: the whole .NET suite once, the whole web suite, `lint`, `tsc -b`, the build into `.artifacts/<name>-dist`; a look on a copy (section 10) with reading off; the task test; screenshots; stop the copy and the mock. Afterwards: the guides (product: US shops; system design: the new tables and the lane; technical flow: a US page from request to screen), HANDOFF (current state: 5080 runs 0.13; the upgrade to 0.14; the draft BigQuery query of way A as unverified), DESIGN.md (the US part of the product page), a note in `research/usa-readable-sources.md` section 5 (decisions 1, 2, 8 taken), and "What was built differently" here.

### Environment for all

As in PLAN_0.13, section 15: one heavy thing at a time (about 2 GB free memory), never in parallel; a run killed for lack of memory is reported, not retried in a loop. Backend: `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1; dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<name>` (about 25 minutes), delete `.artifacts/<name>` after; PostgreSQL on 5433 must answer. Web in `web/`: `npx vitest run <files>`, then `npm test`, `npm run lint`, `npx tsc -b`, `npx vite build --outDir ../.artifacts/<name>-dist --emptyOutDir` (never `npm run build`: the live app serves `web/dist`), delete it after. The app on 5080 is never stopped, rebuilt or written to; no commit.

## 13. Not built, and why

| Idea | Reason |
|---|---|
| Web Bot Auth | Needs a public key directory; Shopify's merchant keys are per store; it lifts limits, not permission; details unverified (5.4.3) |
| Other User-Agents, proxies, headless browsers, retrying refused shops | Hard rule |
| Collection pages | `/products.json` lists all published products; not needed |
| Non-Shopify US shops, Hydrogen shops without `/products.json` | Another reader each; the 3 non-Shopify shops of the research (Monoprice, RockAuto, Ski Essentials) stay for later |
| Georgian Shopify shops | Georgian rules stay; D1 is still open |
| Amazon, Walmart, Target, eBay, Best Buy by reading | Never read; eBay and Best Buy stay on their APIs and keys |
| Variants as items, images, descriptions, tags | Disk and personal-data risk for little use |
| A host list inside the app from Common Crawl or shop.app | 150 GB a crawl and slow servers; shop.app forbids scraping |
| US sales tax and shipping per shop | Not given; estimates as in 0.11 |
| A US price chart over time | History begins on the upgrade day; kept, drawn in a later version |
| Lari prices stored for US items | The rate moves; lari is worked out on screen |
| Tuning PostgreSQL | Not needed by the estimates; measured first |
| New markets | Only Georgia and the USA |

## 14. Risks and open points

### 14.1 Decisions for the owner

1. **Where the hosts come from**: way A (his Google Cloud account, BigQuery), way B (a Tranco or Majestic file and the DNS check), or C (a file he has). Without one, only the 5 known shops are read.
2. **The limits**: 1 at a time, 15 s gap, 20 pages a shop a day, 250 an hour, 6,000 a day, a round of 7 days. Agree?
3. **The home line**: about 2 to 3 GB a day of download (estimate). Agree, or read every 14 days (about half)?
4. **Groups**: the default "Most shops" of 6.4, and that places of thin groups are not given to fashion.
5. **Pairs only by your answers.** A LEGO number, maker code or model found in a Shopify title or sku is only a proposal, as for eBay in 0.11; nothing from a US shop is paired automatically or ranked Careful. Agree? (Automatic pairs would go against the 0.11 rule, because a title is free text: "LED Light Kit for LEGO 75367" would pair with the set.)
6. **History of US shop prices**: kept, and items unseen for 90 days deleted. Agree?
7. **430 and password for Georgia**: they now stop a Georgian source too (5.4.3). Agree?
8. **Approve this plan.**

### 14.2 Risks

- **Shopify-wide 429s.** Shopify staff say `/products.json` falls under the API Terms; a deal aggregator saw Shopify-wide 429s for unregistered bots from about 21 Oct 2026. Every such answer loses that shop for good. The lane stops after 3 in an hour and the whole US reading after 3 such days, so the damage is bounded, but most of the 8,000 may never be read. The build sample of at most 60 shops proves little.
- **Terms.** Reading breaks Shopify's standard terms and agents.md, by the owner's choice. Shops may block his IP or cancel orders sent to a forwarder; many brand stores forbid buying to resell.
- **No barcode.** Pairs rest on the owner's answers to proposals by LEGO number, maker code and model; many items stay unpaired until he answers; nothing is paired automatically.
- **Currency and country.** Checked once by `/meta.json`; a shop that changes currency is caught only at the monthly refresh. Whether `/meta.json` answers at every Shopify shop is unverified (10 of 10 seen).
- **Price quality.** "From" prices; grams often 0; no US tax or shipping: landed totals often carry 2 or 3 estimates.
- **Reusing the shop reader.** A missed `shop_items` path would put US goods into Georgian lists, verdicts, finds, Prices by kind or Disappeared. Test 5.6.3 compares the Georgian tables before and after.
- **Scale in code.** `LoadAsync`, `ShopPlan.Next` and the in-memory abroad helpers were built for hundreds of sources. 5.5 and 7.3 change them; the ingest speed is not measured yet.
- **Settings and health.** 8,000 more sources could swamp Georgian tables and counts; every Georgian query over `sources` needs the market filter, and `source_usage` grows by about 1,150 to 3,000 rows a day.
- **Backups.** Dumps of 150 to 300 MB; the weekly restore check and the second copy take longer. Not measured.
- **Memory.** About 2 GB free; the trigram index build and the first full round were not tried.
- **Estimates.** Products per shop, pages, row sizes, yields per group and download size come from Georgian data and 10 Shopify shops. Treat them as unverified until the copy with made-up rows is measured.
- **Docs drift.** HANDOFF says 5080 runs 0.12; it runs 0.13. 0.14 corrects it.

## 15. Features

In build order: reading and keeping apart first, then the list that feeds it, then the screens.

| Key | Feature | Sections | Database |
|---|---|---|---|
| `USREAD` | A market on every shop row; US Shopify shops read by a branch of the shop reader into `us_items` and `us_prices` in dollars, never Georgian tables; name `GeDealTracker/0.14`, robots.txt for its token, one US lane, 15 s gap, 20 pages a shop a day, 250 an hour, 6,000 a day, a round of 7 days; 401, 403, 429, 430, challenge, password and login skipped and shown, lane back-off; never-read list; the plan made to scale | 5 | `us_items`, `us_prices`, `pg_trgm` (`Version014UsShops`) |
| `USLIST` | Candidate hosts from the owner's file (BigQuery, a domain list with the DNS check, or any list), offline filter, the check step (robots.txt, `/meta.json`, one page; at most 3 requests, once), states, 12 groups with "Most shops", switches for groups, shops and kinds, monthly refresh | 6 | `us_shops` (`Version014UsShops`) |
| `USSHOW` | Pairs only by your answer; LEGO number, maker code and model as proposals (accessory titles never proposed); New items only; landed cost with grams or "estimate"; product part "US shops" and search with age and "from N shops"; Same in the USA?, From the USA, budget, niches; USA vs Georgia for every US source; Data health and Settings for 8,000 shops | 7 | — |

## 16. What was built differently (`USREAD`, 2026-12-11)

Only `USREAD` is built. `USLIST` (the import of hosts, the check step, the monthly refresh) and `USSHOW` (pairs, landed cost, product part, search, boards) are not.

- **Where the lane state lives.** The 429/430 hits, the wait, the pause and the paused days are in their own column `settings.us_lane` (`UsLaneState`), not in `AppSettings`, so that saving Settings can never overwrite them. The owner's choices are `AppSettings.UsShops` and change only through `PUT /api/settings/us-shops`; `PUT /api/settings` keeps them.
- **Counting.** The requests and bytes of each hour are in a small table `us_hours` (hour, requests, bytes), counted before a request is sent (robots.txt included). The day is the sum of the Tbilisi day's hours. A shop's 20 pages a day are counted in `source_usage`, as for Georgian shops. Bytes are counted after unpacking.
- **robots.txt** of a US host is kept on its `us_shops` row for 24 hours and read for the token `GeDealTracker` (else `*`). A crawl-delay over 600 s is treated as "robots.txt forbids it"; a shorter one raises the gap of that request.
- **The door is its own class**, `UsDoor` (`src/GeDeals.Collectors/Http/UsDoor.cs`), not a branch inside `SiteClient`: the order of its checks (never-read list, refused, off by owner, the switch, the lane, day and hour, the shop's 20, robots.txt, then the one gate `lane:shopify-us` with a check again inside) is easier to test there. `SiteClient` refuses a source of reader `shopify-us`, so no Georgian path can send to a US shop. 430 and the redirect to `/password` now stop a Georgian source too (decision 7 of 14.1, taken as planned).
- **The page parser is its own** (`UsProducts`): the lowest price above 0 over the variants, the old price of that variant only when above it, "from" when the variants differ, its grams only when above 0. Nothing of `body_html`, images or options is kept.
- **The next shop is picked by one SQL query**, not from a list in memory: in progress first, then the oldest round, rank and id. With 8,000 made-up shops a pick took well under 200 ms in the test (median asserted below 200 ms; the exact number is printed only on failure).
- **The 5 Shopify shops of the research are seeded** as kept shops (state Ok, USD, USA, checked on 11 Dec 2026), so reading works before `USLIST` exists. Their sources are on, but nothing is read until the owner switches the USA and "Read US shops" on (both off).
- **"Most shops"** accepts the list 0, 100, 300, 500, 1,000, 2,000 **or the group's usual number** (400, 600, 700, 800, 1,900 are not in the list); without that the screen could not save a group that keeps its default.
- **Data health, USA** has a block "US shops" under the eBay and Best Buy rows: the summary line, the lane, four stat tiles (requests today of 6,000, this hour of 250, data read today, US prices kept with the newest age), and a table of 20 a page filtered by state, type and address, with Stop reading or Read again. A refused shop has no button. Settings has a section "US shops" under Markets with the switch, the limits in numbers, the name, the never-read line, a dialog before switching on, and the types of shop. The word "group" is shown as "type of shop" (the plain-words test forbids "group").
- **Not changed**: collection pages are never read; Web Bot Auth is not supported (it needs a public key directory and lifts limits rather than giving permission; see 13).
- **The sample on the real web** (11 Dec 2026, through `UsDoor` with the name `GeDealTracker/0.14`, into a test database `ge_deals_test_*`, never `ge_deals`): 5 shops (focuscamera.com, jeffreestarcosmetics.com, www.fangamer.com, www.juviasplace.com, www.socialstatuspgh.com), robots.txt and one `/products.json?limit=250&page=1` each: **10 requests, 0 answers 429 or 430**, all HTTP 200, robots.txt allowed every one; 250, 221, 249, 176 and 250 products; grams above 0 on 144, 118, 247, 130 and 94 of them; an old price on 18, 84, 3, 111 and 19; 7.1 MB after unpacking. focuscamera.com answered on its own host (no redirect). 5 shops prove little about Shopify-wide limits (14.2).
- **Politeness in numbers**: one US request at a time over all shops, at least 15 s apart (or the shop's crawl-delay). The gate waits 15 to 22.5 s after a request ends (1.25 times the pause on average) and a request takes about a second, so the real pace is about 182 an hour and 4,374 a day (`DailyPages.UsReachableADay`), below the limits of 250 and 6,000. The share of the check and the days left are counted against 4,374, and Settings says "the pauses allow about 4,374". At most 20 pages a shop a day, each shop once in 7 days. With 8,000 shops of about 3 pages and robots.txt (about 4,570 a day) reading falls behind: the round shown grows past 7 days and the check gets nothing until the list is smaller (review of 0.14).

## 17. What was built differently (`USLIST`, 2026-12-11)

`USLIST` is built: the import of the owner's file, the offline filter, the DNS check, the check step (job `UsCheck` as `UsLister`), the 12 groups with their places, the switches, and the monthly refresh. `USSHOW` is not.

- **Where it runs.** `UsLister` (`src/GeDeals.Collectors/Shops/UsLister.cs`, behind `IUsListService`) is a step of the one US lane: `ShopLanes.UsNextAsync` calls it only when `NextUsAsync` finds no shop to read. In one step it first gives freed places of full groups to waiting "Group full" shops, then runs one due refresh, else checks one candidate. All requests go through `UsDoor` with the name `GeDealTracker/0.14` and the gate `lane:shopify-us`; `UsDoor.AllowsAsync` is step 1 (robots.txt must allow both `/meta.json` and `/products.json?limit=250&page=1`, read once and kept a day).
- **The share of the day** is worked out on every step, not at 00:00 and each hour (`UsBudget.TodayAsync`, Core): reading of the day = what was sent today minus the check's requests plus the pages and robots.txt the due shops still need (pages guessed from the product count, at most 20 a shop); refresh = due shops × 2; then `DailyPages.UsCheckShare`. The check's requests are counted in a new column `us_hours.checks` (a request to a host that is not kept counts as the check's). Migration `Version014UsList` adds it, `us_shops.dns_check`, `us_shops.check_tries` and an index `(state, rank)`; only adds.
- **The DNS check runs in the check step, not at import.** 200,000 lookups at 20 a second take hours, longer than a request may wait. At import the hosts get `dns_check`; the check step looks a host up (at most 40 a step, `SystemDns` paced at 20 a second) before any request. So the import answer cannot count "not at a Shopify address"; such hosts show later as "Not Shopify" with "Not at a Shopify address (DNS check)" or "No address (DNS check)".
- **A new state, "Sells other goods"** (`OtherGoods`): a first page with no product of the 12 groups (books, food, coffee). The plan had no state for it.
- **The order of the judgement of `/meta.json`**: country first, then currency, then "ships to the USA", then 50 products. So ES/EUR is "Not in the USA", not "Not in dollars" as the plan's test 6.7.4 said; US/EUR is "Not in dollars". "Ships to" counts `US` or `*`. A `/meta.json` without `myshopify_domain` and `published_products_count` is no Shopify answer.
- **No usable answer** (5xx, network, a robots.txt that is a page) is asked again the next day; after 3 such days the host is "Not Shopify" with "No usable answer on 3 days". Refusals are final at any step, as in 5.4.3.
- **The refresh** is due a month after a shop's last check (`next_check_on`), not "from the 15th": the 8,000 spread over the month by themselves. A kept shop whose refresh fails (refusal, robots.txt, another country or currency, under 50 products, no `/meta.json`) is set to that state and its source is switched off; its items stay and grow old. "robots.txt forbids it" and "Too small" are looked at again after 90 days by the check.
- **Places.** A shop counts for its group while its state is Ok (also when the owner stopped it). Places of a thin group are not given to another group. Lowering "Most shops" does not drop kept shops.
- **Offline filter.** "Not US by domain" drops every two-letter ending but `.us` and a fixed list of open endings (`.co`, `.io`, `.ai`, `.me`, `.tv`, `.gg`, `.cc`, `.fm`, `.ly`, `.to`, `.sh`, `.so`, `.vc`, `.ws`, `.la`), and `.co.uk`, `.com.au` by their end. `x.com` and `www.x.com` are one shop. A myshopify.com name is dropped when another host of the file or the list has the same first label.
- **Rank** is the place in its own file; a second file starts at 1 again, so two files are checked side by side. `from_list` keeps only the file's name, never its folder.
- **Screens.** Settings, US shops: the check line ("Checked 105 of 326 · 76 kept · about 2 days left (estimate)"), **Add hosts** and **Kinds of goods left out** fold out under the switch. Data health, USA: the line "Your host files: …" under the tiles; the state filter has "Sells other goods". Screenshots in `%USERPROFILE%\ge-deal-tools\ui014\uslist\`.
- **Way A, a draft query (unverified, not run).** For the owner's own Google Cloud account; table and column names are from the public HTTP Archive and CrUX docs as remembered, not checked:
  ```sql
  -- HTTP Archive pages whose technologies have Shopify, ranked by the US popularity of CrUX. Export the host column as a .csv.
  SELECT DISTINCT NET.HOST(p.page) AS host, MIN(c.experimental.popularity.rank) AS us_rank
  FROM `httparchive.crawl.pages` p, UNNEST(p.technologies) t
  JOIN `chrome-ux-report.country_us.202611` c ON c.origin = RTRIM(p.page, '/')
  WHERE p.date = '2026-11-01' AND p.client = 'desktop' AND p.is_root_page AND t.technology = 'Shopify'
  GROUP BY host ORDER BY us_rank
  ```
- **The sample on the real web** (11 Dec 2026, 21:42 to 21:56 Tbilisi, through `UsLister` and `UsDoor` with the name `GeDealTracker/0.14`, into test databases `ge_deals_test_*` only, gated test `UsListSampleTests` started by hand). 21 hosts were given (Shopify shops of the research of 2026-12-11 whose own terms forbid reading, plus one non-Shopify host); the check stopped itself twice on a 429 and the rest were not asked. Asked: **13 new hosts, 37 requests** (18 and 19), with the 5 shops of `USREAD` 18 US shops in all, under the 60 allowed.
  - Kept (Ok): kith.com, cncpts.com, bdgastore.com, extrabutterny.com, undefeated.com, www.lapstoneandhammer.com, www.shoepalace.com, www.allbirds.com (fashion); colourpop.com, kyliecosmetics.com (cosmetics). All US, USD, 225 to 25,001 products by `/meta.json`; grams on 0% to 100% of the variants of the first page (0 at undefeated.com and lapstoneandhammer.com).
  - **2 answers 429** ("too many requests"), both on `/products.json?limit=250&page=1`, each after about 18 requests in about 2 minutes at the 6 s gap: sneakerpolitics.com (first run) and www.shopmoment.com (second run, after the 10-minute wait). Both are "Refused" for good, as the rules say; each run stopped there because the lane waits. www.satechi.net got no usable answer and would be asked the next day.
  - What it suggests (not proven by 13 hosts): Shopify limits unregistered readers from one address after a short burst, even at one request per 6 s. With 3 such answers in an hour the app pauses the US lane until the next day, so a real run may read far fewer than 250 requests an hour. Risk 14.2 stands and is now seen.
  - Results: `%USERPROFILE%\ge-deal-tools\ui014\uslist\sample\result-1.tsv` and `result-2.tsv`.

## 18. What was built differently (`USSHOW`, 2026-12-11)

`USSHOW` is built: proposals by LEGO number, maker code and model, landed cost with grams, the part "US shops" on product pages, "In US shops" in search, the US shop list of "Same in the USA?", US shops in From the USA, Spend my budget and Niches, and the source choice of USA vs Georgia. No request to a US shop was made in this step (18 of the 60 stay used).

- **Where it lives.** `UsShopOffers` (`src/GeDeals.Valuation/Abroad/UsShopOffers.cs`) turns `us_items` into the records `AbroadPairing.Match` and `LandedCost` already take; the rows are made in memory and never saved to `abroad_offers`. Endpoints: `GET /api/products/{id}/us-shops`, `GET /api/search/us-shops?q=`, `GET /api/abroad/same/us-shops?after=`, `GET /api/us-items/{id}/landed` (`UsShowEndpoints`). Answers go through the existing `/api/abroad/same/join|not|skip`. No migration.
- **Keys.** A US shop item's own key is `<source>:<id>` (the source code is the host without `www.`). A model proposal uses the device key, so "Same" for the model holds for eBay and US shops alike, as the plan says for `device:` keys. A maker code is proposed only when the shop's vendor is the brand (`maker_key` is set only then) and never for `lego:` keys (those are LEGO numbers).
- **No words and no "200 of the same kind" on the product page.** Words never make a pair (7.1), so the product part asks only for answered keys, `lego_set`, `maker_key` and `device_key`, each limited to 200 rows in SQL. Items that are not New carry no keys and so never show on product pages.
- **Search** uses `word_similarity` (`<%`, threshold 0.3 set for the one transaction) rather than whole-title similarity: a short search like "maleficent" is never similar to a 60-letter title as a whole. The GIN trigram index of `USREAD` is used.
- **"Same in the USA?"** shows US shop proposals as a list of its own under the eBay one, 20 at a time with **Show more** (keyed by item id, at most 5 batches of 400 items a page), not merged into the paged eBay list. Only proposals by LEGO number, maker code or model; never by kind and words.
- **From the USA** counts the paired US items in "compared"; per product only the cheapest landed of the US shops said to be the same (New, in stock, seen in the last 8 days) is a choice, and the line says "The cheapest of 2 US shops; the oldest of their prices was seen 5 days ago" (the ages of the shops, not "2 to 6 days old": the answer carries the oldest price's time only).
- **USA vs Georgia** asks `source=us-shops` by default (`ebay-us` and `bestbuy` are the other choices; anything else is 400). US shops rows go by name, eBay's in eBay's order, Best Buy's (display only) by its codes. The KPI tiles: paired products with the shops they rest on, the age of the US prices (newest to oldest of the rows), cheaper landed from the USA, cheaper in a Georgian shop. The chart kind is unchanged.
- **Sites, market USA** shows the same US shop block and table as Data health, USA; Data today has no new line (Data health already carries the US shops part).
- **The budget's example of a US shop** names the shop by its source code where the catalogue of sources abroad has no name (minor, unverified on real data).
- **Speed at 3 million rows** (section 10) was not measured in this step.
- Screenshots in `%USERPROFILE%\ge-deal-tools\ui014\usshow\`.

## 19. What was built differently (after the reviews and the play, 2026-12-12)

After `USSHOW` the work was reviewed and played through as the owner would, in the mock (screenshots in `%USERPROFILE%\ge-deal-tools\ui014\review-usshow\`, `play-user\`, `fix-review\` and `usfix\`). What changed against sections 16 to 18, as the code stands now:

- **US shops come first.** Data health, market USA, starts with the block "US shops" (summary, lane, 4 tiles, the host-file line, the table); the eBay and Best Buy part of 0.11 follows with its heading. Section 16 said "under the eBay and Best Buy rows". In "Same in the USA?" the US shop list comes first and the eBay list after it; when eBay has nothing to check, its part is one line. Section 18 said "under the eBay one". [DESIGN.md](../DESIGN.md) is corrected for both.
- **The keyboard keeps its place.** After Same, Not the same or Skip, the line leaves the list and the focus goes to "Same" of the next line (or the line before), so the owner can answer by keyboard without starting at the top again.
- **LEGO numbers.** A set number is taken where the title or the vendor names LEGO: 4 to 7 digits in the title, not followed by "pcs" or "pieces"; a year from 1990 to 2035 is passed over when the title has another number ("Advent Calendar 2024 75395" is 75395); else the whole sku when it is 4 to 7 digits. The proposal also matches on `us_items.lego_set`, not only on the numbers of the title.
- **Nothing else of the rules changed**: the limits (one at a time, 15 s, 20 pages a shop a day, 250 an hour, 6,000 a day, a round of 7 days), the refusals, the back-off, the never-read list, the tables and both migrations are as in sections 16 and 17.
- **Not done in 0.14**: the speed at 3 million rows (section 10) was never measured on a copy; Web Bot Auth is not supported (13). The note in `research/usa-readable-sources.md`, section 5, says which of its decisions were taken (1, 2 and 8).
