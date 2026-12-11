# US shops and open price data that may be read (2026-12-11)

Research for 0.14. The question: which US online shops and open price sources may be read by the app, the way it reads Georgian shops. This extends [usa-sources.md](usa-sources.md) (2026-12-07). What that file settled is not repeated: eBay Browse, Best Buy, Woot, Keepa, the affiliate networks and the 34 sites of its section 4 (Amazon, Walmart, Target, B&H, Newegg, StockX, Apple, Dell, Zappos, Nordstrom, Nike, Mercari, Swappa, Home Depot, Lowe's, Macy's, Adidas, GameStop, Micro Center, Costco and others) stay as written there.

**How it was checked.** On 2026-12-11. Plain GET with curl, User-Agent `PersonalPriceReader/1.0` (the app's own name, no personal data), no cookies, no login, no key. At most 3 requests per host: robots.txt, then the terms (or the home page to find the terms link, then the terms), sometimes one products page. A redirect counted as a request. A site that answered 403, a challenge page or nothing was not asked again. Terms pages on another host of the same company (corporate.mattel.com, mattelsupport.com) got their own 1 or 2 requests. Official API pages were read with a web fetch and web search, without a key. About 190 requests in all, to 102 shop hosts. Raw answers are in the session scratchpad only, not kept.

**One rule for all**, the same as for Georgia ([shops.md](shops.md#how-the-terms-were-judged), [market.md](market.md)): robots.txt must allow the pages for `*`; terms that forbid robots, scraping, data mining, copying of any part of the site, or allow only personal non-commercial use, put the site out. Protection of pictures, texts and design only is fine (facts only are stored). No terms found means "can be read slowly", marked as such. 401, 403, 429, a challenge page or no answer is a refusal. This is careful reading, not legal advice.

## 1. Summary

- **102 US shop hosts were checked. 8 qualify.** 18 more have an open robots.txt, but their terms could not be read in 3 requests or were not found (section 4.3). 35 refused, failed or are closed (4.1). 41 are forbidden by their terms or robots.txt, or forbid buying for resale (4.2).
- **Most Shopify stores are out by their own terms.** Of 37 Shopify stores checked, 27 are out by their terms (forbidden reading, or no buying for resale), 4 are unfinished and 6 qualify: Shopify's default terms template says "(i) to spam, phish, pharm, pretext, spider, crawl, or scrape" and "You agree not to reproduce, duplicate, copy, sell, resell or exploit any portion of the Service", and big brands add "personal, non-commercial use only". `/products.json` itself is allowed by robots.txt in almost every store; the terms are what close them.
- **Shopify asks programs to identify themselves.** Every Shopify robots.txt now links to `/agents.md`. It says reading public pages is fine "provided your requests follow the agent-identification guidance", and that "Server-to-server requests ... must use Web Bot Auth" (kith.com/agents.md, read 2026-12-11). The app does not do Web Bot Auth. This is a decision for the owner (section 5).
- **Official open APIs found: 3 useful, all for LEGO**, all needing a free personal key: Brick Owl (store offers, prices in GBP), Brickset (US list price of LEGO sets, 100 calls a day to start), BrickLink (price guide of stock and sales; who may get a key and its terms not read). UPCitemdb gives 100 barcode lookups a day without a key, but its terms were not read. No open price API for electronics, tools, auto parts, tyres, cosmetics, appliances or sneakers was found.

Qualifying sources by kind of goods:

| Kind | Shops that qualify | Open APIs | Honest value |
|---|---|---|---|
| Electronics, cameras | 2: Focus Camera, Monoprice | - | Small. Focus Camera is a real camera dealer; Monoprice sells its own cables, audio, monitors, small gear |
| Phones, laptops, tablets | 0 (Focus Camera may carry some, unverified) | - | None. Still only eBay and Best Buy with keys |
| Consoles, games | 0 real (Fangamer sells game merch and a few physical games) | - | None |
| Tools | 0 | - | None |
| Auto parts | 1: RockAuto (no terms found) | - | Large catalogue, but by vehicle; hard to pair with Georgian products |
| Tyres | 0 | - | None |
| LEGO, toys | 0 | Brick Owl, Brickset, BrickLink (keys) | Middle for LEGO only |
| Sneakers, fashion | 1: Social Status (sneaker boutique) | - | Small, one boutique |
| Cosmetics | 2: Jeffree Star Cosmetics, Juvia's Place | - | Small, two own brands only |
| Home appliances | 0 | - | None |
| Sports gear | 1: Ski Essentials | - | Small, ski gear only |

**How much of the US market this covers: very little.** None of the 8 is a large general retailer. Together they are far below 1% of US online sales (our estimate, unverified), and they cover narrow niches: a few brands of cosmetics, one sneaker shop, one ski shop, camera gear, cables, and car parts by vehicle. The large retailers that carry what the owner resells (phones, laptops, consoles, tools, tyres, appliances) either forbid programs or refuse plain requests. For broad US prices the only routes remain eBay Browse and Best Buy with the owner's keys ([usa-sources.md](usa-sources.md)), and "Cost of a US price" typed by hand.

## 2. Shops that qualify

All checked 2026-12-11. "Tax": US shops show prices without sales tax; the tax is added at checkout by the ship-to state (the app's landed cost already counts it from the forwarder's state). "Forwarder": whether the shop says it ships to a US forwarder; none of them says so either way unless noted.

| Shop | Domain | Kinds | Platform | How to read | robots.txt (2026-12-11) | Terms: clause, URL (read 2026-12-11) | USD, tax | Forwarder | Size |
|---|---|---|---|---|---|---|---|---|---|
| Focus Camera | focuscamera.com | Cameras, lenses, video, audio, drones, pre-owned | Shopify | `/products.json?limit=250&page=n` (not sampled: budget used by a redirect) | Shopify file; `/`, `/products/`, `/collections/`, `/products.json` allowed for `*` | https://focuscamera.com/policies/terms-of-service holds only a disclaimer: "This website and the information provided herein are provided on an "as is" basis." No ban found. Other legal pages not seen | USD, tax at checkout (unverified) | not stated | Large (unverified; many brands in the menu) |
| Monoprice | www.monoprice.com | Cables, audio, monitors, small electronics, own brand | Own system | Product pages, probably JSON-LD (unverified; no product page was requested); sitemap at a183607.sitemaphosting.com | `*`: only account, cart, checkout and a few paths disallowed; product pages open | https://www.monoprice.com/terms-of-use (effective 2023-08-30): no clause on robots, scraping or commercial use. Section 12: "All content ... including information, data ... is protected by copyright, trademark, patent or other proprietary rights" and "You agree to comply with applicable law in your use of the Site" | USD, tax at checkout (unverified) | Has a section "International orders" (not read) | Thousands (unverified) |
| RockAuto | www.rockauto.com | Car parts | Own system (HTML catalogue by make, year, model) | HTML pages; no API; no sitemap in robots.txt | `*`: only `/info/` and `/cgi-bin/` disallowed | **No terms found.** The home page links only help pages; https://www.rockauto.com/help/?page=6 is "About us and privacy" with no rule on use. Counted "can be read slowly", marked (unverified that none exist) | USD, tax at checkout (unverified) | Ships abroad itself (unverified) | Very large (unverified) |
| Fangamer | www.fangamer.com | Game merch, figures, a few physical games, vinyl | Shopify | `/products.json`: **seen**, 250 products on page 1, fields `price`, `compare_at_price`, `sku`, `available`, `grams` | Shopify file; product pages and `/products.json` allowed | https://www.fangamer.com/policies/terms-of-service holds only a returns text. No ban found. Says "Most of our shipping methods international" | USD; "Residents of Arizona must pay a state tax of 6.1%" and Washington state tax (same page) | Ships internationally itself | 250 or more |
| Jeffree Star Cosmetics | jeffreestarcosmetics.com | Cosmetics (own brand) | Shopify | `/products.json`: **seen**, 221 products, `grams` 0 | Shopify file; allowed | https://jeffreestarcosmetics.com/policies/terms-of-service (last updated 2022-10-14): no clause on robots, scraping, copying or commercial use found | USD, tax at checkout (unverified) | not stated | About 220 |
| Juvia's Place | www.juviasplace.com | Cosmetics, body care (own brand) | Shopify | `/products.json`: **seen**, 180 products | Shopify file; allowed | https://www.juviasplace.com/policies/terms-of-service: "This material includes, but is not limited to, the design, layout, look, appearance and graphics. Reproduction is prohibited other than in accordance with the copyright notice". Design only, so facts may be read (same as the Georgian rule) | USD, tax at checkout (unverified) | not stated | About 180 |
| Social Status | www.socialstatuspgh.com | Sneakers, streetwear (Nike, Jordan, Puma, Salomon, Vans and others) | Shopify | `/products.json` (not sampled) | Shopify file; allowed | https://www.socialstatuspgh.com/policies/terms-of-service and https://www.socialstatuspgh.com/pages/terms-and-conditions-2024 (effective 2026-04-06): orders, draws, returns, shipping; no clause on robots or scraping | "Prices displayed on the website exclude taxes unless otherwise stated" | "We ship to most countries around the globe", but "we do not ship non-Special Project Nike products, Jordan products, and Fear of God (FOG) products" abroad. A forwarder would be needed for those | Unknown |
| Ski Essentials | www.skiessentials.com | Skis, boots, snowboards, cross-country, bikes | Shopify Hydrogen (headless) | Hydrogen front: whether `/products.json` answers there is unverified; product pages (unverified) | Allowed for `*` (search disallowed) | https://www.skiessentials.com/terms: shipping, returns, privacy, SMS; no clause on robots or scraping | USD; international buyers pay duty on delivery (same page) | not stated | Unknown |

## 3. Official feeds and APIs

New here; the ones settled in [usa-sources.md](usa-sources.md) are not repeated.

| Source | What | Access | Limits and conditions (read 2026-12-11) | Use for us |
|---|---|---|---|---|
| **Brick Owl API** https://www.brickowl.com/api_docs | LEGO sets, parts, minifigs: lots for sale in stores, cheapest lot | Free key from a Brick Owl account; `catalog/availability`, `catalog/availability_basic`, `catalog/id_lookup` carry no approval note; `catalog/lookup` needs "Catalog Approval" | 600 a minute; availability 2,000 a day, availability_basic 1,000 a day, id_lookup 10,000 a day. "All prices are in GBP" (availability_basic). "Any catalog and pricing data that is displayed, must be attributed back to Brick Owl with a link." User-Agent "that is unique to the tool". "The API may not be used by a marketplace ... without prior permission". The website terms (https://www.brickowl.com/terms, updated 2026-12-05) say: "You must not use tools to scrape data from the Brick Owl website, other than through the API." | Middle for LEGO: asking prices of sellers worldwide, `country` filter for shipping to. GBP, so a third currency |
| **Brickset API v3** https://brickset.com/article/52664 | LEGO sets: data and the US list price (`LEGOCom.US.retailPrice`) | Free key at brickset.com/tools/webservices/requestkey (conditions not shown on the docs page) | "Initially, individual keys can be used to make up to 100 API calls a day"; more on request "once we're happy with your usage". "the API cannot be used to create 'copycat' websites." Storage terms not found (unverified) | Low to middle: the US list price, not a shop price; good to name LEGO sets by number |
| **BrickLink API** https://static.bricklink.com/alpha/default/api_wiki.html | LEGO price guide: `guide_type` sold (last 6 months) or stock, new or used, `country_code` or `region` | Consumer key and secret from a BrickLink account; "You can access the BrickLink resources only from the registered location" (fixed IP). Whether any member or only sellers may register: not stated (unverified). A forum post says sold data is "for US sellers only" (unverified) | Rate limit not on the page. Terms of use for API data not found (unverified) | Middle for LEGO **if** the owner can get a key; the only sold prices found |
| **UPCitemdb** https://devs.upcitemdb.com/ | Product data by barcode (UPC, EAN) | Free plan, no key: "The FREE plan doesn't require sign up" | "100 combined requests / day". Says of eBay data: "we're allowed to provide the sales information from eBay on our web site only". Its Terms of Service were not read; the fields of the answer were not shown (unverified) | Low: names a barcode; whether it gives prices and may be stored is unverified |
| **Shopify UCP catalog** (every Shopify store, e.g. https://undefeated.com/.well-known/ucp) | `dev.ucp.shopping.catalog.search` and `catalog.lookup` over MCP at `/api/ucp/mcp` | Built for buying agents; agents.md asks for Web Bot Auth for server requests. Whether search works without auth: unverified (not called) | Does not change a store's own terms | Not a way around terms that forbid programs |
| Not found | No open price API for electronics, phones, tools, auto parts, tyres, cosmetics, appliances, sneakers. BLS publishes average prices, but of food and fuel (not checked in detail) | | | |

## 4. Rejected, one line each

### 4.1 Refused, failed or closed (35)

| Host | Why |
|---|---|
| www.antonline.com, www.crutchfield.com, www.keh.com, www.mpb.com, www.samys.com, www.toolup.com, www.fcpeuro.com, www.ecstuning.com, www.jensonusa.com, www.backcountry.com, www.beautylish.com, www.decluttr.com, www.designerappliances.com, www.flightclub.com, www.lukiegames.com, www.zoro.com | robots.txt answered 403 |
| www.adorama.com, www.carid.com, www.pelicanparts.com, www.prioritytire.com, www.roguefitness.com, www.fatbraintoys.com, www.partsgeek.com, www.sweetwater.com | robots.txt allowed, the home page answered 403 |
| www.summitracing.com | Home page is a bot challenge ("Pardon Our Interruption") |
| www.2ndswing.com | Terms page answered 406 |
| www.tirerack.com | robots.txt answered an HTML page, not a robots file; not asked further |
| www.entertainmentearth.com, www.jimmyjazz.com, www.appliancesconnection.com, www.carparts.com, www.goedekers.com | No answer within 20 seconds |
| www.gazelle.com | Redirects to ecoATM UK: closed |
| www.cpooutlets.com | Shows "A Brand-New CPO Outlets Experience Is Coming!": closed for now |
| www.toolbarn.com | Redirects to southerncarlson.com: moved |

### 4.2 Forbidden by terms or robots.txt, or no buying for resale (41)

| Host | Kinds | Clause (URL, read 2026-12-11) |
|---|---|---|
| kith.com | Sneakers | "Use any robot, spider or other automatic device ... to access, monitor, copy or use the Services" (/policies/terms-of-service) |
| cncpts.com | Sneakers | "(i) to spam, phish, pharm, pretext, spider, crawl, or scrape" (/policies/terms-of-service) |
| bdgastore.com | Sneakers | Same Shopify template, "spider, crawl, or scrape" |
| extrabutterny.com | Sneakers | Same, "spider, crawl, or scrape" |
| undefeated.com | Sneakers | "INTENDED SOLELY FOR PERSONAL, NONCOMMERCIAL ... USE" |
| sneakerpolitics.com | Sneakers | "THE USE OF ANY ROBOT, SPIDER, OR OTHER AUTOMATIC DEVICE ... IS STRICTLY PROHIBITED" |
| www.lapstoneandhammer.com | Sneakers | "spider, crawl, or scrape"; "Accumulation of goods for the purpose of reselling is prohibited" |
| www.shoepalace.com | Sneakers | "prohibits the use of spiders, bots, or other automated tools" (/pages/terms-and-conditions) |
| www.dtlr.com | Sneakers | "intended solely for the personal, noncommercial use" |
| www.allbirds.com | Shoes | "Access any of the features of the Platform through any automated means"; buying "not for resale or export" |
| www.fashionnova.com | Fashion | "for your own personal, non-commercial use only" (/pages/terms-of-service) |
| colourpop.com | Cosmetics | "prohibited from using any robots, spiders, data mining or scraping technology" |
| kyliecosmetics.com | Cosmetics | "You must not access or use for any commercial purposes any part of the Website"; resale "strictly prohibited" |
| www.morphe.com | Cosmetics | No "spiders, robots, crawlers, data mining tools" |
| www.dermstore.com | Cosmetics | Content "for your own personal, non-commercial use" (/c/info/terms-conditions/) |
| www.anker.com | Electronics | "conduct any systematic or automated data collection ... including scraping" |
| www.satechi.net | Electronics | "solely for your personal, noncommercial use" |
| www.shopmoment.com | Camera gear | "for your personal, noncommercial use only" |
| www.wellbots.com | Electronics, drones | "not to reproduce, duplicate, copy ... any portion of the Service" |
| us.ecoflow.com | Power stations | "for your personal, non-commercial use only" |
| www.jackery.com | Power stations | "spider, crawl, or scrape" |
| www.bluettipower.com | Power stations | "spider, crawl, or scrape" |
| www.abt.com | Electronics, appliances | "Any reproduction ... of content is strictly prohibited. Except in connection with shopping or placing an order, the contents may not be copied" (/help/terms-of-usage) |
| www.ajmadison.com | Appliances | "any collection and use of any product listings, descriptions, or prices; or any use of data mining, robots"; robots.txt disallows `/*.json` |
| www.solostove.com | Outdoor, home | "using data mining, robots, or other data gathering devices"; resale prohibited |
| www.acmetools.com | Tools | "conduct any data extraction or data mining whatsoever" (/terms.html) |
| www.toolnut.com | Tools | robots.txt disallows `/products.json`; terms "spider, crawl, or scrape" |
| www.coastaltool.com | Tools | "spider, crawl, or scrape" |
| www.ohiopowertool.com | Tools | Its "product listings, descriptions ... may not be reproduced, copied ... for commercial purposes" (counted like amboli.ge: forbidden) |
| simpletire.com | Tyres | "copy, reproduce, distribute, download ... the Services (or any portion of the Services)" (/terms) |
| www.1aauto.com | Auto parts | "solely for your personal, non-commercial use" |
| www.americantrucks.com | Auto parts | "no part of the Site may be copied, reproduced ... downloaded"; personal use only |
| www.bigbadtoystore.com | Toys | "use any automated tool ... for any purpose, including price monitoring" |
| creations.mattel.com | Toys | Mattel terms (mattelsupport.com/terms-conditions/): no "robot, rover, "bot", spider, scraper, crawler" |
| www.limitedrungames.com | Games | "solely for your own personal, noncommercial use"; no automated queries |
| www.dkoldies.com | Retro games | "solely for your own non-commercial use" |
| www.runningwarehouse.com | Running | "using any data mining, robots, crawling" |
| www.tennis-warehouse.com | Tennis | Same as Running Warehouse |
| www.evo.com | Ski, bike, outdoor | "The Merchandise are not authorized for resale" (useless for the owner) |
| us.nothing.tech | Phones | Buying "for your own personal or household use only, and not for resale or export" (useless for the owner) |
| www.brickowl.com (website) | LEGO | "You must not use tools to scrape data from the Brick Owl website, other than through the API" (the API is in section 3) |


### 4.3 Not finished: robots.txt allows, terms not read (18)

| Host | Kinds | What is missing |
|---|---|---|
| www.hasbropulse.com | Toys, figures | robots.txt allows all for `*`; terms not read (requests used by a redirect) |
| reebelo.com | Refurbished phones, laptops | robots.txt allows; terms not read |
| toywiz.com | Toys, LEGO | robots.txt allows; terms not read |
| www.northerntool.com | Tools | robots.txt allows (crawl-delay 10); home page is a script app, no terms link found |
| www.ifixit.com | Parts, tools | robots.txt allows, `Content-Signal: search=yes, ai-input=yes, ai-train=no`; terms link not in home page |
| www.insta360.com, www.campsaver.com, www.us-appliance.com | Cameras; outdoor; appliances | robots.txt allows; terms link not in home page |
| www.milanicosmetics.com, bhcosmetics.com, www.elfcosmetics.com, www.tirebuyer.com | Cosmetics; tyres | Terms page shown only by a script, or the site-use terms are separate and were not reached |
| www.peakdesign.com, www.breville.com, www.vitamix.com, www.sharkninja.com, www.tylertool.com, www.saintalfred.com | Bags; appliances; tools; sneakers | Redirects to a location page or 404 robots; not continued |

## 5. Decisions for the owner

1. **Shopify in the USA.** In Georgia the 11 Shopify shops stay off until you decide (D1). In the USA 6 of the 8 are Shopify (Focus Camera, Fangamer, Jeffree Star, Juvia's Place, Social Status, and Ski Essentials on Hydrogen). Switch them on, or keep the same rule as Georgia.
2. **Shopify's agents.md.** Every Shopify store now asks server programs to identify with Web Bot Auth. The app does not. Options: (a) read only stores whose own terms allow it and accept that we do not follow agents.md, (b) add Web Bot Auth first (section 6, work C), or (c) leave Shopify stores off. This is a request in a file, not a robots.txt rule; robots.txt allows `/products.json`.
3. **The strict reading of terms.** The Georgian rule counts "no copying of any portion" and "personal, non-commercial use only" as forbidden. That rule removes most US shops. Keep it (as this file does) or not.
4. **RockAuto has no terms we could find.** Read it slowly (like Georgian sites with none), or ask RockAuto first.
5. **Monoprice says its "information, data" is protected by copyright,** but forbids nothing. Count it as readable facts (as here), or not.
6. **Buying for resale.** Many US shops forbid it or cancel such orders (Nothing, Allbirds, Kylie, Solo Stove, Running Warehouse, Evo). The 8 qualifying ones were not checked for this in full; Social Status does not ship Nike and Jordan abroad. A forwarder address may be refused.
7. **Keys for LEGO.** Ask Brick Owl and Brickset for free keys, and look at whether BrickLink gives you one (it fixes the IP address the key works from).
8. **US price history.** Unlike eBay and Best Buy, these shops set no licence limit on keeping prices. Keep a history of US shop prices like the Georgian one, or keep them as short copies.
9. **A second round** for the 18 unfinished hosts of 4.3: one more look by a person at each terms page.

**Taken in 0.14** ([PLAN_0.14.md](../PLAN_0.14.md), section 16): 1, Shopify shops in the USA are read (the 5 Shopify ones above; Ski Essentials on Hydrogen has no `/products.json` and stays out); 2, (a), Web Bot Auth is not added, and the app names itself `GeDealTracker/0.14`; 8, a history is kept, and items unseen for 90 days are deleted. A sample on 11 Dec 2026: 10 requests, robots.txt allowed each, no 429 or 430.

## 6. What the app must add

| Work | What | Reuse | Size (rough, our estimate) |
|---|---|---|---|
| A. A market for shop rows | Today a row of `shop-sites.json` has no market, so any price read becomes a Georgian shop price. Add `market` (GE default, US), keep US rows out of Georgian lists, verdicts, ideas, Prices by kind and the budget, and route them to the US side (pairs "Same in the USA?", landed cost) | Row fields `currency` and `ShopMoney.Converted` already allow USD (`src/GeDeals.Core/Shops/ShopSites.cs:13`, `:121`, `:247`) | Middle: 3 to 5 days with tests. Must come first |
| B. Shopify US rows | One row each for the 5 Shopify shops, `"system": "shopify"`, `"currency": "USD"` (the system sets GEL, so each row must say USD) | The existing `shopify` system reads `/products.json` (`shop-sites.json`, line 6), its `lane` keeps one Shopify shop at a time. `compare_at_price` "0.00" (seen at Jeffree Star) is already dropped, because an old price must be above the price (`ShopSystemConnector.cs:354`). New: read `grams` as weight for the landed cost (seen at Fangamer, 0 at the others) | Small once A is done: rows, samples, tests. About 1 day |
| C. Web Bot Auth (only if the owner wants item 2b) | Sign requests as Shopify's agents.md asks | Nothing to reuse | Middle, and its details are unverified |
| D. Monoprice | List and product pages; JSON-LD is likely | `StandardProduct` reads JSON-LD of single pages; the `html` system reads lists by selectors | Small to middle after one look at its pages (not seen) |
| E. RockAuto | Catalogue by make, year, model, part group; HTML | `html` system at best; pairing by part number, not barcode | Middle to large, little value for pairing. Later, if at all |
| F. Ski Essentials | Hydrogen front; whether `/products.json` answers is unverified | `shopify` system if it does, else `html` | Small, after one look |
| G. LEGO APIs | Brick Owl (GBP, link back, unique User-Agent), Brickset (US list price, 100 a day), BrickLink (OAuth 1, fixed IP) | The key frame of 0.11: Settings card, key in `.secrets`, calls of the day (`src/GeDeals.Collectors/Abroad/`). GBP is a new currency for `Converted` | Small to middle each, 1 to 3 days; BrickLink more because of OAuth 1 |

Order if the owner says yes: A, then B (5 shops, about 1,000 products from the three seen), then D and F, then G. E last or never.

## 7. Not checked

- Products pages of Focus Camera, Social Status, Monoprice, Ski Essentials and RockAuto were not requested (budget of 3 requests). Their reading method and size are unverified.
- Whether any qualifying shop refuses forwarders, and how they react to daily reading.
- Full legal pages beyond the one terms page per shop (privacy, conditions of sale).
- The terms of UPCitemdb, BrickLink's API terms, and whether Brickset allows storing.
- Shopify's Web Bot Auth requirements in detail.
- Large parts of the US market (Etsy sellers, small WooCommerce shops). WooCommerce shops expose `/wp-json/wc/store/v1/products`, which the app reads already; none was found among the candidates, because US shops of the owner's kinds are mostly Shopify, Salesforce or their own systems. A search for US WooCommerce shops in his kinds is a possible next round.
