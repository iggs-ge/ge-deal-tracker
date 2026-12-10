# Version 0.12: easier screens and dashboards

> Plan of 2026-12-08. **Built in the working folder, not running** (2026-12-09; what was built differently: section 20; how to upgrade: [HANDOFF.md](HANDOFF.md#upgrade-to-012)). It goes on from [PLAN_0.11.md](PLAN_0.11.md); where they differ, this plan decides for the parts it names. The look is fixed in [DESIGN.md](../DESIGN.md) (the design system), which is part of this plan. The project rules say "No code until the user approves the product doc": the owner's yes to this plan is open.
> Inputs: a UX audit and a task test of 0.11 with made-up data (`%USERPROFILE%\ge-deal-tools\ui012\audit-before\`, screenshots and `facts.json`), a read of the code and the docs, GET requests to the running app on port 5080 and read-only `psql` (`default_transaction_read_only=on`) on 2026-12-08 at about 14:00 Tbilisi time. Numbers called "measured" come from there. The design skills used: impeccable (Operate mode, refinement of the incumbent look), frontend-design (direction), dataviz (forms, colours, validator), web interface guidelines (focus, targets, motion).
> **Port 5080 ran 0.11** when this plan was written (`/api/markets` and the `markets` part of `/api/data/health` answered; USA off, no key). Since the PC restarted on 2026-12-09 it runs nothing; [HANDOFF.md, Current state](HANDOFF.md#current-state) says what to choose before the next start.
> The work is done in the working folder only. The running app is not stopped, not rebuilt, and its database `ge_deals` is not written to.
> **Review, round 1** (2026-12-08): changed after a review: the reading mark of the `Changes` job and why id order holds (9.1, 18.2); no index on `last_seen_at` (9.2, 13); cascading keys of `price_changes` (13); the money bar of 2 parts, plans apart, hoped prices that are missing (10); the data line and tile count new problems, not sites to decide (5.1, 5.2, 11); "Price changes found since yesterday" (5.2); Track, Track new offers and Follow kept apart (6, 18.1); Tell me when only for searches a tracked line can hold (6); hashes kept by redirects (5.3); gaps in the My list sparkline (4.2); shared health code named (11, 13); 6 dashboard tabs without More (4.2, 7.1); Sites health view redirects to Data health (5.3, 11); in DESIGN.md: flat marks always labelled, current tab weight 600, tabs and More, wording.
> **Review, round 2** (2026-12-08): shop offers starting or ending are told apart from price moves and hidden by default (9.1, 5.2, 13, 18.2); Needs a fix and To decide are filters of their own, so a tile's number is the number of rows its link opens (5.2, 11); unique document titles, not unique `h1` (5.4, 6, 7.1, 15.1; DESIGN.md); when the two new jobs are due, where they sit in the job order and how they wait after a failure (9.1, 9.2, 16, 18.2); every answer built from a job says when that job last ran (5.2, 9.1, 9.2, 13); the mark of failed runs on the heatmap keeps its contrast (11; DESIGN.md); "Look at these" is made from the Money brief and replaces its block (5.2); the Change tile when the period starts before our first price (8.1).

## 1. In short

The owner said: "change ui/ux to be easier and intuitive, get best practices and skills for it" and "i want to have some kind of dashboards where i can visually see price changes for products and maybe other dashboards".

So 0.12 changes how the app looks and how things are found, and adds six dashboards. It removes no ability: every screen of 0.11 stays, and every old address leads to its new place. Eight features, in this order:

1. **The design system in code** (`LOOK`): the tokens and rules of [DESIGN.md](../DESIGN.md) in `index.css` and the shared parts: named type sizes and radii, chart colours for direction and amounts, a stat tile, a tab bar with More, an age stamp. No visual change except where a finding asks for one.
2. **Navigation and Home** (`NAV`): a menu of the owner's daily places (Home, Shops, Dashboards, Resell, My list; Second-hand on wide screens; Settings at the bottom or as a gear), and a Home that starts with four tiles answering "what should I look at today".
3. **Each screen easier** (`EASIER`): the 20 findings of the audit, one by one (section 6).
4. **Product prices** (`PRICES`): price over time of a product across shops, with the change in lari and %, lowest, highest and the age of every price; first on the product page and as a dashboard of several products.
5. **The market** (`MARKET`): biggest price drops and rises for 1, 7, 30 or 90 days and a kind; and a weekly price index per kind.
6. **My money** (`MONEY`): the money given to Spend my budget, what is tied up, plans, sold, the result and what is waiting.
7. **Data health** (`HEALTH`): how fresh and complete the data is per source and market, day by day.
8. **USA vs Georgia** (`USA`): the landed price of a US offer against the Georgian prices, part by part, without ever keeping US prices.

**What it cannot do, and says so.**

- **History is short.** Shop prices are kept since 4 Dec 2026: 5 days on the day of this plan, with 638 real price changes. Movers for 30 and 90 days, the kind index and the profit line say "Too early to say" with their day until enough days exist (section 7.4).
- **Asking prices, not sales.** Every dashboard says so. A drop of an asking price is not a sale and not a market move.
- **No US history.** US offers are short copies (PLAN_0.11.md, 6.3). The USA board is a live snapshot; no US line over time, no stored US average.
- **No forecast.** Nothing says where a price will go.

## 2. What the screens, the code and the data carry today

| Fact (measured or read on 2026-12-08) | What it means for 0.12 |
|---|---|
| Menu of 5 entries (Home, Shops, Second-hand, My list, Settings; `web/src/App.tsx:51-57`); 44 routes; 9 old addresses redirected by `Moved` (`App.tsx:107-117`, keeps `:id` and the query) | New entries and moved pages use the same `Moved` pattern; no route is removed (`NAV`) |
| "Buy to resell" is not in the menu: a grey button on `/shops` (`ShopsPage.tsx:31`), Home blocks and links. Its 6 or 7 tabs (`Resell.tsx:16-42`) span two URL families: `/resell/*` and `/flips`, `/flips?tab=costs`. The Money brief `/brief` has no menu entry | A menu entry "Resell", a tab bar of 4 plus More, purchases and costs under `/resell/…` with redirects (`NAV`) |
| No market-wide view of price changes; no index per kind; Data health in three places under Settings; the USA spread over five places (audit findings 1, 8, code read) | Six dashboards under `/dashboards/*`; Settings keeps its switches and links to them |
| Design tokens exist: `@theme` with `light-dark()` colours (`index.css:3-37`), dark mode by `color-scheme` and `data-theme` set before first paint (`web/public/theme.js`). No type, radius or spacing tokens: arbitrary `text-[15px]` ×6, `text-[13px]` ×5, `text-[1.75rem]` ×2, `text-[2.125rem]`, `text-[2.5rem]`, `text-[11px]`, `text-[10px]`, `rounded-[10px]` ×2 (counted with grep) | Named tokens replace them one for one (`LOOK`); DESIGN.md is the rulebook |
| Series colours pass the dataviz validator (light worst CVD ΔE 9.9, dark 8.4). `good`/`bad` fail it (deutan ΔE 5.1 light, 4.8 dark). No diverging pair, no ramp. `ShopHistory.tsx` colours lines by their index (`COLOURS[i]`) | New tokens `down`, `up`, `flat`, `heat1..5`, validated in this step (DESIGN.md, Colors); colour by shop key (`LOOK`) |
| Charts: Recharts 3.11, loaded lazily (`LazyChart.tsx`); `ShopHistory` step lines per shop, at most 5, `connectNulls={false}`, a table in `<details>`; `TimeChart` one series; `StepLine.tsx` an SVG sparkline. `lib/history.ts` `pointsOf()` fills every day from `firstDay` to `lastDay` of a period | Reused. `ShopPeriodDto` has no `gapDays`, so a period with a gap over 7 days would be drawn as known days (`PRICES` fixes it) |
| Main JS of the last build 947 KB raw, about 271 KB gzip, every page imported eagerly in `App.tsx`; Recharts chunk 413 KB / about 116 KB gzip, lazy | Dashboards and the money and settings pages become lazy routes; no second chart library (`LOOK`, `NAV`) |
| Shop prices: 245,645 periods for 245,007 items, first seen 2026-12-04 to 2026-12-08; 244,370 items have one period. 638 changes: 148 drops, 444 rises, 46 only of condition or "priced for"; median size 25%, 22 over 50% (measured) | Movers must leave out changes of "priced for", condition, currency and "from" prices, and flag big jumps "Check it first" (`MARKET`) |
| Of the like-for-like GEL changes that are not "from" prices (143 drops, 439 rises, by `lag` over `shop_prices` per item): 137 drops start a shop offer (the new period has `reduced` true); 343 rises end one (the old period had `reduced` true and the new price is exactly its `old_price`); 57 more rises have `reduced` true on the new period. Only 6 drops and 39 rises are neither (measured, read-only, 8 Dec afternoon) | Most "changes" are shop offers starting and ending, not price moves. Biggest changes and the Home tile count them apart and hide them by default (9.1) |
| A live "previous period" query over 7 days scanned all 240,540 piece/GEL rows (no index on `first_seen_at`) in 1.52 s for 623 rows (measured, one sample) | Changes are written once into a table of their own by a small job; the dashboard reads that table (`MARKET`) |
| `shop_prices.id` is a `long` (`Entities/Shops.cs:187`); `IsLike()` compares price-for, currency, "from" and condition (`:213`); `GapDays` exists on the entity (`:204`) | The job reads new periods by id and compares only like with like; `gapDays` can go into the DTO without a migration |
| `source_days`: one row per source per day since 2026-12-07 (2 days, 275 rows each), key (`source_code`, `day`) and an index on `day` already (`AppDbContext.cs:403-406`). Only "since yesterday" is used today | A day-by-day health endpoint needs no migration (`HEALTH`) |
| `/api/data/health` 3.95 s and `/api/shops/home` 4.09 s in one sample at 14:00 | No dashboard and no Home tile may use either; each has a small request of its own |
| `flips`: 0 rows, 0 plans; `GET /api/flips` has `summary` and per-flip `hold` (`Dtos.cs:317-371`). The "budget" is `NicheChoices.Money`, default 2,000 ₾ (`Model/Shops.cs:141`), a choice of Spend my budget, not a cash account | My money opens empty for the owner today and says what to do; "free" is said as "of the 2,000 ₾ you gave Spend my budget" (`MONEY`) |
| USA off, no key, `abroad_offers` and `market_pairs` 0 rows; `/api/resell/import` `marketOn false`, `ideas []`. eBay's own order must be kept; Best Buy only shown (PLAN_0.11.md, 6.3; HANDOFF, Decide 3) | The USA board is a live snapshot, in eBay's order, with an honest empty state and "Cost of a US price", which needs no key (`USA`) |
| Kinds the owner named exist as codes `phones`, `laptops`, `tires`, `tvs`. Products in 2 or more shops: 3,017 of 266,994. Items seen on 3 or more days: phones 88 of 3,336, laptops 41 of 1,722, tvs 0 of 1,204, perfume 1,136 of 2,285 (measured) | The kind index will have gaps for weeks in thin kinds, and must show them as gaps (`MARKET`) |
| Web tests: 4,323 in 15 files; about 1,200 lookups by literal English text; `screens.test.tsx` checks every address in `PAGES` in 6 mock scenarios. Tests look up the nav "Buy to resell", "Money brief", the menu link names, and `/flips` (resell.test 13 times, screens.test 5, brief.test 1) | Every renamed text and moved address changes its tests in the same edit (section 18, risks) |
| The audit's task test: 10 everyday tasks, 4 not done (what changed since yesterday, a used iPhone 13, which kinds got cheaper, and partly the product chart) | Section 14 repeats the same tasks with a target number of steps |

## 3. Which features, and which were left out

| Idea | Value / effort | In 0.12? | Why |
|---|---|---|---|
| Design system in code: named sizes, radii, chart colours, stat tile, tab bar, age stamp | high / small | **Yes, `LOOK`** | Asked ("best practices"); everything else is built from it |
| Menu by daily places; Home with four tiles; Settings out of the phone bar | high / small | **Yes, `NAV`** | The money tools and an overview had no entry (findings 1, 3, 5) |
| The 20 findings of the audit | high / middle | **Yes, `EASIER`** | Asked ("easier and intuitive") |
| Price over time per product, with change, lowest, highest, ages | high / small | **Yes, `PRICES`** | Asked first ("visually see price changes for products") |
| Biggest drops and rises; index per kind | high / middle | **Yes, `MARKET`** | Asked ("maybe other dashboards"; tasks 1 and 4 fail today). Needs two small tables |
| My money | middle / small | **Yes, `MONEY`** | The 0.9 money features have no overview; empty today, useful from the first purchase |
| Data health over days | middle / small | **Yes, `HEALTH`** | "Can I trust it?" was a sentence under Settings; data exists in `source_days` |
| USA vs Georgia | middle / small | **Yes, `USA`** | The reason for 0.11; a live snapshot only, no storage |
| A new chart, UI or animation package | — | No | Recharts covers every form here; DESIGN.md forbids a second library |
| A web font | low / small | No | The app is local and offline; the system font carries Georgian titles (unverified which Georgian font Windows picks) |
| Virtual lists | low / middle | No | Lists are paged by the server; the health table becomes paged (25 rows) |
| Dashboards of second-hand prices | low / middle | No | 6 of 7 second-hand sites are stopped (970 listings); the existing Prices page of second-hand stays |
| Freshness per kind (`kind_days`) | middle / small | No, later | `source_days` has no kind; a new table only when the owner asks "which kinds are stale" |
| Messages for big price moves | middle / middle | No, later | Changes are noisy today (median 25%, rises 3× drops); messages after a month of data |
| Opening the app on the phone | high / large | No | The app listens only on 127.0.0.1 by decision (system design guide, 4). The phone layout is built and tested at 390 px for the day it is reached, not the access |
| A forecast, a "best day to buy" | — | **Never** | We see asking prices, not sales (product guide, 6) |
| US prices over time, a "low for the USA" | — | **Never** | eBay and Best Buy licences (PLAN_0.11.md, 1, 6.3) |

## 4. LOOK: the design system in code

DESIGN.md is the rulebook; this section is the work to make the code follow it. **Nothing changes how a page looks except where a finding of section 6 asks for it.**

### 4.1 Tokens (`web/src/index.css`, `@theme`)

| Token | Value | Replaces |
|---|---|---|
| `--text-figure` 2.5rem / 1 | the price on the product page | `text-[2.5rem]` (`ShopProductPage.tsx:52`) |
| `--text-title` 1.75rem / 1.25, `--text-title-lg` 2.125rem / 1.25 | `h1` of `Page` | `text-[1.75rem]`, `sm:text-[2.125rem]` (`ui.tsx:88`, `Answer.tsx:30`) |
| `--text-body` 15px / 1.5 | body, sidebar entries, data health lines | `text-[15px]` ×6 |
| `--text-caption` 13px / 1.35 | group labels, tiles, notes | `text-[13px]` ×5 |
| `--text-tab` 11px / 1.2, `--text-tab-narrow` 10px | bottom bar labels | `text-[11px]`, `text-[10px]` (`App.tsx:232`) |
| `--radius-tab` 10px | chosen segment and tab | `rounded-[10px]` ×2 (`forms.tsx:238`, `Resell.tsx`) |
| `--color-down`, `--color-up`, `--color-flat` | direction pair and neutral (DESIGN.md) | new |
| `--color-heat1` … `--color-heat5` | blue ramp, dark flips the anchor | new |
| `--color-on-heat1` … `--color-on-heat5` | the colour of an icon on a heat cell, per step, at least 3:1 (DESIGN.md, Heat) | new |

Tailwind's own sizes that the code uses already (`text-sm` 424 times, `text-xl`, `text-2xl`, `rounded-2xl`, `rounded-xl`, `rounded-lg`, `rounded-full`) are the scale and stay as they are.

### 4.2 Shared parts (`web/src/components`)

| Part | Where | What |
|---|---|---|
| `TabBar` | `ui.tsx` (from `ResellTabs`) | `nav` with `aria-label`, links with `aria-current`; the current tab in weight 600, the others 500 (the `raised` fill alone is 1.24:1 on the bar in dark mode). Up to 6 tabs all show, wrapping on a phone; with 7 or more, the first 4 show and the rest go under **More** (a button with `aria-expanded` and a list of links; reads "More: Costs" when the page is under it; Escape closes; focus returns to the button). Used by Buy to resell (8 tabs: 4 and More) and Dashboards (6 tabs: all show, no More) |
| `StatTile` | `ui.tsx` (beside `Stat`) | label, value, optional change (▼/▲, signed text, its base), age; a link when `to` is given; KPI row of 2 to 4 |
| `Age` | `domain.tsx` | "seen today at 01:12", "seen 5 days ago", "seen on 8 Dec"; muted, clock icon; grey price after 7 days. Replaces the age texts built in several places (they keep their words) |
| `TooEarly` | `ui.tsx` | `Notice` "Too early to say: from <day>." The day is required by its type |
| `Change` | `domain.tsx` | ▼ 12 ₾ (−8%) with a `down`/`up` swatch; accessible text "down 12 lari, 8 percent" |
| `FilterRow` | `ui.tsx` | one wrapping row of segmented controls and selects above a dashboard; changes write the query string so each view has an address |
| `ChartCard` | `charts.tsx` | title, what-it-is-not line, plot, legend, "Show as table" |
| `seriesColour(key, keys)` | `lib/colours.ts` (new) | the colour of a shop from its order of first appearance in the chart's data, never from the visible index |

`ShopHistory` takes `seriesColour`. `StepLine` (the sparkline of My list rows) joins all its points with H/V segments today (`StepLine.tsx:20-21`), and its points (`ShopPointDto(Day, Price)`, `ShopDtos.cs:251`) carry no gaps, so a gap is drawn as a known price. **Decision:** `ShopPointDto` gets `bool AfterGap = false` at the end. `TrackHistory.Of` (`src/GeDeals.Valuation/Shops/TrackHistory.cs`) already keeps only known days (`UsualPrice.IsKnown`); where two known days are not next to each other it adds a point on the last day before the gap (if there is none) and marks the next point `AfterGap`. `StepLine` starts a new sub-path (`M`) at such a point, so the gap stays empty. Lowest and highest do not change (they come from the same prices).

### 4.3 Lazy routes

Today every page is imported eagerly. Dashboards (`pages/dashboards/*`), Buy to resell pages, Settings pages and the second-hand pages become `React.lazy` routes with one `Suspense` fallback (`Skeleton`). Home, Shops, the search results, the product page and My list stay in the main chunk, so the daily path does not wait.

### 4.4 Checks

`npx tsc -b`, `npm run lint`, `npx vitest run tests/screens.test.tsx` after each replacement step; a grep that finds no `text-[` and no `rounded-[` left; screenshots before and after of 8 pages (Home, search, product, budget, sites, settings, my list, market) at 1280 and 390, light and dark: same look. Bundle: `npm run build` into another folder (`npx vite build --outDir <folder>`), main chunk and Recharts chunk sizes written down.

## 5. NAV: menu, Home and old addresses

### 5.1 The menu

| Wide (≥1024 px), sidebar | Phone (<1024 px), bottom bar | Opens | Active on |
|---|---|---|---|
| Home | Home | `/` | `/` |
| Shops | Shops | `/shops` | `/shops/*` |
| Second-hand | (from the Shops page, its first link, and Home search) | `/second-hand` | second-hand routes |
| **Dashboards** (new) | **Dashboards** | `/dashboards` → `/dashboards/prices` | `/dashboards/*` |
| **Resell** (new) | **Resell** | `/resell/budget` | `/resell/*`, `/brief` |
| My list | My list | `/my-list` | `/my-list`, `/new` |
| Settings (bottom of the sidebar) | gear icon in the header, `aria-label` "Settings" | `/settings` | `/settings/*` |

Why: the owner's daily jobs are look (Home, Dashboards), find (Shops), act on money (Resell) and follow (My list). Second-hand keeps its page but leaves the phone bar: 6 of its 7 sites are stopped, and the bar must stay at 5 columns at 390 px (about 78 px each; "Dashboards" at 11 px fits). The menu label is "Resell"; the page title stays "Buy to resell".

Wide sidebar under the menu: the four technical lines (listings collected, prices in shops, sites not read, dollar rate) become **one line**, a link to `/dashboards/data` (finding 14). The dollar rate stays on the pages that use it (landed cost, Import costs).

The line says only what is new, so it does not warn every day about the same known things: **"Data: no new problems"**, or **"Data: 5 new problems"**. Words used by the line, the Home tile, Data today ("33 need a fix · 26 to decide", two links) and Data health. The line and the tile count **Georgia only**: the tile opens Data health, whose market is Georgia at first, and its number must be the number of rows it opens. A source of the USA with trouble (a refused key) shows on Data health with the market USA and in the market line of Data today:

- **Needs a fix**: a site whose `NeedsYou` reason (`SourceEndpoints.cs:250`) is anything but `ReadRules` and `NoRobots` (stopped, page changed, sold out, no prices, wrong prices, no answer, moved, key refused, …).
- **New**: of those, a site whose trouble began yesterday or today (`TroubleSince`, or the day of `BlockedAt` for a stopped site).
- **To decide**: `ReadRules` and `NoRobots`: new sites that wait for the owner to read their rules or robots page. Nothing is broken; they are never counted as problems.
- The share seen in 2 days is **not** on the line or the tile: 44.5% is normal when most sites are read every 3 to 6 days. It is on Data health, with that sentence.

Real mix on 8 Dec (GET `/api/sources`, Georgia): `ReadRules` 23, `NoRobots` 3, page changed 13, stopped 12, sold out 7, no prices 1 → needs a fix 33, new 5 (page changed 2 and sold out 1 since 8 Dec, no prices 1 and stopped 1 since 7 Dec), to decide 26. The line reads "Data: 5 new problems".

### 5.2 Home: "Today"

Order from the top, at 1280 and 390 px:

1. `h1` **Today**, lead "Tue 8 Dec. Asking prices we saw, not sales."
2. The search field, labelled "What do you want to buy?" (the same field, shops and second-hand).
3. **Four stat tiles** (KPI row; 4 columns at 1280, 2×2 at 390), each a link with its age:

| Tile | Value | Change line | Opens | Empty or early |
|---|---|---|---|---|
| Price changes found since yesterday | 4 | ▼ 1 down · ▲ 3 up · 40 shop offers starting or ending, apart; age line "as of 14:30" | `/dashboards/changes?days=1` | "No change found since yesterday" (the shop offers part stays when it is not 0) |
| My list | 2 cheaper | of 7 you track · 1 reached | `/my-list` | "Nothing tracked yet" → Track a price |
| My money | 1,590 ₾ tied up | result +210 ₾ sold | `/dashboards/money` | "Nothing bought yet" |
| Sites that need a fix | 33 | 5 new since yesterday · 26 new sites to decide | `/dashboards/data?show=needsFix`; the "to decide" part is its own link to `/dashboards/data?show=toDecide` | "All sites read fine" (the "to decide" part stays when it is not 0) |

The first tile counts changes whose new price was first seen since yesterday 00:00 (Tbilisi), **without** shop offers starting or ending (9.1): those are counted apart on the same tile, so the end of a sale is never read as a market rise. It says "found", not "changed": a site is read every 3 to 6 days, so a change found today may be days old (7.3). Its age is the time of the last finished `Changes` run (`asOf`, 9.1), "as of 14:30"; when that is more than 2 hours old the tile says "Changes not read since 11:00" with a `warn` tag (the job runs every 30 minutes, so 2 hours means it stopped or fails). The words of the last tile are defined in 5.1; the number on the tile is the number of rows its link opens (test in 15.1).

4. **Look at these**: made from the Money brief of the day (`GET /api/brief?period=day`, 0.06 s measured; no new endpoint), and it **replaces the Money brief block** of 0.11 in the same place with the same switch, so Home does not say the same thing twice. At most 5 rows, in this order: My list messages of the day (`list`: reached your price, new lowest), what you hold below break-even or past your sell-by day (`holdings` with their `hold` facts), then new chances (`chances`); each row says why it is here, and the block's age is the brief's `madeAt`. "See the whole brief" opens `/brief`, which keeps everything else of the brief (niches, season, judged today, stopped sites). Empty (`empty` true, or no row of the three): "Nothing to look at today" and the link.
5. The other blocks of 0.11 (`BlockEditor`, "Change this page"), each **3 rows at first, 5 as a choice**, with "See all". Who never changed the blocks of 0.11 (the owner on 8 Dec) gets the new ones, so 3 rows. Data today keeps its switch; the tiles are a block too ("At a glance", on by default) and can be hidden.

The tiles come from **one** request, `GET /api/dashboards/today` (section 13), built from four cheap queries, never from `/data/health` or `/shops/home`. **The 0.11 blocks still come from `/shops/home`** (`HomePage.tsx:94`, `useShopHome()`, 4.45 s in one sample on 8 Dec): their speed is not fixed in 0.12. The page does not wait for it: the title, the search, the tiles and Look at these show as soon as their own fast answers come, and the 0.11 blocks below show a `Skeleton` until `/shops/home` answers. Target: Home under 2,500 px tall at 1280 with the default blocks (4,651 px today). **Measured** on the mock (full scenario, default blocks, headless Chrome): 4,387 px at 1280 and 6,790 at 390 with 5 rows; **3,572 px at 1280 and 5,482 at 390 with 3 rows**. The target is not met: the rest is Ideas to resell (549 px), Second-hand (536), Ends soon (456) and Worth a look (392). Decision for the owner in 18.1.

### 5.3 Old addresses

| Old | New | How |
|---|---|---|
| `/flips` | `/resell/purchases` | `Moved` |
| `/flips?tab=costs` | `/resell/costs` | a `FlipsMoved` that reads `tab` (`Moved` keeps the query, so it needs its own small case) |
| `/flips#flip-3` | `/resell/purchases#flip-3` | `Moved` and `FlipsMoved` keep the hash too (today `Moved` keeps only the query, `App.tsx:123-127`) |
| `/resell` (Ideas) | stays `/resell` | the Ideas tab keeps its address |
| `/brief` | stays | shown under More in the Resell bar |
| `/settings/sites?view=health` (with `show`, `market`) | `/dashboards/data` with the same `show` and `market` | `SitesPage` redirects when `view=health`; the Sites page keeps the site cards and settings. The health table of 0.11 moves with it (section 11), so one question has one screen |
| `/second-hand`, `/market` and all other routes | stay | links added to the dashboards |
| `/dashboards` | `/dashboards/prices` | `Navigate` |

Messages already sent with `/flips` links keep working. The in-app links to one purchase point at the new address: `Brief.tsx:69`, `shops.tsx:316` and `HomePage.tsx:326` (`/flips#flip-<id>` → `/resell/purchases#flip-<id>`); `DataHealth.tsx:67,71,124,141` point at `/dashboards/data`. `screens.test.tsx` gets every new address and keeps the old ones (they must land on the new page without a console error).

### 5.4 Buy to resell bar

`TabBar` with: **Spend my budget** (`/resell/budget`), **Ideas** (`/resell`), **My purchases** (`/resell/purchases`), **Niches** (`/resell/niches`); under **More**: From the USA (while the USA is on), When to buy, Costs (`/resell/costs`), Money brief (`/brief`). One `h1` "Buy to resell" for all; the tab's name is the `h2` and the document title ("Spend my budget – GE Deal Tracker"). Today `Page` sets `document.title` from the same `title` it shows as the `h1` (`ui.tsx:80-88`), so `Page` gets an optional `docTitle` prop (default: `title`); the pages of a tab bar pass their tab's name. The nav keeps the name "Buy to resell" (tests find it).

## 6. EASIER: each screen

Each line names the audit finding (number in the order of the audit), the change and its check. Screens not named keep their look apart from the tokens. A check goes into the existing test file of its area (`shops.test.tsx` for Home, search, product page and Sites; `market.test.tsx` for Check a price; `markets.test.tsx` for the USA dialog; `landed.test.tsx`; `data-health.test.tsx`; `resell.test.tsx` and `budget.test.tsx`), or into the new `nav.test.tsx` and `dashboards.test.tsx`; which existing file holds a case was not checked one by one.

| # | Screen | Change | Check |
|---|---|---|---|
| 1 | Whole app | Dashboards in the menu with six views (sections 7 to 12); the changes view has the period 1, 7, 30, 90 days and a kind | nav test; dashboards tests |
| 2 | Second-hand, Check a price | The Model field takes a model typed by hand ("Not in our listings: the answer is weaker"); Brand and Model are filled from the search words (`/check?q=iphone 13`); under the answer "Used ones in shops" (shop items of that model with condition used, from the search API). Whether `POST` of a check accepts a model that no listing has is **unverified**: the refusal seen is in the web (`forms.tsx:402`); if the API refuses too, the typed model is sent as words and the answer says it compared by words | check test: "iPhone 13" typed is accepted; the answer has the weaker-note; search words carried |
| 3 | Buy to resell, `/flips` | Own menu entry, 4 tabs + More, purchases and costs under `/resell/…`, old addresses redirect (5.3, 5.4). My purchases starts with a KPI row (tied up, plans, sold, result) and links to My money | resell, budget, usa-ideas tests with the new tab names; redirect tests |
| 4 | Product page | Order: name, figure price with its shop and age, verdict tag, **Track** (primary) and **More** (Update now, Calculate a resale, I saw another price, Look in the USA, Cost of a US price); then **Price over time** (section 8); then Where; then Is it a good price; then In the USA and the rest | product test: chart heading before "Where"; one primary button |
| 5 | Home | Section 5.2 | home test: 4 tiles with ages, links; height check by screenshot |
| 6 | Words | Three ways to follow something stay three, each with its own dialog or switch and its own endpoint; only names change: (a) **Track** a shop price or kind: `TellMeDialog` with "Tell me when" inside, `POST`/`PUT /api/shops/targets` (unchanged); (b) second-hand **Watch this** becomes **Track new offers**: `WatchDialog` with how often sites are looked at and Telegram, `POST /api/follows` (only the label changes); (c) niche **Follow** stays a one-tap switch, `POST /api/resell/niches/{key}/follow` and `/unfollow`, at most one message a day (name and behaviour unchanged). **Tell me** only for messages. **Save search** with "Tell me when" in the same dialog only where it fits (finding 13). Unique titles: shop search results "Shop prices", second-hand market "Second-hand prices"; one `h1` per tab bar, and a document title of its own per tab (`docTitle`, 5.4) | a test that the document title of every route in `PAGES` is unique (15.1); one test per action that it still calls its own endpoint (`/shops/targets`, `/follows`, `/resell/niches/{key}/follow`) and that Follow saves in one tap with no dialog; changed strings change their tests in the same edit |
| 7 | Search suggestions, product names | Products are named brand + model + size or facts when known ("Ekrani Book 15, 16/512"), the kind as a small label. Built in one server function (`ShopNames.Display`, new) from `Brand`, the model and the kind's facts; stored data does not change. The model is the one `ShopModels` reads from the title (phones, tablets, watches, consoles), else `ModelCode` only when it is made of words ("Book 15"): `ModelCode` is mostly the shop's article code ("DV3337-200", 15,450 of 16,851 real ones), which names nothing, so such a product keeps its 0.11 name (review, round 2). Where today's name "Kind, Brand" is built was not pinned down (the code graph points at `ShopText`/`ShopKinds`; unverified). Without a model the name stays as today and suggestions show the site title as a second line | Core test: the two "Laptops, Ekrani" products get different names; a product with no model keeps its name |
| 8 | Settings, Data health | Data health dashboard (section 11), with the per-site health table of 0.11 under its heatmap. Settings, Data keeps the switches and backups and links to it; Sites `?view=health` redirects to it (5.3) | health tests; redirect test |
| 9 | Spend my budget on a phone | Answer first. The choices are one summary line ("2,000 ₾ · 60 days · Careful · Change"); **Change** opens the form in place (not a dialog). First visit with no saved choices: the defaults answer at once | budget test: answer heading before the form fields; at 390 px the first line of the answer is in the first screen (screenshot) |
| 10 | Settings, Sites | Filter first; groups **Needs you**, **Errors**, **No trouble** with counts (No trouble also counts the sites not read yet and off: they are not "good"; review, round 2); No trouble folded; each card's rules and links under "Details". Target under 3,000 px at 1280 (10,260 today) | sites test: three group headings with counts; No trouble closed |
| 11 | Shops search with no result | "No shop price for this" first, then "Look in second-hand" (a link with the words), then "Who sells such things" folded | find test: order of the three |
| 12 | Settings, Markets, USA switch | The dialog has three short lines and the forwarder choice, plus "More about keys" (a link to the USA sources page, where the long text moves). Each US source card shows its state and next step; the rest under "Details" | abroad test: dialog has the forwarder select and the link; the key steps still in order |
| 13 | Save search / Tell me when | One dialog "Save search". A saved search keeps any list address with its filters (`SaveSearch.tsx:17-22`), but a tracked line holds only product, kind, brand, size, for whom and shop (`ShopTargetInputDto`, `ShopDtos.cs:230-232`). So "Tell me when: never / it is a good price / at or below … / at each new lowest" shows **only** when the address maps to a line: a shop list of one kind (`/shops/kind/:code`, or `/shops/find` with `kind` and no `q`) whose other filters are only `brand`, `shop`, `size`, `for` (a pure `targetOf(path)` in `lib/`, null otherwise). Then saving makes the same tracked line as today's Tell me when (no new backend). Otherwise the dialog says "Messages work for one kind, with brand, shop, size or for whom only." and saves the search alone. Second-hand and Resell searches never map | `targetOf` unit tests first; save-search test: a kind + brand search shows "Tell me when" and posts `/shops/targets` with that kind and brand; a search with text (`q`) or `valid`/`priceFor`/`part` shows the note and posts nothing to `/shops/targets` |
| 14 | Sidebar | One data line (5.1) | shell test |
| 15 | Targets on a phone | Chips and main actions at least 44 px on phones; inline links at least 24 px tall or spaced (WCAG 2.5.8). Category chips (23 px today) grow | a test of `min-h` classes on chips; screenshots at 390 |
| 16 | Date fields | Native date field with the written date next to it ("8 Dec 2026") in Data export and Add purchase | test: the written date follows the value |
| 17 | Settings, Save a page | Shows "the folder `extension` of the project" with **Copy the folder path** (writes the path to the clipboard, never on screen) | test: no `/api/status` path text in the page |
| 18 | Build | Lazy routes (4.3) | bundle sizes (section 7.5) |
| 19 | Product, Cost of a US price | Weight options short ("2.5 kg (our guess)"), the box and "estimate" as a note under the field | landed test: the note shows the size |
| 20 | Shops, Offers now | One link "All offers" | shops test |

## 7. Dashboards: what all six share

### 7.1 Address and tabs

One lazy route family `/dashboards/:view`, one `TabBar` (`aria-label` "Dashboards"), one `h1` **Dashboards**; the tab's name is the `h2` and the document title ("Biggest changes – GE Deal Tracker", `docTitle`, 5.4):

| Tab (all 6 show, no More; they wrap on a phone) | Address | Section |
|---|---|---|
| Product prices | `/dashboards/prices` | 8 |
| Biggest changes | `/dashboards/changes` | 9.1 |
| Prices by kind | `/dashboards/kinds` | 9.2 |
| My money | `/dashboards/money` | 10 |
| Data health | `/dashboards/data` | 11 |
| USA vs Georgia | `/dashboards/usa` | 12 |

Every filter is in the query string (`?days=7&kind=phones`), so a view can be bookmarked, and Back works. Why `/dashboards` and not `/boards`: the owner's word, and the menu label, are "dashboards".

### 7.2 Layout of a view

Title and tab bar; the filter row (all choices from lists: segmented periods, a kind select with counts, a market select); a KPI row of 2 to 4 stat tiles; one chart card, full width; its table (open by default on a phone, where a chart of many rows is hard to read); lists. While a filter loads, the old view stays at 60% opacity (`placeholderData: keepPreviousData` of TanStack Query); no skeleton after the first load.

### 7.3 Honest wording on every view

- Under the title: "Asking prices we saw, not sales." (Data health: "What the app read, per site and day.")
- Every price: its `Age`. Every change: between which days it happened ("changed between 5 and 6 Dec"), because a site is read every 3 to 6 days (`roundDays` median 3, p75 6).
- "Too early to say: from <day>." with the day, from section 7.4, whenever a period is longer than the history.
- Charts: gaps stay gaps; no point is drawn between real prices; a week with too few prices is empty and labelled.
- "The shop says it was reduced" is the shop's claim, shown, never counted as a market move: a change that starts or ends a shop offer is counted apart and hidden by default (9.1).
- Every number made by a job says when the job last ran ("as of 14:30"); more than 2 hours late for `Changes`, or a week missing for `KindIndex`, shows a `warn` notice with the time.
- Big jumps (more than 40%) carry "Check it first" (glossary, product guide 7).
- The landed cost shows every part (12).

### 7.4 When each view can say more

Counted from the first shop price, 4 Dec 2026 (Thu), and the first `source_days` row, 7 Dec.

| View, choice | Full from | Before that it says |
|---|---|---|
| Biggest changes, 1 day | now | — |
| Biggest changes, 7 days | 11 Dec 2026 | "Only 5 days of history so far (since 4 Dec). 7 days from 11 Dec." and what exists |
| Biggest changes, 30 days | 3 Jan 2027 | same, with its day |
| Biggest changes, 90 days | 4 Mar 2027 | same |
| Product prices, usual price | 18 Dec 2026 | as the verdicts do today |
| Prices by kind, first index link (weeks from Monday; first full week 7 to 13 Dec; link of 14 to 20 Dec vs 7 to 13 Dec) | 21 Dec 2026 | "Too early to say: from 21 Dec." and the changes by kind (9.2) |
| My money, direction of a holding (14 days) | 18 Dec 2026 for a purchase of today | "too early to say, judge on <day>" (as Hold or sell) |
| Data health, 14 days | 20 Dec 2026 | the days that exist, the rest empty |

### 7.5 Speed and size limits

| What | Limit | How it is checked |
|---|---|---|
| Every `/api/dashboards/*` answer | median under 300 ms, none over 500 ms (PLAN_MARKET.md, 6.2) | 5 tries each on the copy on port 5081 with `ge_deals_copy` |
| `/api/dashboards/today` (Home tiles) | under 300 ms | same |
| `Changes` job, a normal run | under 5 s; first run (backfill) under 60 s | log lines on the copy |
| `KindIndex` job | under 60 s a week | log on the copy, for the weeks that exist |
| Main JS chunk | not larger than 0.11 (947 KB raw, about 271 KB gzip); target under 750 KB raw after 4.3 | build into another folder |
| Recharts | one lazy chunk, unchanged size | same |
| Each dashboard chunk | under 40 KB gzip without Recharts | same |
| Lists | at most 20 rows a page (changes), 25 sites a page (health), 12 products on a board | tests |

## 8. PRICES: price changes per product (D1)

### 8.1 What the owner sees and chooses

**On the product page**, right under the price (finding 4), a card **Price over time**:

- **Period**: 7 days · 30 days (default) · 90 days · All (segmented).
- **Shops**: the cheapest 5 now (default), or chosen from a list of the product's shops with their price and age. Condition New (default) and Used when both exist.
- **KPI row** (4 tiles): **Cheapest now** (price, shop, age); **Change** of the cheapest price since the start of the period: "▼ 12 ₾ (−8%) since 1 Dec", said as "cheapest on 1 Dec of the 3 shops we knew that day". **When the period starts before our first price of the product** (every 30-day period until 3 Jan, since history begins on 4 Dec), it compares from the first day with a price and says so, never "in 30 days": "▼ 12 ₾ (−8%) since 4 Dec, our first price; 30 days from 3 Jan" (the second day is the first price + the period). With prices on one day only: no change, `TooEarly` (below); **Lowest** in the period (price, shop, day); **Highest** in the period (price, shop, day).
- **Chart**: a step line per shop (`stepAfter`), colours by shop (DESIGN.md, Fixed Order), a dot for a price seen on one day, a break where nobody looked, the shop's line ending at its last look. A legend and direct labels at the line ends (shop and price) for up to 4 lines. Crosshair tooltip: each shop's price that day and "seen on 6 Dec".
- **Table** (twin, "Show as table"): per shop: now (price, age), first in the period (price, day), change ₾ and %, lowest (price, day), highest (price, day), last seen. Sorted by price now.
- With fewer than 2 days of prices: the chart is the dots that exist and `TooEarly` "Too early to say how it moves: from <first day + 1>".

**As a dashboard**, `/dashboards/prices`:

- `?product=<id>`: the same card as on the product page, plus a link to the product.
- Without a product: **Choose a product**, from lists first: My list, My purchases, Recently opened (this browser, last 10, kept in `localStorage`, ids only), Biggest drops this week (the first 10 of 9.1); then the search field with the usual suggestions.
- **My list as a board**: small multiples, one card per tracked product (at most 12, a pager after), each with its own y scale, the lowest price we knew each day (gaps where no shop was known; the shop of each point in the tooltip), the change in the period and the age. Never several products on one axis.

### 8.2 Honest wording

"Only what we saw. A gap means that nobody looked." "Lowest and highest are prices we saw, with their day." "The change compares the cheapest price we knew on the first day of the period (or on our first day with a price, when the period starts earlier) with the cheapest now; the shops we knew may differ." "Asking prices, not sales."

### 8.3 API and data

- `ShopPeriodDto` gets `short GapDays` at the end of the record (`src/GeDeals.Core/Dtos/ShopDtos.cs`, the record at about line 166), filled from `shop_prices.gap_days`. `web/src/api/types.ts` with it (`ContractTests`).
- `lib/history.ts` `pointsOf()`: a period with `gapDays > 7` (`ShopQueries.CurrentDays`) yields only its first and last day as points, with a break between (the days between are unknown, `UsualPrice.IsKnown`).
- Change, lowest, highest, ages: worked out on the client from the periods (`lib/priceStats.ts`, new, pure).
- No new endpoint for one product (`GET /api/shops/products/{id}`, 0.41 s measured). The board asks at most 12 at a time; a bulk endpoint only if the board is slower than 2 s on the copy.

## 9. MARKET: biggest changes and prices by kind (D2, D3)

### 9.1 Biggest changes

**Choices** (filter row): Period 1 day · 7 days (default) · 30 days · 90 days; Kind (select, "All kinds" first, then kinds with their count of changes in the period); Direction All · Drops · Rises; Order By % · By ₾; a switch "Also changes to check first (n)" (off); a switch "Also shop offers starting or ending (n)" (off).

**KPI row**: Changes (n, with the line "and n shop offers starting or ending, not counted" while that switch is off), Drops (n, ▼), Rises (n, ▲), Middle change (median %, signed). The four count the rows the filters show. An age line under the row: "as of 14:30" (`asOf`), with the `warn` notice of 7.3 when it is more than 2 hours old.

**Chart**: ranked horizontal bars on one zero line, the 10 largest drops to the left in `down` with ▼ and the 10 largest rises to the right in `up` with ▲, each labelled at its end with the signed % and ₾; the product and shop name beside the bar. A bar is a link to the product. Tooltip and focus: old and new price, between which days, age of the new price.

**Table** (paged, 20 a page): product (name and kind label), shop, was (price, last day seen), now (price, age), change ₾ and %, "changed between 5 and 6 Dec", a tag **"Shop offer"** when the new period starts a shop offer (the shop says it is reduced) or **"Offer ended: back to the shop's old price"** when it ends one, "Check it first" when over 40%.

**What counts as a change.** A new price period of a shop item that follows an earlier period of the same item with `IsLike()` true (same "priced for", currency, "from" flag and condition), currency GEL, not a "from" price, not a price you typed or saved with the extension, and another price. For a period of N days the row shows the **net** change of the item: the old price of its first change in the period and the new price of its last; a net of zero is left out. Only items whose newest price is current (seen in the last 7 days) are listed; the others are counted ("4 more, their price is now older than 7 days").

**Shop offers apart.** A change **starts a shop offer** (`offer_started`) when its new period has `reduced` true; it **ends a shop offer** (`offer_ended`) when its old period had `reduced` true and the new price equals that period's `old_price` exactly. Both are asking prices the shop set on purpose for a while, not a move of the market: on 8 Dec they were 537 of 582 like changes (section 2). They are hidden by default, counted in `totals.offers` and in the switch label, and shown with their tag when the switch is on. A net row of several changes takes the flags of its last change. A rise from a reduced price to another price than its old one is a plain change (not provable as the end of the offer).

**Honest wording**: "Changes of asking prices that we found when we read a shop. Most shops are read every 3 to 6 days, so a change may be a few days old: each row says between which days it happened." "A large change is often a wrong match or another size: check it first."

**Answer** `GET /api/dashboards/changes?days=1|7|30|90&kind=&direction=all|down|up&order=pct|gel&checkFirst=false&offers=false&page=1`:
`{ days, from, historySince, fullFrom, asOf, totals: { changes, down, up, medianPct, checkFirst, offers, notCurrent }, rows: [{ itemId, productId, name, kindCode, kindName, shopCode, shopName, was, wasLastDay, now, nowFirstDay, nowSeenAt, changeGel, changePct, count, offerStarted, offerEnded, checkFirst }], page, pages }`. `asOf` is the time the last `Changes` run finished (below), null before the first run.
`GET /api/dashboards/changes/kinds?days=` gives per kind `{ code, name, changes, down, up, medianPct, offers }`, the 30 kinds with the most changes; `changes` and the rest leave shop offers out, `offers` counts them.

**Pre-computed numbers.** Table `price_changes` (added, section 13), one row per change, written by a new worker job `Changes` (a `JobKind`). **When it runs.** The worker knows only once-a-day jobs today (`JobRunner.DueToday`, `JobRunner.cs:110`: retry after an hour, at most 3 tries a day), and after a failed job it pauses only 30 s (`CollectionWorker.cs:9`) before `NextAsync` picks again in its fixed order. So `Changes` gets its own rule: **due** when 30 minutes have passed since its last finished run (and at once after a start of the app); **after a failure** it is not due for an hour, whatever the order, so a failing `Changes` never holds back the reading. **Its place** in `NextAsync`: after the live checks, the catalog and the queued jobs (`queue.Take()`), before Focus and Sweep, and outside the `canRead` block, because it reads no site. The runner keeps the time of its last finished run in memory and gives it to the endpoints through `JobQueue` (a singleton of the API); that time is `asOf` of the answers, and after a start, until the first run, `asOf` is `max(written_at)` of the table. What the job does: it reads `shop_prices` rows with `id` above its **own mark** (the highest id it has read, kept by the job in memory; after a start of the app the mark begins at the highest `new_price_id` in the table, so only the tail is read again), finds each one's previous period of the same item (index on `item_id`), and inserts the like changes with their two offer flags (`on conflict (new_price_id) do nothing`, so a row read twice adds nothing). The mark moves with every row read, also when no change is found. The first run fills it from all history (638 rows today).

**Why reading by id loses nothing.** Shops are read by up to 8 lanes side by side, outside the job queue (`ShopLanes.cs:98-113`), and "Update now" and the extension write from the API. But every write to `shop_prices` goes through `ShopIngestor`, which takes `pg_advisory_xact_lock(20261204)` before it inserts and holds it until commit (`ShopIngestor.cs:36`, `BeginAsync` at `:156-161`, used by `ApplyAsync`, `TypeAsync`, `LookAsync`, `DeleteAsync`; `ShopPrice.Id` is an identity column, given at insert). So one writer inserts at a time, and ids become visible in the order they were given: a lane cannot commit id 1000 after another has committed 1001. The job reads only committed rows. A `PriceChangesTests` case pins this (15.2); if a later version writes `shop_prices` without that lock, the job must read with an overlap (18.2). **Why a job and not the ingestor**: `ShopIngestor.SavePrice` is the hot path of every reading, and a job can be tested and re-run alone; why not a live query: 1.52 s today on 5 days, growing with every day.

### 9.2 Prices by kind

**Choices**: Kind (select with search, "phones, laptops, tires, TVs" first, then kinds that have an index with their count of matched products; kinds with too few are marked "too few prices"); up to 3 kinds at once; Weeks 12 (default) · 26 · 52.

**KPI row** (for the first kind): Index now (for example "97.6", base 100 in its first week), Change last week (▼ 1.2%), Products compared last week (n in m shops).

**Chart**: one line per kind on one index axis, 100 at the first week, a hairline at 100. One kind: `series`. Two or three: small multiples on a shared scale (not more hues). Under each, a thin row of the count of matched products per week. A week with too few prices is empty and labelled. Table twin: week, index, link %, products, shops, middle change.

**Before the first link (until 21 Dec)**: `TooEarly` "Too early to say: from 21 Dec." and **Changes by kind** from 9.1 (`/changes/kinds`): per kind drops, rises and middle change, ranked by changes, with "Changes we saw, not an index: kinds with more goods read have more changes."

**How the index is made** (honest by construction; same goods with themselves, never a changing mix):

1. Weeks run Monday to Sunday (Tbilisi). The price of an item in a week is the price of the period that covers its last look in that week. Only periods with `gap_days` ≤ 7 count; a price is never carried past its period's last day.
2. Only items of the kind with a price in week w−1 and week w, GEL, per piece, new, not "from", not "Check it first".
3. Per product: the geometric mean of its items' ratios (a product counts once; joins of "Same product?" do not change history, it belongs to the item).
4. Per kind: the geometric mean over products (Jevons). Ratios below 0.5 or above 2.0 are left out (and counted).
5. Chained: I(w) = I(w−1) × link(w), I = 100 in the first week.
6. A week with fewer than 20 matched products or fewer than 3 shops has no link: a gap, "Too few prices to say", and the chain starts again at the next good week **only** on a new base, shown as a new line segment with its own 100 (never bridged).

Text on the page: "An index of asking prices of the same goods, week to week. New models coming and old ones going are not in it. It is not Geostat's index." Geostat's month levels (`/api/resell/seasons`) may sit beside it as a separate small chart named "Official, Geostat", never on the same axis.

**Answer** `GET /api/dashboards/kinds?kinds=phones,laptops&weeks=12|26|52`:
`{ historySince, firstLinkOn, lastFullWeek, lastWrittenWeek, kinds: [{ code, name, weeks: [{ week, index, link, products, items, shops, medianChangePct, gap: null|'tooFew'|'tooEarly', writtenAt }] }] }` (`lastFullWeek`: the Monday of the last week that has ended; `lastWrittenWeek`: the newest week written for any kind, so the page can tell a week not written yet); `GET /api/dashboards/kinds/list` gives `[{ code, name, productsLastWeek, enough }]`.

**Pre-computed numbers.** Table `kind_index_weeks` (added), one row per kind and week, written by a new job `KindIndex`. **When it runs**: it is due on its first chance on or after Monday 06:00 (Tbilisi) whenever a full week (Monday to Sunday) is not written yet, so a PC that is off on Monday writes the week on Tuesday or later, and nothing is lost. It writes **every full week missing** since the last written one (none written: since the first full week, 7 Dec), oldest first, so the chain goes on and never restarts at 100 for a missed Monday. After a failure it waits an hour and stops for the day after 3 tries, as the daily jobs do (`DueToday`). Its place in `NextAsync`: right after `SourceDays`, outside the `canRead` block (it reads no site). It reads the periods with `last_seen_at` from the Monday of the first missing week minus 7 days (the week before is needed for the first link) by one plain scan of `shop_prices` (a full scan took 1.52 s on 8 Dec; its time is checked on the copy against the 60 s limit of 7.5). **No index on `last_seen_at`**: that column is written on every look of every item (`ShopIngestor.cs:557`), and an index on it would make each of those updates write an index entry too (no more HOT updates), slowing the busiest write of the app for a job that runs once a week. Rows are only added: a week is written once; reads that come later for that week do not change it (said in the table: "written on Mon 21 Dec 06:10", from `written_at`, given per week as `writtenAt`). When the last full week is not written by Tuesday 06:00, the view shows a `warn` notice "The index of the week of 14 Dec is not written yet" (7.3). The first run writes every full week since 7 Dec.

## 10. MONEY: my money (D4)

**Choices**: Period 30 days · 90 days · All (default All).

**KPI row**: **Tied up** (money in goods not sold yet, and in how many purchases); **Result** of what is sold (after costs, or "before costs" when costs are not set); **Waiting**: what is left over if every held piece **that has a hoped price** sells at it, labelled "Your number, not a forecast"; the hoped price is optional (`FlipInputDto.HopedPriceGel`, `Dtos.cs:353`), so pieces without one are not counted and the tile says so: "2 pieces have no hoped price, not counted" (with none: "No hoped price set" and no value); **Rest of your budget choice**: the 2,000 ₾ you gave Spend my budget minus what is tied up, with the line "A choice, not cash" (section 17: the budget is not money in hand). When more is tied up than the choice, the tile says "300 ₾ more than your budget choice" and no bar is drawn.

**Chart 1**: one tall segmented bar of the budget choice in **2 parts that add up to it**: Tied up (`series`) · Rest of your budget choice (`flat`, with a direct label: DESIGN.md, Flat). Plans are not a part: they are a line of their own under the bar, "500 ₾ planned, not bought". Legend and table. No bar when tied up is more than the choice.
**Chart 2**: a step line of the result of sales over time (one series, no legend), from the first sale; nothing is drawn before it.
**List**: a meter list of holdings, each: name, tied up, days left to your sell-by day as a bar, and tags with icon and words: "past your day", "shops now below your break-even", direction ("falling", "too early to say, judge on 18 Dec").

**Empty (today: 0 purchases)**: "Nothing bought yet. When you buy something from your ideas, record it in My purchases and it shows here." Buttons: **Spend my budget**, **My purchases**. Not an error.

**Honest wording**: "Facts, not advice." "Result after the costs you set." "Before costs" when none are set. "Waiting is your number, not a forecast."

**Answer** `GET /api/dashboards/money?days=` (worked out per request from `flips` and `NicheChoices.Money`; few rows, no table): `{ given, tiedUp, open, inPlans, restOfChoice (given − tiedUp, below 0 when more is tied up), result, costsSet, waiting (null when no held piece has a hoped price), noHopedPrice (pieces held without one), weeks: [{ week, tiedUp, result }], holdings: [{ flipId, name, tiedUpLeft, sellBy, daysLeft, belowBreakEven, direction, judgeOn }] }`. The same summary also fills the KPI row of My purchases (finding 3).

## 11. HEALTH: data health (D5)

**Choices**: Market Georgia (default) · USA; Days 14 (default) · 30 · 90; Show All sites · Needs a fix · To decide · Errors · Stopped · Slow. The `show` values of 0.11 (`DataHealth.tsx:279`: `all`, `needsYou`, `errors`, `stopped`, `slow`) stay, so old links keep their filter, and two are added with the words of 5.1: `needsFix` (`needsYou` is set and is not `readRules` or `noRobots`) and `toDecide` (it is one of those two). The 0.11 `needsYou` filter (`DataHealth.tsx:283`, `x.needsYou !== null`) keeps both, 59 sites on 8 Dec against 33 that need a fix, so no tile or KPI links to it any more; an old link with `show=needsYou` still opens it, and the segmented control then shows "Needs a fix or to decide".

**KPI row**: **Seen in 2 days** (share of goods, weighted by goods, so large slow sites count as they weigh: 44.5% today, not the median of sites, 100%; with the line "Most sites are read every 3 to 6 days, so under half seen in 2 days is normal"); **Sites that need a fix** (n, and "n new since yesterday", words of 5.1, link to `show=needsFix`); **New sites to decide** (n, `ReadRules` and `NoRobots`, link to `show=toDecide`); **History** "since 4 Dec, usual price from 18 Dec".

**Chart 1**: a line of the share seen in 2 days per day (one series, 0 to 100%).
**Chart 2**: a heatmap of sites × days in the heat ramp (more seen is darker in light mode, lighter in dark), the worst sites first, 25 rows a page, an icon in a cell with failed runs (in the on-cell colour of its step, `on-heat1` … `on-heat5`, DESIGN.md, Heat; its words "2 failed runs" in the tooltip, the accessible name and the table), an empty cell where no row exists for that day, a scale legend under it. Each row starts with the site and its one action ("Read its rules", "Continue reading", "Nothing to do"), the same actions as Settings, Sites. Table twin.
**Per-site table**: under the heatmap, the health table of 0.11 (`SiteHealthTable`, and `AbroadHealthTable` for the USA, `DataHealth.tsx`), with its columns and filter as they are: goods, what the site says, seen, round, last, shares, since. It moves here from Sites `?view=health`, which redirects (5.3).
**USA**: counts only (offers held, may be shown, deleted today, calls of the day), our own bookkeeping, as in Data today of 0.11.

**Honest wording**: "What the app read, per site and day. A site read every 6 days is not 'broken': its round is slow."

**Answer** `GET /api/dashboards/health?days=14|30|90&market=GE|US&show=all|needsFix|toDecide|needsYou|errors|stopped|slow&page=`: `{ firstDay, days: [{ day, goods, seen2d, sharePct, failedRuns, pages }], now: { needFix, newSinceYesterday, toDecide, errors, sharePct }, sites: [{ code, name, action, cells: [{ day, sharePct, failedRuns }] }], page, pages }`. Reads only `source_days` (275 rows a day, about 100,000 a year, already indexed on `day`) and the state of `sources`, with the same rule as the Sites page through two shared parts, not copies: `NeedsYou(source, today, moved)` (`SourceEndpoints.cs:250`, made `internal`; it reads only fields of the source, plus the moved lists) and `SourceHealthAsync`. **Not** `SourceEndpoints.ToDtosAsync`: it groups all `shop_items` (`:270-275`) and `/api/sources` alone took 0.36 s on 8 Dec, over the 300 ms limit. The per-site table keeps reading `/api/sources` as in 0.11 (it is that page's table). **No migration.**

## 12. USA: USA vs Georgia (D6)

**Choices**: Kind (from the kinds that have ideas from the USA); Use To resell (default) · For your own use.

**When the USA is on and eBay has offers**: one row per Georgian product with a paired eBay offer, **in the order of `/api/resell/import`** (eBay's own order; not sorted by difference until eBay answers HANDOFF, Decide 3). Each row is a **dumbbell** on one lari axis: the landed price in Tbilisi and the cheapest current Georgian shop price, each with its day or hours ("eBay, seen 2 h ago, may be shown until 16:00"; "Brickline, seen today"). Under it a thin segmented bar of the landed parts in 4 groups (US price, transport, taxes, fees) and **every part** in a table beside it: amount, source, "estimate" where it is one. Best Buy offers are not in it (licence: display only).

**On the product page** (Price over time, while the USA is on and an offer may be shown): one labelled reference line "landed today, eBay, seen 2 h ago", never a US line over time.

**When the USA is off or no key is set** (the owner today): "The USA is off" or "No key yet", what each needs (one line each, link to Settings, Markets), and **Cost of a US price** in place: dollar price, US shipping, kind, weight, then the breakdown for both uses. Nothing is read and nothing is kept.

**Honest wording**: "Differences between asking prices with estimated costs, not profit." "Is this a low price for the USA? We cannot say: no history of US prices is kept." "This is an estimate, not a customs decision."

**API**: none new. `GET /api/resell/import`, `GET /api/abroad/products/{id}`, `GET /api/abroad/offers/{id}/landed`, `POST /api/import/landed`. No US number is stored, averaged or ranked by us.

## 13. Database and endpoints

**One migration that only adds, `Version012Changes`:**

| Table | Columns | Written by |
|---|---|---|
| `price_changes` | `id` bigserial; `item_id` → `shop_items`; `old_price_id`, `new_price_id` (unique) → `shop_prices`; all three foreign keys **`ON DELETE CASCADE`** (the table is derived and can be rebuilt; deleting a site in Settings deletes its `shop_prices` and `shop_items` with `ExecuteDelete`, `ShopLooker.cs:249-251`, and a deleted typed price does the same, `ShopIngestor.DeleteAsync`; with `Restrict`, as `ShopPrice` → item uses, `AppDbContext.cs:343`, those deletes would fail); `old_price`, `new_price` numeric; `change_gel`, `change_pct` numeric; `old_last_day`, `new_first_day` date; `check_first`, `offer_started` (the new period has `reduced` true), `offer_ended` (the old period had `reduced` true and the new price equals its `old_price`) bool (9.1); `written_at` timestamptz. Indexes: (`new_first_day`), (`change_pct`). Kind and product are read through `shop_items` at query time, so a later "Same product?" join or a new kind moves them without touching this table | job `Changes` |
| `kind_index_weeks` | key (`kind_code`, `week`); `link`, `index_value` numeric null; `matched_items`, `matched_products`, `shops` int; `median_change_pct` numeric null; `gap` text null; `written_at` | job `KindIndex` |

No index on `shop_prices` (9.2: `last_seen_at` is written on every look). Nothing is changed or removed in old tables; `ShopMigrationTests` gets a case for `Version012Changes` (Up and Down, old tables same content). Both new tables are derived from `shop_prices` and can be rebuilt; the daily dumps keep them (small).

**Endpoints** (all `GET`, all below `/api`, wrong input gives 400 with the field; DTOs into `web/src/api/types.ts`, `ContractTests`):

| Request | Feature |
|---|---|
| `/dashboards/today` | `NAV` (Home tiles) |
| `ShopPeriodDto.GapDays` on `/shops/products/{id}` | `PRICES` |
| `/dashboards/changes`, `/dashboards/changes/kinds`, `/dashboards/kinds`, `/dashboards/kinds/list` | `MARKET` |
| `/dashboards/money` | `MONEY` |
| `/dashboards/health` | `HEALTH` |
| none new | `USA` |

`/dashboards/today` = `{ changes: { down, up, offers, since, asOf }, myList: { tracked, cheaper, reached }, money: { open, tiedUp, result }, data: { needFix, newSinceYesterday, toDecide, day } }`, from `price_changes`, the My list query, `flips` and `sources` with `NeedsYou` (words of 5.1; not `ToDtosAsync`, section 11). `changes.down` and `changes.up` leave shop offers out and `changes.offers` counts them (9.1); `changes.asOf` is the `asOf` of 9.1. The sidebar line reads `data.newSinceYesterday` from the same answer. If the My list part alone takes more than 150 ms on the copy, the tile asks My list's own endpoint instead.

## 14. Task test after

The same 10 tasks as the audit, with made-up data (mock) and on the copy with real data. A step is one click, one choice or one typed field.

| # | Task | Before (0.11) | Target (0.12) | Path |
|---|---|---|---|---|
| 1 | What changed in prices since yesterday | 1 step, not done | 1 (tile on Home), 2 to see the list | Home tile → Biggest changes, 1 day |
| 2 | Find a used iPhone 13 and say if the price is good | 10 steps, not done | 4 | Second-hand search "iphone 13" → Check a price (filled) → price → Check |
| 3 | How the price of one product changed this month across shops | 3, partly | 3, with change ₾ and %, lowest, highest and ages on screen without reading the chart | search → product → 30 days (default) |
| 4 | Which kinds got cheaper this week | 3, not done | 2 | Dashboards → Prices by kind (before 21 Dec: "Too early to say: from 21 Dec" and changes by kind) |
| 5 | I have 2,000 lari: what should I buy | 3 | 1 | Resell (opens Spend my budget with the answer first) |
| 6 | Is it cheaper to bring this laptop from the USA | 5 | 3 without a key | product → More, Cost of a US price → price |
| 7 | How much money is in goods and what did I earn | 3 | 1 | Home tile My money (or Dashboards → My money) |
| 8 | Is my data fresh, and which site is broken | 3 | 2 | sidebar data line or Home tile → Data health, Errors |
| 9 | Save a search and be told when the price drops | 5 | 3 | a kind (with brand or shop) → Save search → condition, Save |
| 10 | Switch on the USA and add a key | 7 | 5 | Settings, Markets → switch, forwarder → source card: rules, key, switch |

Done means: the answer is on screen, with its ages, at 1280 and at 390 px, in light and dark, with the keyboard only. Screenshots under `%USERPROFILE%\ge-deal-tools\ui012\after\`, never in OneDrive, no Windows user name on screen.

## 15. Tests

### 15.1 Web (`web/tests`)

New file **`dashboards.test.tsx`**:

1. `/dashboards` lands on `/dashboards/prices`; the nav "Dashboards" has 6 links and no More button; `aria-current` on the open view, and that link has weight 600.
2. Product prices, mock product with shops A (periods 3.90 ₾ 1 to 3 Dec, 3.90 ₾ 6 to 8 Dec, `gapDays` 1) and B (3.60 ₾ 1 to 8 Dec): the chart path of A has two sub-paths (no line over 4 to 5 Dec); the table has "3.90 ₾", "seen on 8 Dec" for A; tiles: cheapest now 3.60 ₾ at B, lowest 3.60 ₾, highest 3.90 ₾. **Period before our first price**: a mock product whose first prices are on 4 Dec, with 30 days chosen on 8 Dec: the Change tile reads "since 4 Dec, our first price; 30 days from 3 Jan" and never "in 30 days"; with prices on one day only, no change and "Too early to say".
3. A period with `gapDays` 9 from 1 to 20 Dec gives points only on 1 and 20 Dec (`pointsOf`).
4. Fixed colours: with shops A, B, C drawn, hiding B leaves A and C in the same colours as before (`seriesColour`).
5. Every price in the Product prices table and in the Biggest changes table has an age text (a regex over each row: "seen …").
6. The table of every chart has the same numbers as the tooltip of the last day (Product prices) and as the bar labels (Biggest changes).
7. Biggest changes in the `early` scenario with 30 days: "Too early to say" with "3 Jan"; in `empty`: "No change read" empty state, not an `alert`.
8. Biggest changes: rows with `checkFirst` are hidden until the switch "Also changes to check first" is on; the count in the switch label matches. Rows with `offerStarted` or `offerEnded` are hidden until "Also shop offers starting or ending" is on; its count equals `totals.offers` and the Changes tile's line; shown, they carry "Shop offer" or "Offer ended: back to the shop's old price". With `asOf` 3 hours old, the view and the Home tile show the `warn` notice with its time; 20 minutes old, no notice and "as of …".
9. Prices by kind in `early`: "Too early to say: from 21 Dec." and the changes-by-kind table; in `full`: a week with `gap: 'tooFew'` has no point and says "Too few prices to say".
10. My money in `empty`: "Nothing bought yet" with links to `/resell/budget` and `/resell/purchases`; in `full`: the bar has 2 parts whose widths add up to the whole (tied up 179 ₾ and rest of your budget choice 1,821 ₾ of 2,000 ₾); plans are a line "500 ₾ planned, not bought", not a part of the bar; the tile says "A choice, not cash"; "Your number, not a forecast" is present; with a held piece without a hoped price: "1 piece has no hoped price, not counted". Over the choice (tied up 2,300 ₾ of 2,000 ₾): "300 ₾ more than your budget choice" and no bar.
11. Data health: share seen is weighted (mock: site A 1,000 goods 100% seen, site B 9,000 goods 0% seen gives 10%, not 50%); the heatmap has 25 rows and a pager; a cell with failed runs has an icon with a label, and the icon's colour is the on-cell colour of its step (heat5 in dark mode: not `ink`). `show=needsFix` with the real mix of 5.1 lists 33 sites, `show=toDecide` 26, `show=needsYou` 59 (old links); the Sites that need a fix tile links to `show=needsFix`.
12. USA vs Georgia, USA off: "The USA is off" and the Cost of a US price form; with mock offers: rows in the order of the answer (not re-sorted), each landed part listed with "estimate" where set, no Best Buy row.
13. Keyboard: from the tab bar, Tab reaches the filter row, then the tiles, then the chart's "Show as table", in that order; every bar of Biggest changes is focusable and its focus text equals its tooltip.

Changed or added elsewhere:

- `screens.test.tsx`: `PAGES` gets `/dashboards/prices`, `/dashboards/prices?product=1`, `/dashboards/changes?days=1`, `/dashboards/changes?days=30&kind=phones`, `/dashboards/kinds`, `/dashboards/money`, `/dashboards/data`, `/dashboards/data?market=US`, `/dashboards/usa`, `/resell/purchases`, `/resell/costs`; keeps `/flips` and `/flips?tab=costs`. In all 6 scenarios: no "undefined/NaN/null", no Georgian text outside goods' titles, no console error; and a new check: the **document title** (`document.title`) of every route in `PAGES` is unique. One address per route counts: addresses of the same route with another query (`/dashboards/changes?days=1` and `?days=30&kind=phones`) and old addresses that redirect share their page's title. The `h1` is not checked for uniqueness: a tab bar has one shared `h1` (5.4, 7.1). Whether some of the 44 routes of 0.11 share a title today is unverified; the first run lists any pair, and each gets its own `docTitle`.
- **Navigation** (new file `nav.test.tsx`): the sidebar has Home, Shops, Second-hand, Dashboards, Resell, My list, Settings with their hrefs; at phone width the bottom bar has exactly 5 links and the header has a link named "Settings"; `/flips` lands on `/resell/purchases`, `/flips?tab=costs` on `/resell/costs`, `/flips#flip-3` on `/resell/purchases#flip-3`; `/settings/sites?view=health&show=errors` lands on `/dashboards/data?show=errors` and `/settings/sites?market=US&view=health` on `/dashboards/data?market=US`; the purchase links of the brief, the alerts and Home point at `/resell/purchases#flip-<id>`. The sidebar line with the real mix of 5.1 (new 5) reads "Data: 5 new problems"; with no new trouble but 26 to decide it reads "Data: no new problems".
- **Home**: 4 tiles, each a link with an age; in `empty` each tile has its empty text; Home asks `/api/dashboards/today` once and never `/api/data/health`. The first tile is labelled "Price changes found since yesterday" with "as of …" and shop offers counted apart. The data tile with the real mix of 5.1 (`ReadRules` 23, `NoRobots` 3, page changed 13, stopped 12, sold out 7, no prices 1; new 5): value 33, "5 new since yesterday · 26 new sites to decide", and no "seen in 2 days" share. **A tile's number is the number of rows its link opens**: following the data tile's link (`show=needsFix`) shows 33 rows, its "to decide" link (`show=toDecide`) 26. **Look at these**: made from `/api/brief` (mock brief with 3 list messages, 2 holdings, 4 chances): 5 rows in the order list, holdings, chances, each with its reason, and "See the whole brief" to `/brief`; the old Money brief block is not on Home twice; while `/shops/home` has not answered, the tiles and Look at these show and the 0.11 blocks show a skeleton.
- **Resell bar**: `budget.test.tsx:18`, `usa-ideas.test.tsx:38` and `:101` with the new order (Spend my budget, Ideas, My purchases, Niches, More); "Money brief" reachable under More. More: Escape closes it and focus returns to the button; on `/resell/costs` the button reads "More: Costs".
- **Follow actions** (finding 6): Track on a shop product posts `/shops/targets`; Track new offers on a second-hand product opens its own dialog and posts `/follows`; Follow on a niche posts `/resell/niches/{key}/follow` in one tap, no dialog.
- **Save search** (finding 13): `targetOf` unit cases; a kind + brand search offers "Tell me when"; a search with `q` shows "Messages work for one kind, with brand, shop, size or for whom only." and posts nothing to `/shops/targets`.
- **Sparkline** (`StepLine`): points 1 Dec 100 ₾, 5 Dec 100 ₾, 20 Dec 90 ₾ with `afterGap` on 20 Dec give a path with two `M` (no line over 6 to 19 Dec).
- **Check a price**: "iPhone 13" typed is accepted with the weaker note; `/check?q=iphone 13` fills Brand Apple and Model iPhone 13.
- **Product page**: "Price over time" comes before "Where"; exactly one primary button.
- **Tokens**: a test (or lint rule in the test suite) that no file in `src` has `text-[` or `rounded-[`.

### 15.2 .NET (`tests/`)

- **`PriceChangesTests`** (job, test database): item 1, 100 ₾ seen 1 to 5 Dec, then 90 ₾ from 6 Dec: one row, −10 ₾, −10%, `old_last_day` 5 Dec, `new_first_day` 6 Dec. Item 2, 100 → 150 ₾: `check_first` true. Item 3, 100 ₾ per piece → 100 ₾ per kilo (`PriceFor` changed): no row. Item 4, condition new → used: no row. Item 5, "from" price: no row. Item 6, a price you typed: no row. Item 7, USD: no row. **Shop offers**: item 9, 100 ₾ not reduced, then 90 ₾ with `reduced` true and `old_price` 100: `offer_started` true, `offer_ended` false. Item 10, 90 ₾ with `reduced` true and `old_price` 100, then 100 ₾ not reduced: `offer_ended` true, `offer_started` false. Item 11, 90 ₾ reduced with `old_price` 100, then 95 ₾ not reduced: both false (not back to the old price). Running the job twice adds nothing; the first run on 638 real-like changes writes them all; old tables have the same content after the job. **Order of ids**: a reading that holds the lock and has inserted a change but not committed while the job runs is not seen by that run and is found by the next; a second reading started meanwhile waits for the lock, so its ids are higher (two contexts on the test database). **Mark**: after a run that found no change, the next run reads only rows above the last id it read. **Delete**: deleting a site that has `price_changes` rows (`ShopLooker` delete) succeeds and removes its rows; deleting a typed price does the same.
- **`DashboardChangesTests`** (endpoint): item 8, 100 → 90 on 3 Dec and 90 → 95 on 6 Dec, with `days=7` on 8 Dec: one row, net −5 ₾ (−5%), `count` 2. `days=30` with history since 4 Dec: `fullFrom` 2027-01-03. `kind=phones` keeps only phones (kind read through `shop_items`, so after a kind change of the item the row moves). An item whose newest price is 9 days old: not listed, counted in `notCurrent`. Paging: 45 rows give pages 3, 20 rows on page 1. `direction=down` and `order=gel` order by ₾. **Shop offers**: items 9 and 10 of `PriceChangesTests` are not in `rows` and not in `changes`, `down`, `up` or `medianPct` by default, and `totals.offers` is 2; with `offers=true` they are listed with `offerStarted` / `offerEnded`; a net row takes the flags of its last change; `/changes/kinds` counts them in `offers` only. **As of**: `asOf` is the finish time of the last run (a run that found nothing moves it too); before the first run after a start it is `max(written_at)`; with an empty table and no run, null.
- **`KindIndexTests`** (pure, on the math): 20 products in 3 shops, every price × 0.9 from week 1 to week 2: link 0.900, index 90.0. The same plus one new expensive product in week 2 only: index still 90.0 (mix does not move it). One product × 2.5: left out (beyond 2.0), counted. 19 products: no link, `gap` "tooFew". Two items of one product with ratios 0.81 and 1.0: the product's ratio is 0.9 (geometric mean). A period with `gap_days` 9: not used. After a gap week the next good week starts a new base of 100.
- **`KindIndexJobTests`**: the job writes each full week once; run again it adds nothing; a week is not changed by later reads. **App off on Monday**: weeks of 7 Dec written, the clock on Tuesday 22 Dec 10:00 with no run on Monday: the job is due and writes the week of 14 Dec, chained on the week of 7 Dec (not a new 100). **Two weeks missed**: it writes both, oldest first. Not due on Sunday or before Monday 06:00; `writtenAt` per week in the answer.
- **Job order** (`WorkerTests.cs`, the tests of `JobRunner`): **a failing `Changes` job does not hold back Focus**: `Changes` throws, the next `NextAsync` within the hour gives Focus (a due focus target), and `Changes` is due again an hour after the failure; after a finished run it is not due for 30 minutes; it is due at once after a start. With `Worker:Enabled` false (`ReadsSites` false), `Changes` and `KindIndex` still run (they read no site). The existing tests that step through the job order one `RunNextAsync` at a time (`WorkerTests.cs:231-233` and the like) get the new jobs in their place in the same edit.
- **`DashboardMoneyTests`**: two flips: A 2 pieces at 179 ₾, one sold at 283 ₾, costs set 10 ₾ a sale, hoped price 283 ₾; B a plan of 500 ₾. `tiedUp` 179, `result` 94, `inPlans` 500 (not in `tiedUp`), `restOfChoice` 1,821, and `tiedUp` + `restOfChoice` = `given` 2,000; with costs not set, `costsSet` false; with no flips: zeros and empty lists, no error. **No hoped price**: add C, 1 piece at 100 ₾ held without a hoped price: `waiting` the same as without C, `noHopedPrice` 1. **Over the choice**: pieces tied up for 2,300 ₾ with 2,000 ₾ given: `restOfChoice` −300.
- **`DashboardHealthTests`**: two sources, A 1,000 goods all seen, B 9,000 goods none seen: `sharePct` 10.0; a day without a row of B gives an empty cell, not 0; `market=US` lists only US sources; 30 sources give 2 pages of 25; `needFix` + `toDecide` equals the Needs you count of the Sites page for the same data; `show=stopped` keeps only stopped sites.
- **`DashboardTodayTests`**: the four parts from a made-up database; an empty database gives zeros, not an error. **Real mix** of 8 Dec (5.1): `ReadRules` 23, `NoRobots` 3, page changed 13 (2 since today), stopped 12 (1 blocked yesterday), sold out 7 (1 since today), no prices 1 (since yesterday): `needFix` 33, `newSinceYesterday` 5, `toDecide` 26; and `GET /api/dashboards/health?show=needsFix` on the same data has 33 sites, `show=toDecide` 26, `show=needsYou` 59. A change whose new price was first seen the day before yesterday is not in `changes`; a shop offer since yesterday is in `changes.offers`, not in `down` or `up`; `changes.asOf` is set.
- **`TrackHistoryTests`** (Valuation): a product seen 1 to 5 Dec at 100 ₾ and 20 to 22 Dec at 90 ₾: points 1 Dec 100, 5 Dec 100, 20 Dec 90 (`AfterGap` true), 22 Dec 90; lowest 90, highest 100 as before.
- **`ContractTests`**: `ShopPeriodDto.GapDays`, `ShopPointDto.AfterGap` and every new DTO match `types.ts`.
- **`ShopMigrationTests`**: `Version012Changes` adds only its two tables, no index on old tables, and the foreign keys of `price_changes` cascade; old tables have the same content after `Up` and after `Down`.
- **Names** (`ShopNamesTests`, Core): brand Ekrani, model code "Book 15", facts 16 GB and 512 GB → "Ekrani Book 15, 16/512"; no model → the old name.
- **Speed** (by hand on the copy, not in the suite): each endpoint of section 13, 5 tries, times written into this plan's "What was built differently".

## 16. The work

Five parts, one after the other. Test first, small steps. At the end of each part its tests, then a review of the own changes.

1. **`LOOK` and `NAV`** (web only): tokens and replacements (4.1), shared parts (4.2), lazy routes (4.3), the menu, the gear, the sidebar line, the Resell bar, redirects, Home tiles on mock data (the `today` endpoint comes in part 3; the mock answers it first). Check after each step: `tsc`, `lint`, `screens.test`; then the whole web suite once.
2. **`EASIER`**: section 6, one finding at a time, each with its test. The two backend pieces (product names; the typed model if the API refuses it) with their .NET tests on one project with `--filter`.
3. **Backend of the dashboards**: migration `Version012Changes`, jobs `Changes` and `KindIndex`, the endpoints of section 13, `GapDays`. Tests of 15.2. Then the whole .NET suite once.
4. **Dashboards on the web**: `mockDashboards.ts` (changes, kinds, money, health, today) for all 6 scenarios (`early` shows "too early to say", `empty` shows empty states), the six views, `dashboards.test.tsx`. Then the whole web suite, `lint`, `tsc -b`, the build into another folder.
5. **A look on a copy**: restore the newest daily dump into `ge_deals_copy`, start the working folder on port 5081 with `App__Database=ge_deals_copy Worker__Enabled=false` (README, Run a copy beside the app); the migration runs at start, and the first `Changes` run (backfill) and `KindIndex` run **by themselves** on the copy, on its own database: `Worker:Enabled=false` stops only the jobs that read sites (`queue.ReadsSites`), while `SourceDays`, `Brief`, `Backup` and these two still run. Their times are read from the log. Then the speed checks of 7.5, the task test of section 14 with real data, screenshots. Stop the copy and drop `ge_deals_copy` at the end.

Afterwards: `docs/TECHNICAL_SHOPS.md` section 30, the guides (product: the menu, Home, the dashboards; system design: the two tables), HANDOFF (current state: 5080 runs 0.11; the upgrade to 0.12), and a section "What was built differently" here.

### Environment for all

- One heavy thing at a time (about 2 GB free memory): one test command or one browser, never in parallel. If a run is killed for lack of memory, say so; do not retry in a loop.
- Backend, from the project folder: `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1; dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<name>` (about 25 minutes); while working one test project with `--filter`. Delete `.artifacts/<name>` afterwards.
- Web, in `web/`: `npx vitest run <files>` while working, then `npm test`, `npm run lint`, `npx tsc -b`, and the build into another folder (never into `web/dist` while the app serves it).
- Mock in a browser: `npx vite --mode mock --port <port> --strictPort --host 127.0.0.1`, headless Chrome through playwright-core; stopped at the end.
- The app on port 5080: GET only. Never stop, restart or rebuild it, never run `scripts/start.ps1` or `scripts/stop.ps1`, never write to `ge_deals`, never print what is in `.secrets`. No commit. No new npm package. No dev server left running. No seller data anywhere.

## 17. Not built, and why

| Idea | Reason |
|---|---|
| A new chart, UI kit, icon or animation package | Recharts, the own icons and CSS cover every form of this plan; the bundle is already large |
| A web font | Local, offline app; Apple-like system font agreed with the owner |
| Dashboards of second-hand prices | 6 of 7 sites stopped; `/market` stays as it is |
| Freshness per kind (`kind_days`) | `source_days` has no kind; later, when asked |
| A bulk product endpoint for boards | Only if 12 single requests are slower than 2 s on the copy |
| Messages for big moves | Changes are noisy now (median 25%; 444 rises against 148 drops in 4 days, most of them shop offers starting or ending, section 2); too few plain changes yet to judge a rule |
| Removing or merging pages | 0.12 changes how things look and are found; abilities and addresses stay |
| Renaming Home, Shops, My list | Familiar to the owner and bound into many tests; only Resell and Dashboards are new names |
| Phone access to the app | Local-only by decision; the 390 px layout is ready for the day it is allowed |
| A US price line over time, ranking US offers by us | eBay and Best Buy licences; eBay's sorting question open (HANDOFF, Decide 3) |
| Forecasts, "best day to buy", "free money" | Not knowable from asking prices; "free" would mislead (the budget is a choice, not cash) |

## 18. Risks and open points

### 18.1 Decisions for the owner

1. **Approve this plan and DESIGN.md** (project rule: no code before the product doc is approved).
2. **The menu**: Home, Shops, Second-hand (wide screens only), Dashboards, Resell, My list, Settings at the bottom or as a gear. Second-hand leaves the phone bar. Agree?
3. **The words of following** (finding 6): **Track** a shop price (with "Tell me when" as its condition), **Track new offers** for second-hand (was "Watch this"), and **Follow** a niche stays as it is. Each keeps its own dialog or switch. Agree?
4. **Home title "Today"** in place of "What do you want to buy?" (the words stay as the search label).
5. **Home height** (5.2): with 3 rows a block Home is 3,572 px at 1280, not under 2,500. Accept about 3,600 px as the target, or switch Second-hand off by default (6 of its 7 sites are stopped; about 3,000 px then)?

### 18.2 Risks

- **Too little history.** 5 days and 638 changes: most dashboards say "Too early to say" until late December; screenshots of real data will look empty. Every such view names its day (7.4).
- **Change noise.** Rises are 3 times the drops and the median change is 25%. The main cause is measured now (section 2): 537 of 582 like changes start or end a shop offer, so they are counted apart and hidden by default (9.1). What is left (6 drops and 39 rises on 8 Dec) may still hold wrong matches and size swaps (not checked one by one: unverified). The movers flag over 40% and leave out unlike changes; the wording says "asking prices". With so few plain changes, Biggest changes and the Home tile will often be near empty in December, and say so.
- **Index coverage.** Only phones, perfume, security cameras and a few kinds may reach 20 matched products a week; laptops are borderline, TVs and tires will show gaps for weeks. The thresholds (20 products, 3 shops, 0.5× to 2×) are proposals, checked on the copy before the owner sees them.
- **Text-bound tests.** About 1,200 lookups by English text; renames (Resell bar, page titles, "Track") break tests across files. Each renamed string changes its tests in the same edit; `screens.test` multiplies a crash by 6.
- **Bundle.** Six dashboards must not grow the first load: lazy routes, Recharts in its one chunk, sizes checked (7.5).
- **Speed as history grows.** The two tables keep the dashboards bounded; `KindIndex` scans `shop_prices` once a week without an index (9.2), and its time is watched on the copy; `/data/health` and `/shops/home` stay slow (about 4 s in one sample) and are not used by any new view. Their speed is not fixed in 0.12.
- **A new job touches the database every 30 minutes.** It only reads `shop_prices` above its own mark and only adds rows. It runs in the worker's job queue, which shop readings do not use: up to 8 lanes read shops beside the queue (`ShopLanes.cs:98-113`), and "Update now" writes from the API. It does not wait for them and does not need to: it reads only committed rows, and every write to `shop_prices` holds one advisory lock, so ids are committed in order (9.1). If a later change writes `shop_prices` without `ShopIngestor.BeginAsync`, this no longer holds and the job must read with an overlap; the order-of-ids test of 15.2 is there to catch it. It has its own due rule (every 30 minutes, an hour's wait after a failure, 9.1), so a failing run never holds back the reading. It also runs on a copy started with `Worker:Enabled=false` (that switch stops only the jobs that read sites), where it writes only to the copy's own database.
- **Phone layout.** Five columns at 390 px leave about 78 px per label; long labels are short words on purpose. Wide tables use the stacked mode.
- **Colour.** A direction drawn in `down`/`up` beside shop lines in `series`/`series2` uses the same hues; DESIGN.md keeps them in different charts, and direction always has an arrow and a sign.
- **Docs drift.** HANDOFF and the guides say 0.10 runs; 0.12 corrects them, it does not copy them.
- **0.11 is not proven on real US data** (HANDOFF, Not proven in 0.11); the USA board is tried with mock offers only.

## 19. Features

In build order: the design system and navigation first, then the screens, then the dashboards.

| Key | Feature | Sections | Database |
|---|---|---|---|
| `LOOK` | The design system in code: named type sizes and radii, direction and ramp colours (validated), `TabBar` with More, `StatTile`, `Age`, `TooEarly`, `Change`, `FilterRow`, `ChartCard`, stable shop colours, lazy routes | 4, DESIGN.md | — |
| `NAV` | Menu Home, Shops, Second-hand (wide), Dashboards, Resell, My list, Settings (sidebar foot or header gear); Home "Today" with four tiles from `/dashboards/today`; one data line in the sidebar; Resell bar of 4 plus More; `/flips` to `/resell/purchases` and `/resell/costs` | 5, 13 | — |
| `EASIER` | The 20 findings: Check a price takes a typed model, product names with model, answer-first budget, grouped Sites, result-first empty search, short USA dialog, one Save search dialog (Tell me when where a search maps to a tracked line), Track / Track new offers / Follow kept apart, unique titles, 44 px targets, written dates, no path on Save a page | 6 | — |
| `PRICES` | Price over time per product across shops: periods, change ₾ and %, lowest, highest, ages, gaps kept (`GapDays`); on the product page and as a board of My list | 8 | — (DTO field only) |
| `MARKET` | Biggest drops and rises for 1, 7, 30, 90 days and a kind, shop offers starting or ending counted apart; weekly chained index per kind with gaps for thin weeks, and changes by kind until it exists | 9 | `price_changes`, `kind_index_weeks` (`Version012Changes`) |
| `MONEY` | Tied up, plans, sold, result, waiting, against the money given to Spend my budget; holdings with days left and direction | 10 | — |
| `HEALTH` | Share seen in 2 days per day (weighted by goods), sites × days heatmap with one action each, per market | 11 | — |
| `USA` | Landed price against the cheapest Georgian shop per product, every part shown, eBay's order, no US storage; empty state with Cost of a US price | 12 | — |

## 20. What was built differently

Filled in part by part. The files and tests are in [TECHNICAL_SHOPS.md, section 30](TECHNICAL_SHOPS.md#30-version-012).

### 20.0 Design system, menu and easier screens (LOOK, NAV, EASIER) (2026-12-09, in the working folder, not running)

Read from the code while the documents were written; the parts that are not named here were built as sections 4 to 6 say.

| Plan | Built | Why |
|---|---|---|
| 4.2: `ChartCard` in `charts.tsx` | A file of its own, `web/src/components/ChartCard.tsx`; `Age` and `Change` in `domain.tsx`, `TabBar`, `StatTile`, `TooEarly`, `FilterRow` in `ui.tsx` | Size of `charts.tsx`, which loads with Recharts |
| 4.4: a grep that finds no `text-[` or `rounded-[` | A web test (`look.test.tsx`, "no arbitrary text size or radius is left in src") | It runs with every `npm test` |
| 5.1: Second-hand reached on a phone "from the Shops page, its first link" | The Shops page has no Second-hand link. On a phone Second-hand is reached from the Home block "Second-hand: good deals" ("See all"), the search suggestion for used ones, and "Look in second-hand" when a shop search finds nothing | Not recorded; noted here as found. Whether the owner misses it on a phone is not known |
| 5.2: Home under 2,500 px at 1280 | Not met: 3,572 px measured with 3 rows a block during NAV (not measured again when the documents were written). Decision 18.1, 5 is still open | The rest is the 0.11 blocks |
| 5.2: "Look at these" replaces the Money brief block | As planned; it is a block (`brief`) shown at first, and "At a glance" (`glance`) is a block too. The rows a block shows are 3 or 5 (an older choice of 10 shows 5) | Plan rule |
| 6, finding 4 and 6(a): Track with "Tell me when" inside its dialog | **Track** is one click (the price is followed at once); the note that follows offers "Undo" and "Tell me when", which opens the Tell me when dialog. **Tell me when** is also under **More** while the product is not tracked. More is a fold that opens in place (`details`), not a menu over the page | One click for the main action; the condition is one step away |
| 6, finding 13: Save search, "Tell me when" | As planned; the choice starts at "at each new lowest price", as Tell me when of 0.11 | Task test of 0.12, task 9 |
| 6, finding 7: names from brand and model | Also a Georgian title of a kind with no model is named by the Latin model words after the brand (at most 4, one not a number) (20.6) | Titles like "ტელეფონი Samsung A15" showed only the kind |

### 20.1 Product prices (D1), with the fixes of its review, rounds 1 and 2 (2026-12-09, in the working folder, not running)

| Plan | Built | Why |
|---|---|---|
| 8.3: `short GapDays` | `int GapDays` in `ShopPeriodDto` (`ShopDtos.cs`, the last field, default 0) | Same values; `web/src/api/types.ts` has `gapDays: number` |
| 8.1: the change "since the start of the period" | It compares the cheapest price we knew on the first day of the period that has a known price (or on our first price, when the period starts before it) with the cheapest current price (seen in the last 7 days). "7 days" starts on today − 7, so on 8 Dec it is "since 1 Dec": the change over 7 days needs the day 7 days ago, and the tile names that day | As 8.2 says; kept after the review (finding 9) |
| 8.1: with prices of one day only, `TooEarly` "from <first day + 1>" | (Round 2: also when that one day is today, no "from <tomorrow>": sites are read every 3 to 6 days, so that day would mostly not hold.) When the price is still current: "We saw prices on 5 Dec only, so we cannot say how it moves yet. We can say more after the next look." No day is promised | A day that has passed was named as the day to wait for (review, finding 1): on 9 Dec, 176,466 of 256,781 real products had prices of one earlier day only |
| 8.1: tooltip "seen on 6 Dec" | Each shop's price, its name, and the period it belongs to: "seen 6 Dec to 8 Dec", or "seen on 6 Dec" for one day | The step line holds a price over days; the span says which looks it comes from |
| 8.1: direct labels for up to 4 lines | Only from 640 px wide and for up to 4 lines; a name over 16 characters is cut with "…" (the legend and the table keep it whole) | No room at 390 px |
| 8.1: the table per shop | Per shop (now, first in the period, change, lowest, highest, each price with its age), and under it **Every price we saw**: the price history rows of 0.11 (when, shop, price, what the shop says: "reduced", "it was 4.50 ₾"), for the chosen period and condition. On a phone it is open at first and each row is a small card | The separate "Price history" section of the product page went into Price over time; without the second table the shop's own claims of past periods were lost (review, finding 2). My list, Compare still uses the old chart with the same table |
| 8.1: Shops, the cheapest 5 or chosen | As planned; the list closes with Escape (focus back on its button) and with a click outside | Review, finding 3 |
| 8.1: the KPI row | The tiles count all shops of the condition; when the chart shows fewer, a line under them says so ("These numbers count all 6 shops, also those not on the chart."). The change tile writes "▼ 0.61 ₾" like the board, a screen reader hears "down 0.61 lari" | Review, findings 11 and 8 |
| 8.1: Choose a product, "Biggest drops this week" | Not built yet: it needs the `price_changes` of 9.1 (D2) | Comes with D2 |
| 8.1: the board's age | A card without a current price gives the day of its newest price, "seen on 30 Nov · old price, counts for nothing"; a card whose product cannot be loaded says "Could not load this product." with a link to it | Every price carries its age; nothing disappears without a word (review, finding 6) |
| Axis | The price axis writes all values with 2 decimals when one has a fraction ("3.00 ₾, 3.50 ₾") | Review, finding 10 |
| 8.1: the chart (round 2) | The axis of the chart and of the board cards runs to today; the days after the last look are empty | A product nobody saw lately looked current (review round 2, finding 1) |
| 7.3: "Check it first" over 40% (round 2) | On the Change tile, in the change column of the table and on the board card | Big jumps are often a wrong match or another amount (review round 2, finding 2) |
| 7.2: the table on a phone (round 2) | Stacked cards flow with the page below 640 px; the desktop table keeps its 288 px cap | A small box that scrolls inside the page hid most shops (review round 2, finding 3) |

### 20.2 Biggest changes and prices by kind (D2, D3) (2026-12-09, in the working folder, not running)

| Plan | Built | Why |
|---|---|---|
| 9.1: the answer has `rows` (paged) | Also `drops` and `rises`: the 10 largest of each in the chosen order, for the chart | The chart needs both ends whatever the page and the direction of the table |
| 9.1: "the four count the rows the filters show" | The tiles count what the two switches and the kind show, whatever the direction (Drops and Rises would be 0 otherwise); `checkFirst` and `offers` of `totals` are what each switch adds with the other switch as it is | A tile that reads 0 because of a direction filter says nothing |
| 9.1: `nowSeenAt` | A time (`DateTimeOffset`), the client takes its Tbilisi day for the age | The age says "seen today at 05:00", as on the product page |
| 9.1: the kind filter | The product's own kind, exactly (no kinds below it) | As the index; a kind with children is unverified with the real data |
| 9.1: shop offers apart | A net row of several changes takes the flags of its last change; check first is the net change over 40% | Plan rule; the net is what the row shows |
| 9.2: `gap: null \| 'tooFew' \| 'tooEarly'` | Only `'tooFew'`; before the first link the view says "Too early to say: from <day>" from `firstLinkOn` | No row is written for a week that is too early |
| 9.2: the week columns | Also `left_out` (ratios outside 0.5 to 2.0) in `kind_index_weeks` and `leftOut` in the answer and the table | The plan says they are counted; now they are shown |
| 9.2: the first good week after a gap | Its link to the gap week is kept in `link` (it compares 20 or more products), but its index is 100: the table and the tooltip say "new base: 100" | The index never bridges a gap |
| 9.2: "not Check it first" | The item's current verdict | Verdicts are not kept per week |
| 9.2: the start of the history | The first seen time of the lowest `shop_prices` id, as a Tbilisi day | One row by its primary key |
| 9.2: Geostat beside it | Not built | Left for later; the text says that it is not Geostat's index |
| 9.1: Direction (review round 1) | The tiles and the chart still count both ways; with Drops or Rises chosen, a line under the tiles says "The tiles and the chart count drops and rises. The list below shows only drops." | The decision above stands; the line keeps the choice from seeming broken |
| 9.1: rows (review round 1) | Each row has its `itemId`, the key of the row | A product can have two items in one shop that changed on the same day |
| 9.1: `offer_ended` (review round 1) | `coalesce(old reduced and old price = new price, false)` | A reduced period with no old price gave null, and the not-null column stopped the job for good |
| 9.2: the late notice (review round 1) | From `lastWrittenWeek`, the newest week of any kind | A chosen kind without prices that week has no row, and was taken for a late job |
| 9.2: kind choice (review round 1) | A list with search (`MultiPicker`), kinds with too few prices in their own group at the end | About 340 kinds have prices in the real data (8 Dec) |
| 9.2: a week with too few prices (review round 1) | A key under each chart: "Too few prices: no index that week" | The label in the band needs 44 px of a week: not at 26 or 52 weeks, with two kinds, or on a phone |
| 8.1: Biggest drops this week | A third list under "Choose a product": the drops of Biggest changes in 7 days, one row per product, with its change | It needed 9.1 |
| Speed of the jobs on a copy (7.5) | Not measured | Not run in this step |

### 20.3 My money (D4) (2026-12-09, in the working folder, not running)

| Plan | Built | Why |
|---|---|---|
| 10: `weeks: [{ week, tiedUp, result }]` for chart 2 | `points: [{ day, result, total }]`: one point per day with a sale in the period, `total` the result from the start of the period to that day. No `tiedUp` over time | A step line of sales: a few sales would leave most weeks empty, and a day says when the money came. Tied up over time was not drawn by any chart of the plan |
| 10: the total of the line | Each `total` is worked out from all sales up to that day (`ResaleMath.Result` per purchase), so the last one equals the Result tile and the summary of My purchases to the tetri | A sum of rounded daily parts could differ by a tetri |
| 10: Period 30 days · 90 days · All | The period limits the Result tile, the pieces sold and the line only. Tied up, waiting, plans, the rest and the holdings are now, whatever the period. 30 days start on today − 30, as Product prices | They are what is held today, not what happened in a period |
| 10: the answer | Also `days`, `from`, `open`, `piecesHeld`, `plans`, `piecesSold` and `at`; `holdings` also have `piecesLeft`, `boughtAt` and `daysHeld` (for the meter and its words) | The tiles say "in 3 purchases, 5 pieces not sold" and "1 plan" |
| 10: `costsSet` | True when every purchase with a sale in the period has costs of its own, a selling fee, or saved costs of its category (also "I have no costs"); with no sale, true. False shows "Before costs: you have not set them." and a link to Costs | The costs are copied into each purchase when it is made; a category without saved costs is the case to name |
| 10: `waiting` | For each held purchase with a hoped price: hoped price × pieces left, less its selling fee, minus what the pieces left cost. `noHopedPrice` counts pieces, not purchases | "What is left over" after the fee, as the result |
| 10: Empty | The empty state only with All and nothing held, planned or sold. With 30 or 90 days and nothing in them the board shows, with "Nothing sold" and "No sale in this period." | A period without a sale is not "nothing bought" |
| 10: Chart 1, the bar | Each part is a link (Tied up to My purchases, the rest to Spend my budget), so it takes focus; hover and focus show its name, amount and share. Amounts print inside a part from 14% of the bar; white on the light-mode blue, near-black on the dark-mode blue (both over 4.5:1, computed); the grey part carries `ink` | dataviz, Segmented bar; a focusable `div` is not allowed by the lint rules |
| 10: over the choice | The tile reads "−300 ₾" with "300 ₾ more than your budget choice"; in place of the bar a notice "No bar: more is tied up than the budget choice." with both amounts | Plan rule; the mock's `full` scenario is in this state (two cars), so it is seen in the mock |
| 10: holdings meter | The days from the purchase to the sell-by day, the part gone as a bar, with its words beside it ("5 days left to your day (14 Dec)", "Past your day (6 Dec) by 3 days", "No sell-by day": no bar). Tags: "Past your day", "Shops now below your break-even" (`warn`, icon and words), direction with ▼/▲ in the direction colours or "Too early to say, judge on <day>" | Plan rule; a direction is not a verdict |
| 10: the lead under the title | "What you bought, sold and hold, from My purchases. Facts, not advice." in place of "Asking prices we saw, not sales." | This view shows no asking prices |
| `TimeChart` | A new prop `daily`: no time of day in the tooltip and the table, and day ticks also for a short span | The line has whole days |
| My purchases KPI row (finding 3) | Unchanged: it was built with EASIER from the summary of `/flips`, whose numbers `/dashboards/money` reuses (a test compares them) | — |
| Speed (7.5) | Not measured on a copy | Not run in this step; the answer is built from `IFlipService.ListAsync`, the same work as `GET /api/flips` |

### 20.4 Data health (D5) (2026-12-09, in the working folder, not running)

| Plan | Built | Why |
|---|---|---|
| 11: the answer `{ firstDay, days, now, sites, page, pages }` | Also `market`, `period`, `from`, `historySince`, `usualFrom`, `counts` (sites for each choice of Show), `show`, `total` and `at`. `days` has every day of the period (a day without rows: 0 sites, no share, no time); a day row also has `sites` and `at`; `now` also `day` and `at`; a site also its `trouble`; a cell also its `goods` | The Show list says how many rows each choice opens; the tiles and the heatmap name the time the rows were written ("as of 9 Dec, 06:00"); a cell's words say "61% of 1,080 goods" |
| 11: `action` "Read its rules", "Continue reading", "Nothing to do" | An enum `HealthAction`: `readRules`, `noRobots`, `resume`, `savePage`, `switchOn`, `leaveOut`, `pageChanged` ("The reader needs a fix", as the table below says), `soldOut` ("Almost nothing in stock": its prices are not compared), `wait` (other trouble or a failed run that the app tries again), `nothing`, in the order of `SiteAction` of 0.11. In the heatmap an action that has buttons is a link that moves to the site's row in the health table below (focus and scroll, no motion with reduced motion), where its buttons are; `pageChanged`, `soldOut`, `wait` and `nothing` are plain words | One place for the buttons, so nothing is switched or answered twice; the heatmap stays a map |
| 11: "the worst sites first" | Sites that need a fix, then those to decide, then the lowest share of the newest row with goods, then the most goods, then the name. Sites without goods last in their group | A rule that can be tested; plan gave none |
| 11: KPI Seen in 2 days "today" | The share of the newest day with rows (written at 06:00), with its time; not a live count | The same number as the last point of the line; the live count is `/data/health`, which no dashboard may ask (2, 7.5) |
| 11: History "since 4 Dec, usual price from 18 Dec" | From the first shop price by its id (`KindIndex.HistoryStartAsync`) plus 14 days; after that day "Usual price known since …" | `/data/health` takes the oldest `first_seen_at` of `shop_items`, a scan without an index; same day on the real data (4 Dec) |
| 11: Days 14 · 30 · 90 | The period ends today. The line and the heatmap start at the first row (7 Dec on the real data); before the period is full: "Too early to say: from <first row + days − 1>. Rows are written once a day since <first row>; the days before stay empty." With no row at all: an empty state that says the first row is written at 06:00 | 90 columns of empty cells said nothing; the notice names the day |
| 11: Chart 1, 0 to 100% | `TimeChart` got `range` (fixed axis) and `gapLabel` ("not counted" in its tooltip and table, not "No price"); a point with no known neighbour is drawn as a dot (before, a lone day between gaps was invisible on charts of more than 12 points) | DESIGN.md: a gap stays a gap, a value seen once is a dot |
| 11: heatmap tooltip | One line above the map reads the cell under the pointer, in focus, or tapped (on a phone). Each cell is a button with the same words as its name (and in the table twin). One tab stop for the whole map: the arrow keys, Home and End move. Review fix: the tab stop is clamped to the rows shown, so after another Show or page it is never lost; the scroller has scroll padding as wide as the sticky site column and a moved focus scrolls with `scrollIntoView` (Chrome's own scroll on focus stopped a few px under the column at 390 px) | A tooltip inside a box that scrolls sideways is cut at its edges; a tab stop per cell would be 350 to 2,250 stops |
| 11: cells | 32 px at 14 days, 24 px wide at 30 and 90 (DESIGN.md, 24 px targets); the map scrolls sideways in its card and opens at today. An empty cell (no row) has a dashed `edge` border (review fix: the `line` outline was 1.3:1 on the card; `edge` is over 3:1 in light and dark), a cell with no goods is `well`; the key under the map names both, the 5 steps and the mark of failed runs (`warning` icon in `on-heat1` … `on-heat5`) | Plan rule; "no goods" (second-hand sites, sites not read yet) is not "not counted" |
| 11: Show | In the filter row with the market and the days, with the counts of the answer; the 0.11 table under the map follows the same `show` and hides its own select (`picker={false}`), so there is one choice. Settings, Sites keeps its select. The links of the tiles keep the days chosen (review fix) | One question, one control |
| 11: the USA "counts only" | 4 tiles of the newest day (offers held, may be shown, calls the day before, failed runs) and a table per day; no share line and no heatmap; then the table of each source of 0.11 | An offer is kept only while it may be shown, so a share of offers is no freshness |
| 7.5: speed | Measured on a copy (fix round 2, 9 Dec) | The daily dump of 9 Dec (246,226 shop prices, 550 rows of `source_days`) in `ge_deals_copy`, the working folder on 5081, one warm-up, 5 tries each: `?days=90` 0.17 to 0.43 s, median 0.18 s (twice, the second 0.17 to 0.27 s); `?days=14` median 0.17 s; `?days=90&show=slow` median 0.17 s; `?market=US` median 0.03 s. Under 300 ms median and none over 500 ms. The shop plan (`RoundsAsync`) is no longer loaded for the US market, whose sites are never in it. The copy had 2 days of `source_days`; 90 full days are about 25,000 rows on the index on `day`, which the review timed at 0.24 ms for 827 rows, so the answer is expected to stay under the limit (unverified at 90 days) |

### 20.5 USA vs Georgia (D6) (2026-12-09, in the working folder, not running)

| Plan | Built | Why |
|---|---|---|
| 12: "API: none new", rows "in the order of `/api/resell/import`" | A new `GET /api/dashboards/usa?use=resell\|own&kind=&page=` (400 with the field otherwise), built per request by `IImportService.GetBoardAsync` from the same `ImportIdeas.FindAsync` as the ideas. No table, no migration, nothing written | `/api/resell/import` sorts by what is left over (`ImportIdeas.cs`, `OrderByDescending(LeftOver)`), which is the sorting of eBay items that waits for eBay's answer (HANDOFF, Decide 3); and it lists only ideas that pass the rules, so a product that is cheaper in Georgia would never show. The board needs every paired product, both uses and eBay's order |
| 12: eBay's order | Each product's first paired eBay offer (offers of its own searches first, as ideas pick them); rows by that offer's search, then eBay's rank, then id. No rule of ideas is applied (kind, weight, risk, left over). Best Buy is never in it (`ImportIdeas.Sources` leaves out sources that pair by codes) | eBay's own order, never the difference; a test reverses the answer and the page keeps it |
| 12: For your own use | `ImportChoice.OwnOf`: the landed price of one piece for own use, worked out only when asked | Ideas count only "to resell"; the board lets the owner choose |
| 12: the answer | `{ marketOn, ebay: { on, key }, rateDay, use, kind, kinds, counts, rows, total, page, pageSize, compared, at }`; a row: product, name, kind, the offer, how it is paired, `landed` (every part), `georgia` (the cheapest current new shop, as the limit of ideas), `shops`, `checkFirst`, `differenceGel` (landed − Georgia) and `differencePct` (of Georgia, one decimal). 10 rows a page | The empty state says why from `ebay` (switched off, its wait, a refused key) without asking `/api/sources` (0.36 s); the tiles count all rows of the kind |
| 12: KPI row | 3 tiles: Paired products (of the eBay offers that may be shown, "live, as of 17:11"), Cheaper landed from the USA, Cheaper in a Georgian shop; a line names the rows without a landed total or a current Georgian price | Counting is not sorting; a dollar rate tile was left out (its day is in every row's parts) |
| 12: dumbbell "on one lari axis" | Each row on its own scale from 0 ₾ to the higher of its two prices: the landed dot (`series`) and the Georgian dot (`edge`) joined by a 2 px `edge` line, both amounts written beside it with their ages, the whole figure one image with one name. No hover tooltip: both values are always written | A LEGO set at 300 ₾ and a phone at 2,400 ₾ on one axis would make the set a dot; from 0 ₾ the gap reads as a share, alike in every row |
| 12: thin bar of 4 groups | 8 px under the dumbbell on the same scale, so the parts end at the landed dot; groups in `series` … `series4` (validated, fixed order): US price (item, US sales tax), Transport (US shipping, freight, insurance), Taxes (duty, VAT), Fees (handling, state fee, clearance). `web/src/lib/landedGroups.ts` | The plan named the groups, not which part goes where; US sales tax is paid to the US seller with the price |
| 12: every part in a table beside it | A table per row beside the figure (under it on a phone): the 4 groups with their sums ("estimate" on a group with an estimated part) and the total; "Every part" (a button, `aria-expanded`) opens each part with its amount and where it comes from, "estimate" where one is (also parts at 0 ₾) | "Every part shown", one click away: open, a row was about 540 px tall at 1280 with a large empty area under the figure (review round 1) |
| 12: the USA off or no key | "The USA is off" (link Settings, Markets) or "No key yet" (link to eBay in Sources of the USA), each with one line of what it needs, then Cost of a US price open below. No dollar rate: the notice of 0.11 and the form. The kind and use choices show only when there are rows to choose among | Cost of a US price has its own choices; a "Count taxes for" above an empty state chose nothing |
| 12: rows, USA on | Under the rows the honest lines ("not profit", "No history of US prices is kept: eBay allows only short copies", "not a customs decision") and Cost of a US price, folded. The lead under the title no longer repeats "not profit". A page past the end (a kept address, eBay offers expire within hours) says "No row on this page" with "First page"; a kept kind with no row now says "No paired product of this kind now" with "All kinds"; only then "nothing is paired" (review round 1). The difference in percent shows the one decimal of the answer (−5.5%), never rounded again to a whole percent; the scale's end label is written as its amount | It stays one click away |
| 12: reference line on the product page | Built (review round 1): while the USA is on and the In the USA block has a paired eBay offer (said, barcode or maker code) with a landed total, Price over time on the product page draws one dashed `edge` line at its landed price to resell, labelled "Landed today, eBay, seen 2 h ago", and the chart note says it in words with the amount. The axis reaches the line. Not on Dashboards, Product prices | The same question as the In the USA block (`/api/abroad/products/{id}`), asked once; a level, never a US line over time |
| Design | Kept to DESIGN.md (refinement, Operate mode); the one bold thing is the dumbbell with its parts bar. Skills: dataviz (dumbbell, thin segmented bar), impeccable (its launcher did not run; DESIGN.md read directly, craft floor), frontend-design | — |
| Mock | `/api/dashboards/usa` in `web/dev/mockAbroad.ts` with the same rules. In `full` the USA is on and eBay has no key, so the board shows "No key yet"; with eBay's approval, rules, key and switch given and "Same" answered for the LEGO set and the iPhone (as `usa-board.test.tsx` does through the mock) it shows two rows | The `full` scenario of other tests stays as it was |
| Speed (7.5) | Not measured on a copy | No US offer on the real data (USA off, no key); the answer does the work of `/api/resell/import` plus one landed price per row for own use |

### 20.6 Task test and technical review (2026-12-09, in the working folder, not running)

| Finding | Built | Why |
|---|---|---|
| Data health, each site | The table has pages of 25 sites, as the heatmap; an action of the map opens the page of its site and puts the focus on it | 220 sites in one table |
| Check a price from a search | Brand and model come from the typed words or from the title filter of the search; the answer names the cheapest used price of the same model in shops beside the shop price; "Too early to say" gives its day ("from 24 Dec") | The answer left out the used price it was asked about |
| "Cheapest" on one page | Price over time names the cheapest trusted price; a lower price to check first is told apart ("left out: to check first"); Cost of a US price says the same against Georgia | Two prices were both called cheapest |
| Prices by kind | A table of all kinds for the last full week, sorted by change, each row can add its kind to the chart; `/dashboards/kinds/list` gives `changePct` and `week` | The chart holds a few kinds only |
| USA key | "Key works · Off" when a working key's source is switched off; About keys shows one line, the rest folded; "Read its rules first" once | Said three times on one screen |
| My money | The fourth tile is "Sold: N pieces for X ₾" (`soldFor`, `piecesBought`, `boughtFor` in `/dashboards/money`); the budget comparison is one line under the tiles | The tile repeated the budget page |
| History start | Data health and Data today both take the first day from `KindIndex.HistoryStartAsync` | They gave two days |
| Save search | Tell me when starts at "at each new lowest price"; Who sells such things is folded under the results | The answer first |
| Names | `ShopNames.Display` names a Georgian title of a kind with no model by the Latin model words after the brand (at most 4, one not a number); the mock does the same | Titles like "ტელეფონი Samsung A15" showed only the kind |
| Biggest changes | The kind list leaves out kinds with no change (except the chosen one); the two requests of the page share one running load of the changes (`NetsLoads`), never a finished one, so no answer is older than its request | A cache of 2 minutes would show a product in its old kind |
| Product prices | The product field sits in the filter row; each card has its low and high | — |
| Targets | Row links of Home and the brief at least 24 px high; site checkboxes 20 px in a 24 px label | WCAG 2.5.8 |
| First load | Offers, New Year, New finds, I saw a price and the purchase dialog load when first opened: 747 KB (was 779 KB) | Limit 750 KB (7.5) |
| Theme colour | `index.html` has a dark `theme-color` for `prefers-color-scheme: dark` (`theme.js` already set it after the first paint) | The bar of a phone flashed light |
