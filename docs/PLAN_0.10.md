# Version 0.10: data gathering in Georgia

> Plan of 2026-12-06. **Built on 2026-12-06 and 2026-12-07 in the working folder, not running.** What was built differently: [section 18](#18-what-was-built-differently) in short, the details at the end of each part (4.7, 5.6, 6.6, 7.7, 8.7, 9.6) and in section 17, the files and tests in [TECHNICAL_SHOPS.md, section 28](TECHNICAL_SHOPS.md#28-version-010). Checks and the upgrade: [HANDOFF.md](HANDOFF.md#what-changed-in-010). It goes on from [PLAN_0.9.md](PLAN_0.9.md), [PLAN_0.8.md](PLAN_0.8.md) and [PLAN_MARKET.md](PLAN_MARKET.md); where they differ, this plan decides for the parts that it names.
> Numbers called "measured" were read on 2026-12-06 between 15:00 and 15:45 (+04) with GET requests to the app on port 5080 (it answers `/api/resell/budget`, so it runs 0.9) and with read-only `psql` sessions (`default_transaction_read_only=on`). Reading went on meanwhile, so counts can move by 1 to 3%. Numbers marked "audit" come from the data audit of the same day and were not counted again here. No website was asked for this plan.
> The work is done in the working folder only. The running app is not stopped, not rebuilt, and its database `ge_deals` is not written to.

## 1. In short

The owner said: "lets stay in georgia for now and focus on data gathering, source of our app will be our own db but with flexibility for real update. for now it is in this pc but dont worry we will move on next stage later not right now".

So 0.10 adds no new site abroad, no import cost, no cloud, no server and no account. It makes **our own database** more complete, more correct and fresher, keeps its history safe, and lets the owner ask for **a fresh read now** where it matters. Every answer still comes from the database, with its age.

Six things, in this order:

1. **Broken sites back** (`SITES`): follow a site's own redirects, ask the owner about a robots.txt that is a web page, and fix the readers of the sites whose pages changed. Zoommer, iSpace, Mydepo, IPtech and GN come back.
2. **Wrong data put right** (`RIGHT`): used phones stored as new (82 at Breezy, 17 at gadget.ge with "Battery … Cycle" in the title), prices that are clearly from a wrong field, shop "old prices" that are not believable, duplicates from two reading paths, and second-hand ads that look current but are not.
3. **The product before its accessories** (`KINDS`): hubs, cases, SSDs and earbuds leave the kinds of laptops, phones and consoles; the title wins over the site's category when they clearly disagree (a Nutella cake is no plant); search shows the product first.
4. **Update now** (`NOW`): a fresh read of one product, one search or one site, within the daily pages and the pause of each site. First an estimate, then the answer from the database with "seen 2 minutes ago".
5. **Data health** (`HEALTH`): one daily view of how complete and fresh the data is, per site and for the whole database, with one clear action for each site that needs the owner; a checked restore of the backups and an optional second copy; and a port setting, so that a test copy can run beside the real app.
6. **The same product in several shops** (`SAME`): model keys for phones, tablets, watches and consoles, and a "Same product?" list where the owner confirms pairs with one click.

**What it cannot do, and says so.** Our own price history began on 2026-12-04. 90% of the goods were seen on one day only (audit), and 18 prices changed so far. "Usual price" can be judged from about 2026-12-18 (shops) and 2026-12-16 (second-hand); stock falls from 2026-12-19. 0.10 changes none of that: it only makes sure that the history that grows from now on is wider and has fewer holes.

## 2. What the data carries today

| Fact | What it means for 0.10 |
|---|---|
| 275 sources: health ok 200, error 22, blocked 11, warning 6, neverRun 1, off 35. needsYou: readRules 23, pageChanged 13, stopped 11, soldOut 6 (measured, `/api/sources`) | Of the 22 errors, 7 are redirects (zoommer, ispace, gn, mydepo, cosmetics, shop.glimtrex, iptech; ee.ge has them too, as a warning), 3 are "robots.txt: It is no list of rules" (littentree, ebuy, momitane), 1 is an internal error (handcraft), and 11 are pageChanged (2 more pageChanged sites are warnings). `SITES` |
| `SiteClient.SendAsync` follows a redirect only while a new shop is being looked at (`now.Look is not null`); otherwise `SiteAnswer.Page` throws "HTTP 301." A robots.txt that begins with `<` throws "It is no list of rules." (read in `SiteClient.cs`) | Both are mechanical, and the fix is in one class. `SITES` |
| zoommer's failing list is `mobilnye-telefony-c855` (a Russian slug, learned from links), while its row in `shop-sites.json` names `mobiluri-telefonebi-c855`; gn.ge fails on `посуда-и-аксессуары` with HTTP 308 | Probably learned Russian addresses that the site now sends to the Georgian one (unverified: no request was made). A moved list must join the list it moved to, so that one list is not read twice. `SITES` |
| Two shops have used goods stored as new. breezy: 82 items, all `New`, all with "used" in the title (measured: a title search for used, like new, refurbished, open box, მეორადი, ნახმარი over all current `New` items finds breezy only). `ShopConditions.Of` already knows these words; `BreezyConnector` did not use it, which 0.9 fixed for the next read. gadget.ge: 18 iPhones stored as `New` with a battery share and a cycle count in the title, "iPhone 15 Black 128GB Battery:92% Cycle:339" at 1,500 ₾, list `all`, no site category; 17 of them have a count above 0 (review of the plan, `/api/finds?q=iphone 15` and read-only `psql`). No word of `ShopConditions` finds them, so today they are the cheapest new iPhone 15 | One title rule (battery and cycles, 5.1) and a one-time repair of every item that `ShopConditions.Of` now reads as used but that is stored as new. `RIGHT` |
| **The 21,072 "items with a price but no price row" of the audit are all sold-out items** (measured: every one of them has `stock = SoldOut`, and 21,072 of the 21,074 sold-out items have no period). `ShopIngestor` writes no price period for a sold-out item on purpose ("nobody can buy for this price"). None of the 21,074 sold-out items has a day in `shop_stock` on which it was in stock (measured): they were sold out when we first saw them | Not a bug: nothing to repair. The product page must say when it was sold out instead of showing an empty history, and must not make "sold out when we first saw it" look like a recent sale. `RIGHT` |
| Prices 1,512 above 50 times and 1,525 below 1/50 of their kind's median (audit), e.g. pronet.ge 883,530 ₾ for a camera where its median is 390 ₾; milk at 0.67 ₾/l | A price band per kind, which marks "Check it first" and keeps the price out of "cheapest". `RIGHT` |
| 355 'laptops' are notebooks for school, SSDs or hubs, 298 'phones' are cases, holders and chargers (audit). terracom.ge files the hub under its category "ნოუთბუქის აქსესუარები" (laptop accessories), and it still lands in Laptops | Device kinds (`"device": true` in `shop-kinds.json`: phones, tablets, smart-watches, laptops, desktops, monitors, tvs, cameras, game-consoles) need a rule against accessories. `KINDS` |
| Default order of finds is `best` = `rank, rank_pct desc, price` (`FindService.OrderOf`); nearly everything is `TooEarly`, so it is the price, the cheapest first | Accessories that carry the product's name come first. `KINDS` |
| Daily pages at 15:09: of 229 shop sites that are on and not stopped, 34 had used all pages of the day, 104 some, 91 none. Shop items were last seen between 22:00 and 01:37 (audit): the round reads right after midnight | "Update now" in the afternoon finds pages on most sites, but not on all. A small reserve is needed. `NOW` |
| Only five readers have product pages (`ListOf`: own CS-Cart, Dressup, Topsport, Pricechek, Europroduct). The 240 sites of `shop-sites.json` (`ShopSystemConnector`) have none. `shop_items` keeps the list (`list_key`) but not the page | An update of one product reads the list page where it was last seen. That page must be stored from now on. `NOW` |
| Shop reading started 2026-12-04/05; 98.9% of items were seen in the last 2 days, 2,484 not for 2 days or more (audit). siteGoods is unreliable: 18 shops show more goods read than the site says it has (ee.ge 1,123 against 1) | Completeness shown to the owner must say when the site's own count cannot be trusted. `HEALTH` |
| Backups: daily `pg_dump`, 14 kept plus the first of each month, all on drive C: with the database; never restored by a test (`Backup.cs`) | The history cannot be read again. A checked restore and a second copy. `HEALTH` |
| `LocalOnly.Port = 5080` is a constant; `start.ps1`, `vite.config.ts` and the extension name 5080 | A test copy cannot run beside the real app. `HEALTH` |
| 2,175 products (1.0%) are in 2 or more shops (audit). `ModelKey` is made only from brand and maker code (`ShopIdentity.ModelKey`). `/api/finds?q=iphone 15`: every line has `modelKey: null` | Phones of different shops never meet. `SAME` |

## 3. Which features, and which were left out

The value counts for a complete, correct and fresh database. Each chosen feature reuses what is there; together they need one migration that only adds.

| Idea of the product owner | Value / effort | In 0.10? | Why |
|---|---|---|---|
| Repair the sites that fail on redirects and broken robots.txt | high / small | **Yes, `SITES`** | 11 sites, thousands of electronics goods, one class to change |
| Fix the 13 sites whose pages changed, catch layout changes early | high / middle | **Yes, in `SITES`**, the fixes and keeping the failing answer | The early warning exists already (`FewCards`: fewer than half of the last round). Each fix needs one look at the site (at most 20 requests, robots.txt first) |
| Mark used goods correctly everywhere | high / small | **Yes, in `RIGHT`**, one title rule and a one-time repair (about 99 rows) | The word rule exists; only the "Battery … Cycle" titles of gadget.ge need a new one (section 2) |
| Sanity checks on sizes, units and names | middle / small | **Yes, in `RIGHT`**, the price band per kind only | Pack detection and names that keep the flavour are left for later: few goods, no money at stake |
| Search order: the product before its accessories | high / middle | **Yes, `KINDS`** | The first thing the owner sees in every search |
| Correct kinds: the title wins, and a sorting list | high / middle | **Yes, in `KINDS`** | The same rule as above, and a list of the goods it moved |
| Update now for shops | high / middle | **Yes, `NOW`** | Asked for by the owner ("flexibility for real update") |
| Daily data quality report and actions for stopped sites | middle / middle | **Yes, `HEALTH`** | The owner must see how complete and fresh each answer is; 23 sites wait for him with no clear button |
| Checked restores and a second copy of the backups | middle / small | **Yes, in `HEALTH`** | The history is the main asset and cannot be read again |
| Configurable port | middle / small | **Yes, in `HEALTH`** | Lets a copy of the real data be tried beside the real app; built first, because the checks of every other part use it |
| Join the same product across shops | high / large | **Yes, `SAME`**, last | The core of buy now, sell later. Kept to device kinds and a confirm list; nothing is joined by a guess |
| Read the whole catalogue (larger pages, sitemaps) | high / middle | No, 0.11 | Woo sites already ask for 100 goods a page (`systems.woo` in `shop-sites.json`). Larger pages and sitemaps of the other systems must be checked site by site against robots.txt and terms. `HEALTH` first shows which of the 24 slow sites are worth it |
| Prioritise re-reading by change, interest and gaps | middle / middle | No | 18 price changes so far: a change rate per list cannot be measured before about two weeks. `NOW` covers the owner's interest now |
| Stock: sold out and back in stock for more sites | middle / middle | No, 0.11 | Stock falls can be judged from 2026-12-19 at the earliest. `HEALTH` shows the unknown-stock share per site, so the next version knows where to start |
| Remove duplicates within a shop and fold variants | middle / middle | Only the 26 twins from two reading paths, in `RIGHT` | The audit found that the other 6,875 same-title groups are mostly real variants with plain titles. A rule that merges them would lose goods |

Not changed in 0.10: no site is switched on by the app (the 23 readRules sites, the 11 Shopify sites of D1 and the 11 blocked ones stay as they are until the owner decides), the second-hand boards that refused us stay stopped, nothing is read abroad, and the extension stays on port 5080.

## 4. SITES: broken sites back

**Story.** "Zoommer is one of the largest electronics shops, and we have 28 of its goods. It is not a refusal: the site only moved its pages."

### 4.1 Redirects

For shop lists and product pages (`RunKind.Shop`), always, not only during a look:

| Answer | What the reader does |
|---|---|
| 301, 302, 307 or 308 to an `https` address of the same site (`RulesPage.SameHost`, so `www.` and without it count as one) | Checks robots.txt for the new path, asks it (the same pause, counted in the day's pages), and reads it. At most 3 redirects one after the other, else "Too many redirects." |
| The same, and it is 301 or 308 | The new path is stored on the list (`shop_lists.moved_to`, `moved_at`), and the next reads ask it directly: one request instead of two |
| The new path is the path of another list of the same site | The moved list is closed (`shop_lists.closed_on`, below); its goods keep their history and are read through the other list |
| The new path is the home page of the site (`/` or `/ka`, `/en`, `/ru` and nothing else) | The list is closed (`closed_on`). The site goes on with its other lists |
| Another site, or `http` | Not followed. The target is stored on the list as well (`shop_lists.moved_to`, `moved_at`), and the list is out of the round while its `moved_to` is on another site (below); the other lists of the site go on. Settings, Sites says "Its list X sends us to other.ge. Leave it out?" This is a state of the list, not a `SiteTrouble`: the source keeps its one trouble (for example `PageChanged` or `FewCards`), and the needsYou `moved` is worked out from the lists |
| A login or challenge page | As today: the source is stopped (`RefusalReason`) |

**A closed list is out of the round.** A 404 does not close a list today: the page is read as empty, the list stays in `site.Lists`, it is asked again every round (`ShopReader.ReadAsync`, "It is asked again in the next round"), and it never gets a new `ProofBeganAt`, because a closed page sets `RoundBeganAt` to null. `GoneAsync` takes the oldest proof of all lists of the site and gives nothing when one is null, so such a list holds back "gone" for the whole site. 0.10 does not copy that for the lists it closes: a list with `shop_lists.closed_on` (new: set by a redirect to another list or to the home page, and by `leave-out`), or with `moved_to` on another site, is left out of `site.Lists` in `ShopReader.LoadAsync` (`ListsOf`, for the lists of the row and the learned ones). So `ShopPlan`, `roundDays` and `GoneAsync` do not see it, and its address is not asked again. It is not learned again either: its row stays in `shop_lists`, so the key is known. Its goods keep their history; those that no other list has are marked gone by nothing (no whole round can prove it), and their prices turn grey after 7 days, as every price not seen. The 404 of today is not changed in 0.10 (section 15).

The redirect of robots.txt itself (http to https, or to `www.`) is followed in the same way, at most 5 times (as RFC 9309 says), and only within the same site.

### 4.2 A robots.txt that is a web page

Some sites answer `/robots.txt` with their home page (HTTP 200, HTML). Today the site stops with an error, and nobody can do anything about it.

- When the answer is a normal page (no challenge, `IsChallenge` false), the source gets the trouble `NoRobots` (new) and stops, without an error count.
- Settings, Sites (and Data health, 8.2): "littentree.ge has no robots.txt: its address shows a page of the shop. Read its rules first: [rules page] or [home]. Read it without a robots.txt?" `[Yes, read it]` `[No]`. The answer is stored on the source (`sources.no_robots_answer`, new).
- Yes: the site is read as if robots.txt were empty, with the pause of its row (at least 5 seconds) and its daily pages. robots.txt is asked again every 24 hours as today; when it becomes a real list of rules, its rules count from then on, and the answer is forgotten.
- No: the source is switched off with the reason "You said no: no robots.txt".
- A challenge page stays a refusal; a 5xx stays "wait one hour" (as today).

### 4.3 Pages that changed

- **Keep the answer that failed.** When a page gives `PageChanged` (a `FormatException`, or "only 0 of N cards"), its body is kept, so that the developer can fix the reader without asking the site again. This is new code: `RawStore.SaveAsync` keeps only the items that a marketplace connector has already pulled out and scrubbed field by field (`SitePage.Items`), and a page that failed has no items. So `RawStore.SaveFailedAsync(source, body)` (new) writes the body as text to `{source}/failed/{day}-{time}.html.gz`, after `Scrubber.RedactPhones` and with every e-mail address removed. Only for `RunKind.Shop` sources (shops, which are businesses), never for the second-hand boards, where the sellers are private persons. At most 3 a site (a fourth replaces the oldest), at most 7 days, on this PC only, never sent anywhere. Other free text of a shop page, such as the name under a customer review, cannot be found for sure; it is what the shop shows to everyone, and it is gone after 7 days.
- **Fix the readers**, largest first by the goods the site says it has: protools.ge (10,165), liloshop.ge (11,500, warning), asbshop.ge (7,063, warning), gtlpalace.ge (4,446), megamart.ge (2,500), provider.ge (1,494), bellemaison.ge (1,300), itworks.ge (171 cards), mobilecorner.ge, usmobi.ge, gamatech.ge, nido.ge, biblusi (own reader), and handcraft.ge (internal error). For each: robots.txt first and obeyed, at most 20 GET requests, 5 seconds or more apart, no login, no form. A site that now forbids reading in robots.txt or terms stays off and is named. Each fix gets a test with the saved page (`ShopConnectorTests` pattern, made-up sellers if any).
- Where the platform changed (for example Woo to something else), the row in `shop-sites.json` is changed; nothing is found out automatically at run time.

### 4.4 Honest wording

- Settings, Sites, a moved list: "Moved on 7 Dec: /ka/mobiluri-telefonebi-c855. Read there since."
- A site that waits for a fix: "Its pages changed on 5 Dec. Its prices stay current until 12 Dec, then turn grey." (prices are current 7 days, `ShopQueries.CurrentDays`).

### 4.5 API and database

- `GET /sources`: `SourceDto` gains `Moved[]` (`{list, to, at, otherSite}`, from `shop_lists`) and the needsYou values `noRobots` and `moved`. `moved` is given when a list of the source has `moved_to` on another site and is not left out, whatever `sources.trouble` holds.
- `POST /sources/{code}/no-robots` `{ yes: bool }` → 200 with the source; 409 when the source has no `NoRobots` trouble.
- `POST /sources/{code}/lists/{list}/leave-out` → 200; sets `closed_on`, so `moved` goes; the list was out of the round already (4.1), its goods keep their history. 409 when the list has no `moved_to` on another site.
- Database: `shop_lists.moved_to text null`, `shop_lists.moved_at timestamptz null`, `shop_lists.closed_on date null`, `sources.no_robots_answer text null` (`Yes`, `No`).

### 4.6 Tests (`SiteClientTests`, `ShopReaderTests`, with a fake handler; no live site)

1. List page answers 301 to `/ka/mobiluri-telefonebi-c855` on the same host, then 200 with 24 cards: 24 items stored, 2 requests counted in `source_usage` today, `moved_to` set. The next read sends 1 request, to the new path.
2. 302 to the same host: followed, `moved_to` not stored (temporary). 307 the same.
3. 301 to `www.` of the same site: followed, as 1.
4. 301 to `https://other.ge/x`: not followed, `moved_to` = `https://other.ge/x` on that list, the list is not asked on the next run, the other lists of the site are still read on the same run. needsYou `moved` with `Moved[0].otherSite` true. The same site with trouble `PageChanged` from another list: `trouble` stays `PageChanged` and needsYou has `moved` too. `leave-out` sets `closed_on` and `moved` goes.
5. 301 to `/`: `closed_on` set, the site has no error, `errorsLast24h` does not grow; the next round asks its address 0 times.
6. 301 to the path of another list of the site: `closed_on` set on the moved list, its items keep their `shop_prices` rows (count before = after).
6b. Gone still works beside a closed list: a site with lists A, B and C, each with a proof from the round before. C is closed (as 5), or `moved_to` on another site (as 4, before and after `leave-out`). Then a whole round of A and B, in which one item of A is missing: that item gets `gone_on`, and the fake handler saw 0 requests to the address of C. The same with C answering 404 as today (not closed): no item is marked gone (today's behaviour, kept and named in section 15).
7. Four redirects in a row: "Too many redirects.", nothing stored, 4 requests counted.
8. 302 to `/login?next=…`: the source is blocked as `Refused` (as today).
9. robots.txt answers 200 with `<!DOCTYPE html>…` and no challenge: trouble `NoRobots`, no list is asked (0 shop requests). With `POST /sources/{code}/no-robots {yes:true}`: the lists are read, 5 seconds apart. With `{yes:false}`: switched off with the reason.
10. robots.txt 200 HTML with `cf-turnstile`: `Refused`, as today.
11. robots.txt 301 to `https://www.site.ge/robots.txt` with `Disallow: /ka/`: followed, and a list under `/ka/` is not asked (`Forbidden`).
12. A `PageChanged` page is kept by `RawStore.SaveFailedAsync`; a fourth one on the same site replaces the oldest; files older than 7 days are deleted. A saved HTML page with "+995 599 12 34 56" and "shop.owner@example.ge" in it: neither is in the stored file. A second-hand board source with a page that fails: nothing is stored.
13. One fixed reader per site of 4.3, each with its saved page: at least 90% of its cards read.

### 4.7 What was built differently (2026-12-06, in the working folder, not running)

- **Only a first page that moved for good (301 or 308) stores or closes anything.** A 302 or 307 to the home page or to another list, and a later page (page 2 and on) sent there, are read as an empty page, as a 404 is, and close nothing: a temporary redirect, or a page number past the end, is no sign that the list is gone. Product pages follow redirects on the same site but store nothing; one sent to the home page counts as gone. **The same for another site** (fixed after the review of 2026-12-06): only a 301 or 308 of a first page stores `moved_to` there; a 302 or 307 to another site, for example a maintenance page, is read as an empty page and the list is asked again in its next round.
- **A redirect to an address that robots.txt forbids** is not asked. It stops the site (`Forbidden`) only for the first page of a list, which we chose; a later page, a product page or the rules page sent there is read as an empty page (a product page counts as not there, as after a 404), and the site goes on. 0.9 had the same answer as an error of one page.
- **The rules page of the monthly check** (`ShopReader.CheckRulesAsync`) is read where it was sent only when every redirect said 301 or 308 and the target is not the home page. Sent home, or anywhere by a 302 or 307, the known count of words (`TermsWords`) stays and nothing is stopped, as a redirect of the rules page did in 0.9 (fixed after the second review of 2026-12-06).
- **"Read it again"** stands beside "Leave it out" for a list sent to another site (`POST /sources/{code}/lists/{list}/read-again`, 409 `notMoved` as `leave-out`): it clears `moved_to` and `moved_at`, the list is in the next round again, and a 301 or 308 to another site stores it again.
- **Failed pages are kept outside the project folder**, which OneDrive copies to the cloud: in `%USERPROFILE%\ge-deal-tools\failed-pages\{source}\failed`. Pages older than 7 days are deleted at the start of every shop run, of every site, also of one that does not fail again. Pages that 0.10 kept before this change do not exist: it never ran.
- **"Its pages changed on 5 Dec."** is followed by one of: "No prices from this site yet." (no price was ever seen), "Its other lists are still read." (its last run was Ok), "Its prices stay current until 12 Dec, then turn grey.", or "Its prices were current until 12 Dec and are grey now.". The day comes from the last day a price of the site was seen (`SourceDto.LastSeenOn`, new), not from the day the trouble began.
- **A moved list shows its path without the query** of the reader ("/ka/mobiluri-telefonebi-c855", not "…?page=1").
- **A look** (`Look` mode of adding a shop) keeps its old behaviour of one move.
- **NoRobots** ends the run as Ok with the reason Blocked: no error is counted, the health is a warning.
- **needsYou stays one value.** A trouble of the pages (`PageChanged` and the others) comes before `moved`; the lists that moved are always in `Moved[]`, so the screen shows them either way.
- **`SourceDto.TroubleSince`** (new, the day of the trouble that needsYou names) gives the day of "Its pages changed on 5 Dec".
- **The migration is `Version010Sites`**, a migration of its own and not one `Version010` (section 10), as the brief of 0.9 had its own.
- **Ad boards keep no failed page.** Besides the second-hand sources, a shop row whose goods are ads or auctions (condition `Ad` or `Auction`, such as yarmarka.ge) is treated as a board of private sellers.
- **Readers fixed: protools.ge only.** Its list now has `div.product-card` with the link inside, and a `-30%` badge with the class of the price, so the price is `h3 ~ div span.tabular-nums`. The site says 3,823 goods now (the row said 10,165). handcraft.ge reads its whole list today (150 goods, from its saved page through the whole reader, on a new database); its "Internal error (InvalidOperationException)" of 5 December was not found again. **The other 12 sites of 4.3 were not asked and are not fixed, so 4.3 is not done**: liloshop.ge, asbshop.ge, megamart.ge, provider.ge, bellemaison.ge, biblusi.ge (own reader), nido.ge, mobilecorner.ge, gamatech.ge, usmobi.ge, itworks.ge and gtlpalace.ge (live on 2026-12-06, all with needsYou `pageChanged`; liloshop.ge and asbshop.ge still read their other lists). The failed pages that 0.10 keeps can show what changed without asking the sites again, but only once 0.10 runs. Open work: [HANDOFF, next steps](HANDOFF.md#next-steps).

**Measured after it runs** (Part 4, by eye): of the 11 sites of 4.1 and 4.2, at least 8 have a run with status Ok within 2 days, unless the owner says No for one of the 3 robots sites. 'ps5' and 'playstation' find more than 1 and 3 new goods.

## 5. RIGHT: wrong data put right

**Story.** "A used iPhone must never be the cheapest new one. A camera for 883,530 ₾ is a mistake, not a bargain."

### 5.1 One repair at the start

First a new title rule in `ShopConditions.Of`, so that every read from now on is right: a battery share together with a cycle count above 0 ("Battery:92% Cycle:339", "Battery 100% Cycle: 17"; the words `battery` and `cycle` or `cycles`, each with its number) means `Used`. "Cycle: 0" is no sign either way, and such an item keeps what the shop says. It comes after the copy rule and before the opened rule, like the words of `Used()`.

Then the repair. Like `ShopRepair` of 0.8: once, in one transaction, recorded with a new flag `settings.repaired_010` so that it never runs again. It changes only named rows, never a price or a day:

| What | Rows (measured or audit) | Change |
|---|---|---|
| Items of any shop that `ShopConditions.Of`, with what the item stores (title, attributes, site category, the shop's row), now reads as `Used`, and that still have `condition = New` on the item or on any of their price periods. Only a `Used` answer changes a row: the label beside a thing (`said`) is not stored, so no other answer is trusted here | about 99: at most 82 at breezy, fewer when 0.9 has read breezy.ge before the upgrade (it is due on 2026-12-07, a round of 3 days), because 0.9 sets the item to `Used` at the next read and starts a new period, but leaves the old periods `New`; and 17 at gadget.ge (section 2) | `shop_items.condition` and the `condition` of their price periods to `Used`; their products are described again (`page.Described`), so they leave new-goods comparisons and ideas |
| Items with a made-up `external_id` (`<shop>|<words>…`, from page import or evidence) that have a twin with a real id in the same shop, the same title, and a price seen in the last 7 days | 26 (2nabiji 16, zgapari 6, pcshop 3, mistore 1; audit) | `left_out = true` on the made-up one. Its history stays; it is no line of its own any more |

The repair writes one line to the log with the counts it really changed, for example "Repair of 0.10: 99 used items (breezy 82, gadget.ge 17), 99 used periods, 26 twins left out." No number is expected in advance: afterwards no item that `ShopConditions.Of` reads as used, and no period of such an item, is `New`.

### 5.2 Prices far from their kind

Worked out with the verdicts (`ShopVerdicts`), so it holds for every new price too, not only once:

- For a kind with at least 30 current items, the median of their piece prices. A price above 30 times that median, or below one thirtieth of it, is far from its kind.
- For a kind with a unit (milk per litre, sugar per kg) and at least 20 current unit prices, a unit price above 10 times or below a tenth of the median unit price is far from its kind. Not 3 times: the real spread of a kind is wider than that. Measured on current in-stock items of kinds with at least 20 unit prices: 3 times would flag 747 of 4,204 (17.8%), among them the brandy Le Caucase XO 0.7 l at 210 ₾ (300 ₾/l against the spirits median of 76.50 ₾/l), and 56 of 160 shampoos, 39 of 54 flours; 5 times 355 (8.4%); 10 times 152 (3.6%), most of them goods in a wrong kind (sunscreen as milk, cinnamon as flour, coffee as bread), which is what "it may be another thing" says. The piece band of 30 times flags 5,505 of 199,156 (2.8%).
- Such an item gets the verdict `CheckFirst` with the new fact `farFromKind` (with the median), its unit price is not used in the order by unit, and it is never "cheapest", never an idea and never a reference for another shop. It stays visible and searchable, with the words: "Far from other laptops (middle price 2,412 ₾). Check it first: it may be another thing or a wrong price."
- "The shop says it was …" more than 5 times the price is not shown and not counted as a discount (18 items, audit): "The shop's old price is more than 5 times this one, so it is not shown."

A real 833,257 ₾ generator also gets "Check it first". That is honest: the app cannot know, and it says why.

### 5.3 Sold-out items and stale ads

- A sold-out item has no price period on purpose (section 2). Its product page shows, from `shop_stock` (daily, exists), instead of an empty history:
  - when a day in stock came before: "Sold out at Shop since 5 Dec. Last price 175 ₾." (the first `SoldOut` day after the last day in stock);
  - when it was never seen in stock (today all 21,074): "Sold out when we first saw it on 4 Dec. Its price then: 175 ₾." It says nothing about when it sold out, and it is no sign that it sells.
- A second-hand listing of a source that is stopped, and not seen for more than 3 days, shows "Not seen since 3 Dec: ss.ge stopped us." It counts in no "seen now" number and is never a good deal (good deals already need a look in the last 3 days). Its status stays as it is: no data changes.

### 5.4 API and database

- `ShopPriceDto.Facts` may carry `farFromKind` (`price` = the median). `ShopProductDto` gains `SoldOutSince` (date, null) and `SoldOutWhenFirstSeen` (bool: never seen in stock, so `SoldOutSince` is the day we first saw it).
- `ListingDto` gains `StaleSince` (date, null) when its source is stopped and it was not seen for more than 3 days.
- Database: `settings.repaired_010 boolean not null default false`.

### 5.5 Tests (`ShopRepairTests`, `ShopVerdictTests`, with the database)

1. Repair on made-up data: 3 breezy items "…, used, grade C" stored as New and 1 "Apple iPhone 15 128 GB" stored as New: 3 become Used with their periods, 1 stays New. Price, days and the number of periods are unchanged. A 4th breezy item that 0.9 already set to Used, with an old period New and a new period Used: its old period becomes Used. The log line has the counts that changed (3 items; 4 periods when each of the 3 has one). A second start changes nothing (`repaired_010` true).
1b. Battery and cycles (`ShopConditionTests`, pure, then the repair): "iPhone 15 Black 128GB Battery:92% Cycle:339" and "Iphone 15 128GB Pink Battery 100% Cycle: 17" of a shop whose row says nothing → `Used`; "iPhone 15 128GB ESIM Blue Battery:100% Cycle:0" → `New` as today; "Power bank 20000mAh, 500 charge cycles" → not `Used` (no battery share, and the number is not after the word); "Battery 5000mAh" → not `Used`. In the repair: a gadget.ge item "iPhone 15 Black 128GB Battery:92% Cycle:339" stored as New with one New period → both `Used`, its price unchanged.
2. Twin: 2nabiji "არაჟანი "სოფლის ნობათი" 15% 350გრ" 3.49 ₾ with `external_id` "ori nabiji|soplis nobati|…" and a real id twin: the made-up one is left out; with the twin's price last seen 8 days ago: it stays.
3. Band, pieces: kind laptops with 40 items at a median of 2,412 ₾: 883,530 ₾ → `CheckFirst`, `farFromKind`; 80 ₾ → `CheckFirst` (below 80.40); 850 ₾ → its normal verdict. A kind with 29 items: no band.
4. Band, units: milk with 25 unit prices, median 5.75 ₾/l: 0.50 ₾/l → `CheckFirst`, not first in "per litre"; 0.58 ₾/l → normal (the limit is 0.575); 57.50 ₾/l → normal, 57.51 ₾/l → `CheckFirst`. Spirits with 30 unit prices, median 76.50 ₾/l: a brandy 0.7 l at 210 ₾ (300 ₾/l) → its normal verdict; a vodka 0.5 l at 120.90 ₾ (241.80 ₾/l) → its normal verdict.
5. A far item is no idea (`ResellIdeas`) and no reference of `OtherShop` for another item.
6. Old price 899 ₾ against 179 ₾: `shopSaysOld` null, no discount; 549 against 110 (4.99 times): shown.
7. Sold out, two cases. An item in stock on 5 and 6 Dec and sold out from 7 Dec: `SoldOutSince` 7 Dec, `SoldOutWhenFirstSeen` false, "Sold out at Shop since 7 Dec", with the last price. An item first seen on 4 Dec and sold out on every day since: `SoldOutSince` 4 Dec, `SoldOutWhenFirstSeen` true, "Sold out when we first saw it on 4 Dec", and the words "since" and any sign of a sale are not shown.
8. A listing of a blocked source, last seen 4 days ago: `StaleSince` set, not counted in "seen now"; 3 days ago: null.

**Measured after it runs** (Part 4, on the copy of 8.4): the number of items with `farFromKind`, per band and per kind, against the current priced items. Ceiling: both bands together flag at most 3% of current priced items (today 2.8% for pieces and 3.6% of the unit-priced ones, before `KINDS` moves goods out of wrong kinds), and in a sample of 50 flagged lines looked at by eye at most 10 are a real good in its right kind at a believable price. Above either ceiling, the band in question is widened (or the unit band dropped) before the upgrade, and the numbers go into TECHNICAL_SHOPS.

### 5.6 What was built differently (2026-12-06, in the working folder, not running)

- **The migration is `Version010Right`** (`settings.repaired_010`), a migration of its own, as `Version010Sites` of 4.7. The repair is `ShopRepair010`, called by the start after the repair of 0.8; it judges the products that it changed again at once, and writes its line to the log.
- **"Used" counts only items that were `New`.** An item that 0.9 already set to `Used` is not counted again; its `New` periods are. The shop's row gives only its copy rule to `ShopConditions.Of`, not its condition, because a list of a row can say another one. Items that are an ad, an auction, a copy or "not said" never change.
- **A used item stays in its product.** On 2026-12-06 none of the 100 used items stored as new (breezy 82, gadget.ge 18) shared a product with another item (read-only `psql`), so the repair only describes the product again, which makes it a used one. The next reading of the site separates one that does, as it does today.
- **A twin is `left_out = true` with no `checked_price`** (`ShopItem.IsTwin`). That state did not exist before ("It is something else" always has a checked price), so it means "left out by the repair". A twin is in no product line, no verdict, no middle of a kind and no list; its history stays. The twin with a real number must be of the same shop and title, not typed or saved, with a price seen in the last 7 days. On 2026-12-06 such twins were at 2nabiji (16) and zgapari (6) from ekalata.gov.ge, and at pcshop (3) from pricechek.ge.
- **The fact `farFromKind` has a field `unit`** (`ShopFact.Unit`, new and optional): "l" or "kg" when the price per unit was far, empty when the piece price was. The screens say "Far from others of its kind (middle price 1,849 ₾)" or "(middle price 5.75 ₾ per litre)", without the name of the kind, because a fact does not carry it. The piece band takes each thing once, with its cheapest current new price in lari, as the unit band does. A price that the customer called right is never far. A far price is no question to "To resell", so it cannot stop the ideas of the other shops of the product, and it never reaches "My list".
- **A far price stays in "Prices now"** of a list ordered by the price per unit, as the last one, and not under "Size not known": its size is not the doubt.
- **An old price of the shop that is not believed** is shown nowhere (product, list, history, "Ends soon", offers, ideas, the discount order) and the price says why: `ShopPriceDto.OldNotShown` (new). The earlier price of pricechek.ge keeps its own rules.
- **Sold out since** uses the first sold-out price of the product page, only when no shop has a current price. A day of `shop_stock` with stock "unknown" counts as a day it could be bought, since it had a price. A product with periods shows the sentence above its history.
- **A stale ad** is one of a source with `blocked_at` (a site that refused or limited us), not one that the customer switched off. "Seen now" is the number of active listings of `/status` (`ActiveListingCount`); `ListingSummaryDto.StaleSince` is set on `/listings` and `/listings/{id}` and its copies, not yet in the other lists of second-hand goods.
- **Measured without the app** (read-only `psql`, 2026-12-06, about 19:00, the rule written in SQL and not the C# code): the piece band flags 4,363 of 167,804 current new priced items (2.6%). The unit band was not counted again. Part 4 still has to count both with the finished code.
- **After the review (2026-12-06, about 20:30, read-only `psql`, the same way):** the bands are not those of 5.2. The piece band leaves out "other", "presents" and every kind with kinds below it (`ShopKinds.IsRest`), and its limit is **100 times**, not 30: at 30 and at 50 times 16 and 14 of 50 flagged lines were real goods at believable prices, at 100 times 8 of 50. It flags 357 of 179,438 judged items (0.2%). **The unit band is dropped**: about 30 of its 64 lines were real goods (ordinary flour and shampoo against middles of 19.25 ₾/kg and 97 ₾/l). Numbers per band and kind: [TECHNICAL_SHOPS.md, 28.1](TECHNICAL_SHOPS.md#281-right-prices-far-from-their-kind-measured).
- **Also after the review:** stale ads leave the counts of products, market groups, the groups of the product page and the live check, and the category tree, and carry `StaleSince` in the lists of the product page, live check, Discovery and search. A removed ad is never stale. The notice no longer says "never a good deal", which depends on a setting. "Sold out when we first saw it on 4 Dec. Last price 175 ₾." (the newest price, not the one of that day). An answer leaves a twin alone. `FindWriter.Version` is "2", so every product is judged again once on the first day. [TECHNICAL_SHOPS.md, 28.2](TECHNICAL_SHOPS.md#282-right-fixes-after-the-review-of-2026-12-06).

## 6. KINDS: the product before its accessories

**Story.** "I type macbook and get a hub for 92 ₾. I type bicycle and get nipples for 0.5 ₾."

### 6.1 Rules

Three rules in `ShopKinds.Of`, one data file change:

- **A, parts are no devices.** A new key `"part": true` in `shop-kinds.json` on the kinds of parts and accessories (phone-cases, phone-accessories, phone-holders, screen-protectors, power-banks, chargers-cables, console-accessories, drives, memory-modules, bicycle-parts, photo-accessories, and the new `laptop-accessories`). When a title matches a device kind and also a `part` kind, the part kind wins, also against the site's category. When it matches a device only through a mark (macbook, iphone, playstation) and also has an accessory word (case, cover, hub, adapter, dock, holder, charger, cable, stand, bag, sleeve, protector, strap, ქეისი, დამტენი, чехол), it goes to the part kind of that device, or to the device's parent (tech) when none fits.
  - **Except for a device that comes with its accessory.** The accessory word does not count (neither for rule A nor as a `not` word of the device kind, such as "case" of headphones) when the title has both device signs: the accessory word stands in a "with" phrase ("Aluminium Case with … Sport Band", "with Wireless Charging Case"), and the price is at least the device kind's `deviceFrom` (new key in `shop-kinds.json`, a fixed price, about a third of the kind's median measured on 2026-12-06: phones 300 ₾ (median 890), tablets 180 (550), smart-watches 50 (150), headphones 35 (103), game-consoles 250 (750), laptops 800 (2,370) ₾). A fixed number keeps `ShopKinds.Of` a pure function of source, category, title and price (it gains the price as an input). Both signs, because a "with" phrase alone is also in "iPhone 15 Case with MagSafe", and a size in mm is also in the title of a watch band. Apple's own titles of watches and AirPods have "case" and "band" (measured: 23 current items over 300 ₾ with "apple watch" or "airpods" and case, band or strap, today spread over smart-watches 8, phones 7, other 6, chargers-cables 2).
- **B, an accessory category is no device.** A site category whose name has "accessories", "parts", "აქსესუარ", "ნაწილ", "аксессуар" or "запчаст" never gives a device kind. terracom's "ნოუთბუქის აქსესუარები" gives `laptop-accessories`.
- **C, the title wins when it clearly names another kind.** When the site's category gives kind X, the title has none of X's words or marks, and the title has a word (not only a mark) of a kind Y in another top group, the item gets Y. "ტორტი ნუტელა" in lovelyroses' category of bouquets becomes a food kind, not plants. Today `Best` only looks among the groups that the shop sells; rule C looks among all kinds, for words only.
- A kind the owner chose (`kind_chosen`, `PUT /shops/products/{id}/kind`) always wins, as today.

New kind `laptop-accessories` ("Laptop accessories", parent tech): words "laptop accessories", "ნოუთბუქის აქსესუარი", "аксессуары для ноутбука"; marks "docking station", "usb-c hub", "laptop bag", "laptop sleeve", "laptop stand", "cooling pad". The new version of the data file changes `FactsVersion`, so the existing Facts job sorts all stored goods again (`ShopSorter`, in blocks, while the app stays usable).

### 6.2 Search order

- With the rules, the macbook hub is no laptop any more, so a search that the app understands as Laptops does not show it. The kind list at the side ("Kinds", exists) still offers "Laptop accessories (23)", so nothing is hidden.
- **D, far too cheap comes last.** In the order `best` (the default), a line whose price is below a tenth of the median of its kind comes after all others. A new column `finds.cheap_for_kind boolean`, set when `finds` is built. It catches what the rules miss.
- With no kind understood, the kind that the words name comes first (exists), and part kinds come after device kinds when the words name a device.

### 6.3 What the owner sees and chooses

Settings, Sites, Sorting (`/settings/sites/unsorted`, exists) gets a second tab: **"Title and site disagree"**, the goods that rules A to C moved away from the kind of their site category, the largest site first, 50 at a time. Each line: the title, the site's category, the kind now. Two buttons: `[Right]` (nothing changes, the line goes) and `[The site was right]` (sets `kind_chosen` to the site's kind with the existing endpoint). Or choose another kind from the kind list. No typing.

### 6.4 API and database

- `GET /shops/unsorted?tab=disagree&page` → `UnsortedDisagreeDto(Lines[]{productId, title, shop, siteCategory, siteKind, kind}, Total)`. `PUT /shops/products/{id}/kind` as today.
- Database: `finds.cheap_for_kind boolean not null default false`. `finds` is built again anyway when its version changes.

### 6.5 Tests (`ShopKindTests`, pure; `FindServiceTests`, with the database)

1. "MacBook 6-in-2 USB-C Hub Adapter | Docking station" at terracom.ge with the category "ნოუთბუქის აქსესუარები" → `laptop-accessories`.
2. "NVMe M.2 2280 512GB NVME-512 macbook" → `drives`. "MacBook Air 13 M2 8/256GB" → `laptops`.
3. "PLAYSTATION Pulse Explore Wireless Earbuds" → `headphones`. "Logitech G923 racing wheel" → `console-accessories`. "Sony PlayStation 5 Slim" → `game-consoles`.
4. "For Apple AirPods 2nd gen. Silicone Earphone Case" 15 ₾ → not `phones`, not `headphones`. "Remax RM-C07 Magnetic Car Holder" → `phone-holders`. "iPhone 15 Silicone Case" → `phone-cases`.
4a. Devices that come with their accessory: "Apple Watch Series 11 GPS 42mm Silver Aluminium Case with Purple Fog Sport Band" 1,487.20 ₾ → `smart-watches`; "Apple AirPods 5 with Wireless Charging Case" 757.50 ₾ → `headphones`; "Apple Watch Sport Band 45mm" 149 ₾ (no "with" phrase) → not `smart-watches`; "iPhone 15 Case with MagSafe" 59 ₾ (below `deviceFrom` of phones, 300 ₾) → `phone-cases`. The watch is no part, so 9.1 can give it a model key.
5. lovelyroses.ge, category bouquets, "ტორტი ნუტელა" → a kind under food; "ვარდების თაიგული" → stays plants. "Kellys Nipples 2x14 mm" at a bicycle shop → `bicycle-parts`.
6. A product with `kind_chosen` = laptops keeps laptops whatever the title says.
7. Order `best`, kind with median 1,000 ₾, lines 50, 900 and 1,200 ₾: 900, 1,200, 50.
8. `/finds?q=macbook` on made-up data with 2 MacBooks (850, 2,900 ₾), 1 hub (92 ₾) and 1 SSD (280 ₾): 2 lines, kind Laptops, and the kinds list has Laptop accessories 1 and Drives 1.
9. "Title and site disagree" lists the products of 1, 4 and 5; `[The site was right]` on one sets its kind back and removes it from the list.

**Measured after it runs** (Part 4, on the copy of 8.4): the number of goods that each rule (A, B, C, and the exception of A) moves, per site and per top group, and the length of "Title and site disagree". Ceiling: no rule moves more than 2% of a site's goods (with at least 100 goods) or of a top group's goods; above it, the moves of that site or group are looked at by eye (50 lines) before the upgrade, and the rule is narrowed or dropped when more than 10 of them are wrong. The counts go into TECHNICAL_SHOPS. Items of kind phones with case, cover, hub, adapter or ქეისი in the title, from 122 to at most 10; the 23 Apple watches and AirPods over 300 ₾ of 6.1 in smart-watches or headphones; laptops under 30 ₾, from 103 to at most 10; `/finds?q=macbook` without a hub or SSD on its first page; `/finds?q=bicycle` without a line under 10 ₾ on its first page.

### 6.6 What was built differently (2026-12-06, in the working folder, not running)

- **Rule A has a price.** A part kind wins over a device kind when the price is below the device's `deviceFrom` or not known; at or above it the device wins over the part that its specs name ("ნოუთბუქი: 13-inch MacBook Neo … 256GB SSD" at 2,230 ₾ stays a laptop). Without that, every laptop with "SSD" in its title would become a drive. `ShopKinds.Of` takes the price (in lari, for one piece, not "from"); the reading and the sorter pass it.
- **Every device kind has `deviceFrom`**, not only the six of 6.1: desktops 800 ₾, monitors 230, tvs 400, cameras 50. Their middles (about 2,500, 700, 1,280 and 150 ₾) were read from the middle page of `/api/finds?kind=…&order=price` (GET, 2026-12-06), not counted exactly.
- **A new key `parts`** on device kinds says where something for it goes: laptops to laptop-accessories, phones and tablets to phone-accessories, desktops to computer-parts (now `part` too), cameras to photo-accessories, game-consoles to console-accessories. Without it, to the group above (tech, audio).
- **Accessory words**: the words that make a device kind "something for it" (`ForDevices`) gained hub, adapter, dock, docking and band. A word that is part of the kind's own name in the title does not count ("Xiaomi Smart Band 9" stays a watch). Hub, dock, docking and band do not count either at the price of the device when a word of the kind (not only a mark) names it: "Dell UltraSharp U2724DE 27″ … Thunderbolt 4 Hub" for 1,405 ₾ stays a monitor (fix after the review of 2026-12-06). Under the exception of 6.1 the `not` words of the kind that are accessory words do not count either ("case" of headphones).
- **A band with a mark, laptops that name their RAM** (fix after the second review, 2026-12-07). A watch is sold with its band, so at the price of the device a mark names it too: "Apple Watch Series 8 (MNP13RB/A) 45mm Midnight Aluminium/Midnight Band" for 1,299 ₾ at technoshop.ge stays a smart watch, as in 0.9. For that, smart-watches has `deviceFrom` 200 ₾ instead of 50, above the 149 ₾ of "Apple Watch Sport Band 45mm"; on the stored goods nothing else moves because of it. A hub or dock still needs a word of the kind ("Insta360 X4 Fast Charge Hub" for 169 ₾ is a hub). A device list keeps a thing whose title has a `not` word of the kind that is no accessory word, when a word of the kind names it at the price of the device: "ნოუთბუქი Lenovo IdeaPad Slim 5 … 16GB RAM" for 2,999 ₾ in beon.ge's laptops stays a laptop (5 laptops moved to Electronics before).
- **D also takes a price whose unit the site does not say** (`NotSaid`, perhaps for a metre): "Brakes inner cable end cap 1,6mm" for 0.50 ₾ among bicycles goes last too (fix after the second review).
- **"Title and site disagree" says what it does**: its lead text says "a watch strap is no phone" instead of "a cake is no bouquet", because without rule C the cake stays in Plants; the mock and the web test use a strap.
- **"PLAYSTATION … Earbuds"** is no console because game-consoles got the `not` words earbuds and pulse, not by a general rule "a word beats a mark", which would also take an iPad whose title has a word of another kind.
- **Data**: drives lost "macbook" as a `not` word (an NVMe "for macbook" is a drive); bicycle-parts got the marks nipples and spokes; phone-holders car holder and magnetic holder.
- **No rule C** (fix after the review of 2026-12-06). Measured on all 221,271 stored goods ([TECHNICAL_SHOPS 28.3](TECHNICAL_SHOPS.md#283-kinds-the-product-before-its-accessories)), one word of a title named a kind of another group far too often: vestashop.ge moved 229 of 2,699 goods (8.5%), among them 210 artists' acrylic paints into building paint; mireli.ge 88 of 518 (17%); "60 Chewable Tablets" became computer tablets, "Repair Conditioner" an air conditioner, the lures "Rice 30f" and "Blender 4.2gr" rice and blenders. Narrowed to the categories that shop-kinds.json lists, it still made 8 moves, 7 of them wrong, and the real cake of lovelyroses stands in "Uncategorized", where rule C never looked. So, by the gate of 6.5, it was dropped. The cake stays in Plants until the owner chooses its kind on the product page.
- **A device list gives no device to something for it** (fix after the review). Without a kind from the category or the title, a thing gets the kind of its list. When that kind is a device and the title says that it is something for it ("USB (3.0) hub 4-port" in pc.ge's phones, "Tello Charging hub" in gadget.ge's), it gets the group above (Electronics). 366 goods move, mostly camera mounts, watch straps and holders; of 50 looked at, 4 were wrong or doubtful (a laptop bag from Suitcases, a CCTV camera, two camera kits).
- **chita.ge "stationary"** (so the site writes it) gives Stationery in `shop-kinds.json`: its paper notebooks were laptops, its pens hair dryers (fix after the review).
- **What moved is stored**: `shop_items.overruled_kind`, the kind that the site's category gave, written at every reading and by the sorter. "Title and site disagree" lists every product whose kind is outside that kind, by A to C and also by the older "the title says that the category does not fit"; never against a rest kind such as Electronics. The terracom hub of test 1 is in its own "ნოუთბუქის აქსესუარები", so it is no move: the site already says accessories. Test 9 uses the categories "ნოუთბუქები", "ყურსასმენები" and "თაიგულები".
- **`[Right]` chooses the kind it has now** (`kind_chosen`), so the line goes and no rule moves it again; Undo gives it back to the rules. A choice from the kind list does the same with that kind. No table of its own.
- **D uses the piece middle of 5.2** (at least 30 things, no rest kind). `FindWriter.Version` is "3", so all finds are written again once. A new index (cheap_for_kind, rank, rank_pct desc, price, id) serves "Best first"; the old one stays, because the migration only adds. Lists that are sorted in memory (home blocks, saved home lists, the list of a kind up to 3,000 products, the products of the search box) read the flag from finds for their products and put it first in "Best first" too (fix after the review).
- **Kinds at the side**: when the words were understood as a kind ("macbook" as Laptops), the kinds are counted over the words alone, so Laptop accessories (1) and Drives (1) stand beside Laptops (2).
- **Migration `Version010Kinds`**: `finds.cheap_for_kind` and `shop_items.overruled_kind`, with their indexes.
- **Measured** on a read-only export of all stored goods, without the copy of Part 4 (`scripts/measure-kinds`); the counts are in [TECHNICAL_SHOPS 28.3](TECHNICAL_SHOPS.md#283-kinds-the-product-before-its-accessories). The sample of 200 looked-at titles of 0.8 (`ShopKindsTests.Most_titles_of_the_market_have_a_kind`, at most 4 wrong) still passes.

## 7. NOW: update now

**Story.** "Before I buy, I want to know that the price and the stock are true now. Not for the whole market, only for this one."

### 7.1 What the owner sees and chooses

Three places, one button **Update now**, always with an estimate first:

- **A product** (`/shops/products/:id`): each shop that holds it.
- **A search** (`/shops/find`): the goods of the first page of results.
- **A site** (Settings, Sites, its card): what the round would read next on that site, or the lists of one kind, chosen from a list of the kinds that the site has.

```
Update now: Apple iPhone 15 128 GB
  3 shops can be read now, 3 pages, about 1 minute.
    Gstore          1 page   (12 of 40 pages left today)
    Skhivistore     1 page   (2 of 40 left: kept for updates)
    Usmobi          1 page   (6 of 40 left)
  Not now:
    Zoommer         Stopped: its pages changed on 5 Dec.
    Alta            Stopped: it refused us on 3 Dec.
    My typed price  Not read by the app. [Look again]
  [Update now]   [Cancel]
```

Then the page stays as it is, and each shop line shows "Reading…", then "Updated now: 1,449 ₾, in stock" or the reason. Every price on every page shows its age: "seen 3 minutes ago", "seen today at 01:12", "seen yesterday", "seen 5 days ago" (and grey after 7 days, as today).

A search shows the update as one line above the results: "Update now: 14 goods at 6 sites, 9 pages, about 2 minutes." With more than 20 goods on the page, only the first 20.

### 7.2 Rules and numbers

All requests go through `SiteClient` as always: robots.txt, the site's pause (`MinSecondsBetweenRequests`, at least 5 seconds, and its crawl delay), refusals stop the source, and every page counts in the day's pages (`source_usage`, kind `Shop`).

| Rule | Number |
|---|---|
| Pages an update may use on a site | only what is free today (`DailyPages.Free`, kind `Shop`) |
| Reserve for updates | The round leaves the last `max(1, limit / 20)` pages of each site free until 20:00 Tbilisi (2 of 40). After 20:00 the round may use them |
| A product | 1 page per shop: the product page where the reader has one (`ListOf`), else the list page where the item was last seen (`shop_items.list_page`, new). When the item is not on that page: the next page once, if a page is free |
| A search | the products of the first page of results (at most 20); their pages grouped per site; at most 3 pages per site and 10 sites; sites with the most of these goods first |
| A site | at most 20 pages, never more than free today; the lists in the order of the round, from the page where the round of each list stands, or the lists of the chosen kind. The round does not move: it reads these pages again in its own turn, so a site update costs its pages once more on that day or later |
| Waiting updates | at most 5. A 6th: "5 updates are waiting. Try again when one is done." |
| The same update again | within 10 minutes it is not asked again: "Asked 3 minutes ago" with the earlier one |
| The round is left alone | An update reads single pages out of the order of the round, so it stores prices, stock and `list_page` through `ShopIngestor.ApplyAsync` only, not through `ShopReader.StoreAsync`. It never changes the state of a list in `shop_lists` (`NextPage`, `RoundBeganAt`, `RoundCards`, `TotalPages`, `FailedAt`, `Cut`, `RoundDoneOn`, the `Proof…` and `Whole…` fields), never calls `GoneAsync` or `SaveFewAsync`, never learns new lists and never sets `SiteGoods`. "Not on its page any more" marks nothing gone: only a whole round of the list does that, as today. A refusal or a block still stops the source, as every request does. **Its sightings are no evidence of the round.** The round reads `shop_items.seen_at` too: on a site whose pages give no page count, a page is a repeat, and its list ends, when every priced item on it was seen since `RoundBeganAt` (`ShopReader.WasSeenAsync`), and a round is whole only when it saw something (the check before `ProofBeganAt` in `StoreAsync`). An update sets `seen_at` (`ShopIngestor.ApplyAsync`), so a page that it read ahead of the round would end the list early: the items after it would be marked gone, or the source would get a false `FewCards`. So the round gets its own column, `shop_items.round_seen_at` (new), set beside `seen_at` only when `ShopReader.StoreAsync` stores a page (a new argument of `ApplyAsync`, false for every other caller: updates, page import, the extension, product pages); `WasSeenAsync` and the whole check use it instead of `seen_at`. `GoneAsync` keeps `seen_at`: an item that an update saw is there. The migration fills `round_seen_at` from `seen_at` for the items with a `list_key`, so a round that is running at the upgrade goes on as before |
| Order | Updates come before everything else in the choice of the next site (`ShopReader.NextAsync`) and before tracked goods within a site (`ShopPlan.NextOf`). A lane that reads another site is not stopped |
| Duration of the estimate | per site: pages × its pause; sites run side by side in the lanes (`ShopSettings.Lanes`, 8): the longest site plus the wait for a free lane |
| Not possible, with its reason | source off or stopped (its reason), `NoRobots` or readRules not answered, no page free today ("Its pages of today are used. From 00:00 again."), page forbidden by robots.txt, a typed or saved price ("Not read by the app"), the list page of the item not known yet ("Its page is learned at the next round, on 8 Dec"), a source whose reader is broken |

When nothing can be read: "Nothing can be read now." with the reasons, and `[Do it first tomorrow]`, which keeps the update waiting until 00:00 Tbilisi.

### 7.3 Honest wording

- Above every answer: "From our database. Seen 3 minutes ago." Or for a search: "Prices seen between today 01:10 and 3 minutes ago."
- An update never says "now" for a price it could not read. A shop that was not read keeps its old age.
- "Updated" means read again. When the price is the same: "Same price, seen now." When not found: "Not on its page any more. Its list is read again on 8 Dec." The item is not marked gone by this: the round decides that.
- An estimate is a guess: "about 2 minutes".

### 7.4 API

| Request | Answer |
|---|---|
| `POST /shops/updates/estimate` `{scope: product|search|site, productId?, find?: FindQuery, source?, kind?}` | `UpdatePlanDto(Sites[]{source, name, pages, free, reserved, seconds}, NotNow[]{source, name, reason, day?}, Pages, Seconds, Goods)` |
| `POST /shops/updates` (same body, `tomorrow?: bool`) | 202 with `{id}`; 409 with the earlier id when the same was asked in 10 minutes; 409 "5 waiting" |
| `GET /shops/updates/{id}` | `UpdateDto(Id, Scope, State: Waiting|Reading|Done|Partly|Nothing, Sites[]{source, state, pages, read, reason?}, AskedAt, FinishedAt)` |
| `GET /shops/updates?active=true` | the waiting and running ones, for the badge in the top bar |
| `POST /shops/updates/{id}/stop` | 200; what was read stays |

The page reads its prices with the existing endpoints (`/shops/products/{id}`, `/finds`) after the update is done. `FindLineDto.Price` and `ShopPriceDto` gain `SeenAt` (time), from `shop_items.seen_at`.

### 7.5 Database

- `shop_items.list_page smallint null`: the page of its list where it was seen last. Filled on every read from 0.10 on, so it is known for every item after one round of its site.
- New table `shop_updates`: `id`, `asked_at`, `scope text`, `product_id bigint null`, `find jsonb null`, `source_code text null`, `kind_code text null`, `not_before timestamptz null` (tomorrow), `plan jsonb` (pages per site and the reasons), `state text`, `finished_at timestamptz null`. Kept 30 days.
- `collection_runs.update_id int null` → `shop_updates`, on delete set null, so that a run shows what asked for it.
- `shop_items.round_seen_at timestamptz null`: when the round last stored the item (7.2). Filled from `seen_at` by the migration for the items with a `list_key`.

### 7.6 Tests (`ShopUpdateTests`, with the database and a fake handler)

1. Product held by A (limit 40, 34 used), B (product page, limit 40, 10 used) and C (stopped): estimate 2 sites, 2 pages, C with "Stopped" and its reason; A shows `free` 6, `reserved` 2.
2. Run it: A asks the list page of the item (`list_key`, `list_page` 3) once, B its product page once; `source_usage` of A grows by 1 and of B by 1; both items get `seen_at` = now; a price that changed gets a new period.
3. The item is not on page 3 of A's list any more: page 4 is asked once; not there either → "Not on its page any more", and no third request. Its `gone_on` stays null.
4. A at 39 of 40 before 20:00 → the round may not take page 40 (reserved), the update may. At 20:00 the round may.
5. A at 40 of 40: estimate says "Its pages of today are used. From 00:00 again." `[Do it first tomorrow]` → state Waiting, `not_before` 00:00 Tbilisi; at 00:00 it is read before the round.
6. Search with 25 lines: only the first 20 count; site D holds 9 of them on 5 list pages → 3 pages; 11 sites → the 10 with the most goods.
7. Site update with 20 pages asked and 12 free → 12 pages, in the order of `ShopPlan.Ordered`, from the `NextPage` of each list; afterwards every `NextPage` is as before.
8. The pause: two pages on A are at least `MinSecondsBetweenRequests` apart (fake clock).
9. A 6th waiting update → 409. The same product again after 4 minutes → 409 with the first id; after 11 minutes → a new one.
10. A typed price → "Not read by the app"; an item without `list_page` → "learned at the next round" with the site's next day (`ShopPlan.NextOn`).
11. robots.txt forbids the list page → not asked, reason named, the source is not stopped (it is no list that we chose: `AllowsAsync`).
12. Stop during a run: the pages read stay, the state is Partly.
13. The round is left alone: a list of 10 pages whose round is at page 6 (`NextPage` 6, `RoundBeganAt` and `RoundCards` set, `ProofBeganAt` from the round before). An update reads pages 1 and 3 of it, and page 3 has 5 fewer cards than the round before. Afterwards `shop_lists` has the same values as before the update (all fields). The round goes on with pages 6, 7, 8, 9, 10 and ends; then the list state (`ProofBeganAt` among it), the items marked gone and the source's trouble are the same as in the same round run without the update: no item seen earlier in that round is marked gone, and the source has no `FewCards`.
13b. An update ahead of the round: the same list on a site whose pages give no page count (`ShopSystemConnector` with a row, `TotalPages` null), the round at page 6 of 10, begun the same day (so that a whole round sets `ProofBeganAt` to its own start). A site update reads pages 7 and 8 (and, in a second case, a product update reads page 8 only). Then the round reads 7, 8, 9 and 10 again (4 requests, none left out), `TotalPages` becomes 10, no item is marked gone, the source has no `FewCards`, and the items of pages 7 and 8 have `round_seen_at` from the round and `seen_at` from the round too (it came later). The same round without the column (with `seen_at` in `WasSeenAsync`, as today) takes page 7 for a repeat, ends with `TotalPages` 6 and marks the items of pages 9 and 10 gone: the test fails before the change.

Web (`web/tests/update-now.test.tsx`): the estimate dialog with sites and reasons; no button when nothing can be read except `[Do it first tomorrow]`; the age text of each price ("seen 3 minutes ago", "seen yesterday"); the badge of waiting updates.


### 7.7 What was built differently (2026-12-07, in the working folder, not running)

- **The reserve is `limit / 20`, rounded down, with no minimum of 1** (`DailyPages.Reserved`): 2 of 40, 1 of 20 to 39, none below 20 pages a day. A minimum of 1 would take the only free page of ekalata.gov.ge (2 a day, one of them for an error) and of breezy.ge (15) from the round every day until 20:00. `DailyPages.Free` takes it off for the round only (`RunKind.Shop` and not `atOnce`); an update reads with `atOnce`.
- **Updates run in the shop lanes**, as part of `ShopReader`: `NextAsync` gives a site with a waiting update before any site of the round, and `ReadAsync` reads the update of that site first (`ShopReader.Updates.cs`). Each site of an update has its own `collection_runs` row with `update_id`; such runs are no last run and no failure of the round (`ShopReader.LoadAsync`). Lanes that write one update at the same time take its row with `select … for update` (`ShopUpdateStore.ChangeAsync`).
- **A search reads the products of the page that is shown**, in its order and with all its filters, not of page 1 only. The find page sends its own address as a query string (`find: "q=milk&kind=milk&page=1"`), and the server reads it with the same rules as `GET /finds` (`FindEndpoints.Query`). It is stored as that text (`shop_updates.find` is `{"Query": "…"}`). A filter that does not exist is a 400 on its own field ("kind"); a number that cannot be read is a 400 on "find".
- **More reasons than 7.2 names**: a stopped site says whether it refused us or forbade reading, with the day (`refused`, `forbidden`); a site whose pages changed (`pageChanged`) is "not now" like a stopped one; `closed` when the list where the item was seen is not read any more; `failed` when a page could not be read (the next page of the site is still read); `limit` for what a search leaves out by its 3 pages and 10 sites; `stopped` when the owner stopped it. An item that is still not on the next page is `notThere` with the day on which its list is read again (`ShopPlan.ListDueOn`).
- **An item that the next page has is no "not there"**: the site says nothing, and the item's `list_page` moves to the page where it was found.
- **Not built**: "Order: before tracked goods within a site (`ShopPlan.NextOf`)". Updates come before the whole round of every site instead, which is earlier. The "Look again" link beside a typed price in the estimate. The line "Prices seen between today 01:10 and 3 minutes ago." above a search.
- **The age of a price**: `ShopPriceDto.SeenAt` is `shop_items.seen_at`; the screens say "seen 3 minutes ago" or "seen today at 01:12" only for a price that the app read today, else "seen yesterday" or "seen 5 days ago" as before. A typed or saved price keeps its day.
- **Migration `Version010Now`**: `shop_items.list_page`, `shop_items.round_seen_at` (filled from `seen_at` for the items with a `list_key`), `collection_runs.update_id` and the table `shop_updates`. It only adds.
- **Tests**: `ShopUpdateTests` (21, with the database and a fake handler: 1 to 13b and the reserve as a pure test) and `UpdateEndpointTests` (4). Test 13b fails with `seen_at` in `WasSeenAsync` (checked once by putting it back). Web: `web/tests/update-now.test.tsx` (6).
- **After the review (round 1)**:
  - *Cut off*: when the lanes close for the daily copy (the first job of each day, at the same 00:00 as "Do it first tomorrow") or the app stops, the site of an update that was being read is no longer left "Reading" for good. A site that read nothing waits again and is read when the lanes open; one that read pages ends Partly with the new reason `interrupted` ("Cut off when the app stopped or made its daily copy."). The same happens at the start of the app for what a hard stop left (`JobRunner.MarkInterruptedRunsAsync`, `ShopUpdate.CutOff`).
  - *Each item for itself*: a site keeps the items that its pages had (`found`). A line says "Read again." only for those; the others show "Not read." with the reason of the site.
  - *Stop*: an update stopped before any page was read is Nothing, not Partly. A site that is read at that moment raises it to Partly when its page comes.
  - *"Do it first tomorrow"* only when midnight can change something: some pages of today are used, or the round learns the page of an item by tomorrow. Not for a stopped site, a typed price, a page that robots.txt forbids, or a closed list. This is narrower than 7.2.
  - *Every second day, once a week*: the days of the round come from its own runs, not from `source_usage`, so an update on a day between does not make the round read the site that day, and moves none of its days.
  - *The estimate line above a search* is kept for a minute and not asked again when the window gets the focus.
  - Texts: `robots` says that the site waits for the owner's answer; `off` no longer says that the owner switched it off.
  - Tests: `ShopUpdateTests` 26, one more in `WorkerTests`; web `update-now.test.tsx` 9. The first web test no longer waits for the 3-second polls.
## 8. HEALTH: how complete, fresh and safe the data is

**Story.** "Tell me every morning how much of the market we hold, what is old, and what I can do about the sites that stopped. And make sure that the history survives a broken disk."

### 8.1 The whole database in one line

On Settings, Data (`/settings/data`, exists) and as a hidden-at-first Home block "Data today":

```
221,271 shop prices from 241 shops and 771 second-hand ads.
97% seen in the last 2 days. History since 4 Dec (3 days): "usual price" from 18 Dec.
2,175 products are in 2 or more shops (1.0%).
53 sites need you · 22 have errors · last checked restore: 6 Dec, all rows there · second copy: none
```

### 8.2 Per site

Settings, Sites gets a table view beside the cards, with a filter chosen from a list: All, Needs you, Errors, Stopped, Slow (a full round takes more than 6 days). Sorted: needs you first, then by goods.

| Column | From |
|---|---|
| Goods we hold | `goods` (exists) |
| The site says | `siteGoods`, shown only when it is not below our count; else "not known" with the hint "The site's own number is lower than what we read, so it cannot be used." |
| Seen in the last 2 days | share of its current goods, new |
| A full round every | `roundDays` (exists), "N days" |
| Last success, failures in 24 h | exist |
| Stock unknown, kind not recognised | shares, new (`notRecognisedCount` exists) |
| Since yesterday | new and gone goods, from `source_days` (8.5) |
| What you can do | one action, below |

One action per row, by its trouble:

| needsYou | Text | Buttons |
|---|---|---|
| readRules | "Read its rules before it is read: [rules page]." | `[They allow it]` `[They forbid it]` `[I am not sure]`, the same answers as on the cards, because "They forbid it" is for good (exists: `POST /sources/{code}/rules`) |
| noRobots (new, 4.2) | "No robots.txt. Read its rules: [rules page]." | `[Yes, read it]` `[No]` |
| pageChanged | "Its pages changed on 5 Dec. The reader needs a fix; prices stay current until 12 Dec." | none |
| moved (new, 4.1, from the lists; can stand beside another trouble) | "Its list X sends us to other.ge." | `[Leave it out]` (`POST /sources/{code}/lists/{list}/leave-out`) |
| stopped, refused | "It refused us on 3 Dec. Save single pages with the extension." | `[How]` |
| stopped, rate limited | "It asked us to slow down on 3 Dec." | `[Continue reading]` (exists: resume) |
| soldOut | "Almost nothing in stock: its prices are not compared." | none |
| off, Shopify (D1) | as 0.8 | as 0.8 |

### 8.3 Backups that are proven

- **Checked restore**, every Sunday at 05:00 Tbilisi (after the daily dump), and on a button `[Check the newest backup now]`: `pg_restore` of the newest daily dump into a new database `ge_deals_restorecheck`, then the row counts of `shop_prices`, `shop_items`, `shop_stock`, `listings` and `flips` are compared, then the database is dropped. Right before and right after each dump, `Backup` counts these tables and writes them next to the dump (`<dump>.counts.json`); a restore passes when every count lies between the two. Only when the free disk space is at least twice the database size; else "Not checked: not enough free disk space (needs 1.1 GB)". One job at a time; reading goes on meanwhile.
- **Second copy**: Settings, Data, "Second copy of the backups": a folder chosen from a list of the other drives that Windows shows (D:, E:, a USB stick), or none (default). After each daily dump the file is copied to `<drive>\ge-deal-tracker-backups\`; there too the last 14 and the first of each month are kept. When the drive is not there: "Second copy missing since 6 Dec: drive E: is not connected." No error loop, it is tried at the next dump. Nothing goes to a server or a cloud. The project folder is in OneDrive, but the backups are not, and that stays so.
- Status (`/api/status`) gains `lastRestoreCheckAt`, `lastRestoreCheckOk`, `secondCopyAt`, `secondCopyFolder`.

### 8.4 A port of its own for a copy

A copy must not use anything of the real app: not its program files, not its web files, not its database. Today it would: the real app runs from `src\GeDeals.Api\bin\Release\net10.0` and serves `web\dist` of this folder; `start.ps1` builds over both (`npm run build`, `dotnet build`) and leaves at once when that DLL runs; and the database cannot be chosen, because `Program.cs` adds the secrets file after the environment variables, so `ConnectionStrings__Default` cannot win over it. At start the app dumps, migrates and repairs the database it is given (`DatabaseStart`): a copy that believes it is on a copy but is on `ge_deals` would upgrade the real database.

- New setting `App:Port` (appsettings, or the environment variable `App__Port`), default 5080. `LocalOnly.Listen` and the origin check in `UseLocalOnly` take it.
- New setting `App:Database` (environment variable `App__Database`), default none: when set, the app uses the connection string of the secrets file with only the database name replaced, so the password is never typed or shown. The secrets file has no `App` section, so the environment variable is not overwritten. `Backup.FolderOf` then sends the dumps to `backups\daily\<name>` (exists).
- **Start guard**, the first thing `DatabaseStart` does, before the dump, the migrations and the repair: when the database of the connection string is `ge_deals` and `App:Port` is not 5080, the app writes "ge_deals belongs to the app on port 5080; set App__Database for a copy" and stops without opening a connection.
- A copy sends no Telegram message: with `App:Port` not 5080 a message is written to the log only.
- A copy is built into its own folders and started without `start.ps1`, which stays the script of the real app:
  - backend: `dotnet build src/GeDeals.Api/GeDeals.Api.csproj -c Release --artifacts-path .artifacts/copy` (its own `bin` and `obj`; nothing under `src\GeDeals.Api\bin` changes);
  - web: in `web/`, `npx vite build --outDir ../.artifacts/copy/web --emptyOutDir` (nothing in `web\dist` changes), served with the existing setting `WebDist`;
  - start: `App__Port=5081`, `App__Database=ge_deals_copy`, `Worker__Enabled=false` (exists: reads no site; it is also the default of a copy on another port, and `Worker__Enabled=true` makes a copy read), `WebDist=<folder>\.artifacts\copy\web`, then `dotnet .artifacts/copy/bin/GeDeals.Api/release/GeDeals.Api.dll`. README gets these steps.
- `web/vite.config.ts` proxies to `GEDEALS_API`, default `http://127.0.0.1:5080`.
- The extension stays on 5080: it belongs to the real app.

So a copy of the real data (restored from a daily dump into `ge_deals_copy`) can run on 5081 with reading off while the real app goes on, and nothing of the real app is built over, read by the copy's migrations, or written. This is how Part 4 looks at 0.10 on real data.

### 8.5 API and database

- `GET /data/health` → `DataHealthDto(ShopPrices, Shops, Listings, SeenIn2DaysPct, HistorySince, UsualFrom, InTwoOrMoreShops, NeedYou, Errors, LastRestoreCheck: {at, ok, counts}, SecondCopy: {folder, at, missingSince})`.
- `GET /sources` gains per source `SeenIn2DaysPct`, `UnknownStockPct`, `NotRecognisedPct`, `NewSinceYesterday`, `GoneSinceYesterday`, `SiteGoodsTrusted`.
- `POST /data/restore-check` → 202; 409 while one runs. `PUT /settings` gains `BackupCopyFolder` (from `GET /data/drives`, a list).
- New table `source_days`: `source_code`, `day`, `goods`, `seen_2d`, `unknown_stock`, `not_recognised`, `failed_runs`, `pages`; key (`source_code`, `day`). Written once a day at 06:00 Tbilisi, after the night round. About 275 rows a day.
- New table `backup_checks`: `id`, `at`, `file`, `ok`, `counts jsonb`, `problem text null`.

### 8.6 Tests

1. `DataHealthTests` (database): 10 items, 8 seen in the last 2 days → 80%; a site with 100 read and `siteGoods` 1 → `SiteGoodsTrusted` false and no share; with 400 → 25%.
2. `source_days` written once a day; a second run on the same day changes nothing; "since yesterday" = 12 new and 3 gone from two made-up days.
3. Each needsYou of 8.2 gives its text key and only its buttons (web test).
4. `BackupCheckTests` (a made-up database of `TestDatabase`, which never touches `ge_deals`): dump, restore into `…_restorecheck`, counts equal → ok, scratch database gone afterwards. A dump with one row of `shop_prices` removed after the count → not ok, with the table named. Not enough disk (a fake `DriveInfo`) → "Not checked" and nothing created.
5. Second copy: the file is copied; 16 daily files in the folder → 14 stay plus the first of the month; a missing drive → `missingSince` set, no exception.
6. Port: `App__Port=5081` → Kestrel listens on 127.0.0.1:5081 and the origin `http://127.0.0.1:5081` is allowed, `http://127.0.0.1:5080` is not. Without the setting: 5080 as today.
7. Database of a copy: with `App__Database=ge_deals_copy` the connection string names `ge_deals_copy`, its host, port and user are those of the secrets file, and `Backup.FolderOf` gives `backups\daily\ge_deals_copy`. Without the setting: the secrets file as today.
8. Start guard (pure, on the connection string and the port): `ge_deals` with port 5081 → refused, and `DatabaseStart` opens no connection, makes no dump and runs no migration (a fake `Backup` and a counting connection see nothing); `ge_deals` with 5080 → allowed; `ge_deals_copy` with 5081 → allowed; a test database of `TestDatabase` with any port → allowed.
9. With `App:Port` 5081, an alert is written to the log and not sent to Telegram (fake Telegram client gets nothing).

### 8.7 What was built differently (2026-12-07, in the working folder, not running)

- *`backup_checks` has a column `kind`* (`Restore` or `Copy`, as text): each second copy is a row too, so "missing since" is the first failed copy after the last good one, kept in the database and not in a file. The `file` of a copy row is the whole path of the copy, so that only rows of the drive chosen now count: after a change of the drive the page says "after the next backup" again. An index on (`kind`, `at`).
- *`source_days` has two more columns*: `at` (when the row was written) and `all_goods` (current and gone goods of the site). New since yesterday is the growth of `all_goods`; gone is new minus the change of the current goods, never below 0. Rows are written from 06:00 Tbilisi by a job `SourceDays` of the job runner, once a day (a second run finds today's rows and writes nothing). "Since yesterday" needs the row of today and the one of the day before, else it is not shown (so not before 06:00).
- *More in the DTOs than the plan named*: `DataHealthDto` has `Products` (the number the share of 2 or more shops is taken of), `RestoreCheckRunning`, and `LastRestoreCheck` has `file` and `problem`; `SecondCopy` has `problem`. `SourceDto` has `ShareOfSitePct` (only when `SiteGoodsTrusted`). `GET /data/drives` gives `DriveDto(Root, Label, FreeBytes, Removable)`: fixed and removable drives that are ready, without the drive of the backups.
- *The checked restore runs beside the job runner*, in the background (`BackupChecker.TryStart`), not as a job: reading goes on, and one check runs at a time (409 `running`). The Sunday check starts at 05:00 when today's backup exists and no restore check was made today.
- *Free space* is measured on the drive of the backup folder, where the scratch database also lives on this PC; needed is twice the size of the database.
- *Counts* are written only next to daily dumps (`<dump>.counts.json`, `{Before, After}`); a dump without them (made before 0.10) is restored and dropped, and the check says that it has no counts to compare with: "restored, nothing to compare with yet", shown as no failure (not in warning colour).
- *The scratch database* is `<database>_restorecheck` (so a copy checks into `ge_deals_copy_restorecheck`), created and dropped through the maintenance database `postgres`; `pg_restore --no-owner --no-privileges --exit-on-error`. It is dropped without "force" first: the server then stops an autovacuum worker of the restored database by itself, while "force" was refused for it in the full test run ("permission denied to terminate process"); "force" only when a connection of a stopped check is left.
- *Home block* `dataToday` is the tenth block, hidden at first; the server gives it like `brief` (no lines), the web asks `/data/health`.
- *Continue reading* in the table asks first, as on the card ("Continue reading …?").
- *Settings, Sites*: the view (Sites or Data health) is chosen from a list; the filter keeps its choice in the address (`?view=health&show=needsYou`), so the line of Settings, Data links to it. A site that is off for another reason (Shopify, adults) gets "Switch on" with the text of 0.8. A trouble that has no action of its own says that the app tries again at its next round.
- *A copy and Telegram*: `CopyTelegram` replaces the sender when `App:Port` is not 5080; the alert is kept with "Not sent: this is a copy of the app on port 5081", and Settings, Alerts does not show Telegram as connected.
- Tests: `DataHealthTests` 14, `CopyTests` 7 (port, database, guard), one more in `AlertServiceTests` and in `ShopMigrationTests`; web `data-health.test.tsx` 21.

## 9. SAME: the same product in several shops

**Story.** "Four shops sell the iPhone 15 128 GB. I want to see them on one line, with the cheapest first."

### 9.1 Model keys for devices

For new goods of the kinds phones, tablets, smart-watches and game-consoles only:

- Key = brand + kind + the facts `model` and `memory` (for smart-watches `model` and `watch-case`) that `ShopFacts.Read` already reads from the title for these kinds (`shop-facts.json`: the `model` fact has the words that say nothing in `skip`, the model words such as pro, max, plus, ultra, mini, fe, lite, slim, digital, se in `apart`, and "+" read as plus; `memory` reads "128GB", "128 GB", "128 ГБ", "8/128" as 128, "1TB" as 1024). Nothing else of the title, and no colour, no RAM. The brand is the item's brand, else the mark of the series. A small data file `shop-models.json` (new) holds only what the facts do not have: series marks (iphone and ipad → Apple, galaxy → Samsung, playstation and ps5 → Sony) and model synonyms (ps5 = playstation 5, "edition" says nothing).
- **Why not the existing `FactKey`.** Phones, tablets and smart-watches already have a key from these facts (`ShopIdentity.FactKey`, rule `same` in `shop-facts.json`). It is not used for pairs, and not changed, for three reasons. It joins by itself: `ShopIngestor.ByFacts` puts a new item into the one product of other shops with the same `FactKey` (prices at most `MostTimes` apart), and `ShopSorter.SortAsync` makes it again for every product it sorts; so a looser rule (brand from the series mark, no colour, no other words) would join products of different shops at the next read or sort, without the owner, which 9.1 does not want. It is null when no brand is found: products 102962, 103034, 107589, 123991 and 124121 of 'iphone 15' have none (review, read-only `psql`). And it carries the colour and every other word (it is built from all `facts` of the kind, not only from `same`): 12131 has `apple|phones|colour=blue;memory=128;model=15|`, so the same phone in two colours, or with "Dual SIM" in one title, gets two keys. The device key reads the same facts but only proposes.
- No storage in a phone or tablet title → no key. A title that rule A of 6.1 sends to a part kind → no key.
- A model key is made from title words, so it is a guess: it **joins nothing by itself**. Products with the same key, both New, in different shops and not joined yet, are the first candidates of the "Same product?" list (9.2); the owner joins them with `[Same]`. So no guess changes "cheapest", ideas or the budget, and nothing needs undoing. Colours stay on the items, and finds already fold them into one line.
- Laptops get no title key in 0.10 (too many variants of chip, memory and screen); they join by maker code as today.

### 9.2 "Same product?" list

Settings, Sites, Sorting, third tab **"Same product?"**: pairs that may be one product, 30 a day at most, for the owner to confirm.

- A pair: two products of the same leaf kind, the same brand, the same size if the kind has sizes, both New, sold in different shops, not joined, words of the titles at least 75% the same (after brand, colour and kind words are taken out), prices at most 1.5 times apart.
- First the pairs with the same model key (9.1), with the reason "Same model: Apple iPhone 15, 128 GB"; they need not pass the 75% of the words.
- Then the 24 barcodes that are split today because their titles name other sizes (audit), with the doubt "Same barcode, other size in the title".
- Then the kinds the owner chose ("What I want to see"), then the dearer pairs first (more money at stake).
- Each line: both titles, shops, prices and sizes side by side. `[Same]` (`POST /shops/same/join`, new, 9.4), `[Not the same]` (stored, never asked again), `[Skip]` (asked again in 7 days).
- `[Same]` cannot use the existing `PUT /shops/products/{id}/same/{other}`: it calls `ShopSorter.AnswerAsync`, which joins only two products that have the same `FactKey`, not null, and else gives 404. The pairs of this list mostly have none, or different ones (9.1). So the join has its own path: `ShopSorter.JoinAsync(a, b)` (new) does what `AnswerAsync(same: true)` does (the `Apart` lists merged, `ShopRepair.JoinAsync`, then `SortAsync`), without the `FactKey` condition, and only for a pair that passes the rules of this list at that moment. The existing PUT stays as it is for its own list ("Perhaps the same", by `FactKey`).

### 9.3 Honest wording

- A pair offered by its model key: "Same model by the titles: Apple iPhone 15, 128 GB. Same product?" with each shop's own title, so the owner can see what the key is built from.
- A product joined with `[Same]`: the product page lists each shop's own title. The budget of 0.9 (Careful) still takes only barcode or maker code joins; a join of this list counts as Normal. The page says so.

### 9.4 API and database

- `GET /shops/same?page` → `SameCandidateDto[](A, B, Score, ModelKey?, Doubt?)`. `POST /shops/same/join` `{a, b}` → 200 with the id of the product that has both now; 409 when the pair does not pass the rules of 9.2 now (another kind, a Used one, the same shop, joined already, said Not the same), 404 when a product is not there. `POST /shops/same/not` `{a, b}` → 200. `PUT /shops/products/{id}/same/{other}` as today, not used by this list.
- The device key goes into a new column `shop_products.device_key text null` (with an index), not into `model_key`: `model_key` folds the lines of finds into one (`FindService.PageAsync`, the colours of one product), so a device key there would fold the products of other shops into one line before the owner said yes.
- New table `shop_not_same`: `product_a bigint`, `product_b bigint` (a < b), `said_at`; key (a, b). `[Skip]` lives in the same table with `skip_until date null`.

### 9.5 Tests (`ShopModelTests`, pure; `ShopSameTests`, with the database)

1. "Apple iPhone 15 128GB Black" (skhivistore), "iPhone 15 128 GB (Blue)" (gstore), "Smartphone Apple iPhone 15 128GB Dual SIM" (usmobi) → one key; the three products stay apart and are the first pairs of "Same product?", with the model named. After `[Same]` (`POST /shops/same/join`) on two pairs: one product, 3 shops.
1b. Join without a common `FactKey`: a pair with both `fact_key` null ("iPhone 15 128GB" in two shops, items without a brand) → 200, one product with both items, the number of `shop_prices` rows unchanged. A pair with different `FactKey`s (`…colour=blue…` and `…colour=black…`) → 200, the same. A pair of two kinds, or with one Used → 409, nothing joined. The existing `PUT /shops/products/{id}/same/{other}` with the first pair → 404, as today.
2. "iPhone 15 Plus 128GB", "iPhone 15 Pro 128GB", "iPhone 15 256GB" → three other keys. "iPhone 15" without memory → no key.
3. "Samsung Galaxy S24 8/256GB" and "Samsung Galaxy S24 256GB" → same; "Galaxy S24+ 256GB", "Galaxy S24 FE 256GB", "Galaxy S24 Ultra 256GB" → others.
4. "Sony PlayStation 5 Slim Digital" and "PS5 Slim Digital Edition" → same; "PS5 Slim Disc" → another; "PlayStation 5 Pro" → another.
5. "Apple iPhone 15 128 GB, used, grade C" (Used) is never offered as a pair with a New one. Two products with the same `device_key` are two lines in `/finds` until `[Same]` (their `model_key` stays as it was). "Case for iPhone 15 128GB" → no key.
6. "Philips Airfryer XL 6.2 l black" 299 ₾ and "Philips Airfryer XL 6.2L" 319 ₾ in two shops → a pair. With 499 ₾ (1.67 times) → no pair. "Philips Airfryer XXL 7.3L" → no pair (other size).
7. `[Not the same]` → the pair never comes again; `[Skip]` → again after 7 days; at most 30 shown.
8. The barcode pair 4600699506577 (zgapari 200 ml, 2nabiji 200 g) is first, with the doubt.

**Measured after it runs** (Part 4, on the copy of 8.4): the number of pairs offered by a device key for phones, tablets, watches and consoles, and in a sample of 30 of them how many are really the same product, are written into TECHNICAL_SHOPS. Nothing is joined on the copy without a click. Before these numbers exist, no page promises them. 'iphone 15' offers at least two pairs that, once confirmed, make one line with 3 or more shops.

### 9.6 What was built differently (2026-12-07, in the working folder, not running)

- *Its own migration `Version010Same`* (after `Version010Health`), as each feature of 0.10 got one: `shop_products.device_key` with an index, and `shop_not_same` (`product_a`, `product_b`, `said_at`, `skip_until`; key (a, b), index on b). Both columns of `shop_not_same` point to `shop_products` with "on delete cascade"; every join first copies the answers of the product that goes to the one that stays, so that "Not the same" stays true of it: the copy is in `ShopRepair.JoinAsync`, which this list, "Perhaps the same" and the repair by names all use.
- *The key* is `brand|kind|model|memory=128` (of a watch `watch-case=46`; a console takes the memory only when the title says it, and a console key without memory is the same model as one with it: "PS5 Slim Digital" and "PlayStation 5 Slim Digital Edition 1TB" are a pair, named "Sony PlayStation 5 Slim Digital"). The brand is that of `ShopBrands.Of` (the item's, a known one in the title, or the series of a device), else a mark of `shop-models.json` (only `ps5` is not in `ShopBrands` already). A title with " + " or a word of `never` in `shop-models.json` (set, kit, bundle, refurbished, used, demo, outlet, …) has no key. A smart-watch needs its case. `shop-models.json` is part of `ShopFacts.Version`, so the keys of all stored products are written once by the existing job "Facts" after the upgrade (`ShopIngestor.Describe`, also at every reading).
- *One pair for each product, in its group*: within a model key, a barcode or (kind, brand, size), each product is proposed once, with the cheaper product of another shop whose words fit best. So 3 shops of one phone give 2 pairs, and two answers make one product of 3 shops.
- *Words*: the share is |same words| / |all words| of both titles, after brand, colour words (of the fact `colour`), the words of the kind and the size are taken out. Two devices with different model keys are never a pair by words, and in the kinds with keys a title with a `never` word (refurbished, demo, …) is never a pair by words with one without. A kind without a stored size (air fryers are not a measured kind of `ShopSize`) compares the sizes that `ShopSize.Parse` reads from both titles: "Airfryer XL 6.2L" and "Airfryer XL 7.3L" are no pair. A barcode pair needs the same kind, not the same size or brand.
- *30 a page, not 30 a day*: `GET /shops/same?page` gives 30 pairs a page with the total (`SameCandidatesDto(Lines, Total, Page, PageSize)`), like "Title and site disagree". Counting answers of a day was left out: an answer takes its pair away at once.
- *`[Skip]` has its own address* `POST /shops/same/skip {a, b}` (200, 404); `[Not the same]` is `POST /shops/same/not`. Both answer 409 `notAPair` for a = b. `POST /shops/same/join` answers 409 `notAPair`. `SameCandidateDto(A, B, Reason, Score, Model, Doubt, Kind, KindName)`: `Model` is the text of the key ("Apple iPhone 15, 128 GB"), not the key; `Reason` is `model`, `barcode` or `words`; `Doubt` is `otherSize` for a barcode pair.
- *The product page*: `ShopPriceDto.Title` (each shop's own title; shown under the shop when it is not the title of the product, never for a typed price) and `ShopProductDto.JoinedByTitles` (two shops or more, and one of them is there without the barcode or maker code of the product, `ShopRow.Sure`): the hint of "Where" then says that the Careful budget does not count them. This is true of every join by titles or facts, not only of "Same product?".
- Tests: `ShopModelTests` 15 (pure), `ShopSameTests` 12 (with the database; one of them pure, of the list kept), `ShopEndpointTests` 2, `ShopMigrationTests` 1; web `market.test.tsx` 2.
- *Not measured*: the number of pairs on real data and how many of 30 are really one product (Part 4, on the copy) were not counted in this step.
- *The model named* in a pair ("Same model by the titles: …") comes from the cheapest current title of each product that gives its key, with that shop's fields: the cheapest title need not say the memory. Without such a title the pair is not offered by its model (it can still come by barcode or words).
- *The list is kept 5 minutes* (`ShopSameCache`, one in the app): making it reads every current new price, and every page and click made it again. "Not the same" and "Skip" take their pair out of it at once; a join (here or in "Perhaps the same") makes it again at the next look; a new reading shows within 5 minutes. How long making it takes on real data is not measured yet (Part 4, with the pair counts).

## 10. Tables: one migration `Version010`

After `20261206030254_Brief`. Only additions. Read the warning about `dotnet-ef` in TECHNICAL.md, section 11, before making it.

| Table | Change | Feature |
|---|---|---|
| `shop_lists` | `moved_to text null`, `moved_at timestamptz null`, `closed_on date null` | `SITES` |
| `sources` | `no_robots_answer text null` | `SITES` |
| `settings` | `repaired_010 boolean not null default false` | `RIGHT` |
| `finds` | `cheap_for_kind boolean not null default false` | `KINDS` |
| `shop_items` | `list_page smallint null`; `round_seen_at timestamptz null`, filled from `seen_at` for the items with a `list_key` (a new column filled once; no old column changes) | `NOW` |
| `shop_updates`, new | 7.5 | `NOW` |
| `collection_runs` | `update_id int null` → `shop_updates`, on delete set null, with an index | `NOW` |
| `source_days`, new | 8.5 | `HEALTH` |
| `backup_checks`, new | 8.5 | `HEALTH` |
| `shop_products` | `device_key text null`, with an index | `SAME` |
| `shop_not_same`, new | 9.4 | `SAME` |
| `settings` (jsonb, no migration) | `BackupCopyFolder` | `HEALTH` |
| enums stored as text, no migration | `SiteTrouble.NoRobots`, the fact `farFromKind` (a moved list is no `SiteTrouble`: it is `shop_lists.moved_to`) | `SITES`, `RIGHT` |

- The repair of 5.1 is code at the start, not a migration, and changes only named rows.
- `analytics` views: their column lists stay.
- `ShopMigrationTests`: all old tables have the same content after `Up`; `Down` drops what was added and leaves the rest. Then once on a copy of a real daily dump (`ge_deals_copy`, 8.4), never on `ge_deals`.

## 11. Endpoints and DTOs

All below `/api`. Wrong input gives 400 with the field. `web/src/api/types.ts` is written with the DTOs (`ContractTests`).

| Request | Feature |
|---|---|
| `GET /sources` (+ `Moved`, health fields), `POST /sources/{code}/no-robots`, `POST /sources/{code}/lists/{list}/leave-out` | `SITES`, `HEALTH` |
| `ShopPriceDto.Facts` + `farFromKind`, `ShopProductDto.SoldOutSince` and `SoldOutWhenFirstSeen`, `ListingDto.StaleSince` | `RIGHT` |
| `GET /shops/unsorted?tab=disagree` | `KINDS` |
| `POST /shops/updates/estimate`, `POST /shops/updates`, `GET /shops/updates/{id}`, `GET /shops/updates`, `POST /shops/updates/{id}/stop`; `SeenAt` on prices | `NOW` |
| `GET /data/health`, `POST /data/restore-check`, `GET /data/drives`, `PUT /settings` + `BackupCopyFolder`, `/status` + restore and copy fields | `HEALTH` |
| `GET /shops/same`, `POST /shops/same/join`, `POST /shops/same/not` | `SAME` |

## 12. The work

Four parts, one after the other. Test first, small steps. At the end of each part: its tests, then a review of the own changes. What was built differently goes into TECHNICAL_SHOPS.md as section 28, and the plan gets a section "What was built differently".

### Part 1: backend

1. The settings `App:Port` and `App:Database` and the start guard of 8.4 first (small, and Part 4 needs them). Tests of 8.6, 6 to 9.
2. `SITES`: redirects and robots in `SiteClient`, `moved_to` and `closed_on` in `ShopReader` (closed lists out of `LoadAsync`), `RawStore.SaveFailedAsync` on `PageChanged`. Tests of 4.6, 1 to 12.
3. `RIGHT`: the battery and cycles rule in `ShopConditions`, the repair, the band in `ShopVerdicts`, sold-out since, stale ads. Tests of 5.5.
4. `KINDS`: rules A and B in `ShopKinds.Of` (C was dropped, see 6.6), `shop-kinds.json` (`part`, `laptop-accessories`), `cheap_for_kind` in `FindWriter`. Tests of 6.5.
5. `NOW`: `list_page`, `shop_updates`, the reserve in `ShopPlan`, the order in `ShopReader.NextAsync`, storing through `ShopIngestor` only, and `round_seen_at` in `WasSeenAsync` and the whole check, so that the round is left alone (7.2). Tests of 7.6.
6. `HEALTH`: `source_days`, `/data/health`, restore check and second copy. Tests of 8.6.
7. `SAME`: `shop-models.json`, the device key from the facts, the candidates, `ShopSorter.JoinAsync` and `POST /shops/same/join`. Tests of 9.5.
8. Migration `Version010`; DTOs and `types.ts`.

### Part 2: sites (the only part that asks websites)

For each site of 4.3, one at a time: robots.txt first and obeyed; at most 20 GET requests, at least 5 seconds apart; no login, no form, no way around a refusal, block or captcha. A site whose robots.txt or terms forbid reading stays off and is named. Fix its row or reader with a saved page and a test. Nothing is switched on by the developer: a site that was stopped or never read stays so until the owner says.

### Part 3: web app

1. Update now on the product page, the find page and the site card, with the estimate dialog; the age of every price.
2. Settings, Data: the line of 8.1, the backup check and the second copy. Settings, Sites: the table view, filters and the one action per row.
3. Sorting: the tabs "Title and site disagree" and "Same product?".
4. Texts in `en.ts`, English only (Georgian only as data and search words). Every choice from a list. Mock data for every state and every empty state. By eye: 360, 768 and 1280 px, light and dark, keyboard only.

### Part 4: a look at real data without writing it

Restore the newest daily dump into `ge_deals_copy`, build the working folder into `.artifacts/copy` and start it on port 5081 with `App__Database=ge_deals_copy` and `Worker__Enabled=false`, exactly as in 8.4 (never with `start.ps1`, never into `src\GeDeals.Api\bin` or `web\dist`). Before anything else, its log must name `ge_deals_copy` and the dump of `backups\daily\ge_deals_copy`; if it names `ge_deals`, stop it at once. Then look: the repair counts of 5.1, the kinds of 6.5 ("Measured after it runs"), the joins of 9.5, Data health. GET requests to port 5080 for comparison. `ge_deals` and the app on 5080 are never touched. Drop `ge_deals_copy` afterwards. If the machine does not have the memory for both apps at once, say so and look at the copy alone.

### Environment for all

- One heavy thing at a time (about 2 GB free memory). If a run is killed for lack of memory, say so; do not retry in a loop.
- Backend, from the project folder: `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1; dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<name>` (about 25 minutes). While working: one test project with `--filter`. Delete `.artifacts/<name>` afterwards.
- Web, in `web/`: `npx vitest run <files>` while working, then `npm test`, `npm run lint`, `npx tsc -b`, one after the other.
- The app on port 5080: GET only. Never stop, restart or rebuild it, never run `scripts/start.ps1` or `scripts/stop.ps1` for it, never write to `ge_deals`. Never print what is in `.secrets`. No commit. No new packages.

## 13. Acceptance: what a person can try

On the copy (Part 4) and, after the owner upgrades, on the real app:

1. Settings, Sites, Needs you: zoommer, ispace, mydepo, iptech and gn have no "HTTP 301/302/308" error; a moved list says where it moved. littentree, ebuy and momitane ask "Read it without a robots.txt?" with Yes and No.
2. A product of Breezy says Used; 'iphone 15' (new) shows no "used, grade" line and no "Battery … Cycle" line (the gadget.ge ones say Used).
3. pronet.ge's 883,530 ₾ camera says "Check it first" and is no cheapest price anywhere.
4. 'macbook': the first page has only laptops; "Laptop accessories" is in the kinds at the side. 'bicycle': no line under 10 ₾ on the first page. 'nutella': the cake is still in Plants (no rule C, see 6.6); the owner chooses its kind on the product page.
5. A product in 3 shops: Update now shows the estimate with pages left; after it, each read shop says "seen 1 minute ago"; a stopped shop says why.
6. A search: Update now reads at most 3 pages a site and 10 sites. A site: at most 20 pages.
7. A site with no pages left: "From 00:00 again." and Do it first tomorrow.
8. Settings, Data: the line of 8.1; Check the newest backup now ends with "all rows there" (or, while the newest dump is one of 0.9, "restored, nothing to compare with yet"); choose a second drive and see the copy after the next dump.
9. Start a copy on 5081 next to 5080 as in 8.4: both answer, the real one goes on reading, the copy's log names `ge_deals_copy`, and `src\GeDeals.Api\bin` and `web\dist` have the same dates as before. Started with `App__Port=5081` and no `App__Database`, the copy refuses to start.
10. Same product?: 'iphone 15' shows a line with 3 shops; one pair confirmed with Same joins them; Not the same never comes back.
11. Nowhere does a page say "now" for a price that was not read now.

## 14. Not built, and why

| Idea | Reason |
|---|---|
| Larger pages and sitemaps for the whole catalogue | Each site must be checked against robots.txt and terms first; `HEALTH` shows which slow sites are worth it (section 3) |
| A change rate per list | 18 price changes so far; measure after two weeks |
| Stock from more page data, back-in-stock events | Judged from 2026-12-19; `HEALTH` shows the unknown share per site for the next version |
| Merging same-title rows within a shop | Mostly real variants (audit) |
| Pack detection ("12 x 1 l"), names with flavour | Few goods; the price band of 5.2 already keeps the 12 l milk from being cheapest |
| Title model keys for laptops | Too many variants; maker codes join them today |
| Switching on sites | Only the owner does that: 23 readRules (imart.ge 150,000 and primeshop.ge 150,400 goods among them, and the tyre sites), 11 Shopify (D1), 11 blocked |
| More grocery chains | Most chains are only read through ekalata.gov.ge offers; a new reader needs site research (next version, after `HEALTH` shows where the gaps are largest) |
| Second-hand boards that refused us | They said no (403). Never worked around |
| Anything abroad, a server, the cloud, accounts | The owner's choice for now. The port setting and the second backup copy make a later move easier without starting it |

## 15. Risks and open points

- **A moved list can be another list.** A 301 to the same site is followed for that page only after robots.txt allows it, and the cards must still be readable; when a moved list brings fewer than half of its last round, `FewCards` says so as today.
- **No robots.txt is no permission.** The owner decides after reading the rules; the pause and the daily pages stay. When the site adds a robots.txt later, it counts from then on. While the question waits, the site is not asked at all, robots.txt included, so a real robots.txt that comes meanwhile is only seen after the answer: Yes reads robots.txt again before any page, and its rules then count; No switches the site off, and switching it on again asks robots.txt first. Asking robots.txt of a waiting site once a day is an open point for 0.11.
- **Rules A to C can move a real product.** "Title and site disagree" lists every move, and one click puts it back. The measured counts of 6.5, per rule, site and top group with the 2% ceiling, decide whether the rules stay.
- **The price band hides nothing,** but it can put a real price behind "Check it first", and such a price is never cheapest and never an idea. The words say why; the unit band is 10 times, not 3 (5.2), and Part 4 holds both bands to a ceiling of 3%.
- **Update now uses pages of the round.** The reserve is 1/20 of a site's day, and an update never takes more than the free pages. A round that is already long gets at most one day longer: watch `roundDays` in `HEALTH` for two weeks. A site update reads pages that the round reads again later (7.2): it does not move the round, so that the round's proof of what is gone stays its own (`round_seen_at`).
- **A 404 still holds back "gone" on its site.** A list whose page answers 404 or 410 stays in the round and is asked again every round (today's behaviour, `ShopReader.ReadAsync`), so it never gets a new proof and `GoneAsync` marks nothing gone on that site. 0.10 closes only the lists of 4.1 (redirects, `leave-out`); closing a list after a 404 on two days is an open point for 0.11, once `HEALTH` shows how many lists answer 404.
- **A restore check needs free disk** (about twice the database, 1.1 GB today). Without it the check says so and does not run.
- **Model keys can match variants that differ** (a regional version, a refurbished one sold as new). So a key only proposes a pair; the owner joins it with `[Same]` after seeing each shop's title. A join that the owner made cannot be split in 0.10 (as today: there is no endpoint for it); `[Not the same]` only stops a pair before it is joined.
- **Nothing of 0.10 is proven on real data** until Part 4. The upgrade is the owner's decision, as before, with a dump before the update (exists).

## 16. Features

In build order (the port setting of `HEALTH` is the first step of Part 1, because Part 4 needs it).

| Key | Feature | Section | Database |
|---|---|---|---|
| `SITES` | Broken sites back: same-site redirects followed and stored, a robots.txt that is a web page asked of the owner, readers of changed pages fixed, failing answers kept (scrubbed), closed lists out of the round | 4 | `shop_lists.moved_to`, `moved_at`, `closed_on`; `sources.no_robots_answer` |
| `RIGHT` | Wrong data put right: a battery and cycles rule, used rows stored as new (about 99: breezy, gadget.ge) and their periods, 26 twins, prices far from their kind, unbelievable old prices, sold out since, stale ads | 5 | `settings.repaired_010` |
| `KINDS` | The product before its accessories: part kinds beat device kinds, the title wins over a clearly wrong category, far-too-cheap lines last, a list of what moved | 6 | `finds.cheap_for_kind` |
| `NOW` | Update now for one product, one search or one site, within the daily pages and the pause, with an estimate and the age of every price | 7 | `shop_items.list_page`, `shop_items.round_seen_at`, `shop_updates`, `collection_runs.update_id` |
| `HEALTH` | Data health per site and for the whole database with one action per site, a checked restore and a second copy of the backups, and port and database settings with a start guard, for a copy beside the real app that never touches `ge_deals` | 8 | `source_days`, `backup_checks` |
| `SAME` | The same product in several shops: device model keys for phones, tablets, watches and consoles that only propose pairs, and a "Same product?" list where the owner joins them (`POST /shops/same/join`) | 9 | `shop_products.device_key`, `shop_not_same` |

## 17. After the play and the technical review (2026-12-07, in the working folder, not running)

Changed, each with a test:

- **SITES, a list sent home or to another list closes only on a second day** (4.1 said: at once). A site in maintenance can answer every page with a 301 to its home page for some hours, and one such hour closed every list read in it for good, with no way back in the app. Now the first 301 or 308 of a first page to the home page or to another list reads the page as empty and keeps the day in `shop_lists.moved_at` without `moved_to`; the list is closed only when its first page is sent there again on a later day. A normal read in between forgets the first day. No new column. `ShopMoveTests` (one more, three changed); "gone" on such a site comes one day later.
- **The three sites of the play that fail with HTTP 302**: happyday.ge ("robots.txt: HTTP 302."), safesept.ge ("robots.txt: HTTP 302.") and pmcgroup.ge ("all, page 1: HTTP 302."), errors on 2026-12-07 without needsYou. 0.10 follows a 302 on the same site (4.1) and the redirect of robots.txt (at most 5); whether these three go to their own site or elsewhere is **unverified**: no request was sent to them. Look at them in Part 4.
- **NOW**: a page that the site sends to another list of the site is read as empty, as in the round, so its goods are not stored under the list and page of the item (`ShopReader.ReadStepAsync`). robots.txt is checked at the address that is asked: for a list that moved for good on its site that is the new address, in the plan (`StepOf`, `SiteSteps`) and before the request, so a forbidden new address stops nothing (7.2, test 11). Tests in `ShopUpdateTests`.
- **NOW, the screens**: a shop line says "Same price." or "New price: 1,449 ₾ (was 1,499 ₾)." and only once the product was read again from the database (until then "Reading…"); a page opened after the update still says "Read again.". The same update asked again within 10 minutes offers "See that update", which follows the earlier one on the page, instead of a second [Update now]. "Until then every price stays as it is in our database" only when nothing can be read now. A price that the app does not read is named by its shop, with "Your own price: not read by the app."
- **HEALTH**: the table of Data health no longer widens the page (its region is the positioned parent of the text for screen readers), and "What you can do" is its second column. A site with an error and no needsYou says "Last read failed: robots.txt: HTTP 302. Nothing to do: the app tries again at its next round." While a backup is checked, `/data/health` is asked every 30 seconds, not every 3. "Data today" says "N pairs of "Same product?" to check" with a link, and Settings, Sites has the same link beside "Not sorted". The summary of shops counts "need you" with the rule of Data health (a trouble in needsYou): "Shops: … N need you: N for their rules, N stopped, N for another trouble."; the state of a card that was "Needs you" is now "Another trouble".
- **SAME**: a product is compared with the 20 next cheaper products of its group at most (`ShopSame.MostCompared`), so a large brand in one kind is no longer compared two by two. A twin that is 21 or more places cheaper within the 1.5 times is not proposed. A memory of 1,024 GB or more is named in TB ("Apple iPhone 15 Pro, 1 TB"), and the prices of a pair keep their tetri (3.50 ₾). `ShopSpeedTests` times `shops/same` too; it was **not run** in this step.
- **KINDS**: "car tyres", "car tires", "მანქანის საბურავი" find the kind Tires; "პლეისთეიშენი" and "პლეისტეიშენი" find game consoles and make device keys as "playstation". With fewer than 5 lines, "Who sells such things" stands above the lines, with its buttons. The database still holds few tyres and consoles: that is what the line says, and only the owner can switch on the tyre sites that wait for their rules.
- **The mock**: "Best first" puts a price far below its kind last, as `FindService` does. Its second copy is on F:, a drive that is not connected, and a drive chosen later has no copy until the next backup. `npm run dev:mock` (and `npm run dev`) resolve the packages under OneDrive (`preserveSymlinks` for the dev server, as for the tests).

Not changed, with the reason:

- **Continue reading stays on the card of a site that refused or forbade us.** Resuming asks once, normally, reads robots.txt first, and stops again at the next refusal; it is the owner's only way to try a stopped shop again (PLAN_MARKET 4.3: "Stops for good until Continue reading"). The Data health row keeps the extension as its one action, as 8.2 says.
- **Update now does not ask page 1 of a list for an item whose page is not known yet.** The item is on page 1 only by chance, so it would cost two pages of the day for mostly "Not on its page any more". The estimate already names the day on which the round learns the page; [HANDOFF](HANDOFF.md#next-steps) says that after the upgrade most goods can be updated only after the round of their list.
- **An update of a product still reads the price that the owner marked "It is something else".** That price stays on the product page, marked, and a new price there ends the answer (`ShopVerdicts.IsOther` compares the price): reading it is not for nothing.
- **The sleeve stays in Laptops in the mock**: it is the made-up example of a price far from its kind that the rules did not move.
- **`/data/health` was not added to `ShopSpeedTests`**: it needs the shop reader of the API (`RoundsAsync`), which that test of the valuation project does not have. It is polled 10 times less while a backup is checked.

## 18. What was built differently

All six features are built, in the working folder. None of them ran on real data: Part 4 of section 12 (a copy of `ge_deals` on port 5081) was not done. The changes that a user or the next developer should know:

| Plan | Built |
|---|---|
| One migration `Version010` (section 10) | Six, one for each feature, each only adds: `20261206115645_Version010Sites`, `20261206183000_Version010Right`, `20261206183530_Version010Kinds`, `20261206214401_Version010Now`, `20261207002153_Version010Health`, `20261207021700_Version010Same`. Also `shop_items.overruled_kind`, `backup_checks.kind`, `source_days.at` and `all_goods`, which section 10 does not name. `Version010Now` has no migration test of its own |
| `SITES`: a 301 to another list or to the home page closes the list at once (4.1) | Only a first page that moved for good (301, 308) stores or closes anything, and a list sent home or to another list closes only when it happens again on a later day (17). A 302 or 307 is read as an empty page. "Read it again" stands beside "Leave it out" (4.7) |
| `SITES`: fix the readers of 14 sites (4.3) | Only protools.ge is fixed; handcraft.ge reads its list in a test. The other 12 were not asked and are not fixed: they wait for the failed pages that 0.10 keeps once it runs (4.7, HANDOFF next steps) |
| `SITES`: failed pages under the project | In `%USERPROFILE%\ge-deal-tools\failed-pages`, outside OneDrive, 7 days (4.7) |
| `RIGHT`: a piece band of 30 times and a unit band of 10 times (5.2) | A piece band of 100 times, without rest kinds such as "other"; the unit band was dropped, because about half of what it flagged were real goods. 357 of 179,438 items flagged (0.2%), counted with SQL ([TECHNICAL_SHOPS.md, 28.1](TECHNICAL_SHOPS.md#281-right-prices-far-from-their-kind-measured)) |
| `RIGHT`: a twin is left out (5.1) | Left out with no checked price, a state of its own; its history stays (5.6) |
| `KINDS`: rules A, B and C (6.1) | No rule C: it moved real goods into other groups (210 artists' paints into building paint). Rule A has a price limit per device kind (`deviceFrom`), and a device list gives no device to something for it. 1,505 of 221,271 stored goods change kind (6.6, [TECHNICAL_SHOPS.md, 28.3](TECHNICAL_SHOPS.md#283-kinds-the-product-before-its-accessories)). The Nutella cake stays in Plants |
| `NOW`: updates first within a site, before its tracked goods (7.2) | Before the whole round of every site. A search updates the page that is shown, not page 1. Not built: "Look again" beside a typed price, and the line of the age of a search. More reasons why not now. An update cut off by the daily copy or a stop is never left "Reading": a site that read nothing waits again, one that read pages ends "Partly" (7.7) |
| `NOW`: the reserve of 1/20 of a site's day | No minimum of 1: none for a site with fewer than 20 pages a day (7.7) |
| `HEALTH`: the restore check as a job | Beside the job runner, one at a time, so reading goes on. Dumps made before 0.10 have no counts: "restored, nothing to compare with yet" (8.7) |
| `SAME`: 30 pairs a day | 30 a page; `[Skip]` and `[Not the same]` have addresses of their own. A product is compared with at most 20 cheaper ones of its group. The list is kept 5 minutes (9.6, 17) |
| Extension stays as it is (section 3) | Version 1.3: it knows the words for a price far from its kind. Still port 5080 |
| `start.ps1`, `vite.config.ts` name 5080 (section 2) | `start.ps1` is unchanged and starts the real app only. A copy is built and started by hand ([README](../README.md#run-a-copy-beside-the-app)); `GEDEALS_API` points the web proxy at it |

**Not done, as far as the records show**: Part 4 (the look at a copy of the real data), the counts that it was for (the repair, the far prices with the C# code, the pairs of "Same product?" and how many of 30 are right), the time of the first start, and `ShopSpeedTests`. The checks that were made and the test numbers: [HANDOFF.md](HANDOFF.md#what-was-checked-in-010).
