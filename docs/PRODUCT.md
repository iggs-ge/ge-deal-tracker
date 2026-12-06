# GE Deal Tracker — Product Document

> Status: **v0.6** (2026-12-03) = v0.5, which is built, and "Save this page" (3.7). v0.5 changed the product flow, the advice and the size of the market we look at. Why: [PRODUCT_REVIEW.md](PRODUCT_REVIEW.md). How: [TECHNICAL.md](TECHNICAL.md). What is built today: [HANDOFF.md](HANDOFF.md).
> This is the second-hand market. **New goods in shops (0.7): [PRODUCT_SHOPS.md](PRODUCT_SHOPS.md).**
> Scope: **Georgian market first.** Foreign sources are parked (section 14).
> Anything marked **(unverified)** must be confirmed before we rely on it.

---

## 1. What we are building

A tool for a person in Georgia who wants to buy something cheaply, for themselves or to sell it again. It **watches Georgian marketplaces, keeps every price over time, and says what is worth buying, where, for how much, where to sell it, and how sure it is**.

| Deal type | Example | How we find it |
|---|---|---|
| **Underpriced listing** | A used phone for 1,400 GEL while the same model usually costs 1,900 GEL | Compare it with really similar listings |
| **Motivated seller** | A car whose price was lowered 3 times in 2 weeks | Price history of the listing |
| **Cross-site gap** | The same kind of flat is 12% cheaper on one site | Compare the same kind across sites |

The **core asset is the price history**. No Georgian site keeps one. They overwrite the price when a seller edits it.

**The whole market, one product.** Cars, homes, wheels, phones, chairs, tools: one flow, one set of rules, one database. A new kind of product is data, not code (section 7).

**What it is not**
- Not a public website and no re-publishing of listings.
- Not an auto-buyer. It advises, a person checks the item and decides.
- Not a contact harvester. No seller names, phones, user ids or plates, and no descriptions or photos.

---

## 2. Who uses it, and what they ask

| Person | Question | Answer in the app |
|---|---|---|
| Has some money, does not know what to buy | "I have 1,000 GEL. What is worth buying?" | Home with budget, city and size (3.1) |
| Wants one thing | "A Prius 2016. What is a good price, and is there one?" | Product page (3.2), live check (3.3) |
| Found something | "They ask 14,800. Is it good?" | Check a price (3.4) |
| Buys a home | "Is this price fair for this area?" | First line of every listing (3.5) |
| Resells | "What is left after my costs? What is the most I can pay?" | Plan with own costs (3.5), My purchases |
| Waits | "Tell me when a good one appears" | Watch this (3.6) |
| Is on a marketplace already | "Which of these are cheap?" | Save this page (3.7) |

---

## 3. Flows

### 3.1 First visit and "What is worth buying"
1. The home page asks one thing: **"What are you looking for?"** A search box, tiles for the kinds of product, and a budget field. No setup, no sites, no rules.
2. Below it, for every kind of product at once: **at most 5 good deals**. When there are none it says **"No deal we can stand behind today"**, why, and since when nothing new was read.
3. **Kinds of product worth looking at**, for example "Michelin tires: 4 good deals, from 180 GEL, usual return 22%". Ranked by believable return, how many are offered, and how fast they go once there is history. Filters: budget, city, and how hard it is to move (small, medium, large; vehicles and homes apart).
4. **Cheap, check them first**: clearly a second list, at most 5. Each says when it was last seen, so this list also helps while the sites are stopped.
5. **What we can and cannot see** in one sentence, with a link to the category tree: "Today we read some goods. We do not read cars, car parts or new flats, because those sites have stopped us." It stands directly under the tiles, also on a phone.

A budget that is too small for what we have says the lowest price we know, and never "try more money".

### 3.2 One page per product
Search ("prius", "ვაკე 2 ოთახი", a pasted link or listing number) or category, then make, area, size and so on. **A search always leads somewhere**, also for things we have never seen: "Toyota Prius 2016" opens Cars with these filters, and the page says which site has stopped us and what works now. When we do not understand a word, we show the main kinds of product to choose from.

A tile that holds different kinds of things (Vehicles, Tires wheels and parts, Phones and tablets, TV audio and games) first shows what is inside and what is worth buying there. It is one tap more, and nothing is left out.

The page shows:
- The good deals now, then cheap ones to check, then **other offers**: the best of the ordinary ones with an honest word ("only at a lower price", "normal price"). Who wants one Prius for themselves always sees the cars, also on a day without a good deal.
- The **normal price as a range**, from how many listings, and how sure we are. Always for one exact kind, with its name: "Prius 2016, hybrid, customs cleared: 17,000-21,000 GEL". Years, sizes and cleared or uncleared cars are never mixed into one price. The other kinds in the choice are listed below, each with how many there are and its own price, or why it has none ("3 listings, too few", "prices too different").
- The most to pay, where it is cheapest, where to sell.
- **Watch this** and **Check now**. Own prices.
- When there is nothing: the true reason (the sites are stopped, we have not found this category on a site yet, not read yet, or nothing like this found) and what works now.

### 3.3 Check now: live check of one product
Opening pages, searching and checking a price never call another site. **Check now** is the only button that starts a reading, and it runs as a background job.
1. Choose and narrow down the product.
2. Before the start the app says which sites it will ask, about how many pages and how long, and how much of today's limit is left. Stopped sites are named, and so are sites where we do not know the category yet. **It reads only the category that was chosen**: for laptops never phones, for tires never car parts. When none can be read, "Check a price" and own prices are offered instead.
3. It runs ahead of other background reading, shows progress and first results, and can be stopped. The customer can leave the page.
4. It reads enough similar listings for a fair price, not only those under the price filter. The end is: best deals with reasons, other offers that match, the most to pay and the number of listings, or "not enough data".
5. **Just this once**: results are temporary, kept apart from the history and removed after 24 hours. **Save and follow**: stored with history, read again at a chosen interval, with alerts. The first can become the second while the results exist. Listings that are known already always continue their history.
6. A check of the same product in the last 30 minutes is shown first, with the offer to check again.

### 3.4 Check a price
For something found anywhere: on a stopped site, on Facebook, in the street.
- Enter the kind of product, a few details and the price. The form asks for what decides the price and no more: for tires also if the price is for one or for a set, for flats how many floors the building has. A link can be noted; the app never opens it. A link or number of a stored listing opens that listing.
- Answer: good deal, cheap (check it first), only at a lower price, normal, expensive, or an honest "not enough data", with reasons, the most to pay, the first offer, and the profit after the customer's costs.
- **Own prices.** The customer can add prices they saw or paid, for example five Prius prices from a site that stopped us. From 5 similar ones on the app calculates with them. For goods without a brand or model, such as a chair, the customer decides what is similar: 5 own prices of the same kind of thing in the same condition are enough. They are always marked "your own price", listed apart, and never mixed into the market prices, good deals or alerts. Confidence stays low.

### 3.5 One listing
1. Where its price stands: "12% below 26 similar ones. Similar ones ask 355,000-470,000 GEL".
2. What to do: "Offer 14,050 first. Do not pay more than 14,800." Where the condition is not known, the condition is in the same sentence: "If it is in the same condition as the others: … Take off what the repair costs." A normal price also gets its most to pay, for who wants to sell it again.
3. What stays for me: only after costs are entered. The button "Enter costs" opens a dialog with the names of typical costs and empty amounts, for this one (preselected) or for more. The second choice says what it changes: "For all property: flats, houses, land, shops". A saved repair per m² never counts for land. Until then: "Room for your costs and profit: 2,775 GEL".
4. Why: similar listings as a short table, price history, how long it has been online, price drops.
5. **What we checked** and **Before you pay** (section 8).
6. "I bought it" puts it into My purchases.

### 3.6 Watch this
One button on a product or a search. It creates the watched product with the rule "good deals" and the usual sites. It says how often the sites allow us to look: on ss.ge about 3 times a day for everything together.
- **What we tell**: good deals. For property from ss.ge, for all land, shops and hotels, and for goods that are only alike by their titles we can never prove a good deal, so there we also tell about **cheap ones to check**, and call them that. Suspicious prices and old ads give no message.
- The first look records what is there and sends nothing, because the customer has just seen that page.
- The number starts at 0. What the old rules of v0.4 found is kept, but no longer offered.
- Later finds are counted at the top of every page and, when connected, sent by Telegram. A tap on the number opens **New finds**: what was found, for which product, why. Opening the list makes them seen, and the number goes back to 0. "Not interested" hides one.

### 3.7 Save this page
Most marketplaces do not let the app read them. The customer can still look at them as always. With one click the app remembers the listings on the page that the customer has open. **It is the main way to fill the app with cars, phones, parts and new flats while the sites are stopped.**

1. Once: install the small extension in Chrome. The page "Save a page" in the app shows how.
2. Open a marketplace, search, look at the results. Click the extension.
3. **First look, nothing is stored.** The window says how many listings it recognised, shows their names in English and their prices with currency, which are new and which have another price than last time. It also says how many it could not read, and why: "3 show two prices", "28: press F5 and click again".
4. One question: "Did you sort or filter this page by price or discount?" When the app sees it by itself, it says so instead of asking.
5. "Save". The window says what was saved and links to the listings in the app. After some seconds they have advice, with the same rules as everything else. Saving the same page another day continues the price history.

**What the customer is told**
- Listings from a page sorted or filtered by price are judged, but **do not change the normal price**. Otherwise the cheapest twenty would be "normal". For a normal price save some ordinary pages, best "newest first": it needs at least 12 similar listings.
- A wrong answer can be taken back in the same window, or later when a page with these listings is saved again. The listings stay, they only stop counting for the normal price.
- A page that was opened more than half an hour ago is not read. F5 first, because its prices can be old.
- When the ad does not say the side of the wheel, every amount begins with "Only if the wheel is on the left". When customs, engine or gearbox is missing, it is named as the reason why we cannot compare.
- "You saved it on 3 December" instead of "last seen". The app does not look at it again by itself. After 3 days a listing is no good deal any more until it is saved again, and the app does not notice when it is sold.
- A saved page does not make a site readable. It stays "stopped".
- We could not read what the terms of these sites say about saving listings. Read them first (links in the app), and save only for yourself.

**Limits**

| It does | It never does |
|---|---|
| Reads the one page that is open, after the click | Opens pages, scrolls, goes to the next page, repeats itself, runs in the background |
| Sends the listings to the app on this PC | Asks the site for anything, or sends anything elsewhere |
| Keeps title, price, place, details, link | Keeps names, phones, messages, descriptions, photos. Uses logins or cookies |
| Says when it does not understand a page or a price | Guesses a price |

- Sites: myauto.ge, mymarket.ge, myparts.ge, myhome.ge, ss.ge (property), autopapa.ge. gancxadebebi.ge is read by the app itself.
- How well it reads a site is known only after the first click of a person there **(unverified)**. For myauto only what stands on the cards counts: a car whose card does not say the engine, the gearbox, the customs state or the side of the wheel is at most "cheap, check it first", and without the fuel it cannot be compared.
- Chrome on a computer (and browsers that accept its extensions). Not on a phone.
- It is for a few pages of what the customer is really interested in, not for copying a site.

---

## 4. Screens

| Menu | Content |
|---|---|
| **Second-hand** (until 0.6 "Good deals", the home page; the menu and the home page of now: `PRODUCT_SHOPS.md`, 6.1 and 6.2) | 3.1. Product pages, categories and live checks open from here. "New finds" opens from the number at the top |
| **Check a price** | 3.4, earlier checks, own prices |
| **Prices** | Normal prices per group and how they change |
| **My purchases** | What was bought, costs, sale, real profit, how good our estimates were |
| **Save a page** (no menu entry) | 3.7: how to install, the sites with the last save, links to their terms. Opened from every place that says a site is stopped, and from Settings, Sites |
| **Settings** | Watch list · alerts and rules · sites (on or off, pause, daily limit, pages used today, stop and its reason) · whole market on or off per category with coverage · backup time, database size, CSV export · light or dark |

**Style**: clean, Apple-like. White space, neutral colours, one blue, large clear numbers, system fonts, light and dark, small soft animations. It must work on a phone from 375 px, and the answer comes before the explanation.

**Words.** Plain English everywhere: the app, the messages and the extension. Places are in Latin letters. A listing is named by its facts ("2-room flat, 61 m², Vake"). Its original title is shown only where it helps to find the ad, as "Title on the site". The search also understands Georgian words. Not "median", "comparables", "confidence", "score", "focus target", "rule fired", "group", but "normal price", "similar listings", "how sure we are", "good deals", "watch list".

**Every list says how fresh it is.** A stopped site is one short line where it matters, not a red banner everywhere.

---

## 5. When we call something a good deal

**Better no deal today than one we cannot stand behind.** These rules are the same for every kind of product, list and alert. Formulas: `TECHNICAL.md`, section 7.

1. **Compare only what is alike.** One real item counts once. No rentals, no project ads of developers, no broken items or parts, no first floor against a middle floor, no car with half the mileage, no car with the wheel on the right against one with it on the left, no flat against one that is more than 20% larger or smaller when sizes have to be mixed. Services and rentals between the goods of a site are no offers. When things are not alike enough, we say so.
2. **At least 12 similar ones**, and their prices must not be too different, also together with the one we judge. Otherwise "not enough data", with the reason.
3. **Careful resale price**: the cheaper quarter of similar ones minus the negotiation discount, not the middle.
4. **10% must stay** as the least profit. While costs are unknown it also stands for them.
5. **One maximum to pay**, the same everywhere, never above the asking price.
6. **Too cheap is a warning, not a deal**: "Cheap, check it first", without any profit. That begins at 30% below the others. For goods and cars with high costs or very different prices it begins a little later, always 5 points below the price where a good deal starts, because delivery and repair would otherwise make every good deal impossible. From 45% below on nothing is a good deal. For property it is always 30%.
7. **Good deal = cheap and proven.** If one important fact is missing (condition of the building, what may be built on a plot, the state of a shop, mileage, engine, gearbox or customs status of a car, storage of a phone, condition of a thing, an old ad, not seen for 3 days, alike only by its title), it is "check first". Good deals were seen in the last 3 days. "Check first" can be older and shows its date, for at most about 30 days.
8. **No profit before costs.** No amount is guessed or filled in by us.
9. **The order never follows the biggest amount of GEL**, because the biggest amount is usually the biggest mistake.
10. **How sure we are** depends on the number of similar ones, how different their prices are, and the history.
11. Sites show **asking** prices. Removed is not sold. Resale time and trend need weeks of history and say "collecting" until then.

ss.ge never says whether a flat needs repair, and from no site do we know what may be built on a plot or if a shop is finished. So today its flats, and land, shops and hotels from everywhere, are at most "cheap, check it first", and the home page will often show no good deal. That is correct.

**Where to buy and where to sell**: places with at least 3 similar listings, compared by what stays after selling costs. With one place it is a sentence, not a table.

**First offer**: 5% under the maximum, 10% when the ad is a month old or was lowered once, 15% after three months or two drops, with the reason.

---

## 6. Three ways to collect, one set of limits

**Our database is the source for every screen.** Only background jobs call sites. "Save this page" (3.7) is not one of these ways: it calls no site and uses no pages of the day.

| Way | What it reads | Who starts it |
|---|---|---|
| **Live check** | One product, now | The customer |
| **Watched products** | Newest listings of what the customer watches, and slowly all similar ones | The interval chosen in the watch list |
| **Whole market** | All categories of every readable site in turn, a few pages at a time, over days | By itself. Can be switched off in total and per category |

- **Daily limit per site for everything together: ss.ge 10 pages with at least 60 seconds between two, all others 30.** The first plan was 300. On 2026-12-03 ss.ge limited us after a few dozen pages, so we start low and stay there until several days pass without a refusal. The limits and the pages used today are visible in Settings. Raising them is possible and shows a warning.
- **Each way has its own part of the day**, so none of them uses up the pages of the others. On ss.ge: 4 pages for live checks, 3 for watched products (from 0:00, 8:00 and 16:00), 1 for reading all similar ones of watched products, 2 for the whole market. The other sites have the same parts of 30. What is left at 23:00 goes to the whole market. The next day continues where it stopped.
- So watched products on ss.ge are looked at about 3 times a day, and all live checks of one day read about 64 ads there. The app says both before the customer starts.
- A live check is never faster towards a site than the others.
- **A refusal is a refusal.** After a 401, 403, 429, a challenge page or a "limited" answer the app stops the site. Only the user continues it. No way around it is built: no browser automation, disguise, proxies, logins or copied cookies. "Save this page" is none either: a person opens and sees every page, and the app asks the site nothing.
- **Limit by collecting less, not by deleting.**

---

## 7. The whole market

- **One category tree** for everything: 17 main kinds (vehicles, wheels and parts, real estate, phones, computers, furniture, appliances, tools, children's goods, sport, clothes and others) with 98 entries. Categories of the sites are mapped to it. A new kind is a line of data, or comes with a site's own categories.
- **Goods with free titles** are compared carefully and without paid AI: by brand, model, condition, size and number of pieces when the site gives them. Without a model only when the title has both a known brand and a measure or model number ("Michelin 205/55 R16"), and then at most "check first". "Good chair" is not compared: we show the cheapest ones and say "not enough alike to compare".
- **Coverage is visible per category**: which site, how much of it was read, how long a full round takes at today's limit, when it was last read by any way, and whether we see it, see it partly, or not yet. Every screen takes this from one calculation. At 10 pages a day a large category never gets complete, and the app says that too.

---

## 8. Evidence and the checklist

**What we checked**: official and public sources that support or weaken a deal. Each fact has its source, its date, and whether it speaks for the deal, against it, or is only information. No answer is "not checked", never "fine". In v0.5 evidence explains and changes no number.

| Source | Used for | How |
|---|---|---|
| NBG | Exchange rate and its change | Automatic |
| myauto's own estimate | Cars from that site | Automatic, when collected |
| Geostat, price index of new dwellings in Tbilisi, per quarter | Are prices rising or falling | Automatic, once a quarter. The text names the quarter and says that it is about new flats and houses in Tbilisi only. When Geostat changes its page or files, nothing is guessed: the last known quarter stays with its name, or the app says "not checked" |
| NHTSA (US government) | What a US car really is | Automatic. Only the first 11 characters of a VIN are sent, never the serial part. Recalls of the model are not built: the service refused the test request |
| Public Registry, maps, land use plan | Owner, mortgage, seizure, shared ownership, borders, permitted use | Link and checklist only: the records hold names. The customer looks and ticks |
| Police, inspection, customs | Fines, inspection, customs of a car | Link and checklist only |

**Before you pay**: a short checklist per kind (car, flat, land, phone, wheels, other goods) with links. A tick is "fine" or "a problem". No names, no document numbers, no notes.

**Potential** of land and houses: only what facts support (size, price per m² against similar ones, trend, permitted use when the customer confirmed it). No promise about the future.

---

## 9. History for analytics

- Nothing that was collected is deleted or overwritten without a trace: prices, status, and also title, category, place and details keep every version. What the app advised is kept with the rules of that day, so old advice can be judged later.
- Deleting a watched product or a rule hides it. Its listings and deals stay.
- **Views with stable names** in the database: price history, daily market prices, lifetimes of listings, changes of listings, advice history. Each can be saved as CSV in Settings.
- **Backup every day** into `ge-deal-tools/backups/daily`: the last 14, plus one per month. The time of the last one is shown in Settings, and a failed backup is an alert.
- Old raw files (without personal data) stay, so that better reading can be repeated.

---

## 10. Sources

Each site has a connector. It reads the site's own data API where one works without login, else the data inside the page.

| Site | What | Size (2026-12-02) | Connection | Today |
|---|---|---|---|---|
| **myauto.ge** (TNET) | Cars | ~133,600 | Open JSON. VIN, customs, its own price estimate | Stopped: challenge page |
| **mymarket.ge** (TNET) | Everything else, private and shops | ~163,900 | Open JSON. Brand, model, number of pieces | Stopped: challenge page |
| **myparts.ge** (TNET) | Car parts and wheels | ~134,900 | Open JSON | Stopped: challenge page |
| **myhome.ge** (TNET) | Real estate | (unverified) | Page JSON. Building condition | Stopped: challenge page |
| **ss.ge** | Real estate only | ~399,700 | Page JSON, Georgian paths. True posting date | Limited us on 2026-12-03 |
| **autopapa.ge** | Cars, most on the Rustavi market | ~16,100 | Data inside the page. Customs status, side of the steering wheel, no seller, no VIN | Refused the first request of the app on 2026-12-03 (challenge page), stopped |
| **gancxadebebi.ge** | Goods in 66 categories | ~4,600 | Page HTML. Title, price, date. Many ads without a price | Read since 2026-12-03, 30 pages a day |
| **NBG** | Exchange rates | | Open JSON | Works |

**So the app itself gets a steady flow of new prices for some goods only. The six stopped sites can be used with "Save this page" (3.7).** A new site is switched on only when its robots.txt allows the pages, its readable terms do not forbid it, and a plain request works (`research/new-sources.md` has what was looked at). For everything else the app stays useful with the flats that are stored (with their date), "Check a price", own prices, evidence and checklists. Wheels and most furniture have no permitted source with prices.

**Behaviours we handle**
- "Bumping" resets the date on TNET sites, so we record first seen ourselves.
- Removed is not sold: it can be sold, expired or deleted.
- The same item is listed more than once: cars by VIN, homes by place, rooms, area and floor with nearly the same price, others by title and price. Shown once with a count.

---

## 11. Watched products and rules in detail

A watched product has a name, a place in the category tree, filters that fit its kind (make and year, district and rooms, brand and storage), sites, an interval (15 minutes to 7 days), rules and alerts. All of it can be changed in Settings. "Watch this" fills it in.

Rules combine these signals with "all" or "any", and every deal says why it was found:

| Signal | Example |
|---|---|
| Good deal (the default) | All rules of section 5 are met |
| Below the normal price | 12% or more, only when we are sure enough and it is not suspicious |
| Below myauto's own estimate | Price under its lower limit |
| Price drops | 2 drops, or 10% in 14 days, in the seller's currency |
| Fast resale | Similar ones are gone within 30 days |
| New | First seen less than 2 hours ago |
| Seller | Private only, or company only |
| Profit | At least X GEL after costs |

Ads older than 90 days give no deal, except after a price drop.

---

## 12. Being a good citizen

- Respect robots.txt and crawl delays. One request at a time per site, at least 3 seconds apart, ss.ge at least 60.
- No personal data, even when a site returns it. Phone numbers in titles are removed.
- Personal use, no republishing. The terms of TNET and ss.ge were not readable in our check. A web search did not show what they say about copying (`research/new-sources.md`). **Review them before any commercial use (unverified).**
- If a site suddenly returns nothing or errors, the app says so.
- The app runs on this PC only.

---

## 13. Technology

| Part | Choice |
|---|---|
| Backend, collectors, background jobs | C#, .NET 10, one process |
| Web app | TypeScript, React, Vite, Tailwind |
| Database | PostgreSQL 17 |
| Raw answers | Compressed JSON files |
| Alerts | In the app, Telegram optional |
| Run | On this PC. A small server later, if collecting around the clock is wanted |

---

## 14. Roadmap and Later

| Phase | Goal | Done when |
|---|---|---|
| **1-3** (built) | Collect, web app, valuation, rules, alerts | Built. "Runs unattended for 7 days" is still open |
| **3.5** (v0.5, built) | Choose a product, believable advice, whole market, live check, check a price, evidence, history for analytics | Every question in section 2 gets an answer or an honest reason. No absurd deal is on the home page |
| **3.6** (v0.6) | Save this page | A person saved one page of each site, or the window said honestly that it cannot read it. Five prices per site were compared and are right |
| **4** | Reference prices of new electronics (alta, ee, zoommer) | |
| **Later** | Abroad: eBay, US car auctions, shipping and customs | |

**Later, with the reason**

| Idea | Why not now |
|---|---|
| "Our estimates were X% too high" and learning costs from My purchases | Needs real sales. The negotiation discount can already be corrected from them |
| How often good deals disappeared or got cheaper | Needs weeks of advice history. It is being stored from now on |
| Filter for the condition or age of a building on ss.ge | Must be tried on the site, and it is stopped. It would be the biggest step for flats |
| "Saved" mark for single listings | "Watch this", My purchases and Check a price cover the need |
| Transport cost between cities | No source for amounts. The customer enters them |
| Typical age of ads as a hint while resale time is unknown | Easy to misread as selling time. Each listing shows its own age |
| Taxes on selling | Must be checked with an official source first. Today it is an empty line in the costs |
| Distances to metro and schools | Needs a licensed map extract, and we store no exact address |
| State auctions as another place to buy | Not checked if they may be read. A source of offers, not of market prices |
| One job per site at the same time | With 10 to 30 pages a day nothing waits for long |
| Several groups by building height | Tried on the stored flats: it did not make the comparison better |
| One price over several years or sizes | A mixed price is wrong for each of them. The page shows every kind with its own |
| A live check that also takes the pages of the watched products | Then one click ends the watching for that day. The daily limit can be raised instead |
| Photos to find duplicates | Photos hold plates and faces |
| Counts of the status line kept in memory | About 0.5 s at 200,000 listings and 1,000,000 snapshots, nothing at today's size |
| Text index, splitting tables, paging of found deals | Measured fast enough for 200,000 listings |
| Season and best time to sell | Needs about a year of history |

---

## 15. Still to verify

- [ ] How each site behaves at the new low limits for several days
- [ ] Terms of TNET and ss.ge about automated access, and about saving listings for personal use: the user reads them
- [ ] "Save this page" on one real page of each site (steps in `TECHNICAL.md`, 4.15)
- [ ] Another permitted source for cars: autopapa.ge is built, but it refused the first request of the app (2026-12-03)
- [ ] Whether TNET sites answer again at all. Goods, phones and parts have no other source of that size
- [ ] The links of the checklists in a browser
- [ ] The next release of Geostat (January 2027): the reader was built from one release
- [x] The files of Geostat were opened on 2026-12-03 and can be read
- [ ] Our own numbers (10% margin, suspicious from 30% and with costs up to 45%, 12 similar ones) against real purchases
- [x] mymarket, myparts, myauto JSON and the page data of ss.ge and myhome were seen without login on 2026-12-02, before they refused
- [x] **Decided:** ss.ge is a real estate source only
