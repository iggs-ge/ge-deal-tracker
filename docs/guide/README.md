# GE Deal Tracker: the guide

A guide for a reader who did not build the app. It covers version 0.10, which has run on this PC since the upgrade of 2026-12-07. Numbers in the guides were read from the running app on that day and are rounded.

## What the app is

GE Deal Tracker is a personal web app for one person in Georgia. It runs only on this PC, at `http://127.0.0.1:5080`, with no login and no cloud.

- It reads the prices of Georgian shops and second-hand boards slowly every day, within each site's rules and limits.
- It keeps every price with the days it was seen. Georgian sites overwrite their prices, so this history is the real asset. It began on 4 December 2026.
- From that history it answers plain questions: Is this a good price? Where is it cheaper? What could I buy now to sell later, and what must it sell for?

On 2026-12-07 it held about 249,000 shop prices from 217 sites and about 890 second-hand ads. It never buys, sells or promises profit: it shows facts, and the owner decides.

## Reading order

| # | Guide | What it tells you |
|---|---|---|
| 1 | [Product](1-product.md) | Every screen, everyday use cases, what the app will never do, and a glossary of its words. |
| 2 | [Business](2-business.md) | How collected prices could turn into money, how one deal is judged, and what is proven and what is not. |
| 3 | [System design](3-system-design.md) | The parts, the tables, the key decisions and why, and safety, privacy and backups. |
| 4 | [Technical flow](4-technical-flow.md) | Step by step through the code: a page of a shop becomes a price, a verdict, a message and a backup. |

Read them in this order the first time. Each one links to the others where a topic continues.

## Where to find more

These are the detailed documents. The guides link to them instead of copying them.

| Document | What is in it |
|---|---|
| [OVERVIEW.md](../OVERVIEW.md) | The whole project in four minutes, and what each version added. |
| [HANDOFF.md](../HANDOFF.md) | Current state, how to upgrade and go back, what was checked and what is not proven. |
| [PRODUCT.md](../PRODUCT.md) | The product spec, and the rules for second-hand deals. |
| [PRODUCT_SHOPS.md](../PRODUCT_SHOPS.md) | The product spec for shops: verdicts, words, screens. |
| [TECHNICAL.md](../TECHNICAL.md) | Technical design of the second-hand side: collecting, worker, valuation, API. |
| [TECHNICAL_SHOPS.md](../TECHNICAL_SHOPS.md) | Technical design of the shops, and what each version built (sections 21 to 28). |
| [PLAN_0.8.md](../PLAN_0.8.md) | Version 0.8: buy to resell, the calculator, season. |
| [PLAN_MARKET.md](../PLAN_MARKET.md) | All shops of Georgia: load, size, speed, niches. |
| [PLAN_0.9.md](../PLAN_0.9.md) | Version 0.9: spend my budget, second-hand price, hold or sell, the money brief. |
| [PLAN_0.10.md](../PLAN_0.10.md) | Version 0.10: data gathering, update now, data health, same product in several shops. |
| [README](../../README.md) | How to run, stop, restore a copy and develop. |

The guides describe 0.10, which runs since 2026-12-07.
