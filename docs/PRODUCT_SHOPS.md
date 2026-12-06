# Shops: anything that can be sold

> Plan for version **0.7**, 2026-12-04. Built, and running since 2026-12-04. What was built differently: [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md). What is open, and the upgrade: [HANDOFF.md](HANDOFF.md). It adds new goods in shops to the second-hand market of [PRODUCT.md](PRODUCT.md). For shops this document decides, for second-hand `PRODUCT.md` stays as it is, except the menu and the home page (6.1, 6.2).
> Which sites can be read, and how: [research/shops.md](research/shops.md). Tables, readers and addresses: [TECHNICAL_SHOPS.md](TECHNICAL_SHOPS.md).
> **The prices in the sketches show the form.** Some are from the samples of 2026-12-04, some are made up.

---

## 1. In short

- **The question is "Where is it cheapest now, and is the discount real?"** For milk, cola, a winter jacket, a drill, a TV, a Christmas tree.
- **The list of one kind is the centre.** "Milk", sorted by price per litre, over all shops. It works from the first day, because it needs no history and no matching of products.
- **A crossed-out price is only what the shop says.** The app shows it in grey, as the words of the shop. It says "Good price" only when our own history or other shops show it. Until then it says "Too early to say".
- **My list**: "Tell me when cola, 2 l, costs 3 ₾ or less."
- **New Year** has its own page until 14 January.
- **Anything else**: type a price you saw, or click "Save this page" on a product page of nearly any shop.
- **Good without any setting.** Every setting only takes something away or changes the order.

10 shop sites are read from the start. 734 products of 16 chains come with one request.

---

## 2. What people ask

| Person | Question | Answer in 0.7 |
|---|---|---|
| Buys food every week | "Where is milk cheapest today?" | Kind page, price per litre (6.4) |
| Sees "−40%" | "Is it a real discount?" | Verdict with its reason (4) |
| Can wait | "Tell me when cola is below 3 ₾" | My list (6.6) |
| Needs a jacket in M | "What is reduced in my size?" | Size filter, saved sizes (6.4, 6.7) |
| Prepares New Year | "Tree, lights, table, presents: what now, what can wait?" | New Year page (6.3) |
| Wants to store goods | "Is this the moment to buy ten?" | Usual price and last day of the offer (5) |
| Resells | "Is there room between the shops?" | "To resell" on the product page (5) |
| Looks for a thing that we do not read | "Tires, medicines, a small shop" | Type a price, save a page (7) |

---

## 3. Product, shop, offer

**New goods are not second-hand listings.** A listing is one item of one seller. A new product is the same everywhere, and many shops have it.

| Word | What it is | Example |
|---|---|---|
| **Product** | One thing with one identity | Milk "Soplis Nobati", 3.2%, 900 ml |
| **Shop** | Who sells it, a chain counts once | 2 Nabiji |
| **Price** | What this shop asks on one day, for one piece, 1 kg, 1 m² or a set | 3.99 ₾ |
| **Offer** | A lower price for a time, when the shop says so | Until 30 December, the shop says it was 5.15 ₾ |
| **Site** | Where we read it. Not always the shop | ekalata.gov.ge has 16 chains |

### 3.1 When are two things the same product?
**Better two entries than one wrong one.** A wrong match would say "cheapest" about another thing.

1. The same real barcode. Codes of a shop itself never count (rules: `research/shops.md`).
2. The same brand and the same code of the maker (shoes, clothes, electronics).
3. No code: only when brand, size, kind and **every other word and number that matters** are the same. 2.5% and 3.2% are two milks. Cola and cola without sugar are two drinks. One missing fact means: not the same.
4. Everything else stays alone. It is still compared in its kind, per litre, kilo or piece.

- **One chain is one shop**, also when we see it on two sites. 2 Nabiji, Zgapari, Europroduct and Agrohub are also in ekalata, and shops in pricechek can be read directly later. For the same product the site of the shop itself wins. When we cannot match the two, both lines stay and each says where it was read.
- Colours of one model are one line with "in 2 colours". Price, sizes and history belong to one colour.

### 3.2 Price per litre, kilo or piece
- Computed by us from the price and the size in the name. Never taken from the shop.
- "x 24", "6*750" in a name is the box of the supplier. We do not divide by it.
- A list is sorted within one unit. Goods with another unit, or without a known size, follow under their own heading.
- A price per unit below a quarter of the middle one of its kind is probably a wrong size. It says "Check the size" and is never the cheapest.
- Goods by weight have the price for 1 kg. Floors have it for 1 m².

### 3.3 How old may a price be?
- **Current** = seen in the last 7 days, the offer has begun and has not ended, and it is not sold out. Only current prices count for "cheapest", verdicts, messages and the home page.
- Older: grey, with its date, below the others. After an offer has ended we do not know the price until we read it again, and say so.
- **Not seen does not mean sold out.** We read only a part on each day.
- Prices only for members of a card are never the price.
- Once on each page: "Delivery is not included."

### 3.4 Where does this price count?
It is said at each price, because it is not the same everywhere. A site of a shop sells online. ekalata.gov.ge only shows the offers of chains, and some of them have no online shop that we know.

| Words at the price | When |
|---|---|
| Online price | The site of the shop itself. "In a branch it can be different" opens with a click |
| Online only | The shop says so: 2 Nabiji marks such offers |
| Only in a branch | Gorgia says so |
| Offer of the chain, read on ekalata.gov.ge. Not every branch may have it | All prices of ekalata.gov.ge |
| At Alta, seen on pricechek.ge | All prices of pricechek.ge, with the name of the shop |

**The link says where it leads**: "Open at the shop", "Open on ekalata.gov.ge" (the page of the chain there, products have none), "Open on pricechek.ge". A message has the same words as the page.

---

## 4. Is it a good price?

Three things can be true, and they are kept apart: **what the shop says**, **what we saw**, **what others ask**.

### 4.1 The verdict
The first row that fits. One verdict for one price in one shop.

| Verdict | When |
|---|---|
| **Check it first** | The price is more than 40% below one of these: the next cheapest shop, its usual price, the earlier price that pricechek.ge names. "Is it the same thing and the same size?" |
| **Cheaper elsewhere** | The same product has a current price in another shop that is 5% or more lower. Shop and price are named |
| **Good price** | 10% or more below its usual price, **or** 10% or more below the middle price of at least 2 other shops |
| **Above its usual price** | 10% or more above its usual price |
| **Normal price** | We know its usual price, and the price is near it. Also when the shop says "−38%" |
| **Too early to say** | Everything else. "We have known this price since 4 December." Or: "It was already reduced when we began on 4 December." |

10% for "Good price" is the one number here that the customer can change (6.7).

**Check it first** is for errors, because errors make the largest differences: a wrong match, a box against one piece, a monthly rate.
- Such a price is never "Good price" or "Cheapest of 3 shops". It has no amount in "To resell" and gives no message for "a good price". In "Best first" and "Largest difference between shops" it comes last.
- It is not used in the verdicts of the other shops. They get the line: "Zgapari asks 0.60 ₾. Check it first: is it the same thing?" It stands in lists and at the top of the page, because the low price is in no order. My list and Home write "Check it first" next to such a price.
- A real half price exists too. When only our own history of this shop is the reason, and a second look on a later day shows the same price, unit and size, the row does not apply any more. Between two shops, and for pricechek.ge, waiting proves nothing, so it stays.
- **Prices are compared only within one unit**: piece with piece, m² with m², set with set. This is true for verdicts, facts, orders and messages.

**Usual price** = the middle price of the days that we know, in the last 60 days before the present price began.
- It needs 14 days with at least 3 looks.
- A price that the shop does **not** call reduced, and that is the same for 14 days since our first look, is the usual price.
- **The days of an offer do not count at first.** An offer is a price with a higher old price next to it. It becomes the usual price after 30 days, and not before the last day that the shop named when we first saw it. If the shop makes the offer longer later, this changes nothing. It does not matter if the offer began before our first look or after it.
- Then the verdict is "Normal price", and the text is: "It has cost this since 4 December. The shop says it was 159.95 ₾."
- Every other low price is normal after 30 days too.
- Between two looks with the same price, at most 7 days apart, we take the price as unchanged. When you say "Same price as before", up to 21 days.

**Example.** Milk "Soplis Nobati", 900 ml, costs 3.99 ₾ at 2 Nabiji until 30 December, and the shop says it was 5.15 ₾. We first see it on 4 December. On 18 December the verdict is "Too early to say. It was already reduced when we began." On 31 December it costs 5.15 ₾: again too early, not "Above its usual price". After 14 days at 5.15 ₾ this is the usual price.

**What this means for this New Year.** Our history can judge only a price that falls after we have known the normal one for 14 days. For an offer that runs already, only other shops can give a verdict before January. Most offers of December therefore show the facts of 4.2. We say this on the home page.

All numbers are ours and can be wrong. Look at them again in January with real prices. Only then is it clear which of them should be settings too.

### 4.2 Facts that help before there is a verdict
In the first weeks nearly everything is "too early". These sentences are true from the first days. They stand next to the verdict and replace none.

| Fact | Needs |
|---|---|
| "Cheapest of 3 shops, the next one asks 4.50 ₾" | The same product in 2 shops |
| "Per litre 35% less than the middle of 23 kinds of milk" | 8 current prices in one kind and unit |
| "We saw it fall: 5.15 ₾ until 10 December" | Two looks. Not yet "Good price": some shops raise a price before they lower it. Back at its usual price it says: "It was raised to 5.15 ₾ for some days" |
| "It cost 829 ₾ before, says pricechek.ge" | This site says that it shows only prices that were really asked. Always with its name |
| "The shop says it was 159.95 ₾ (−38%)" | Grey text. No red badge, no crossed-out price |

**The order "Best first"**: good prices, then falls that we or pricechek.ge saw (only when the price is below the usual one, or that is not known yet), then the cheapest of several shops, then cheap per unit, then the rest, and "Check it first" at the end. The percent of the shop never decides it. The customer can choose "Largest discount, says the shop", with exactly this name.

**What nobody can say yet**: if it was cheaper last December. We have no prices from then, and no page promises "lowest price of the year".

---

## 5. Next to the second-hand market, and for resale

**Nothing of a shop goes into the normal prices, good deals, rules and watched products of the second-hand market.** Not as a similar listing, not as an own price. "Good deal" is the word for second-hand, "Good price" the one for shops. An old-price claim is no evidence for either.

They meet in three places, and only to be read:
- **Search** shows "In shops" and "Second-hand" as two parts.
- A second-hand product page has the line **"New ones in shops"**. It opens the search in shops with the same words, because nobody should pay more for a used phone than for a new one. The app does not compare the two by itself: that needs the same model for sure.
- The home page has blocks for both.

**To resell**, on the product page when at least 2 shops have it:
- "The next cheapest shop asks 4.50 ₾. A buyer can go there, so you must stay below it. Between the two: 0.51 ₾ (11%), before your costs."
- With 1 shop: "We know only one price. We cannot say what others ask."
- A line of facts to check: how many you can buy, best-before date, guarantee, receipt. **No profit, no amount to buy, no "buy this".** We do not know who would buy.
- With "Check it first" (4.1): no amount, only the question if it is the same thing.
- In lists the order "Largest difference between shops": from the cheapest to the next cheapest.

**To store**: the usual price, how much is saved per piece, the last day of the offer. Without a usual price no saving is named: "We do not know its usual price yet. The shop says it was 1.60 ₾." Only for what keeps: the kinds carry a mark (drinks, canned food, coffee, tea, rice, washing, paper). Milk and bread never get it.

Shops whose terms allow private use only (7.2) are never in "To resell" and its order.

---

## 6. Screens

The same style as today: white space, one blue, large clear numbers, light and dark, from 375 px. Yellow and red only for problems, never to push somebody to buy. No countdowns.

### 6.1 Menu
Five entries, as today, so the bar of the phone stays.

| Menu | Content |
|---|---|
| **Home** | 6.2 |
| **Shops** | 6.4. New goods, all kinds and shops, New Year |
| **Second-hand** | The home page of today without changes. At its top links to **Check a price**, **Prices**, **My purchases** |
| **My list** | 6.6. What is watched in shops, and the watch list of second-hand |
| **Settings** | As today, plus "What I want to see" |

All old addresses stay. An old address of the home page with a budget or a city opens "Second-hand". The number at the top right counts finds of both.

### 6.2 Home
```text
What do you want to buy?
[ milk, cola, winter jacket, drill, Prius                       ]

My list                                               Open my list
  Cola, 2 l        3 ₾ or less     Now 1.99 ₾ at 2 Nabiji    Reached
  TV Samsung 55    tell me a good price      Now 1,399 ₾     Waiting

New Year                                                  See all
  [Trees 41]  [Lights 120]  [Decoration 260]  [Table]  [Presents]

Worth a look in shops                                     See all
  We began on 4 December. From 18 December we can judge prices that
  fall from then on. Offers that run already: only other shops can
  show if they are good.
  Milk, Atena, 1 l              2.99 ₾     2 Nabiji, until 8 Dec
  29% less per litre than the middle of 23      Too early to say
  ...5 lines

Ends in the next 3 days                                   See all
Second-hand: good deals                                   See all

Change this page
```
- Each block has at most 5 lines and one link. **A block without content is not shown**, and nothing is filled up with weak things. "My list" begins as one line: "Tell me when something is cheap enough: add cola, a TV, a jacket."
- **The dates are computed**: the day of the first shop price in this database, and 14 days later. They are no fixed text, because the upgrade can come later than this plan. The text goes away after 30 days.
- The search takes English, Georgian and Georgian in Latin letters: "milk", "რძე", "rdze", "coca cola", "კოკა კოლა". Enter opens a kind or a product only when it was typed exactly, else the list of results. An unknown word shows the kinds and "Add a price yourself". Other ways to write Georgian in Latin letters are tried when nothing is found: "qurtuki", "yveli", "wyali".
- "Worth a look" shows at most two things of one kind or shop, as long as there are others.
- **Change this page**: each block with a switch and the buttons "Up" and "Down", and "As it was at the beginning". Saved at once, for all browsers of this PC. The search cannot be switched off.

### 6.3 New Year
From 1 December to 14 January on the home page and in Shops. After that the block hides by itself, and its goods stay in their kinds. Before 15 December the page opens with the tree, later with the table.

| Part | What |
|---|---|
| Tree, lights, decoration | The kinds of "New Year" |
| Table | What keeps until then: drinks, sweets, canned food, coffee. From 24 December also fresh food |
| Presents | Toys and books first. Phones, watches and sports goods when their shops are read (slices 3 and 6). A field "up to ... ₾" |
| Warm clothes | Jackets, boots, children's clothes, in my size |

- Each part has the same filters as a kind page. "Show everything" also counts everything in the parts.
- **"Still valid on 31 December"** is one more filter, only in a part where at least one offer has a last day. Today that is the table, because only ekalata.gov.ge and 2nabiji.ge give one. It takes offers with a last day on or after 31 December. The line above says the truth: "64 offers are valid on 31 December. 210 end before. 90 say no last day."
- The other parts have no such filter and say once: "These shops do not say when an offer ends."
- No "buy now" and no "wait". The facts are the last day, what we saw, and whether it is in stock.
- If no decoration was read yet, the part says which shop will bring it and when.

### 6.4 Shops, and one kind
"Shops" has the search, the tiles of the kinds (those with prices first), "Offers now" over all kinds, and the shops with the age of their prices. A kind opens like this:

```text
Shops > Food and drinks
Milk                                             Tell me when it is cheap
41 prices in 9 shops, read today. Delivery is not included.

[Any shop v] [Any brand v] [Any size v]  [ ] Offers only
Order: [Cheapest per litre v]

 2.75 ₾ / l   Milk, 2.2%, 1 l                             2.75 ₾
              2 Nabiji, online price, today    Too early to say
              Title on the site: რძე 2,2% 1ლ
 2.99 ₾ / l   Milk, Atena, 3.2%, 1 l                       2.99 ₾
              2 Nabiji, online price, until 8 December    Too early to say
              The shop says it was 3.90 ₾
 4.29 ₾ / l   Milk, Soplis Nobati, 2.5%, 930 ml            3.99 ₾
              Nikora, until 9 December    Too early to say
              Offer of the chain, read on ekalata.gov.ge.
              Not every branch may have it

 Size not known (3)
 Older than 7 days (6)
```
- **Order**: goods with a size begin with the cheapest per unit, the others with "Best first". Also: lowest price, ends first, largest difference between shops, largest discount as the shop says.
- **Filters** fit the kind. Clothes and shoes: for women, men, children; size; brand. Building goods: piece, m², set. All: shop, price, brand, offers only, words to find. They stay in the address, so a page can be a bookmark.
- **Sizes** stand as the shop writes them, without conversion. With a size filter only goods with this size in stock are shown: "38 have no size we know, they are not shown."
- A name is made of facts: kind, brand, size. The original title stands below it, also on My list, on Home and in "Tell me when", because walnuts and tomatoes are both "Fruit and vegetables". When the customer typed it, it says "You wrote: Walnuts". No pictures: we do not store any. The link to the shop shows them.

### 6.5 One product
```text
Pepsi, 0.5 l                                                  0.99 ₾
                                                  1.98 ₾ per litre
Cheapest of 3 shops: 2 Nabiji, until 8 January         Open at the shop
Online price
[Tell me when]   [I saw another price]

Is it a good price?    Good price
  14% below its usual price. Usual: 1.15 ₾, from 24 days.
  The next shop asks 1.25 ₾.
  The shop says it was 1.60 ₾. We have never seen this price.

Where                  Now      Per litre   Seen
  2 Nabiji             0.99 ₾   1.98        today, until 8 January
  Zgapari              1.25 ₾   2.50        yesterday
  Europroduct          1.30 ₾   2.60        3 days ago

Price history          one line per shop, gaps where we did not look
To resell              (5)
The same in other sizes:  2 l 1.98 ₾ per litre
```
- The chart draws only what was seen: steps, and a gap where we know nothing. Until there are two days: "One day so far. The line begins tomorrow."
- Each line of "Where" has the words of 3.4 and its own link.

### 6.6 My list, and "Tell me when"
```text
Tell me when
  What      [ Cola                       v]   one product or a kind
  Brand     [ Any                        v]
  Size      [ 2 l                        v]
  For       [ Any                        v]   clothes and shoes only
  Costs     ( ) a good price
            (o) [ 3.00 ] ₾ or less   (o) each  ( ) per litre
  Where     [ Any shop                   v]

  We know 4 prices now. The cheapest: iCola, 2 l, 1.99 ₾ at 2 Nabiji.
  Do you mean one brand? Choose it above.
                                              [Cancel]  [Add]
```
- It takes over the filters of the page: brand, size, for whom, shop.
- **The form shows what there is now, before saving.** It says how many prices we know and names the cheapest of all. It does not say that they "fit": they can be above the amount. With "a good price" it says "The cheapest good price". So the customer sees at once that "cola" also means iCola, and that 3 ₾ is already reached.
- What is true already is shown on My list as "Reached" and sends nothing.
- **The rule is for the line on My list, not for one product.** A message comes when the cheapest current price that fits the line goes from above the target, or from no price at all, to the target or below. This is also so when we see this product or this shop for the first time: an offer in ekalata or in the reduced goods of Dressup often has no earlier price with us.
- The next message comes only when the cheapest price is lower again, or after it was above the target or missing in between. The same offer in the same shop is told once, also when we could not read the shop for some days.
- "A good price" uses the verdict of 4 in the same way: from no "Good price" in the line to one. "Check it first" is none. On the first days the form says: "Other shops can show a good price now. Our own history can from 18 December, for prices that fall from then on. An amount works at once." The date is computed as in 6.2.
- An amount also counts for a price with "Check it first", and the message says these words.
- Only current prices that the app read. Sold out, for members only, "Check the size" and typed prices give no message.
- The message has the product, the price, the shop, the last day and the link. In the app always, by Telegram when it is connected. If not, the form says "You see it here in the app".
- Each line shows the cheapest now, the target and when we last looked. It can be changed, paused and deleted. **What is on the list is read first** each day.
- Below it, the watch list of second-hand with its own rules, as today.

### 6.7 What I want to see
One page in Settings. Everything empty = everything is shown. The app never asks for it. After the first visit the home page has one line with a link, which can be closed for good.

| Setting | At the beginning | What it does |
|---|---|---|
| Kinds | All | Home, New Year and "Offers now" show only these. They are read first |
| Shops | All | Others are hidden there. They are still read, and still count in comparisons |
| Words I do not want | None | Goods with this word in their title are hidden. Titles are mostly Georgian, so it is the Georgian word, also in Latin letters: "ბეწვი" or "betsvi" hides "ბეწვის" and "ბეწვით" too. Or a brand. The English "fur" hides nothing there |
| Clothes and shoes for | Women, men, children | A group that is switched off is hidden on Home, New Year and "Offers now" |
| My sizes | None | Preset of the size filter. Each group has its own: see below |
| A good price is at least ... % lower | 10 | The limit for "Good price" in 4.1, from 5 to 40. All verdicts are computed again |
| Home page | All blocks in the order of 6.2 | The same as "Change this page" |

```text
My sizes          Clothes              Shoes
  Women           [ S ] [ 36 ] [+]     [ 38 ] [+]
  Men             [ L ] [+]            [ 43 ] [+]
  Children        [ 128 ] [+]          [ + ]
```
- A size counts only in its group: a woman in S and a man in L do not get the women's L. **An empty field filters nothing**, here the children's shoes. Goods for women and men take the sizes of both.

**The other limits are fixed** until the look in January: 14 and 30 days, 7 days for a current price, 5% for "Cheaper elsewhere", 40% for "Check it first". They depend on each other and on how often we read, and nobody has seen them with real prices.

**A choice is always visible and can be lifted**: "Only what you want to see. Show everything". On Home it stands above the parts, on Shops at "Offers now", also when nothing is left to show. The search and a kind that is opened directly always show everything, only the size filter is preset.

### 6.8 Settings, Sites
Three groups: **Shops**, **Second-hand**, **Others** (rates, statistics). For each shop site:
- On or off. The 10 sites of the first group are on.
- **How often**: every day, every second day, once a week. At the beginning every day.
- Pages a day: the numbers of `research/shops.md`, for example 40 for 2nabiji.ge and 2 for ekalata.gov.ge (one page, and one more only after an error). More is possible with the warning of today. The pause is 5 seconds or more.
- Pages used today, how many products, when a full round is done ("everything in 5 days"), the last error, the link to the site.
- **The choice shows its price.** When a full round takes more than 7 days: "A full round takes 10 days. Part of the prices will be older than 7 days. They are grey, and they count for no verdict and no message."
- A refusal stops the site as today. Only the user continues it.

Two lines for what is off limits, with the names, so nobody looks for a switch: "Not read, because the shop forbids it: ..." and "Not read, because the site refused us: superstore.ge, shop.aversi.ge, gulf.ge, referenceprice.moh.gov.ge".

**Settings, Data** gets two more files to save as CSV: products with their current prices, and the whole price history of the shops.

---

## 7. Anything: a shop that we do not read

### 7.1 Type a price (0.7)
"I saw another price" on a product, and "Add a price yourself" in Shops and after a search without result.

- Clothes and shoes have no field for the size, because 43 is no amount. It can stand in the name. For other kinds the unit follows the kind.
- Fields: what it is, kind, size, price, for one piece, kg, litre, m² or set, shop, day. Optional: brand, barcode, last day of the offer, link. The app never opens the link.
- The answer comes at once: how this price stands against the prices we know, for example "Cheaper at 2 Nabiji: 1.99 ₾".
- Marked "Your price". It has a history when it is typed again. It is shown in the list of shops, but it never changes a verdict about another price.
- When nothing could be matched, the app does not say that it knows no other price. It shows up to 5 things with the same words ("Perhaps one of these is the same"), else a link to the kind.
- The kind is filled in from the name until the customer chooses one.
- A mistake can be deleted, also a price that was saved with the extension (7.2). When it was the only price of its product, the product goes too, and the page of its kind opens.
- **This works for everything that can be sold**: the market, the pharmacy, tires, a price in a branch, a shop that forbids programs.

### 7.2 Save this page, for shops (0.7)
The extension also works on an open **product page** of a shop, and on a **list** that carries its products as standard data: schema.org `Product` or `ItemList`, or the price tags of OpenGraph. As in version 0.6: one click, nothing is opened or asked, nothing is stored before "Save".

- The window shows name, brand, price, code, size and shop. It asks for the kind (with a guess) and **what the price is for**: piece, m², kg, set. Domino and Gorgia give only a number for laminate in their standard data, and mean 1 m². Cheese without a size in its name has no answer chosen either, because it can be the price of a kilo.
- The price must also stand visibly on the page. If not, or if there are two different ones, nothing is saved. The price is the amount in the largest letters. Amounts of instalments and crossed-out amounts are never the price.
- Kept: the fields named above and the link. Never the seller field, reviews, texts and pictures. The shop is the address of the site.
- Used things are refused with "This looks second-hand".
- For a new shop one tick: "I looked at the rules of this shop. They do not forbid it." With the link to the start page of the shop, because we do not know where its rules are.
- After "Save" the window says whether it is a good price, with the reasons.
- **The app does not look again.** "You saved it on 4 December." After 7 days it is an old price, until the page is saved again.

| Site | Save this page |
|---|---|
| Sites that forbid any copying, or programs: kiabi.ge, petfood.ge, psp.ge, gpc.ge, bigdeal.ge, wissol.ge, carrefour.ge, veli.store, **also extra.ge and amboli.ge** | No. The window names the reason and offers "Type a price" |
| Private use only: jysk.ge, lcwaikiki.ge, voulez-vous.ge | Single product pages, with the note "For your own shopping only". Not in "To resell". Only lcwaikiki.ge is known to have standard data |
| Sites that refused us on 4 December: superstore.ge, shop.aversi.ge, gulf.ge, referenceprice.moh.gov.ge | No. The window says "This site refused our program" and offers "Type a price". We stop with a site that refuses, and nobody has read its terms. The marketplaces of version 0.6 refused too, but for them the user chose this way |
| The marketplaces of version 0.6 | As today, as second-hand |
| All others | Yes, when the page has standard data |

extra.ge and amboli.ge are "only by hand" in the research. Their terms, by the same table, forbid reproducing any part, so "by hand" means typing here.

### 7.3 Adding a shop by its address (not in 0.7)
The idea: paste an address in Settings, the app reads robots.txt, tries one page, shows 5 products, and reads the shop from then on. **Not now:**

1. **It would bring little.** In the cut samples of 23 shops, 9 had a price as standard data on a product page. On lists only pricechek.ge had one, and it is built anyway. Without lists it is one request for each price.
2. **robots.txt is not the permission.** Of the 13 shops in 7.2 that forbid or limit us, 12 do it in their terms. Only Carrefour does it in robots.txt. A program cannot judge terms, and the customer would believe that "allowed" was checked.
3. A wrong unit or an instalment price would come in every day without anybody looking.

What we do instead: Sites has "A shop is missing?", which leads to 7.1 and 7.2. Later, in this order: follow one saved product page and read it once a day when robots.txt allows it and the customer has confirmed the terms, then whole shops by address. Adding a shop in the code stays small: one reader and its samples.

---

## 8. Which shops, and what they bring

How each site is read, and its pages a day, are in `research/shops.md`. The order of work is the one of section 11. For the customer it means:

| Kind | From | Honest limit |
|---|---|---|
| Food, household | ekalata.gov.ge (16 chains), 2nabiji.ge, europroduct.ge, online.zgapari.ge | No prices per branch. A full round of 2 Nabiji takes 5 days, the daily goods (milk, bread, eggs, butter, cola) come every day |
| Fashion | dressup.ge, topsport.ge | Much at Dressup, but only the part named below. There we see mostly reduced goods, so we rarely learn the price without the discount. Few discounts at Topsport. No LC Waikiki, no Kiabi |
| Electronics, appliances | pricechek.ge | Falls of 18 shops. Single models only when they are on My list |
| Tools, home, New Year | domino.com.ge, gorgia.ge | No floors and tiles from Gorgia, the unit is not known in its lists |
| Books, toys, presents | biblusi.ge, toys also from dressup.ge | The cards of Biblusi say no kind, no stock and no last day. The kind comes from the words of the name, else it is "Other presents" |
| Tires, medicines, pet food, most perfume | Nobody lets us read them | Type a price |

**Each shop has a fixed list of pages, and a full round takes at most 6 days.** A price counts for 7 days, so one day is left when the PC was off. What does not fit is not read, and Sites says so. Reading everything in turn would be worse: most prices would be old at any time.

**Dressup** has 534 pages of reduced goods. At 30 pages a day that is 18 days. So we read at most 180 pages in one round:

| Pages of dressup.ge | At most |
|---|---|
| Coats and jackets for women, reduced (9 pages on 4 December) | 10 |
| Coats and jackets for men, reduced | 10 |
| Shoes and boots for women, reduced | 20 |
| Shoes and boots for men, reduced | 20 |
| Clothes for children, reduced | 25 |
| Shoes for children, reduced | 15 |
| Toys, reduced | 15 |
| New Year, all goods (27 pages on 4 December) | 30 |
| Kinds that the customer chose or has on My list, for example dresses or bags, reduced | 35 |

- Sites says it in words: "We read winter clothes, shoes, children's clothes, toys and New Year goods, about 5,000 of 21,000 reduced products. Choose a kind to read it too."
- Only the first two numbers in brackets were seen. If a category has more pages than its limit, we read the first ones and say so. If a category does not have the filter for reduced goods, we read its normal pages within the same limit.
- What the customer chose comes first. If it needs more than 35 pages, the groups that they did not choose get fewer.

**New kinds in the common tree.** Second-hand keeps its own counts, so "All 17 kinds" there does not grow, and nothing offers a live check of used bread.
- **Food and drinks**: bread, milk, other dairy, eggs, meat and sausage, fish, fruit and vegetables, rice pasta flour and sugar, oil and sauces, canned food, coffee and tea, cola, other soft drinks and juice, water, beer wine and spirits, sweets and snacks, frozen, baby food.
- **Household and body care**: washing, cleaning, paper goods, body care.
- **New Year**: trees, lights, decoration.
- **Presents**: "Other presents", for goods of Biblusi whose name does not say what they are. Toys and books use the kinds that exist.
- Below Clothes: jackets and coats, and what the shops need besides. The other goods use the kinds that exist.
- A product gets its kind from the category of the shop, and from words when that is too wide: ekalata has Pepsi under "other food". No fit: "Other" of its group, never a guess between two kinds.
- No tobacco.

**Order on the first day**: ekalata.gov.ge (one request), the daily goods of 2 Nabiji, winter jackets and boots, New Year goods, the newest offers of Biblusi, the discounts of pricechek.ge, then the rest. Some prices are there after the first minute. All first pages of one day are about 240 requests.

---

## 9. Empty states and errors

| Case | Text |
|---|---|
| Just installed, reading runs | "We are reading the first shop. The first prices come in a minute." With the number so far |
| Started with `-NoCollect` | "Reading is switched off. Start the app with scripts\start.ps1 to get prices." **The app of the user runs this way today**, so the upgrade must start it without this option |
| A kind without prices, its shop is in the plan | "We read this kind at 2 Nabiji, probably on 7 December." Plus "Add a price yourself" |
| A kind that nobody lets us read | "The pharmacies do not allow us to read their prices. Type a price you saw." |
| Filters hide everything | "Nothing in size M under 100 ₾. 14 without the size." With a button to remove each. The customer's own sizes count as a filter: "Nothing with: your sizes (XS)" |
| What the customer wants to see hides everything | "Everything here is hidden by what you want to see", with "Show everything". Never "No prices here yet" |
| No good price | "No price that we can call good today", why, and below it the facts of 4.2 |
| Shop refused us | "dressup.ge stopped us on 5 December. Its prices stay until they are 7 days old." On the pages of its kinds, and in Sites. No red banner elsewhere |
| Page looks different now | "We could not read 2nabiji.ge today. Its page has changed." Old prices stay with their date, nothing becomes sold out |
| Offer ended, not read since | "The offer ended on 8 December. We have not looked since then." |
| Sold out | "Sold out at 2 Nabiji", below the others, never the cheapest |
| Number not clear in a form | The field asks, as today. "3,5" is 3.50 |

## 10. Words

| We say | We do not say |
|---|---|
| Good price | Good deal (that is second-hand), bargain, super price, last chance |
| The shop says it was 5.15 ₾ | Was 5.15 ₾, −23% as a badge |
| Usual price | Median, baseline, reference price |
| Too early to say | Not enough data points, unknown |
| Cheapest of 3 shops | Best price (nobody knows all shops) |
| Until 8 December | Only 4 days left! |
| Tell me when | Create alert, rule, trigger |
| Kind, shop, product | Category, retailer, SKU |
| Your price | Manual entry |

---

## 11. Slices

In the order of use. Every slice can be used alone. **Price history is stored from the first slice on**, because each day without it moves the first verdict by one day.

Version 0.7 is ready when slices 1 to 6 are done. If time is short, leave out in this order: lists in the extension, "Once a week" and "every second day", topsport.ge, then "Save this page" for shops as a whole ("Type a price" stays and works for everything). Never leave out biblusi.ge, the toys of Dressup, or the honest texts of 3.4, 4 and 9.

### Slice 1: Where is milk cheapest?
The three first sites (ekalata, 2 Nabiji, Dressup), products and prices with history, kinds, the new menu, Shops, kind page, search, sites in groups with limits.
- [ ] After a start on a copy of the data the first prices are there within 2 minutes, without any setting.
- [ ] "milk", "რძე" and "rdze" open Milk. The first line is the cheapest per litre. Compute five lines by hand: they are right.
- [ ] "cola", "winter jacket" and "coca cola" lead to fitting goods.
- [ ] Open five prices of 2 Nabiji and five of Dressup at the shop: price, size and last day are the same. A price for members is not shown as the price.
- [ ] Compare five prices of ekalata with the page of the chain on ekalata.gov.ge, where the link leads. They say "Offer of the chain", never "Online price".
- [ ] With made-up data: an offer that 2 Nabiji marks as online only says "Online only".
- [ ] The list of pages of each shop fits in one round of 6 days or less, Dressup with at most 180 pages. After one week: every page of the list was read again within 7 days.
- [ ] Jackets with size M: the first five have M in stock at the shop.
- [ ] An old price stands as "The shop says it was". No page says "Good price" on the first day without 2 other shops.
- [ ] Second-hand shows the same numbers, normal prices and verdicts as before. "All 17 kinds" is still 17.
- [ ] In Sites a shop is switched off. It is not asked any more, and its prices stay with their date.

### Slice 2: New Year
Domino, Gorgia and the cards of Biblusi, the kinds of New Year, the page of 6.3.
- [ ] A tree up to 100 ₾ is found with three clicks from the home page.
- [ ] "Presents" with up to 50 ₾ shows toys and books, from Biblusi and from Dressup.
- [ ] In "Table" the filter "Still valid on 31 December" shows only offers with a last day on or after 31 December. The number without a last day is said. Milk until 30 December is not shown.
- [ ] "Tree, lights, decoration" and "Warm clothes" do not have this filter. They say that these shops do not name a last day.
- [ ] Laminate says "per m²". Gorgia goods that are only in a branch say so.
- [ ] With the clock of a test on 15 January the block is gone from the home page.

### Slice 3: Is the discount real?
Europroduct, Zgapari and pricechek, the same product over shops, product page, verdicts, "To resell", CSV.
- [ ] One drink with the same barcode in two shops is one product with two prices. 2.5% and 3.2% milk are two.
- [ ] 2 Nabiji on its own site and on ekalata is never counted as two shops.
- [ ] With made-up days: a price that fell after 20 days is "Good price". A price that was raised for 5 days and then "reduced" is not good.
- [ ] A shop that says "−40%" since our first look is "Too early to say" on day 20 and "Normal price" on day 31.
- [ ] The milk of 4.1: too early on 18 December, and on 31 December at 5.15 ₾ it is not "Above its usual price".
- [ ] With made-up prices: the same barcode for 1.00 ₾ and 2.00 ₾ in two shops is "Check it first". It has no amount in "To resell" and is last in "Best first" and in "Largest difference between shops". The shop with 2.00 ₾ does not say "Cheaper elsewhere".
- [ ] A price that halves in one shop is "Check it first" on the first day, and "Good price" when the next look on a later day shows the same.
- [ ] A price per m² is never compared with a price per piece or set.
- [ ] A fall of pricechek.ge always has this name next to it.
- [ ] A product with one shop has no amount in "To resell".
- [ ] The CSV opens in a table program with Georgian letters, and has every price that the product page shows.

### Slice 4: Tell me when
My list, targets, messages, reading what is on the list first.
- [ ] "Cola, 2 l, 3 ₾ or less" takes less than half a minute. Before saving the form shows what fits now.
- [ ] A target that is reached already sends nothing and says "Reached".
- [ ] With made-up prices: a fall below the target gives one find at the top right. The same price on the next day gives none.
- [ ] With made-up prices: a cola offer of a shop and a product that we never saw before, at or below the target, gives one find. So does the first price for a line that had none.
- [ ] The shop could not be read for 8 days and then shows the same offer: no second find.
- [ ] "A good price" gives no find for "Check it first".
- [ ] Without Telegram the form says where the message appears.

### Slice 5: My home page
"What I want to see", "Change this page", all blocks of 6.2.
- [ ] Without any setting the home page is useful on a phone (375 px) and on a computer, and nothing is too wide.
- [ ] Move "Second-hand" to the top, switch off "Ends soon", reload: it stays. "As it was at the beginning" brings back everything.
- [ ] Choose only food. Home shows only food and says so. "drill" in the search still finds drills.
- [ ] Sizes: women S, men L, children's clothes 128, children's shoes empty. Men's S and women's L are not shown, and all children's shoes are.
- [ ] Set "A good price" to 20%: a price that is 15% below the usual one is "Normal price" now.
- [ ] A forbidden word hides a product on the home page. Removing the word brings it back.
- [ ] Everything works with the keyboard alone.

### Slice 6: Anything
Type a price, "Save this page" for shops, then topsport.ge.
- [ ] Type a price for a tire. It is found in the search and says "Your price".
- [ ] Type 3.20 ₾ for a cola that costs 1.99 ₾ at 2 Nabiji. The answer names 2 Nabiji.
- [ ] With made-up pages: a product page with standard data is recognised, a price that is not visible on the page is refused, a page of a site that forbids it or refused us (superstore.ge) is refused with its reason.
- [ ] Nothing is stored before "Save". The extension asks the shop for nothing. The saves of version 0.6 still work.
- [ ] A person tries one real product page of a shop whose terms they have read. Until then the page says "Not tried on a real shop page yet".

### For every slice
- [ ] No name, phone, picture or description of a site is in the database or the log.
- [ ] Each site got at most its pages of the day, with 5 seconds or more between two. A refusal stopped it.
- [ ] Looked at in light and dark, at 375 and 1280 px.

**14 days after the first reading** look at real numbers: which sites refused, how many verdicts come from other shops, how many "Check it first" are errors and how many are real, and if 20 "Good prices" are right. **After 35 days**, in January, the offers that ran at the beginning have a verdict too: how often was the percent of a shop true? Change the limits of 4.1 then, not before.

---

## 12. Not built, with the reason

| Idea | Why not now |
|---|---|
| Adding a shop by its address | 7.3 |
| "My whole basket is cheapest at ..." | Needs the same products in all shops. Only 3 of the food sites have barcodes. A basket with gaps would name the wrong shop. My list shows the cheapest place for each thing |
| "The discounts of this shop are real in 3 of 10 cases" | The best use of our history, but it needs a month. The data is stored from the first day |
| New price against used price by itself | Needs the same model for sure. The link "New ones in shops" does the job for now |
| Profit for new goods, how many to buy | We do not know the demand. A number would be invented |
| Join two products by hand, or split them | Wait and see how often the strict rules are too strict |
| Prices of one branch, delivery costs, city | No site gives them in what we read |
| Prices only for members | Not everybody has the card, and a lower price would be promised |
| Zoommer, Alta, Kontakt, Agrohub, fuel, auctions | Can be read, later. Their best discounts are partly in pricechek.ge |
| Pictures | We store none |
| Conversion of clothes sizes | Every brand is different. A wrong size costs more than it helps |
| Reading the receipt, scanning a barcode | Needs the phone, and the app runs on the PC only |
| Season and "lowest of the year" | Needs a year |
| Buying, carts, accounts, coupons | Never |

## 13. Decisions made without asking

The user is away. These can be changed. The 10% and the sites are settings, the others need a change in the code.

1. The 10 sites are on from the start, every day. The user asked for data now, and the research found no ban for them.
2. Prices in shops are kept completely apart from second-hand.
3. The menu changes: Check a price, Prices and My purchases move below Second-hand, because five entries fit on a phone.
4. "Good price" needs 10% (a setting), and 14 days or 2 other shops. An offer counts as the usual price only after 30 days. Strict, so December shows mostly facts and few verdicts.
5. Current means 7 days, and each shop gets only as many pages as fit in a round of 6 days. For Dressup this means about a quarter of its reduced goods, chosen for winter and New Year.
6. Private-use-only shops: single pages with the extension, never for resale. extra.ge and amboli.ge only by typing.
7. New Year lasts until 14 January, the old New Year.
8. A price that is more than 40% lower is a question first, not a good price. Some real half prices wait for a second look, or stay a question. A wrong one would cost a reseller money.
9. Sites that refused us are not saved with the extension either.
10. biblusi.ge comes early, in slice 2, because presents are part of New Year.

## 14. Not known yet

- Nobody has read these sites for more than one day. Some can refuse.
- How many products match between shops. The samples are too small to say. If it is few, the kind page still works and "Good price" comes only from history.
- Whether ekalata.gov.ge keeps the same number for a product when a new offer begins. If not, its history breaks, and the name must join it.
- Whether the words of the shops are enough to find the kind, the size and the brand. Every reader needs a count of "not recognised" in Sites.
- Whether the filter for reduced goods works in every category of Dressup, and how many pages each has. Seen only for women's coats.
- How often a difference of more than 40% is an error. pricechek.ge showed falls of up to 76% on 4 December, so many of its largest ones will say "Check it first".
- How many goods of Biblusi end in "Other presents".
- What real product pages look like to the extension. The samples are cut, and no real page was saved.
- All texts here are a plan. No customer has seen them.
