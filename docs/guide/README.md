# GE Deal Tracker: the guide

A guide for a reader who did not build the app. It covers version 0.10, which ran on this PC from 2026-12-07; version 0.11, the USA market, which ran from the upgrade of 2026-12-08 until the PC restarted on 2026-12-09 (with the USA off and no key); version 0.12, easier screens and dashboards, which ran from the upgrade of 2026-12-10; version 0.13, signals, messages, books and a way to a server, which **runs on this PC since the upgrade of 2026-12-11 at 17:14**; and version 0.14, prices of small US shops on Shopify, which is built in the working folder but **not running yet** (written on 2026-12-12). Parts of 0.11 to 0.14 are marked so. Numbers of real data were read from the running app on 2026-12-07 or 2026-12-08 and are rounded. No US source was ever asked with a key and the USA is still off in the running app, so every dollar price in the guides is made up and says so; the only real US shop answers are the build samples of 0.14 (18 shops, about 47 requests, into test databases). The dashboards of 0.12 were first tried with made-up data; the screens of 0.13 were seen with made-up data and some on copies of the real data, those of 0.14 with made-up data only. No Telegram message was ever sent.

## What the app is

GE Deal Tracker is a personal web app for one person in Georgia. It runs only on this PC, at `http://127.0.0.1:5080`, with no login and no cloud.

- It reads the prices of Georgian shops and second-hand boards slowly every day, within each site's rules and limits.
- It keeps every price with the days it was seen. Georgian sites overwrite their prices, so this history is the real asset. It began on 4 December 2026.
- From that history it answers plain questions: Is this a good price? Where is it cheaper? What could I buy now to sell later, and what must it sell for?
- **0.11** adds the USA: offers of eBay and Best Buy, through their official APIs and with the owner's own keys, each shown also as a **landed price in lari in Tbilisi** (item, US tax and shipping, forwarder, Georgian duty, VAT and fees, at the National Bank rate). Then: is it cheaper to bring it from the USA than to buy it here?
- **0.12** makes it easier to use and adds **Dashboards**: a menu of daily places (Home, Shops, Dashboards, Resell, My list), a Home that starts with four tiles, and six views with charts: product prices over time, the biggest changes of the market, a weekly price index per kind, my money, data health, and USA vs Georgia. It removes no ability; old addresses lead to the new places.
- **0.13** adds what the owner chose for buying now and selling later, from data the app already collects: **Disappeared** (how fast shop offers of a kind go, always "disappeared", never "sold"), **How ideas did** (each idea written down and looked at after 7, 30 and 90 days), **Messages on your phone** (Telegram, with his own bot, only what he switches on), **Books** (purchases, sales, costs, receipts, a year summary, notes near official limits; "We are not tax advisers"), **Help me sell** (an asking range, the ad text in English and Georgian, where to post; he posts himself), **When to buy, From our prices** (when offers start and prices move, "Not enough history yet" until there is), and a **server mode** for later that is off unless set. Markets stay Georgia and the USA.
- **0.14** gives the USA prices without any key: by the owner's decision of 11 December 2026 it reads the public price lists of small **US shops that sell through Shopify**, where their robots.txt allows it, even where Shopify's standard terms forbid it (the risk is his). One request at a time over all of them, at least 15 seconds apart, at most 250 an hour and 6,000 a day; a shop that says no is never asked again; Amazon, Walmart, Target, eBay and Best Buy never this way. Prices stay in dollars, with their history, in tables of their own, never as Georgian prices; they are paired with Georgian products only by the owner's "Same", and used in landed cost (with the shop's weight when it gives one), product pages, search, From the USA and USA vs Georgia. It can hold about 8,000 shops, which come from files of shop addresses that the owner gives; it starts with 5.

On 2026-12-07 it held about 249,000 shop prices from 217 sites and about 890 second-hand ads. It never buys, sells or promises profit: it shows facts, and the owner decides.

## Reading order

| # | Guide | What it tells you |
|---|---|---|
| 1 | [Product](1-product.md) | Every screen, everyday use cases, what the app will never do, and a glossary of its words. The menu of 0.12 in section 3, the USA in 4.12, the dashboards and where their numbers come from in 4.13, the look in 4.14, the screens of 0.13 in 4.15, **US shops (0.14) in 4.16**; use cases 5.9 to 5.26. |
| 2 | [Business](2-business.md) | How collected prices could turn into money, how one deal is judged, and what is proven and what is not. Buying in the USA in section 3.7, what the dashboards are worth in 3.8, selling, learning and keeping count (0.13) in 3.9, **many small US shops, the owner's decision and its risk (0.14) in 3.10**. |
| 3 | [System design](3-system-design.md) | The parts, the tables, the key decisions and why, and safety, privacy and backups. The web app, its dashboards and the design system in section 2.5; the jobs, lanes and tables of 0.12 to 0.14 in 2.4 and 3.2 (**the US lane and the US tables of 0.14** among them); the Telegram token, receipts, server mode and the rules of US reading in 5.3 to 5.5 and 6. |
| 4 | [Technical flow](4-technical-flow.md) | Step by step through the code: a page of a shop becomes a price, a verdict, a message and a backup; (section 15) a line of "What to look for in the USA" becomes an offer, a landed price and an idea; (section 16) a price period becomes a change, an index and a chart; (section 17, 0.13) a disappearance becomes a verdict, an idea a mark and a result, an alert a phone message, a purchase a line of the books and an ad; and (**section 18, 0.14**) a host of the owner's file becomes a kept US shop, its page a dollar price, and that price a line on a product page. |

Read them in this order the first time. Each one links to the others where a topic continues.

```mermaid
flowchart LR
    R[Reading of shops<br/>and boards] --> H[(Price history)]
    H --> V[Verdicts, ideas,<br/>budget]
    H --> J["Jobs Changes and<br/>KindIndex (0.12)"]
    J --> D["Dashboards (0.12)"]
    V --> S[Screens]
    D --> S
    US["eBay, Best Buy<br/>(0.11, your keys)"] --> L[Landed cost] --> S
    USS["US Shopify shops<br/>(0.14, your decision,<br/>one at a time)"] --> UP[("US prices in dollars,<br/>kept apart")]
    UP -->|"your Same"| L
    R --> G["Disappearances<br/>(0.13)"] --> S
    V --> M["Marks, judged after<br/>7, 30, 90 days (0.13)"] --> S
    S --> B["Books, Help me sell<br/>(0.13)"]
    V --> T["Telegram, your own bot<br/>(0.13, optional)"]
```

## Where to find more

These are the detailed documents. The guides link to them instead of copying them.

| Document | What is in it |
|---|---|
| [OVERVIEW.md](../OVERVIEW.md) | The whole project in four minutes, and what each version added. |
| [HANDOFF.md](../HANDOFF.md) | Current state, how to upgrade and go back, what was checked and what is not proven, the keys you must get. |
| [DESIGN.md](../../DESIGN.md) | The design system of 0.12: colours, type, layout, components, charts, wording. |
| [PRODUCT.md](../PRODUCT.md) | The product spec, and the rules for second-hand deals. |
| [PRODUCT_SHOPS.md](../PRODUCT_SHOPS.md) | The product spec for shops: verdicts, words, screens. |
| [TECHNICAL.md](../TECHNICAL.md) | Technical design of the second-hand side: collecting, worker, valuation, API. |
| [TECHNICAL_SHOPS.md](../TECHNICAL_SHOPS.md) | Technical design of the shops, and what each version built (sections 21 to 28, and 30 for 0.12). |
| [PLAN_0.8.md](../PLAN_0.8.md) | Version 0.8: buy to resell, the calculator, season. |
| [PLAN_MARKET.md](../PLAN_MARKET.md) | All shops of Georgia: load, size, speed, niches. |
| [PLAN_0.9.md](../PLAN_0.9.md) | Version 0.9: spend my budget, second-hand price, hold or sell, the money brief. |
| [PLAN_0.10.md](../PLAN_0.10.md) | Version 0.10: data gathering, update now, data health, same product in several shops. |
| [PLAN_0.11.md](../PLAN_0.11.md) | Version 0.11: the USA market, landed cost, buy in the USA and sell in Georgia; what was built differently in section 19. |
| [PLAN_0.12.md](../PLAN_0.12.md) | Version 0.12: easier screens, the menu, Home, the six dashboards; what was built differently in section 20. |
| [PLAN_0.13.md](../PLAN_0.13.md) | Version 0.13: disappeared goods, how ideas did, phone messages, books, help me sell, timing, server mode; what was built differently at its end. |
| [PLAN_0.14.md](../PLAN_0.14.md) | Version 0.14: US Shopify shops, the owner's decision, the reading rules in numbers, the list of shops, pairs and screens; what was built differently in sections 16 to 19. |
| [SERVER.md](../SERVER.md) | Server mode of 0.13 in short: what it is, the guard, the package, what was checked. |
| [research/georgia-seller-rules.md](../research/georgia-seller-rules.md), [research/reading-check-2026-12-08.md](../research/reading-check-2026-12-08.md) | The official rules behind the limit notes of the books, each with its article and day; the reading check behind the reading fixes of 0.13. |
| [research/ui-audit-0.11.md](../research/ui-audit-0.11.md) | The audit of the screens of 0.11 and the task test that 0.12 answers. |
| [research/usa-sources.md](../research/usa-sources.md), [research/usa-import-costs.md](../research/usa-import-costs.md) | The 34 US sources and why only two are used; the cost rules from a US shop to Tbilisi, each with its source and day. |
| [research/usa-readable-sources.md](../research/usa-readable-sources.md) | The US shop research of 2026-12-11: the 8 US shops whose own terms allow reading, and the Shopify facts behind 0.14. |
| [README](../../README.md) | How to run, stop, restore a copy and develop. |
| [server.md](server.md) | **0.13**: running the app on a server you rent yourself, later and only if you want: server mode, login, backups, HTTPS, costs, a checklist. Nothing is rented or deployed. |

The guides describe 0.13 as it runs and 0.14 as it is in the working folder, which waits for the owner's upgrade ([HANDOFF, Upgrade to 0.14](../HANDOFF.md#upgrade-to-014)).
