# Handoff — 2026-12-07

Read [OVERVIEW.md](OVERVIEW.md) first. Version 0.10: [PLAN_0.10.md](PLAN_0.10.md) (what and why, and what was built differently in sections 4.7, 5.6, 6.6, 7.7, 8.7, 9.6, 17 and 18), [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), section 28 (how). Version 0.9: [PLAN_0.9.md](PLAN_0.9.md) (what and why), [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), section 27 (how, and what was built differently). Version 0.8: [PLAN_0.8.md](PLAN_0.8.md) and [PLAN_MARKET.md](PLAN_MARKET.md), [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), sections 21 to 26, sites: [research/market.md](research/market.md) and [research/shops.md](research/shops.md). Shops of 0.7: [PRODUCT_SHOPS.md](PRODUCT_SHOPS.md). Second-hand: [PRODUCT.md](PRODUCT.md), [TECHNICAL.md](TECHNICAL.md), [PRODUCT_REVIEW.md](PRODUCT_REVIEW.md). How to run: [README](../README.md).

Contents: [Current state](#current-state) · [What changed in 0.10](#what-changed-in-010) · [What was checked in 0.10](#what-was-checked-in-010) · [Not proven in 0.10](#not-proven-in-010) · [Upgrade to 0.10](#upgrade-to-010) · [Start 0.9 again](#start-09-again-before-the-upgrade) · [Way back to 0.9](#way-back-to-09) · [What changed in 0.9](#what-changed-in-09) · [What was checked in 0.9](#what-was-checked-in-09) · [Not proven in 0.9](#not-proven-in-09) · [Upgrade to 0.9](#upgrade-to-09) · [Start 0.8 again](#start-08-again-before-the-upgrade) · [Way back to 0.8](#way-back-to-08) · [Decide before the upgrade (0.8)](#decide-before-the-upgrade) · [What changed in 0.8](#what-changed-in-08) · [What was checked in 0.8](#what-was-checked-in-08) · [Not proven in 0.8](#not-proven-in-08) · [Upgrade to 0.8](#upgrade-to-08) · [Start 0.7 again](#start-07-again-before-the-upgrade) · [Way back to 0.7](#way-back-to-07) · [What changed in 0.7](#what-changed-in-07) · [What was checked in 0.7](#what-was-checked-in-07) · [Not proven in 0.7](#not-proven-in-07) · [Upgrade to 0.7](#upgrade-to-07) · [Way back to 0.6](#way-back-to-06) · [Next steps](#next-steps) · [Rules that stay](#rules-that-stay) · [Try "Save this page"](#try-save-this-page-on-one-real-page) · [User decisions](#user-decisions-2026-12-03) · [History](#history)

## Current state

- **Port 5080 runs version 0.9**, upgraded on 2026-12-06 at 10:54 (`backups\daily\before-update-2026-12-06-105435.dump`) and running since 12:04 that day, with reading on. Database `ge_deals`; its last migration should be `20261206030254_Brief`, the last of 0.9 (not read from the database). `backups\program-0.8` was made at 10:53 (program, secrets and `ge_deals.dump` of 0.8). On 2026-12-07 at about 09:10 it answered with 275 sources, 240 of them on (199 "ok", 4 "warning", 25 "error", 11 "blocked", 1 never run, 35 "off"), 248,597 shop prices, 890 listings and a database of 0.58 GB. needsYou: 23 read their rules, 12 pages changed, 11 stopped, 6 sold out, 1 no prices. No plan and no purchase; costs are not set (`/api/flips`, `/api/cost-profiles`).
- **Version 0.10 runs since 2026-12-07 09:37** on the real database ([what changed](#what-changed-in-010)). Copy of 0.9 for the way back: `backupsprogram-0.9` (program and `ge_deals.dump`); the app saved `backupsdailyefore-update-2026-12-07-093726.dump`. Row counts of alerts, costs, focus, listings, rules, settings, shop prices and briefs were equal before and after. The web build first failed because `@tanstack/react-query` in `web/node_modules` had lost its files; after a fresh `npm ci`, `web/vite.config.ts` now uses `preserveSymlinks` for the build too (OneDrive).
- **`scripts\start.ps1` now starts 0.10.** It builds what is in this folder and upgrades `ge_deals` at the start. Do not run it before the [upgrade steps](#upgrade-to-010). If 0.9 must start again before that, for example after a restart of the PC: [start 0.9 again](#start-09-again-before-the-upgrade). `src\GeDeals.Api\bin\Release` and `web\dist` still hold the program of 0.9 (built on 2026-12-06 at 12:03; no file there is newer, checked on 2026-12-07).
- **`backups\program-0.9` does not exist yet.** Make it in step 2 of the upgrade, before `start.ps1`: there is no other copy of 0.9.
- **Nothing since 0.5 is committed** (119336d). 0.6 to 0.10 are only in the working folder. The code of 0.8 and 0.9 exists nowhere else; their built programs are in `%USERPROFILE%\ge-deal-tools\backups\program-0.8` and, after step 2, `program-0.9`. The code of 0.7 is in `backups\before-0.8`, its program in `backups\program-0.7`. Leave them as they are. Commit when the owner asks.
- **Six second-hand sites are stopped** (myauto, mymarket, myparts, myhome and autopapa refused, ss.ge limited us). Only gancxadebebi.ge is read.
- Price history of shops began on 2026-12-04. Our own history can show the first good price from 18 December, stock falls from 19 December. Until then most things say "Too early to say", and ideas to resell come from other shops and from pricechek.ge.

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
