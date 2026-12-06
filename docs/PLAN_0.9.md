# Version 0.9: spend my budget, an honest selling price, and what to do with what I hold

> Plan of 2026-12-05, corrected on 2026-12-06 after two reviews. **Built on 2026-12-06 in the working folder, not running.** What was built differently: [section 16](#16-what-was-built-differently) in short, all of it in [TECHNICAL_SHOPS.md, section 27](TECHNICAL_SHOPS.md#27-version-09). Checks and the upgrade: [HANDOFF.md](HANDOFF.md#what-changed-in-09). It goes on from [PLAN_0.8.md](PLAN_0.8.md) and [PLAN_MARKET.md](PLAN_MARKET.md); where they differ, this plan decides for the parts that it names, and they stay true for everything else.
> Numbers called "measured" were read with GET requests from the app on port 5080 (it answers `/api/resell/*`, so it runs 0.8) on 2026-12-05 at about 23:30, while reading went on. Counts moved by 1 to 3% between calls. Prices in sketches show the form; the numbers of the tests are exact.
> The work is done in the working folder only. The running app is not stopped, not rebuilt and its database `ge_deals` is not written to.

## 1. In short

The owner said: "I can say my budget and it can tell me what is best to buy to sell later", and "the idea again is to collect data and make profit". Version 0.8 has the parts (Ideas, Niches, the calculator, Costs, My plans and purchases) but he has to put them together himself. 0.9 does that, and makes the selling price honest.

Five things, in this order:

1. **Spend my budget** (`BUDGET`): one answer for one amount of money. A short list of goods to buy now, how many of each, what each must bring, what is left after costs, and the money that could not be placed. One click saves it all as plans.
2. **Second-hand price** (`SELLPRICE`): what used ones of the same model are asked for, where we have enough of them. It becomes the careful selling price in Spend my budget, and the "price to ask" on My purchases.
3. **Hold or sell** (`HOLD`): for each thing he holds, where the shop prices go, what used ones are asked, how many days are left, and a message when shops go below his break-even or the day he gave has passed.
4. **New chances** (`CHANCES`): a message when a new idea fits his saved choices. At most 3 a day.
5. **Money brief** (`BRIEF`): one short page every morning, or every Monday: what changed that can make or lose money.

**What it cannot do, and says so.** We see prices and stock, not sales. About 0.7% of the goods we read (about 1,015 of 146,052) are sold by two or more shops, and nearly all of them are LEGO, large appliances, TVs and electronics. Our own price history is 1 to 2 days old: "usual price" from 2026-12-18, stock falls from 2026-12-19, the first full look at pricechek.ge pages by 2026-12-15. 0.9 never fills a list with weak things to look complete, never says "profit" before a sale, and never says "will".

**Words** stay those of 0.8: "difference" is a gap between two asked prices, "left over" is what stays if it sells at a given price, "profit" only after a sale.

## 2. What the data carries today

| Fact (measured 2026-12-05) | What it means for 0.9 |
|---|---|
| 475 ideas within 2,000 ₾ (`/api/resell/ideas?money=2000`, 0.27 s); all are new goods; 461 of 521 have `buyerCanToo` | The raw material of Spend my budget exists and is quick. Its selling price is another open shop, so a careful price is needed (`SELLPRICE`) |
| 30% of ideas are LEGO, 151 of them Brickline against Kubiki; Megasmart has 106 | Without limits per kind and per shop a budget would go to one shop pair |
| Ideas buy at 89 ₾ (10th percentile), 499 ₾ (median), 1,899 ₾ (90th) | A 2,000 ₾ budget can hold 2 to 10 lines |
| Costs: all five cost profiles have `costsSet: false` | Every number must say "No costs set yet" until he sets them |
| 1,642 used or ad phones (1,343 ads at yarmarka.ge, 299 used at shops). A rough grouping of mine (not the app's rule) by model and memory: 978 name no memory, 6 groups have 12 or more prices (iPhone 15 Pro Max 256 GB 20, iPhone 13 Pro 128 GB 19, iPhone 15 Pro 128 GB 16 …), 26 have 5 or more. The app's memory rule (`UsedGoods`) is stricter: of 50 yarmarka.ge ads found for "iphone 15" (2026-12-06), 14 write the memory as GB, 2 as ГБ, 34 not at all | A second-hand price can be given for a few phone models today at most, perhaps none, nothing else. Ads at yarmarka ask 750 to 900 ₾ for an "iPhone 15" while gstore asks 1,480 ₾ used: the spread rule is needed |
| Private ads and shops' used phones are two price levels (2026-12-06, "iphone 13 pro 128"): 9 yarmarka ads at 450 to 850 ₾, 10 shop-used at 1,190 (usmobi), 1,280 (gstore), 1,299 (mobilecorner) and 1,380 ₾. Pooled, the middle half spreads over 40% of the median; the ads alone spread 8%. Shops write the colour into the title ("iPhone 13 Pro 128GB (Alpine Green)"), ads mostly not | The second-hand price is worked out from private ads only, the market he sells into; shop-used prices are a line of their own (5.1). Colour words are no part of the model (5.1) |
| Breezy's used phones were stored with the condition New (product 9974 "Apple iPhone 15 128 GB, used, grade C", 1,319 ₾; 11429, 11433, 9977 the same): `BreezyConnector` did not set the condition, and only the migration `AllShops` had made the rows of that day `Used` | Fixed in the working folder (4.2). Until then a used phone could be an idea as if new, and it was missing from the used goods |
| Niches: 5 "You can begin" (LEGO), 3 "Worth watching" (used iPhones), 255 "Too early to say" until 2026-12-18 | Spend my budget saves its risk and days together with Niches, but its Careful is its own rule (4.2), and the page says what it means there |
| `/api/flips` has 0 purchases; My list is empty; 0 new alerts | Hold or sell and the brief are built and tested with made-up data; real use starts with his first plan |
| Six of seven second-hand boards are stopped; gancxadebebi.ge has 377 ads, most without a price, none of phones | No board price for any kind but what yarmarka.ge and the used-phone shops give |

## 3. Which features, and which were left out

Chosen: Spend my budget first (the owner's own question), then the four that make it honest and keep it working after he buys. All five reuse what 0.8 built, and need one small migration.

| Idea of the product owner | Value / effort | In 0.9? | Why |
|---|---|---|---|
| Spend my budget | high / large | **Yes, `BUDGET`** | The question of the owner. Most parts exist |
| Selling-price check | high / middle | **Yes, `SELLPRICE`**, for phones, tablets and smart watches only | Without it every selling price is another open shop. The data carries it for a few phone models at most today (Part 1, step 2 counts them with the app's rule before any page uses it); the rest says "We cannot say" |
| My stock: hold or sell now | high / middle | **Yes, `HOLD`** | Once he buys from the budget, this keeps the money from being forgotten. The direction of prices shows "Too early" until 2026-12-18 |
| Resale chance alerts | high / small | **Yes, `CHANCES`** | Reuses the rule of Spend my budget and the alerts of 0.8 |
| Daily and weekly money brief | high / middle | **Yes, `BRIEF`** | Puts the pages together; also tells which "too early" can be judged today |
| Market-wide drop and sold-out radar | high / middle | No, 0.10 | Real drops need our own history (from 2026-12-18) and stock falls from 2026-12-19. Only 245 goods are in 3 or more shops. Sign O already shows sold-out inside Niches. Build it when there are 14 days to show |
| Learn from my real results | middle / small | No | 0 purchases. The evidence of each plan is stored already (0.8), and 0.9 adds the budget it came from (`evidence.mix`), so this can be built when 5 of one group are sold |
| How quickly it sells (sign A) | middle / middle | No | No source: legkostore and autospot are off until their rules are read (D2) |
| Used ad below the market or below new | middle / middle | No | Boards are stopped, and yarmarka ads of phones spread from 750 to 1,500 ₾ for one model, which looks like broken, locked or false offers. `SELLPRICE` builds the comparison it would need; judge it after a month |
| "Check it first" queue as fast chances | middle / small | No | Mistakes in prices may be cancelled by the shop; the list "Look at these first" stays in Ideas. Ranking it by money would push the riskiest goods up |
| Seasonal buy list | middle / small | No | National averages only; the next buying months are August and September. The brief carries one season line meanwhile |
| Watch a brand or model everywhere | middle / small | No | `CHANCES` with "Kinds I know" covers most of it; model-level watching after 0.9 |
| Which data would earn most | low / small | No | Low value now; the owner's decisions are listed in HANDOFF |
| Buy in bulk, split and sell | low / middle | No | Unit prices are concluded, not proved, and singles must still find buyers |

Never in any list of 0.9: securities, crypto, currencies, precious metals and jewellery, weapons, medicines, tobacco, goods for adults (`"resell": false` in `shop-kinds.json`), the condition `Copy`, shops with `evidence: false` or `private_use`, converted or "from" prices, food that does not keep. All of these are already left out by `ResellIdeas.FindAsync` and `NicheFinder`; 0.9 adds no path around them, and each feature has a test for it.

## 4. BUDGET: Spend my budget

**Story.** "I have 2,000 ₾ and can wait two months. What should I buy now to sell later? Not everything in one shop, not everything LEGO. Tell me what each must bring and what is left if it does. If there is not enough, say so."

### 4.1 What he sees and chooses

First tab of `/resell`: **Budget**, then Niches, Ideas, My plans and purchases, When to buy, Costs. Address `/resell/budget`.

```
Spend my budget                       These are differences between prices we see, not sales and not profit.
Money [ 2,000 ₾ v ]  Sell by [ in 60 days v ]  Risk [ Careful v ]  Kinds I know [ All v ]  Large things [ No v ]
At most [ 2 v ] of one thing · [ 40% v ] of the money in one kind · [ 50% v ] in one shop · I sell on [ Not said v ]
No costs set yet: transport and fees make every number below smaller.  [Set costs]

Careful here: only goods joined by barcode or maker code, at most 40% apart, sold for 5% less than the other shop asks.
1 good, 2 pieces, 620 ₾ tied up · 102 ₾ left over if each sells at the price shown · 1,380 ₾ not placed

  2 × LEGO Icons 10311, 300 ₾ at Brickline (read today)                          620 ₾ tied up for 60 days
      Sell for 380 ₾ each: what Kubiki asks now, less 5%.    Break-even 326.32 ₾ · left over 102 ₾ (16.5%)
      FOR      Kubiki asks 400 ₾ now · same barcode
      AGAINST  A buyer can buy it at Brickline for 300 ₾ too · only 2 shops known
      Own price history: too early to say, judge on 18 December               [Change] [Leave out]
1,380 ₾ not placed: no more ideas pass Careful.
  With "Normal": 2 more ideas (a monitor 500 ₾ at Megasmart, LEGO Botanical 150 ₾ at Brickline).
We compared 1,015 goods that two or more shops sell, of 146,052 we read. Clothes, home, sport and tools
almost never have a second price, so they are rarely here.

[Save all as plans]   [Tell me when a new one fits these choices]
```

All choices are lists, saved when changed, shared with Niches (one set of choices, `NicheChoices`):

| Choice | Values | Default | Exists |
|---|---|---|---|
| Money | 50, 100, 200, 500, 1,000, 2,000, 5,000, 10,000, 20,000 ₾ (`MONEY` of the Niches page) | 2,000 | Yes |
| Sell by (Niches: "I can wait") | in 14, 30, 60, 90, 180 days | 60 | Yes (`Days`); on this page it only sets `sell_by` of the plans and chooses nothing, so it is named for what it does |
| Risk | Careful, Normal, Open | Careful | Yes (`NicheRisk`) |
| Kinds I know | the kind picker of Niches; empty = all | All | Yes (`Kinds`) |
| Large things | No, Yes | No | Yes (`Large`) |
| At most of one thing | 1, 2, 3, 5 | 2 | New `MostPieces` |
| Most of the money in one kind | 25%, 40%, 60%, 100% | 40% | New `MostKindPct` |
| Most of the money in one shop | 25%, 50%, 100% | 50% | New `MostShopPct` |
| I sell on | Not said, and the boards that have a cost item with `SellSourceCode` in Costs | Not said | New `SellAt`; costs with that code then count (0.8 leaves them out) |

The limits per kind and per shop never hold back the first piece of the first line (4.4, step 2): at 500 ₾, 40% is 200 ₾, and a limit that stops the only thing bought protects nothing.

"New or used" of Niches is not offered here: ideas are only new goods in 0.9 (used goods are never an idea, 0.8). The control says nothing it cannot keep.

### 4.2 Which goods

The candidates are the ideas of 0.8, exactly as `/resell/ideas` makes them (`ResellIdeas.FindAsync` on the `finds` rows with `gap_gel > 0`, at most 3,000), within the money, the kinds and "Large things" (`large` in `shop-kinds.json`). The "Look at these first" list (`ToCheck`) is never a candidate. So every exclusion of 0.8 holds.

**Breezy's used phones are not new.** `BreezyConnector` reads only used devices ("…, used, grade C") but left the condition at its default, New, so these rows passed `Condition == New` in `ResellIdeas.FindAsync` and were missing from `UsedGoods`. Fixed in the working folder: its drafts are `Used` (`ShopConnectorTests`, the two Breezy tests). The rows in a database turn `Used` at the first read of Breezy after the upgrade (`ShopIngestor` takes the condition of each draft and describes the product again); no data migration.

Then, by risk:

| | Careful (default) | Normal | Open |
|---|---|---|---|
| Reason that may make a line | `OtherShop` where both items carry the barcode or maker code themselves (the rule `Sure` of `NicheFinder`, moved to `ShopRow` so that both use one), or `OwnHistory` | + `OtherShop` joined by title or facts, `SeenBefore` | as Normal |
| Difference of more than 40% | left out | in, with the doubt "More than 40% apart: check it is the same thing" | in, with that doubt |
| Selling price | the lower of the reference less `NegotiationPct` of the cost profile (5% by default) and the second-hand price (`SELLPRICE`) where there is one. A private seller of a new good seldom gets what the dearer shop asks, and a buyer can buy at the cheap shop too | the reference | the reference |
| Smallest left-over of a line | 15% of its money tied up | 10% | 5% |

Always also: left-over of a line at least `SmallestDifferenceGel` (10 ₾), and at least one piece in stock or stock not said. `ShopSays` alone is never a reason (0.8).

### 4.3 What one line works out

For one piece, with the costs of the cost profile of its category (`ResaleMath.Saved`, as the calculator) and the fee:

- `tiedUp = pieces × price + costs` (fixed costs are per piece, as in 0.8)
- `breakEven = tiedUp / pieces / (1 − fee)`, up to 0.01
- `leftOver = pieces × sell × (1 − fee) − tiedUp`, `ratio = leftOver / tiedUp`
- `sellBy = today + days`

All by `ResaleMath`. No second formula.

### 4.4 The mix

A simple greedy choice, explained on the page in one line ("The most left over for each ₾ first, within your limits"):

1. Sort candidates by `ratio` (highest first), then by `leftOver` per piece, then by product id. The ratio, not the largest amount, because a fixed budget earns most where each ₾ leaves most; by amount the whole 2,000 ₾ would go to one fridge.
2. Take each candidate in order, piece by piece, while all hold: the money left; `MostPieces`; the stock count when the shop gives one (stock "low" allows 1); the kind (leaf kind) at most `MostKindPct` of the money, except when "Kinds I know" holds one kind only (then the limit could only leave money unplaced); the buying shop at most `MostShopPct` of the money. The kind and shop limits do not hold back the first piece while the mix has no line yet; its further pieces and every later line obey them. One line per product.
3. A candidate that cannot take one piece gets the reason of the first rule it breaks: `Money`, `Kind`, `Shop`.
4. What is left is **not placed**, and named with the reasons: "710 ₾ not placed: the ideas left cost more (from 910 ₾)." It is never filled with lines below the risk. `Kind` and `Shop` name the limit and what it holds back: "2 ideas need more than 40% of the money in one kind (from 1,309 ₾)." with one button [Allow 100% in one kind and one shop], which sets both lists. A limit is his choice, so a good it holds back is never hidden without a word.
5. **More** (as Niches): how many more lines the next risk would give, how many more 100% in one kind and one shop would give, and the next money step that would place something.

No line at all: "Nothing to buy within 50 ₾ with Careful. 12 ideas from 200 ₾." (the existing `ResellNextDto`). With no candidate in any risk: "Nothing to buy today. Own price history can add ideas from 18 December."

### 4.5 Honest wording

- Top line, always: "These are differences between prices we see, not sales and not profit."
- Costs not set: "No costs set yet: transport and fees make every number below smaller." with [Set costs].
- The selling price always names its source: "what Kubiki asks now, less 5%" (Careful), "what Kubiki asks now" (Normal, Open), or "what 12 used ones are asked for, lower quarter less 5%".
- One line under the choices says what the chosen risk means on this page. Careful: "Careful here: only goods joined by barcode or maker code, at most 40% apart, sold for 5% less than the other shop asks." It is not the Careful of Niches (two signs, one of them strong), and the page does not say it is.
- `BuyerCanToo` stays the first doubt wherever the reference is another shop.
- Each line with the verdict `tooEarly`: "Own price history: too early to say, judge on 18 December" (`JudgeOn`: the first day that we read the price of that shop + 14 days, per line). A day that is not ahead any more is never named, on the line or in the empty state.
- "Sell by in 60 days" sets the day on the plans and nothing else. The page says: "We cannot say how fast any of this sells. The day is yours."
- Coverage line: goods compared (`finds` rows that are current and have `cardinality(shops) >= 2`) of all current goods.

### 4.6 Save all as plans

`[Save all as plans]` makes one plan (`flips`, `planned = true`) for each line: pieces, price each, the costs and fee used, `hoped_price_gel` = the selling price shown, `sell_by`, `shop_product_id`, `evidence` = the reason of the line with the new field `mix` (`"2026-12-06/1"`, the day and a number of that day) and `exit` (`shop` or `secondHand`). Each plan tracks its product (0.8 `Track`, one switch to turn it off). A message with Undo deletes the plans of this mix. A plan is in no sum (0.8).

The server works the mix out again before saving. When a price or stock changed since the page was shown, it saves nothing and answers 409 with the new mix, and the page says "Prices changed. Here is the mix of now."

`[Change]` opens the 0.8 calculator (`FlipDialog`) with the line; `[Leave out]` takes the product out of this mix (not saved) and the mix is worked out again without it.

### 4.7 API

| Request | Answer |
|---|---|
| `GET /resell/budget?money&days&risk&kinds&large&pieces&kindPct&shopPct&sellAt&without` | `BudgetDto(Lines[], TiedUp, LeftOver, NotPlaced, NotPlacedWhy[], More[], Next, Compared, OfGoods, CostsSet, HistorySince, EarlyFrom)`. `BudgetLineDto(Idea: ResellIdeaDto, Pieces, TiedUp, Sell, SellFrom: ResellEvidence, BreakEven, LeftOver, Ratio, SellBy, SecondHand: SecondHandDto?)`. `NotPlacedWhy(Code: Money|Kind|Shop, Count, From)`. Missing values come from the saved choices. `without` = product ids left out |
| `PUT /resell/niches/choices` | as 0.8, with the new fields |
| `POST /resell/budget/plans` `{choices, lines: [{itemId, pieces, price, sell}]}` | 201 with the plan ids and the `mix`; 409 with a `BudgetDto` when the mix of now differs, also when only the selling price (the other shop) moved |
| `DELETE /resell/budget/plans/{mix}` | Undo: deletes the plans of this mix that are still plans. Bought ones stay. Also stops the following (`shop_targets`) that this save started, for products that no flip has any more |

Wrong values give 400 with the field, as everywhere. `web/src/api/types.ts` with the DTOs (`ContractTests`).

**Speed.** Built per request on `ResellIdeas.FindAsync`, which reads at most 3,000 candidate rows from `finds` (already narrowed by `gap_gel` when `finds` is built). `/resell/ideas?money=2000` took 0.27 s on the real data. The mix itself is a loop over at most a few hundred lines. No new table. `ShopSpeedTests` gets the budget at 500,000 goods and reports the time; it is not a gate (the machine has about 2 GB free).

### 4.8 Database

None. The new choices are in the jsonb of `ShopSettings.Niches`; `mix` and `exit` are in the jsonb `flips.evidence` (`ResellEvidence` gets two optional fields; old rows read as null).

### 4.9 Tests (`BudgetMixTests`, pure; `BudgetEndpointTests`, with the database)

Common data, all with a fixed cost of 10 ₾ per piece, a fee of 5% and a negotiation of 5%, money 2,000 ₾, 40% per kind, 50% per shop, at most 2 pieces, large: no, kinds: all. The columns "left" and "ratio" are for Normal (sell = reference); Careful sells for the reference less 5%:

| | Good | Buy at | Sell (reference) | Kind | Sure key | tiedUp 1 pc | left 1 pc | ratio |
|---|---|---|---|---|---|---|---|---|
| A | LEGO Icons | 300 Brickline | 400 Kubiki | construction-sets | yes | 310 | 70 (Careful 51) | 22.58% (Careful 16.45%) |
| B | LEGO Botanical | 150 Brickline | 200 Kubiki | construction-sets | yes | 160 | 30 (Careful 20.50) | 18.75% (Careful 12.81%) |
| C | LEGO Friends | 100 Brickline | 125 Kubiki | construction-sets | yes | 110 | 8.75 | out (< 10 ₾) |
| D | Monitor | 500 Megasmart | 640 | monitors | yes | 510 | 98 (Careful 67.60) | 19.22% (Careful 13.25%) |
| E | Vacuum | 900 Megasmart | 1,100 | vacuum-cleaners | yes | 910 | 135 (Careful 82.75) | 14.84% (Careful 9.09%) |
| F | Fridge | 1,439 Megasmart | 2,299 | fridges (large) | yes | | | out (large) |
| H | Kettle | 40 KLG | 60 | kettles | yes | 50 | 7 | out (< 10 ₾) |

1. **Normal**: 2 × A (620 ₾), 1 × D (510; a second D would put 1,020 ₾ into Megasmart, over 1,000), 1 × B (160; a second B would put 940 ₾ into LEGO, over 800). Tied up 1,290 ₾, left over 2 × 70 + 98 + 30 = **268 ₾**, **710 ₾ not placed**, E has reason `Money` (910 > 710). Break-evens 326.32, 536.85, 168.43 ₾. C, F, H are not lines.
2. **Careful with the same goods**: sell = reference less 5%. Only A keeps a ratio of at least 15% (16.45%); B, D, E fall below it. Mix: 2 × A, tied up 620 ₾, left over 2 × 51 = **102 ₾**, **1,380 ₾ not placed**, "No more ideas pass Careful. With Normal: 2 more." The line of A says "what Kubiki asks now, less 5%". With A joined by title only: no line, and More says 3 with Normal.
3. **Second-hand price decides with Careful**: money 2,000, kinds phones (one kind, so no kind limit), 100% in one shop. Phone G: 1,299 ₾ at Apollo, another shop 1,599 ₾ (sure key), second-hand price 679.25 ₾ (5.5 case 1: private ads ask far below the shops, as in the real data). Careful: sell = min(1,599 × 0.95 = 1,519.05, 679.25) = 679.25, tied up 1,309, left over −663.71 ₾ → no line, More: 1 with Normal. Normal: sell 1,599, left over 210.05 ₾ (16.05%) → 1 line of 1 piece (a second would need 2,618 ₾, `Money`), 691 ₾ not placed.
4. **Kind limit**: at most 1 piece; three LEGO goods of 300 ₾ (ratios 25%, 24%, 23%), 40% of 2,000: two are taken (each 1 piece at 310 ₾ = 620 ₾, a third would be 930 > 800) and the third has `Kind`, with the sentence and the button of 4.4.
4a. **One chosen kind**: Normal, kinds = construction-sets only, goods A, B, C: no kind limit. 2 × A and 2 × B (Brickline 940 ₾, within 50%), tied up 940 ₾, left over 140 + 60 = 200 ₾. With all kinds the same goods give 2 × A and 1 × B.
4b. **One dear good**: Normal, defaults, all kinds, only phone G of case 3: the first line is not held back by the limits, so 1 line of 1 piece (left over 210.05 ₾; a second piece breaks `Money`), 691 ₾ not placed with `MorePieces` ("1 good above cannot take one more piece with the money left (from 1,309 ₾)"): a line that ran out of money is no idea that was left, so it is not said with `Money`. With A also a candidate (ratio 22.58% before G's 16.05%): 2 × A is the first line (620 ₾); G fits the 1,380 ₾ left but would put 1,309 ₾ into phones, over 800, so G has `Kind`, 1,380 ₾ not placed, "1 idea needs more than 40% of the money in one kind (from 1,309 ₾)", More: 1 with 100% in one kind and one shop.
4c. **Small money**: money 500, defaults, Normal, goods A (310 ₾ tied up) and B (160 ₾), both construction-sets at Brickline. A is the first line, 1 piece, although 310 > 40% of 500 = 200 (a second piece breaks `Money`, 620 > 500). B fits the 190 ₾ left but is held back with `Kind` (470 > 200). 190 ₾ not placed, with the sentence and the button of 4.4.
5. **Stock**: A with stock "low" gives 1 piece; with a stock count of 1, 1 piece.
6. **Thin**: money 50 → no line, `Next` = 200 ₾ with its count. Every candidate below the risk → no line and no weaker one.
7. **Never**: a `Copy` good, a jewellery kind, a shop with `evidence: false`, a `private_use` shop, food that does not keep, a `ToCheck` good with the largest ratio, a Breezy "…, used, grade C" read through `BreezyConnector` (now `Used`) → none is a line.
8. **More than 40%**: a candidate 45% apart is no line with Careful; with Normal it is, and its first doubt after `BuyerCanToo` is the 40% doubt.
9. **Costs not set**: `CostsSet` false and the numbers with costs 0 and fee 0; the page shows the sentence of 4.5.
10. **Save**: case 1 saves 3 plans with pieces 2, 1, 1, hoped 400, 640, 200 ₾, `sell_by` today + 60, fee 5, one `mix`; `GET /flips` summary sums are the same before and after; Undo deletes the 3. A price of A changed to 320 ₾ between page and save → 409, nothing saved.
11. **Choices**: `PUT /resell/niches/choices` with `MostKindPct` 30 → 400; saved choices are used when the request names none; Niches still read their fields as before.

Web (`web/tests/budget.test.tsx`): every choice is a list; the sentence of each empty state; "not placed" with its reason; the word "profit" appears nowhere; Save with Undo; 409 shows the new mix.

## 5. SELLPRICE: second-hand price

**Story.** "A shop sells it new for 1,599 ₾. What do people really ask for a used one? That is what I can get, not the shop price."

### 5.1 Where the prices come from

Current items (seen in the last 7 days, not sold out), at shops with `evidence` and without `private_use`, in the kinds phones, tablets and smart watches (the kinds of `UsedGoods`). partsclub.ge has `evidence: false` and does not count. Typed and saved prices do not count (as in niches, TECHNICAL_SHOPS 25.2). Listings of gancxadebebi.ge are not used: none are phones, and most have no price.

Two price levels, never pooled (section 2: pooled, the best-covered model spreads over 40%):

- **The pool**: private ads, condition `Ad` (today yarmarka.ge only). That is the market he sells into, and the second-hand price (5.2) is worked out from it alone.
- **Shop-used**: condition `Used` (usmobi, webmart, mobilecorner, gstore, and breezy since the fix of 4.2). A line of its own, as in 0.8: "Shops sell used ones with a warranty from 1,190 ₾ (10 at usmobi, gstore, mobilecorner)". Never in the pool, never the number.

**Same model**: the rule of `UsedGoods.Of` (every word of the used title is in the new one, and no model word such as pro, max, plus more), **without colour words**, and **the used title must name the memory when the new one does**. Colour words are the words of the values of the fact `colour` in `shop-facts.json` (graphite, midnight, starlight, space gray …) and the maker's colour names seen in used titles: alpine, sierra, titanium, natural. They are left out of both titles before the subset test, so "IPhone 15 128gb Green" counts for "Apple iPhone 15 | 128GB Blue", and "iPhone 13 Pro 128GB (Alpine Green)" for "iPhone 13 Pro 128GB (Sierra Blue)". The memory rule of `UsedGoods` reads "256 GB" and "256GB" today; it also learns "256 ГБ", "256 Гб" and "128гб" (and ТБ), which yarmarka ads write. Memory that is not written ("IPHONE 15 PROMAX", "8/256") is not guessed. "IPhone 15" for 750 ₾ is no price for "iPhone 15 128GB". "Чехлы на Iphone 15 и XS" never matches (its words are not in the title of the phone).

### 5.2 The rule

The rule of second-hand valuation (PRODUCT.md, section 5), applied to these asked prices:

- At least **12 ads** of the pool, each its own item. Fewer: `TooFew`, "Not enough used prices: 7 of 12". No number. There is no rule of 2 sources: all ads come from one board today, and each ad is another seller's asking price; shop-used prices, which would have been the second source, are another level (5.1).
- The middle half must not spread over more than 40% of the median: `(Q3 − Q1) / median ≤ 0.40`. Otherwise `Spread`, "Used prices spread too widely to say". No number.
- Quartiles by `MarketMath.Percentile` (linear).
- **Second-hand price** = `Q1 × (1 − negotiation)`, with `NegotiationPct` of the cost profile of the category (5% by default, as measured on all five profiles).
- Shown as: "Private ads ask 715 to 800 ₾ (middle half of 12 ads at yarmarka.ge). Careful selling price 679.25 ₾." and, on its own line, the shop-used line of 5.1. Asked, never "sold for".
- Other kinds: `NotComparable`, "We cannot say what it sells for second-hand." No number.

### 5.3 Where it is used

- **Spend my budget**, risk Careful: the lower of the reference less negotiation and this price (4.2).
- **Ideas**: the line `Used` of 0.8 ("Used ones with a warranty cost X at Breezy") stays as the shop-used line; the sentence of private ads is added where the state is `Known`. Both are lines and never the reference in Ideas (0.8 stays).
- **My plans and purchases**, each open purchase: "Price to ask: about 765 ₾ (the middle of 12 private ads). It leaves 116.75 ₾ after your fee if it sells for that. Careful price 679.25 ₾ (the lower quarter less 5%, as in Spend my budget): it leaves 35.29 ₾. You break even at 642.11 ₾." Below the break-even: "It is 582.25 ₾ short of what you put in, after your fee, if it sells for that." The middle is what to ask; the careful price is what Spend my budget plans with. Both are named so that the two numbers never look like one answer that changed. Without a known price: "We cannot say what to ask. Shops sell it new from 1,599 ₾."
- **The calculator** (`POST /resell/calculate`): one more choice for the hoped price, "679.25 ₾, what private ads ask, careful".
- **Selling place**: when "I sell on" is chosen (4.1), costs of the cost profile with that `SellSourceCode` are counted in all of the above. The app does not know the fees of any board: he enters them in Costs.

### 5.4 API and database

| Request | Answer |
|---|---|
| `GET /resell/secondhand/{productId}` | `SecondHandDto(State: Known|TooFew|Spread|NotComparable, Count, Needed, Sources[], Low, Middle, High, Price, NegotiationPct, ShopUsed: ShopUsedLineDto?(From, Count, Shops[]))`; the numbers are of the ads only; 404 for an unknown product |
| `GET /resell/ideas`, `GET /resell/budget` | `ResellIdeaDto` + `SecondHand: SecondHandDto?` |
| `GET /flips` | `FlipDto` + `SecondHand`, `AskGel`, `AskLeftOverGel` |
| `POST /resell/calculate` | `Choices` may hold an evidence with code `Used` and the careful price |

No new table: about 1,600 rows of three kinds, read once per request with `UsedGoods.LoadAsync` (which loads them today already). `UsedGoods` is extended, not copied.

### 5.5 Tests (`SecondHandPriceTests`, pure; `UsedGoodsTests`)

The numbers have the shape of the real data of 2026-12-06 (section 2): ads of an iPhone 13 Pro 128GB at 650 to 900 ₾, shop-used at 1,190 to 1,299 ₾.

1. iPhone 13 Pro 128GB with 12 ads at yarmarka.ge: 650, 700, 700, 720, 750, 750, 780, 800, 800, 800, 850, 900 ₾: `Known`, Low **715**, Middle **765**, High **800**, spread 11.1%, price **679.25 ₾** with 5%.
2. The first 11 of them: `TooFew`, Count 11, Needed 12, no number.
3. **Two levels**: the 12 ads of case 1 and 8 shop-used items (1,190 × 3 at usmobi, 1,280 × 2 at gstore, 1,299 × 3 at mobilecorner). The rule on all 20 prices together gives Q1 750, median 825, Q3 1,212.50, spread 56.1% → `Spread` (this is why they are not pooled). `SecondHandPrices` for the product gives `Known` with the numbers of case 1, and `ShopUsed` = from 1,190 ₾, 8, at usmobi, gstore, mobilecorner. 8 shop-used items alone: `TooFew`, Count 0, with the `ShopUsed` line.
3a. Ads 450, 700, 700, 750, 800, 850, 900, 1,400, 1,450, 1,500, 1,520, 1,550: Q1 737.50, median 875, Q3 1,462.50, spread 82.9% → `Spread`, no number.
4. "IPhone 15" at 750 ₾ (no memory) is not counted for "iPhone 15 128GB"; "iPhone 15 128 ГБ", "iPhone 15 128Гб" and "Iphone 15 128гб" are counted; "IPhone 15 128gb Green" is counted for "Apple iPhone 15 | 128GB Blue" (colour); "iPhone 13 Pro 128GB (Alpine Green)" is counted for "iPhone 13 Pro 128GB (Sierra Blue)"; "iPhone 15 Pro 128GB" is not counted (model word); "Чехлы на Iphone 15 и XS" is not counted.
5. A used phone at partsclub-like shop with `evidence: false`, a `Copy`, a sold-out one, one seen 8 days ago, a typed price: none counted. A Breezy "Apple iPhone 15 128 GB, used, grade C" read through `BreezyConnector` is `Used`: in the `ShopUsed` line of "iPhone 15 128GB", never in the pool and never an idea (4.9 case 7).
6. A fridge: `NotComparable`.
7. A purchase of that iPhone, 1 piece at 600 ₾, costs 10 ₾, fee 5%: break-even **642.11 ₾**, ask 765 ₾, left over **116.75 ₾**; careful price 679.25 ₾, left over **35.29 ₾**. At 1,299 ₾: "It is 582.25 ₾ short of what you put in, after your fee, if it sells for that."
8. With a cost item "Board fee 20 ₾, only when selling on yarmarka.ge" and "I sell on: yarmarka.ge": tied up 630 ₾ and left over 96.75 ₾ at the ask; with "Not said" it is listed under "Not counted" as in 0.8.

## 6. HOLD: hold or sell

**Story.** "I bought two. Are shops getting cheaper? Am I still above my break-even? How long has my money been in it?"

### 6.1 What he sees

On My plans and purchases, the group "To sell" gets one line of facts per purchase and a new order, **"Look at these first"**:

```
To sell (3)                                   Facts, not advice. We see prices and stock, not sales.
  Dreame Styler, 2 of 2 left      Past the day you gave (1 Feb), 2,138 ₾ tied up for 44 days          [I sold some]
  iPhone 15 128GB, 1 left         Shops now from 999 ₾, below your break-even 1,125.27 ₾ and below the 1,049 ₾ of the day you bought
                                  Falling: 1,049 → 999 ₾ in 14 days · lowest since you bought
                                  Private ads ask 850 to 1,000 ₾ · Price to ask about 950 ₾ · 22 days left
  LEGO Icons, 2 left              Shops now from 400 ₾ · direction: too early to say, judge on 18 December · 58 days left
```

Order: past the day he gave; shops below the line of 6.2; falling; then fewest days left; then the longest held.

### 6.2 Rules

- **Shops now**: the cheapest current price of the product at a shop that is evidence (0.8 `ShopNow`). "Lowest since you bought" when it is the lowest daily cheapest price since `bought_at` (the line of `TrackHistory`).
- **Below your break-even** (the fact, the order and the `breakEven` message): only when shops now are below the **line** = min(break-even, the daily cheapest price on `bought_at`; his price each when there is none that day). He buys at the cheapest shop, and any cost or fee puts the break-even above that price, so "shops now below the break-even" alone would be true from the first day. Only a fall since the day he bought is news.
- **Direction**: the daily cheapest price today against 14 days ago, from `TrackHistory`. Rising at +3% or more, falling at −3% or less, else steady. Needs the first own price of the product at least 14 days ago and at least 3 looks in those 14 days (the 0.8 numbers `FewestDays`, `FewestLooks`). Otherwise "too early to say, judge on <first own price + 14 days>". For goods first read on 2026-12-04 or 12-05 that is 18 or 19 December.
- **Used ones**: `SELLPRICE` (5), or nothing.
- **Days left**: `sell_by − today`; past it: "Past the day you gave".
- **Money tied up**: `tiedUp × piecesLeft / pieces`, and the days since `bought_at`.
- The word "sell" appears only on the button that records a sale. No line says "sell now" or "hold": these are facts with their day.

### 6.3 Messages

Alerts of kind `ShopPrice`, as all shop messages, with a link to the purchase:

| Code | When | Text | How often |
|---|---|---|---|
| `breakEven` | the cheapest shop goes below the line of 6.2 of an open purchase | "iPhone 15 128GB: shops now ask 999 ₾, less than your break-even 1,125.27 ₾ and less than on the day you bought (1,049 ₾). 1 left." | once, and again only after a day at or above the line |
| `sellBy` | the first day after `sell_by` with pieces left | "Dreame Styler: the day you gave was 1 February. 2 left, 2,138 ₾ tied up for 44 days." | once |

Plans (`planned`) get no messages. They go to Telegram when it is connected, as other alerts.

### 6.4 API and database

| Request | Answer |
|---|---|
| `GET /flips` | `FlipDto` + `Hold: FlipHoldDto(ShopNow, LowestSinceBought, Direction: Rising|Steady|Falling|TooEarly, From, To, JudgeOn, DaysLeft, DaysHeld, TiedUpLeft, Order)` for open purchases; items ordered by `Order` within "To sell" |

**Database**: `alerts.flip_id int null`, foreign key to `flips` with on delete set null, indexed. It tells which purchase a message is about, and that it was told.

### 6.5 Tests (`FlipHoldTests`, with the database)

Purchase: 2 pieces at 1,049 ₾, costs 40 ₾, fee 5%, bought 2026-12-20, sell by 2027-02-01; break-even **1,125.27 ₾**; the product's first own price 2026-12-04.

0. **Day 0**: he buys at the cheapest shop; the daily cheapest is 1,049 ₾ (that shop) from 12-20 to 12-27. Line = min(1,125.27, 1,049) = 1,049. No `breakEven` alert, no "below your break-even" fact, and the purchase is not ordered up for it, although 1,049 is below the break-even.
1. Then 1,029 ₾, then 999 ₾ on 2027-01-10: on 01-10 "Falling: 1,049 → 999 ₾ in 14 days" (−4.8%), lowest since bought, below the line, **22 days left**, order first among those not past the day. One `breakEven` alert; a second run of the day gives none; 1,060 ₾ on 01-11 and 999 ₾ on 01-12 give a second one. A purchase at 1,049 ₾ when the daily cheapest of `bought_at` was 1,029 ₾ elsewhere: 1,040 ₾ gives no alert (line 1,029).
2. +3% exactly is rising, +2.9% steady.
3. A product first read on 2026-12-05, today 2026-12-10: `TooEarly`, judge on **2026-12-19**. 14 days but 2 looks: `TooEarly`.
4. On 2027-02-02 with 2 left: one `sellBy` alert, "2,138 ₾ tied up for 44 days"; none on 02-03; none when all pieces are sold; none for a plan.
5. Order: past day, below break-even, falling, fewest days left, as in 6.1.
6. Migration: `alerts.flip_id` is null on all old rows; deleting a flip keeps its alerts with null.

## 7. CHANCES: new chances that fit my choices

**Story.** "Tell me when something new fits my money and my kinds, before the shop corrects the price."

### 7.1 What he sees and chooses

On the Budget page: `[Tell me when a new one fits these choices]`, a switch, off by default. Beside it two lists: "At most [1 | 3 | 5] a day" (3) and "Smallest left-over [10 | 30 | 50 | 100 ₾]" (30). The choices of the budget (money, risk, kinds, large things) are the criteria: there is nothing else to set.

### 7.2 Rules

- Checked after the job `ShopVerdicts` (after each round of reading), not more than once an hour.
- **A chance** is a line that would pass Spend my budget alone (4.2 to 4.4, with its risk, kinds, large things, a price within the money, and one piece within the kind and shop limits, without the first-line exception of 4.4, so a chance never names a good that the Budget page then refuses) with a left-over of at least the chosen amount, and **is new**: the price period of the item to buy began after the last check, or the reference shop's item was first seen after the last check. So switching on does not tell all 475 ideas of today.
- One message per item in 14 days. The largest left-over first; above the limit of a day the rest is counted in the brief ("4 more chances today").
- Text: "New within 2,000 ₾: <title>, 500 ₾ at Megasmart. <Shop> asks 640 ₾. Left over 98 ₾ after your costs and fee if it sells for 640 ₾. A buyer can buy at Megasmart too. We see prices and stock, not sales." With costs not set: "… left over 140 ₾ before costs (no costs set)."

### 7.3 API and database

- `PUT /shops/settings`: `Chances(On, MostADay, SmallestLeftGel, CheckedAt, OnSince)` in the jsonb of `ShopSettings`. `CheckedAt` and `OnSince` are written by the server only. A check looks 2 hours behind the last one (a price is stamped when its page is fetched and judged after the whole site is read), never before `OnSince`; the 14 days on `alerts` keep it from telling twice.
- Alerts of kind `ShopPrice`, code `chance`, `shop_item_id` set. No new table: the 14 days are checked on `alerts`.

### 7.4 Tests (`ChanceAlertTests`, with the database)

Choices: 2,000 ₾, Normal, large no, smallest 30 ₾, at most 3 a day, costs 10 ₾ fixed, fee 5%.

1. A monitor whose price at Megasmart begins today at 500 ₾, another shop 640 ₾: one alert, left over **98 ₾**, the text of 7.2.
2. The same check again: no alert. The same item 13 days later with a new price period: none; 15 days later: one.
3. Five new chances with left-overs 300, 200, 150, 98, 40 ₾: 3 alerts (300, 200, 150); the brief counts 2 more.
4. Left-over 25 ₾: none. Price 2,100 ₾: none. A large fridge with large no: none. A `Copy`, a jewellery kind, a shop with `evidence: false`: none.
5. Switching on with 475 existing ideas: no alert until one is new.
5a. A new monitor at 1,200 ₾ at Megasmart, another shop 1,450 ₾ (left over 167.50 ₾): with 40% in one kind and 50% in one shop, none (1,210 > 800); with both at 100%, one.
6. Switch off: no alert.

## 8. BRIEF: the money brief

**Story.** "One short answer in the morning: what changed that can make or lose money."

### 8.1 What he sees

A Home block "Money brief" (code `brief`; hidden at first, as all new blocks in 0.8) and the page `/brief`. A message once a day or once a week, chosen in Settings, Alerts: **Off**, **Every morning** (default), **Monday morning**. The message has the first line of each part; the alert in the app links to `/brief`. The Telegram text has no link, since the app listens on 127.0.0.1 only and such a link would open nothing on a phone.

```
Money brief, Friday 18 December                        Since Thursday. We see prices and stock, not sales.
New chances within 2,000 ₾ (2)     Monitor …, 500 ₾ at Megasmart, 98 ₾ left over · …        [Spend my budget]
What you hold (1)                  iPhone 15 128GB: shops now 999 ₾, below your break-even 1,125.27 ₾ and the 1,049 ₾ of the day you bought
Niches (1)                         LEGO Technic: "Other shops ask more" is met since today
Your list (1)                      Coca-Cola 2 l fell to 3.20 ₾ at 2 Nabiji
Can be judged from today           Own "usual price" for goods read since 4 December
Sites that stopped (1)             alta.ge refused since yesterday                             [Settings, Sites]
Season                             Child's jackets: the country average is highest in December, lowest in August (17% lower)
```

### 8.2 Rules

| Part | From | At most |
|---|---|---|
| New chances | `CHANCES` lines new since the last brief, also when the switch is off; largest left-over first | 5, and "N more" |
| What you hold | `HOLD`: below break-even, past the day, falling | 10 |
| Niches | niches that met or lost a sign, or moved between Begin, Watch and Early, against the last stored brief | 5 |
| Your list | alerts of My list (`fall`, `look`, `month`) since the last brief | 5 |
| Can be judged from today | fixed days that fall in the period: own usual price `judgeFrom` (2026-12-18), stock falls `earlyFrom` of sign N (2026-12-19), the first full look at pricechek pages (`LookedAllOn`), and the `From` of niche signs that falls today | all |
| Sites that stopped | sources whose `trouble_since` is in the period | count, and the first 3 names |
| Season | one line: a clear Geostat season whose lowest month is this or next month ("buy now"), else the one at its highest now | 1 |

- **Period**: since the last brief (day) or the last 7 days (week).
- Empty: no message, and the block says "Nothing changed that touches your money since 17 December."
- Built by the first run of the worker after 08:00 Tbilisi time, stored, and shown the same all day. A second request of the day reads the stored one. A request before 08:00 is built and shown but not stored. A week compares with the week brief of 7 days before.
- The brief only puts together what other pages say, with the same words. It adds no judgement of its own.

### 8.3 API and database

| Request | Answer |
|---|---|
| `GET /brief?period=day|week` | `BriefDto(Day, Since, Chances[], MoreChances, Holdings[], Niches[], List[], JudgedToday[], Stopped, StoppedNames[], Season)`; builds it when none is stored for today |
| `PUT /shops/settings` | `Brief: Off|Day|Week` |

**Database**: table `briefs`: `day date`, `period text` (`Day`, `Week`), `made_at timestamptz`, `content jsonb`; key (`day`, `period`). Kept 60 days. It is also the memory of what niches looked like, which 0.8 does not keep (TECHNICAL_SHOPS 25.6).

### 8.4 Tests (`BriefTests`, with the database)

1. On 2026-12-18 with: 2 new chances, 1 purchase below break-even, 1 niche whose `OtherShops` is met since the last brief, 1 My list fall, 1 source with `trouble_since` 12-17, Geostat seasons of the sample: each part has exactly its line, and "Can be judged from today" names the own usual price.
2. On 2026-12-19 the same part names stock falls.
3. Built once: a second `GET` the same day gives the same `made_at`.
4. A day with nothing: no alert, the empty sentence with the day of the last brief.
5. Week: on a Monday, the period is the last 7 days; not sent on other days.
6. Off: no alert, the page still works.
7. 7 chances: 5 shown, "2 more".

## 9. Tables: one migration `Version09`

After `20261204204734_AllShops`. Only additions. Read the warning about `dotnet-ef` in TECHNICAL.md, section 11, before making it.

| Table | Change |
|---|---|
| `alerts` | `flip_id int null` → `flips`, on delete set null, with an index |
| `briefs`, new | `day date`, `period text`, `made_at timestamptz`, `content jsonb`; key (`day`, `period`) |
| `settings` (jsonb, no migration) | `ShopSettings.Niches`: `MostPieces` = 2, `MostKindPct` = 40, `MostShopPct` = 50, `SellAt` = null. `ShopSettings`: `Chances` (off, 3, 30 ₾), `Brief` = `Day`. Old JSON reads with these defaults |
| `flips.evidence` (jsonb, no migration) | `ResellEvidence` + `Mix`, `Exit`, both optional |

- `analytics` views: the column lists stay.
- Test on a copy of a filled 0.8 database (`ShopMigrationTests`): all old tables have the same content after `Up`; `Down` drops `briefs` and `alerts.flip_id` and leaves the rest as it was.
- The running `ge_deals` is not touched by this work. The upgrade is decided by the owner, as before.

## 10. Endpoints and DTOs

All below `/api`. Wrong input gives 400 with the field. `web/src/api/types.ts` is written with the DTOs (`ContractTests`).

| Request | Feature |
|---|---|
| `GET /resell/budget`, `POST /resell/budget/plans`, `DELETE /resell/budget/plans/{mix}` | `BUDGET` |
| `PUT /resell/niches/choices` (more fields) | `BUDGET` |
| `GET /resell/secondhand/{productId}`; `SecondHand` in `ResellIdeaDto`, `BudgetLineDto`, `FlipDto`; a `Used` choice in `POST /resell/calculate` | `SELLPRICE` |
| `GET /flips` + `Hold`, `AskGel`, `AskLeftOverGel` | `HOLD`, `SELLPRICE` |
| `PUT /shops/settings` + `Chances`, `Brief` | `CHANCES`, `BRIEF` |
| `GET /brief?period` | `BRIEF` |

## 11. The work

Three parts, one after the other. Test first, small steps. At the end of each part: its tests, then a review of the own changes. What was built differently goes into TECHNICAL_SHOPS.md as section 27.

### Part 1: backend

1. `Sure` from `NicheFinder` to `ShopRow`, used by both (the tests of NicheFinder must stay green).
2. `SecondHandPrices` in `Valuation/Shops`, on `UsedGoods` (pool of `Ad` only, shop-used line of `Used`, memory rule with ГБ, гб and ТБ, colour words left out), with the tests of 5.5. **Then, before any surface of `SELLPRICE` is built**: count the phone, tablet and watch models that get `Known` with this rule on a lab copy (or a test over GET answers of port 5080), and write the number and the models into TECHNICAL_SHOPS 27. With 0 models, the surfaces of 5.3 are built only as the shop-used line and "We cannot say", and Careful sells for the reference less negotiation.
3. `BudgetMix` (pure: candidates in, mix out) and `BudgetService` on `ResellIdeas.FindAsync`, `ResaleMath`, the cost profiles. Tests of 4.9.
4. `FlipHold` and the two messages; migration `Version09`.
5. Chances after `ShopVerdicts`; `BriefBuilder` and its job. Tests of 7.4 and 8.4.
6. DTOs, `types.ts`, the mock data only as far as `tsc` needs it.

### Part 2: web app

1. `/resell/budget` as first tab, with the choices of Niches moved into one shared component (no second set of pickers).
2. The second-hand line in Ideas, the calculator choice, "Price to ask" and the facts of `HOLD` on My plans and purchases.
3. Settings, Alerts: the brief; the chances switch on Budget; the Home block `brief` and `/brief`.
4. Texts in `en.ts`, English only. Mock data for every state and every empty state. By eye: 360, 768 and 1280 px, light and dark, keyboard only.

### Part 3: a look at real data without writing it

Only GET requests to port 5080 and a lab copy, never `ge_deals`: compare the budget of 2,000 ₾ with the ideas of the same day by hand, and count the second-hand models again as in Part 1, step 2, now through the finished pages. 0 is a possible answer; then the page says "We cannot say" everywhere, which is honest.

Expected from the 0.8 data (counted in the review of BUDGET on 2026-12-06 through GET `/api/resell/ideas` and `/api/shops/products/{id}`, not counted again here): of 540 current ideas, 359 have neither a barcode nor a maker code on the product, so they can never pass Careful; at most 181 could, and whether both shop items carry the code themselves is unverified. So the default Careful may place little or nothing at first; the page then says so with "With Normal: N more". Count it again in Part 3 with the finished budget.

### Environment for all

- One heavy thing at a time (about 2 GB free memory). If a run is killed for lack of memory, say so; do not retry in a loop.
- Backend, from the project folder: `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1; dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<name>` (about 25 minutes). While working: one test project with `--filter`. Delete `.artifacts/<name>` afterwards.
- Web, in `web/`: `npx vitest run <files>` while working, then `npm test`, `npm run lint`, `npx tsc -b`, one after the other.
- The app on port 5080: GET only. Never stop, restart or rebuild it, never run `scripts/start.ps1` or `scripts/stop.ps1`, never write to `ge_deals`. No site on the internet is asked. No commit. Never print what is in `.secrets`.
- No new packages.

## 12. Acceptance: what a person can try

1. Budget, 2,000 ₾, 60 days, Careful: each line says what, where, how many, what it must bring and from whom, the break-even, what is left over, for and against, and the day. No line puts more than 40% into one kind (unless only one kind is chosen, or it is the first piece of the first line) or 50% into one shop. The money not placed is named with its reason, and a good held back by a limit is named with the button that lifts it.
2. Set costs (10 ₾ transport, 5% fee): every number becomes smaller, and "No costs set yet" is gone.
3. Change to Normal: lines may come; never a `Copy`, jewellery, medicine or food that does not keep.
4. 50 ₾: "Nothing to buy within 50 ₾", with the next amount that would place something.
5. Save all as plans: they are in My plans and purchases, in no sum; Undo removes them.
6. An idea of a model that Part 1, step 2 counted: "Private ads ask … (middle half of N ads at yarmarka.ge)" and the shop-used line apart. A fridge: "We cannot say what it sells for second-hand."
7. A purchase: "Price to ask" with what is left after the fee, or "We cannot say what to ask".
8. A purchase before 18 December: "Direction: too early to say, judge on 18 December" (or 19).
9. Switch on chances: no flood of old ideas; at most 3 messages a day.
10. Home, show "Money brief": the parts of 8.1 or the empty sentence with a day. The word "profit" is nowhere except on sold purchases.

## 13. Not built, and why

| Idea | Reason |
|---|---|
| A forecast of the selling price or of how fast it sells | We see no sales. Sign A has no source before D2 |
| Used goods as purchases in the budget | Used goods are never an idea (0.8); board prices spread too widely to buy on them (section 3) |
| A nightly budget table | The ideas are already narrowed by `finds.gap_gel`; one request took 0.27 s |
| Market-wide radar, learning from results, seasonal buy list, model watch, unlock sources, bulk | Section 3 |
| Board fees as known numbers | Not verified for any board. He types them in Costs |

## 14. Risks and open points

- **Wrong joins.** A gap of 20 to 40% can be another variant. Careful keeps only barcode or maker-code joins and nothing over 40%; Normal and Open show the doubt.
- **One shop pair.** LEGO at Brickline against Kubiki is 30% of the ideas; the kind and shop limits keep it from taking the whole budget, but a careful mix today may still be mostly LEGO and appliances, because nothing else joins.
- **Ads are asked prices, from one board.** Yarmarka ads may be old, broken or false offers, and one seller may post twice. Shop-used prices are a level above them and never mixed in. The 12-price and 40% spread rules give no number rather than a low one, and the words say "asked".
- **Costs.** Until he sets them, every left-over is too high. The page says so on every view.
- **The brief can grow noisy** when more niches and sites change. The caps of 8.2 hold; change them only with real data after two weeks.
- **Nothing is proven on real data** until the owner upgrades and makes a first plan. Look at the budget, the second-hand prices and the brief after 18 December, and again in January.

## 15. Features

| Key | Feature | Section | Database |
|---|---|---|---|
| `BUDGET` | Spend my budget: the best mix to buy now and sell later, saved as plans | 4 | none (jsonb) |
| `SELLPRICE` | Second-hand price of phones, tablets and smart watches; careful selling price and price to ask | 5 | none |
| `HOLD` | Hold or sell: shop direction, used price, days left, break-even and sell-by messages | 6 | `alerts.flip_id` |
| `CHANCES` | A message when a new idea fits the saved budget choices, at most 3 a day | 7 | none (jsonb) |
| `BRIEF` | Daily or weekly money brief on Home and as a message | 8 | `briefs` |

## 16. What was built differently

All five features are built. The details, with the files and tests of each, are in [TECHNICAL_SHOPS.md, section 27](TECHNICAL_SHOPS.md#27-version-09). The changes that a user or the next developer should know:

| Plan | Built |
|---|---|
| One migration `Version09` (section 9) | Two: `20261205234402_Version09` (`alerts.flip_id` only) and `20261206030254_Brief` (table `briefs` only). Both only add |
| Careful takes `OtherShop` with a sure key, or `OwnHistory` (4.2) | As planned, and `OwnHistory` is also held to at most 40% apart |
| Order of the mix (4.4) | The most left over for each lari first, but lines more than 40% apart come after all others: the widest gaps are the most likely to be a stale price or another thing |
| Why money is not placed (4.4) | `Money`, `Kind`, `Shop` for a good that could not take one piece. A line that took pieces is named only when the money ran out for one more, as `MorePieces`, never as an idea that was left |
| Rows read (4.7) | Only goods whose cheapest price fits the money are read; with no line, the dearer ones are read too, for the next amount |
| `GET /resell/budget` | Values in the address count for this answer only; the page saves each choice with `PUT /resell/niches/choices`. `BudgetDto` also carries the choices, the boards with a cost of their own, the left-out products, the negotiation and `AnyIdea` |
| `BudgetLineDto.SecondHand` | Not added: the idea of the line carries `SecondHand` |
| Save (4.6) | A line that is already a plan of a mix of today, with the same pieces and price, is not saved twice; when nothing is new the answer is 200 with the earlier mix. Undo removes only the following that the save started |
| Same model for used prices (5.1) | Also: stainless and inox are model words, not colours; the brand is left out of the used title; the memory rule holds for shop-used ones too |
| Ads far above the new price (not in the plan) | When even the lower quarter of the ads asks more than twice the cheapest current new price, the answer is `NotComparable`. Phone cases are of the kind phones in shops, and a 45 ₾ case got a "second-hand price" of 2,802.50 ₾ without this check |
| `FlipDto` (5.4) | Also `CarefulLeftOverGel`, so that the page never works out money itself |
| `FlipHoldDto(ShopNow, …)` (6.4) | `ShopNow` stays on `FlipDto`; added `BoughtDayPrice`, `Line`, `BelowLine`. "Shops now" counts only shops with `evidence` and without `private_use` |
| Judge on (6.2) | With 14 days but fewer than 3 looks: "too early to say, shops of it were read too seldom", without a day. A purchase without a product of shops shows no direction |
| Chance message (7.2) | The name of the good on the first line, as in all shop messages, so the app links it. With Careful the price names its cut ("5% less") |
| Brief (8.3) | `BriefDto` also has `Period`, `MadeAt`, `Money`, `Empty`; the parts are structured and the web app writes the sentences with the words of the other pages. Niches are compared with the memory in the last brief of the same period, so the first brief has no niche lines |
| Brief before 08:00 (8.2) | Built and shown, not stored. Two requests at once: the second reads the first |

**Count on real data (section 11, Part 1, step 2).** Done on 2026-12-06 with GET requests to the running 0.8 and the rule ported to a script, before the check "twice the new price" was changed: 12 products, 7 models, all iPhones, would get a second-hand price. No tablet and no watch. No record that it was counted again through the finished pages (Part 3): [TECHNICAL_SHOPS.md, 27.2](TECHNICAL_SHOPS.md#272-sellprice-second-hand-price).

**Not done, as far as the records show**: Part 3 (the look at real data through the finished pages), and the test of the migrations on a copy of a filled 0.8 database (`ShopMigrationTests` runs them on a made-up one). The speed of the budget at 500,000 goods is in `ShopSpeedTests`, which is started by hand and was not run for 0.9.
