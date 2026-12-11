# GE Deal Tracker: Business

How the collected prices are meant to turn into money, how one deal is judged, and what is proven and what is not. State of version 0.10, 2026-12-07; of version 0.11 (the USA, section 3.7), which ran from 2026-12-08 with the USA off until the PC restarted on 2026-12-09; of version 0.12 (easier screens and dashboards, ran from 2026-12-10: section 3.8); of version 0.13 (running since the upgrade of 2026-12-11 at 17:14: section 3.9); and of version 0.14 (US shops on Shopify, built in the working folder, not running yet, 2026-12-12: section 3.10). 0.12 to 0.14 change no rule of how a deal is judged. 0.12 shows the same numbers in an easier way and adds views of the market over time; 0.13 adds signs of how fast goods go, a record of how ideas turned out, the owner's books, help to sell, timing from our own prices, phone messages and a server mode for later; 0.14 adds US prices that need no key, from small US shops, by the owner's decision.

Other guides: [1. Product](1-product.md) (what the screens do) · [3. System design](3-system-design.md) (parts and data) · [4. Technical flow](4-technical-flow.md) (how a price travels through the code).

Real numbers in this guide were read with GET requests from the app on http://127.0.0.1:5080 on **2026-12-07**, the first day of 0.10. The app was still sorting all goods again that day (the job "facts" was running), so counts can move by some percent. They are rounded. Version 0.11 has no real numbers: no US source was ever asked with a key. Its examples are the made-up cases of its tests and say so. Numbers of 0.12 marked "8 Dec" were measured read-only on 2026-12-08 for its plan ([PLAN_0.12.md](../PLAN_0.12.md), section 2).

---

## 1. The idea in one paragraph

Georgian shops and boards show today's price and forget yesterday's. The app reads them slowly every day and **keeps every price it has seen**. With that history it can say three things: *this price is really low* (against its own long price history per shop, which Georgian sites do not keep), *another shop asks more for the same thing*, and *this kind of goods has signs of a gap*. Part of this exists elsewhere: pricechek.ge also shows the prices of many shops and, for some, the price it saw before (section 3.2). The owner uses that to **buy now and sell later** for more. The app never buys, never sells and never promises profit. It shows facts and the numbers a buyer needs. The person decides.

Three words are used with care everywhere, in the app and here:

| Word | Means |
|---|---|
| **Difference** | The gap between two prices that somebody *asks*. Nobody paid them yet |
| **Left over** | What would stay *if* it sells at a given price, after costs and fee |
| **Profit** | Only after a real sale, from the money really received |

---

## 2. From data to money

```mermaid
flowchart LR
    A[Shops and boards<br/>read slowly each day] --> B[(Price history<br/>since 4 Dec 2026)]
    B --> C[Verdict per price<br/>good, normal, check it first]
    B --> D[Ideas<br/>one product, one gap]
    B --> E[Niches<br/>a group with signs]
    D --> F[Spend my budget<br/>a mix for X lari]
    E --> F
    F --> G[Plans]
    G -->|owner buys| H[Purchases<br/>hold or sell facts]
    H -->|owner sells| I[Real result<br/>profit or loss]
    I -.->|which reasons worked| F
    U["USA offers, landed in Tbilisi<br/>(0.11, your keys)"] -.-> D
    B --> DB["Dashboards (0.12)<br/>changes, index per kind"]
    H --> MM["My money (0.12)<br/>tied up, result, waiting"]
    DB -.->|what to look at| D
```

- **Collect**: 240 of 275 sources are switched on (shop sites, pricechek.ge, Geostat and second-hand boards). 11 sources are stopped: 6 of the 7 second-hand boards and 5 shop sites (Gorgia, Alta, Jaokeni, AdaShop, GoodBuild). Goods that are offered now were read on 217 sites; pricechek.ge brings prices of many more shops, so about 240 shops have prices (`/api/shops`). Each site is read within a daily page limit and with a pause between pages. How: [3. System design](3-system-design.md).
- **Judge**: each price gets a verdict, and each product a possible gap to another shop or to its own past.
- **Choose**: Ideas, Niches and Spend my budget turn gaps into a short buying list.
- **Act and learn**: the owner records what he bought and sold. The app compares the real result with the plan and, after enough sales, says which reasons worked.

On 2026-12-07 the last two steps had no data: **0 plans and 0 purchases** (`/api/flips`).

---

## 3. The money flows

A money flow is a reason why something bought today could bring more later. The app knows five in Georgia, and 0.11 adds a sixth from the USA (section 3.7). They differ a lot in how much data supports them today.

| Flow | Buy | Sell | What the app gives | State on 2026-12-07 |
|---|---|---|---|---|
| **Shop to shop** | New, at the cheapest shop | To a private buyer, below what the dearer shop asks | Ideas with reason "Another shop asks more now", Spend my budget, niche sign G | **The main flow.** 504 of 541 ideas within 2,000 ₾ |
| **Earlier price** | New, at a shop whose price fell | Near the earlier price | Ideas with reason "It was seen for more before" | 37 ideas. The earlier price comes from pricechek.ge, not from us |
| **Sale to after the sale** | During a shop's sale, below its usual price | Later, near the usual price | Ideas with reason "It cost more while we watched" | **0 ideas.** Needs 14 days of our own history: from about 18 December |
| **Shop to second-hand** | New in a shop | Used, on a board | A careful second-hand price for phones, tablets and smart watches; niche sign U | **No model has a price yet.** Best case: iPhone 15 128 GB, 3 of the 12 private ads needed |
| **Season** | In the cheap months | In the dear months | "When to buy" from Geostat, niche sign W | Clear only for clothes and shoes (mostly winter ones). Electronics: 1 to 3%, no season |
| **USA to Georgia** (0.11) | New, on eBay, brought by a forwarder | To a private buyer, below the cheapest Georgian shop | From the USA, Include the USA in the budget, niche sign I | **Not running.** No key, no US price seen. Needs eBay's approval |

Niches are not a sixth flow. They are a way to find **where** these flows happen: a kind of goods, narrowed by a brand or a fact (section 3.6).

There is also the older **second-hand to second-hand** flow (buy an underpriced used car, flat or phone from an ad, sell it at the normal price). Its rules are in [PRODUCT.md, section 5](../PRODUCT.md#5-when-we-call-something-a-good-deal). It is mostly idle: six of seven boards are stopped (they refused or limited us), only gancxadebebi.ge is read. On 2026-12-07 there were 890 stored ads (651 active, all from gancxadebebi.ge; the rest are older ss.ge ads) and **0 good deals**.

### 3.1 Shop to shop

Two shops sell the same product. One asks 179 ₾, the other 298 ₾. Buy at the cheap one, sell to someone who would otherwise buy at the dear one.

The weak point is plain, and the app says it on every such line: **a buyer can buy at the cheap shop too.** So the selling price must stay below the dearer shop, and the buyer must not find the cheap shop. On 2026-12-07 this doubt stood first on 504 of 541 ideas.

Real example (Spend my budget, Careful, 2,000 ₾, seen 2026-12-07):

> **LEGO Maleficent in Dragon Form 43240.** Brickline asks 179 ₾ (read on 5 December). Kubiki asks 298.30 ₾, same barcode. The difference is 119.30 ₾, 40%. Brickline itself says it was 355 ₾ (shown, never counted).

The worked numbers for this line are in section 4.4.

**Where the gaps are.** Gaps between shops exist only where the same product is known in two shops. That is rare: 2,611 of 244,364 products (about 1%) are in two or more shops (`/api/data/health`). And the gaps cluster:

| Ideas within 2,000 ₾, 2026-12-07 | Count |
|---|---|
| All | 541 |
| Construction sets (LEGO) | 165 |
| Washing machines, air conditioners, fridges, TVs | 145 together |
| Bought at Brickline, the other shop is Kubiki | 145 |
| Bought at Megasmart | 130 |
| Gap from 12% (1 in 10 lower) to 36% (1 in 10 higher), middle 23% | |
| Buying price from 85 ₾ to 1,440 ₾ (same spread), middle about 420 ₾ | |

So today "shop to shop" means mostly **LEGO between two toy shops, and large appliances between a few electronics shops**. Clothes, food, home and tools almost never have a second price.

### 3.2 Earlier price

pricechek.ge shows prices of many shops and, for some, the price it saw before. The app uses that earlier price as a reason ("pricechek.ge saw it for 329 ₾ before"). It is weaker than another shop's current price: the earlier price is past, and the shop may sell at the low price for a long time. Two rules keep it honest:

- **The price of another shop is the ceiling.** Nobody pays a reseller more than a shop asks now. If another shop sells it cheaper than the earlier price, the gap shrinks to that, and may vanish.
- Careful never uses this reason (section 4.5).

Example (Normal, 2,000 ₾, 2026-12-07): Laifen hair dryer SE at iTechnics 199 ₾, pricechek.ge saw it for 329 ₾ before. Against it: a sale is on, so a buyer can buy at the sale price too; only one shop known; warranty.

### 3.3 Sale to after the sale

Our own history gives the **usual price** of each product at each shop. A price at least 10% below it is a good price, and a reason to buy and sell later near the usual price. This is the flow that needs our own data most, and it starts only when the data is old enough: the first usual prices appear from about **18 December 2026**. Until then this column is empty, and the app says so.

### 3.4 Shop to second-hand

Buy new in a shop, sell as used. This only makes sense when used ones are asked near the new price. The app works out a **careful second-hand price**, only for phones, tablets and smart watches:

- From **private ads** of the same model and memory (today only yarmarka.ge). Used phones that shops sell are shown on a line of their own and never mixed in: they are a higher price level with a warranty.
- At least **12 ads**, and the middle half of their prices must spread less than 40% of the middle price. Otherwise: no number.
- Careful price = the lower quarter of the ads, less 5% for bargaining.
- If even the lower quarter is above twice the new price, the ads are probably of another thing (a phone case in the kind "phones"), and there is no number.

On 2026-12-07, **14 phones and tablets among the ideas had no second-hand price** (too few private ads). The best was "Apple iPhone 15, 128 GB": 3 private ads of 12 needed, and shops sell used ones from 1,319 ₾ (9 at Breezy, Gstore, Mobilecorner). Ideas and Spend my budget show the second-hand line only when a price is known, so on those pages nothing is shown for them. Other goods get no second-hand line at all.

### 3.5 Season

Geostat publishes, since 2011, how the average price of about 270 goods in Georgia changes month by month. The app turns that into a level per month (100 = the dearest month). Of the 36 Geostat goods matched to our kinds, 10 have a clear season (8% or more), and all are clothes and shoes, mostly winter ones:

| Goods | Cheapest month | Dearest month | Low to high |
|---|---|---|---|
| Woman's winter shoes | September | November | 23% |
| Man's winter shoes | August | November | 20% |
| Child's jacket | August | December | 17% |
| Woman's summer shoes | September | May | 12% |
| Air conditioner, phone, TV, fridge, washing machine | | | about 1 to 3%: no season |

This is a country average over many shops and years, not a price of one product. So season is **only a line** next to an idea and a niche sign. It never makes an idea, and never changes a verdict. It also corrects a common wish: air conditioners are *not* clearly dearer in summer.

### 3.6 Niches

A **niche** is a group of goods, such as "Construction sets, Botanical" or "Mobile phones, Apple, 13 Pro, 128 GB, used", that shows **signs** from prices and stock. Signs the app works out today:

| Sign | Meaning | From when |
|---|---|---|
| G. Other shops ask more | Of the goods that 2+ shops sell, at least 3 and 20% show a gap that passes the rules | First day |
| F. Few sellers | Only 2 or 3 of the shops we read have it in stock | First day |
| U. Used keeps its price | Used ones are asked for at least 70% of the cheapest new one | First day, a few iPhones |
| W. Season | Geostat says the dear months come within the time the owner can wait | First day |
| O. Sold out in several shops | At least 3 goods and 10% sold out in 2+ shops | 14 days of stock data: 19 December |
| N. Stock numbers fall | Pieces in stock go down at several goods (about 30 shops give counts) | 14 days: 19 December |

| I. Cheaper to bring from the USA (0.11) | Of the goods with a paired eBay offer, at least 3 and 20% are ideas from the USA. Normal and Open only | When eBay is read and pairs are answered |

Two more signs were planned and are **not built**: A, "ads disappear quickly" (no source: the boards that could carry it are off until their rules are read), and R, "the lowest price rises" (needs 30 days). Details: [PLAN_MARKET.md, section 8](../PLAN_MARKET.md#8-niche-finder).

Niches fall into three groups: **You can begin** (something can be bought today that passes the rules), **Worth watching** (signs, but nothing to buy at a price that leaves something), and **Too early to say** (signs whose days are not over).

On 2026-12-07, with Careful and 2,000 ₾: 4 to begin with (all LEGO themes: Botanical, Duplo, Friends, Jurassic World), 1 worth watching, 271 too early. With Normal: about 20 to begin with (LEGO, TVs, microwaves, phones and others).

> **Worth watching example.** "Mobile phones, Apple, 13 Pro, 128 GB, used": 9 used ones at 3 shops (Gstore, Mobilecorner, Webmart), asked at about 81% of the new price, the cheapest at 1,280 ₾. Few sellers: 3 of the 34 phone sellers we read. The card says the most one may pay to break even is 1,280 ₾ (no costs set), and gives links to search by hand.

### 3.7 USA to Georgia (0.11)

The owner asked for it: "I want to extend it to foreign (USA) market like ebay amazon etc. ... note that above 300 lari we need to pay taxes and transportation fees also." The idea: a new thing costs less on eBay than in a Georgian shop, even after the parcel's trip and Georgian taxes. Buy it there, bring it with a forwarder, sell it here below the cheapest Georgian shop.

**What it costs to bring.** The buying price of every idea from the USA is the **landed cost to resell**, never the cost "for your own use". Georgian law: goods bought to resell pay duty, VAT and fees also below 300 ₾ (Tax Code Art. 9 and 199); a parcel for your own use up to 300 ₾ and 30 kg pays none (VAT so until 1 January 2028). Above 300 ₾ the whole value is taxed, not only the part above. Rules with sources: [research/usa-import-costs.md](../research/usa-import-costs.md).

```mermaid
flowchart LR
    P["US price<br/>+ US sales tax<br/>+ US shipping"] --> F["+ freight by kg<br/>(forwarder tariff)<br/>+ insurance"]
    F --> CV["= customs value<br/>(the 300 ₾ test)"]
    CV --> H["+ handling"]
    CV --> D["+ duty<br/>(0% or 5% checked,<br/>else 12% estimate)"]
    D --> V["+ VAT 18%<br/>on value + duty"]
    V --> S["+ state fee<br/>+ clearance"]
    H --> T["Landed in Tbilisi,<br/>to resell"]
    S --> T
```

**Two made-up cases from the tests** (rate 2.5902 ₾ per $, USA2Georgia at 9.95 $ per kg):

| | LEGO set | iPhone 15 128 GB |
|---|---|---|
| eBay price | 49.99 $, free US shipping, 1 kg (our guess) | 629 $, 0.5 kg (our guess) |
| Landed to resell | **243.18 ₾** (157.25 ₾ for own use) | **2,006.29 ₾** |
| Duty | 12%, an estimate: construction sets not checked | 0%, checked (phones, HS 8517) |
| The cheapest Georgian shop | 179 ₾ | 2,899 ₾ |
| Result | **No idea**: cheaper in Georgia than landed ("cheaper in a Georgian shop than landed") | **An idea with Normal**: sell for at most 2,899 ₾, 892.71 ₾ left over (44.5%), costs not set |
| Why not Careful | | Careful takes only pairs by a code that a shop prints, with a checked duty; this pair was the owner's "Same" for the model |

So a cheap US price alone means nothing: on the LEGO set the parcel and taxes add almost 90%. On an expensive item with 0% duty the fixed fees weigh little.

**Where the selling price comes from.** Nobody pays a reseller more than a Georgian shop asks, so the most it can sell for is the cheapest current new Georgian shop price (seen in the last 7 days). Without such a price there is no idea; a cheaper Georgian price that waits for "Check it first" makes it a question, not an idea. All other sums (costs, fee, risk, left over) are those of Spend my budget, so the tab, the budget and the niches never disagree.

**Why only eBay makes ideas.** Of 34 US sources, only eBay and Best Buy are open to a private person through an official API ([research/usa-sources.md](../research/usa-sources.md)). Best Buy's licence allows its data only to be displayed, so its offers are shown and never used for ideas. eBay needs its own approval (eBay Partner Network), which may be refused. Without eBay this flow is empty.

**Timing.** A parcel takes weeks: the LEGO set bought on Monday 7 December arrives about 4 January 2027 (US leg, the forwarder's working days, customs; the New Year holidays counted). An estimate. The budget places a US line only if it arrives at least 7 days before the owner's sell-by day; the Georgian price may move meanwhile, and the line says so.

**USA vs Georgia (0.12).** A dashboard sets the landed price of every paired eBay offer against the cheapest current Georgian shop, to resell or for own use, part by part. It shows also the products that are cheaper in Georgia, which the ideas leave out, and keeps eBay's own order. It is a snapshot of now: no US price is stored, so it can never say whether a US price is low for the USA.

### 3.8 Seeing the market move (0.12)

The owner asked to "visually see price changes for products". 0.12 adds no new way to earn; it makes the existing ones easier to see and to check. What each view is worth for the money:

| View | Business question | What it cannot say |
|---|---|---|
| Price over time (product page and Dashboards, Product prices) | Is today's price low for this product, against its own past and other shops? Change in ₾ and %, lowest and highest, each with its day | Whether anyone bought at that price |
| Biggest changes | Where did asking prices move since yesterday or in the last 7, 30, 90 days? A fresh drop may start an idea; a rise of what you hold may help a sale | A change is found when the shop is read, so it may be days old. Most changes are shop offers starting or ending (537 of 582 on 8 Dec 2026), so they are counted apart |
| Prices by kind | Is a whole kind getting cheaper or dearer, week to week, on the same goods? Helps to time season buying | Thin kinds (TVs, tires) will have gaps for weeks; first value 21 Dec 2026 |
| My money | How much is tied up, what sales brought, what waits if pieces sell at your price, against the money you gave Spend my budget | "Waiting" is your number, not a forecast; the budget choice is not cash |
| Data health | Can today's numbers be trusted? Share of goods seen in 7 days (2 days until 0.12), sites that need a fix | A planned round is 6 days or less, so nearly all goods should be seen in 7 days; a site that fails still counts for up to 7 days, so read the share with "Sites that need a fix" |
| USA vs Georgia | Is it cheaper to bring it? | Needs eBay's approval and a key, or (0.14) US shop items you said are the same; until then use Cost of a US price |

The same honesty rules hold: asking prices, not sales; "Too early to say" with its day; gaps stay gaps; no forecast.

### 3.9 Selling, learning and keeping count (0.13)

The owner buys now to sell later, in Georgia and from the USA. 0.13 adds no new market and no new source. It closes the loop of buy, hold, sell and learn, from data the app already collects:

```mermaid
flowchart LR
    I["Ideas, budget, niches,<br/>good prices, USA ideas"] -->|"written down<br/>(How ideas did)"| T["Looked at after<br/>7, 30, 90 days"]
    I --> B[You buy]
    B --> BK["Books: costs,<br/>receipts, months"]
    B --> H[Hold or sell]
    H --> S["Help me sell:<br/>asking range, ad text,<br/>where to post"]
    S --> SL[You sell and record it]
    SL --> BK
    SL --> R["Real purchases:<br/>what you really made"]
    G["Disappeared:<br/>goes fast / slow"] --> I
    W["When to buy:<br/>from our prices"] --> B
    P["Messages on your phone"] -.-> B & H
```

| Feature | Business question | What it cannot say |
|---|---|---|
| **Disappeared** | Which kinds and products go fast from shops (a sign of demand), so that a resale can be planned for weeks, not months | Whether anything sold: a disappearance may be "sold out" or "moved". Only clean cases count; most kinds say "Too early to say" until about 9 January 2027. Second-hand gives no signal while 6 of 7 boards are stopped |
| **How ideas did** | Which kinds of idea (chances, budget lines, niches, good prices, USA, hold or sell) kept their gap after 7, 30 and 90 days, and what real purchases made | Money earned: "held up" is about asking prices. A share needs 10 judged cases with a price; 90-day looks from March 2027 |
| **Books** | What came in and went out, per month and year, after costs and fees, with receipts; how near an official limit the sales are | Tax owed, or whether selling is a business: "We are not tax advisers." Only rules read on matsne.gov.ge on 10 Dec 2026 (VAT 100,000 ₾ in any 12 months in a row, Art. 165; micro business 30,000 ₾; small business 500,000 ₾); rs.ge could not be read |
| **Help me sell** | What to ask for a thing held, why, and what to write, in English and Georgian | What it will sell for: "a suggestion, not a forecast". The top of the range is an asking price of a shop or of used ads |
| **When to buy, from our prices** | When offers of a kind start (around holidays) and how its prices moved week to week | What will happen. Needs weeks and months of history ("Not enough history yet: from <day>"); never Geostat mixed in, never makers' seasons guessed |
| **Messages on your phone** | Not to miss a drop, a good price or a stopped site when away from the PC | Anything about your money: the phone text never holds buying prices, break-even, profit or totals |
| **Server mode** | Later, to use the app away from the PC | Nothing is rented; a server costs about 10 to 25 € a month plus a domain (prices seen on 10 Dec 2026) |

The same honesty rules hold, and two more: a disappearance is never called a sale, and every number says how many cases it rests on.

### 3.10 Many small US shops (0.14, not running yet)

**Why.** The flow of 3.7 needs eBay's approval or Best Buy's company e-mail, and the owner has neither. The research of 11 December 2026 ([research/usa-readable-sources.md](../research/usa-readable-sources.md)) found only 8 US shops whose own terms allow reading. He asked for "much more, 8000 maybe" and decided:

> For the USA, read US Shopify shops whose robots.txt allows `/products.json`, slowly, for personal use, even where the standard Shopify terms forbid scraping. That risk is his. Only for the USA; the Georgian rules stay as they are.

**What it gives.** Dollar prices of small US shops, with their history from the day reading starts, each with a landed price in lari (the rules of 3.7, with the shop's own weight when it gives one). From the USA, Spend my budget, Niches and USA vs Georgia use them like eBay offers, once the owner has said "Same".

**What it costs and risks, in plain words.**

| Risk | What it means | What the app does |
|---|---|---|
| **Against Shopify's terms** | Shopify's standard terms forbid scraping; its `agents.md` asks bots to sign with Web Bot Auth. A Shopify staff member called `/products.json` an API under the API Terms (Nov 2026) | Read only by the owner's decision, shown on screen. The app names itself honestly and obeys robots.txt. Web Bot Auth is not used (it needs a public key directory and does not give permission) |
| **Shopify may say no** | In the build sample 2 of 13 new shops answered 429 ("too many requests") after about 18 requests in 2 minutes. Shopify may limit or block this PC | Every 429 or 430 stops that shop for good; 3 in an hour pause all US reading until the next day; 3 such days switch it off. Most of 8,000 may never be read: nobody knows until it runs |
| **No list of 8,000 shops** | No such list exists in the app | It starts with 5 shops. The owner gives files of shop addresses; each is checked once |
| **Mostly fashion, beauty and home** | Phones, laptops, consoles, tools and cameras have few Shopify shops in the USA | Places per type of shop ("Most shops"); places of a thin type are not given to fashion |
| **No barcode** | `/products.json` has none | Nothing is paired by itself: LEGO numbers, maker codes and models only propose; the owner's "Same" pairs |
| **Asking prices, without US tax or shipping** | The price is the lowest version ("from"); US shipping and sales tax are the settings of Import costs | Every landed price counts its estimates; "from 49.99 $ (other versions cost more)" |
| **The shop may not sell to a forwarder** | Some shops cancel orders to forwarders, many brands forbid buying to resell | Not known to the app; the owner checks before he buys |

**Is it worth it?** Not proven. On the day of writing no US shop price was ever read by the app on real data beyond the build samples (18 shops, about 47 requests). Whether US shops make ideas depends on how many shops stay readable, how many items the owner pairs, and whether the landed cost still leaves a gap below the cheapest Georgian shop (on the LEGO case of 3.7 the parcel and taxes added almost 90%).

---

## 4. How one deal is judged

### 4.1 Good price (one price at one shop)

Every shop price gets one verdict, the first that fits. Full rules: [PRODUCT_SHOPS.md, section 4](../PRODUCT_SHOPS.md#4-is-it-a-good-price).

| Verdict | When |
|---|---|
| **Check it first** | More than 40% below the next cheapest shop, its usual price (when the low price was seen on one day only), or the earlier price of pricechek.ge. Or 100 times above or below the middle price of its kind (kinds with 30 or more goods). Probably an error, another thing, or another size |
| **Cheaper elsewhere** | Another shop asks 5% or more less now |
| **Good price** | 10% or more below its **usual price**, or 10% or more below the **middle price of at least 2 other shops** |
| **Lowest price we have seen** | No usual price (the goods are always on sale), but 10% or more below the middle of the earlier, also reduced, prices. Needs 14 days with 3 looks too: from about 18 December |
| **Above its usual price** | 10% or more above the usual price |
| **Normal price** | The usual price is known, and this is near it |
| **Too early to say** | Everything else |

The owner can change two numbers in Settings: the good-price percent (**10%**) and the smallest difference (**10 ₾**). They also set the idea rule in 4.3 and the 10 ₾ per piece in 4.5. A price is current for **7 days** after it was seen. After that it is grey and is never a reason. For up to 21 days it can still lower the reference of another shop's idea (section 4.3).

### 4.2 Usual price

The **usual price** is the middle of the prices we saw on the days before the present price began (within 60 days). It needs **14 days with at least 3 looks**. A price the shop calls "reduced" counts as usual only after 30 days. A price that stays the same for 14 days, and that the shop does not call reduced, is the usual price.

So the usual price is the app's defence against fake discounts. The app gives **18 December 2026** as the first day it can be known (history start + 14 days); a price unchanged and not reduced since 4 December can qualify a day earlier.

### 4.3 An idea (one product, one gap)

An **idea** is a product that one shop sells clearly below a **reference** price. The reference is, strongest first:

1. **Another shop asks more now** (same product, same unit, no doubt).
2. **Own history** ("It cost more while we watched"): our usual price at that shop.
3. **Seen before** on pricechek.ge.

"The shop says it was …" is shown in grey and **never** counts. Used goods (Breezy) are a line, never the reference for a new good.

The reference is **never above the lowest price of the other shops**. Here a price of another shop counts if it was seen in the last 21 days, so an old price can lower the reference and take an idea away. An idea needs all three:

- the difference is at least **10 ₾**,
- and at least **10%** of the reference (both numbers set in Settings, section 4.1),
- and the reference is above the **break-even** of one piece, with the owner's costs and fee.

Never an idea: food that does not keep, securities, crypto, currencies, precious metals and jewellery, weapons, medicines, tobacco, goods for adults, copies, shops whose terms allow private use only, "from" prices, and prices marked "Check it first".

```mermaid
flowchart TD
    P[A current price at one shop] --> Q{Check it first?}
    Q -->|yes| X[Not an idea.<br/>Listed under 'Look at these first']
    Q -->|no| R{A reference?<br/>other shop, own history,<br/>pricechek earlier price}
    R -->|none| N[No idea]
    R -->|yes| L[Cap the reference at<br/>the cheapest other shop]
    L --> S{Difference at least<br/>10 lari and 10%?}
    S -->|no| N
    S -->|yes| B{Reference above<br/>break-even?}
    B -->|no| N
    B -->|yes| I[Idea, with 'for' and 'against']
```

### 4.4 Break-even, careful selling price, left-over

All money sums use one formula set (`ResaleMath`), the same in the calculator, Ideas, Spend my budget and My purchases.

| Number | Formula |
|---|---|
| Money tied up | pieces × price each + costs |
| Break-even (one piece) | tied up ÷ pieces ÷ (1 − fee), rounded **up** to 0.01 ₾ |
| Careful selling price | reference × (1 − 5% bargaining), or the second-hand price if that is lower |
| Left over | pieces × selling price × (1 − fee) − tied up |
| Ratio | left over ÷ tied up |

Costs come from **cost profiles** per category (transport as a fixed amount, a percent of buying, a fee as a percent of selling). On 2026-12-07 all five profiles (cars, real estate, electronics, parts, general) were **not set**. Then costs are 0, the fee is 0, the break-even equals the buying price, and every left-over is too high. The app says this on every page.

The LEGO line of 3.1, as the app showed it (no costs):

| | Value |
|---|---|
| Pieces | 2 (the default limit "at most 2 of one thing") |
| Tied up | 2 × 179 = **358 ₾** |
| Careful selling price | 298.30 × 0.95 = **283.39 ₾** |
| Break-even | **179 ₾** (no costs, no fee) |
| Left over if both sell at 283.39 ₾ | 2 × 283.39 − 358 = **208.78 ₾**, 58% of what is tied up |

The same line with **made-up costs** to show their weight: 20 ₾ transport per piece and a 5% selling fee. Tied up 398 ₾, break-even 209.48 ₾, left over 140.44 ₾ (35%). One third of the left-over goes, from two small costs.

### 4.5 Risk levels

The owner chooses Careful (default), Normal or Open. In Spend my budget they mean:

| | Careful | Normal | Open |
|---|---|---|---|
| Reasons that count | Another shop, **joined by barcode or maker code on both items**; or own history | + joins by title or facts, + pricechek.ge earlier price | as Normal |
| Gap above 40% | Left out | In, with "check it is the same thing" | In, with that doubt |
| Selling price | Reference less 5%, or the second-hand price if lower | The reference | The reference |
| Smallest left-over of a line | 15% of its money | 10% | 5% |
| Always | at least 10 ₾ left per piece (the smallest difference of Settings), in stock or stock not said | | |

A pair joined by hand in "Same product?" (0.10) counts as Normal, not Careful: only codes printed by the shops count as sure.

Niches use the same three words, with their own rule: Careful needs 2 signs, one of them strong (G, N, A or U), and G only with sure codes; Normal needs one strong sign and any second, or G alone with 5+ goods; Open needs one strong sign.

---

## 5. Spend my budget, in words

The owner's question was: "I can say my budget and it can tell me what is best to buy to sell later." Spend my budget answers it for one amount of money. Plan: [PLAN_0.9.md, section 4](../PLAN_0.9.md#4-budget-spend-my-budget).

**He chooses** (all from lists, saved): money (50 ₾ to 20,000 ₾), the day to sell by, risk, kinds he knows, large things yes or no, and limits: at most N of one thing (default 2), at most X% of the money in one kind (40%), in one shop (50%), and the board he sells on (its costs then count).

**The app then:**

1. Takes all ideas that fit the money, kinds and the risk (section 4.5).
2. Works out each line with the careful or normal selling price.
3. Puts lines **more than 40% apart last** (the widest gaps are most often a stale price or another thing), and the rest by **most left over per lari** first. Not by the largest amount: by amount, the whole budget would go into one fridge.
4. Takes pieces one by one while money, stock and the limits per thing, kind and shop allow. The first piece of the first line is never held back by the kind or shop limit.
5. Names the money it **could not place**, with the reason ("the ideas left cost more (from 419 ₾)", or that 121 ideas need more than 40% of the money in one kind). It never fills the rest with weaker ideas.
6. Shows how much more the next risk level or a higher limit would place.
7. One click saves all lines as plans, with Undo.

```mermaid
flowchart LR
    M[Money and choices] --> C[Ideas that fit]
    C --> R{Risk rule}
    R --> O[Order: under 40% apart first,<br/>then most left over per lari]
    O --> T[Take piece by piece<br/>within money, stock,<br/>kind and shop limits]
    T --> A[Lines to buy]
    T --> U[Money not placed,<br/>with its reason]
```

**Real answer for 2,000 ₾, 2026-12-07** (no costs set):

| | Careful | Normal |
|---|---|---|
| Lines | 8 | 7 |
| Money tied up | about 1,590 ₾ | about 2,000 ₾ |
| Left over if all sell at the shown prices | about 810 ₾ | about 1,300 ₾ |
| Not placed | about 410 ₾ (LEGO hit the 40% kind limit) | about 2 ₾ |
| What | 4 LEGO sets (Brickline against Kubiki), 3 Nike children's clothes (Dressup against Topsport), 1 book (Bookland against Sulakauri) | LEGO, a Tefal kettle, 2 Laifen hair dryers and a memory card on earlier prices, a book |

Each line carries "for" and "against", and the day it can be judged against our own history (18 to 21 December for these lines). The page always says: "These are differences between prices we see, not sales and not profit."

**After buying**, "Hold or sell" shows facts for each purchase: the cheapest shop now, the direction of shop prices over 14 days (up or down by 3% or more, else steady), used prices, days left, money tied up. Two messages: shops went below the break-even *and* below the price of the day of buying, and the day he gave has passed. No line ever says "sell" or "hold". "New chances" can send a message when a new idea fits his choices (off by default, at most 1, 3 or 5 a day). The "Money brief" puts it together each morning or Monday. These were tested only with made-up data, because there is no purchase yet.

---

## 6. What each decision needs, and when it becomes reliable

Our shop history began on **4 December 2026**. Many answers simply need time.

| Decision | Data it needs | Reliable from |
|---|---|---|
| Another shop asks more | Same product, current at 2+ shops | First day, but only for about 1% of products |
| Careful line | Same + barcode or maker code on both items | First day, mostly LEGO and appliances |
| Good price against its usual price | 14 days with 3 looks (offers: 30 days) | About **18 December 2026** |
| Idea by own history | Same | About 18 December 2026 |
| All pricechek.ge product pages looked at | Reading within daily limits | About 15 December 2026 |
| Direction of shop prices (Hold or sell) | Our first price 14+ days ago, 3+ looks | 18 to 19 December for the first goods |
| Stock falls, sold out (signs N, O) | 14 days of stock data | 19 December 2026 |
| Second-hand price | 12 private ads of one model, spread under 40% | Unknown. Not one model on 2026-12-07 |
| Second-hand good deal | 12 similar listings in 30 days (15 for "good deal") | Waits for the stopped boards |
| Which reasons work | 5 sold purchases of one reason | After the owner buys and sells |
| "Cheaper than last December" | One year of history | December 2027 |
| Ideas from the USA (0.11) | eBay's approval and your key, eBay read, pairs answered in "Same in the USA?", current Georgian prices | When you have eBay's approval. Never a US price history: the licences allow only short copies |
| Own season curves | Several years | Not before 2028; Geostat fills the gap |
| Biggest changes over 7, 30, 90 days (0.12) | Shop history as long as the period | 11 Dec 2026, 3 Jan 2027, 4 Mar 2027 |
| Index of a kind (0.12) | Two full weeks, 20 products in 3 shops each week | First week written 14 Dec, first change 21 Dec 2026; thin kinds later or never |
| Data health over 14 days (0.12) | Rows of `source_days`, written each morning since 7 Dec | 20 Dec 2026 |
| Goes fast / Goes slow per kind (0.13) | Clean cases of 20 goods from 3 shops, first seen after their list's first round, waited 14 + 3 + 14 days (30-day window: 30 + 3 + 14) | About 9 Jan 2027 for the first kinds; slowly read sites later or never |
| How ideas did (0.13) | Marks from the upgrade day; 10 judged cases with a price per kind and window | 7 days after the first marks; 30-day looks a month after; 90-day looks from March 2027 |
| Timing from our prices (0.13) | 4 full weeks of offer starts; 8 weeks of the index; 3 full months; holiday periods with enough offer starts | Chart about 4 Jan 2027; Lately about 8 Feb; Month to month about 1 Mar; Around holidays about April 2027 |
| Help me sell (0.13) | A shop price seen in the last 7 days, or 12 used ads of the model; your costs | At once for goods in shops; used prices wait for the boards |
| Books and limit notes (0.13) | Your purchases, sales and costs | As soon as you type them |

```mermaid
gantt
    title When answers become possible (shop history began 4 Dec 2026)
    dateFormat YYYY-MM-DD
    axisFormat %d %b
    section Today
    Other shops ask more, Geostat season   :done, a1, 2026-12-04, 1d
    section First weeks
    pricechek.ge pages all looked at       :a2, 2026-12-04, 2026-12-15
    Biggest changes over 7 days            :milestone, m4, 2026-12-11, 0d
    Usual price, own-history ideas         :milestone, m1, 2026-12-18, 0d
    Stock falls, sold out                  :milestone, m2, 2026-12-19, 0d
    First change of the index per kind     :milestone, m5, 2026-12-21, 0d
    section Later
    Check the rules with real numbers      :a3, 2027-01-01, 2027-01-31
    First Goes fast or slow (0.13)         :milestone, m6, 2027-01-09, 0d
    Timing Lately (0.13)                   :milestone, m7, 2027-02-08, 0d
    Timing month to month (0.13)           :milestone, m8, 2027-03-01, 0d
    Same month last year                   :milestone, m3, 2027-12-04, 0d
```

---

## 7. Limits and risks

| Risk | What it means | What the app does |
|---|---|---|
| **We see prices, not sales** | No site tells what really sold, how fast, or at what final price | Never says "sells well", "will", or "profit" before a sale. "Sell by" is the owner's day, not a forecast |
| **A buyer can buy at the cheap shop too** | The gap between two open shops is visible to everyone | First doubt on every such line. Careful sells 5% below the dear shop |
| **Thin data** | About 1% of products are in two shops. Ideas cluster in LEGO and appliances; two shop pairs give about 40% of them | Limits per kind and shop. A coverage line in Spend my budget: 1,790 goods compared of 220,347 read |
| **Fake discounts** | "Was 355 ₾, now 179 ₾" may never have been true | The shop's old price is shown in grey and never counts. An old price more than 5 times the price is not shown at all. A good price needs our own usual price or other shops |
| **Wrong matches and errors** | Another size, a box against a piece, a case in "phones", a typo | "Check it first" above 40% below; 100 times from its kind. In a sample, 8 of 50 flagged prices were real, so some real bargains wait behind it |
| **Stale prices** | A price read 5 days ago may be gone | Current for 7 days only. 0.10 adds "Update now" and shows the age of every price |
| **Costs not set** | All left-overs are too high | Warning on every page until costs are set |
| **One board for used prices** | Private ads on yarmarka.ge can be old, broken or false | 12 ads and the 40% spread rule, or no number. Words say "asked", never "sold for" |
| **Sources can stop** | 11 sources are stopped: 6 of the 7 second-hand boards (they refused or limited us) and 5 shop sites, among them Gorgia and Alta. 25 sources showed an error on 2026-12-07 | Data health page with one action per site |
| **Warranty and receipts** | A resold new item may lose the shop's warranty | A line under "against" |
| **Rules of sites** | Some shops allow private use only; 23 sites wait until a person reads their rules | Such shops are never a reason or an idea |
| **Landed cost is an estimate** (0.11) | Duty is checked for a few kinds only (phones, computers, tablets, clothes, some cosmetics), weights per kind are guesses, a state fee for a resale parcel up to 300 ₾ is not published, tariffs are of 2026-12-07 | Every part says where it comes from and whether it is an estimate; "an estimate, not a customs decision" |
| **The rate moves** (0.11) | Customs use the rate of the day of the declaration, the app the National Bank's of today; your bank adds its own | Said under each breakdown; a parcel near 300 ₾ is warned |
| **No US history** (0.11) | eBay allows showing for 6 hours, Best Buy 24; nothing may be kept | "Is this a low price for the USA? We cannot say." US shop prices of 0.14 keep their history, but it starts on the day reading starts |
| **No key, or a refused one** (0.11) | eBay may refuse the approval, Best Buy wants a company e-mail | "Cost of a US price" works without a key; the rest stays empty |
| **US versions** (0.11) | A US iPhone has no SIM tray, US plugs and 110 to 120 V, US keyboards; no Georgian warranty | General notes under "against" on each line |
| **Parcels added up** (0.11) | Customs may add up parcels of the same shop on the same flight | Said under "against"; nothing suggests splitting parcels |
| **A disappearance is not a sale** (0.13) | Goods leave a shop page for many reasons: sold out, moved, a list that rotates, a site we read rarely | Only clean cases count; the reasons left out are counted; never the word "sold" |
| **Telegram is not private** (0.13) | Telegram keeps messages on its servers, not end-to-end encrypted; anyone with the token can use the bot | Messages hold only prices, shops and links; the token is in the secrets file (in OneDrive); /token in @BotFather makes a new one |
| **Tax rules change** (0.13) | Limits and articles can change; only matsne.gov.ge was read | Each note names its article and the day it was read, and says "check it again" after 12 months. "We are not tax advisers." |
| **Receipts hold names** (0.13) | A receipt may show the person you bought from or sold to | Kept as your own file on this PC, never read, never sent, never in the CSV |
| **US shops against Shopify's terms** (0.14) | Read by the owner's decision of 11 Dec 2026; Shopify may limit or block this PC, and shops may refuse orders to a forwarder | Said on screen; any refusal stops that shop for good; 3 refusals of "too many requests" in an hour pause the US reading until the next day, 3 such days switch it off ([3.10](#310-many-small-us-shops-014-not-running-yet)) |
| **US shop prices are thin where it matters** (0.14) | Most US Shopify shops sell fashion, beauty and home; no barcode | Places per type of shop; pairs only by the owner's "Same" |
| **Nothing proven** | No plan, no purchase, no sale yet | The first real test is the owner's (section 10) |

---

## 8. The price history as an asset

Georgian sites overwrite a price when it changes. The app keeps every price with the days it was seen. That makes the database the real asset of the project, and it grows in value every day it runs:

| On 2026-12-07 | |
|---|---|
| Shop offers (items) kept | about 249,000 (one product at one shop, gone ones included), each with its price periods |
| Products | about 244,000, read on 217 sites |
| Seen in the last 2 days (the measure until 0.12; from 0.13 the share is of 7 days) | 98% |
| History since | 4 December 2026 |
| Database size | about 0.8 to 0.9 GB (it grew during the day; the Data page shows it in MB), backed up daily |

What only this history can do, now or later:

- **Unmask fake discounts**: "the shop says −40%, but it cost this for 30 days".
- **Own-history ideas**: buy below the usual price, sell near it (from about 18 December).
- **Stock signals**: goods running out across shops (from 19 December).
- **Same month last year**: was it cheaper last December? (from December 2027).
- **Own seasons** per kind, instead of the country average (after some years).
- **Learning**: which reasons led to real results, once purchases are sold.

History cannot be bought back later: a day not read is lost. That is why 0.10 spent its effort on data gathering (broken sites back, wrong data put right, data health, checked backups) and not on new money features. See [PLAN_0.10.md](../PLAN_0.10.md).

The data is kept on one PC with daily backups (the last 14 days and the first of each month), and an optional second copy on another drive. No seller names, phones or photos are stored. The project rules forbid a public site or re-publishing listings ([PRODUCT.md, section 1](../PRODUCT.md#1-what-we-are-building)), so any use of the data beyond the owner is an open question, not a plan.

---

## 9. What to measure to know it works

Some measures exist in the app today; others are suggestions.

| Question | Measure | In the app? |
|---|---|---|
| Does it make money? | Real result of sold pieces, after costs and fee | **Yes**, My purchases; from 0.12 also Dashboards, My money, with the result over time |
| Were the plans right? | Expected result against the real result, per category | **Yes**, after sales |
| Which reasons work? | "Of 6 bought because another shop asked more, 4 brought more than they cost" | **Yes**, from 5 sold of one reason |
| How long is money tied up? | Days held, money in unsold items | **Yes** |
| Is the data fresh and complete? | Share seen in 7 days from 0.13 (in 2 days until 0.12: 98% on 2026-12-07, 44.5% weighted by goods on 2026-12-08), sources with errors (25), "needs you" (53; in 0.12 split into 33 that need a fix and 26 to decide, 8 Dec) | **Yes**, Data health; from 0.12 day by day on Dashboards |
| How much does the market move? | Price changes found per day, apart from shop offers; index per kind | **Yes** from 0.12 (Biggest changes, Prices by kind), not stored as a measure of the app |
| How much can be compared? | Products in 2+ shops (2,611), compared goods in the budget (1,790) | **Yes** |
| How much of a budget can be placed? | Placed of 2,000 ₾ with Careful (about 1,590 ₾ on 2026-12-07) | Shown on the page, not stored over time |
| Do ideas last? | Share of ideas whose gap held up after 7, 30 and 90 days, per kind of idea, with how many cases | **Yes from 0.13** (How ideas did), not running yet |
| How fast does a kind go? | Share of clean cases that disappeared within 14 or 30 days | **Yes from 0.13** (Disappeared), not running yet |
| What did a year bring? | Result per month and year, costs, receipts | **Yes from 0.13** (Books), not running yet |
| Is "Check it first" right? | Share of flagged prices that were real | **No**, measured once by hand (8 of 50) |
| Do sellers lower prices to sell? | Asked price against the price really received | Partly: the accuracy per category shows the usual discount after 3 sales |

The simplest honest test: **set the costs, buy two or three Careful lines, record every sale, and look at the result after the sell-by day.**

---

## 10. Next business steps (ideas, not decided)

Everything in this section is an idea. Nothing of it is built or agreed.

1. **Set costs first.** Transport and fees per category. Without them every number is too optimistic.
2. **A small real test** after 18 December, when own history begins: 2,000 ₾ with Careful, compared with the Ideas of the same day (also in [OVERVIEW.md](../OVERVIEW.md#what-could-come-next)). Record each sale to start the learning loop.
3. **More products in two shops.** Work through "Same product?" for phones, tablets and consoles. This adds comparisons for Normal (not for Careful).
4. **Sources that show sales speed.** The boards that could carry sign A are off until a person reads their rules (decision D2 in [HANDOFF.md](../HANDOFF.md#decide-before-the-upgrade)). Without them the app cannot say how fast anything sells. (0.13 adds a sign from shops, Disappeared, which says how fast offers go, never that they sold.)
5. **Season buying.** Winter clothes and shoes are cheapest in August and September. A season list could be tried then, with small amounts.
6. **Check the rules with real numbers in January** (10%, 40%, 14 days, the 100-times band), once there are weeks of history.
7. **Abroad.** First parked ("lets stay in georgia for now"), then asked for by the owner and built in 0.11 for the USA (section 3.7), which ran from 2026-12-08 with the USA off and no key. Next: apply to the eBay Partner Network, try "Cost of a US price" on things you know, and compare a few landed prices with a real parcel's bill. Other countries, Amazon through Keepa (paid) and Careful ideas from the USA are not in 0.11.
8. **Learn per reason.** When 5 purchases of one reason are sold, give more weight to the reasons that worked. Today the app only reports them.

---

## Where to read more

| Topic | Document |
|---|---|
| Good price rules for shops | [PRODUCT_SHOPS.md](../PRODUCT_SHOPS.md), section 4 |
| Buy to resell, the calculator, season | [PLAN_0.8.md](../PLAN_0.8.md), section 4 |
| Niches and their signs | [PLAN_MARKET.md](../PLAN_MARKET.md), section 8 |
| Spend my budget, second-hand price, hold or sell, brief | [PLAN_0.9.md](../PLAN_0.9.md), sections 4 to 8 |
| Data gathering, data health | [PLAN_0.10.md](../PLAN_0.10.md) |
| The USA, landed cost, ideas from the USA | [PLAN_0.11.md](../PLAN_0.11.md), [research/usa-import-costs.md](../research/usa-import-costs.md) |
| Dashboards: changes, index per kind, my money, data health, USA vs Georgia | [PLAN_0.12.md](../PLAN_0.12.md), sections 7 to 12 and 20 |
| Disappeared, how ideas did, phone messages, books, help me sell, timing, server mode | [PLAN_0.13.md](../PLAN_0.13.md); the tax rules: [research/georgia-seller-rules.md](../research/georgia-seller-rules.md); the server: [SERVER.md](../SERVER.md) |
| US shops on Shopify: the decision, the reading rules, pairs, the risks | [PLAN_0.14.md](../PLAN_0.14.md); the shop research: [research/usa-readable-sources.md](../research/usa-readable-sources.md) |
| Second-hand good deal | [PRODUCT.md](../PRODUCT.md), section 5 |
| What is proven and what is not | [HANDOFF.md](../HANDOFF.md) |
