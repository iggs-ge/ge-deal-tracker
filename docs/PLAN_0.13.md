# Version 0.13: selling, messages, books and a way to a server

> Plan of 2026-12-10. **Built in the working folder on 2026-12-10 and 11, not running** (port 5080 runs 0.12); how to upgrade: [HANDOFF, Upgrade to 0.13](HANDOFF.md#upgrade-to-013). What was built in another way than written here is in the last section, [What was built differently](#what-was-built-differently); where the two differ, that section is right. It goes on from [PLAN_0.12.md](PLAN_0.12.md); where they differ, this plan decides for the parts it names. Every screen follows [DESIGN.md](../DESIGN.md). The project rules say "No code until the user approves the product doc": the owner's yes to this plan is open (section 17.1).
> Inputs: the four guides in `docs/guide/`, HANDOFF, PLAN_0.11 and PLAN_0.12, a read of the code (paths below are lines that were read), GET requests to the running app on port 5080 and read-only `psql` on `ge_deals` (`default_transaction_read_only=on`, checked) on 2026-12-10 at about 11:10 Tbilisi time. Nothing was written. Official pages read on 2026-12-10: the Telegram Bot API and its FAQ and privacy policy, the ASP.NET Core 10 docs for Linux hosting, cookies and data protection, Caddy, PostgreSQL 17, the Docker images of .NET and PostgreSQL, hosting price pages, and the Tax Code of Georgia and the Law on Entrepreneurs on matsne.gov.ge ([research/georgia-seller-rules.md](research/georgia-seller-rules.md)). Numbers called "measured" come from there.
> **Port 5080 runs 0.12** since about 07:08 UTC (11:08 Tbilisi) on 10 Dec 2026 (`/api/dashboards/*` answer; last backup 07:08:53). [HANDOFF.md, Current state](HANDOFF.md#current-state) still says "Port 5080 ran 0.11, not running": that is out of date, and the HANDOFF of 0.13 corrects it.
> The work is done in the working folder only. The running app is not stopped, not rebuilt, and its database `ge_deals` is not written to. No Telegram message is sent and no real bot is called; nothing is rented, bought or deployed.

## 1. In short

The owner is one person in Georgia who buys now to sell later, in Georgia and from the USA. For 0.13 he chose seven things. They are built in this order, because the first two must start collecting before they can say anything:

1. **Goods that disappear** (`GONE`): when a shop offer disappears soon after it appeared, it may have sold. Per product and kind: how many disappeared within 14 and 30 days, the days it took, "goes fast" or "goes slow", always said as "disappeared", never "sold".
2. **How ideas turned out** (`TRUST`): every chance, budget line, niche idea, good price, US idea and hold-or-sell advice is written down on the day it is shown, and looked at again after 7, 30 and 90 days. Per kind of idea: how many cases, how many held up, the median change. Real purchases show their real result.
3. **Messages on the phone** (`PHONE`): Telegram, with a bot the owner makes himself. Price drops of My list and of any saved search of shop goods, good prices and chances, a daily line about broken sites, and on request the brief and hold-or-sell. Off until he adds his token.
4. **Books** (`BOOKS`): purchases, sales, costs (also costs not tied to a thing), receipts as files, months and years, a CSV, and a note when sales get near an official limit, with the rule, its source and the day it was read.
5. **Help me sell** (`SELL`): for a thing he holds, an asking price as a range with its reasons, the ad text in English (and Georgian if he wants) from his choices and the product facts, and the Georgian sites to post on. He posts himself.
6. **When prices move** (`TIMING`): from our own history only: when shop offers start, around holidays, month to month. "Not enough history yet: from <day>" until there is.
7. **Ready for a server** (`SERVER`): a server mode that is off unless set, a login, a package and a guide. The local app stays the default and works exactly as now.

**What it cannot do, and says so.**

- **We see asking prices, not sales.** A thing that disappears from a shop may have sold, sold out, moved to another page, or not been read. Every number of `GONE` says "disappeared", names its cases and leaves out what it cannot trust (5.2).
- **History is short.** Shop prices exist since 4 Dec 2026 (7 days today). Most new numbers say "Too early to say: from <day>" for weeks; answers that compare years are left for a later version (10.2, 16).
- **Second-hand ads give no signal today.** 6 of 7 sites are stopped, and the one that is read (gancxadebebi) has not yet seen an ad go (5.4).
- **We are not tax advisers.** The books show only rules read on matsne.gov.ge with their date; rs.ge could not be read ([research](research/georgia-seller-rules.md#4-open-questions-not-shown-in-the-app-as-rules)).
- **No forecast.** A suggested asking price is "a suggestion, not a forecast"; timing is "what we saw", never "what will happen".

## 2. What the code and the data carry today

| Fact (measured or read on 2026-12-10) | What it means for 0.13 |
|---|---|
| Shop history since 2026-12-04 (`historyDays` 7). `shop_items` 288,754 rows. `price_changes` 760 rows; `kind_index_weeks` 0 (first week written on 14 Dec). Data health `usualFrom` 18 Dec | Almost every new view starts with "Too early to say"; each names its day |
| Goods seen again: 194,641 price periods have 1 look day, 46,620 have 2, about 20,000 have 3 to 7; only 934 items have more than one price period. Share of goods seen in the last 2 days: 7 Dec 98.3%, 8 Dec 44.5%, 9 Dec 38.6%, 10 Dec 13.3% | "Not seen for some days" mostly means "not read lately", not "gone". `GONE` must count only what a whole round proves (5.2) |
| A round of all lists of a site takes days: `roundDays` 1 day for 82 sites, 2-3 for 83, 4-6 for 75, 7-10 for 4, over 10 for 21, unknown 10. 74 sites have no `roundDoneOn` yet. Health: 203 ok, 16 error, 7 warning, 13 blocked, 35 off. The PC was off for part of 9 to 10 Dec | The time between "last seen" and "noticed gone" is often several days; a case with a long gap or trouble at the site is left out (5.2) |
| `ShopItem.GoneOn` is set only in `ShopReader.GoneAsync` (`src/GeDeals.Collectors/Shops/ShopReader.cs:503-527`): for a normal shop when every list has `ProofBeganAt` and the item was not seen since the earliest proof; for pricechek and ekalata (`GoneFromPageAsync`) when the shop is missing from the product page. Every new look clears it (`ShopIngestor.cs:98` and `:447`; "Every new look takes it away", `Entities/Shops.cs:142`). No table keeps a disappearance or a return | A new table keeps each disappearance and its return (5.5). History before it is lost, except the rows gone today |
| 890 items are gone (6 Dec 111, 7 Dec 118, 8 Dec 199, 9 Dec 410, 10 Dec 52). 576 (65%) are from mira.ge, whose one list "all" shows 696 cards per round out of 1,082 seen over time (a rotating list); 200 come through ekalata (aggregator). None is `OutOfStock`. Items first seen on 4-5 Dec were already on sale when reading began | Without filters, the numbers would measure one rotating list and an aggregator. Rotating lists and aggregators are left out; items we did not see appear are left out (5.2) |
| Stock: only 324 items ever changed state; back in stock (173) is more common than sold out (135) | Stock is not used as a signal in 0.13 (section 16) |
| Second-hand: 1,064 listings, all Active, none Removed; `listing_snapshots` only 1,064 "First" rows; 6 of 7 sites blocked. The code for removed ads exists (`Listing.Status` Removed, `RemovedAt`, `MissedSweeps`; `ResaleTimeDto(State, Days, RemovedCount)`, `Dtos.cs:233`; `AppSettings.MinRemovedForResaleTime` 5) | Second-hand speed reuses the existing resale time, and today says "Not enough ads read again" (5.4) |
| Telegram is wired: `TelegramSender` (`src/GeDeals.Valuation/TelegramSender.cs`) posts plain-text `sendMessage`, cuts at 4096 characters, never puts an exception text in an error; reads `Telegram:BotToken` and `Telegram:ChatId` from configuration, which is loaded once at start (`Program.cs:11`). `CopyTelegram` writes to the log on a copy. `AlertDispatcher` saves first, then sends at most `TelegramMaxPerRun` 10. `/api/status` `telegramConnected` false. Alerts: 102 Health, 7 Deal, 5 ShopPrice, all NotSent; nothing ever sent. `AlertKind` is only Deal, Health, ShopPrice (`Model/Enums.cs:149`); the brief, My list, chances, hold-or-sell and niches are all ShopPrice, told apart by `Code`, `ShopTargetId` or `FlipId` | A token saved from a screen must be read at each send (no restart of the live app). Switching on must not send the 114 old alerts. Kinds of message are told apart by the fields that already exist (7.3) |
| `KeyStore` (`src/GeDeals.Core/Config/KeyStore.cs`) writes only the part `Keys` of the secrets file, atomically, reads at every `Get`, keeps only string fields, and refuses on a copy. `KeysTests` prove the real file keeps its SHA-256 | The Telegram token and chat id go into `Keys:telegram` as strings (7.2) |
| Saved searches are name and path only (`ShopSettings.SavedSearches`, `Model/Shops.cs:130`), 0 today. Price drops come from `ShopTarget` (My list), 0 today. The 0.12 Save search dialog makes a "Tell me when" only for a search that maps to one kind | "Saved search price drops": for a search that maps to one kind, the My list line Save search makes; for any other saved search of shop goods, the new like-for-like drops of `price_changes` of the goods the search finds (7.2). No new kind of saved search |
| Flips (0.9): buy price, bought at and where, pieces, planned, `ActualCosts` (name, amount), `SellingFeePct`, `Sales` (day, pieces, amount, where), `HopedPriceGel`, `SellBy`, `Evidence` (`ResellReason`: OtherShop, OwnHistory, SeenBefore, Used, Season, ShopSays) (`Entities/Valuation.cs:192-227`). `FlipResults` gives real profit, days held and the result per reason from 5 cases (`MinFlipsForReason`, `FlipResults.cs:13`). 0 flips today. No files, no costs outside a purchase, no month or year | The books reuse flips; one new table for other costs and one for receipts (8.5) |
| Verdicts, ideas and the budget are computed live; niches keep only the current state; briefs are kept 60 days; `AdviceHistory` is append-only but only for second-hand | Nothing keeps "this idea was shown on day X at price Y" for 90 days: `TRUST` needs a new append-only table (6.5) |
| "When to buy" (`/api/resell/seasons`) uses Geostat CPI over 16 years: official outside data, not ours. Our own: 7 days, 760 like changes, shop offers (`reduced`, `offer_from`/`until`; 118 offer starts or ends since yesterday). The Labour Code holidays are in `src/GeDeals.Core/Abroad/import-rules.json` for 2026 to 2028 | Our own timing is a separate section with its own words, beside Geostat and never mixed with it (10) |
| Sell inputs exist: the cheapest current shop price (`ShopNowDto`), used prices of a product (`/resell/secondhand/{productId}`), break-even and hold-or-sell (`FlipHold`), `HopedPriceGel`, `SellingFeePct`, kind names in English and Georgian (`src/GeDeals.Core/Shops/shop-kinds.json`), the second-hand sites and the category tree (`src/GeDeals.Core/Catalog/category-tree.json`). Ads per site and category: gancxadebebi 825 (computers 120, collectibles 81, tools-building 64 …), ssge 239 (frozen since 2 Dec) | `SELL` needs no new table, only a nullable jsonb on flips for his choices (9.5) |
| Official limits read on matsne on 2026-12-10: VAT registration at 100,000 GEL in any 12 months in a row (Art. 165, read in the code's PDF: the web pages stop at Art. 152 in English and inside Art. 129¹ in Georgian), a gain from a sale outside a business declared by the 15th of the next month (Art. 153(12), PDF), micro business 30,000 GEL a year (Art. 84-87), small business 1% up to 500,000 GEL (Art. 90), records 3 years from the year's end (Art. 4, 43, 72), own assets held over 2 years exempt (Art. 82). The 0.11 research cited Art. 157 for VAT: corrected | The limits note shows only these, with source and date (8.3) |
| What ties the app to this PC: `LocalOnly.Listen` binds `IPAddress.Loopback` in code; only Host 127.0.0.1 or localhost and only same-origin changes (`LocalOnly.cs`); no login; `Backup.PgDump` is `ge-deal-tools/postgres/pgsql/bin/pg_dump.exe` (`Worker/Backup.cs:26`) and `pg_restore.exe` beside it (`:145`); `ProjectPaths.Root` looks for `GeDeals.sln`; `ProjectPaths.Tools` is under the user profile; "a copy" is decided by the port (`AppHost.IsCopy`); the app refuses `ge_deals` on any port but 5080; the extension is allowed only for `127.0.0.1:5080` | Server mode changes each of these only when it is set, and a test proves the defaults (11) |
| 23 migrations, the last `20261209022229_Version012Changes`. `ShopMigrationTests` checks that migrations only add. Daily dumps leave out only the rows of `abroad_offers` | Three new migrations, each only adds (12) |

## 3. Which features, and which were left out

| Idea | Value / effort | In 0.13? | Why |
|---|---|---|---|
| Disappearances kept as events, counted only when clean | high (it is the only sign of selling we have) / medium | **Yes, `GONE`** | Chosen. Must start early: it learns only from days after it exists |
| Ideas written down and judged after 7/30/90 days | high / medium | **Yes, `TRUST`** | Chosen. Same: no history can be made later |
| Telegram with the owner's own bot | high / small (the sender exists) | **Yes, `PHONE`** | Chosen |
| Books: months, year, other costs, receipts, limits note | high / medium | **Yes, `BOOKS`** | Chosen |
| Help me sell: price range, ad text, where to post | medium / small | **Yes, `SELL`** | Chosen; built from data that exists |
| When prices move, from our own history | low now, grows with time / small | **Yes, `TIMING`** | Chosen; mostly "Not enough history yet" for months |
| Server mode, login, package, guide | low now / medium | **Yes, `SERVER`** | Chosen; nothing rented or deployed |
| Stock "sold out" as a sign of selling | low / small | No | Noise: back in stock is more common than sold out (section 2) |
| AI-written ad text | medium / medium | No | A template from his choices and the facts is enough and sends nothing out; no outside service (9.2) |
| The app posting the ad, or reading replies | — | No | He posts himself; replies would be buyer data |
| A two-way bot (commands from the phone) | low / medium | No | Only messages out, plus the one-time link (7.2) |
| Telling a tax amount or filing | — | No | We are not tax advisers; only limits with sources (8.3) |
| New markets or sources | — | No | Markets stay Georgia and the USA; no new reading |

## 4. What all seven share

### 4.1 Where things go

| Feature | Where | Address |
|---|---|---|
| `GONE` | A new Dashboards tab **Disappeared**; a block "How fast it disappears" on a product page (under Price over time); a tag "Goes fast" or "Goes slow" on idea rows when a kind has a verdict | `/dashboards/gone` |
| `TRUST` | A new Resell tab **How ideas did** | `/resell/ideas-results` |
| `PHONE` | A Settings card **Messages on your phone (Telegram)** | `/settings#phone` |
| `BOOKS` | A new Resell tab **Books**; the My money tile and view link to it | `/resell/books`, `/resell/books/{year}` |
| `SELL` | A button **Help me sell** on every purchase that is not all sold (My purchases, and Hold or sell) | `/resell/purchases/{id}/sell` |
| `TIMING` | The Resell tab **When to buy** gets a segmented control: **From our prices** (new, first) and **Official prices (Geostat)** (as now); a link "When does it move?" on a product page | `/resell/seasons?view=ours` |
| `SERVER` | No screen in local mode. In server mode only a sign-in page and "Sign out" in Settings | `/sign-in` |

**Tabs.** Dashboards goes from 6 to 7 tabs, so the More rule of DESIGN.md applies (4 visible plus More): Product prices, Biggest changes, Prices by kind, My money, then More: Disappeared, Data health, USA vs Georgia. Data health stays one click away through the Home tile and the sidebar line. This moves Data health under More: decision 2 of 17.1. Resell goes from 8 to 10 tabs: Spend my budget, Ideas, My purchases, Niches, then More: Books, How ideas did, When to buy, From the USA, Costs, Money brief. When the current page is under More, the button reads "More: Books".

### 4.2 Honest wording on every new view

- "Asking prices, not sales." on every view of `GONE`, `TRUST` and `TIMING`.
- `GONE`: "disappeared" and "goes fast / goes slow", never "sold", "sells" or "demand". The lead line: "A shop offer that disappeared may have sold, sold out, or moved. We count only cases we can trust."
- Every number names its cases: "12 of 24 disappeared within 14 days (24 cases, first seen 12 Dec to 3 Jan)".
- "Too early to say: from <day>." with the day computed from the rule (DESIGN.md, the marker). "Not enough history yet: from <day>" in `TIMING` (same component, `TooEarly`).
- Every price carries its age (`Age`), also in the ad helper and in messages ("seen 2 h ago").
- `SELL`: "This is a suggestion, not a forecast." `BOOKS`: "We are not tax advisers." `TIMING`: "From our own prices. Official prices are in the other view."

### 4.3 Layout

Each new view follows DESIGN.md, Dashboards: a title and one lead line; one filter row; a KPI row of 2 to 4 stat tiles; one chart card with "Show as table"; then the table. Charts follow the dataviz skill (loaded before any chart is drawn) and the Charts rules of DESIGN.md; no new colour token is needed (series, `down`/`up`, `flat`, heat ramp). Every view is checked in light and dark, at 1280 and 390 px, with the keyboard only, and with reduced motion.

### 4.4 Data and speed

New jobs read no site. They work by marks (by id or by day, like the `Changes` job) and only add rows. Each is timed on a copy restored from a dump, never on `ge_deals`. Limit as in 0.12: each new endpoint median under 300 ms and none over 500 ms on the copy; each job run under 30 s.

## 5. GONE: goods that disappear

### 5.1 What the owner sees and chooses

**Dashboards, Disappeared** (`/dashboards/gone`):

- Filter row: **Kind** (list of kinds with at least one clean case, "All kinds" first), **Window** (segmented: 14 days, 30 days), **Shops** ("All shops" or one shop, list).
- KPI tiles: **Cases we can count** ("412", age "as of today 06:00"); **Disappeared within 14 days** ("38%", "157 of 412"); **Median days until it disappeared** ("6 days", "of 157 that disappeared"); **Left out** ("1,920", "rotating lists, aggregators, sites with trouble; see why").
- Chart: ranked horizontal bars, one per kind, the share that disappeared within the window, on one zero baseline, at most 20 kinds, each bar labelled with "x of n". Kinds below the case minimum are not drawn and are listed under the chart ("14 kinds have too few cases"). Colour `series` only (one measure); no direction colours.
- Table: kind, cases, disappeared within 14 days (n and %), within 30 days, median days, came back, verdict ("Goes fast", "Goes slow", "In between", "Too early to say: from 2 Jan"), first and last day of the cases.
- "Why left out" (`details`): counts per reason (5.2).
- Before the rule is met for anything: the `TooEarly` notice "Too early to say: from <day>" and the table of left-out reasons, so the owner sees it is working.

**Product page**, block **How fast it disappears** (folded under Price over time): "Disappeared from 3 of 5 shops within 14 days (5 cases, 12 to 28 Dec)", or "Too early to say: from 2 Jan", or "Not enough cases: 2 of the 5 needed". Each case is a row: shop, first seen, last seen, noticed gone, came back (if so), all with dates.

**Idea rows** (Ideas, Spend my budget, Niches): a tag "Goes fast" or "Goes slow" only when the kind has that verdict, with its tooltip "Disappeared within 14 days: 12 of 24 cases".

**Second-hand product** (`/market`, Check a price): the existing "Resale time" line stays; when there is nothing to count it says "Not enough ads read again" (5.4).

### 5.2 Rules and numbers

A disappearance is **clean** (counted) when all of these hold:

1. **We saw it appear.** The item was first seen after the first whole round of its list (the first `list_rounds` row of the list; a good first seen on that day or before is left out, "was already on sale when we began"). Per list, so a list the site gets later does not change the cases of its other lists.
2. **We noticed it soon.** Noticed gone (`gone_on`) at most 3 days after it was last seen (`last_seen_on`). Otherwise: "read too rarely to say when".
3. **The site had no trouble.** No error, block, stop, "page changed" or "fewer goods" day for the site (`source_days`) between first seen and noticed gone, and the list was not closed or moved. Otherwise: "site had trouble".
4. **Not an aggregator.** pricechek and ekalata say "shop no longer listed", not that the shop lost the good. Left out: "aggregator".
5. **The list does not rotate.** Only for lists with at least **30 live items** (on a smaller list one disappearance is already a large share). For each such list and round: if more than **30%** of the list's live items go in one round **and** at least a third of those are seen again in the next round, every item gone from it in that round is "list changes a lot". The return is the sign: a list that only shows a part of its goods each round brings them back; a kind that really goes fast does not, and its round of up to 10 days may well lose 30% (section 2). A list flagged in 2 of its last 3 rounds stays flagged for 60 days (mira.ge "all": 53% in one round, 696 of 1,082 cards per round; whether a third come back is checked on the copy, section 15 part 8).
6. **It did not come back.** If it is seen again within **14 days** of `gone_on`, the case is removed and counted as "came back". A case counts only once **14 days** have passed since `gone_on` ("waiting to see if it comes back" until then).
7. **One count per item and shop.** A later second disappearance of the same item counts on its own only after it came back and stayed 14 days.

**Days until it disappeared** = `last_seen_on − first_seen_on + 1` (the last day we saw it on sale). The true day lies between the last look and the day noticed (at most 3 days apart by rule 2); the table shows both days.

**The cohort, so goods still on sale count too.** A share is taken over every clean item first seen in the period (the same rules 1, 2, 3, 4, 5), at least `window` + 3 + 14 days ago, whether it disappeared or not. The 3 + 14 is the longest wait of a good that goes on the window's last day: up to 3 days until it is noticed (rule 2), then 14 days until it counts (rule 6). A shorter wait would keep such goods in the cohort as "still on sale" and push the share down.

**Rule 2 in the cohort.** Rule 2 is about the item's list, not only the item: an item still on sale cannot fail it, so on a list read every 6 days every disappearance would fail it while every unsold item stayed in the cohort, and the share would be far too low (a false "Goes slow"). So:

- An item enters the cohort only when its list was read **at most 3 days apart** over the item's time (first seen until noticed gone, or until the cohort day): every gap between two `list_rounds.round_done_on` of its list in that time is ≤ 3 days. Otherwise it is left out as "read too rarely to say when", whether it disappeared or not.
- A disappeared item that still fails rule 2 (one slow round on a fast list) leaves the cohort too, with the same reason. Count and cohort always use the same rules.

This leaves out today's slow-read sites (`roundDays` 4 days or more for 100 of 275 sites, section 2) until they are read more often; the left-out table says how many, and "Not enough cases" is shown rather than a verdict from the fast sites alone being called the whole kind's (the kind's tooltip names how many of its shops count). "Disappeared within 14 days" = clean disappearances with days ≤ 14 / that cohort. Without the cohort the median would only see the goods that went, and every kind would look fast.

**Verdicts** (per kind; per product the same with lower minimums):

| Verdict | Rule |
|---|---|
| Goes fast | cohort ≥ 20 items from ≥ 3 shops, and ≥ 50% disappeared within 14 days |
| Goes slow | cohort ≥ 20 items from ≥ 3 shops, and ≤ 10% disappeared within 30 days |
| In between | cohort ≥ 20 from ≥ 3 shops, neither of the above |
| Not enough cases | cohort below 20 (product: below 5 items or 2 shops): "Not enough cases: 7 of the 20 needed" |
| Too early to say: from <day> | No cohort item is old enough: the day is the first clean first-seen day + window + 3 + 14 |

These thresholds are proposals; they are checked on the copy (section 15, part 5) and changed in this plan if most kinds land in one verdict.

**When it can first say something.** Clean first-seen days start the day after the first whole round of each list (4 to 10 Dec for most; 74 sites have none yet). A 14-day share then needs 14 + 3 + 14 days: about **9 Jan 2027** for the first kinds, later for slow-read sites. Expect "Too early to say" everywhere in December.

### 5.3 Honest wording

- Title "Disappeared"; lead line "A shop offer that disappeared may have sold, sold out, or moved. We count only cases we can trust."; the chart note "Shop offers we saw appear and then disappear. Not sales."
- "Goes fast" carries its numbers in its tooltip and accessible name.
- Left-out reasons in plain words: "was already on sale when we began", "read too rarely to say when", "site had trouble", "aggregator: says only that a shop is no longer listed", "list changes a lot", "came back", "waiting to see if it comes back".

### 5.4 Second-hand

No new code path: the existing resale time of a second-hand product (`ResaleTimeDto`, removed ads with `RemovedAt`, at least `MinRemovedForResaleTime` 5) is shown as it is. With 0 removed ads today its state is "not enough", worded "Not enough ads read again" (it was "Not enough data"). The Disappeared view has a line under the table: "Second-hand: 6 of 7 sites are stopped; gancxadebebi has not seen an ad go yet." (count of Removed listings in the answer). No new reading and no new source.

### 5.5 API and database

Migration **`Version013Gone`** (only adds):

| Table | Columns |
|---|---|
| `item_disappearances` | `id` bigserial; `item_id` → `shop_items` **ON DELETE CASCADE** (derived, as `price_changes`); `product_id` bigint; `kind_code` text null; `source_code` text; `list_key` text null; `first_seen_on`, `last_seen_on`, `gone_on` date; `back_on` date null; `round_share` numeric null (share of the list gone in that round); `why_left_out` text null (`started_before`, `rare_reads`, `site_trouble`, `aggregator`, `rotating_list`; `came_back` is told by `back_on`); `backfilled` bool; `written_at` timestamptz. Indexes: (`kind_code`, `gone_on`), (`product_id`), (`item_id`) where `back_on` is null |
| `list_rounds` | key (`source_code`, `list_key`, `round_done_on`); `live_items`, `gone_items` int; `back_next_round` int null (of the gone ones, how many were seen again in the next round; set when that round ends); `rotating` bool null (null until the next round ends). One row per finished round, written in `GoneAsync`. Needed by rule 5 |

Writers:

- `ShopReader.GoneAsync` (the static one, `ShopReader.cs:522-527`) adds one `item_disappearances` row per item it marks, in the same transaction, with `why_left_out` worked out from what it knows then (aggregator, started before, rare reads, rotating list via `list_rounds`). Site trouble is checked when counted (it may come after).
- `ShopIngestor` at `:98` and `:447`: when `GoneOn` was set and is cleared, the open row of that item gets `back_on` = today.
- **Backfill** at the first start of 0.13 (in the migration's data step, or a one-time job): one row per item that has `gone_on` today (890 on 10 Dec), `backfilled` true, `last_seen_on` from `SeenOn`. Their return is recorded from then on; returns before 0.13 are lost and the view says "Disappearances before <upgrade day> are partly lost".

Endpoints (`GET`, DTOs in `types.ts`, `ContractTests`):

- `/api/dashboards/gone?kind=&window=14|30&shop=` → `{ asOf, cases, cohort, within14, within30, medianDays, leftOut: { reason: count }, kinds: [{ kind, name, cohort, shops, within14, within30, medianDays, cameBack, verdict, tooEarlyFrom, firstDay, lastDay }], secondHand: { removed, sitesRead, sitesStopped } }`.
- `/api/shops/products/{id}/gone` → `{ verdict, cohort, shops, within14, tooEarlyFrom, cases: [{ shop, firstSeen, lastSeen, goneOn, backOn, leftOut }] }`.
- Idea DTOs get `speed: "fast" | "slow" | null` and `speedNote` (no new endpoint).

### 5.6 Tests

`.NET` **`DisappearanceTests`** (test database, made-up site "s" with one list "a" of 10 items, rounds on 12 and 15 Dec):

1. Item first seen 13 Dec, last seen 14 Dec, the round of 15 Dec misses it: one row, `first_seen_on` 13 Dec, `last_seen_on` 14 Dec, `gone_on` 15 Dec, days 2, `why_left_out` null.
2. Item first seen 4 Dec (before the first round of 12 Dec): `started_before`.
3. Last seen 10 Dec, noticed 15 Dec (5 days): `rare_reads`.
4. Rotation (a list "b" of 40 items besides "a"): 13 of 40 go in one round (32.5% > 30%) and 5 are seen again in the next round: all 13 `rotating_list`, `list_rounds.rotating` true; 13 go and 1 comes back: not rotating (12 stay counted); 12 of 40 (30%) go and all come back: not rotating; on list "a" (10 items, below 30) 4 of 10 go and 2 come back: not rotating.
5. A pricechek item marked by `GoneFromPageAsync`: `aggregator`.
6. Seen again on 20 Dec: `back_on` 20 Dec; not counted; counted in `cameBack`. Seen again on 1 Jan (17 days): stays counted.
7. A `source_days` row with status error on 14 Dec: the case of item 1 is left out as `site_trouble` in the answer.
8. **Cohort**: 20 clean items of 3 shops, kind "phones", first seen 13 Dec, 10 disappear within 14 days: on 13 Jan (13 Dec + 14 + 3 + 14) `within14` 50%, verdict Goes fast; 19 items: "Not enough cases: 19 of the 20 needed"; on 20 Dec: `tooEarlyFrom` 13 Jan.
   **Last day of the window**: one item first seen 13 Dec, last seen 26 Dec (day 14), noticed gone 29 Dec. On 10 Jan it is in no cohort (too young) and not counted as "still on sale"; on 13 Jan it is in the cohort and counts as disappeared within 14 days.
9. Goes slow: 20 items, 2 disappear within 30 days (10%): Goes slow; 3 (15%): In between.
   **Slow list**: a list "c" read every 6 days (rounds 12, 18, 24 Dec …), 20 items of 3 shops first seen 13 Dec, 10 of them disappear: every one of the 20 is left out as `rare_reads` (the 10 unsold ones too), the kind gets "Not enough cases: 0 of the 20 needed" and never "Goes slow". The same 20 on a list read every 3 days: 10 of 20 disappeared, Goes fast. A fast list with one 5-day gap between first seen and noticed gone: that item leaves both the count and the cohort.
10. Backfill: 3 items with `gone_on` give 3 rows `backfilled` true; running it again adds none.
11. Deleting a site deletes its rows (cascade); old tables have the same content after the migration (`ShopMigrationTests`, `Version013Gone`).

Web (`dashboards.test.tsx`, new cases): `early` scenario shows "Too early to say: from 9 Jan" and the left-out table; `full` shows bars with "x of n" labels and the same numbers in the table; no text on the view matches `/\bsold\b|\bsells\b/i`; the Dashboards bar has 4 tabs and "More", and on `/dashboards/gone` the button reads "More: Disappeared"; old `/dashboards/data` links still open Data health.

## 6. TRUST: how ideas turned out

### 6.1 What the owner sees and chooses

**Resell, How ideas did** (`/resell/ideas-results`):

- Filter row: **After** (segmented 7 days, 30 days, 90 days; 7 at first), **Kind of idea** (All, Chances, Budget lines, Niche ideas, Good prices, From the USA, Hold or sell).
- KPI tiles: **Ideas judged** ("63", "of 210 written down since 12 Dec"); **Held up** ("41 of 63"); **Median change of the price it was compared to** ("−2%"); **Real purchases with a result** ("0", link to My purchases).
- Chart: one segmented bar per kind of idea (held up / shrank / gone / unknown), one shared zero baseline, counts as direct labels; the "unknown" part in `flat` with its label. No bar for a kind with fewer than 10 judged cases: its row says "Not enough cases: 4 of the 10 needed".
- Table: kind of idea, written down, judged, held up, shrank, gone, unknown, median change, "Too early to say: from <day>" where the window has not passed.
- A second table, folded, **Every idea**: day, kind, product, price then (with age then), price it was compared to, after 7/30/90 days (each with its day), result. 20 a page.
- **Real purchases**: the existing `FlipResults` per reason (from 5 sold purchases per reason), in lari: "This is what you really made."

### 6.2 Rules and numbers

**What is written down** (one row per kind of idea, thing and day; at most once a day):

| Kind of idea | Written by | When | Thing | Price | Compared to |
|---|---|---|---|---|---|
| Chance | `ChanceService` | when a chance is made | item | its price | the reference of the chance (the sell price the budget used) |
| Budget line | job `Brief` | once a day, the lines of Spend my budget at the saved choice (default 2,000 ₾) | item | buy price | the line's careful selling price |
| Niche idea | `NicheFinder` | when a niche is first shown (`FirstShownOn`) | niche key and kind | — | its sign |
| Good price | job `Brief` | once a day, the good-price finds new that day, at most **200**, largest gap first | item | its price | the usual price of the verdict |
| From the USA | job `Brief`, only while the USA is on | once a day, the ideas of `/resell/import` | eBay offer (product) | landed cost to resell | the cheapest Georgian shop |
| Hold or sell | job `Brief` | once a day, the advice of each held purchase | purchase | the cheapest shop price now | the purchase's break-even |

About 250 rows a day at most (200 good prices, about 20 budget lines, a few others): about 90,000 a year.

**How each is judged after 7, 30 and 90 days** (only asking prices seen at most 7 days before that day, like for like as in `IsLike`):

| Kind | Held up | Shrank | Gone | Unknown |
|---|---|---|---|---|
| Chance, Budget line, From the USA | the gap (compared-to now − price then) is still at least half of the gap then | the gap is above 0 but under half | the gap is 0 or less | no current price of the compared-to shops |
| Good price | no like-for-like asking price of the same product went more than 3% below it in the window | — | a price more than 3% lower appeared ("cheaper later") | the product was not read in the window |
| Niche idea | still shown with the same sign | shown with another sign | no longer shown | — |
| Hold or sell | "Hold": the cheapest shop price is not more than 3% lower; "Sell": it is not more than 3% higher | — | the other way | no current shop price |

"Median change" is the median of (compared-to price after / then − 1). The thing's own disappearance (`GONE`) is shown as a fact in Every idea, never as a result.

**Minimums.** A share and a bar need **10 judged cases** of that kind and window. A window is judged only when it has passed: marks from the first start of 0.13 (about 12 Dec) are judged at +7 about 19 Dec, +30 about 11 Jan, +90 about **12 Mar 2027**. Real purchases keep `MinFlipsForReason` 5.

**It is about asking prices, not profit**, except the Real purchases part.

### 6.3 Honest wording

Lead line: "Each idea is written down on the day it is shown and looked at again later. Asking prices, not sales: 'held up' means the price gap was still there, not that anyone earned it." Real purchases: "What you really made, from your own sales."

### 6.4 Job

Job **`Marks`**: daily from 07:00 (on its own, before the 08:00 brief), reads no site. It takes marks whose day + 7, + 30 or + 90 has come and that have no outcome for that window, 500 at a time by id, reads only those products' price periods, and adds one `idea_outcomes` row each. A failure waits an hour; a missed day is caught up next run, oldest first.

### 6.5 API and database

Migration **`Version013Marks`** (only adds):

| Table | Columns |
|---|---|
| `idea_marks` | `id` bigserial; `day` date; `kind` text (`chance`, `budget`, `niche`, `good`, `usa`, `hold`); `item_id` bigint null and `product_id` bigint null → **ON DELETE SET NULL** (a deleted site leaves the mark, judged "unknown"); `kind_code` text null; `niche_key` text null; `flip_id` int null → flips ON DELETE SET NULL; `price`, `reference` numeric null; `price_seen_at` timestamptz null; `reason` text null (`ResellReason` code, niche sign or advice); `source_code` text null; `written_at`. Once a day for each (`kind`, `day`, `item_id`, `product_id`, `niche_key`, `flip_id`) is kept by the code that adds marks, not by a unique index (a delete sets the keys of several marks of one day to null alike). Index (`day`) |
| `idea_outcomes` | key (`mark_id` → `idea_marks` CASCADE, `after_days` 7/30/90); `judged_on` date; `result` text (`held`, `shrank`, `gone`, `unknown`); `reference_now`, `lowest_now` numeric null; `change_pct` numeric null; `written_at` |

Both only grow; nothing in them is changed. The daily dump keeps them.

Endpoints: `/api/resell/ideas-results?after=7|30|90&kind=` → `{ asOf, written, judged, held, medianChangePct, medianOf, kinds: [{ kind, written, judged, held, shrank, gone, unknown, medianChangePct, medianOf, tooEarlyFrom, enough }], flips: FlipResultsDto }`; `/api/resell/ideas-results/rows?after=&kind=&page=` → rows of Every idea.

### 6.6 Tests

`.NET` **`IdeaMarksTests`**: a chance on 12 Dec, price 100 ₾, compared to 150 ₾: one mark; the same chance made again that day adds none. **Judging** on 19 Dec: compared-to shops now at 140 ₾ (gap 40 of 50): held; at 120 ₾ (gap 20): shrank; at 95 ₾: gone; no compared-to price seen since 11 Dec: unknown. A price seen 9 days before the judging day does not count. Good price 100 ₾: a like-for-like 98 ₾ appears: held (2%); 96 ₾: gone ("cheaper later"); a "from" price of 90 ₾ or another condition: ignored. Hold advice with cheapest 200 ₾: 195 ₾ after 30 days: held; 190 ₾: gone. Niche shown with sign A, after 7 days sign A: held; gone from the list: gone. **Cap**: 250 new good-price finds give 200 marks, the 200 largest gaps. **Job**: run twice on the same day adds nothing; a +30 window on day +29 is not judged; after two missed days both are caught up. **Delete**: deleting a site keeps the marks with `item_id` null and judges them unknown. **Endpoint**: 9 judged chances: `enough` false and no `held` share; 10: a share; `tooEarlyFrom` for +90 of a mark of 12 Dec is 12 Mar 2027. `ShopMigrationTests`: `Version013Marks` only adds.

Web: `ideas-results.test.tsx`: `early` shows "Too early to say: from 19 Dec" for 7 days and the 90-day choice shows "from 12 Mar 2027"; a kind with 4 judged cases has no bar and "Not enough cases: 4 of the 10 needed"; the bar parts add up to the judged count; the unknown part has a text label; "Real purchases" in `empty` links to My purchases; no "profit" word outside the Real purchases part.

## 7. PHONE: messages on the phone through Telegram

### 7.1 What the owner sees and chooses

**Settings, Messages on your phone (Telegram)**, a card with four steps. Each step is folded once done.

1. **Make your bot** (text and a link to https://core.telegram.org/bots/features#creating-a-new-bot): "In Telegram, open @BotFather, send /newbot, choose a name and a username that ends in 'bot', and copy the token it gives you. We never make an account for you."
2. **Paste the token**: a password field and **Check and save**. The app first checks its form (digits, a colon, then at least 30 letters, digits, `_` or `-`; spaces around it are cut): otherwise "This does not look like a bot token" and no call. Then it calls `getMe` once: "Token works: @your_bot" or "Telegram refused this token". The token is saved only when it works, and never sent back to the browser (only "set / not set" and the bot's username). Under it: "Saved in the secrets file on this PC. That file is in your OneDrive folder, so it goes to the cloud too. Anyone with the token can use your bot; if it may have leaked, send /token to @BotFather for a new one."
3. **Link my chat**: one button. The app shows a link `https://t.me/<bot>?start=<code>` (code: 16 characters A-Z and 0-9, new each time) and "Open the link on your phone and press Start. Waiting… (4:32 left)". It waits at most 5 minutes. Done: "Linked. We keep only the chat number, not your name." Other outcomes: "The code was not seen in 5 minutes. Try again."; "This bot sends its updates to another program (a webhook). [Switch it to this app]" (calls `deleteWebhook` only on that click).
4. **What to send** (switches, all **off** at first; they can be switched on only after steps 2 and 3):
   - Price drops of My list and saved searches. Under it, one line: "Saved searches: 5 can send price drops, 1 cannot. Only searches and kind lists of shop goods send them, with no condition or detail chosen." A search can send when its path is a shop list (`/shops/find` or `/shops/kind/:code`) with no `condition` and no `f.` fact in it (the drops are matched with the query of `/shops/prices`, which knows neither); second-hand and resell lists have no shop price changes to send, and the lists of offers and of the new year are not matched. "No saved searches yet" when there are none.
   - Good prices and new chances
   - Sites that stopped: **one message a day** at 09:00, silent
   - The money brief: a short line that it is ready, with counts
   - Hold or sell: when shops fall below what you need
   - and **Most messages a day**: 10, 20 (default), 50. Under it, when the limit held some back today: "Not sent today because of the limit: 7. They are in the app."
   Then **Send a test message** (the only send he starts by hand) and **Remove Telegram** (danger style; "Removes the token and chat from this PC. To stop the bot for good, use /revoke or /token in @BotFather.").

On a copy of the app every button answers "Only in the real app on port 5080" (409), as the US keys do.

**Messages hold only what he chose.** Examples (plain text, no `parse_mode`):

- My list: "TV Samsung 55\" QE55Q60: 1,299 ₾ at Zoommer (was 1,449 ₾), seen 2 h ago. https://zoommer.ge/…"
- Saved search: "Saved search 'Boots 42': Nike Air 189 ₾ at Megasport (was 229 ₾), seen 3 h ago. https://… And 2 more in the app."
- Good price / chance: "Good price: Nike vest 155.50 ₾ at Dressup, seen today 09:12. Usual 210 ₾. https://…"
- Sites: "3 sites stopped since yesterday: Mydepo, … Open Data health on your PC." (`disable_notification`)
- Brief: "Your brief of 11 Dec is ready: 3 chances, 2 purchases need you. Open it on your PC."
- Hold or sell: "Hold or sell: Shops now ask 820 ₾ for iPhone 13 128GB (seen 3 h ago), below what you need. Your numbers are in the app."

Never in a message: seller data, his buying prices, break-even, money totals, profit, receipts, keys. The link goes to the shop's page (it works on the phone); the app's own address (127.0.0.1) works only on this PC, so messages say "on your PC" instead of linking to it.

### 7.2 Rules and numbers

- **Token and chat in `Keys:telegram`** of the secrets file (`KeyStore`, strings: `botToken`, `chatId`, `botName`). `TelegramSender` reads them through `KeyStore.Get("telegram")` **at every send**, then falls back to the old `Telegram:BotToken` / `Telegram:ChatId` of configuration. So a token saved from the screen works at once, without a restart of the live app. Remove deletes only `Keys:telegram`; if the old section is also set, the card says "There is also a token in the part 'Telegram' of the secrets file. Remove it there by hand." (`KeyStore` writes only `Keys`).
- **Chat id** is stored as a string (Telegram ids have up to 52 significant bits; never an `int`).
- **Linking**: `getUpdates` with `timeout=10` (a constant `LinkPollSeconds`), `offset` moving forward, again and again for at most 5 minutes, on the same `HttpClient` with its 15 s timeout and `RemoveAllLoggers`. Telegram holds a long poll open for its whole timeout, so the poll must end at least 5 s before the client gives up; a longer poll would end every time as "Telegram did not answer in time" and never link; only a **private** chat whose text is exactly `/start <code>` is accepted; then one more `getUpdates` with `offset` = last + 1 to confirm. First name and username of the sender are never stored. A group chat, a wrong code or an expired code is ignored. A 409 from `getUpdates` means a webhook: say so, offer the switch.
- **Nothing old is sent.** `AppSettings.Phone.OnSince` is set when the first kind is switched on; only alerts created after it, of a chosen kind, go out. The 114 alerts of today stay "not sent".
- **Saved search drops.** After each `PriceChanges.FindAsync` run (`JobRunner.cs:286`), the new rows that are drops (like for like, as the Dashboards use them; never a "check first" change) are matched to each saved search whose path is a shop list: the path's filters become the same query `/api/shops/prices` takes (`IShopViewService.GetPricesAsync`), narrowed to the products of the new drops by an internal `ProductIds` filter (not in the API), so one query per search per run. One alert per search per run (`ShopPrice`, `Code` "savedSearch", the search name), listing at most 3 drops, cheapest first, with "and 4 more in the app". A drop already sent for a My list line that day is not sent again. All under the day's limit. Only drops written after `onSince`.
- **Which alert is which kind** (no new `AlertKind`): My list = `ShopPrice` with `ShopTargetId`; saved search = `ShopPrice` with the "savedSearch" `Code`; chance and good price = `ShopPrice` with the chance `Code` (and `Deal` for second-hand deals); hold or sell = `ShopPrice` with `FlipId`; brief = `ShopPrice` with the brief `Code`; sites = `Health`, never sent one by one, only the daily summary (a new alert `Code` "healthDay", made at 09:00 from the "new since yesterday" rule of 0.12 5.1, only when it is not 0). The phone text is made apart from the in-app text (`Alert.Text` stays as now) by a small `PhoneText` per kind, so the in-app message can keep its numbers while the phone text holds only the allowed fields.
- **Limits**: one message a second; `TelegramMaxPerRun` 10 per run as now; most per day from the choice (10/20/50), the rest "not sent: limit_reached". The message that reaches the day's limit ends with a line "This is the last message today (limit 20). The rest are in the app on your PC." (how many more will come that day is not known then); the card shows how many were held back today (`heldToday`, the count of "limit_reached" alerts of the day). On **429**: wait `retry_after` once if it is at most 30 s, else "Failed: Telegram asked to wait". On **403**: "Telegram refused: the bot was blocked or the token is wrong", never Telegram's own description.
- **Token form.** Checked before any call with `^\d+:[A-Za-z0-9_-]{30,}$` after trimming; otherwise 400 "This does not look like a bot token". So no pasted `/`, `?`, `#` or space can change the request path. **Any** answer of `getMe` but 200 with `ok` true (401, 404 for a mistyped token, others) is "Telegram refused this token"; a timeout or no network is "Telegram could not be reached" and nothing is saved.
- **No token in any log, answer, row or error.** `RemoveAllLoggers` stays on its `HttpClient` (`ValuationRegistration.cs:35`). The link code is not secret but is not logged either.
- **Copy guard** stays (`CopyTelegram`); `KeyStore` already refuses on a copy.

### 7.3 API

All below `/api/telegram`, changes same-origin as now:

| Request | Answer |
|---|---|
| `GET` | `{ tokenSet, botName, chatLinked, oldPlaceSet, kinds, perDay, heldToday, onSince, isCopy, lastSent, lastError }` |
| `PUT /token` `{ token }` | 200 `{ botName }` after `getMe` ok; 400 `{ error: "form" }` before any call; 400 `{ error: "refused" }` on any other answer of `getMe`; 502 `{ error: "unreachable" }`; 409 on a copy |
| `POST /link` | `{ link, until }` (starts waiting; one at a time) |
| `GET /link` | `{ state: "waiting" | "linked" | "expired" | "webhook" | "refused", secondsLeft }` |
| `POST /webhook-off` | calls `deleteWebhook` (only from the button) |
| `PUT /kinds` `{ kinds, perDay }` | sets `AppSettings.Phone`; sets `onSince` the first time; 400 without a token and chat |
| `POST /test` | sends "Test from GE Deal Tracker. Messages work." |
| `DELETE` | removes `Keys:telegram`, switches every kind off |

`AppSettings` gets `Phone { Kinds: [], PerDay: 20, OnSince: null }` (old JSON reads as all off). `/api/status` `telegramConnected` reads the same place.

### 7.4 Tests

`.NET` **`TelegramTests`** with a stub `HttpMessageHandler` (recorded answers only) and the temporary `KeyStore` of `ApiFactory`:

1. `getMe` ok → token saved, answer holds `botName` and no token; `getMe` 401 → 400 "refused", nothing saved; `getMe` 404 → 400 "refused", nothing saved. Form: `123:abc/../sendMessage`, a token with `?` or `#`, one with a space inside, and `abc` → 400 "form" and the stub handler got **no** request; a valid token with spaces around it is trimmed and works.
2. Link: the `getUpdates` request carries `timeout=10`, and `LinkPollSeconds` + 5 s ≤ the `Timeout` of the Telegram `HttpClient` as registered (read from the test host's `IHttpClientFactory`, not a copy of the number). Updates with a private chat "/start ABCD…" (the right code) → chat id saved as a string; the same code from a group chat → ignored; a wrong code → ignored; the right code after 5 minutes → "expired"; after linking one more call with `offset` last + 1 was made. No first name or username is in the secrets file.
3. `getUpdates` 409 → state "webhook"; `deleteWebhook` is called only after `POST /webhook-off`.
4. Send: ok → Sent; 429 with `retry_after` 3 → waits once, then Sent; 429 with `retry_after` 60 → Failed "Telegram asked to wait"; 403 → "Telegram refused: the bot was blocked or the token is wrong".
5. **Nothing old**: 114 alerts before `onSince`, 2 after of a chosen kind, 1 after of another kind: exactly 2 requests.
6. **Health**: 36 health alerts in a day → no single send; one "healthDay" at 09:00, `disable_notification` true; with 0 new problems none.
7. **Phone text**: a hold-or-sell alert of a purchase bought at 700 ₾ with break-even 760 ₾: the request body contains neither "700" nor "760"; a My list text contains price, old price, shop, age and link.
8. **Per day** 20: the 20th message ends with "This is the last message today (limit 20)"; the 19th does not; the 21st and 22nd are "limit_reached" and `GET /api/telegram` says `heldToday` 2; the next day it is 0. One a second: two sends are at least 1 s apart (fake clock).
9. **Token never shown**: the token string is in no log line (test logger), no API answer, no `alerts` row, no `StatusDetail`.
10. **Fresh read**: after `PUT /token` and linking in the same process, `Configured` is true without a new host.
11. **Old place**: with only `Telegram:*` set in configuration, it sends with those; `oldPlaceSet` true.
12. **Copy**: on a copy every change answers 409 and a send goes to `CopyTelegram`.
12a. **Saved searches**: saved searches `/shops/find?q=nike&size=42` (words, many kinds) and `/shops/kind/boots?brand=x`, and a second-hand one; 3 new drops (2 match the first, 1 the second) and 1 rise: exactly 2 alerts "savedSearch" (one per matching search, none for the second-hand one, none for the rise); the first lists 2 drops cheapest first; a drop also sent that day for a My list line is not in it; a "check first" change is not sent; drops written before `onSince` are not sent.
13. **Real file**: the SHA-256 of the real `.secrets/appsettings.Local.json` is the same before and after the class (as `KeysTests`).
14. **No real call**: the test handler fails the test on any request it was not given; the test host has no `HttpClient` for Telegram without the stub.

Web: `settings-phone.test.tsx`: the four steps; the token field is `type=password` and its value is never in a later request or the DOM after Save; the kinds switches are disabled until linked; the first switch reads "Price drops of My list and saved searches" and, with 5 saved shop searches (one kind or many) and 1 second-hand search in the mock, the line "Saved searches: 5 can send price drops, 1 cannot. Only searches and kind lists of shop goods send them, with no condition or detail chosen."; a search with `condition` or `f.` cannot, nor one of `/shops/offers`; no text says a search over many kinds cannot send; with none, "No saved searches yet"; `heldToday` 7 shows "Not sent today because of the limit: 7"; the waiting text counts down from 5:00; "Remove Telegram" asks once; on a copy (mock) the buttons say "Only in the real app on port 5080".

## 8. BOOKS: purchases, sales, costs, receipts, limits

### 8.1 What the owner sees and chooses

**Resell, Books** (`/resell/books`):

- Filter row: **Year** (list: years with entries, this year first), **Show** (segmented: Months, Whole year).
- KPI tiles for the year so far: **Money in from sales** ("4,280 ₾"); **Money out** (bought + costs; "3,150 ₾"); **Result on what sold** ("+612 ₾", "after costs and fees"); **Pieces held at year end / now** ("7, cost 1,240 ₾").
- Chart: the result per month as bars on a zero baseline, in `series` with a hairline at 0 (the `down`/`up` pair is for prices only); a negative month carries its minus sign and label. Months with nothing are empty, not 0.
- Table per month: bought, item costs, other costs, sold, fees, cost of what sold, result, pieces bought, pieces sold, median days held. Rows link to that month's lines.
- **Other costs**: a list and **Add a cost**: day (date field with the written date), **kind** (list: Transport, Fees and commissions, Ads, Packaging, Phone and internet, Other), amount in ₾, and an optional short note (80 characters, hint "No names or phone numbers"). Edit and delete on each row.
- **Receipts**: on each purchase row (My purchases) and each cost row: **Add receipt** (file chooser, PDF, JPG or PNG, at most 10 MB), the list of files with name, size and date, **Open**, **Remove**. Hint under Add receipt: "Your own papers; we never read inside them." Never shown anywhere else, never sent (decision 7 in 17.1).
- **Year summary** (`/resell/books/2026`): the year's totals, the months, sales by kind of thing and by where sold, held at year end, receipts count ("12 receipts, 3 purchases without one"), "Keep receipts of 2026 until the end of 2029" (Tax Code Art. 43, 72), and **Download CSV**.
- **Your status** (a list: I don't know (default), Not registered, Individual entrepreneur, Micro business, Small business, VAT payer). It changes only which limit notes show.
- **Limits** (8.3) as a notice above the tiles when one applies, and folded "Is this a business?" always.

**Landed cost into a purchase**: on "Cost of a US price" and a US idea, **Add as a purchase** fills a planned purchase with the landed parts as `ActualCosts` lines (Item, US tax, US shipping, Freight, Duty, VAT, Fees). He can edit them.

### 8.2 Rules and numbers

- **Money in** (month m) = sum of sale amounts with their day in m (`Sales`; or `SellPriceGel` at `SoldAt` when `Sales` is empty, as `FlipResults` does).
- **Money out** = buy prices of purchases (not planned) bought in m + their `ActualCosts` (which have no day of their own: counted in the month of purchase, said so in a hint) + other costs of m.
- **Fees** = `SellingFeePct` × each sale's amount.
- **Cost of what sold** = for each sale, pieces sold × (buy price + item costs) / pieces bought.
- **Result on what sold** = money in − fees − cost of what sold − other costs. The sum over all sold purchases equals `FlipResults.realProfit` minus other costs (tested).
- **Days held** = sale day − bought day, per piece sold; the median.
- Planned purchases are in no sum (as today). Before the first entry the view is the empty state "Nothing in the books yet" with links to My purchases and Add a cost.
- **CSV** (`/api/books/{year}.csv`, UTF-8 with BOM, comma, one row per line): `date, type (purchase|sale|item cost|other cost|fee), thing, kind, pieces, amount_gel, where, receipts`. No buyer or seller names exist to export.
- **Receipts**: stored at `%USERPROFILE%\ge-deal-tools\receipts\<year>\<guid>.<ext>` (outside OneDrive; in server mode `Paths:Data/receipts`). Accepted only when the file's first bytes match its type (`%PDF`, JPEG `FF D8 FF`, PNG `89 50 4E 47`), at most 10 MB each and 2 GB in all. The original name is cleaned (no path, at most 100 characters) and kept only as a label. Opened with `Content-Disposition: attachment` and the stored type, never inline HTML. The app never reads inside a file. Deleting a purchase or cost that has receipts asks "Delete its 2 receipts too?" first.
- **Backups of receipts**: `pg_dump` holds the rows, not the files. The daily backup job copies new receipt files into `backups\receipts\` (and to the second copy drive when chosen), by SHA-256, never deleting there. The weekly restore check also checks that every `receipts` row has a file in `backups\receipts` with the same SHA-256, and reports "2 receipt files missing" otherwise.

### 8.3 Limits note

Only rules of [research/georgia-seller-rules.md](research/georgia-seller-rules.md), with article, link and "read on 10 Dec 2026"; older than 12 months: "read over a year ago; check it again".

| Note | Shows when | Rule |
|---|---|---|
| VAT | sales in the last 12 months in a row reach 70,000 ₾ (70%), stronger (`warn`) from 90,000 ₾; any status but "VAT payer" | Register within 2 working days after supplies pass 100,000 ₾ in any 12 months in a row (Art. 165) |
| Micro business | status Micro business; sales this calendar year from 21,000 ₾ | 30,000 ₾ a year; ask for small business status within 15 days after passing it (Art. 84-87) |
| Small business | status Small business; from 350,000 ₾ | 1% up to 500,000 ₾, 3% from the month it is passed; the status ends after 2 years over (Art. 89, 90) |
| Is this a business? | always, folded | The four tests (repeated, independent, organised, for profit); things owned over 2 years and not used in a business are exempt when sold (Art. 82); "This is your judgement; we cannot count it" |
| Filing days | folded, under the months | Small business monthly by the 15th of the next month (Art. 91, 93); a gain from selling something outside a business, by the 15th of the next month (Art. 153(12), G6). Art. 153 and 165 are past the end of the matsne web pages; they were read in the PDF of the code (Georgian, amendments up to 28.10.2026, and English) on 10 Dec 2026, and the research file names that PDF as their source |

Each note says "Your sales as you typed them, not income as the law counts it." and ends with "We are not tax advisers. Ask the Revenue Service (rs.ge) or an accountant."

### 8.4 Honest wording

"Your own numbers, as you typed them." "Item costs count in the month you bought the thing." "This is what you really made." The word is **Result**, as My money uses it, never "profit" (DESIGN.md: never "profit" for a difference).

### 8.5 API and database

Migration **`Version013Money`** (only adds):

| Table / column | Columns |
|---|---|
| `money_entries` | `id` serial; `day` date; `kind` text (`transport`, `fees`, `ads`, `packaging`, `phone`, `other`); `amount_gel` numeric(12,2) > 0; `note` text null (≤ 80); `created_at` |
| `receipts` | `id` serial; `flip_id` int null → flips **RESTRICT**; `entry_id` int null → `money_entries` **RESTRICT**; check: exactly one of the two; `file_name` text; `content_type` text; `size_bytes` int; `sha256` char(64); `stored_name` text unique; `added_at` |
| `flips.sell_facts` | jsonb null (section 9) |

Endpoints: `GET /api/books?year=` (months and tiles), `GET /api/books/{year}` (year summary), `GET /api/books/{year}.csv`, `GET|POST /api/books/entries`, `PUT|DELETE /api/books/entries/{id}`, `POST /api/receipts` (multipart: `flipId` or `entryId`, `file`), `GET /api/receipts/{id}`, `DELETE /api/receipts/{id}`, `GET /api/books/limits`. `AppSettings` gets `Books { Status: "unknown" }`.

### 8.6 Tests

`.NET` **`BooksTests`**: purchase A on 5 Jan 2027, 2 pieces for 400 ₾, item costs 20 ₾, fee 5%; one piece sold on 20 Feb for 300 ₾; other cost 15 ₾ transport on 3 Feb. January: money out 420, result 0 (nothing sold). February: money in 300, fees 15, cost of what sold 210, other costs 15, result 60, days held 46. Year: result 60; equals `FlipResults.realProfit` (75) − other costs (15). A planned purchase: in no sum. A sale in `Sales` and `SellPriceGel` both set: `Sales` decides. CSV of 2027: 5 rows (purchase, item cost, sale, fee, other cost) with the same amounts; UTF-8 BOM.

**`ReceiptsTests`**: a PNG renamed `.pdf` → 400; a 10 MB + 1 byte file → 400; a file named `..\..\x.pdf` is stored under its GUID and listed as `x.pdf`; opening returns `attachment` and the stored type; deleting a purchase with receipts without the confirm flag → 409; with it → rows and files gone. The folder is a test temp folder, never the real one. **Backup**: after the daily job the backup mirror has the file with the same SHA-256; a missing mirror file makes the restore check say "1 receipt file missing".

**`LimitsTests`**: sales of 69,999 ₾ in the last 12 months → no VAT note; 70,000 ₾ → the note with "Art. 165" and "read on 10 Dec 2026"; 90,000 ₾ → `warn`; sales 13 months ago do not count; status "VAT payer" → no VAT note; status "Micro business" with 21,000 ₾ this year → the micro note; with "I don't know" → no micro note. Every note has the "not tax advisers" line. The filing note names Art. 91, 93 and 153 with "read on 10 Dec 2026"; the VAT note's source link is the PDF of the code (`matsne.gov.ge/ka/document/download/1043717/248/ge/pdf`), not the web page, which stops before Art. 165. Every rule in the rule list carries the day and the place it was read; no note cites a rule whose `checked` is not a date (G12 and G16 are in the list but shown as no note). A rule read 13 months before "today" (fake clock) → "check it again".

`ShopMigrationTests`: `Version013Money` adds only its two tables and the nullable column; old tables have the same content.

Web: `books.test.tsx`: `empty` → "Nothing in the books yet"; `full` → the month table equals the tiles' sums; the chart's table twin has the same numbers; Add a cost uses a select for kind and a date field with the written date; the receipt input accepts `.pdf,.jpg,.jpeg,.png`; the limits notice at 72,400 ₾ reads the article and date and "We are not tax advisers"; Download CSV links to `/api/books/2026.csv`.

## 9. SELL: help me sell

### 9.1 What the owner sees and chooses

From a purchase that is not all sold: **Help me sell** opens `/resell/purchases/{id}/sell`, a page of three parts.

**1. Asking price** (tiles and a short list of reasons):

- **Suggested asking price**: "1,150 to 1,240 ₾", and under it "Start at 1,240 ₾; people often offer about 5% less."
- **Reasons**, each with its age and cases: "Cheapest new in a shop: 1,299 ₾ at Zoommer, seen 2 h ago." "Used ads of the same model: middle 1,180 ₾ (14 ads, seen 1 to 9 Dec), the same as in My purchases." "What you need to break even: 1,150 ₾ (bought 1,050 ₾ + 40 ₾ costs + 5% fee)." "Your hoped price: 1,250 ₾."
- "This is a suggestion, not a forecast."

**2. Ad text**: choices first, all from lists:

- **Condition**: New, sealed / New, box opened / Used, like new / Used, signs of wear
- **Box**: With box / Without box
- **Warranty**: None / Shop warranty until (month list) / Maker warranty until (month list)
- **Included** (chips by kind; general: Charger, Cable, Case, Papers, Earphones, Remote, Other)
- **City**: Tbilisi, Batumi, Kutaisi, Rustavi, Zugdidi, Gori, Other
- **Price can be talked over**: yes / no
- **Also in Georgian**: switch
- **Your note** (optional, at most 200 characters; hint "No phone numbers: add them on the site")

Then the text, ready to copy, in English (and Georgian), each with **Copy**:

```
Samsung Galaxy S24 128 GB, new, box opened
Condition: new, box opened. With box. Shop warranty until May 2027.
Included: charger, cable, case.
Price: 1,240 ₾ (can be talked over). Tbilisi.
<his note>
```

The Georgian text is made from a fixed table of phrases and the Georgian kind names of `shop-kinds.json`; under it: "Check the Georgian text before you post it." His choices are saved on the purchase (`sell_facts`), so the next visit starts where he left.

**3. Where to post**: the Georgian second-hand sites for the purchase's category from `category-tree.json`, each a row: site, how many ads of that category we saw there and when ("ss.ge: 239 ads in computers, last seen 2 Dec: we cannot read it now"), and a link to the site's home page. Order: most ads seen first, sites we cannot read last. "Ads we saw, not buyers." The app never posts and never logs in to a site.

### 9.2 Rules and numbers

- **Shop price A**: the cheapest current like-for-like new price of the product, seen at most 7 days ago (`ShopNowDto`). Older: not used, said "No current shop price".
- **Used price B**: the existing second-hand price of the purchase's product, the one My purchases already shows as its ask: `SecondHandPrices.For` with its rule (at least `Needed` 12 ads, the middle half within 40% of the median, the "another thing" filter; `Shops/SecondHandPrices.cs`), B = its `Middle` only when `State` is `Known`. No new used-price rule, so the sell page and My purchases never show two asking prices. Otherwise its own wording: `TooFew` "Too few used ads to say (4 of the 12 needed)", `Spread` "Used ads ask too different prices to say", `NotComparable` "Used ads cannot be compared for this kind".
- **Break-even E**: as `FlipHold` counts it, per piece: (buy price + item costs) / pieces / (1 − fee).
- **Range** by condition, with no invented factor: **top = A** for new, sealed or opened; **top = B** for used when B exists, else top = A with B's wording above and "So we cannot say how much less a used one asks." **Bottom = E**. If top < E: no range; "At today's asking prices this goes below what you need (E). Holding may be better; see Hold or sell." **Start** = top; the bargaining note uses `AppSettings.FirstOfferPct` (5%).
- Every part says its age and cases. With no A and no B: only E and his hoped price, "We have no current price to compare."
- **Ad text**: a template per language, filled from: the product name (`ShopNames.Display`, with model), facts (storage, size …) of the product, his choices and his note. No outside service, no AI. His note passes the same phone-number filter as shop titles (Georgian mobile numbers removed) and a warning shows if one was removed.
- **Sites**: the second-hand sources of `SiteCategories` for the category; counts from `listings` grouped by source and category with the newest `last_seen`.

### 9.3 API and database

`GET /api/flips/{id}/sell?condition=&...` → `{ price: { top, bottom, start, shop: { price, shop, seenAt }, used: SecondHandDto (the existing one, `Middle` used only when `State` is `Known`), breakEven, hoped, note }, text: { en, ka | null, removedPhone }, sites: [{ code, name, url, ads, lastSeen, canRead }] }`. `PUT /api/flips/{id}/sell-facts` saves the choices in `flips.sell_facts` (jsonb null, added by `Version013Money`). No other table.

### 9.4 Tests

`.NET` **`SellHelperTests`**: bought 1,050 ₾, costs 40 ₾, fee 5%, 1 piece: E = 1,147.37 ₾ (rounded up to 1,148 ₾ for the range). New, sealed with A 1,299 ₾ seen 2 h ago: range 1,148 to 1,299, start 1,299. A seen 8 days ago: not used. Used with 14 ads of the model whose `SecondHandDto` is `Known` with `Middle` 1,180: range 1,148 to 1,180, and B equals the `ask` of the same purchase in `/api/flips` (My purchases). Used with 4 ads (`TooFew`): top = A and "Too few used ads to say (4 of the 12 needed)". 12 ads spread too wide (`Spread`): no B, top = A, the spread wording. Ads of "another thing" (lower quarter over twice A): no B. A = 1,100 < E: no range and the "below what you need" text. Text: "Samsung Galaxy S24 128 GB, new, box opened" first line; a note "call 555 12 34 56" comes out without the number and `removedPhone` true. Georgian text uses the kind's `ka` name. Sites for "computers": gancxadebebi first (120 ads), ss.ge marked `canRead` false. Nothing is written except by `PUT /sell-facts`.

Web: `sell.test.tsx`: every choice is a select, segmented control or chip; "This is a suggestion, not a forecast" is present; every reason line has an age; Copy puts exactly the shown text on the clipboard (mocked); no button posts anywhere but `/api`.

## 10. TIMING: when prices move, from our own history

### 10.1 What the owner sees and chooses

**Resell, When to buy** gets a segmented control: **From our prices** (first) | **Official prices (Geostat)** (the 0.11 view, unchanged and still labelled official).

**From our prices**:

- Filter row: **Kind** (the tree of kinds, indented; a parent is named "Tech, not sorted further", as only goods filed under its exact code count; it opens on the kind with the most prices that has none below it) or a product (from the product page link "When does it move?").
- KPI tiles: **Weeks of our history** ("1 of the 8 needed"); **Shop offers that started in the last 4 weeks** ("38"); **Holiday periods seen** ("0 of the 3 needed"); **Months of our history** ("0 of the 3 needed").
- Chart: shop offers started per week (bars, one per ISO week, the last 26 weeks), holiday periods marked by a labelled band ("1 to 19 Jan: New Year, Christmas, Epiphany"), weeks when fewer than half of the goods were seen are gaps labelled "Few sites read". Table twin.
- Statements, each shown only when its rule is met, else `TooEarly` "Not enough history yet: from <day>":
  - **Lately** (8 weeks of the kind index): "Down in 5 of the last 8 weeks (index 100 → 96)."
  - **Around holidays** (3 holiday periods seen): "Offers started more often in the week before 3 of 3 holiday periods (1.8 times the usual week)."
  - **Month to month** (3 full months of index): "December −2%, January −4%, February +1%."
  - "Last year in this month" and "Usually" (a year or two of history) are not built in 0.13 (section 16).
- On a product: its offers so far ("On offer 2 times in 30 days, at 3 shops; the last ended 6 Jan") and its price over time link.

### 10.2 Rules and numbers

| Statement | Needs | Earliest (from history since 4 Dec 2026; first index week 7 Dec) |
|---|---|---|
| Offers per week (chart) | 4 full weeks of offer starts | about 4 Jan 2027 |
| Lately | 8 weeks with an index link | about 1 Feb 2027 |
| Around holidays | 3 **holiday periods** in the history, each with ≥ 20 offer starts in the kind in its window; "more often" when the week before the period has ≥ 1.5 times the kind's median week in at least 2 of 3 | the end of the third period's window: 2027 periods are 1-19 Jan, 3-8 Mar, 9 Apr, so about **17 Apr 2027**. Once the kind has a usual (median) week, only periods whose window that week can fill (usual week × window days / 7 ≥ 20) are counted for the day; if too few remain, "Not enough history yet." without a day |
| Month to month | 3 full calendar months of index | about 1 Mar 2027 |

- **Holiday periods.** Holidays less than 14 days apart are one period, joined in a chain (1, 2, 7 and 19 Jan are one New Year period; 3 and 8 Mar one; 30 Apr to 26 May 2027 one, as 30 Apr, 1-3, 9, 12, 17, 26 May follow each other by less than 14 days). A period's window is 7 days before its first day to 7 days after its last day; "the week before" is the 7 days before its first day. So one season is never counted twice and windows never overlap.

- **Offer starts** = `price_changes` with `offer_started` plus first price periods with `reduced` true (a good that came in already on offer), by the week of `new_first_day`. **Holidays** from `import-rules.json` (Labour Code Art. 30), never typed into code.
- New models and sales seasons of the makers are **not** guessed (section 16).
- Geostat stays in its own view; no number of it is used in ours.

### 10.3 API

`GET /api/resell/timing?kind=` or `?product=` → `{ asOf, weeks, weeksNeeded, holidaysSeen, monthsSeen, offerWeeks: [{ week, starts, seenShare, holiday }], lately | null, holidays | null, months | null, tooEarlyFrom: { lately, holidays, months } }`. Built at request time from `price_changes`, `shop_prices` (first periods with `reduced`, from the `Changes` job's mark only), `kind_index_weeks` and `source_days`. No new table. If it is over 300 ms on the copy, a weekly derived table follows in a later version.

### 10.4 Tests

`.NET` **`TimingTests`** (pure on rows): **Periods**: holidays 1, 2, 7 and 19 Jan 2027 make 1 period (1 to 19 Jan), not 3; 3 and 8 Mar make 1; 9 Apr and 30 Apr (21 days apart) make 2. 26 weeks of made-up offer starts with 40 in the week before each of 3 periods (New Year, March, 9 Apr) and 20 in the other weeks: "Around holidays" met (2.0 times, 3 of 3); with 25 in those weeks (1.25 times): not met, worded "no clear change"; history up to 10 Apr 2027 (2 whole windows): `tooEarlyFrom.holidays` 17 Apr 2027, the day after the third window ends; history up to 1 Feb 2027 (only the January holidays): `holidaysSeen` 1 ("1 of the 3 needed"), not 3. 7 index weeks: `lately` null, `tooEarlyFrom.lately` the Monday after the 8th week; 8: "Down in 5 of the last 8 weeks". A week with 30% of goods seen is a gap, not a 0. No answer contains a Geostat number (the Geostat service is not called by this endpoint: a stub that fails if called).

Web: `timing.test.tsx`: the segmented control's first choice is "From our prices"; `early` shows each of the three statements (Lately, Around holidays, Month to month) as "Not enough history yet: from <day>" with the counts tiles, and no "Last year" or "Usually"; the Geostat view is unchanged (its existing tests stay) and carries "Official prices"; holiday bands have text labels.

## 11. SERVER: ready for a server, off by default

### 11.1 What the owner sees and chooses

Locally: nothing changes. No setting in the UI. A new guide `docs/guide/server.md` and a folder `deploy/` explain how he could run it on a server he rents himself later. In server mode: a sign-in page (user name, password, **Sign in**), "Sign out" in Settings, and "Signed in as <user>" at the foot of the sidebar.

### 11.2 Rules

**Server mode is on only when `App:Mode` = `Server`** (configuration or environment `App__Mode=Server`). Without it, every code path is the 0.12 one: bind `127.0.0.1:5080`, answer only Host 127.0.0.1 and localhost, same-origin changes only, no login, Windows paths. A test proves it (11.4).

**Server mode refuses to start unless all of these hold** (checked before Kestrel is set up; the message names what is missing, never a value): an owner login (`Owner:User` and `Owner:Hash`) in the secrets file; `App:PublicHost` set; `Paths:Data` set; and **no project folder** (`ProjectPaths.Root` finds no `GeDeals.sln` above the program). The last one means server mode can never start from the working folder on this PC. Today `Program.cs:12` says the binding is "set in code, so that no setting or environment variable can open the app to the network"; that comment changes to name this guard: one setting alone cannot open the app, it takes a login, a public host and a data folder on a machine without the project. The copy guards are not loosened locally: the rule "`ge_deals` only on port 5080" stays for every start that is not a server-mode start that passed these checks, and `IsCopy` stays "port ≠ 5080" there too.

When it is on:

| Part | Server mode |
|---|---|
| Listening | `App:Urls` (for example `http://127.0.0.1:8080` behind Caddy on the same machine; `http://0.0.0.0:8080` only inside a container whose port is not published) |
| Host check | `LocalOnly` also accepts `App:PublicHost` (for example `deals.example.ge`), and its `https://` origin for changes. Nothing else |
| Proxy | `UseForwardedHeaders` (X-Forwarded-For, X-Forwarded-Proto) first, trusting loopback only, or `App:TrustedProxy` (one address or network, for the container network) |
| Login | One owner. `Owner { User, Hash }` in the secrets file, hash by ASP.NET Core `PasswordHasher` (PBKDF2). Set only on the server's command line: `dotnet GeDeals.Api.dll --set-owner <user>` reads the password from standard input twice, never from a screen. Cookie auth: HttpOnly, Secure, SameSite=Strict, 30 days sliding. Every `/api` route needs it except `POST /api/login`; .NET 10 answers 401 to API routes, the web app then shows the sign-in page. Rate limit on `/api/login`: 5 tries a minute per address, then 429 "Too many tries. Wait a minute." |
| Data Protection | Keys in `Paths:Data/keys` (folder mode 700), so a restart keeps him signed in; the guide says they are not encrypted at rest |
| Paths | `Paths:Data` holds the secrets file (`secrets.json`, mode 600), receipts, raw data, logs and backups; `Paths:PgBin` holds `pg_dump` and `pg_restore` (no `.exe` on Linux), of PostgreSQL **17** like the database (today's tools are 17.12); the web app is served from the program's own `wwwroot`; `ProjectPaths.Root` is not needed (and must not be found, above) |
| Backups | The app's own daily `pg_dump`, the receipts mirror and the weekly `pg_restore` check run as now, inside the app's container or service. So the run image carries the PostgreSQL 17 client tools (below), and `Paths:PgBin` is `/usr/lib/postgresql/17/bin` (the Debian/Ubuntu place of package `postgresql-client-17`; unverified until the image is built) |
| A copy | Only after the start checks above passed: the app is the real one (`IsCopy` false: Telegram sends, keys can be saved) and may use `ge_deals`. A server-mode start that fails them does not start at all, so it never reaches these rules. Locally nothing changes: a copy on 5081 is a copy and refuses `ge_deals`, whatever `App:Mode` says |
| HTTPS, HSTS | Caddy does HTTPS with Let's Encrypt; the app adds HSTS only in server mode |
| Extension | Not on the server: "Save this page" works only with the local app (section 16) |
| Reading sites | Off by default on a server (`Worker__Enabled=false`) until he stops reading at home: one reader at a time |

**Package** (`deploy/`): a `Dockerfile` (build stage `mcr.microsoft.com/dotnet/sdk:10.0` plus a Node stage that runs `vite build` into `wwwroot`; run stage `mcr.microsoft.com/dotnet/aspnet:10.0`, **not** a chiseled tag: chiseled images have no package manager and no `pg_dump`; the run stage installs `postgresql-client-17` from the PostgreSQL apt repository (apt.postgresql.org, because the distribution's own client may be another major version), then runs as a non-root user; the base distribution of the tag, the repository line and the `APP_UID` user are unverified until the image is built), `compose.yaml` (app, `postgres:17` with a named volume at `/var/lib/postgresql/data` and `POSTGRES_PASSWORD_FILE`, `caddy:2` with a data volume; only Caddy publishes 80 and 443), `Caddyfile` (`{$DOMAIN} { reverse_proxy app:8080 }`), `ge-deals.service` (a systemd unit as in the Microsoft guide: `Restart=always`, `RestartSec=10`, `KillSignal=SIGTERM`, a user of its own, `ASPNETCORE_ENVIRONMENT=Production`; without containers the guide installs `postgresql-client-17` on the server the same way), `backup.sh` (the daily dump is the app's own, made in the app's container by the tools above; the script copies dumps and receipts off the server with `restic` or `rclone`, encrypted, to storage he owns), and `publish.sh` (`dotnet publish src/GeDeals.Api -c Release -o <out>` and the web build into `<out>/wwwroot`). Nothing is built, pulled or run against anything real in this work; `docker compose config` is checked only if Docker is on the PC.

**Guide** `docs/guide/server.md`: what stays local and why; what he does himself, step by step (rent a server: 2 GB memory is the least for PostgreSQL and .NET, 1 GB is too tight; buy a domain and point an A record; SSH keys and no password SSH; `ufw allow 22,80,443`; compose up or the service; `--set-owner`; restore today's dump with `pg_restore --no-owner`; stop reading at home, then switch it on there; test a restore once a month); the PostgreSQL 17 client tools in the app's image or on the server, and why (the app makes its own dumps); costs as ranges seen on 10 Dec 2026, without VAT (Hetzner CPX12 about 10 € a month, CPX22 about 17 €, US locations about twice; DigitalOcean 2 GB 12 $; off-server storage from about 3 € a month or almost free for 45 MB dumps on B2; about 10 to 25 € a month plus a domain); risks (a login bug exposes purchases, receipts, keys and the token; a server's address may be treated differently by the sites; backups on the same server are lost with it). A checklist ends it, with among others: `pg_dump --version` in the app's container says 17; the day after the start, the first daily dump exists in `Paths:Data/backups` and Data health shows it; the first weekly restore check says ok; `backup.sh` copied that dump off the server.

### 11.3 API

`POST /api/login { user, password }` → 204 and the cookie, 401, 429; `POST /api/logout` → 204; `GET /api/me` → `{ user }` or 401. Only mapped in server mode (404 locally).

### 11.4 Tests

`.NET` **`ServerModeTests`**:

1. **Local default unchanged**: without `App:Mode`, the Kestrel options bind only `127.0.0.1:5080`; a request with Host `example.com` → 400 as now; a POST with another origin → 403 as now; `/api/login` → 404; `Backup.PgDump` is the 0.12 Windows path; `IsCopy` on 5081 is true as now. All existing `LocalOnly` tests stay green without change.
2. Server mode with `PublicHost` `deals.test`: Host `deals.test` → allowed; Host `evil.test` → 400; a POST with Origin `https://deals.test` → allowed after login, `http://deals.test` → 403.
3. Login: `/api/shops/home` without the cookie → 401; wrong password → 401; right → 204, then 200; 6th try in a minute → 429; the cookie has `HttpOnly`, `Secure`, `SameSite=Strict`.
4. `--set-owner` writes a PBKDF2 hash to a temp secrets file, never the password; the real secrets file hash is unchanged.
5. `Paths:PgBin` set → `Backup` uses `<PgBin>/pg_dump` and `<PgBin>/pg_restore`; not set → the 0.12 path. The `Dockerfile` (read as text) has no `chiseled` tag, installs `postgresql-client-17`, and `compose.yaml` sets `Paths__PgBin` to `/usr/lib/postgresql/17/bin`.
6. **Start checks** (the project-folder check is given a temp folder with or without a `GeDeals.sln`, never the real one): `App:Mode=Server` without `Owner` → refuses to start, naming "owner login"; without `App:PublicHost` → refuses; without `Paths:Data` → refuses; all set but a `GeDeals.sln` found (as on this PC) → refuses, naming "project folder". **On this PC**: `App:Mode=Server` with port 5081 and `ge_deals` → refuses to start, nothing is opened, no Telegram sender is made; `App:Mode=Server` with port 5081 and `ge_deals_copy` → refuses too (server-mode check), so no copy can turn its guards off. **All checks pass** is proved without starting a host on `ge_deals`: the server start check (a new pure function, given the temp folder without `GeDeals.sln`, an owner, a public host and a data folder) returns no refusal; `AppHost.Refusal` (today `Refusal(string connectionString, int port)`, `Core/Config/AppHost.cs:45`; 0.13 also gives it the result of that check) returns null for "Host=x;Database=ge_deals" and port 8080 when the check passed; and `AppHost.IsCopy` (`:25`, same addition) is false for that configuration. Strings and an in-memory configuration only; no connection is opened. The one test that really starts a server-mode host uses a `TestDatabase` (`ge_deals_test_*`) and a temp `Paths:Data`: it starts, `IsCopy` is false and `KeyStore` writes to the temp secrets file only. Without `App:Mode`, locally on 5081 with `ge_deals` → refuses as now (as today, the refusal comes before any connection).
   **Guard for every test**: `TestDatabase` (and `ApiFactory`, which builds on it) throws if its connection string names a database that does not start with `ge_deals_test_`; a test proves `new NpgsqlConnectionStringBuilder(...).Database` of every test fixture is never `ge_deals`. Tests share the PostgreSQL server of the live app (`tests/Shared/TestDatabase.cs:19` only swaps the database name), so a host that passed every guard on `ge_deals` would migrate and write the live database (`DatabaseStart.cs:17-31`).
7. Forwarded headers: `X-Forwarded-Proto: https` from loopback is used; from another address it is ignored.

## 12. Database and endpoints, all of 0.13

Five migrations (built; the plan named three), each only adds, each with a case in `ShopMigrationTests` (Up and Down; old tables have the same content):

| Migration | Adds | Feature |
|---|---|---|
| `Version013Fresh` | `source_days.seen_7d` (int null), filled for old rows only where it is sure | the reading fixes (Data health counts 7 days) |
| `Version013Gone` | `item_disappearances`, `list_rounds` | `GONE` |
| `Version013MarkSeen` | `idea_marks.reference_seen_at` (timestamptz null) | `TRUST` |
| `Version013Marks` | `idea_marks`, `idea_outcomes` | `TRUST` |
| `Version013Money` | `money_entries`, `receipts`, `flips.sell_facts` (jsonb null) | `BOOKS`, `SELL` |

New settings only in the existing `AppSettings` jsonb: `Phone { Kinds, PerDay, OnSince }`, `Books { Status }`. The Telegram token and chat in the secrets file (`Keys:telegram`), the owner's login only in server mode (`Owner`). Daily dumps keep every new table with its rows; receipt files go into the backup mirror (8.2).

New jobs, both reading no site, in the job order after `Brief`: `Marks` (daily from 07:00, so before the 08:00 brief; it does not use it) and the 09:00 "sites" message (part of `AlertService`'s daily run). They run on a copy too (on its own database).

Endpoints: 5.5, 6.5, 7.3, 8.5, 9.3, 10.3, 11.3. Every new DTO in `web/src/api/types.ts` and `ContractTests`.

## 13. Task test after

New tasks, with made-up data (mock), from Home at 1280 px. A step is one click, one choice or one typed field.

| # | Task | Target | Path |
|---|---|---|---|
| 11 | Which kinds disappear fast from shops | 3 | Dashboards → More → Disappeared (mock `early`: "Too early to say: from 9 Jan") |
| 12 | Get a message on the phone when a tracked TV gets cheaper | 7 (plus Start in Telegram) | Settings → Messages on your phone → paste token → Check and save → Link my chat → (press Start on the phone) → switch "Price drops" → Send a test message |
| 13 | What should I ask for a thing I hold, and the ad text | 5 | Resell → My purchases → Help me sell → Condition → Copy |
| 14 | When do laptop prices usually drop | 4 | Resell → More → When to buy → Kind laptops (answer: "Not enough history yet: from …") |
| 15 | Which kinds of idea held up | 3 | Resell → More → How ideas did |
| 16 | What did I earn this year, and am I near a limit | 3 | Resell → More → Books |
| 17 | Add a receipt to a purchase | 4 | Resell → My purchases → Add receipt → choose file |

The ten tasks of 0.12 are run again and must take the same steps or fewer, except task 8 (Data health), which takes 1 step from the Home tile or the sidebar line as before (its tab moves under More, 4.1). Done means the answer is on screen with its ages, at 1280 and 390 px, light and dark, keyboard only. Screenshots under `%USERPROFILE%\ge-deal-tools\ui013\<step>\`, never in OneDrive.

## 14. Tests, beside the sections

- **Every 0.12 test stays green**; renamed texts change their tests in the same edit. `screens.test.tsx` `PAGES` gets `/dashboards/gone`, `/resell/ideas-results`, `/resell/books`, `/resell/books/2026`, `/resell/purchases/1/sell`, `/resell/seasons?view=ours`, `/settings#phone`; in all scenarios: no "undefined/NaN/null", unique document titles, no console error.
- **Tabs** (`nav.test.tsx`): Dashboards 4 + More (Disappeared, Data health, USA vs Georgia); Resell 4 + More (Books, How ideas did, When to buy, From the USA, Costs, Money brief); "More: Books" on `/resell/books`.
- **Wording**: a test over the mock answers of `GONE` and `TRUST` views: no `/\bsold\b|\bsells\b|\bprofit\b/i` outside the Real purchases part and the books' Result.
- **Ages**: every price in the new tables and in the sell helper has an age text.
- **Look**: `look.test.tsx` (no size or radius outside the tokens) covers the new files.
- **Speed** (by hand on a copy restored from the newest daily dump, not in the suite): each new endpoint, 5 tries; the `Marks` job and the backfill of `GONE`; times written into this plan's "What was built differently".

## 15. The work

Seven parts, one after the other, each test first, each ending with its tests and a review of its own changes:

1. **`GONE`** backend (migration, writers, backfill, endpoint), then its view. One test project with `--filter` while working.
2. **`TRUST`** backend (migration, writers, job `Marks`), then its view.
3. **`PHONE`**: `KeyStore` place, sender reads at each send, link flow, kinds, phone texts, the daily sites line, the card. Recorded answers only.
4. **`BOOKS`**: migration, rollup, entries, receipts and their backup, limits, CSV, the page; landed cost into a purchase.
5. **`SELL`**: the endpoint and the page.
6. **`TIMING`**: the endpoint and the view beside Geostat.
7. **`SERVER`**: server mode behind settings, login, paths, the package files, `docs/guide/server.md`. Then the whole .NET suite once, the whole web suite, `lint`, `tsc -b`, the build into another folder.
8. **A look on a copy**: restore the newest daily dump into `ge_deals_copy`, start the working folder on port 5081 (`App__Database=ge_deals_copy`, `Worker__Enabled=false`; README, Run a copy beside the app). The migrations and the `GONE` backfill run there; time the endpoints and `Marks`; check the `GONE` thresholds on real data (how many kinds per verdict, and whether a third of the gone cards of mira.ge "all" come back the next round, rule 5); the task test with real data; screenshots. Stop the copy and drop `ge_deals_copy` at the end.

Afterwards: `TECHNICAL_SHOPS.md` section 31, the guides (product: the new views; system design: the new tables, Telegram, server mode; technical flow: a disappearance, a mark, a message), HANDOFF (current state: 5080 runs 0.12 since 10 Dec; the upgrade to 0.13), a note in `research/usa-import-costs.md` C8 (done: Art. 165), and a section "What was built differently" here.

### Environment for all

As in PLAN_0.12.md, section 16: one heavy thing at a time (about 2 GB free memory), never in parallel; if a run is killed for lack of memory, say so and do not retry in a loop. Backend: `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1; dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<name>` (about 25 minutes), delete `.artifacts/<name>` after. Web in `web/`: `npx vitest run <files>`, then `npm test`, `npm run lint`, `npx tsc -b`, `npx vite build --outDir ../.artifacts/<name>-dist --emptyOutDir` (never `npm run build`: the live app serves `web/dist`), delete it after. Mock: `npx vite --mode mock --port <port> --strictPort --host 127.0.0.1`, headless Chrome through playwright-core, stopped at the end. Port 5080: GET only; never stop, restart or rebuild it; never `scripts/start.ps1` or `stop.ps1`; never write to `ge_deals`; never print the password. No Telegram message, no real bot, no account, nothing rented. Tests never write the real secrets file. No commit. No new npm package. No seller data anywhere.

## 16. Not built, and why

| Idea | Reason |
|---|---|
| "Sold" as a fact, or sales counts | We see asking prices; a disappearance is not a sale |
| Stock "sold out" as a signal | Noise: back in stock (173) is more common than sold out (135) |
| Disappearances of aggregators and rotating lists | They measure the page, not the shop (5.2) |
| Second-hand speed from blocked sites | No new reading; the existing resale time waits for ads read again |
| AI ad text, posting ads, reading replies | Sends his data out; replies are buyer data; he posts himself |
| A QR code for linking the chat | Needs a new package; the link works on the phone and on Telegram Desktop |
| A two-way bot, webhooks | Not needed for messages out; a webhook needs a public address |
| Messages by e-mail or SMS | Not asked; Telegram only |
| Tax amounts, filing, an accountant's view | We are not tax advisers; only limits with sources |
| Reading inside receipts (OCR) | Not asked; the app never reads inside a file |
| Maker sales seasons and new-model days | Not in our data; guessing would break "our own history only" |
| Timing "Last year in this month" and "Usually" (the same month over 1 or 2 years) | Cannot show anything before Dec 2027 and Dec 2028 (history since 4 Dec 2026); building them now could only be tested on made-up rows. Planned for the version after Dec 2027 |
| Mixing Geostat into our timing | The owner asked for our own history; the two stay apart |
| The extension on a server | It is allowed only for `127.0.0.1:5080` and proves itself by its fixed id; a server needs a new review |
| Renting, buying, deploying, or making storage accounts | Not allowed; the guide says what he does himself |
| More users or roles | One person |

## 17. Risks and open points

### 17.1 Decisions for the owner

1. **Approve this plan** (project rule: no code before the product doc is approved).
2. **Tabs**: Dashboards becomes 4 + More (Disappeared, Data health, USA vs Georgia under More). Data health stays one click away from Home and the sidebar line. Agree, or should Disappeared go under Resell instead and Dashboards keep 6 tabs?
3. **Telegram token in OneDrive**: the secrets file is in the OneDrive folder, so the token goes to the cloud as the US keys do. Agree, or move the secrets file out of OneDrive first (a change of its own)?
4. **Receipts folder**: `%USERPROFILE%\ge-deal-tools\receipts`, outside OneDrive, copied into the backup mirror and to the second drive when chosen. Agree?
5. **Thresholds of `GONE`** (30% rotation on lists of 30 or more with a third back the next round, 3 days to notice, for the list as well as the item, so lists read less often than every 3 days give no case (5.2), 14 days to come back, 20 cases from 3 shops, 50% fast / 10% slow): proposals, checked on the copy before the owner sees them.
6. **Good prices written down**: at most 200 a day. Enough?
7. **Receipts and names**: the project rule is never to store seller personal data. A receipt may hold the name (or phone) of the person he bought from or sold to. Receipts are his own papers: the app keeps the file as it is on his PC (and in its backups), never reads inside it, never shows it anywhere but its own row, and never sends it (no Telegram, no CSV, no export beyond the file itself). Agree? Without a yes, receipts are left out of 0.13.

### 17.2 Risks

- **Sold signals can mislead.** With 7 days of history and rounds of up to more than 10 days, most "not seen" goods are only not read yet (13.3% seen in the last 2 days on 10 Dec). Real disappearances today are mostly one rotating list (mira.ge, 576 of 890) and an aggregator (200). Without the clean-case rules and the "came back" record the numbers would measure our reading. Expect "Too early to say" for nearly every kind until January. Second-hand gives no signal while 6 of 7 sites are stopped.
- **History before 0.13 is lost.** `GoneOn` is cleared on a new look. Only the 890 rows gone on the upgrade day are backfilled; their earlier returns are unknown.
- **The first Telegram switch-on could flood.** 102 health alerts in about 8 days and 36 sites needing a fix: only new alerts of chosen kinds go out, sites only as one daily line, and a daily cap.
- **The token.** It sits in a file in OneDrive; anyone with it controls the bot; the fix is /token in BotFather. It must never reach a log (the URL holds it). The live app on 5080 must not get a token during this work; tests use stubs and a temp `KeyStore`, and fail on any unrecorded request.
- **A stranger can press Start** on a public bot: only a private chat with the exact one-time code, within 5 minutes, is linked.
- **Telegram stores messages** on its servers, not end-to-end encrypted: messages hold only prices, shops and links.
- **The sell price rests on asking prices** (new shops, few used ads). It shows its cases and ages and says it is not a forecast. The Georgian ad text comes from fixed phrases and may read stiffly: the owner checks it.
- **Timing needs time**: months of "Not enough history yet". Geostat stays apart.
- **Trust score**: 0 purchases today; for weeks only asking-price results; +90 day results from March 2027. The table is capped (about 250 rows a day).
- **Tax rules**: only matsne was read; rs.ge was not. Rules beyond those in the research file are not shown. A receipt can hold a name (a private seller's or a buyer's): decision 7 (17.1) asks the owner; until he agrees, receipts are not built.
- **Receipts are files**, not in `pg_dump`: backups copy them apart and the restore check counts them; on a server they must go into the off-server backup too.
- **Server mode opens the app to the internet.** A login bug, a missing host check or a cookie mistake would expose purchases, receipts, keys and the token. It is off by default, proven by tests that the local app is unchanged; it refuses to start without a login, a public host and a data folder, or where the project folder is (so never on this PC as a copy); Data Protection keys on disk are not encrypted unless a certificate is set. A server's address may be treated differently by the sites, and two readers (home and server) would double the load: the guide says to stop reading at home first.
- **Load and memory**: new jobs read by marks and in batches; they are timed on a copy, never on `ge_deals`.
- **Docs drift**: HANDOFF says 5080 is not running; it runs 0.12 since 10 Dec. 0.13 corrects it.

## 18. Features

In build order: the two that must start collecting first, then messages, money, selling, timing, the server.

| Key | Feature | Sections | Database |
|---|---|---|---|
| `GONE` | Disappearances kept as events with their return; counted only when clean (seen appear, noticed within 3 days, no site trouble, no aggregator, no rotating list, not back within 14 days); per kind and product the share that disappeared within 14 and 30 days of a cohort, median days, Goes fast / Goes slow / Too early to say; Dashboards tab Disappeared, product block, idea tags; second-hand through the existing resale time | 5 | `item_disappearances`, `list_rounds` (`Version013Gone`) |
| `TRUST` | Every chance, budget line, niche idea, good price (≤ 200 a day), US idea and hold-or-sell advice written down daily and judged at +7, +30, +90 days on asking prices; per kind of idea cases, held up, median change; real purchases by reason | 6 | `idea_marks`, `idea_outcomes` (`Version013Marks`) |
| `PHONE` | Telegram with the owner's own bot: token and chat in `Keys:telegram`, read at each send; link by a one-time `/start` code; choose what to send (all off); only new alerts; sites as one silent daily line; phone texts without his money; limits, 429 and 403 handled; Remove | 7 | — (`AppSettings.Phone`) |
| `BOOKS` | Months and years of purchases, sales, item and other costs, fees, result, days held; receipts as files outside OneDrive with their own backup; year summary and CSV; limits note from 70% with article and date; landed cost into a purchase | 8 | `money_entries`, `receipts` (`Version013Money`) |
| `SELL` | Help me sell: an asking price range between break-even and the current shop or used price, with ages and cases; ad text in English and Georgian from his choices and the facts; the Georgian sites for the category with ads seen; copy buttons; never posts | 9 | `flips.sell_facts` (`Version013Money`) |
| `TIMING` | When to buy, From our prices: offer starts per week with holiday periods, lately, around holidays, month to month, each with "Not enough history yet: from <day>"; Geostat apart | 10 | — |
| `SERVER` | `App:Mode=Server` only, and it refuses to start without an owner login, a public host, a data folder, or with the project folder present: listen behind a proxy, public host, one-owner cookie login with a rate limit, data protection keys, paths from settings; `deploy/` package and `docs/guide/server.md`; the local app unchanged and proven by tests | 11 | — |

## What was built differently

### `GONE`

- `item_disappearances` has one more column, `round_on`: the round of the list a case belongs to, so a round can be settled (rotating or not) from its own cases.
- The backfill runs inside the migration `Version013Gone`: it seeds `list_rounds` from `shop_lists` and writes one backfilled case for each item that has `gone_on` and no open case. Aggregators are marked `aggregator`, a case noticed more than 3 days after it was last seen `rare_reads`, the rest no reason; these mostly fall to `started_before` later, because the first kept round of each list is its last round before the upgrade.
- The answer is counted live when asked (`asOf` is now), not by a job; idea speeds are kept 30 minutes in memory.
- Only items first seen in the last 120 days are counted (`periodFrom`).
- An idea or a niche carries one `speed` object (`verdict`, `gone`, `cases`, `window`), not a "fast"/"slow" word plus a note. `leftOut` is a list of `{reason, count}`.
- Site trouble is a day with a failed run, a current trouble or block of the source, or a closed or moved list. A past "few goods" or "page changed" episode that has cleared is not kept (`source_days` has no trouble column); such a round proves nothing, so it marks nothing gone, and a late notice falls to `rare_reads`.
- A site that cannot tell what is gone (a list of its round, read in the last 7 days and not closed, is cut or has never been read whole) leaves all its goods out as `cannot_tell`: the reader marks goods gone only when every list proves it, so they would all look unsold (a false "Goes slow"). Known from the lists as they are now. A good that no list shows any more (it came back through its own page) is `cannot_tell` too.
- A kind whose 14-day share is at most 10% and whose 30 days are not ready yet is "Too early to say" until first seen + 47 days, not "In between".
- On the board, a bar is a link that opens its kind alone; "Median" is written "the middle case", as everywhere in the app.
- Not done here: the look on a copy (section 15.8) with the thresholds on real data.
- After the review (11 Dec 2026): an item first seen before the period is loaded with its disappearance only when it started before its list (so it shows as left out); otherwise only the gone ones of its days would be counted. A card whose shop offered the same product under another card within 14 days of it going is left out as `relisted`. Rules 2 and 5 are kept per list and days, not worked out per good; a kind's row no longer scans all goods. With one kind chosen, the answer carries its products (at most 50, `products`, `productCount`), and kinds are ordered by the share of the window. Idea speeds are served from memory and counted again apart from the request when older than 30 minutes, so ideas, niches and budget wait for the board only on the first ask after a start.
- Timings on a copy (11 Dec dump in `ge_deals_copy`, Release build on port 5081, reading off; the copy was dropped after). With the list rounds as the migration seeds them: `/api/dashboards/gone` 0.28 to 0.37 s (before: 0.51 to 0.77 s). With one earlier round per list added in the copy, so all 293,652 goods of the period are in scope: 0.8 to 1.5 s (before: 1.65 to 2.63 s); still over 500 ms in that case. `/api/resell/ideas` 0.68 to 0.70 s on the copy against 0.57 to 1.04 s on the running 0.12 app.

### `TRUST`

- Every kind is written by the `Marks` job (from 07:00, once a day, on its own: it uses nothing of the brief, which starts at 08:00, so in practice it runs before it), not by the chance or brief code: chances since yesterday, budget lines at the saved niches, niches first shown since yesterday, good prices whose current price began since yesterday (at most 200, the largest gaps), US ideas only while markets are on, hold-or-sell for purchases with a shop price now. The same job then judges what is due.
- A chance, a budget line or a good price of the same item and price, an idea from the USA of the same product, and a held purchase with the same advice, is written again only after 14 days, so one long offer or one purchase held for weeks does not count many times. A US idea is kept by its product alone: its landed cost moves with the exchange rate every day, so a price in the key would still count one offer many times.
- "Then" and "now" are measured the same way: a chance or budget line keeps as "compared to" the cheapest other shop's asking price on its day (like for like, seen in the last 7 days), not the careful selling price (the other shop less the negotiation %, or a second-hand price); with no other shop it is "unknown". The middle change of all kinds leaves good prices out (their change is the lowest price seen later against their own price, another thing); chosen alone they keep it. Each middle change says how many cases it rests on (`medianOf`, judged with a price; unknowns have none).
- Once a day for each kind and thing is kept by the code that adds marks, not by a unique index: deleting a site or purchases sets the keys of several marks of one day to null alike, which a unique index refused.
- "Too early to say" names a day only for a kind with no judged case, and never before tomorrow (a look due today is done by the next run).
- "Compared to" is the other shops of the same product (for every reason, like for like: the same `price_for` and condition, no "from" prices, no typed or saved prices, nothing left out), and for a US idea any Georgian shop. A gap that is still at least half of what it was "held up", a smaller one "shrank", none "gone"; no price at all is "unknown".
- A good price "held up" while no like shop asked 3% less in its window; its change is the lowest asked then against the price written.
- Hold-or-sell advice is derived: sell when the day to sell is past, the price is below the line or falling, else hold. Hold holds while the shop price stays within 3% below; sell while it stays within 3% above.
- A niche is judged against its state now (no history of niche states is kept): the same group "held up", another "shrank", hidden or no longer a niche "gone".
- Outcomes are judged as of their due day (Day + 7, 30, 90), so a missed day is caught up with the prices of that day. A deleted thing gives "unknown".
- The rows endpoint has no `after`: each row carries all three looks with their days.
- On the page, the year is written only when the day is in another year ("from 12 Mar 2027"; new `f.dayNear`, and `TooEarly` takes `year`). "How ideas did" sits after Niches; From the USA now comes after When to buy.
- A chance, budget line or US idea whose compared-to shop asked no more than its price on the day it was written has no gap to keep: every look is "unknown", never "held up".
- "Compared to" carries its age: `idea_marks.reference_seen_at` (migration `Version013MarkSeen`, only adds) is when the cheapest other shop (or for the USA, the cheapest Georgian shop) was last seen. Every idea shows it under the price, with what the number is ("cheapest other shop", "cheapest Georgian shop", "usual price", "break-even"); a usual price and a break-even are worked out, not seen, so they have no age of their own.
- The page counts in the database: judged marks grouped by kind, result and change, the others by kind with their first day; nothing loads every mark.
- Timings on a copy (restored daily dump of 10 Dec, port 5081, 91,250 made-up marks over 365 days and 242,000 outcomes added to it, 10 calls each after one warm-up): `/resell/ideas-results` after 7 median 173 ms (max 300), after 30 226 ms (346), after 90 275 ms (332), good prices alone 237 ms (307), chances after 30 144 ms (237); rows page 1 26 ms, page 200 of good prices 39 ms. The old way (a look per mark) took about 1 s in the database alone for after 90. Job `Marks` on the real data of the copy: writing 15 to 20 s (41 database commands, 1.4 s of them), judging a day's 750 due looks 2.4 s.
- On the real data of the copy the job wrote 26 marks on its first run (8 budget lines, 5 good prices, 13 niche ideas; no chance and no US idea that day). Not done here: the numbers on real data, which wait for the first look 7 days after the first marks.
- After the review (11 Dec 2026): unknown cases (no price or no gap) still count as judged, but a share and a bar rest on those with a price only (`enough` from held + shrank + gone; the page says "held X of Y with a price" and how many unknown are not counted). The answer has `unknown` for all kinds. Every kind of idea has a row, "None written yet" when it has none.

### `PHONE`

- No migration: `PhoneSettings { Kinds, PerDay, OnSince }` lives in the `AppSettings` jsonb; `PUT /api/settings` keeps the stored `Phone`, only `/api/telegram/kinds` and `DELETE /api/telegram` change it.
- Errors are problem+json with a `code` extension (`form`, `refused`, `unreachable`, `noToken`, `notLinked`, `copy`), as the rest of the API, not `{ error }`. `PUT /token` answers `{ botName }` (`TelegramBotDto`); `POST /test` answers `{ sent, error }` (`TelegramTestDto`).
- A 401 or 403 on a send both give "Telegram refused: the bot was blocked or the token is wrong"; other codes "Telegram answered HTTP n"; a timeout "Telegram did not answer in time"; no network "Telegram could not be reached".
- The daily sites line is a job of its own (`PhoneSites`, from 09:00), scheduled only while "Sites that stopped" is chosen; so a `healthDay` alert is made only then. Health alerts get the status detail `daily_line` and are never sent one by one; an alert of a kind not chosen gets `not_chosen`.
- Saved-search drops run after the `Changes` job when it added rows (rows above the largest id before the run). A search path is read as a shop list only for `/shops/find` and `/shops/kind/{code}`; the web uses the same rule for the line under the first switch.
- On the card a step shows "Done" with a check when done and can be opened again; step 4 stays open. On a copy one notice "Only in the real app on port 5080." stands at the top and every button is disabled and points to it (`aria-describedby`).
- The Alerts page no longer explains the secrets file by hand: its Telegram block links to `/settings#phone`. It names the new details `not_chosen` and `daily_line` and shows the daily sites line as it was sent.
- Not done here: a link with a real bot (never in this step: recorded answers only), and the look on a copy with real data.

### `BOOKS`

- `flips.sell_facts` is a jsonb column kept as text on `Flip` (`SellFacts`), so the SELL step gives it its own shape. Migration `Version013Money` only adds: `money_entries`, `receipts` (both foreign keys RESTRICT, a check that exactly one owner is set, `amount_gel > 0`) and that column.
- The limit notes come from the server as codes (`vat`, `micro`, `small`, `business`, `filing`) with their sums, limits and rule ids; the words are in the web. The rules are `src/GeDeals.Core/Books/seller-rules.json` (G1 to G16, read on 10 Dec 2026), embedded in GeDeals.Core. A note shows from 70% of its limit and warns from 90%. G12 and G16 are in the list, cited by no note.
- The status changes through `PUT /api/books/status` (answers the limits again); `PUT /api/settings` keeps the stored `Books`, as it keeps `Phone`.
- More endpoints than the plan: `GET /api/receipts?flipId=&entryId=` (My purchases asks once for all receipts). Deleting a purchase or a cost that has receipts answers 409 (`code: receipts`, with their count) unless `?withReceipts=true`; then the rows go in one transaction and the files after it.
- Receipt files are in `%USERPROFILE%\ge-deal-tools\receipts\<year>\<guid>.<ext>` (`receipts\<database>` for a copy of the app); the copies in `backups\receipts\` (or `\<database>`) are named `<sha256>.<ext>` and never deleted. The daily Backup job copies new ones after the dump; the second drive gets `receipts\` under its copy folder. The restore check adds "1 receipt file missing." / "n receipt files missing." to its problem, counting only receipts added before the day of the newest daily dump: the daily backup runs first thing in its day, so a receipt added later goes into the next one and is not missing yet. Server mode (`Paths:Data`) is not built here.
- The year is the sum of its months, each rounded to tetri; the median days held is of the whole year.
- Landed cost into a purchase: the item part is the buy price and the other parts (US tax, US shipping, freight, duty, VAT, fees) are the cost lines. The plan listed Item as a cost line too, which would count it twice. The hoped price is left empty: it is the owner's number, never ours. On "Cost of a US price" the title is the kind's name; on a US idea, the Georgian product's name and the parcel's pieces.
- The chart is HTML columns (no Recharts): one series in `series`, a hairline at 0, the highest month and every month under 0 labelled, each column a focus target with its tooltip. Its table twin holds month and result; the month table holds all columns.
- The mock (`web/dev/mockBooks.ts`) works the books out of the mock purchases; `full` plays 72,400 ₾ of sales in the last 12 months for the VAT note. The mock keeps no files: opening a receipt there answers 404.
- The month table is wider than its card at 1280 px: it scrolls sideways with a shadow at each cut edge (`Table` with `cue`, class `scroll-cue`), and the scroll area takes the keyboard focus. On the year page of the current year the fourth tile says "Pieces held now", as on Books.
- Not done here: rows of the month table do not link to that month's lines (no view lists one month's purchases, sales and costs yet; the CSV of the year has them); the look on a copy with real data and timings.

### `SELL`

- No migration: the facts are stored in `flips.sell_facts` (from `Version013Money`) as JSON of `SellFactsDto`. A purchase never saved answers with the start facts (new, sealed, with box, no warranty, Tbilisi, can be talked over, English only).
- Endpoints: `GET /api/flips/{id}/sell` (writes nothing) and `PUT /api/flips/{id}/sell-facts`, which saves and answers the whole page again, text included. The page saves each choice as it is made; the note after 600 ms. A plan or a purchase with nothing left answers 409 `nothingToSell`.
- The shop price is the cheapest counting new price of the product (as Hold or sell). It counts only if seen in the last 7 days; an older one is shown with its age and not used. The used price is the same middle as My purchases (`ResellService.SecondHand`), used only when its state is Known, with the first and last day of its ads.
- New conditions take the shop price as the top; used conditions take the used middle, else the shop price. The bottom is the break-even, rounded up to whole lari. A top under the bottom gives no range and the warning. The text price is the start (the top), else his hoped price, else no price line.
- The phone filter on the note is `PhoneNumbers.RedactAll` (any phone form, stricter than mobiles only); the cleaned note is what is stored.
- The included chips are a fixed list per kind (phones and tablets, smart watches, laptops, TVs, else a general list). The Georgian kind word is the first Georgian word of the kind in `shop-kinds.json` (it has no `ka` names), else the Georgian name of its category in the tree.
- The sites are the second-hand sites of the root of the kind's branch in the category tree (laptops: Computers; phones: Phones and tablets); a purchase without a product uses its own category. Order: sites we can read first, then most ads, then name. The ads count is of all listings in that branch.
- The mock (`web/dev/mockSell.ts`) ports the rules over the mock purchases; its ad counts are made up.
- Task 13 by keyboard at 390 px (Resell, My purchases, Help me sell, Condition, Copy): 5 steps, no request outside the app, no console error. On Windows the clipboard gives back CRLF line ends for the LF text written.
- Not done here: the look on a copy with real data and timings.
- After the review (11 Dec 2026): with more than one piece left the price line says "each" ("ერთი ცალის ფასი" in Georgian). Where a phone number is taken out of the note, no space is left before the next comma or full stop. Beside the text to copy, a warning when its price is above a new one in a shop (used condition) or, with no range, that it is the hoped price. The Georgian note under the text says his note is copied as typed, not translated.

### `TIMING`

- The address stays `/resell/when` (the 0.12 route); the view is `?view=official` for Geostat, and "From our prices" is the default without it. A product opens with `?product=<id>`; the product page has the link "When does it move?" under Price over time.
- `GET /api/resell/timing` takes exactly one of `kind` or `product` (400 otherwise, 404 for an unknown product). The answer is `TimingDto` (`src/GeDeals.Core/Dtos/TimingDtos.cs`): besides the plan's members it carries `kindCode`, `kindName`, `product` (starts and shops in 30 days, last ended day), `historyFrom`, the `…Needed` counts, `recentStarts` (28 days up to yesterday), `periods` (the holiday periods of the weeks shown, for the bands) and `tooEarlyFrom.offers` (the chart needs 4 full weeks that are not gaps). `holiday` of a week is the first day of its period.
- Holiday names are in `import-rules.json` (`holidayNames` by "MM-dd", `holidayOther` "Easter" for the days that move), read from the Labour Code Art. 30 on matsne (1155567) on 11 Dec 2026; `ImportRules` got two optional members. Periods are built from the file's days only.
- First price periods on offer count only when the good was first seen after the first round of its list ended (`list_rounds`, as `GONE`): the goods on offer when reading began are not a burst of starts. Instead of the `Changes` job's mark (kept in memory) only whole days count: nothing first seen today.
- "Around holidays" counts every period seen, not only 3: "more often" when the week before had at least 1.5 times the usual week in at least 2 of every 3 periods; `times` is the median of the periods. A period whose window touches a week with few sites read is not seen.
- A week's part of goods seen is from the `source_days` rows (shop sites only, `seen_7d`) of the Monday after it, else the newest of its days; a row that cannot tell (`seen_7d` null) leaves the week unknown, not a gap.
- A month counts with at least 3 weeks with a link (by their Monday) once its last week has ended. So December 2026 counts (7 Dec is the first week, without a link), and month to month can speak from 1 Mar 2027. Lately needs 8 weeks with a link; the first link is the week of 14 Dec, so it speaks from 8 Feb 2027, not 1 Feb.
- The chart is HTML columns (as Books), not Recharts: one bar per week in `series` from zero, a gap week is a shaded, labelled column without a bar, holiday periods are an `edge` line over their weeks with their words in two rows. Each week is a keyboard target with its tooltip; on a phone the last 13 weeks are drawn and the table has all.
- Timed on a copy (daily dump of 11 Dec restored into its own database, migrated by the 0.13 program on port 5082, reading off; `list_rounds` as the migration seeds them, 1,315 lists, the first on 4 Dec; after one warm-up). First as built: the biggest kind (`other`, 26,057 products) median 607 ms, max 1,187 ms (20 calls); `books` 529 ms, max 623 ms. The slow part was one query: every reduced price of the history with a NOT EXISTS for its first period (about 500 ms in the app). Now the query reads only goods first seen after the earliest first round of a list, and a first period counts only when it began when the good was first seen (a good seen before without a price did not come in on offer; 171 of 268,136 goods on the copy). After: `other` median 199 ms and 223 ms, max 288 ms (two runs of 30), `books` median 200 ms, max 249 ms (15), the product with the most goods median 11 ms, max 34 ms (10). Under the limit of section 4.4. Its cost still grows with the goods first seen since reading began; the weekly derived table of 10.3 is the next step if it passes 300 ms.
- Words after review: the tile is "Weeks compared" (weeks with a link of the kind's index, as "Lately" counts them; the first week never has one). "Lately" says "of the last 8 weeks compared": they are the last 8 weeks with a link, which after a broken chain need not be one run; the line under it names their span. Each month says the weeks it rests on ("January −4% (4 weeks)") and its year when the months are of two years. The gap key says "the goods of all shop sites": the part seen is of every shop site together, not of the sites of the chosen kind.
- Holidays are listed for 2026 to 2028. Once fewer periods are left than "Around holidays" still needs, it says "Not enough history yet." without a day (a test pins this). Add the days of 2029 from matsne before 2028 ends.

### `SERVER`

- Nothing was rented, built, pulled or deployed; Docker is not on this PC, so `docker compose config` was not run. The files of `deploy/` are read as text by `ServerModeTests`.
- The start check is the pure `ServerMode.Refusal(configuration, projectFolder)` (`Core/Config/ServerMode.cs`). The app finds the project folder through a service `ProjectFolder` (`Api/ServerHost.cs`): only code can replace it, which the one test that starts a server-mode host does; no setting can. `AppHost.IsCopy` and `AppHost.Refusal` got overloads with `serverPassed`; the old ones are unchanged, and `IsCopy(configuration)` finds the project folder itself, so on this PC server mode never makes a copy the real app.
- The check runs right after `Build()`, before the database and before Kestrel. Kestrel is set by `ServerHost.Listen`, which on this PC listens on 127.0.0.1 and `App:Port` exactly as `LocalOnly.Listen` (kept for its tests); in server mode on `App:Urls` (http only, IP addresses only, default `http://127.0.0.1:8080`).
- `ProjectPaths.Root` is found when first asked (a `Lazy`), not when the class loads: otherwise any path of the class threw on a server. All other places come from `AppPaths` (`Core/Config/ServerMode.cs`): on this PC the 0.12 places; in server mode under `Paths:Data` (`secrets.json`, `backups/daily`, `backups/receipts`, `receipts`, `raw`, `failed-pages`, `keys`). `Paths:PgBin` is used in both modes when set; `Backup` takes `pg_restore` beside `pg_dump` with the same ending (`.exe` or none).
- In server mode the secrets file is optional at start, so a missing one gives the message "owner login" instead of a file error. `KeyStore` writes the file with mode 600 on Linux, and `--set-owner` writes the part `Owner` through it.
- Login: cookie `__Host-ge-deals` (HttpOnly, Secure, SameSite=Strict, 30 days sliding), authentication services without a default scheme, and a middleware of our own in server mode only, which also refuses a cookie of an owner replaced by `--set-owner`. The rate limit is our own `LoginTries` (5 tries a minute per address, every try counts) on the app's clock, so tests can move the minute. `--set-owner` needs a password of 12 characters or more, typed twice.
- `GET /api/status` gives `extensionFolder: ""` in server mode; Save a page then says it works only with the app on the PC.
- The web app never waits for a sign-in check before its first requests, so the app on the PC opens as fast as in 0.12. `GET /api/status` says `signIn` (true only in server mode); `GET /api/me` is asked only then, so the PC never asks it. On a server the first load therefore sends some requests that answer 401 before the sign-in shows (the menu shows for that moment, without data). A 401 to a change brings the sign-in back too. The sign-in is one card without the menu; "Signed in as …" is at the foot of the sidebar (a link to Settings) and as a section at the end of Settings with Sign out. In `npm run dev:mock`, `/__mock/server` plays it (user `giorgi`, password `a long pass phrase`).
- The data folder of the image is `/data`, owned by the image's `APP_UID` user; compose gives the app `App__TrustedProxy: 172.30.0.0/24`, the network of the three containers, because Caddy is not on loopback there.

### Reading fixes and fresh data (not in this plan's sections)

- Built beside the seven features, from [research/reading-check-2026-12-08.md](research/reading-check-2026-12-08.md), each with a cut of the kept page (`tests/GeDeals.Collectors.Tests/Fixtures/reading`, `ReadingFixTests`) or a case in `ShopReaderTests`: zoommer.ge (lists from whole addresses), gtlpalace.ge (goods each in an object of their own), itworks.ge (the number of a thing from its link), usmobi.ge (laptop and tablet cards), liloshop.ge (the parts of its fashion list; a title such as "47 ცალი x6035" is no portion size), denim.ge (lari prices), empty categories that say so (gamatech, bellemaison, megamart, glimtrex: no longer "page changed", and they do not stop the proof of the other lists for `GONE`), a robots.txt up to 500 KiB (ebuy.ge; RFC 9309, 2.5), an unknown character set read as UTF-8 (handcraft.ge), and an error of our own logged with its whole exception.
- Data health and Data today count goods seen in the last **7 days** (`source_days.seen_7d`, migration `Version013Fresh`), not 2: a price is current for 7 days and a planned round ends within 6, so 2 days measured the length of the rounds. Old rows get the number only where it is sure (abroad as before; a site whose first good was read at most 7 days before the row); the others stay empty, "not counted that day". `seen_2d` is still written.

### Documents (2026-12-11)

- HANDOFF has a new first part for 0.13 (current state, what changed, what was checked with the test numbers of 2026-12-11, not proven, the Telegram bot, upgrade and way back). OVERVIEW, README and the four guides of `docs/guide/` describe 0.13. [SERVER.md](SERVER.md) is the short page of server mode; the step-by-step guide stays [guide/server.md](guide/server.md), because the Settings page, the files of `deploy/` and `ServerModeTests` point to that path.
- Not written: `TECHNICAL_SHOPS.md` section 31 (section 15 named it). The code paths are in [guide/4-technical-flow.md](guide/4-technical-flow.md), section 17, instead.
- `deploy/compose.yaml` says "docs/guide/server.md, step 9" for stopping reading at home; in the guide that is step 11. A comment only; left as it is (no code changed in this step).
