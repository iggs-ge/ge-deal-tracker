# Handoff — 2026-12-12

Read [OVERVIEW.md](OVERVIEW.md) first. Version 0.14: [PLAN_0.14.md](PLAN_0.14.md) (what and why, and what was built differently in sections 16 to 19), the US shop research behind it: [research/usa-readable-sources.md](research/usa-readable-sources.md) and [research/usa-sources.md](research/usa-sources.md). Version 0.13: [PLAN_0.13.md](PLAN_0.13.md) (what and why, and at its end "What was built differently"), the server: [SERVER.md](SERVER.md) and [guide/server.md](guide/server.md), the tax rules behind the books: [research/georgia-seller-rules.md](research/georgia-seller-rules.md), the reading fixes: [research/reading-check-2026-12-08.md](research/reading-check-2026-12-08.md). Version 0.12: [PLAN_0.12.md](PLAN_0.12.md) (what and why, and what was built differently in section 20) and [DESIGN.md](../DESIGN.md). Version 0.11: [PLAN_0.11.md](PLAN_0.11.md) (what and why, and what was built differently in section 19), the research behind it: [research/usa-sources.md](research/usa-sources.md) (the US sources) and [research/usa-import-costs.md](research/usa-import-costs.md) (the cost rules, each with its source and day). Version 0.10: [PLAN_0.10.md](PLAN_0.10.md) (what and why, and what was built differently in sections 4.7, 5.6, 6.6, 7.7, 8.7, 9.6, 17 and 18), [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), section 28 (how). Version 0.9: [PLAN_0.9.md](PLAN_0.9.md) (what and why), [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), section 27 (how, and what was built differently). Version 0.8: [PLAN_0.8.md](PLAN_0.8.md) and [PLAN_MARKET.md](PLAN_MARKET.md), [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), sections 21 to 26, sites: [research/market.md](research/market.md) and [research/shops.md](research/shops.md). Shops of 0.7: [PRODUCT_SHOPS.md](PRODUCT_SHOPS.md). Second-hand: [PRODUCT.md](PRODUCT.md), [TECHNICAL.md](TECHNICAL.md), [PRODUCT_REVIEW.md](PRODUCT_REVIEW.md). How to run: [README](../README.md).

Contents: [Current state](#current-state) · [What changed in 0.14](#what-changed-in-014) · [Your decision on US Shopify shops](#your-decision-on-us-shopify-shops-and-its-risk) · [Reading rules of 0.14](#reading-rules-of-014-in-numbers) · [What was checked in 0.14](#what-was-checked-in-014) · [Not proven in 0.14](#not-proven-in-014) · [Where a list of US shops can come from](#where-a-list-of-us-shops-can-come-from) · [Upgrade to 0.14](#upgrade-to-014) · [Way back to 0.13](#way-back-to-013) · [What changed in 0.13](#what-changed-in-013) · [What was checked in 0.13](#what-was-checked-in-013) · [Not proven in 0.13](#not-proven-in-013) · [Make the Telegram bot](#make-the-telegram-bot-and-add-the-token) · [Upgrade to 0.13](#upgrade-to-013) · [Way back to 0.12](#way-back-to-012) · [What changed in 0.12](#what-changed-in-012) · [What was checked in 0.12](#what-was-checked-in-012) · [Not proven in 0.12](#not-proven-in-012) · [Upgrade to 0.12](#upgrade-to-012) · [Way back to 0.11](#way-back-to-011) · [What changed in 0.11](#what-changed-in-011) · [What was checked in 0.11](#what-was-checked-in-011) · [Not proven in 0.11](#not-proven-in-011) · [Keys you must get](#keys-you-must-get-and-how) · [Decide (0.11)](#decide-011) · [Upgrade to 0.11](#upgrade-to-011) · [Start 0.10 again](#start-010-again-before-the-upgrade) · [Way back to 0.10](#way-back-to-010) · [What changed in 0.10](#what-changed-in-010) · [What was checked in 0.10](#what-was-checked-in-010) · [Not proven in 0.10](#not-proven-in-010) · [Upgrade to 0.10](#upgrade-to-010) · [Start 0.9 again](#start-09-again-before-the-upgrade) · [Way back to 0.9](#way-back-to-09) · [What changed in 0.9](#what-changed-in-09) · [What was checked in 0.9](#what-was-checked-in-09) · [Not proven in 0.9](#not-proven-in-09) · [Upgrade to 0.9](#upgrade-to-09) · [Start 0.8 again](#start-08-again-before-the-upgrade) · [Way back to 0.8](#way-back-to-08) · [Decide before the upgrade (0.8)](#decide-before-the-upgrade) · [What changed in 0.8](#what-changed-in-08) · [What was checked in 0.8](#what-was-checked-in-08) · [Not proven in 0.8](#not-proven-in-08) · [Upgrade to 0.8](#upgrade-to-08) · [Start 0.7 again](#start-07-again-before-the-upgrade) · [Way back to 0.7](#way-back-to-07) · [What changed in 0.7](#what-changed-in-07) · [What was checked in 0.7](#what-was-checked-in-07) · [Not proven in 0.7](#not-proven-in-07) · [Upgrade to 0.7](#upgrade-to-07) · [Way back to 0.6](#way-back-to-06) · [Next steps](#next-steps) · [Rules that stay](#rules-that-stay) · [Try "Save this page"](#try-save-this-page-on-one-real-page) · [User decisions](#user-decisions-2026-12-03) · [History](#history)

## Current state

- **Port 5080 runs version 0.13** since the upgrade of **2026-12-11 at 17:14** (`backups\daily\before-update-2026-12-11-171449.dump`, 47 MB). Commit a2b9cbc ("version 0.13", 17:19) holds it and was pushed. On 2026-12-12 at about 02:10 `GET /api/status` said: 9 days of history, 307,406 shop prices, the newest daily backup of 12 Dec 00:00, the dollar at 2.5876 ₾ (12 Dec), `telegramConnected` false, six second-hand sites stopped; `GET /api/settings` said markets `["GE"]`, so **the USA is off**.
- **`backups\program-0.12`** holds the program of 0.12 (`GeDeals.Api.dll` of 2026-12-10), its web app, the secrets file and `ge_deals.dump` of 2026-12-11 17:13 (made in step 2 of the upgrade to 0.13, with `counts-before.txt` and `counts-after.txt`). **There is no `backups\program-0.13` yet**: step 2 of [Upgrade to 0.14](#upgrade-to-014) makes it.
- **The working folder holds 0.14** ([what changed](#what-changed-in-014)), built and tested there only, **not committed**. It never ran against `ge_deals`: the app on 5080 was not stopped, rebuilt or written to. Its screens were seen in the web mock only. Real US shops were asked only by two build samples into test databases (18 shops, 47 requests). Two new migrations, each only adds.
- `src\GeDeals.Api\bin\Release` and `web\dist` of the working folder hold the program of 0.13 that runs (built at the upgrade, 2026-12-11 17:14). The work of 0.14 was built into `.artifacts\<name>` only. `scripts\start.ps1` would build 0.14 over them: run it only for the upgrade.
- **Commits**: a2b9cbc holds 0.13; 86b7259 ("0.11 version") holds 0.11 and 0.12. 0.14 is only in the working folder. Commit when the owner asks.
- **No US key is set.** The USA is off, and "Read US shops" does not exist in 0.13. **No Telegram token is set**; no message was ever sent.
- **Six second-hand sites are stopped** (myauto, mymarket, myparts, myhome, autopapa, ss.ge). Only gancxadebebi.ge is read.
- Price history of shops began on 2026-12-04. The first week of Prices by kind is written on Monday 14 December, its first change on 21 December.
- History of this list: 0.12 ran from 2026-12-10 11:08 (`before-update-2026-12-10-110830.dump`) to the upgrade to 0.13. The notes below about 0.11 and "choose before the next start" are history.

## What changed in 0.14

The app had no US prices: eBay and Best Buy wait for keys the owner does not have, and the research of 2026-12-11 found only 8 US shops whose own terms allow reading. He asked for "much more, 8000 maybe". So 0.14 reads the public price lists of US shops that sell through Shopify, by his decision (next part), and uses them wherever the USA is used. Markets stay Georgia and the USA; nothing changes for Georgia. What and why: [PLAN_0.14.md](PLAN_0.14.md); what was built differently: its sections 16 to 19. Every screen follows [DESIGN.md](../DESIGN.md) (a part "US shops" was added to it). No new npm package; the extension and `scripts\start.ps1`, `stop.ps1` did not change.

| Part | What is new |
|---|---|
| Read US shops (`USREAD`) | One more lane (`ShopLanes.UsNextAsync`) reads `/products.json?limit=250&page=N` of US Shopify shops through one door, `UsDoor` (`src/GeDeals.Collectors/Http/UsDoor.cs`), with its own honest name, robots.txt for that name, the US limits (next parts) and one gate for all US shops. Prices go into `us_items` and `us_prices` **in dollars**, never into `shop_items` or any Georgian table; a kept shop gets a `sources` row of market US and reader `shopify-us`, never a `shops` row. Per product: the lowest variant price, the old price only when above it, "from" when variants differ, in stock, the grams of that variant, the condition from the shop's words (Refurbished, Used, Opened, New). Items unseen for 90 days are deleted with their prices. Refusals (401, 403, 429, 430, check page, password page, login) stop a shop for good; 430 and the redirect to `/password` now stop a Georgian source too. Settings, Markets, **US shops** (off at first) with a dialog before it goes on; Dashboards, Data health, USA, starts with a **US shops** block (summary, the lane's state, 4 tiles, a table of 20 a page with Stop reading or Read again); Settings, Sites, USA shows the same block |
| The list of US shops (`USLIST`) | It starts with the 5 Shopify shops of the research (focuscamera.com, www.fangamer.com, jeffreestarcosmetics.com, www.juviasplace.com, www.socialstatuspgh.com), seeded as kept. **Add hosts** (`POST /api/us-shops/import`): a `.txt` or `.csv`, at most 200,000 lines and 10 MB; only host names are kept; an offline filter drops duplicates, known hosts, the never-read list, other countries' domains and myshopify.com names of known shops; optional "Keep only Shopify addresses" (a DNS look-up first). Then `UsLister` checks one host at a time, in the order of the file, with at most 3 requests (robots.txt, `/meta.json`, one page), only with what reading leaves of the day; kept: in the USA, in dollars, ships to the USA, 50 products or more. **12 types of shop** with "Most shops" (8,000 in all by default), a switch per type, **Kinds of goods left out**, a monthly refresh of each kept shop, states shown in Data health (Read, Not checked yet, Refused us, Password page, robots.txt forbids it, Not Shopify, Not in dollars, Not in the USA, Too small, Enough of its type, Never read, Moved, Sells other goods, Stopped by you) |
| US shop prices on the screens (`USSHOW`) | `UsShopOffers` turns US items into the offers that the rules of 0.11 take, in memory only. **No automatic pair**: LEGO set numbers, maker codes (only where the shop's vendor is the brand) and models only propose; "Same" pairs; things for a set ("LED Light Kit for LEGO …", "Display case …") are never proposed; only New items. Landed cost with the shop's grams ("Weight 0.45 kg, from the shop") or the weight of the kind ("estimate"). Product page part **US shops** ("US shops · from N shops", 5 lines, the cheapest landed first, the age of every price); **In US shops** under search (trigram search of titles, never a pair); US shop items first in **Same in the USA?** (20 at a time, Show more); **From the USA**, **Spend my budget** (one shop is one parcel), **Niches** sign I; **USA vs Georgia** with "Prices from: US shops / eBay / Best Buy (display only)", US shops first |
| After the reviews and the play | US shops come first in Data health, USA and in Same in the USA?; after an answer the keyboard goes on with the next line; LEGO set numbers also from the sku, and a year is passed over ([PLAN_0.14.md, section 19](PLAN_0.14.md#19-what-was-built-differently-after-the-reviews-and-the-play-2026-12-12)) |
| Database | Two migrations, each only adds: `20261211153848_Version014UsShops` (extension `pg_trgm`, tables `us_shops`, `us_items`, `us_prices`, `us_hours`, column `settings.us_lane`, the indexes, among them a GIN trigram index on `us_items.title`) and `20261211172843_Version014UsList` (`us_shops.dns_check`, `us_shops.check_tries`, `us_hours.checks`, an index on `(state, rank)`). New settings in the jsonb row: `UsShops` (Read US shops off, every type on with its usual number, no kind left out). All four tables are in the daily copies with their rows |
| Endpoints | `GET /api/us-shops/summary`, `GET /api/us-shops?state=&group=&q=&page=`, `POST /api/us-shops/import`, `POST /api/us-shops/{id}/off` and `/on`, `GET` and `PUT /api/settings/us-shops`, `GET /api/products/{id}/us-shops`, `GET /api/search/us-shops?q=`, `GET /api/abroad/same/us-shops?after=`, `GET /api/us-items/{id}/landed`; changed: `GET /api/dashboards/usa?source=us-shops|ebay-us|bestbuy` (US shops by default), From the USA, the budget and niches include US shop items |
| Not changed | Every rule of Georgia: its sites, limits, names and verdicts (apart from 430 and `/password` now stopping a Georgian source); eBay and Best Buy and their keys; landed cost rules; the extension (1.3); `start.ps1`, `stop.ps1`; the local app has no login and listens on `127.0.0.1:5080` as before |

**The six new tasks** ([PLAN_0.14.md, section 11](PLAN_0.14.md#11-task-test-after)), from Home at 1280 px with made-up data. These are the step counts of the plan; they were **not counted again in this step**. The views were looked at in the mock, light and dark, 1280 and 390 px, by keyboard, with screenshots under `%USERPROFILE%\ge-deal-tools\ui014\` (`usread`, `uslist`, `usshow`, `review-usshow`, `play-user`, `fix-review`, `usfix`).

| # | Task | Steps (plan) | Path |
|---|---|---|---|
| 18 | Turn on reading of US shops | 4 | Settings, Markets, US shops, Read US shops, Switch US shops on (in the dialog) |
| 19 | Add a file of candidate hosts | 5 | Settings, Markets, US shops, Add hosts, choose file, Add hosts |
| 20 | What do US shops ask for this LEGO set, landed in Tbilisi | 3 | Search, type, open the product (part "US shops") |
| 21 | Which US shops are read, and which refused | 4 | Dashboards, More, Data health, USA |
| 22 | Stop reading cosmetics shops | 4 | Settings, Markets, US shops, Types of shop, Cosmetics switch |
| 23 | Ideas from US shops | 3 | Resell, More, From the USA |

## Your decision on US Shopify shops, and its risk

On **11 December 2026** the owner decided:

> For the USA, read US Shopify shops whose robots.txt allows `/products.json`, slowly, for personal use, even where the standard Shopify terms forbid scraping. That risk is his. Only for the USA; the Georgian rules stay as they are.

In plain words:

- **Shopify's standard terms forbid this kind of reading.** Each Shopify shop also has a file `agents.md` that asks programs to sign with "Web Bot Auth" and to back off on 429. In November 2026 a Shopify staff member called `/products.json` an API under the API Terms. robots.txt of every Shopify shop seen says `Allow: /`. The app follows robots.txt; it does not follow the terms or `agents.md`. That is the owner's choice, and the screen says so: "Read by your decision of 11 Dec 2026; Shopify's standard terms forbid it. The risk is yours."
- **What can happen.** Shopify or a shop may block this PC's address, for hours or for good. In the build sample 2 of 13 new shops answered 429 ("too many requests") after about 18 requests in 2 minutes. A shop may cancel an order sent to a forwarder, and many brands forbid buying to resell. Nothing of this harms Georgian reading: US shops have their own lane, name and limits.
- **What the app never does**, whatever the decision: read a shop whose robots.txt forbids the path; try again a shop that refused, showed a check page, a CAPTCHA, a password page or a login; change its name, address or headers; use a proxy or a browser to pass a check; read Amazon, Walmart, Target, eBay or Best Buy this way; keep seller or customer data; read for any market but the USA.
- **Web Bot Auth is not used.** A third party signs with its own key and must publish a key directory on a public HTTPS host; an app on `127.0.0.1` has none, and Shopify's own signatures are made per merchant. Shopify staff say registering only changes traffic limits, not permission. The exact rules were not checked (unverified). It may be looked at again if the app ever runs on a server.
- **To stop**: switch "Read US shops" off (Settings, Markets, US shops), or a type of shop, or Stop reading on one shop. The prices already kept stay until they are 90 days old.

## Reading rules of 0.14, in numbers

| Rule | Number |
|---|---|
| Name | `User-Agent: GeDealTracker/0.14 (personal price reader; obeys robots.txt)`, `Accept-Language: en`; no cookie, no referer, no browser headers. robots.txt is read for `GeDealTracker`, else `*` |
| Requests at once, all US shops together | 1 (one gate `lane:shopify-us`) |
| Gap between two US requests | at least 15 s, or the shop's crawl-delay if longer; the gate waits 15 to 22.5 s after a request ends. A crawl-delay over 600 s counts as "robots.txt forbids it" |
| Pages a shop a day | 20 (robots.txt not counted), 250 products a page |
| Round of a shop | once in 7 days; a big shop goes on the next day from the page it reached |
| robots.txt | read at most once a day per shop, only on a day it is asked |
| All US requests in a clock hour | 250 at most; the pauses allow about 182 |
| All US requests in a Tbilisi day (robots.txt and checks too) | 6,000 at most; the pauses allow about 4,374 |
| Check of new hosts | at most 3 requests a host, once; only what reading and the monthly refresh leave of the day, at most 3,000 a day; from 20:00 also what is still unused |
| Monthly refresh of a kept shop | robots.txt and `/meta.json`, a month after its last check (about 2 requests a shop a month) |
| DNS look-ups ("Keep only Shopify addresses") | 20 a second, at most 40 in one step of the lane; no request to a host that is not on Shopify's addresses |
| After a 429 or 430 | that shop is stopped for good; the lane waits 10 minutes or the Retry-After, whichever is longer |
| 3 answers 429 or 430 from different shops within an hour | no US request until the next Tbilisi day |
| 3 such days in a row | "Read US shops" switches itself off |
| Never read | any host with a label `amazon`, `amzn`, `walmart`, `target`, `ebay` or `bestbuy` (`targetsports.com` is allowed, `bestbuy.ca` is not) |

What this means: at most about 4,374 requests a day to all of Shopify from this PC, on average one every 15 to 23 seconds, and each shop gets robots.txt and a few pages once a week. With 8,000 shops of about 3 pages that would be about 4,570 a day, more than the gate allows: the round would grow past 7 days, the screens say the real round, and the check of new hosts would get nothing until the list is smaller (estimate). Download: the build sample read 7.1 MB after unpacking for 5 pages, about 1.4 MB a page; at the most the gate allows that is up to about 6 GB a day unpacked (estimate; less on the wire, not measured).

## What was checked in 0.14

| Check | Result |
|---|---|
| All .NET tests of the working folder, 2026-12-12, while these documents were written | **4,217 of 4,218 passed** in one run: valuation 1,031 of 1,031, collectors 1,889 of 1,889, API 1,297 of 1,298. The one failure was `ChanceAlertTests.Switching_on_tells_nothing_that_was_there_before`: the test database dropped the connection while signing in ("An existing connection was forcibly closed"), with about 2 GB of memory free. Run again alone, its class passed 9 of 9. No test of 0.14 failed |
| Web, same day | `npm test` 6,107 of 6,107 in 29 files; `npm run lint` (oxlint, warnings denied) without findings; `npx tsc -b` without errors |
| Web build | `npx vite build` into a temporary folder: the first-load `index-*.js` is 811.62 kB, 243.77 kB with gzip |
| Kept apart | `UsShopTests`: reading 1,000 US items changes none of `shops`, `shop_items`, `shop_prices`, `shop_products`, `finds`, `shop_lists`, `item_disappearances`, `list_rounds`, `price_changes`, `shop_stock`; a US row never gets a `shops` row; `SiteClient` refuses a `shopify-us` source; `SourceDays`, `HealthDashboard` and the troubles of the USA leave US shops out (`DataHealthTests`, `DashboardHealthTests`) |
| Reading rules | `UsShopTests`: every US request carries exactly the name above and `Accept-Language: en`, no cookie, referer or `sec-*` header, while a Georgian request keeps `PersonalPriceReader/1.0`; the never-read list at row and at the door; robots.txt for `GeDealTracker`; 401, 403, 429, 430, a challenge, a redirect to `/password` or a login, a password form where JSON was asked, each never asked again; the lane's wait (10 min or Retry-After), the pause after 3 shops in an hour, the switch-off after 3 days; the day and hour limits with robots.txt counted; one request at a time; paging over days; grams, old price, "from"; condition words; the 90-day delete; picking the next shop with 8,000 made-up shops under 200 ms (median) |
| The list | `UsListTests`: only hosts are stored from a file with e-mails and phones (no `@` anywhere); the offline filter; Shopify's addresses by DNS (fake resolver); the check states from saved answers (Ok, Not in the USA, Not in dollars, Too small, Not Shopify, robots.txt forbids it, Refused with no further request); city and province never stored; the type of a shop; places of a full type; the check within its share and the hour; the monthly refresh |
| Screens and pairs | `UsShowTests` and `UsShowApiTests`: grams to "from the shop", none to "estimate"; LEGO number, maker code and model only as proposals, never Careful; an answer on one item does not pair another of the same number; light kits and display cases never proposed; used and refurbished items never proposed; search by words never pairs; From the USA takes the cheapest landed of the shops said the same. `UsShopApiTests`: the endpoints, the 409 on Read again of a refused shop, the import |
| Migrations | `ShopMigrationTests`: `Version014UsShops` and `Version014UsList` add only what they name, old tables keep their content, `pg_trgm` exists after them, and the way down removes only the US rows |
| Real US shops (build samples, 11 Dec 2026) | Through `UsDoor` with the name `GeDealTracker/0.14`, into test databases `ge_deals_test_*`, never `ge_deals`. First: the 5 shops of the research, robots.txt and one page each, **10 requests, all HTTP 200, no 429 or 430**. Second (21:42 to 21:56): 13 new hosts, **37 requests**: 10 kept (kith.com, cncpts.com, bdgastore.com, extrabutterny.com, undefeated.com, www.lapstoneandhammer.com, www.shoepalace.com, www.allbirds.com, colourpop.com, kyliecosmetics.com), **2 answered 429** after about 18 requests in 2 minutes (sneakerpolitics.com, www.shopmoment.com) and are refused for good, 1 gave no usable answer. In all 18 shops and 47 requests, under the 60 allowed. Results in `%USERPROFILE%\ge-deal-tools\ui014\uslist\sample\` |
| The screens | Every new view in the web mock, light and dark, at 1280 and 390 px, by keyboard; screenshots under `%USERPROFILE%\ge-deal-tools\ui014\` |

## Not proven in 0.14

- **0.14 never ran on `ge_deals`**, and no copy with real data was started in this work. Its screens were seen with made-up data only.
- **Shopify may say no to most of it.** Two build samples (18 shops) prove little: 2 of 13 new shops answered 429 after a short burst at one request per 6 s, before the gap became 15 s. With 3 such answers in an hour the US lane pauses until the next day, so a real day may bring far fewer requests than the limits allow. How many of 8,000 can be read is unknown until it runs.
- **No list of 8,000 shops exists.** The app starts with 5 and needs files from the owner ([where a list can come from](#where-a-list-of-us-shops-can-come-from)). Most US Shopify shops sell fashion, beauty and home; phones, laptops, consoles, tools and cameras will stay thin (estimate).
- **Speed and disk at size were not measured.** The plan's estimates: about 3 million US items, `us_items` 2.5 to 3 GB with indexes, `us_prices` 0.5 to 1 GB in a year, daily dumps of 150 to 300 MB instead of 47 MB; the trigram index build and the first full round were not tried with the about 2 GB of free memory.
- **`pg_trgm` on `ge_deals`**: the migration creates the extension (it ships with this PostgreSQL); it was created only on test databases. If the database user may not create it, the migration fails and `start.ps1` stops after its dump (unverified).
- **Whether page 2 always works** is not sure for every shop; a shop that repeats page 1 is read only for its first 250 products and says so.
- **Pairs rest on your answers.** No barcode: nothing is paired until you say Same. The 0.14 history of US prices starts on the day reading starts, so no screen can say whether a US price is low for the USA.
- **Prices are asking prices without US tax or shipping**; landed prices often carry 2 or 3 estimates. Currency and country are checked by `/meta.json` once and again a month later.
- **The six new tasks** were not counted again in this step; the 23 tasks of 0.12 to 0.13 were not run again.
- **The download a day** is an estimate from 5 pages.

## Where a list of US shops can come from

The app makes no list by itself. Three ways, for the owner to choose ([PLAN_0.14.md, section 6.1](PLAN_0.14.md#61-where-the-candidates-come-from)):

1. **HTTP Archive and CrUX in BigQuery**, in your own Google Cloud account: Shopify home pages ranked by their US popularity; export the host column as a `.csv`. A draft query is in [PLAN_0.14.md, section 17](PLAN_0.14.md#17-what-was-built-differently-uslist-2026-12-11): **not run, table and column names unverified**; check it against the current docs and the cost before you run it.
2. **A list of popular domains** (Tranco or the Majestic Million) given with **Keep only Shopify addresses**: the app looks each host up in the DNS (about 20 a second) and asks only hosts on Shopify's addresses. Global, not US, ranks; misses shops behind other networks.
3. **Any list of shop addresses** you have. Only the host names are kept.

## Upgrade to 0.14

**Not done.** `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. The copy of 0.13**, before `start.ps1`, because it builds over `src\GeDeals.Api\bin` and `web\dist`, which now hold the program of 0.13.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.13"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web" -Force
Copy-Item GeDeals.sln $old
Copy-Item .secrets\appsettings.Local.json "$old\.secrets" -Force
Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse -Force
Copy-Item web\dist "$old\web" -Recurse -Force
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html", "$old\ge_deals.dump"
```
Go on only when the list of the dump is shown, the files are there, and `GeDeals.Api.dll` is of 2026-12-11 (17:14). The daily dump was 47 MB on 12 Dec, so it takes some minutes. The copy has the password of the database, so do not share this folder. Receipts and the Telegram token live outside the program and need no copy.

**3. Start 0.14**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1`. It builds the web app and the backend. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump`; if that fails, it changes nothing and does not start. Then the two migrations of 0.14 (the extension `pg_trgm` and four empty tables), and at start the 5 shops of the research are added to `us_shops` with their `sources` rows (market US). Georgian reading goes on where it stopped. **Nothing is asked of any US shop**: the USA is off, and "Read US shops" is off.

**4. The extension** did not change (1.3). Nothing to do.

**5. Look at**
- the newest `logs\app-*.log`: no error after "The database is saved before it is updated".
- Home, a search, a product page, My list, Dashboards: as in 0.13.
- Settings, Markets: the new part **US shops**, off, with "Switch the USA on first." while the USA is off; the limits in numbers and the name.
- Dashboards, More, Data health, market USA: the block **US shops** with 5 shops and "Requests today 0 of 6,000 allowed"; the eBay and Best Buy part below it as before.

**6. Only when you want US shop prices** (your decision): Settings, Markets, switch the USA on; then US shops, **Read US shops**, read the dialog, **Switch US shops on**. In the first hours watch Data health, USA: the requests of the hour, and any "Refused us" or "Paused until …". Then **Add hosts** with a file. To stop at any time: switch "Read US shops" off.

**If `start.ps1` stops while it builds**, the database is not changed. As long as `backups\daily` has no new `before-update-*.dump`, start the copy of 0.13 on `ge_deals` itself (below, without `createdb`, `pg_restore` and the change of the name).

## Way back to 0.13

The program of 0.13 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read, bought, sold or typed after the upgrade is not in the copy; US shop prices are not either (0.13 has no place for them). The program finds its files from its own folder (the `GeDeals.sln` there), so it serves `program-0.13\web\dist`. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.13"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_013
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_013 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_013, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
It runs while the window is open, on port 5080, with reading on; Ctrl+C stops it. `$old\ge_deals.dump` is the dump of step 2; `backups\daily\before-update-<time>.dump` of the upgrade holds the same. The copy of 0.13 keeps its receipts and Telegram as before (they are outside the database). The code of 0.13 is also in commit a2b9cbc.

## What changed in 0.13

The owner chose seven things: signs that goods sold (always said as "disappeared"), messages on his phone through Telegram, help to sell what he holds, when prices usually move, how past ideas turned out, his own books, and a way to run the app on a server later. Markets stay Georgia and the USA; no new site and no new source is read. What and why: [PLAN_0.13.md](PLAN_0.13.md); what was built differently: its last section. Every screen follows [DESIGN.md](../DESIGN.md). No new npm package; the extension and `scripts\start.ps1`, `stop.ps1` did not change.

| Part | What is new |
|---|---|
| Goods that disappear (`GONE`) | **Dashboards, More, Disappeared** (`/dashboards/gone`): a shop offer that a whole round of its site no longer has is kept as a case with its return (table `item_disappearances`, rounds in `list_rounds`). Only clean cases count: seen appear, noticed within 3 days, list read at least every 3 days, no site trouble, no aggregator (pricechek, ekalata), no rotating list, not seen again within 14 days, not offered again by the shop under another card. Per kind: the share of a cohort that disappeared within 14 or 30 days, the middle number of days, **Goes fast** (≥ 50% in 14 days), **Goes slow** (≤ 10% in 30 days), In between, "Not enough cases: 7 of the 20 needed" (20 goods of 3 shops), or "Too early to say: from <day>". The reasons left out are counted. A block **How fast it disappears** on a product page, and a tag Goes fast / Goes slow on ideas, budget lines and niches. Never "sold": "A shop offer that disappeared may be out of stock or moved". Dashboards now has 4 tabs and More (Disappeared, Data health, USA vs Georgia); Data health is still one click from the Home tile and the data line |
| How ideas turned out (`TRUST`) | **Resell, More, How ideas did** (`/resell/ideas-results`). A new job `Marks` (daily from 07:00, reads no site) writes down chances, budget lines, niche ideas, good prices (at most 200 a day), ideas from the USA (only while the USA is on) and hold-or-sell advice (tables `idea_marks`, `idea_outcomes`), and looks at each again after 7, 30 and 90 days on asking prices: held up, shrank, gone, unknown. Per kind of idea: how many cases, the share held up (from 10 judged cases with a price), the middle change, "Too early to say: from <day>". "Real purchases" shows what you really made, from 5 sales per reason |
| Messages on your phone (`PHONE`) | **Settings, Messages on your phone (Telegram)** (`/settings#phone`), four steps: make your bot with @BotFather, paste the token (**Check and save** calls `getMe` once), **Link my chat** (a one-time link, 5 minutes), **What to send**: price drops of My list and saved searches, good prices and new chances, sites that stopped (one silent line a day at 09:00), the money brief, hold or sell; most 10, 20 or 50 a day. All off at first; only alerts made after the first switch-on are sent, never the old ones. Token and chat in the part `Keys:telegram` of the secrets file, read at every send (no restart). Phone texts never hold seller data, buying prices, break-even, money totals, profit, receipts or keys. Send a test message, Remove Telegram. On a copy every button says "Only in the real app on port 5080." |
| Books (`BOOKS`) | **Resell, More, Books** (`/resell/books`, a year at `/resell/books/<year>`): money in, money out, result on what sold, pieces held; per month bought, item costs, other costs, sold, fees, cost of what sold, result, days held. **Add a cost** (day, kind from a list, amount, a short note). **Receipts** (PDF, JPG, PNG, at most 10 MB) on a purchase or a cost, kept as files in `%USERPROFILE%\ge-deal-tools\receipts` (outside OneDrive), copied by the daily backup into `backups\receipts`, counted by the weekly restore check. Year summary, **Download CSV**. **Your status** (a list) and **limit notes** from 70% of an official limit (VAT 100,000 ₾ in 12 months, micro business 30,000 ₾, small business 500,000 ₾), each with its article, source and "read on 10 Dec 2026", and "We are not tax advisers". **Add as a purchase** from Cost of a US price and a US idea fills the landed parts as cost lines |
| Help me sell (`SELL`) | **Help me sell** on each purchase that is not all sold (`/resell/purchases/<id>/sell`): a suggested asking range from break-even to the current shop price (new) or the used middle (used), each reason with its age and cases, "This is a suggestion, not a forecast."; ad text in English, and Georgian if chosen, from choices (condition, box, warranty, included, city, price can be talked over) and a short note of his own (phone numbers taken out), each with **Copy**; the Georgian second-hand sites for the category with the ads we saw there. The app never posts |
| When prices move (`TIMING`) | **Resell, More, When to buy** opens on **From our prices**; the Geostat view of 0.11 is the second choice (`/resell/when?view=official`). Shop offers started per week with holiday periods, "Lately", "Around holidays", "Month to month", each "Not enough history yet: from <day>" until its rule is met (about 4 Jan for the chart, 8 Feb for Lately, 1 Mar for months, April for holidays). A product page links "When does it move?". Our history only; no Geostat number is mixed in |
| Ready for a server (`SERVER`) | Server mode, off unless `App__Mode=Server` **and** an owner login, a public host, a data folder and no project folder: then a login, HTTPS behind Caddy, files under one data folder. The package in `deploy/` and the guides [SERVER.md](SERVER.md) and [guide/server.md](guide/server.md). Locally nothing changes; on a server only a sign-in page and Sign out in Settings |
| Reading fixes | From [research/reading-check-2026-12-08.md](research/reading-check-2026-12-08.md): zoommer.ge learns its lists from whole addresses; gtlpalace.ge reads goods that each stand in an object of their own; itworks.ge takes the number of a thing from its link; usmobi.ge reads its laptop and tablet lists; liloshop.ge reads the parts of its fashion list; denim.ge reads its lari prices; an explicit empty list is an empty category, not a changed page (gamatech, bellemaison, megamart, glimtrex); a robots.txt up to 500 KiB is read (ebuy.ge, RFC 9309); a character set .NET does not know, such as "utf8", is read as UTF-8 (handcraft.ge); an error of our own is logged with its whole exception. Each with a cut of the kept page as a fixture |
| Fresh data | Data health and Data today count goods **seen in the last 7 days** (`source_days.seen_7d`; 0.12 counted 2 days, which measured the length of the rounds, not their health). Older rows are filled only where it is sure, the rest say "not counted that day" |
| Database | Five migrations, each only adds: `20261210080704_Version013Fresh` (`source_days.seen_7d`), `20261210092427_Version013Gone` (`item_disappearances`, `list_rounds`, and the backfill of the goods gone today), `20261210125705_Version013Marks` (`idea_marks`, `idea_outcomes`), `20261210154539_Version013MarkSeen` (`idea_marks.reference_seen_at`), `20261210193029_Version013Money` (`money_entries`, `receipts`, `flips.sell_facts`). New settings in the jsonb row: `Phone` (all off) and `Books` (status "I don't know") |
| Not changed | Every rule of a verdict, an idea, the budget, niches and landed cost; the US APIs; the extension (1.3); `start.ps1`, `stop.ps1`; the local app has no login and listens on `127.0.0.1:5080` as before |

**The seven new tasks** ([PLAN_0.13.md, section 13](PLAN_0.13.md#13-task-test-after)), counted from Home at 1280 px with made-up data (the mock). A step is one click, one chosen option or one typed field.

| # | Task | Steps | Path |
|---|---|---|---|
| 11 | Which kinds disappear fast from shops | 3 | Dashboards, More, Disappeared |
| 12 | Get a message on the phone when a tracked TV gets cheaper | 7, plus Start in Telegram | Settings, Messages on your phone, paste the token, Check and save, Link my chat (Start on the phone), switch Price drops, Send a test message |
| 13 | What should I ask for a thing I hold, and the ad text | 5 | Resell, My purchases, Help me sell, Condition, Copy |
| 14 | When do laptop prices usually drop | 4 | Resell, More, When to buy, Kind laptops: "Not enough history yet: from …" |
| 15 | Which kinds of idea held up | 3 | Resell, More, How ideas did |
| 16 | What did I earn this year, and am I near a limit | 3 | Resell, More, Books |
| 17 | Add a receipt to a purchase | 4 | Resell, My purchases, Add receipt, choose the file |

These are the step counts of the plan. Only task 13 is recorded as run for this count (by keyboard at 390 px: 5 steps, no request outside the app). The new views were looked at feature by feature in the mock, with screenshots under `%USERPROFILE%\ge-deal-tools\ui013\` (light and dark, 1280 and 390 px); the steps of tasks 11, 12 and 14 to 17 were not counted again here, and the ten tasks of 0.12 were not run again.

## What was checked in 0.13

| Check | Result |
|---|---|
| All .NET tests of the working folder, 2026-12-11, while these documents were written | **All 4,042 pass** (`dotnet test GeDeals.sln -c Release -m:1`, exit 0): 1,015 valuation, 1,768 collectors, 1,259 API, none failed or skipped. 0.12 had 3,721 |
| Web, same day | **All 5,874 web tests pass** (27 files, `npm test`); `npm run lint` (oxlint, warnings denied) and `npx tsc -b` pass. 0.12 had 5,185 in 20 files |
| Web build | `vite build` into a folder of its own (not `web\dist`), then deleted: first load `index-*.js` **794.03 KB** (gzip 238.97 KB). **Over the limit of 750 KB** that 0.12 kept (747.40 KB): see [Not proven in 0.13](#not-proven-in-013) |
| Disappearances | `DisappearanceTests` and `GoneCountTests`: the clean-case rules one by one (seen appear, 3 days to notice, a list read every 6 days gives no case and never "Goes slow", site trouble, aggregator, a rotating list only on lists of 30 or more with a third back, came back within 14 days, relisted), the cohort with its wait of window + 3 + 14 days, the verdicts at 20 cases of 3 shops, the backfill once, delete by cascade |
| How ideas did | `IdeaMarksTests` and `IdeaJudgeTests`: once a day per thing, written again only after 14 days, held / shrank / gone / unknown at 7, 30 and 90 days on prices seen at most 7 days before, the 200 a day cap of good prices, a missed day caught up, a share only from 10 cases with a price |
| Telegram | `TelegramTests` and `PhoneTests`, with **recorded answers only** (a test fails on any request it was not given): the token form before any call, `getMe` refused or unreachable saves nothing, the link only from a private chat with the exact code within 5 minutes, a webhook switched off only from the button, 429 and 403, nothing older than the first switch-on is sent, the sites only as one silent line a day, the phone text of hold or sell holds neither the buying price nor the break-even, the day's limit, the token in no log, answer, row or error, the real secrets file keeps its SHA-256 |
| Books | `BooksTests`, `BookMathTests`, `ReceiptsTests`, `LimitsTests`: the months and the year of the plan's example (result 60 ₾ = real profit 75 ₾ − other costs 15 ₾), planned purchases in no sum, the CSV; a renamed PNG and a file over 10 MB refused, a path in the name cut off, opened as an attachment, a delete with receipts asks first, the backup mirror and "1 receipt file missing"; the notes from 70% and 90%, 12 months in a row, the article and "read on 10 Dec 2026" on each, the VAT source the PDF of the code, "check it again" after 12 months |
| Help me sell | `SellHelperTests` and `SellEndpointTests`: break-even 1,147.37 ₾ rounded up to 1,148 ₾, the range from the shop price seen within 7 days or the used middle of My purchases, no range under break-even, a phone number taken out of the note, the Georgian kind word, the sites of the branch; only `PUT /sell-facts` writes |
| Timing | `TimingTests` and `TimingEndpointTests`: holiday periods joined (1, 2, 7 and 19 Jan are one), "Around holidays" at 1.5 times in 2 of 3, gap weeks, the first days of each statement, no Geostat call |
| Server mode | `ServerModeTests`: the local default unchanged, the start refused for each missing part and where the project folder is, login, cookie, rate limit, forwarded headers, the package files ([SERVER.md](SERVER.md#what-was-checked)) |
| Reading fixes | `ReadingFixTests` with eight kept pages (`tests/GeDeals.Collectors.Tests/Fixtures/reading`), and in `ShopReaderTests`: an unknown character set read as UTF-8, a robots.txt of up to 500 KiB read, an internal error logged with its exception, an empty list that does not stop the proof of the others |
| Migrations | `ShopMigrationTests`: each of the five migrations adds only what it names on a made-up database, and old tables keep their content; the fill of `seen_7d` and the backfill of `Version013Gone` write only the new column and tables |
| Speed on copies | Restored daily dumps, reading off, Release builds on ports 5081 and 5082 ([PLAN_0.13.md, What was built differently](PLAN_0.13.md#what-was-built-differently)): Disappeared 0.28 to 0.37 s with the rounds as the migration seeds them; How ideas did with 91,250 made-up marks median 173 to 275 ms, max 346 ms; When to buy, the biggest kind, median 199 to 223 ms, max 288 ms; job `Marks` writing 15 to 20 s, judging 750 looks 2.4 s. On its first run on real data `Marks` wrote 26 marks |
| The screens | Every new view in the web mock, light and dark, at 1280 and 390 px, by keyboard; screenshots under `%USERPROFILE%\ge-deal-tools\ui013\` |

## Not proven in 0.13

- **0.13 never ran on `ge_deals`.** Its screens were seen with real data only on copies, and not every one: the books, Help me sell and the phone card had no real purchases or token to show (0 purchases today).
- **No Telegram message was ever sent** and no real bot was asked: every test uses recorded answers. The first real link, the first message and Telegram's limits are untried.
- **Disappeared on a full history**: with every good of the period in scope (one earlier round added per list on a copy) the board took 0.8 to 1.5 s, over the 500 ms limit. Today's history is short, so it answers in under 0.4 s; time it again in January. The thresholds (30% rotation, 3 days, 14 days, 20 cases of 3 shops, 50% and 10%) were not yet checked on real numbers: in December almost every kind says "Too early to say" (first verdicts about 9 January).
- **How ideas did** judges its first looks 7 days after the first marks; 30-day looks from about January, 90-day looks from March 2027. Until then the page is mostly "Too early to say".
- **When to buy, From our prices** says "Not enough history yet" for weeks and months. Its query grows with the goods first seen since reading began: time it again after some months. The holiday list ends in 2028.
- **Books**: the limit notes rest only on matsne.gov.ge, read on 10 Dec 2026; rs.ge could not be read. The rows of the month table do not yet link to that month's lines. Server mode keeps receipts under its data folder, but that path was tested only in a test host.
- **Help me sell**: the Georgian text comes from fixed phrases and may read stiffly; check it before you post.
- **Server mode**: nothing was built, rented or deployed; see [SERVER.md, Not proven](SERVER.md#not-proven).
- **The first load of the web app is 794 KB**, over the 750 KB limit of [PLAN_0.12.md](PLAN_0.12.md) (747 KB in 0.12). The new pages load when first opened, but the first chunk still grew. Not fixed in this work.
- **Reading fixes** were tested on the kept pages only. Whether the sites read well again shows in Data health some days after the upgrade.
- **Disappearances before the upgrade are partly lost**: only the goods gone on the upgrade day are backfilled; their earlier returns are unknown.

## Make the Telegram bot and add the token

Optional. Nothing is sent until you do all four steps and switch something on. We never make an account or a bot for you.

1. **Make the bot** (in Telegram, on the phone or the PC): open **@BotFather**, send `/newbot`, give it a name, then a username that ends in `bot` (for example `giorgi_deals_bot`). BotFather answers with a **token** like `123456789:AA…` (digits, a colon, then about 35 letters, digits, `_` or `-`). Official steps: https://core.telegram.org/bots/features#creating-a-new-bot.
2. **Paste the token** in the app: Settings, **Messages on your phone (Telegram)**, step 2, **Check and save**. The app checks its form first, then asks Telegram once (`getMe`). "Token works: @your_bot" means it is saved, in the part `Keys:telegram` of `.secrets\appsettings.Local.json`. No restart is needed. The token is never shown again or sent to the browser. That file is in your OneDrive folder, so the token goes to the cloud too.
3. **Link my chat**: press it, open the link it shows (on the phone or in Telegram Desktop) and press **Start** within 5 minutes. "Linked." The app keeps only the chat number, not your name.
4. **What to send**: switch on what you want, choose the most messages a day (20 at first), then **Send a test message**.

Only the real app on port 5080 can do this; a copy answers "Only in the real app on port 5080.". If the token may have leaked, send `/token` to @BotFather for a new one and paste it again; to stop the bot for good, `/revoke`. **Remove Telegram** in the card removes the token and the chat from this PC. The old way of 0.12 (a part `"Telegram": { "BotToken", "ChatId" }` in the secrets file, read at start) still works; the card then says that there is also a token there.

## Upgrade to 0.13

**Done on 2026-12-11 at 17:14** (`backups\daily\before-update-2026-12-11-171449.dump`; `backups\program-0.12\ge_deals.dump` of 17:13). The text below is as written before. `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. The copy of 0.12**, before `start.ps1`, because it builds over `src\GeDeals.Api\bin` and `web\dist`. `backups\program-0.12` exists since 2026-12-10 11:09 (see [Current state](#current-state)). The first block makes it only if it is missing; the second always adds a fresh dump of the database and checks it.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.12"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
if (-not (Test-Path "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll")) {
  New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web" -Force
  Copy-Item GeDeals.sln $old
  Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse
  Copy-Item web\dist "$old\web" -Recurse
}
Copy-Item .secrets\appsettings.Local.json "$old\.secrets" -Force
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html", "$old\ge_deals.dump"
```
Go on only when the list of the dump is shown, the files are there, and `GeDeals.Api.dll` is of 2026-12-10. The daily dump was 46 MB on 11 Dec, so it takes some minutes. The copy has the password of the database, so do not share this folder.

**3. Start 0.13**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1`. It builds the web app and the backend. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump`; if that fails, it changes nothing and does not start. Then the five migrations of 0.13. `Version013Gone` writes one case for each good that is gone that day (890 on 10 Dec) and seeds `list_rounds` from the lists. Reading goes on where it stopped. Nothing is sent to a phone: Telegram is off until you add it.

**4. The extension** did not change (1.3). Nothing to do.

**5. Look at**
- the newest `logs\app-*.log`: no error after "The database is saved before it is updated". After 07:00 a line "Ideas written down: …" of the job `Marks`.
- Home, a search, a product page (the folded block "How fast it disappears" and the link "When does it move?" under Price over time), My list.
- Dashboards: 4 tabs and **More**; More, **Disappeared** says "Too early to say: from …" and counts the reasons left out. Data health and the Home tile still open; the share is now of 7 days.
- Resell, More: **Books** ("Nothing in the books yet"), **How ideas did** (written down, "Too early to say"), **When to buy** (From our prices first, Official prices second).
- Settings: the card **Messages on your phone (Telegram)**, steps 1 and 2 open, nothing linked.
- The next day: `backups\daily` has the dump of the day. After a receipt is added: `backups\receipts` gets its copy at the next daily backup.
- Some days later: Data health for zoommer.ge, gtlpalace.ge, itworks.ge, usmobi.ge, liloshop.ge, denim.ge, ebuy.ge and handcraft.ge (the reading fixes).

**If `start.ps1` stops while it builds**, the database is not changed. As long as `backups\daily` has no new `before-update-*.dump`, start the copy of 0.12 on `ge_deals` itself (below, without `createdb`, `pg_restore` and the change of the name).

## Way back to 0.12

The program of 0.12 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read, bought, sold or typed after the upgrade is not in the copy. The program finds its files from its own folder (the `GeDeals.sln` there), so it serves `program-0.12\web\dist`. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.12"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_012
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_012 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_012, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
It runs while the window is open, on port 5080, with reading on; Ctrl+C stops it. `$old\ge_deals.dump` is the dump of step 2; `backups\daily\before-update-<time>.dump` of the upgrade holds the same. Things of 0.13 that live outside the database stay where they are and are not used by 0.12: the receipt files in `%USERPROFILE%\ge-deal-tools\receipts` and `backups\receipts`, and a Telegram token in `Keys:telegram` (0.12 reads only the part `Telegram`, so it sends nothing with it).

## What changed in 0.12

The owner asked: "change ui/ux to be easier and intuitive, get best practices and skills for it" and "i want to have some kind of dashboards where i can visually see price changes for products and maybe other dashboards". So 0.12 changes how the app looks and how things are found, and adds six dashboards. It removes no ability: every screen of 0.11 stays, and every old address leads to its new place. No new site, no new source, nothing new is read. What and why: [PLAN_0.12.md](PLAN_0.12.md); what was built differently: its [section 20](PLAN_0.12.md#20-what-was-built-differently); the look: [DESIGN.md](../DESIGN.md); files and tests: [TECHNICAL_SHOPS.md, section 30](TECHNICAL_SHOPS.md#30-version-012). The design skills used: impeccable (critique, audit, polish, DESIGN.md), web interface guidelines, frontend-design (direction: a refinement of the Apple-like look of 0.11, not a new look, because the owner is not a designer and uses it daily), dataviz (forms, colours checked for colour blindness).

| Part | What is new |
|---|---|
| The look (`LOOK`) | A design system written in [DESIGN.md](../DESIGN.md) and kept in code: named type sizes and a radius in `web/src/index.css`, colours as light and dark pairs, a blue and orange pair for direction (never green and red: a drop is good to buy and bad for what you hold), a blue ramp for amounts, five series colours checked for colour blindness; shared parts `TabBar` (with More from 7 tabs), `StatTile`, `Age`, `TooEarly`, `Change`, `FilterRow`, `ChartCard`; a shop keeps its colour when another is hidden. A web test fails on a size or radius outside the tokens. Dashboards, Buy to resell, Settings and second-hand pages load when first opened |
| Menu and Home (`NAV`) | Menu Home, Shops, Second-hand (wide screens only), **Dashboards**, **Resell**, My list; Settings at the foot of the sidebar or as a gear in the header on a phone (bottom bar of 5). One line under the menu: "Data: no new problems" / "Data: 5 new problems". Home is **Today**: four tiles (Price changes found since yesterday, My list, My money, Sites that need a fix), each a link with its age, from one request `/api/dashboards/today`; **Look at these** (from the money brief) in place of the Money brief block; blocks show 3 or 5 rows. Buy to resell has one tab bar: Spend my budget, Ideas, My purchases, Niches, and under More From the USA, When to buy, Costs, Money brief. `/flips` leads to `/resell/purchases`, `/flips?tab=costs` to `/resell/costs` (`#flip-<id>` kept), `/settings/sites?view=health` to `/dashboards/data` |
| Each screen easier (`EASIER`) | The 20 findings of the audit ([research/ui-audit-0.11.md](research/ui-audit-0.11.md)): product page with one main button (Track) and More, Price over time under the price; Spend my budget answers first ("2,000 ₾ · 60 days · Careful · Change"); Settings, Sites grouped (Needs you, Errors, No trouble) with details folded; a shop search with no result offers second-hand first; one Save search dialog with Tell me when where a search is one kind; Check a price takes a typed model and the words of the search; product names carry their model; "Watch this" is "Track new offers"; a short USA dialog; 44 px targets on a phone, 24 px links; written dates next to date fields; no folder path on Save a page; a unique title for every page |
| Product prices (`PRICES`) | **Price over time** on the product page and on Dashboards, Product prices: 7, 30, 90 days or All; condition; the cheapest 5 shops or chosen ones; tiles Cheapest now, Change of the cheapest (₾ and %, since which day), Lowest, Highest; a step line per shop with gaps kept (`gapDays` in the answer); the table per shop and every price we saw. Without a product: My list as a board, 12 small charts a page |
| The market (`MARKET`) | **Biggest changes**: 1, 7, 30 or 90 days, a kind, drops or rises, by % or ₾; the 10 largest drops and rises as bars; a table with between which days; shop offers starting or ending counted apart and hidden at first. **Prices by kind**: a weekly chained index of the same goods per kind, gaps for thin weeks, a table of all kinds for the last full week; until 21 Dec "Too early to say" and changes by kind |
| My money (`MONEY`) | Tied up in goods, result of sales, what waits if pieces sell at your price ("Your number, not a forecast."), sold; the budget choice split into tied up and the rest ("A choice, not cash in hand"); the result as a step line; holdings with days left and tags |
| Data health (`HEALTH`) | Moved from Settings, Sites to Dashboards: share of goods seen in 2 days per day (weighted by goods), a map of sites by days, the worst first, 25 a page, one action each; then the table of 0.10. Filters Needs a fix and To decide (the old Needs you stays for old links). USA: counts and the table per source |
| USA vs Georgia (`USA`) | Every eBay offer paired with a Georgian product, in eBay's order: landed price against the cheapest current Georgian shop, to resell or for own use, every part with its source and "estimate". Nothing stored. With the USA off or no key (the owner today): what is needed, and Cost of a US price |
| Backend | Two jobs that read no site: `Changes` (at once after a start, then every 30 minutes; writes `price_changes`) and `KindIndex` (from Monday 06:00; writes `kind_index_weeks`). Eight `GET` endpoints: `/api/dashboards/today`, `/changes`, `/changes/kinds`, `/kinds`, `/kinds/list`, `/money`, `/health`, `/usa` (the plan said none for the USA; built because `/api/resell/import` sorts by what is left over). `gapDays` on price periods, `afterGap` on My list points. `ShopNames.Display` names products with their model |
| Database | One migration that only adds: `20261209022229_Version012Changes` (tables `price_changes` and `kind_index_weeks`; the keys of `price_changes` cascade, because it is derived from `shop_prices` and can be made again). No index on old tables. No new setting |
| Not changed | Every rule of a verdict, an idea, the budget, niches, landed cost; the reading of sites and the US APIs; the data files of kinds, facts and sites (so the first start sorts and judges nothing again); `scripts\start.ps1`, `stop.ps1`; the extension (1.3). No new npm package |

**The ten tasks before and after** ([PLAN_0.12.md, section 14](PLAN_0.12.md#14-task-test-after); before: the audit of 0.11, [research/ui-audit-0.11.md, section 4](research/ui-audit-0.11.md)). A step is one click, one chosen option or one typed field, counted from Home at 1280 px with made-up data (the mock).

| # | Task | Before (0.11) | After (0.12) | Path in 0.12 | Note |
|---|---|---|---|---|---|
| 1 | What changed in prices since yesterday | 1, not done | 1 | Home tile "Price changes found since yesterday" opens Biggest changes, 1 day | Real data: a 7-day change needs 7 days of history (from 11 Dec) |
| 2 | Find a used iPhone 13 and say if the price is good | 10, not done | 7 | Second-hand, type "iphone 13", Check a price (brand and model filled from the words), Condition, Used, the price, Check a price | Answered on the mock with "Too little to compare" and the cheapest used price of the same model in shops (1,199 ₾) |
| 3 | How the price of one product changed this month across shops | 3, partly | 2 | Search, choose the product: Price over time is under the price, 30 days at first | Change in ₾ and %, lowest, highest and ages are tiles |
| 4 | Which kinds got cheaper this week | 3, not done | 2 | Dashboards, Prices by kind | Mock only. Real data: "Too early to say" until 21 Dec, with changes by kind instead |
| 5 | I have 2,000 lari: what should I buy | 3 | 1 | Resell: Spend my budget, the answer first | |
| 6 | Is it cheaper to bring this laptop from the USA | 5, with a price found by hand | 6 | Search, choose the product, More, Cost of a US price, the US price, Count | Still needs a US price found by hand (no key). One step more than before: Cost of a US price is under More. The plan aimed at 3 |
| 7 | How much money is in goods and what did I earn | 3 | 1 | Home tile My money opens Dashboards, My money | |
| 8 | Is my data fresh, and which site is broken | 3 | 1 | Home tile "Sites that need a fix" opens Data health | Or the data line under the menu |
| 9 | Save a search and be told when the price drops | 5 | 5 (4 with the first choice) | Search "tv", Enter, Save search, Tell me when (starts at "at each new lowest price"), Save | One dialog, not two |
| 10 | Switch on the USA and add a key | 7 | 7 | Settings, the USA switch, Switch the USA on, Sources of the USA and their keys, They allow it, the key, Save and try the key | The dialog is shorter; the steps are the same. The plan aimed at 5 |
| | **Total** | **43; 5 yes, 1 partly, 4 no** | **33** | | |

"After" comes from the task scripts and screenshots of the task test of 2026-12-09 (`ge-deal-tools\ui012\after`, mock data, light and dark, 1280 and 390 px). **They were not run again when these documents were written**: a mock server could not start next to the Vite server on port 5197 (not ours, see [Current state](#current-state)), and that server was left alone. The step counts above were counted again from those scripts, and four screenshots were looked at (tasks 2, 4, 6, 10).

- **Task test and technical review** (2026-12-09): the fixes are listed in [PLAN_0.12.md, section 20.6](PLAN_0.12.md#206-task-test-and-technical-review-2026-12-09-in-the-working-folder-not-running).

## What was checked in 0.12

| Check | Result |
|---|---|
| All .NET tests of the working folder, 2026-12-09, while these documents were written | **All 3,721 pass** (`dotnet test GeDeals.sln -c Release -m:1`, exit 0): 895 valuation, 1,746 collectors, 1,080 API, none failed or skipped. 0.11 had 3,575 |
| Web, same day | **All 5,185 web tests pass** (20 files, `npm test`); `npm run lint` (oxlint, warnings denied) and `npx tsc -b` pass. 0.11 had 4,323 |
| Web build | `vite build` into a folder of its own (not `web\dist`), then deleted: first load `index-*.js` **747.40 KB** (gzip 225.87 KB), limit 750 KB; Recharts loads apart (418.27 KB), the Dashboards page 55.45 KB |
| The look | `look.test.tsx`: no size or radius outside the tokens is left in `web/src`. `ContractTests` compares the answers of the API with `web/src/api/types.ts` |
| Old addresses | Web tests: `/flips`, `/flips?tab=costs`, `/flips#flip-3` and `/settings/sites?view=health` lead to their new places with the query and hash kept |
| Speed on real data | Data health only: the daily dump of 9 Dec in `ge_deals_copy` on port 5081, 5 tries each: median 0.17 to 0.18 s, none over 0.43 s ([PLAN_0.12.md, section 20](PLAN_0.12.md#20-what-was-built-differently), 7.5). The other dashboards and the two jobs were not timed on real data |
| Ten owner tasks | See the table above: 43 steps before, 33 after, on made-up data |
| Migration | `Version012Changes` only adds two tables (`ShopMigrationTests`); never run on `ge_deals` |

## Not proven in 0.12

- **0.12 never ran on `ge_deals`.** Apart from the Data health timing on a copy (above), all checks used the made-up data of the web tests and the test databases of the backend. The screens were never seen with real data.
- **Speed**: Home tiles, Product prices, Biggest changes, Prices by kind, My money and USA vs Georgia, and the jobs `Changes` and `KindIndex`, were not timed on real data (limit: median under 300 ms, none over 500 ms).
- **Home height**: 3,572 px at 1280 with 3 rows a block (measured during NAV), not the 2,500 px of the plan. Decision 5 of [PLAN_0.12.md, 18.1](PLAN_0.12.md#181-decisions-for-the-owner) is open.
- **Two tasks missed their target**: task 6 (USA laptop) takes 6 steps, not 3, and task 10 (USA key) 7, not 5. Second-hand has no link on the Shops page, so on a phone it is reached from Home, a search suggestion, or a shop search with no result ([PLAN_0.12.md, 20.0](PLAN_0.12.md#200-design-system-menu-and-easier-screens-look-nav-easier-2026-12-09-in-the-working-folder-not-running)).
- **The task test was not run again** when these documents were written (see the note under the task table).
- **The `KindIndex` job is first written on Monday 14 December** (the week of 7 to 13 Dec), at its first chance after 06:00. On that day, look in the newest `logs\app-*.log` for the line of `KindIndex` and at Dashboards, Prices by kind: the table of all kinds should show the week of 7 Dec. Its first change (a link) comes on 21 December.
- The time of the `Changes` job and of Biggest changes on 0.9 GB of data was not measured. The two requests of that page now share one load while it runs.
- The first load of the web app is 747 KB (limit 750 KB), measured on 2026-12-09.

## Upgrade to 0.12

**Done on 2026-12-10 at 11:08** (`backups\daily\before-update-2026-12-10-110830.dump`; `backups\program-0.12` made at 11:09). The steps as they were written before:

**Not done.** `<user>` and the password are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Copy 0.11.** Done on 2026-12-09: `backups\program-0.11` (see [Current state](#current-state)). Add the secrets file:
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.11"
New-Item -ItemType Directory "$old\.secrets" -Force
Copy-Item .secrets\appsettings.Local.json "$old\.secrets"
```
If the app ran again after 2026-12-09 21:34, make the dump again first (`pg_dump`, as in [Upgrade to 0.11](#upgrade-to-011), step 2, into `$old\ge_deals.dump`).

**2. Start 0.12**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1`. It builds the web app and the backend, saves `backups\daily\before-update-<time>.dump`, then adds the migration `Version012Changes`. Reading goes on where it stopped.

**3. Look at**
- the newest `logs\app-*.log`: no error after "The database is saved before it is updated", and a line of the job `Changes` after the next round.
- Home, Shops, a search, a product page (Price over time), My list, Buy to resell.
- Dashboards: each of the six tabs opens; Data health and Settings, Data today give the same first day of history.
- On Monday 14 December: [Not proven in 0.12](#not-proven-in-012).

## Way back to 0.11

The program of 0.11 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read after the upgrade is not in the copy. The program finds its files from its own folder (the `GeDeals.sln` there), so it serves `program-0.11\web\dist`, which does not exist yet: the commands below copy `web\dist` of the working folder there. Those are the screens of 0.12 (the web app of 0.11 is lost, see [Current state](#current-state)): old pages work, new pages say they could not load. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.11"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
if (-not (Test-Path "$old\web\dist")) { New-Item -ItemType Directory "$old\web" -Force; Copy-Item web\dist "$old\web" -Recurse }
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_011
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_011 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_011, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
Before the upgrade the same program can use `ge_deals` itself: skip `createdb`, `pg_restore` and the change of the name. It runs while the window is open, on port 5080, with reading on; Ctrl+C stops it.

## What changed in 0.11

The owner asked: "I want to extend it to foreign (USA) market like ebay amazon etc. so u can choose which markets to get info and to be able just like we are doing in georgia note that above 300 lari we need to pay taxes and transportation fees also. scan usa market get list of data source and implement that also". So 0.11 adds a second market beside Georgia, read only through official APIs with the owner's own keys, and shows every US price also as a landed price in lari in Tbilisi. Georgia works as before. Plan: [PLAN_0.11.md](PLAN_0.11.md). The scan of 34 US sources: [research/usa-sources.md](research/usa-sources.md).

| Part | What is new |
|---|---|
| Markets and US sources (`MARKETS`) | Settings, **Markets**: Georgia (on) and the USA (off), each with a switch; more markets can be added as rows of `markets.json`. Switching the USA on the first time asks for the forwarder. Switching Georgia off stops every Georgian site and shop (the dollar rate, Geostat and NHTSA are still read). Two US sources, **eBay** (Browse API) and **Best Buy** (Products API), each a card in Settings, Sites, market USA, with its access type, its steps to get a key, calls of the day, and the order: rules, eBay's approval, robots.txt, key, switch. Keys only in `.secrets\appsettings.Local.json`, part `Keys`; never on a copy. **What to look for in the USA** (Settings, Markets): nothing is read there unless it is on this list: products of My list and of the Georgian ideas (0, 25, 50 or 100, default 50), a kind with a brand, a product ("Look in the USA" on its page), or words |
| Landed cost (`LANDED`) | Every US price also as **landed in Tbilisi**, in lari, part by part: item, US sales tax, US shipping, freight by real or volume weight, insurance, handling, duty, VAT, state fee, clearance, at the National Bank rate with its day. Each part says where it comes from (official, the source, your setting, the forwarder) and whether it is an estimate. "To resell" counts duty, VAT and fees also below 300 ₾ (Tax Code Art. 9 and 199); "For your own use" uses the 300 ₾ and 30 kg limit. **Import costs** (Settings): forwarder (USA2Georgia, Camex, Gflex, Getit, another), its US state, US shipping when the shop does not say, insurance, weight and box per kind, which taxes to show, and "How we count" with every rule, its source and day. **Cost of a US price**: type a dollar price you saw yourself, choose kind and weight, and get both breakdowns; no source, no key, nothing read or stored |
| eBay and Best Buy (`USAPI`) | A lane of its own reads the due lines of "What to look for", one call at a time per source, within the day's calls (eBay 400 of its 5,000, Best Buy 300 of its 50,000, each changeable from a list), 3 seconds apart. eBay: fixed prices of items in the USA, no auctions, in eBay's own order, with shipping to the forwarder's ZIP. Best Buy: UPC, model number, weight and size; games, music and movies dropped. Offers are **short copies** in `abroad_offers`: eBay shown 6 hours and deleted after 24, Best Buy shown 24 hours and deleted after 48, as their licences ask. No seller data is read out of an answer. The daily dumps keep the table, never its rows |
| US prices next to Georgian ones (`PAIRS`) | A block **In the USA** on a product page and under search results (only while the USA is on): at most 5 offers of each source, each with dollar price, age, landed to resell and for own use, and a link to the offer. Best Buy pairs only by codes a shop prints (UPC = barcode, maker and model number); eBay offers are only proposed. A fourth tab in Settings, Sites, Not sorted: **Same in the USA?**, with Same, Not the same, Skip. Only new offers pair with new products. US version notes per kind (eSIM, 110 V, US keyboard) |
| Buy in the USA, sell in Georgia (`IMPORT`) | A tab **From the USA** in Buy to resell: eBay offers paired with a Georgian product, the landed cost to resell as buying price, the cheapest current Georgian shop as the most it can sell for, the arrival day, "for" and "against". **Include the USA** in Spend my budget (each line one parcel; a line that arrives later than 7 days before the sell-by day is not placed). Niche sign **I**, "Cheaper to bring from the USA" (Normal and Open only). Careful has no ideas from the USA in 0.11, and says so |
| Data health of the USA (`USHEALTH`) | A USA line in Data today (sources read, offers held and shown, deleted today, calls, pairs, dollar rate age, the forwarder's tariff day). Settings, Sites, market USA, view Data health: one row per source with its key, rules, calls, lines due, offers and one action |
| Database | Five migrations, each only adds: `20261207095106_Version011Markets` (`sources.market`, `key_error`, `key_worked_at`; table `abroad_searches`), `20261207181056_Version011Offers` (`abroad_offers`), `20261207201825_Version011Pairs` (`market_pairs`), `20261208043205_Version011Health` (`sources.offers_deleted`, `offers_deleted_on`), `20261208080231_Version011Barcode` (an index on `shop_items.barcode`). Two new rows in `sources`: `ebay-us` and `bestbuy`, both off. New settings in the jsonb row (`Markets`, `AbroadIdeaProducts`, `Approvals`, `Import`): old settings read as Georgia alone and the import defaults |
| Not changed | Georgian lists, verdicts, ideas, the budget without "Include the USA", niches without sign I, `finds`: the same. `shop-kinds.json`, `shop-models.json`, `shop-facts.json` and `shop-sites.json` did not change, so the first start sorts and judges nothing again. No Georgian site is switched on. `scripts\start.ps1`, `stop.ps1`, the extension (1.3) |

What was built differently from the plan: [PLAN_0.11.md, section 19](PLAN_0.11.md#19-what-was-built-differently).

## What was checked in 0.11

| Check | Result |
|---|---|
| All tests of the working folder, 2026-12-08, while these documents were written | **All 3,575 .NET tests pass** (`dotnet test GeDeals.sln -c Release -m:1`, exit 0): 869 valuation, 1,727 collectors, 979 API, none failed or skipped. 0.10 had 3,311 |
| Web | **All 4,323 web tests pass** (15 files, `npm test`); `npm run lint` and `npx tsc -b` pass. 0.10 had 3,857 |
| Landed cost | `LandedCostTests` (pure): a LEGO set at 49.99 $ with free shipping, 1.0 kg, USA2Georgia, rate 2.5902: **243.18 ₾ to resell, 157.25 ₾ for own use**; a phone at 629 $: 2,006.29 ₾ for both uses; 300.00 ₾ is free for own use, 300.01 ₾ is not; 30.1 kg is not; VAT of parcels counted from 1 Jan 2028; state fee bands 20, 100, 300 ₾; Camex charges volume only above 10 kg and never for clothing and shoes; arrival from Monday 7 Dec with USA2Georgia about 4 Jan 2027 (1 Jan a holiday); no text says "split", "save" or "tax free" for resale. `ImportRulesTests`: "Cost of a US price" gives the same 243.18 and 157.25 ₾ with no source on and no key, reads nothing and changes no row |
| Keys | `KeysTests`: the real `.secrets\appsettings.Local.json` has the same SHA-256 before and after every key request of the tests; a copy saves no key (409); no answer, log line or stop reason holds the key; a key is saved only after the rules (and for eBay the approval); saving makes exactly one counted call and leaves the source off |
| Georgia unchanged | `AbroadPairTests`: with US offers, the Georgian lines, verdicts and `finds` rows of a product are the same; `MarketsTests`: with Georgia off no Georgian site is read, and on again it is |
| Backups | `StartTests.Backups_keep_no_offer_abroad`: a daily dump restored into a scratch database has `abroad_offers` with 0 rows and all `sources` rows |
| Migrations of 0.11 | `ShopMigrationTests` on a made-up database: `Version011Markets`, `Offers`, `Pairs` and `Health` add only what they name, and all old tables have the same content after `Up` and after `Down`. `Version011Barcode` (one index) has no test of its own; the whole suite runs on it |
| Live state, 2026-12-08 | GET on port 5080 (0.10): the numbers in [Current state](#current-state). No US site or API was asked in this step. The official pages behind the rules were read on 2026-12-07 ([research/usa-sources.md](research/usa-sources.md), [research/usa-import-costs.md](research/usa-import-costs.md)) |

## Not proven in 0.11

- **No US source was ever asked with a key.** Every answer of eBay and Best Buy in the tests is made up from their official documents (`tests/GeDeals.Collectors.Tests/Fixtures/ebay-us-token.json`, `ebay-us-search.json`, `bestbuy-products.json`). The exact `X-EBAY-C-ENDUSERCTX` value, eBay's shipping to the forwarder's ZIP, Best Buy's 403 for a used day and the robots.txt of `api.bestbuy.com` (403 to a plain request on 2026-12-07) are from documents and one plain request, not from a call with a key. **No US price was ever seen**; every dollar price in the documents is made up and says so.
- **The owner may get no key.** Best Buy gives no key to free e-mail addresses (Gmail, Yahoo); whether an address on his own domain is enough is unverified. eBay's production Buy APIs need an approval through the eBay Partner Network, judged "based on the proposed business model". Without a key the In the USA blocks, From the USA, sign I and "Include the USA" stay empty; "Cost of a US price" still works.
- **Nothing of 0.11 ran on the real database or on a copy of it.** The look at real data on a copy on port 5081 (PLAN_0.11.md, section 12, Part 4) was not done: no `ge_deals_copy`, no `.artifacts\copy`. So the five migrations never ran on a copy of `ge_deals`, how many lines "What to look for in the USA" makes from the real ideas was not counted, and landed costs were not looked at next to real Georgian ideas. The first start was not timed; it should be short, because no data file of kinds or facts changed (an index on `shop_items.barcode`, about 270,000 rows, is the largest step).
- **The cost rules are an estimate, not a customs decision.** Duty is checked only for phones, computers and tablets, clothing, shampoo and deodorant; every other kind counts 12% and says "not checked". The state fee of a parcel up to 300 ₾ declared for resale (20 ₾) was not found and is an estimate. The summing of parcels "of the same shop on the same flight" is the forwarders' word. What applies to parcels after 1 Jan 2028 is not settled. Default weights per kind are our guesses. Forwarder tariffs are of 2026-12-07; USA2Georgia does not publish its volume divisor (6,000 counted); Camex shows 8.95 and 8.35 $ per kg on one page (8.95 counted).
- **eBay's display rules for this app are not answered.** Whether the In the USA line counts as a "View Item page", and whether ranking ideas that use an eBay offer counts as sorting eBay items, waits for eBay or the Partner Network (PLAN_0.11.md, 15.1, question 4). eBay offers are shown in eBay's order. eBay's shipping is always asked for the ZIP of USA2Georgia (19726, Delaware), also when another forwarder is chosen.
- **Best Buy's licence** may be read otherwise by Best Buy (PLAN_0.11.md, 15.2). Its offers are only shown, never used for ideas, the budget, niches or proposed pairs.
- **Pairs and speed**: "Same in the USA?" was timed only in the test database (worst case 800 offers in about 4 s). How many proposed pairs are really one product is unknown. Very few Georgian products have a US barcode (510 of 17,801 with a barcode on 2026-12-07, no phone), so most pairs will need the owner's answer.
- **The screens were tried only with made-up data** (the web tests and the mock of `npm run dev:mock`). No real US offer was ever on a screen.
- **Saving a key writes the secrets file again.** Its other parts stay, but comments in the file are lost and it is written as indented JSON (`KeyStore`). The file is in OneDrive.
- `docs/TECHNICAL_SHOPS.md` has no section 29 for 0.11; PLAN_0.11.md, section 19 is the record of what was built differently. `CLAUDE.md` still says "Foreign sources are a later phase".
- All of [Not proven in 0.10](#not-proven-in-010) that is still open: 0.10 runs since 2026-12-07, but its repair, kinds, Update now and "Same product?" were not looked at with the owner on real data in this work.

## Keys you must get, and how

The app never makes an account and never reads a US site without an official API and your own key. In the app the order is fixed: **switch the USA on** (Settings, Markets), then on the card of the source (Settings, Sites, market USA, or "Sources of the USA and their keys" under Markets): **Read its rules**, for eBay **its approval**, an answer about **robots.txt** if the card asks, then **Your key** and **Save and try the key**, then the source's **switch**. Each step appears only after the one before it. The key goes only into `.secrets\appsettings.Local.json`, part `Keys`, and is not shown again. The keys of these two APIs can read prices only, not buy or pay; you can delete a key at the source at any time, or with **Remove the key** on the card (the source is then switched off).

| | Best Buy | eBay |
|---|---|---|
| What you need | An e-mail address of a company or of your own domain. Best Buy gives no key to free addresses such as Gmail or Yahoo (its developer blog, 2016); whether your own domain is enough is unverified | A free eBay developer account with your own e-mail, and **eBay's approval** of production access to its Buy APIs through the eBay Partner Network. eBay says these APIs are "intended for eBay partners only" and "require an additional license"; "Acceptance of applications is based on the proposed business model". There is no guarantee |
| Outside the app | 1. developer.bestbuy.com, "Get API key", sign up. 2. Open Best Buy's mail, activate the key, copy it | 1. developer.ebay.com, make the account. 2. "Application Keysets": create the **Production** keyset, copy the **App ID** and the **Cert ID**. 3. "Notifications" beside the App ID, Marketplace Account Deletion: switch "Not persisting eBay data" on, confirm, choose the reason, Submit (eBay turns the keyset on only after this choice; whether eBay takes 24-hour copies as "not persisting" is unverified). 4. Apply through the eBay Partner Network and wait. A keyset that answers is no approval |
| In the app | 3. Read developer.bestbuy.com/legal (link on the card), answer "Read its rules". 4. Paste the key, **Save and try the key**: one call. If the card asks "May Best Buy's API be read without a robots.txt?" (api.bestbuy.com gave its robots.txt only to programs with a key on 2026-12-07; the app never sends your key for it), answer, then **Try the key**. 5. Switch Best Buy on | 5. Approval: choose "eBay approved my Buy API production access" and its day. 6. Read the API License Agreement and the Buy APIs Requirements (links), answer "Read its rules". 7. Paste App ID and Cert ID, **Save and try the key**: one token request and one search. 8. Switch eBay on |
| What it gives | Offers shown on product pages and in search, with "Data from Best Buy"; never in ideas, the budget, niches or proposed pairs (its licence allows the copy only to display it) | Offers on product pages and in search, "Same in the USA?", From the USA, "Include the USA" and sign I |
| Its limit, and the app's default | 50,000 calls a day, 5 a second; the app uses at most 300 a day (100, 300, 1,000, 5,000) | 5,000 calls a day; the app uses at most 400 a day (200, 400, 1,000, 2,500, 4,500), plus the token once in 2 hours |

A wrong key: "Best Buy refused your key" or "eBay refused your key: invalid_client", and the source stops until you save a new key. Best Buy answers 403 both for a wrong key and for a day whose calls are used; the card names both. Then fill **What to look for in the USA** (Settings, Markets). Without any key: Settings, Markets, **Import costs**, "Cost of a US price".

## Decide (0.11)

The plan asked the owner seven questions before building (PLAN_0.11.md, 15.1). They were not answered in this work; 0.11 was built with the plan's choices. Each can be changed later:

1. **Your forwarder.** USA2Georgia is the default only because it publishes the most rules. Choose yours in Import costs.
2. **Resale is taxed in full** in every resale number, also below 300 ₾ (Tax Code Art. 9, 199). "For your own use" is a second line.
3. **eBay's Partner Network**: apply or not. When you apply, ask whether the app's In the USA line needs the "View Item page" rules, and whether ranking ideas with an eBay offer is "sorting". If the answer is no, eBay leaves ideas, the budget and sign I.
4. **Keys in OneDrive**: the secrets file is in the OneDrive folder, so a key goes to the cloud with it. Keep it so, or move the project folder out of OneDrive first.
5. **Best Buy only to display**, as built, or ask Best Buy whether ideas from its short copies are allowed.
6. Approve 0.11 after a look at it. `CLAUDE.md` still says "No code until the user approves the product doc" and "Foreign sources are a later phase".

## Upgrade to 0.11

**Not done.** The steps, as for 0.10: `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. Copy the database and the program of 0.10**, before `start.ps1`, because it builds over `src\GeDeals.Api\bin` and `web\dist`. There is no other copy of the built program of 0.10 (its code is commit 253e766). The same as `backups\program-0.9`.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.10"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web"
Copy-Item GeDeals.sln $old
Copy-Item .secrets\appsettings.Local.json "$old\.secrets"
Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse
Copy-Item web\dist "$old\web" -Recurse
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html"
```
Go on only when the list of the dump is shown and the files are there, and `GeDeals.Api.dll` is of 2026-12-07. The database was 0.90 GB on 2026-12-08 (the daily dump 40 MB), so it takes some minutes. The copy has the password of the database (and, later, no key: none is set yet), so do not share this folder.

**3. Start 0.11**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1`. It builds the web app and the backend. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump`; if that fails, it changes nothing and does not start. Then the five migrations of 0.11, and two new sources, `ebay-us` and `bestbuy`, both off. There is no repair, and no job sorts or judges all goods again. Reading of Georgia goes on where it stopped. The USA stays off until you switch it on.

**4. The extension** did not change (1.3). Nothing to do.

**5. Look at**
- the newest `logs\app-*.log`: no error after "The database is saved before it is updated".
- Home, a search, a product page, Buy to resell, Budget and Niches: as before, with the USA off.
- Settings, **Markets**: Georgia on, the USA off. Switch the USA on: the dialog "Read the USA?" asks for your forwarder. Settings, Sites, market USA: eBay and Best Buy, each "Read its rules first", nothing read.
- A LEGO product page: **Cost of a US price** with 49.99 $, free shipping: the breakdown, to resell about 243 ₾ and for own use about 157 ₾ at a rate near 2.59 (the exact sum follows the rate of the day).
- Settings, Markets, **Import costs** and **How we count**.
- With a key ([Keys you must get](#keys-you-must-get-and-how)): the key test says "Your key works. 1 call used.", the source is still off until you switch it on. Then a product page: **Look in the USA**, and after its next reading the block In the USA. The next daily dump holds no row of `abroad_offers`.
- Settings, Data: the USA line of Data today, once the USA is on.

**If `start.ps1` stops while it builds**, the database is not changed. As long as `backups\daily` has no new `before-update-*.dump`, the program of 0.10 can use `ge_deals` itself: [start 0.10 again](#start-010-again-before-the-upgrade).

## Start 0.10 again before the upgrade

Only while the owner has not upgraded. **Not tried.** In PowerShell, in the project folder:
```powershell
$tools = "$env:USERPROFILE\ge-deal-tools"
& "$tools\postgres\pgsql\bin\pg_isready.exe" -h 127.0.0.1 -p 5433      # if it does not say "accepting connections":
& "$tools\postgres\pgsql\bin\pg_ctl.exe" -D "$tools\pgdata" -l "$tools\postgres.log" -w start
```
Then step 2 of the upgrade, if `backups\program-0.10` does not exist yet. `src\GeDeals.Api\bin\Release` and `web\dist` hold 0.10 as long as nobody ran `start.ps1` or `npm run build`. Then:
```powershell
$env:DOTNET_ROOT = "$tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$tools\backups\program-0.10\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
The secrets file there still names `ge_deals`, so this is the same database, with reading on. The app runs as long as the window is open. `scripts\stop.ps1` does not find it: Ctrl+C stops it.

## Way back to 0.10

The program of 0.10 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read after the upgrade is not in the copy; US offers are short copies anyway and are never in a dump. Prices can be saved by hand before: `http://127.0.0.1:5080/api/export/shop_prices.csv?from=<first day>&to=<today>`. Plans, purchases, the answers of "Same product?", "Same in the USA?" and the lines of "What to look for in the USA" have no export: write down those made after the upgrade. Keys stay in the secrets file of the project folder; the copy in `program-0.10` has none. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.10"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_010
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_010 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_010, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
It runs while the window is open, on port 5080, with reading on. To make it the program of `start.ps1` again, the working folder must hold 0.10: its code is commit 253e766 (ask before any git command that changes the folder: 0.11 is not committed).

## What changed in 0.10

The owner asked: "lets stay in georgia for now and focus on data gathering, source of our app will be our own db but with flexibility for real update. for now it is in this pc but dont worry we will move on next stage later not right now". So 0.10 adds no site abroad, no import cost, no cloud, no server and no account. It makes our own database more complete, more correct and fresher, keeps its history safe, and lets the owner ask for a fresh read now. Every screen still answers from the database, with the age of its data. Plan: [PLAN_0.10.md](PLAN_0.10.md).

| Part | What is new |
|---|---|
| Broken sites back (`SITES`) | A list that moved for good (301 or 308) on the same site is read at its new address, and the address is kept; a list sent to the home page or to another list closes only when it happens again on a later day. A list sent to another site waits with "Leave it out" or "Read it again". A temporary redirect (302, 307) is read as an empty page and closes nothing. A robots.txt that is a web page asks the owner "Read it without a robots.txt?" (littentree, ebuy, momitane). The page that failed is kept for 7 days, without phones and e-mail addresses, in `%USERPROFILE%\ge-deal-tools\failed-pages`, so a reader can be fixed without asking the site again. A site whose pages changed says how long its prices stay current. Reader fixed: protools.ge only |
| Wrong data put right (`RIGHT`) | A title with a battery share and a cycle count above 0 is used. Once at the first start (`ShopRepair010`): items that the rules read as used but that are stored as new become used, with their price periods (breezy.ge, the "Battery … Cycle" iPhones of gadget.ge; about 100 on 2026-12-06), and twins from two reading paths are left out (about 26). A price 100 times above or below the middle of its kind says "Check it first" and is never the cheapest or an idea (not in rest kinds such as "other"). A shop's old price that cannot be believed is shown nowhere. A sold-out product says since when, or "Sold out when we first saw it on …". An ad of a stopped site not seen for 3 days says so and is not counted |
| The product before its accessories (`KINDS`) | Hubs, cases, drives and earbuds leave the kinds of laptops, phones and consoles, with a price limit per device kind so that a real laptop with "SSD" in its title stays a laptop. A device list gives no device to something for it. In "Best first", a price far too cheap for its kind goes last. New tab "Title and site disagree" in Settings, Sites, Not sorted, with Right, The site was right, another kind, and Undo. "car tyres" and "პლეისთეიშენი" find their kinds. No rule "the title beats the category" for other groups: it moved too many real goods, so the Nutella cake stays in Plants until the owner chooses its kind |
| Update now (`NOW`) | One button on a product, above a search, and on the card of a shop site (all lists or one kind). First an estimate per shop (pages, time, or why not now), then each shop says "Reading…", "Same price." or "New price: …". It uses only the pages of the site's day and its pause; until 20:00 the round leaves 1/20 of each site's pages for updates (none for a site with fewer than 20 pages a day). Every price says its age ("seen 3 minutes ago", "seen today at 01:12", "seen 5 days ago") |
| Data health (`HEALTH`) | One line for the whole database on Settings, Data and in a Home block "Data today" (hidden at first). A view Data health in Settings, Sites: per site goods, seen in 2 days, round days, stock unknown, new and gone since yesterday (from 06:00), and one action. A checked restore of the newest daily dump into a scratch database, every Sunday at 05:00 and on a button. An optional second copy of the dumps on another drive chosen from a list |
| A copy beside the app | Settings `App:Port` and `App:Database`. A copy on port 5081 with its own database, program and web files ([README](../README.md#run-a-copy-beside-the-app)). It reads no site and sends no Telegram message. The app refuses to start with `ge_deals` on any port but 5080. The real app stays on 5080 |
| Same product? (`SAME`) | Model keys for new phones, tablets, smart watches and consoles ("Apple iPhone 15, 128 GB"). A third tab of Not sorted, "Same product?", 30 pairs a page: both titles, shops, prices and sizes, with Same, Not the same (never again) and Skip (7 days). Nothing is joined by a guess. A product page shows each shop's own title and says when the Careful budget does not count a shop |
| Extension 1.3 | It knows the words for a price far from its kind. Still port 5080. No copy of 1.2 was kept, so no other change can be ruled out by comparing |
| Database | Six migrations, each only adds: `20261206115645_Version010Sites`, `20261206183000_Version010Right`, `20261206183530_Version010Kinds`, `20261206214401_Version010Now`, `20261207002153_Version010Health`, `20261207021700_Version010Same` |
| Not changed | No site is switched on by the app: the 23 sites that wait for their rules (the tyre sites moedani and autospot among them), the 11 Shopify sites of D1 and the stopped ones stay as they are. Nothing is read abroad. `scripts\start.ps1`, `stop.ps1` and the list of shop sites (`shop-sites.json`, only the row of protools.ge changed) |

What was built differently from the plan: [PLAN_0.10.md, section 18](PLAN_0.10.md#18-what-was-built-differently) in short, with the details in each part (4.7, 5.6, 6.6, 7.7, 8.7, 9.6, 17), and [TECHNICAL_SHOPS.md, section 28](TECHNICAL_SHOPS.md#28-version-010) with the files, tests and counts.

## What was checked in 0.10

| Check | Result |
|---|---|
| All tests of the working folder, 2026-12-07, while these documents were written | One full Release run (`dotnet test GeDeals.sln -c Release -m:1`, 09:10 to 09:27): 3,310 of 3,311 .NET tests pass (799 valuation, 1,693 collectors, 818 of 819 API). The one that failed, `StartTests.A_copy_on_another_port_reads_no_site_unless_it_is_told_to`, found the daily dump still being written (`.dump.tmp`): it waits only until two files exist, and the counts file comes first. Run alone 3 times afterwards, it passed each time: a race of the test under load, not fixed (no code was changed in this step). Web: all 3,857 tests pass (`npm test`, 10 files), `npm run lint` and `npx tsc -b` pass. 0.9 had 3,020 .NET and 3,578 web tests |
| Migrations of 0.10 | `ShopMigrationTests` on a made-up database: for `Version010Sites`, `Right`, `Kinds`, `Health` and `Same`, all old tables have the same content after the upgrade and after the way back (`Down`). `Version010Now` has no test of its own; the whole suite runs on it |
| Kinds on real data, 2026-12-07 | All 221,271 stored goods, exported read-only and sorted again with the rules of 0.10 (`scripts/measure-kinds`, not the running app): 1,505 goods change kind, 499 of them into another top group. Looked at by eye, 50 moves per site with more than 2% moving: at most 7 of 50 wrong (kamerebi.ge). Phones with case, cover, hub or adapter in the title: 118 → 0. Laptops under 30 ₾: 103 → 8. [TECHNICAL_SHOPS.md, 28.3](TECHNICAL_SHOPS.md#283-kinds-the-product-before-its-accessories) |
| Prices far from their kind, 2026-12-06 | The rule written in SQL (not the C# code), read-only on `ge_deals`: 357 of 179,438 judged items (0.2%) are flagged; in 50 looked at, 8 were real goods at real prices. [TECHNICAL_SHOPS.md, 28.1](TECHNICAL_SHOPS.md#281-right-prices-far-from-their-kind-measured) |
| Used stored as new, 2026-12-06 | Read-only `psql`: 100 items (breezy 82, gadget.ge 18), none sharing a product with another item |
| Built program of 0.9, 2026-12-07 | `src\GeDeals.Api\bin\Release` and `web\dist` are of 2026-12-06 12:03, no file in them is newer. So step 2 of the upgrade copies 0.9 |
| Live state, 2026-12-07 | GET `/api/sources`: the errors that 0.10 is for are still there: 7 redirects (zoommer, ispace, gn, mydepo, cosmetics, shop.glimtrex, iptech), 3 "robots.txt: It is no list of rules" (littentree, ebuy, momitane), 12 pages changed, and 3 HTTP 302 (happyday, safesept, pmcgroup) |

## Not proven in 0.10

- **Nothing of 0.10 ran against the real database or the real server, and not on a copy either.** The look at real data on a copy on port 5081 (PLAN_0.10.md, section 12, Part 4) was not done: there is no `backups\daily\ge_deals_copy`. No record says that the migrations or the repair ran on a copy of `ge_deals`. The copy beside the app was only started in tests.
- **The first start was not timed.** Besides the migrations and the repair, the first day sorts every stored good again and writes its device key (`shop-kinds.json` and `shop-models.json` changed, so the job "Facts" runs over all goods), and judges every product again and writes all finds again (finds version 3). With about 250,000 goods this may take long and use much memory. `ShopSpeedTests` (also for "Same product?") was not run.
- **No reader of 0.10 asked a real site.** That zoommer, ispace, mydepo, iptech and gn come back with the redirects is expected, not seen. Whether happyday, safesept and pmcgroup send their 302 to their own site is unknown. Of the 13 sites whose pages changed, only protools.ge is fixed, from a saved page.
- **Update now never read a real page.** It reads the list page where an item was last seen, and 0.10 learns that page only when its round reads it. So most goods can be updated only after the next round of their list: about 5 to 6 days for most sites, more than 10 days for 18 slow sites (a projection from `/api/sources` on 2026-12-07). The 5 readers with product pages (own CS-Cart, Dressup, Topsport, Pricechek, Europroduct) can update at once.
- **Same product? was not counted on real data**: how many pairs it offers, how many of 30 are really one product, and how long the list takes to make.
- **The checked restore ran only in tests.** It needs free disk of twice the database (about 1.2 GB on 2026-12-07). Dumps made by 0.9 have no counts, so the first checks say "restored, nothing to compare with yet". The second copy was never made on a real drive.
- **Kinds can still be wrong**: up to 7 of 50 moves at kamerebi.ge, 5 of 50 in tech; 19 PlayStation games of yarmarka.ge go to Console accessories; the Nutella cake stays in Plants. "Title and site disagree" lists every move, and one click puts it back.
- **The price band can put a real price behind "Check it first"** (8 of 50 in the sample). The unit band (per litre or kilo) was dropped: it flagged too many real goods.
- The extension 1.3 was never clicked on a real page. No Telegram message was ever sent. No screen of 0.10 was looked at with real data; the web tests use made-up data.
- All of [Not proven in 0.9](#not-proven-in-09) that is still open: 0.9 runs now, but no record says that its budget, second-hand price or brief were looked at on real data.

## Upgrade to 0.10

**Done on 2026-12-07** (see [Current state](#current-state)). The steps as written: `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. Copy the database and the program of 0.9**, before `start.ps1`, because it builds over `src\GeDeals.Api\bin` and `web\dist`. There is no other copy of 0.9. The same as `backups\program-0.8`.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.9"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web"
Copy-Item GeDeals.sln $old
Copy-Item .secrets\appsettings.Local.json "$old\.secrets"
Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse
Copy-Item web\dist "$old\web" -Recurse
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html"
```
Go on only when the list of the dump is shown and the files are there, and `GeDeals.Api.dll` is of 2026-12-06. The database was 0.58 GB on 2026-12-07 (the daily dump 34 MB), so it takes some minutes. The copy has the password of the database, so do not share this folder. Optional: copy the whole project folder too (without `node_modules` and `.artifacts`), since 0.9 is not committed.

**3. Start 0.10**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1`. It builds the web app and the backend. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump`; if that fails, it changes nothing and does not start. Then the six migrations of 0.10 and the repair of 0.10 (once; its line in the log begins with "Repair of 0.10:"), and the products it changed are judged again. Reading goes on where it stopped. On the first day the worker sorts all goods again, writes their device keys and all finds: expect the app to be slow and busy for a while (not measured).

**4. The extension** is 1.3: `chrome://extensions`, reload GE Deal Tracker.

**5. Look at**
- the newest `logs\app-*.log`: no error after "The database is saved before it is updated", and the line "Repair of 0.10: N used items (…), N used periods, N twins left out."
- Settings, Sites, Needs you: zoommer, ispace, mydepo, iptech and gn have no "HTTP 301/302/308" error after their next round; a moved list says where it went. littentree, ebuy and momitane ask "Read it without a robots.txt?": read their rules first, then Yes or No.
- 'iphone 15': the gadget.ge "Battery … Cycle" ones and the Breezy phones say Used. 'macbook': the first page has laptops. The camera of pronet.ge for 883,530 ₾ says "Check it first".
- A product in some shops: Update now. Most say "Its page is learned at the next round, on …" in the first days.
- Settings, Data: the line of the database; "Check the newest backup now" (with 0.9 dumps: "restored, nothing to compare with yet"); choose a second drive if there is one.
- Settings, Sites, Not sorted: "Title and site disagree" and "Same product?".
- From 06:00 of the next day: "since yesterday" in Data health.

**If `start.ps1` stops while it builds**, the database is not changed. As long as `backups\daily` has no new `before-update-*.dump`, the program of 0.9 can use `ge_deals` itself: [start 0.9 again](#start-09-again-before-the-upgrade).

## Start 0.9 again before the upgrade

Only while the owner has not upgraded. **Not tried.** In PowerShell, in the project folder:
```powershell
$tools = "$env:USERPROFILE\ge-deal-tools"
& "$tools\postgres\pgsql\bin\pg_isready.exe" -h 127.0.0.1 -p 5433      # if it does not say "accepting connections":
& "$tools\postgres\pgsql\bin\pg_ctl.exe" -D "$tools\pgdata" -l "$tools\postgres.log" -w start
```
Then step 2 of the upgrade, if `backups\program-0.9` does not exist yet. `src\GeDeals.Api\bin\Release` and `web\dist` hold 0.9 as long as nobody ran `start.ps1` or `npm run build`. Then:
```powershell
$env:DOTNET_ROOT = "$tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$tools\backups\program-0.9\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
The secrets file there still names `ge_deals`, so this is the same database, with reading on. The app runs as long as the window is open. `scripts\stop.ps1` does not find it: Ctrl+C stops it.

## Way back to 0.9

The program of 0.9 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read after the upgrade is not in the copy. Prices can be saved by hand before: `http://127.0.0.1:5080/api/export/shop_prices.csv?from=<first day>&to=<today>`. Plans, purchases, the answers of "Same product?" and "Title and site disagree" have no export: write down those made after the upgrade. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.9"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_09
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_09 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_09, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```

- The app runs as long as this window is open. Ctrl+C stops it. `scripts\stop.ps1` does not find it, and `scripts\start.ps1` builds and starts 0.10, so do not use it for 0.9.
- To read nothing, run `$env:Worker__Enabled = 'false'` before the last line. Its daily copies go to `backups\daily\ge_deals_09`.
- If step 2 of the upgrade was not done: use `backups\daily\before-update-<time>.dump` of the upgrade. The code of 0.9 then exists only in this folder, mixed with 0.10: there is no clean way to build 0.9 again. So do step 2.
- The extension: the folder holds only 1.3 now; 1.2 was not kept. 1.3 was not tried with 0.9.
- `%USERPROFILE%\ge-deal-tools\failed-pages` and a second copy folder on another drive stay; 0.9 does not use them. Delete them by hand if wanted.
- Without going back: the new things of 0.10 are off or hidden until used (Update now, the Home block "Data today", the second copy). The repair of 0.10, the new kinds and the price band cannot be switched off.

## What changed in 0.9

The owner asked: "I can say my budget and it can tell me what is best to buy to sell later", and "the idea again is to collect data and make profit". 0.8 had the parts; 0.9 puts them together and makes the selling price careful. Plan: [PLAN_0.9.md](PLAN_0.9.md).

| Part | What is new |
|---|---|
| Spend my budget | First tab of Buy to resell (`/resell/budget`). Choose the money, the day to sell by, the risk, the kinds, large things, and limits (at most of one thing, of the money in one kind, in one shop) from lists. It answers with a short list: what to buy, where, how many, what it must sell for and from whom, the break-even, what is left over if it sells at that price, for and against, and the day it can be judged. Money that could not be placed is named with its reason. One click saves all lines as plans, with Undo. Careful (the default) only takes goods joined by barcode or maker code, at most 40% apart, sold for 5% less than the other shop asks |
| Second-hand price | For phones, tablets and smart watches: what private ads at yarmarka.ge ask for the same model, when there are at least 12 ads and their middle half spreads less than 40%. The careful price (lower quarter less 5%) is the selling price of Careful in the budget when it is lower. Used ones of shops are a line of their own. Everything else: "We cannot say what it sells for second-hand." Also in Ideas, the calculator and My plans and purchases ("Price to ask") |
| Hold or sell | Each purchase in "To sell" shows facts: shops now, the direction of their price in 14 days (or "too early to say" with the day), used prices, days left, money tied up. Ordered so that the ones to look at come first. Two messages: shops went below the break-even and below the price of the day of buying, and the day you gave has passed. No line says "sell" or "hold" |
| New chances | A switch on the Budget page: a message when a new idea fits the saved budget choices. At most 1, 3 or 5 a day, smallest left-over 10 to 100 ₾, off by default. Old ideas are never told |
| Money brief | Home block "Money brief" (hidden at first) and the page `/brief`: new chances, what you hold, niches that changed, your list, what can be judged from today, sites that stopped, one season line. A message every morning, every Monday or never (Settings, Alerts) |
| Fix of 0.8 | breezy.ge sells only used phones, but 0.8 stored them as new, so they could be ideas. Now they are used. Rows in the database turn used at the next read of breezy.ge |
| Database | Migrations `20261205234402_Version09` (`alerts.flip_id`) and `20261206030254_Brief` (table `briefs`). Only additions. New choices are in the jsonb of the settings and of the plans |
| Not changed | The extension (still 1.2) and the list of shop sites (`shop-sites.json`) |

Words stay those of 0.8: "difference" between two asked prices, "left over" if it sells at a given price, "profit" only after a sale. We see prices and stock, not sales. Never in any list: securities, crypto, currencies, precious metals and jewellery, weapons, medicines, tobacco, goods for adults, copies.

What was built differently from the plan: [PLAN_0.9.md, section 16](PLAN_0.9.md#16-what-was-built-differently) in short, [TECHNICAL_SHOPS.md, section 27](TECHNICAL_SHOPS.md#27-version-09) with the files and tests.

## What was checked in 0.9

| Check | Result |
|---|---|
| All tests of the working folder, 2026-12-06, while these documents were written | 3,020 .NET tests pass (779 valuation, 1,506 collectors, 735 API; one full Release run, about 20 minutes). Web: 3,577 of 3,578 tests passed in the full run (`npm test`); the one that failed, `resell.test.tsx` "Enter with a typing mistake > the better spelling stands above a wrong answer too" (a part of 0.8), did not find its link in time and passed when run alone. Lint and `npx tsc -b` pass. 0.8 had 2,873 .NET and 3,394 web tests |
| Second-hand price on real data, 2026-12-06 | GET requests to the running 0.8, with the rule ported to a script (not the C# code): 12 products, 7 models, all iPhones, would get a price (iPhone 13, 13 Pro, 15, 16, 17, 15 Pro Max 256GB, 17 Pro Max 256GB). No tablet, no watch. It found that phone cases took the ads of phones, which the check "twice the new price" now stops. That check was changed after the count, and it was not counted again. [TECHNICAL_SHOPS.md, 27.2](TECHNICAL_SHOPS.md#272-sellprice-second-hand-price) |
| Migrations `Version09` and `Brief` | `ShopMigrationTests` on a made-up database: all old tables have the same content after the upgrade and after the way back (`Down`). Old messages have no purchase |

## Not proven in 0.9

- **Written before the upgrade of 2026-12-06**: 0.9 runs on the real database since then, and its migrations ran there. The rest of this list was not checked again. The budget, the second-hand price and the brief were not looked at through the finished pages on real data (PLAN_0.9.md, section 11, Part 3). No record says that the migrations ran on a copy of `ge_deals`.
- **The default Careful may place little or nothing at first.** Of 540 ideas counted on 2026-12-06, 359 have no barcode or maker code, so they can never pass Careful. The page then says "With Normal: N more". Not counted with the finished budget.
- **Second-hand prices exist for a few iPhones at most.** The ads are asked prices from one board, not sales. Some may be old, broken or false offers.
- **The speed of the budget** at 500,000 goods was not measured: `ShopSpeedTests` times it, but it is started by hand and was not run.
- **Hold or sell, new chances and the brief were tested with made-up data only.** There is no purchase yet, so they show nothing real until the first plan is bought. The direction of shop prices says "too early" until 18 December or later.
- No message of 0.9 was ever sent to Telegram (no keys are set). No record says that the new screens were looked at in a browser; the web tests use made-up data.
- All of [Not proven in 0.8](#not-proven-in-08) that is still open.

## Upgrade to 0.9

**Done on 2026-12-06 at 10:54** (`backups\program-0.8` made at 10:53; the app runs since 12:04). The steps stay here for a second PC. No record says which checks of step 5 were made. Done by a person, in one PowerShell window. `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. Copy the database and the program of 0.8**, before `start.ps1`, because it builds over `src\GeDeals.Api\bin` and `web\dist`. There is no other copy of 0.8.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.8"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web"
Copy-Item GeDeals.sln $old
Copy-Item .secrets\appsettings.Local.json "$old\.secrets"
Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse
Copy-Item web\dist "$old\web" -Recurse
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html"
```
Go on only when the list of the dump is shown and the files are there. The dump holds all shop prices (about 0.5 GB database on 2026-12-06), so it takes some minutes. The copy has the password of the database, so do not share this folder. Optional: copy the whole project folder too (without `node_modules` and `.artifacts`), since 0.8 is not committed.

**3. Start 0.9**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1`. It builds the web app and the backend. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump`; if that fails, it changes nothing and does not start. Then the migrations `Version09` and `Brief` and the seeder. The repair and the sorting of 0.8 do not run again (they ran on 2026-12-05). Reading goes on where it stopped.

**4. The extension** did not change (1.2). Nothing to reload.

**5. Look at**
- the newest `logs\app-*.log`: no error after "The database is saved before it is updated".
- Buy to resell, Budget: 2,000 ₾, Careful. Then Normal. Then 50 ₾ ("Nothing to buy within 50 ₾", with the next amount). The other tabs as before.
- Costs: set them, and see "No costs set yet" go away and every number get smaller.
- Home, "Change this page": show "Money brief". Settings, Alerts: "Money brief as a message".
- Ideas of an iPhone: "Private ads ask …" or nothing. A fridge: "We cannot say what it sells for second-hand."
- After the next read of breezy.ge: its phones are used, and no longer ideas.

**If `start.ps1` stops while it builds**, the database is not changed. As long as `backups\daily` has no new `before-update-*.dump`, the program of 0.8 can use `ge_deals` itself: [start 0.8 again](#start-08-again-before-the-upgrade).

## Start 0.8 again before the upgrade

The upgrade to 0.9 was done on 2026-12-06, so this is only for a second PC. Only while the owner has not upgraded. **Not tried.** In PowerShell, in the project folder:
```powershell
$tools = "$env:USERPROFILE\ge-deal-tools"
& "$tools\postgres\pgsql\bin\pg_isready.exe" -h 127.0.0.1 -p 5433      # if it does not say "accepting connections":
& "$tools\postgres\pgsql\bin\pg_ctl.exe" -D "$tools\pgdata" -l "$tools\postgres.log" -w start
```
Then step 2 of the upgrade, if `backups\program-0.8` does not exist yet. `src\GeDeals.Api\bin\Release` and `web\dist` hold 0.8 as long as nobody ran `start.ps1` or `npm run build`. Then:
```powershell
$env:DOTNET_ROOT = "$tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$tools\backups\program-0.8\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
The secrets file there still names `ge_deals`, so this is the same database, with reading on. The app runs as long as the window is open. `scripts\stop.ps1` does not find it: Ctrl+C stops it.

## Way back to 0.8

The program of 0.8 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read after the upgrade is not in the copy. Prices can be saved by hand before: `http://127.0.0.1:5080/api/export/shop_prices.csv?from=<first day>&to=<today>`. Plans and purchases have no export: write down those made after the upgrade. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.8"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_08
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_08 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_08, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```

- The app runs as long as this window is open. Ctrl+C stops it. `scripts\stop.ps1` does not find it, and `scripts\start.ps1` builds and starts the version of this folder (now 0.10), so do not use it for 0.8.
- To read nothing, run `$env:Worker__Enabled = 'false'` before the last line. Its daily copies go to `backups\daily\ge_deals_08`.
- If step 2 of the upgrade was not done: use `backups\daily\before-update-<time>.dump` of the upgrade. The code of 0.8 then exists only in this folder, mixed with 0.9: there is no clean way to build 0.8 again. So do step 2.
- Without going back: the new things of 0.9 are all off or hidden until used (the chances switch, the Home block), and the brief message can be set to Off in Settings, Alerts.

## Decide before the upgrade

These were the decisions before the upgrade to 0.8, which was done on 2026-12-05. On 2026-12-06 the sites of D1 and D2 were still off, so they stay open.

Until the owner answers, the careful answer is built in: the sites of D1 and D2 are off.

**First: speed.** With 500,000 goods (`ShopSpeedTests`, started by hand, 2026-12-05) these answers take more than the goal of 500 ms on this PC: everything 654 to 986 ms, a large group 602 ms, two letters 520 ms, coverage up to 796 ms, `/shops/prices` over all goods 753 ms, `/shops/home` 652 ms, `/shops` 737 ms. All niches took 34.5 s. The plan estimates about 264,000 goods after 17 days with its first 151 sites, and 819,000 with all 286 sites that can be read ([PLAN_MARKET.md, 1](PLAN_MARKET.md#1-in-short)). With the goods of today the speed was not measured as a whole: on a lab copy, a search with the right spelling took 11 to 44 ms, and Enter on a typing mistake up to 2.3 s, which is fixed but not measured again. **Accept these numbers, or do not upgrade** until they are faster. All numbers: [PLAN_MARKET.md, 6.2](PLAN_MARKET.md#62-how-it-stays-quick). The test was not run again after the last fixes.

**D1, Shopify** ([PLAN_MARKET.md, 14](PLAN_MARKET.md#14-decisions-for-the-owner-and-risks)). Some of these shops carry a text that asks shopping programs to say who they are. 11 have a row and are off. Yes = switch each on by itself in Settings, Sites (the row says why it is off; "Switch on" for many at once leaves them out). No = leave them off.

| Site | Goods | Rules |
|---|---|---|
| mikiri.ge | 3,000 | https://mikiri.ge/policies/terms-of-service |
| adrenaline.ge | 2,137 | https://adrenaline.ge/policies/terms-of-service |
| merlons.ge | 1,450 | https://merlons.ge/policies/terms-of-service |
| velinova.ge | 1,222 | https://velinova.ge/policies/terms-of-service |
| vitra.com.ge | 750 | https://vitra.com.ge/policies/terms-of-service |
| rcheuli.ge | 500 | https://www.rcheuli.ge/pages/terms |
| mywatch.ge | 497 | https://mywatch.ge/policies/terms-of-service |
| lavoso.ge | 184 | https://lavoso.ge/policies/terms-of-service |
| thetoyshop.ge | 184 | https://thetoyshop.ge/policies/terms-of-service |
| ezdesk.ge | 97 | https://ezdesk.ge/pages/terms-conditions |
| gourmesso.ge | 73 | https://gourmesso.ge/pages/terms-and-conditions |

The twelfth, mefarde.ge, has no row: it makes to measure, so its prices say little.

**D2, what a person has to read** ([PLAN_MARKET.md, 3.4](PLAN_MARKET.md#34-which-sites-are-in-the-first-version), [research/market.md](research/market.md#what-a-person-has-to-decide)). A page or a sentence of the rules was not read. Read it yourself. Rules for personal use only, or against programs or copying, mean "They forbid it", because this app also helps to resell.

(a) 23 sites have a row and are off until the answer. In 0.8: Settings, Sites, "Read their rules", then "Open its rules" and one of "They allow it", "They forbid it", "I am not sure". "They allow it" switches the site on. Where the row has no rules page, the button is "Open the site". First moedani and autospot (nearly the only tyres), then kontakt, myline and aromati, then imart, primeshop and legkostore.

| Site | Goods | What is open |
|---|---|---|
| moedani.online | 48,411 | its privacy page, linked on the site |
| autospot.ge | 3,609 | https://autospot.ge/geo/privacy-policy |
| kontakt.ge | 3,470 | https://kontakt.ge/terms-conditions, the sentence about copyright ("any material" would be a ban) |
| myline.ge | 500 | https://myline.ge/index.php?route=information/information&information_id=5, points 3.2.6 and 6.1 to 6.3 ("other material", fine of 1,000 ₾) |
| aromati.ge | 1,104 | https://aromati.ge/confidentiality/ |
| imart.ge | 150,000 | its page about personal data |
| primeshop.ge | 150,400 | its privacy page |
| legkostore.ge | 1,756 | https://legkostore.ge/terms, the rest of it |
| storex.ge | 757 | https://storex.ge/terms-of-use, the second half |
| goliati.ge | 372 | https://goliati.ge/ka/info/7 |
| elitlight.ge | 47 | https://elitlight.ge/privacy, the last two thirds |
| newlight.ge | not counted | https://newlight.ge/წესები-და-პირობები/, the last part |
| vlad.ge, gmart.ge, size.ge, gravida.ge, kenari.ge, myshoes.ge, axl.ge, agro-trade.ge, pinskdrev.ge, baristo.ge, liva.ge | 2,352, 2,204, 1,023, 1,014, 640, 443, 264, 217, 450, 87, 27 | the privacy page that each links on its site |

Two more of these 25 have no row: ulu.ge (https://ulu.ge/privacy-policy; it also repeats ekalata) and iapi.ge (https://iapi.ge/info/privacy; it shows 40 goods of each category, the rest only by POST). A yes there needs a developer.

(b) Shops without a row, because their terms were not read at all. A developer makes a row when they forbid nothing: elis.ge (47,251 goods, https://elis.ge/terms/), ltb.ge (4,218, https://ltb.ge/ge/company/terms-and-conditions), citadeli.com (https://citadeli.com/ka/rules), musichouse.ge (https://musichouse.ge/terms-and-conditions), art-house.ge (https://art-house.ge/predmet_dogovora), underdog-wrath.ge (https://underdog-wrath.ge/samomkhmareblo-shethankhmeba), citrus.ge (https://citrus.ge/page/terms-and-conditions), waimespices.ge (https://www.waimespices.ge/ka/text/12), primelabs.ge (https://primelabs.ge/terms). A part is missing at vozar.ge, photomaiko.ge, wss.ge, yamaha.ge, biomarket.ge and moneymuseum.nbg.gov.ge.

(c) One look in the browser, no rules: https://otogeorgia.ge/wp-json/wc/store/v1/products?type=variation&per_page=100 and https://rusagro.ge/wp-json/wc/store/v1/products?type=variation&per_page=100. If a list with `parent`, `variation` and prices shows, a developer adds `variants` to the row, and car batteries get exact prices. Until then they are "from" prices.

**D3, data.** The plan estimates about 0.12 GB a day for its first 151 sites and 0.37 GB with all 286. 217 are on now, so expect more than 0.12 GB. Not measured. imart.ge and primeshop.ge are 11% of these requests: leave them off on a limited connection.

**How to answer before reading starts** (not tried): do steps 1 to 3 of the upgrade with `-NoCollect`, answer D1 and D2 in Settings, Sites, then `scripts\stop.ps1 -KeepDatabase` and `scripts\start.ps1` without `-NoCollect`.

## What changed in 0.8

| Part | What is new |
|---|---|
| Bugs of 0.7 | Wrong sizes, kinds, brands and barcodes are corrected once at the first start (`ShopRepair`), and joined products become one. Enter in the search no longer opens a wrong thing. A pasted link of a known product opens it |
| Buy to resell | Ideas with "for" and "against", a calculator and plans, purchases with pieces, part sales and a fee. Tab "Niches": groups of goods with signs from the data, what one may pay, and "Too early to say" with a day. No forecast and no promise of profit |
| Track anything | "Track" on each price, one click with Undo. My list shows the line since the first known price, and tracked product pages are really read again. "Track something" takes a name or a link |
| Help with typing | One field that suggests kinds, brands and sizes everywhere, also Georgian words in Latin letters, and "Did you mean" |
| Your own setup | Saved searches, own blocks on Home, remembered order, Settings in three groups, a dark mode without a white flash |
| Sources | Geostat (average prices and seasons), breezy.ge (used phones with warranty), babyhouse.ge (LEGO, toys). The reader of alta.ge is built, but it refused on 2026-12-04, so it starts stopped |
| Whole market | 252 more shop sites from one file (`src/GeDeals.Core/Shops/shop-sites.json`), 217 of them on, 8 read side by side. "Add a shop" by its address, rules first |
| Finding | One find page for any kind or words: conditions (new, used, opened, copy), facts as filters, and "Who is in this list" with the sellers that we do not read |
| Settings, Sites | Sites by group with filters, many at once with Undo, "What do you look for first?", "Read their rules", "Not sorted" |
| Extension 1.2 | "Track this price" after saving, and the verdict "Lowest price we have seen" |
| Database | Migrations `20261204134536_Version08` and `20261204204734_AllShops`. Only additions |

What was built differently from the plans: [TECHNICAL_SHOPS.md, sections 21 to 26](TECHNICAL_SHOPS.md#21-version-08-backend). Each part had a review, and all findings that were confirmed are fixed. The last two reviews are in 26.6.

## What was checked in 0.8

| Check | Result |
|---|---|
| All tests of the working folder, 2026-12-05, after the last change of the code | 2,873 .NET tests (694 valuation, 1,506 collectors, 673 API) and 3,394 web tests pass, also lint and `npx tsc -b`. Run again on 2026-12-05 while these documents were written. In earlier full web runs 2 or 3 tests ran out of time and passed alone |
| Migrations `Version08` and `AllShops` on a restored copy of `ge_deals` (8,578 goods) | All 37 old tables had the same content after the upgrade and after the way back (`Down`). All 8,543 price periods got "new" and "not a from price" |
| First start on such a copy, worker off | `ShopRepair`: 245 kinds, 45 sizes, 176 brands, 7 barcodes, 16 products joined, 16 s. Europroduct went from 30 to 35 pages a day once, and a 30 set later stayed |
| Review on a lab copy with 1,206 more goods from the stored samples and made-up history (port 5181) | Log: 494 kinds, 74 sizes, 404 brands, 8 barcodes, 17 joined; the sorter gave 1,431 of 8,443 products another kind (17%). In headless Chrome: Enter, "Did you mean", filters from words, a pasted link, My list, the plan dialog, Home blocks, Settings, Sites and Niches. 20 pages at 390 px in dark mode were not too wide |
| Readers of the 252 rows | Each row with its stored sample (`C:/Users/giorg/ge-deal-tools/samples-shops`). No site was asked by the new readers |
| Speed | See [Decide before the upgrade](#decide-before-the-upgrade). With 50,000 goods all niches took 2.2 s, and a search during it 197 ms |

## Not proven in 0.8

- **No new reader has read a real site.** None of the 252 rows, breezy.ge or babyhouse.ge. Some will refuse. Compare at least ten shops of different systems with their pages by eye after the first day. If more than 30 refuse in the first week, lower the pages a day.
- **The last round of fixes ran in tests only** (TECHNICAL_SHOPS.md, 26.6): Enter with a typing mistake, "jaket" on the find page, the re-sorted hair dryer (product 1515), the two iPhones at Zoommer and Gadget, and the changed screens were not seen with the real server. `ShopSpeedTests` was not run again after them.
- **The upgrade and the way back below were not run as a whole.**
- How many goods join between shops is the largest unknown. With "Careful", Niches will most likely be empty for the first 2 to 6 weeks.
- The page counts of the four Wix shops and geohub.ge were not tried above the last page (TECHNICAL_SHOPS.md, 23.7). gn.ge does not say its number of pages.
- Known gaps: Enter on "fan" opens an empty page of fans; a "from" price of a tracked product can be told as a fall; Undo of a deleted line in My list does not bring back which prices were already told; the server does not stop `PUT /sources` from switching on a Shopify or adults site (only the page does). More in TECHNICAL_SHOPS.md, 23.10, 24.7 and 25.7.
- Not built: the Home block of niches, signs A and R of niches. Not looked at: 768 px, keyboard only, text at 200%, a screen reader, a real phone.
- The extension 1.2 was never clicked on a real page. No Telegram message was ever sent.
- alta.ge refused, so TVs, laptops and fridges come from pricechek.ge and the new shops only.

## Upgrade to 0.8

**Done on 2026-12-05 at 22:30.** The steps stay here for a second PC. `backups\program-0.7` was made. Done by a person, in one PowerShell window. `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`. **These steps were not run as a whole.**

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. Copy the database and the program of 0.7**, before `start.ps1`, because it builds over `src\GeDeals.Api\bin` and `web\dist`. `backups\before-0.8` holds the code of 0.7 without a built program: leave it as it is. The built program goes into a new folder.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.7"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web"
Copy-Item GeDeals.sln $old
Copy-Item .secrets\appsettings.Local.json "$old\.secrets"
Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse
Copy-Item web\dist "$old\web" -Recurse
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html"
```
Go on only when the list of the dump is shown and the files are there. The copy has the password of the database, so do not share this folder.

**3. Start 0.8**: `powershell -ExecutionPolicy Bypass -File scripts\start.ps1` (add `-NoCollect` to answer D1 and D2 first). It builds the web app and the backend. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump`; if that fails, it changes nothing and does not start. Then, in this order (`src/GeDeals.Api/DatabaseStart.cs`): the migrations `Version08` and `AllShops`, the seeder (the new sources and the 252 rows), `ShopRepair`, the sorter, and the table behind the lists. Reading begins after it. `ShopRepair` took 16 s on a copy; the whole first start was not timed.

**4. Reload the extension** in `chrome://extensions`, GE Deal Tracker, the round arrow. It must say version 1.2.

**5. Look at**
- the newest `logs\app-*.log`: "Goods of shops after the update: …" and "Goods of shops sorted by the rules of this version: … products got another kind" (17% on the lab copy).
- Shops, Milk and a search: the find page. Second-hand: the same listings as before.
- Settings, Sites: the 217 new shop sites on, the others with their reason. On the next days: refusals, and "Needs you".
- Buy to resell, Ideas and Niches. Niches will say "Too early to say" at first.

**If `start.ps1` stops while it builds**, the database is not changed. As long as `backups\daily` has no new `before-update-*.dump`, the program of 0.7 can use `ge_deals` itself: of the way back, do only the lines with `$old` and the last two commands.

## Start 0.7 again before the upgrade

No longer needed: 0.8 runs since 2026-12-05. Kept for history. **Not tried.** In PowerShell, in the project folder:
```powershell
$tools = "$env:USERPROFILE\ge-deal-tools"
& "$tools\postgres\pgsql\bin\pg_isready.exe" -h 127.0.0.1 -p 5433      # if it does not say "accepting connections":
& "$tools\postgres\pgsql\bin\pg_ctl.exe" -D "$tools\pgdata" -l "$tools\postgres.log" -w start
```
Then step 2 of the upgrade, if `backups\program-0.7` does not exist yet. `src\GeDeals.Api\bin` and `web\dist` hold 0.7 as long as nobody ran `start.ps1` or `npm run build`. Then:
```powershell
$env:DOTNET_ROOT = "$tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$tools\backups\program-0.7\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```
The secrets file there still names `ge_deals`, so this is the same database, with reading on. The app runs as long as the window is open.

## Way back to 0.7

The program of 0.7 never runs on the upgraded database. Its copy goes into a **new** database, and `ge_deals` stays as it is. What was read after the upgrade is not in the copy. Prices can be saved by hand before: `http://127.0.0.1:5080/api/export/shop_prices.csv?from=<first day>&to=<today>`. Purchases have no export: write down those made after the upgrade. **Not tried.**

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\program-0.7"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_07
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_07 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_07, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```

- The app runs as long as this window is open. Ctrl+C stops it. `scripts\stop.ps1` does not find it, and `scripts\start.ps1` builds and starts 0.8, so do not use it for 0.7.
- It reads the ten shops again, as 0.7 did. To read nothing, run `$env:Worker__Enabled = 'false'` before the last line.
- Its daily copies go to `backups\daily\ge_deals_07`.
- If step 2 of the upgrade was not done: use `backups\daily\before-update-<time>.dump`, and build the code in `backups\before-0.8` in a folder of its own, never into `src\*\bin` of the project.
- Extension: load the folder `backups\before-0.8\extension` (version 1.1).
- Without going back: switching new sources off in Settings, Sites always works and loses nothing.

## What changed in 0.7

| Part | What is new |
|---|---|
| Sites | Ten shops, read every day with at least 5 seconds between two requests, 237 pages a day together. `robots.txt` is read first, and a rule that forbids a page stops the site. So does a refusal or a captcha |
| Goods | 142 kinds in `shop-kinds.json`, from bread to Christmas trees. Size, price per litre or kilo, the same product in several shops |
| Verdicts | Good price, normal, above its usual price, cheaper elsewhere, "Check it first", "Too early to say". The old price of the shop never makes a good price |
| Screens | Menu: Home, Shops, Second-hand, My list, Settings. New Year until 14 January, "What I want to see", "Tell me when", "Add a price yourself". The old home page is `/second-hand` |
| Extension 1.1 | "Save this page" also for one product of a shop. No new permission |
| Database | One migration, `Shops`: six new tables, some new columns, views for CSV. The seeder adds the ten sites and the shops. Nothing of second-hand is calculated differently |

There were two reviews of each of the three parts and two of the whole version. Everything that was found is fixed. What is open is under [Not proven in 0.7](#not-proven-in-07). Changes against the first design: [TECHNICAL_SHOPS.md, section 1](TECHNICAL_SHOPS.md#1-decisions).

**Good to know for the next developer**
- The migration `20261203212739_Shops` was changed in place twice (`shop_lists.left_out`, `shop_targets.for_whom`), because `ge_deals` does not have it yet. A test copy with an older form must be made again. **After the upgrade every change needs a new migration.** Read the warning about `dotnet-ef` in [TECHNICAL.md](TECHNICAL.md), section 11.
- `npm run build` writes into `web/dist`, which the running app serves. While it runs: `npx vite build --outDir <another folder>`.
- The copies of the project in `ge-deal-tools/backups` (also `before-shops`) **lack `src/GeDeals.Core/Data`**: `AppDbContext`, the seeder and all migrations. Version 0.6 cannot be built from them. Their dumps are complete.

## What was checked in 0.7

| Check | Result |
|---|---|
| All tests, again on 2026-12-04 after the last change of the code | 1,778 .NET (512 valuation, 684 collectors, 582 API) and 2,341 web tests pass, also lint and the type check (`npx tsc -b`) |
| First real reading, on a copy, 2026-12-04, 03:28 to 03:35 | All ten sites answered, 52 requests, at most 6 to one site. All 1,845 stored prices agree with the raw answers. Details: [research/shops.md](research/shops.md#first-reading-by-the-app) |
| Migration `Shops` on a restored copy of `ge_deals` | All 31 old tables had the same content after the upgrade and after the way back (`Down`). Only the time of calculation in `listing_valuations` and the ten new rows in `sources` were different. This was before the two changes in place. With both of them it was applied to a new copy without an error, but the tables were not compared again |
| Speed | With 20,000 made-up prices every list answered in under half a second |
| The app with the real server, on a copy of `ge_deals` | The last review of the whole version used it in Chrome, with the saved samples of all ten sites and made-up history. 29 addresses at 390 px were not too wide |
| The extension 1.1 in a Chrome of its own | On made-up pages: a price saved, its verdict in the window, deleted in the app. The port and the permissions were changed for the test, and the window was opened as a tab |
| Captcha and challenge pages | Made-up answers only, with the real readers. No site was asked |

## Not proven in 0.7

**Shops**
- **No site was read for a second day.** Each can refuse. Nobody knows how many products match between shops, or how many things are put into the wrong kind.
- **"Good price" was found with real prices only by comparing shops** (4 on the first day). The first one from our own history needs 14 days. The limits are explained in [PRODUCT_SHOPS.md](PRODUCT_SHOPS.md#4-is-it-a-good-price), and section 11 there says what to look at after 14 and 35 days.
- Not read for real: the home page of Topsport, a watched product of pricechek, the sales of Domino and Gorgia, the categories of Europroduct and Zgapari, the filter of Dressup outside women's coats.
- **The extension was never clicked on a page of a real shop.** The last change of its window (it now says all reasons after "Save") ran in the automatic tests only.
- The last changes of the screens were looked at with made-up data and in light mode only: the answer to a typed price, at 390 and 1280 px.
- 22 brands were added to the search in both spellings. Their Georgian spellings were not seen on a site.
- If a normal page of a shop has captcha words and its last page is empty without page numbers, the shop is stopped by mistake. "Continue reading" in Settings, Sites, helps. No saved page is like this.
- When 3 pages one after the other never work, the pages after them are not read. Only the log of the runs shows it.
- The list of open points: [TECHNICAL_SHOPS.md, section 20](TECHNICAL_SHOPS.md#20-open-points).

**Second-hand**
- No good deal was ever found by the rules on real listings, because no permitted source has enough of them. The tests show it with made-up answers.
- The readers of myauto, mymarket, myparts, myhome and autopapa never read a real answer inside the app. Fields marked (unverified) in [TECHNICAL.md](TECHNICAL.md) are open.
- The live check was never run against a real site. gancxadebebi.ge was read by 8 short jobs on one morning.
- Nothing was ever saved from a real page with the extension.
- The app itself has not asked Geostat yet. The recalls of NHTSA answered 403 and are shown as "not checked".

**Both**
- No Telegram message was ever sent. A week without supervision was not tested. Trends and resale time need 14 days of history.

## Upgrade to 0.7

**Done on 2026-12-04.** The steps stay here for a second PC.

Done by a person, in one PowerShell window, about 10 minutes (estimated). `<user>` and the password, which the programs ask for, are in `.secrets\appsettings.Local.json`.

**These steps were not run as a whole.** The migration and the app were tried on copies. `start.ps1` and `stop.ps1` are the same as in 0.6.

**1. Stop the app, keep the database running**
```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
```

**2. Copy the database and the old program.** Before `start.ps1`, because it builds over the old program and `web\dist`.
```powershell
$old = "$env:USERPROFILE\ge-deal-tools\backups\before-0.7"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
New-Item -ItemType Directory "$old\.secrets", "$old\src\GeDeals.Api", "$old\web"
Copy-Item GeDeals.sln $old
Copy-Item .secrets\appsettings.Local.json "$old\.secrets"
Copy-Item src\GeDeals.Api\bin "$old\src\GeDeals.Api" -Recurse
Copy-Item web\dist "$old\web" -Recurse
& "$pg\pg_dump.exe" -Fc -h 127.0.0.1 -p 5433 -U <user> -f "$old\ge_deals.dump" ge_deals
& "$pg\pg_restore.exe" --list "$old\ge_deals.dump" | Select-Object -First 12
dir $old, "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll", "$old\web\dist\index.html"
```
Go on only when the list of the dump is shown and the files are there. The dump is about 175 KB. The copy has the password of the database, so do not share this folder.

**3. Start the new version, without `-NoCollect`.** With this option no shop is ever read.
```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1
```
It builds the app and starts it. Before the app changes the tables it saves `backups\daily\before-update-<time>.dump` by itself. If that fails, it changes nothing and does not start. Then it adds the tables and the ten shops and begins to read: first the exchange rates and the categories of sites, then the shops. gancxadebebi.ge is read again too, at most 30 pages a day. The stopped sites stay stopped.

**4. Then reload the extension**: `chrome://extensions`, GE Deal Tracker, the round arrow. It must say version 1.2. In the other order the new extension asks the old app.

**5. Look at**
- http://127.0.0.1:5080: the new menu, and the first shop prices after some minutes (ekalata.gov.ge first).
- Shops, "Milk": compare five prices with the pages of the shops.
- Second-hand: still 239 flats and the 85 ads.
- Settings, Sites: ten shops, none stopped. Look again on the next days. If a shop refuses, the app stops it. Do not press "Continue reading" again and again.
- The newest `logs\app-*.log`, if something is wrong.

Research and the first reading already asked each shop some pages on 4 December. The new app does not know this and counts its day from zero.

**If `start.ps1` stops while it builds**, the database is not changed. The app is off until the error is fixed or the old program is started. As long as `backups\daily` has no new `before-update-*.dump`, the old program can use `ge_deals` itself: of the way back, do only the line with `$old` and the last three commands.

**Only stop reading shops:** switch them off in Settings, Sites. Or stop the app and start it with `-NoCollect`, then no site at all is read.

## Way back to 0.6

The old program must not run on the upgraded database: it cannot read new words in old columns. So the copy goes into a **new** database, and `ge_deals` stays as it is, with everything since the upgrade. What was stored after the upgrade is not in the old version.

**Not tried**: the old program was never started from such a copied folder. By the code it finds its settings, its web pages and its database through the folder that has `GeDeals.sln`.

```powershell
cd "$env:USERPROFILE\OneDrive\Desktop\Personal\ge-deal-tracker"
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase
$old = "$env:USERPROFILE\ge-deal-tools\backups\before-0.7"
$pg  = "$env:USERPROFILE\ge-deal-tools\postgres\pgsql\bin"
& "$pg\createdb.exe" -h 127.0.0.1 -p 5433 -U <user> ge_deals_06
& "$pg\pg_restore.exe" --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_06 "$old\ge_deals.dump"
notepad "$old\.secrets\appsettings.Local.json"      # change the name of the database from ge_deals to ge_deals_06, save
$env:DOTNET_ROOT = "$env:USERPROFILE\ge-deal-tools\dotnet"
$env:Worker__Enabled = 'false'                      # the same as -NoCollect
& "$env:DOTNET_ROOT\dotnet.exe" "$old\src\GeDeals.Api\bin\Release\net10.0\GeDeals.Api.dll"
```

- The app runs as long as this window is open. Ctrl+C stops it. `scripts\stop.ps1` does not find it.
- **Do not use `scripts\start.ps1` for the old version**: it builds and starts 0.7.
- Its daily copies go to `backups\daily\ge_deals_06`.
- Extension: remove it in `chrome://extensions` and load the folder `backups\before-shops\extension`.
- Forward again: Ctrl+C, close the window, run `scripts\start.ps1` in a new one. It uses `ge_deals` with all shop prices.

To keep second-hand data that came after the upgrade, the migration can be taken back on a copy: [TECHNICAL_SHOPS.md, section 18](TECHNICAL_SHOPS.md#18-upgrade-and-way-back).

## Next steps

**After 0.14:**

- Read [your decision and its risk](#your-decision-on-us-shopify-shops-and-its-risk) and the open points of [PLAN_0.14.md, 14.1](PLAN_0.14.md#141-decisions-for-the-owner) (where the hosts come from, the limits, the download a day, the types of shop, pairs only by your answers, the history of US prices, 430 and password for Georgia), then [upgrade to 0.14](#upgrade-to-014).
- Only if you want it: switch the USA and "Read US shops" on, and in the first hours watch Data health, USA, for "Refused us" and "Paused until …". Then give a file of shop addresses ([where a list can come from](#where-a-list-of-us-shops-can-come-from)).
- Answer the proposals of US shops in Same in the USA?; nothing reaches From the USA before that.
- After some days of reading: time the product part, search, From the USA and Data health on the real size; look at the daily dump size.
- Commit 0.14 when the owner asks.

**After 0.13** (the older points follow):

- Done: the upgrade to 0.13 (2026-12-11 17:14).
- After the upgrade: Data health for the eight sites of the reading fixes; on Monday 14 December the first week of Prices by kind.
- If you want messages: [make the Telegram bot](#make-the-telegram-bot-and-add-the-token).
- Enter your purchases and sales in My purchases, and other costs in Books, so that Books, Help me sell and How ideas did have real numbers.
- In January: the first verdicts of Disappeared (about 9 January), and its speed on a longer history; the 30-day looks of How ideas did. Check the thresholds of `GONE` on real numbers.
- Before 2028 ends: the holidays of 2029 from matsne into `import-rules.json`. Once a year: read the rules of [research/georgia-seller-rules.md](research/georgia-seller-rules.md) again (the books say "check it again" after 12 months).
- Done: 0.13 is committed (a2b9cbc).

**Older points:**

1. 0.10 runs since 2026-12-07. Still to do: the look at real data (PLAN_0.10.md, section 12, Part 4; [README](../README.md#run-a-copy-beside-the-app)), which counts the repair, the kinds and the pairs of "Same product?" and times the first start. D1 to D3 of 0.8 are still open ([above](#decide-before-the-upgrade)).
2. Commit the work when the owner asks. Without it there is no other complete copy of the code of 0.6 to 0.10.
3. 0.9 runs since 2026-12-06: set costs, then Budget with 2,000 ₾, Careful and Normal; compare it with the Ideas of the same day by hand, and count the iPhones with "Private ads ask …" (PLAN_0.9.md, section 11, Part 3). Look again after 18 December, when the own history can judge, and in January.
4. On the first days of 0.8: Settings, Sites (refusals, "Needs you", "Not sorted"), and the prices of ten shops of different systems by hand.
5. Save one product page of a shop and one page of flats on ss.ge with the extension ([below](#try-save-this-page-on-one-real-page)).
6. The owner enters costs and minimum profit (My purchases). Until then second-hand names what to pay, but no profit.
7. **The owner decides about the stopped sites** (Settings, Sites, "Continue reading"). If a site refuses again, it stops again. Do not work around a refusal. The owner decided not to write to these companies, so "Save this page" is the way to their listings.
8. From 18 December: the first good prices from our own history. In January: the next quarter of Geostat, and the limits of the verdicts with real numbers.
9. Optional: Telegram keys in the secrets file ([README](../README.md#settings)).
10. **Open since 2026-12-06: 12 shop sites whose pages changed are not fixed** (PLAN_0.10.md, 4.3 and 4.7): liloshop.ge, asbshop.ge, megamart.ge, provider.ge, bellemaison.ge, biblusi.ge, nido.ge, mobilecorner.ge, gamatech.ge, usmobi.ge, itworks.ge, gtlpalace.ge. Once 0.10 runs, it keeps the page that failed for 7 days in `%USERPROFILE%\ge-deal-tools\failed-pages`; fix each reader from that page, with a test, without asking the site. Only where that page is not enough: robots.txt first, at most 20 GET requests, 5 seconds apart.
11. **0.10 is built in the working folder and has not run**, not on a copy of `ge_deals` either ([Not proven in 0.10](#not-proven-in-010)). Of part RIGHT: the repair at the start, the far prices (piece band only, 100 times, not in rest kinds; numbers in [TECHNICAL_SHOPS.md, 28.1](TECHNICAL_SHOPS.md#281-right-prices-far-from-their-kind-measured), counted with SQL, not with the C# code), sold out since, stale ads. On its first day every product is judged again once (finds version 2).
12. **Update now after the upgrade to 0.10** (PLAN_0.10.md, section 17): it reads the list page where an item was last seen, and 0.10 learns that page only when its round reads it. So for most goods the product page says "Its page is learned at the next round, on …" for some days: about 5 to 6 days for most sites, more than 10 days for 18 slow sites (counted from `/api/sources` on 2026-12-07, a projection, not run). The 5 readers with product pages (own CS-Cart, Dressup, Topsport, Pricechek, Europroduct) can update at once.

## Rules that stay

- No login, cookies or tokens on any site. At least 3 seconds between requests to a site, 5 for shops. 401, 403, 429, a captcha or a challenge page stops the site. `robots.txt` and the terms decide what a program reads.
- No seller personal data anywhere. No pictures and no descriptions of shops. Never print the connection string.
- ss.ge is a real estate source only.
- veli.store forbids programs. The other shops that forbid or refused us: `extension/shop-rules.json`.

## Try "Save this page" on one real page
A person does this, with flats on ss.ge. The full list, also for the other sites, is at the end of `TECHNICAL.md`, 4.15.
1. In the app open http://127.0.0.1:5080/save-page, read the rules of ss.ge (link there), and stop if they forbid it. Install the extension as the page says. The ID must be the same.
2. In Chrome open flats for sale on ss.ge in Georgian, newest first. Press F5. Click the extension.
3. Nothing is stored yet. Compare title, price and currency of five listings with the page. **One wrong price: do not save, report it.** "We could not read this page" is an honest result: note the forms of the links that it shows.
4. Answer "No", press "Save", open some of the listings in the app: price, area, floor, district, "You saved it on ...".
5. Click and save again: 0 new, 0 other prices. Then sort by price on the site and click: it must say by itself that the page is sorted by price.
6. Press "I answered wrong" once after a save. The listings stay, and the window says that they do not change the normal price (or how many still count from an earlier save: step 4 and 5 are two).

Not proven until then: the visible cards of all sites but autopapa and ss.ge, the data inside the pages of mymarket and myparts, the addresses of listings on myauto, and which words myauto uses for customs, wheel and monthly rates. Too strict is possible (cards left out with a reason). **On myauto it can be that no card can be saved**: when each card has a switch between ₾ and $, or a city or another unknown word directly before the price. Then the window says "the price is not clear" for them. Tell us the lines of one card from the title to the price, without name and phone, and the rule can be made exact. Also open: a page that Chrome shows from its cache after a restart can count as new.

## User decisions (2026-12-03)
These apply to the whole-market work and go into `PRODUCT.md` and `TECHNICAL.md`:
- **Our database is the source for every screen.** Opening a page, searching or checking a deal never calls another site. Only workers call sites and update the database. The one way to start a call from the interface is the **live check** below, and it also runs as a worker job and is shown from the database. Each screen shows how fresh its data is.
- **Limit collecting for now.** Besides the pause between requests, each source has a daily page limit for everything together (watched products, whole-market rotation, checks). Start with 300 pages per source per day (replaced by 10 for ss.ge and 30 for others, see above). It can be changed in Sources, which also shows pages used today and the database size.
- **Limit by collecting less, not by deleting.** History that is already stored stays, because it will be used for analytics.
- When the daily limit is reached, watched products come first and the rotation continues the next day where it stopped.
- **Live check: "Check now" for one concrete product.** The customer does not want to collect everything all the time. The flow:
  1. Choose the product and narrow it down (for example Toyota Prius, 2015-2018, hybrid, up to 12,000 USD, Tbilisi). Before starting, the app says which sites it will ask, about how many pages and how long, and how much of today's limit is left.
  2. Press "Check now". The job starts at once, ahead of background work, and reads only pages for that product. Results and progress appear while it runs, and it can be stopped. The customer may leave the page.
  3. It reads enough similar listings for a fair market price, not only the ones that match the price filter. At the end: the best deals with reasons, the most to pay, and how many listings the answer is based on, or "not enough data".
  4. The customer chooses what to keep, before or after the check: **Just this once** (results are temporary, kept apart from the history and removed after 24 hours unless saved) or **Save and follow** (stored permanently with price history, checked again at a chosen interval, with alerts). "Just this once" can be changed to "Save and follow" while the results exist. Listings that are already followed always keep and continue their history.
- **Three ways to collect, chosen in the interface:** on demand (live check), followed products, and the whole market. The whole-market rotation can be switched on or off in total and per category. All three share the same limits, pauses and stop rules: a live check is never faster or more aggressive towards a site.
- A live check does not get around a refusal. For a product whose sites are stopped, say so before the customer starts, and offer what does work: "Check a deal" and their own comparable prices.
- If a product was checked a short time ago (30 minutes), show those results first and offer to check again.
- **External evidence: official and public sources that support or weaken a suggestion.** The customer sees a short "What we checked" list on a product, a listing and in "Check a deal": each fact with its source, its date, and whether it speaks for the deal, against it, or is only information. A source that has no answer is shown as "not checked", never as "fine". Evidence explains the advice. It changes a number only through a rule written down in `TECHNICAL.md`.

  | Source | What it can give | How to use it (all to be verified first) |
  |---|---|---|
  | Geostat, residential property price index (Tbilisi, new dwellings only, quarterly) | Are prices rising or falling | Automatic, from the published files (built). Say that it covers new dwellings in Tbilisi only |
  | NBG | Exchange rates (already used) | Automatic |
  | NHTSA vPIC and recalls (US government, free) | What a US-market car really is (year, engine, body) against what the ad says, and recalls for the model | Automatic. Send only the first 11 characters of a VIN, never the serial part. Recalls are for the model and year, not for this one car |
  | Public Registry (napr.gov.ge, maps.gov.ge, nsdi.gov.ge) | Registered area, mortgage, seizure, shared ownership, plot borders | **Link and checklist only.** Records contain owners' names: the app never reads or stores them. The customer looks and ticks the result: "no mortgage", "area matches" |
  | Tbilisi land use plan and city map | What may be built on a plot (potential) | Link and checklist, or open map layers if they are officially published for reuse |
  | Car checks in Georgia (police, technical inspection, customs on rs.ge) | Fines, inspection, customs status | Link and checklist. No automated use of forms, logins or captchas |
  | OpenStreetMap data | Distance to metro, schools, parks for a district | Only within its usage rules and with attribution, from a downloaded extract or at district level |
  | State auctions (eauction.ge, state property agency) | Another place to buy cars, goods, land | Check if it is active and may be read. It is a source of offers, not a market price |

  **Potential** for land and houses: show only what facts support (plot size, permitted use when the customer confirmed it, price per m2 against similar ones, price trend). No promises about future value.
  **Checklist before you pay** per category (car, flat, land, phone, other goods), with links to the official pages. The customer's ticks are stored with the deal, without names or document numbers.

## History

### 0.7, state of 2026-12-04
- **Port 5080 runs version 0.7**, started on 2026-12-04 at 10:36 without `-NoCollect`, so it reads the shops. Database: `ge_deals`, last migration `Shops`. Every further change of tables needs a new migration.
- **The upgrade is done.** Before it: `backups/before-0.7` (old program, without password and dump) and `backups/daily/before-update-2026-12-04-103657.dump`. The price history, watch list, purchases, costs, checks and settings were the same afterwards.
- **First day:** all ten sites answered, 5,318 prices in 37 shops. Page 24 of biblusi.ge had a format that the reader does not know. Wrong brands ("NO BRAND", the word of the kind) and some wrong kinds were seen and fixed. Stored goods change when their page is read again.
- **Only version 0.5 is committed** (119336d). 0.6, the English version and 0.7 are only in the working folder. Commit when the user asks.
- **Six second-hand sites are stopped**: myauto, mymarket, myparts, myhome and autopapa refused with a challenge page (403), ss.ge limits requests. Only gancxadebebi.ge can be read, and it gives few usable ads. So there are no cars, phones, parts or new flats.
- `ge_deals` holds 239 flats in Vake and 85 ads of gancxadebebi.ge, 18 of them with a price. **None is a good deal**: 9 are "cheap, check it first", 11 "only at a lower price", 89 normal or expensive, 104 cannot be compared, 81 have no price, 30 cannot be valued. No costs are set.

### Before 0.7
Versions 0.5, 0.6 and the English version. All of it is in the running app.

### Until 2026-12-03
- **One real page of ss.ge was looked at** (flats for sale, 2026-12-03, in the Chrome of the user, at their request). All 16 listings of the page data had a visible card with the same price, area and floor. 5 advertised cards are not in the data, so they are left out. It showed one error, which is fixed with tests: ss.ge writes the price per m² as "მ² - 3,127 ₾", and the reader took it for the price, so every listing would have been refused with "press F5". **The extension was not clicked on the real page, and nothing was saved from it.** Those 5 cards now have a reason of their own (`notInList`, "probably advertisements"): "press F5" could never help there. Next: the steps below, by the user. No page of the other sites was opened.
- The project was moved on 2026-12-03 from `C:\Users\giorg\projects` to `C:\Users\giorg\OneDrive\Desktop\Personal\ge-deal-tracker`. All tests passed there. The database and tools stay in `%USERPROFILE%\ge-deal-tools`. OneDrive can copy the folder to the cloud, also `.secrets`, `data` and `logs`.
- **The first review round of v0.6 is fixed**: a wrong "No" about sorting can be taken back · an old tab (over 30 minutes) is refused · the old price on a card no longer confirms old data · unclear amounts of myauto are left out · the missing side of the wheel, customs, engine or gearbox is named, and the amounts have a condition · home calls the room before costs no return · "too few" says to save more ordinary pages · the window says how to start the app.
- **The second review round is fixed too** (myauto only, where the card is the only source of the price). An amount is now the price only when nothing on the card can make it something else: no switch between ₾ and $, no other words on its line, no unknown line such as "განბაჟება" before it. Everything else is left out with "the price is not clear". "ყოველთვიურად" is a monthly rate on all sites. The exact rule: `TECHNICAL.md`, 4.15, "Read the amounts of a card".
- **autopapa.ge refused the first request of the app** (2026-12-03, 06:42). The research requests of the same day were answered, so it was planned as the source for cars. The app stopped it at once and nobody asked again. In a new database it now starts as stopped.
- Migrations `WholeMarket` and `GoodsAndServices` are applied. Rule version 3 since the first round of reviews of the running app (`PRODUCT_REVIEW.md`, fifth review). **Every further change needs a new migration.** Read the warning about `dotnet-ef` in `TECHNICAL.md`, section 11.
- Copies: `ge-deal-tools/backups/before-product-review` (project and database before this work), `backups/daily/before-update-2026-12-03-064155.dump` (directly before the upgrade), `before-update-2026-12-03-090006.dump` (before `GoodsAndServices`), one a day from now on. `backups/before-price-repair-2026-12-03` is from directly before the 17 rows were put back. `backups/accidental-upgrade-2026-12-03` is from a mistake that was taken back and can be deleted.

### The English version
**Done on 2026-12-03, 17:45, with `-NoCollect`.** Copy from before: `ge-deal-tools/backups/before-english` (project and `ge_deals.dump`). Compared by checksum: only the times of calculation in `listing_valuations` and `focus_targets` changed. Every page that was opened (27 addresses) shows Georgian only in titles of the sites. The extension had to be reloaded by the user afterwards. Whether this was done is not known.

### Review round of the English version
Every finding of the testers was checked in the code first. Fixed, each with a test unless it is only a text:
- **Numbers**: "140.000" was read as 140. Now the field asks, and a wrong or half-typed number is never used, also in the filters and the budget. "From" above "To" is not asked. A floor above the building, 0 rooms and a purchase for 0 are refused.
- **"What is it?"** understands "prius", "iphone", "მანქანა" and takes only real kinds.
- **The home search** reads "flat under 300,000" as a highest price. An address that is not stored leads to "Check a price" and "Save a page yourself".
- **Pages without listings** no longer blame a stopped site when only the words, the price, the city or the seller hide them. They say how many there are without the words.
- **Money needed** for things to check first now has the costs of buying. So has the budget filter.
- **"14 similar, too few, we need 12"**: the number is now how many count.
- **Names**: goods with a Georgian title are called by what the title says ("Beds and mattresses"), else "Something in Furniture". Several things in one ad, or a set, are also "Something in Furniture", or "Furniture" when the title says so. Countries of myauto.ge have their English names. Nobody sees "skam" any more.
- **The extension**: the question and "Save" stay visible under the list, changed prices come first, a second wrong save can be corrected, a message when app and extension do not fit together, and the folder to start the app in.
- **Messages and texts**: one word for one thing, dollar amounts next to lari where the seller asks dollars, no pointer to a window that does not exist.

**Second round (testers used a copy of the real data), all six findings were right and are fixed, each with a test:**
- **City of goods**: the field now offers the cities we know, and "Tbilisi" also finds what is stored as "თბილისი", in a search and in a watch that is already saved.
- **Names of sets**: a sofa, two armchairs and a table are no longer "Tables and desks".
- **Price filter**: the currency is below the two fields, so six digits can be read.
- **Reading switched off** (`-NoCollect`): the watch list and "New on your watch list" say so and promise no next look.
- **"I can spend"** says that costs are included and that 10% are kept until they are entered. When the amount hides everything, the page says so and offers to remove it.
- **"I bought it"** fills in the costs saved for the category, without those of the sale. The purchase is still in lari, and the rate of the dollar stands at the price.

Not changed on purpose: the watch list said "Telegram messages are on" only while the status was still loading, so only that moment was fixed. After a take-back the older save is not taken back by itself, because that answer can have been right. Names of groups that are stored stay as they are.

**Checked on 2026-12-03, after these changes**
- 1,210 .NET tests (434 valuation, 283 collectors, 493 API) and 1,768 web tests pass after the second round, also lint, the type check and a build of the web app into another folder. The web tests are fewer than before because there is one language. Some of them can run out of time when the .NET tests run at the same moment; alone they pass.
- One test of the extension failed by chance ("nothing personal" found 599 in the digits of a time that is not sent). The test leaves that time out now.
- The second round in a copy of the app and of `ge_deals`, in Chrome without a window and without network, not reading sites: Furniture with "Tbilisi" and "თბილისი" both give 59 listings, listing 261 is "Furniture", the price filter at 390, 1024 and 1280 px, the home page with 200,000 ₾ at 390 px, the watch list, and the purchase of a flat with saved costs. The copy is deleted.
- The window of the extension (before and after a save, also after a take-back) in Chrome without a window, at 600 px, with made-up answers and not as an installed extension. A listing with dollar prices and an unknown address in the home search, in the app with made-up data.

**Not proven at that time** (before the upgrade of the same day)
- None of this ran in the app on port 5080. The real data was only used as a copy. No page of a site was opened, and the extension was not clicked on a real page.
- The other changed screens were checked by tests only, not looked at. Phone width was looked at only for the price filter and the home page.
- No Telegram message was sent. Only its text is tested.
- A purchase cannot be entered in dollars, and costs in percent do not follow when the price in the dialog is changed. A purchase added by hand in My purchases starts without costs, as before.
- The names for Georgian titles come from words: a title that only mentions a bed ("bed linen") in Furniture is called "Beds and mattresses". The title of the site always stands below it.

### Checked on 2026-12-03
| Check | Result |
|---|---|
| Tests of version 0.6 (working tree) | 1,154 .NET (428 valuation, 283 collectors, 443 API) and 3,115 web tests pass, lint and builds too, after the second review round. `page.js` was then run in real Chrome (no window) on 11 made-up myauto cards from a local server, with every name resolved to this PC: the 8 unclear ones gave no price, the 3 clear ones the right one. After the first review round the window was also looked at in Chrome (English) with made-up answers instead of the app, not as an installed extension |
| Extension from click to advice (ss.ge) | The real extension (only the port changed) in a Chrome of its own without network, on made-up pages with the lines seen on ss.ge, with a copy of the app and of `ge_deals`: 16 of 16 flats found, nothing stored before "Save", no request to the site after the click, the second save changes nothing, prices in dollars, one changed price, cards that differ from the data are left out, a page sorted by price is noticed and does not change how many similar ones count. No name, phone or description in the database or the log. The copy is deleted |
| Left over from the work on 0.6 | Nothing: after the last test run the server has only `ge_deals` and the databases of PostgreSQL itself |
| Upgrade of `ge_deals` to 0.6 | Checksums of all tables before and after: listings, snapshots, deals and prices are equal. Changed: the migration list, new rows in `advice_history` (rule version 4) and times of calculation. No verdict or amount changed. 20 screens in both languages at 390 and 1280 px: no errors, nothing too wide, no calls to other sites. Web pages, other extensions and senders without an origin get 403 |
| Tests of version 0.5 | 1,033 .NET (424 valuation, 196 collectors, 413 API) and 2,797 web tests pass, lint and builds too |
| Last recheck (after 10:30) | The second final review was cut off at 09:12 and finished as a shorter check, not as two independent reviews: all suites again, 24 screens in both languages at 390 and 1280 px, the amounts of "Check a price" with and without costs, wrong input, foreign hosts and origins. One fix: the table of similar listings said "Show all 20" when there were more, now "Show the 20 closest". The app was started with `-NoCollect` |
| Upgrade `GoodsAndServices` of `ge_deals` | Compared row by row with the copy made before it: snapshots, versions, old advice and deals are equal. Changed: the deal type of 5 ads, and 6 price rows of that day, calculated again |
| Customer paths (API, answers of the sites replaced) | Choose a product and see deals, a product without data, check a deal, add own prices, watch a product, "Check now" to the best deal without storing anything: `CustomerPathTests` |
| Upgrade of a restored copy | Listings, snapshots and the 7 deals are equal, the targets and alerts are there. Restoring the files that the app saved itself also works |
| Upgrade of `ge_deals` | The 239 flats, their 239 snapshots and 7 old deals are equal to before by checksum. 85 "Buy" of the old rules became 0, nothing shows a profit. The old advice is in `advice_history` |
| What the upgrade changed on purpose | The 7 old deals are "not interesting", `minComparables` 8 to 12, `suspiciousBelowPct` 50 to 30, ss.ge 60 s between requests, autopapa added to "Toyota hybrids 2018-2022", a new rule "Good deals". |
| Daily prices of the old groups | **The first start overwrote 17 of 39 rows** (those of 2026-12-03) with empty ones, because the new grouping had emptied these groups. Fixed in `ValuationService` with a test. The 17 rows were put back from the copy made before the upgrade. All 39 are equal to before, also after the next calculation. The test with a copy had not found it, because it compared only the number of rows |
| Network | Listens on 127.0.0.1:5080 only |
| Collecting with the new app | autopapa: 1 request, refused, stopped. gancxadebebi: 2 pages, 46 ads, 7 of them not older than 180 days. No phone number in the stored titles, the raw file or the log |
| Screens | 15 pages of the real app in both languages, desktop and phone width: no console errors, no failed requests, nothing too wide, no calls to other sites |

### ss.ge limited us (2026-12-03, about 00:24)
After a few dozen pages ss.ge answered with `rateLimited=true` and no listings, and the app stopped it. So **no marketplace delivers data at the moment.** For all work from now on:
- Treat ss.ge like the other refused sites: no requests and no resume by an agent, also where a task text allows a few. Only the user resumes a source.
- A daily limit of 300 pages is too much for ss.ge. Its default becomes 10 pages per day with at least 60 seconds between requests, and a stop after the first sign of limiting. Other sources start low too (30 pages per day) until several days without refusal. The limits are visible in Sources, and raising them warns about this.
- Checks that need live listings use a source that is permitted and not stopped. If there is none, say so in the report. Never use invented data in `ge_deals` instead.
- The app must be useful and honest in this state: stored flats with their date, "Check a deal", own comparable prices, evidence and checklists.
