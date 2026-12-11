# GE Deal Tracker: Technical flow

How the app works, step by step, for version 0.10. Written on 2026-12-07, the day the app on this PC was upgraded to 0.10 (09:37 Tbilisi time). Section 15 and the parts marked "0.11" were added on 2026-12-08 for version 0.11, the USA market, which ran from that day until the PC restarted on 2026-12-09, with the USA off and no key: they come from the code and its tests, not from a US source. Section 16 and the parts marked "0.12" were added on 2026-12-09 for version 0.12 (easier screens and dashboards), which ran on this PC from 2026-12-10. Section 17 and the parts marked "0.13" were added on 2026-12-11 for version 0.13 (disappeared goods, how ideas did, messages on the phone, books, help me sell, when prices move, server mode), which **runs since the upgrade of 2026-12-11 at 17:14**. Section 18 and the parts marked "0.14" were added on 2026-12-12 for version 0.14 (US Shopify shops), which is built in the working folder but **not running yet**: they come from the code and its tests, and from build samples of 18 real US shops.

This guide follows the data: from a page of a shop to a price in the database, to a verdict, a message, a backup. It names the classes that do each step, so you can open the code. It does not repeat every rule: each section links to the detailed document.

The other guides:

- [1. Product](1-product.md): what the app does for its owner, screen by screen.
- [2. Business](2-business.md): why, for whom, and what it is worth.
- [3. System design](3-system-design.md): the parts, the database tables and the decisions behind them.
- **4. Technical flow** (this one).

Numbers marked "seen" come from the running app (`GET http://127.0.0.1:5080/api/...`) on 2026-12-07 at about 09:40, a few minutes after the upgrade. They are rounded. "Not proven" means it is in the code and the tests, but nobody has watched it work on real data yet.

Contents: [1 Who does what](#1-who-does-what-and-when) · [2 A reading round](#2-a-reading-round-of-a-shop-site) · [3 Update now](#3-update-now-end-to-end) · [4 Search](#4-search) · [5 Same product](#5-joining-the-same-product-across-shops) · [6 Good price](#6-a-good-price-verdict) · [7 Spend my budget](#7-spend-my-budget) · [8 Alerts](#8-alerts-and-messages) · [9 Money brief](#9-the-money-brief) · [10 Backup](#10-the-daily-backup-and-the-checked-restore) · [11 Start, upgrade, way back](#11-start-upgrade-and-way-back) · [12 A copy](#12-a-copy-on-another-port) · [13 Build, test, logs, data](#13-build-test-logs-and-data) · [14 Code map](#14-code-map) · [15 The USA (0.11)](#15-the-usa-011-from-a-search-line-to-a-landed-price-and-an-idea) · [16 Dashboards (0.12)](#16-dashboards-012-from-a-price-period-to-a-chart) · [17 Version 0.13](#17-version-013-a-disappearance-a-mark-a-message-the-books-an-ad-a-season-a-login) · [18 US shops (0.14)](#18-version-014-a-page-of-a-us-shop-from-the-request-to-the-screen)

---

## 1. Who does what, and when

One program (`GeDeals.Api`) runs on this PC. It listens on `127.0.0.1` only, so no other device can reach it. Inside it, three kinds of workers run side by side.

```mermaid
flowchart LR
    B["Browser<br/>React app"] -->|"HTTP /api"| API["Endpoints<br/>GeDeals.Api"]
    X["Chrome extension<br/>Save this page"] -->|"POST /api/page-imports"| API
    API --> DB[("PostgreSQL<br/>ge_deals, port 5433")]
    W["CollectionWorker<br/>one job at a time"] --> DB
    L["ShopLanes<br/>8 lanes for shops<br/>+ 1 for a new shop<br/>+ 1 for the USA (0.11)<br/>+ 1 for US shops (0.14)"] --> DB
    W -->|"second-hand sites,<br/>rates, evidence"| WEB(("Websites"))
    L -->|"shop sites"| WEB
    L -->|"0.11: eBay and Best Buy APIs,<br/>owner's key"| US(("US APIs"))
    L -->|"0.14: UsDoor, one at a time"| USS(("US Shopify shops"))
    W -->|"optional"| TG(("Telegram"))
    L -->|"optional"| TG
    API -.->|"Wake"| W
    API -.->|"Wake"| L
```

- **Endpoints** answer the screens. They read the database and never call a site. When you ask for work (for example "Update now"), they write a row and wake the workers.
- **`ShopLanes`** read shop sites: up to 8 sites at the same time (setting "lanes", 8 seen), never the same site twice at once. A ninth lane reads a shop that you are adding ([section 2.3](#23-two-other-ways-in-save-this-page-and-add-a-shop)). In 0.11 one more lane asks the US APIs ([section 15](#15-the-usa-011-from-a-search-line-to-a-landed-price-and-an-idea)). In 0.14 one more lane reads US Shopify shops, one request at a time ([section 18](#18-version-014-a-page-of-a-us-shop-from-the-request-to-the-screen)).
- **`CollectionWorker`** runs everything else, one job at a time. `JobRunner.NextAsync` picks the next job in this order:

| Order | Job | When |
|---|---|---|
| 1 | `Backup` | No daily dump of today yet (so right after midnight in Tbilisi), retried after 1 hour |
| 2 | `SourceDays` | Once a day from 06:00: one data-health row per site |
| 2a | `KindIndex` (0.12) | From Monday 06:00 while a full week is not written: the price index per kind ([section 16.3](#163-prices-by-kind-the-job-kindindex)) |
| (beside) | Checked restore | Sundays from 05:00, if today's dump exists ([section 10](#10-the-daily-backup-and-the-checked-restore)) |
| 3 | `Rates` | Exchange rates, every 6 hours |
| 4 | `LiveCheck` | "Check now" of second-hand, waiting |
| 5 | `Catalog` | Categories of second-hand sites, weekly |
| 6 | What you asked for | Jobs in `JobQueue`, for example "judge all prices again" after a settings change |
| 6a | `Changes` (0.12) | At once after a start, then every 30 minutes; an hour after a failure: price changes found ([section 16.2](#162-biggest-changes-the-job-changes)) |
| 7 | `Focus`, `Sweep`, `Check` | Second-hand watch list |
| 8 | `Valuation` | Second-hand advice, once a day |
| 9 | `Facts` | Sort all goods again after the rule files changed |
| 10 | `ShopVerdicts` | Judge all shop prices again, when the table `finds` is from an older version (or when it is queued as in row 6: "What a good price is" changed, a lane's judging failed, or `POST /api/finds/build`) |
| 11 | `ShopDay` | Once a day: judge again only what changed with time (offers that ended, prices that got old) |
| 12 | `Niches` | Every 4 hours, or 15 minutes while none was found |
| 13 | `Brief` | Money brief, once a day from 08:00 |
| 14 | `Evidence`, `Recompute`, `Rotation`, `Expired` | Geostat and others, slow reading of second-hand, cleanup |

In 0.11, while Georgia is switched off in Settings, Markets, `LiveCheck` and `Catalog` do not run, and no Georgian site is read (`InMarketsOn` in `ReadingPlan`, `PageReader` and `SiteClient`); `Rates` and `Evidence` (National Bank, Geostat, NHTSA) still run. The two jobs of 0.12 read no site, so they run also when reading is off (`Worker:Enabled=false`, or a copy on another port).

Time in the app is Tbilisi time (UTC+4, `TbilisiTime`). A "day" is a Tbilisi day.

The second-hand side (listings of ss.ge, myauto and others) has its own reading jobs. Six of its seven sites were stopped by the sites themselves, so this guide follows the shops. Second-hand reading is described in [TECHNICAL.md, section 4](../TECHNICAL.md#4-collecting) and [5](../TECHNICAL.md#5-worker).

---

## 2. A reading round of a shop site

A **list** is one category page of a site (for example "Milk" or "Laptops"), with its pages 1, 2, 3 and so on. A **round** of a site is one pass over all its lists. A site gets a few pages a day, so a round takes days: seen on 2026-12-07 (`roundDays` in `/api/sources`), 82 sites finish a round in 1 day, 79 in 3 days, 64 in 6 days, and 26 need more than 10 days (17 of them on and not stopped).

### 2.1 The whole flow

```mermaid
sequenceDiagram
    autonumber
    participant Lane as ShopLanes (one lane)
    participant Reader as ShopReader
    participant Plan as ShopPlan
    participant Client as SiteClient
    participant Lim as SiteLimiter
    participant Site as Shop website
    participant Ing as ShopIngestor
    participant DB as PostgreSQL
    participant Judge as ShopPriceService etc.

    Lane->>Reader: NextAsync(busy sites)
    Reader->>DB: open "Update now"? (they go first)
    Reader->>Plan: Next(all sites, busy, now)
    Plan-->>Lane: site code
    Lane->>Reader: ReadAsync(site), up to 20 pages
    loop each page
        Reader->>Client: SendAsync(address)
        Client->>DB: robots.txt known and younger than 24 h?
        Client->>Site: GET /robots.txt (if not)
        Client->>Client: path allowed? crawl delay?
        Client->>Lim: wait for the pause of this site
        Lim->>DB: pages left today? count +1 in source_usage
        Lim->>Site: GET page
        Site-->>Client: answer
        Client->>Client: refusal? (401, 403, 429, captcha) -> stop site
        Reader->>Reader: redirect? (moved list, home page)
        Reader->>Reader: connector reads the cards
        Reader->>Ing: ApplyAsync(drafts)
        Ing->>DB: item, product, price period (one transaction)
        Reader->>DB: where the list goes on (shop_lists)
    end
    Reader->>DB: run row (collection_runs), site trouble
    Lane->>Judge: health alerts, judge the touched products, My list, messages
```

### 2.2 Step by step

| Step | What happens | Code |
|---|---|---|
| **Choose the site** | `ShopPlan.Next` takes, in this order: sites with something needed today (a watched product, a daily list) and no failure today; then sites never read; then the site that has waited longest. Groups of sites take turns. A site is skipped when it is off, stopped, waits for an answer about robots.txt, failed 3 runs today, has no pages left today, did not answer for 14 days, or its "read every N days" is not due. | `Collectors/Shops/ShopPlan.cs`, `ShopReader.NextAsync` |
| **Choose the page** | `ShopPlan.NextOf` picks pages of tracked products first, then lists that must be read daily, then pages of "ideas" (goods that fell far on pricechek.ge), then the next page of the round. Where each list stands is in the table `shop_lists`. | `ShopPlan.NextOf` |
| **Pages of the day** | Each site has a daily page limit (40 for 231 of 275 sites, seen). Until 20:00 the round leaves 1/20 of it free for "Update now" (2 of 40). robots.txt has its own 4 requests a day. Every request is counted **before** it is sent, in `source_usage`. | `Core/Config/DailyPages.cs` (`Free`, `Reserved`) |
| **Rate limit** | One request at a time per site. Between the end of one request and the start of the next: the site's pause (5 seconds for 263 sites, seen; never below 3), times a random 1 to 1.5. | `Collectors/Http/SiteLimiter.cs` |
| **robots.txt** | Read before any page of a shop, kept for 24 hours. A forbidden path is never asked, and stops the site until you look. A crawl delay above our pause raises our pause; above 600 seconds the site is stopped. A robots.txt that is a web page asks you "Read it without a robots.txt?" and nothing is read until you answer (new in 0.10). | `SiteClient.CheckRobotsAsync`, `Http/Robots.cs` |
| **Rules page** | Once in 30 days the shop's terms page is read again. If it now speaks more about programs or copying, the site stops until you read it. | `ShopReader.CheckRulesAsync` |
| **Ask the page** | Plain anonymous GET. A refusal (401, 403, 429, 202, a captcha or challenge, a redirect to a login page) is never retried and stops the site ("Stopped by the site") until you press "Continue reading". A server error or network error is tried once more after 10 seconds. | `SiteClient.SendAsync`, `RefusalReason` |
| **Redirects** (0.10) | A list that moved for good (301, 308) on the same site is read at its new address, and the address is kept. Sent to the home page or another list: that page is empty; on a second day it closes the list. Sent to another site: left out until you choose "Leave it out" or "Read it again". 302 and 307 close nothing. | `ShopReader.MoveAsync`, `Core/Shops/ShopMoves.cs` |
| **Parse** | A connector turns the page into drafts: title, price, old price, stock, barcode, maker code, size, site category, link. 13 sites have their own connector; the 252 sites of `shop-sites.json` are read by one generic reader, driven by their row there (WooCommerce 106, HTML 62, CS-Cart 30, JSON 30, Shopify 11 and others, seen). If most cards cannot be read, the page counts as changed. | `Collectors/Shops/*Connector.cs`, `ShopSystemConnector.cs`, `Shops/shop-sites.json` |
| **Personal data** | Phone numbers in titles are blanked. Pictures, descriptions and seller names are not stored. | `ShopIngestor.CleanTitle`, `Catalog/PhoneNumbers.cs` |
| **Kind** | Which kind the good is ("Laptops", "Milk"): first what you chose for that site category, then the site's category, then the words of the title. A category of accessories never gives a device. A cheap "laptop" (below the device price of the kind) with "hub" or "case" in its title is an accessory (0.10). Between two kinds nothing is guessed: it stays in the group above. | `Core/Shops/ShopKinds.cs` (`Judge`), `shop-kinds.json` |
| **New or used** | One rule for all shops: "replica" is a copy; "used", "like new", "მეორადი" is used; "open box", "refurbished" is opened; a title with "Battery 92%" and a cycle count above 0 is used (0.10); otherwise what the shop is known for (most shops: new). Every doubt is "not said", which is compared with nothing. | `Core/Shops/ShopConditions.cs` |
| **Store** | One page is one transaction. The item (one thing at one shop on one site) is found or made, then its product ([section 5](#5-joining-the-same-product-across-shops)), then its price. | `Core/Shops/ShopIngestor.cs` (`ApplyAsync`, `StoreAsync`) |
| **History** | One row of `shop_prices` is one **period** with the same price. A new look at the same price only moves the end of the period and counts one more look day. A new price starts a new period. A sold-out item gets no price look. Stock changes are kept per day in `shop_stock`. | `ShopIngestor.SavePrice` |
| **End of a list** | When a whole round of all lists is done, an item that none of them had since then is marked gone (`gone_on`), and its history stays. A round that brings less than half the cards of the last whole round marks the site "Few cards". A shop with almost nothing in stock is marked "Sold out", and its prices prove nothing. | `ShopReader.StoreAsync`, `GoneAsync`, `CheckStockAsync` |
| **Health** | Every run writes a row in `collection_runs` (pages, items, new, changed, status, error). A site that keeps failing gets a "trouble" (page changed, no answer, few cards, sold out, no robots). A page that could not be read is kept for 7 days in `%USERPROFILE%\ge-deal-tools\failed-pages`, without phones and e-mail addresses, so a reader can be fixed without asking the site again (0.10). A stopped or failed run makes a health alert, at most one per site and kind a day. | `PageReader.RunAsync`, `ShopReader.SaveTroubleAsync`, `RawStore.SaveFailedAsync`, `AlertService.CheckHealthAsync` |
| **Judge** | After the run, the lane judges only the products it touched, checks "My list", purchases (hold or sell) and new chances. Only one lane judges at a time. | `ShopLanes.JudgeAsync` |

A real run (seen in `/api/sources`): 2nabiji.ge, run 934, started 2026-12-07 at 00:11 Tbilisi time, 20 pages in about 2 minutes, 206 items, status "ok". That site has 884 goods and its round takes 6 days.

Every morning from 06:00 the job `SourceDays` writes one row per site: goods, goods seen in the last 2 days (`seen_2d`, kept as in 0.10) and, from 0.13, in the last 7 days (`seen_7d`), stock unknown, not recognised, failed runs, pages of yesterday. "New and gone since yesterday" in Data health comes from two such rows. Seen on 2026-12-07: 275 rows written at 09:37, 98% of the goods seen in the last 2 days.

**0.13: the share is of 7 days.** Data health and Data today show `seen_7d`: a price is current for 7 days and a planned round ends within 6, so 2 days measured the length of the rounds rather than the reading. The migration `Version013Fresh` only adds the column and fills old rows where it is sure (abroad: the old number; in Georgia: a site whose first good was read at most 7 days before the row); other old rows stay empty, "not counted that day". A day with such a row among rows with goods has no share, so a share never rests on fewer goods than the day shows. A full share does not prove that nothing failed: the goods of a site that stopped count as seen for up to 7 days, and "Sites that need a fix" shows it at once.

More: [TECHNICAL_SHOPS.md, section 8 (reading)](../TECHNICAL_SHOPS.md#8-reading), [6 (prices and history)](../TECHNICAL_SHOPS.md#6-prices-and-history), [4.1 (kinds)](../TECHNICAL_SHOPS.md#41-kinds), [28.3 (kinds in 0.10)](../TECHNICAL_SHOPS.md#283-kinds-the-product-before-its-accessories), [PLAN_0.10.md, section 4 (broken sites)](../PLAN_0.10.md#4-sites-broken-sites-back).

**0.14: US shops are not read this way.** A source of reader `shopify-us` is refused by `SiteClient`; the US lane reads it through `UsDoor` into its own tables: [section 18](#18-version-014-a-page-of-a-us-shop-from-the-request-to-the-screen).

### 2.3 Two other ways in: "Save this page" and "Add a shop"

**Save this page.** You open a page in your own Chrome and click the extension (`extension/`, version 1.3). It reads the open page once; neither the extension nor the app asks the site. The window sends what it read to one of three routes (`Api/Endpoints/PageImportEndpoints.cs`). They accept only the extension's origin (`LocalOnly`), at most 512 KB and 200 items.

| Route | Sent for | What the app does |
|---|---|---|
| `POST /api/page-imports` | The listings of a second-hand page (`page.js`) | `PageImporter`. With `store: false` it only answers what it would store (the same code, in a transaction that is rolled back). With `store: true` the listings are stored as seen by you, and their categories are queued for `Recompute` |
| `POST /api/page-imports/take-back` | Listings saved by mistake | Gives them back their "seen" date of before, and queues their categories for `Valuation` |
| `POST /api/page-imports/shop` | One product of a shop (`shop-page.js`) | `ShopPageImporter` reads the standard product data of the page (JSON-LD or OpenGraph, `StandardProduct`) and the GEL amounts that stand visibly on it. The price must be the one in the largest letters and match the data. Stored through `ShopIngestor` like a read page, with `read_on` = `saved`; the product is judged at once, and "Track this price" puts it on My list |

Sites that forbid programs or refused us (`extension/shop-rules.json`) are refused twice: by the extension before it reads the page, and by the app. A shop new to the app needs your tick that you looked at its rules. Details: [TECHNICAL.md, 4.15](../TECHNICAL.md#415-save-this-page-v06) (second-hand), [TECHNICAL_SHOPS.md, 11.2](../TECHNICAL_SHOPS.md#112-save-this-page-the-reader-of-standard-product-data) and [16](../TECHNICAL_SHOPS.md#16-extension) (shops).

**Add a shop.** The page "Add a shop" (`/settings/sites/add`, `AddShopPage`) lets you give the address of a shop the app does not know. `ShopLooker` (`IShopLookService`) does it in steps, and the ninth lane (`ShopLanes.LookNextAsync`) does the asking:

```mermaid
sequenceDiagram
    autonumber
    actor You
    participant EP as SourceEndpoints
    participant Look as ShopLooker
    participant Lane as ShopLanes (ninth lane)
    participant Site as Shop website

    You->>EP: POST /api/sources/looks (address)
    EP->>Look: BeginAsync (asks no site)
    Look-->>You: refused if known, forbidden, refused, second-hand or only by hand, else a row in sources with a "look"
    Lane->>Look: NextAsync, ReadAsync
    Look->>Site: robots.txt, start page, rules page (SiteClient)
    Look-->>You: WooCommerce, CS-Cart or Wix? (else "only by hand") and the rules to read
    You->>EP: POST /api/sources/looks/{code}/rules (your answer)
    Lane->>Look: ReadAsync
    Look->>Site: one or two pages of goods
    Look-->>You: up to 10 goods as a preview
    You->>EP: POST /api/sources/looks/{code}/save (kinds, new or used, codes)
    EP->>Look: SaveAsync: a row for the generic reader
    Note over Lane: from now on the 8 lanes read it like any other site
```

Every request of a look goes through `SiteClient` (robots.txt, the pause, the count) and the whole look may ask at most 6 times (`SiteLook.MostRequests`). A look that failed can be started again: within 30 days it goes on with the requests left, after that it gets 6 new ones. `GET /api/sources/looks/{code}` shows where it stands. Seen on 2026-12-07: no shop was being added (no source with a look in `/api/sources`). More: [TECHNICAL_SHOPS.md, 23.5](../TECHNICAL_SHOPS.md#235-add-a-shop), [PLAN_MARKET.md, 3.5](../PLAN_MARKET.md#35-add-a-shop-by-its-address).

---

## 3. Update now end to end

"Update now" reads one product, the goods of a search, or one site again **now**, instead of waiting for the round. It is new in 0.10. It uses the same doors as the round: robots.txt, the pause, the pages of the day.

```mermaid
sequenceDiagram
    autonumber
    actor You
    participant Web as Web page
    participant EP as UpdateEndpoints
    participant Svc as ShopUpdates
    participant Reader as ShopReader
    participant DB as PostgreSQL
    participant Lane as ShopLanes
    participant Site as Shop website

    You->>Web: press "Update now"
    Web->>EP: POST /api/shops/updates/estimate
    EP->>Svc: EstimateAsync
    Svc->>Reader: PlanUpdateAsync (asks no site)
    Reader-->>Web: per shop: pages and time, or "not now" with a reason and a day
    You->>Web: confirm
    Web->>EP: POST /api/shops/updates
    EP->>Svc: AskAsync
    Svc->>DB: row in shop_updates, state "waiting"
    EP->>Lane: Wake
    EP-->>Web: 202 Accepted
    Lane->>Reader: NextAsync: an open update goes first
    Reader->>DB: site state "reading"
    Reader->>Site: its pages (SiteClient, may use the reserved pages)
    Reader->>DB: ShopIngestor stores prices (not as a round)
    Reader->>DB: per site "Same price." or "New price: ..."
    Lane->>Lane: judge the touched products
    loop every 3 seconds while open
        Web->>EP: GET /api/shops/updates/{id}
    end
```

The rules, from the code:

| Rule | Value |
|---|---|
| What is read for one product | Its own product page, where the reader has one; else the list page where it was last seen (`list_page`, kept with each item since 0.10) |
| A search | At most 20 goods of the page shown, 3 pages per site, 10 sites |
| A site | At most 20 pages, in the order of its round, or only the lists of one kind |
| Refused at once | The same update within 10 minutes; 5 updates already open; nothing can be read now; reading switched off (a copy, or `-NoCollect`) |
| "Not now" reasons | Site off or waiting for its rules, stopped, robots.txt question, page changed, no pages left today (then: tomorrow), page not learned yet (then: the day of its next round) |
| Option | "Do it first tomorrow": waits until midnight |
| Stop | `POST /api/shops/updates/{id}/stop`: a site that is reading finishes its page and keeps it |
| The round | Is not moved. An update marks nothing gone, learns no list, and its runs do not count as a day of the round |
| Kept | 30 days |

**Not proven:** Update now never read a real page before the upgrade. Most goods can only be updated after the next round of their list has stored their page number (about 5 to 6 days for most sites, more than 10 for the 17 slow sites that are on, seen in `/api/sources` ([section 2](#2-a-reading-round-of-a-shop-site)); the projection in [HANDOFF](../HANDOFF.md#not-proven-in-010), made at another moment, says 18). The 5 readers with product pages (own CS-Cart, Dressup, Topsport, Pricechek, Europroduct) can update at once. Seen: no update was open at 09:41 on 2026-12-07.

Code: `Api/Endpoints/UpdateEndpoints.cs`, `Collectors/Shops/ShopUpdates.cs`, `Collectors/Shops/ShopReader.Updates.cs`. Plan and wording: [PLAN_0.10.md, section 7](../PLAN_0.10.md#7-now-update-now), how it was built: [TECHNICAL_SHOPS.md, 28.4](../TECHNICAL_SHOPS.md#284-now-update-now).

---

## 4. Search

There are two searches. Both read only the database.

- The search field on Home (`GET /api/shops/search`, `ShopViewService.SearchAsync`): kinds and products, with a first answer.
- The Find page (`GET /api/finds`, `FindService.GetAsync`): any product in any condition, with filters, 50 lines a page. It reads the table `finds`, one row per product, which is written after each judging (`FindWriter`).

While you type, `GET /api/shops/suggest` proposes kinds, brands and sizes, also Georgian in Latin letters.

```mermaid
flowchart TD
    Q["Question, for example 'iphone 15 128'"] --> M{"'Did you mean'?<br/>FindService.MeantAsync<br/>(ShopSuggest.Meant, loaded by ShopWords)"}
    M --> S["Spellings: as typed, then other Latin forms of Georgian<br/>'qurtuki' -> 'kurtuki'<br/>SearchText.Spellings"]
    S --> U["Meanings, the one that says most first<br/>FindService.Meanings"]
    U --> U1["a size: 'milk 1 l'"]
    U --> U2["facts: '128' -> Memory 128 GB"]
    U --> U3["a kind, maybe with brand and for whom:<br/>'macbook' -> Laptops, 'boots for children'"]
    U --> U4["only words of titles"]
    U1 & U2 & U3 & U4 --> F["First meaning that finds something<br/>SQL on table finds"]
    F --> O["Order 'Best first'"]
    O --> R["Result: lines, filters with counts,<br/>'Understood as ...'"]
```

**Order "Best first"** (`FindService.OrderOf`): first everything that is **not** far too cheap for its kind, then by rank, then by percent, then by price. A price is far too cheap when it is less than a tenth of the middle price of one piece of the kind (`FindWriter.IsCheapForKind`). So a 92 ₾ hub found under "macbook" goes to the end. Rank comes from the verdict ([section 6](#6-a-good-price-verdict)): 1 good price, 2 a fall we saw, 3 cheapest of several shops, 4 cheap per unit, 5 the rest, 6 "Check it first". A kind with a unit (milk, by litre) is ordered by unit price instead.

Since 0.10 a hub, case or drive also no longer **is** a laptop, phone or console ([section 2.2](#22-step-by-step), "Kind"), so the kind that the question finds holds the devices.

Seen on 2026-12-07:

| Question | Understood as | Lines |
|---|---|---|
| `macbook` | Kind "Laptops" | 91 laptops (other kinds with the word: suitcases 6, laptop accessories 3, chargers 2, drives 2) |
| `qurtuki` | Kind "Jackets and coats" | about 1,400 |
| `iphone 15 128` | Words "iphone 15", filter "Memory: 128 GB" | 46 |

More: [TECHNICAL_SHOPS.md, section 12](../TECHNICAL_SHOPS.md#12-search), [PLAN_0.10.md, section 6](../PLAN_0.10.md#6-kinds-the-product-before-its-accessories).

---

## 5. Joining the same product across shops

Prices are compared per **product**. A product holds the items of several shops. A wrong join would call a price "cheapest" for another thing, so every doubt means: no join.

### 5.1 When a page is stored (automatic)

`ShopIngestor.ProductAsync` tries keys one after the other and takes the first that gives exactly one product. The order depends on what the item has: a barcode, a maker code, or neither.

```mermaid
flowchart TD
    A["New or changed item"] --> P{"pricechek.ge names<br/>this shop page?"}
    P -->|yes| J["Join that product"]
    P -->|no| BC{"Has a real barcode?"}

    BC -->|yes| SB{"A product with<br/>the same barcode?"}
    SB -->|yes| SZ{"Same size?"}
    SZ -->|yes| J
    SZ -->|no| OWN["Own product"]
    SB -->|no| B1{"Brand + maker code<br/>'nike:io1058010'<br/>(product without barcode)"}
    B1 -->|match| J
    B1 -->|no| B2{"Name key: brand, kind,<br/>size, all words<br/>(product without barcode)"}
    B2 -->|"exactly one"| J
    B2 -->|no| B3{"Fact key: brand, kind,<br/>model and facts<br/>(price at most 2x apart)"}
    B3 -->|"exactly one"| J
    B3 -->|no| B4{"Same shop on its own site<br/>and on ekalata.gov.ge?"}
    B4 -->|"same words, kind, size"| J
    B4 -->|no| OWN

    BC -->|no| CK{"Brand + maker code?"}
    CK -->|match| J
    CK -->|no| FK{"Fact key"}
    FK -->|"exactly one"| J
    FK -->|"no, and it has a maker code"| OWN
    FK -->|"no, and no maker code"| NK{"Name key"}
    NK -->|"exactly one"| J
    NK -->|"several"| OWN
    NK -->|"none"| EK{"Same shop on its own site<br/>and on ekalata.gov.ge?"}
    EK -->|"same words, kind, size"| J
    EK -->|no| OWN
```

So with a barcode the name key comes before the fact key. An item with a maker code that matches nothing tries only the fact key after it, and then gets its own product: the name key and ekalata are never tried for it.

Only new goods, priced in lari, with a clear price per piece or unit, are joined at all (`ShopIngestor.Joins`). Used, opened, copies and ads always stay alone. Keys: `Core/Shops/ShopIdentity.cs`, facts: `ShopFacts.cs` and `shop-facts.json`.

### 5.2 "Same product?" (new in 0.10, joined by you)

Phones, tablets, smart watches and consoles often have different titles in each shop. 0.10 makes a **device key** from the title ("Apple iPhone 15, 128 GB": brand, kind, model, memory; no colour) and stores it on the product (`ShopModels`, `shop-models.json`). It proposes pairs; it joins nothing by itself.

1. `GET /api/shops/same` lists pairs, 30 a page: same model first, then split barcodes, then similar titles (same brand and size, enough shared words, prices at most a set factor apart). The list is cached for a few minutes (`ShopSameCache`).
2. You choose **Same** (`POST /api/shops/same/join`), **Not the same** (never again) or **Skip** (asked again after 7 days).
3. "Same" checks the pair again with the same rules (`ShopSorter.JoinAsync`), moves the items into the older product, and sorts and judges it again.

Seen at 09:41 on 2026-12-07: 2,430 pairs proposed, for example "iPhone Duo eSIM 256GB Star White" at Gadget and "Apple iPhone Duo e-SIM Only | 256GB Star White" at Zoommer, both 7,249 ₾. Of all 244,000 products, 2,600 had prices in two or more shops (`/api/data/health`). **Not proven:** how many proposed pairs are really one product.

More: [TECHNICAL_SHOPS.md, section 5](../TECHNICAL_SHOPS.md#5-which-product-is-it), [28.6](../TECHNICAL_SHOPS.md#286-same-the-same-product-in-several-shops), [PLAN_0.10.md, section 9](../PLAN_0.10.md#9-same-the-same-product-in-several-shops).

---

## 6. A good-price verdict

After each reading, `ShopPriceService.RecalculateAsync` judges the touched products, with the pure function `ShopVerdicts.Judge`. Every day the job `ShopDay` judges again what changed by time alone (offers that ended, prices that got old). The verdict and its facts are stored on the item, and copied into the table `finds`.

A price is **current** when it was seen today or on one of the 7 days before. Only current prices count. One price per shop counts: that of the shop's own site, else the cheapest that another site names.

```mermaid
flowchart TD
    A["Current price of an item"] --> Q{"Questions first"}
    Q -->|"100x above or below the middle<br/>of its kind (30+ things)"| CF["Check it first"]
    Q -->|"below 60% of the next shop"| CF
    Q -->|"below 60% of its own usual price,<br/>seen on one day only"| CF
    Q -->|"below 60% of the earlier price<br/>on pricechek.ge"| CF
    Q -->|none| E{"Another shop at least<br/>5% cheaper?"}
    E -->|yes| CE["Cheaper elsewhere"]
    E -->|no| G{"At least 10% below its usual price,<br/>or 10% below the middle<br/>of 2+ other shops?"}
    G -->|yes| GP["Good price"]
    G -->|no| U{"Usual price known?"}
    U -->|no| L{"Below every earlier price,<br/>and 10% below their middle<br/>(14 known days, 3 looks)?"}
    L -->|yes| LS["Lowest we saw"]
    L -->|no| TE["Too early to say"]
    U -->|"10% or more above"| AU["Above usual"]
    U -->|else| N["Normal"]
```

- **Usual price** (`UsualPrice.Of`): the middle of the prices of the days before the present price began, within 60 days. It needs 14 known days and 3 looks. Days when the shop called the price reduced do not count, unless that "offer" lasted more than 30 days. A price that has stood for more than 30 days is itself the usual price. Without enough earlier days, a present price that has stood 14 known days with 3 looks (and is not called reduced by the shop) is the usual price too.
- **10%** is a setting ("What a good price is", `goodPricePct`, 10 seen).
- **"The shop says it was ..."** is shown as a fact and never decides. An old price that cannot be believed is not shown at all (0.10).
- A "Check it first" price is never the cheapest, never a reference for others, and never an idea to resell.
- Shop history began on 2026-12-04, so our own usual price can first decide on 2026-12-18. Until then a good price can only come from other shops.

Real example, seen on Home on 2026-12-07: a Toshiba washing machine 9 kg, 899 ₾ at Megasmart. Two other shops' middle price: 1,449 ₾. 899 is 38% below it, so **Good price**. The next shop asks 1,279 ₾; 899 is 70% of that, above the 60% line, so no question. The shop says it was 2,099 ₾: shown, not used. In contrast, a LEGO set at 179 ₾ (Brickline) with one other shop at 298 ₾ says "Too early to say": one other shop is not enough, and there is no usual price yet.

More: [TECHNICAL_SHOPS.md, section 7](../TECHNICAL_SHOPS.md#7-verdicts), [28.1](../TECHNICAL_SHOPS.md#281-right-prices-far-from-their-kind-measured). For second-hand listings the rules are different (at least 12 similar listings, lower quartile less 5%): [TECHNICAL.md, section 7](../TECHNICAL.md#7-valuation-and-advisor-rule-version-4).

---

## 7. Spend my budget

`GET /api/resell/budget` (`BudgetService`, `BudgetMix`) is built on each request from the "ideas to resell" of the same moment. It has no table of its own. Why it exists and how to read the page: [1-product.md](1-product.md).

```mermaid
flowchart TD
    I["Ideas to resell (ResellIdeas):<br/>new goods whose price is below what<br/>another shop asks, or below their own past"] --> F["Keep those that fit your choices:<br/>kinds, large things, money"]
    F --> O["One piece of each: BudgetMix.One"]
    O --> R{"Reason fits the risk?"}
    R -->|"Careful: another shop with the same<br/>barcode or code, or own history,<br/>and at most 40% apart"| S
    R -->|"Normal / Open: another shop,<br/>own history, seen before"| S
    S["Selling price for one piece"] --> M{"Left over per piece at least<br/>'smallest difference' (10 GEL seen)<br/>and ratio high enough?<br/>(Careful 15%, Normal 10%, Open 5%)"}
    M -->|no| X["not a line"]
    M -->|yes| ORD["Order: gap of 40% or less first,<br/>then highest ratio, then most left over"]
    ORD --> G["Greedy: add pieces one by one while<br/>money, 'at most of one kind' and<br/>'at most at one shop' allow"]
    G --> OUT["Lines, tied up, left over,<br/>money not placed + why"]
```

The sums (`ResaleMath`):

- **Selling price** (Careful): the reference price less the negotiation discount (5%), or the second-hand price if that is lower. Normal and Open: the reference price itself.
- **Tied up** = pieces x price + saved costs.
- **Left over** = pieces x selling price x (1 - selling fee) - tied up.
- **Break-even** per piece = tied up / pieces / (1 - fee), rounded up.
- **Ratio** = left over / tied up.
- The first piece of the first line is never held back by the kind or shop limit (a limit that stops the only thing bought protects nothing).
- Money that cannot be placed is named with its reason (money, kind, shop, more pieces), never filled with weak lines.

Real example, seen at 09:41 on 2026-12-07 with the saved choices (2,000 ₾, Careful, at most 2 pieces, 40% per kind, 50% per shop, no costs set):

| | Value |
|---|---|
| Goods compared | 1,790 current goods in two or more shops, of about 220,000 goods |
| Lines | 8 (4 LEGO sets at Brickline, 3 Nike items at Dressup, books at Bookland) |
| First line | LEGO Maleficent 43240, 179 ₾ at Brickline; Kubiki asks 298.30 ₾. Sell at 298.30 x 0.95 = 283.39 ₾. 2 pieces tie up 358 ₾, leave 2 x 283.39 - 358 = 208.78 ₾, ratio 58%. Can be judged on 2026-12-19 |
| Total | 1,587 ₾ tied up, 809 ₾ left over if all sell at those prices, 413 ₾ not placed (11 ideas too dear for what was left, 121 held back by the limit per kind) |

These are asked prices of shops, not sales. Nothing here is a forecast. Not proven: no record says the owner looked at the budget on real data before this date, and its speed was not measured.

More: [PLAN_0.9.md, section 4](../PLAN_0.9.md), [TECHNICAL_SHOPS.md, 27.1](../TECHNICAL_SHOPS.md#271-budget-spend-my-budget).

---

## 8. Alerts and messages

Every message is first a row in the table `alerts`, then (optionally) a Telegram message. `AlertDispatcher.SaveAndSendAsync` saves first and sends after, so an interrupted run cannot send the same message twice. At most `telegramMaxPerRun` messages are sent per run (10 seen); the rest stay as "not sent, limit reached".

```mermaid
flowchart LR
    subgraph Makers
      H["AlertService.CheckHealthAsync<br/>site stopped / failed / empty"]
      T["ShopTargetService<br/>My list: 'tell me when'"]
      FL["FlipService.TellAsync<br/>hold or sell"]
      CH["ChanceService<br/>new chances"]
      NI["NicheFinder<br/>niches"]
      BR["BriefService<br/>money brief"]
      RU["RuleService<br/>second-hand deals"]
    end
    Makers --> D["AlertDispatcher<br/>save row, then send"]
    D --> A[("alerts")]
    D --> CO{"Copy on another port?"}
    CO -->|yes| CP["CopyTelegram: writes it to the log only,<br/>status failed: 'Not sent: this is a copy...'"]
    CO -->|no| S{"Telegram configured?"}
    S -->|no| NS["status 'not sent:<br/>telegram_not_connected'"]
    S -->|yes| TG["TelegramSender<br/>api.telegram.org"]
```

| Maker | When it runs | What it says, and its limits |
|---|---|---|
| Health | After every run | A site was stopped or a run failed (for the second-hand watch list also: suddenly empty). Once per site and kind in 24 hours |
| My list | After each judging | A line reached its price, or (for "any fall") fell below everything since it began. A change below 1% or 0.05 ₾ is no news |
| Hold or sell | After each judging, and with niches | Shops fell below your break-even, or the day you gave has passed. The "day passed" message comes once per purchase |
| New chances | After each judging, at most once an hour, only when switched on | A new line that the budget would take alone. At most 3 a day (setting), one per item in 14 days |
| Niches | Job `Niches` | Changes of niches |
| Money brief | Job `Brief`, from 08:00 | [Section 9](#9-the-money-brief) |
| Second-hand deals | After second-hand reading | Rules of the watch list ([TECHNICAL.md, 7.10](../TECHNICAL.md#710-rules-deals-alerts)) |

The Telegram bot token and chat id live in `.secrets/appsettings.Local.json`. The error text of a failed send never contains the token. Seen on 2026-12-07: Telegram is not connected, so all alerts are listed in the app only (of the last 30: 28 health "failed" and 2 money briefs, all "not sent"). No Telegram message was ever sent.

**0.13** changes the sending side: the token and chat are set from Settings, Messages on your phone, and kept in the part `Keys:telegram` (read at every send, no restart); only kinds the owner switched on, only alerts made after that, at most 10, 20 or 50 a day, with a phone text of its own; health alerts only as one line a day. See [section 17.3](#173-an-alert-becomes-a-phone-message).

More: [TECHNICAL_SHOPS.md, section 10](../TECHNICAL_SHOPS.md#10-my-list-and-messages).

---

## 9. The money brief

One short page of what changed that can make or lose money (`BriefService`, `GET /api/brief`).

1. From 08:00 Tbilisi time the job `Brief` runs once a day. Before 08:00 the page shows a brief that is not stored yet (the night's prices and the morning's niches still come).
2. `MakeAsync` puts together, with their own words and no new judgement: new chances since the last brief (not named again), purchases that need you (below break-even, day passed, falling), niches that moved, lines of My list that were told, days on which something can first be judged, and sites that got into trouble.
3. The brief is stored in `briefs` (one per day and period, kept 60 days). The stored one is also the memory for the next brief.
4. If the setting says "every morning" (or "Monday morning" for the week brief) and it is not empty, it goes out as a message through `AlertDispatcher`.

Seen on 2026-12-07 (made at 08:00 by the program of 0.9, before the upgrade): 3 new chances within 2,000 ₾ (Nike items at Dressup, for example a vest at 155.50 ₾ that Topsport sells for more), 5 niches newly "early", 10 sites in trouble, and a season note for children's jackets. It was stored as an alert "not sent" because Telegram is not connected.

More: [TECHNICAL_SHOPS.md, 27.5](../TECHNICAL_SHOPS.md#275-brief-the-money-brief).

---

## 10. The daily backup and the checked restore

The price history cannot be collected again, so it is copied every day, and since 0.10 the copy is proven.

```mermaid
sequenceDiagram
    autonumber
    participant Job as JobRunner
    participant Board as ShopBoard
    participant B as Backup
    participant PG as pg_dump / pg_restore
    participant DB as ge_deals
    participant C as BackupChecker

    Note over Job: first job after midnight, if no file for today
    Job->>Board: stop the lanes (where each list stands is saved)
    Job->>B: DailyAsync(today)
    B->>DB: count rows (shop_prices, shop_items, shop_stock, listings, flips)
    B->>PG: pg_dump -Fc to a .tmp file
    B->>DB: count rows again
    B->>B: write .counts.json, rename the dump
    B->>B: keep the last 14 and the first of each month
    Job->>Board: open the lanes
    Job->>C: CopyAsync: second copy on the chosen drive (if any)
    Note over Job,C: Sunday from 05:00, or the button
    C->>C: free disk at least 2x the database?
    C->>PG: restore newest daily dump into ge_deals_restorecheck
    C->>DB: count rows there
    C->>C: each count between "before" and "after"?
    C->>DB: drop ge_deals_restorecheck, store result in backup_checks
```

| What | Where |
|---|---|
| Daily dumps | `%USERPROFILE%\ge-deal-tools\backups\daily\ge_deals-YYYY-MM-DD.dump`, with `.counts.json` beside it |
| Dump before an upgrade | Same folder, `before-update-<time>.dump` |
| Second copy (optional) | `<drive>\ge-deal-tracker-backups`, a drive chosen in Settings, Data |
| Result of each check | Table `backup_checks`, shown in Settings, Data |
| Button | `POST /api/data/restore-check` |

If the daily dump fails, it is tried again after an hour, and an alert says so (once a day). The restore check never touches `ge_deals`: it uses its own database and drops it after.

Seen on 2026-12-07: the daily dump of that day is 34 MB; the database is about 0.87 GB. No checked restore has run yet (the first Sunday is 2026-12-13). The dumps made by 0.9 have no counts, so a check of one of them says "Restored, but not compared". No second copy drive is chosen. **Not proven:** the checked restore and the second copy ran only in tests.

How to restore by hand: [README, Restore a copy](../../README.md#restore-a-copy). Design: [PLAN_0.10.md, section 8.3](../PLAN_0.10.md#83-backups-that-are-proven), [TECHNICAL_SHOPS.md, 28.5](../TECHNICAL_SHOPS.md#285-health-how-complete-fresh-and-safe-the-data-is).

---

## 11. Start, upgrade and way back

### 11.1 `scripts\start.ps1`

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1              # start
powershell -ExecutionPolicy Bypass -File scripts\start.ps1 -NoCollect   # start without calling any site
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1               # stop app and database
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase # stop only the app
```

```mermaid
flowchart TD
    S["start.ps1"] --> C1{"Tools and .secrets file there?"}
    C1 -->|no| E1["stop with 'Missing: ...'"]
    C1 -->|yes| C2{"App already running?"}
    C2 -->|yes| OK1["say so, exit"]
    C2 -->|no| C3{"Port 5080 used by another program?"}
    C3 -->|yes| E2["stop with an error"]
    C3 -->|no| PG["Start PostgreSQL 17 on port 5433 if needed"]
    PG --> WEB["npm ci (first time), npm run build -> web/dist"]
    WEB --> NET["dotnet build -c Release"]
    NET --> LOG["New log logs/app-*.log, keep 10"]
    LOG --> RUN["Start GeDeals.Api.dll hidden<br/>(-NoCollect: Worker__Enabled=false)"]
    RUN --> H{"/api/health = 200<br/>within 60 s?"}
    H -->|yes| OK2["'The app is running'"]
    H -->|no| E3["show the last 20 log lines"]
```

`start.ps1` always builds what is in the folder. So whatever version the folder holds is the one that starts.

### 11.2 What the app does before it opens its port

`DatabaseStart.RunAsync`, in this order:

```mermaid
flowchart TD
    A["Read .secrets/appsettings.Local.json"] --> B{"Database ge_deals<br/>on a port other than 5080?"}
    B -->|yes| X["Refuse to start"]
    B -->|no| C{"Old database with<br/>pending migrations?"}
    C -->|yes| D["pg_dump to before-update-<time>.dump"]
    D -->|fails| Y["Stop. Nothing changed."]
    D -->|ok| M
    C -->|no| M["Apply migrations"]
    M --> SEED["Seed missing rows"]
    SEED --> R1["ShopRepair: corrections of earlier versions"]
    R1 --> R2["ShopRepair010, once:<br/>used goods stored as new, twins"]
    R2 --> J["Judge the repaired products again"]
    J --> V["Second-hand advice, if none"]
    V --> FI["Table finds, if never written"]
    FI --> P["Open port 127.0.0.1:5080"]
    P --> W["Worker: mark cut-off runs, then the jobs in their order<br/>(on the first day of 0.10 the job Facts sorts every good again)"]
```

The real upgrade to 0.10, from `logs\app-20261207-093722.log`:

| Time (Tbilisi) | Log line |
|---|---|
| 09:37:26 | The database is saved before it is updated (`before-update-2026-12-07-093726.dump`, 38 MB) |
| 09:37:57 | Repair of 0.10: 59 used items (breezy 42, gadget.ge 17), 99 used periods, 39 twins left out |
| 09:37:58 | Now listening on: http://127.0.0.1:5080 |
| 09:37:59 | Data health of the day written for 275 sites |
| 09:38:01 to 09:40:17 | Job `Facts`: 1,704 products got another kind, then all prices judged again |

So the first start took about half a minute before the port opened, and the re-sorting about 2 minutes 15 seconds after. The six migrations of 0.10 only add tables, columns, indexes and one foreign key (and `Version010Now` fills one new column, `round_seen_at`, from existing data); nothing is removed:
`20261206115645_Version010Sites`, `20261206183000_Version010Right`, `20261206183530_Version010Kinds`, `20261206214401_Version010Now`, `20261207002153_Version010Health`, `20261207021700_Version010Same`.

0.11 adds five migrations, which also only add: `20261207095106_Version011Markets` (`sources.market`, `key_error`, `key_worked_at`; table `abroad_searches`), `20261207181056_Version011Offers` (`abroad_offers`), `20261207201825_Version011Pairs` (`market_pairs`), `20261208043205_Version011Health` (`sources.offers_deleted`, `offers_deleted_on`), `20261208080231_Version011Barcode` (an index on `shop_items.barcode`). `ShopMigrationTests` cover the first four; the index has no test of its own. No data file of kinds or facts changed and `FindWriter.Version` is still 3, so the first start of 0.11 sorts and judges nothing again. The upgrade to 0.11 ran on 2026-12-08 at 13:56 (`before-update-2026-12-08-135624.dump`).

0.12 adds one migration, which also only adds: `20261209022229_Version012Changes` (tables `price_changes` and `kind_index_weeks`, with their indexes; the foreign keys of `price_changes` cascade, because the table is derived). `ShopMigrationTests` checks that it adds only these and that old tables keep their content after `Up` and `Down`. After the port opens, the job `Changes` runs at once and fills `price_changes` from all history; `KindIndex` writes the full weeks since 7 Dec at its first chance on or after a Monday 06:00. All migrations are in `src/GeDeals.Core/Data/Migrations` (23 in total with 0.12). The upgrade to 0.12 was never run, not even on a copy: [HANDOFF, Upgrade to 0.12](../HANDOFF.md#upgrade-to-012).

### 11.3 Way back

The program of 0.9 never runs on the upgraded database. The way back restores the copy of 0.9 into a **new** database and starts the saved program of 0.9 against it. Its copy is in `%USERPROFILE%\ge-deal-tools\backups\program-0.9` (program, secrets and `ge_deals.dump`, made at 09:33 on 2026-12-07). What was read after the upgrade is not in it. The exact steps: [HANDOFF, Way back to 0.9](../HANDOFF.md#way-back-to-09). The upgrade steps themselves: [HANDOFF, Upgrade to 0.10](../HANDOFF.md#upgrade-to-010). Not tried. From 0.11 back to 0.10 it works the same way, with `backups\program-0.10` made in step 2 of the upgrade and a new database `ge_deals_010`: [HANDOFF, Way back to 0.10](../HANDOFF.md#way-back-to-010). From 0.12 back to 0.11: `backups\program-0.11` (made on 2026-12-09 at 21:34, with a dump of `ge_deals`) and a new database `ge_deals_011`; the web app of 0.11 was not kept, so that program would serve the screens of 0.12: [HANDOFF, Way back to 0.11](../HANDOFF.md#way-back-to-011). From 0.14 back to 0.13: `backups\program-0.13`, made in step 2 of the upgrade, and a new database `ge_deals_013`: [HANDOFF, Way back to 0.13](../HANDOFF.md#way-back-to-013).

---

## 12. A copy on another port

To try a version on real data without touching the running app. The copy has its own port, database, program files and web files.

```bash
# Git Bash, from the project folder, after restoring a daily dump into ge_deals_copy
source /c/Users/giorg/ge-deal-tools/env.sh
dotnet build src/GeDeals.Api/GeDeals.Api.csproj -c Release --artifacts-path .artifacts/copy
(cd web && npx vite build --outDir ../.artifacts/copy/web --emptyOutDir)
App__Port=5081 App__Database=ge_deals_copy Worker__Enabled=false WebDist="$PWD/.artifacts/copy/web" \
  dotnet .artifacts/copy/bin/GeDeals.Api/release/GeDeals.Api.dll
```

What the code guarantees (`AppHost`, `CollectionWorker`, `ValuationRegistration`, `Backup.FolderOf`):

| Guard | How |
|---|---|
| Never on the real database | `ge_deals` on any port but 5080: the app refuses to start, before any connection |
| Reads no site | On a port other than 5080, `Worker:Enabled` is false by default; the shop lanes and site jobs do not start |
| Sends no Telegram message | `CopyTelegram` writes the message to the log instead |
| Its own backups | Daily dumps go to `backups\daily\ge_deals_copy` |
| Password never typed | `App__Database` replaces only the database name in the connection string of the secrets file |

To develop the web against it: `GEDEALS_API=http://127.0.0.1:5081 npm run dev` in `web/`. Full steps: [README, Run a copy beside the app](../../README.md#run-a-copy-beside-the-app), [PLAN_0.10.md, 8.4](../PLAN_0.10.md#84-a-port-of-its-own-for-a-copy). Not proven: the copy was only started in tests.

---

## 13. Build, test, logs and data

### 13.1 Commands

The commands of the [README, Develop](../../README.md#develop), and of the last full test run in [HANDOFF](../HANDOFF.md#what-was-checked-in-010).

```bash
source /c/Users/giorg/ge-deal-tools/env.sh   # Git Bash: the portable .NET SDK
dotnet test GeDeals.sln                      # needs PostgreSQL running; uses its own test databases
dotnet test GeDeals.sln -c Release -m:1      # the full run of 2026-12-07
cd web && npm test && npm run lint && npm run build
```

- `npm run build` writes `web/dist`, which the running app serves. While the app runs, build elsewhere: `npx vite build --outDir <another folder>`. (On 2026-12-09 `web\dist` already held a build of 0.12 while the program of 0.11 was in `bin`: see [HANDOFF, Current state](../HANDOFF.md#current-state).)
- `npm run dev` starts Vite on port 5173 against the API; `npm run dev:mock` runs with made-up data.
- No test calls a real website. Collector tests use saved pages in `tests/GeDeals.Collectors.Tests/Fixtures` and a fake HTTP handler.
- Code graph: `C:/Users/giorg/ge-deal-tools/codegraph/node_modules/.bin/codegraph` with `CODEGRAPH_TELEMETRY=0 DO_NOT_TRACK=1 CODEGRAPH_NO_DAEMON=1`, run from the project folder: `explore "<question>"`, `callers`, `impact`.

Result of 0.10 (2026-12-07, before the upgrade): 3,310 of 3,311 .NET tests pass (the one that failed waits too little for a dump under load and passed alone 3 times); all 3,857 web tests pass, lint and type check pass.

Result of the working folder with 0.12 (2026-12-09): all 3,721 .NET tests pass (895 valuation, 1,746 collectors, 1,080 API), all 5,185 web tests pass (20 files), lint and type check pass, first load 747.40 KB (limit 750 KB). Result with 0.11 (2026-12-08): all 3,575 .NET tests pass (869 valuation, 1,727 collectors, 979 API), all 4,323 web tests pass, lint and type check pass. No test calls eBay or Best Buy: the US readers are tested with saved answers and a fake HTTP handler.

Result of the working folder with 0.12: see [HANDOFF, What was checked in 0.12](../HANDOFF.md#what-was-checked-in-012).

### 13.2 Where things live

| What | Where |
|---|---|
| App log, one per start, newest 10 kept | `logs\app-*.log` |
| PostgreSQL start log | `logs\pg_ctl.log`, `%USERPROFILE%\ge-deal-tools\postgres.log` |
| Database files (PostgreSQL 17, port 5433) | `%USERPROFILE%\ge-deal-tools\pgdata` |
| Daily and before-update dumps | `%USERPROFILE%\ge-deal-tools\backups\daily` |
| Programs of earlier versions | `%USERPROFILE%\ge-deal-tools\backups\program-0.7`, `-0.8`, `-0.9`, `-0.10`, `-0.11`, `-0.12` |
| Receipts (0.13) and their copies | `%USERPROFILE%\ge-deal-tools\receipts\<year>\`; copies by SHA-256 in `backups\receipts\` |
| Rules of the books (0.13): official limits with their source and day | `src\GeDeals.Core\Books\seller-rules.json` |
| The server package (0.13) | `deploy\` (never used on this PC) |
| Rules of the look (0.12) | `DESIGN.md` in the project folder; tokens in `web\src\index.css` |
| Pages of shops that failed, 7 days | `%USERPROFILE%\ge-deal-tools\failed-pages` (none yet at 09:41) |
| Second-hand answers without personal data | `data\raw` |
| Connection string, Telegram keys, and (0.11) the keys of eBay and Best Buy in its part `Keys` (0.13: the Telegram token and chat in `Keys:telegram`) | `.secrets\appsettings.Local.json` (never share; the folder is in OneDrive) |
| Rules of 0.11: markets, US sources, forwarders, customs, parcel weights, US versions | `src\GeDeals.Core\Abroad\*.json` |
| Log levels | `src\GeDeals.Api\appsettings.json` |
| Built program | `src\GeDeals.Api\bin\Release\net10.0` |
| Built web | `web\dist` |
| .NET SDK, PostgreSQL, code graph | `%USERPROFILE%\ge-deal-tools` |

The app logs a warning for every failed run ("Shop run <id> on <site> ended as Failed: <error>"), and each job's start and end. It never logs the connection string or the bot token. In 0.11 it never logs a key or the address of a US call (Best Buy's address holds the key), nor a US answer, which can hold seller data: a failed US search logs only the source, the line and the error.

---

## 14. Code map

```mermaid
flowchart TD
    API["GeDeals.Api<br/>endpoints, worker, start"] --> COL["GeDeals.Collectors<br/>asking sites, reading pages"]
    API --> VAL["GeDeals.Valuation<br/>verdicts, lists, budget, alerts"]
    API --> CORE["GeDeals.Core<br/>tables, rules, contracts"]
    COL --> CORE
    VAL --> CORE
    WEBAPP["web/ (React)"] -->|"HTTP /api"| API
    EXT["extension/ (Chrome)"] -->|"HTTP /api"| API
```

Collectors and Valuation do not know each other. What both need is in Core. Interfaces between them are in `Core/Contracts/Services.cs`.

### `src/GeDeals.Core`: data and rules, no site, no HTTP

| Folder | Main classes |
|---|---|
| `Data/` | `AppDbContext`, `Migrations/` (23 with 0.12), `DatabaseSeeder`, `AnalyticsViews` |
| `Abroad/` (0.11) | `AbroadCatalog` (markets, US sources, the key order `KeyWait`), `ImportCatalog` (customs rules, forwarders, weights), `AbroadHealthRules`, and the data files `markets.json`, `abroad-sources.json`, `import-rules.json`, `forwarders.json`, `parcel-weights.json`, `us-versions.json` |
| `Entities/`, `Model/`, `Dtos/` | Tables (`Listing`, `ShopItem`, `ShopPrice`, `ShopProduct`, `Source`, `CollectionRun`, `ShopUpdate`, `SourceDay`, `BackupCheck` ...), enums, the JSON contract of the API |
| `Shops/` | `ShopIngestor` (store a page), `ShopKinds` + `shop-kinds.json` (kinds), `ShopConditions` (new or used), `ShopIdentity`, `ShopFacts`, `ShopModels` + `shop-models.json` (same product), `ShopSame` ("Same product?"), `ShopSorter` (sort again, join), `ShopRepair`, `ShopRepair010`, `ShopMoves` (redirects), `ShopSites` + `shop-sites.json` (252 more shop sites), `ShopSize`, `ShopBrands`, `Barcode`, `PublicAddress`, `FindSql`. 0.12: `PriceChanges` (the job `Changes`), `KindIndex` (the job `KindIndex`, and `HistoryStartAsync`, the first day of shop history), `ShopNames` (`Display`: a product's name with its model) |
| `Shops/` (0.14) | `UsShops` + `us-shops.json` (the system `shopify-us`, the honest name, the never-read list, the 12 types of shop, the 5 shops of the research), `UsLane` (the lane's back-off), `UsBudget` (the share of the day for the check), `UsList` (reading a host file, the offline filter, Shopify's addresses, `/meta.json`, the type of a shop), `UsImport` (Add hosts), `UsProducts` (a `/products.json` page and the condition words), `UsShopIngestor` (into `us_items`, `us_prices`; the 90-day delete) |
| `Entities/UsShops.cs`, `Dtos/UsShopDtos.cs` (0.14) | `UsShop`, `UsItem`, `UsPrice`, `UsHour`, `UsShopState`; the answers of `/api/us-shops*` |
| `Dtos/DashboardDtos.cs` (0.12) | The answers of `/api/dashboards/*` |
| `Config/` | `AppHost` (port, database, copy guard), `DailyPages` (pages of the day), `TbilisiTime`, `ProjectPaths`, `KeyStore` (0.11: the owner's keys in the secrets file) |
| `Catalog/` | Second-hand category tree, `SearchText` (spellings), `PhoneNumbers`, `ListingSearch` |

### `src/GeDeals.Collectors`: the only code that calls sites

| Folder | Main classes |
|---|---|
| `Http/` | `SiteClient` (the one door to every site: robots, counts, refusals, redirects), `SiteLimiter` (pause), `Robots`, `SafeAddresses`. 0.14: `UsDoor` (the one door to US shops), `SystemDns` (DNS look-ups, 20 a second) |
| `Shops/` (0.14) | `ShopReader.Us.cs` (`NextUsAsync`, `ReadUsAsync`: the US branch of the shop reader), `UsLister` (the check of candidate hosts, the monthly refresh, the places of the types) |
| `Shops/` | `ShopReader` (+ `.Updates.cs`), `ShopPlan`, `ShopUpdates`, `ShopSystemConnector` (generic reader), 13 own connectors (`EkalataConnector`, `NabijiConnector`, `DressupConnector`, `PricechekConnector`, `CsCartConnector`, ...), `ShopLooker` (add a shop), `ShopPageImporter`, `StandardProduct` |
| `Abroad/` (0.11) | `AbroadReader` (next due line, one call, short copies, `CleanAsync`, `TestKeyAsync`), `AbroadApis` (`EbayApi`, `BestBuyApi`), `AbroadQuery` (what each source is asked), `ApiRefusals` (a refused key) |
| `Sites/` | Second-hand connectors: `SsGeConnector`, `MyAutoConnector`, `MyMarketConnector`, `MyHomeConnector`, `MyPartsConnector`, `AutoPapaConnector`, `GancxadebebiConnector` |
| root | `CollectionService` (second-hand jobs), `LiveCheckService`, `PageReader`, `ListingIngestor`, `PageImporter` (extension), `RateService`, `EvidenceCollector` (Geostat, NHTSA), `RawStore`, `Scrubber` |

### `src/GeDeals.Valuation`: judging and telling; calls no site (only Telegram, when set up)

| Folder | Main classes |
|---|---|
| `Shops/` | `ShopPriceService` (judge and write `finds`), `ShopVerdicts`, `UsualPrice`, `FindWriter`, `FindService`, `ShopViewService` (Home, lists, product page, search), `ShopTargetService` (My list), `ResellIdeas`, `BudgetService`, `BudgetMix`, `ChanceService`, `BriefService`, `NicheService`, `NicheFinder`, `FlipHold` (`FlipService`), `SecondHandPrices` |
| `Abroad/` (0.11) | `LandedCost` (pure), `AbroadMatch` (proposals and code pairs), `AbroadPairing` (offers that may be shown, pairs of now), `AbroadShown`, `ImportIdeas` with `ImportJudge` (ideas from the USA; 0.12: `GetBoardAsync`, the rows of USA vs Georgia), `UsaBoard` (0.12: the differences and tiles of that board). 0.14: `UsShopOffers` (US shop items as offers for pairs, landed cost and the screens, in memory only) |
| 0.12 | `MoneyBoard` (the numbers of My money), `Shops/MyListCounts` (the My list tile) |
| root | Second-hand: `ValuationService`, `ListingValuer`, `Grouping`, `MarketMath`, `ResaleMath`, `AdvisorService`, `DealCheckService`, `RuleService`. Messages: `AlertService`, `AlertDispatcher`, `AlertTexts`, `TelegramSender` |

### `src/GeDeals.Api`: the program

| Folder | Main classes |
|---|---|
| root | `Program` (setup, routes), `DatabaseStart` (before the port opens), `LocalOnly` (127.0.0.1 only, origin checks), `Validation`, `ItemInput` |
| `Endpoints/` | One file per area: `ShopEndpoints`, `FindEndpoints`, `UpdateEndpoints`, `DataEndpoints`, `SourceEndpoints`, `ResellEndpoints`, `FlipEndpoints`, `MarketEndpoints`, `ListingEndpoints`, `PageImportEndpoints`, `RuleEndpoints`, `SystemEndpoints` ... 0.11: `AbroadEndpoints` (markets, keys, search lines), `AbroadOfferEndpoints` (offers, landed), `AbroadPairEndpoints` (Same in the USA?), `ImportEndpoints` (import rules, Cost of a US price), `AbroadHealth`. 0.12: `DashboardEndpoints` (`today`, `money`, `usa`), `MarketDashboards` (`changes`, `changes/kinds`, `kinds`, `kinds/list`), `HealthDashboard` (`health`). 0.14: `UsShopEndpoints` (`/api/us-shops*`, `/api/settings/us-shops`), `UsShowEndpoints` (product part, search, Same in the USA?, landed of one item) |
| `Worker/` | `CollectionWorker`, `JobRunner`, `JobQueue`, `ReadingPlan`, `ShopLanes` + `ShopBoard`, `Backup`, `BackupChecker`, `SourceDays`, `AbroadIdeas` (0.11: the lines of the ideas) |

### The rest

| Folder | What |
|---|---|
| `web/src` | React 19 + Vite + TanStack Query. `pages/` (one file per screen: `HomePage`, `FindPage`, `ShopProductPage`, `BudgetPage`, `BriefPage`, `SitesPage`, `UnsortedPage`, `DataPage` ...; 0.11: `AbroadPage`, `ImportPage`, `ImportIdeasPage`), `components/` (0.11: `Abroad`, `AbroadOffers`, `AbroadPairs`, `Landed`), `api/` (`client.ts`, `hooks.ts`, `types.ts`), `i18n/`. Routes and the menu in `App.tsx`. 0.12: `pages/DashboardsPage.tsx` and `pages/dashboards/` (`PricesView`, `ChangesView`, `KindsView`, `MoneyView`, `HealthView`, `UsaView`); `components/` `Today` (Home tiles, Look at these), `PriceOverTime`, `PriceChart`, `ChartCard`, `IndexChart`, `HealthMap`, and in `ui.tsx` `TabBar`, `StatTile`, `TooEarly`, `FilterRow`; `lib/` `colours.ts`, `priceStats.ts`, `kindIndex.ts`, `health.ts`, `landedGroups.ts`, `recentProducts.ts`, `targetOf.ts`; tokens in `index.css` |
| `extension/` | Chrome extension 1.3 "GE Deal Tracker" (Save this page): `manifest.json`, `popup.js`, `page.js` (lists), `shop-page.js` (one product), `shop-rules.json`. Talks only to `127.0.0.1:5080` |
| `scripts/` | `start.ps1`, `stop.ps1`, `measure-kinds/` (read-only measurement of the kind rules on exported goods) |
| `tests/` | `GeDeals.Api.Tests`, `GeDeals.Collectors.Tests` (with `Fixtures/`), `GeDeals.Valuation.Tests`, `Shared/` (test database, sample data); web tests in `web/tests` |

The routes and endpoints in full: [TECHNICAL_SHOPS.md, section 14 (HTTP API)](../TECHNICAL_SHOPS.md#14-http-api) and [15 (web app)](../TECHNICAL_SHOPS.md#15-web-app), [TECHNICAL.md, section 8](../TECHNICAL.md#8-http-api). The tables: [3-system-design.md](3-system-design.md).

---

## 15. The USA (0.11): from a search line to a landed price and an idea

**Not running yet.** Everything here is in the working folder and its tests; no US source was ever asked with a real key. Plan: [PLAN_0.11.md](../PLAN_0.11.md); what was built differently: its [section 19](../PLAN_0.11.md#19-what-was-built-differently).

### 15.1 Before a US source may be read

A US source is a row of `sources` with `market = 'US'` (`ebay-us`, `bestbuy`), described in `Core/Abroad/abroad-sources.json`. `AbroadCatalog.KeyState` says what it still waits for, always in this order (`KeyWait`):

| # | Waits for | Where the owner does it |
|---|---|---|
| 1 | Its market on (`Settings.Markets` holds `US`) | Settings, Markets |
| 2 | Its rules answered "They allow it" | The source's card, "Read its rules" |
| 3 | eBay only: the approval ("eBay approved my Buy API production access", with the day) | The card |
| 4 | The robots.txt question answered, if the card asks it | The card |
| 5 | A key, and no stop other than a refused key | The card: "Save and try the key" |

Then the owner switches the source on. The key goes through `PUT /api/keys/{source}` into `KeyStore`, which writes the part `Keys` of `.secrets/appsettings.Local.json` whole, through a `.tmp` file. On a copy of the app (`KeyStore.IsCopy`) saving is refused with 409, and `AbroadReader` never reads a key there. `GET /api/keys` returns only the state of each key, never the key.

**The key test** (`POST /api/keys/{source}/test`, also done by "Save and try the key"): `AbroadReader.TestKeyAsync` checks the order above, then makes **one** search call that counts in the calls of the day. "Your key works. 1 call used." sets `key_worked_at`; a refusal (`ApiRefusals`, `KeyRefusedException`) sets `key_error` and stops the source with `SiteTrouble.KeyRefused` until a new key is saved or "Try the same key again" works. The log gets the source, the outcome and our own words; never the key or the address.

### 15.2 A turn of the USA lane

`ShopLanes` runs one more lane beside the shop lanes: `AbroadNextAsync`.

```mermaid
sequenceDiagram
    participant L as ShopLanes.AbroadNextAsync
    participant R as AbroadReader
    participant I as AbroadIdeas
    participant DB as PostgreSQL
    participant C as SiteClient
    participant API as eBay / Best Buy API

    L->>R: CleanAsync
    R->>DB: delete abroad_offers past delete_at or whose listing ended
    R->>DB: sources.offers_deleted (+ count of today)
    L->>I: SyncIfDueAsync (USA on; every 6 h, or the number changed)
    I->>DB: My list products first, then the dearest of ALL current ideas,<br/>up to 0, 25, 50 or 100: abroad_searches made_by = Ideas
    L->>R: NextAsync
    R->>DB: sources on, market on, key set, nothing waiting;<br/>calls left today (RunKind.Api)
    R->>DB: the line not read longest that is due<br/>(every 6 h for eBay, 24 h for Best Buy)
    R->>C: one call, 3 s after the last one to that source
    Note over C,API: eBay: a token once in 2 hours (RunKind.ApiToken,<br/>not in the calls of the day), then a search;<br/>X-EBAY-C-ENDUSERCTX with ZIP 19726
    C->>API: GET search
    API-->>C: JSON
    C-->>R: answer (or refused key, daily limit, error)
    R->>DB: short copies in abroad_offers (no seller),<br/>with show_until and delete_at; a collection_runs row
    R->>DB: abroad_searches.read_at[source] = now
```

- **What is asked** (`AbroadReader.AsksAsync`, shown on each line in words, never the key): eBay gets `gtin=` with the barcode alone, else the brand with the maker code, else the words; fixed prices of US items, the chosen conditions, a price from 5 $ up to the line's most, and no sort, so the answer is in eBay's own order. Best Buy gets `upc=` when the barcode is a US one, else `modelNumber` and `manufacturer`, else the words. A line a source cannot be asked for waits its time as if it was read.
- **What is kept** of an offer: title, condition, price, shipping, delivery days, end of the listing, link, the source's kind, codes (`gtin13`, maker key, device key, `us_key`), weight and box (Best Buy: inches rounded **up** to whole centimetres, 10 in is 26 cm; pounds to kg with 0.01), and its place in the answer (`source_rank`). Never a seller's name or id, feedback, picture or description. What a line found before and the source no longer answers is deleted.
- **How long**: `show_until` is read time + 6 h (eBay) or 24 h (Best Buy), `delete_at` + 24 h or 48 h. The daily dump leaves the rows out (`--exclude-table-data=abroad_offers`, `Backup.cs`).
- **When it goes wrong**: a refused key stops the source; the calls of the day used stop it until tomorrow (the line stays due); another error writes only the source, the line and the error, because an answer can hold seller data.

### 15.3 Landed cost

`LandedCost.Of` (Valuation/Abroad) is pure: price, parcel (weight and box), the import settings, the rate of the National Bank and the day in, a breakdown out. It is used by the offers, "Cost of a US price" (`POST /api/import/landed`, which needs no source, no key and not even the USA on), the ideas and the budget, so all give the same number.

```mermaid
flowchart TD
    IN["US price (USD), US shipping<br/>(or the 7 $ estimate), state tax,<br/>weight and box (the offer, your choice,<br/>or the guess of the kind)"] --> FR["Freight = forwarder $/kg x weight<br/>(volume weight where the forwarder<br/>uses it: Camex above 10 kg, never clothes)"]
    FR --> CV["Customs value = item + US tax<br/>+ US shipping + freight + insurance<br/>in lari at the NBG rate"]
    CV --> Q{"For your own use,<br/>up to 300 ₾ and 30 kg?"}
    Q -->|yes| OWN["No duty, no VAT (until 2028-01-01),<br/>no state fee, no clearance"]
    Q -->|"no, or to resell"| DU["Duty: checked rate of the kind<br/>(0% phones, computers, tablets, clothes;<br/>5% some cosmetics), else 12% estimate"]
    DU --> VAT["VAT 18% on customs value + duty"]
    VAT --> FEE["State fee 20 / 100 / 300 ₾ by value<br/>(20 ₾ an estimate for a resale parcel up to 300 ₾)<br/>+ clearance of the forwarder"]
    OWN --> H["+ handling of the forwarder"]
    FEE --> H
    H --> OUT["Landed in Tbilisi: each part with where it<br/>comes from and 'estimate' where it is one;<br/>arrival day in working days without holidays"]
```

The test `ImportRulesTests` pins the worked example: 49.99 $, free shipping, 1 kg, USA2Georgia, rate 2.5902: **243.18 ₾ to resell, 157.25 ₾ for own use**. Rules and their sources: `Core/Abroad/import-rules.json`, `forwarders.json` (tariffs of 2026-12-07), `parcel-weights.json`; the research behind them: [research/usa-import-costs.md](../research/usa-import-costs.md).

### 15.4 Pairs: a US offer and a Georgian product

Nothing is stored about a pair except the owner's answer (`market_pairs`). Each screen works the pairs out when it is asked (`AbroadPairing`):

1. **Shown offers** (`AbroadPairing.Shown`): of a market that is on, still within `show_until`.
2. **By codes a shop prints** (`AbroadMatch`): the offer's barcode is a barcode of a current item of the product (looked up with the index of `Version011Barcode`), or the maker and model number equal the product's maker code. Best Buy pairs only this way.
3. **By the owner's answer**: "Same" kept for the barcode, the whole model (not for refurbished or used offers) or the listing; "Not the same" never comes back; "Skip" for 7 days.
4. **Proposed** (eBay only, never paired by itself): eBay says this barcode, the same LEGO set number, the same model by the titles, or nearly the same words with the same brand and kind and prices at most 1.5 times apart after the landed cost. Only new offers, only with new Georgian products.

### 15.5 Ideas from the USA, the budget and sign I

`ImportIdeas.FindAsync` takes the shown **eBay** offers paired with a Georgian product (Best Buy's are for display only), in eBay's order with the offers of the product's own lines first, and gives each product to `ImportJudge.Judge`:

```mermaid
flowchart LR
    O["Paired eBay offer<br/>(first in eBay's order that passes)"] --> K{"kind allowed,<br/>weight known,<br/>rate there?"}
    K -->|no| F1["fell out: kind, large,<br/>no weight"]
    K -->|yes| LIM{"cheapest current new<br/>Georgian shop price,<br/>seen within 7 days?"}
    LIM -->|no| F2["fell out: no limit"]
    LIM -->|"a cheaper one waits<br/>for Check it first"| F3["a question, not an idea"]
    LIM -->|yes| C{"Careful?"}
    C -->|"yes, and not by a printed code<br/>with a checked duty"| F4["not for Careful"]
    C -->|"Normal or Open"| BM["BudgetMix.Line:<br/>buy = landed to resell,<br/>sell for at most the Georgian price,<br/>costs, fee, risk"]
    BM -->|"left over at or below 0"| F5["cheaper in a Georgian shop"]
    BM -->|"too little for the risk"| F6["too little left over"]
    BM -->|passes| IDEA["Idea: From the USA,<br/>a budget candidate,<br/>counts for sign I"]
```

- `GET /api/resell/import` lists them (tab "From the USA"), with "for" and "against" (`ImportJudge.Against`) and the arrival days.
- `GET /api/resell/budget?includeUsa=true` adds them to the mix as one parcel of one shop each ("all of eBay" is one shop for the shop limit). A line that arrives less than 7 days before the sell-by day is not placed ("arrives too late"), nor one whose single piece costs more landed than the money ("one piece costs ...").
- Sign I of a niche: of its goods with a paired eBay offer, at least 3 and 20% are ideas from the USA; Normal and Open only.
- The test `ImportIdeaTests` pins the plan's two cases: the LEGO set (243.18 ₾ landed, 179 ₾ in Georgia) is no idea; the iPhone 15 at 629 $ (2,006.29 ₾ landed, 2,899 ₾ in a Georgian shop, the owner's "Same" for the model) is an idea with Normal only, 892.71 ₾ left over.

### 15.6 Data health of the USA

`GET /api/data/health` gets a `MarketHealthDto` line per market abroad (the screens show it while the USA is on; sources read and what the others wait for, offers held, shown and deleted today, calls of today, the age of the dollar rate and of the forwarder's tariff). `AbroadHealth` and `AbroadHealthRules` give the table of Settings, Sites, market USA, view Data health (since 0.12: Dashboards, Data health, market USA), with one action per source.

### 15.7 Web

| Route | Page or part | API |
|---|---|---|
| `/settings` | `MarketsSection` (in `Abroad.tsx`): the markets, "Read the USA?" | `GET /api/markets`; the switch saves the settings (`PUT /api/settings`) |
| `/settings/sites?market=US` | Cards of US sources with `KeyForm`; `&view=health` leads to `/dashboards/data?market=US` since 0.12 | `/api/keys`, `/api/sources` |
| `/settings/abroad` | `AbroadPage`: What to look for in the USA | `/api/abroad/searches`, `/{id}/now`, `/api/abroad/offers` |
| `/settings/import` | `ImportPage`: Import costs, Cost of a US price, How we count | `/api/import/rules`, `POST /api/import/landed` |
| `/settings/sites/unsorted?tab=usa` | `AbroadPairs`: Same in the USA? | `/api/abroad/same` (+ `join`, `not`, `skip`) |
| `/resell/usa` | `ImportIdeasPage`: From the USA | `/api/resell/import` |
| Product page, search | `LookInUsaButton`, `ImportCostButton`, `UsaBlock`; `UsaFindBlock` on `FindPage` | `/api/abroad/products/{id}`, `/api/abroad/finds`, `/api/abroad/offers/{id}/landed` |

---

## 16. Dashboards (0.12): from a price period to a chart

Plan: [PLAN_0.12.md](../PLAN_0.12.md), sections 7 to 13; what was built differently: its section 20; files and tests: [TECHNICAL_SHOPS.md, section 30](../TECHNICAL_SHOPS.md#30-version-012). All of this is in the code and its tests; none of it ran on the real data yet.

Every dashboard follows the same path: a job (or nothing) works numbers out of the tables that reading already fills, one `GET` endpoint answers from them, and one view draws them. No step asks a site.

```mermaid
sequenceDiagram
    participant L as ShopLanes (reading)
    participant SP as shop_prices
    participant J as JobRunner
    participant PC as price_changes
    participant KW as kind_index_weeks
    participant API as /api/dashboards/*
    participant W as Web view
    L->>SP: ShopIngestor writes a new period (under one advisory lock)
    J->>SP: Changes: rows above its mark
    J->>PC: insert like changes (on conflict do nothing)
    J->>SP: KindIndex (Monday from 06:00): periods of the missing weeks
    J->>KW: one row per kind and week, written once
    W->>API: GET with the choices of the address
    API->>PC: changes, totals, kinds
    API->>KW: weeks of the chosen kinds
    API-->>W: JSON with asOf (when the job last ran)
    W-->>W: tiles, chart, table twin, ages
```

### 16.1 Home tiles

`GET /api/dashboards/today` (`DashboardEndpoints.TodayAsync`) gives four parts from four small queries: changes whose new price was first seen since yesterday 00:00 Tbilisi time (down and up without shop offers, offers apart, and `asOf`), My list counts (`MyListCounts.Of`, the same rule as the My list page), money (`flips`) and sites (`needFix`, `newSinceYesterday`, `toDecide`, with the same `NeedsYou` rule as Settings, Sites). It never asks `/api/data/health` or `/api/shops/home`. The sidebar line "Data: n new problems" reads the same answer. On the web: `components/Today.tsx`.

### 16.2 Biggest changes: the job `Changes`

1. `JobRunner` gives `Changes` at once after a start, then when 30 minutes have passed since its last finished run, and not for an hour after a failure. It comes after the queued jobs and before the watched items, outside the part that needs reading on.
2. `PriceChanges.FindAsync(db, mark, now)` reads the `shop_prices` rows with an id above `mark` (after a start: the highest `new_price_id` in `price_changes`), finds each row's earlier period of the same item, and keeps a change only when both are alike (`IsLike`: the same "priced for", currency, "from" flag and condition), in lari, not "from", not typed or saved by you, and the price differs.
3. It marks `check_first` (more than 40% either way), `offer_started` (the new period has `reduced`) and `offer_ended` (the old period had `reduced` and the new price is exactly its old price), and inserts with `on conflict (new_price_id) do nothing`. The mark moves to the highest id read, also when nothing was found. The log says "Changes of shop prices: n found, read up to m".
4. **Why by id is safe**: every write to `shop_prices` takes `pg_advisory_xact_lock(20261204)` in `ShopIngestor` until its commit, so a lane cannot commit a lower id after a higher one. A test holds the lock in a second context to pin it.
5. `GET /api/dashboards/changes?days=1|7|30|90&kind=&direction=&order=&checkFirst=&offers=&page=` (`MarketDashboards`) reads `price_changes` with `shop_items` (kind and product now), builds the **net** change of each item in the period (first old price, last new price, the flags of the last change; a net of zero is left out), keeps only items whose newest price is current, and gives totals, the 10 largest drops and rises for the chart, and pages of 20. `/changes/kinds` gives per kind the counts and the middle change. Two requests of the page share one load that is running, never a finished one.
6. `ChangesView.tsx` draws the bars on one zero line and the table. The age of each new price comes from `nowSeenAt`.

### 16.3 Prices by kind: the job `KindIndex`

1. Due at the first chance on or after Monday 06:00 Tbilisi when a full week is not written yet; right after `SourceDays`. After a failure an hour, at most 3 tries a day.
2. `KindIndex.WriteAsync` finds the first missing week (none written: the first full week after the first shop price, the week of 7 Dec 2026) and reads the periods from the Monday before it with one plain scan (no index on `last_seen_at`, on purpose).
3. Per item and week: the price of the period that covers its last look in that week; only periods whose looks are at most 7 days apart; new, per piece, lari, not "from", not "Check it first" (the item's verdict now).
4. Per week and kind: items with a price in this week and the week before; ratio per item; geometric mean per product, then over products. Ratios below 0.5 or above 2.0 are left out and counted (`left_out`). Fewer than 20 products or 3 shops: no index, `gap = tooFew`. The index is chained on the week before, or starts at 100 after a gap or at the first week.
5. Every missing week is written, oldest first, once. `GET /api/dashboards/kinds?kinds=&weeks=12|26|52` and `/kinds/list` read the table; `lastWrittenWeek` lets the view tell a late job ("The index of the week of 14 Dec is not written yet") from a kind with no prices. `KindsView.tsx` and `IndexChart.tsx` draw it; before the first link, the view shows `/changes/kinds` with "Too early to say: from <day>".

### 16.4 Product prices

No new endpoint: `GET /api/shops/products/{id}` gives the price periods, now with `gapDays` per period. In the browser, `lib/history.ts` (`pointsOf`) turns periods into points: a period whose looks were more than 7 days apart gives only its first and last day, so the chart breaks there. `lib/priceStats.ts` works out cheapest now, the change since the first known day of the period, lowest and highest with their days, and "Check it first". `seriesColour` (`lib/colours.ts`) gives each shop its colour from the order of first appearance, so hiding a shop changes no other colour. `PriceOverTime.tsx` holds the card (on the product page and on `/dashboards/prices`), `PriceChart.tsx` the lazy Recharts chart. My list as a board asks at most 12 products at a time; the My list sparkline (`StepLine`) breaks at points marked `afterGap` by `TrackHistory`.

### 16.5 My money

`GET /api/dashboards/money?days=30|90|all` is worked out on each request from `IFlipService.ListAsync` (the same work as `GET /api/flips`, with Hold or sell) and the budget choice in the settings, by `MoneyBoard` (Valuation). The period limits only the result, the pieces sold and the line; tied up, waiting, plans and holdings are of today. Each point of the line is the result from the start of the period to that day, so the last one equals the tile and My purchases to the tetri (a test compares them). `costsSet` is false when a sold purchase has no costs of any kind; the view then says "Before costs". No table, no job.

### 16.6 Data health

`GET /api/dashboards/health?days=14|30|90&market=GE|US&show=&page=` (`HealthDashboard`) reads only `source_days` (indexed on `day`) and the state of `sources`, with the same rule as Settings, Sites (`SourceEndpoints.TroublesAsync`, `NeedsYou`), and the first day of history from `KindIndex.HistoryStartAsync`. The share seen is weighted by goods. Sites come 25 a page, the worst first (needs a fix, to decide, then the lowest share), each with one `HealthAction`. `HealthView.tsx` draws the share line, `HealthMap.tsx` the map of sites by days (one tab stop; arrow keys, Home and End move; each cell a button whose name says the share and failed runs), then the table of 0.10 with the same `show`. On a copy of the dump of 9 Dec it answered in a median of 0.17 to 0.18 s.

### 16.7 USA vs Georgia

`GET /api/dashboards/usa?use=resell|own&kind=&page=` (`DashboardEndpoints.UsaAsync`) first says whether eBay is on and has a key, then asks `IImportService.GetBoardAsync`: every Georgian product that `ImportIdeas.FindAsync` pairs with an eBay offer that may be shown, its first such offer, in eBay's order (search, rank, id), the landed price for the chosen use (`LandedCost`, and `ImportChoice.OwnOf` for own use), and the cheapest current new Georgian shop. `UsaBoard` works out the differences and the tile counts. Best Buy never appears (it pairs by codes and is display only). Nothing is written. `UsaView.tsx` draws the dumbbell, the parts bar (`lib/landedGroups.ts`: US price, transport, taxes, fees) and the table of every part.

### 16.8 Web: routes of 0.12

| Route | Page | API |
|---|---|---|
| `/` | `HomePage` with `Today` (tiles, Look at these) | `/api/dashboards/today`, `/api/brief?period=day`, `/api/shops/home` (older blocks) |
| `/dashboards` | leads to `/dashboards/prices` | |
| `/dashboards/prices` | `PricesView` | `/api/shops/products/{id}`, `/api/shops/targets`, `/api/flips`, `/api/dashboards/changes` |
| `/dashboards/changes` | `ChangesView` | `/api/dashboards/changes`, `/changes/kinds` |
| `/dashboards/kinds` | `KindsView` | `/api/dashboards/kinds`, `/kinds/list`, `/changes/kinds` |
| `/dashboards/money` | `MoneyView` | `/api/dashboards/money` |
| `/dashboards/data` | `HealthView` | `/api/dashboards/health`, `/api/sources` (the table of 0.10) |
| `/dashboards/usa` | `UsaView` | `/api/dashboards/usa`, `POST /api/import/landed` (Cost of a US price) |
| `/resell/purchases`, `/resell/costs` | `FlipsPage` (was `/flips`, `/flips?tab=costs`; `FlipsMoved` keeps the query and `#flip-<id>`) | `/api/flips` |
| `/settings/sites?view=health` | leads to `/dashboards/data` with the same `show` and `market` | |

Dashboards, Buy to resell, Settings and the second-hand pages are lazy routes (`React.lazy` with one `Suspense`), so the first load stays under 750 KB. Tests: `web/tests/dashboards.test.tsx`, `nav.test.tsx`, `look.test.tsx`, `easier.test.tsx`, `usa-board.test.tsx`, and `screens.test.tsx`, which opens every address (old ones too) in six made-up scenarios and checks that every document title is unique.

## 17. Version 0.13: a disappearance, a mark, a message, the books, an ad, a season, a login

Plan: [PLAN_0.13.md](../PLAN_0.13.md); what was built differently: its last section; status and upgrade: [HANDOFF](../HANDOFF.md#what-changed-in-013). All of this is in the code of the working folder and its tests; it has **not run on `ge_deals`** (written on 2026-12-11). Looks with real data were made only on copies restored from daily dumps. No step asks a site that 0.12 did not ask, and no new source is read.

| Feature | Job or writer | Tables | Endpoints | Web |
|---|---|---|---|---|
| Disappeared | `ShopReader` and `ShopIngestor` through `Disappearances` | `item_disappearances`, `list_rounds` | `GET /api/dashboards/gone`, `/api/shops/products/{id}/gone`; `speed` on ideas (`GoneTags`) | `dashboards/GoneView.tsx`, `components/Gone.tsx` |
| How ideas did | job `Marks` (daily from 07:00), `IdeaMarkService`, `IdeaJudge` | `idea_marks`, `idea_outcomes` | `GET /api/resell/ideas-results`, `/ideas-results/rows` | `IdeasResultsPage.tsx` |
| Messages on your phone | `AlertDispatcher`, `PhoneText`, `SavedSearchDrops`, job `PhoneSites` (09:00) | none (settings `Phone`; token in the secrets file) | `/api/telegram` (`GET`, `PUT /token`, `POST`/`GET /link`, `POST /webhook-off`, `PUT /kinds`, `POST /test`, `DELETE`) | `components/Phone.tsx` |
| Books | `BookMath`, `BookLimits`, `BookCsv`, `ReceiptStore`; the daily `Backup` job mirrors receipts | `money_entries`, `receipts` | `/api/books` (`?year=`, `/{year}`, `/{year}.csv`, `/limits`, `PUT /status`, `/entries`), `/api/receipts` | `BooksPage.tsx`, `BooksYearPage.tsx`, `components/Receipts.tsx` |
| Help me sell | `SellService`, `SellHelper` | `flips.sell_facts` | `GET /api/flips/{id}/sell`, `PUT /api/flips/{id}/sell-facts` | `SellPage.tsx` |
| When to buy, from our prices | `TimingService`, `Timing` (pure) | none | `GET /api/resell/timing?kind=` or `?product=` | `components/Timing.tsx` in `WhenToBuyPage.tsx` |
| Server mode | `ServerMode` (Core), `ServerHost`, `OwnerLogin`, `LoginTries` (Api) | none (`Owner` in the secrets file) | `POST /api/login`, `POST /api/logout`, `GET /api/me`, only in server mode | `SignInPage.tsx` |

### 17.1 A disappearance becomes a verdict

```mermaid
sequenceDiagram
    participant R as ShopReader (a round ends)
    participant D as Disappearances
    participant I as ShopIngestor (a later look)
    participant T as item_disappearances / list_rounds
    participant G as GoneService + GoneCount
    participant W as Disappeared view
    R->>D: GoneAsync marks items gone (every list proved it)
    D->>T: one case per item (first seen, last seen, gone on, reason known now)
    D->>T: RoundEndedAsync: one list_rounds row (live, gone)
    I->>D: item seen again: BackAsync
    D->>T: back_on = today on its open case
    W->>G: GET /api/dashboards/gone?kind=&window=14|30&shop=
    G->>T: cases, rounds, site trouble (source_days, sources), items first seen in 120 days
    G-->>W: cohort, within 14 / 30 days, middle days, verdict or tooEarlyFrom, left out by reason
```

1. When a whole round of a site no longer has an item, `ShopReader.GoneAsync` sets `ShopItem.GoneOn` as in 0.12 and, in the same transaction, `Disappearances.AddAsync` writes one `item_disappearances` row with what is known then: `aggregator` (pricechek, ekalata), `started_before`, `rare_reads`. `RoundEndedAsync` writes the round of the list with its live and gone counts; the next round tells how many came back, and `Disappearances.Rotates` (a list of 30 or more, over 30% gone, at least a third back) marks a rotating round.
2. When a later look clears `GoneOn` (`ShopIngestor`), `Disappearances.BackAsync` gives the open case its `back_on`.
3. Nothing is counted by a job. `GoneService` loads the cases and the items first seen in the last 120 days of the chosen kind or shop, and `GoneCount` applies the rules of [PLAN_0.13.md, 5.2](../PLAN_0.13.md#52-rules-and-numbers) and their changes: the list read at most 3 days apart over the item's time, no site trouble, not back within 14 days, not relisted by the same shop, a cohort old enough (window + 3 + 14 days). Verdicts need 20 goods from 3 shops (a product: 5 from 2). A site that cannot show what is gone leaves its goods out as `cannot_tell`.
4. Idea rows, budget lines and niches get `speed` from `GoneTags`, served from memory and counted again in the background when older than 30 minutes.
5. The backfill is in the migration `Version013Gone`: one backfilled case per item gone on the upgrade day, and `list_rounds` seeded from `shop_lists`.

### 17.2 An idea is written down and judged

1. The job `Marks` is due once a day from 07:00 Tbilisi time (`JobRunner`, `MarksHour`), with or without reading. `IdeaMarkService.WriteAsync` writes the ideas of the day: chances since yesterday, budget lines at the saved choice, niches first shown since yesterday, good prices whose current price began since yesterday (at most 200, the largest gaps), ideas from the USA only while the USA is on, and hold-or-sell for purchases with a shop price now. The same thing at the same price is written again only after 14 days.
2. Each mark keeps its price, what it was compared to (the cheapest other shop like for like, seen in the last 7 days; for the USA the cheapest Georgian shop) and when that was seen (`reference_seen_at`).
3. `IdeaMarkService.JudgeAsync` then takes marks whose day + 7, + 30 or + 90 has come, 500 at a time, reads only their products' price periods as of the due day, and `IdeaJudge` (pure) gives `held`, `shrank`, `gone` or `unknown`. One `idea_outcomes` row per mark and window; both tables only grow. The log says "Ideas written down: n; looks after 7, 30 and 90 days added: m".
4. `GET /api/resell/ideas-results?after=7|30|90&kind=` counts in the database (grouped by kind, result and change); a share needs 10 judged cases with a price. "Real purchases" reuses `FlipResults`.

### 17.3 An alert becomes a phone message

```mermaid
flowchart LR
    A[An alert is made<br/>My list, saved search drop,<br/>chance, brief, hold or sell] --> S[(alerts)]
    S --> D{AlertDispatcher}
    D -->|kind not chosen| N1["not sent: not_chosen"]
    D -->|made before onSince| N2[stays not sent]
    D -->|Health alert| N3["daily_line: only in the<br/>09:00 line of job PhoneSites"]
    D -->|over the day's limit| N4["not sent: limit_reached"]
    D -->|chosen, new, within limit| P[PhoneText<br/>only allowed fields]
    P --> TB[TelegramBot.SendAsync<br/>1 a second, plain text]
    TB --> TG[(api.telegram.org)]
    K[TelegramPlace<br/>Keys:telegram, read at every call] --> TB
```

1. **Saving the token** (`PUT /api/telegram/token`, `TelegramService`): the form `^\d+:[A-Za-z0-9_-]{30,}$` is checked first, so nothing that is not a token reaches a URL. Then one `getMe`; only an answer 200 with `ok` saves `botToken` and `botName` through `KeyStore` into `Keys:telegram`. A copy of the app answers 409.
2. **Linking** (`POST /api/telegram/link`, `TelegramLinker`): a code of 16 characters, a link `https://t.me/<bot>?start=<code>`, then `getUpdates` with a 10-second long poll (`LinkPollSeconds`, inside the 15-second timeout of its `HttpClient`) for at most 5 minutes. Only a private chat whose text is exactly `/start <code>` is taken; the chat id is kept as a string; no name is read. A 409 means a webhook: `deleteWebhook` is called only from the button.
3. **Choosing** (`PUT /api/telegram/kinds`): `AppSettings.Phone` keeps the kinds, the most a day (10, 20, 50) and `OnSince`, set the first time a kind is switched on.
4. **Sending**: `AlertDispatcher` saves alerts first, then sends those of a chosen kind made after `OnSince`, at most `TelegramMaxPerRun` (10 at first) a run and the day's limit; the message that reaches the limit says so. `PhoneText` writes the phone text apart from the text in the app. `TelegramPlace` reads `Keys:telegram` at every call and falls back to the old part `Telegram` of the configuration. On 429 it waits once if Telegram asks for 30 s or less; 401 and 403 give "Telegram refused: the bot was blocked or the token is wrong". The `HttpClient` of Telegram has no loggers, because the token is part of the URL.
5. **Saved searches**: after the job `Changes` added rows, `SavedSearchDrops.TellAsync` takes the new drops (like for like, never "check first") and matches them to each saved search whose path is `/shops/find` or `/shops/kind/{code}` without a condition or a fact filter, through the query of `/api/shops/prices` narrowed to those products: one alert per search, at most 3 drops listed, cheapest first.
6. **Sites**: health alerts are never sent one by one. The job `PhoneSites` (from 09:00, scheduled only while "Sites that stopped" is chosen) makes one silent `healthDay` line from the sites whose trouble began since yesterday.

### 17.4 A purchase in the books

1. `GET /api/books?year=` works the months out on each request (`BookMath`) from the purchases, their sales (as `FlipResults` counts them, so the books and My purchases never differ), their cost lines (counted in the month of purchase) and `money_entries`. Planned purchases are in no sum. The year is the sum of its months.
2. `BookLimits` reads `src/GeDeals.Core/Books/seller-rules.json` (rules G1 to G16, each with its article, link and the day it was read) and the status in `AppSettings.Books`; it answers codes (`vat`, `micro`, `small`, `business`, `filing`) with sums and limits; the words are in the web. VAT counts sales of the last 12 months in a row.
3. `GET /api/books/{year}.csv` (`BookCsv`): UTF-8 with a BOM, one row per line, receipts only counted.
4. **Receipts** (`POST /api/receipts`, multipart): `ReceiptStore` checks the first bytes (`%PDF`, JPEG, PNG), at most 10 MB, stores the file as `<guid>.<ext>` under `%USERPROFILE%\ge-deal-tools\receipts\<year>\` (outside OneDrive), keeps the cleaned name only as a label, and opens it as an attachment. After each daily dump, `JobRunner` copies new receipt files into `backups\receipts\` named by SHA-256 (never deleted there); the weekly restore check (`BackupChecker`) reports "n receipt files missing". Deleting a purchase or a cost with receipts answers 409 until `?withReceipts=true`.

### 17.5 Help me sell

`GET /api/flips/{id}/sell` (`SellService`) reads the purchase, the cheapest counting new shop price of its product (used only when seen in the last 7 days), the same used middle that My purchases shows (`ResellService.SecondHand`, only when Known), and the ads of the second-hand sites of the kind's branch in `category-tree.json`. `SellHelper` (pure) gives the range (bottom: break-even rounded up to whole lari; top: the shop price for new conditions, the used middle for used ones), the English and Georgian text from fixed phrases and his choices, and the order of the sites. His note passes `PhoneNumbers.RedactAll`. `PUT /api/flips/{id}/sell-facts` saves the choices in `flips.sell_facts` and answers the page again. Nothing is posted anywhere.

### 17.6 When to buy, from our prices

`GET /api/resell/timing?kind=` or `?product=` (`TimingService`) reads offer starts per day (`price_changes` with `offer_started`, and first price periods with `reduced` of goods first seen after the first round of their list), the part of goods seen per week (`source_days.seen_7d`), and the kind's index weeks (`kind_index_weeks`). `Timing` (pure) builds the weeks (a week with fewer than half the goods seen is a gap), the holiday periods from `import-rules.json` (holidays less than 14 days apart join), and the three statements with their first days. Geostat is not called. On a copy the biggest kind answered in a median of about 200 ms.

### 17.7 Server mode at start

```mermaid
flowchart TD
    S[Program start] --> M{App:Mode = Server?}
    M -->|no| L["0.12 path: 127.0.0.1 and App:Port,<br/>no login, Windows paths"]
    M -->|yes| C{"ServerMode.Refusal:<br/>owner login, public host,<br/>data folder, no GeDeals.sln above?"}
    C -->|something missing| X[Stop with a message<br/>that names it, never a value]
    C -->|all there| SV["ServerHost.Listen on App:Urls,<br/>forwarded headers, HSTS,<br/>OwnerLogin cookie, LoginTries,<br/>AppPaths under Paths:Data"]
```

The check runs right after `Build()`, before the database and before Kestrel. `ProjectFolder` (a service) finds `GeDeals.sln`; only code can replace it, which one test does. `AppHost.IsCopy` and `AppHost.Refusal` take the result, so on this PC server mode never turns a copy into the real app. `--set-owner <user>` reads the password twice from the keyboard (12 characters or more) and writes a PBKDF2 hash into the part `Owner` of the secrets file. The guide: [server.md](server.md).

### 17.8 Web: routes of 0.13

| Route | Page | API |
|---|---|---|
| `/dashboards/gone` | `GoneView` (under More) | `/api/dashboards/gone` |
| `/shops/products/:id` (block "How fast it disappears", link "When does it move?") | `ShopProductPage` with `ProductGone` | `/api/shops/products/{id}/gone` |
| `/resell/ideas-results` | `IdeasResultsPage` | `/api/resell/ideas-results`, `/rows` |
| `/resell/books`, `/resell/books/:year` | `BooksPage`, `BooksYearPage` | `/api/books…`, `/api/receipts` |
| `/resell/purchases/:id/sell` | `SellPage` | `/api/flips/{id}/sell`, `/sell-facts` |
| `/resell/when` (`?view=official` for Geostat, `?product=<id>`) | `WhenToBuyPage` with `Timing` | `/api/resell/timing`, the Geostat endpoints of 0.11 |
| `/settings#phone` | `SettingsPage` with `Phone` | `/api/telegram` |
| any page, server mode only, when not signed in | `SignInPage` | `/api/login`, `/api/me`, `/api/logout` |

Tests: `web/tests/gone.test.tsx`, `ideas-results.test.tsx`, `settings-phone.test.tsx`, `books.test.tsx`, `sell.test.tsx`, `timing.test.tsx`, `server.test.tsx`, and `screens.test.tsx` and `nav.test.tsx` with the new addresses and tabs. The mock answers are in `web/dev/mockGone.ts`, `mockIdeas.ts`, `mockPhone.ts`, `mockBooks.ts`, `mockSell.ts`, `mockTiming.ts` and `mockServer.ts` (`/__mock/server` plays server mode).

---

## 18. Version 0.14: a page of a US shop, from the request to the screen

By the owner's decision of 11 December 2026 the app reads the public price list `/products.json` of US shops that sell through Shopify, where robots.txt allows it, even where Shopify's standard terms forbid it ([PLAN_0.14.md, section 3](../PLAN_0.14.md#3-the-owners-decision-and-where-it-stops)). This section follows one host from the owner's file to a price on a product page. Nothing here runs until the USA **and** "Read US shops" are on (`UsShops.On`); both are off at first.

```mermaid
sequenceDiagram
    participant L as ShopLanes.UsNextAsync
    participant R as ShopReader (US branch)
    participant Li as UsLister
    participant D as UsDoor
    participant G as SiteLimiter, gate lane shopify-us
    participant S as US Shopify shop
    participant DB as PostgreSQL
    L->>R: NextUsAsync: a shop due?
    alt a shop is due
        R->>D: SendAsync(host, /products.json?limit=250&page=N)
        D->>DB: in us_shops? never read? refused? stopped? switches? lane? hour, day, 20 pages?
        D->>S: /robots.txt (at most once a day)
        D->>G: wait 15 s or the crawl-delay, one at a time
        G->>S: GET, User-Agent GeDealTracker/0.14
        S-->>D: JSON, or a refusal
        D->>DB: count in us_hours and source_usage
        D-->>R: the page (a refusal marks the shop for good)
        R->>DB: UsShopIngestor: us_items, us_prices, next_page
    else no shop is due
        L->>Li: NextAsync: fill freed places, one refresh, or one check
        Li->>D: robots.txt, /meta.json, one /products.json page
        Li->>DB: state of the host, and a sources row when it passes
    end
```

### 18.1 A host comes in

**Add hosts** sends the file to `POST /api/us-shops/import` (multipart, at most 10 MB; field `shopifyOnly`). `UsImport.AddAsync` reads it line by line with `UsList.Read`: at most 200,000 lines; the host of the first column that is a host name; a line with `@` or a space is no host, so e-mails, phones and names are dropped. `UsList.Filter` drops, without any request: hosts twice in the file (`x.com` and `www.x.com` are one), hosts already in `us_shops`, the never-read list (`UsShops.IsNeverRead`: a label `amazon`, `amzn`, `walmart`, `target`, `ebay` or `bestbuy`, so `bestbuy.ca` is dropped and `targetsports.com` is not), hosts "not in the USA by their address" (every two-letter ending but `.us` and a list of open endings such as `.co`, `.io`, `.ai`; also `.co.uk`, `.com.au`), and `*.myshopify.com` names of shops known by their own address. The rest become `us_shops` rows in state `Waiting`, with their place in the file (`rank`), the file's name (`from_list`, never its folder) and `dns_check` when "Keep only Shopify addresses" was ticked. The answer counts what waits and what was dropped, by reason. No shop is asked.

### 18.2 A host is checked (`UsLister`)

The US lane calls `UsLister.NextAsync` only when `NextUsAsync` finds no shop to read, so reading always comes first. One step does one of these:

1. **Places.** A shop that waits as "Group full" takes a place that freed in its type, in the order of the file. Places of a thin type are not given to another.
2. **Refresh.** A kept shop whose `next_check_on` has come (a month after its last check): robots.txt and `/meta.json` again. A refusal, a robots.txt that now forbids, another country or currency, fewer than 50 products or no `/meta.json` drops it: its state changes, its source is switched off, its items stay and grow old, and the next of its type takes its place.
3. **Check.** Only while `UsBudget.TodayAsync` says the check has some of today's share left (`DailyPages.UsCheckShare`: what the gate can send in a day, about 4,374, less the pages and robots.txt that the due shops still need and 2 requests per due refresh, at most 3,000; from 20:00 Tbilisi also what is still unused). The next `Waiting` host by rank (and hosts that were "robots.txt forbids it" or "Too small" 90 days ago):
   - with `dns_check`, a DNS look-up first (`SystemDns`, 20 a second, at most 40 a step): not on `23.227.38.0/24` or `2620:127:f00f::/48` means "Not Shopify" ("Not at a Shopify address (DNS check)") without any request;
   - `UsDoor.AllowsAsync`: robots.txt must allow both `/meta.json` and `/products.json?limit=250&page=1` for `GeDealTracker` (else `*`);
   - `/meta.json`: `UsList.Meta` keeps the name, country, currency, "ships to" (`US` or `*`) and product count, and the description only for this step; `UsList.Judge` in this order: the USA, then dollars, then ships to the USA, then at least 50 products. A `/meta.json` without `myshopify_domain` and `published_products_count` is no Shopify answer;
   - one `/products.json` page: `UsList.GroupOf` takes the most common of the 12 types by `ShopKinds.Judge` (the description breaks a tie); none of them means "Sells other goods". Words such as "refurbished" or "pre-owned" in the name or description mark the shop "Sells used goods".

   A shop that passes and has a place gets state `Ok` and a `sources` row of market `US` and reader `shopify-us` (never a `shops` row); it is read from its next turn. A 5xx, a network error or a robots.txt that is a web page is asked again the next day; after 3 such days the host is "Not Shopify" ("No usable answer on 3 days"). A redirect to another host makes it "Moved", and the new host waits as a candidate of its own. A refusal at any step is final.

### 18.3 A shop is read

`ShopReader.NextUsAsync` picks the next shop with one SQL query: state `Ok`, in dollars, not stopped by the owner, its type on, its source on and not blocked, not at its 20 pages today, not failed today; a round in progress first (`next_page` > 1), then the oldest finished round older than 7 days, then rank. Once a day it first deletes US items unseen for 90 days, with their prices (`UsShopIngestor.DeleteOldAsync`; Georgian rows are never touched).

`ReadUsAsync` opens one `collection_runs` row and asks `/products.json?limit=250&page=N` through `UsDoor.SendAsync`, from the page kept on the `us_shops` row, at most 20 pages today:

- **The door**, in order: the host in `us_shops`; never-read; refused or password page; stopped by the owner; the switches; the lane's wait or pause (`UsLane.Waits`); the day (6,000) and the hour (250) from `us_hours`; the shop's 20 pages from `source_usage`; robots.txt (kept on the row for 24 hours, read only on a day the shop is asked; a crawl-delay over 600 s counts as forbidden); then the gate `lane:shopify-us` with the pause of 15 s or the crawl-delay, and the same checks again behind the gate. The request is counted before it is sent. Headers: `SiteValues.GetAsUsReader` only (`User-Agent`, `Accept-Language: en`, `Accept`).
- **Refusals** (`UsDoor.Refusal`, on top of `SiteClient.RefusalReason`): 401, 403, 429, 430, a challenge or "Just a moment", a redirect to a login, a redirect to `/password`, or a page with `action="/password"` where JSON was asked. The shop gets state `Refused` or `PasswordPage` with its reason, its source is blocked, and it is never asked again under either of its names (with or without `www.`). After a 429 or 430, `UsLane.AfterLimit` makes the lane wait 10 minutes or the Retry-After, whichever is longer; 3 different shops within an hour pause it until the next Tbilisi day; 3 paused days in a row switch "Read US shops" off.
- **The page** (`UsProducts.Read`): per product, the lowest variant price above 0, the old price (`compare_at_price`) of that variant only when above it, "from" when the variants differ in price, in stock when any variant is available, and the grams of that variant only when above 0. Nothing of `body_html`, images, tags or options is kept. 404 on `/products.json` makes the shop "Not Shopify"; a redirect to another host makes it "Moved".
- **Storing** (`UsShopIngestor.ApplyAsync`): one batch per page, an upsert by (source, Shopify id) into `us_items`. Kind by `ShopKinds.Judge` (the dollar price in lari only helps to judge, never stored), brand, condition from the title, product type and tags (`UsConditions`: "refurbished", "renewed" → Refurbished; "used", "pre-owned", "like new", "grade a" … → Used; "open box" → Opened; else New, and in a shop that sells used goods only "new" or "sealed" is New), and only for New items the keys for proposals: the device key (`ShopModels`), the maker key (only when the shop's vendor is the brand) and the LEGO set number (4 to 7 digits when the title or vendor says LEGO; a year is passed over). Kinds the owner left out are not stored. A new `us_prices` period only when the price, the old price or "from" changed; else the last period gets today as its last day.
- **Paging**: a page with fewer than 250 products ends the round (`next_page` back to 1, `round_done_on` today); else the next page is kept for the next turn or the next day. If page 2 repeats page 1, or is empty while the shop says it has more than 250 products, the shop is marked "Only its first 250 goods can be read".

Nothing of a US page reaches `shops`, `shop_items`, `shop_prices`, `shop_products`, `finds`, lists, verdicts, disappearances or Prices by kind; a test compares those tables before and after reading.

### 18.4 From a US item to the screen

`UsShopOffers` (Valuation) turns `us_items` rows into the offer records that the rules of 0.11 already take, in memory only (never into `abroad_offers`). Every query has an index and a limit.

- **Pairs.** A US shop is a source with no codes of its own (`ByCodes = false`, `FromShop = true`). `AbroadMatch.Propose` proposes by the LEGO set number (`us_items.lego_set` or the title), by the maker code (vendor is the brand, never for LEGO keys) or by the device key; never by words. `AbroadMatch.ShopNeverWords` ("light kit", "led", "display case", "stand", "for lego" …) block a proposal when the Georgian titles do not have the word. The answer goes through the existing `/api/abroad/same/join|not|skip` into `market_pairs`: a LEGO or maker-code answer is kept for the item's own key `<source>:<id>`, a model answer for `device:<key>` (so it also holds for eBay).
- **Landed cost.** `LandedCost` of 0.11 with the asking price in dollars, US shipping from the Import costs setting (an estimate), and the weight: grams above 0 → `WeightFrom.Source` ("Weight 0.45 kg, from the shop"), else the weight of its kind → "(estimate)". `GET /api/us-items/{id}/landed` gives the breakdown of one item.
- **Product page**: `GET /api/products/{id}/us-shops` asks the answered keys, `lego_set`, `maker_key` and `device_key` (each at most 200 rows), keeps what the rules pair or propose, and returns the 5 cheapest landed with "from N shops". Items of stopped shops or of a type switched off are left out (`HiddenAsync`).
- **Search**: `GET /api/search/us-shops?q=` uses `word_similarity` of `pg_trgm` (at least 0.3, with the GIN trigram index on the title): 5 lines, never a pair.
- **Same in the USA?**: `GET /api/abroad/same/us-shops?after=<id>` pages by item id (about 20 pairs a page); it starts from the keys of the new Georgian products and asks the three indexed columns for them.
- **From the USA, budget, niches**: `ImportIdeas` takes the US items answered Same that are New, in stock and seen in the last 8 days (`UsShopOffers.FreshDays`); per product only the cheapest landed counts, and the line names how many shops and the oldest price's age.
- **USA vs Georgia**: `GET /api/dashboards/usa?source=us-shops` (the default; `ebay-us` and `bestbuy` are the others, anything else is 400).
- **Data health and Settings**: `GET /api/us-shops/summary` (counts by state, requests of today and this hour, bytes today, the lane, the check line, the types with their kept shops), `GET /api/us-shops?state=&group=&q=&page=` (the table), `POST /api/us-shops/{id}/off` and `/on` (a refused shop answers 409), `GET` and `PUT /api/settings/us-shops`. `HealthDashboard`, `SourceEndpoints.TroublesAsync` and `SourceDays` leave US shops out, so the eBay and Best Buy rows and the Georgian health stay as they were.

### 18.5 Web: routes of 0.14

| Route | Page | API |
|---|---|---|
| `/settings#us-shops` (under Markets) | `SettingsPage` with `UsShopsSection` | `/api/settings/us-shops`, `/api/us-shops/summary`, `/api/us-shops/import` |
| `/dashboards/data?market=US` and `/settings/sites?market=US` | `HealthView`, `SitesPage` with `UsShopsHealth` (first) | `/api/us-shops/summary`, `/api/us-shops`, `/off`, `/on` |
| `/shops/products/:id`, part "US shops" | `ShopProductPage` with `UsShopsBlock` | `/api/products/{id}/us-shops` |
| `/shops/find?q=…`, part "In US shops" | `FindPage` with `UsShopsFindBlock` | `/api/search/us-shops` |
| `/settings/sites/unsorted?tab=usa` | `UnsortedPage` with `SameInUsShops`, then `SameInUsa` | `/api/abroad/same/us-shops`, `/api/abroad/same/join|not|skip` |
| `/dashboards/usa?source=us-shops` | `UsaView` | `/api/dashboards/usa` |
| `/resell/usa` | `ImportIdeasPage` | `/api/resell/import`, `/api/us-shops/summary` |

Tests: .NET `UsShopTests`, `UsListTests`, `UsListSampleTests` (real requests, only when the variables `US_SAMPLE` and `US_SAMPLE_OUT` are set; otherwise it does nothing), `UsShowTests`, `UsShopApiTests`, `UsShowApiTests`, and new cases in `ShopMigrationTests`, `ShopLanesTests`, `DashboardUsaTests`, `DataHealthTests`; web `us-shops.test.tsx`, `us-show.test.tsx`, and `screens.test.tsx`, `usa-board.test.tsx`, `usa-ideas.test.tsx`, `pairs.test.tsx`. The mock answers are in `web/dev/mockUsShops.ts`.
