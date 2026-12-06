# GE Deal Tracker: technical design (v0.5)

Scope comes from `PRODUCT.md`. Site facts come from `research/georgian-sites.md`, where the section "Confirmed connector details" wins. This file says how to build it.
"(unverified)" means nobody has seen it work yet: check it before relying on it, and record the result in `research/georgian-sites.md`.

Version 0.5 adds the whole market, products, the live check, "Check a deal", evidence and history for analytics. All of it is in the code.
Version 0.6 adds "Save this page": section 4.15, its endpoint in section 8 and its tests in section 10.

**Version 0.7 adds new goods in shops: [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md).** Ten more sources (ekalata, 2nabiji, dressup, europroduct, zgapari, domino, gorgia, pricechek, topsport, biblusi), tables, rules and addresses of their own. Nothing of the rules for second-hand changes. The menu and the home page are new: its section 15.1.

**The code is the exact contract.** Where this file and the code differ on a name, the code wins:

| What | Where |
|---|---|
| Tables | `src/GeDeals.Core/Entities/*.cs`, `Data/AppDbContext.cs`, `Data/Migrations/` |
| jsonb types, enums, settings defaults | `src/GeDeals.Core/Model/*.cs` |
| Kinds and their filter fields | `src/GeDeals.Core/Catalog/CategoryCatalog.cs` |
| The common category tree | `src/GeDeals.Core/Catalog/category-tree.json` |
| Interfaces between projects | `src/GeDeals.Core/Contracts/Services.cs` |
| HTTP bodies | `src/GeDeals.Core/Dtos/*.cs` = `web/src/api/types.ts` (a test compares them) |

---

## 1. Architecture

```mermaid
flowchart LR
    B[Browser] -- "127.0.0.1:5080" --> API
    subgraph P [One .NET 10 process]
      API[GeDeals.Api<br/>endpoints, static files, worker]
      COL[GeDeals.Collectors]
      VAL[GeDeals.Valuation]
      CORE[GeDeals.Core]
      API --> COL & VAL
      COL & VAL & API --> CORE
    end
    COL -- "1 request / 3+ s per site" --> S[Marketplaces, NBG]
    COL --> RAW[(data/raw, scrubbed .json.gz)]
    CORE --> PG[(PostgreSQL 127.0.0.1:5433)]
    VAL -. optional .-> T[Telegram]
```

| Project | Owns | Never does |
|---|---|---|
| `GeDeals.Core` | Entities, DbContext, migrations, seeder, catalog, filter matching, DTOs, interfaces | HTTP calls, business calculations |
| `GeDeals.Collectors` | HTTP client and rate limit, connectors, scrubbing, raw files, normalizing, ingestion, snapshots, removal, NBG rates, `catalog_options` | Write `group_id`, `duplicate_key`, or anything in section 7 |
| `GeDeals.Valuation` | Groups, market prices, listing valuations, advisor, focus matches, rules, deals, alerts, Telegram | Call marketplace sites, write prices or snapshots |
| `GeDeals.Api` | Host, endpoints, validation, worker and job queue, static files | Valuation formulas, site knowledge |
| `web/` | The UI | Calculations beyond formatting and unit switching |

`Collectors` and `Valuation` do not reference each other. They meet in the database and through the host.

### Decisions

| Decision | Why |
|---|---|
| One process, one `BackgroundService` with a simple queue, no Hangfire or Quartz | Schedules are a few timestamps already in the database. One job at a time also guarantees one request at a time per site |
| No login on the app, loopback only | Personal tool on one PC. The host check and the origin check in `LocalOnly.cs` keep other websites in the same browser out (section 8). Both are in code, so a settings file or environment variable cannot open them |
| jsonb through value converters, snake_case names | Typed classes in C#, no schema change for a new category. Filters on jsonb run in memory, per category |
| No photos, descriptions, street addresses or coordinates are stored | Descriptions hold phone numbers, photos hold plates and faces, and nothing in phases 1-3 needs them. So the PRD's "photos" part of duplicate detection is not done |
| Scrubbing is an allow-list | A new personal field added by a site is dropped by default |
| Grouping uses the exact year or size band and widens to its neighbours only when data is thin | A 3-year group would flag every older car as "cheap" |
| Cars with and without customs clearance are separate groups | The price differs by the customs cost |
| Sweeps roll over several days | The cap is 20 pages a day and one make can have hundreds of pages |
| A missing listing needs complete sweeps on two days in a row, or one direct check | Listings move between pages while we read, so one miss is weak evidence |
| The four TNET sites are seeded as stopped | They answered test requests with a challenge page (403) before the first start. The app must not call them until the user presses Resume |
| oxlint instead of typescript-eslint, happy-dom instead of jsdom | The first does not support TypeScript 7, the current jsdom needs a newer Node than the installed 22.18 |
| `nuget.config` in the repo uses only nuget.org | This PC has another private feed configured that needs a sign-in and made restore hang |

---

## 2. How the parts fit together (v0.5)

The three parts Data, Advice and Web were built at the same time on a shared base and are joined. There are no stubs left, and the old ideas (`/ideas*`, their DTOs and pages) are deleted: discovery and the product page replace them.

| Part | Code | Sections |
|---|---|---|
| Shared base | `src/GeDeals.Core`: tables, DTOs, category tree, search text, `SearchChoices`, `Follows`, `ListingSearch`, `DailyPages`, `CategoryCoverage` | 3, 4.1, 4.10, 4.12 |
| Data | `src/GeDeals.Collectors`, `src/GeDeals.Api/Worker`, `CollectingEndpoints` | 4, 5 |
| Advice | `src/GeDeals.Valuation`, `MarketEndpoints` | 7 |
| Web | `web/` | 9 |

- `web/src/api/types.ts` must equal the DTOs in C# (`ContractTests`).
- **The migration `WholeMarket` is applied to `ge_deals`. It must never change again.** Every later change of the tables needs a new migration. New members of `ListingAttributes` and new enum values need none (jsonb and text).
- While the app runs, build with `--artifacts-path .artifacts/<name>` (git-ignored, must stay inside the repo so the secrets file is found): the running app uses `src/GeDeals.Api/bin/Release`. `web/dist` is served by it, so build the web app to another folder (`npx vite build --outDir <temp>`).
- In Git Bash: `source /c/Users/giorg/ge-deal-tools/env.sh` and `export MSBUILDDISABLENODEREUSE=1` first.
- Scratch projects: copy `nuget.config` of the repo next to them. Without it `dotnet` asks other package feeds of this PC.
- Register everything inside `AddGeDeals...()`. Use the injected `TimeProvider`, never `DateTime.Now`.
- **A new marketplace** needs: a connector, a code in `SourceCodes`, a row in `DatabaseSeeder`, its place in the source lists and `IncompleteOn` of `CategoryCatalog`, the connector's `BuiltInCategories`. The seeder then adds it once to every watched product that has exactly the old sites of its kind and no filter the site never fills (`AddNewSitesAsync`).

---

## 3. Database

All timestamps are UTC (`timestamptz`). Npgsql rejects a `DateTimeOffset` with an offset other than 0, so call `ToUniversalTime()`. All days are **Tbilisi days** (`TbilisiTime`). Enums are stored as their C# names (`'Active'`). Money is `numeric(14,2)`.

| Table | Key | Content | Written by |
|---|---|---|---|
| `sources` | `code` | On/off, seconds between requests, blocked state | seeder, API; Collectors sets `blocked_*` |
| `focus_targets` | `id` | What to watch; `filters` jsonb | API; Collectors sets `last_*_at` |
| `focus_target_rules` | both ids | Which rules apply to which target | API |
| `sweep_states` | target + source | Next page and totals of the rolling sweep | Collectors |
| `collection_runs` | `id` | One row per run and source: pages, counts, stop reason, error | Collectors |
| `catalog_options` | `id` | Makes, models, districts, part types, with the site's own id | Collectors |
| `exchange_rates` | currency + `valid_from` | GEL for **one** unit | Collectors |
| `settings` | 1 row | `AppSettings` jsonb | seeder, API |
| `listings` | `id`, unique source + external id | Latest state | Collectors; Valuation only `group_id`, `duplicate_key` |
| `listing_snapshots` | `id` | Price history | Collectors |
| `product_groups` | `id`, unique category + key | Same product or segment | Valuation |
| `market_prices` | group + day | Daily median and statistics | Valuation |
| `listing_valuations` | `listing_id` | Latest advisor numbers per listing | Valuation |
| `focus_matches` | target + listing | Listings that pass a target's filters | Valuation |
| `deals` | `id` | A rule fired for a listing | Valuation; API changes `status` |
| `alerts` | `id` | Every alert and whether it was sent | Valuation |
| `rules`, `cost_profiles`, `flips` | `id` / `category` / `id` | User input | API |

`DatabaseSeeder` runs at every start and adds only missing configuration: sources, empty cost profiles, default settings, and once four starter focus targets with three starter rules. It never adds listings or prices. The starter targets use `Toyota`, `hybrid`, `თბილისი`, `ვაკე`, `Apple`: the connectors must produce exactly these canonical values.

### 3.1 Kinds and filters

`FocusTarget.Filters` maps a field key to a `FilterValue`. Example:

```json
{
  "make": { "in": ["Toyota"] },
  "year": { "min": 2018, "max": 2022 },
  "price": { "max": 25000, "currency": "USD" },
  "customsCleared": { "is": true },
  "title": { "contains": "prius" }
}
```

- A key is the camelCase name of a `ListingAttributes` member, or one of `price`, `city`, `area`, `sellerType`, `title`.
- `FocusFilters.Matches` is the only matching code, and `ListingSearch` is the same as a query. It is always applied to stored listings. Site-side filters only reduce what is fetched. A listing without a value for a filtered field does not match.
- **Canonical values.** Fixed options use the codes in `CategoryCatalog` (`hybrid`, `flat`, `used`). Make, model, brand: the site's Latin spelling. City, district, part type, subcategory: the Georgian name from the `/ka/` data, trimmed. For real estate the same city or district must get the same text from myhome and ss.ge: keep a small alias table in Collectors.
- `catalog_options` maps a canonical value to the site's id or path (`source_value`). Fill it from site catalog endpoints where they work, otherwise from values seen in listings. The UI accepts free text for a multi field without options.
- **What a site does not give.** `FieldDef.IncompleteOn` names the sites that do not give all values of a field, and the editor says so when such a site is chosen. ss.ge gives no building status, and only says when the seller is a company. myparts.ge never says who sells, so parts have no seller filter, and private sellers and shops cannot be compared there.

---

### 3.2 What v0.5 adds

Migration `20261202210344_WholeMarket` (tables) with `WholeMarket.Data.cs` (existing rows, indexes) and `Data/AnalyticsViews.cs` (views). It adds and fills, and removes nothing that was collected or entered.

| Table | Key | Content | Written by |
|---|---|---|---|
| `category_nodes` | `code` | The common category tree: kind, names, size of the items, switch for the rotation | seeder from `Catalog/category-tree.json`, Data for categories that a site brings, API for the switch |
| `source_categories` | source + site's id | A site's category, its place in the tree, position of the slow reading | seeder, Data |
| `source_usage` | source + day + kind | Requests sent on one Tbilisi day, per `RunKind` | Data |
| `live_checks`, `live_check_listings` | `id`; check + source + id | "Check now" and its temporary results | Data |
| `listing_versions` | `id` | What a listing said besides its price, each time it changed. Append-only | Data (`ListingIngestor`, done) |
| `advice_history` | `id` | What the app advised, and when it changed. Append-only | Advice |
| `products` | `id`, unique category + key | A kind of product as a customer names it, with its counts | Advice |
| `own_prices`, `deal_checks`, `checklist_ticks` | `id` | What the customer enters | Advice (endpoints) |
| `external_facts` | `id` | Answers of official sources. Append-only | Data |

New columns: `sources.blocked_kind`, `retry_after`, `daily_page_limit` · `listings.category_code`, `search_text` · `listing_snapshots.site_order_date` · `focus_targets.category_code`, `last_evaluated_at`, `deleted_at` · `rules.is_default`, `deleted_at` · `collection_runs.category_code` · `alerts.code`, `reasons` · `product_groups.alike_by_title`, `product_id` · `market_prices.p25per_m2gel`, `p75per_m2gel`, `median_per_m2usd` · `listing_valuations.market_low_gel`, `market_high_gel`, `not_enough_reason`, `room_gel`.

**Nothing is lost.**
- Listings, snapshots, versions, advice, deals and alerts are never deleted. Their foreign keys are `Restrict`, so the database refuses it.
- Deleting a focus target or a rule sets `deleted_at`. A query filter hides it, its deals stay. `db.FocusTargets.IgnoreQueryFilters()` sees all.
- Price, status and promotion go to `listing_snapshots`; title, category, place, area, seller type and attributes to `listing_versions`; verdicts to `advice_history`.
- Limit the database by collecting less (daily limit, switches), not by deleting. The only rows that expire are the temporary results of a live check.

**Upgrade.** The migration gives every old listing its first version, every old valuation an `advice_history` row with rule version 1, and fills `source_usage` from the runs. Stored settings change only where they still have the old default (`minComparables` 8 to 12, `suspiciousBelowPct` 50 to 30). **Deals that the old rules found are kept with status `Dismissed`**, so the new app does not open with "6 new" that point to the advice we withdrew, and `last_evaluated_at` stays empty, so the first evaluation with the new rules records what is there as `Seen` (7.10). **Nothing calculated by the old rules is shown, not even for a moment**: `listing_valuations` is emptied (its 85 `Buy` rows with profits up to 748,694 GEL are in `advice_history`), and no listing points to an old group any more. A listing without a valuation is "not calculated yet", and the app calculates before it opens (section 5). The old groups keep their `market_prices` for analytics. The seeder then gives every old listing a place in the tree, attaches the rule "Good deals" once to the existing targets, and gives a target without a node its node when it watches exactly one (cars, one type of property), so "Watch this" finds it. A target for "Apple, electronics" keeps none, because a node would be narrower. Tested on a copy of the real database (backup `before-product-review`): same rows and same prices before and after.

**Migration `GoodsAndServices`** (2026-12-03). gancxadebebi.ge ads that are services or rentals by their title get `Unknown` or `Rent`, each with a new row in `listing_versions`. Then `listing_valuations` is emptied, so the app calculates everything with rule version 3 before it opens. Prices, snapshots, deals and `advice_history` stay.

**One spelling for search.** `SearchText.Normalize` writes Georgian letters in Latin, so "vake" finds "ვაკე". The same table is in the migration and must be in `web/src/lib/latin.ts`. `listings.search_text` holds title, place, make, brand, model, part type and size. `db.SearchListings(category, codes, filters)` is `FocusFilters.Matches` as a query, and tests compare the two. `strpos` on a whole category took 50 ms for 200,000 listings, so there is no text index yet.

### 3.3 Views for analytics

Schema `analytics`. **These names and columns are the stable interface**: tables may change, the views are kept and only get new columns at the end. Days are Tbilisi days. Amounts are GEL unless the name says USD. No seller data, because none is stored.

| View | One row per | Columns |
|---|---|---|
| `price_history` | snapshot | `snapshot_id`, `listing_id`, `source_code`, `external_id`, `category`, `category_code`, `group_id`, `city`, `area_m2`, `seen_at`, `day`, `reason`, `status`, `price`, `currency`, `price_gel`, `price_usd`, `price_per_m2_gel`, `views`, `promoted`, `site_order_date` |
| `daily_market_prices` | group and day | `day`, `group_id`, `group_name`, `category`, `category_code`, `product_id`, `product_name`, `city`, `basis`, `comparables`, `confidence`, `alike_by_title`, `p25_gel`, `median_gel`, `p75_gel`, `median_usd`, `p25_per_m2_gel`, `median_per_m2_gel`, `p75_per_m2_gel`, `median_per_m2_usd`, `active_count`, `removed_count`, `days_on_market`, `trend_pct` |
| `listing_lifetimes` | listing | `listing_id`, `source_code`, `external_id`, `category`, `category_code`, `group_id`, `city`, `seller_type`, `deal_type`, `status`, `first_seen`, `first_seen_day`, `last_seen`, `removed_at`, `site_posted_date`, `days_on_site`, `first_price_gel`, `last_price_gel`, `lowest_price_gel`, `highest_price_gel`, `price_change_pct`, `price_changes`, `price_drops`, `snapshots` |
| `listing_changes` | version | `version_id`, `listing_id`, `source_code`, `external_id`, `seen_at`, `day`, `title`, `category`, `category_code`, `deal_type`, `seller_type`, `city`, `area_m2`, `attributes` |
| `advice_history` | change of advice | `advice_id`, `listing_id`, `source_code`, `external_id`, `category`, `category_code`, `group_id`, `at`, `day`, `rule_version`, `verdict`, `confidence`, `comparables`, `price_gel`, `market_price_gel`, `below_market_pct`, `max_buy_gel`, `net_profit_gel` |

- `removed` means the ad is gone, not that the item was sold. `price_changes` and `price_drops` compare prices in the seller's own currency, so an exchange rate alone is never a change.
- For a period of `price_history` filter on `seen_at`: it has a small BRIN index. `day` is calculated and reads the whole table.
- Measured on a throwaway copy with 200,000 listings and 2 million snapshots (417 MB): search of a district 8 ms, one day of `price_history` 0.3 s, all lifetimes 1.9 s.
- CSV in the app: `GET /export/{view}.csv` (section 8).

---

## 4. Collecting

### 4.1 HTTP rules (all sites, no exceptions)

1. One request at a time per source, with at least `min_seconds_between_requests` (default 3, never lower) plus a random 0-50% between the end of one request and the start of the next. The limiter is one singleton, so every caller shares it.
2. `UseCookies = false`, no `Authorization`, no site tokens, no redirects followed automatically. 30 s timeout. Same plain headers as in the research.
3. **401, 403, 429 or a challenge page** (`cf-mitigated: challenge` header, or HTML where JSON or `__NEXT_DATA__` is expected with "Just a moment" in it), and any redirect to a login host: set `sources.blocked_at` and `blocked_reason`, end the run as `Blocked`, and make no more calls to that source until the user presses Resume. Never retry, never change headers to get around it.
4. 5xx or timeout: one retry after 10 s, then end the run (`Partial` when pages were saved, else `Failed`).
5. Before each request check that the source is still enabled and not blocked.
6. **Two kinds of stop** (`blocked_kind`): `Refused` for everything in point 3, `RateLimited` when the page itself says that it is limiting (ss.ge `rateLimited = true`), then also `retry_after` = one day later. That date is only shown. **The app never continues a site by itself.** When the user continues after `RateLimited`, the pause is doubled (at least 60, at most 600 seconds).
7. **Daily limit** (`sources.daily_page_limit`): all requests to a source on one Tbilisi day, for everything together. ss.ge 10 with a pause of 60 seconds, all others 30. That is lower than the 300 the user named first, because ss.ge limited the app after a few dozen pages. `SiteClient` adds 1 to `source_usage` before it sends (`insert ... on conflict do update`), also for retries, checks and catalog calls. Nothing else counts. When the pages are used up it sends nothing and the run ends with `DailyLimit` and status `Ok` (`Partial` when a page was missing).
8. **Every way of reading has its own part of the day** (`Core/Config/DailyPages.cs`, the only place with these numbers). The kinds are counted apart, so none of them can use up the day of the others:

   | Kind | Part | ss.ge (10) | myauto (30) | others (30) |
   |---|---|---|---|---|
   | Live check | the rest | 4 | 9 | 12 |
   | Focus runs, all watched products together | 30% | 3 | 9 | 9 |
   | Sweeps, all watched products together | 10% | 1 | 3 | 3 |
   | Direct checks, only where the site has them | 10% | 0 | 3 | 0 |
   | Rotation and catalog | 20% | 2 | 6 | 6 |

   - `SiteClient` asks `DailyPages.Free(source, limit, used, kind, now)` before each request and sends nothing at 0.
   - **Focus pages are spread over the day**: with 3 pages one is free from 00:00, one from 08:00, one from 16:00. A page that was not used stays free, so a PC that is switched on in the evening has all three. "Run now" in the watch list uses `atOnce` (`RunFocusTargetAsync(id, atOnce, ct)`): not spread, but the same part of the day. The job in the queue must say that the customer started it.
   - **From 23:00** the rotation may also use everything the others left. So unused pages serve the whole market and are not lost.
   - NBG, Geostat and NHTSA are asked for one thing only and have their whole limit for it.
9. Never log response bodies. Run errors hold the status code and page number only.

### 4.2 Pipeline for each page

```
fetch -> scrub (allow-list + derived flags) -> save raw .json.gz -> normalize -> upsert + snapshots (one transaction per page)
```

- Nothing that is not scrubbed is written anywhere, including exceptions, logs and test fixtures.
- Raw file: `data/raw/{source}/{yyyy-MM-dd}/{HHmmss}-{runId}-p{page}.json.gz` (Tbilisi day). It holds the scrubbed items plus page number and totals. The normalizer reads only the scrubbed JSON, so raw files can be processed again later.
- One item that cannot be parsed is skipped and counted in `error` ("3 items could not be read"). A page where **no** item can be parsed fails the run: the site format changed.

### 4.3 Scrubbing

Seller type is derived first (`_sellerType`: `private`, `dealer` or `unknown`, from dealer, shop or user-type fields), and then only these source fields are kept:

| Source | Kept |
|---|---|
| myauto | `car_id`, `status_id`, `man_id`, `model_id`, `prod_year`, `engine_volume`, `fuel_type_id`, `gear_type_id`, `car_run_km`, `price`, `price_usd`, `price_value`, `currency_id`, `predicted_price`, `pred_min_price`, `pred_max_price`, `order_date`, `views`, `location_id`, `customs_passed`, `right_wheel`, `for_rent`, `paid_add`, `prom_color`, `stickers`, `vin`, and the model name if present |
| mymarket | `product_id`, `title`, `price`, `old_price`, `discount`, `currency_id`, `order_date`, `views`, `loc_id`, `cond_type_id`, `vip`, `color`, `brand_id`, `brand_title`, `model_id`, `model_title`, `category_tree`, `quantity` |
| myparts | `product_id`, `pr_type_id`, `cond_type_id`, `order_date`, `vip`, `color`, `title`, `city`, `price`, `price_status`, `specifications`, `manufacturers` |
| ss.ge | `applicationId`, `title`, price fields, `currencyType`, `createDate`, `orderDate`, `vipStatus`, `isMovedUp`, `isHighlighted`, `status`, real estate and deal type, city, district and subdistrict names, area, rooms, floor |
| myhome | `id`, title, price object, `last_updated`, `viewed`, `user_type`, city, district and urban names, area, rooms, floor, building status, real estate and deal type, VIP flags |
| autopapa | from the JSON-LD of the page: `url` and the number in it, `name`, `brand.name`, `model`, `vehicleModelDate`, mileage, engine volume, `fuelType`, `vehicleTransmission`, price and currency. From the HTML card next to it: city, customs state, side of the steering wheel, paid place. The phone number in the card is not read |
| gancxadebebi | from the HTML card: number and address of the ad, title, price and currency, place, date, paid place. The short text of the ad and the seller are not read |

The list in `Scrubber.cs` and in the connectors is the one in use. It differs from this table: `vehicle_type`, `man_name`, `model_name`, `adtype_id`, `has_cond_type`, `subtitle` and link slugs are also kept, and `specifications`, `price_status` and `viewed` are not.

Field names that are not in the research file are (unverified): confirm them with the first real response, and extend the list only with non-personal fields. Never kept: names, usernames, phones, user, dealer or shop ids, license plates, descriptions and comments, street addresses, coordinates, photos. Nested objects get the same treatment: keep named members, not whole objects.

**Titles and other free text** go through the phone redactor: any run of 9 or more digits, where up to five characters that are not letters may stand between two digits, is replaced by `[...]` (a comma followed by `+` starts a new number). In addresses that a customer enters, only Georgian mobile numbers are replaced (`ItemInput.CleanUrl`), so that the number of an ad stays. This also removes some long part numbers and lists of other numbers ("S24 8/256, 850"), which is accepted. Do not run it on dates, numbers, ids or the VIN. A 17-character VIN may stay: it identifies the car, not the seller.

**Listing URLs** are built from the external id. If a site needs a text slug in the URL, build it from the redacted title.

### 4.4 Normalizing

- **Price**: the amount in the seller's own currency, plus that currency. `0` and `1` (any currency), negative, missing, or 1,000,000,000 and more (a typing error) become `price = null` ("no price"). Such listings are stored but never valued.
- **Deal type**: `Sale` only when the source, URL or field says so. Car rentals, daily or monthly rent, lease and pledge are `Rent`. When the site does not say, use `Unknown`. gancxadebebi.ge has no such field and puts services and rentals between the goods: `TitleValues.DealOf(title)` makes services `Unknown` and rentals `Rent`, all others `Sale`. Only `Sale` enters medians, deals and buy plans. mymarket and myparts items are `Sale`, except in a rental or service category. The meaning of myauto's `for_rent` values is (unverified): settle it from real data before mapping.
- **Promoted**: any active VIP, color or paid flag.
- **Dates**: `site_order_date` is the **bump** date and is only used to detect change. `site_posted_date` comes from ss.ge `createDate` only. `first_seen` is ours. ss.ge mixes `Z` and `+04:00` on the same local clock: ignore the suffix and read the value as Tbilisi time. TNET dates without offset are read as Tbilisi time (unverified; check that none is in the future).
- **Area** is always m², also for land (1 hectare = 10,000).
- **myauto estimate**: `predicted_price` and min/max go to `site_estimate_*` in GEL. Their currency is (unverified). If it cannot be confirmed, leave the columns empty.

### 4.5 Currency

NBG: `GET https://nbg.gov.ge/gw/api/ct/monetarypolicy/currencies/en/json/?currencies=USD&currencies=EUR&date=YYYY-MM-DD` (tested on 2026-12-02, works without login).

- `gel_per_unit = rate / quantity` (JPY for example has quantity 100).
- Store `validFromDate` as `valid_from`. After about 17:00 the call **without** `date` already returns tomorrow's rate, so always pass today's Tbilisi date. Weekends return the last earlier rate.
- The rate for day D is the newest row with `valid_from <= D`.
- **Every snapshot** stores the original price and both `price_gel` and `price_usd` at the rate of the Tbilisi day of `seen_at`, plus that day in `rate_day`. Old snapshots are never recalculated. `listings.price_gel/usd` are recalculated at each sighting.
- Without any rate in the database a collection run fails with "no exchange rate" instead of storing half a price.

### 4.6 Snapshots

On each sighting update `last_seen`, `views`, dates, attributes, `missed_sweeps = 0`, `last_missed_on = null`. Insert a snapshot when:

| Reason | When |
|---|---|
| `First` | The listing is new |
| `Change` | Price, currency, status or promoted flag differs from the last snapshot. Views or an exchange-rate move alone are not a change |
| `Heartbeat` | Nothing changed and the last snapshot is older than `heartbeatHours` (24) |

A removed listing that is seen again becomes `Active` with a `Change` snapshot, and `removed_at` is cleared.

### 4.7 Focus run

For each enabled, unblocked source of the target, newest first, with the target's filters translated to the site where the site supports them:

1. Read pages from 1. Store everything returned, also listings that fail the local filters.
2. Count ordinary listings that are **already known with unchanged price and bump date**. A new or changed ordinary listing resets the count. **Promoted listings are stored but neither count nor reset**: on mymarket and myhome the VIP block comes first whatever the sort is.
3. Stop with `UnchangedRun` after `focusStopAfterUnchanged` (15) in a row, with `EndOfResults` at the last page, or with `PageCap` after `focusMaxPages` (5).

**A target with a node reads its site categories (4.10).** When there are several (Furniture), one run reads one of them, and the next run takes the next: number of earlier focus runs of this target on this site, modulo the number of categories. `collection_runs.category_code` = the place of the category that was read.

It also ends, with `DailyLimit` and `Ok`, when no focus page is free (4.1, point 8). On ss.ge a run is therefore usually one page with the newest 16. A site without a free page is left out and waits for the next run.

A focus run never marks anything as missing or removed. A page cap here is normal: the status is `Ok` and the stop reason is shown.

### 4.8 Sweep

The sweep covers the **segment** of a target: its filters reduced by `FocusFilters.Segment` (make and model, or type, city and district), without price, year and the rest, because a market price needs all comparables.

- **A target with a node is swept on a site only when it has exactly one site category there** (4.10). With several, the rotation reads exactly these categories anyway. The scope key holds the site category too, so a sweep starts again when it changes.
- **Cap**: `sweepPagesPerDay` (20) pages per target per Tbilisi day, divided equally between its **usable** sources (at least 1 each; a stopped or switched-off site gets none), and never more than the sweep pages the site has left today (4.1, point 8). Pages already used today come from `collection_runs` of kind `Sweep`, so a manual start cannot exceed the cap.
- **With low limits the site's part decides**: 1 page a day on ss.ge for all watched products together. The target with the oldest `last_sweep_at` is next, so they take turns. `CoverageDto.pageCapPerDay` = the smaller of the two caps; `daysForFullPass = ceil(totalPages x active targets that use the site / sweep pages of the site)`, or with the target's own cap when that is slower. Most similar listings then come from the rotation, focus runs and live checks.
- **Rolling**: start at `sweep_states.next_page`. At the end of the results set `next_page = 1` and `last_full_pass_at`, and stop until the next day. A changed `scope_key` restarts at page 1.
- **End of the results**: the last page when the site gives a total. Without one, a page with nothing new after a page that was not full. (When the number of results is an exact multiple of the page size, this cannot be told from an error, so that sweep does not count as complete.)
- **Nothing new before the end** is an error: the run is `Partial` or `Failed`, it is not a full pass, and the next run tries the same page again. When that page is still empty, the sweep starts again at page 1 and `last_full_pass_at` stays as it was. A page that says the site is limiting requests stops the site and keeps the position.
- `complete = true` only when **one run** read page 1 to the last page without an error, and the number of different ids is at least 98% of the total the site reports (when it reports one). A pass spread over several days is never `complete`.
- A run that stops at the cap has status `Ok`, stop reason `PageCap`, `complete = false`. The UI shows the coverage ("pages 1-20 of 320, about 16 days for a full pass"), never a plain "done".

### 4.9 Removed listings

A listing becomes `Removed` (with `removed_at` and a `Change` snapshot) only in these two ways:

1. **Complete sweeps**: active `Sale` listings of that source **in the place of the site category that was swept**, that match the sweep's segment and were not seen get `missed_sweeps + 1`, at most once per Tbilisi day (`last_missed_on`), because several targets can sweep the same listings. At 2 they are removed.
2. **Direct check**: the site's detail call clearly says it is gone (404, or an inactive status that was confirmed). Timeouts, 5xx, blocks and unreadable answers say nothing.

Never because a capped, filtered, failed or blocked run did not contain it. Direct checks: daily, up to `directChecksPerSourcePerDay` (30) and the site's part of the day (3 on myauto), for active listings not seen for `directCheckAfterDays` (3), listings with a flip or deal first, then the longest unseen. myauto detail is confirmed (`GET /ka/products/{id}`, 404 when missing). For the other sites the detail call is (unverified), so they have no direct check until it is confirmed and allowed by robots.txt. A check that finds the listing alive counts as a sighting.

A segment that does not fit in the pages of one day is never complete, so on a site without direct checks its sold listings are not noticed. `CoverageDto.removalsDetected` is false then and the Focus page says so. Active listings not seen for `directCheckAfterDays` get the warning `MaybeGone`.

### 4.10 Connectors

**Which sites, and which category of a site.** One rule for watched products, sweeps, live checks and their estimate, the product page and the rotation. It is in `CategoryTree` with tests, and nobody decides it again:

1. `tree.SourceCodes(node)`: the sites of the **kind** of the node (`CategoryCatalog`). Tires are goods, so their site is mymarket and not myparts, although car parts are next to them. Motorcycles are goods, so it is not myauto.
2. `tree.ToRead(node, site, source_categories)`: the readable site categories **at or below** the node, the largest first. Several share the pages (4.7, 4.13). Never one above the node: it brings other things.
3. **None: the site is not asked.** The reason is `categoryUnknown` (`CategorySiteDto.categoryKnown = false`). Laptops never read phones, and chairs never read all 164,000 items of mymarket. That ends by itself when the category list of the site was read (4.11).
4. **The site has it only inside something wider** (gancxadebebi.ge has all furniture in one category and none for chairs): nothing is read for chairs, but the customer is not left there. `CategorySiteDto.widerCode` = `tree.Wider(node, site, source_categories)`, the nearest place above with a readable category of its own on that site, never one with different kinds below it. The product page, "Check now" and "Watch this" say it and link to that place with the same filters, and with the word in the title as a second choice. The word is not set by itself, because many titles ("Lenovo ThinkPad") do not name the kind of thing.

`ListQuery` gets the site category, and the connector sends it. It wins over the filters `subcategory` and `propertyType`, which still apply to what was stored. Delete the phone default (`WithDefaults` in `CollectionService`) for everything that has a node. Only a target without a node ("Apple phones" from before) keeps it, and its runs get `category_code = phones`.

Each connector turns (category, filters, page) into one request and one response into scrubbed items plus totals. Keep that as one small internal interface in Collectors.

| Source | Categories | Request | Newest first | Filters on the site |
|---|---|---|---|---|
| myauto | cars (one site category, nothing to send) | `GET https://api2.myauto.ge/ka/products?Page=N` (30) | `SortOrder=1` | `Mans`, `ProdYearFrom/To`, `PriceFrom/To` + `CurrencyID=1` tested. Model inside `Mans`, `FuelTypes`, `Customs`, `ForRent` (unverified) |
| mymarket | electronics, general: site category = `CatID` | `POST https://api.mymarket.ge/api/ka/products` `{"Page":1,"Limit":28,"SortID":1,"CatID":..}` | `SortID: 1` | `CatID` tested. Brand and model (unverified) |
| myparts | parts: site category = `path` | `GET https://api.myparts.ge/api/ka/search/results/?per_page=20&page=N&path=nawilebi/manqana` | default is `date_desc` | `path` (required). Make and model (unverified) |
| ss.ge | real_estate: site category = `{type}` | `GET https://home.ss.ge/ka/udzravi-qoneba/l/{type}/{deal}?order=1&page=N` -> `__NEXT_DATA__` (16) | `order=1` | Type and deal in the path (`bina/iyideba` = flats for sale). `cityIdList`, `subdistrictIds` and `rooms` work, also together with `order` and `page` |
| myhome | real_estate: site category = `real_estate_types` (1 to 6) | `GET https://www.myhome.ge/udzravi-qoneba/?page=N` -> `__NEXT_DATA__` (24) | `order_by=create_date&sequence=desc` (effect not confirmed) | (unverified) |
| autopapa | cars (one site category) | `GET https://autopapa.ge/ge/usd/search?order=date_desc&page=N&s[country_id]=2` (10, only cars in Georgia, prices in USD) | `order=date_desc` | One make (`s[brand_id][]`), one model of it (`s[model_id][]`), `s[year_from]` and `s[year_to]` (0 = any) were tried and work. More than one value is left to our own filter |
| gancxadebebi | electronics, general: site category = the path | `GET https://gancxadebebi.ge/ka/განცხადებები/{group}/{category}?page=N` (30, HTML) | default | None. Ads older than the reading window are not stored, and the reading ends at the page where they begin |

- Both newer sites are asked as `PersonalPriceReader/1.0`, 30 pages a day, 3 s pause. autopapa's robots.txt says `ai-train=no, use=reference`: its pages are never sent to an AI service.
- What a site never says is `IncompleteOn` in `CategoryCatalog`: autopapa the seller and some gearboxes, gancxadebebi subcategory, brand, model, storage, condition, seller and often the city.
- A filter without a working site parameter is simply not sent. The local match still applies. Coverage then counts pages of the wider result, and the UI shows those real numbers.
- ss.ge: only Georgian paths (robots.txt). myhome: only `/udzravi-qoneba*`. Never call the ss.ge or myhome APIs that need a token.
- ss.ge pages can carry `pageProps.rateLimited = true`. That page is stored and then the source is stopped, like after a 429.
- ss.ge sometimes has no total. Then `total_pages` is null and coverage shows pages without a percentage.

### 4.11 Site categories and the common tree

`Catalog/category-tree.json` holds the common tree (98 nodes). A node says its names, its **kind** (`cars`, `real_estate`, `parts`, `electronics`, `general`: which fields, grouping and costs apply), how hard the items are to move, extra words for the search and, where known, the site's ids. **A new kind of product is data:** a node in this file, or a category that a site brings. No code.

When `RefreshCatalogAsync` reads the category list of a site, each category gets its place in this order:
1. A row in `source_categories` exists: keep its place, update name, parent and `readable`.
2. Its name, trimmed and compared with `SearchText.Normalize`, equals a node's Georgian or English name or one of its `namesKa`, and the site has the kind of that node (`CategoryCatalog`). Car parts on mymarket are goods: they get a node of their own by the next rules, because the node `car-parts` needs part type and car, which only myparts gives.
3. Its parent has a place: a new node `{source}-{id}` below it, with the parent's kind and size, the site's name as the Georgian name, and the same name in Latin letters for the customer.
4. Otherwise the same below `other`.

`readable` is false for a category whose children are read, for rentals and for services. Nodes that a site brought are never deleted or renamed by the seeder.

**Without the list nothing but phones is read on mymarket**, so it is loaded at once when a site that has one is continued or switched on, and not only every week (section 5). Its path `/ka/categories` is (unverified). When it does not answer as expected, read page 1 of all mymarket (without `CatID`) once a day as a `Catalog` run and store its items. Every item names its categories from the top to the last one (`category_tree` with id and title), and they get their places by the same four rules. Do the same with the `category_tree` of every page that is read.

A listing gets the place of the site category it says it belongs to (mymarket: the last one of `category_tree`), else of the one it was read from. Without one, `CategoryTree.DefaultCode` decides (`ListingIngestor` does this already).

**The kind follows the place.** When a site category decides the place, `listing.category` is the kind of that node, also at every later sighting, and so are the `options` the listing teaches. The connector only guesses the kind from the main category (1064 and 6930 are electronics), and the common tree divides differently: phone cases, video games and perhaps fridges are goods there. A case stored as `electronics` in the node `phone-accessories` would be counted in the tree and missing on its page, in "Watch this" and in every group, because `SearchListings` needs both.

`ListingIngestor.Update` compares default places today, and that would put such a listing back to `electronics` at the next sighting. New rule: a sighting with a site category sets place and kind. One without keeps both, except real estate, whose place always follows its `propertyType`.

Titles, categories and attributes come from the sites. For goods, fill `brand`, `model`, `condition` and `size` when the site gives them as fields. Two are read from the title by Data, with tests: **size** (`205/55 R16`, `160x200`) where the site has no field, and **quantity** ("4 ცალი", "კომპლექტი 4", "4 шт", "set of 4"), always from the title. mymarket's own field `quantity` is not the number of pieces for the price: in the recorded answer one ad has 20 next to the price of one phone, and all others have 1. When the title does not say it, they stay null. Nothing is guessed.

### 4.12 Rotation: the slow reading of the whole market

`RotateAsync` reads at most one slice of 5 pages per usable marketplace and call. The worker calls it every 15 minutes when nothing else is due.

1. A source takes part when it is usable, `settings.rotationEnabled` is on, and `DailyPages.Free(..., Rotation, now)` is above 0 (4.1, point 8). The slice is at most that long.
2. Candidates: its `readable` categories whose node and all nodes above have `rotation_enabled`. Take the one with the oldest `last_read_at`, never read ones first.
3. If `newest_read_on` is not today and the slice has at least 2 pages, page 1 (newest first) is read first and the day is set. Then it continues from `next_page`. With a slice of one page it only continues, otherwise a low limit would never get past page 1.
4. At the end of the results: `next_page = 1`, `last_full_pass_at = now`. The next pass sets `pass_started_at`.
5. The slice is one `collection_runs` row of kind `Rotation` with `category_code`. Stop reasons: `PageCap` after the slice, `EndOfResults`, `DailyLimit`, `Blocked`, `Error`. After an error the position stays.

Everything read is stored as always. A rotation never marks a listing as missing or removed, because pages move while it reads for days. It reads only categories of things for sale, no rentals.

**Coverage** is calculated in one place, `CategoryCoverage.LoadAsync(db, tree, now, ct)` in Core (done, with tests). It returns all `CategoryNodeDto` with their `CategorySiteDto`. `GET /categories`, the live check estimate, the search and the product page take theirs from it and calculate nothing of it themselves, so a category is never "partly seen" on one page and "not yet" on the next. With 200,000 listings it takes 0.1 to 0.35 s, and about 0.2 s more for finding items that are posted more than once (that query was measured alone). It may be kept in memory until a job ends.

- `sites`: `tree.SourceCodes(node)`, also the stopped ones, and for a node with different kinds the sites of all of them. `health` as in Sources (`db.SourceHealthAsync`, used by `/sources` too).
- The numbers of a node add up its site categories (`ToRead`). `categoryKnown = false` when there is none.
- **`lastReadAt`: the newest successful reading of any kind** (rotation, watched product, sweep, live check) at or below the node. From `collection_runs`: at least one page, and status `Ok` or at least one item. The place of a run is its `category_code`, else that of its target, so the stored flats in Vake have their date. Therefore **every run that reads lists sets `category_code`** from now on. `source_categories.last_read_at` is only for the turn of the rotation.
- Counts: `listingCount` active and for sale, an item that is posted more than once counts once (`duplicate_key`), also when its copies are at different places. So the tile, the product page and "All listings" show the same number. `goodDealCount` and `checkFirstCount` are the sums of the products (7.4), so tree and product page agree.

`pagesCovered = next_page - 1`, or all pages right after a full pass. `percent = pagesCovered / totalPages`. `daysForFullPass = DailyPages.DaysForFullPass(source, limit, pages of the longest category, enabled readable categories of the source)`, and null when the site is stopped or the reading is switched off. It counts the pages the rotation really has, without the newest page that is read again, and without the leftovers of the evening, so it is the slowest case. With the low limits of today this is honest and long: 10 pages a day on ss.ge never cover 25,000 pages. The interface says so.

`CategoryNodeDto.sight`, including everything below the node: `notYet` without a stored listing. `visible` when a usable site has seen a listing here in the last 7 days and has read at least 80% of it, or finished a pass in the last 30 days. Otherwise `partly`.

### 4.13 Live check: "Check now"

**Estimate** (`EstimateAsync`, no request): the sites of the node from `CategoryCoverage`. Pages per site = `min(liveCheckMaxPages, pagesLeftToday)`, where `pagesLeftToday = DailyPages.Free(..., LiveCheck, now)`, so 4 a day on ss.ge (about 64 ads). 0 with a reason for a site that is `off`, `stopped`, has no known category for this (`categoryUnknown`, 4.10) or no page left (`dailyLimit`), in this order. `seconds = sum of pages x (pause x 1.25 + 2)`. `recent` = the newest finished check with the same category and `FocusFilters.Key` from the last 30 minutes.

**Start**: the API normalizes the choice (`Follows.Normalize`) and writes a `live_checks` row (`Queued`). With `keep = follow` **the API creates the target in the same request** (`Follows.AddAsync`, with the `alerts` and `refreshMinutes` of the request) and stores `focus_target_id`; the worker finds it there. A second start of the same choice while one is queued or running returns that one. When every site has 0 pages the answer is 409, no row and no target.

**Run** (`RunAsync`): one site after the other, newest first, with `FocusFilters.Similar(kind, filters)`: without price, seller and (except real estate) city, and one year wider. A market price needs the similar ones, not only the cheap ones.
- A run of kind `LiveCheck` per site category (`tree.ToRead`, 4.10). Several share the pages of the site: each gets `ceil(pages left / categories left)`, the largest first. After each page it saves the listings and `pages_read`, `listings_read`, `new_count`, `current_source`, so the page can show progress.
- Before each page it looks at `stop_requested`. Status: `Done`, `Stopped` by the customer, or `Failed` when no site gave a page or the app gave it up. `problem` says when one site did not give everything (`refused`, `rateLimited`, `dailyLimit`, `failed`) or why the app gave up: `appClosed` (closed during the check) or `readingOff` (started without reading). The page says what to do for these two, and with 0 pages read it never says "nothing that fits was found".
- A category ends at the end of its results, when its pages are used, or when its last 2 pages had nothing that passes `Similar`. All together never read more than `liveCheckMaxPages` on a site.
- **The same limits as all other reading**: pauses, daily limit, stop rules. It is only first in the queue.

**What is kept.** A listing the app already knows is stored as always and continues its history; `live_check_listings` points to it.
- `Once`: an unknown listing is kept in `live_check_listings.data` only. It never enters `listings`, `market_prices` or any other table. `expires_at` = start + 24 h. Then `DeleteExpiredAsync` deletes the check and its rows.
- `Follow`: unknown listings are ingested at once. The target exists since the start, see above.
- **Keep** (`KeepAsync`): stores the temporary listings with the time they were seen (`ToListing`, first snapshot, first version), points the rows to them, clears `expires_at`, creates the target. One transaction. Null when the results are gone.

Raw files of a check stay as for any run: they are scrubbed and hold no seller data.

### 4.14 Collecting evidence

`IEvidenceCollector.RefreshAsync` once a day. One `external_facts` row per answer. An answer without data is a row with empty `values`, so it is not asked again at once. The client and its limits are the same as for marketplaces.

| Source | Request | Key, values | When |
|---|---|---|---|
| NHTSA vPIC | `GET https://vpic.nhtsa.dot.gov/api/vehicles/DecodeVinValues/{first 11 characters}*?format=json`, seen working on 2026-12-03 | `vin:{11 characters}`: make, model, year, engine, body | Once per VIN, at most 20 a day: cars with a deal, a purchase, the verdict Buy or CheckFirst, and entered items |
| NHTSA recalls: **not built**, the service answered 403 (`research/external-evidence.md`) | `GET https://api.nhtsa.gov/recalls/recallsByVehicle?make=&model=&modelYear=` (unverified) | `recalls:{make}:{model}:{year}` lower case: count | Only for decoded US cars, again after 90 days |
| Geostat, seen working on 2026-12-03 | `GET https://www.geostat.ge/en/modules/categories/698/residential-property-price-index`, then the two XLSX files it links, as `PersonalPriceReader/1.0` | `rppi:tbilisi`, period `2026-Q3`: changeQuarterPct, changeYearPct | When there is none. Else from the first day after the **next** quarter, every 7 days until it is there. After a run without any answer on the next day |

- **Never send the serial part of a VIN.** `vin[..11]` is cut in one place, with a test on the request address.
- **Geostat** (`PriceIndex.cs`): the addresses of the files change with each release, so they are found by the headings of the page ("RPPI over the previous quarter", "RPPI over the same quarter of the previous year"), always on `www.geostat.ge`. In a file: the title names the base (so the two cannot be mixed up), years in row 3, quarters I to IV in row 4 without a gap, the row "Total" (flats and houses). The newest column with a number counts. It must be between 50 and 150, its quarter must be over, and both files must be about the same one. **Anything else fails the run and stores nothing.** The run is an error in Settings, Sites, and a message like any failed reading.
- Published numbers are final (technical manual of Geostat), so a stored quarter is not read again.
- Since 0.8 the same source also gives prices of goods in the whole country: [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), 21.9.
- Public Registry, maps.gov.ge, police, inspection and rs.ge are never called. They are links in the checklist.
- NBG needs nothing new: the rates are stored.

---

### 4.15 Save this page (v0.6)

> Built on 2026-12-03 as designed here, with the differences written into the text. Product flow and limits: `PRODUCT.md`, 3.7. Nobody looked at a site for it: what is known about the pages comes from `research/georgian-sites.md`, `research/new-sources.md`, the connectors and the fixtures. The rest is (unverified), and then the code says that it cannot read the page. It never guesses a price.

The user looks at a result page in their own browser and clicks the extension. The extension collects the listings that stand on that page, the app says what it would store, the user confirms. No request goes to the site, from the extension or from the app.

```
click -> page.js reads the open page once -> popup.js POST store=false -> app scrubs, checks, answers (nothing stored)
      -> the user looks, answers one question, presses Save -> POST store=true with the same items -> listings, snapshots, recompute
```

**The extension collects, the app decides.** The rules about prices are in C# only, and the preview is the same code in a transaction that is rolled back. So what is shown is what will be stored.

#### The extension

Folder `extension/`: `manifest.json`, `popup.html`, `popup.css`, `popup.js` (window, calls to the app, texts in English), `page.js` (reads the page). Plain JavaScript, no build, nothing loaded from elsewhere.

| Manifest | Value | Why |
|---|---|---|
| `manifest_version` | 3 | |
| `permissions` | `activeTab`, `scripting` | Access to one tab, only after the click, until the tab goes to another site |
| `host_permissions` | `http://127.0.0.1:5080/*` | The app, and nothing else |
| `action.default_popup` | `popup.html` | The click |
| `key` | Public key | Gives the unpacked extension the same id on every PC. The app knows this id |
| Not used | content scripts, background worker, `tabs`, `cookies`, `webRequest`, `storage`, site addresses | It cannot run by itself |

The key: create an RSA key pair of 2048 bits once, put the public key (SPKI, DER, base64, one line) into `key` and throw the private one away. The id is the first 16 bytes of the SHA-256 of the DER bytes as hex, each digit `0-f` written as `a-p`. A test compares the key with the id in `LocalOnly.cs`. That Chrome shows the same id is step 3 of the check below.

`popup.js` looks at the address of the tab first. Only `https` and the sites of the table below, with the same host or a name that ends with `.` + host. Elsewhere it says which sites work, and runs nothing. Then one `chrome.scripting.executeScript({ target: { tabId }, files: ['page.js'] })`: top frame, isolated world, once per opening of the window. Everything from a page and from the app is shown with `textContent`, never as HTML. A listing is called by `name`. When that is neither its title nor a home with its area, "Title on the site: ..." stands below it. Amounts are written as on the sites: `62,000 $`. Requests come from the window, not from the page, because a script in the page would send as the site.

#### How a page is read

Two ways, and each site has exactly one:

| Site | Way | Known | (unverified) |
|---|---|---|---|
| ss.ge | Data inside the page: `__NEXT_DATA__`, objects with `applicationId` and `price` | Seen, fixture | The visible card |
| myhome | The same, `id`, `dynamic_title` and `price` | Seen, fixture | The visible card |
| autopapa | JSON-LD, `item` with `url` and `name`, plus city, customs state, side of the wheel and paid place from `article.result[data-car-id]` | Seen, fixture with the card | |
| mymarket | `__NEXT_DATA__`, objects with `product_id` and `price` | The page has this data (research). The fields were seen in the API | That the page has the same fields as the API |
| myparts | `self.__next_f.push([1,"..."])`: read the text of the scripts, never run it. Join the strings, parse the lines `id:JSON`, take objects with `product_id` and `price` | The page has this data (research) | The same, and that it parses this way |
| myauto | Visible cards only | The address `/pr/{id}` as the connector builds it | That the site uses this address, and everything about the card |

**1. Find the cards, on every site.**
- Links whose path has the number of a listing: for sites with data a number that is an id in the data, or the address form that the connector builds; for myauto `/pr/{id}`. A link to another host does not count.
- The card is the highest element around the link that contains links to this one listing only. It never reaches `body` or `main`. One card per id, the first one.
- A card that is not visible (`checkVisibility()`, no size) does not count. The page is not scrolled, so what is not loaded is not saved.

**2. Read the amounts of a card** from its `innerText`, line by line: a number next to `₾`, `ლ`, `ლარი`, `GEL`, `$`, `USD`, `€` or `EUR`. Thousands are separated by a space (also a narrow or fixed one) or a comma, one or two digits after a point are the decimals. `38.000` and everything else that can be read in two ways gets `amount: null`. A litre is no lari: `1.8 ლ` is an engine, so `ლ` alone counts only after a number of at least 10 without decimals. `per` is `m2` when `მ²`, `m²`, `მ2`, `m2` or `კვ.მ` follows the amount directly, also at the start of the next line alone (not anywhere in the line: `60 მ² 38 000 $` is a price), and `time` when it has a word for a month or a day next to the amount (`თვე`, `თვეში`, `თვიურად`, `ყოველთვიურად`, `/თვ`, `month`, `/mo`, `დღეში`, `დღიურად`, `/დღე`, `per day`), also when that word stands alone on the next line. A card without a currency sign has no amount. A sign between two numbers (`5 $500`), a range and a negative number have `amount: null`.
   - A line with one amount is also a rate when a word in it begins with `თვე`, `თვიურ`, `დღიურ`, `კვირ`, `month` or `week` (`დღეს` is today, no rate), and so is an amount next to a line that has such a word and no number.
   - **Where only the card says the price (myauto)** the rule is the other way round: an amount is `null` unless all of this is true. It is strict on purpose, and a card that is left out has the reason `unclearPrice`.
     - Its line has nothing else but this and other amounts, and the word `ფასი` or `price` at the start. So `$12k`, `9 000 ₾-დან`, `350 ₾ x 48`, `ავანსი 500 $`, `12 000 $ დღეს` are `null`. An amount with `per` keeps its number, because it is never taken as the price.
     - The nearest line with letters before it is the title of the listing, has a number (`2016 წ.`, `150 000 კმ`), or has only words that we know are no label: fuel, gearbox, customs state, side of the wheel, `ფასი`, `price`. After any other line (`განბაჟება`, `ფასი შეთანხმებით`, also a city) it is `null`.
     - The lines directly before and after do not name another amount (`NOT_THE_PRICE`: customs, down payment, discount, instalments, `x 48`, `48 თვე`) and the next line is no `ათასი` or `-დან`.
     - No other currency sign stands on a line of its own on the card. `12 500`, `₾`, `$` is a switch, and the text does not say which one is on.
     - No number alone on the line before or after can be another price (with thousands separators, or 4 to 6 digits and no year), and it cannot be two numbers in one (`2 380 000 $` with spaces, 7 digits or more without). So a car for more than a million in this spelling is left out.

**3. What is sent.** For each listing its id, the amounts, and one of these:
- `data`: the object of the page, only with the fields of the connector (`Fields` in `Sites/*.cs`), copied by name. `title~` fields go through the same phone expression as `Scrubber.RedactPhones`. Also the part of the link that `_slug` comes from (`detailUrl`, `dynamic_slug`). For the seller type only `userInfo.userType` (ss.ge), `user_type.type` (myhome) and `shop_id` as `1` or null (mymarket) are added.
- `facts` (myauto): the title of the link (first line, up to 120 characters, phones removed), and only from lines that are completely such a value: year (`2016`, `2016 წ.`, `2016 წელი`), mileage (`150 000 კმ`), engine (`1.8 ლ`, or `1.8` before a fuel word; a number alone can be the stars of a seller), fuel, gearbox, customs state and side of the wheel by the words of `AutoPapaConnector` and `CategoryCatalog`. A fact counts when the card has exactly one value for it. **Other text of the card never leaves the page**, because names, phones and descriptions can stand there.

**Old data after navigation.** These sites can change the list without loading the page again, and then the data inside the page is still the one of the first load. That is why the visible cards lead: an object of the data is used only when its id has a visible card **and** its price stands on that card. Everything else is `reload`: "Press F5 and click again". The user reloads, not the extension.

**An old tab.** The data and the cards of a tab that was opened yesterday are equally old and agree with each other. So `page.js` also gives the age of the page (`Date.now() - performance.timeOrigin`), and the window sends nothing when it is more than 30 minutes: "This page is old. Press F5". This is the time since the page was loaded, not since the list last changed. A page that the browser shows again from its cache, for example after a restart, can still be old although it counts as new (unverified).

**When nothing was recognised**, the window says so and stores nothing. It also shows the most frequent forms of the links of the page (the first three parts of the path, digits as `#`, short words of plain letters as they are, everything else as `*`), so that the user can tell us what the site looks like. This is not sent anywhere.

#### How the app accepts it

`POST /api/page-imports`, in `Endpoints/PageImportEndpoints.cs`. DTOs in `Dtos/PageImportDtos.cs` and `types.ts`:

| `PageImportInputDto` | |
|---|---|
| `url` | Address of the page without the part after `#`. Only for the site and for "sorted by price". Not stored, not logged |
| `store` | false: answer only |
| `pricePage` | The user's answer: was this page sorted or filtered by price or discount. Null is allowed for `store: false`, and when the app detected it |
| `items` | In the order of the page: `id`, `shown: [{ amount, currency, per }]`, and `data` (object) or `facts` or neither (a card without data) |

| `PageImportDto` | |
|---|---|
| `sourceCode`, `stored` | |
| `listings` | `id` (its page in the app, null when not stored), `externalId`, `name` (English), `title` (as on the site), price, currency, and `new`, `changed` (with the old price) or `unchanged` |
| `skipped` | Number per reason: `reload`, `notInList`, `noPrice`, `severalPrices`, `unclearPrice`, `rate`, `notForSale`, `unknownModel`, `otherLanguage` (the app reads the sites in Georgian; "Tbilisi" would be another city), `unreadable` |
| `pricePage`, `pricePageDetected` | Detected: the customer cannot say no |
| `listings[].counts` | As it is stored now, so in the first look as before the save: does this listing count for the normal price, and `savedAt`, the user's save that made it so (null: the app read it) |

`POST /api/page-imports/take-back` with `url` and `items: [{ id, savedAt }]` (1 to 200) is the action "I answered wrong", see below. It answers with the new `counts`.

**Who may send** (`LocalOnly.cs`):

| Request | Origin | Answer |
|---|---|---|
| `POST /api/page-imports` | `chrome-extension://<our id>` | allowed |
| `POST /api/page-imports` | anything else, also none and the app itself | 403 |
| every other change | our extension | 403, as for every foreign origin |

A web page or another extension cannot choose its `Origin` in a normal request. There is still no CORS header and no answer to a preflight: the window of an extension with the address in `host_permissions` needs none. Seen in Chrome 158 on 2026-12-03 with a copy of the extension, a page made from a fixture and a small local server instead of the app: the id was right, `Origin` was the extension, no preflight and no cookie was sent, and the page itself asked for nothing after the click. The check is against other websites and extensions, not against programs that run on this PC: they can read the database anyway.

**Everything in the body is hostile**, also from our own extension, because a page decides what it reads:
- Body up to 512 KB (`RequestSizeLimit`, tested with a real server as in `HostTests`), up to 200 items, up to 10 amounts per item, JSON depth up to 16, ids `^\d{1,20}$`, texts up to 300 characters. Larger or wrong: 413 or 400, nothing stored.
- The host of `url` decides the source and so the connector, with a fixed list. No address of the body is ever opened. Links are built by the connector from the id and the checked slug. The link of autopapa comes from the data: it must start with `https://autopapa.ge/`, otherwise `unreadable`.
- `data` goes through the `Scrub` of the connector again (allow-list, phones, slug, seller type), then through `Normalize`. For this `ISiteConnector` has `JsonObject? ReadPageItem(JsonObject source)`, null for sites without this way. `_sellerType` and `_slug` of the body are dropped by the allow-list.
- Codes in `facts` must be values of `CategoryCatalog`. Year 1950 to next year, mileage 0 to 2,000,000, engine 0.1 to 10.
- Nothing of the body is logged, also not in errors.

**The price of one listing** (`PageImporter` in Collectors, the rules as pure functions):
1. A site with data, but the card has none: `notInList` when another listing of the page fits (ss.ge shows 5 advertisements that are not in its data, seen on 2026-12-03), else `reload`.
2. With `data`: the price from `Normalize` must be **the lowest** of the shown amounts of its currency, without `m2` and `time`. Same currency: equal after rounding to whole units. If the card shows only another currency: within 3% of the amount at today's NBG rate, because the sites convert themselves. Otherwise `reload`, and `noPrice` when the data has no price either. Why the lowest: the data can be from before a discount, and the card then shows the old price crossed out beside the new one. A card with another small amount is left out, also after F5.
3. myauto, without `data`: exactly one amount without `m2`. None: `noPrice`. Any `amount: null`: `unclearPrice`. Any `time`: `rate`. Two different ones: `severalPrices`, also an old and a new one, and GEL and USD next to each other.
4. With data that does not say "for sale": `notForSale`, not stored. Rentals help nobody here. A myauto card cannot say it: the window says "Save only things that are for sale", and a card with a word for renting has `rate`.

**myauto cards**: make and model come from the title. Take away a known make (`MyAutoData.Makes`) at the start and the year; what is left must be **exactly** a known model of this make (stored `catalog_options` of cars, `AutoPapaData`), compared with `SearchText.Normalize`. "Prius Plus" is not taken for "Prius": `unknownModel`. The stored title is make, model and year, as the connector writes it, and no text of the ad. The year must be known from the title or the facts, and the same in both, else `unreadable`.

#### Into the history

`PageImporter` runs in the request, not in the worker: it waits for no site.
1. `RateTable` of today. Without a rate: 409 "no exchange rate".
2. The part of `PageReader.FetchAsync` after the raw file (normalize, learn categories, place) becomes a method that both use. Then `PageReader.AddAsync`, so `ListingIngestor` stays the only place that writes listings, versions and snapshots. `store: false`: the same inside a transaction that is rolled back.
3. Identity is source and external id, as always: the second save gives a `Change` snapshot for another price, a `Heartbeat` after 24 hours, otherwise only a new `last_seen`.
4. Cards say less than the API. **Before `AddAsync`, what a myauto card does not say is taken from the stored listing** (VIN, facts, seller, city, deal type, dates, views, estimate, promoted), so a save never empties a field and makes no false version. When the card shows another currency than the stored one and the amounts are within 3% of each other, the stored price and currency stay: the customer only switched the display.
5. One row in `collection_runs`: new kind `Import` (text, no migration), status `Ok`, items, new, changed, **`pages_fetched = 0`**. So `source_usage`, coverage, `LastReadAt` and `sweep_states` do not move. `SourceHealthAsync`, `SourceDto.lastRun` and its last success leave this kind out: a save says nothing about whether the app may read the site. No raw file.
6. `blocked_at`, pauses and limits are neither read nor written. Never `MarkRemoved`, never a missed sweep.
7. After the save a `Recompute` job for each kind that was touched, also when the app runs without reading sites. It evaluates the watched products as after a reading, so a find can give an alert.
8. Two saves at once, or a save during a reading: the unique index decides, 409 "Try again".

**Migrations `SavedPages` and `SavedPagesTakeBack`**, three columns of `listings`, nothing else:

| Column | Meaning | Old rows |
|---|---|---|
| `saved_at` | Last time the user's own save showed it. Equal to `last_seen`: the user saw it last, not the app | null |
| `market_seen_at` | Last time it was seen in a list that was **not** chosen by price | `last_seen` |
| `market_seen_before` | List of what `market_seen_at` was before each of the user's own saves since the app last saw it. For "I answered wrong" | empty |

`ListingSummaryDto.savedAt` (only when the user saw it last), `CategorySiteDto.savedAt` and `SourceDto.savedAt` (the newest of the listings there). Text: "You saved it on 3 December, 21:10" instead of "last seen". A stopped site stays "stopped", with "You last saved a page from it yesterday, 21:10" behind it.

#### A page that was sorted or filtered by price

Twenty phones from "cheapest first" are not the normal price. With "most expensive first" every ordinary phone would look like a good deal, and that costs money. So:
- **Listings of such a page are judged, but they do not make the normal price.** `market_seen_at` is not touched. `FamilyMarket` takes as comparables what has `market_seen_at` (not `last_seen`) within the window of 7.2. It is a date and no mark, because otherwise repeated saves of the cheapest ones would keep only these in the window while all others leave it.
- All other sightings (collecting, live check, direct check, saves of ordinary pages) set both dates. Set it also for listings that exist only in memory: `TemporaryListing.ToListing`, own prices, samples in tests.
- The user is asked before saving: **"Did you sort or filter this page by price or discount?"** Nothing is preselected, and Save waits for the answer.
- It is **detected**, and then not asked, when the address says it (a parameter whose name contains `price` and has a value, or a sort parameter whose value contains `price`; `SortID` or `SortOrder` with 3 or 4, as in the research, and the same for `discount` and `SortID` 7), or when the prices of the page go up or down: at least 5 neighbours with different prices, and 80% of them in one direction. The second works without knowing the address of any site. For random prices it happens seldom and on short pages only (about 1 in 40 for 8 listings), and then a save only helps less.
- What stays: the first page has more paid ads than the rest, as for every collected page. The limits of 7.2 (12 similar ones, spread, outliers) and 7.3 (too cheap) are unchanged.
- After such a save the window says: "We will say which of them are cheap. They do not change the normal price. For that, also save a page that is not sorted by price." When some of the listings count from before, it says how many instead.
- **A wrong "No" can be taken back**, in the window after the save ("I answered wrong: it was sorted or filtered by price"). When the window is closed: save a page with these listings again and say "Yes", then the window offers it for the earlier saves. It puts `market_seen_at` of exactly the listings of that save back to the value before (one step of `market_seen_before`, only when `market_seen_at` is still that save), and calculates the whole kind again (`Valuation` job, because `Recompute` looks only at what was seen since). Listings, prices and history stay. When the same listings were saved twice as an ordinary page, the older save still counts after that. The window then says how many do, asks whether that page was sorted too, and has a button for it. It never takes the older save back alone: that answer can have been right. Not corrected: daily prices of earlier days, and alerts that were already sent.
- "Yes" alone takes nothing back, because the same listing can have been on an ordinary page before, and then it counts rightly.

**Missing facts keep the doubt rules.** No mileage: `UnknownMileage`. No engine, gearbox or customs state: the group "not said", low confidence, `DetailNotSaid`. No fuel: no group, "cannot be compared". ss.ge flats without building status: as today. One addition to 7.3: **a stored myauto car whose side of the wheel is not said** has `WheelNotSaid`, because "not said = left" was safe only as long as the connectors refused such cars. Cars with the wheel on the right cost less and would look like deals. Every sentence with an amount then begins with "Only if the wheel is on the left", also in alerts. `RuleVersion` becomes 4; no listing that is stored today changes by it.

#### Check it on one real page

With ss.ge flats, because its data is known best. A person does this; no agent opens the site.
1. Start the app. It must show the old listings, and "Save a page" must open.
2. Read the terms of the site. "Save a page" has the links. If they forbid it, stop here.
3. `chrome://extensions`, switch on "Developer mode", "Load unpacked", choose the folder `extension` of the project. The id on the card must be the one that "Save a page" shows. The details may name no site but this PC (127.0.0.1).
4. Open a result page of flats for sale, newest first, as always. Press F5. Click the extension.
5. Compare: the number of listings with the ads on the page, and **title, price and currency of five listings** with what you see. Nothing is stored yet: the number of listings of ss.ge in Settings, Sites is the same.
6. Answer the question with "No", press "Save". The window says how many are new. Open the listings in the app: five of them have the right price, area, floor and district, and "You saved it on ...". After some seconds they have advice or an honest reason why not.
7. Click again on the same page and save: 0 new, 0 changed, no second entry in the price history.
8. Change the search on the page without F5 and click: the window must ask for F5 or show the listings of the new search, never those of the old one. Sort by price: it must say by itself that the page is sorted by price.
9. Settings, Sites: ss.ge is still stopped, and the pages used today have not changed.
10. Then one page of each other site, steps 2 and 4 to 6. "We could not read this page" is an honest result there: note the forms of the links that the window shows. **A wrong price is not**: do not save, and report it.

## 5. Worker

One `BackgroundService` in `GeDeals.Api`, one job at a time, one DI scope per job. It looks for work every 30 s, and at once when something is queued. It always runs. With `Worker:Enabled = false` (`start.ps1 -NoCollect`, tests) it leaves out every job that calls a site, and still calculates and saves the daily backup. Order when several are due:

| Job | Due | Then |
|---|---|---|
| Backup | Before migrations at start, and once per Tbilisi day (5.1) | |
| Rates | At start when today's rate was not checked, then every 6 h. After a failure every 15 min | |
| Live check | A row `Queued` in `live_checks`, oldest first | Recompute of the touched groups when known or followed listings changed. `Evaluate` of the new target |
| Catalog refresh | At every start when the last one is older than a day, then weekly. At once when a site with a category list was continued or switched on (4.11) | When a site refused: a blocked run of kind `Catalog`, and `CheckHealthAsync` |
| Manual run and recompute from the UI | When queued. The same target and kind is queued only once. "Run now" reads with `atOnce` | as below. Changed costs or settings recompute **everything** of the category |
| Focus run | Active target, `last_focus_run_at` + `refresh_minutes` passed, **and a focus page is free now** on one of its usable sites. The one that waits longest first | `RecomputeAsync(category, everything: false)`, `EvaluateAsync` for every active target of that category, `CheckHealthAsync(runIds)` |
| Sweep | Active target not swept on this Tbilisi day, and a sweep page is free. Oldest `last_sweep_at` first | same |
| Direct checks | Once a day, where a page for them is free | recompute affected categories |
| Daily valuation | At every start, then the first tick of a new Tbilisi day. `RecomputeAsync(null, everything: true)` | evaluate all active targets |
| Evidence | Once a day | |
| Rotation | 15 minutes after the last one, and a rotation page is free | recompute affected categories once an hour at most |
| Expired live checks | Every hour | |

- The table is the order of priority. Watched products come before the rotation, but each has its own part of the day, so the rotation still advances every day.
- **A job without a free page is not due**, and neither is one whose usable sites have no known category for it (`categoryUnknown`). Otherwise it would start, read nothing and set its time. `FocusTargetDto.nextFocusRunAt` = the later of the interval and the earliest `DailyPages.NextFocusPage` of its usable sites, so the app never promises a look that will not happen.
- **A live check does not wait.** When one is queued while a focus run, sweep, direct check, rotation or evidence job runs, that job is cancelled through a linked token. The page in work is finished or dropped, saved pages stay, its run is `Interrupted`, and a focus run or sweep is queued again after the check. A product that is followed while its check waits or runs is evaluated after the check. Calculations and backups are not cancelled.
- A source that is off or stopped is skipped. A target without a usable source is not due. Reading waits until there is an exchange rate, because no price can be stored without one.
- **First calculation.** After migrations and seeding, before the port opens, `Program.cs` calls `RecomputeAsync(null, everything: true)` when there are listings and not one row in `listing_valuations`. That is the case after the upgrade to v0.5. It calls no site and does not need the worker, so it also happens with `start.ps1 -NoCollect`, where nothing else would ever calculate. When it fails, the error is logged and the app opens without verdicts.
- The worker starts only when port 5080 is open. A second copy of the app stops there and calls no site.
- Due times come from the database, so a restart continues where it stopped. Limits are counted there too. At start, runs left `Running` are set to `Interrupted`, and live checks left `Running` are `Queued` again when younger than an hour, else `Failed` with `appClosed`. A start without reading sets waiting and running checks to `Failed` with `readingOff`, because nobody would ever do them.
- `last_focus_run_at` and `last_sweep_at` are set when the run **starts**. A failing site is therefore retried at the next interval, not in a loop.
- An exception in a job is logged and the worker goes on.
- `StatusDto.runningJob`: `focus:3`, `sweep:3`, `livecheck:7`, `rotation`, `backup`, `evidence` and so on.
- Shutdown cancels the running job. Pages already saved stay.

### 5.1 Backup

- `pg_dump -Fc` (from `ge-deal-tools/postgres`, password through the environment of that process only) into `ProjectPaths.DailyBackups` = `C:/Users/giorg/ge-deal-tools/backups/daily`. A database with another name than `ge_deals` gets its own subfolder there. First `ge_deals-yyyy-MM-dd.dump.tmp`, renamed when the program ended with 0.
- Keep the last 14, plus the first one of every month. Delete only files in that folder whose name matches `ge_deals-yyyy-MM-dd.dump`. **Nothing else in `backups/` is ever touched**, above all not `before-product-review`.
- One more before the app applies pending migrations at start. When that backup fails, the app does not migrate and does not start, and says why.
- A failed daily backup is a health alert (`code = failed`) and is tried again after an hour.
- `StatusDto.lastBackupAt` = time of the newest finished file. Null when there is none, and the interface says that.
- Tests use a temp folder and a `ge_deals_test_*` database. `README.md` says how to restore one.

---

## 6. Raw numbers and their limits

- Prices are **asking** prices. Removed is not sold.
- History starts on the day of the first run. Until `minHistoryDays` (14) of history exist, resale time and trend have state `collecting` and the UI shows "Collecting data", never 0 or a guess. Where a removal cannot be noticed (4.9) the UI shows no day counter, because it would never end.
- With fewer than `minComparables` (12) similar ones, or when their prices are too different, the answer is "not enough data" with the reason, and there is no recommendation.

---

## 7. Valuation and advisor (rule version 4)

The promise: **better no deal today than one we cannot stand behind.** The old rules called 85 of 239 flats "worth buying", with profits up to 748,694 GEL, all from mixed groups, without costs and with low confidence. `RuleVersion = 4` in `advice_history` (3 since 2026-12-03: the size rule, the two spread checks and the maximum of `Skip` below).

Pure functions do the work in memory and are tested without a database. `RecomputeAsync(category, everything)`:
- `everything = false` after a reading. It does not read the whole category again after every page: it finds the families with a listing seen, changed or removed since their last calculation, and recomputes only those, in batches, without change tracking.
- `everything = true` for changed costs, changed settings and once a day. After new costs no listing has changed, but every maximum, profit, list and alert has. The customer sees them everywhere within seconds. 

It writes groups, products, today's `market_prices`, `listing_valuations` and `advice_history`.

### 7.1 Groups

`Key = FamilyKey + Ordinal`. Text parts are trimmed and lower-cased. A missing part that is not required is its own value. Listings without a required part or not for sale have no group and the verdict `NotValued`, for goods with `NotEnoughReason = NotAlike`. The same for a listing whose place is a node with different kinds below it (`CategoryTree.IsMixed`, see 7.6): what it is, is not known.

| Kind | Required | Family | Ordinal |
|---|---|---|---|
| cars | make, model, year, fuel | make, model, fuel, engine (0.1 l), gearbox, customs cleared, side of the steering wheel (not said = left) | year |
| real_estate | type, city, district, area; rooms and **floor** for flats | type, city, district, rooms, **floor class** | m² band: 0, 40, 60, 80, 100, 130, 170+. Land: 0, 300, 600, 1000, 2000+ |
| electronics | brand, model, condition | leaf node, brand, model, storage, condition, quantity | none |
| parts | part type, car make, car model | part type, make, model, condition, quantity | none |
| general A | brand, model | leaf node, brand, model, condition, quantity, size | none |
| general B | see below | leaf node, condition, quantity, title signature. `AlikeByTitle` | none |

- **Floor class** of a flat: `low` in a building of up to 3 floors, else `first` on floor 1 or below, else `normal`. Flats without a floor are project ads of developers: no group. (Splitting by the height of the building was tried on the stored flats and did not make the price error smaller, so it is not done.)
- **General B**, for goods without a model: the title in Latin letters, split into words. The signature is the sorted set of all words with digits (measures, model numbers; letters and digits only) and all words that are a known brand of that node: from `brand` of its listings, and from `names` of the node in `category-tree.json` with all spellings (`CategorySeed.Flatten()`), so that "მიშლენი 205/55 R16" and "Michelin 205/55 R16" are one kind before any brand is stored. It needs **at least one of each**. "Michelin 205/55 R16" has a group, "good chair" has none. Such a group is never more than `CheckFirst`.
- A title that says the item is broken, damaged, locked, a copy, for parts, only a box, or wanted has no group. The words in three languages are in `Grouping.cs` (`NotTheThing`), with more of them for cars and devices. The condition `for_parts` has no group either.
- **A detail that decides the price and is not said** (`Grouping.DetailNotSaid`): engine, gearbox or customs status of a car, storage of a phone, tablet or laptop, condition of a part, condition of goods, pieces and full size of tires and rims. Such ads are a group of their own, never above low confidence, and carry the doubt `DetailNotSaid`.
- A size counts only when it is complete ("205/55 R16", also written 205/55/16 or 205 55 16). Other numbers of the title are words of the signature.
- **Quantity**: a missing one is 1, because an ad for a chair does not say "1 chair". Only in the nodes `tires` and `rims` and below them it is a value of its own, "pieces not said", which agrees with no number: there one and a set of four are both usual, and their prices differ four times.
- An area under 1 m² or over 10,000,000 m² is a typing error and gives no group.

**Duplicates** (`duplicate_key`): cars `vin:` + upper-case VIN when it has 17 characters and is not a placeholder. Real estate: type, city, district, rooms, area, floor, total floors, only when all are known; inside one key, items whose price differs by more than 10% from the cheapest are different items. Phones of a shop: site, city, title, price. Parts and goods: site, city, title, condition, price. Comparables count each item once (the most recently seen). Lists show the cheapest with `copies`.

### 7.2 Normal price of a group

Comparables of one listing = listings of the group that are `Sale`, have a price, and were last seen in the last `comparableWindowDays` (30) in a list that was not chosen by price (`market_seen_at`, 4.15), active or removed, one per item, **without the listing itself and its copies**.

1. Cars with a known mileage: only those within ±30% of it. Comparables without mileage do not count then.
2. Real estate with a known building status: when at least `minComparables` have the same one, only those count. Otherwise those known to be different are left out.
3. Fewer than `minComparables` (12): add the groups of the same family with ordinal ±1 (`Basis = Adjacent`). Still fewer: `TooFew`.
   **Homes and land: a neighbour counts only when its area is within 20% of the judged one** (`FamilyMarket.AreaRange`; for the group as a whole: of its median area). In the last band, which has no upper end, this is also true inside the group. Otherwise a flat of 230 m² was "40% cheaper" than flats of 130 m². 20% and not 30%, because with 30% a flat of 180 m² was still compared with the wrong ones; tried on the 239 stored flats.
4. Take the median, drop prices under 35% or over 300% of it, check the minimum again. Then P25, median, P75 (linear interpolation).
5. Spread = (P75 - P25) / median. Above 0.40: `TooDifferent`, no price. It must also hold **together with the judged listing** (`WithItself`), and when a listing is compared with its whole kind, the kind itself must have a price. Otherwise the cheapest of a mixed kind was judged by the others, and the page of the kind said at the same time that there is no normal price. A closer choice (same building status, similar mileage) may still give one.
6. Real estate does all this per m².

The stored row of the group does the same for the group as a whole, without steps 1 and 2. A row in `market_prices` is written when there is a median, and once (with nulls) on the day a group loses it. A group that all its listings left on a day with a price keeps this price and gets the empty row on the next day, so new grouping rules do not delete the prices of the upgrade day.

**Days on market** = median of `gone - (site_posted_date ?? first_seen)` over members removed in the last 90 days. `gone` is the middle between `last_seen` and `removed_at`; more than 30 days between them: left out. Leave out listings first seen in the first 3 days of collecting that source and kind, unless the site gives a posted date. Reposted items do not count as removed. State `collecting` before `minHistoryDays`, `notEnoughData` under `minRemovedForResaleTime` (5) removals.

**Trend** = latest median against the stored median closest to 30 days earlier (the oldest when history is 14-30 days), same basis only. Real estate in **USD per m²**, the others in GEL.

**Confidence.** History = days since the first sighting in the group's family.

| Level | Comparables | Spread | Basis | History | Factor |
|---|---|---|---|---|---|
| High | 30+ | up to 0.25 | exact | 30+ days | 1.0 |
| Medium | 15+ | up to 0.40 | exact, or neighbours on both sides | any | 0.8 |
| Low | 12+ | up to 0.40 | any | any | 0.6 |

Medium needs no history, so that a live check can give an answer. Families where a deciding detail is not said (7.1) are never above Low.

### 7.3 One listing

```
median, p25, p75  of its comparables          real estate: per m2 x its area
resale     = p25 x (1 - negotiationPct)       the careful price, from the cheaper quarter
below      = 1 - asking / median
fixed      = sum(fixed items) + sum(perM2 items) x area        0 while costs are not set. perM2 and land: see below
limit      = min( (resale x (1 - sellPct) - fixed - minProfit) / (1 + buyPct),
                  (resale x (1 - sellPct) - fixed) / (1 + buyPct + marginPct) )
maxBuy     = min(asking, roundDown(limit))
firstOffer = roundDown(maxBuy x (1 - offerPct))
room       = resale - asking
costs      = fixed + buyPct x asking + sellPct x resale
net        = resale - asking - costs          only when costs are set
roi        = net / (asking + costs)
```

- `marginPct` (10%) must always be left. It is the least profit, and it stands for the costs while they are not set. `minProfitGel` null counts as 0.
- **There is one maximum**, the same in every sentence, figure, list and alert. It is never above the asking price.
- `offerPct`: 5. From 30 days online or one price drop 10, from 90 days or two drops 15. `firstOfferPct` (5) is the smallest one. The reason is sent (`priceDropCount`).
- Rounding down: to 1 below 100 GEL, 10 below 5,000, 50 below 50,000, else 100. An asking price that is at or under the limit is not rounded.
- **A saved cost per m² never counts for land.** There is one saved profile for all real estate, and 500 GEL per m² for the repair of a flat would be 300,000 GEL on a plot of 600 m². A cost per m² that was entered for this one plot does count.
- Cost items with a `sellSourceCode` count only when it is the site suggested for selling (the first channel), without a channel the listing's own.

**Doubts.** `MixedBuildings` (real estate: what decides the price is not known): a flat, house or cottage whose building status is unknown, or that has a comparable with another or an unknown one; **land, commercial property and hotels always**, also from myhome with a building status, because our data never says what may be built on a plot, or if a shop is a bare frame or finished. `UnknownMileage`. `AlikeByTitle`: goods without a model, compared by the words of their titles. `DetailNotSaid`: the ad does not say a detail that decides the price (7.1). `OldAd`: older than `oldAdDays` (90), from the posted date where known, without a price drop in the last 30 days. `MaybeGone`: not seen for more than `directCheckAfterDays` (3). `CustomsNotCleared` is a fact, not a doubt: such cars have their own group.

`WheelNotSaid`: a saved car of myauto without the side of the wheel (4.15). For cars the interface names what `DetailNotSaid` is about (customs, engine, gearbox), also when that leaves too few similar ones.

**Proven** = confidence at least Medium and no doubt.

**Too cheap to be true** (warning `SuspiciousPrice`):
```
belowAtMax = 100 x (1 - limit / median)              how far below the others the most you can pay is
tooCheap   = real estate:  suspiciousBelowPct (30)
             all others:   max( suspiciousBelowPct, min( 45, belowAtMax + 5 ) )
suspicious = below >= tooCheap  and  asking < p25
```
A fixed 30% would switch good deals off as soon as honest costs are entered. `Buy` starts at `belowAtMax`, and that grows with the costs and the spread: in a normal group with spread 0.20 it is 22% without costs, 26% with costs of 5% of the price and 31% with 10%. So the limit moves with it, and there are always at least 5 points where something can be a good deal, as long as costs, margin and minimum profit leave room below 45%. **Above 45% nothing is ever a good deal**, whatever the costs. Property keeps 30%: so large a gap between flats is nearly always a difference we cannot see, and costs above 5-9% of the price (a repair) are a project and not a bargain.

| Group, log-normal | Costs 0 | 5% | 10% | 15% | 20% |
|---|---|---|---|---|---|
| Spread 0.10: Buy from, too cheap from | 17.8, 30 | 22.4, 30 | 26.9, 31.9 | 31.5, 36.5 | 36.0, 41.0 |
| 0.20 | 21.8, 30 | 26.4, 31.4 | 30.9, 35.9 | 35.5, 40.5 | 40.0, 45 |
| 0.30 | 25.6, 30.6 | 30.2, 35.2 | 34.7, 39.7 | 39.3, 44.3 | 43.8, 45 |
| 0.38 | 28.5, 33.5 | 33.0, 38.0 | 37.6, 42.6 | 42.1, 45 | none |

Why not simply 1.5 to 2 times the spread: tried on 1,000 groups of random prices per case, where by definition nothing is a bargain. Without costs that rule calls 6-9% of wide groups (spread 0.25-0.40) good deals, this one 3-5%, the fixed 30% 2-5%. Over mixed spreads: 6.3-6.8%, 4.3%, 3.6%.

**Verdict** (first match wins) and what is sent with it. Everything not named is null:

| Verdict | When | Market price, low, high, below | Max, first offer | Resale, room, net, total, roi, score |
|---|---|---|---|---|
| `NotValued` | No group | | | |
| `NoPrice` | For sale without an asking price, with or without a group | | | |
| `NotEnoughData` | `TooFew` or `TooDifferent` | | | |
| `CheckFirst` | below ≥ `tooCheap`: warning `SuspiciousPrice` | yes | | |
| `Buy` | asking ≤ limit and proven | yes | yes | yes |
| `CheckFirst` | asking ≤ limit, not proven | yes | when confidence ≥ Medium | |
| `Negotiate` | limit ≥ 90% of asking | yes | when confidence ≥ Medium | |
| `Skip` | Otherwise. The customer reads "normal" or "expensive" from the range, or "not worth it after your costs" | yes | only the maximum, `roundDown(limit)`, when confidence ≥ Medium or with own prices. Null when costs are higher than what it brings | |

The costs of the plan are listed for every verdict with a market price, at the maximum, or at the asking price when there is none. `BuyPlanDto.fromNeighbours` says how many of the similar ones are from neighbouring groups.

So a flat from ss.ge, which never says the condition of the building, is at best "cheap, check it first", and **no profit is shown for it**. `suggestedListPriceGel` and `expectedNetGel` of the plan are sent only with a resale price, so only for `Buy` (and for own prices as in 7.8). The others still show what similar ones ask in each place. The same is true for every plot, shop and hotel from any site. Expected on the data of today: 0 `Buy`.

**Score** = 100 x RoiFactor x SpeedFactor x ConfidenceFactor, only with `Buy` and only for the order. RoiFactor = clamp(r / 0.20, 0, 1), where r is `roi`, or `room / asking - marginPct` while costs are not set. SpeedFactor: up to 14 days 1.0, from 90 days 0.5, linear between, unknown 0.75. Ties: more comparables, then the newer ad. Never the GEL amount.

**Other warnings**: `SlowSeller` days > 60 · `FallingPrices` trend ≤ -5% · `FewComparables` < 15 · `CostsNotSet` · `FirstFloor`, `LastFloor` for flats.

**Position** for the first line of every listing ("12% below 26 similar ones. Similar ones ask 355,000-470,000 GEL"): the web app takes it from `comparables`, `marketLow`, `marketHigh` and `below` of the valuation.

**Worked example (use it as a test).** Car, median 20,000, P25 18,500, P75 22,500, so spread 0.20; 38 comparables, 24 days on market; negotiation 5%, fixed costs 800, margin 10%, no minimum profit; asking 14,800, online for 10 days.

| Value | Result |
|---|---|
| resale | 17,575 |
| limit | min(16,775, 15,250) = 15,250 |
| maxBuy, firstOffer | 14,800 and 14,060 rounded down to 14,050 |
| room, net, total cost | 2,775, 1,975, 15,600 |
| below, roi | 26%, 12.66% |
| factors | 0.6330, 0.9342, 0.8 (Medium) |
| score, verdict | 47.31, `Buy` |

The same car at 16,500: limit 15,250 is at least 90% of it: `Negotiate`, maxBuy 15,250, firstOffer 14,450. `belowAtMax` is 23.75, so `tooCheap` is 30. At 13,900 it is 30.5% below: `CheckFirst`, no amounts. With unknown mileage at 14,800: `CheckFirst`, maxBuy 14,800, no profit. Without costs set: limit 15,950, net null, room 2,775, r = 0.0875.

**Second example, where costs matter (also a test).** A washing machine, not a car: median 500, P25 452.50, P75 552.50 (spread 0.20), 20 comparables, exact group, days on market unknown; delivery 50. Resale 429.88, limit min(379.88, 345.34) = 345.34, so `belowAtMax` 30.93 and `tooCheap` 35.93. At 340 it is 32% below: `Buy`, net 39.88, total cost 390, roi 10.22%. At 320 it is 36% below: `CheckFirst` with `SuspiciousPrice`. With the fixed 30% no price at all would have been a good deal.

**`advice_history`**: a row when the verdict or the confidence differs from the last row, or the asking or market price moved by 1% or more.

**Where to sell, where to buy.** Channels = source + city (+ seller type for buying) with at least 3 comparables, exact group only. Selling: highest `expectedNetGel = P25 x (1 - negotiation) - selling costs there` first. Real estate: one channel per site. Project ads never count. The interface shows a table from two channels on, else one sentence.

### 7.4 Products

A **product** is what a customer names. Every group belongs to one, and recompute keeps it up to date.

| Kind | Key and `filters` | Name |
|---|---|---|
| cars | `make`, `model` | Toyota Prius |
| real_estate | `propertyType`, `city`, `district` (category code = the type's node) | Flats, ვაკე, თბილისი |
| electronics | `brand`, `model` (category code = the leaf node) | Apple iPhone 13 |
| parts | `partType`, `make`, `model` | ფარი, Toyota Prius |
| general | leaf node, and `brand` when the listing has one | Tires, Michelin |

`active_count` counts the active items with these filters, each once, also those without a group. `good_deal_count`: active, `Buy`, seen in the last `directCheckAfterDays`, one per item. `check_first_count`: active, `CheckFirst`, one per item, **also when not seen for longer**. No product for a listing whose place is a mixed node. `lowest_price_gel` and `last_seen` are over the active ones. `search_text` = name, node names and words, normalized. Products without an active listing stay with 0.

**Good deal** everywhere in the app = verdict `Buy`, active, last seen within `directCheckAfterDays` (3 days), one per item (the cheapest copy). When no site could be read for longer than that, there are no good deals, and the page says since when nothing was read.

**Check first** has no such limit, because it promises nothing: the stored flats stay useful while the sites are stopped. Every such listing shows "last seen on 2 December", and `MaybeGone` after 3 days. The lists empty themselves: similar ones count for 30 days only (7.2), after that there is no verdict.

**Order of every check-first list** (product page, discovery, live check): not suspicious first, then seen in the last `directCheckAfterDays` first, then higher confidence, then larger `below`.

### 7.5 Search

`SearchAsync(text)`, at most 200 characters. **It must lead somewhere before anything of that kind is stored.** Nobody should have to know our categories or whether a site is stopped:
- **A highest price is read first** (`SearchChoices.HighestPrice`): "flat under 300,000", "up to $120k", "300000-მდე" are the words without it and a price filter, GEL without a sign. It also limits `listings`. "Up to 3 rooms", "under 150 000 km" and "pro max 256" are no prices.
- **Link or number first**: a text with a known host (`home.ss.ge`, `www.myauto.ge`, ...) or only digits (5+) is compared with `external_id` (the last run of 5+ digits of the address). Found: `link`. An unknown address is not opened: the interface offers "Check a price" and "Save a page yourself", and no products that fit words of the address.
- `choices` = `SearchChoices.Of(text, tree, catalog_options, this year)`: a category **with** filters, best 5. "Toyota Prius 2016" is Cars with make Toyota, year 2016 and "prius" in the title. Makes, districts and cities come from `catalog_options` (168 car makes today), years and "2 ოთახი" are read as numbers, well-known names and their Georgian spelling from `names` in `category-tree.json`, and all other words become the title filter, which also looks in make, brand and model. Each choice opens the product page. That page then says why there is nothing ("myauto.ge has stopped us") and offers "Check a price", own prices and "Watch this".
- `categories` = `SearchChoices.Categories(text, tree)`: nodes where **at least one** word fits, the node with exactly that name first, then the most words, best 8, also without listings.
- `products`: every word in `search_text`, most active listings first, best 10. A year and "2 ოთახი" are left out here, because a product has neither, and go into `choices`.
- `listings`: every word in `listings.search_text`, active, best 10 newest.
- Words are compared from their beginning where possible, so `pri` finds "prius". In products and listings a word of 5+ letters also matches without its last 1 or 2 letters, but at least 4 stay, and a word from `names` in any of its spellings.
- **All lists empty**: the interface shows the main categories with "Choose what it is". Never a bare "nothing found".

A model that is only a number counts only next to its make ("mazda 6" is a car, "iphone 6" is a phone), a model without its make weighs less than a name of another product ("galaxy note 10" is a phone and no Nissan Note), and "rav4" finds "RAV 4". `SearchChoicesTests` has the cases. A name that only becomes a title filter is not sent to a site, so a live check for it reads the newest of its whole category: it is better to choose a make or brand where the site offers one, and the page says so.

### 7.6 Product page

`GetProductAsync(query)` for any node of **one** kind with any filters, after `Follows.Normalize(query)`.

**Nodes with different kinds below them** (`CategoryTree.IsMixed`, `CategoryNodeDto.mixed`): Vehicles, Tires wheels and parts, Phones and tablets, TV audio and games. `SearchListings` needs one kind, so the tile "Vehicles" would find no car. Such a node has no product page: the interface opens `/categories/{code}` with its child tiles and, below them, what `/discover?category={code}` finds. Discovery goes by node and not by kind, so it is complete there, and so are the counts of `/categories`. `/products/view`, `/follows`, `/live-checks`, `/own-prices` and `/deal-checks` answer 400 for `categoryCode` (`FocusEndpoints.CheckQuery` does it).

- Listings = `db.SearchListings(kind, node and below, filters)`, active, `Sale`, one per item. `listingCount` = how many. `judgedCount` = how many of them have a `marketPriceGel` in their valuation, so "we can judge 38 of 48" is true. Having a group is not enough: many groups have no price.
- `sites` from `CategoryCoverage` (4.12).
- `emptyReason` only without listings, first match: `nothingFound` when there are some without the filters for title, price, city and seller. Those are wishes, so the site is not the reason. `withoutWordsCount` is the number without the title words only, so the page can say "Without the words in the title there are 222" · `siteStopped` when all of `sites` are stopped or off · `noSite` when no usable one has a known category for this (`categoryKnown`) · `notReadYet` when one of those has no `lastReadAt` · else `nothingFound`.
- **`normalPrice` is the price of one group, and says of which one** (`groupName`). A choice such as "Prius 2015-2018" or "flats, Vake, 2 rooms" holds several groups: years, sizes, floors, with and without customs. Their prices are never mixed into one range, because a 2018 price would then be the most to pay for a 2015 car.
  1. Take the active `Sale` listings of `FocusFilters.ForPrice(kind, filters)`: the choice without price, seller and (except real estate) city. "Up to 12,000 USD" must not make the market cheap.
  2. `groups` = all groups in there, the most listings (one per item) first, up to 20. **Every line says how many there are and the price, or why there is none**: `listingCount` (of the choice, one per item) is always there, `notEnoughReason` is there when `latest` has no median. Both come from the same calculation in memory as the price, because a group that never had a price has no row in `market_prices` (7.2), and that is the normal case: in the calculation of the third review 51 of 196 different flats have no price because the prices are too different, and 33 because there are too few. `/market/groups` fills them in the same way for the groups of its page. Their `name` says everything that differs between them, also the floor class (`first floor`, `low building`) and the customs status.
  3. When these listings belong to **more than one product** (7.4, for example two districts, or all cars), `normalPrice` and `notEnoughReason` are null, and the interface shows `groups` under "Choose one of these".
  4. Else `normalPrice` = the first group of that list that has a price by 7.2, over its whole market (exact, or with neighbours), not only over the listings in the choice. Real estate `perM2 = true`.
  5. When none has a price: null, and `notEnoughReason` of the first group (`NotAlike` when no listing has a group). Then own prices are tried (below).
- The interface writes the name next to the amount ("Toyota Prius 2016, hybrid, customs cleared: 17,000-21,000 GEL. 14 similar ones"), and the other groups below it as "Other years and versions". A tap on one opens its price page (`/market/{id}`).
- `mostToPayGel` = `limit` of 7.3 for that same group without an asking price, only with confidence ≥ Medium, never per m².
- **Example from the stored data (a test with made-up prices):** flats, Vake, 2 rooms are 52 listings (48 different flats), 50 of them with a group: 47 on normal floors, 3 on the first floor. The largest group is 60-80 m² with 25. So the page shows the range per m² of "2-room flats 60-80 m², normal floors", and six more groups below it. For Prius 2015-2018 hybrid with cleared and uncleared cars it is the year and customs status with the most cars.
- **Own prices** (`own_prices` with the same node that pass the filters) are added only when the collected ones are not enough. See 7.8. `basis` says which. Goods without a group key count together when their condition is the same; the condition with the most of them gives the price, and `groupName` is the node and the condition ("Chairs, used").
- Good deals: `Buy` by score, seen in the last 3 days, 20. Check first: `CheckFirst` of any age in the order of 7.4, 20.
- **Others: whoever chooses a product sees what is offered**, also when nothing is a good deal. `others` = the best 20 of the listings with any other verdict or none, one per item, always filled. Order: seen in the last `directCheckAfterDays` first, then `Negotiate`, then `Skip`, each by larger `below`, then those without a normal price by price, without any price last. Without this list nearly all 2-room flats in Vake would be hidden, and somebody who wants one Prius for themselves would see a price and no car. All listings of one kind: a line of `groups` leads to `/listings?groupId=`.
- `sites` and `lastNewListingAt` say how fresh it is. `focusTargetId` from `Follows.FindAsync`, `recentCheck` = newest live check with the same choice that still exists.

### 7.7 Discovery and the result of a live check

`DiscoverAsync(budgetGel, city, maxSize, categoryCode)`: **what is worth buying, over all kinds of product.**
- `goodDeals`: the best 5 of all by score, seen in the last 3 days. `checkFirst`: the best 5 of all in the order of 7.4, of any age, with `lastSeen`. Both pass the filters below. While every site is stopped, the second list is what home has to show.
- Budget: total cost ≤ budget. A good deal has `totalCostGel`. One to check first has no resale price, so it is asking + the costs of buying (fixed, per m² and percent of the price, not percent of the sale). Asking x (1 + margin) while costs are not set. `moneyNeededGel` is the same number. City: the listing's. `maxSize` is only `small`, `medium` or `large` (`small < medium < large`, others are 400): vehicles and property are then left out. Without it everything passes.
- `products`: grouped by product. `score` = the mean of its three best deals x (0.5 + 0.5 x min(1, good deals / 5)): believable return, speed and confidence are in the deal's score, the second part is how many there are. First those with good deals by score, then those with something to check by `check_first_count`.
- `typicalReturnPct` = median of `roi` (or `room / asking` while costs are not set) of its good deals. `costsSet` says which, and the interface calls the second one "room for costs and profit", never a return. `moneyNeededGel` = the smallest total cost of its good deals, else of its listings to check. A product with only "check first" has no return.
- `aboveBudget` = good deals and things to check first that the budget hides, with their costs (or `marginPct` where none are saved).
- `lowestPriceGel` = cheapest active listing that passes city and size, for "you need at least".
- `canReadAnySite`: one marketplace is usable.
- In SQL only those with a verdict `Buy` or `CheckFirst` and a price up to the budget are loaded. The costs are added in memory. Target: under 300 ms with 200,000 listings.

`GetLiveCheckResultAsync(id)`: comparables = the check's listings plus stored ones that pass `FocusFilters.Similar` and were seen in the last 30 days, one per item. Groups, prices and verdicts are calculated in memory by the same functions, `normalPrice`, `groups`, `notEnoughReason`, `mostToPayGel` and `others` exactly as in 7.6, so a check never ends without a price and without a reason, and it shows the matching offers it has read. For "Just this once" this is the only place where they can be seen. **Nothing is written.** `matchCount` and the lists hold only listings that pass all filters of the customer. Stored listings keep their id, the others have id 0. It works while the check runs. History for confidence is what the stored listings have.

### 7.8 Check a deal and own prices

**Check a deal.** The customer enters the kind (node), the fields of that kind, price, currency, optionally link, VIN and costs. The app never opens the link.
- `GetAsync` builds an unsaved `Listing` from the input, finds its group with 7.1, its comparables with 7.2, its verdict with 7.3. `OldAd` and `MaybeGone` do not apply. `building status` and `mileage` can be entered. A flat is proven only when at least `minComparables` similar ones have the same known status (7.2, step 2): an entered status alone changes nothing, because ss.ge never says it, so with today's flats the answer is at most "cheap, check it first".
- **The form has what the comparison uses, for a check and for an own price**: the fields of the kind in `CategoryCatalog` without price, seller and title filter, and two that are not filters. `totalFloors` for flats, because of the floor class. `quantity` (pieces for this price) for electronics, parts and goods, because four tires for 600 are not one tire for 600.
- What a group needs (7.1) is marked as needed, and so is `totalFloors`. An empty `quantity` means 1. For tires and rims the customer must choose (1, 2, 4 or another number): a number that is filled in for them and wrong would be compared without a word. The API accepts null for both, else `totalFloors` 1-200 and `quantity` 1-1000.
- **An empty field that decides the price** (7.1): every kind that agrees with what was entered is calculated alone, and the one with the lowest price is the answer, with confidence low. So an empty storage or customs status never gives a better answer than the worst case. Own prices work the same way. The page names the empty fields when it is not sure.
- Size and pieces that stand in the title are read from it, as for collected listings. The form of own prices asks for area, floors and mileage again for each one, because they differ.
- Title at least 2 characters. Titles and places go through `Scrubber.RedactPhones`, the VIN through `Scrubber.Vin`.
- Nothing calculated is stored. Opening it again uses today's data.

**Own prices** are prices the customer saw or paid. They are for everything the app cannot read, such as cars, phones and parts while those sites are stopped.
- They are used only here and on the product page, never in `market_prices`, `listing_valuations`, good deals or alerts.
- They are used only when collected comparables are fewer than `minComparables`, and then together with them (`Both`), or alone (`Own`).
- They must be alike and seen in the last 180 days: the same group key as in 7.1, neighbours allowed. So prices of one tire and of a set are never mixed.
- **Goods without a group key: the customer's own choice counts as alike.** An item of kind `general` often has none (an office chair never has one). Then it is compared with the own prices of the **same node, the same condition and the same quantity** (7.1), and with the same brand and size where both say one. Only with own prices (`Own`), never with collected listings, because nothing says which of those are alike. Broken items (7.1) stay out. So five chair prices from Facebook give an answer, as the app promises when it asks for them.
- From **5** on there is a normal price with confidence **Low**, also when there are 30, and the same limit for the spread. Under 5: `TooFew`, and the answer says how many are missing.
- The limit for too different prices and "too cheap" apply as always. The verdict is at most `CheckFirst` or `Negotiate`. Because the customer chose the prices, `maxBuy` and `firstOffer` **are** given here. `resale`, `net` and `score` are given when costs are set. The interface writes "from your own prices" next to every number.
- A price really paid (`sold`) is used without the negotiation discount.

**Own costs for one item**: `PlanWithCostsAsync(listingId, costs)` calculates the plan of a stored listing with the given costs (null: the profile). Nothing is saved.

### 7.9 Evidence and checklist

**Evidence changes no number in v0.5.** It explains. The web app writes the sentences from `code` and `values`. A fact that is missing is `NotChecked` with effect `Info` and date null, and is shown as "not checked".

| Code | Shown for | Source | Values | For / against / info |
|---|---|---|---|---|
| `usdRate` | Real estate and cars | NBG | rate, date, changePct30 | Info |
| `siteEstimate` | myauto listings with an estimate | myauto | estimate, min, max, asking | For below min, against above max, else info |
| `tbilisiPriceIndex` | Real estate in თბილისი | Geostat | period, changeYearPct, changeQuarterPct | For from +3% a year, against from -3%, else info. Only info when the quarter ended more than 180 days ago. The text names the quarter and says: new flats and houses in Tbilisi only |
| `vinDecoded` | Cars with a VIN | NHTSA | make, model, year, engine, body | Against when make or year differ from the ad. For when both are equal. Info when the ad does not say |
| `recalls` | Decoded cars | NHTSA | count, make, model, year | Info. For this model and year, not for this car |
| `registry` | Real estate | Public Registry, checked by the customer | | From the ticks `owner`, `mortgage`, `shared`, `area`: all ok = for, one problem = against, else not checked |
| `landUse` | Land | Land use plan, checked by the customer | | From the tick `use` |
| `carRecords` | Cars | Police, inspection, rs.ge, checked by the customer | | From `customs`, `fines`, `inspection` |

`sourceUrl` = the page where a person sees it. For a product: `usdRate` and `tbilisiPriceIndex` only.

**Checklist**: `Checklists.For(kind, node)` with the customer's ticks. A tick is ok, a problem, or nothing. No notes, no names, no document numbers. The links go to the front page of the official service; whether they open was not tested (unverified).

**Potential** of land and houses is a block in the interface made of facts the app has: area, price per m² against the normal range, trend when known, the index, and the permitted use when the customer ticked it. No forecast and no promise.

### 7.10 Rules, deals, alerts

`EvaluateAsync(target)`: rewrite `focus_matches` of the target (active `Sale` listings of its sources, kind **and node**, through `db.SearchListings`), then test the target's enabled rules on the matches that have a price and were seen within `directCheckAfterDays`.

| Signal | True when | Value, days |
|---|---|---|
| `goodDeal` | verdict `Buy`, **or** `CheckFirst` with confidence ≥ Medium whose only doubts are `MixedBuildings` or `AlikeByTitle`. `DetailNotSaid` gives none: the customer can ask the seller, and its confidence is low anyway | |
| `belowMarketPct` | below ≥ value, confidence ≥ Medium and not suspicious | percent |
| `belowM2MedianPct` | same, real estate only | percent |
| `belowSiteEstimate` | price_gel < `site_estimate_min_gel` | |
| `priceDropCount` | number of drops in the window ≥ value | count, days |
| `priceDropPct` | total fall in the window ≥ value | percent, days |
| `maxDaysOnMarket` | group days on market ≤ value | days |
| `firstSeenWithinHours` | `first_seen` is inside the window, and so is the posted or bump date when known | hours |
| `sellerType` | equal to `seller` | |
| `minNetProfitGel` | net ≥ value | GEL |

- **Why `goodDeal` is wider than `Buy`**: ss.ge never says the condition of a building, and goods without a model are only alike by their titles. Those can never be `Buy`, so the customer who watches them would wait for ever. The two doubts are facts about the site or the kind, not about this item. Suspicious prices, old ads, unknown mileage and weak groups still give no message. The text says "Cheap, check it first", never "good deal" (the reason carries the verdict in `text`, the web app takes it from the listing's valuation), and it names the doubt. For `MixedBuildings` that depends on the type: flats and houses "we do not know the condition of the building", land "we do not know what may be built there", shops and hotels "we do not know in what state it is". So the rule also works for who watches land, shops or hotels.
- Unknown data makes a condition false. `match` is `all` or `any`.
- A **drop** is a snapshot whose price is at least 1% lower than the previous priced snapshot, in the **same currency**, or in USD when the seller changed currency. An exchange-rate move is never a drop.
- `OldAd` listings give no deal, except after a price drop.
- **The first evaluation** of a target (`last_evaluated_at` null) records its deals with status `Seen` and sends no alert: the customer has just seen that product page. It sets `last_evaluated_at`. Only later finds are `New`. The same happens once for all targets after the upgrade to v0.5, so the number of new finds starts at 0 and counts only what the new rules find.
- **`new` ends when the customer sees it**: the screen "New finds" sends the listings it has shown to `POST /deals/seen` (`New` becomes `Seen`, `Dismissed` stays). "Not interested" is `PATCH /deals/{listingId}` with `dismissed`. `StatusDto.newDealCount` = items with a `New` deal of a target and a rule that still exist, active listings only.
- **No repeats**: the same item (duplicates count as one), target and rule fire again only when the price is at least 1% below the last deal's price.
- A rule or target that is deleted while it is evaluated must not stop the evaluation of the others: both stay as rows, so no foreign key fails.
- Every new deal creates one `alerts` row per listing and evaluation, with `reasons` (all rules joined). The web app shows listing and reasons, not `text`.

| Case | Row |
|---|---|
| Rule channel `App`, or target alerts off | no alert row, the deal alone |
| Telegram not configured | `NotSent`, `telegram_not_connected` |
| More than `telegramMaxPerRun` (10) in one evaluation | `NotSent`, `limit_reached`. Best score first |
| Sent or error | `Sent` or `Failed` with a short reason |

- **Telegram text** in English: the name (`ListingName.Of`: "2-room flat, 61 m², Vake"), position against similar ones, price, most to pay when there is one, link. No profit without costs. Only for `Buy` it says "good deal", for `CheckFirst` "cheap, check it first" with the doubt, for other rules the reason that fired.
- Optional keys `Telegram:BotToken` and `Telegram:ChatId` in the secrets file. `POST https://api.telegram.org/bot{token}/sendMessage`. The token is part of the URL: `RemoveAllLoggers()` on that client, and never store exception texts. Tests use a fake handler. Nobody sends a real message while developing.
- **Health** (`CheckHealthAsync`): `code` = `refused`, `rateLimited`, `failed`, or `empty` (a focus run returned 0 items although an earlier one returned some). At most one per source and code in 24 h. A limit of the day is not an alert. A failed daily backup is one too, with `code = failed` and without a source.

---

## 8. HTTP API

Base `/api`, JSON, camelCase, enums as camelCase strings, nulls included. **Every body type below is an interface of the same name in `web/src/api/types.ts`**, which is the exact JSON shape. Errors are problem documents: 400 with `errors` per field, 404, 409. Every 409 has a `code`: `readingOff`, `noSite`, `checkRunning`, `resultsGone`, `targetRunning` (the interface has a sentence with the next step for each, `useErrorText`), and `noRate`, `busy` for the extension. Unknown `/api/*` paths return 404. Timestamps are UTC, days `YYYY-MM-DD`.

### Endpoints

| Method and path | Request | Response | Screen |
|---|---|---|---|
| GET `/health` | | `{ "status": "ok" }`, 503 without database | |
| GET `/status` | | `StatusDto` | header, all |
| GET `/settings` | | `AppSettings` | Sources |
| PUT `/settings` | `AppSettings` | `AppSettings` | Sources |
| GET `/catalog` | | `CatalogDto`. `cities` = where an active listing is for sale now, for the city filter of home, categories and all listings. The car sites also offer countries and "on the way", which stay in the filters for cars | editors, filters |
| GET `/sources` | | `SourceDto[]` | Sources |
| PUT `/sources/{code}` | `SourceUpdateDto` | `SourceDto` | Sources |
| POST `/sources/{code}/resume` | `{}` | `SourceDto` (clears the block) | Sources |
| GET `/runs?source=&focusTargetId=&limit=50` | | `CollectionRunDto[]`, newest first | Sources, Focus |
| GET `/focus-targets` | | `FocusTargetDto[]` | Focus |
| GET `/focus-targets/{id}` | | `FocusTargetDto` | Focus |
| POST `/focus-targets` | `FocusTargetInputDto` | 201 `FocusTargetDto` | Focus |
| PUT `/focus-targets/{id}` | `FocusTargetInputDto` (pause = `active: false`) | `FocusTargetDto` | Focus |
| DELETE `/focus-targets/{id}` | | 204. Hidden, listings, deals and history stay | Focus |
| POST `/focus-targets/{id}/run` | `RunRequestDto` (`focus` or `sweep`) | 202 `RunQueuedDto` | Focus |
| GET `/listings` | query, see below | `PagedDto<ListingSummaryDto>` | Explore |
| GET `/listings/{id}` | | `ListingDetailDto` | Listing detail |
| GET `/deals?days=1&status=&category=&focusTargetId=` | | `DealDto[]` | Deals |
| PATCH `/deals/{listingId}` | `DealStatusInputDto` (all deals of the listing) | 204 | Deals |
| GET `/market/groups?category=&q=&page=1&pageSize=50` | | `PagedDto<MarketGroupDto>` | Market |
| GET `/market/groups/{id}?days=180` | | `MarketGroupDetailDto` | Market |
| GET `/rules` | | `RuleDto[]` | Rules |
| POST `/rules` | `RuleInputDto` | 201 `RuleDto` | Rules |
| PUT `/rules/{id}` | `RuleInputDto` | `RuleDto` | Rules |
| DELETE `/rules/{id}` | | 204. Hidden, its deals stay stored | Rules |
| GET `/alerts?limit=50` | | `AlertDto[]`, newest first | Rules |
| GET `/cost-profiles` | | `CostProfileDto[]` | My flips |
| PUT `/cost-profiles/{category}` | `CostProfileInputDto` | `CostProfileDto`, then recomputes everything of this category | My flips |
| GET `/flips` | | `FlipsDto` | My flips |
| POST `/flips` | `FlipInputDto` | 201 `FlipDto` | My flips, Listing detail |
| PUT `/flips/{id}` | `FlipInputDto` | `FlipDto` | My flips |
| DELETE `/flips/{id}` | | 204 | My flips |

**`GET /listings` query**: `q` (title), `source`, `category`, `dealType` (default `sale`), `status` (`active` default, `removed`, `all`), `city`, `sellerType`, `priceMin`, `priceMax` (GEL), `focusTargetId` (through `focus_matches`), `groupId`, `sort` (`newest` default = `firstSeen`, `priceAsc`, `priceDesc`, `profit`, `score`, `views`), `page`, `pageSize` (50, max 100). Nulls sort last.

**`GET /deals`**: `days=1` is today (Tbilisi), `days=7` the last seven. **`new` ones are always included, whatever their age**, so the list never shows less than the number in the menu. Without `status`, `dismissed` is left out. One row per item: new ones first, then good deals by score, then the others by how far below the normal price, suspicious prices last. Never by the GEL amount.

### Endpoints of v0.5

Bodies are in `Dtos/MarketDtos.cs`. None of them calls another site: `POST /live-checks` writes a row, the worker does the reading.

| Method and path | Request | Response | Owner |
|---|---|---|---|
| GET `/categories` | | `CategoryTreeDto` from `CategoryCoverage` | Data |
| PUT `/categories/{code}` | `CategoryUpdateDto` | `CategoryNodeDto` | Data |
| POST `/live-checks/estimate` | `ProductQuery` | `LiveCheckEstimateDto` | Data |
| GET `/live-checks` | | `LiveCheckDto[]` that still exist, newest first | Data |
| POST `/live-checks` | `LiveCheckInputDto` | 201 `LiveCheckDto`, 200 for one that is running already, 409 when no site can be read or the app was started without reading | Data |
| GET `/live-checks/{id}` | | `LiveCheckResultDto` (from `IProductService`) | Data |
| POST `/live-checks/{id}/stop` | `{}` | `LiveCheckDto` | Data |
| POST `/live-checks/{id}/keep` | `KeepLiveCheckDto` | `LiveCheckDto`, 409 when the results are gone or it still runs | Data |
| GET `/export/{name}.csv?from=&to=&category=` | name = a view of 3.3 | `text/csv` with a header row, UTF-8 with BOM, streamed with `COPY` | Data |
| GET `/search?q=` | | `SearchDto` | Advice |
| POST `/products/view` | `ProductQuery` | `ProductViewDto` | Advice |
| GET `/discover?budgetGel=&city=&maxSize=&category=` | `category` = node code | `DiscoverDto` | Advice |
| POST `/follows` | `FollowInputDto` | 201 `FocusTargetDto` (`Follows.AddAsync`, then evaluate) | Advice |
| POST `/deals/seen` | `DealsSeenDto`, up to 500 ids, unknown ones are ignored | 204 | Advice |
| GET `/deal-checks` | | `DealCheckDto[]`, newest 20 | Advice |
| POST `/deal-checks` | `DealCheckInputDto` | 201 `DealCheckDto` | Advice |
| GET, PUT, DELETE `/deal-checks/{id}` | `DealCheckInputDto` | `DealCheckDto`, 204 | Advice |
| PUT `/deal-checks/{id}/checklist` | `ChecklistTickDto` | `ChecklistItemDto[]` | Advice |
| PUT `/listings/{id}/checklist` | `ChecklistTickDto` | `ChecklistItemDto[]` | Advice |
| POST `/listings/{id}/plan` | `PlanInputDto` | `BuyPlanDto`, nothing is saved | Advice |
| GET `/own-prices?categoryCode=` | | `OwnPriceDto[]` of the node and below, newest first | Advice |
| POST `/own-prices` | `OwnPriceInputDto[]`, 1 to 50 | 201 `OwnPriceDto[]` | Advice |
| DELETE `/own-prices/{id}` | | 204 | Advice |
| POST `/page-imports` | `PageImportInputDto`, only from the extension (4.15) | `PageImportDto`, 400, 403, 409, 413 | Data |
| POST `/page-imports/take-back` | `PageImportTakeBackDto`, only from the extension (4.15) | `PageImportCountDto[]`, 400, 403 | Data |

Rules for them:
- `ProductQuery` is checked with `FocusEndpoints.CheckQuery`, then written in one way with `Follows.Normalize`: without empty filters, and the node of a property type always with its `propertyType`, because ss.ge and myhome need it and older targets have it. Unknown category or filter, or a node with different kinds below it: 400 with the field.
- `GET /listings?categoryCode=` is the exception: it shows every kind below the node, also of a mixed one.
- `refreshMinutes` 15-10080 for follows (`/focus-targets` too). Prices > 1 and < 1,000,000,000. Currency `GEL`, `USD`, `EUR`. `seenOn` not in the future and not older than 2 years. `url` up to 500 characters, only `http` and `https`, never opened. `vin` empty or a valid VIN.
- `price_gel` and `price_usd` of own prices: rate of `seenOn`, else the oldest known one. Without any rate and not in GEL: 400.
- Checklist codes must be in `Checklists.For(...)`. `result: null` deletes the tick.
- Export: days are Tbilisi days, both included, default the last 30. `name` only from `AnalyticsViews.DayColumns`, values only as parameters or checked dates and codes. A cell that starts with `=`, `+`, `-` or `@` and is not a number gets a `'` before it, so a spreadsheet does not run a title as a formula.
- `PUT /sources/{code}`: `dailyPageLimit` 0-5000. `POST /sources/{code}/resume` after `rateLimited`: the pause is doubled, at least 60 and at most 600 seconds, and the answer shows it.
- `SourceDto.watchedPagesPerDay` = `DailyPages.Quota(..., Focus)`. "Watch this" uses it: "ss.ge lets us look about 3 times a day, for everything you watch together". An interval that is shorter is accepted and does not promise more.
- `GET /market/groups` leaves out groups that no listing points to, and `/market/groups/{id}` answers 404 for them: these are the mixed groups of the old rules.
- `GET /alerts` leaves out alerts of kind `Deal` without `reasons`. They are from before v0.5 (7 today), and their text names amounts of the old rules. The rows stay.
- `GET /listings` gets `categoryCode`, and `q` searches words in `search_text`. An unknown `source` is 400. Lists show one row per item with `copies`.
- `DELETE /rules/{id}` and `/focus-targets/{id}` hide the row. Deals stay for analytics and are no longer shown.
- `CatalogDto`: where no site offers a list of cities (goods), the field `city` has the cities of the stored listings. A city is compared in Latin letters, so "Tbilisi" finds "თბილისი".
- `StatusDto`: `readsSites` is false when the app was started with `-NoCollect`. Counts may be cached until a job ends. `extensionFolder` is the folder of the extension (4.15) on this PC. `lastNewListingAt` uses `ix_listings_first_seen`.

Example, `POST /api/products/view`: `{ "categoryCode": "flats", "filters": { "city": { "in": ["თბილისი"] }, "district": { "in": ["ვაკე"] }, "rooms": { "min": 2, "max": 2 } } }`

Answer, shortened (made-up numbers):
```json
{ "query": { "categoryCode": "flats", "filters": {} }, "product": null,
  "listingCount": 48, "judgedCount": 38, "emptyReason": null, "notEnoughReason": null,
  "sites": [ { "sourceCode": "ssge", "health": "blocked", "categoryKnown": true, "pagesCovered": 0, "totalPages": null, "percent": null, "daysForFullPass": null, "lastReadAt": "2026-12-02T20:24:00+00:00" } ],
  "lastNewListingAt": "2026-12-02T19:20:00+00:00",
  "normalPrice": { "groupName": "თბილისი, ვაკე, 2-room flat, 60-80 m²", "lowGel": 5600, "typicalGel": 6500, "highGel": 7600, "perM2": true, "basis": "collected", "comparables": 25, "ownComparables": 0, "fromNeighbours": 0, "confidence": "medium" },
  "groups": [
    { "id": 12, "name": "თბილისი, ვაკე, 2-room flat, 60-80 m²", "listingCount": 25, "state": "ok", "notEnoughReason": null, "latest": { "comparables": 25 } },
    { "id": 14, "name": "თბილისი, ვაკე, 2-room flat, first floor, 40-60 m²", "listingCount": 3, "state": "notEnoughData", "notEnoughReason": "tooFew", "latest": null } ],
  "mostToPayGel": null, "goodDeals": [], "goodDealsTotal": 0, "checkFirstTotal": 6, "others": [ { "id": 46, "valuation": { "verdict": "negotiate" } } ], "focusTargetId": null, "recentCheck": null }
```

Example, `POST /api/live-checks`: `{ "query": { "categoryCode": "cars", "filters": { "make": { "in": ["Toyota"] }, "model": { "in": ["Prius"] }, "year": { "min": 2015, "max": 2018 }, "price": { "max": 12000, "currency": "USD" } } }, "name": "Toyota Prius 2015-2018", "keep": "once", "refreshMinutes": null, "alerts": false }`. It reads the sites for cars that are not stopped. When both are stopped, the answer is 409.

### Behaviour the JSON does not show

- **Validation**: names are required and up to 200 characters. Category, sources and filter keys must exist in the catalog, and the sources must belong to the category. `min <= max`. `refreshMinutes` 15-1440 (15-10080 from v0.5 on). `minSecondsBetweenRequests` 3-600. Settings: `sweepPagesPerDay` 1-200, `focusMaxPages` 1-20, `directChecksPerSourcePerDay` 0-200, `minComparables` 5-100, `liveCheckMaxPages` 1-30, percentages 0-90, the other counts 1-365. `messageLanguage` of an older version is ignored. A rule needs at least one condition with the members its signal needs. Percentages in cost profiles 0-100, amounts not negative. `soldAt` and `sellPriceGel` come together, and `soldAt >= boughtAt`. Neither is in the future, and `boughtAt` is not before 2000. An address with the character 0 gets 400.
- **`SourceDto.health`**: `off` disabled, `blocked` when `blockedAt` is set, `neverRun`, `error` when the last run failed, `warning` when the last run was `partial` or had 0 items or there were errors in the last 24 h, else `ok`. `categories` comes from the catalog (empty for NBG).
- **`CoverageDto`**: from `sweep_states`. `pagesCovered = nextPage - 1`, or all pages right after a full pass (`last_full_pass_at >= pass_started_at`). `pageCapPerDay` = the daily cap divided by the number of usable sources. `daysForFullPass = ceil(totalPages / pageCapPerDay)`.
- **Only this PC, only this app** (`LocalOnly.cs`): Kestrel listens on 127.0.0.1 only, and addresses in settings (`Kestrel:Endpoints`, `urls`) are ignored. A `Host` other than `127.0.0.1` or `localhost` gets 400, which stops DNS rebinding. Anything but GET and HEAD with a foreign `Origin` gets 403. There is no CORS header. Pages cannot be framed.
- **English only.** Labels have one text, `label`. Group names are built in English with the places as the sites write them, and the web app shows those in Latin letters. The search in `/market/groups` goes word by word in any order ("Tbilisi, Vake, 2-room flat"), in both spellings, and knows the Georgian words of the fixed values (`OptionDef.Georgian`). `MarketGroupDto.comparables` is how many count for the normal price, also when they are too few. It can be less than `listingCount`. Georgian names of categories stay for the search and for placing site categories (`label_ka`, in the API `labelKa` of a node). `ListingName.Of` names a listing in English for alerts (`listingName`) and saved pages (`listings[].name`): a home by size and place, a title in Latin letters as it is, everything else by category, make, model and size.
- **`RunQueuedDto`**: `queued: false` with the reason `alreadyQueued` (also when running), `noSite` (no usable source, or none with a known category for it), `sweepDone` (today's sweep cap is used up), `dailyLimit` (no page of this kind left today on any of its sites) or `workerOff`. The web app has a text for each.
- **`FocusTargetDto.nextFocusRunAt`** is null when the target is paused or has no usable source.
- **Query values** that are names (`status=dismissed`, `dealType=rent`) are read without regard to case. Unknown ones get 400.
- **DELETE of a focus target** that is being collected gets 409.
- **What happens at once**: changed category, sites or filters make a target due again. Resuming or switching on a source makes its targets due for a sweep, so it does not wait until the next day.
- **`ProductViewDto.pricedCount`**: how many of `listingCount` have a price. The page says it when they differ.
- **`ListingDetailDto`**: up to 20 comparables. `market` is the latest `market_prices` row of the group.
- **Flip**: `realProfitGel = sell - buy - actual costs` (null until sold), `roiPct` = that divided by buy + costs. `daysHeld` runs to `soldAt` or today. Amounts are GEL only. Creating one with `listingId` copies market price, expected resale and expected profit of that moment.
- **`FlipAccuracyDto`**: sold flips with an estimate, per category. `measuredNegotiationPct = median(1 - sell / marketPriceAtBuy) x 100` from 3 flips on. The UI offers to use it in the cost profile and never changes it by itself.
- A change of settings or of a cost profile recomputes everything it touches (`everything = true`, section 7). A changed focus target is evaluated again.

### Examples (illustrative)

`GET /api/status`
```json
{ "collectingSince": "2026-12-02T17:20:00+00:00", "historyDays": 0, "minHistoryDays": 14, "trendsState": "collecting",
  "listingCount": 0, "activeListingCount": 0, "snapshotCount": 0, "runningJob": "focus:1", "queuedJobs": 0,
  "usdRate": 2.5904, "usdRateValidFrom": "2026-12-02", "telegramConnected": false, "blockedSources": [],
  "lastNewListingAt": null, "newDealCount": 0, "databaseBytes": 10223616, "lastBackupAt": null, "extensionFolder": "C:/ge-deal-tracker/extension", "readsSites": true }
```

`PUT /api/cost-profiles/cars`
```json
{ "costs": [ { "name": "Transport", "type": "fixed", "value": 300, "sellSourceCode": null },
             { "name": "Listing fee", "type": "percentOfSell", "value": 1, "sellSourceCode": "myauto" } ],
  "negotiationPct": 4, "minProfitGel": 1000 }
```

`POST /api/rules`
```json
{ "name": "Cheap and dropping", "match": "all", "channel": "telegram", "enabled": true,
  "conditions": [ { "signal": "belowMarketPct", "value": 12 }, { "signal": "priceDropCount", "value": 2, "days": 14 } ] }
```

`buyPlan` inside `GET /api/listings/{id}` (the worked example of 7.3)
```json
{ "valuation": { "verdict": "buy", "notEnoughReason": null, "confidence": "medium", "comparables": 38,
    "marketPriceGel": 20000, "marketLowGel": 18500, "marketHighGel": 22500, "belowMarketPct": 26,
    "expectedResaleGel": 17575, "roomGel": 2775, "costsGel": 800, "costsSet": true, "netProfitGel": 1975, "totalCostGel": 15600,
    "maxBuyGel": 14800, "firstOfferGel": 14050, "roiPct": 12.66,
    "score": { "value": 47.31, "roiFactor": 0.633, "speedFactor": 0.9342, "confidenceFactor": 0.8 }, "warnings": [] },
  "verdict": "buy", "minComparables": 12, "askingGel": 14800, "suggestedListPriceGel": 20000,
  "negotiationPct": 5, "minProfitGel": null, "marginPct": 10, "costs": [ { "name": "Transport", "amountGel": 800 } ],
  "resaleTime": { "state": "ok", "days": 24, "removedCount": 9 }, "trend": { "state": "ok", "pct": -1.2 },
  "whereToSell": [], "reasons": [ { "signal": "belowMarketPct", "value": 26, "threshold": null, "days": null, "comparables": 38, "seller": null,
    "text": "26% below 38 similar listings" } ] }
```

---

## 9. Web app (v0.5)

Vite, React, TypeScript, Tailwind 4 (theme in `src/index.css`), `react-router`, TanStack Query, Recharts. `src/api/client.ts` is the only place that calls `fetch`. What each screen must achieve is in `PRODUCT.md`, section 4.

| Menu | Route | Screen | Calls |
|---|---|---|---|
| Second-hand | `/second-hand` (until 0.6: `/`) | Search and tiles, budget, at most 5 good deals, what is worth buying by kind, at most 5 cheap ones to check with the date they were last seen | `/discover`, `/search`, `/categories`, `/live-checks` |
| | `/new` | **New finds** (until 0.6 "New on your watch list", now with a part "In shops"): new finds first, then those of the last 7 days. Each with its product, what fired in plain words, "Not interested". Empty: "Nothing new. Next look at 16:00" or the site that has stopped | `/deals?days=7`, `/deals/seen`, `PATCH /deals/{id}`, `/focus-targets` |
| | `/products?c=<node>&f=<filters as JSON>` | Product page with filters, "Watch this", "Check now", own prices | `/products/view`, `/follows`, `/live-checks/estimate` |
| | `/categories/:code?` | Tree with what can and cannot be seen. For a node with `mixed`, or with children: child tiles, then what is worth buying below it. Takes budget, city and size along in the address | `/categories`, `/discover?category=` |
| | `/checks/:id` | Live check: progress, results, keep | `/live-checks/{id}` every 3 s while queued or running |
| | `/listings/:id` | One listing | `/listings/{id}`, `/listings/{id}/plan`, checklist |
| | `/listings` | All listings with filters, sort, paging (was Explore) | `/listings` |
| | `/save-page` | **Save a page** (4.15): what it does and does not do, how to install the extension and its id, the sites with the last save, links to their terms, why it asks about sorting. Linked from stopped sites, from "nothing here" and from Settings, Sites | `/sources` |
| Check a price | `/check`, `/check/:id` | Form, answer, own prices. `/check?tab=own&check=<id>` adds own prices for that check and leads back to it | `/deal-checks`, `/own-prices` |
| Prices | `/market`, `/market/:groupId` | Normal prices over time | `/market/groups` |
| My purchases | `/flips` | Purchases, results, costs | `/flips`, `/cost-profiles` |
| Settings | `/settings/watch`, `/watch/:id`, `/alerts`, `/sites`, `/data` | Watch list, alerts and rules, sites with pages used today, whole market switches, backup, export | existing ones, `/categories`, `/export` |

Old addresses redirect: `/ideas` to `/second-hand`, `/deals` to `/new`, `/focus` to `/settings/watch`, `/explore` to `/listings`, `/sources` to `/settings/sites`, `/rules` to `/settings/alerts`.

**Rules**
- **The number of new finds** (`StatusDto.newDealCount`) stands in the header of every page and is a link to `/new`. When the list has loaded, the page sends the new ones it shows to `/deals/seen`, refreshes the status and keeps them marked as new until the customer leaves. It is called "New on your watch list", not "good deals": some are "Cheap, check it first".
- **Search results** in this order: `link`, `choices` ("Cars · Toyota · 2016 · prius"), `products`, `categories`, `listings`. A tile, a choice or a category with `mixed` opens `/categories/{code}`, all others the product page. When all lists are empty: the main tiles with "Choose what it is".
- **Kinds inside a choice** (`groups`, "Choose one of these"): every line has its name, how many there are, and the price range or the reason: "3 listings, too few to compare", "14 listings, prices too different".
- **Other offers** (`others`) is the third list of the product page and of a live check, shown whenever it is not empty. Each listing has its verdict ("Only at a lower price" with the most to pay where there is one, "Normal price", "Expensive", or why it cannot be compared). When the first two lists are empty, one line says so and this list follows directly. A line of `groups` has "Show them", which opens `/listings?groupId=`.
- **A site with `categoryKnown = false`** is named too: "mymarket.ge: we have not found this category there yet", or with `widerCode` "gancxadebebi.ge: there it is part of Furniture". In the live check estimate the reason `categoryUnknown` says the same. No text claims that a site does not sell something.
- **One component for "nothing here"** (`emptyReason`, `notEnoughReason`, stopped sites): the true reason, then what works now: Check a deal, enter own prices, watch it, Check now when a site can be read. Never "in progress" for something that does not run.
- **Plain words.** Not in the interface: median, comparables, confidence, score, focus target, rule fired, group, sweep, segment, valuation. Instead: normal price, similar listings, how sure we are, watch list, good deals. Code names stay.
- **Verdicts**: `buy` "Good deal" · `checkFirst` "Cheap, check it first" · `negotiate` "Only at a lower price" · `skip` "Normal price" or "Expensive" from `marketHighGel`, and "Not worth it after your costs" when costs are set and it is more than 5% under `marketLowGel` · `notEnoughData` with its reason · `noPrice` · `notValued` "Cannot be compared" · no valuation (null) "Not calculated yet". The doubt `mixedBuildings` has one sentence per type of property (7.10), never "old and new buildings" for land.
- First line of a listing: its position ("12% below 26 similar ones. Similar ones ask 355,000-470,000 GEL"). Then the plan. A profit only when `netProfitGel` is there; with `costsSet = false` the sentence is "room for your costs and profit: X" from `roomGel` with "Enter costs". **No field that is null is calculated in the browser.** "Where to sell" has amounts you would get only for good deals.
- **One advice everywhere** (`useAdvice`): with `mixedBuildings` the amounts and their condition are one sentence, "If it is in the same condition as the others: offer X, pay at most Y. Take off what the repair costs.", for land "If the same may be built there". `skip`: "To sell it again, do not pay more than about X." Telegram has the same (`AlertTexts.cs`).
- **Stopped sites**: a kind without listings says "Its sites do not let us read them" instead of "Not read yet" when a site refused and no other can be read (`isRefused`). The home page names such kinds in one sentence directly under the tiles, but only where the app knew the place on the site, otherwise it would be 44 names.
- "Not alike enough to compare" stands once, above a list or in the notice of the page, not in every row.
- Telegram: a switch or "messages are on" only when `telegramConnected`. Else "New finds are shown here in the app" with a link to connect it.
- Costs open in a dialog where they matter, with names but no amounts: cars (transport, repair, registration, customs), property (notary and registry, agent, repair per m², tax), land (the same without repair), goods (delivery, repair). "Only for this one" is preselected and uses `/plan`. The other choice saves the profile and **names what it changes**: "For all cars", "For all property: flats, houses, land, shops", "For all phones and electronics", "For all car parts", "For all other goods: furniture, tires, clothes and more". Otherwise the delivery of a washing machine silently makes every 60 GEL chair a bad buy. The dialog starts with the saved costs, so saving loses none of them. A cost per m² has its unit, and the amount for this area below it ("500 ₾/m² = 31,000 ₾ for 62 m²"). A saved cost per m² is shown on land too, with "does not count for land". Budget is asked on the home page and kept in the address.
- Fresh or not: one muted line per list, "ss.ge, last read yesterday 23:20". In "Cheap, check them first" every listing has its own "last seen on 2 December" when that is more than 3 days ago.
- "Watch this" says before the click what will happen: how often the sites allow a look (`watchedPagesPerDay`), that a message comes for good deals, and for property and goods without a model: "We cannot see the condition here, so we tell you about cheap ones to check". Stopped sites: one short line on pages they affect.
- `daysOnMarket` states: no day counter where `removalsDetected` is false. "Online since" uses `sitePostedDate`, else "first seen by us".
- Comparables as a short table (price, place, size or year and mileage, age of the ad), 5 rows and "Show all". `copies > 1`: "listed N times". The purchase that exists is shown (`flipId`).
- The form of "Check a price" and of own prices has the fields of 7.8, also "Floors in the building" for flats and "Pieces for this price" for electronics, parts and goods. For tires and rims that one is a choice (1, 2, 4, other) with nothing preselected.
- Own prices always carry the mark "your own price", in a list of their own, never mixed into collected lists.
- Live check: before the start the estimate in words ("ss.ge: up to 4 pages, about 64 ads, about 5 minutes. That uses today's pages for checks"), the choice "Just this once" or "Save and follow", and the stopped sites. If `recent` is set, its results first. While it runs: pages, listings, "Stop". After it: `expiresAt`, and "Save and follow". Opening another page does not stop it.
- Evidence: list "What we checked" with for, against, information and "not checked". Checklist "Before you pay" with links, one tick per point.
- Sites: raising `dailyPageLimit` above 30 (ss.ge above 10) warns that ss.ge limited the app on 2026-12-03 after a few dozen pages. "Continue reading" says what happened and, for `rateLimited`, from when it makes sense.
- Alerts are shown from `code`, `listingName`, `reasons`. `text` is for Telegram. Only its first line (the answer with its doubt) and its price are shown too, because they are stored nowhere else.
- Pickers: leaving the field adds only an exact known value, Enter takes the first suggestion. A value nobody has is allowed and says so. "What is it?" takes only known kinds, and the words of the search lead to them too ("prius", "ბინა").
- Numbers: "140.000" is refused with "Write 140000 or 140,000", because it has two meanings. Only an engine has three digits after the point. A field with a wrong number gives null, also outside a form, so half a number is never used as a filter.
- `src/lib/latin.ts` has the table of `SearchText.cs` for pickers and lists. It also writes places and values of the sites in Latin letters.
- **English only.** All texts are in `src/i18n/en.ts`, and there is no choice of language. A `lang` that an older version left in the browser is not read. `listingName` (`src/lib/listing.ts`) has the rule of `ListingName.cs`, with the same test cases: goods without a brand get the name of the place that their Georgian title names ("Beds and mattresses" for a bed in Furniture), else "Something in Furniture". Part types of myparts.ge and new categories of a site are written in Latin letters, not translated. The countries of myauto.ge have a small table (`SearchText.Romanize`, `latin.ts`). Where a name says only the kind ("Furniture"), `SiteTitle` adds "Title on the site: ...". A test looks for Georgian letters anywhere else on every screen.
- Apple-like, system fonts, one accent colour, light and dark, phone width from 375 px without sideways scrolling, input borders with 3:1 contrast, remove buttons at least 24 px, an `h2` over every list, texts instead of `title` attributes.
- Links to listings: `target="_blank" rel="noreferrer"`. No remote fonts, images or scripts.
- Mock server (`npm run dev:mock`): add all endpoints of 8, with the scenarios of today (all sites stopped, old flats), empty, a running check, and a full one. It says that its data is made up.
- Local development: `npm run dev` (127.0.0.1:5173) proxies `/api` to 5080. Changes are accepted from that address only when the backend runs with `ASPNETCORE_ENVIRONMENT=Development`.

---

## 10. Tests

`dotnet test` needs PostgreSQL running, no internet. `tests/Shared/TestDatabase.cs` creates a migrated database `ge_deals_test_<guid>` and drops it (command timeout 180 s, because a drop waits for a checkpoint and took more than 30 s when all test projects started together). `ApiFactory` starts the real host on such a database, with the worker and Telegram off. Nothing touches `ge_deals`. Sample data is made up and exists in tests only. Fixtures copied from real responses are scrubbed **before** they are saved.

| Project | Must cover |
|---|---|
| Collectors | Scrubber drops every personal field also when nested, unknown fields are dropped, phone formats in titles, dates and VIN untouched · each connector parses its fixture · price 0/1 · rent against sale · NBG quantity 100, weekend, tomorrow's rate · snapshot only on change and heartbeat, no snapshot for a rate move · bump does not change `first_seen` · focus run with a VIP block and the unchanged stop · sweep cap, rolling start, two sources sharing the cap, scope change · removal only after two complete sweeps or a 404, never after a capped, filtered or failed run · reactivation · rate limiter spacing with a fake clock · 401/403/429/challenge blocks the source and no further request is made |
| Valuation | Worked example 7.3 · median and percentiles · bands and their limits · widening to neighbours · below minimum gives no amounts · rentals and no-price excluded · outliers · VIN duplicates · costs not set, percentage costs, site-specific cost · verdict table · confidence table · resale time and trend states on day 1 and with history · budget · channels · every rule signal, all/any, unknown data · currency move is not a drop · no repeated deal · Telegram absent, limit, failure with a fake handler, token never in stored text · health alerts |
| Api | Every endpoint: success, validation, 404 · paging, sort, nulls last · deals grouped by listing · status when empty · worker: due times, order, restart, failing job · origin check · `ContractTests` |
| web | `npm run build` (type check included), `npm run lint`, `npm test`: every screen in four mock scenarios, changes and their request bodies, formatting, no Georgian letters on any screen |

**New in v0.5: what "done" means**

| Part | Must cover |
|---|---|
| Data | **The request of a watched product, a sweep and a live check for laptops, chairs, tires and motorcycles: none, with `categoryUnknown`, while only phones are known; after the category list the right `CatID`, never 69, never without one, and never myparts or myauto · flats: `bina` on ss.ge and type 1 on myhome · Furniture: focus runs take turns, a live check shares its pages, no sweep** · a complete sweep of chairs does not remove sofas · a phone case from an electronics category is stored as goods, `SearchListings` finds it in its node, and a second sighting, with and without a site category, keeps place and kind · a continued site loads its category list at once · "Run now" passes `atOnce` · every run that reads lists has a `category_code` · Every request counts for its kind, also a failed one · **one simulated day of the worker on ss.ge with two watched products: at most 10 requests, focus pages at 3 different times, the rotation advances, a live check at 19:00 still has 4 pages, unused pages go to the rotation after 23:00** (`DailyPagesTests` does it for the numbers alone) · a job without a free page does not start and does not change its time · `nextFocusRunAt` · limit reached: run `DailyLimit`, next day continues at the same page · `rateLimited` and refused are stored differently, nothing resumes by itself · rotation: order, newest page once a day, position after an error, switches above a node, never removes a listing · new site category gets its place by each of the 4 rules · live check: first in the queue, cancels a rotation and queues a cancelled focus run again, stop, progress, known listings continue their history, unknown ones are in no other table, expiry, keep moves them once · **first calculation: after the upgrade the listings have verdicts when the app answers its first request, with the worker off; nothing is calculated when there are some already; a failure does not stop the start** · quantity from the title, never from mymarket's field (its 20 phones) · VIN request holds 11 characters · versions on a changed title or attribute and none otherwise · backup: file, failed program, keeping 14 and one per month, other files untouched · CSV quoting, formula cells, wrong name · the hosted worker starts and runs one job |
| Advice | Both worked examples of 7.3 · **new costs with `everything = true`: a listing that was not seen again has a new `netProfitGel` and `maxBuyGel`; with `false` it is not touched** · groups without any price say how many and why, on the product page, in a live check and in `/market/groups` · **five own prices of chairs without a name give a range with low confidence, four do not, and another condition or size does not count** · a brand from `category-tree.json` gives a group before any brand is stored · an entered building status alone does not prove a flat, 12 with the same status do · verdict table with every doubt · **a cheap plot and a cheap shop with 15 similar ones are `CheckFirst` without a profit, from ss.ge and, with one and the same building status, from myhome; `goodDeal` fires for both** (`ValuationServiceTests` still expects no `MixedBuildings` for a plot: that is rule version 1) · a plot ignores a saved cost per m² and counts one entered for it, a flat counts both · **1,000 groups of random prices (spread 0.10 to 0.45, 16 to 60 items) give less than 5% `Buy`, without costs and with 10%** · **planted bargains: for spread 0.20 and 0.30 and costs of 0, 5 and 10% some price gives `Buy`**, so the first test cannot pass with "never" · real estate stays at 30%, and nothing is `Buy` at 45% below or more · product page: Vake 2 rooms and Prius 2015-2018 with cleared and uncleared cars show the price of one named group, a price filter does not change it, two districts give none · **a choice with only `Skip`, `Negotiate` and listings without a group returns them in `others`, in that order and one per item, also in a live check that stores nothing** · `judgedCount` without the listings of a group that has no price · live check with the same choices · check-first lists with listings last seen 10 days ago, good deals without them · `goodDeal` for a flat without building status and for goods alike by title, not for a suspicious one or an old ad · first evaluation is `Seen`, later ones `New`, `/deals/seen` · an old `new` deal is in `/deals` · mixed nodes: 400, and `/discover` below them finds cars · one absurd price is never first · a project ad, first floor, low building, mileage · own prices 4 and 5, mixed with collected ones, never in `market_prices` · **own prices of one tire and of sets of four are not mixed, a chair without quantity is one chair, an entered flat in a 2-floor house is not compared with ordinary ones** · groups without a listing and old deal alerts are not shown · goods with and without a model, title signature, broken items · products and their counts · search in both alphabets, link, number · each `EmptyReason` · budget, city, size · live check results are not written · first evaluation sends nothing, the same item twice gives one deal · deleting a rule and a target during an evaluation · 200,000 listings: discovery under 300 ms, a page with 20 changed listings recomputes in seconds |
| Web | Every screen in every mock scenario, without Georgian letters except in titles of the sites · the number in the header, its list, and 0 after it was opened · "prius", "toyota", "iphone 13" with an empty database end on a page that says why and what works · the tile Vehicles leads to cars · no amount where the API sent null · a product without good deals shows its other offers · the costs dialog names what it changes, and "only for this one" is preselected · the form asks for pieces and for the floors of the building · empty states name the right reason · live check from estimate to keep · 375 px · no forbidden word in `en.ts` |

**"Save this page" (4.15): what "done" means**

| Part | Must cover |
|---|---|
| Extension (`web/tests`, with `npm test`: `page.js` is run on the page fixtures) | The fixtures of ss.ge and myhome have data but no cards: the test adds made-up cards and says so · the result is equal to `tests/Shared/PageImport/{site}.json`, **which the .NET tests use as the body**, so both sides are tested with the same content · no `FAKE_` value, phone, user id, street, description or photo in what is sent · data without a visible card is not sent, a card without data is sent without data · hidden card, link to another host, two cards of one id, one link around the whole list · amounts: spaces, commas, decimals, `38.000`, m², month, no sign, `1.8 ლ`, "5 days ago" is no rate, and for myauto thousands, "from", two prices with one sign, two numbers in one, a switch for the currency in every order, instalments, customs and down payment on the same line and on the line before or after, an unknown word before the amount · a page older than 30 minutes sends nothing · "I answered wrong" sends exactly the counted listings · myauto: two fuels give none, other lines are not sent · a page without listings · window: titles with HTML are text, nothing is read before the click, Save only after the answer, app not running, app refused, other site |
| Manifest | Exactly the permissions of 4.15, no content script, no background, the `key` gives the id in `LocalOnly.cs`, no address in the folder but the app, the sites and the links to the terms |
| Collectors | The price rules 1 to 4 with each reason · the old price on a card does not confirm old data · a wrong "No" is taken back save by save, not what the app saw later · rising prices are seen although the answer was "No" · changed price on the card with old data: `reload` · second save: no snapshot, changed price: `Change`, after 24 hours `Heartbeat` · a collected listing continues with the same id · a card empties no field and gives no version · other currency within 3% is no change · unknown model, "Prius Plus" · rentals · `store: false` leaves every table as it was, also `source_categories` and `catalog_options` · listings that are not on the page stay active, their `missed_sweeps` too · a stopped source stays stopped with the same date, `source_usage` and `sweep_states` unchanged · **no request is sent: the fake network fails every one** · seller data and phones put into every field of the body are in no table, file or log |
| Valuation | 20 listings of a price page change no normal price, but get a verdict from 15 ordinary ones · ordinary ones older than the window do not count, also when the cheap ones were saved again · a car without the side of the wheel is never `Buy` · detection: rising, falling, random, few prices, paid ads first, the address |
| Api | The table of origins in 4.15, also the other methods · after "I answered wrong" every number is as before the save · limits: size (real server), number, depth, wrong ids, foreign host, `http`, a link of autopapa to another host · no rate: 409 · after a save the listing is in `/listings` with `savedAt`, health and last reading are unchanged, advice is there after the job · migration with rows in the table: `market_seen_at = last_seen`, all else equal, and the normal prices are equal after the next calculation |
| Web | `/save-page` at 375 px, "You saved it on ...", the kind `Import` in the log of readings |

Not covered by any test: the real pages. That is the check at the end of 4.15. The way from the window of Chrome to a local server was looked at once by hand (4.15).

`MarketDataTests` covers the shared base: search text, tree file, seeder keeps the user's choices, `ListingSearch` equals `FocusFilters`, `Follows`, one kind per choice, protected history, and the upgrade with rows in the tables, down and up. `SearchChoicesTests`: what typed words lead to, with and without data. `CategoryCoverageTests`: which sites and site categories belong to a place, counts, progress, last reading, sight. `DailyPagesTests`: the parts of a day.

`EndToEndTests` runs everything except the network and the clock: answers in the format of the sites, worker, prices, rules, and what discovery, the product page, deals, listings and the watch list return. `CustomerPathTests` goes the way of a customer after the first start, with the four TNET sites stopped: choose a product and see its deals, a product without data, check a deal, own prices, watch it. `EmptyDatabaseTests` asks every screen's endpoints on the first day.

---

## 11. Run

`scripts/start.ps1` and `scripts/stop.ps1` do everything (see `README.md`). `stop.ps1` finds the app by the full path of this project's `GeDeals.Api.dll` and PostgreSQL by its data folder, so nothing else is stopped. By hand:

```bash
source /c/Users/giorg/ge-deal-tools/env.sh
cd /c/Users/giorg/OneDrive/Desktop/Personal/ge-deal-tracker

# PostgreSQL, only if it is not running
/c/Users/giorg/ge-deal-tools/postgres/pgsql/bin/pg_isready -h 127.0.0.1 -p 5433 || \
  /c/Users/giorg/ge-deal-tools/postgres/pgsql/bin/pg_ctl -D C:/Users/giorg/ge-deal-tools/pgdata \
    -l C:/Users/giorg/ge-deal-tools/postgres.log -w start > /c/Users/giorg/ge-deal-tools/pg_ctl.log 2>&1 < /dev/null

(cd web && npm install && npm run build)      # once, and after UI changes
dotnet run --project src/GeDeals.Api          # http://127.0.0.1:5080, starts collecting
Worker__Enabled=false dotnet run --project src/GeDeals.Api   # calls no site, still calculates and saves the daily backup
```

The app applies migrations and adds missing configuration at start. It serves `web/dist`, so build the web app **before** starting it.

```bash
dotnet build GeDeals.sln
dotnet test GeDeals.sln
dotnet tool restore                           # once, for dotnet-ef
dotnet dotnet-ef migrations add <Name> --project src/GeDeals.Core -o Data/Migrations
```

**Never run `dotnet-ef database update` or `database drop`.** They always use `ge_deals` from the secrets file; no environment variable changes that. To try a migration on a copy: `dotnet-ef migrations script <from> <to> -o up.sql`, then `psql -d ge_deals_test_<name> -f up.sql`.

Configuration: `.secrets/appsettings.Local.json` (git-ignored) holds `ConnectionStrings:Default` and optionally `Telegram:BotToken` and `Telegram:ChatId`. Never print or log its values. Only http://127.0.0.1:5080 is opened.

---

## 12. Open points

- **Only gancxadebebi.ge (some goods) is read.** The other six are stopped. autopapa.ge answered the first request of the app with a Cloudflare challenge (403) on 2026-12-03 at 06:42, although the research requests of that day got pages. It starts as stopped in a new database. myauto, mymarket, myparts and myhome refused with a Cloudflare challenge (403) on 2026-12-02 and again on 2026-12-03 at 00:14. ss.ge said on 2026-12-03 at 00:24 that it limits requests, after 22 pages on that evening. Only the user continues a site, and nothing is built to get around a refusal.
- So flats, phones, parts, wheels and most furniture get no new prices until a site answers again. For them the app works with the stored flats (with their date), "Check a deal", own prices, evidence and checklists. gancxadebebi.ge has few goods and often no price (`research/new-sources.md`).
- autopapa.ge has no terms of use for its website. Its market rules were read and do not forbid reading. Its robots.txt allows the pages we read, but the site refused the app, and that counts.
- Neither of the two newer sites says the seller. Most cars of autopapa.ge stand on one market (Rustavi) and its lists have no VIN, so "where to buy" has few places and the same car on myauto.ge would not be noticed as one.
- With 10 pages a day ss.ge is read thinly. A full pass of its flats is not realistic, and the interface says so. Whether even that is accepted for days is unknown.
- The myauto, mymarket, myparts and myhome connectors have never read a live answer through the app.
- The category list of mymarket is not in the common tree yet, only phones. It is filled when the site can be read (4.11). Until then most nodes have no site category, so a live check or a watched product for them asks nothing, and the page says it. Complete today: cars, car parts, phones and the six types of property on ss.ge and myhome.
- **Tires and rims are looked for on mymarket only.** myparts.ge may have them in another path than `nawilebi/manqana` (unverified). When the site can be read: check its paths, and if it has them, add it to the sites of general goods and let its connector give the kind by the path.
- Below which main category mymarket has its appliances is unknown. It does not matter any more, because the kind follows the place (4.11).
- Direct checks exist for myauto only. On the other sites a listing is removed only after complete sweeps on two days.
- **Land, shops and hotels are never more than "check first"**, on any site. Whether ss.ge or myhome can filter by permitted use or state is (unverified). The customer finds these points in the checklist.
- ss.ge gives no building status in its lists, so its flats are never more than "check first". Whether its search accepts a filter for the condition is not checked.
- Not opened by us (unverified): most links of the checklists. US recalls answered 403 and are not built.
- The reader of Geostat was built from one release (third quarter of 2026). That the headings and the layout stay the same is (unverified) until January 2027. A change is an error, never a wrong number.
- Numbers that are our choice and need real sales to check: margin 10%, suspicious from 30% (with costs up to 45%), 12 similar ones, spread 0.40, old ad 90 days, parts of the daily limit.
- **Looking 3 times a day on ss.ge is slow** for "tell me first". More is only possible with a higher daily limit, and that is the user's decision.
- The names in `category-tree.json` (about 100 makes, brands and models) are our own list of common ones. A name that is missing still finds its make, or the main categories.
- The HTTP client sends the browser-like `User-Agent` of the research (`CollectorsRegistration.cs`), except to the two newer sites, NHTSA and Geostat, which get `PersonalPriceReader/1.0`.
- Terms of use of TNET and ss.ge: not checked (see `PRODUCT.md`).
- Everything marked (unverified) above, mainly: site parameters for model, district, brand and part make; the id tables of myauto; the meaning of `for_rent`; the currency of myauto's estimate; the cities of mymarket; the currency rule of myparts; the filters of myhome; detail calls of mymarket, myparts, ss.ge and myhome.
- The PC must be on for collection and backup to run.
- **"Save this page" was designed without opening a site** (4.15). Open until a person tries it: the visible cards of all sites but autopapa, the data inside the pages of mymarket and myparts, and the addresses of listings on myauto. A site can also change its page at any time. Then the window says that it cannot read it.
- Found while designing 4.15, not changed: a watched product with a price filter sends that filter to myauto, and its pages count for the normal price. With `market_seen_at` this can be corrected when myauto can be read again.
