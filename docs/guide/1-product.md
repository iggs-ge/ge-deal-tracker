# GE Deal Tracker: Product

State of version 0.10, which runs on this PC since the upgrade of 2026-12-07. All numbers below were read from the running app (`http://127.0.0.1:5080/api/...`) on 2026-12-07 and are rounded.

The guides: **1. Product** (this one) · [2. Business](2-business.md) · [3. System design](3-system-design.md) · [4. Technical flow](4-technical-flow.md).

Contents: [What it is](#1-what-it-is-and-who-it-is-for) · [The problem](#2-the-problem-it-solves) · [Map of the screens](#3-map-of-the-screens) · [Every screen](#4-every-screen) · [Use cases](#5-everyday-use-cases) · [What it never does](#6-what-the-app-will-never-do) · [Glossary](#7-glossary)

---

## 1. What it is and who it is for

GE Deal Tracker is a personal web app for **one person in Georgia** who buys things, for daily life and to sell them again.

It does three jobs:

1. It **reads the prices of Georgian shops and second-hand sites**, slowly, every day.
2. It **keeps every price with its history** in its own database. Shops overwrite their prices. Apart from the earlier price that pricechek.ge shows for some goods, no Georgian site keeps a day-by-day history.
3. It **answers plain questions** from that history: Is this a good price? Where is it cheaper? What could I buy now to sell later, and what must it sell for?

It runs only on the owner's PC, at `http://127.0.0.1:5080`. There is no login, no account and no cloud. Other devices cannot open it. Everything is in English; the search also understands Georgian words, and Georgian written in Latin letters.

**How big it is today** (2026-12-07):

| | |
|---|---|
| Shop prices held now | about 249,000, for about 244,000 products |
| Shop sites that gave prices | 217 |
| Sources set up | 275 (240 on, 35 off) |
| Second-hand ads | about 890 (about 650 active, all from gancxadebebi.ge; about 240 older ss.ge ads read before ss.ge stopped the app) |
| Price history of shops since | 4 December 2026 |
| Prices seen in the last 2 days | 98% |
| Products sold by 2 or more shops | about 2,600 (about 1%) |

Two markets live side by side and are never mixed:

| | Shops (new goods) | Second-hand |
|---|---|---|
| What | Food, clothes, electronics, toys, tools, everything for New Year | Cars, flats, phones, parts, other goods |
| Word for a cheap one | **Good price** | **Good deal** |
| Compared with | Its own usual price, and other shops | At least 12 similar listings |
| State today | The main part of the app | Six of seven sites refused or limited the app. Only gancxadebebi.ge is read |

Who pays for it, what it is worth and where it could go: [2. Business](2-business.md). How it is built: [3. System design](3-system-design.md).

---

## 2. The problem it solves

| Problem | What the app does |
|---|---|
| Shops overwrite a price when it changes. Nobody can see what it cost last week. | It stores every price it sees, with its first and last day. |
| A crossed-out "was 5.70 ₾" may never have been the real price. | It shows the shop's old price as **"The shop says it was"**, in grey, and never lets it decide. |
| The same product is in 2, 5 or 10 shops. Comparing by hand takes hours. | One search shows all shops side by side, cheapest first, with the price per litre, kilo or piece. |
| "Is this discount real?" | A verdict per price: Good price, Normal price, Cheaper elsewhere, Check it first, Too early to say, with the facts behind it. |
| "I have 2,000 ₾. What could I buy now to resell?" | Ideas, Niches and **Spend my budget**: what to buy, where, how many, and the least it must sell for. |
| "I bought it. Should I worry?" | **Hold or sell** facts on each purchase, and a message when shops fall below your break-even. |
| "Is this second-hand offer cheap?" | **Check a price**: a normal price from similar listings, the most to pay, and what to check before you pay. |
| Many sites refuse programs. | The app stops at once and never gets around it. For those sites there is the Chrome extension or "Add a price yourself". |

---

## 3. Map of the screens

The menu has five entries: **Home, Shops, Second-hand, My list, Settings**. The top bar of every page has a search field, the **Updates** badge (when an update waits) and the **New finds** bell.

```mermaid
flowchart LR
  subgraph Menu
    H[Home]
    S[Shops]
    SH[Second-hand]
    ML[My list]
    ST[Settings]
  end

  S --> F[Search results<br/>and a kind]
  F --> P[Product page]
  S --> AP[Add a price yourself]
  S --> NY[New Year]
  S --> BR[Buy to resell]

  subgraph Resell[Buy to resell]
    B[Budget<br/>Spend my budget]
    N[Niches]
    I[Ideas]
    MP[My purchases<br/>plans, hold or sell]
    W[When to buy]
    C[Costs]
  end
  BR --> B & N & I & MP & W & C

  H --> MB[Money brief]
  SH --> CP[Check a price]
  SH --> MK[Prices of the second-hand market]
  SH --> LP[Product and listing pages]

  ST --> WS[What I want to see]
  ST --> WL[Watch list]
  ST --> AR[Alerts and rules]
  ST --> SI[Sites<br/>cards or Data health]
  SI --> NS["Not sorted: Categories,<br/>Title and site disagree,<br/>Same product?"]
  SI --> AS[Add a shop]
  ST --> SP[Save a page]
  ST --> DA["Data: Data today,<br/>backups, download"]
```

---

## 4. Every screen

### 4.1 Home

**"What do you want to buy?"** One search field that looks in shops and in second-hand at the same time. Below it come blocks. You choose which ones, and in which order, with **"Change this page"** at the end of the page.

| Block | Shown at first | What it shows |
|---|---|---|
| My list | yes | What you track, and its price now |
| New Year | yes, in season | Tree and lights, table, presents, warm clothes |
| Ideas to resell | yes | The first ideas from Buy to resell |
| Worth a look in shops | yes | Good prices first; when there is none: "No price that we can call good today" and the facts that help |
| Ends in the next 3 days | yes | Offers whose last day is near |
| Second-hand: good deals | yes | Good deals from the listings |
| To sell | no | Your purchases not sold yet |
| Cheaper since you began | no | Things on My list that are cheaper now |
| Money brief | no | The brief of today |
| Data today | no | One line on how complete and fresh the data is |

You can also put a **saved search** or a **kind** (for example "Milk") on Home as a block of its own.

Example from 2026-12-07, "Worth a look in shops": lemonade Natakhtari 2 l, **2.99 ₾ at 2 Nabiji**, "Good price": 47% below the middle of 2 other shops (5.63 ₾); cheapest of 3 shops, the next one asks 4.75 ₾; the shop says it was 4.70 ₾.

### 4.2 Shops and the search

**Shops** is the start for new goods. It has:

- the **search field** with suggestions: kinds, brands, products and shops, what you wrote before, and "Did you mean". Georgian words and Latin letters both work ("რძე" and "milk");
- **Saved searches**, the **kinds** of things (tiles), **Offers now**, and **Shops we know** with how old the prices of each shop are;
- buttons for **New Year**, **Buy to resell** and **Add a price yourself**.

**Search results** ("See all results") are one list of prices with filters: kind, shop, brand, size, "My sizes", for whom, new or used, facts of the kind (for example storage of a phone), price from and to. The orders are: Best first, Cheapest per unit, Lowest price, Ends first, Largest difference between shops, and "Largest discount, says the shop". Above the list:

- **"We read:"** says how the app understood your words;
- **Who sells such things**: which sellers of this kind we read, which not yet (and why: off, waits for its rules, stopped), and which are out (they forbid programs). The out ones get a link that opens their own search in your browser;
- an **Update now** line: how many goods of this page could be read again now;
- **Save this search** and **Tell me when**.

A price older than 7 days is grey and counts for nothing. Every price says how old it is ("seen today at 01:12", "seen 5 days ago").

### 4.3 A product page

One product, all its shops. Example: **Milk, Sante, 2.5%, 1 l**, seen 2026-12-07:

| Shop | Price | Verdict | Where the price comes from |
|---|---|---|---|
| Spar | 3.99 ₾ | Good price | offer of the chain, read on ekalata.gov.ge, until 8 Dec |
| Gvirila | 3.99 ₾ | Good price | offer of the chain, until 11 Dec |
| Ambari | 4.49 ₾ | Cheaper elsewhere | offer of the chain, until 14 Dec |
| Zgapari | 4.95 ₾ | Cheaper elsewhere | online price |
| Europroduct | 7.05 ₾ | Cheaper elsewhere | online price |

The facts behind "Good price" at Spar: 16% below the middle of 4 other shops (4.72 ₾); per litre 33% below the middle of 40 milks; the shop says it was 5.70 ₾ (shown, not counted).

The parts of the page:

| Part | What it says |
|---|---|
| **Is it a good price?** | The verdict, and three voices kept apart: **What we saw** (its own history), **What other shops ask**, **What the shop says**. Before 18 December our own history is too short, so only other shops can show a good price. |
| **Where** | Each shop with price, price per unit, age, stock ("only a few left, says the shop"), sizes there, and the link to the shop. Sold-out ones say since when. 0.10 also shows each shop's own title. |
| **Price history** | A line per shop, only what we saw. A gap means we did not look. |
| **To resell** | The next cheapest shop and the difference to it, before your costs. Not shown when the question "is it the same thing?" is open, or a shop allows its prices for own shopping only. |
| **To store** | For offers: how much one piece saves against its usual price, and the last day. |
| **Used, with a warranty** / **Average of the country** | The same model at a shop for used goods; the Geostat average of the kind, only to compare. |
| **Perhaps the same** | A product of another shop with the same brand, model and facts but a far price: "It is the same" or "Not the same". |
| **Kind** | "Not Milk? Choose the right kind." Your choice stays after the next reading. |
| Buttons | **Track**, **Tell me when**, **Update now**, **Calculate a resale** (a plan), **I saw another price**. |

When some shops were joined to the product only by their titles, the page says so, and the Careful budget leaves them out.

### 4.4 My list, Track and Tell me when

**Track** is one click on any price: from today the app keeps the product's price of each day that it looks. **Tell me when** is the same thing with a condition. You choose a product or a whole kind (for example "Winter jackets, size M"), a shop or any shop, and when to tell you:

- when it is a **good price**;
- when it costs **an amount or less** (or an amount per litre, kilo or piece);
- **at each new lowest price**;
- **nothing**, only keep its history.

Before you save, the form shows what fits now ("The cheapest: … at …"). If the goal is reached already, it says so: no message comes until it gets cheaper still.

**My list** shows each thing with its line since the first known price (for example "12 ₾ less (8%) since 4 Dec"), lowest and highest, the state (Reached, Waiting, Paused) and why a price may not be fresh ("We cannot read its own page", "You typed this price. Please look again"). You can sort it, **Compare** 2 or more things on one chart, and **Download as a table**. Second-hand watches are on the same page. On 2026-12-07 the list was empty.

### 4.5 Second-hand

The second-hand page has its own search ("Prius, flat in Vake, iPhone 13"), the kinds of things with how much of each the app can see, **"I can spend"** with city and size to find cheap offers, **Your checks**, and buttons for **Check a price**, **Prices** and **My purchases**.

| Screen | What you do there |
|---|---|
| **Check a price** | Enter an offer you found (what it is, price, details; a VIN for cars). The app compares it with similar listings and says how it stands. You can also **Add prices I saw** (Facebook, a market): from 5 of them they make a normal price. |
| A product (for example a car model) | **Normal price** (what half of them ask), good deals, "Cheap, check them first", other offers, how long such listings stay. **Watch this** and **Check now**. |
| A listing | **Is it worth it?**: first offer and the most to pay. Price history, details, **Similar listings**, **What we checked** (official facts), **Before you pay** (a checklist), **If you sell it again**. |
| **Watch this** / **Check now** | Watch: the app looks for new offers and tells you about good deals. Check now: it reads the newest listings of the category at once, within today's pages. It never sends your words to the site. |
| **Prices** | The normal price of each group over time. |

A **normal price** needs at least 12 similar listings of the last 30 days. A **Good deal** needs an asking price at or below the most to pay, at least 15 similar listings, a listing seen in the last 3 days and no important fact missing. Exact rules: [PRODUCT.md](../PRODUCT.md).

**Honest state:** six second-hand sites (myauto, mymarket, myparts, myhome, autopapa, ss.ge) stopped the app. Only gancxadebebi.ge is read, and most of its ads have no price. These rules have never found a real good deal yet.

### 4.6 Buy to resell

Reached from Shops and from Home. Six tabs: **Budget, Niches, Ideas, My purchases, When to buy, Costs**. Ideas begins with the warning *"These are differences between prices, not profit. You must find the buyer."* Budget and Niches carry a similar line ("not sales and not profit", "signs, not profit"). The Home block "Ideas to resell" repeats the Ideas warning. The other tabs do not carry it.

#### Ideas

One line per product that costs clearly less in one shop than elsewhere or than before. Each idea names **why** (another shop asks more now; it cost more while we watched; pricechek.ge saw it for more before), **against it** ("A buyer can buy it at the cheaper shop too", "Without the receipt the buyer has no warranty"), and **"You must sell for at least …"**. Filters: money for one piece, kind, smallest difference, why; orders: surest reasons first, largest difference, least money.

A difference so large that it may be another thing goes to **"Look at these first"**, where you answer **"I looked, it is right"** or **"It is something else"**.

Example, 2026-12-07: Samsung fridge RT42CG6000B1WT, **1,439 ₾ at Megasmart**, while Gigant asks 2,299 ₾ (seen 5 Dec): a difference of 860 ₾ (37%). Megasmart says it was 2,699 ₾, which is not counted. On that day there were about 590 ideas, and at least 100 to look at first (the page shows at most 100).

#### Niches

Groups of goods (a kind with a brand, theme or model) where prices or stock give **signs**: other shops ask more, few sellers, sold out in several shops, pieces fewer, used ones keep their price, season. Two more planned signs, "ads gone quickly" and "the lowest price rises", are not built ([2. Business, 3.6](2-business.md#36-niches)). You choose money, sell-within days, kinds, risk, new or used, large things. The niches fall into **You can begin**, **Worth watching** and **Too early to say**. You can **Follow** a niche (a message when a sign changes, at most one a day) or **Hide** it.

On 2026-12-07 with 2,000 ₾ and Careful: 4 to begin with (all LEGO themes, for example Botanical: Brickline is cheaper than Kubiki), 1 worth watching (used iPhone 13 Pro 128 GB), 271 too early to say. Stock signs can be judged from about 18 to 19 December.

#### Spend my budget

You say: **money**, **sell by** (days), **risk**, kinds, large things or not, at most pieces of one thing, at most share of the money in one kind and in one shop, and where you sell. The app answers with a short mix: what to buy, where, how many, **what each must sell for**, the **break-even**, and what is **left over** if each sells at that price. Money it cannot place is **not placed**, with the reason. It is never filled with weak ideas.

| Risk | What counts |
|---|---|
| **Careful** (default) | Only goods joined by barcode or maker code, or with a price history of their own shop, at most 40% apart. Sold for the lower of: what the other shop asks less 5%, and the second-hand price when one is known. A line needs at least 15% left over. |
| **Normal** | Also goods joined by title or facts, and earlier prices from pricechek.ge. Sold for what the other shop asks. A line needs at least 10% left over. |
| **Open** | As Normal, and a line needs only 5% left over. |

Real example, 2026-12-07, 2,000 ₾, Careful, 60 days, no costs set:

| | |
|---|---|
| Mix | 8 lines: 4 LEGO sets at Brickline (to sell near Kubiki's price), 3 Nike items at Dressup (Topsport asks more), 1 book at Bookland |
| Tied up | about 1,590 ₾ until 5 Feb 2027 |
| Left over if each sells at the price shown | about 810 ₾, **before costs** |
| Not placed | about 410 ₾: the ideas left cost more (from 419 ₾), and 121 ideas would need more than 40% in one kind |
| Compared | about 1,800 goods sold by two or more shops, of about 220,000 |

These numbers are smaller than the "about 2,600 of 244,000" of Data today (4.8) because they are counted another way: the budget counts only goods seen in the last 7 days whose offer has not ended, while Data today counts every shop price not yet marked gone.

One line, for example: *LEGO Maleficent in Dragon Form 43240, 179 ₾ each at Brickline, 2 pieces, sell for 283 ₾ each (what Kubiki asks, less 5%), break-even 179 ₾, left over about 209 ₾ if each sells for that.* **"We cannot say how fast any of this sells. The day is yours."**

**Save all as plans** turns the mix into plans in My purchases, one click, and can be undone. At the end of the page is **New chances** (see 4.7).

#### My purchases: plans and Hold or sell

One page for **Plans** (not bought yet; they count in no sum), **To sell** and **Sold**.

- A plan comes from "Calculate a resale" on a product or idea, or from Spend my budget. It shows money tied up, the break-even and what is left over if it sells at **your** hoped price: "This is your number, not a forecast."
- **I bought it** turns a plan into a purchase. **I sold some** / **I sold it** records a sale (and can be undone). The result shows what it really brought, all costs and fees taken off.
- **Hold or sell** is a line of facts on every unsold purchase: the day you gave and days left, money tied up for how long, shops now from what price, whether that is below your break-even and below the price of the day you bought, the direction of the last 14 days (falling, rising, steady, or "too early to say, judge on …"), and what private ads ask for a used one. The header says: *Facts, not advice. We see prices and stock, not sales.* The word "sell" stands only on the button that records a sale.
- **How good our estimates are** compares sold items with what was expected when you bought them.

Messages: one when the cheapest shop falls below your break-even line, one on the first day after your sell-by day. Plans get no messages.

On 2026-12-07 there was no plan and no purchase.

#### Costs

Costs and smallest profit for five groups: cars, property, phones and electronics, car parts, all other goods. Each cost is a fixed amount, a % of the buying or selling price, or GEL per m², always or only when selling on one site. Also **Smallest profit** and **How much lower you sell** (5% at first). Until you save this form, profit numbers stay "before costs". "Save: I have no costs" is a valid answer. The app never invents these numbers. On 2026-12-07 no costs were set.

#### When to buy

How prices of a kind go up and down in the year, from Geostat country averages over several years. "It is December. Near their lowest: …". It describes the past. **Remind me in March** writes to you on the first day of that month. Trees, lights and decoration have no numbers yet.

### 4.7 Chances, Money brief, Update now

**New chances** (end of Spend my budget). Off at first. When on: a message when a price that is new since the last check fits your money, kinds, risk and limits, with at least a smallest left-over (30 ₾ at first; 10, 30, 50 or 100). At most 3 a day at first (1, 3 or 5), the largest first, one per good in 14 days. Only what is new after you switch it on.

**Money brief** (`/brief`, the Home block "Money brief", and as a message). One short page of what changed that can make or lose money, with **Today** or **Last 7 days**: new chances within your money, what you hold, niches that moved, your list, what can be judged from today, sites that stopped, season. It only puts together what other pages say, with their words. As a message: off, every morning (the default, from 08:00 Tbilisi time) or Monday morning, set in Settings, Alerts and rules. Nothing is sent on a day when nothing changed.

**Update now** (new in 0.10). A button on a product page, a line above search results, and a button on the card of a shop site.

1. First an **estimate**, which asks no site: per shop how many pages and how long, or why not now ("Its pages of today are used", "Its page is learned at the next round, on …").
2. Then the reading: each shop says **"Reading…"**, then **"Same price."** or **"New price: … (was …)."**
3. Limits: only the pages left for the site today and its pause between pages. A product update reads one product. An update above search results takes the first 20 goods of the page, at most 3 pages of a site and 10 sites. A site update (the button on a shop site's card) reads at most 20 pages. At most 5 updates wait. Until 20:00 the daily round leaves 1/20 of each site's pages for updates. "Do it first tomorrow" waits until 00:00.

Until an update is read, every screen shows the price from the database with its age. Not proven: Update now never read a real page before the upgrade, and most goods can be updated only after the next round of their list (about 5 to 6 days, more for slow sites). The 5 readers with product pages (own CS-Cart shops, Dressup, Topsport, Pricechek, Europroduct) can update at once. Details: [HANDOFF](../HANDOFF.md#not-proven-in-010).

### 4.8 Data health and Same product?

**Data health** (new in 0.10) answers "can I trust the data today?" in three places:

- **Data today**: one line on Settings, Data (and an optional Home block). On 2026-12-07: *about 249,000 shop prices from 217 sites and 890 second-hand ads; 98% seen in the last 2 days; history since 4 Dec, "usual price" from 18 Dec; about 2,600 products in 2 or more shops (1%); 53 sites need you, 25 have errors; no checked restore yet.*
- **Settings, Sites, view "Data health"**: a table per site: goods we hold, what the site says it has, seen in 2 days, days for a full round, last success and failures, stock unknown, kind not recognised, new and gone since yesterday, and **one action** each ("Read its rules", "Yes, read it", "Leave it out", "Switch on", "Nothing to do"). Filters: needs you, errors, stopped, slow.
- **Settings, Data, Backups**: a copy of the database every night (last 14 and the first of each month), a **checked restore** every Sunday at 05:00 or on a button, and an optional **second copy** on another drive you pick.

**Same product?** (Settings, Sites, Not sorted, third tab). New phones, tablets, smart watches and consoles from different shops that may be one product, 30 pairs a page, with both titles, shops, prices and sizes. **Same** joins them for good, **Not the same** never asks again, **Skip** asks again in 7 days. Nothing is joined by a guess. On 2026-12-07 it offered about 2,430 pairs; how many of them are really one product was not counted yet.

The other two tabs of **Not sorted**: **Categories** (shop categories without a kind; one choice moves all their goods, also later ones) and **Title and site disagree** (for example a hub filed as a laptop; Right, The site was right, Another kind, Undo).

### 4.9 Settings

| Group | Line | What you set |
|---|---|---|
| For me | Appearance | Auto, light, dark |
| | **What I want to see** | Kinds, shops, words to hide (alcohol, pork, fur… one click each), clothes for women, men, children, your sizes, the Home blocks. It filters Home, New Year and offers; a search always shows everything. |
| | **Watch list** | The second-hand things you watch, how often, which rules |
| Money and alerts | **Costs and smallest profit** | As in 4.6 |
| | **From when on a difference counts** | Good price at least 10% lower (5 to 40); smallest difference of an idea 10 ₾ |
| | **Alerts and rules** | Telegram (optional; not connected on 2026-12-07, so messages are listed as "not sent"), rules for second-hand finds, latest messages, Money brief as a message |
| How the app works | **Sites** | Each site on or off, pages a day, seconds between pages, how often; **Needs you** (read its rules, no robots.txt, a list sent to another site); **Continue reading** for a stopped site; **Add a shop**; **Not sorted**; view **Data health** |
| | **Save a page** | How to install and use the extension, and the rules of the sites |
| | **Data** | Data today, backups, reading the whole second-hand market slowly, download as CSV, fine tuning of the second-hand rules |

**Add a shop**: give the address of a shop that is not in the list. The app reads its robots.txt, start page and rules (at most six requests, five seconds apart), shows sentences about programs and copying, and asks you. No goods are read before you answer "They allow it".

### 4.10 The Chrome extension (Save a page)

For sites and shops that the app does not read. You look at the page in your own Chrome; one click stores what the open page shows. It asks the site for nothing.

- **Install once**: `chrome://extensions`, Developer mode, Load unpacked, the folder `extension` of the project. Version 1.3. Steps: [README](../../README.md#save-a-page).
- **A second-hand list**: open search results in Georgian on one of the six stopped sites (myauto, mymarket, myparts, myhome, ss.ge, autopapa), press F5, click "GE Deal Tracker". It shows the listings found. Answer "Did you sort or filter this page by price?" (a sorted page does not count for the normal price), compare some prices, press **Save** (at most 200 at once; a page older than 30 minutes is refused). gancxadebebi.ge is read by the app itself, and the extension refuses it ("This site has second-hand things. We cannot save it from here.").
- **One product of a shop**: open its page, click, choose the kind and what the price is for (piece, kilo, litre, m², set), press **Save**. The price is compared with other shops for 7 days. On shops that forbid it or refused the app, the window says so, reads nothing and points to "Add a price yourself".
- It talks only to the app on `127.0.0.1:5080`. It keeps title, price, place, details and link; never names, phones, descriptions or photos.

**Honest state:** it was never tried on a real page, only on made-up ones.

### 4.11 Smaller screens

| Screen | What it is for |
|---|---|
| **New finds** (bell) | What your watch list and My list found in the last 7 days. "Not interested" puts one aside. On 2026-12-07 its shop part held 2 messages, both money briefs. |
| **Add a price yourself** | A price you saw in a market, a pharmacy, a branch. It never changes what the app says about other prices. After 7 days it is an old price. |
| **New Year** | Tree and lights, table, presents, warm clothes. "We have no prices from last December." |
| **Offers now** | Current offers of all kinds, with a choice of kind; "All prices" shows everything. |

---

## 5. Everyday use cases

### 5.1 "Is this milk price good, and where is it cheapest?"

1. Home or Shops, type **milk** (or რძე). Choose "Milk" or one product.
2. Read the verdict and the three voices. Sante 1 l: Spar and Gvirila 3.99 ₾ are a **Good price**; Europroduct asks 7.05 ₾.
3. Look at the age of each price and the last day of the offer.
4. Not sure it is fresh? Press **Update now**, read the estimate, start it.

### 5.2 "Tell me when a TV gets cheaper"

1. Search the model, open its product page.
2. **Tell me when** → any shop → "when it costs an amount or less", for example 1,299 ₾. The form shows the cheapest now before you save.
3. Save. It is on **My list**, with its line from today.
4. A message comes in **Latest messages** and the bell (and on Telegram, if connected) when a price fits.

### 5.3 "I have 2,000 ₾. What should I buy to resell?"

1. **Costs** tab first: enter transport, fees, how much lower you sell. Without them every number is before costs.
2. **Budget** tab: 2,000 ₾, sell within 60 days, Careful.
3. Read each line: where, how many, sell for, break-even, left over. Read "not placed" and why.
4. **Leave out** a line you do not like; the mix is worked out again.
5. **Save all as plans**. Each plan now tracks its price.
6. Optional: switch on **New chances** at the end of the page.

### 5.4 "This one idea looks good. Is it?"

1. **Ideas** tab, for example the Samsung fridge: 1,439 ₾ at Megasmart, 2,299 ₾ at Gigant.
2. Read **Against it**: a buyer can buy it at the cheaper shop too; no warranty from you.
3. Open the product, compare the titles of both shops. If unsure, answer "It is something else".
4. **Calculate a resale**: pieces, fee, sell-by day, your hoped price. Save as a plan.
5. When you buy: **I bought it**. When you sell: **I sold some**.

### 5.5 "I hold three things. Am I in trouble?"

1. **My purchases**, group **To sell**. The ones to look at first are on top: past your day, shops below your break-even, falling.
2. Read the facts: "Shops now from …, below your break-even …", "Falling: … in 14 days", "Price to ask about …".
3. Decide yourself. Record a sale with **I sold some**.

```mermaid
stateDiagram-v2
  [*] --> Idea: Ideas, Niches or Budget
  Idea --> Plan: Calculate a resale / Save all as plans
  Plan --> Purchase: I bought it
  Purchase --> Purchase: Hold or sell facts, messages
  Purchase --> PartlySold: I sold some
  PartlySold --> Sold: I sold some, until none is left
  Purchase --> Sold: I sold it
  Sold --> [*]: Result after costs, compared with the estimate
```

### 5.6 "A friend offers me a used iPhone 13 Pro. Is the price fair?"

1. **Second-hand → Check a price**. Enter what it is, the price, the condition.
2. If there are enough similar listings: the normal price, the most to pay, a first offer, and **Before you pay**.
3. If not: "Too little to compare". Add prices you saw (Facebook, a market) with **Add prices I saw**; from 5 they make a normal price.
4. For phones, tablets and smart watches of the shops, Ideas, Spend my budget and Hold or sell show a **second-hand price**: what private ads on yarmarka.ge ask (the app reads them with the shops, not with the second-hand sites), when there are at least 12 of them. A check on 2026-12-06 (a script, not the app) expected it for about 12 iPhone products; on 2026-12-07 no idea showed one (some said "too few"). Not proven. Everything without one says "We cannot say".

### 5.7 "The shop I want is not read"

1. Search it. **Who sells such things** says why: off, waits for its rules, stopped, forbids programs.
2. Waits for its rules: Settings, Sites, **Read its rules**, open them, answer.
3. Forbids or refused: open its page in Chrome, click the extension, **Save**. Or **Add a price yourself**.
4. Not in the list at all: Settings, Sites, **Add a shop**.

### 5.8 "Morning check: what changed, and can I trust it?"

1. Open the **Money brief** (Home block or the message). Today or Last 7 days.
2. Open **Data today**: how fresh, how many sites need you.
3. Settings, Sites, **Data health**, filter **Needs you**: take the one action of each.
4. Settings, Sites, Not sorted, **Same product?**: answer a page of pairs. More joined pairs give more comparisons between shops.

---

## 6. What the app will never do

These are rules of the product, and the screens use the words above to keep them.

| It never… | So instead… |
|---|---|
| **promises profit or forecasts a price** | It shows differences between prices that were seen, with their day. "These are differences between prices, not profit." "This is your number, not a forecast." "Too early to say" comes with the day it can be judged. |
| **calls a price good because the shop says it was reduced** | "The shop says it was" is grey text and decides nothing. A good price needs our own history or other shops. |
| **tells you to sell or to hold** | Hold or sell gives facts. "Sell" is only the button that records a sale. |
| **invents your costs** | Without your costs it says "before costs" or "Costs not set". |
| **fills a budget with weak ideas** | Money that cannot be placed is named, with the reason. |
| **joins two products by a guess in "Same product?"** | You say Same, Not the same or Skip. Products matched by their titles are marked, and the Careful budget does not count them. |
| **shows an old price as current** | Every price has its age. After 7 days it is grey and counts for nothing. A price 100 times away from its kind says "Check it first" and is never the cheapest. |
| **reads a site that refused or forbids programs, or gets around it** | It stops at once and waits for "Continue reading". If the site refuses again, it stops again. |
| **switches a site on by itself** | Sites that wait for their rules, Shopify shops and sites without a real robots.txt stay off until you answer. |
| **follows a shop to another site** | A list that sends the app elsewhere waits for "Leave it out" or "Read it again". |
| **opens a link you give it** | It only keeps it. You can save the page with the extension or type the price. |
| **stores seller personal data** | No names, phone numbers, messages, descriptions or photos, even when a site sends them. |
| **mixes your own prices into the lists of the sites** | Your typed and saved prices are marked as yours. A typed shop price never changes another verdict. |
| **sends your data away** | It runs on this PC, without account or cloud. The only messages out are Telegram, if you connect it. The extension talks only to the app. |

How these rules are enforced in the code: [3. System design](3-system-design.md) and [4. Technical flow](4-technical-flow.md).

---

## 7. Glossary

| Word in the app | Meaning |
|---|---|
| **Kind** | A list of the same sort of thing across shops, for example "Milk" or "Fridges and freezers". About 350 kinds. |
| **Usual price** | The middle price of a product in one shop over the days we know. Needs 14 days with at least 3 looks. Possible from 18 December 2026. |
| **Good price** | At least 10% (your setting) below its usual price, or below the middle price of at least 2 other shops. |
| **Normal price** (shops) | Near its usual price. |
| **Cheaper elsewhere** | Another shop has a current price at least 5% lower. |
| **Above its usual price** | At least 10% above it. |
| **Lowest price we have seen** | For goods that are always "on sale" and so have no usual price: at least 10% below the reduced price it had for 14 days or more. It is not called a good price. |
| **Check it first** | More than 40% below the next shop, its usual price (when seen on one day only) or the pricechek.ge price, or 100 times away from its kind. Often a wrong match or size. |
| **Too early to say** | None of the above can be judged yet. |
| **The shop says it was** | The shop's crossed-out price. Shown, never counted. |
| **Current / old price** | Current for 7 days after it was seen. Then grey, counting for nothing. |
| **Seen … ago** | The age of a price: when the app last saw it. |
| **Offer of the chain** | A supermarket offer read on ekalata.gov.ge. Not every branch may have it. |
| **Seen on pricechek.ge** | A price that the comparison site pricechek.ge shows, always named. |
| **Your price** | A price you typed or saved with the extension. |
| **Track** | Keep the daily price of a product from today, one click. |
| **Tell me when** | Track with a condition that sends a message. |
| **My list** | Everything you track or watch. |
| **Idea** | A product that costs clearly less in one shop than elsewhere or than before. |
| **Difference** | Between two seen prices. Not a profit. |
| **Break-even** | What each piece must sell for so that you lose nothing, with costs and fee. |
| **Left over** | What stays if each piece sells at the price shown. |
| **Tied up** | Money in goods not sold yet, and for how many days. |
| **Careful / Normal / Open** | How strict the evidence for an idea or niche must be. |
| **Niche** | A group of goods with signs from prices and stock. |
| **Sign** | One fact for a niche, met or not met, with its numbers and source. |
| **Plan** | A purchase you have not made yet. It counts in no sum. |
| **Purchase** | What you bought, with pieces, costs and sales. |
| **Hold or sell** | The facts on an unsold purchase. Not advice. |
| **New chance** | A new idea that fits your budget choices; a message. |
| **Money brief** | One page of what changed that touches your money. |
| **Update now** | A fresh read of a product, a search or a site, within the site's pages of the day. |
| **Round** | One full pass of the app over all lists of a site. 1 to 6 days for most sites, more for slow ones. |
| **Pages of the day / pause** | How many pages the app reads from a site per day, and the seconds it waits between two. |
| **Stopped by the site** | The site refused, limited or forbade the app. It is not read until "Continue reading". |
| **Read its rules** | A site that stays off until you read its terms and answer. |
| **No robots.txt** | The site's robots.txt address shows a web page, so nobody can say what it allows. It waits for your answer. |
| **Pages changed** | The site's pages look different, so its reader needs a fix. Its prices stay current until they are 7 days old. |
| **Data today / Data health** | How complete and fresh the data is, per site and in all. |
| **Checked restore** | A backup restored into a separate database and counted, to prove it can be read back. |
| **Same product?** | Pairs from two shops that may be one product. Only you join them. |
| **Not sorted** | Shop categories without a kind, and goods whose title and site disagree. |
| **Good deal** (second-hand) | An asking price at or below the most to pay, compared with at least 15 similar listings, seen in the last 3 days, nothing important missing. |
| **Normal price** (second-hand) | What half of the similar listings ask. Asking prices, not sales. |
| **Most to pay** | The resale price (lower quarter less 5%) minus your costs, with a margin left. |
| **Cheap, check it first** | Second-hand: cheap but not proven, or 30% or more below the middle. |
| **Second-hand price** | What private ads on yarmarka.ge (read with the shops) ask for a used phone, tablet or watch, from at least 12 ads. Careful: the lower quarter less 5%. |
| **Watch this / Check now** | Second-hand: look for new offers regularly / read the newest listings once, now. |
| **New finds** | What your lists found in the last 7 days. |
| **Save a page** | The Chrome extension that stores the open page when you click. |

---

**Detailed documents.** Shops, verdicts and words: [PRODUCT_SHOPS.md](../PRODUCT_SHOPS.md). Second-hand rules: [PRODUCT.md](../PRODUCT.md). Budget, hold or sell, chances, brief: [PLAN_0.9.md](../PLAN_0.9.md). Niches and the whole market: [PLAN_0.8.md](../PLAN_0.8.md), [PLAN_MARKET.md](../PLAN_MARKET.md). Update now, data health, same product: [PLAN_0.10.md](../PLAN_0.10.md). What is proven and what is not: [HANDOFF.md](../HANDOFF.md). Start in four minutes: [OVERVIEW.md](../OVERVIEW.md).
