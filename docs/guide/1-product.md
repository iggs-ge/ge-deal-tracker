# GE Deal Tracker: Product

Written for **version 0.13**, which runs on this PC since the upgrade of 2026-12-11 at 17:14. The screens below are those of 0.12 and 0.13 ([section 4.15](#415-version-013-the-new-screens)); 0.12 changed how the screens look and how things are found, and added six **Dashboards** ([section 4.13](#413-dashboards-new-in-012)); where 0.11 was different, the text says so. **Version 0.14** (prices of small US shops that sell through Shopify) is built in the working folder and **not running yet** (2026-12-12): its screens are in [section 4.16](#416-version-014-us-shops-not-running-yet) and use cases 5.23 to 5.26. **Version 0.11** (the USA market, [section 4.12](#412-the-usa-version-011)) ran on this PC from 2026-12-08 until the PC restarted on 2026-12-09; the USA was off and no key was set, and it is still off in 0.13, so every dollar price below is made up. Numbers of real data were read from the app (`http://127.0.0.1:5080/api/...`) on 2026-12-07 or 2026-12-08, as each says, and are rounded. How to upgrade to 0.14: [HANDOFF](../HANDOFF.md#upgrade-to-014).

The guides: **1. Product** (this one) · [2. Business](2-business.md) · [3. System design](3-system-design.md) · [4. Technical flow](4-technical-flow.md).

Contents: [What it is](#1-what-it-is-and-who-it-is-for) · [The problem](#2-the-problem-it-solves) · [Map of the screens](#3-map-of-the-screens) · [Every screen](#4-every-screen) · [The USA](#412-the-usa-version-011) · [Dashboards](#413-dashboards-new-in-012) · [The look](#414-the-look-design-system-of-012) · [0.13](#415-version-013-the-new-screens) · [US shops (0.14)](#416-version-014-us-shops-not-running-yet) · [Use cases](#5-everyday-use-cases) · [What it never does](#6-what-the-app-will-never-do) · [Glossary](#7-glossary)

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
| Prices seen in the last 2 days (the measure until 0.12; from 0.13 the share is of 7 days) | 98% |
| Products sold by 2 or more shops | about 2,600 (about 1%) |

Two markets live side by side and are never mixed:

| | Shops (new goods) | Second-hand |
|---|---|---|
| What | Food, clothes, electronics, toys, tools, everything for New Year | Cars, flats, phones, parts, other goods |
| Word for a cheap one | **Good price** | **Good deal** |
| Compared with | Its own usual price, and other shops | At least 12 similar listings |
| State today | The main part of the app | Six of seven sites refused or limited the app. Only gancxadebebi.ge is read |

**Version 0.11 adds a third side, the USA** (it ran from 2026-12-08, with the USA off and no key): offers of eBay and Best Buy, read only through their official APIs with the owner's own keys, never mixed into the Georgian lists, and each shown as a **landed price in lari in Tbilisi**. US prices are never kept as history: their licences allow only short copies.

**Version 0.12** (running from 2026-12-10 to 2026-12-11) takes nothing away. The owner asked: "change ui/ux to be easier and intuitive" and "i want to have some kind of dashboards where i can visually see price changes for products and maybe other dashboards". So it brings a menu of his daily places, a Home that starts with "what should I look at today", shorter screens, and six dashboards: product prices, biggest changes, prices by kind, my money, data health, and USA vs Georgia. Every old address still opens, at its new place.

**Version 0.13** (running since 2026-12-11) adds what the owner chose for buying now and selling later: signs that goods go fast or slow from shops (always "disappeared", never "sold"), how past ideas turned out after 7, 30 and 90 days, messages on his phone through a Telegram bot of his own, his books with receipts and notes near official limits, help to price and word an ad for a thing he holds, when prices of a kind usually move from our own history, and a server mode for later that is off unless set. No new market and no new site.

**Version 0.14** (built, not running yet) gives the USA side prices without any key: the public price lists (`/products.json`) of small US shops that sell through Shopify, read slowly, by the owner's decision of 11 December 2026, even where Shopify's standard terms forbid it; the risk is his. The prices are kept in dollars, with their history, in tables of their own, never as Georgian shop prices. A US shop item is set beside a Georgian product only when the owner says "Same": a LEGO set number, a maker code or a model only proposes it. The app can hold about 8,000 such shops, but it starts with 5: the others come from a file of shop addresses that the owner gives it ([4.16](#416-version-014-us-shops-not-running-yet)). Amazon, Walmart, Target, eBay and Best Buy are never read this way. No new market.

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
| "Is it cheaper to bring it from the USA? Above 300 lari there are taxes and fees." (0.11) | Every US price also as **landed in Tbilisi**, part by part, with the official 300 ₾ rule, the forwarder by weight and the National Bank rate; set against the cheapest Georgian shop. |
| "Does this kind sell fast?" (0.13) | **Disappeared**: how many shop offers of a kind disappeared within 14 or 30 days, from clean cases only, with Goes fast or Goes slow. Never called a sale. |
| "Did the ideas of this app make money?" (0.13) | **How ideas did**: every idea written down on its day and looked at after 7, 30 and 90 days, with how many cases. |
| "Tell me on my phone." (0.13) | **Messages on your phone**: Telegram, with your own bot, only what you switch on. |
| "What did I earn this year, and am I near a tax limit?" (0.13) | **Books**: months and years of your own numbers, receipts, a CSV, and notes from official limits with their source and day. "We are not tax advisers." |
| "What should I ask for this, and what do I write?" (0.13) | **Help me sell**: an asking range with its reasons, the ad text in English and Georgian, and where to post. |
| "When do these get cheaper?" (0.13) | **When to buy, From our prices**: shop offers per week around holidays, and how a kind moved, from our own history; "Not enough history yet" until there is. |
| "I have no eBay or Best Buy key. What do US shops ask?" (0.14) | **US shops**: the price lists of small US shops on Shopify, read one at a time, with a landed price in lari, the shop's weight when it gives one, and the age of every price. Pairs only by your "Same". |
| "I want to see price changes, not read tables." (0.12) | **Dashboards**: the price of one product over time across shops, the biggest drops and rises of the market, a weekly index per kind, my money, data health, USA vs Georgia. Each chart has its table, and every price its age. |

---

## 3. Map of the screens

**The menu of 0.12** is made of the owner's daily places: look (Home, Dashboards), find (Shops), act on money (Resell) and follow (My list).

| Wide screen (1024 px and more): sidebar | Phone: bottom bar of 5 | Opens |
|---|---|---|
| Home | Home | `/`, "Today" |
| Shops | Shops | `/shops` |
| Second-hand | (not in the bar: the Home block "Second-hand: good deals", the search suggestion for used ones, and "Look in second-hand" when a shop search finds nothing) | `/second-hand` |
| **Dashboards** (new) | **Dashboards** | `/dashboards`, which opens Product prices |
| **Resell** (new) | **Resell** | `/resell/budget`, Buy to resell with Spend my budget first |
| My list | My list | `/my-list` |
| Settings, at the foot of the sidebar | a gear in the header | `/settings` |

Under the sidebar menu one line says how the data is: **"Data: no new problems"** or **"Data: 5 new problems"**, a link to Dashboards, Data health. It counts only sites whose trouble began yesterday or today, so it does not warn every day about the same known things. The top bar of every page has a search field, the **Updates** badge (when an update waits) and the **New finds** bell. In 0.11 the menu had five entries (Home, Shops, Second-hand, My list, Settings), Buy to resell was a grey button on Shops, and the sidebar had four technical lines.

```mermaid
flowchart LR
  subgraph Menu
    H[Home<br/>Today]
    S[Shops]
    SH["Second-hand<br/>(wide screens)"]
    D[Dashboards]
    R[Resell]
    ML[My list]
    ST[Settings]
  end

  H --> T["4 tiles: changes, My list,<br/>My money, sites to fix"]
  H --> LA[Look at these<br/>from the money brief]
  S --> F[Search results<br/>and a kind]
  F --> P[Product page<br/>Price over time]
  S --> AP[Add a price yourself]
  S --> NY[New Year]

  subgraph Dash[Dashboards]
    D1[Product prices]
    D2[Biggest changes]
    D3[Prices by kind]
    D4[My money]
    D5[Data health]
    D6[USA vs Georgia]
    D7["Disappeared (0.13)"]
  end
  D --> D1 & D2 & D3 & D4 & D5 & D6 & D7

  subgraph Resell[Buy to resell]
    B[Spend my budget]
    I[Ideas]
    MP[My purchases<br/>plans, hold or sell]
    N[Niches]
    MORE["More: Books, How ideas did (0.13),<br/>When to buy, From the USA (USA on),<br/>Costs, Money brief"]
  end
  R --> B & I & MP & N & MORE
  P --> USB["More: Look in the USA,<br/>Cost of a US price (0.11)"]

  SH --> CP[Check a price]
  SH --> MK[Prices of the second-hand market]
  SH --> LP[Product and listing pages]

  ST --> WS[What I want to see]
  ST --> WL[Watch list]
  ST --> AR[Alerts and rules]
  ST --> SI[Sites]
  SI --> NS["Not sorted: Categories,<br/>Title and site disagree,<br/>Same product?,<br/>Same in the USA? (0.11)"]
  SI --> AS[Add a shop]
  ST --> PH["Messages on your phone (0.13)"]
  ST --> SP[Save a page]
  ST --> DA["Data: Data today,<br/>backups, download"]
  ST --> MK2["Markets (0.11):<br/>Georgia, USA"]
  MK2 --> US14["US shops (0.14):<br/>Read US shops, types of shop,<br/>Add hosts, kinds left out"]
  MK2 --> WL2[What to look for<br/>in the USA]
  MK2 --> IC["Import costs:<br/>Cost of a US price,<br/>How we count"]
  MK2 --> SI
  T --> D2 & D4 & D5
```

**Old addresses still work** (0.12). They lead to the new place and keep their filters and the `#` part:

| Old address | Opens now |
|---|---|
| `/flips` (My purchases) | `/resell/purchases` |
| `/flips?tab=costs` | `/resell/costs` |
| `/flips#flip-3` (one purchase) | `/resell/purchases#flip-3` |
| `/settings/sites?view=health` (with `show` and `market`) | `/dashboards/data` with the same `show` and `market` |
| `/dashboards` | `/dashboards/prices` |

The older moved addresses of 0.5 to 0.10 (`/ideas`, `/deals`, `/focus`, `/explore`, `/sources`, `/rules`) still lead where they did.

Since 0.11 the Settings page has a fourth group, **Markets**, between "Money and alerts" and "How the app works". The blocks and tabs of the USA (In the USA, Look in the USA and Cost of a US price on a product page, the block under search results, From the USA, Include the USA, the USA line of Data today) appear only while the USA is on. The pages under Markets open at any time; "What to look for in the USA" and "Same in the USA?" then say that the USA is off, and "Cost of a US price" still works.

---

## 4. Every screen

### 4.1 Home

**Today** (0.12; in 0.11 the title was "What do you want to buy?"). Under the title one line: the day, and "Asking prices we saw, not sales." Then the search field, labelled **"What do you want to buy?"**, which looks in shops and in second-hand at the same time. Then blocks. You choose which ones, in which order, and 3 or 5 rows each, with **"Change this page"** at the end of the page.

| Block | Shown at first | What it shows |
|---|---|---|
| **At a glance** (0.12) | yes | Four tiles, each a link with its age (below) |
| **Look at these** (0.12) | yes | At most 5 rows from the money brief of the day: My list messages (reached your price, new lowest), what you hold below break-even or past your day, then new chances; each says why it is here. "See the whole brief" opens the brief. It replaces the Money brief block of 0.11 |
| My list | yes | What you track, and its price now |
| New Year | yes, in season | Tree and lights, table, presents, warm clothes |
| Ideas to resell | yes | The first ideas from Buy to resell |
| Worth a look in shops | yes | Good prices first; when there is none: "No price that we can call good today" and the facts that help |
| Ends in the next 3 days | yes | Offers whose last day is near |
| Second-hand: good deals | yes | Good deals from the listings |
| To sell | no | Your purchases not sold yet |
| Cheaper since you began | no | Things on My list that are cheaper now |
| Data today | no | One line on how complete and fresh the data is |

**The four tiles** (one request, `/api/dashboards/today`, so they show at once; the slower blocks below wait with a grey placeholder):

| Tile | What it says | Opens |
|---|---|---|
| **Price changes found since yesterday** | How many shop prices changed, "▼ 1 down · ▲ 3 up", and the shop offers starting or ending counted apart ("40 shop offers starting or ending, apart"); "as of 14:30". If the count is more than 2 hours old: "Changes not read since 11:00" | Dashboards, Biggest changes, 1 day |
| **My list** | "2 cheaper", "of 7 you track · 1 reached" | My list |
| **My money** | Money tied up, in how many purchases, and the result of what you sold | Dashboards, My money |
| **Sites that need a fix** | How many, "5 new since yesterday", and "26 new sites to decide" as its own link | Dashboards, Data health, filtered so that the number is the number of rows it opens |

Each tile has its empty words ("No change found since yesterday", "Nothing tracked yet", "Nothing bought yet", "All sites read fine"). It says "found", not "changed": a site is read every 3 to 6 days, so a change found today may be some days old.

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
- **Save search** (one dialog in 0.12) and, for a kind, **Tell me when**. In the Save search dialog, **Tell me when** (never, a good price, at or below an amount, at each new lowest price; it starts at "at each new lowest price") shows only when the search is one kind with at most brand, shop, size or for whom: then saving also makes a tracked line, as Tell me when does. For any other search it says "Messages work for one kind, with brand, shop, size or for whom only." and saves the search alone. In 0.11 these were two acts in two dialogs.

A search that finds no shop price (0.12) says so first, then offers **Look in second-hand** with the same words, and keeps **Who sells such things** folded under it.

Product names (0.12) carry their model when it is known ("Ekrani Book 15, 16/512" in place of "Laptops, Ekrani"), with the kind as a small label. Without a model the name stays as before.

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

The parts of the page, in their order of 0.12: the name, the price large with its shop and age, the verdict, one main button **Track** and **More**; then **Price over time**, **Where**, **Is it a good price?** and the rest.

| Part | What it says |
|---|---|
| **Is it a good price?** | The verdict, and three voices kept apart: **What we saw** (its own history), **What other shops ask**, **What the shop says**. Before 18 December our own history is too short, so only other shops can show a good price. |
| **Where** | Each shop with price, price per unit, age, stock ("only a few left, says the shop"), sizes there, and the link to the shop. Sold-out ones say since when. 0.10 also shows each shop's own title. |
| **Price over time** (0.12; "Price history" in 0.11) | A line per shop, only what we saw. A gap means we did not look. Read below. |
| **To resell** | The next cheapest shop and the difference to it, before your costs. Not shown when the question "is it the same thing?" is open, or a shop allows its prices for own shopping only. |
| **To store** | For offers: how much one piece saves against its usual price, and the last day. |
| **Used, with a warranty** / **Average of the country** | The same model at a shop for used goods; the Geostat average of the kind, only to compare. |
| **Perhaps the same** | A product of another shop with the same brand, model and facts but a far price: "It is the same" or "Not the same". |
| **Kind** | "Not Milk? Choose the right kind." Your choice stays after the next reading. |
| Buttons | **Track** (the one main button). Under **More**: **Tell me when** (while it is not tracked), **Update now**, **Calculate a resale** (a plan), **I saw another price**, **Look in the USA** and **Cost of a US price** (0.11). In 0.11 they stood side by side. |

When some shops were joined to the product only by their titles, the page says so, and the Careful budget leaves them out.

**Price over time** (0.12) sits right under the price, in place of Price history. How to read it:

- **Period** (7, 30 or 90 days, or All; 30 at first), **Condition** when there are new and used prices, and **Shops**: the cheapest 5 now, or up to 5 you choose. The choices stay in the address, so a view can be kept as a bookmark.
- Four tiles: **Cheapest now** (price, shop, when seen), **Change of the cheapest** ("▼ 0.61 ₾ −17% since 9 Nov": the cheapest price we knew that day against the cheapest now; when our prices begin later than the period, it says "since 4 Dec, our first price"), **Lowest** and **Highest** in the period, each with its shop and day. They count all shops; when the chart shows fewer, a line says so.
- With prices of one day only there is no change: "We saw prices on 5 Dec only… We can say more after the next look." No day is promised, also for today: sites are read every 3 to 6 days.
- A change of more than 40% either way carries **Check it first** (on the tile, in the table and on the board): such a jump is often a wrong match, an accessory or a price for another amount.
- The chart: a step line per shop, a dot for a price seen on one day, a break where nobody looked. It always runs to today, so a product nobody saw lately ends with an empty stretch. Asking prices, not sales.
- "Cheapest" is the cheapest price we trust. A lower price that says "Check it first" is named apart ("left out: to check first"), and Cost of a US price compares with the same trusted price.
- While the USA is on and the In the USA block has a paired eBay offer with a landed total, the chart draws one dashed line at that landed price to resell, "Landed today, eBay, seen 2 h ago". It is a level of today, never a US line over time.
- **Show as table**: per shop now, first, change, lowest and highest, every price with its age; under it **Every price we saw**, each price period with what the shop says ("reduced", "it was 4.50 ₾": shown, never counted). On a phone the table is open at first, and its cards flow with the page (no small box that scrolls).

The same card is on **Dashboards, Product prices** ([4.13](#413-dashboards-new-in-012)).

### 4.4 My list, Track and Tell me when

**Track** is one click on any price: from today the app keeps the product's price of each day that it looks. **Tell me when** is the same thing with a condition. You choose a product or a whole kind (for example "Winter jackets, size M"), a shop or any shop, and when to tell you:

- when it is a **good price**;
- when it costs **an amount or less** (or an amount per litre, kilo or piece);
- **at each new lowest price**;
- **nothing**, only keep its history.

Before you save, the form shows what fits now ("The cheapest: … at …"). If the goal is reached already, it says so: no message comes until it gets cheaper still.

Three ways to follow something stay three in 0.12, each with its own dialog or switch: **Track** a shop price or a kind (with Tell me when as its condition), **Track new offers** for second-hand (it was "Watch this": how often sites are looked at, and Telegram), and **Follow** a niche (one tap, at most one message a day). A saved search can carry a Tell me when too (4.2).

**My list** shows each thing with its line since the first known price (for example "12 ₾ less (8%) since 4 Dec"), lowest and highest, the state (Reached, Waiting, Paused) and why a price may not be fresh ("We cannot read its own page", "You typed this price. Please look again"). You can sort it, **Compare** 2 or more things on one chart, and **Download as a table**. Second-hand watches are on the same page. On 2026-12-07 the list was empty.

### 4.5 Second-hand

The second-hand page has its own search ("Prius, flat in Vake, iPhone 13"), the kinds of things with how much of each the app can see, **"I can spend"** with city and size to find cheap offers, **Your checks**, and buttons for **Check a price**, **Prices** and **My purchases**.

| Screen | What you do there |
|---|---|
| **Check a price** | Enter an offer you found (what it is, price, details; a VIN for cars). The app compares it with similar listings and says how it stands. You can also **Add prices I saw** (Facebook, a market): from 5 of them they make a normal price. In 0.12 it also takes a model typed by hand that no listing has ("Not in our listings: the answer is weaker"), fills brand and model from the search words, and names the cheapest used price of the same model in shops beside the shop price. |
| A product (for example a car model) | **Normal price** (what half of them ask), good deals, "Cheap, check them first", other offers, how long such listings stay. **Track new offers** ("Watch this" until 0.11) and **Check now**. |
| A listing | **Is it worth it?**: first offer and the most to pay. Price history, details, **Similar listings**, **What we checked** (official facts), **Before you pay** (a checklist), **If you sell it again**. |
| **Track new offers** / **Check now** | Track new offers: the app looks for new offers and tells you about good deals. Check now: it reads the newest listings of the category at once, within today's pages. It never sends your words to the site. |
| **Prices** | The normal price of each group over time. |

A **normal price** needs at least 12 similar listings of the last 30 days. A **Good deal** needs an asking price at or below the most to pay, at least 15 similar listings, a listing seen in the last 3 days and no important fact missing. Exact rules: [PRODUCT.md](../PRODUCT.md).

**Honest state:** six second-hand sites (myauto, mymarket, myparts, myhome, autopapa, ss.ge) stopped the app. Only gancxadebebi.ge is read, and most of its ads have no price. These rules have never found a real good deal yet.

### 4.6 Buy to resell

**Resell** in the menu (0.12; in 0.11 a grey button on Shops) opens it on Spend my budget. One title, "Buy to resell", and a tab bar of four: **Spend my budget** (`/resell/budget`), **Ideas** (`/resell`), **My purchases** (`/resell/purchases`), **Niches** (`/resell/niches`); under **More**: **From the USA** (while the USA is on), **When to buy**, **Costs** (`/resell/costs`) and **Money brief** (`/brief`). The More button reads "More: Costs" when you are on a page under it; Escape closes it. Each tab has its own address and its own name as the title of the browser tab. Ideas begins with the warning *"These are differences between prices, not profit. You must find the buyer."* Budget and Niches carry a similar line ("not sales and not profit", "signs, not profit"). The Home block "Ideas to resell" repeats the Ideas warning. The other tabs do not carry it.

#### Ideas

One line per product that costs clearly less in one shop than elsewhere or than before. Each idea names **why** (another shop asks more now; it cost more while we watched; pricechek.ge saw it for more before), **against it** ("A buyer can buy it at the cheaper shop too", "Without the receipt the buyer has no warranty"), and **"You must sell for at least …"**. Filters: money for one piece, kind, smallest difference, why; orders: surest reasons first, largest difference, least money.

A difference so large that it may be another thing goes to **"Look at these first"**, where you answer **"I looked, it is right"** or **"It is something else"**.

Example, 2026-12-07: Samsung fridge RT42CG6000B1WT, **1,439 ₾ at Megasmart**, while Gigant asks 2,299 ₾ (seen 5 Dec): a difference of 860 ₾ (37%). Megasmart says it was 2,699 ₾, which is not counted. On that day there were about 590 ideas, and at least 100 to look at first (the page shows at most 100).

#### Niches

Groups of goods (a kind with a brand, theme or model) where prices or stock give **signs**: other shops ask more, few sellers, sold out in several shops, pieces fewer, used ones keep their price, season. Two more planned signs, "ads gone quickly" and "the lowest price rises", are not built ([2. Business, 3.6](2-business.md#36-niches)). You choose money, sell-within days, kinds, risk, new or used, large things. The niches fall into **You can begin**, **Worth watching** and **Too early to say**. You can **Follow** a niche (a message when a sign changes, at most one a day) or **Hide** it.

On 2026-12-07 with 2,000 ₾ and Careful: 4 to begin with (all LEGO themes, for example Botanical: Brickline is cheaper than Kubiki), 1 worth watching (used iPhone 13 Pro 128 GB), 271 too early to say. Stock signs can be judged from about 18 to 19 December.

#### Spend my budget

You say: **money**, **sell by** (days), **risk**, kinds, large things or not, at most pieces of one thing, at most share of the money in one kind and in one shop, and where you sell. The app answers with a short mix: what to buy, where, how many, **what each must sell for**, the **break-even**, and what is **left over** if each sells at that price. Money it cannot place is **not placed**, with the reason. It is never filled with weak ideas.

In 0.12 the answer comes first: your choices are one line ("2,000 ₾ · 60 days · Careful · Change"), and **Change** opens the form in place. A first visit with no saved choices answers at once with the defaults. In 0.11 the form of about 10 fields came first, and on a phone the answer was below it.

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

One page for **Plans** (not bought yet; they count in no sum), **To sell** and **Sold**. In 0.12 it starts with four tiles: **Money in unsold items**, **Planned, not bought**, sold, and **Result, all costs and fees taken off**, and a link to Dashboards, My money.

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

**Money brief** (`/brief`, under More in the Resell tab bar, and as a message; on Home its first rows are the block "Look at these", which took the place of the 0.11 block "Money brief"). One short page of what changed that can make or lose money, with **Today** or **Last 7 days**: new chances within your money, what you hold, niches that moved, your list, what can be judged from today, sites that stopped, season. It only puts together what other pages say, with their words. As a message: off, every morning (the default, from 08:00 Tbilisi time) or Monday morning, set in Settings, Alerts and rules. Nothing is sent on a day when nothing changed.

**Update now** (new in 0.10). A button on a product page, a line above search results, and a button on the card of a shop site.

1. First an **estimate**, which asks no site: per shop how many pages and how long, or why not now ("Its pages of today are used", "Its page is learned at the next round, on …").
2. Then the reading: each shop says **"Reading…"**, then **"Same price."** or **"New price: … (was …)."**
3. Limits: only the pages left for the site today and its pause between pages. A product update reads one product. An update above search results takes the first 20 goods of the page, at most 3 pages of a site and 10 sites. A site update (the button on a shop site's card) reads at most 20 pages. At most 5 updates wait. Until 20:00 the daily round leaves 1/20 of each site's pages for updates. "Do it first tomorrow" waits until 00:00.

Until an update is read, every screen shows the price from the database with its age. Not proven: Update now never read a real page before the upgrade, and most goods can be updated only after the next round of their list (about 5 to 6 days, more for slow sites). The 5 readers with product pages (own CS-Cart shops, Dressup, Topsport, Pricechek, Europroduct) can update at once. Details: [HANDOFF](../HANDOFF.md#not-proven-in-010).

### 4.8 Data health and Same product?

**Data health** (new in 0.10) answers "can I trust the data today?" in three places:

- **Data today**: one line on Settings, Data (and an optional Home block). On 2026-12-07: *about 249,000 shop prices from 217 sites and 890 second-hand ads; 98% seen in the last 2 days (from 0.13 the line counts 7 days); history since 4 Dec, "usual price" from 18 Dec; about 2,600 products in 2 or more shops (1%); 53 sites need you, 25 have errors; no checked restore yet.* In 0.12 "need you" is split in two links, "33 need a fix · 26 to decide" (the mix of 8 Dec), which open Dashboards, Data health with that filter.
- **Dashboards, Data health** (0.12; in 0.10 and 0.11 it was Settings, Sites, view "Data health", and that address leads there now): the share seen per day and a map of sites by days ([4.13](#413-dashboards-new-in-012)), and under them the table per site of 0.10: goods we hold, what the site says it has, seen in 7 days (2 days until 0.12), days for a full round, last success and failures, stock unknown, kind not recognised, new and gone since yesterday, and **one action** each ("Read its rules", "Yes, read it", "Leave it out", "Switch on", "Nothing to do"), 25 sites a page. Filters: needs a fix, to decide, errors, stopped, slow (and "needs you" for old links, which is both needs a fix and to decide).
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
| How the app works | **Sites** | Each site on or off, pages a day, seconds between pages, how often; **Needs you** (read its rules, no robots.txt, a list sent to another site); **Continue reading** for a stopped site; **Add a shop**; **Not sorted**. In 0.12 the filter comes first and the sites are in three groups with counts, **Needs you**, **Errors** and **No trouble** (folded; it also counts sites not read yet and off); the rules and links of each card are under "Details". Data health moved to Dashboards |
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

### 4.12 The USA (version 0.11)

The owner asked to "extend it to foreign (USA) market like ebay amazon etc. so u can choose which markets to get info", and noted that "above 300 lari we need to pay taxes and transportation fees also". This section is what 0.11 does. No US source has been asked with a key yet, so every dollar price here is made up.

**Which US sources.** Of 34 US sources looked at ([research/usa-sources.md](../research/usa-sources.md)), only two have an official API that a private person may get without sales, a paid plan or an approval per brand, and both may still say no:

| Source | What it brings | How you get in | Shown | Used for ideas |
|---|---|---|---|---|
| **eBay** (Browse API) | The widest choice, new and used; fixed prices only, no auctions | A free developer account, then **eBay's approval** of production access through the eBay Partner Network | 6 hours after it was read | Yes |
| **Best Buy** (Products API) | Retail prices with UPC, model number, weight and size | A free key, but only for an e-mail of a company or your own domain, not Gmail or Yahoo | 24 hours | **No**: its licence allows the copy only to display it |

Amazon forbids robots, and its Creators API needs 10 affiliate sales in 30 days; Walmart, Target and the like need an approval per brand. In 0.11 to 0.13 no US website is ever read, and without any key only "Cost of a US price" works. **0.14** adds a third way in without a key: the price lists of small US shops on Shopify, by the owner's decision ([4.16](#416-version-014-us-shops-not-running-yet)).

#### Markets

Settings, **Markets**: one line per market with its currency, its sources on, keys added, and a switch. Georgia is on, the USA off at first.

- **Switching the USA on** while no key is set opens "Read the USA?": what the USA needs (official APIs only; your own key; eBay's approval; Best Buy's company e-mail; that "Cost of a US price" works without a key; where keys are kept) and a choice of **your forwarder**.
- **Switching Georgia off** asks first: no Georgian site or shop is read until it is on again; prices you have stay and turn grey after 7 days; ideas from the USA need current Georgian prices. The dollar rate and the official facts are still read.
- Under the USA: links to **What to look for in the USA**, **Sources of the USA and their keys** and **Import costs**.

#### Sources of the USA and their keys

Settings, Sites, with the filter **Market: USA**. Each US source has a card like a Georgian site, with its access ("Key after the source approves you", "Free key, needs a company email"), the key state ("Needs your key", "Your key worked …", "eBay refused your key: invalid_client"), "Its limit: eBay allows 5,000 calls a day", "23 of 400 calls today", and "How to get your key" with the steps and the links to its terms. The steps on the card appear one after the other, never out of order:

```mermaid
flowchart LR
    M["USA switched on<br/>(Settings, Markets)"] --> R["Read its rules:<br/>'They allow it'"]
    R --> A{"eBay?"}
    A -->|yes| AP["Approval: 'eBay approved my<br/>Buy API production access'<br/>and its day"]
    A -->|no| RB
    AP --> RB{"robots.txt<br/>question?"}
    RB -->|"asked"| Y["Answer Yes or No"]
    RB -->|"none"| K
    Y --> K["Your key: paste,<br/>'Save and try the key'<br/>(1 call, source stays off)"]
    K --> S["Switch the source on"]
    S --> L["It reads the lines of<br/>What to look for"]
```

The key is typed into password fields and never shown again. It is kept only in the file `.secrets\appsettings.Local.json` in the project folder, which OneDrive copies to the cloud; the card says so. **Remove the key** deletes it and switches the source off. A refused key stops the source until you save a new one (or "Try the same key again"). The calls of a day can be set from a list (eBay 200 to 4,500, default 400; Best Buy 100 to 5,000, default 300). How to get each key: [HANDOFF, Keys you must get](../HANDOFF.md#keys-you-must-get-and-how).

#### What to look for in the USA

Settings, Markets, **What to look for in the USA**. "Only what is on this list is read in the USA. It is not the whole US market." Lines come four ways:

| Way | How | What is asked |
|---|---|---|
| **Products of my Georgian ideas** | A list: None, 25, 50 (default), 100 products. My list first, then the dearest current ideas. These lines come and go with the ideas | The product's barcode (eBay `gtin`, Best Buy UPC when it is a US one), else its maker code ("LEGO 43240"), else its model, else its title |
| **A kind and brand** | Kind and brand chosen from lists, conditions (New, Open box, Refurbished, Used), at most a price in USD, all sources or one | The brand and kind words |
| **A product** | **Look in the USA** on a Georgian product page | As the ideas |
| **Words** | Typed, the last way, for things without a Georgian product | The words |

Each line shows what each source is asked ("eBay is asked for barcode 0673419372345"), when it was read and is read next, and **Pause** / **Go on**, **Remove**, **Read now** (within the calls of today) and **Offers** (what it found, with landed prices). eBay reads a line every 6 hours, Best Buy every 24.

#### Landed in Tbilisi: the breakdown

Every US price is shown beside its **landed price**, never alone: "49.99 $ · about 243 ₾ in Tbilisi to resell". A panel opens the breakdown. Example from the tests, with a **made-up** eBay price: a LEGO set at 49.99 $, free US shipping, our guessed 1.0 kg, USA2Georgia, rate 2.5902 ₾ per $:

| Part | ₾ | From |
|---|---|---|
| Item, 49.99 $ | 129.48 | the source |
| US sales tax | 0.00 | Delaware has no sales tax (USA2Georgia's warehouse) |
| US shipping | 0.00 | the source |
| Freight, 1.0 kg × 9.95 $ | 25.77 | USA2Georgia, tariff of 7 Dec · **estimate**: weight of construction sets, change it |
| Handling | 2.00 | USA2Georgia |
| Import duty 12% | 18.63 | **estimate**: rate of construction sets not checked |
| VAT 18% | 31.30 | Tax Code Art. 164-1, 166 |
| State fee | 20.00 | **estimate**: no fee found for a parcel up to 300 ₾ declared for resale |
| Clearance | 16.00 | USA2Georgia |
| **Landed in Tbilisi, to resell** | **243.18** | 3 of 9 parts are estimates |
| For your own use | 157.25 | up to 300 ₾ and 30 kg: no duty, no VAT (until 1 Jan 2028), no state fee, no clearance; the handling stays |

The **customs value** is item, US tax and shipping, freight and insurance: what it cost up to the border (here 155.25 ₾). The notes under it say: bought to resell, duty, VAT and fees are counted also below 300 ₾ (Tax Code Art. 9 and 199); the 300 ₾ count the shipping too (cautious); the rate is the National Bank's of its day, while customs uses the rate of the day of the declaration; not counted: your bank's own rate, courier inside Georgia, the new 3 ₾ per kg textile fee; "This is an estimate, not a customs decision." It also says when the parcel **arrives about** (here 4 Jan 2027 if bought on Monday 7 Dec, holidays counted). A parcel near the limit says that a heavier parcel or another day's rate may make it taxed. Above 300 ₾ the whole value is taxed, not only the part above. "How we count" lists every rule with its source and the day it was read.

#### Import costs and Cost of a US price

Settings, Markets, **Import costs**, all from lists:

| Choice | List | Default |
|---|---|---|
| Your forwarder | USA2Georgia, Camex, Gflex, Getit, Another forwarder (then its price per kg, 7.00 to 12.00 $) | USA2Georgia |
| Its US address is in | As the forwarder says, Delaware, Oregon (both no sales tax), Another state (then its tax, 0 to 10%) | As the forwarder says |
| US shipping when the shop does not say | 0, 4, 7, 10, 15 $ | 7 $ (an estimate) |
| Insurance | None, 1%, 2%, 3% of the item | None |
| Count taxes for | Both, To resell, For my own use (product pages) | Both. Ideas, the budget and niches always count "to resell" |
| Weight of a parcel per kind | A weight and a box from lists, instead of our guess | Our guesses for phones (0.5 kg), tablets, watches, headphones, laptops (2.5 kg), consoles, cameras, construction sets (1 kg), shoes, jackets, TVs (15 kg); any other kind: "We have no weight for this kind. Choose the weight of the parcel" |

**Cost of a US price**: "You saw a price in a US shop? See what it costs in Tbilisi." You open the US shop yourself and give the dollar price (the one number typed), the US shipping, the kind and the weight. The answer is the breakdown for both uses. Nothing is read and nothing is kept, and it needs no source and no key. On a Georgian product page (while the USA is on) the same button also sets the landed price against the cheapest Georgian shop: "The cheapest Georgian shop, Brickline, asks 179 ₾ (seen today): landed to resell, the US price is 64.18 ₾ more. A difference of asking prices, not profit."

#### In the USA, on a product page and under search

A block **In the USA** below "Where" on a product page, and below the Georgian results of a search, while the USA is on. It never changes a Georgian line.

- At most 5 offers of each source that may be shown now: **Best Buy, the cheapest landed first**, then **eBay, in eBay's order** (eBay's rules say "Partners and users are not permitted to sort items"; until eBay says whether that covers this app, the app keeps eBay's order).
- Each offer: source, title, condition, the dollar price, its age ("Seen on eBay 2 hours ago · may be shown until 16:00"), US shipping or "US shipping not said", **about … in Tbilisi to resell**, **for your own use …**, the count of estimates, **How we count**, and **Open on eBay** or **Open on Best Buy**.
- Above each offer how it belongs to the product: "By Best Buy's barcode …", "You said it is the same on …", or "Proposed: is it the same?" with Same, Not the same, Skip right there.
- When nothing can be shown: "Not looked for in the USA yet", "Nothing in the USA to show now. eBay offers may be shown for 6 hours." (the hours of each source), or "2 offers found by your search in the USA; none is paired with this product." Always: "Is this a low price for the USA? We cannot say: … no history of US prices is kept."
- General notes of US versions of the kind: "US iPhones since the 14 have no SIM tray (eSIM only)", "US plug and 110 to 120 V", "US keyboard".

#### Same in the USA?

Settings, Sites, Not sorted, fourth tab. Like "Same product?": a Georgian product (each shop's title, price, age) and an eBay offer that may be one, with the reason ("eBay says this barcode", "Same LEGO set number 43240", "Same model by the titles: Apple iPhone 15, 128 GB", or nearly the same words with prices at most 1.5 times apart after the landed cost). **Same**, **Not the same** (never again), **Skip** (7 days). Nothing is paired by a guess. The answer is kept for the barcode, the model or the listing, so it still holds after the offer is deleted; an answer for a model says "All US offers with this model will count as the same. Not for refurbished or used ones." Only new US offers pair, and only with new Georgian products. Best Buy offers are never proposed: they pair only by codes that Best Buy prints (UPC equals the Georgian barcode, or maker and model number equal the Georgian maker code). In 0.14 the tab starts with the items of US shops ([4.16](#416-version-014-us-shops-not-running-yet)); the eBay part follows.

#### From the USA, Include the USA, and sign I

**Buy to resell, From the USA** (a tab shown while the USA is on): "Bought in the USA and sold in Georgia: the landed cost to resell against the cheapest Georgian shop. Differences between asking prices with estimated costs, not profit. You must find the buyer."

- A line is a Georgian product with a paired **eBay** offer (the first in eBay's order that passes, never the cheapest picked by us). Buying price: landed to resell. Most it can sell for: the cheapest current new Georgian shop price (seen in the last 7 days), because nobody pays a reseller more than a shop asks.
- Each line: "629.00 $ on eBay: about 2,006 ₾ landed in Tbilisi to resell", "The cheapest Georgian shop: … at …, seen …", what to sell for, left over and its share, **Arrives about … to … if bought today (estimate)**, "for" and "against" (estimates in the costs, no Georgian warranty, US version notes, the Georgian price may move while the parcel travels, customs may add up parcels of one shop on one flight), and "Too early to say whether the Georgian price is its usual one: from 18 Dec".
- Filters: risk (Normal at first), landed cost up to, kind. **Careful has no ideas from the USA in 0.11**, and the tab says why: Careful takes only pairs by a code that a shop prints, and only Best Buy prints them, whose offers are for display only.
- When nothing passes: how many US offers were compared and paired, and why paired ones fell out ("cheaper in a Georgian shop than landed", "without a known weight", "with too little left over for the risk" …).

**Spend my budget, Include the USA** (off at first): ideas from the USA join the mix with their landed cost. Each line is one parcel of one shop, taxed as goods to resell (one state fee and one clearance for all its pieces). A line that would arrive less than 7 days before your sell-by day is "Not placed: arrives too late (about 4 Jan)". All of eBay counts as one shop for the shop limit.

**Niches, sign I, "Cheaper to bring from the USA"**: of the goods of a niche with a paired eBay offer, at least 3 and 20% are ideas from the USA. Normal and Open only. The niche page asks the offers when it is opened; none stored.

#### Data health of the USA

- **Data today** (Settings, Data, and the Home block) gets a line while the USA is on, for example: "USA: 1 of 2 sources read (Best Buy); eBay waits for its approval. 140 offers held, 95 may be shown now. 30 deleted today: past the hours their licences allow, or their listing ended. Calls today: Best Buy 12 of 300. Dollar rate of 8 Dec (today). Tariff of USA2Georgia of 7 Dec." (made-up counts). A tariff older than 90 days is shown in warning colour.
- **Dashboards, Data health, market USA** (0.12; Settings, Sites, market USA, view Data health in 0.11): four count tiles of the newest day and a table per day, then one row per source: key, rules, calls today of the limit and of its own quota, last success and failure, lines due and overdue, offers held, may be shown and deleted today, paired (eBay; Best Buy "Shown only: its licence allows no other use"), and one action ("Read its rules", "Add your key", "Switch it on", "Nothing to do: it is read" …).

### 4.13 Dashboards (new in 0.12)

**Dashboards** in the menu opens `/dashboards/prices`. One title, "Dashboards", and a tab bar of six views, all visible (they wrap on a phone). Each view has the same shape: one line under the title, one row of choices (picked from lists, never typed), a row of 2 to 4 tiles, one chart, full width, with **Show as table** (open at first on a phone), then lists. Every choice is in the address (`?days=7&kind=phones`), so a view can be kept as a bookmark and Back works. While a new choice loads, the old view stays, a little faded.

Rules that every view keeps:

- "Asking prices we saw, not sales." under the title (Data health and My money say what they show instead).
- Every price has its age. Every change says between which days it happened ("changed between 5 and 6 Dec"), because a site is read every 3 to 6 days.
- "Too early to say: from <day>." with the day, whenever a period is longer than the history. Shop prices are kept since 4 Dec 2026.
- Charts never fill a gap and never draw a point between two real prices. A price seen on one day is a dot.
- A change over 40% carries **Check it first**.
- A number made by a job says when the job last ran ("as of 14:30"), with a warning when it is late.

| View | Address | What you choose | What you see |
|---|---|---|---|
| **Product prices** | `/dashboards/prices` | A product: from My list, My purchases, Recently opened (this browser, last 10), Biggest drops this week, or the search field; the period | With a product: the card **Price over time** of the product page (4.3), and a link to the product. Without one: **My list as a board**, a small chart per tracked product (the lowest price we knew each day, each on its own scale, never several products on one axis), its change, its low and high, its age, 12 a page |
| **Biggest changes** | `/dashboards/changes` | Period 1, 7 (first), 30 or 90 days; a kind (only kinds with a change, with their count); All, Drops or Rises; by % or by ₾; two switches, "Also changes to check first (n)" and "Also shop offers starting or ending (n)", both off | Tiles **Changes**, **Drops**, **Rises**, **Middle change**; bars of the 10 largest drops (left, ▼) and 10 largest rises (right, ▲) on one zero line, each a link to the product; a table of 20 a page: product, shop, was, now, change in ₾ and %, between which days, and the tags "Shop offer", "Offer ended: back to the shop's old price", "Check it first" |
| **Prices by kind** | `/dashboards/kinds` | Up to 3 kinds from a list with search (phones, laptops, tires, TVs first; kinds with too few prices at the end); 12, 26 or 52 weeks | Tiles **Index now**, **Change last week**, **Products compared last week**; one line per kind on one index axis (100 in its first week); the number of products compared under it; and a table of all kinds for the last full week, sorted by change, where each row can add its kind to the chart. Until the first change of the index (21 Dec 2026): "Too early to say: from 21 Dec." and **Changes by kind** in its place |
| **My money** | `/dashboards/money` | Period 30 days, 90 days or All (first) | Tiles **Tied up in goods**, **Result of sales**, **Waiting, if it sells at your price** ("Your number, not a forecast."), **Sold**; a bar of your budget choice split into tied up and the rest ("A choice, not cash in hand"), plans as a line apart; the result of sales as a step line from the first sale; your holdings, each with the days left to your sell-by day as a bar and tags ("Past your day", "Shops now below your break-even", falling or rising, or "Too early to say, judge on <day>"). Empty: "Nothing bought yet" with links to Spend my budget and My purchases |
| **Data health** | `/dashboards/data` | Market Georgia (first) or USA; 14 (first), 30 or 90 days; which sites: all, needs a fix, to decide, errors, stopped, slow (each with its count) | Tiles **Seen in 7 days** (0.13; 2 days in 0.12) ("Sites are planned to be read within 6 days. A site that fails still counts here for up to 7 days: see Sites that need a fix."), **Sites that need a fix**, **New sites to decide**, **History**; a line of the share of goods seen in 7 days, per day; a map of sites by days (darker blue = more seen in light mode, lighter in dark mode, a mark where a run failed, an empty dashed cell where no row exists), the worst sites first, 25 a page, each with its one action; then the table per site of 0.10 (4.8). For the USA: four counts of the newest day and the table of each source |
| **USA vs Georgia** | `/dashboards/usa` | A kind; To resell (first) or For your own use | Tiles **Paired products**, **Cheaper landed from the USA**, **Cheaper in a Georgian shop**; one row per Georgian product with a paired eBay offer, in eBay's own order: two dots on a lari scale from 0 (landed price in Tbilisi, cheapest current Georgian shop), both written with their ages, a thin bar of the landed parts in 4 groups (US price, transport, taxes, fees) and **Every part** with its source and "estimate". With the USA off or no key: "The USA is off" or "No key yet", what it needs, and **Cost of a US price** in place |

**Where the numbers come from.** No dashboard asks a site or a US API. Each reads the app's own database:

```mermaid
flowchart LR
  SP[(shop_prices<br/>every price period)]
  CH["job Changes<br/>every 30 minutes"]
  KI["job KindIndex<br/>Monday from 06:00"]
  PC[(price_changes)]
  KW[(kind_index_weeks)]
  SD[(source_days<br/>one row per site and day)]
  SRC[(sources<br/>state of each site)]
  FL[(flips<br/>plans and purchases)]
  BC[budget choice<br/>of Spend my budget]
  AO[(abroad_offers,<br/>market_pairs)]
  LC[landed cost<br/>rules]

  SP --> CH --> PC
  SP --> KI --> KW
  SP --> D1[Product prices]
  PC --> D2[Biggest changes]
  PC --> T[Home tiles]
  KW --> D3[Prices by kind]
  FL --> D4[My money]
  BC --> D4
  FL --> T
  SD --> D5[Data health]
  SRC --> D5
  SRC --> T
  AO --> D6[USA vs Georgia]
  LC --> D6
  SP --> D6
```

| View | Its numbers |
|---|---|
| Product prices | The price periods of the product (`/api/shops/products/{id}`, as the product page). Change, lowest, highest and ages are worked out in the browser. A period whose looks were more than 7 days apart is known only on its first and last day |
| Biggest changes, Home tile | The table `price_changes`, written by the job `Changes` every 30 minutes. A change is a new price of a shop item after an earlier price of the same item, both in lari, the same "priced for", condition and "from" flag, not a price you typed or saved. Over a period of several days a row shows the item's **net** change (a net of zero is left out), and only items whose price is still current. **Shop offers apart**: a change that starts an offer (the shop now says "reduced") or ends one (back to exactly the shop's old price) is counted apart and hidden at first. On 8 Dec 2026, 537 of 582 such changes were shop offers starting or ending |
| Prices by kind | The table `kind_index_weeks`, written once a week by the job `KindIndex`: weeks run Monday to Sunday; only the same items with a price in both weeks (new, per piece, in lari, not "from", not "Check it first"); per product the geometric mean of its items' ratios, per kind the geometric mean over products; ratios below 0.5 or above 2.0 are left out and counted; chained week to week, 100 in the first week. A week with fewer than 20 products or 3 shops has no value ("Too few prices: no index that week"), and the next good week starts again at 100 as a new line, never bridged. "An index of asking prices of the same goods, week to week. It is not Geostat's index." |
| My money | Your plans and purchases (`flips`) and the money you gave Spend my budget (2,000 ₾ at first), worked out on each visit. The result is after the costs you set, or says "Before costs" |
| Data health | `source_days` (one row per site and day, written each morning since 7 Dec 2026) and the state of each site, with the same rule as Settings, Sites. The share seen is weighted by goods: a large site counts as much as it weighs |
| USA vs Georgia | The eBay offers paired with a Georgian product, in eBay's order (never sorted by the difference), each landed price with every part, and the cheapest current new Georgian shop. Nothing is stored or averaged; Best Buy is never in it (its licence allows display only). "Differences between asking prices with estimated costs, not profit." |

**When each view can say more** (history began 4 Dec 2026, `source_days` on 7 Dec): Biggest changes, 7 days from 11 Dec; 30 days from 3 Jan 2027; 90 days from 4 Mar 2027. The usual price of a product from 18 Dec. The first index week (7 to 13 Dec) is written on Monday 14 Dec, the first change of the index on 21 Dec. Data health over 14 days from 20 Dec. Until then each says "Too early to say" with its day.

### 4.14 The look: design system of 0.12

0.12 is a refinement of the look of 0.11, not a new look. The rules are written in [DESIGN.md](../../DESIGN.md), and the code follows them through named sizes and colours in `web/src/index.css`. What the owner notices:

- **Quiet and familiar**: grey page, white cards, one blue for the one chosen thing, the system font. Light and dark mode, chosen in Settings or by the system.
- **One number leads each view**, large, with its age next to it ("seen today at 01:12"). A price older than 7 days turns grey.
- **Direction is blue and orange, never green and red**: down is blue with ▼, up is orange with ▲, always with a sign and words. A drop is good to buy and bad for what you hold, so colour never says good or bad.
- **A shop keeps its colour** in a chart when you hide another shop.
- **Every chart has its table** ("Show as table"), and the table has the same numbers.
- **Stat tiles**: a label, one value, a change line and an age; most are links to the rows they count.
- **Tabs with More**: a tab bar shows up to 6 tabs; with more, the first 4 show and the rest are under More (Buy to resell).
- **Big enough to tap**: on a phone, chips and main actions are at least 44 px tall, links at least 24 px. Dates in forms are also written out ("8 Dec 2026").
- **Keyboard and calm**: every control can be reached with Tab, the focus ring shows, and with "reduce motion" set in Windows nothing moves.
- **Plain words**: sentence case, short words, "Too early to say" with its day, "Asking prices, not sales".

### 4.15 Version 0.13: the new screens

Built on 2026-12-10 and 11 and **running since the upgrade of 2026-12-11 at 17:14**. Before that the screens below were seen with made-up data (the mock) and some on copies of the real data. What and why: [PLAN_0.13.md](../PLAN_0.13.md). The upgrade: [HANDOFF](../HANDOFF.md#upgrade-to-013). Every new view keeps the rules of 4.13 (a lead line, one row of choices, tiles, one chart with its table, the age of every price) and says how many cases each number rests on.

```mermaid
flowchart LR
    D[Dashboards] --> DM["More: Disappeared,<br/>Data health, USA vs Georgia"]
    R[Resell] --> RM["More: Books, How ideas did,<br/>When to buy, From the USA,<br/>Costs, Money brief"]
    MP[My purchases] --> HS["Help me sell<br/>(each purchase not all sold)"]
    MP --> RC[Add receipt]
    P[Product page] --> HF["How fast it disappears<br/>(folded)"]
    P --> WM["When does it move?"]
    ST[Settings] --> PH["Messages on your phone<br/>(Telegram)"]
    SV["Server mode only"] --> SI[Sign-in page]
```

**Tabs.** Dashboards has seven views now, so its tab bar shows four (Product prices, Biggest changes, Prices by kind, My money) and **More** (Disappeared, Data health, USA vs Georgia). Data health is still one click away from the Home tile and the data line under the menu. Buy to resell shows Spend my budget, Ideas, My purchases, Niches, and under More: Books, How ideas did, When to buy, From the USA (while the USA is on), Costs, Money brief. When the open page is under More, the button says so ("More: Books").

#### Disappeared

`/dashboards/gone`. "An offer that disappeared may be out of stock or moved: we cannot tell which. We count only cases we can trust. Asking prices, not sales."

- **Choices**: a kind (only kinds with a case), the window **14 days** or **30 days**, all shops or one.
- **Tiles**: Cases we can count; Disappeared within 14 (or 30) days, as a share and "x of n"; Days until it disappeared, the middle case; Left out, with why.
- **Chart**: one bar per kind, the share that disappeared within the window, labelled "x of n", at most 20 kinds; a bar opens its kind alone. Kinds with too few cases are named under it.
- **Table**: per kind the cases, within 14 and 30 days, the middle number of days, how many came back, the verdict and the first and last day of its cases.
- **Verdicts**: **Goes fast** (at least half disappeared within 14 days), **Goes slow** (at most 1 in 10 within 30 days), **In between**, "Not enough cases: 7 of the 20 needed" (a kind needs 20 goods from 3 shops), or "Too early to say: from <day>".
- **Why some are left out**, counted: was already on sale when we began; read too rarely to say when; site had trouble; aggregator (pricechek, ekalata) says only that a shop is no longer listed; list changes a lot; came back; waiting to see if it comes back; site or list cannot show what is gone; the shop still offered it under another card.
- A line for **second-hand**: how many of its sites are stopped and how many ads were seen to go (none yet).

On a **product page**, the folded block **How fast it disappears** says, for example, "Disappeared from 3 of 5 shops within 14 days (5 cases, 12 to 28 Dec)", or "Too early to say", and lists each case with its shop and days. Ideas, budget lines and niches carry a tag **Goes fast** or **Goes slow** only when their kind has that verdict, with its numbers in the tooltip.

**When it can say something.** A case counts only when we saw the good appear (after the first whole round of its list), noticed it gone within 3 days, and it did not come back within 14 days. So the first verdicts come about **9 January 2027**, later for slowly read sites. In December almost every kind says "Too early to say".

#### How ideas did

`/resell/ideas-results`. "Each idea is written down on the day it is shown and looked at again later. Asking prices, not sales: 'held up' means the price gap was still there, not that anyone earned it."

- **Choices**: After **7**, **30** or **90** days; a kind of idea: Chances, Budget lines, Niche ideas, Good prices, From the USA, Hold or sell.
- **Tiles**: Ideas judged ("of 210 written down since 12 Dec"); Held up; Middle change of the price it was compared to; Real purchases with a result.
- **Chart**: one bar per kind of idea, split into held up, shrank, gone and unknown, with counts. A kind with fewer than 10 judged cases with a price has no bar: "Not enough cases: 4 of the 10 needed".
- **Every idea** (folded, 20 a page): the day, the thing, its price then with its age, what it was compared to (cheapest other shop, cheapest Georgian shop, usual price or break-even), and each look after 7, 30 and 90 days with its day.
- **Real purchases**: "What you really made, from your own sales", per reason to buy from 5 sold purchases.

What "held up" means per kind: a chance, budget line or US idea held up when the gap to the compared price is still at least half of what it was; a good price when no like shop asked more than 3% less later; a niche when it is still shown with the same sign; hold-or-sell advice when shop prices stayed within 3% the way it said. The first 7-day looks come a week after the first marks; 90-day looks from March 2027.

#### Messages on your phone (Telegram)

Settings, **Messages on your phone (Telegram)** (`/settings#phone`). "Price drops, good prices and sites that stopped, sent by a Telegram bot of your own. Nothing is sent until you choose what." Four steps; each shows "Done" when done:

1. **Make your bot**: in Telegram, @BotFather, `/newbot`, a name and a username that ends in "bot"; copy the token. "We never make an account for you."
2. **Paste the token**, **Check and save**: "Token works: @your_bot", or "This does not look like a bot token", "Telegram refused this token", "Telegram could not be reached. Nothing was saved." The token is never shown again. "Saved in the secrets file on this PC. That file is in your OneDrive folder, so it goes to the cloud too."
3. **Link my chat**: a link to open in Telegram and press Start; "Waiting… (4:32 left)"; "Linked. We keep only the chat number, not your name."
4. **What to send** (all off at first): **Price drops of My list and saved searches** (with a line how many saved searches can send them: shop searches and kind lists without a condition or a detail chosen); **Good prices and new chances**; **Sites that stopped** (one message a day at 09:00, without a sound); **The money brief** (a short line that it is ready); **Hold or sell** (when shops fall below what you need). **Most messages a day**: 10, 20 or 50; "Not sent today because of the limit: 7. They are in the app." Then **Send a test message** and **Remove Telegram**.

"Messages hold only what you choose: never seller data, your buying prices, break-even, profit, receipts or keys. Links go to the shop, because the app itself opens only on your PC." A message reads, for example: "TV Samsung 55" QE55Q60: 1,299 ₾ at Zoommer (was 1,449 ₾), seen 2 h ago." plus the shop's link. Only alerts made after you first switch something on are sent. On a copy of the app every button is off: "Only in the real app on port 5080." The Alerts page links to this card.

#### Books

`/resell/books`; a year at `/resell/books/2026`. "Your own numbers, as you typed them."

- **Choices**: the year; **Months** or **Whole year**.
- **Tiles**: Money in from sales; Money out (bought and costs); **Result on what sold** (after costs and fees); Pieces held now (or at year end).
- **Chart**: the result per month as bars from zero; a month below zero is labelled with its minus. Months with nothing are empty.
- **Months**: bought, item costs, other costs, sold, fees, cost of what sold, result, pieces bought and sold, middle days held. "Item costs count in the month you bought the thing."
- **Add a cost**: day, kind (Transport, Fees and commissions, Ads, Packaging, Phone and internet, Other), amount in ₾, an optional note of 80 characters without phone numbers.
- **Receipts**: on each purchase (My purchases) and each cost, **Add receipt** (PDF, JPG or PNG, up to 10 MB), Open, Remove. "Your own papers; we never read inside them." Deleting a purchase or cost with receipts asks first.
- **Year summary and CSV**: totals, the months, sales by kind and by where sold, held at year end, "12 receipts, 3 purchases of 9 without one", how long to keep the papers, and **Download CSV**.
- **Your status**: I don't know (first), Not registered, Individual entrepreneur, Micro business, Small business, VAT payer. "It changes only which notes show."
- **Limit notes**, from 70% of a limit and stronger from 90%: VAT (100,000 ₾ of sales in any 12 months in a row, Tax Code Art. 165; for any status but VAT payer), micro business (30,000 ₾ a year) and small business (500,000 ₾ a year), each only when it is your status; and, folded, "Is this a business?" and the filing days. Each names its article and source and "read on 10 Dec 2026", says "Your sales as you typed them, not income as the law counts it." and ends with **"We are not tax advisers. Ask the Revenue Service (rs.ge) or an accountant."**

On **Cost of a US price** and a US idea, **Add as a purchase** fills a planned purchase with the landed parts as cost lines.

#### Help me sell

On each purchase that is not all sold: **Help me sell** (`/resell/purchases/<id>/sell`). Three parts:

1. **Asking price**: a range, for example "1,148 to 1,299 ₾", and "Start at 1,299 ₾; people often offer about 5% less." Its reasons, each with its age and cases: the cheapest new price in a shop (used only when seen in the last 7 days), the used middle of the same model (the one My purchases shows), what you need to break even, your hoped price. When shops ask less than your break-even there is no range, only a warning. "This is a suggestion, not a forecast. Asking prices, not sales."
2. **Ad text**: choose Condition, Box, Warranty, Included (chips by kind), City, whether the price can be talked over, **Also in Georgian**, and your note (up to 200 characters; phone numbers are taken out). The text in English (and Georgian) is ready, each with **Copy**. "Check the Georgian text before you post it." Your choices are kept for the next visit.
3. **Where to post**: the Georgian second-hand sites for its category, with how many ads we saw there and when, sites we can read first. "Ads we saw, not buyers." The app never posts and never logs in to a site.

#### When to buy, From our prices

Resell, More, **When to buy** now opens on **From our prices**; **Official prices (Geostat)** is the second choice, as in 0.11 (`/resell/when?view=official`). "From our own prices. Official prices are in the other view."

- **Choice**: a kind (the tree of kinds), or a product from its page ("When does it move?").
- **Tiles**: Weeks compared ("1 of the 8 needed"); Shop offers that started in the last 4 weeks; Holiday periods seen ("0 of the 3 needed"); Months of our history.
- **Chart**: shop offers started per week, with holiday periods marked and named ("1 to 19 Jan: New Year, Christmas, Epiphany"); a week with few sites read is a labelled gap, not a low week.
- **Statements**, each "Not enough history yet: from <day>" until its rule is met: **Lately** ("Down in 5 of the last 8 weeks compared"), from about 8 Feb 2027; **Around holidays** ("Offers started more often in the week before 3 of 3 holiday periods"), from about April 2027; **Month to month**, from about 1 Mar 2027.
- On a product: how often it was on offer in 30 days, at how many shops, and when the last offer ended.

It never guesses makers' sales seasons or new models, and never mixes in Geostat. "What we saw, not what will happen."

#### Server mode: sign in

Only on a server you rent yourself, later, and only if you switch server mode on ([server.md](server.md)): a sign-in page (user name, password, **Sign in**), "Signed in as giorgi" at the foot of the sidebar, and **Sign out** at the end of Settings. On this PC nothing of it shows.

### 4.16 Version 0.14: US shops (not running yet)

Built in the working folder on 2026-12-11 and 12, **not running yet**: the screens below were seen with made-up data (the mock) only. What and why: [PLAN_0.14.md](../PLAN_0.14.md), and what was built differently at its end. How to upgrade: [HANDOFF](../HANDOFF.md#upgrade-to-014).

**What it is.** Many small US shops sell through Shopify, and each such shop has a public price list at `/products.json`. On 11 December 2026 the owner decided that the app may read these lists for the USA, slowly and for his own use, even where Shopify's standard terms forbid it. The risk is his. The app shows the decision on the screen: "Read by your decision of 11 Dec 2026; Shopify's standard terms forbid it. The risk is yours." It never reads Amazon, Walmart, Target, eBay or Best Buy this way, and nothing is read until he switches the USA **and** "Read US shops" on.

```mermaid
flowchart LR
    F["Your file of shop addresses<br/>(Add hosts)"] --> C["Check, one host at a time:<br/>robots.txt, shop facts, one page"]
    C -->|"US, dollars, ships to the USA,<br/>50 products or more"| K[Kept shop]
    C -->|otherwise| X["Left out, with its reason<br/>(Data health)"]
    K --> R["Read once in 7 days,<br/>one request at a time"]
    R --> U[("US prices in dollars,<br/>kept apart")]
    U --> P["Product page: US shops"]
    U --> S["Search: In US shops"]
    U --> Q["Same in the USA?<br/>(your answer pairs)"]
    Q --> I["From the USA, Spend my budget,<br/>Niches, USA vs Georgia"]
```

#### Settings, US shops

Under **Markets**, after the USA (`/settings#us-shops`). Shown with the USA on or off; while the USA is off it says "Switch the USA on first."

- **Read US shops**, off at first. Switching it on opens **Read US shops?**: what is read ("the public price list of US shops that sell through Shopify, one shop at a time"), the limits in numbers, the name the app gives itself, that a shop that refuses, shows a check page, a password page or a login is stopped for good and never tried another way, that Amazon, Walmart, Target, eBay and Best Buy are never read, the decision and its risk, and "We see asking prices in dollars, not sales. Every price shows its age." Then **Switch US shops on**.
- The state of the reading in one line: "On. One shop at a time.", "Waiting until …", "Paused until …: 3 shops said "too many requests" within an hour.", or "Switched itself off on …: shops said "too many requests" on 3 days in a row."
- The limits: "At least 15 seconds between two requests, one at a time · at most 20 pages a shop a day · 250 requests an hour · 6,000 a day (the pauses allow about 4,374) · each shop again after 7 days", and "It names itself "GeDealTracker/0.14 (personal price reader; obeys robots.txt)" and obeys robots.txt."
- **Types of shop** (folded): the 12 types he resells (Electronics and accessories, Phones, Laptops, Cameras, Consoles and games, Tools, Auto parts, Toys and LEGO, Sneakers and fashion, Cosmetics, Home, Sports), each with a switch and **Most shops** (0, 100, 300, 500, 1,000, 2,000 or its usual number; the usual numbers add up to 8,000). A type switched off is not read, and its prices leave the screens; they are kept until 90 days old.
- **Add hosts** (folded): a `.txt` or `.csv` file with one shop address per line, at most 200,000 lines and 10 MB. Only the address is kept; e-mails, phones and names in other columns are dropped. **Keep only Shopify addresses** first looks each address up in the DNS (about 20 a second) and asks only those on Shopify's addresses. The answer: how many wait for the check, and what was left out ("not in the USA by their address", "never read", "already on the list", "twice in the file", myshopify.com names of shops known by their own address). Nothing is asked of a shop at that moment.
- The check of your files in one line: "Your host files: Checked 105 of 326 · 76 kept · about 2 days left (estimate)."
- **Kinds of goods left out** (folded): items of these kinds are not stored (none at first).

#### Data health, USA, and Sites, USA

**Dashboards, Data health, market USA** starts with the block **US shops** (`/dashboards/data?market=US`), then the eBay and Best Buy part of 0.11. **Settings, Sites, market USA** shows the same block.

- A summary line, for example "326 shops: 76 kept, 70 of them read in the last 7 days. 2 refused us, 0 password page, robots.txt forbids 1, …, 0 stopped by you." (made-up).
- The state of the reading, as in Settings.
- Four tiles: **Requests today** "of 6,000 allowed", **Requests this hour** "of 250 allowed", **Data read today** in MB, **US prices kept** "from N shops" with the age of the newest.
- The line "Your host files: …", and "Each shop is read once in 7 days. The oldest price kept was seen on …".
- A table of 20 shops a page, with filters by state, type and shop address: shop (its type under it), state ("Read", "Not checked yet", "Refused us", "Password page", "robots.txt forbids it", "Not Shopify", "Not in dollars", "Not in the USA", "Too small", "Enough of its type", "Never read", "Moved", "Sells other goods", "Stopped by you"), last read with its age, prices, pages today, and **Stop reading** or **Read again**. A shop that refused us has its reason and no button: it is never asked again.

#### US shops on a product page, in search and in Same in the USA?

These show only while the USA is on.

- **Product page, US shops** (under "In the USA"): "US shops · from 3 shops", at most 5 lines, the cheapest landed first. A line: how it is paired ("You said it is the same on …", or "Proposed: is it the same? Same LEGO set number 75367" with **Same**, **Not the same**, **Skip**), the title, the dollar price ("from 49.99 $ (other versions cost more)", "was 59.99 $"), "At <shop>" with the age of the price, the weight ("Weight 0.68 kg, from the shop" or "No weight from the shop: the weight of its kind (estimate)"), "US shipping: your setting (estimate)", about … ₾ landed to resell and for your own use, the count of estimates, and **Open in <shop>**. At the end: "Asking prices, not sales. US shops give no barcode: pairs rest on your answers. LEGO numbers, maker codes and models are only proposals." Only new items show; refurbished, used or opened ones (as the shop's words say) never do.
- **Search, In US shops**: under the Georgian results and "In the USA", up to 5 items whose titles are like the search words, with price, age and landed price: "Like your search, from the US shops read. Not paired with any product."
- **Settings, Sites, Not sorted, Same in the USA?**: first the US shop items to check ("US shops · 12 to check"), 20 at a time with **Show more**, then the eBay offers of 0.11. Proposals come only from a LEGO set number, a maker code (only where the shop's vendor is the brand) or the model by the titles; never from words alone. Titles of things for a set or a device ("LED Light Kit for LEGO 75367", "Display case …") are never proposed. An answer "Same" on a LEGO number or a maker code holds for that one item; on a model it holds for every new US item of that model, eBay too.

#### From the USA, Spend my budget, Niches, USA vs Georgia

- **From the USA** takes US shop items you said are the same, new, in stock and seen in the last 8 days. For one product only the cheapest landed of them counts, and the line says "The cheapest of 2 US shops; the oldest of their prices was seen 5 days ago". Until something is paired: "3 US shops are read, but no item of them is paired with a Georgian product yet."
- **Spend my budget, Include the USA**: one US shop is one parcel, as one eBay seller is.
- **Niches, sign I** counts paired US shop items too.
- **USA vs Georgia** asks **Prices from**: US shops (first), eBay, or Best Buy (display only). Its tiles: paired products with the shops they rest on, the age of the US prices (newest to oldest), cheaper landed from the USA, cheaper in a Georgian shop. "US shop prices are asking prices, kept for 90 days. They are not sales." The chart is the one of 0.12; no US price is drawn as a line over time.

---

## 5. Everyday use cases

### 5.1 "Is this milk price good, and where is it cheapest?"

1. Home or Shops, type **milk** (or რძე). Choose "Milk" or one product.
2. Read the verdict and the three voices. Sante 1 l: Spar and Gvirila 3.99 ₾ are a **Good price**; Europroduct asks 7.05 ₾.
3. Look at the age of each price and the last day of the offer.
4. Not sure it is fresh? Press **Update now**, read the estimate, start it.

### 5.2 "Tell me when a TV gets cheaper"

1. Search the model, open its product page.
2. **More**, **Tell me when** (or **Track**, then "Tell me when" in the note that follows) → any shop → "when it costs an amount or less", for example 1,299 ₾. The form shows the cheapest now before you save. For a whole kind (all TVs of one brand): open the kind, **Save search**, and choose in its "Tell me when".
3. Save. It is on **My list**, with its line from today.
4. A message comes in **Latest messages** and the bell (and on Telegram, if connected) when a price fits.

### 5.3 "I have 2,000 ₾. What should I buy to resell?"

1. **Resell**, **More**, **Costs** first: enter transport, fees, how much lower you sell. Without them every number is before costs.
2. **Spend my budget** (the first tab): the answer is there at once with 2,000 ₾, 60 days, Careful; **Change** to choose others.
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

1. **Home**: read the four tiles and **Look at these** (from the money brief; "See the whole brief" for the rest, or the message).
2. The tile **Sites that need a fix**, or the data line under the sidebar menu, opens **Dashboards, Data health**: how much was seen per day, and which site needs a fix.
3. In its table, take the one action of each site.
4. Settings, Sites, Not sorted, **Same product?**: answer a page of pairs. More joined pairs give more comparisons between shops.

### 5.9 "I saw this LEGO set for 49.99 $ in a US shop. What does it cost me here?" (0.11, no key needed)

1. Settings, Markets, **Import costs**: check your forwarder (USA2Georgia at first) and US shipping.
2. **Cost of a US price**: 49.99, US shipping Free, kind Construction sets, weight: our guess (1 kg, an estimate) or your own.
3. Read both lines: to resell about 243 ₾, for your own use about 157 ₾ (at the rate of 7 Dec). 3 of 9 parts are estimates; each says why.
4. On the product page of the set (USA on) the same button says that Brickline asks 179 ₾: the US price is 64 ₾ more landed to resell. Here it is cheaper to buy in Georgia.

### 5.10 "Switch on the USA and add my Best Buy key" (0.11)

1. Settings, Markets: switch the **USA** on, choose your forwarder in "Read the USA?".
2. **Sources of the USA and their keys**: Best Buy says "Read its rules first". Open the terms, answer "They allow it".
3. Paste the key from Best Buy's mail, **Save and try the key**. If the card asks about robots.txt, answer, then **Try the key**. "Your key works. 1 call used."
4. Switch Best Buy on. Then **What to look for in the USA**: keep "Products of my Georgian ideas" at 50, add "Construction sets, LEGO".
5. Hours later, a LEGO product page whose barcode Best Buy prints has its **In the USA** block: "Best Buy · the cheapest landed first".

### 5.11 "I have 2,000 ₾. Is anything cheaper to bring from the USA?" (0.11, needs eBay)

1. eBay must be on (its approval and key) and have offers that may be shown.
2. **Same in the USA?**: answer the proposed pairs. Only paired offers can make an idea.
3. Buy to resell, **From the USA**: Normal, landed cost up to 2,000 ₾. Read each line: landed to resell, the cheapest Georgian shop, what is left over, the arrival day, "against". Or read why nothing passes.
4. **Spend my budget**, **Change**, switch **Include the USA** on, sell within 60 days: US lines that arrive in time join the mix; late ones say "arrives too late".
5. **Open on eBay** to buy it yourself. Record it in My purchases as usual.

```mermaid
flowchart LR
    W["What to look for<br/>in the USA"] --> O["eBay offers<br/>(short copies)"]
    O --> P{"Paired with a<br/>Georgian product?"}
    P -->|"proposed"| A["Same in the USA?<br/>you answer"]
    A -->|Same| P2["Paired"]
    P -->|"by your earlier answer"| P2
    P2 --> L["Landed to resell<br/>against the cheapest<br/>Georgian shop"]
    L --> I["From the USA,<br/>Include the USA,<br/>sign I"]
    I --> E["Open on eBay:<br/>you buy it yourself"]
```

### 5.12 "What changed in prices since yesterday?" (0.12)

1. **Home**: the tile **Price changes found since yesterday** says how many, how many down and up, and the shop offers starting or ending apart, "as of 14:30".
2. Click it: **Dashboards, Biggest changes**, 1 day. The largest drops on the left, the largest rises on the right, and the table under them, each row with between which days it changed.
3. Choose a kind, or 7 days. Switch "Also shop offers starting or ending" on to see the sales that began or ended.

In 0.11 this was not possible: no screen listed changes across the market.

### 5.13 "How did the price of this product move this month, across shops?" (0.12)

1. Search, choose the product. **Price over time** is right under the price, 30 days at first.
2. Read the four tiles: cheapest now, the change of the cheapest in ₾ and %, lowest and highest, each with its shop and day. No need to read the chart.
3. **Show as table** for every shop and every price we saw with what the shop said.

### 5.14 "Which kinds got cheaper this week?" (0.12)

1. **Dashboards, Prices by kind**.
2. Before 21 Dec 2026 it says "Too early to say: from 21 Dec." and shows **Changes by kind**: per kind the drops, rises and middle change we found. "Changes we saw, not an index."
3. From 21 Dec: the table of all kinds for the last full week, sorted by change; add a kind to the chart to see its weeks.

### 5.15 "How much of my money is in goods, and what did I earn?" (0.12)

1. **Home**, tile **My money**, or **Dashboards, My money**.
2. Tied up, result of sales, what waits if it sells at your price, and what you sold. The bar shows how much of your budget choice is tied up.
3. Each holding with its days left. Open **My purchases** to record a sale.

### 5.16 "Which kinds of goods go fast from shops?" (0.13)

1. **Dashboards**, **More**, **Disappeared**.
2. Before about 9 January 2027 it says "Too early to say: from …" and counts why cases are left out, so you see it is working.
3. Later: the bars per kind, "x of n" on each; choose a kind for its products. **Goes fast** means at least half of the shop offers we saw appear disappeared within 14 days, not that they sold.

### 5.17 "Get a message on my phone when a tracked TV gets cheaper" (0.13)

1. In Telegram: @BotFather, `/newbot`, copy the token ([HANDOFF](../HANDOFF.md#make-the-telegram-bot-and-add-the-token)).
2. **Settings**, **Messages on your phone**, paste the token, **Check and save**.
3. **Link my chat**, open the link, press **Start** in Telegram.
4. Switch on **Price drops of My list and saved searches**, then **Send a test message**.
5. The TV must be on My list with a "Tell me when" (5.2). Its next drop comes to the phone with its shop, price, age and link.

### 5.18 "What should I ask for the phone I hold, and what do I write?" (0.13)

1. **Resell**, **My purchases**, **Help me sell** on the phone.
2. Choose **Condition** (for example "Used, like new"): the range changes to the used middle and your break-even.
3. Choose box, warranty, what is included, city; switch **Also in Georgian** if you want.
4. **Copy** the text and post it yourself on the site the list puts first.

### 5.19 "When do laptop prices usually drop?" (0.13)

1. **Resell**, **More**, **When to buy** (it opens on **From our prices**).
2. Kind **Laptops**. Today: "Not enough history yet: from …" for each statement, and the weeks of offer starts so far.
3. For the official view: **Official prices (Geostat)**.

### 5.20 "Which kinds of idea held up?" (0.13)

1. **Resell**, **More**, **How ideas did**.
2. Choose **After** 7, 30 or 90 days. Each kind shows how many were judged and how many held up, or "Not enough cases: 4 of the 10 needed".
3. **Real purchases** shows what you really made, once you record sales.

### 5.21 "What did I earn this year, and am I near a limit?" (0.13)

1. **Resell**, **More**, **Books**.
2. Read the tiles and the months. Set **Your status** once.
3. A note above the tiles shows only near a limit, with its article and day. **Year summary and CSV** for your accountant.

### 5.22 "Add a receipt to a purchase" (0.13)

1. **Resell**, **My purchases**, **Add receipt** on the purchase.
2. Choose the PDF, JPG or PNG. It is kept on this PC outside OneDrive and copied by the next daily backup.

### 5.23 "Read the prices of small US shops" (0.14)

1. **Settings**, **Markets**: switch the USA on.
2. **US shops** (under Markets): read the limits, switch **Read US shops** on, read the dialog and press **Switch US shops on**. Only shops that sell through Shopify are read, one request at a time over all of them, at least 15 seconds apart, at most 20 pages a shop a day, 250 requests an hour and 6,000 a day (the pauses allow about 4,374); Amazon, Walmart, Target, eBay and Best Buy never. At first only the 5 shops of the research of 11 Dec 2026 are on the list.
3. **Dashboards**, **Data health**, market USA: the requests of today and this hour, the shops by state, and **Stop reading** or **Read again** per shop. A shop that refused is never asked again.
4. **More shops**: **US shops**, **Add hosts**, choose a .txt or .csv file with one shop address per line (at most 200,000 lines and 10 MB), and **Add hosts**. Only the addresses are kept; e-mails, phones and names in other columns are dropped. Tick **Keep only Shopify addresses** for a long list of any sites (a DNS look-up first, about 20 a second). The answer says how many wait and what was left out (not in the USA by the address, never read, already on the list, twice in the file). The app then checks one host at a time, in the order of the file, with at most 3 requests (robots.txt, the shop facts in `/meta.json`, one page) and only with what reading leaves of the day: kept are shops in the USA, in dollars, that ship to the USA and have at least 50 products, sorted into the 12 types you resell up to their "Most shops". Data health says "Your host files: Checked 4,210 of 20,000 · 980 kept · about 11 days left (estimate)". Kept shops are looked at again a month after their last check. **Kinds of goods left out** keeps goods of those kinds out of the US prices.

Where a list of US Shopify shops can come from (you choose; the app makes none by itself): a query you run in your own Google Cloud account on HTTP Archive and CrUX (a draft, not checked, is in [PLAN_0.14.md, section 17](../PLAN_0.14.md#17-what-was-built-differently-uslist-2026-12-11)), a list of popular domains (Tranco, Majestic) with **Keep only Shopify addresses**, or any list of shop addresses you have.

### 5.24 "What do US shops ask for this LEGO set, landed in Tbilisi?" (0.14)

1. Search "75367" (or the set's name) and open the product.
2. **US shops** under "In the USA": a line "Proposed: is it the same? Same LEGO set number 75367". Look at the title and the shop, then **Same** or **Not the same**.
3. After **Same** the line says "You said it is the same on …", with the dollar price and its age, the weight from the shop or "(estimate)", and about … ₾ landed to resell. Your answer holds for that item only: the same number at another shop is again only a proposal.

### 5.25 "Which US shops are read, and which refused?" (0.14)

1. **Dashboards**, **More**, **Data health**, market **USA**.
2. The block **US shops**: the summary line, the requests of today and this hour against their limits, and the table. Filter **State**: "Refused us" shows each refused shop with its reason (for example "Refused: HTTP 429 (too many requests)"). Such a shop is never asked again; you cannot press Read again on it.

### 5.26 "Ideas from US shops" (0.14)

1. **Resell**, **More**, **From the USA**.
2. Lines with US shop items you said are the same, new, in stock and seen in the last 8 days: landed to resell against the cheapest Georgian shop, and "The cheapest of 2 US shops; the oldest of their prices was seen 5 days ago". Until you have answered some proposals in Same in the USA?, it says how many US shops are read and that none is paired yet.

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
| **sends your data away** | It runs on this PC, without account or cloud. The only messages out are Telegram, if you connect it. The extension talks only to the app. (0.11: the US APIs get only the searches of your list, and each its own key.) |
| **reads a US website, or makes an account for you** (0.11) | eBay and Best Buy only through their official APIs, with keys you got yourself. **0.14** adds one exception, by your decision of 11 Dec 2026: the public price lists (`/products.json`) of US shops that sell through Shopify, where their robots.txt allows it. No other page of a US shop is read, and Amazon, Walmart, Target, eBay and Best Buy never this way. |
| **keeps US prices as history or calls one "low for the USA"** (0.11) | eBay and Best Buy offers are short copies, deleted after 24 or 48 hours as their licences ask. "Is this a low price for the USA? We cannot say." US shop prices (0.14) are kept with their history in dollars, and an item not seen for 90 days is deleted; From the USA says "Is this low for the USA? Too early to say: US shop prices start on …". |
| **gets around a US shop that says no** (0.14) | A robots.txt that forbids, HTTP 401, 403, 429 or 430, a check page, a CAPTCHA, a password page or a login: that shop is stopped for good and shown in Data health. Never another name, address, browser or header. |
| **turns a US shop price into a Georgian one** (0.14) | US shop prices stay in dollars in their own tables. They never join Georgian lists, verdicts, good prices, Prices by kind or Disappeared. |
| **calls a parcel to resell "tax free", or suggests splitting parcels** (0.11) | Goods bought to resell count duty, VAT and fees also below 300 ₾. The 300 ₾ limit shows only on the line "For your own use". |
| **hides that a cost is a guess** (0.11) | Every part of a landed price says where it comes from; a guessed weight, an unchecked duty or an unknown fee says "estimate". "This is an estimate, not a customs decision." |
| **pairs a US offer with a Georgian product by a guess** (0.11) | Only codes that a shop prints pair by themselves; everything else waits for your "Same". |
| **draws a price where nobody looked** (0.12) | Charts keep gaps as gaps and a price seen once as a dot; an index week with too few prices is empty and the next one starts a new line at 100. |
| **reads the end of a sale as a market rise** (0.12) | Shop offers starting or ending are counted apart and hidden at first in Biggest changes and on the Home tile. |
| **ranks US offers by how much cheaper they are** (0.11, 0.12) | USA vs Georgia keeps eBay's own order until eBay answers whether ranking is allowed. |
| **lets colour alone carry meaning** (0.12) | Down and up are blue and orange with ▼, ▲, a sign and words; every chart has its table. |
| **says a thing sold** (0.13) | We see asking prices. A shop offer that is no longer there "disappeared"; it may be out of stock or moved. Only clean cases count, and each number names its cases. |
| **posts an ad, or logs in to a site for you** (0.13) | Help me sell gives the text and the sites; you post it yourself. |
| **tells you what tax you owe** (0.13) | Books show only official limits read on matsne.gov.ge, with their article and day. "We are not tax advisers." |
| **sends your money or private data to the phone** (0.13) | Messages hold prices, shops, ages and shop links only; never seller data, your buying prices, break-even, profit, receipts or keys. Nothing goes out until you choose what. |
| **makes a bot or an account for you** (0.13) | You make your bot with @BotFather; the app only uses its token. |
| **reads inside a receipt** (0.13) | It keeps the file as it is, shows it only on its own row, and sends it nowhere. |
| **forecasts a season** (0.13) | When to buy says what our own prices showed, with "Not enough history yet" until there is enough; it never guesses makers' sales or new models. |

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
| **Track new offers / Check now** | Second-hand: look for new offers regularly ("Watch this" until 0.11) / read the newest listings once, now. |
| **New finds** | What your lists found in the last 7 days. |
| **Save a page** | The Chrome extension that stores the open page when you click. |
| **Market** (0.11) | Georgia or the USA, each switched on or off in Settings. Georgia is where you sell. |
| **Your key** (0.11) | Your own access key to a US source's official API, kept only in the secrets file. |
| **eBay's approval** (0.11) | eBay's yes to your production access to its Buy APIs, through the eBay Partner Network. A key that works is not an approval. |
| **What to look for in the USA** (0.11) | The list of searches the US sources are asked for. Nothing else is read there. |
| **Short copy** (0.11) | A US offer kept only as long as its licence allows: eBay shown 6 hours, deleted after 24; Best Buy shown 24 hours, deleted after 48. |
| **Landed in Tbilisi** (0.11) | What a US price costs once it is here: item, US tax and shipping, freight, handling, duty, VAT, fees, at the National Bank rate. |
| **To resell / For your own use** (0.11) | Goods to resell pay duty, VAT and fees always; for your own use a parcel up to 300 ₾ and 30 kg pays none (VAT so until 1 Jan 2028). |
| **Customs value** (0.11) | What it cost up to the border: item, US tax and shipping, freight, insurance. The 300 ₾ limit is checked on it. |
| **Forwarder** (0.11) | The company with a US address that flies your parcel to Tbilisi and charges per kg (USA2Georgia, Camex …). |
| **Volume weight** (0.11) | Length × width × height ÷ 6,000 (cm): some forwarders charge it when it is above the real weight. |
| **Estimate** (0.11) | A part of a landed price that is our guess or not published: a weight of a kind, an unchecked duty, a missing fee. |
| **Cost of a US price** (0.11) | The landed price of a dollar price you saw yourself. No key, nothing read or kept. |
| **In the USA** (0.11) | The block of US offers on a product page and under search. |
| **Same in the USA?** (0.11) | Pairs of a Georgian product and an eBay offer that may be one. Only you pair them. |
| **From the USA / Include the USA / sign I** (0.11) | Ideas, budget lines and a niche sign where the landed cost to resell is clearly below the cheapest Georgian shop. |
| **Arrives about** (0.11) | The day a parcel bought today should be in Tbilisi: US leg, forwarder, customs, in working days without Georgian holidays. An estimate. |
| **Dashboards** (0.12) | Six views with charts: Product prices, Biggest changes, Prices by kind, My money, Data health, USA vs Georgia. |
| **Resell** (0.12) | The menu entry of Buy to resell. |
| **Today** (0.12) | The title of Home: four tiles and Look at these. |
| **Price change found** (0.12) | A new asking price of a shop item after another one of the same item, alike in unit, condition and currency. "Found", because we see it when we read the shop, maybe days after it happened. |
| **Shop offer starting or ending** (0.12) | A change into a price the shop calls reduced, or back to exactly the shop's old price. Counted apart from other changes. |
| **Net change** (0.12) | Over a period: the first old price against the last new price of an item. |
| **Middle change** (0.12) | The median of the changes shown, in %. |
| **Index of a kind** (0.12) | Asking prices of the same goods of a kind, week to week, 100 in the first week. Not Geostat's index. |
| **Too few prices** (0.12) | A week of the index with fewer than 20 products or 3 shops compared: no value. |
| **Seen in 7 days** (0.12 counted 2 days; 7 from 0.13) | The share of all goods of a market that the app saw in the last 7 days, weighted by goods. A planned round is 6 days or less, so nearly all goods of a site read as planned are in it. A full share does not prove that nothing failed: the goods of a site that stopped still count for up to 7 days; Sites that need a fix shows it at once. |
| **Needs a fix / To decide** (0.12) | A site with trouble (stopped, pages changed, no prices…) / a new site that waits for you to read its rules or answer about robots.txt. Nothing is broken there. |
| **Waiting** (0.12) | What is left over if every held piece with a hoped price sells at that price. Your number, not a forecast. |
| **Budget choice** (0.12) | The money you gave Spend my budget. A choice, not cash in hand. |
| **Disappeared** (0.13) | A shop offer that a whole round of its site no longer had. It may have sold, sold out or moved: we cannot tell which. |
| **Clean case** (0.13) | A disappearance we can trust: we saw the good appear, noticed it gone within 3 days, the site had no trouble, it is not an aggregator or a rotating list, and it did not come back within 14 days. |
| **Goes fast / Goes slow** (0.13) | Of at least 20 goods of a kind from 3 shops: half or more disappeared within 14 days / at most 1 in 10 within 30 days. |
| **Held up / shrank / gone / unknown** (0.13) | How an idea looked after 7, 30 or 90 days: the price gap still at least half, smaller, none, or no price to compare. On asking prices, not money earned. |
| **Mark** (0.13) | An idea written down on the day it was shown, with its price and what it was compared to. |
| **Books** (0.13) | Your purchases, sales and costs by month and year, as you typed them. |
| **Result on what sold** (0.13) | Money in from sales less fees, less what the sold pieces cost, less other costs. The same result as My purchases. |
| **Limit note** (0.13) | A note in Books when your sales reach 70% of an official limit, with its article, source and the day it was read. |
| **Help me sell** (0.13) | A suggested asking range, the ad text and the sites to post on, for a thing you hold. |
| **Not enough history yet** (0.13) | When to buy, From our prices: the rule needs more weeks, months or holiday periods; it names the day. |
| **Server mode** (0.13) | A way to run the app on a server you rent yourself later, with a login and HTTPS. Off unless set, never on this PC. |
| **US shop** (0.14) | A small US shop that sells through Shopify, whose public price list the app reads by your decision. Its prices stay in dollars and apart from Georgian shops. |
| **Read US shops** (0.14) | The switch for all US shops, off at first. It works only while the USA is on too. |
| **Type of shop** (0.14) | One of the 12 kinds of goods you resell; a US shop has one type, from its first page. Each type has its **Most shops**. |
| **Your host files / Add hosts** (0.14) | Files of shop addresses you give the app. Each address is checked once, with at most 3 requests, before it may be read. |
| **Refused us** (0.14) | A US shop that answered no (HTTP 401, 403, 429 or 430, a check page, a login). It is never asked again. |
| **Proposed** (0.11, 0.14) | A US item that may be the same as a Georgian product, by a LEGO set number, a maker code or a model. Only your **Same** pairs it. |
| **from 49.99 $** (0.14) | The lowest price among the versions of a US shop item; other versions cost more. |

---

**Detailed documents.** Shops, verdicts and words: [PRODUCT_SHOPS.md](../PRODUCT_SHOPS.md). Second-hand rules: [PRODUCT.md](../PRODUCT.md). Budget, hold or sell, chances, brief: [PLAN_0.9.md](../PLAN_0.9.md). Niches and the whole market: [PLAN_0.8.md](../PLAN_0.8.md), [PLAN_MARKET.md](../PLAN_MARKET.md). Update now, data health, same product: [PLAN_0.10.md](../PLAN_0.10.md). The USA, landed cost, ideas from the USA: [PLAN_0.11.md](../PLAN_0.11.md). Easier screens and the dashboards: [PLAN_0.12.md](../PLAN_0.12.md); the look: [DESIGN.md](../../DESIGN.md). Disappeared, how ideas did, phone messages, books, help me sell, timing and server mode: [PLAN_0.13.md](../PLAN_0.13.md), [SERVER.md](../SERVER.md). US shops: [PLAN_0.14.md](../PLAN_0.14.md), [research/usa-readable-sources.md](../research/usa-readable-sources.md). What is proven and what is not: [HANDOFF.md](../HANDOFF.md). Start in four minutes: [OVERVIEW.md](../OVERVIEW.md).
