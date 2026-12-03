# Product review (2026-12-03)

Three reviews of the running app: as a customer (C), as a reseller (R) and technical (T). 66 gaps, many of them the same from three sides. Merged here, with one decision each. How it will work: `PRODUCT.md` v0.5. Formulas and API: `TECHNICAL.md`.

**Status of the decisions**: "Base" = data, contract and shared code exist. "Plan" = written down, to be built. Nothing here is visible in the app yet.

## What we checked ourselves

| Claim | Result |
|---|---|
| 85 of 239 listings are "Worth buying", up to +748,694 GEL | True, read from the database. All 85 have confidence "low", none has costs |
| The maximum to pay is above the asking price in all 85 | True. It was the price without any profit |
| Goods (chairs, wheels) never get advice | True. The category was switched off for valuation in code |
| Deleting a watched product deletes its deals | True, by foreign key |
| Comparing by height of the building makes flats fairer (T4) | **Not true on our data.** Tried on 196 different flats: the typical error stayed 17-19% and the worst quarter 30-37%. First floor, small houses and project ads do matter and are separated |
| ss.ge is the only live source | No longer. It limited us at 00:24 on 2026-12-03. All five marketplaces are stopped |

## Gaps that block the main idea

All are real and all are solved in the plan. Only T4 gets another solution than the one proposed.

| Gap | From | Decision | Status |
|---|---|---|---|
| Absurd profits shown as advice, most of them noise | C1 R1 R2 R4 R8 T2 | "Good deal" only when cheap **and** proven: 12 or more similar ones, not too different, at least medium confidence, no important fact missing, 10% must stay. Resale from the cheaper quarter. Unproven is "cheap, check it first" without profit | Base, plan 7.2, 7.3 |
| Suspiciously cheap items are the top ideas and have a full plan | C9 R3 R15 | Warning from 30% below instead of 50%, for goods and cars with costs up to 45% (see P1 below). Then no amounts, and always last in "check first" | Base (setting), plan 7.3 |
| Biggest mistakes rank first | T3 R13 | Order by believable return, speed and certainty. Ties by number of similar ones. Never by GEL | Plan 7.3, 7.7 |
| Two different maximums, above the asking price | C2 R7 | One maximum everywhere, never above the asking price, 10% margin included | Plan 7.3 |
| Profit while costs are unknown, no repair per m² | R9 C17 | No profit before costs. "Room for your costs and profit" instead. Costs per m², costs for one item, dialog where they matter, names without amounts | Base, plan 7.3, 9 |
| Project ads, first floors and small houses mixed with ordinary flats | R5 R6 | Ads without a floor are not compared. First floor and buildings up to 3 floors have their own groups | Plan 7.1 |
| Flats of different buildings compared | T4 | Height bands refused (see above). Unknown condition means never more than "check first" | Plan 7.3 |
| The market price differs between pages and contradicts the advice | C10 | One way to calculate. Homes per m² on product and price pages, as a range, with how many are from neighbouring sizes | Base, plan 7.2, 7.6 |
| Listings not seen for weeks are offered as "now" | T5 | Good deals only when seen in the last 3 days | Plan 7.4 |
| No way to choose a product | C3 T7 | Search, category tree, one page per product, "Watch this" | Base, plan 7.5, 7.6 |
| Dead ends for iPhone, Prius, wheels, chair, and green ticks for progress that does not exist | C4 C5 | One shared empty page with the true reason and what works now | Base (reasons in the API), plan 7.6, 9 |
| Only four kinds of product, goods never valued | C6 R10 T6 | Category tree as data, slow rotation over all categories with visible coverage, careful grouping by brand, model, size and number of pieces, "not enough alike" otherwise | Base, plan 4.11, 4.12, 7.1 |
| "Budget 5,000" gives "try a higher one" | C7 R18 | Say the lowest price we know and which kinds we can see. Discovery over all kinds with budget, city and size. Costs or 10% count in the budget | Base, plan 7.7 |
| "I found something myself" | C8 | Check a price, paste a link or number of a stored listing, own prices from 5 on | Base, plan 7.5, 7.8 |
| The only live source is stopped, and nothing says what next | T1 | Two kinds of stop (refused, limited) with their reason and a date from which trying again makes sense. Nothing continues by itself. 10 and 30 pages a day. The app stays useful without live data | Base, plan 4.1 |
| Every reading recalculates the whole category (95 s and 3 GB at 300,000) | T8 | Recalculate only the touched families, in batches | Plan 7 |
| 35,000 deals and alerts from one broad target | T9 | First look records and sends nothing. One alert per item. Only sure and not suspicious ones count as "below normal". Paging in SQL is in Later, because the number of deals falls | Base, plan 7.10 |

## Gaps that hurt

| Gap | From | Decision |
|---|---|---|
| "Tell me when" needs a form and a rule, and the new rule list is empty | C11 | "Watch this" with the rule "good deals". New finds are counted in the menu |
| Words nobody knows, English in the Georgian app, English alerts | C12 C13 T17 | Word list in `PRODUCT.md` 4. Alerts as data (code, reasons), Telegram in the chosen language, errors translated by field |
| Search needs the exact title | C14 | Words in any order, Georgian or Latin letters, also place, make and size |
| The answer comes late, above all on a phone | C15 | Answer first, 5 rows and "Show all", one muted line for stopped sites |
| Ideas, Deals and Explore answer the same question | C16 | Five menu entries: Good deals, Check a price, Prices, My purchases, Settings |
| One-row tables, day counters that never end | C18 R16 R17 | Tables only from two places on. No counter where a sale cannot be noticed. A hint from the age of other ads: Later |
| A home buyer asks "is it fair?" and gets a resale profit | C19 | The first line is the position against similar ones. The resale plan is below |
| The same flat two to four times | C20 R11 | One item by place, rooms, area and floor with a price within 10%. Shown once with a count, counted once |
| An ad from 2022 is "new" | R12 | Posted date shown. Over 90 days: no deal or alert, except after a price drop |
| The first offer is always 5% lower | R14 | 5, 10 or 15% by age and price drops, with the reason |
| Alerts repeat the same overconfidence | R19 | Same rules as the deals. The default signal is "good deal" |
| Cars and phones will repeat the mistakes | R20 | Mileage within 30%, unknown mileage is a doubt, broken items and boxes are left out |
| The home page needs 5 s at 500,000 listings | T10 | Best ones chosen in SQL, index exists, target 300 ms at 200,000 |
| Deleting a rule during an evaluation loses it. Deals die with their target | T11 T12 | Hide instead of delete. History is protected by the database |
| Advice and changes of a listing are overwritten | T12 | Versions of listings and advice history, append-only |
| No backup | T13 | Daily and before a database upgrade. Upgrade tested on a restored copy |
| One job at a time for everything | T14 | Later. A live check interrupts background reading, which solves the part a customer feels |
| Stopped sites eat the page budget | T15 | Divided by usable sites only |
| Typing "toy" creates a filter that matches nothing | T16 | Only known values are added when the field is left |
| Missing tests | T18 | Random prices, one absurd price, deletion during evaluation, the real worker, upgrade (the last one exists) |

## Small ones

| Gap | From | Decision |
|---|---|---|
| A purchase can be added twice, "0 days to sell" | C21 | The listing shows its purchase. No average from one same-day sale. "Saved" mark: Later |
| What to check before buying | C22 | Checklist per kind, with the customer's ticks |
| Trend mixes the market and the exchange rate | R21 | Homes in USD per m² |
| Selling costs of the wrong site | R22 | Costs of the site suggested for selling |
| Status counts on every screen | T19 | Index exists, asked every 15 s. Not cached: it matters from some 100,000 listings on (about 0.5 s at 200,000 listings and 1,000,000 snapshots) and is in Later |
| Empty price rows every day | T20 | A row when there is a price, and once when it is lost |
| Accessibility | T21 | Contrast of borders, size of buttons, headings, texts instead of hover hints. A full check with a screen reader: Later |
| Unknown `source` gives an error 500 | T22 | 400 |

## Second review: the plan itself (2026-12-03)

An independent reviewer checked the plan before it is built and found 9 problems. All 9 are real. For P1 and P4 we chose another solution than the proposed one.

| Problem | What we checked | Decision | Status |
|---|---|---|---|
| **P1** Honest costs make "good deal" impossible | Calculated again: with costs of 10% and a spread of 0.20 a good deal starts at 30.9% below, but from 30% on everything was "suspicious" | The suspicious limit stays 5 points behind the price where a good deal starts, at most 45%. Property keeps 30%. The proposed "1.5 to 2 times the spread" was tried on random prices: it calls 6-9% of pure noise in wide groups a good deal, more than the 5% we promise | Plan 7.3, two worked examples, tests named |
| **P2** One watched product uses up the day after midnight, so the whole market is never read | True with the old shares | Each way has its own quota, focus pages are spread over the day, unused pages go to the whole market at 23:00 | **Code and tests** (`DailyPages`, usage per kind), plan 4.1 and 5 |
| **P3** Home cannot show the cheap ones to check, and the list is empty 3 days after a stop | True: no list in `DiscoverDto` | Own list of 5, also older ones with their date. The 3 days stay for good deals | **Contract**, plan 7.4, 7.7 |
| **P4** No normal price for "Vake 2 rooms" or "Prius 2015-2018" | True: these 52 flats are 2 families and 7 groups | The price of the **largest single group**, with its name, and all others below it. The proposed largest family at 70% would still mix years, and one maximum for 2015 to 2018 is too high for 2015 | **Contract**, plan 7.6 |
| **P5** The tile "Vehicles" finds no car | True for 4 tiles | They show what is inside and what is worth buying there. Watching, checking and filters need one kind of product | **Code and tests** (`IsMixed`, check in the API), plan 7.6 |
| **P6** "prius", "toyota", "iphone 13" find nothing | True, also with the 168 makes we know | Search understands makes, places, years, rooms and well-known names in both alphabets, also in an empty database | **Code and tests** (`SearchChoices`), plan 7.5 |
| **P7** Watching flats on ss.ge never gives a message | True, also for goods without a model | The default rule also tells about cheap ones to check, when the only doubt is something the site or the kind never says | Plan 7.10 |
| **P8** A number of new finds without a list, that never goes down | True | Screen `/new`, opening it makes them seen | **Contract**, plan 7.10, 9 |
| **P9** Four unclear points | True. And one more: an old target for flats was not found again, because it has the filter "type = flat" and the new choice has not | One sentence each. Old targets get their node, and a choice is always written in one way | **Code and tests** (`Follows.Normalize`, seeder), plan 4.13, 7.7 |

Found on the way: the estimate of days for the whole market counted the newest page as progress, and an interval of one hour was promised where a site allows 3 looks a day. Both are corrected.

## Third review: the plan before three parts are built in parallel (2026-12-03)

Nine problems, each checked in the code and the data first. All are real. Two got a wider solution than the proposed one.

| Problem | What we checked | Decision | Status |
|---|---|---|---|
| **Q1** A place in the category tree does not lead to a category of a site. Laptops would read phones, chairs all of mymarket, tires car parts | True: `WithDefaults`, the sites rule of 4.12, and myhome had no entry in the tree | One rule for everything that reads: the sites of the **kind**, and there only site categories at or below the place. None known: the site is not asked, and the page says so. The list of mymarket is loaded at once when the site is continued, otherwise only phones could be read for up to a week | **Code and tests** (`CategoryTree.SourceCodes`, `ToRead`, myhome in the tree), plan 4.7-4.13 |
| **Q2** Coverage needed by two parts, written by none. "Last read" empty for the stored flats | True | One calculation in Core. Last read = the newest successful reading of any kind | **Code and tests** (`CategoryCoverage`), plan 4.12 |
| **Q3** New costs would change nothing until the next day | True for the text: no listing has changed | `RecomputeAsync(category, everything, ct)` | **Contract and worker with a test**, plan 7 |
| **Q4** A phone case stored as electronics in a place for goods is counted and never found | True: the connector knows two main categories, the tree divides differently | The kind follows the place, also at later sightings | Plan 4.11, tests named |
| **Q5** The other kinds on a product page have no reason and no number | True | `listingCount` and `notEnoughReason` in `MarketGroupDto` | **Contract**, also filled in today's `/market/groups`. Plan 7.6 |
| **Q6** Five own chair prices give "cannot be compared" | True: without brand and model there is no group | The customer's own choice counts as alike, for the same place and condition, with low confidence. Known brands also come from the tree | Plan 7.1, 7.8 |
| **Q7** The new app opens with 6 finds of the old rules | True: 6 new and 1 seen in `ge_deals` | Proposed was "seen", but then `/new` shows them for 7 days. They become `Dismissed`: stored, not shown. Also, the first evaluation with the new rules is silent for existing targets. The migration had switched that off | **Migration and test** |
| **Q8** Some search words of real customers | All five tried, true | Data and two small rules: names of two words ("land cruiser"), the ending "-ზე" | **Code and tests** |
| **Q9** A flat cannot be proven by entering its status. "Run now" has no parameter | True | Sentence corrected, `atOnce` in the interface | **Contract**, plan 4.1, 7.8 |

Found on the way: a complete sweep of one category of goods would have marked all other goods of the site as missing, because it only looked at the kind. It must look at the place (plan 4.9, test named).

## Fourth review: the plan once more (2026-12-03)

Six problems, each checked in the code and the data first. All are real. Where we chose another solution than the proposed one, the reason is here.

| Problem | What we checked | Decision | Status |
|---|---|---|---|
| **S1** Cheap land, shops and hotels would become "good deals" with a profit | True: the doubt was defined for homes only, and our connectors read no permitted use and no state | They always have the doubt. Proposed for shops and hotels was "when the building status is unknown", but "new building" does not say if a shop is a bare frame | Plan 7.3, 7.10, tests named |
| **S2** A product page without good deals shows no listing at all | True: `cheapest` was filled only when nothing could be judged | Third list "other offers", always filled, 20 like the other lists. Renamed to `others`, because it is not ordered by price | **Contract**, plan 7.6, 7.7, 9 |
| **S3** The new app would open with the 85 old "good deals", and with `-NoCollect` keep them | True on a restored copy | Proposed was "not enough data" in the old rows. That is another wrong statement, and with `-NoCollect` it would stay. The migration empties the calculated table (the advice is in the history) and takes the listings out of the old groups, and the app calculates before it opens | **Migration and test**, tried on a copy. First calculation: plan 5 |
| **S4** "Check a price" cannot tell one tire from four, or a flat in a small house from others | True: both are used in the comparison and were not in the form | Both are in the form. Proposed was a filled-in "1" for tires: whoever overlooks it gets a wrong answer for a set, so there the customer must choose | Plan 7.1, 7.8, 9 |
| **S5** Costs "for all" reach very different things | True: one profile for all property and one for all goods | A saved cost per m² never counts for land. "Only for this one" is preselected everywhere, and the other choice names what it changes | Plan 7.3, 9 |
| **S6** `judgedCount` has two meanings | True | Items with a normal price to compare with. `listingCount` counts items too | **Contract**, plan 7.6 |

Found on the way:
- The field `quantity` of mymarket is not the number of pieces for the price: the recorded answer has 20 next to the price of one phone. Pieces are read from the title, and a missing number is 1, except for tires and rims.
- Seven alerts of the old rules would have been shown in Settings with their old text and amounts. They stay stored and are not listed.
- The upgrade test passed only together with other tests of its class. Corrected.

## Fifth review: the running app, round 1 (2026-12-03)

Reviewers used the app with the stored listings. Each point was checked in the code and in `ge_deals` first.

| Problem | Decision |
|---|---|
| **Cheap half of a mixed kind was called 26-44% below** (4-room flats in Vake, 130-169 m²) | The spread limit also holds together with the judged listing, and when the kind has no normal price, none of its listings gets a verdict from it. All 14 say "prices too different" now |
| **Flats of 180 and 230 m² compared with 130-156 m²** | A neighbour counts only within 20% of the area. Proposed was 30%: with that the flat of 180 m² still had a wrong answer. The price is fewer answers: 35 flats more say "too few" |
| **No most to pay for a normal price** | It is shown, "to sell it again", without a first offer. "We cannot say" stays for weak data only. Costs that make it uninteresting are named as the reason |
| Stopped sites were hidden because one small site still works | One sentence under the tiles, and "Its sites do not let us read them". The sentence names only kinds whose place on the site we knew: cars, car parts and real estate today. All kinds of a refused site would be 44 names |
| The amount stood before the doubt | One sentence with the condition, in the app and in Telegram texts. Land has its own |
| Services, rentals and ads without a price between the goods | Corrected where they are read, and once for the stored ones (5 ads). "No price" instead of "not alike". The common reason stands once, and the page says how many have a price |
| Telegram promised while it is not connected | The place says so, with a link. The choice itself is kept |
| Repair per m² entered as a total | Unit in the field and the amount for the area below it. The counted costs are listed for every verdict |
| New and used phones and parts: right, but not tested | Tests |
| Numbers on the home page, exact names in search, dates of purchases, addresses with a phone number or a zero character, a site that stops while a request waits | Done. The side bar still counts every ad that was collected, because it describes the collection |
| `/status` is not cached | Not built, the text above was wrong and is corrected |
| Points of earlier reviews that were open: land and shops as good deals, other offers, old rows after the upgrade, pieces and floors, cost per m² for land, details not said, words for broken things, the lost click at own prices | Were solved in the code already, each with a test |

## Ideas

**Taken**: the four-step path (home, product, listing, check a price), kinds of product ranked by opportunity, strict bar with three answers, price as a range, "what we can see" page, age and drops as reasons for the offer, checklists, advice history, freshness on every list, wide and thin reading before deep reading.

**Later, with reasons**: see `PRODUCT.md`, section 14.

## What this review did not solve

- **There are no live listings.** Good advice for cars, phones, wheels and chairs needs a site that lets us read it. No design replaces that.
- With today's stored flats the new rules are expected to find **no good deal**, only flats to check. That is the honest result.
- The limits (10% margin, 30 to 45%, 12 similar ones) are our judgement. Real purchases must confirm them.
- **ss.ge with 10 pages a day** allows 3 looks a day for everything watched. That is not "tell me first". It is the price of staying welcome there.
