# GE Deal Tracker: the guide

A guide for a reader who did not build the app. It covers version 0.10, which ran on this PC from 2026-12-07; version 0.11, the USA market, which ran from the upgrade of 2026-12-08 until the PC restarted on 2026-12-09 (with the USA off and no key); and version 0.12, easier screens and dashboards, which is built in the working folder but **not running yet** (written on 2026-12-09). Parts of 0.11 and 0.12 are marked so. Numbers of real data were read from the running app on 2026-12-07 or 2026-12-08 and are rounded. No US source was ever asked with a key, so every dollar price in the guides is made up and says so; the dashboards of 0.12 were only tried with made-up data.

## What the app is

GE Deal Tracker is a personal web app for one person in Georgia. It runs only on this PC, at `http://127.0.0.1:5080`, with no login and no cloud.

- It reads the prices of Georgian shops and second-hand boards slowly every day, within each site's rules and limits.
- It keeps every price with the days it was seen. Georgian sites overwrite their prices, so this history is the real asset. It began on 4 December 2026.
- From that history it answers plain questions: Is this a good price? Where is it cheaper? What could I buy now to sell later, and what must it sell for?
- **0.11** adds the USA: offers of eBay and Best Buy, through their official APIs and with the owner's own keys, each shown also as a **landed price in lari in Tbilisi** (item, US tax and shipping, forwarder, Georgian duty, VAT and fees, at the National Bank rate). Then: is it cheaper to bring it from the USA than to buy it here?
- **0.12** makes it easier to use and adds **Dashboards**: a menu of daily places (Home, Shops, Dashboards, Resell, My list), a Home that starts with four tiles, and six views with charts: product prices over time, the biggest changes of the market, a weekly price index per kind, my money, data health, and USA vs Georgia. It removes no ability; old addresses lead to the new places.

On 2026-12-07 it held about 249,000 shop prices from 217 sites and about 890 second-hand ads. It never buys, sells or promises profit: it shows facts, and the owner decides.

## Reading order

| # | Guide | What it tells you |
|---|---|---|
| 1 | [Product](1-product.md) | Every screen, everyday use cases, what the app will never do, and a glossary of its words. The menu of 0.12 in section 3, the USA in 4.12, the dashboards and where their numbers come from in 4.13, the look in 4.14; use cases 5.9 to 5.15. |
| 2 | [Business](2-business.md) | How collected prices could turn into money, how one deal is judged, and what is proven and what is not. Buying in the USA in section 3.7, what the dashboards are worth in 3.8. |
| 3 | [System design](3-system-design.md) | The parts, the tables, the key decisions and why, and safety, privacy and backups. The web app, its dashboards and the design system in section 2.5; the two jobs and two tables of 0.12 in 2.4 and 3.2. |
| 4 | [Technical flow](4-technical-flow.md) | Step by step through the code: a page of a shop becomes a price, a verdict, a message and a backup; (section 15) a line of "What to look for in the USA" becomes an offer, a landed price and an idea; and (section 16) a price period becomes a change, an index and a chart. |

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
| [research/ui-audit-0.11.md](../research/ui-audit-0.11.md) | The audit of the screens of 0.11 and the task test that 0.12 answers. |
| [research/usa-sources.md](../research/usa-sources.md), [research/usa-import-costs.md](../research/usa-import-costs.md) | The 34 US sources and why only two are used; the cost rules from a US shop to Tbilisi, each with its source and day. |
| [README](../../README.md) | How to run, stop, restore a copy and develop. |

The guides describe 0.12 as it is in the working folder, which waits for the owner's upgrade ([HANDOFF, Upgrade to 0.12](../HANDOFF.md#upgrade-to-012)).
