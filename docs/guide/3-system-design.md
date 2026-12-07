# GE Deal Tracker: System design

For version 0.10. Written on 2026-12-07. All numbers from the running app are from that day, between 09:37 and 09:56 Tbilisi time.

This guide explains how the parts of the app fit together, what is stored, and why it was built this way. The other guides:

- [1. Product](1-product.md): what the owner sees and can do.
- [2. Business](2-business.md): the money side, buy now and sell later.
- 3. System design: this page.
- [4. Technical flow](4-technical-flow.md): step by step, how one page of a site becomes a price on the screen.

> **Version note.** The upgrade to 0.10 ran on 2026-12-07 at 09:37 (the log line "Repair of 0.10" and the file `backups\daily\before-update-2026-12-07-093726.dump`). [OVERVIEW](../OVERVIEW.md) and [HANDOFF](../HANDOFF.md) were written a few hours before and still say that 0.9 runs.

Contents: [1. In one minute](#1-in-one-minute) · [2. The big picture](#2-the-big-picture) · [3. Data model](#3-data-model) · [4. Key design decisions](#4-key-design-decisions-and-why) · [5. Non-functional](#5-non-functional-qualities) · [6. A later move off this PC](#6-a-later-move-off-this-pc-future) · [7. Read more](#7-read-more)

---

## 1. In one minute

- **One program on one PC.** A .NET 10 web server with a background worker. It listens only on `http://127.0.0.1:5080`. There is no login, because no other device can reach it.
- **One database.** PostgreSQL 17 on port 5433 of the same PC. Every screen answers from it, never from a website.
- **Readers call websites slowly**, in the background: shops and second-hand boards of Georgia. They obey `robots.txt`, a pause between requests and a page limit per day.
- **Valuation** turns the stored prices into verdicts ("Good price", "Too early to say", "Check it first"), ideas and alerts.
- **The web app** (React) and **a Chrome extension** are the two ways in for the owner.
- **History is the asset.** It cannot be read again later, so it is never deleted, and a copy of the database is made every day.

---

## 2. The big picture

### 2.1 The parts

| Part | What it is | Where in the code |
|---|---|---|
| **Sites** | 275 sources on 2026-12-07: 265 shop sites, 7 second-hand boards, and 3 others (the National Bank for rates, Geostat, and the US car database NHTSA). Of the 265 shop sites, 252 are rows in a data file and share one reader per shop system; 13 older shops have readers written for them | `src/GeDeals.Core/Shops/shop-sites.json` (252 rows); the 13 older shops: `src/GeDeals.Collectors/Shops` |
| **Readers (collectors)** | Code that asks one site for one page and turns the answer into facts: title, price, stock, size, barcode. One door to all sites, `SiteClient`, with `robots.txt`, the pause and the stop rules inside it | `src/GeDeals.Collectors` (`Http/`, `Shops/`, `Sites/`) |
| **Scheduler: the worker** | One background loop. It runs one job at a time: second-hand reading, exchange rates, regular jobs (backup, data health, sorting, verdicts, niches, brief) | `src/GeDeals.Api/Worker/CollectionWorker.cs`, `JobRunner.cs` |
| **Scheduler: the shop lanes** | Up to 8 lanes read shop sites side by side. Each site is read by one lane at a time. "Update now" pages go first | `src/GeDeals.Api/Worker/ShopLanes.cs` |
| **PostgreSQL** | About 47 tables: prices, history, products, purchases, alerts, settings | `src/GeDeals.Core/Entities`, `Data/AppDbContext.cs`, `Data/Migrations` |
| **Valuation** | Verdicts of shop prices, the normal price of second-hand listings, ideas, niches, the budget, alerts. It never calls a site | `src/GeDeals.Valuation` |
| **API** | HTTP endpoints under `/api`, the guard that keeps the app local, and the files of the web app | `src/GeDeals.Api/Endpoints`, `LocalOnly.cs`, `Program.cs` |
| **Web app** | React 19, built with Vite into `web/dist` and served by the API. All text in English | `web/src` |
| **Extension** | "GE Deal Tracker" 1.3 for Chrome. Saves the page the owner has open. It asks the site for nothing | `extension/` |
| **Alerts** | Messages in the app, and on Telegram if a bot is set up (not set up on 2026-12-07) | `src/GeDeals.Valuation/AlertDispatcher.cs`, `TelegramSender.cs` |
| **Backups** | A daily `pg_dump`, a dump before every upgrade, a weekly checked restore, an optional second copy on another drive | `src/GeDeals.Api/Worker/Backup.cs`, `BackupChecker.cs` |

The four .NET projects have strict borders. `Collectors` and `Valuation` do not know each other. They meet only in the database and in the host. `Core` holds what both need (tables, data files, rules for kinds and sizes) and never calls a site. More: [TECHNICAL.md, section 1](../TECHNICAL.md#1-architecture) and [TECHNICAL_SHOPS.md, section 2](../TECHNICAL_SHOPS.md#2-parts-of-the-code).

### 2.2 Context: the app and the world around it

This is a C4-style context view. One person, one system, and the outside systems it talks to.

```mermaid
flowchart TB
    owner(["Owner<br/>(one person, this PC)"])
    app["GE Deal Tracker<br/>collects prices with history,<br/>judges them, shows ideas"]
    shops["Shop sites of Georgia<br/>265 sources"]
    boards["Second-hand boards<br/>7 sources, 6 stopped"]
    official["Official sources<br/>National Bank, Geostat, NHTSA"]
    tg["Telegram<br/>(optional, not set up)"]
    chrome["Owner's Chrome<br/>with the extension"]

    owner -- "uses in the browser<br/>127.0.0.1:5080" --> app
    owner -- "opens a page, clicks Save" --> chrome
    chrome -- "sends the facts of the open page" --> app
    app -- "slow anonymous requests,<br/>robots.txt first" --> shops
    app -- "same rules" --> boards
    app -- "rates, price index, car data" --> official
    app -. "messages" .-> tg
    tg -.-> owner
```

What crosses the border:

| Direction | What | Rule |
|---|---|---|
| App to sites | Anonymous requests, nearly all GET (the mymarket API takes a POST with the search; mymarket is stopped today). No login, cookies or tokens | One request at a time per site, 3 seconds or more between them (5 for shops), a page limit per day |
| Extension to app | Facts of the page the owner has open | Only the extension may send them (its fixed id), and only to the `/api/page-imports` routes |
| App to Telegram | Text of an alert | Only from the real app on port 5080. A copy writes the message to its log |
| Owner to app | Everything else | Only from this PC |

### 2.3 Containers: what runs on the PC

```mermaid
flowchart LR
    subgraph pc ["This PC"]
        browser["Browser<br/>web app (React, Vite build)"]
        ext["Chrome extension 1.3"]
        subgraph proc ["One .NET 10 process, port 5080"]
            api["API endpoints<br/>+ LocalOnly guard<br/>+ static web files"]
            worker["Worker<br/>one job at a time"]
            lanes["Shop lanes<br/>up to 8 side by side"]
            col["Collectors<br/>SiteClient, limiter, robots.txt,<br/>readers, scrubber"]
            val["Valuation<br/>verdicts, finds, niches,<br/>budget, alerts"]
            bak["Backup and restore check"]
        end
        subgraph tools ["ge-deal-tools in the user folder (not in OneDrive)"]
            pg[("PostgreSQL 17<br/>port 5433, database ge_deals")]
            toolfiles[("backups/daily, failed-pages")]
        end
        subgraph project ["Project folder (in OneDrive)"]
            projfiles[("data/raw, logs")]
        end
        drive[("Second drive<br/>(optional copy)")]
    end
    sites["Websites"]
    tg["Telegram"]

    browser -- "HTTP JSON" --> api
    ext -- "POST /api/page-imports" --> api
    api --> val
    api --> pg
    api -- "Update now: writes a request row" --> pg
    worker --> col
    lanes --> col
    worker --> val
    lanes --> val
    col -- "requests, slowly<br/>(nearly all GET)" --> sites
    col --> pg
    col -- "second-hand answers" --> projfiles
    col -- "failed shop pages" --> toolfiles
    val --> pg
    val -. "alerts" .-> tg
    worker --> bak
    bak -- "pg_dump / pg_restore" --> pg
    bak --> toolfiles
    bak -.-> drive
```

The key point of this picture: **the browser never makes the app call a site.** A screen reads the database. Even "Update now" only writes a row into `shop_updates`, and the lanes pick it up within their limits.

Where things are on disk. This matters because the project folder is inside OneDrive, which copies it to the cloud. The tools and the backups are on purpose outside it.

| Place | What is there |
|---|---|
| Project folder, `OneDrive\Desktop\Personal\ge-deal-tracker` (in OneDrive) | The code and the built program, `.secrets\appsettings.Local.json` (the database connection), `data\raw` (scrubbed second-hand answers), `logs` |
| `%USERPROFILE%\ge-deal-tools` (not in OneDrive) | PostgreSQL 17 and its data (`postgres`, `pgdata`), the .NET SDK (`dotnet`), `backups\daily`, `backups\program-0.x` (copies made at upgrades), `failed-pages` (made at the first failed shop page) |
| A second drive (optional, not set up) | A copy of the backups |

### 2.4 Scheduler and lanes

Two background services run in the same process.

| | The worker | The shop lanes |
|---|---|---|
| What | Second-hand reading, exchange rates, all other jobs (table below) | Shop sites |
| How many at once | One job | Up to 8 lanes (setting `Lanes`, default 8), one site per lane |
| Order | Backup of the day first, then data health (from 06:00), rates, "Check now", catalog, owner's requests, watched items, sweeps, then the other jobs | "Update now" pages first, then the round of each site |
| After reading | Second-hand valuation of the categories that changed | The prices of the read products are judged at once, one judging at a time |

The other jobs of the worker. Most run once a Tbilisi day; some only when there is a reason:

| Job | When | What it does |
|---|---|---|
| `Backup` | Once a day, first. If it fails, again every hour | `pg_dump` of the day. The lanes pause while it runs; each site's next page is kept, so nothing is lost |
| `SourceDays` | Once a day, from 06:00 | Data health for every site |
| Rates | Every 6 hours and on a new day. If it fails, again after 15 minutes | Exchange rates from the National Bank |
| `Valuation` | Once a day | Second-hand normal prices and verdicts |
| `Facts` | Once a day at most, and only when the data files of kinds or facts changed (for example after an upgrade) | Sorts all goods again |
| `ShopVerdicts` | Once a day at most, and only when the `finds` table was written by another version of the app | Judges all shop prices again |
| `ShopDay` | Once a day | Judges again only the prices that change by time (an offer ended, a price got old) |
| `Niches` | At most every 4 hours (every 15 minutes while none was found), and only on a new day or when new goods were seen since the last run | Groups of goods for "Buy to resell" |
| `Brief` | Once a day, from 08:00 | The money brief |
| `Evidence` | Once a day | Geostat and NHTSA facts |
| Restore check | Sundays from 05:00, beside the other work | See [5.5](#55-backups-and-restore) |

Every site has a **daily page limit** (2 to 200 pages, median 40 on 2026-12-07) and a **pause** (shops: 5 to 10 seconds). Until 20:00 the round leaves 1/20 of each site's pages free for "Update now". The step-by-step flow is in [4. Technical flow](4-technical-flow.md).

---

## 3. Data model

### 3.1 Four ideas behind the tables

1. **Shops and second-hand are kept apart.** Shops have their own tables (`shop_*`). Nothing of a shop can change a second-hand number, without a filter that someone could forget. ([TECHNICAL_SHOPS.md, decision 1](../TECHNICAL_SHOPS.md#1-decisions))
2. **History belongs to the item, not to the product.** An item is one thing at one shop, read in one place. When the matching gets better, items move between products and no history breaks.
3. **A price row is a period.** One row in `shop_prices` covers all days with the same price. A new look with the same price only moves its end. This keeps the table small.
4. **History is never deleted.** Price periods, snapshots, versions and advice are only added. Their foreign keys refuse a delete. The database is kept small by reading less, not by deleting.

### 3.2 Main tables

The diagram shows the main tables and how they link. Columns are only examples. The full list is in the code (`src/GeDeals.Core/Entities`).

```mermaid
erDiagram
    SOURCES ||--o{ SHOP_LISTS : "has lists"
    SOURCES ||--o{ COLLECTION_RUNS : "is read in"
    SOURCES ||--o{ SOURCE_DAYS : "health per day"
    SOURCES ||--o{ SITE_KINDS : "owner's kind choices"
    SHOPS ||--o{ SHOP_ITEMS : sells
    SHOP_PRODUCTS ||--o{ SHOP_ITEMS : "joins items of shops"
    SHOP_ITEMS ||--o{ SHOP_PRICES : "price history"
    SHOP_ITEMS ||--o{ SHOP_STOCK : "stock per day"
    SHOP_PRODUCTS ||--o{ SHOP_NOT_SAME : "not the same as"
    SHOP_PRODUCTS ||--o| FINDS : "one line in lists"
    LISTINGS ||--o| FINDS : "one line in lists"
    LISTINGS ||--o{ LISTING_SNAPSHOTS : "price history"
    LISTINGS ||--o{ LISTING_VERSIONS : "text history"
    SHOP_PRODUCTS ||--o{ FLIPS : "plan or purchase of"
    LISTINGS ||--o{ FLIPS : "plan or purchase of"
    FLIPS ||--o{ ALERTS : "hold or sell messages"
    SHOP_TARGETS ||--o{ ALERTS : "My list messages"
    SHOP_ITEMS ||--o{ ALERTS : "about"
    SHOP_UPDATES ||--o{ COLLECTION_RUNS : "reads in"

    SOURCES {
        text code PK
        bool enabled
        decimal min_seconds_between_requests
        int daily_page_limit
        timestamptz blocked_at
    }
    SHOPS {
        text code PK
        text name
        text own_source_code
    }
    SHOP_PRODUCTS {
        bigint id PK
        text barcode
        text kind_code "code in shop-kinds.json"
        text fact_key
        text device_key "0.10, only proposes pairs"
    }
    SHOP_ITEMS {
        bigint id PK
        bigint product_id FK
        text shop_code FK
        text read_on "site, saved or typed"
        decimal price
        text stock
        text verdict
        date seen_on
    }
    SHOP_PRICES {
        bigint id PK
        bigint item_id FK
        decimal price
        timestamptz first_seen_at
        timestamptz last_seen_at
        int look_days
    }
    SHOP_STOCK {
        bigint item_id PK
        date day PK
        text stock
    }
    SHOP_LISTS {
        text source_code PK
        text key PK
        int next_page
        date round_done_on
        text moved_to "0.10"
    }
    SHOP_NOT_SAME {
        bigint product_a PK
        bigint product_b PK
        date skip_until
    }
    SITE_KINDS {
        text source_code PK
        text site_kind PK
        text kind_code
    }
    FINDS {
        bigint id PK
        bigint product_id FK
        bigint listing_id FK
        text kind_code
        decimal price
    }
    LISTINGS {
        bigint id PK
        text source_code
        text external_id
        decimal price
    }
    LISTING_SNAPSHOTS {
        bigint id PK
        bigint listing_id FK
        decimal price
    }
    LISTING_VERSIONS {
        bigint id PK
        bigint listing_id FK
        text title
    }
    FLIPS {
        int id PK
        bool planned "true = plan, false = purchase"
        decimal buy_price_gel
        int pieces
        date sell_by
    }
    SHOP_TARGETS {
        int id PK
        bigint product_id
        text kind_code
        decimal amount
    }
    ALERTS {
        bigint id PK
        text kind
        text status "Sent, NotSent, Failed"
        text text
    }
    BRIEFS {
        date day PK
        text period PK
        jsonb content
    }
    SHOP_UPDATES {
        int id PK
        text scope "Product, Search, Site"
        text state
        jsonb plan
    }
    COLLECTION_RUNS {
        int id PK
        text source_code
        text kind
        int pages_fetched
        int update_id FK
    }
    SOURCE_DAYS {
        text source_code PK
        date day PK
        int goods
        int seen2d
    }
```

What each one holds, in words:

| Table | One row is | Size on 2026-12-07 |
|---|---|---|
| `sources` | A site: on or off, pause, daily pages, stopped or not, its `robots.txt` text for a day | 275 |
| `shops` | A seller. A chain is one row, whatever site shows it | |
| `shop_products` | One thing with one identity (barcode, maker code, or facts such as model and memory) | 244,364 offered now (with an item not marked gone) |
| `shop_items` | A product at one shop, read in one place. Holds the current price, stock and verdict | 248,597 |
| `shop_prices` | A period with the same price (the history) | |
| `shop_stock` | Stock of an item on one day | |
| `shop_lists` | Where the reading of one list of a site stands: next page, round done, moved to | |
| `finds` | One line for each product or listing worth showing, with all that lists filter on. Rewritten from the other tables | |
| `listings`, `listing_snapshots`, `listing_versions` | A second-hand ad, its prices over time, its texts over time | 890 listings, 651 active |
| `flips` | A plan (`planned = true`) or a purchase, with pieces, costs and part sales | 0 |
| `shop_targets` | A line of My list: "tell me when cola, 2 l, costs 3 ₾ or less" | |
| `alerts` | Every message, sent or not | 67 shown in the app (65 site health, 2 money briefs stored with the kind "shop price"), none sent. The app hides old deal messages from before 0.5, so the table may hold more |
| `briefs` | The money brief of a day (morning or Monday) | |
| `niches` | A group of goods for "Buy to resell" with its signs | |
| `shop_updates` | One "Update now" request with its plan per site. Kept 30 days | None open (the app lists only open requests) |
| `collection_runs` | One reading of one site: pages, counts, why it stopped | |
| `source_days` | Data health of one site on one day (0.10) | |
| `backup_checks` | One checked restore or one second copy (0.10) | 0 |
| `settings` | One row with all settings as JSON | 1 |

Blank sizes were not read for this guide (only GET requests to the app were made; the database was not queried).

### 3.3 Kinds

A **kind** is a list such as "Milk" or "Mobile phones". For shops, kinds are **not a table**. They live in a data file in the code, `src/GeDeals.Core/Shops/shop-kinds.json` (about 350 kinds and groups, up to three levels), with their words in English and Georgian. A product stores only the code (`kind_code`).

- Why a file: the second-hand tree (`category_nodes`) is read in about 15 places, and mixing shop kinds into it would have changed them all. A file also travels with the code, so a test can check it.
- The owner can still decide: `site_kinds` stores "this category of this site belongs to kind X", and a product can carry `kind_chosen`, so no reading changes it again.
- When the file changes, the job `Facts` sorts all goods again. On the upgrade to 0.10 it took 2 minutes 16 seconds and gave 1,704 products another kind (log, 2026-12-07).

Second-hand ads use the tree in `category_nodes` (from `Catalog/category-tree.json`).

### 3.4 Joins: when items of several shops become one product

A product page with several shops exists because their items point to the same `shop_products` row. How an item gets there:

| Way | Who decides | Example |
|---|---|---|
| Same real barcode | The app, at reading | One 13-digit barcode in two shops |
| Same maker code | The app, at reading | `nike:io1058010` |
| Same facts (`fact_key`), prices at most 2 times apart | The app, at reading and sorting | Phones by brand, model, memory, colour |
| "Perhaps the same" (by `fact_key`) | The owner, one click | |
| "Same product?" (by `device_key`, barcode or words), 0.10 | The owner, one click. **Nothing is joined by a guess** | "Apple iPhone Duo, 256 GB" at Gadget and Zoommer, both 7,249 ₾ |

On 2026-12-07 the "Same product?" list offered **2,430 pairs**. How many of them are really the same product was not counted. "Not the same" is stored in `shop_not_same` and the pair never comes back; "Skip" brings it back after 7 days. A join moves items, so their price history stays as it was. A join cannot be undone in 0.10. On the same day, 2,611 products were offered now in two or more shops.

### 3.5 Plans and purchases

Plans and purchases are the same table, `flips`. A plan has `planned = true` and counts in no sum of money. When it is bought, the flag goes off. A purchase keeps why it was bought (`evidence`, as it was that day), the number of pieces and the part sales. On 2026-12-07 there was no plan and no purchase. See [2. Business](2-business.md) for what they mean.

### 3.6 jsonb where the shape changes often

Settings, the facts of a product, the plan of an update, the brief and niche signs are jsonb columns with typed C# classes. A new setting or fact needs no migration. Money is `numeric(14,2)`, all times are UTC, all days are Tbilisi days.

---

## 4. Key design decisions and why

| Decision | Why | What it costs |
|---|---|---|
| **Own database first.** Every screen answers from PostgreSQL, with the age of its data ("seen 3 minutes ago") | Fast and calm screens. A site that is slow or down does not break a page. History grows only if we store it. The owner said: "source of our app will be our own db but with flexibility for real update" | A price can be days old. The screen says how old |
| **Update now, within limits** (0.10) | The owner wants a fresh price where it matters, but a button must not make the app rude to a site. So it uses only the pages left of the site's day and its pause, and shows an estimate first | Most goods can be updated only after the next round of their list has saved the page they are on (about 5 to 6 days, more than 10 for 18 slow sites, a projection). Only 5 readers have product pages and can update at once |
| **Local only, on this PC** | One user, personal data of the owner (purchases, money). No login, no server, no cloud to secure | Usable only at this PC. No phone access. See [section 6](#6-a-later-move-off-this-pc-future) |
| **No seller personal data** | Ads of private people carry names, phones, faces, plates. We do not need them, so we never keep them | No photos, no descriptions. Duplicate ads cannot be found by photo |
| **robots.txt and low rates** | The sites did not ask to be read. A refusal (401, 403, 429, captcha, challenge) stops the site until the owner presses "Continue reading". A site whose rules nobody has read stays off | Six of seven second-hand boards are stopped. 23 shop sites wait for the owner to read their rules. A full round of a site takes days |
| **One process, one simple queue** | Schedules are a few timestamps in the database. One door (`SiteClient`) for all reading means no reader can forget a rule | All work shares one machine. A slow job delays the next one |
| **Shops in their own tables** | Nothing of a shop can leak into second-hand numbers | Two models to learn |
| **Migrations only add** | The history cannot be read again. Each version adds tables and columns and fills them, but removes nothing that was read or entered. A dump is made before every upgrade. Tests check that old tables have the same content after the upgrade and after the way back (for five of the six migrations of 0.10; `Version010Now` has no test of its own) | Old columns stay. The upgrade to 0.10 added six migrations |
| **English screens** | The owner's choice (the English version of 2026-12-03): plain English in the app, the messages and the extension. Places in Latin letters | Titles of goods stay as the site wrote them, mostly Georgian. Search understands English, Georgian and Georgian in Latin letters ("rdze" finds "რძე") |
| **Kinds and sites in data files** | They change often and belong with the code that reads them. One file holds 252 of the 265 shop sites; the other 13 are older shops with readers written for them | A new kind, or a new site in the file, needs a new build. A single shop can also be added by its address while the app runs ("Add a shop" in Settings, Sites) |
| **No forecast, no promise** | We see asked prices and stock, not sales. A usual price needs 14 days of our own history; until then most things say "Too early to say" with the day it can say more, and only other shops can show a good price | Few verdicts before 2026-12-18 |

Older decisions with more detail: [TECHNICAL.md, section 1](../TECHNICAL.md#decisions) and [TECHNICAL_SHOPS.md, section 1](../TECHNICAL_SHOPS.md#1-decisions). The decisions of 0.10: [PLAN_0.10.md, section 3](../PLAN_0.10.md#3-which-features-and-which-were-left-out).

---

## 5. Non-functional qualities

### 5.1 Size and speed

Seen in the running app on 2026-12-07:

| What | Number |
|---|---|
| Shop items / products offered now / products offered in 2 or more shops | about 249,000 / 244,000 / 2,600 |
| Shop sites that gave goods | 217 |
| Items seen in the last 2 days | 98% |
| Second-hand listings | 890 (651 active) |
| Database | 0.83 GB |
| Daily dump (packed) | 34 MB (`ge_deals-2026-12-07.dump`) |
| Pages read that day by 09:40 / daily limit of all usable sites | about 1,400 / about 9,500 |
| Upgrade 0.9 to 0.10, from the start of the dump to the open port (dump, six migrations, repair; the build before it not counted) | 32 seconds |
| First `Facts` job after the upgrade (sorting all goods again) | 2 min 16 s |

Response times, measured with `curl` on 2026-12-07 while the shop lanes were reading. The first round (one try each, 09:37 to 09:45) ran partly during the first `Facts` job after the upgrade (09:38 to 09:40 in the log), which sorted and judged all goods again. The second round (three to five tries each, 09:54 to 09:56) ran when the worker had no job.

| Request | First round | Second round |
|---|---|---|
| `/api/finds?q=milk` | 0.04 s | 0.03 to 0.04 s |
| `/api/finds?q=iphone 15` (103 lines, 14 sellers) | 0.06 to 0.09 s | 0.04 to 0.06 s |
| `/api/shops/search?q=macbook` | 0.18 s | 0.04 to 0.08 s |
| `/api/finds/coverage?q=iphone` | 0.62 s | 0.34 to 0.81 s |
| `/api/shops/home` (the Home page) | **1.9 to 2.1 s** | **1.4 to 2.4 s** |

The times change from minute to minute. A separate check at 09:47 saw Home at about 0.7 s and coverage at about 0.2 s. So these are samples, not typical values; what makes Home slower at some moments was not looked into.

The goal written in [PLAN_MARKET.md, section 6.2](../PLAN_MARKET.md) is "under 300 ms, nothing over 500 ms". With 500,000 made-up goods the hand-started speed test missed it for wide questions (500 to 1,000 ms), and it was not run again for 0.9 or 0.10. Home was over 500 ms in every try. **So speed at today's size is good for search, and not good enough for Home.**

Growth: the plan estimated about 2.5 GB of database after a year with all sites ([PLAN_MARKET.md, section 4.4](../PLAN_MARKET.md)). This is an estimate: nobody knows yet how often prices change.

### 5.2 Memory

**Not measured for this guide.** What the code does to keep it low:

- Lists read the table `finds` with SQL, page by page, instead of loading products into memory (since 0.8).
- The words for search and suggestions are kept in memory. With 500,000 goods, building them took about 5 seconds at the first question after a start (measured in the speed test).
- The "Same product?" list is kept for 5 minutes, because making it reads every current price.
- The upgrade of 0.10 warned that the first day could "use much memory". The first `Facts` job ended in 2 minutes 16 seconds without an error in the log.

### 5.3 Safety

| Risk | What protects against it |
|---|---|
| Another device on the network | The server listens on `127.0.0.1` only. Not a setting: it is in the code |
| A website in the same browser calls the app | Only the host names `127.0.0.1` and `localhost` are answered (stops DNS rebinding). A change (POST, PUT, DELETE) needs the app's own origin. No CORS, so other pages cannot read answers. The app cannot be put in a frame |
| A fake extension | The `/api/page-imports` routes accept only the extension id fixed by the key in `extension/manifest.json` |
| A test copy changes the real data | A copy runs on another port with its own database. The app refuses to start with `ge_deals` on any port but 5080, before any connection. A copy reads no site unless told to, and never sends a Telegram message (it writes it to its log) |
| The password leaks | It lives in `.secrets/appsettings.Local.json` and in the copies of that file inside `backups\program-0.7`, `-0.8` and `-0.9` (made by hand at each upgrade); never in logs. **The project folder is in OneDrive, so the first file may be copied to the cloud.** The copies are in `ge-deal-tools`, outside OneDrive |
| A bad upgrade | A dump before the migrations. If the dump fails, nothing changes and the app does not start |

There is no login. Any program running on this PC as this user can reach the app and the database anyway.

### 5.4 Privacy

- **Allow-list scrubbing.** For second-hand ads, only named fields are kept. A new field that a site adds is dropped by default. Phone-like numbers in free text are removed.
- **Never stored**: seller names, phones, messages, photos, descriptions, street addresses, coordinates.
- Shop titles lose Georgian mobile numbers. A page saved with the extension is cleaned more strictly, because it can be any page.
- Raw answers of second-hand sites are kept in `data/raw` only after scrubbing. Shop answers are not kept, except a page that failed to read: 7 days, at most 3 per site, without phones and e-mail addresses, so a reader can be fixed without asking the site again. Never for boards of private sellers.
- Official records with owners' names (the Public Registry) are only linked, never read. Of a car's VIN only the first 11 characters are ever sent.

### 5.5 Backups and restore

```mermaid
flowchart LR
    db[("ge_deals")] -- "every day, first job" --> daily["backups/daily/<br/>ge_deals-YYYY-MM-DD.dump<br/>+ row counts (0.10)"]
    db -- "before every upgrade" --> before["before-update-...dump"]
    daily -- "Sundays from 05:00, or a button" --> check["restore into a scratch database,<br/>count rows, drop it"]
    check --> result[("backup_checks")]
    daily -. "optional, chosen drive" .-> second["X:/ge-deal-tracker-backups"]
```

| What | Rule | State on 2026-12-07 |
|---|---|---|
| Daily dump | Kept: the last 14, and the first of every month | Newest daily dump at 00:00 |
| Before an upgrade | One dump each time | 2026-12-07 09:37, 38 MB |
| Row counts | Of `shop_prices`, `shop_items`, `shop_stock`, `listings`, `flips`, written before and after the dump. A restore must land between the two | First dump with counts: the next daily one |
| Checked restore | Into a scratch database, needs free disk of about twice the database | **Never run on real data yet** |
| Second copy | On another drive, chosen in Settings, Data | **Not set up.** Today all copies are on drive C:, next to the database |
| Program copies | `backups\program-0.7`, `-0.8`, `-0.9`, made by hand at each upgrade, to go back: the program, the secrets file, a dump of the database (`ge_deals.dump`) and the row counts before (`counts-before.txt`) | Present. Dumps: 0.7 1.3 MB, 0.8 34 MB, 0.9 38 MB |

How to restore by hand: [README, Restore a copy](../../README.md#restore-a-copy). Never restore over `ge_deals`; always into a new database. The way back to 0.9: [HANDOFF](../HANDOFF.md#way-back-to-09).

### 5.6 When things go wrong

| Event | What happens |
|---|---|
| The PC is off or the app stopped | Nothing is lost. Each list remembers its next page. Reading goes on at the next start. Prices older than 7 days turn grey |
| A site refuses | That site stops at once and waits for the owner. Other sites go on |
| A site's pages changed (no goods can be found, or most cards cannot be read) | The site is marked "Its page changed". The page that failed is tried again; if it still fails on a later day, it is skipped and the list goes on. The site's other lists are still read. Its prices stay current until 7 days after they were last seen, then turn grey. The failed page is kept 7 days (at most 3 per site), so the reader can be fixed |
| A site shows fewer goods | Fewer than half of the last round's goods: the site is marked "Fewer goods than before" |
| A job fails | A daily job tries again after an hour, at most three times that day. The backup tries again every hour; the rates after 15 minutes |
| A test copy is needed | Run it on port 5081 with its own database ([README](../../README.md#run-a-copy-beside-the-app)) |

---

## 6. A later move off this PC (future)

**Nothing of this is planned in detail or built.** The owner said: "for now it is in this pc but dont worry we will move on next stage later not right now". 0.10 only made two steps that make a move easier: the port and database settings, and the second copy of the backups.

What is tied to this PC today, and what a move would have to change:

| Today | Would change |
|---|---|
| Listens on `127.0.0.1`, no login | A real login, HTTPS, and a new review of the origin checks |
| Secrets in a local file (in OneDrive) | A secret store of the host |
| PostgreSQL in a portable folder on drive C: | A managed or separate database server; restore tested there first |
| Worker, lanes and web in one process | Perhaps reading in a process of its own, so a slow job does not slow the screens. The rule "one request at a time per site" must then hold across processes |
| Backups on the same disk (second copy optional) | Copies in another place by default |
| Extension allowed only for `127.0.0.1:5080` | A new host permission and a new way to prove the extension |
| Requests come from the owner's home internet | A server address may be treated differently by the sites. `robots.txt`, the pauses and the page limits stay the same |
| Times and days in Tbilisi time | No change needed: already stored in UTC and turned into Tbilisi days in one place |

---

## 7. Read more

| For | Read |
|---|---|
| What the owner sees and does | [1. Product](1-product.md) |
| Money, buying and selling | [2. Business](2-business.md) |
| One page of a site, step by step to a price on screen | [4. Technical flow](4-technical-flow.md) |
| Run, settings, restore, a copy beside the app | [README](../../README.md) |
| State, upgrade, way back, what is not proven | [HANDOFF](../HANDOFF.md) |
| Second-hand design, API, tables of 0.5 | [TECHNICAL.md](../TECHNICAL.md) |
| Shops design, and what each version built (sections 21 to 28) | [TECHNICAL_SHOPS.md](../TECHNICAL_SHOPS.md) |
| Why 0.10 was built, and what was left out | [PLAN_0.10.md](../PLAN_0.10.md) |
| All shops: load, size, speed | [PLAN_MARKET.md](../PLAN_MARKET.md) |
