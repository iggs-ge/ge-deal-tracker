# Version 0.8: buy now and sell later, track anything, choose instead of typing

> Plan of 2026-12-04. All three parts are built in the code; nothing is installed in the running app yet. Where the screens were built differently, this text was corrected. It decides for 0.8. [PRODUCT_SHOPS.md](PRODUCT_SHOPS.md) and [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md) stay true for everything that is not named here.
> It goes on with [PLAN_MARKET.md](PLAN_MARKET.md). Where the two differ, that one decides.
> Sites: [research/shops.md](research/shops.md). Prices in the sketches show the form. Numbers called "measured" were read from the running app on 2026-12-04.

## 1. In short

Six things, in this order of weight:

1. **Bugs first.** Wrong sizes, wrong kinds, a search that opens the wrong thing. Ideas built on wrong prices would cost the customer money.
2. **Buy to resell** (A): a page that finds, a calculator that plans, the existing purchases that follow.
3. **Track this price** (B): one click, no goal needed, and it is really read again.
4. **One field that suggests** (C), everywhere words are typed.
5. **Saved searches, own blocks on Home, remembered order, a better dark mode** (D).
6. **Four new sources** (E): Geostat, Breezy, Babyhouse, Alta.

The menu stays: Home, Shops, Second-hand, My list, Settings.

**What day one can and cannot do.** Our price history of shops began on 2026-12-04. On day one the evidence is mostly "it was more expensive before", seen by pricechek.ge (66 goods). "Another shop asks more now" is empty on the first evening: of the 70 products that we know at several shops, only one differs by 10 ₾ or more, and by 3% only. It fills during the first 5 days, when the app reads the pages of those 66 goods, which show every shop (4.2). How many of them another shop really sells for more, nobody knows yet. Our own history takes part from about day 14. The app says this on the screen, not only here.

**Words.** "Difference" is the gap between two prices that somebody asked. "Left over" is what stays if a sale happens at a price the customer typed. "Profit" is used only after a sale.

## 2. What was checked before planning

| Claim of the analysis | Result |
|---|---|
| Enter in search opens wrong things | True. "samsung tv" opens a phone case, "iphone 15" a screen protector, "fan" a mainboard, "jaket" a book; "tv" and "laptop" open empty kinds |
| A pasted link is not understood | True. A link stored by us opens "Dresses and skirts" with 0 prices; more than 200 characters gives 400 |
| Wrong sizes, 64 brands in several spellings, Dressup shoes in "other", Domino cut in silence, a failed job waits until tomorrow | True, details in section 3 |
| Nearly everything says "Too early" | True. 5,235 of 5,338 items. 82% of price periods are reduced prices, and our usual price leaves those out until day 31 |
| Seasons can be computed from Geostat | True. I computed them from the official file: 16 years, 267 goods (section 4.5) |
| Geostat may be used | True. Its terms allow any use, also commercial, when Geostat is named as the source |
| **Lists and Home are slow (0.4–0.7 s), build a cache** | **Not true, left out.** Measured 79–114 ms, search 15 ms |
| **Old prices of shops help to find goods to resell** | **Left out as evidence.** They are words of the seller. They are shown, and never counted |

## 3. Bugs, most harmful first (part 1 of the work)

Each one gets a failing test first. "Once" marks what also needs one recalculation of stored goods (3.1).

1. **Sizes** (`ShopSize`). Once.
   - An amount below 1 with g or ml means kg or l ("0.250გ" = 250 g).
   - 100 or more l or kg for a kind that is sold in l or kg means ml or g ("750 l" wine = 750 ml).
   - A kind in which nobody says how much is in it gets no litre or kilo size (an LED lamp "750L"). Food, household, perfume, fitness, building materials and "other" keep theirs, also when the kind has no unit to compare: a toothpaste of 100 ml is still not one of 75 ml. 100 l or kg and more in one of them, without a unit to compare, is no size.
   - "10ც\*2გრ" is 10 × 2 g = 20 g.
   - A unit price of more than 20 times the middle of its kind sets `CheckSize`.
   - Cheese and sausage with 1 kg or more and below 4 ₾/kg: the price is probably for 100 g. No unit price, `CheckSize`. This is a conclusion from the numbers (a 3.5 kg sausage for 2.60 ₾), no site says it. So we hide and do not convert.
2. **Enter in search.** It opens only what is highlighted or what is exactly the name. Otherwise it opens the result list (5.2).
3. **Kinds.** Once.
   - The kind of the list is the fallback for "other" (`ShopReader.StoreAsync` passes `list.Kind`).
   - Each source has its groups, each with everything below it. Biblusi: `presents`, `kids`, `books`, `new-year`. Europroduct and Zgapari: `food`, `household`. Topsport: `fashion`, `sport`, `kids`, `textiles`. Dressup: `fashion`, `sport`, `kids`, and in its lists that are not of `fashion` (New Year, toys, home) also `new-year` and `home-garden`. So a shoe "TH PLATE" in the list of shoes is no dish, and a candle holder in the New Year list stays one.
   - The kind of a list and everything below it is always inside. A kind that the category of the site gives is never dropped. Only a kind found by words of the **title** outside of the groups is dropped, then the best one inside is used, else the kind of the list.
   - Two Georgian letters that share one Latin letter (ჭ/ჩ, პ/ფ, თ/ტ, ქ/კ, ც/წ) are not equal when the title and the mark are both Georgian. Books became snacks this way.
4. **`CheckSize` is too strict and hides real good prices.** The limit "below 25% of the middle" becomes: below 8% of the middle, or a suspicious size of point 1. Equal brand, size, price and shop count once in the middle. A marked item stays in My list and says "Check the size".
5. **Verdict for reduced goods.** Today: silence until day 31. New: from 14 days with 3 looks, also for goods that are always on sale: `LowestSeen`, "Lowest price we have seen: 10% below the reduced price it had for 16 days". It does not say "Good price". Goods that are not on sale get their usual price as before.
6. **`CheckFirst` without a way out.** It is lifted by itself when barcode or maker code are equal and the earlier price of the shop is within 10% of the other shop. At pricechek.ge also when the page of the product was read and the price is at least 60% of the next shop there (iPlus 1,049 ₾, the others 1,199 ₾, before 1,999 ₾): then only the fall was large, and it is the same thing. Lifted does not mean "worth buying": it is an idea only when the others ask enough more (4.2). And the customer can answer: "I looked, it is right" or "It is something else" (4.2). An answer is true for that price. A new price asks again.
7. **A sale that has ended stays current for 7 days.** New: `GoneOn` = the day on which we know that the site does not offer it any more. Text: "Not in the offers any more since 9 December". It leaves lists and ideas at once, the history stays. Rules in 3.2: only whole rounds prove it.
8. **Lists cut in silence.** Domino New Year up to 30 pages. `Cut` is true whenever a list has more pages than we read, for every reader. The kind page says "We read the first 20 of 39 pages of this shop".
9. **Brands.** Once.
   - Filters, options and targets compare `ShopIdentity.Plain(brand)`. The spelling shown is the most frequent one.
   - Pairs written in Georgian sounds go into `shop-brands.json`: Soflis/Soplis Nobati, Belakt/Belakti, Nistimo/Nostimo, Premfish/Prem Pishi, Jacobs/Iakobsi, MacCoffee/Mak Kope. "Jacobs Monarch" stays what it is: the name of one coffee of Jacobs, and no brand of its own to join.
   - Europroduct and Zgapari: the part of the title in slashes or quotes is the brand, when the same brand is known from another source.
   - Own site and ekalata of the **same shop**, with the same kind, size and plain words, are one product (today 21 and 3405, the same milk for 4.95 ₾).
   - A maker name after "for" or "compatible with" is no brand.
   - No `NameKey` when only words of the kind and "1 piece" remain (toothbrushes 185 and 229).
10. **Daily jobs repeat.** The day is marked done after success. After a failure the job waits 1 hour, at most 3 times a day. A refused site is never repeated: that is the rule of `SiteClient` and stays.
11. **Biblusi page 24.** One broken card does not lose the page. The message says how many cards were readable.
12. **Maker codes as barcodes.** Once. A maker code is a barcode only with 12 or 13 digits and a right check digit (7 wrong ones today).
13. **Web**: the theme is set before the first paint; dialogs opened from an empty state are left-aligned and the focus starts in the first field (7.4).

### 3.1 One recalculation after the upgrade

`ShopRepair` runs once, when `settings.shops_repaired` is false, inside the advisory lock of the ingestor. It never changes a price, a day or a period.

**It repairs by named rules and works nothing out from zero.** Most kinds, and many brands and sizes, came from a field of the site that was never stored (`draft.SiteKind`). From the title alone about every fifth item would get another kind, for example bread and washing powder of ekalata "other" (checked on every eighth product: 138 of 632). So everything stays as stored, except:

| What | Changed only when | To |
|---|---|---|
| Kind | it is `other`, and `shop_lists.kind_code` of its `list_key` has one | the kind of the list |
| | it is outside of the groups of its source (point 3), and `sites` of this kind in shop-kinds.json does not name the source | the best kind inside of the groups by the title, else the kind of the list, else `other` |
| Size | the title has one of the forms of point 1 | the size by the new rule. A size from a field of the site stays |
| Brand | it is "no brand" or a word of its own kind ("Rdze"), or has quotation marks | nothing, or the clean name |
| | it is empty, and the title names a known brand by the new rules of point 9 | this brand |
| | it stands only after "for" or "compatible with" | nothing |
| Barcode | it has 8 digits and is the maker code | nothing |

The unit price, the keys and the facts of the product are then worked out again from these facts. Everything else waits for the next reading, which knows the category of the site and stores it in `site_kind`. A kind chosen by the customer stays.

Products that are now one are joined: items, targets and purchases move to the older one; two targets for the same product become one, and the older one stays. The repair never splits a product: what was joined wrongly (toothbrushes 185 and 229) parts at the next reading, as the ingestor does it today. It writes one line to the log with counts. A second start does nothing. Tests: prices and periods before and after are equal, row by row; an ekalata item whose kind, brand and size came from fields of the site is unchanged; a Dressup item of the New Year list 30328 with the kind `christmas-lights` and one with `decor` are unchanged, as are a hat and a towel of Topsport; one item for each line of the table.

### 3.2 When a thing is gone

A list that is not read completely proves nothing, a round of several days can miss a thing that moved to another page, and a thing can stand in two lists. So:

- A round is **whole** when every page from the first to the last was read. Not whole: a page was left out, the list is `Cut`, a page answered 404, a card could not be read (it can be any of the things we know), a page had no goods although the page before or the last round said that there is one, or the round brought no goods at all. A page that failed and worked at the second try is no gap.
- Each list keeps three times: `round_began_at` (when page 1 of this round was asked; null as soon as the round has a gap), `whole_began_at` (start of the last whole round, null after one with a gap) and `proof_began_at`. At the end of a whole round: `proof_began_at` = `round_began_at` when the round began and ended on the same day, else the old `whole_began_at`, so that a long list needs **two whole rounds one after the other**. Null stays null.
- A thing that is in the list without a price of today (its offer begins later) is not gone: `seen_at` moves, `seen_on` and the price do not. So it still becomes an old price after 7 days.
- An item is gone when `seen_at` is before the earliest `proof_began_at` of **all** lists that we read of its source, and its `list_key` is one of them. One list without a proof: nothing of this source is gone. Pages of single products are no lists here.
- `c/discounts` of pricechek.ge has `Partial: true` in the connector, because it shows only the best 8 of each group. It never proves anything. Nor do Topsport, Alta and the long lists of Dressup, which are cut.
- **Every new look clears `GoneOn`**, also the look at the page of the product.
- The page of a product on pricechek.ge names every shop that has it. A shop that is missing there now is gone at once, when all its rows could be read.

Tests: one day and whole: gone; a page left out: not; a round of 3 days: gone only after the second whole one; an item in two lists that left one of them: not gone; an item that comes back is current again, with its old history; a list with nothing in it: not gone.

## 4. A: Buy to resell

**Story.** "I have 2,000 ₾. Show me what I can buy now and probably sell for more. Tell me what it must bring, why you think so, and what could go wrong. When I have bought it, do not let me forget it."

### 4.1 Where it is

Page `/resell`, "Buy to resell". Links: a button on Shops and on My purchases, a block on Home, and a line on the product page. Tabs: **Ideas**, **My purchases** (the existing `/flips`, with the same address, now titled "My plans and purchases"), **When to buy**, **Costs** (was a tab of `/flips` before).

### 4.2 Ideas

```
Buy to resell                                   [Ideas] [My plans and purchases] [When to buy]
These are differences between prices, not profit. You must find the buyer.
Money I have [ 2,000 ₾ ]  What [ All kinds v ]  Difference at least [ 10 ₾ and 10% ]  Why [ All v ]
Sort: largest difference | largest % | least money                              Save this search

Other shops ask more now (1)            We have looked at 14 of 132 goods in all their shops. The rest by about 14 December.
  Dreame Styler AirStyle Pro HI          1,049 ₾ at iPlus, read on pricechek.ge today
  MiStore asks 1,199 ₾ now, 4 others the same or more.   Difference 150 ₾ (13%)
  You must sell for at least 1,104.22 ₾ (your fee: 5%)                         [Plan] [Track]

It was more expensive before (66)
  Midea MSEF1-18HRN8 air conditioner     1,269 ₾, read on pricechek.ge today
  pricechek.ge saw it for 2,099 ₾ before. Difference 830 ₾ (40%)
  Against it: no other shop known · a buyer can also buy at the sale price     [Plan] [Track]

Look at these first (66): the fall is so large that it may be another thing      [Show]
  ...                                    [I looked, it is right] [It is something else]
```

**Which goods.** Current (seen in 7 days and not gone), in stock or not said, no `CheckSize`, not left out, not "used", no hidden word, a shop that may be used for this (not `PrivateUse`), price ≤ money. Foods that do not keep are left out (`keeps` in shop-kinds.json exists). (Butter President, 5.99 ₾ at 2 Nabiji and 11.40 ₾ at Zgapari, is a real difference of today and no idea: it does not keep.)

**How large.** All three must hold:

1. The difference is at least `SmallestDifferenceGel` (10 ₾).
2. It is at least `GoodPricePct` (10%) of the reference.
3. The reference is above the break-even of one piece (4.3), with the costs and the fee that the customer has set for the category. Nothing set: costs 0, and the page says "No costs set yet".

Product 777 of today is the test: Nike jacket, 444 ₾ at Topsport and 459 ₾ at Dressup. 15 ₾ are only 3%, and with a fee of 5% the break-even is 467.37 ₾, above the 459 ₾ that the other shop asks. It is no idea.

**Evidence, strongest first.** One idea shows its strongest reason as the main line and the others below it.

| Code | Rule | Words |
|---|---|---|
| `OtherShop` | **`ShopRow.Resell()` and `ResellState()`, which exist** ("To resell" on the product page), with "How large" on top. They take one price for each shop, only prices for the same measure, and no private-use shops. The price to buy at is the cheapest, the reference the next one. So the page and Ideas say the same difference | "MiStore asks 1,199 ₾ now" |
| `OwnHistory` | Our usual price, or a price that stood at least 14 days with 3 looks in the last 90 days and was not reduced (`Reduced`, see 6.3). Reference = the lower of them | "It cost 1,399 ₾ here from 4 to 20 December" |
| `SeenBefore` | Earlier price of pricechek.ge | "pricechek.ge saw it for 2,099 ₾ before" |
| `Used` | Breezy has the same model, used, with a price. For new goods it is only a line, never the reference | "Used ones with a warranty cost 1,650 ₾ at Breezy" |
| `Season` | Section 4.5. Only a line | "Winter shoes: in August the country average is 16% below November" |
| `ShopSays` | Crossed-out price. Grey, **never counted** | "The shop says it was 2,599 ₾" |

`difference = reference − price`. The strongest reason that passes "How large" is the reference. The default order puts `OtherShop` and `OwnHistory` before `SeenBefore`, and sorts by the difference inside of a group.

**What other shops ask is the limit.** Nobody pays 1,999 ₾ to a reseller when a shop asks 1,100 ₾. So the reference of **every** reason is at most the lowest price of the other shops (same measure, not doubtful, not sold out, no private-use shop). "How large" is tested with this reference. If it fails, the good is no idea, and the old price is only a line on its page.

- With a current price of another shop, `OtherShop` therefore decides alone: if it fails, no old price can save the idea.
- As a limit, a price counts for 21 days after its last look, not only 7, because such pages are read again after 14 days. Otherwise a disproved idea would come back after a week. A price older than 7 days can only take an idea away or make it smaller, never be its reason. It ends earlier when it is gone, or when a later look at the same page does not show this shop.
- `ResellState` = `Question` (a cheaper shop is still doubtful): no idea by any reason. The good stands in "Look at these first" until it is clear.

Tests with the sample (iPlus 1,049 ₾, seen before for 1,999 ₾): the others from 1,199 ₾ give 150 ₾ (13%). From 1,100 ₾ (51 ₾, 4.6%) or 1,049 ₾: no idea, also 10 days after the look, and also when "Check it first" was lifted or answered. The same with `OwnHistory` of 1,399 ₾ in place of the earlier price.

**Where `OtherShop` comes from.** The list of pricechek.ge names one shop for each product. The page of a product has the price of every shop, and `PricechekConnector` can read it already (`ListOf`, `ReadProduct`, until now only for tracked goods). In the stored sample 5 other shops ask 1,199 ₾ and more where iPlus asks 1,049 ₾. So the app reads the pages of the goods with a large fall by itself, first the 66 `SeenBefore` ideas, then the 66 that must be looked at first (the other shops can answer that question, section 3, point 6):

- Of the 20 pages a day: 1 for the list, up to 4 for tracked goods (6.3), **up to 14 for ideas**, 1 stays free. No limit is raised.
- Order: goods with an `OtherShop` idea whose page was read 5 days ago, so that this price stays current. Then those that were never looked at, the largest difference first. Then all others, 14 days after their last look. So the 66 ideas need 5 days and all 132 goods about 10.
- Only goods whose earlier price passes the first two rules of "How large", **before** the limit by other shops. So a good that was disproved is looked at again after 14 days. A page that fails waits for the next day. A refusal stops the source as always.
- The page says how many it has looked at. A good that no other shop sells says "No other shop known", and that is an answer too. The group "more expensive before" gets smaller while the app looks: what other shops sell for nearly the same leaves it.

**Alta, read by itself and on pricechek.ge.** A product of pricechek.ge has only the key `pricechek:<number>`, no maker code and no name key, so nothing would join by itself. But its page names the address in each shop, and the address at Alta ends with the number of Alta: `…-ams01a-p49161`. In the sample of Alta, all 6 routes end with `-p<id>`. Rule: the item of pricechek.ge keeps `shop_ref` = `alta:49161`. When Alta item 49161 is stored, it goes to the product of that item first, before any other key. They are then one product and one shop, and the price of Alta itself wins (`OnePerShop`). But only the item of pricechek.ge has the earlier price and the question "Check it first". So **as long as both prices are equal**, its earlier price, its question and the answer of the customer also count for the item of Alta, in verdicts and in ideas. With different prices they do not count until pricechek.ge shows the new price too. Tests: Alta 399 ₾ on both, before 829 ₾: the question stays after joining; Alta 1,269 ₾ on both, before 2,099 ₾: still the `SeenBefore` idea of 830 ₾; Alta itself 1,299 ₾ and pricechek.ge 1,269 ₾: no `SeenBefore`. Without such a page they stay two products, and nothing is joined by a model name in the title. The second one makes no false idea, because a crossed-out price of Alta alone is no evidence.

**LEGO.** Babyhouse brings the numbers, but no other shop that we read has LEGO today (0 titles). So LEGO gives no `OtherShop` idea until another source has it. Its use is tracking and, later, its own history.

**Against it** (short lines, at most three, all from facts): a sale that is still on ("a buyer can buy there too"); only one shop known; the price was seen N days ago; food has a best-before date; the size is not known; newer goods come out often (phones, laptops, TVs); "New goods lose the warranty of the shop unless you give the receipt"; costs not set.

**Empty states.** Nothing at all: "No idea for 50 ₾. 12 ideas cost up to 200 ₾." with a button that sets it. Own history: "We have read prices since 4 December. From about 18 December we can also compare with our own history." Never filled with weaker things.

Measured on 2026-12-04: pricechek.ge has 145 goods. 66 have a fall of at least 10 ₾ and 10% and no warning (76 without the 10%), 66 must be looked at first. None of the 66 is known at a second shop before its page is read. 70 products are known at more than one shop, and with the rules above not one of them is an idea.

### 4.3 The calculator and the plan

`[Plan]` opens one dialog. It is the existing `FlipDialog`, with more fields. No second system.

```
Plan: Dreame Styler AirStyle Pro HI
Pieces [ 2 ]   Price each [ 1,049 ₾ ] (iPlus, read on pricechek.ge today)
Costs for all  Transport [ 40 ₾ ]  + Add a cost      Selling fee [ 5 % ]
I hope to sell each for [        ]
   Choose: 1,199 ₾ MiStore asks now
I want to have sold it by [ 1 June 2027 ]
-------------------------------------------------------------
Money tied up          2,138 ₾ for 179 days
You must sell each for at least 1,125.27 ₾ to lose nothing
If you sell each for 1,150 ₾: 47 ₾ left over. This is your number, not a forecast.
Other shops now: from 1,199 ₾. iPlus still sells it for 1,049 ₾, less than you need.
                                        [Save as a plan]  [I bought it]
```

**Rules** (`ResaleMath`, pure, decimal):

- `tiedUp = pieces × priceEach + costs`
- `breakEven = tiedUp / pieces / (1 − fee)`, rounded **up** to 0.01. Fee from 0 to 50%.
- `leftOver = pieces × hoped × (1 − fee) − tiedUp`

Examples, both are tests. 2 × 1,049 + 40 = 2,138; 2,138 / 2 / 0.95 = 1,125.263…, so 1,125.27; with 1,150: 2 × 1,150 × 0.95 − 2,138 = 47. And 2 × 1,269 + 40 = 2,578; break-even 1,356.85; with 1,700: 652.

The hoped price starts **empty**. The choices are known facts with their source, and a choice is one click. An earlier price above what other shops ask now (the limit of 4.2) is no choice. Costs start with the cost profile of the category when the customer has set one. Otherwise the line says "No costs yet. Transport and fees make the break-even higher."

A cost profile (`CostItem`) has four forms. In the dialog, and for the break-even of one piece in "How large":

- `PercentOfSell` is the fee. `PercentOfBuy` is worked out in ₾ from pieces × price. `Fixed` is for one thing, so it is multiplied by the pieces. All are worked out again when pieces or price change, until the customer edits the line.
- `PerM2` is left out. Costs with a `SellSourceCode` are left out too, and the dialog names them: "Not counted: 25 ₾, only when you sell on mymarket.ge".
- Test: fixed 10 ₾, 2% of buying, 5% of selling, 2 × 1,049 ₾: costs 20 + 41.96 = 61.96 ₾, tied up 2,159.96 ₾, break-even 1,136.83 ₾.

### 4.4 My plans and purchases

```
Plans (1)      Midea air conditioner, 2 pieces    Now 1,269 ₾, the same as when you planned   [I bought it] [Remove]
To sell (2)    Dreame Styler, 1 of 2 left         Break-even 1,125.27 ₾ · cheapest in shops now 1,199 ₾ (MiStore, today)
               To sell by 1 March, 12 days left   Result so far: +23.50 ₾ (1 sold)   [I sold some]
               Puma jacket, 2 pieces              Shops ask less than your break-even: 219 ₾ against 241 ₾
Sold (4)       Result, all costs and fees taken off: +312 ₾ · 2 better than you hoped, 1 worse, 1 without a hope
```

- **I sold some**: pieces, money received for all of them, day, where. Several sales are possible. The purchase is "sold" when no piece is left.
- **There is one result, the existing `RealProfitGel`.** `FlipResults` gets this formula instead of "selling price − all costs": money received × (1 − fee) − `tiedUp` × pieces sold / pieces. It is null before the first sale, and after a part is sold it is the result of that part. There is no second field for it.
- **The summary.** Open = pieces are left, sold = none is left. Money in unsold items = `tiedUp` × pieces left / pieces. Real profit = the sum of all results, also of purchases that are sold in part. Days held and the accuracy of estimates count only what is completely sold.
- **A row without `sales` but with a selling price** (all of 0.7) is one sale of all its pieces, with its fee of 0. So old results do not change.
- **Editing.** When `sales` is empty, `PUT /flips` works as today. When it is not, the selling price, day and place in the input are ignored and `sales` decides. Fewer pieces than were sold give 400. The web app asks whether a purchase is open by `piecesLeft`, not by `soldAt` or `realProfitGel === null`.
- Example: 2 pieces for 2,538 ₾ in all, costs 40 ₾, fee 5%. One sold for 1,700 ₾: result 1,700 × 0.95 − 1,289 = 326 ₾, and 1,289 ₾ are still in unsold items. The second one for 1,700 ₾: result 652 ₾, nothing unsold. (The formula of today would say 822 ₾.)
- A result is shown as profit or loss only for sold pieces.
- The evidence at the time of buying is stored and shown later: "You bought because pricechek.ge saw 2,099 ₾". So the customer learns which reasons were good. With 5 or more sold purchases of one evidence kind: "Of 6 bought because another shop asked more, 4 brought more than they cost."
- A plan is never in a sum of money, in a result or in the accuracy of estimates.
- A bought product is tracked by itself (B), so that the price of the shops stays current. One switch in the dialog turns it off.

### 4.5 When to buy (season)

Geostat publishes for about 270 goods how the average price of the country changed from month to month, since 2011.

**Rule.** For each month the median of all years (at least 10). In logarithms, take off the mean of the 12 medians, so that inflation does not count. Add them up, from January to December. The highest month becomes 100. `season = high / low − 1`. Below 8%: "Hardly any season".

Computed on 2026-12-04 from the official file. Level of each month, 100 = highest:

| Goods | Jan … Dec | Lowest | Highest | Low to high |
|---|---|---|---|---|
| Woman's winter shoes | 93 86 84 85 86 86 84 82 82 100 100 98 | September | November | 23% |
| Child's jacket | 96 90 87 87 88 87 85 85 92 98 99 100 | August | December | 17% |
| Man's warm jacket | 96 92 89 88 88 88 88 88 89 99 100 99 | August | November | 14% |
| Air conditioner, refrigerator, TV, phone, washing machine, computer, tyre, ball | 97–100 | – | – | 1–3%: hardly any |

**Input for the test of the rule.** The stored sample of Geostat has only two years and can give no season (the rule needs 10), so it tests the reader of the file and nothing else. The rule takes the medians of the 12 months, change to the month before, 100 = no change. These were computed again from the official file (2011–2026), rounded to 0.1:

| Goods | Medians, Jan … Dec | Levels that must come out | Low to high |
|---|---|---|---|
| Man's winter shoes | 95.8 93.7 96.0 99.7 99.8 99.7 99.0 99.4 100.7 116.5 101.5 97.2 | 94 88 85 84 84 84 84 83 84 98 100 97 | 19.9%, lowest August |
| TV set | 99.5 100 100 98.8 98.8 99.2 99.3 99.5 99.4 99.9 100.1 98.6 | 99 99 100 99 99 99 98 98 98 99 100 99 | 1.6%: hardly any season |

The median itself and "at least 10 years" are tested with made-up years: 9 give nothing, 10 give a season.

```
When to buy                                         Average of the whole country, 2011–2026. Source: Geostat
It is December. Winter shoes and jackets are near their highest. They were lowest from February to September.
  Winter shoes   ▇▅▅▅▅▅▅▅▅▇▇▇   lowest in Aug–Sep, 18% below November     [See 412 prices]  [Remind me in August]
No season: TVs, phones, refrigerators, washing machines. A sale decides there, not the month.
New Year goods: no numbers yet. We follow more than 700 of them since 4 December and will show what happens after 14 January.
```

- Each of these goods is a card with 12 bars, the current month in blue, the numbers in a table below. **The bars begin at zero.** So a season of 10% looks as small as it is.
- It is an average of many different goods, and it describes the past. The page says both. It is never the only reason of an idea, and it never changes a verdict.
- It also corrects a wish: a seller who hopes that an air conditioner is dearer in summer sees "1–3%".
- Vegetables and fruit are computed but not shown here, because they do not keep.
- "Remind me" makes a target for that kind that tells once, on the first day of the month.
- `shop-kinds.json` gets `geostat: ["Man's winter shoes", …]` for the kinds that fit. A kind can have several names, then each one is a line of its own.
- The New Year page stays open until 31 January instead of 14, with the title "New Year leftovers" from 2 January. Fresh food for the table is in it only until 14 January, the old New Year.

## 5. C: One field that suggests

**Story.** "I do not know how the shop writes it. Help me."

### 5.1 The component

`Combobox` in `web/src/components/Combobox.tsx` is the list and its keys, in one place. It follows the ARIA pattern "combobox with list popup". Two fields stand on it: `SuggestField` for free text (search, names, places, costs) and `MultiPicker` in `forms.tsx` for a choice of known values (kinds, shops, brands, sizes).

```
[ jaket|                                  x ]
  Did you mean: jacket
  Kinds      Winter jackets        412 prices
             Men's jackets         180 prices
  Brands     Jack & Jones          24 prices
  Products   ...
  Second-hand   Search "jaket" in second-hand
  See all results for "jaket"
```

- **Keys**: down and up move, Enter takes what is highlighted, Escape closes and keeps the text, Tab leaves and keeps the text. Nothing is highlighted at the start, so Enter means "what I typed".
- **Touch**: rows of 44 px. The list never lies below the keyboard (`max-height` from `visualViewport`).
- **Screen reader**: `role=combobox`, `aria-expanded`, `aria-controls`, `aria-activedescendant`, groups with names, and a polite line "8 suggestions".
- **Empty field**: up to 8 recent values of this field (localStorage, with "Clear") and 4 examples that really have prices, taken from the data.
- **A field of known values** says when the text is none of them. For sizes and hidden words the list only helps: other text is as good (`examples`).
- **On focus** the list opens only when the field is empty. A filled field opens it on a click, an arrow key or a letter. Otherwise each dialog with filled fields would open with a list over it.
- Waits 150 ms after typing, the old answer stays visible, an answer that comes late is dropped.

### 5.2 Finding words

`GET /api/shops/suggest?q=&for=search|kind|brand|shop|name|size&kind=` gives at most 4 kinds, 3 brands, 6 products. It is quick because kinds, brands, shops and the words of product titles are in memory, built at the first question and again after each reading.

1. **Spellings**: English and Georgian, and Georgian in Latin letters (`SearchText.Spellings` exists).
2. **All words must fit.** Order: the kind fits exactly, all words in kind + brand, the product begins with the words, the rest. A word of an accessory ("case", "cover", "for") puts a product behind those without it, unless the customer typed it. So "samsung tv" and "iphone 15" are no longer a case.
3. **One wrong letter** (changed, missing, extra, or two swapped) for words with 4 letters or more, and two for 8 or more. Only when the typed word itself finds nothing. A correction that names a kind goes before another Georgian spelling that finds only products, and these only without the ending of the word ("jaket" is no book of "ჟაკ"): "mlik", "cofee", "jaket", "hoover" → "Did you mean …". A synonym list in shop-kinds.json gets "hoover", "remote control", "notebook".
4. **Kind + rest**: "boots 42" opens boots with size 42, "coca cola 2l" the kind with brand and size. What was understood is shown as filters that can be removed. **Only when there is such a price now.** On 4 December 2026 no shop has boots in 42 or Coca-Cola in 2 l, and then nothing is "understood" and Enter shows the list.
   **Enter without a highlight** (`firstAnswer`) opens a kind only when it was typed exactly, alone or with a brand or size, and has current prices. A brand alone opens a kind only when all its prices are in this one kind: "samsung" and "nike" give the list of results. It opens a product only when its name or title was typed exactly, and the product of a known link. Everything else is the list of results. So it never opens an empty kind, and on Home never something second-hand while shops have an answer or know a better spelling, and never a single offer that only has the words. The list of results says "Did you mean: milk" above everything else, as a link.
5. **A link**: the text starts with http. It is compared with the stored addresses (no query marks of advertising, no fragment). Known: the product opens. Not known: "We do not have this one. Save it with the button of the browser, or type its price." A link is **never opened** by the app. A link may have 2,000 characters, other text 200.
6. An empty kind says what is there: "No shop we read has laptops now. 12 used ones at Breezy. Second-hand: 340."

### 5.3 Where it is used

| Place | Values |
|---|---|
| Search on Home, Shops, the top bar | all groups |
| "Track or tell me when": What? | kinds, kind + brand, products |
| Add a price: what, shop, brand | products (then the rest is filled in), shops also in Georgian, brands |
| Plan and purchase: what, bought where, sold where, names of costs | products; shops and own earlier values; own earlier costs, then Transport, Fee, Repair, Packing |
| Filters of lists: brand (577), shop (37) | with counts, several can be chosen. They go to `GET /shops/prices` with a `\|` between them, `brand=Atena\|Sante` |
| Kind picker | tree with counts, all 142, no limit of 60; empty ones at the end |
| My sizes | chips with counts, as the shops write them: "42 (310)", "M", "3XL or XXXL" |
| Target amount | chips: "Now lowest 2.95 ₾", "5% less", "10% less", "20% less", and the line "Now from 2.95 to 5.40 ₾, middle 3.80 ₾" |
| Hidden words | ready groups and the live count "hides about 34 prices". "About", because the search finds a little more than the filter hides |
| Second-hand forms that have empty pickers today | a small fixed list: the 12 largest cities, 15 phone and laptop makers, 12 part types. Own values come first, and the list follows them. Cars have no list of cities, because myauto.ge has its own codes. Only "ფარი" was seen on myparts.ge, the other 11 part types are (unverified) |

Numbers, days and notes stay normal fields.

## 6. B: Track this price

**Story.** "Follow this for me. I do not know yet what a good price is."

### 6.1 One click

A button "Track" on each price row, product, New Year row, idea and second-hand match in shops. One click, and a short message: "Tracked since today, 1,269 ₾. [Undo] [Tell me when…]". The button then says "Tracked". A kind or a saved search can be tracked too. The extension shows "Saved. [Track this price]" after saving.

A track is a `ShopTarget` **without** a goal. Alerts, as a choice on the card:

- **Any fall** (default): when the lowest current price is below the lowest since the start, at least 1% and 0.05 ₾. At most one message a day for each product.
- A good price, or an amount, as today. Or nothing.

"Not in the app": the dialog "Track something" takes a name or a link. Known → tracked. Not known → three ways, side by side: save the page with the extension; type its price; track the kind or the words ("tell me when a shop we read has it").

### 6.2 My list

```
My list                                       [+ Track something]   Sort: changed first v    [Compare]
9 tracked · 2 cheaper than when you began · 1 needs you

  Midea MSEF1-18HRN8      1,269 ₾   since 4 Dec: the same    ───────╮___   lowest 1,269 (4 Dec) · highest 1,399 (9 Dec)
  pricechek.ge            read today, next about tomorrow                        seen on 6 days     [...]
  Jacket Puma, L          189 ₾     since 4 Dec: −40 ₾ (−17%)
  Dressup                 Read 3 days ago, next about 9 December
  Nutella 350 g           9.95 ₾    You typed this price. Look again?  [ price ] [Same price as before]
  Lamp Biblusi            24 ₾      We cannot read this page again. We see it only while it is in a list.
```

- **Small chart**: a step line from the start of tracking, no axes, with a text for screen readers. From 2 different days on. Before that: "One day so far. The line begins tomorrow."
- **Compare**: choose 2 to 5, one chart with a step line each (the five colours exist), and a table with now, lowest, highest, change, price per unit. The table also says everything without colour.
- **Look again**: for typed and saved goods, every 3, 7 or 14 days (default 7). It says "needs you" in My list and once in the messages. "Same price as before" stores a look and closes the time since the last one, up to 21 days (the longest choice and a week late), so the history has no hole. After a longer time, or when a price is typed, the old rule of 7 days counts.
- "Download as a table" uses the existing CSV export of shop prices, with `?tracked=true`.

### 6.3 It is really read again

Today a thing that leaves its sale list is never seen again. New: the page of a tracked product.

| Source | How a tracked product is read |
|---|---|
| ekalata.ge | the list is read completely each day |
| pricechek.ge | own page, exists (`ListOf`) |
| dressup, topsport, gorgia, domino, europroduct | own page, new, only for goods with a price for one piece. The samples have the price as data (JSON-LD) |
| 2nabiji, zgapari, babyhouse, alta, breezy, and prices per m², kilo or litre | the list in which it stands is read earlier. No sample of a product page that would prove more |
| biblusi | only with its lists. The screen says so |
| typed, saved | the customer: "Look again" |

**Plan of a day** (`ShopPlan`, pure):

1. Only tracked goods that the lists of today will not bring. Oldest look first. A page that failed goes behind the others, and after a failed run a list comes first (TECHNICAL_SHOPS.md, 21.8).
2. At most **5 pages a day and never more than a fifth** of the daily limit of the source (pricechek.ge: 4 of 20). One product counts once, also with two targets. Pages for ideas (4.2) come after these and have their own number.
3. The lists get the rest. A full round may become longer by at most one day. Europroduct gets 35 pages a day instead of 30 (done in part 1, with `GoesOn` for the newest pages of Biblusi, so that they are not called cut), because its round already takes 6 days. Our own limits; the pause of 5 seconds and one request at a time stay.
4. Next reading = today + ⌈place in the row / pages a day⌉. Example: Dressup, 5 a day, 12 tracked there. Number 12 is read on the third day, so each one about every 3 days. The card says "next about 7 December".
5. Too much: "18 goods at Dressup are tracked. Each one is read about every 4 days."

**What the own page of a product may change** (pages of pricechek.ge go on as today, through `ApplyAsync`). Only the price, the stock and the day of an item that we know. Title, brand, code, size, sizes, kind, `PriceFor` and `list_key` stay. It goes through a small step of its own in the ingestor (`LookAsync(itemId, price, stock)`), not through `ApplyAsync`.

- The reader is small and its own (`ProductPage`): one JSON-LD `Product` with one price in GEL, and the stock. `StandardProduct.Read` cannot be used: it needs the prices that the browser extension sees on the page, and without them it answers "not visible".
- **A page without an old price must not make a sale price normal.** The samples of these pages have no old price, and the visible part of Dressup and Topsport was not kept, so no test could prove one. Rule for every page that says no old price (`SaysNoOldPrice`, also pricechek.ge): with the same price the period goes on, as today. With another price the new period stays `Reduced` when the one before it was, and has no `old_price`. Only a price that is at or above the last known old price ends the sale. A list that shows old prices decides again at the next look.
- On a page of pricechek.ge, a shop whose row has a crossed-out price is `Reduced` too. The amount is not stored, because it is only a word of the shop.
- Test: reduced 100 (the shop says 150) → the page says 80 → 20 days and 5 looks later there is no usual price and no `OwnHistory` reference of 80 or 100. And: the page says 150 → not reduced, and after 14 days and 3 looks 150 is the usual price.

**Safety.** The address comes only from a stored item of the same host. It is tested against the stored robots.txt **before** it is planned, because one forbidden address stops the whole source. Topsport forbids every "?". A forbidden address gives the card "This site does not allow reading this page". A page must prove that it is the same thing, otherwise nothing is stored: the address in its data is the stored one (compared without host, query and percent signs). At Dressup `product.url` has exactly this address, so no rule for a number is needed. The `sku` proves nothing, because the lists store another number. 404 or 410: "The page is gone since 9 December", after two different days `GoneOn` is set. A refusal (401, 403, 429, challenge) stops the source as always, and all cards of that source say it.

**State of a card** (`TrackState`, made on the server): `ReadToday`, `Waiting` (with the day), `OnlyInLists`, `YouMustLook`, `NotInOffers`, `PageGone`, `NotAllowed`, `SiteStopped`. Each has one sentence in `en.ts`. Until part 2 reads pages of products, the server gives neither `PageGone` nor `NotAllowed`; an offer that has ended or is gone is `NotInOffers`; goods of Biblusi and goods whose turn has passed without a look are `OnlyInLists`. The state of a page reading is the row of `shop_lists` with the key of the page, as pricechek does it today.

## 7. D: More configurable

### 7.1 Saved searches and remembered views

- "Save this search" on each list and on Ideas: a name (proposed: "Boots, 42, Dressup") and the path with its filters. Shown on Shops, in the empty search field, and as a block on Home. At most 30, stored in `ShopSettings.SavedSearches`.
- The order and "short or full rows" are remembered for food, for clothes and for the rest. A link with an order in it wins. "Back to the normal order" appears when it is not the normal one.

### 7.2 Home

"Change this page" is at the top. Blocks can be moved (buttons and keys, dragging is not needed), hidden, and have 3, 5 or 10 rows. New blocks: **Ideas to resell**, **To sell** (open purchases), **Cheaper since you began** (tracked), **a saved search**, **one kind**. A block with nothing to say shows one line, not a large empty box. For this the server also sends Ideas, To sell, Cheaper, a kind and a search when they are empty. New Year, Worth a look and Ends soon are left out as today.

Default for a new customer, and for those who never changed it: My list, New Year (in season), Ideas to resell, Worth a look, Ends soon, Second-hand. A changed order stays; new blocks are then added at the end and hidden.

### 7.3 Settings in three groups

"For me" (kinds, sizes, shops, hidden words, appearance), "Money and alerts" (costs, smallest difference, good price %, messages), "How the app works" (sources, limits, data). "What I want to see" is stored at once with Undo, so no draft can be lost. `WatchEditor` asks before leaving with changes, for links and for closing the tab. The button "back" of the browser is not caught: the router of the app cannot hold it up.

### 7.4 Dark mode

- A small classic script file in `web/public/theme.js`, loaded in `<head>` before the styles, sets `data-theme` and `meta[name=theme-color]`. No white flash.
- New colour `--color-raised: light-dark(#ffffff, #48484a)` for the chosen part of `Segmented`. Cards get a 1 px line in dark. Second buttons get a visible ground. Text has a contrast of 4.5:1, parts and lines of charts 3:1. Measured: [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md), 22.4.
- Appearance: System, Light, Dark stays as it is, and can also be reached in two clicks from the menu.

### 7.5 Less noise in lists

When all rows are "Too early to say", it is said once above the list. The long sentence about branches is said once for each shop. New Year names that are all "New Year decoration" (736 times) show the title of the site as the main line.

## 8. E: New sources

Read first: the "Build" sections 9–12 in [research/shops.md](research/shops.md). Samples: `C:/Users/giorg/ge-deal-tools/samples-shops`. All: GET, at least 5 seconds, one at a time, `PersonalPriceReader/1.0`, robots.txt through `SiteClient`.

| Source | What it gives | How much | Notes |
|---|---|---|---|
| **Geostat** `prices-api.geostat.ge`, `www.geostat.ge` | Average prices of 101 goods since 2020 in GEL; month indices of about 270 goods since 2011 (season) | 83 requests spread over 3 days, then 2 a month | Into `external_facts`. Terms read: any use, name the source. The address of the file changes: take it from the page "Consumer Price Detail Indices Compared to the Previous Month". `PriceIndex` must read all sheets, not only the first. A null price is no price |
| **Breezy** `breezy.ge` | Used and refurbished phones, laptops, tablets, watches, with warranty | 36 lists, 15 pages a day: 3 days | `/en/policy` was read: no ban. No address with "?", so only page 1 of a list; what has a price stands first there. Only lists without common goods, else the price of a model would change with the list. New devices are left out. Only `name_en`, `grades` {price, quantity}, link. Never the other fields. Its old price is no earlier price and is not stored |
| **Babyhouse** `babyhouse.ge` | LEGO and New Year, toys | `lego` 63 pages, `satamashoebi` 3, `saaxalwlo` 1 (daily); 25 a day: 3 days | LEGO number (last word of the title) is the maker code and LEGO the brand, so another shop with LEGO would meet it. Today there is none. The old price proves nothing |
| **Alta** `alta.ge` | Electronics and appliances | **Refused at the first page that the app asked for (4 December 2026). Delivered stopped, with the reason** | The reader is built: about 100 category lists + `/promotions/1` each day. `__NEXT_DATA__`. A list shows 16 of `productsCount`, there is no page 2, so `Cut` is true. 0 products is a normal answer. `barCode` there is an own number (6 digits), **no barcode**. Number of the item = `id`. It meets pricechek.ge by `shop_ref` (4.2). The shop `alta` exists: it gets `own_source_code` = `alta` |

**Which lists.** The addresses come from the links of the sites themselves. The home page of Alta has 535 links to lists, 284 of them different. About 100 were chosen, the small ones before the large ones, in this order: TVs, laptops, monitors, fridges, washing machines; then the kinds of the ideas of pricechek.ge (air conditioners, vacuum cleaners, kitchen appliances, audio, cameras); then phones, tablets and the rest. No accessories and no outlet. Breezy: the series of iPhone and Galaxy, and the other makers as a whole.

**Kinds for used goods**: `used-phones`, `used-laptops`, `used-tablets`, `used-watches`, with `"used": true`. They never join or compare with new goods, never change a verdict of new goods, and are no reference of an idea. An item = model + memory + grade, at the price of the cheapest colour. On the page of a new phone, tablet or watch with the same model and memory (`used` of the product): "Used, with a warranty: 1,319 ₾ at Breezy, grade C". Laptops are left out there: no shop writes a laptop in the same words. The page of a second-hand listing does not have the line yet.

**Average of the country**: a line on products of food kinds with the same unit (`averages` of the product): "Average in Georgia in October: milk, 1 l, 5.00 ₾ (Geostat)". It never makes a verdict. Wording when the month is old: always the month.

**Not now** (can be read, but every reader costs care): ee.ge, zoommer, kocos, pcshop, itworks, ultra, kiwo, ashleyhome, embawood, kontakt, sgp, agrohub, eauction. **By hand only**: zoomart. **Never**: all sites marked Forbidden or Refused in research/shops.md, and myauto, mymarket, myparts, myhome, ss.ge, autopapa, veli.store.

## 9. Tables: one migration `Version08`

Only additions. Old rows get defaults. No row of prices, periods or listings is changed by the migration.

| Table | Column | Meaning |
|---|---|---|
| `flips` | `shop_product_id` bigint null → `shop_products`, on delete set null | Product of the shops |
| | `pieces` int not null default 1, check ≥ 1 | `buy_price_gel` stays the price for **all** pieces |
| | `planned` bool not null default false | Not bought yet. `bought_at` is then the planned day |
| | `hoped_price_gel` numeric(12,2) null, `sell_by` date null | For one piece |
| | `selling_fee_pct` numeric(5,2) not null default 0, check 0–50 | |
| | `sales` jsonb not null default `[]` | `[{day, pieces, amountGel, where}]` |
| | `evidence` jsonb null | `{code, amountGel, source, day}` at the time of the plan or purchase |
| `shop_targets` | `any_fall` bool not null default false | Message at each new lowest |
| | `start_price` numeric(12,2) null | Lowest current price when it began |
| | `look_again_days` smallint null, check 3, 7, 14 | Typed and saved goods |
| | `remind_month` smallint null, check 1–12 | "Remind me in August" |
| `shop_items` | `site_kind` text null | Category of the site, from now on |
| | `checked_price` numeric(12,2) null | "I looked, it is right" at this price |
| | `left_out` bool not null default false | "It is something else" |
| | `gone_on` date null | Not offered any more (3.2). Each new look clears it |
| | `shop_ref` text null, indexed | On items of pricechek.ge: the same thing in the shop itself, `alta:49161` |
| `shop_lists` | `round_began_at`, `whole_began_at`, `proof_began_at` timestamptz null | What a round proves (3.2). Null in old rows: nothing is proved before the first new round |
| `settings` | `shops_repaired` bool not null default false | Own column, like `starter_data_created` |
| `sources` | Europroduct 30 → 35 pages only where it is still 30, and only once: `ShopRepair` does it, so 30 can be chosen again later. The rows for `breezy`, `babyhouse`, `alta` come with their connectors in part 2: a source without a connector would stand in Settings and do nothing | |

- `sell_price_gel`, `sold_at` and `sold_where` stay. The server sets them when the last piece is sold (sum before the fee, last day and place) and clears them when a sale is taken back. They are for exports and old rows. **Results and sums are calculated from `sales` with the fee** (4.4), and never from `sell_price_gel` when `sales` is not empty.
- All questions about money leave out `planned`. Test: each existing sum is the same with and without a plan in the table.
- Views of `analytics`: the column list stays, so saved exports do not break.
- A target may now have neither `good_price` nor an amount. Its check in the database (exactly one of product and kind) stays.
- `shop_lists.cut` exists since 0.7. Only its meaning is wider now.
- New settings live in the jsonb of `ShopSettings` with defaults: `SavedSearches`, `Orders`, `SmallestDifferenceGel` = 10; `ShopBlock` gets `Rows` and `Value`.
- A purchase of shop goods uses the second-hand category `general`, or `electronics` and `parts` where the kind fits. So cost profiles and sums work without a new category.
- Read the warning about `dotnet-ef` in TECHNICAL.md, section 11, **before** making the migration. Test on a copy of a filled 0.7 database, up from `20261203212739_Shops`.

## 10. Endpoints and DTOs

All below `/api`. Wrong input gives 400 with the field, as everywhere. `web/src/api/types.ts` is written together with the DTOs in part 1, because `ContractTests` compares them.

| Request | Answer or change |
|---|---|
| `GET /shops/suggest?q&for&kind` | `ShopSuggestDto(DidYouMean, Kinds, Brands, Products, Shops, Sizes, IsLink, Link, Understood)`; `Link` = product id of a known address, `IsLink` without it = a link that we do not have |
| `GET /resell/ideas?money&kind&evidence&min&sort&page` | `ResellIdeasDto(Ideas, Total, Page, PageSize, ToCheck, Next, HistorySince, LookedAt, ToLookAt, LookedAllOn, CostsSet)`, 20 ideas a page and at most 100 to check; `ResellIdeaDto(Line, Reference, Difference, DifferencePct, BreakEven, Evidence[], Against[], Category, Tracked)`, where `Line` is the `ShopLineDto` of every other list; `ResellEvidence(Code, AmountGel, Source, Day, Until)`. `LookedAllOn` is null until part 2 plans these pages |
| `GET /resell/seasons` | `SeasonsDto(Month, Seasons)` with `SeasonDto(KindCode, KindName, Name, Levels[12], Lowest, Highest, Pct, Years, Clear)` |
| `POST /resell/calculate` | `ResaleSumDto(TiedUp, BreakEven, LeftOver, Days, SellingFeePct, Costs, NotCounted, CostsSet, ShopsNow, Choices)`. Without `CostsGel` and `SellingFeePct` the server takes them from the cost profile. The web app asks the server, so there is only one calculation |
| `POST, PUT /flips` | + `ShopProductId, Pieces, Planned, HopedPriceGel, SellBy, SellingFeePct, Evidence, Track` |
| `POST /flips/{id}/buy`, `POST /flips/{id}/sales`, `DELETE /flips/{id}/sales/{index}` | plan → purchase; a sale; Undo. More pieces than are left: 400 |
| `GET /flips` | `FlipDto` + `PiecesLeft, BreakEvenGel, ShopNow, BelowBreakEven` and the new fields of the table. `RealProfitGel` and the summary by the formula of 4.4 |
| `POST /shops/targets` | goal is optional; + `AnyFall, LookAgainDays, RemindMonth`. `CreatedAt, StartPrice` only for Undo. The same product twice gives the existing one with 200. A goal that comes with it is put onto that line |
| `GET /shops/targets` | `ShopTargetDto` + `StartPrice, Now, Lowest, LowestOn, Highest, HighestOn, DaysSeen, Points[], State, NextOn` |
| `POST /shops/targets/{id}/look` | `{price}`, or `{same: true}` |
| `POST /shops/items/{id}/answer` | `{answer: right | other | undo}`, gives the `ShopProductDto` |
| `POST /shops/targets/preview` | + `Lowest, Middle, Highest` |
| `PUT /shops/settings` | the new fields. Unknown block codes are dropped as today; `WithAllBlocks` keeps several blocks with the same code and another `Value` |
| `GET /export/shop_prices.csv?tracked=true` | only tracked goods |
| `POST /page-imports/shop` | + `Track` in the input, so the extension needs no second right to write: `LocalOnly` allows it only this address |

## 11. The work: three parts, one after the other

Each developer: read this plan, the code around, TECHNICAL_SHOPS.md. Test first, small steps. At the end: all tests, then a review of the own changes. Write into TECHNICAL_SHOPS.md what was built differently.

### Part 1: backend and bugs

1. Bugs 1–12 of section 3 with tests, then `ShopRepair`.
2. Migration `Version08`, entities, DTOs, `types.ts`. The mock `web/dev/mockShops.ts` only as far as `tsc` needs it.
3. `ResaleMath`, `ResellIdeas` (a service in `Valuation/Shops`, built on `ShopRow` with its `Resell` and `ResellState`, no second rule for the next shop), flips with pieces, plans and sales.
4. `ShopSuggest` in `Core/Shops` with its vocabulary, the link search, Enter rules.
5. Tracks without a goal, any fall, look again, points of the small chart. `TrackState` with what is known today; part 2 fills in pages.
6. Season: pure calculation `ShopSeasons` from stored facts, tested with the medians of section 4.5. The facts come in part 2; without them the endpoint gives an empty list and no error.

Tests: each size example of section 3; Enter for "samsung tv", "iphone 15", "fan", "jaket", "tv", "mlik", "boots 42", "coca cola 2l"; own link, unknown link, link of 1,500 characters; break-even 1,356.85 and left over 652; fee 0 and 50; partial sales 1 + 2 of 3; results 326 and 652 with 1,289 ₾ and 0 ₾ unsold; a row of 0.7 with the same result as before; `PUT` against `sales`; a plan in no sum; product 777 is no idea (3%), nor is a reference below the break-even; an Alta item with a `shop_ref` joins and is one shop; ideas leave out food that does not keep, `CheckSize`, private-use shops, gone and left-out items; the reference is the lowest of the other shops and limits every other reason (all tests of "What other shops ask is the limit"); a joined Alta item keeps its earlier price and its question; costs of a profile for 2 pieces (1,136.83); `ShopSays` alone makes no idea; a repeated daily job; all tests of 3.1, 3.2 and the two of `Reduced` in 6.3; repair twice.

### Part 2: data sources, and reading again what is tracked

1. `ListOf` for dressup, topsport, gorgia, domino, europroduct with the small reader `ProductPage` (6.3) and the samples. The share of the day in `ShopPlan`, then the pages of ideas at pricechek.ge and `shop_ref` (4.2). Pages of single products count in no round (`RoundOf`, `WatchedDaily`). Robots before planning. States.
2. Geostat: two collectors in `EvidenceCollector`, the XLSX reader for all sheets, names cleaned (trim, one kind of apostrophe, double spaces). Mapping of kinds in `shop-kinds.json`.
3. Babyhouse, Alta, then Breezy (after its policy). Parsers are tested **only with the stored samples**. A live look: robots.txt, the terms, and at most 3 pages for each new site, the first of them the page with the links (section 8). Nothing is sent to the ten shops that exist.
4. `research/shops.md` and `shop-rules.json` (both copies) when a rule was read that changes something.

Tests: plan of a day (12 tracked at 5 a day → day 3; never more than a fifth; round at most one day longer; the same product twice = one page; pricechek.ge: 1 list + 4 tracked + 14 ideas, the order of 4.2, again after 5 or 14 days; the sample page lifts "Check it first" and makes an `OtherShop` idea of 150 ₾); a forbidden address is never sent and does not stop the source; another address or number stores nothing; a page leaves title, size, kind and list as they were; 404 twice; refusal stops; a null price of Geostat; the reader of the file with the stored sample of two years (12 and 11 months, the empty heading of November), which gives no season; used goods never in a comparison with new ones; Alta's 6-digit `barCode` is no barcode.

### Part 3: web app and extension

1. `SuggestField`, then its places (5.3). Remove what it replaces, so no two kinds of pickers remain.
2. Track button, My list with charts and Compare, look again. Read the `dataviz` guide before each chart.
3. `/resell` with Ideas, calculator, When to buy; purchases.
4. Home blocks, saved searches, remembered order, settings, dark mode, less noise.
5. Extension 1.2: "Track this price" after saving. Same rights as today.
6. Mock data for every state and every empty state. Texts in `en.ts`, English only.

Tests: keys of the combobox, the late answer, recent values, no highlight → Enter searches; track and Undo; the sentence of each state; calculator shows the server's numbers and an empty hope; a plan never called a profit; block order and rows; theme before paint. By eye: 360, 768 and 1280 px, light and dark, only with the keyboard, with text at 200%.

### Environment for all

- Windows 11, Git Bash, 16 GB nearly full: one heavy thing at a time. `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1`
- Backend: `dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<task>` (6–15 minutes). Delete the folder afterwards.
- Web: `npm test`, `npm run lint`, `npx tsc -b`, not at the same time as the backend tests. `npx vite build --outDir <lab folder>`, never into `web/dist`.
- The app on port 5080 is in use with real data: only GET, do not stop it. For a running copy: code copied to `C:/Users/giorg/ge-deal-tools/lab-<task>`, another port in `LocalOnly.cs`, `extension/manifest.json` and `popup.js`, database `ge_deals_test_<task>`, **reading of sites turned off**. Delete both at the end.
- Browser checks: headless, all hosts but 127.0.0.1 blocked.
- No new packages. No git commands that change something. The state before is in `C:/Users/giorg/ge-deal-tools/backups/before-0.8`.

## 12. Acceptance: what a person can try

1. Type "samsung tv" and press Enter: results or TVs, never a phone case. Type "mlik": "Did you mean: milk".
2. Paste the address of a product that the app knows: its page opens. Paste another one: three ways to follow it.
3. Coffee and wine, sorted by unit price: no row with 95,960 ₾/kg, no bottle of 750 l.
4. Shops → Buy to resell, 2,000 ₾: each idea says what, where, when seen, why, and what is against it. No milk, no "Good price" made of a crossed-out price, and no idea whose product page shows another shop that asks less than 10% more.
5. Plan 2 pieces at 1,269 ₾, costs 40 ₾, fee 5%: at least 1,356.85 ₾. Hope 1,700 ₾: 652 ₾ left over. The word "profit" is nowhere.
6. "I bought it", then sell 1 for 1,700 ₾: one left, result +326 ₾ for the sold one, 1,289 ₾ in unsold items. Sell the second one for 1,700 ₾: +652 ₾, the same number everywhere. My costs and sums count no plan.
7. Click "Track" on a list row: one click, a message with Undo. In My list: since when, price, the next reading or the reason why not.
8. On the next day: a tracked Dressup product that left its list has a new look, or the card says which day it is planned.
9. Choose three tracked goods, Compare: one chart and one table. The table is enough without colours.
10. When to buy: winter shoes lowest in August–September, TVs "hardly any season", Geostat named.
11. Save "boots, 42", put it on Home with 5 rows, move it to the top, reload: it is there.
12. Dark, reload: no white flash. The chosen part of each switch is easy to see.
13. All of it once with the keyboard only, and once at 360 px.
14. After the upgrade: the number of price periods is at least the number before, and each old price is unchanged. Bread, sour cream and washing powder of the chains are still in their kinds.
15. After about 10 days: Buy to resell says that it has looked at all its goods in all shops, and each "asks more now" opens a page with that price.

## 13. Not built, and why

| Idea | Reason |
|---|---|
| Forecast of a price, "expected profit" | We have one day of history. Geostat shows averages of the past, not this product |
| Cache for lists | The slowness was not confirmed (section 2) |
| Joining any two products by hand | The safe cases are joined by rule (3, point 9). A wrong join by hand destroys histories and needs a way back. Later, when it is really missed |
| "Which shop is cheapest for my whole basket" | Too few same products in several shops: 70 |
| Budget list for New Year | Saved searches and tracks cover most of it |
| Height of trees, saving on larger packs, start page, shorter side bar | Small use, or for one kind only |
| Messages by e-mail or phone | No account, no outside service. Messages stay in the app |
| More electronics shops (ee.ge, zoommer …) | First see whether four new readers stay stable for some weeks |
| Product pages of 2nabiji, zgapari, biblusi | No sample proves that the price can be read safely there |
| Gold, shares, currencies | Not goods of this app |

## 14. Risks and open points

- **alta.ge refused.** TVs, laptops, monitors and fridges still come only from pricechek.ge and from saved pages. Version 0.8 does not fill this gap.
- **Day 2 has not happened.** Rounds, `GoneOn` and states are planned from the code and from one day of data. Look at them after 3, 7 and 14 days.
- **Price for 100 g** is concluded, not proved. We hide the unit price and do not convert.
- **pricechek.ge** is the main source of ideas, also of "another shop asks more". If it stops, the page is nearly empty until mid-December, and it must say so instead of showing weaker ideas. Its product page was seen only once, as a sample, and nobody has proved that it joins the right models. Its list shows each product where it is cheapest, so other shops often ask more, but how many by 10% will be known after 5 days.
- **Alta** would join only through such a page. It is stopped, so nobody has seen it with real data.
- **Joining in `ShopRepair`** is the riskiest step. Back up the database before the upgrade (HANDOFF.md) and compare the counts.
- If time is short, cut in this order: accuracy by evidence, remembered "short or full rows", `remind_month`, blocks for one kind. Never cut: the bugs, "against it", the states of a track.
