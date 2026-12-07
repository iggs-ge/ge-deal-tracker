# GE Deal Tracker: Technical flow

How the app works, step by step, for version 0.10. Written on 2026-12-07, the day the app on this PC was upgraded to 0.10 (09:37 Tbilisi time).

This guide follows the data: from a page of a shop to a price in the database, to a verdict, a message, a backup. It names the classes that do each step, so you can open the code. It does not repeat every rule: each section links to the detailed document.

The other guides:

- [1. Product](1-product.md): what the app does for its owner, screen by screen.
- [2. Business](2-business.md): why, for whom, and what it is worth.
- [3. System design](3-system-design.md): the parts, the database tables and the decisions behind them.
- **4. Technical flow** (this one).

Numbers marked "seen" come from the running app (`GET http://127.0.0.1:5080/api/...`) on 2026-12-07 at about 09:40, a few minutes after the upgrade. They are rounded. "Not proven" means it is in the code and the tests, but nobody has watched it work on real data yet.

Contents: [1 Who does what](#1-who-does-what-and-when) · [2 A reading round](#2-a-reading-round-of-a-shop-site) · [3 Update now](#3-update-now-end-to-end) · [4 Search](#4-search) · [5 Same product](#5-joining-the-same-product-across-shops) · [6 Good price](#6-a-good-price-verdict) · [7 Spend my budget](#7-spend-my-budget) · [8 Alerts](#8-alerts-and-messages) · [9 Money brief](#9-the-money-brief) · [10 Backup](#10-the-daily-backup-and-the-checked-restore) · [11 Start, upgrade, way back](#11-start-upgrade-and-way-back) · [12 A copy](#12-a-copy-on-another-port) · [13 Build, test, logs, data](#13-build-test-logs-and-data) · [14 Code map](#14-code-map)

---

## 1. Who does what, and when

One program (`GeDeals.Api`) runs on this PC. It listens on `127.0.0.1` only, so no other device can reach it. Inside it, three kinds of workers run side by side.

```mermaid
flowchart LR
    B["Browser<br/>React app"] -->|"HTTP /api"| API["Endpoints<br/>GeDeals.Api"]
    X["Chrome extension<br/>Save this page"] -->|"POST /api/page-imports"| API
    API --> DB[("PostgreSQL<br/>ge_deals, port 5433")]
    W["CollectionWorker<br/>one job at a time"] --> DB
    L["ShopLanes<br/>8 lanes for shops<br/>+ 1 for a new shop"] --> DB
    W -->|"second-hand sites,<br/>rates, evidence"| WEB(("Websites"))
    L -->|"shop sites"| WEB
    W -->|"optional"| TG(("Telegram"))
    L -->|"optional"| TG
    API -.->|"Wake"| W
    API -.->|"Wake"| L
```

- **Endpoints** answer the screens. They read the database and never call a site. When you ask for work (for example "Update now"), they write a row and wake the workers.
- **`ShopLanes`** read shop sites: up to 8 sites at the same time (setting "lanes", 8 seen), never the same site twice at once. A ninth lane reads a shop that you are adding ([section 2.3](#23-two-other-ways-in-save-this-page-and-add-a-shop)).
- **`CollectionWorker`** runs everything else, one job at a time. `JobRunner.NextAsync` picks the next job in this order:

| Order | Job | When |
|---|---|---|
| 1 | `Backup` | No daily dump of today yet (so right after midnight in Tbilisi), retried after 1 hour |
| 2 | `SourceDays` | Once a day from 06:00: one data-health row per site |
| (beside) | Checked restore | Sundays from 05:00, if today's dump exists ([section 10](#10-the-daily-backup-and-the-checked-restore)) |
| 3 | `Rates` | Exchange rates, every 6 hours |
| 4 | `LiveCheck` | "Check now" of second-hand, waiting |
| 5 | `Catalog` | Categories of second-hand sites, weekly |
| 6 | What you asked for | Jobs in `JobQueue`, for example "judge all prices again" after a settings change |
| 7 | `Focus`, `Sweep`, `Check` | Second-hand watch list |
| 8 | `Valuation` | Second-hand advice, once a day |
| 9 | `Facts` | Sort all goods again after the rule files changed |
| 10 | `ShopVerdicts` | Judge all shop prices again, when the table `finds` is from an older version (or when it is queued as in row 6: "What a good price is" changed, a lane's judging failed, or `POST /api/finds/build`) |
| 11 | `ShopDay` | Once a day: judge again only what changed with time (offers that ended, prices that got old) |
| 12 | `Niches` | Every 4 hours, or 15 minutes while none was found |
| 13 | `Brief` | Money brief, once a day from 08:00 |
| 14 | `Evidence`, `Recompute`, `Rotation`, `Expired` | Geostat and others, slow reading of second-hand, cleanup |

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

Every morning from 06:00 the job `SourceDays` writes one row per site: goods, goods seen in the last 2 days, stock unknown, not recognised, failed runs, pages of yesterday. "New and gone since yesterday" in Data health comes from two such rows. Seen on 2026-12-07: 275 rows written at 09:37, 98% of the goods seen in the last 2 days.

More: [TECHNICAL_SHOPS.md, section 8 (reading)](../TECHNICAL_SHOPS.md#8-reading), [6 (prices and history)](../TECHNICAL_SHOPS.md#6-prices-and-history), [4.1 (kinds)](../TECHNICAL_SHOPS.md#41-kinds), [28.3 (kinds in 0.10)](../TECHNICAL_SHOPS.md#283-kinds-the-product-before-its-accessories), [PLAN_0.10.md, section 4 (broken sites)](../PLAN_0.10.md#4-sites-broken-sites-back).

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
`20261206115645_Version010Sites`, `20261206183000_Version010Right`, `20261206183530_Version010Kinds`, `20261206214401_Version010Now`, `20261207002153_Version010Health`, `20261207021700_Version010Same`. All migrations are in `src/GeDeals.Core/Data/Migrations` (17 in total).

### 11.3 Way back

The program of 0.9 never runs on the upgraded database. The way back restores the copy of 0.9 into a **new** database and starts the saved program of 0.9 against it. Its copy is in `%USERPROFILE%\ge-deal-tools\backups\program-0.9` (program, secrets and `ge_deals.dump`, made at 09:33 on 2026-12-07). What was read after the upgrade is not in it. The exact steps: [HANDOFF, Way back to 0.9](../HANDOFF.md#way-back-to-09). The upgrade steps themselves: [HANDOFF, Upgrade to 0.10](../HANDOFF.md#upgrade-to-010). Not tried.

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

- `npm run build` writes `web/dist`, which the running app serves. While the app runs, build elsewhere: `npx vite build --outDir <another folder>`.
- `npm run dev` starts Vite on port 5173 against the API; `npm run dev:mock` runs with made-up data.
- No test calls a real website. Collector tests use saved pages in `tests/GeDeals.Collectors.Tests/Fixtures` and a fake HTTP handler.
- Code graph: `C:/Users/giorg/ge-deal-tools/codegraph/node_modules/.bin/codegraph` with `CODEGRAPH_TELEMETRY=0 DO_NOT_TRACK=1 CODEGRAPH_NO_DAEMON=1`, run from the project folder: `explore "<question>"`, `callers`, `impact`.

Last result (2026-12-07, before the upgrade): 3,310 of 3,311 .NET tests pass (the one that failed waits too little for a dump under load and passed alone 3 times); all 3,857 web tests pass, lint and type check pass.

### 13.2 Where things live

| What | Where |
|---|---|
| App log, one per start, newest 10 kept | `logs\app-*.log` |
| PostgreSQL start log | `logs\pg_ctl.log`, `%USERPROFILE%\ge-deal-tools\postgres.log` |
| Database files (PostgreSQL 17, port 5433) | `%USERPROFILE%\ge-deal-tools\pgdata` |
| Daily and before-update dumps | `%USERPROFILE%\ge-deal-tools\backups\daily` |
| Programs of earlier versions | `%USERPROFILE%\ge-deal-tools\backups\program-0.7`, `-0.8`, `-0.9` |
| Pages of shops that failed, 7 days | `%USERPROFILE%\ge-deal-tools\failed-pages` (none yet at 09:41) |
| Second-hand answers without personal data | `data\raw` |
| Connection string, Telegram keys | `.secrets\appsettings.Local.json` (never share; the folder is in OneDrive) |
| Log levels | `src\GeDeals.Api\appsettings.json` |
| Built program | `src\GeDeals.Api\bin\Release\net10.0` |
| Built web | `web\dist` |
| .NET SDK, PostgreSQL, code graph | `%USERPROFILE%\ge-deal-tools` |

The app logs a warning for every failed run ("Shop run <id> on <site> ended as Failed: <error>"), and each job's start and end. It never logs the connection string or the bot token.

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
| `Data/` | `AppDbContext`, `Migrations/` (17), `DatabaseSeeder`, `AnalyticsViews` |
| `Entities/`, `Model/`, `Dtos/` | Tables (`Listing`, `ShopItem`, `ShopPrice`, `ShopProduct`, `Source`, `CollectionRun`, `ShopUpdate`, `SourceDay`, `BackupCheck` ...), enums, the JSON contract of the API |
| `Shops/` | `ShopIngestor` (store a page), `ShopKinds` + `shop-kinds.json` (kinds), `ShopConditions` (new or used), `ShopIdentity`, `ShopFacts`, `ShopModels` + `shop-models.json` (same product), `ShopSame` ("Same product?"), `ShopSorter` (sort again, join), `ShopRepair`, `ShopRepair010`, `ShopMoves` (redirects), `ShopSites` + `shop-sites.json` (252 more shop sites), `ShopSize`, `ShopBrands`, `Barcode`, `PublicAddress`, `FindSql` |
| `Config/` | `AppHost` (port, database, copy guard), `DailyPages` (pages of the day), `TbilisiTime`, `ProjectPaths` |
| `Catalog/` | Second-hand category tree, `SearchText` (spellings), `PhoneNumbers`, `ListingSearch` |

### `src/GeDeals.Collectors`: the only code that calls sites

| Folder | Main classes |
|---|---|
| `Http/` | `SiteClient` (the one door to every site: robots, counts, refusals, redirects), `SiteLimiter` (pause), `Robots`, `SafeAddresses` |
| `Shops/` | `ShopReader` (+ `.Updates.cs`), `ShopPlan`, `ShopUpdates`, `ShopSystemConnector` (generic reader), 13 own connectors (`EkalataConnector`, `NabijiConnector`, `DressupConnector`, `PricechekConnector`, `CsCartConnector`, ...), `ShopLooker` (add a shop), `ShopPageImporter`, `StandardProduct` |
| `Sites/` | Second-hand connectors: `SsGeConnector`, `MyAutoConnector`, `MyMarketConnector`, `MyHomeConnector`, `MyPartsConnector`, `AutoPapaConnector`, `GancxadebebiConnector` |
| root | `CollectionService` (second-hand jobs), `LiveCheckService`, `PageReader`, `ListingIngestor`, `PageImporter` (extension), `RateService`, `EvidenceCollector` (Geostat, NHTSA), `RawStore`, `Scrubber` |

### `src/GeDeals.Valuation`: judging and telling; calls no site (only Telegram, when set up)

| Folder | Main classes |
|---|---|
| `Shops/` | `ShopPriceService` (judge and write `finds`), `ShopVerdicts`, `UsualPrice`, `FindWriter`, `FindService`, `ShopViewService` (Home, lists, product page, search), `ShopTargetService` (My list), `ResellIdeas`, `BudgetService`, `BudgetMix`, `ChanceService`, `BriefService`, `NicheService`, `NicheFinder`, `FlipHold` (`FlipService`), `SecondHandPrices` |
| root | Second-hand: `ValuationService`, `ListingValuer`, `Grouping`, `MarketMath`, `ResaleMath`, `AdvisorService`, `DealCheckService`, `RuleService`. Messages: `AlertService`, `AlertDispatcher`, `AlertTexts`, `TelegramSender` |

### `src/GeDeals.Api`: the program

| Folder | Main classes |
|---|---|
| root | `Program` (setup, routes), `DatabaseStart` (before the port opens), `LocalOnly` (127.0.0.1 only, origin checks), `Validation`, `ItemInput` |
| `Endpoints/` | One file per area: `ShopEndpoints`, `FindEndpoints`, `UpdateEndpoints`, `DataEndpoints`, `SourceEndpoints`, `ResellEndpoints`, `FlipEndpoints`, `MarketEndpoints`, `ListingEndpoints`, `PageImportEndpoints`, `RuleEndpoints`, `SystemEndpoints` ... |
| `Worker/` | `CollectionWorker`, `JobRunner`, `JobQueue`, `ReadingPlan`, `ShopLanes` + `ShopBoard`, `Backup`, `BackupChecker`, `SourceDays` |

### The rest

| Folder | What |
|---|---|
| `web/src` | React 19 + Vite + TanStack Query. `pages/` (one file per screen: `HomePage`, `FindPage`, `ShopProductPage`, `BudgetPage`, `BriefPage`, `SitesPage`, `UnsortedPage`, `DataPage` ...), `components/`, `api/` (`client.ts`, `hooks.ts`, `types.ts`), `i18n/`. Routes in `App.tsx` |
| `extension/` | Chrome extension 1.3 "GE Deal Tracker" (Save this page): `manifest.json`, `popup.js`, `page.js` (lists), `shop-page.js` (one product), `shop-rules.json`. Talks only to `127.0.0.1:5080` |
| `scripts/` | `start.ps1`, `stop.ps1`, `measure-kinds/` (read-only measurement of the kind rules on exported goods) |
| `tests/` | `GeDeals.Api.Tests`, `GeDeals.Collectors.Tests` (with `Fixtures/`), `GeDeals.Valuation.Tests`, `Shared/` (test database, sample data); web tests in `web/tests` |

The routes and endpoints in full: [TECHNICAL_SHOPS.md, section 14 (HTTP API)](../TECHNICAL_SHOPS.md#14-http-api) and [15 (web app)](../TECHNICAL_SHOPS.md#15-web-app), [TECHNICAL.md, section 8](../TECHNICAL.md#8-http-api). The tables: [3-system-design.md](3-system-design.md).
