# Overview

State of 2026-12-07. Four minutes to read.

## What it is

A personal web app for one person who buys things in Georgia to use or to resell. It runs on this PC only, without login (.NET 10, React, PostgreSQL).

- **Shops**: new goods, from milk and cola to jackets, TVs and everything for New Year. Where is it cheapest now, and is the discount real?
- **Second-hand**: property, cars, phones, parts, other goods. What is worth buying, and the most to pay?

Both keep the price history.

## What is done

| Version | What | State |
|---|---|---|
| 0.5 | Good deals, "Check a price", watch list, "Check now", costs, purchases, alerts | Committed, running |
| 0.6 | "Save this page", a Chrome extension for sites that refuse the app. All in English | Not committed, replaced by 0.7 |
| 0.7 | Shops | Not committed, ran from 2026-12-04 to 2026-12-05 |
| 0.8 | Buy now and sell later, track anything, help with typing, 252 more shop sites, finding with filters, niches | Not committed, ran from 2026-12-05 to 2026-12-06 |
| **0.9** | Spend my budget, second-hand price, hold or sell, new chances, money brief | Not committed, **running since 2026-12-06** |
| **0.10** | Data gathering in Georgia: broken sites back, wrong data put right, the product before its accessories, update now, data health, same product in several shops | **Running** since 2026-12-07 ([HANDOFF](HANDOFF.md#upgrade-to-010)) |

Nothing since 0.5 is committed. Price history of shops began on 4 December. From 18 December it can show which prices fell.

## What 0.10 adds

Plan: [PLAN_0.10.md](PLAN_0.10.md). All changes: [HANDOFF](HANDOFF.md#what-changed-in-010). The owner said: "lets stay in georgia for now and focus on data gathering, source of our app will be our own db but with flexibility for real update". So: Georgia only, every screen answers from our own database with the age of its data, and on this PC only. The port setting and the second copy of the backups make a later move easier without starting it.

- **Broken sites back**: lists that moved are read at their new address; a robots.txt that is a web page asks the owner; the page that failed is kept for 7 days to fix the reader. Only protools.ge was fixed; 12 sites whose pages changed still wait.
- **Wrong data put right**: used phones stored as new become used (Breezy, the "Battery … Cycle" iPhones of gadget.ge); a price 100 times away from its kind says "Check it first" and is never the cheapest; an old price of a shop that cannot be believed is not shown; sold-out products say since when; old ads of stopped sites say so.
- **The product before its accessories**: hubs, cases and drives leave laptops, phones and consoles, and far-too-cheap lines go last, so "macbook" shows laptops first. A list "Title and site disagree" to put a move back.
- **Update now**: one button on a product, a search or a site. An estimate first, then a fresh read within the daily pages and the pause of each site. Every price says how old it is.
- **Data health**: one line on how complete and fresh the data is, a table per site with one action each, a checked restore of the backups and an optional second copy on another drive.
- **A copy beside the app** on port 5081 with its own database, which reads no site, for trying a version on real data.
- **Same product?**: phones, tablets, watches and consoles of different shops are proposed as pairs; the owner joins them with one click. Nothing is joined by a guess.

## What 0.9 added (running)

Plan: [PLAN_0.9.md](PLAN_0.9.md). All changes: [HANDOFF](HANDOFF.md#what-changed-in-09). It answers the owner's question: "I can say my budget and it can tell me what is best to buy to sell later".

- **Spend my budget**: choose the money and the risk from lists; get a short list of what to buy now, where, how many, what each must sell for, the break-even and what is left over if it sells at that price. Money that cannot be placed is named with its reason, never filled with weak ideas. Save it all as plans in one click.
- **Second-hand price** of phones, tablets and smart watches, from at least 12 private ads, careful (lower quarter less 5%). Today a few iPhones at most; everything else says "We cannot say".
- **Hold or sell**: facts for each purchase (shops now, direction, used prices, days left) and a message when shops fall below your break-even or your day has passed.
- **New chances**: a message when a new idea fits your budget choices, at most 3 a day.
- **Money brief**: one short page every morning or Monday, also as a message.
- We see prices and stock, not sales. No forecast, no promise of profit: "too early to say" comes with the day it can be judged.

## What 0.8 added

Plans: [PLAN_0.8.md](PLAN_0.8.md) and [PLAN_MARKET.md](PLAN_MARKET.md). All changes: [HANDOFF](HANDOFF.md#what-changed-in-08).

- **Buy to resell**: ideas with "for" and "against", a calculator, plans, purchases with pieces and part sales. Niches: groups of goods with signs from the data, or "Too early to say" with a day. No forecast, no promise of profit.
- **Track anything**: "Track" on every price, one click. My list shows the line since the first known price.
- **Less typing**: one field that suggests kinds, brands and sizes, Georgian in Latin letters too, and "Did you mean".
- **Your own setup**: saved searches, own blocks on Home, dark mode.
- **More data**: 252 more shop sites from one file (217 on), Geostat, breezy.ge (used phones), babyhouse.ge (LEGO). One find page with conditions and facts as filters, and "Who is in this list".
- **Still open from 0.8**: Shopify shops (D1) and 23 sites whose rules a person must read (D2) are off; the speed with 500,000 goods and data a day (D3) were not measured again. Exact sites and links: [HANDOFF](HANDOFF.md#decide-before-the-upgrade).

## Shops in short

- **Ten sites**: ekalata.gov.ge (offers of 16 chains), 2nabiji.ge, europroduct.ge, online.zgapari.ge, dressup.ge, topsport.ge, domino.com.ge, gorgia.ge, biblusi.ge, pricechek.ge. Of 35 sites that we looked at, 16 can be read, and these are built.
- **Anything else**: type a price you saw, or save the page of one product with the extension. Not for shops that forbid it.
- **One kind is one list**, for example "Milk", by price per litre.
- **Good price** means at least 10% (you can change it) below its usual price that we saw for 14 days, or below the middle of 2 other shops. "The shop says it was" is shown and never decides.
- In the first two weeks only other shops can show a good price. Most things say "Too early to say".
- More than 40% cheaper than the next shop is a question, "Check it first": the same thing, the same size?
- A price is current for 7 days. Then it is grey and counts for nothing.
- **My list**: "Tell me when cola, 2 l, costs 3 ₾ or less".
- **Set it up as you like**: Settings, "What I want to see" (kinds, shops, sizes, words to hide, order of the home page). It works without any setting too.

## How it works

```text
 site the app may read            site or shop that it does not read
   worker, slowly, some pages a day   you open the page, click the extension, "Save"
              \                        /
        keep the facts, drop names, phones, pictures, descriptions
                        |
        PostgreSQL with price history: listings | shop prices, kept apart
                        |
        similar listings -> normal price | usual price, other shops -> verdict
                        |
        screens, alerts (Telegram optional)
```

Screens read only the database. A site that refuses or forbids is stopped until you press "Continue reading".

## Start, stop, use

PowerShell, in the project folder, also after a restart of the PC. **The folder now holds 0.10, so `start.ps1` builds it and upgrades the database.** Before the upgrade, start 0.9 [like this](HANDOFF.md#start-09-again-before-the-upgrade).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1             # builds, starts, reads permitted sites and shops
powershell -ExecutionPolicy Bypass -File scripts\start.ps1 -NoCollect  # the same, but asks no site: no shop prices
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1              # stops app and database
```

Open http://127.0.0.1:5080 and begin with the search: "milk", "რძე", "winter jacket". For a second-hand offer: "Second-hand", "Check a price". Enter costs in "My purchases": no profit is shown before that.

**Save this page**: install the extension once, open a page, click, compare the prices, "Save". Nothing is stored before. Read the rules of the site first. Steps: [README](../README.md#save-a-page).

## How a second-hand deal is decided

- Compare with **at least 12 similar listings** of the last 30 days, homes per m². No answer when the middle half of the prices spreads over more than 40% of the median.
- Resale price = the lower quartile minus 5% for negotiation. Most to pay = that minus your costs, with 10% of the buying price left.
- **Good deal** = asking price not above that, 15 or more similar ones, seen in the last 3 days, no important fact missing.
- Cheap but not proven, or 30% and more below the median, is "Cheap, check it first". Exact rules: [PRODUCT.md](PRODUCT.md), [TECHNICAL.md](TECHNICAL.md).

## Data and backups

| What | Where |
|---|---|
| Database `ge_deals`, port 5433 | `%USERPROFILE%\ge-deal-tools\pgdata` |
| Daily copies: last 14 and the first of each month | `%USERPROFILE%\ge-deal-tools\backups\daily` |
| Second copy of the daily copies (0.10, optional) | `<drive>\ge-deal-tracker-backups`, a drive chosen in Settings, Data |
| Pages of shops that failed, 7 days (0.10) | `%USERPROFILE%\ge-deal-tools\failed-pages` |
| Programs of earlier versions | `%USERPROFILE%\ge-deal-tools\backups\program-0.7`, `program-0.8`, and `program-0.9` after step 2 of the upgrade |
| Password, Telegram keys | `.secrets\appsettings.Local.json` |

[How to restore](../README.md#restore-a-copy). [Upgrade to 0.10](HANDOFF.md#upgrade-to-010), [back to 0.9](HANDOFF.md#way-back-to-09). The project is in OneDrive, so `.secrets` may be copied to the cloud.

## What does not work or is not proven

- **Shops**: each site was read once, with at most 6 requests, on a copy. Nobody knows yet how the sites behave after a week, or how many products match between shops. On the first day 4 good prices were found, all by comparing with other shops.
- **No pharmacy, pet shop or tyre shop** that we looked at may be read, and no LC Waikiki or Kiabi. There you type the price.
- **Six of seven second-hand sites are stopped.** Only gancxadebebi.ge can be read, and most of its ads have no price.
- The running app had 594 listings on 2026-12-05 (324 on 2026-12-04: 239 flats in Vake, 85 ads). **None was a good deal** on 2026-12-04, and these rules never found a real one.
- **The extension never saved a real page**, only made-up ones.
- No Telegram message was ever sent. A week without supervision was not tested.
- **0.8**: of 275 sources on 2026-12-06, 22 showed an error and 11 were blocked (6 of them second-hand). [More](HANDOFF.md#not-proven-in-08).
- **0.10**: tested with made-up data only. Not run on the real database or on a copy of it, the first start not timed. Update now can read most goods only after the next round of their list (about 5 to 6 days, more than 10 for 18 slow sites). Kinds were measured on all stored goods (1,505 move), "Same product?" was not counted. [More](HANDOFF.md#not-proven-in-010).
- **0.9**: runs since 2026-12-06. No record says that the budget or the brief were looked at on real data; the speed of the budget not measured. Careful may place little or nothing at first, and second-hand prices exist for a few iPhones at most. [More](HANDOFF.md#not-proven-in-09).
- Tests of the working folder (0.10), run on 2026-12-07: 3,310 of 3,311 .NET tests pass (799 valuation, 1,693 collectors, 818 of 819 API); the one that failed (`StartTests`, a copy on another port) waits too little for the daily dump under load and passed 3 times alone. All 3,857 web tests pass, lint and the type check pass. No live site. The running 0.9 was tested with 3,020 .NET and 3,578 web tests.

## What could come next

1. 0.10 runs since 2026-12-07: look at the repair, the kinds and the pairs of "Same product?" on real data. D1 and D2 of 0.8 are still open: the 23 sites that wait for their rules (the tyre sites among them) and the 11 Shopify shops.
2. Commit the work.
3. After the upgrade: Settings, Sites, Data health for some days; fix the 12 sites whose pages changed from their kept pages; "Same product?" for phones. Set costs, then Spend my budget with 2,000 ₾, and compare it with the Ideas of the same day.
4. Save one product page and one ss.ge page, compare the prices.
5. Enter costs. Decide about the stopped sites.
6. In January: check the rules with real numbers.

## Documents

| Read | For |
|---|---|
| [Guide](guide/README.md) | Read and understand it all: product, business, system design, technical flow (0.10) |
| [README](../README.md) | Run, settings, restore, develop |
| [HANDOFF](HANDOFF.md) | Decisions, upgrade, way back, what was checked, what is open |
| [PLAN_0.10](PLAN_0.10.md) | Version 0.10: what, why, and what was built differently |
| [PLAN_0.9](PLAN_0.9.md) | Version 0.9: what, why, and what was built differently |
| [PLAN_0.8](PLAN_0.8.md), [PLAN_MARKET](PLAN_MARKET.md) | Version 0.8 and the whole market: what and why |
| [PRODUCT_SHOPS](PRODUCT_SHOPS.md), [TECHNICAL_SHOPS](TECHNICAL_SHOPS.md) | Shops: what and why, how |
| [PRODUCT](PRODUCT.md), [TECHNICAL](TECHNICAL.md), [PRODUCT_REVIEW](PRODUCT_REVIEW.md) | Second-hand: what, how, why it changed |
| [research/shops](research/shops.md), [research/market](research/market.md) | 35 shop sites of 0.7, 604 sites of the whole market |
| [new-sources](research/new-sources.md), [georgian-sites](research/georgian-sites.md), [external-evidence](research/external-evidence.md), [abroad](research/abroad-and-import-costs.md) | Other site research |
