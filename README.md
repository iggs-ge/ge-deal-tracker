# GE Deal Tracker

Collects prices with their history in Georgia and shows what is worth buying, where, and for how much: new goods in shops (food, clothes, electronics, everything for New Year) and second-hand listings. Version 0.11 adds the USA: offers of eBay and Best Buy through their official APIs, with your own keys, each also as a landed price in lari in Tbilisi. Version 0.12 makes the screens easier and adds dashboards: price changes per product, the biggest changes of the market, a price index per kind, your money, data health, and USA vs Georgia. Version 0.13 helps to buy now and sell later: which kinds disappear fast from shops, how past ideas turned out, messages on your phone through your own Telegram bot, your books with receipts and notes near official limits, help to price and word an ad, when prices move from our own history, and a server mode for later that is off unless set. Version 0.14 adds prices of small US shops that sell through Shopify, without any key: by your decision of 11 December 2026 it reads their public price lists slowly, even where Shopify's standard terms forbid it (the risk is yours), keeps them in dollars apart from Georgian prices, and shows them landed in Tbilisi once you say an item is the same.

The app runs on this PC only, at http://127.0.0.1:5080. Other devices cannot open it. Everything is in English, with places in Latin letters. The search also understands Georgian words.

**New here? Read [docs/OVERVIEW.md](docs/OVERVIEW.md) first (4 minutes).**

To understand the whole thing (product, business, system design, technical flow), read [the guide](docs/guide/README.md).

## Run

**Version 0.13 runs since 2026-12-11 17:14** (commit a2b9cbc). **This folder holds 0.14**, built here and not running: `start.ps1` would build it and add its two migrations. Read [the current state](docs/HANDOFF.md#current-state) and [upgrade to 0.14](docs/HANDOFF.md#upgrade-to-014) first (step 2 copies 0.13 into `%USERPROFILE%\ge-deal-tools\backups\program-0.13`); [way back to 0.13](docs/HANDOFF.md#way-back-to-013).

In PowerShell, in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1              # start, then open http://127.0.0.1:5080
powershell -ExecutionPolicy Bypass -File scripts\start.ps1 -NoCollect   # start without calling any site, so without new shop prices (still calculates and saves the daily copy)
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1               # stop the app and its database
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase # stop only the app
```

`start.ps1` starts PostgreSQL if needed, builds the web app and the backend, and starts the app in the background. It needs Node.js 22 and the portable tools in `%USERPROFILE%\ge-deal-tools` (.NET 10 SDK, PostgreSQL 17 on port 5433). After a restart of the PC, run it again.

**Collecting starts by itself** when the app opens, slowly: one request at a time per site, at least 3 seconds apart. It works only while the app is running.

**Stopped sites:** myauto.ge, mymarket.ge, myparts.ge and myhome.ge refused test requests before the first start, so they begin as "Stopped by the site". autopapa.ge (cars) refused the first request of the app and ss.ge limited it, both on 2026-12-03, so they are stopped too. The app calls a stopped site only after you press "Continue reading" in Settings, Sites. If a site refuses again, it stops again. Of these sites only gancxadebebi.ge is read: some goods, at most 30 pages a day.

**Shops (0.7):** ten sites are read every day, 2 to 40 pages each, with at least 5 seconds between two pages. A full round takes 1 to 6 days: ekalata.gov.ge (offers of supermarkets), 2nabiji.ge, europroduct.ge, online.zgapari.ge, dressup.ge, topsport.ge, domino.com.ge, gorgia.ge, biblusi.ge and pricechek.ge. The app reads `robots.txt` first and stops when a site forbids or refuses it. Other shops forbid programs. For them, and for markets and pharmacies, use "Add a price yourself". Which sites and why: [docs/research/shops.md](docs/research/shops.md).

**Shops (0.8):** also breezy.ge, babyhouse.ge and Geostat, and 252 more shop sites from `src/GeDeals.Core/Shops/shop-sites.json`, 217 of them on, 8 read side by side. alta.ge refused and starts stopped. 23 sites stay off until you have read their rules, 11 Shopify shops and one for adults until you switch them on: [decisions](docs/HANDOFF.md#decide-before-the-upgrade). Which sites and why: [docs/research/market.md](docs/research/market.md).

**Shops (0.10):** a list that moved on its own site is read at its new address. A site whose robots.txt is a web page waits until you answer "Read it without a robots.txt?" after reading its rules. "Update now" reads one product, one search or one site again at once, within the pages of the day and the pause of each site. No site is switched on by the app. [What changed](docs/HANDOFF.md#what-changed-in-010).

**The USA (0.11):** off at first. Switch it on in Settings, Markets. It is read only through official APIs, never a US website: eBay (Browse API) and Best Buy (Products API). Each needs your own key and stays off until you read its rules, (for eBay) say that eBay approved you, add the key and switch it on: [keys you must get](docs/HANDOFF.md#keys-you-must-get-and-how). Only the lines of "What to look for in the USA" are asked, within the calls of the day (eBay 400, Best Buy 300 at first), 3 seconds apart. US offers are short copies: eBay's are shown 6 hours and deleted after 24, Best Buy's shown 24 hours and deleted after 48; no seller data is kept, and the daily copies never hold them. "Cost of a US price" (Settings, Markets, Import costs) needs no key: you give a price you saw. [What changed](docs/HANDOFF.md#what-changed-in-011).

**Easier screens and dashboards (0.12):** the menu is Home, Shops, Dashboards, Resell, My list (Second-hand on wide screens; Settings at the foot of the sidebar, or the gear on a phone). Home starts with four tiles. **Dashboards** has six views: Product prices, Biggest changes, Prices by kind, My money, Data health, USA vs Georgia. They read only the app's own database; two small jobs fill their tables (`Changes` every 30 minutes, `KindIndex` on Mondays from 06:00) and read no site. Old addresses lead to the new places: `/flips` to `/resell/purchases`, `/flips?tab=costs` to `/resell/costs`, Settings, Sites, view Data health to `/dashboards/data`. The rules of the look: [DESIGN.md](DESIGN.md). [What changed](docs/HANDOFF.md#what-changed-in-012).

**Sell and learn (0.13):** Dashboards gets **Disappeared** (under More, with Data health and USA vs Georgia): how fast shop offers of a kind disappear, from clean cases only, never called "sold". Resell, More gets **Books** and **How ideas did**; **When to buy** opens on **From our prices**. Each purchase not all sold has **Help me sell**. Settings has **Messages on your phone (Telegram)**. Two jobs that read no site: `Marks` daily from 07:00 and `PhoneSites` at 09:00 (only when chosen). Receipts are files in `%USERPROFILE%\ge-deal-tools\receipts`, outside OneDrive, copied into `backups\receipts` by the daily backup. Reading fixes for eight shop sites and empty categories; Data health counts goods seen in 7 days. [What changed](docs/HANDOFF.md#what-changed-in-013).

**US shops (0.14):** off at first. Switch the USA on, then Settings, Markets, **US shops**, **Read US shops**. Only the public price lists (`/products.json`) of US shops on Shopify are read, by your decision of 11 Dec 2026, against Shopify's standard terms and at your risk. One request at a time over all US shops, at least 15 seconds apart, at most 20 pages a shop a day, 250 requests an hour and 6,000 a day, each shop once in 7 days; robots.txt first, for the name `GeDealTracker`. The app names itself `GeDealTracker/0.14 (personal price reader; obeys robots.txt)`. A shop that answers 401, 403, 429 or 430, a check page, a password page or a login is stopped for good; 3 "too many requests" from different shops in an hour pause the US reading until the next day, and 3 such days switch it off. Amazon, Walmart, Target, eBay and Best Buy are never read this way. The list starts with 5 shops; **Add hosts** takes a `.txt` or `.csv` of shop addresses (only the addresses are kept), and each host is checked once with at most 3 requests. Prices stay in dollars in their own tables (`us_items`, `us_prices`), are in the daily copies, and items unseen for 90 days are deleted. [What changed](docs/HANDOFF.md#what-changed-in-014).

## Save a page

For the stopped sites. You look at them in your own Chrome, and one click stores the listings of the page that is open. Nothing is asked of the site.

1. Chrome, `chrome://extensions`: switch on "Developer mode", "Load unpacked", choose the folder `extension` of this project.
2. Open a list of search results in Georgian, press F5, click "GE Deal Tracker".
3. Compare the prices, answer the question, press "Save".

**A shop:** open the page of one product, click "GE Deal Tracker", choose the kind and what the price is for, press "Save". Where a shop forbids it or refused the app, the window says so and reads nothing.

After a new version of the app: restart the app first, then open `chrome://extensions` and reload GE Deal Tracker there. The page "Save a page" in the app (http://127.0.0.1:5080/save-page) explains it, with the rules of the sites. It was never tried on a real page: the first check is described in [docs/HANDOFF.md](docs/HANDOFF.md#try-save-this-page-on-one-real-page).

## Settings

| What | Where |
|---|---|
| What to watch: product, filters, sites, how often | "Track new offers" ("Watch this" until 0.11) on a second-hand product page, or Settings, Watch list |
| Sites on or off, seconds between requests, pages a day | Settings, Sites |
| Reading the whole market slowly, daily copies, download of the data | Settings, Data |
| What you want to see: kinds, shops, sizes, words to hide, what a good price is, order of the home page | Settings, What I want to see, or "Change this page" at the end of the home page (0.12: 3 or 5 rows a block; "At a glance" and "Look at these" are blocks too) |
| "Tell me when": product or kind, size, shop, price | Under "More" on a product page (0.12), "Tell me when" on a kind, "Save search" on a kind (0.12), and My list |
| How often a shop is read | Settings, Sites |
| Many shop sites at once, which groups are read first, their rules, a new shop, categories without a kind (0.8) | Settings, Sites, part "Shops"; "Add a shop"; "Not sorted" |
| Niches: money, days, kinds, risk, new or used, large things (0.8) | Resell, Niches |
| Spend my budget: money, sell by, risk, kinds, large things, at most of one thing, of the money in one kind and in one shop, where you sell (0.9, shared with Niches) | Resell, Spend my budget, "Change" (0.12: the answer comes first) |
| New chances: on or off, at most a day, smallest left-over (0.9) | Resell, Spend my budget, at the end |
| Money brief as a message: off, every morning, Monday morning (0.9) | Settings, Alerts and rules |
| Update now: one product, the goods of a search, one site (all lists or one kind) (0.10) | The button on a product page, above the results of a search, on the card of a shop site |
| Data health: per site, and one action for each site that needs you (0.10) | Dashboards, Data health (0.12; until 0.11 Settings, Sites, view "Data health"); the line of the whole database in Settings, Data and the Home block "Data today"; the data line under the menu |
| Checked restore of the newest backup, second copy on another drive (0.10) | Settings, Data, Backups |
| A site without robots.txt: read it or not (0.10) | Settings, Sites, Needs you |
| The kind of a good when its title and its site disagree, and the same product in several shops (0.10) | Settings, Sites, Not sorted: "Title and site disagree", "Same product?" |
| Markets: Georgia and the USA on or off (0.11) | Settings, Markets |
| US sources: rules, eBay's approval, your key, calls a day, on or off (0.11) | Settings, Sites, market USA (also "Sources of the USA and their keys" under Markets) |
| What to look for in the USA: products of your ideas (0, 25, 50, 100), a kind and brand, words; Pause, Read now (0.11) | Settings, Markets, "What to look for in the USA"; "Look in the USA" on a product page |
| Import costs: forwarder, its US state, US shipping, insurance, weight and box per kind, which taxes to show (0.11) | Settings, Markets, "Import costs" |
| A US offer and a Georgian product: the same or not (0.11) | Settings, Sites, Not sorted: "Same in the USA?"; or the "In the USA" block of a product page |
| Ideas from the USA, "Include the USA" in the budget (0.11) | Resell, More, "From the USA"; Resell, Spend my budget |
| Costs, negotiation discount, minimum profit | Resell, More, Costs (`/resell/costs`, 0.12), Settings, "Costs and smallest profit", or "Enter costs" on any listing |
| Choices of a dashboard: period, kind, market, which sites (0.12) | The row of choices on each dashboard; they stay in the address, so a view can be kept as a bookmark |
| Messages and the rules for them | Settings, Alerts and rules |
| Messages on your phone: bot token, link your chat, what to send, most a day (0.13) | Settings, Messages on your phone (Telegram). [How to make the bot](docs/HANDOFF.md#make-the-telegram-bot-and-add-the-token) |
| Other costs, receipts, your status for the limit notes (0.13) | Resell, More, Books; receipts also on each purchase in My purchases |
| Ad choices of a thing you hold (0.13) | Help me sell on the purchase; kept for the next visit |
| US shops: Read US shops, types of shop and their most shops, Add hosts, kinds of goods left out (0.14) | Settings, Markets, US shops (`/settings#us-shops`) |
| One US shop: Stop reading, Read again (0.14) | Dashboards, Data health, market USA; or Settings, Sites, market USA |
| A US shop item and a Georgian product: the same or not (0.14) | The part "US shops" of a product page, or Settings, Sites, Not sorted, "Same in the USA?" (US shops first) |
| Database connection | `.secrets/appsettings.Local.json` (not in git, never share it). Restart the app after a change |
| Keys of eBay and Best Buy (0.11) | Typed on the card of the source, which writes them into the part `Keys` of `.secrets/appsettings.Local.json`. No restart needed. Never on a copy of the app |
| Log levels | `src/GeDeals.Api/appsettings.json` |

Telegram is optional. From 0.13 you set it in **Settings, Messages on your phone (Telegram)**: the app writes the token and the chat into the part `Keys:telegram` of the secrets file and reads them at every send, so no restart is needed. Nothing is sent until you choose what. Without it, alerts are listed in the app as "not sent". The old way still works (read at start, restart after a change):

```json
"Telegram": { "BotToken": "...", "ChatId": "..." }
```

The app itself adds the part `Keys` when you save a key on a card (0.11): `"Keys": { "ebay-us": { "AppId": "...", "CertId": "..." }, "bestbuy": { "ApiKey": "..." } }`. It writes the whole file again: every other part stays, but comments in the file are lost. The folder is in OneDrive, so a key or a bot token in it goes to the cloud too.

## Files

| Folder | Content |
|---|---|
| `logs/` | One `app-*.log` for each start, the newest ten are kept |
| `data/raw/` | Answers of the sites without personal data |
| `%USERPROFILE%\ge-deal-tools\pgdata` | The database with the price history |
| `%USERPROFILE%\ge-deal-tools\backups\daily` | A copy of the database for each day the app ran: the last 14 and the first of every month. Since 0.11 without the rows of `abroad_offers` (US offers that their licences make us delete). The US shop tables of 0.14 are in it with their rows |
| `<drive>\ge-deal-tracker-backups` | The second copy of these, when a drive is chosen in Settings, Data (0.10) |
| `%USERPROFILE%\ge-deal-tools\receipts` | Receipts you added (0.13), as files, outside OneDrive. Their copies, named by SHA-256, are in `backups\receipts` |
| `%USERPROFILE%\ge-deal-tools\failed-pages` | Pages of shops that the app could not read, without phones and e-mail addresses, kept 7 days to fix the reader (0.10) |

## Restore a copy

Stop the app, then restore the file into a **new** database in Git Bash. Never restore over `ge_deals`.

```bash
powershell -ExecutionPolicy Bypass -File scripts/stop.ps1 -KeepDatabase
export PATH=/c/Users/giorg/ge-deal-tools/postgres/pgsql/bin:$PATH     # user and password: .secrets/appsettings.Local.json
createdb -h 127.0.0.1 -p 5433 -U <user> ge_deals_restored
pg_restore --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_restored <file>.dump
```

To use it, change the database name in the secrets file to `ge_deals_restored` and start the app. Its daily copies then go to a subfolder with that name. The present program updates an older copy when it starts. To use version 0.13 again after the upgrade to 0.14: [way back](docs/HANDOFF.md#way-back-to-013). Version 0.12: [way back](docs/HANDOFF.md#way-back-to-012). Version 0.11: [way back](docs/HANDOFF.md#way-back-to-011). Version 0.10: [way back](docs/HANDOFF.md#way-back-to-010). Version 0.9: [way back](docs/HANDOFF.md#way-back-to-09). Version 0.8: [way back](docs/HANDOFF.md#way-back-to-08). Version 0.7: [way back](docs/HANDOFF.md#way-back-to-07). Version 0.6: [way back](docs/HANDOFF.md#way-back-to-06).

## Run a copy beside the app

A copy uses its own port, its own database, its own program files and its own web files, so the running app is not built over or touched. Restore a daily file into `ge_deals_copy` first (as above, with that name). Then, in Git Bash from this folder:

```bash
source /c/Users/giorg/ge-deal-tools/env.sh
dotnet build src/GeDeals.Api/GeDeals.Api.csproj -c Release --artifacts-path .artifacts/copy
(cd web && npx vite build --outDir ../.artifacts/copy/web --emptyOutDir)
App__Port=5081 App__Database=ge_deals_copy Worker__Enabled=false WebDist="$PWD/.artifacts/copy/web" \
  dotnet .artifacts/copy/bin/GeDeals.Api/release/GeDeals.Api.dll
```

Open http://127.0.0.1:5081. The copy reads no site (that is the default on any port but 5080; `Worker__Enabled=false` only says it twice), sends no Telegram message (it writes it to its log) and makes its daily copies in `backups\daily\ge_deals_copy`. It refuses to start on another port than 5080 with the database `ge_deals`. It never reads or writes a key of eBay or Best Buy (0.11) or a Telegram token (0.13): it shares the secrets file with the real app. Its receipts go to `receipts\<database>`. To develop the web against it: `GEDEALS_API=http://127.0.0.1:5081 npm run dev` in `web/`. `scripts/start.ps1` stays the script of the real app.

## On a server (later)

The app stays on this PC without a login. Version 0.13 adds a server mode that is off by default and never starts from this folder: in short [docs/SERVER.md](docs/SERVER.md), every step in [docs/guide/server.md](docs/guide/server.md), and the files in `deploy/`. Nothing is rented or deployed.

## Develop

```bash
source /c/Users/giorg/ge-deal-tools/env.sh   # Git Bash: the portable .NET SDK
dotnet test GeDeals.sln                      # needs PostgreSQL running, uses its own test databases
cd web && npm test && npm run lint && npm run build
```

`npm run build` writes into `web/dist`, which the running app shows. While it runs, use `npx vite build --outDir <another folder>`.

- Status, upgrade, what was checked: [docs/HANDOFF.md](docs/HANDOFF.md)
- Second-hand: [product document](docs/PRODUCT.md) and [technical design with the API](docs/TECHNICAL.md)
- Shops: [plan](docs/PRODUCT_SHOPS.md) and [technical design](docs/TECHNICAL_SHOPS.md)
- Version 0.14, US Shopify shops, not running yet: [plan](docs/PLAN_0.14.md), what was built differently in its sections 16 to 19; the US shop research: [docs/research/usa-readable-sources.md](docs/research/usa-readable-sources.md)
- Version 0.13, sell and learn, running since 2026-12-11: [plan](docs/PLAN_0.13.md), what was built differently at its end; server mode: [docs/SERVER.md](docs/SERVER.md); official rules behind the books: [research](docs/research/georgia-seller-rules.md)
- Version 0.12, easier screens and dashboards, ran from 2026-12-10: [plan](docs/PLAN_0.12.md), what was built differently in its section 20; the look: [DESIGN.md](DESIGN.md); files and tests: [TECHNICAL_SHOPS.md](docs/TECHNICAL_SHOPS.md), section 30
- Version 0.11, the USA: [plan](docs/PLAN_0.11.md), what was built differently in its section 19; US sources: [research](docs/research/usa-sources.md); cost rules: [research](docs/research/usa-import-costs.md)
- Version 0.10: [plan](docs/PLAN_0.10.md). How it was built: [TECHNICAL_SHOPS.md](docs/TECHNICAL_SHOPS.md), section 28
- Version 0.9: [plan](docs/PLAN_0.9.md). How it was built: [TECHNICAL_SHOPS.md](docs/TECHNICAL_SHOPS.md), section 27
- Version 0.8: [plan](docs/PLAN_0.8.md), the whole market: [plan](docs/PLAN_MARKET.md) and [604 sites with their verdicts](docs/research/market.md). How it was built: [TECHNICAL_SHOPS.md](docs/TECHNICAL_SHOPS.md), sections 21 to 26
- Find your way in the code: the code graph, see [CLAUDE.md](CLAUDE.md)
- Site research: [docs/research/](docs/research/)
