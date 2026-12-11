# Overview

State of 2026-12-11. Four minutes to read.

## What it is

A personal web app for one person who buys things in Georgia to use or to resell. It runs on this PC only, without login (.NET 10, React, PostgreSQL).

- **Shops**: new goods, from milk and cola to jackets, TVs and everything for New Year. Where is it cheapest now, and is the discount real?
- **Second-hand**: property, cars, phones, parts, other goods. What is worth buying, and the most to pay?
- **The USA** (0.11): US offers through the official APIs of eBay and Best Buy, with the owner's own keys, each also as a **landed price in lari in Tbilisi**. Is it cheaper to bring it than to buy it here?
- **Dashboards** (0.12, running since 2026-12-10): see prices move. The price of a product over time across shops, the biggest drops and rises of the market, a weekly index per kind, my money, data health, USA vs Georgia.
- **Buy now, sell later, and learn** (0.13, in the working folder, not running yet): which kinds disappear fast from shops, how past ideas turned out, messages on the phone through his own Telegram bot, his books with receipts and notes near official limits, help to price and word an ad, when prices move from our own history, and a server mode for later that is off unless set.

Shops and second-hand keep the price history. US prices are short copies: their licences allow no history.

## What is done

| Version | What | State |
|---|---|---|
| 0.5 | Good deals, "Check a price", watch list, "Check now", costs, purchases, alerts | Committed, running |
| 0.6 | "Save this page", a Chrome extension for sites that refuse the app. All in English | Not committed, replaced by 0.7 |
| 0.7 | Shops | Not committed, ran from 2026-12-04 to 2026-12-05 |
| 0.8 | Buy now and sell later, track anything, help with typing, 252 more shop sites, finding with filters, niches | Not committed, ran from 2026-12-05 to 2026-12-06 |
| 0.9 | Spend my budget, second-hand price, hold or sell, new chances, money brief | Committed (e56e83e), ran from 2026-12-06 to 2026-12-07 |
| 0.10 | Data gathering in Georgia: broken sites back, wrong data put right, the product before its accessories, update now, data health, same product in several shops | Committed (253e766), ran from 2026-12-07 to 2026-12-08 |
| 0.11 | The USA market: markets on or off, eBay and Best Buy with your own keys, landed cost in lari, US prices next to Georgian ones, buy in the USA and sell in Georgia, data health of the USA | Committed with 0.12 (86b7259, named "0.11 version"). Ran from 2026-12-08 13:56 (USA off, no key) until the PC restarted on 2026-12-09. Its program is copied in `backups\program-0.11` |
| **0.12** | Easier screens and dashboards: a menu of daily places, Home "Today" with four tiles, Buy to resell in one tab bar, six dashboards, a design system | Committed (86b7259). **Running since 2026-12-10 11:08.** Its program is copied in `backups\program-0.12` |
| **0.13** | Disappeared goods, how ideas did, messages on the phone (Telegram), books and receipts, help me sell, when prices move, reading fixes, a server mode off by default | **In the working folder, not committed, not running.** [Upgrade](HANDOFF.md#upgrade-to-013) |

Price history of shops began on 4 December. From 18 December it can show which prices fell.

## What 0.13 adds (not running yet)

Plan: [PLAN_0.13.md](PLAN_0.13.md), what was built differently at its end. All changes: [HANDOFF](HANDOFF.md#what-changed-in-013). The owner buys now to sell later, in Georgia and from the USA, and chose seven things. Markets stay Georgia and the USA; no new site or source is read.

- **Disappeared** (Dashboards, More): when a shop offer disappears soon after it appeared, it may have sold. Per kind and product: the share that disappeared within 14 or 30 days, the middle number of days, **Goes fast** or **Goes slow**, with how many cases. Always "disappeared", never "sold". Only clean cases count (seen appear, noticed within 3 days, no site trouble, no aggregator, no rotating list, not back within 14 days). First verdicts about 9 January 2027.
- **How ideas did** (Resell, More): each chance, budget line, niche idea, good price, US idea and hold-or-sell advice is written down on its day and looked at after 7, 30 and 90 days: held up, shrank, gone, unknown, per kind of idea, with how many cases. Real purchases show what you really made.
- **Messages on your phone** (Settings): Telegram, with a bot you make yourself with @BotFather. The token is kept only in the secrets file. Off until you add it and choose what to send: price drops of My list and saved searches, good prices and chances, one daily line about stopped sites, the brief, hold or sell. Never seller data or your own money in a message. [How to make the bot](HANDOFF.md#make-the-telegram-bot-and-add-the-token).
- **Books** (Resell, More): purchases, sales, costs (landed cost too), fees, result per month and year, receipts as files outside OneDrive with their own backup, a year summary and CSV, and a note near official limits for a person selling goods in Georgia (VAT 100,000 ₾ in 12 months, micro and small business), each with its article, matsne.gov.ge and the day it was read. "We are not tax advisers."
- **Help me sell** (My purchases): a suggested asking range with its reasons and ages, the ad text in English and Georgian from your choices and the product facts, and the best Georgian sites to post on. You post yourself.
- **When to buy, From our prices** (Resell, More): shop offers per week around holidays, lately, month to month, from our own history only; "Not enough history yet: from <day>" until there is. Geostat stays in its own view.
- **Ready for a server**: a server mode with a login, HTTPS and backups, and a package in `deploy/`, off unless set and never on this PC. Nothing is rented or deployed. [SERVER.md](SERVER.md).
- **Reading fixes**: zoommer.ge, gtlpalace.ge, itworks.ge, usmobi.ge, liloshop.ge, denim.ge, ebuy.ge, handcraft.ge and empty categories of four shops; Data health counts goods seen in 7 days, not 2.
- Two jobs that read no site (`Marks` from 07:00, `PhoneSites` from 09:00 when chosen); five migrations that only add.

## What 0.12 adds

Plan: [PLAN_0.12.md](PLAN_0.12.md), the look: [DESIGN.md](../DESIGN.md). All changes: [HANDOFF](HANDOFF.md#what-changed-in-012). The owner said: "change ui/ux to be easier and intuitive, get best practices and skills for it" and "i want to have some kind of dashboards where i can visually see price changes for products and maybe other dashboards". 0.12 removes no ability; every old address leads to its new place.

- **A menu of daily places**: Home, Shops, Dashboards, Resell, My list; Second-hand on wide screens; Settings at the foot of the sidebar or as a gear on a phone. One line under the menu: "Data: no new problems" or "Data: 5 new problems".
- **Home "Today"**: four tiles (price changes found since yesterday, My list, My money, sites that need a fix), each a link with its age, and **Look at these** from the money brief.
- **Easier screens**: the product page has one main button (Track) and More, and **Price over time** right under the price; Spend my budget answers first; Buy to resell has four tabs and More; Settings, Sites is grouped; one Save search dialog; Check a price takes a model you type; product names carry their model; bigger targets on a phone.
- **Six dashboards**: **Product prices** (price over time per product across shops, change in ₾ and %, lowest, highest, the age of every price), **Biggest changes** (drops and rises for 1, 7, 30 or 90 days and a kind; shop offers starting or ending apart), **Prices by kind** (a weekly index of the same goods per kind), **My money** (tied up, result, what waits, against your budget choice), **Data health** (share seen per day, a map of sites by days), **USA vs Georgia** (landed price against the cheapest Georgian shop, every part shown, in eBay's order).
- **Two small jobs** that read no site: `Changes` every 30 minutes and `KindIndex` every Monday. One migration that only adds two tables.
- **Honest limits**: asking prices, not sales; "Too early to say" with its day (7-day changes from 11 Dec, the index from 21 Dec); gaps in charts stay gaps; no forecast.

## What 0.11 adds

Plan: [PLAN_0.11.md](PLAN_0.11.md). All changes: [HANDOFF](HANDOFF.md#what-changed-in-011). The owner said: "I want to extend it to foreign (USA) market like ebay amazon etc. so u can choose which markets to get info ... note that above 300 lari we need to pay taxes and transportation fees also". Of 34 US sources scanned, only eBay and Best Buy have an official API that a private person may get without sales or a paid plan, and even they may refuse him ([research](research/usa-sources.md)). Amazon forbids robots; its Creators API needs 10 affiliate sales in 30 days, and Keepa (paid) is left for later. No US website is ever read.

- **Markets**: Georgia and the USA, each switched on or off in Settings. The USA is off at first. Built so that more markets can come.
- **US sources one by one**, like Georgian sites: eBay (needs eBay's approval through its Partner Network) and Best Buy (free key, but only for a company e-mail address). Each needs **your own key**, kept only in the secrets file. Without a key nothing is read in the USA. [Keys you must get](HANDOFF.md#keys-you-must-get-and-how).
- **What to look for in the USA**: only what is on this list is asked: products of your ideas and My list, a kind with a brand, a product, words.
- **Landed cost**: every US price also in lari in Tbilisi, part by part: item, US tax and shipping, the forwarder by weight or box size, duty, VAT and fees by the official 300 ₾ rule, at the National Bank rate. Each part says where it comes from and whether it is an estimate. Goods bought to resell pay duty, VAT and fees also below 300 ₾. **Cost of a US price** works without any key: you give a price you saw.
- **US prices next to Georgian ones**: a block "In the USA" on product pages and under search. Paired only by codes a shop prints, or by your answer in "Same in the USA?".
- **From the USA**: ideas, "Include the USA" in Spend my budget, and the niche sign "Cheaper to bring from the USA": landed cost against the cheapest Georgian shop, with the day the parcel arrives. Careful has none in 0.11.
- **Data health of the USA**: keys, calls of the day, offers held and shown, the dollar rate's age.
- **Honest limits**: no US price history (eBay allows 6 hours of showing, Best Buy 24), no sold prices, an estimate and not a customs decision.

## What 0.10 added

Plan: [PLAN_0.10.md](PLAN_0.10.md). All changes: [HANDOFF](HANDOFF.md#what-changed-in-010). The owner said: "lets stay in georgia for now and focus on data gathering, source of our app will be our own db but with flexibility for real update". So: Georgia only, every screen answers from our own database with the age of its data, and on this PC only. The port setting and the second copy of the backups make a later move easier without starting it.

- **Broken sites back**: lists that moved are read at their new address; a robots.txt that is a web page asks the owner; the page that failed is kept for 7 days to fix the reader. Only protools.ge was fixed; 12 sites whose pages changed still wait.
- **Wrong data put right**: used phones stored as new become used (Breezy, the "Battery … Cycle" iPhones of gadget.ge); a price 100 times away from its kind says "Check it first" and is never the cheapest; an old price of a shop that cannot be believed is not shown; sold-out products say since when; old ads of stopped sites say so.
- **The product before its accessories**: hubs, cases and drives leave laptops, phones and consoles, and far-too-cheap lines go last, so "macbook" shows laptops first. A list "Title and site disagree" to put a move back.
- **Update now**: one button on a product, a search or a site. An estimate first, then a fresh read within the daily pages and the pause of each site. Every price says how old it is.
- **Data health**: one line on how complete and fresh the data is, a table per site with one action each, a checked restore of the backups and an optional second copy on another drive.
- **A copy beside the app** on port 5081 with its own database, which reads no site, for trying a version on real data.
- **Same product?**: phones, tablets, watches and consoles of different shops are proposed as pairs; the owner joins them with one click. Nothing is joined by a guess.

## What 0.9 added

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

The USA (0.11) runs beside it and never changes a Georgian number:

```text
 eBay and Best Buy, official APIs, your own key, only the lines of "What to look for in the USA"
                        |
        short copies without seller data: shown 6 h (eBay) or 24 h (Best Buy), then deleted; never in a backup
                        |
        landed cost in lari: item, US tax and shipping, forwarder, duty, VAT, fees, National Bank rate
                        |
        "In the USA" on product pages and search | From the USA: against the cheapest Georgian shop
```

The dashboards (0.12) read only the database too:

```text
 shop prices with their days
        |                         \
   job Changes, every 30 min     job KindIndex, Mondays
        |                           |
   price_changes               kind_index_weeks          purchases | site health per day | US offers held
        \___________________________|_______________________/
                                    |
        Dashboards and the Home tiles: chart, table, the age of every number
```

Screens read only the database. A site that refuses or forbids is stopped until you press "Continue reading".

## Start, stop, use

PowerShell, in the project folder, also after a restart of the PC. **The app runs 0.12; the folder now holds 0.13: `start.ps1` would build it and add its five migrations.** Read [Current state](HANDOFF.md#current-state) and [Upgrade to 0.13](HANDOFF.md#upgrade-to-013) first (it refreshes the copy of 0.12 in `backups\program-0.12`). To go back: [way back to 0.12](HANDOFF.md#way-back-to-012).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1             # builds, starts, reads permitted sites and shops
powershell -ExecutionPolicy Bypass -File scripts\start.ps1 -NoCollect  # the same, but asks no site: no shop prices
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1              # stops app and database
```

Open http://127.0.0.1:5080 and begin with Home (0.12: "Today", four tiles) or the search: "milk", "რძე", "winter jacket". Dashboards are in the menu. For a second-hand offer: "Second-hand", "Check a price". Enter costs in "My purchases": no profit is shown before that.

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
| Programs of earlier versions | `%USERPROFILE%\ge-deal-tools\backups\program-0.7`, `program-0.8`, `program-0.9`, `program-0.10`, `program-0.11` (made on 2026-12-09, with a dump of `ge_deals`; no secrets file and no web app in it), and `program-0.12` (made on 2026-12-10, with the secrets file and the web app; no dump yet) |
| Receipts (0.13) | `%USERPROFILE%\ge-deal-tools\receipts` (outside OneDrive); copies named by SHA-256 in `backups\receipts`, made by the daily backup |
| Disappearances, idea marks, other costs (0.13) | Tables `item_disappearances`, `list_rounds`, `idea_marks`, `idea_outcomes`, `money_entries`, `receipts`; in the daily copies |
| Changes and the index per kind (0.12) | Tables `price_changes` and `kind_index_weeks`: worked out from the shop prices, can be made again; in the daily copies |
| Password, Telegram keys, and the keys of eBay and Best Buy (0.11, part `Keys`); 0.13: the Telegram token and chat in `Keys:telegram` | `.secrets\appsettings.Local.json` |
| US offers (0.11) | Table `abroad_offers`: short copies, deleted after 24 h (eBay) or 48 h (Best Buy); the daily copies keep the table without its rows |

[How to restore](../README.md#restore-a-copy). [Upgrade to 0.13](HANDOFF.md#upgrade-to-013), [back to 0.12](HANDOFF.md#way-back-to-012), [back to 0.11](HANDOFF.md#way-back-to-011), [back to 0.10](HANDOFF.md#way-back-to-010). The project is in OneDrive, so `.secrets`, with any key in it, may be copied to the cloud.

## What does not work or is not proven

- **Shops**: each site was read once, with at most 6 requests, on a copy. Nobody knows yet how the sites behave after a week, or how many products match between shops. On the first day 4 good prices were found, all by comparing with other shops.
- **No pharmacy, pet shop or tyre shop** that we looked at may be read, and no LC Waikiki or Kiabi. There you type the price.
- **Six of seven second-hand sites are stopped.** Only gancxadebebi.ge can be read, and most of its ads have no price.
- The running app had 594 listings on 2026-12-05 (324 on 2026-12-04: 239 flats in Vake, 85 ads). **None was a good deal** on 2026-12-04, and these rules never found a real one.
- **The extension never saved a real page**, only made-up ones.
- No Telegram message was ever sent. A week without supervision was not tested.
- **0.8**: of 275 sources on 2026-12-06, 22 showed an error and 11 were blocked (6 of them second-hand). [More](HANDOFF.md#not-proven-in-08).
- **0.13**: never ran on `ge_deals`; seen with made-up data and partly on copies of the real data. No Telegram message was ever sent (tests use recorded answers). Disappeared took 0.8 to 1.5 s on a copy with a full period in scope (limit 500 ms): time it again as history grows. Almost every new view says "Too early to say" or "Not enough history yet" for weeks. Only matsne.gov.ge was read for the limits; rs.ge could not be. Nothing of server mode was built or deployed. Tests of the working folder on 2026-12-11: all 4,042 .NET tests pass (1,015 valuation, 1,768 collectors, 1,259 API), all 5,874 web tests pass, lint and the type check pass; the first load is 794 KB, over the 750 KB limit. [More](HANDOFF.md#not-proven-in-013).
- **0.12**: runs since 2026-12-10. Before that nothing of it ran on the real data, apart from Data health on a copy of the dump of 9 Dec (under 300 ms). The screens were tried with made-up data only. The jobs `Changes` and `KindIndex` were never timed on real data; the first index week is written on Monday 14 December. With 5 days of history most dashboards say "Too early to say" in December, and Biggest changes will often be near empty. Home is about 3,600 px tall at 1280 px, not the 2,500 px the plan aimed for. [More](HANDOFF.md#not-proven-in-012).
- **0.11**: ran from 2026-12-08 with the USA off. No US source was ever asked with a key, no US price was ever seen, and the owner may get no key (Best Buy wants a company e-mail, eBay an approval). Its migrations ran on the real database at the upgrade. Landed cost is an estimate, not a customs decision: duty is checked for a few kinds only, weights per kind are guesses, forwarder tariffs are of 2026-12-07. [More](HANDOFF.md#not-proven-in-011).
- **0.10**: runs since 2026-12-07. Before that it was tested with made-up data only, the first start was not timed. Update now can read most goods only after the next round of their list (about 5 to 6 days, more than 10 for 18 slow sites). Kinds were measured on all stored goods (1,505 move), "Same product?" was not counted. [More](HANDOFF.md#not-proven-in-010).
- **0.9**: runs since 2026-12-06. No record says that the budget or the brief were looked at on real data; the speed of the budget not measured. Careful may place little or nothing at first, and second-hand prices exist for a few iPhones at most. [More](HANDOFF.md#not-proven-in-09).
- Tests of the working folder (0.12), run on 2026-12-09: all 3,721 .NET tests pass (895 valuation, 1,746 collectors, 1,080 API), all 5,185 web tests pass, lint and the type check pass, first load 747 KB (limit 750 KB). 0.11 had 3,575 .NET and 4,323 web tests. No live site and no US API. The running 0.10 was tested with 3,311 .NET tests (one failed under load and passed alone) and 3,857 web tests.

## What could come next

1. Decide the open points of [PLAN_0.13.md, 17.1](PLAN_0.13.md#171-decisions-for-the-owner), then [upgrade to 0.13](HANDOFF.md#upgrade-to-013). If you want phone messages, [make the bot](HANDOFF.md#make-the-telegram-bot-and-add-the-token). Type your purchases, sales and costs, so Books, Help me sell and How ideas did have real numbers.
2. Look at 0.12 with the owner: Home, the product page, the six dashboards. Decide the open points of [PLAN_0.12.md, 18.1](PLAN_0.12.md#181-decisions-for-the-owner) (the plan and DESIGN.md, the menu, the words of following, the Home title, the Home height). On Monday 14 December check that the first week of Prices by kind was written.
3. Decide about 0.11 ([HANDOFF, Decide (0.11)](HANDOFF.md#decide-011)): your forwarder, applying to the eBay Partner Network, a company e-mail for Best Buy, keys in OneDrive. Try "Cost of a US price" on a LEGO set: it needs no key.
4. Commit 0.13 when you want it kept (0.11 and 0.12 are in commit 86b7259).
5. Look at the repair of 0.10, the kinds and the pairs of "Same product?" on real data. Data today said only 44.5% of goods seen in the last 2 days on 2026-12-08: Dashboards, Data health shows it day by day. D1 and D2 of 0.8 are still open: the 23 sites that wait for their rules (the tyre sites among them) and the 11 Shopify shops.
6. Dashboards, Data health for some days; fix the 12 sites whose pages changed from their kept pages; "Same product?" for phones. Set costs, then Spend my budget with 2,000 ₾, and compare it with the Ideas of the same day.
7. Save one product page and one ss.ge page, compare the prices.
8. Enter costs. Decide about the stopped sites.
9. In January: check the rules with real numbers.

## Documents

| Read | For |
|---|---|
| [Guide](guide/README.md) | Read and understand it all: product, business, system design, technical flow (0.10, the USA of 0.11, the screens and dashboards of 0.12, the features of 0.13) |
| [README](../README.md) | Run, settings, restore, develop |
| [HANDOFF](HANDOFF.md) | Decisions, upgrade, way back, what was checked, what is open |
| [PLAN_0.13](PLAN_0.13.md), [SERVER](SERVER.md), [georgia-seller-rules](research/georgia-seller-rules.md) | Version 0.13: what, why, what was built differently; server mode in short; the official rules behind the books |
| [PLAN_0.12](PLAN_0.12.md), [DESIGN](../DESIGN.md) | Version 0.12, easier screens and dashboards: what, why, what was built differently; the design system |
| [ui-audit-0.11](research/ui-audit-0.11.md) | The audit and task test of the screens of 0.11 that 0.12 answers |
| [PLAN_0.11](PLAN_0.11.md) | Version 0.11, the USA market: what, why, and what was built differently |
| [PLAN_0.10](PLAN_0.10.md) | Version 0.10: what, why, and what was built differently |
| [PLAN_0.9](PLAN_0.9.md) | Version 0.9: what, why, and what was built differently |
| [PLAN_0.8](PLAN_0.8.md), [PLAN_MARKET](PLAN_MARKET.md) | Version 0.8 and the whole market: what and why |
| [PRODUCT_SHOPS](PRODUCT_SHOPS.md), [TECHNICAL_SHOPS](TECHNICAL_SHOPS.md) | Shops: what and why, how |
| [PRODUCT](PRODUCT.md), [TECHNICAL](TECHNICAL.md), [PRODUCT_REVIEW](PRODUCT_REVIEW.md) | Second-hand: what, how, why it changed |
| [research/shops](research/shops.md), [research/market](research/market.md) | 35 shop sites of 0.7, 604 sites of the whole market |
| [usa-sources](research/usa-sources.md), [usa-import-costs](research/usa-import-costs.md) | 0.11: 34 US sources and which may be used; the cost rules from a US shop to Tbilisi, each with its source |
| [new-sources](research/new-sources.md), [georgian-sites](research/georgian-sites.md), [external-evidence](research/external-evidence.md), [abroad](research/abroad-and-import-costs.md) | Other site research (the last is the older abroad research of 2026-12-02; for customs it is replaced by usa-import-costs) |
