# New sources: what is allowed and what it gives (2026-12-03)

Method: robots.txt and the terms of each site first, then at most 4 further requests per site. Plain requests as `PersonalPriceReader/1.0`, no cookies, no login, at least 3 seconds apart, stop after a refusal. Pages of sites that refuse (myauto, mymarket, myparts, myhome) and of ss.ge were not requested. "(unverified)" = not seen directly. Counts are what the site showed on this day.

## Result in short

- **Later on the same day autopapa.ge refused the app.** Its first request (06:42, the same address, `PersonalPriceReader/1.0`) got a Cloudflare challenge (403). The app stopped it, nobody asked again, and it starts as stopped in a new database. What stands below about autopapa.ge is what its pages gave during the research.
- **Two sources can be added: autopapa.ge (16,106 cars) and gancxadebebi.ge (4,577 ads of goods in 66 categories).** The connectors are built and tested with recorded pages. gancxadebebi.ge is on (see "How they were switched on").
- **They do not give the whole market.** The goods market is on mymarket.ge (about 163,900 ads, seen 2026-12-02). It refuses the app. The permitted goods source has under 3% of that number, and much of it is unusable: see the next section.
- **Cars were the only category with enough data from a permitted source.** Since the refusal of autopapa.ge there is none.
- Wheels, rims and most furniture stay without usable prices.

## What the permitted sources cover

| Category | Source | Ads | What can be done with it |
|---|---|---|---|
| Cars | autopapa.ge | 16,106 in Georgia | Good: make, model, year, mileage, engine, fuel, gearbox, customs state, city, price. 10 cars a page |
| Property | ss.ge | known from earlier research | Good fields, but the site limited the app after a few dozen pages: 10 pages a day. Stopped at the moment; only the user continues it |
| Phones | gancxadebebi.ge | 158 | Weak. Page 2 already starts with ads of December 2025, so at most the 30 of page 1 (not seen) can be recent. On page 2, 29 of 30 had a price |
| Computers | gancxadebebi.ge | 312 | (pages not seen) |
| Furniture | gancxadebebi.ge | 673 | **No prices: 0 of the first 30 ads have one** |
| Antiques and collections | gancxadebebi.ge | 191 | (pages not seen) |
| Car accessories, dismantled cars | gancxadebebi.ge | 170 | Few prices, seen on localiba.ge, which has the same ads |
| Clothes | gancxadebebi.ge | 134 | (pages not seen) |
| Trucks | gancxadebebi.ge | 125 | (pages not seen) |
| Construction machines / building materials | gancxadebebi.ge | 117 / 233 | (pages not seen) |
| Fridges / vacuum cleaners / washing machines | gancxadebebi.ge | 94 / 33 / 28 | (pages not seen) |
| Musical instruments / bicycles / sport | gancxadebebi.ge | 116 / 43 / 54 | (pages not seen) |
| Motorcycles / boats | gancxadebebi.ge | 27 / 16 | (pages not seen) |
| Laptops, TVs, games, photo, audio | gancxadebebi.ge | 36 TVs, 31 games, 94 photo, 42 audio | Laptops have no own category |

**Categories that stay without usable data:**

- **Tires and rims (wheels).** No permitted source has a category for them, except moedani.online with 117 mostly old ads (June 2025 and March), which is not read for the reason below.
- **Furniture, chairs, tables, beds.** Ads exist, prices do not.
- Car parts by car model (myparts.ge refuses), tablets, smart watches, strollers, car seats, e-scooters, fitness, winter sport, generators: no own category on a permitted site.
- Flats and houses outside ss.ge's 10 pages a day.

Until mymarket.ge can be read again, "good deals on everything" is not possible from permitted Georgian sources. The entered-item check in the app still works for wheels and chairs, because it needs only what the customer types.

## Classifieds

| Site | robots.txt and terms | What was seen | Decision |
|---|---|---|---|
| **autopapa.ge** | Lists allowed; only `/get_vin/` is forbidden; crawl-delay 1. `Content-Signal: search=yes, ai-train=no, use=reference`, and about 30 crawlers, most of them for AI, are shut out by name. The public agreement and the market rules say nothing about automated reading. There are no separate terms of use for the website | 16,106 cars, 1,611 pages | **Built.** The app is no AI crawler, trains nothing and keeps facts and a link. Never send its pages to an AI service |
| **gancxadebebi.ge** | Everything allowed. The rules page has no ban on automated reading; the site itself offers RSS | 4,577 goods ads (without property, cars, services, jobs) | **Built** |
| localiba.ge | Same operator and engine | All 24 ad ids on its first page are the ones of gancxadebebi.ge | Not added: the same ads would count twice |
| moedani.online | Lists allowed. No terms of use found, only a privacy policy | 48,361 ads: 11,456 home and garden, 445 phones, 117 tires and rims | **Not built.** The newest are mostly new goods that shops import in bulk, about two thirds of the first 45 phones look like shop ads, and the cards do not say new or used. Shop prices would mix into used prices |
| unlim.ge | The terms forbid it | | Not built |
| minda.city, baraholka.ge | Same site; the terms forbid it | | Not built |
| citymarket.ge | Terms link answers 404 | About one ad every 1-2 days, partly spam | Too small |
| market.ge | | A business directory | No source |

A web search found no other Georgian site for second-hand goods. madloba.info names only Mymarket, SS, Myhome and Myauto as the main ones.

## Shops: new prices only

Nothing is built. The app has no place for a "new price" next to the used market, and a shop price stored as a listing would spoil the normal price. `docs/PRODUCT.md` puts shops in a later phase.

| Shop | Terms | What a connector could use later |
|---|---|---|
| veli.store | **Forbidden**: no devices or programs whose purpose is to get information from the website | Nothing |
| extra.ge | No word about automated reading found. robots.txt forbids further pages, sorting and filters | Only the first page of a category |
| alta.ge | Nothing found by keywords | `__NEXT_DATA__`, `pageProps.initialListingData.products` (16): name, price, previousPrice, route |
| zoommer.ge | **Not read**: the address found on the page answers 404 | `__NEXT_DATA__`, `pageProps.initialFilteredProducts.products` (28): name, price, barCode |
| ee.ge | Not read | No list of products found in the page data |
| breezy.ge | Not read | Phones and laptops, with an outlet and trade-in. Category pages not seen |

## autopapa.ge: how it is read

- `https://autopapa.ge/ge/usd/search?order=date_desc&page=N&s[country_id]=2` (2 = in Georgia). 10 cars a page.
- **One car can be asked for:** `&s[brand_id][]=69&s[model_id][]=1590&s[year_from]=2015&s[year_to]=2018`. Tried on 2026-12-03: the make alone gives 2,826 cars and 10 of 10 on the page are Toyotas. Make, model and years together give exactly 19 cars on 2 pages, and all 9 on page 2 are a Prius of these years. So a live check of one model reads that model until the end.
- The app sends the make and the model only when exactly one is chosen. Two makes or two models at once, and only one end of the years (the other is sent as 0, like the form of the site does), are (unverified). Other filters of the form (fuel, price, gearbox, steering side) are not sent.
- The ids of the makes and models are in every page (script `rd-pick-config`). The app has a copy from 2026-12-03 in `AutoPapaData.cs`. A model that came later is read with its make.
- The cars are in the page as JSON-LD (`SearchResultsPage`, `mainEntity.itemListElement[].item`): name, url, brand, model, year, mileage in km, engine in litres, fuel, gearbox, price. No price: negotiable.
- From the HTML card next to it: city, customs state ("განბაჟებული" or "განუბაჟებელი"), **side of the steering wheel** (the line with the title "საჭე": "მარცხენა" left, "მარჯვენა" right), paid place ("TOP n"). **The card also has phone numbers. They are dropped before anything is stored.**
- **Cars with the wheel on the right usually sell for less** (general knowledge, not measured here), and they are not rare: 1 of the 9 cars on that Prius page is one. A listing has no field for it yet, so these cars stay in the raw files (`rightHand`) and are **not stored**. A car without the line is counted as not readable. myauto.ge has the same value (`right_wheel`) and the same rule.
- The address with `usd` gives USD prices. The site converts between currencies and does not say which one the seller typed. Most amounts seen were round in USD, some were not (8,531 and 23,809), so some sellers probably type GEL. If a seller typed GEL, a change of the exchange rate can look like a small price change.
- "Newest first" is the label of the order. Page 2 had cars with photos of February 2026, so the order is **not confirmed** (unverified). There is no date per car.
- Cars by make on the first page: Toyota 2,872, Hyundai 1,986, Subaru 1,663, Kia 1,530, BMW 1,506, Chevrolet 1,047, Mercedes-Benz 1,003, Volkswagen 796, Lexus 726, Ford 501, Nissan 411, Honda 320. New: 75 a day, 637 a week.
- The same car can also be on myauto.ge. The list has no VIN.

## gancxadebebi.ge: how it is read

- `https://gancxadebebi.ge/ka/განცხადებები/{group}/{category}?page=N`, 30 ads a page, from the HTML. Tested: furniture page 1, phones page 2.
- Kept: id, title, price as typed (GEL, USD, EUR), city, date, link. **The description has phone numbers and is never read.** A phone number in a title or link is removed; whether a link changed this way still opens is (unverified).
- The site keeps ads for years. The app takes only ads of the last 180 days, and reads a category only until the first page that ends with an older one.
- The list does not say new or used, nor brand and model. These ads are therefore never grouped with used phones. Goods are only compared with other goods whose condition is also unknown.
- Not read: property (6,238 for sale) and cars (302), because the list has no area, make or year; rentals, services, jobs, events, animals, food, body care; "I buy".

## Permission: what the decision rests on

Read on 2026-12-03 unless another day is given. "Not found" means nobody saw terms, not that there are none. When a site changes one of these pages, decide again.

| Source | robots.txt | Terms | The decision rests on |
|---|---|---|---|
| autopapa.ge | https://autopapa.ge/robots.txt | https://autopapa.ge/ge/page/public-agreement and https://autopapa.ge/ge/page/automarketrules (the links on every page). No separate terms for the website found | The lists are allowed, only `/get_vin/` is forbidden, and the two texts do not mention automated reading. `Content-Signal: search=yes, ai-train=no, use=reference`: **we take "reference" to mean keeping facts with a link to the ad**, not copying texts or photos. This is our reading, not a statement of the site |
| gancxadebebi.ge | https://gancxadebebi.ge/robots.txt | "შიდაგანაწესი": `https://gancxadebebi.ge/ka/დეტალები-შიდაგანაწესი` | Everything is allowed. The rules are only about what may be advertised and paid ads. The same site offers its newest ads as RSS and Atom ("ავტომატურად მიიღეთ ბოლო განცხადებები rss-ით") |
| ss.ge | https://home.ss.ge/robots.txt (2026-12-02, `georgian-sites.md`) | Not found: the text could not be read without a browser | `/udzravi-qoneba*` is allowed. `Content-Signal: ai-train=no, search=yes, ai-input=yes` |
| NBG | Not noted | Not found | The exchange rates are a public JSON address of the National Bank |
| NHTSA vPIC | https://vpic.nhtsa.dot.gov/robots.txt answers 404 | https://vpic.nhtsa.dot.gov/api/ | The page documents the service for programs and says that their use is "controlled by an automated traffic rate control mechanism". The app asks at most 20 times a day |

## Terms about saving listings for yourself (2026-12-03, for "Save this page")

Method: web search in Georgian and English, and pages of third parties. **No page of the marketplaces was opened.** What is said below about their terms was seen only as short parts in the answers of the search, so it is incomplete and (unverified). "Not found" means that we did not see a rule, not that there is none.

| Site | Found | About copying or saving for personal use | Decision |
|---|---|---|---|
| myauto.ge | Rules of use exist (search result `myauto.ge/en/rules`). Parts seen: visiting the site means agreeing to them, the company may end any ad, and may block an IP address after a violation | Not found | Build for personal use |
| mymarket.ge, myparts.ge, myhome.ge | Common terms of TNET for its platforms, myauto.ge too (search result `auth.tnet.ge/en/rules`). A ban on "use or duplication without the prior written consent" was seen, but the search says that it stands in the part about **tkt.ge** and its materials | Not found for these sites | Build for personal use |
| ss.ge | A help page that points to terms and to rules for ads (search result `ss.ge/ka/home/help`). Only rules for people who place ads were seen | Not found | Build for personal use |
| autopapa.ge | Read on the same day, see "Permission" above. No terms for the website | No ban found | Build for personal use |

No search result clearly forbids a person to save facts of listings for their own use. So all are built, and **the interface tells the user to read the terms first**. If the user finds a ban there, that site is taken out of the list of the extension and of the app.

**Law, only as background and no legal advice.** The Georgian law on copyright and neighbouring rights protects the maker of a database ([WIPO Lex, Georgian text](https://www.wipo.int/wipolex/en/text/481332), read with a summarising tool, not by a lawyer). As we understand it: a lawful user of a public database may take out insubstantial parts (article 55), repeated or systematic taking of such parts is not allowed when it unreasonably harms the maker (article 54), and the exception for private copies does not cover electronic databases (articles 21 and 56). So the design stays with the facts of a few pages that a person looks at, and nothing is built that pages on, repeats or collects for others.

## How they were switched on

Both met the rule for "on by default" (robots.txt allows the pages, the readable terms do not forbid it, plain requests worked), so they are sources of the app since 2026-12-03, with 30 pages a day and 3 s between requests. **autopapa.ge no longer meets it since it refused the app.**

- **Steering side**: `ListingAttributes.RightHandDrive`, a part of the kind of a car. The same car left and right has two normal prices. Missing means left.
- **Watched products** that had exactly the old sites of their kind got the new one once. "Apple phones" did not: gancxadebebi.ge never says the brand, so the pages would be used up for nothing.
- **What a site never says** is in `IncompleteOn` of `CategoryCatalog`, and the interface names it at the filter.
- **Search**: the makes and 625 models of autopapa are choices. A model that is only a number counts only next to its make.
- The Sites page says that autopapa.ge has no terms of use for its website.

## Mistakes and limits of this research

- On 2026-12-03, after the review, five more requests were sent: 2 to autopapa.ge (the filters), 2 to gancxadebebi.ge (the address and text of the rules) and 1 to vpic.nhtsa.dot.gov (its documentation). All answered 200. The pages had phone numbers of sellers and were deleted after reading.
- The first pages of extra.ge, veli.store, alta.ge, zoommer.ge and ee.ge were first not counted in the request limit. The counts were corrected; no site got more than 4 counted requests.
- Pages marked "(pages not seen)" have only the count from the first page of the site.
