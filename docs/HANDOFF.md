# Handoff — 2026-12-03

## Current state
- **Version 0.5 is built, joined, tested and running** on http://127.0.0.1:5080 with the real database `ge_deals`. Plan: `PRODUCT.md` v0.5. Why: `PRODUCT_REVIEW.md`. How: `TECHNICAL.md`. How to run: `README.md`. Nothing is committed; the user has not asked for it.
- **Only gancxadebebi.ge (some goods) delivers listings, and few of them.** Six sites are stopped: myauto, mymarket, myparts, myhome and autopapa refused with a challenge page (403), ss.ge limits requests. So there are **no cars, phones, parts or new flats** until a site answers again. NBG rates work.
- **autopapa.ge refused the first request of the app** (2026-12-03, 06:42). The research requests of the same day were answered, so it was planned as the source for cars. The app stopped it at once and nobody asked again. In a new database it now starts as stopped.
- `ge_deals` holds 239 real flats in Vake and 85 ads of gancxadebebi.ge, 18 of them with a price. **The app calls none of them a good deal.** 9 flats are "cheap, check it first" (7 of them suspiciously cheap or not sure, so without an amount), because the condition and age of their buildings are unknown. 11 are "only at a lower price", 89 normal or expensive, 104 cannot be compared, 14 have no price, 12 cannot be grouped. No costs are set.
- Migrations `WholeMarket` and `GoodsAndServices` are applied. Rule version 3 since the first round of reviews of the running app (`PRODUCT_REVIEW.md`, fifth review). **Every further change needs a new migration.** Read the warning about `dotnet-ef` in `TECHNICAL.md`, section 11.
- Copies: `ge-deal-tools/backups/before-product-review` (project and database before this work), `backups/daily/before-update-2026-12-03-064155.dump` (directly before the upgrade), `before-update-2026-12-03-090006.dump` (before `GoodsAndServices`), one a day from now on. `backups/before-price-repair-2026-12-03` is from directly before the 17 rows were put back. `backups/accidental-upgrade-2026-12-03` is from a mistake that was taken back and can be deleted.

## Checked on 2026-12-03
| Check | Result |
|---|---|
| Tests | 1,033 .NET (424 valuation, 196 collectors, 413 API) and 2,797 web tests pass, lint and builds too |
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

## ss.ge limited us (2026-12-03, about 00:24)
After a few dozen pages ss.ge answered with `rateLimited=true` and no listings, and the app stopped it. So **no marketplace delivers data at the moment.** For all work from now on:
- Treat ss.ge like the other refused sites: no requests and no resume by an agent, also where a task text allows a few. Only the user resumes a source.
- A daily limit of 300 pages is too much for ss.ge. Its default becomes 10 pages per day with at least 60 seconds between requests, and a stop after the first sign of limiting. Other sources start low too (30 pages per day) until several days without refusal. The limits are visible in Sources, and raising them warns about this.
- Checks that need live listings use a source that is permitted and not stopped. If there is none, say so in the report. Never use invented data in `ge_deals` instead.
- The app must be useful and honest in this state: stored flats with their date, "Check a deal", own comparable prices, evidence and checklists.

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
  | Geostat, residential property price index (Tbilisi, new dwellings only, quarterly) | Are prices rising or falling | Automatic, if the statistics database (pc-axis.geostat.ge) or the published files can be read. Say that it covers new dwellings in Tbilisi only |
  | NBG | Exchange rates (already used) | Automatic |
  | NHTSA vPIC and recalls (US government, free) | What a US-market car really is (year, engine, body) against what the ad says, and recalls for the model | Automatic. Send only the first 11 characters of a VIN, never the serial part. Recalls are for the model and year, not for this one car |
  | Public Registry (napr.gov.ge, maps.gov.ge, nsdi.gov.ge) | Registered area, mortgage, seizure, shared ownership, plot borders | **Link and checklist only.** Records contain owners' names: the app never reads or stores them. The customer looks and ticks the result: "no mortgage", "area matches" |
  | Tbilisi land use plan and city map | What may be built on a plot (potential) | Link and checklist, or open map layers if they are officially published for reuse |
  | Car checks in Georgia (police, technical inspection, customs on rs.ge) | Fines, inspection, customs status | Link and checklist. No automated use of forms, logins or captchas |
  | OpenStreetMap data | Distance to metro, schools, parks for a district | Only within its usage rules and with attribution, from a downloaded extract or at district level |
  | State auctions (eauction.ge, state property agency) | Another place to buy cars, goods, land | Check if it is active and may be read. It is a source of offers, not a market price |

  **Potential** for land and houses: show only what facts support (plot size, permitted use when the customer confirmed it, price per m2 against similar ones, price trend). No promises about future value.
  **Checklist before you pay** per category (car, flat, land, phone, other goods), with links to the official pages. The customer's ticks are stored with the deal, without names or document numbers.

## Not working or not proven
- **The main idea is built but cannot be shown with real data yet**: no good deal was ever found by the new rules on real listings, because no permitted source has enough of them. The tests show it with made-up answers.
- **The connectors of myauto, mymarket, myparts, myhome and autopapa never read a real answer inside the app.** Those for autopapa were built from real pages. Fields marked (unverified) in `TECHNICAL.md` are open.
- The live check was tested with replaced answers only, never against a real site.
- gancxadebebi.ge was read by 8 short jobs on one morning (2026-12-03) and never refused. How it behaves for days is unknown, and most of its ads have no price or are old (`research/new-sources.md`).
- Wheels, tires, chairs, phones and parts have no permitted source with usable prices. For them the app offers "Check a price" with own prices.
- Evidence: rates work. Geostat has no reader yet and the recalls of NHTSA answered 403 and are not built, both are shown as "not checked".
- Resale time and trends need 14 days of history.
- Telegram is not connected and no message was ever sent.
- Not checked: running unattended for 7 days, a price change or a removal on live data.
- Small: a live check that was given up at a start without reading says only "failed". The answer 409 has one text for "no site can be read" and "reading is switched off".

## Next steps
1. **The user decides about the stopped sites** (Settings, Sites, "Continue reading"). If a site refuses again, it stops again. Do not work around a refusal. Asking a site for permission or an official data feed is the only other way to its data. When one answers, compare its first listings with the site and settle the (unverified) fields.
2. The user enters costs and minimum profit (My purchases). Until then the app names what to pay, but no profit.
3. Let the app run for at least 7 days, then look at refusals, removed ads and the first trends.
4. Optional: Telegram keys in the secrets file (`README.md`).
5. Commit when the user asks.

## Rules that stay
- No login, cookies or tokens on any site. At least 3 seconds between requests to a site. 401, 403, 429 or a challenge page stops the site.
- No seller personal data anywhere. Never print the connection string.
- ss.ge is a real estate source only.
