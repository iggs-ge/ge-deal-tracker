# GE Deal Tracker: System design

For version 0.10. Written on 2026-12-07. All numbers from the running app are from that day, between 09:37 and 09:56 Tbilisi time. Version 0.11 (the USA market) was added on 2026-12-08 and ran from that day until the PC restarted on 2026-12-09, with the USA off and no key, so it has no US numbers of its own. Its parts are marked "0.11". Version 0.12 (easier screens and dashboards) was added on 2026-12-09 and ran on this PC from 2026-12-10. Its parts are marked "0.12": two jobs, two tables, eight read-only endpoints and the design system in the web app. Version 0.13 was added on 2026-12-11 and **runs since the upgrade of that day at 17:14**. Its parts are marked "0.13": six new tables and one column, two jobs that read no site, Telegram set from the screen, receipts as files, and a server mode that is off by default. Version 0.14 was added on 2026-12-11 and 12: it is built in the working folder and **not running yet**. Its parts are marked "0.14": US Shopify shops read by one US lane through one door (`UsDoor`), four new tables and one column, kept apart from every Georgian table.

This guide explains how the parts of the app fit together, what is stored, and why it was built this way. The other guides:

- [1. Product](1-product.md): what the owner sees and can do.
- [2. Business](2-business.md): the money side, buy now and sell later.
- 3. System design: this page.
- [4. Technical flow](4-technical-flow.md): step by step, how one page of a site becomes a price on the screen.

> **Version note.** The upgrade to 0.10 ran on 2026-12-07 at 09:37 (the log line "Repair of 0.10" and the file `backups\daily\before-update-2026-12-07-093726.dump`), the upgrade to 0.11 on 2026-12-08 at 13:56 (`before-update-2026-12-08-135624.dump`). The upgrade to 0.12 ran on 2026-12-10 at 11:08 (`before-update-2026-12-10-110830.dump`), the upgrade to 0.13 on 2026-12-11 at 17:14 (`before-update-2026-12-11-171449.dump`). The working folder holds 0.14. The current state is in [HANDOFF](../HANDOFF.md#current-state).

Contents: [1. In one minute](#1-in-one-minute) · [2. The big picture](#2-the-big-picture) · [3. Data model](#3-data-model) · [4. Key design decisions](#4-key-design-decisions-and-why) · [5. Non-functional](#5-non-functional-qualities) · [6. A later move off this PC](#6-a-later-move-off-this-pc-future) · [7. Read more](#7-read-more)

---

## 1. In one minute

- **One program on one PC.** A .NET 10 web server with a background worker. It listens only on `http://127.0.0.1:5080`. There is no login, because no other device can reach it.
- **One database.** PostgreSQL 17 on port 5433 of the same PC. Every screen answers from it, never from a website.
- **Readers call websites slowly**, in the background: shops and second-hand boards of Georgia. They obey `robots.txt`, a pause between requests and a page limit per day.
- **Valuation** turns the stored prices into verdicts ("Good price", "Too early to say", "Check it first"), ideas and alerts.
- **The web app** (React) and **a Chrome extension** are the two ways in for the owner.
- **History is the asset.** It cannot be read again later, so it is never deleted, and a copy of the database is made every day.
- **0.11: the USA beside Georgia.** Two US sources, eBay and Best Buy, are asked only through their official APIs, with the owner's own keys, and only for the lines of "What to look for in the USA". Their offers are short copies that are deleted, never history. A pure calculation turns each US price into a landed price in lari.
- **0.12: dashboards from the own database.** Two small jobs that read no site write derived tables, `price_changes` (every 30 minutes) and `kind_index_weeks` (once a week). The dashboards read those, `source_days`, the plans and purchases, and the US offers held. No dashboard calls a site or an API.
- **0.13: signals, messages and money from the own database.** Disappearances of shop goods are kept as events with their return, and ideas are written down and judged after 7, 30 and 90 days (two jobs and four tables, no site read). Telegram is set from the screen, with the owner's own bot. The owner's books and receipts (files outside OneDrive). A server mode exists but is off unless set, and refuses to start where the project folder is.
- **0.14: US Shopify shops, read slowly and kept apart.** By the owner's decision of 11 Dec 2026, one more lane reads the public `/products.json` of US shops on Shopify, one request at a time over all of them, through one door (`UsDoor`) with an honest name and the US limits (15 s apart, 20 pages a shop a day, 250 an hour, 6,000 a day). Their prices go into `us_items` and `us_prices` in dollars, never into a Georgian table. The list of shops (`us_shops`) is filled from files the owner gives; each host is checked once before it may be read. A refusal stops a shop for good.

---

## 2. The big picture

### 2.1 The parts

| Part | What it is | Where in the code |
|---|---|---|
| **Sites** | 275 sources on 2026-12-07: 265 shop sites, 7 second-hand boards, and 3 others (the National Bank for rates, Geostat, and the US car database NHTSA). Of the 265 shop sites, 252 are rows in a data file and share one reader per shop system; 13 older shops have readers written for them | `src/GeDeals.Core/Shops/shop-sites.json` (252 rows); the 13 older shops: `src/GeDeals.Collectors/Shops` |
| **Readers (collectors)** | Code that asks one site for one page and turns the answer into facts: title, price, stock, size, barcode. One door to all sites, `SiteClient`, with `robots.txt`, the pause and the stop rules inside it | `src/GeDeals.Collectors` (`Http/`, `Shops/`, `Sites/`) |
| **Scheduler: the worker** | One background loop. It runs one job at a time: second-hand reading, exchange rates, regular jobs (backup, data health, sorting, verdicts, niches, brief) | `src/GeDeals.Api/Worker/CollectionWorker.cs`, `JobRunner.cs` |
| **Scheduler: the shop lanes** | Up to 8 lanes read shop sites side by side. Each site is read by one lane at a time. "Update now" pages go first | `src/GeDeals.Api/Worker/ShopLanes.cs` |
| **PostgreSQL** | About 47 tables: prices, history, products, purchases, alerts, settings (0.11 adds three) | `src/GeDeals.Core/Entities`, `Data/AppDbContext.cs`, `Data/Migrations` |
| **Valuation** | Verdicts of shop prices, the normal price of second-hand listings, ideas, niches, the budget, alerts. It never calls a site | `src/GeDeals.Valuation` |
| **API** | HTTP endpoints under `/api`, the guard that keeps the app local, and the files of the web app | `src/GeDeals.Api/Endpoints`, `LocalOnly.cs`, `Program.cs` |
| **Web app** | React 19, built with Vite into `web/dist` and served by the API. All text in English | `web/src` |
| **Extension** | "GE Deal Tracker" 1.3 for Chrome. Saves the page the owner has open. It asks the site for nothing | `extension/` |
| **Alerts** | Messages in the app, and on Telegram if a bot is set up (not set up on 2026-12-11). 0.13: the owner sets his bot in Settings and chooses what is sent | `src/GeDeals.Valuation/AlertDispatcher.cs`, `TelegramSender.cs` |
| **Backups** | A daily `pg_dump`, a dump before every upgrade, a weekly checked restore, an optional second copy on another drive | `src/GeDeals.Api/Worker/Backup.cs`, `BackupChecker.cs` |
| **Markets** (0.11) | Georgia and the USA, each on or off in the settings. The US sources are rows of `sources` with `market = 'US'`; while a market is off its sources are never read | `src/GeDeals.Core/Abroad/markets.json`, `abroad-sources.json`, `AbroadCatalog.cs` |
| **US readers** (0.11) | eBay Browse API (a token from eBay's OAuth, then searches) and Best Buy Products API. They go through the same `SiteClient` as Georgian sites, with the run kind `Api` | `src/GeDeals.Collectors/Abroad` |
| **Keys** (0.11) | The owner's keys, in the part `Keys` of the secrets file, never in the database or a log | `src/GeDeals.Core/Config/KeyStore.cs` |
| **Disappearances** (0.13) | A case for each shop item that a whole round no longer has, with its return; counted live, only when clean | `src/GeDeals.Core/Shops/Disappearances.cs`, `src/GeDeals.Valuation/Shops/GoneService.cs`, `GoneCount.cs` |
| **Idea marks** (0.13) | The job `Marks` writes down the ideas of the day and judges them after 7, 30 and 90 days | `src/GeDeals.Valuation/Shops/IdeaMarkService.cs`, `IdeaJudge.cs` |
| **Phone messages** (0.13) | The Settings card, the link of the chat, the choice of what to send, a phone text of its own, the daily line of sites | `src/GeDeals.Valuation/TelegramService.cs`, `TelegramLinker.cs`, `TelegramSender.cs`, `PhoneText.cs`, `Shops/SavedSearchDrops.cs` |
| **Books and receipts** (0.13) | Months and years of his own numbers, limit notes from official rules with their day, receipts as files | `src/GeDeals.Valuation/Books`, `src/GeDeals.Core/Books/seller-rules.json`, `src/GeDeals.Api/Books/ReceiptStore.cs` |
| **Sell helper and timing** (0.13) | An asking range and ad text; when offers start and prices move, from our own prices | `src/GeDeals.Valuation/Shops/SellHelper.cs`, `SellService.cs`, `Timing.cs`, `TimingService.cs` |
| **Server mode** (0.13) | Off unless `App:Mode=Server` and every start check passes: listen behind a proxy, one owner's login, files under one data folder | `src/GeDeals.Core/Config/ServerMode.cs`, `src/GeDeals.Api/ServerHost.cs`, `OwnerLogin.cs`, `deploy/` |
| **US shops** (0.14) | The system `shopify-us`, the never-read list and the 12 types of shop (embedded `us-shops.json`); the one door of every US request; the US branch of the shop reader; the check of candidate hosts and the monthly refresh; the page parser and the ingestor into dollars; US shop items as offers for pairs, landed cost and the screens | `src/GeDeals.Core/Shops/UsShops.cs`, `us-shops.json`, `UsLane.cs`, `UsBudget.cs`, `UsList.cs`, `UsImport.cs`, `UsProducts.cs`, `UsShopIngestor.cs`; `src/GeDeals.Collectors/Http/UsDoor.cs`, `SystemDns.cs`; `src/GeDeals.Collectors/Shops/ShopReader.Us.cs`, `UsLister.cs`; `src/GeDeals.Valuation/Abroad/UsShopOffers.cs`; `src/GeDeals.Api/Endpoints/UsShopEndpoints.cs`, `UsShowEndpoints.cs` |
| **Landed cost and US ideas** (0.11) | The landed price of a US price (pure, no database), pairs of US offers with Georgian products, ideas from the USA | `src/GeDeals.Valuation/Abroad`; rules and tariffs in `src/GeDeals.Core/Abroad/import-rules.json`, `forwarders.json`, `parcel-weights.json`, `us-versions.json` |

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
    usapi["US official APIs (0.11)<br/>eBay Browse, Best Buy Products<br/>off until the owner's key"]
    usshops["US Shopify shops (0.14)<br/>/robots.txt, /meta.json, /products.json<br/>off until the owner switches them on"]
    rules[("Rules and tariffs in the code (0.11)<br/>Georgian customs, forwarders,<br/>parcel weights")]
    tg["Telegram Bot API<br/>(optional, the owner's own bot;<br/>0.13: set in Settings, not set up)"]
    chrome["Owner's Chrome<br/>with the extension"]

    owner -- "uses in the browser<br/>127.0.0.1:5080" --> app
    owner -- "opens a page, clicks Save" --> chrome
    chrome -- "sends the facts of the open page" --> app
    app -- "slow anonymous requests,<br/>robots.txt first" --> shops
    app -- "same rules" --> boards
    app -- "rates, price index, car data" --> official
    app -- "searches of the owner's list,<br/>with the owner's key, 3 s apart" --> usapi
    app -- "GeDealTracker/0.14, one at a time,<br/>15 s apart, robots.txt first" --> usshops
    rules -. "read at start" .-> app
    app -. "messages" .-> tg
    tg -.-> owner
```

What crosses the border:

| Direction | What | Rule |
|---|---|---|
| App to sites | Anonymous requests, nearly all GET (the mymarket API takes a POST with the search; mymarket is stopped today). No login, cookies or tokens | One request at a time per site, 3 seconds or more between them (5 for shops), a page limit per day |
| Extension to app | Facts of the page the owner has open | Only the extension may send them (its fixed id), and only to the `/api/page-imports` routes |
| App to Telegram | Text of an alert | Only from the real app on port 5080. A copy writes the message to its log. **0.13**: also `getMe` once when a token is saved, `getUpdates` for at most 5 minutes while the chat is linked, `deleteWebhook` only from its button. Only kinds the owner chose, only alerts made after that, at most 10, 20 or 50 a day; the phone text never holds seller data, his buying prices, break-even, money totals, profit, receipts or keys |
| App to eBay and Best Buy (0.11) | Searches of "What to look for in the USA" (a barcode, a maker code, a model, words), the owner's key, and for eBay the ZIP 19726 of USA2Georgia's warehouse for the shipping price | Only while the USA and the source are on, its rules answered (and eBay's approval said), within the calls of the day (eBay 400, Best Buy 300 at first) and 3 seconds apart. A refused key stops the source. A copy of the app never reads a key, so it never calls them |
| App to US Shopify shops (0.14) | GET of `/robots.txt`, `/meta.json` (only to check a host) and `/products.json?limit=250&page=N`, with `User-Agent: GeDealTracker/0.14 (personal price reader; obeys robots.txt)` and `Accept-Language: en`; no cookie, no referer, no browser headers. With "Keep only Shopify addresses" also DNS look-ups of the hosts (20 a second) | Only while the USA and "Read US shops" are on, only hosts of `us_shops`, never Amazon, Walmart, Target, eBay or Best Buy. One request at a time over all US shops, 15 s or more apart (or the shop's crawl-delay), at most 20 pages a shop a day, 250 an hour, 6,000 a day. robots.txt for the token `GeDealTracker` (else `*`) must allow the path. 401, 403, 429, 430, a check page, a password page or a login stop the shop for good |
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
            abroad["Abroad lane (0.11)<br/>clean, ideas list, next search"]
            uslane["US lane (0.14)<br/>read a shop, else refresh or check a host"]
            usdoor["UsDoor (0.14)<br/>the one door to US shops"]
        end
        subgraph tools ["ge-deal-tools in the user folder (not in OneDrive)"]
            pg[("PostgreSQL 17<br/>port 5433, database ge_deals")]
            toolfiles[("backups/daily, failed-pages")]
        end
        subgraph project ["Project folder (in OneDrive)"]
            projfiles[("data/raw, logs")]
            secrets[(".secrets/appsettings.Local.json<br/>connection, Telegram, Keys (0.11)")]
        end
        drive[("Second drive<br/>(optional copy)")]
    end
    sites["Websites"]
    usapi["eBay and Best Buy APIs"]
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
    lanes --> abroad
    abroad --> col
    col -- "0.11: official APIs, owner's key" --> usapi
    lanes --> uslane
    uslane --> usdoor
    usdoor -- "0.14: US Shopify shops" --> usshops["US Shopify shops"]
    uslane -- "us_items, us_prices, us_shops" --> pg
    api -- "0.11: save, try, remove a key" --> secrets
    col -. "reads the key" .-> secrets
    worker --> bak
    bak -- "pg_dump / pg_restore" --> pg
    bak --> toolfiles
    bak -.-> drive
```

The key point of this picture: **the browser never makes the app call a site.** A screen reads the database. Even "Update now" only writes a row into `shop_updates`, and the lanes pick it up within their limits. There are two exceptions of 0.11, both started by the owner on a US source's card: **"Save and try the key"** and **"Try the key"** make one counted call to that API to see if the key works. "Read now" on a line of "What to look for in the USA" only marks the line as due. The dashboards of 0.12 add no exception: they only read the database. 0.14 adds none either: **Add hosts** only writes rows into `us_shops`, and **Read again** only takes the owner's stop off a shop (never off a shop that refused); the US lane asks the shops later, within its limits.

Where things are on disk. This matters because the project folder is inside OneDrive, which copies it to the cloud. The tools and the backups are on purpose outside it.

| Place | What is there |
|---|---|
| Project folder, `OneDrive\Desktop\Personal\ge-deal-tracker` (in OneDrive) | The code and the built program, `.secrets\appsettings.Local.json` (the database connection), `data\raw` (scrubbed second-hand answers), `logs` |
| `.secrets\appsettings.Local.json` (in OneDrive), 0.11 | Also the owner's keys of eBay and Best Buy, written by the app (part `Keys`) |
| `%USERPROFILE%\ge-deal-tools` (not in OneDrive) | PostgreSQL 17 and its data (`postgres`, `pgdata`), the .NET SDK (`dotnet`), `backups\daily`, `backups\program-0.x` (copies made at upgrades), `failed-pages` (made at the first failed shop page) |
| A second drive (optional, not set up) | A copy of the backups |

### 2.4 Scheduler and lanes

Two background services run in the same process.

| | The worker | The shop lanes |
|---|---|---|
| What | Second-hand reading, exchange rates, all other jobs (table below) | Shop sites |
| How many at once | One job | Up to 8 lanes (setting `Lanes`, default 8), one site per lane |
| Order | Backup of the day first, then data health (from 06:00), rates, "Check now", catalog, owner's requests, watched items, sweeps, then the other jobs | "Update now" pages first, then the round of each site. 0.11: one more lane for the USA, beside the 8. 0.14: one more lane for US shops |
| After reading | Second-hand valuation of the categories that changed | The prices of the read products are judged at once, one judging at a time |

The other jobs of the worker. Most run once a Tbilisi day; some only when there is a reason:

| Job | When | What it does |
|---|---|---|
| `Backup` | Once a day, first. If it fails, again every hour | `pg_dump` of the day. The lanes pause while it runs; each site's next page is kept, so nothing is lost. 0.13: then copies new receipt files into `backups\receipts` |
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
| `Changes` (0.12) | At once after a start, then 30 minutes after its last finished run. After a failure it waits an hour, so it never holds back the reading. It comes after the queued jobs and before watched items and sweeps | Reads the new rows of `shop_prices` above its own mark and adds each like-for-like price change to `price_changes`. Reads no site, so it runs also with reading off and on a copy. 0.13: when a run added rows, the new drops are matched to saved searches for the phone (only while Price drops is chosen) |
| `KindIndex` (0.12) | At its first chance on or after Monday 06:00 when a full week (Monday to Sunday) is not written yet; right after `SourceDays`. After a failure: an hour, at most 3 tries a day | Writes every missing full week into `kind_index_weeks`, oldest first, so a PC that was off on Monday loses nothing. Reads no site |
| `Marks` (0.13) | Once a day from 07:00, with or without reading, when there are shop goods, purchases or marks | Writes down the ideas of the day into `idea_marks` and judges those whose 7, 30 or 90 days have come into `idea_outcomes`, 500 at a time. Reads no site |
| `PhoneSites` (0.13) | Once a day from 09:00, only while "Sites that stopped" is chosen in Settings, Messages on your phone | One silent Telegram line with the sites whose trouble began since yesterday. Reads no site |

Every site has a **daily page limit** (2 to 200 pages, median 40 on 2026-12-07) and a **pause** (shops: 5 to 10 seconds). Until 20:00 the round leaves 1/20 of each site's pages free for "Update now". The step-by-step flow is in [4. Technical flow](4-technical-flow.md).

**0.11, while Georgia is switched off**: no Georgian site or shop is read (nor the catalog of second-hand boards, nor "Check now"), but the National Bank rates, Geostat and NHTSA still are. **The USA lane** (`ShopLanes.AbroadNextAsync`) runs beside the shop lanes and does three things each turn: deletes US offers past their time, brings the lines "Products of my Georgian ideas" up to date (every 6 hours, or at once when their number changes), and asks the next due line of a US source that may be read. Each US source reads a line every 6 hours (eBay) or 24 hours (Best Buy), within its calls of the day.

**0.14, the US shop lane** (`ShopLanes.UsNextAsync`): one more lane that reads US Shopify shops (`/products.json`), only while the USA **and** "Read US shops" are on. One request at a time over all US shops (one gate `lane:shopify-us` in `SiteLimiter`), at least 15 s apart or the shop's crawl-delay if longer (the gate waits the pause times 1 to 1.5 after a request ends), at most 20 pages a shop a day, 250 requests an hour and 6,000 a Tbilisi day, each shop once in 7 days. The pauses alone allow about 182 an hour and 4,374 a day (`DailyPages.UsReachableADay`), so the real pace stays under both limits. Every request goes through `UsDoor`, in this order: the host must be in `us_shops`; the never-read list (Amazon, Walmart, Target, eBay, Best Buy); refused shops; the owner's stop; the switches (USA and "Read US shops"); the lane's wait or pause; the hour and the day; the shop's 20 pages; robots.txt for `GeDealTracker` (else `*`), read at most once a day and kept on the `us_shops` row; then the gate, and behind it the lane, hour, day and pages again. It names itself `GeDealTracker/0.14 (personal price reader; obeys robots.txt)`. 401, 403, 429, 430, a check page, a password page or a login stop that shop for good; a 429 or 430 also makes the whole lane wait 10 minutes or the Retry-After, whichever is longer; 3 such answers from different shops within an hour pause it until the next Tbilisi day; 3 paused days in a row switch "Read US shops" off (`UsLane`). A crawl-delay over 600 s counts as "robots.txt forbids it".
When no shop is due, the same lane runs `UsLister` (`IUsListService`). In one step it first gives freed places of a type to shops that wait as "Group full", then runs one monthly refresh that is due (robots.txt and `/meta.json` of a kept shop again, a month after its last check), else checks the next candidate host of the owner's files (robots.txt, `/meta.json`, one `/products.json` page; at most 3 requests, once), only within the share of the day that reading and the refresh leave (`UsBudget` and `DailyPages.UsCheckShare`: at most 3,000; from 20:00 also what is still unused). The owner's file comes in by `POST /api/us-shops/import` (`UsImport`, with the offline filter `UsList.Read` and `UsList.Filter`; no request). With "Keep only Shopify addresses" the check step looks a host up in the DNS (`IDnsLookup`, `SystemDns`, 20 a second, at most 40 a step) before any request; a host not on Shopify's addresses (`23.227.38.0/24`, `2620:127:f00f::/48`) is "Not Shopify" without a request.

### 2.5 The web app and its dashboards (0.12)

The web app is one React page app served by the same process. 0.12 gives it a menu of daily places (Home, Shops, Second-hand on wide screens, Dashboards, Resell, My list, Settings), lazy pages for everything that is not on the daily path, and the dashboards. Each dashboard asks one small endpoint of its own:

```mermaid
flowchart LR
    subgraph web ["Web app (browser)"]
        home["Home: 4 tiles"]
        d1["Product prices"]
        d2["Biggest changes"]
        d3["Prices by kind"]
        d4["My money"]
        d5["Data health"]
        d6["USA vs Georgia"]
    end
    subgraph api ["API, GET only"]
        today["/api/dashboards/today"]
        prod["/api/shops/products/{id}"]
        ch["/api/dashboards/changes<br/>and /changes/kinds"]
        ki["/api/dashboards/kinds<br/>and /kinds/list"]
        mo["/api/dashboards/money"]
        he["/api/dashboards/health"]
        us["/api/dashboards/usa"]
    end
    subgraph db ["PostgreSQL"]
        pc[("price_changes")]
        kw[("kind_index_weeks")]
        sp[("shop_prices")]
        fl[("flips, settings")]
        sd[("source_days, sources")]
        ab[("abroad_offers,<br/>market_pairs")]
        tg[("shop_targets")]
    end
    home --> today
    d1 --> prod
    d2 --> ch
    d3 --> ki
    d4 --> mo
    d5 --> he
    d6 --> us
    today --> pc & tg & fl & sd
    prod --> sp
    ch --> pc
    ki --> kw
    mo --> fl
    he --> sd
    us --> ab
    sp -. "job Changes" .-> pc
    sp -. "job KindIndex" .-> kw
```

Wrong input to any of them gives 400 with the name of the field. The shapes of the answers are in `src/GeDeals.Core/Dtos/DashboardDtos.cs` and, for the web, in `web/src/api/types.ts`; a test (`ContractTests`) keeps the two the same.

**The design system.** [DESIGN.md](../../DESIGN.md) holds the rules of the look; the code follows them through tokens in `web/src/index.css` (`@theme`): named type sizes (`text-figure`, `text-title`, `text-body`, `text-caption`, `text-tab`), a radius name, colours as light and dark pairs (`light-dark()`), a diverging pair for direction (`down` blue, `up` orange), a blue ramp for amounts (`heat1` to `heat5`, with an icon colour per step) and five series colours, checked for colour blindness. Shared parts in `web/src/components`: `TabBar` (with More from 7 tabs), `StatTile`, `Age`, `TooEarly`, `Change`, `FilterRow`, `ChartCard`, and `seriesColour` in `web/src/lib/colours.ts`, which gives a shop the same colour whatever other shops are hidden. A web test fails if a file in `src` uses a size or radius outside the tokens.

**0.13 in the web app.** Dashboards has 4 tabs and More (Disappeared, Data health, USA vs Georgia); Buy to resell has 4 tabs and More (Books, How ideas did, When to buy, From the USA while the USA is on, Costs, Money brief). New pages: Disappeared, How ideas did, Books and a year of it, Help me sell, the view From our prices in When to buy, the card Messages on your phone in Settings, and, only in server mode, a sign-in page. The Books and timing charts are HTML columns, not Recharts. Each view follows [DESIGN.md](../../DESIGN.md): a lead line, one filter row, stat tiles, one chart with its table, ages on every price, "Too early to say: from <day>" or "Not enough history yet: from <day>" with its day.

---

## 3. Data model

### 3.1 Four ideas behind the tables

1. **Shops and second-hand are kept apart.** Shops have their own tables (`shop_*`). Nothing of a shop can change a second-hand number, without a filter that someone could forget. ([TECHNICAL_SHOPS.md, decision 1](../TECHNICAL_SHOPS.md#1-decisions))
2. **History belongs to the item, not to the product.** An item is one thing at one shop, read in one place. When the matching gets better, items move between products and no history breaks.
3. **A price row is a period.** One row in `shop_prices` covers all days with the same price. A new look with the same price only moves its end. This keeps the table small.
4. **History is never deleted.** Price periods, snapshots, versions and advice are only added. Their foreign keys refuse a delete. The database is kept small by reading less, not by deleting. The two tables of 0.12 are not history: they are worked out from `shop_prices` and can be made again, so their rows go when the prices they come from go.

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
    SOURCES ||--o{ ABROAD_SEARCHES : "0.11, US source of a line"
    SHOP_PRODUCTS ||--o{ ABROAD_SEARCHES : "0.11, Look in the USA"
    ABROAD_SEARCHES ||--o{ ABROAD_OFFERS : "0.11, found by"
    SOURCES ||--o{ ABROAD_OFFERS : "0.11, short copies of"
    SHOP_PRODUCTS ||--o{ MARKET_PAIRS : "0.11, same in the USA"
    SHOP_ITEMS ||--o{ PRICE_CHANGES : "0.12, changes of"
    SHOP_PRICES ||--o{ PRICE_CHANGES : "0.12, old and new period"

    SOURCES {
        text code PK
        bool enabled
        decimal min_seconds_between_requests
        int daily_page_limit
        timestamptz blocked_at
        text market "0.11, GE or US"
        text key_error "0.11"
        timestamptz key_worked_at "0.11"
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
    ABROAD_SEARCHES {
        int id PK
        text market
        text source_code FK "null = all sources"
        bigint product_id FK
        text kind_code
        text brand
        text words
        text made_by "Ideas, Kind, Product or Words"
        bool paused
    }
    ABROAD_OFFERS {
        bigint id PK
        text source_code FK
        text external_id
        decimal price "USD"
        decimal shipping
        text gtin13
        text us_key
        int source_rank "eBay's order"
        timestamptz show_until
        timestamptz delete_at
    }
    MARKET_PAIRS {
        bigint product_id PK
        text us_key PK "barcode, model or listing"
        text answer "Same or Not"
        date skip_until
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
| `settings` | One row with all settings as JSON. 0.11 adds the markets on, the number of idea products, eBay's approval and the import costs | 1 |
| `abroad_searches` (0.11) | A line of "What to look for in the USA": from the ideas (`made_by = Ideas`), a kind with a brand, a product, or words | Not counted |
| `abroad_offers` (0.11) | A short copy of one US offer: price, shipping, condition, codes, weight and box, the source's order, until when it may be shown and when it is deleted. **No seller data.** Deleted after 24 hours (eBay) or 48 hours (Best Buy), or when its listing ended. Never in a backup | 0 on 8 Dec (USA off) |
| `market_pairs` (0.11) | The owner's answer "Same" or "Not the same" for a Georgian product and a US barcode, model or listing, or a "Skip" for 7 days. Kept after the offer is deleted | 0 on 8 Dec (USA off) |
| `price_changes` (0.12) | One like-for-like change of a shop item: the old and the new price period, the change in ₾ and %, the old period's last day and the new one's first day, "check it first", and whether it starts or ends a shop offer. One row per new period (unique). Kind and product are read through `shop_items` when asked, so a later kind or join moves the row with its item. **Derived**: it can be rebuilt from `shop_prices`, so its keys are `ON DELETE CASCADE` (deleting a site or a typed price deletes its rows) | Not running; 638 changes in the history on 8 Dec |
| `kind_index_weeks` (0.12) | The price index of one kind in one week: link to the week before, index, products, items and shops compared, ratios left out, middle change, "too few" for a gap, and when it was written. A week is written once and never changed. **Derived** from `shop_prices` | Not running; first week written on 14 Dec |

Blank sizes were not read for this guide (only GET requests to the app were made; the database was not queried).

**The tables of 0.13** (not running yet). Five migrations, each only adds: `Version013Fresh`, `Version013Gone`, `Version013Marks`, `Version013MarkSeen`, `Version013Money`.

```mermaid
erDiagram
    SHOP_ITEMS ||--o{ ITEM_DISAPPEARANCES : "cascade"
    SHOP_LISTS ||..o{ LIST_ROUNDS : "one per finished round"
    IDEA_MARKS ||--o{ IDEA_OUTCOMES : "after 7, 30, 90 days"
    FLIPS |o..o{ IDEA_MARKS : "hold or sell (set null)"
    FLIPS |o--o{ RECEIPTS : "restrict"
    MONEY_ENTRIES |o--o{ RECEIPTS : "restrict"
    ITEM_DISAPPEARANCES {
        bigint item_id FK
        date first_seen_on
        date last_seen_on
        date gone_on
        date back_on "null until seen again"
        text why_left_out "null: counted"
        bool backfilled
    }
    LIST_ROUNDS {
        text source_code PK
        text list_key PK
        date round_done_on PK
        int live_items
        int gone_items
        int back_next_round
        bool rotating
    }
    IDEA_MARKS {
        bigint id PK
        date day
        text kind "chance, budget, niche, good, usa, hold"
        numeric price
        numeric reference "compared to"
        timestamptz reference_seen_at
    }
    IDEA_OUTCOMES {
        bigint mark_id PK
        smallint after_days PK
        text result "held, shrank, gone, unknown"
        numeric change_pct
    }
    MONEY_ENTRIES {
        int id PK
        date day
        text kind
        numeric amount_gel
        text note "at most 80"
    }
    RECEIPTS {
        int id PK
        text file_name "a label only"
        text sha256
        text stored_name "guid.ext"
    }
```

| Table | One row is | Notes |
|---|---|---|
| `item_disappearances` (0.13) | A shop item that a whole round of its site no longer had: first seen, last seen, noticed gone, back on, the round of its list, why it is left out (or null), backfilled or not | **Derived** from `shop_items`, so `ON DELETE CASCADE`. Written by the reader in the same transaction that marks the item gone; the return by the ingestor. At the upgrade, one backfilled row per item gone that day |
| `list_rounds` (0.13) | One finished round of one list: live and gone goods, how many of those came back the next round, rotating or not | Seeded from `shop_lists` by the migration |
| `idea_marks` (0.13) | One idea on the day it was shown: kind, thing (item, product, niche or purchase), price, what it was compared to and when that was seen, reason | Only grows. A deleted site or purchase sets its keys to null; the mark stays and is judged "unknown". Once a day per thing is kept by the code, not by an index |
| `idea_outcomes` (0.13) | One look at a mark after 7, 30 or 90 days: result, the price compared to then, the lowest asked, the change | Only grows; `CASCADE` with its mark |
| `money_entries` (0.13) | A cost not tied to a purchase: day, kind (transport, fees, ads, packaging, phone and internet, other), amount, a short note | `amount_gel > 0` |
| `receipts` (0.13) | A file of the owner's: its cleaned name (a label), type, size, SHA-256 and the stored name | Exactly one of `flip_id`, `entry_id` (a check); both `RESTRICT`, so a purchase with receipts cannot be deleted by accident. The file itself is outside the database |
| `flips.sell_facts` (0.13) | The choices of Help me sell (condition, box, warranty, included, city, note, Georgian or not) | A nullable jsonb column |
| `source_days.seen_7d` (0.13) | Goods of the site seen in the last 7 days | Null where it cannot be told for old rows |
| `us_shops` (0.14) | One host of the US shop list: state and reason, type of shop (`group_code`), country and currency, product count, ships to the USA, its place in the owner's file (`rank`, `from_list`: the file's name only, never its folder), whether it waits for the DNS check (`dns_check`), days without a usable answer (`check_tries`), the paging of its round (`next_page`, round started and done), robots.txt and when it was read, refused at, stopped by the owner | Unique host. A refused shop is never asked again. No city, province, e-mail or phone column. A kept shop gets a `sources` row of market `US` and reader `shopify-us`, **never** a `shops` row |
| `us_items`, `us_prices` (0.14) | One product of a US shop in dollars (title, brand, kind, sku, keys for later pairs, condition, grams, price, old price, "from") and its price periods | Never in a Georgian table. `CASCADE` from `sources` and `us_items`; items unseen for 90 days are deleted with their prices. A trigram index on the title (`pg_trgm`) |
| `us_hours` (0.14) | Requests, bytes and the check's requests (`checks`) of each hour over all US shops | The day is the sum of its hours |
| `settings.us_lane` (0.14) | The lane's wait, its 429/430 hits of the last hour, the pause and the paused days | Its own column, so saving Settings never loses it |

US shops in 0.14, apart from every Georgian table:

```mermaid
erDiagram
    sources |o..o| us_shops : "source_code of a kept shop (market US, reader shopify-us)"
    sources ||--o{ us_items : "CASCADE"
    us_items ||--o{ us_prices : "CASCADE"
    sources ||--o{ source_usage : "pages a day"
    us_hours }o..o{ us_shops : "counts all US requests per hour"
    market_pairs }o..o{ us_items : "owner answer, by the item key or the model key"
```

`market_pairs` is the table of 0.11; a US shop item's own key is `<source>:<id>` (the source code is the host without `www.`), so an answer on it never spreads to another item. Nothing links a US item to `shop_items`, `shop_products` or `finds`.

New settings live in the jsonb row of `settings`: `Phone` (kinds chosen, most a day, since when) and `Books` (the status); 0.14: `UsShops` (Read US shops, each type of shop on or off with its most shops, kinds left out), changed only through `PUT /api/settings/us-shops`, so saving the other settings never changes it. The Telegram token and chat are not in the database: they are in the part `Keys:telegram` of the secrets file.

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

Settings, the facts of a product, the plan of an update, the brief and niche signs are jsonb columns with typed C# classes (0.11 puts its markets and import costs into the settings this way). A new setting or fact needs no migration. Money is `numeric(14,2)`, all times are UTC, all days are Tbilisi days.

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
| **The USA only through official APIs** (0.11) | The owner asked for "ebay amazon etc.". Of 34 US sources, only eBay and Best Buy let a private person in with a key; Amazon and the shops' pages forbid robots ([research/usa-sources.md](../research/usa-sources.md)). No US page is ever read | eBay may refuse its approval; Best Buy wants a company e-mail. Without a key there is only "Cost of a US price" |
| **Keys in the secrets file, never in the database** (0.11) | A key is the owner's own; the database goes into daily dumps and copies. The file is written whole through a `.tmp` file, so a crash leaves the old one | The file is rewritten: comments in it are lost. It is in OneDrive, so keys go to the cloud too. A copy of the app may not save a key |
| **US offers are short copies** (0.11) | eBay allows data at most 6 hours old and no copies kept; Best Buy allows caching for display only. So: shown 6 or 24 hours, deleted after 24 or 48, left out of every dump (`--exclude-table-data=abroad_offers`) | No US price history, ever. "Is this a low price for the USA? We cannot say." |
| **eBay's order kept, Best Buy only shown** (0.11) | eBay's rules say partners may not re-sort its items; Best Buy's licence allows its data only to be displayed | US offers are not sorted by landed cost on eBay; Best Buy never makes an idea |
| **Landed cost is a pure function of data files** (0.11) | `LandedCost.Of` takes the price, the rate and the rules and touches no database, so every screen and the budget give the same number and tests can pin it (49.99 $ is 243.18 ₾ to resell) | A new tariff or rule needs a new build. Duty is checked for a few kinds only; the rest is a 12% estimate |
| **Pairs only by printed codes or the owner's "Same"** (0.11) | A wrong pair makes a false idea. eBay offers are proposed, never paired by a guess; Best Buy pairs only by its UPC or maker and model number | Few pairs at first |
| **No forecast, no promise** | We see asked prices and stock, not sales. A usual price needs 14 days of our own history; until then most things say "Too early to say" with the day it can say more, and only other shops can show a good price | Few verdicts before 2026-12-18 |
| **Changes and the index by a job, not by a live query** (0.12) | A live "previous price" query over 7 days scanned all 240,540 piece prices in 1.52 s on 8 Dec, and it grows every day. A job writes each change once; the dashboards read a small table | Numbers are up to 30 minutes old ("as of 14:30"); a late job shows a warning |
| **Reading by id loses nothing** (0.12) | Every write to `shop_prices` goes through one advisory lock (`ShopIngestor`), so ids are committed in order and the `Changes` job can read only rows above its mark. A test pins it | If a later version writes prices without that lock, the job must read with an overlap |
| **No index on `last_seen_at`** (0.12) | That column is written on every look of every item; an index would slow the busiest write of the app for a job that runs once a week | `KindIndex` scans `shop_prices` once a week (its time on real data was not measured) |
| **Shop offers starting or ending counted apart** (0.12) | On 8 Dec, 537 of 582 like-for-like changes were a shop starting or ending a sale. Counted as moves, they would make the market look like it rose | Biggest changes is often near empty in December, and says so |
| **A chained index of the same goods** (0.12) | The same items week to week (geometric means per product and per kind); new and old models do not move it; a thin week is a gap and the chain starts again at 100 | Thin kinds have gaps for weeks; not comparable with Geostat |
| **USA vs Georgia in eBay's order, nothing stored** (0.12) | A new endpoint builds the board per request from the same pairs as the ideas, in eBay's own order, because `/api/resell/import` sorts by what is left over | It is a snapshot; it cannot say what a US price was |
| **US Shopify shops by the owner's decision** (0.14) | Without eBay or Best Buy keys the app has no US prices, and only 8 US shops' own terms allow reading. On 11 Dec 2026 the owner chose to read US Shopify shops whose robots.txt allows it, for personal use, even where Shopify's standard terms forbid it; the risk is his. Only the USA; the Georgian rules do not change ([PLAN_0.14.md, section 3](../PLAN_0.14.md#3-the-owners-decision-and-where-it-stops)) | Against Shopify's terms and its `agents.md`. Shopify may answer 429 and block this PC; in the build sample 2 of 13 new shops did |
| **One door and one gate for every US request** (0.14) | `UsDoor` is the only code that sends to a US shop, and `SiteClient` refuses any source of reader `shopify-us`, so no Georgian path can reach a US shop and no US path can forget a rule. One gate `lane:shopify-us` means one request at a time over all US shops | US reading is slow on purpose: about 4,374 requests a day at most, so 8,000 shops of about 3 pages each would need more than a 7-day round |
| **US prices in their own tables, in dollars** (0.14) | A US row in `shop_items` would become a Georgian shop price in lari and enter verdicts, finds, ideas, Prices by kind and Disappeared. So US items have `us_items` and `us_prices`, and a kept shop never gets a `shops` row | Two more tables; screens that show US items ask them apart |
| **No automatic pair from a US shop** (0.14) | `/products.json` has no barcode; a title and a sku are free text ("LED Light Kit for LEGO 75367"). LEGO numbers, maker codes and models only propose; the owner's "Same" pairs, and an answer on a LEGO number or maker code holds for that item only | Many US items stay unpaired until the owner answers |
| **No Web Bot Auth** (0.14) | It needs a key directory on a public HTTPS host, which an app on `127.0.0.1` does not have; Shopify's own signatures are per merchant; Shopify staff say it only changes traffic limits, not permission. Details unverified | Shopify treats the app as an unregistered bot, with its strictest limits |
| **One design system, one chart library** (0.12) | [DESIGN.md](../../DESIGN.md) is the rulebook; named sizes and colours are tokens in `web/src/index.css`; Recharts (already used) draws every chart and loads lazily | No new package; the first load must stay under 750 KB (747 KB measured on 2026-12-09) |

Older decisions with more detail: [TECHNICAL.md, section 1](../TECHNICAL.md#decisions) and [TECHNICAL_SHOPS.md, section 1](../TECHNICAL_SHOPS.md#1-decisions). The decisions of 0.10: [PLAN_0.10.md, section 3](../PLAN_0.10.md#3-which-features-and-which-were-left-out). Of 0.12: [PLAN_0.12.md, sections 3, 9 and 13](../PLAN_0.12.md#3-which-features-and-which-were-left-out).

---

## 5. Non-functional qualities

### 5.1 Size and speed

Seen in the running app on 2026-12-07:

| What | Number |
|---|---|
| Shop items / products offered now / products offered in 2 or more shops | about 249,000 / 244,000 / 2,600 |
| Shop sites that gave goods | 217 |
| Items seen in the last 2 days (the measure until 0.12; from 0.13 the share is of 7 days) | 98% |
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

**0.12.** The limit for every dashboard answer is the same: median under 300 ms, none over 500 ms. Only Data health was timed on real data (a copy of the dump of 9 Dec on port 5081, 5 tries each): median 0.17 to 0.18 s, at most 0.43 s; the USA market 0.03 s. Biggest changes, Prices by kind, My money, USA vs Georgia and the Home tiles were not timed on real data, nor the jobs `Changes` and `KindIndex`. No new view and no Home tile asks `/api/data/health` or `/api/shops/home` (about 4 s each in one sample on 8 Dec); the older Home blocks still come from `/api/shops/home`, and the page does not wait for them. The first load of the web app is about 747 KB (limit 750 KB); dashboards, Buy to resell, Settings and second-hand pages load when first opened.

**0.13, timed on copies restored from daily dumps** (reading off; limit: median under 300 ms, none over 500 ms): Disappeared 0.28 to 0.37 s with today's short history, but 0.8 to 1.5 s when every good of the period is in scope, so it must be timed again as the history grows; How ideas did with 91,250 made-up marks a median of 173 to 275 ms; When to buy, the biggest kind, a median of about 200 ms; the job `Marks` 15 to 20 s to write and 2.4 s to judge a day of 750 looks. Help me sell, Books and the Telegram card were not timed on real data.

**0.14, US shops.** Not measured at size: no copy was filled with millions of made-up US items in this work. What is known: picking the next US shop is one SQL query (a test with 8,000 made-up shops asserts a median under 200 ms); every screen query of US items has an index and a limit (`lego_set`, `maker_key`, `device_key`, the trigram index on the title, at most 200 rows a key and 5 lines a part). The plan's estimates, not measured: about 3 million US items at 8,000 shops, `us_items` about 2.5 to 3 GB with its indexes, `us_prices` about 0.5 to 1 GB in a year, daily dumps of 150 to 300 MB instead of 47 MB. Download: the build sample read 7.1 MB (after unpacking) for 5 pages of 250 products, about 1.4 MB a page, so up to about 6 GB a day unpacked at the most the gate allows (estimate; on the wire less, not measured).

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
| The Telegram token leaks (0.13) | Kept only in the part `Keys:telegram` of the secrets file; typed into a password field, checked for its form before any call, never sent back to the browser, never in the database, a dump, an alert row or a log (the `HttpClient` of Telegram has no loggers, because the token is part of the URL). **In OneDrive, so in the cloud too**; the card says so. If it may have leaked: `/token` in @BotFather, then paste the new one; Remove Telegram deletes it from this PC |
| A stranger presses Start on the bot (0.13) | Only a private chat whose text is exactly `/start <code>`, with the one-time code of the last 5 minutes, is linked. Only the chat number is kept |
| A receipt file that is not what it says (0.13) | Accepted only when its first bytes match PDF, JPEG or PNG, at most 10 MB; stored under a new name; opened only as a download (`attachment`), never shown inline; the app never reads inside it |
| A US key leaks (0.11) | Kept only in the secrets file (part `Keys`); typed into password fields and never sent back to the browser, never in the database, a dump or a log. Best Buy's key travels in the address of its request, so addresses that are stored are kept without it. A copy of the app may not save one (409) and never reads one. **In OneDrive, so in the cloud too**; the card says so. Remove the key on its card, and ask the source for a new one if it may have leaked |

| A US shop is read in a way it said no to (0.14) | `UsDoor` reads robots.txt for `GeDealTracker` (else `*`) before a path is asked; a refusal (401, 403, 429, 430, a check page or "Just a moment", a CAPTCHA, a redirect to a login, a password page) marks the shop for good and stops its source; the never-read list is checked when a row is made and again before every request; one fixed honest User-Agent, no cookie, no referer, no browser headers, no proxy, no other address. A test fails on any other header |
| The US lane hits Shopify's limits again and again (0.14) | A 429 or 430 makes the lane wait at least 10 minutes; 3 from different shops within an hour pause it until the next Tbilisi day; 3 paused days in a row switch "Read US shops" off, and only the owner switches it on again |

There is no login. Any program running on this PC as this user can reach the app and the database anyway.

**Server mode (0.13, off by default).** Only `App:Mode=Server` changes the rows above, and only when the app also has an owner login (a PBKDF2 hash in the part `Owner` of its secrets file), a public host and a data folder, on a machine without the project folder: otherwise it refuses to start before any connection. Then it listens on `App:Urls` behind Caddy (HTTPS), answers only its public host, takes changes only from `https://<host>`, needs the owner's cookie (`__Host-`, HttpOnly, Secure, SameSite=Strict, 30 days) on every `/api` route but the login, allows 5 tries of the login a minute per address, sends HSTS, and believes forwarded headers only from loopback or `App:TrustedProxy`. All its files are under `Paths:Data`. How to run it on a server of your own: [server.md](server.md). On this PC it can never be on.

### 5.4 Privacy

- **Allow-list scrubbing.** For second-hand ads, only named fields are kept. A new field that a site adds is dropped by default. Phone-like numbers in free text are removed.
- **Never stored**: seller names, phones, messages, photos, descriptions, street addresses, coordinates.
- Shop titles lose Georgian mobile numbers. A page saved with the extension is cleaned more strictly, because it can be any page.
- Raw answers of second-hand sites are kept in `data/raw` only after scrubbing. Shop answers are not kept, except a page that failed to read: 7 days, at most 3 per site, without phones and e-mail addresses, so a reader can be fixed without asking the site again. Never for boards of private sellers.
- Official records with owners' names (the Public Registry) are only linked, never read. Of a car's VIN only the first 11 characters are ever sent.
- **0.13**: phone messages hold only what the owner chose (prices, shops, ages and the shop's link), never seller data, his buying prices, break-even, money totals, profit, receipts or keys. The bot keeps only the chat number, never the sender's name. A receipt may hold the name of the person he bought from or sold to: it is his own paper, kept as a file on this PC (outside OneDrive) and in its backups, never read, never shown outside its row, never sent, never in the CSV. A note of a cost with a phone number in it is refused ("Leave out phone numbers."); the note of an ad loses its phone numbers. Disappearances say "disappeared", never "sold": nothing about a buyer is known or kept.
- **0.11**: of a US offer no seller name or id, no feedback, no picture and no description is kept: only facts of the offer such as price, shipping, delivery days, condition, title, codes, weight, box, the end of the listing and the link. The US APIs get only the searches of the owner's list, never his purchases or Georgian prices.
- **0.14**: of a US shop product only facts of the offer are kept (title, vendor as brand, the shop's product type, sku, prices, grams, in stock, link); never `body_html`, images, tags or options, and no seller or customer field exists. Of a shop's `/meta.json` only the name, country, currency, product count and "ships to the USA" are kept; city and province (which may be a sole trader's home) are never stored, and the description is used once to sort the type and then dropped. Of a host file only the host names are kept: e-mails, phones and names in other columns are dropped on reading, and only the file's name (never its folder) is stored. US shops get only the GET requests of the reader, never anything of the owner.

### 5.5 Backups and restore

```mermaid
flowchart LR
    db[("ge_deals")] -- "every day, first job" --> daily["backups/daily/<br/>ge_deals-YYYY-MM-DD.dump<br/>+ row counts (0.10)"]
    db -- "before every upgrade" --> before["before-update-...dump"]
    daily -- "Sundays from 05:00, or a button" --> check["restore into a scratch database,<br/>count rows, drop it"]
    check --> result[("backup_checks")]
    daily -. "optional, chosen drive" .-> second["X:/ge-deal-tracker-backups"]
    offers[("abroad_offers (0.11)<br/>its rows are never in a dump")]
```

Since 0.11 the daily dump has `--exclude-table-data=abroad_offers`: the table is in it, its rows are not, as the licences of eBay and Best Buy ask. A restore therefore has no US offers; they come back at the next reading. The keys are not in a dump either (they are in the secrets file). The two tables of 0.12, `price_changes` and `kind_index_weeks`, are in the dump with their rows, and so are the tables of 0.13 and of 0.14 (`us_shops`, `us_items`, `us_prices`, `us_hours`): US shop prices are history, not short copies, so they are kept like the Georgian ones. With many US shops the daily dump will grow (estimate in [5.1](#51-size-and-speed)).

**Receipts (0.13)** are files, not rows: `pg_dump` holds their rows only. After each daily dump the backup job copies every new receipt file into `backups\receipts\`, named by its SHA-256, and never deletes there; with a second drive chosen, the copies go there too. The weekly checked restore also checks that every receipt row older than the newest dump has its file there, and says "n receipt files missing" otherwise.

| What | Rule | State on 2026-12-07 |
|---|---|---|
| Daily dump | Kept: the last 14, and the first of every month | Newest daily dump at 00:00 |
| Before an upgrade | One dump each time | 2026-12-07 09:37, 38 MB |
| Row counts | Of `shop_prices`, `shop_items`, `shop_stock`, `listings`, `flips`, written before and after the dump. A restore must land between the two | First dump with counts: the next daily one |
| Checked restore | Into a scratch database, needs free disk of about twice the database | **Never run on real data yet** |
| Second copy | On another drive, chosen in Settings, Data | **Not set up.** Today all copies are on drive C:, next to the database |
| Program copies | `backups\program-0.7`, `-0.8`, `-0.9` (and `-0.10`, `-0.11`, `-0.12` at the later upgrades), made by hand at each upgrade, to go back: the program, the secrets file, a dump of the database (`ge_deals.dump`) and the row counts before (`counts-before.txt`) | Present. Dumps: 0.7 1.3 MB, 0.8 34 MB, 0.9 38 MB |

How to restore by hand: [README, Restore a copy](../../README.md#restore-a-copy). Never restore over `ge_deals`; always into a new database. The way back to 0.9: [HANDOFF](../HANDOFF.md#way-back-to-09). The way back from 0.11 to 0.10: [HANDOFF](../HANDOFF.md#way-back-to-010).

### 5.6 When things go wrong

| Event | What happens |
|---|---|
| The PC is off or the app stopped | Nothing is lost. Each list remembers its next page. Reading goes on at the next start. Prices older than 7 days turn grey |
| A site refuses | That site stops at once and waits for the owner. Other sites go on |
| A site's pages changed (no goods can be found, or most cards cannot be read) | The site is marked "Its page changed". The page that failed is tried again; if it still fails on a later day, it is skipped and the list goes on. The site's other lists are still read. Its prices stay current until 7 days after they were last seen, then turn grey. The failed page is kept 7 days (at most 3 per site), so the reader can be fixed |
| A site shows fewer goods | Fewer than half of the last round's goods: the site is marked "Fewer goods than before" |
| A job fails | A daily job tries again after an hour, at most three times that day. The backup tries again every hour; the rates after 15 minutes |
| A test copy is needed | Run it on port 5081 with its own database ([README](../../README.md#run-a-copy-beside-the-app)) |
| A US key is refused (0.11) | That source stops with "refused your key" until a new key is saved or "Try the same key again" works. Other sources go on |
| The calls of the day are used (0.11) | The source waits for the next day (eBay's quota is 5,000 a day, Best Buy's 50,000 and 5 a second; the app's own limit is lower) |
| No dollar rate (0.11) | No landed price is shown: "No dollar rate yet, so no landed price" |
| A US shop refuses, closes or moves (0.14) | A refusal or a password page: that shop is stopped for good, shown in Data health, USA, with its reason. A 404 on `/products.json`: "Not Shopify". A redirect to another host: "Moved", and the new host waits for the check as a candidate of its own (never followed at once). Its items stay and grow old; after 90 days unseen they are deleted |
| The US lane is paused (0.14) | Data health and Settings say "Paused until …: 3 shops said "too many requests" within an hour." Georgian reading goes on |
| A big US shop (0.14) | 20 pages a day at most; the page to go on from is kept on its `us_shops` row, so its round goes on the next day. If page 2 repeats page 1, only the first 250 products are read, and Data health says so |

---

## 6. A later move off this PC (future)

The owner said: "for now it is in this pc but dont worry we will move on next stage later not right now". 0.10 made two steps that make a move easier: the port and database settings, and the second copy of the backups. **0.13 builds a server mode and a package, but rents and deploys nothing**: it is off unless `App:Mode=Server`, and it refuses to start without an owner login, a public host and a data folder, or where the project folder is ([5.3](#53-safety)). The short page: [SERVER.md](../SERVER.md); every step: [server.md](server.md). The table below says what server mode answers to each tie to this PC.

What is tied to this PC today, and what a move would have to change:

| Today | Would change |
|---|---|
| Listens on `127.0.0.1`, no login | A real login, HTTPS, and a new review of the origin checks. **0.13 server mode**: one owner's cookie login with a rate limit, HTTPS by Caddy, only the public host and its `https://` origin |
| Secrets in a local file (in OneDrive) | A secret store of the host. **0.13 server mode**: `secrets.json` (mode 600) under `Paths:Data` |
| PostgreSQL in a portable folder on drive C: | A managed or separate database server; restore tested there first |
| Worker, lanes and web in one process | Perhaps reading in a process of its own, so a slow job does not slow the screens. The rule "one request at a time per site" must then hold across processes |
| Backups on the same disk (second copy optional) | Copies in another place by default. **0.13**: `deploy/backup.sh` copies dumps and receipts off the server, encrypted |
| Extension allowed only for `127.0.0.1:5080` | A new host permission and a new way to prove the extension. **0.13**: not done; Save a page works only with the app on the PC |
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
| Shops design, and what each version built (sections 21 to 28, and 30 for 0.12) | [TECHNICAL_SHOPS.md](../TECHNICAL_SHOPS.md) |
| Why 0.10 was built, and what was left out | [PLAN_0.10.md](../PLAN_0.10.md) |
| The USA, landed cost, and what 0.11 built differently (section 19) | [PLAN_0.11.md](../PLAN_0.11.md) |
| Easier screens, the dashboards, and what 0.12 built differently (section 20) | [PLAN_0.12.md](../PLAN_0.12.md) |
| Disappeared goods, how ideas did, phone messages, books, help me sell, timing, server mode, and what 0.13 built differently | [PLAN_0.13.md](../PLAN_0.13.md) |
| US Shopify shops: the decision, the reading rules in numbers, the list of shops, pairs and screens, and what 0.14 built differently (sections 16 to 19) | [PLAN_0.14.md](../PLAN_0.14.md), [research/usa-readable-sources.md](../research/usa-readable-sources.md) |
| Server mode in short, and every step on a server | [SERVER.md](../SERVER.md), [server.md](server.md) |
| The look: tokens, colours, charts, wording | [DESIGN.md](../../DESIGN.md) |
| All shops: load, size, speed | [PLAN_MARKET.md](../PLAN_MARKET.md) |
