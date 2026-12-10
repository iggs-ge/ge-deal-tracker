# Version 0.11: the USA market

> Plan of 2026-12-07. **Built on 2026-12-07 and 2026-12-08 in the working folder, not in the running app**: the upgrade is in [HANDOFF.md](HANDOFF.md#upgrade-to-011). It was built with this plan's own choices; the owner's answers to section 15.1 were not given ([HANDOFF.md, Decide (0.11)](HANDOFF.md#decide-011)). What was built differently: [section 19](#19-what-was-built-differently). The project rules say "No code until the user approves the product doc": the owner's yes to 0.11 is still open. It goes on from [PLAN_0.10.md](PLAN_0.10.md); where they differ, this plan decides for the parts that it names. Research behind it: [research/usa-sources.md](research/usa-sources.md) (the US sources) and [research/usa-import-costs.md](research/usa-import-costs.md) (the cost rules with their sources and dates).
> Numbers called "measured" were read on 2026-12-07 with GET requests to the app on port 5080 (version 0.10) and one read-only `psql` session (`default_transaction_read_only=on`). Rules of the law and of the APIs were read on the official pages on 2026-12-07. **No US source was asked with a key, and no US price in this plan was seen**: the US prices in the examples are made up and say so.
> The work is done in the working folder only. The running app is not stopped, not rebuilt, and its database `ge_deals` is not written to.

## 1. In short

The owner said: "I want to extend it to foreign (USA) market like ebay amazon etc. so u can choose which markets to get info and to be able just like we are doing in georgia note that above 300 lari we need to pay taxes and transportation fees also. scan usa market get list of data source and implement that also".

So 0.11 adds a second market beside Georgia, and keeps the two apart the way 0.7 kept shops and second-hand apart. Six things, in this order:

1. **Markets and US sources** (`MARKETS`): Georgia and the USA, each switched on or off in Settings, built so that more markets can come. US sources are chosen one by one like Georgian sites, each with its access type; a source that needs a key says "Needs your key" with the steps to get one. Keys live only in `.secrets/appsettings.Local.json`.
2. **Landed cost** (`LANDED`): every US price is also shown as a price in lari in Tbilisi, with every part: item, US sales tax, US shipping, forwarder by weight, Georgian duty, VAT and fees by the official rules, at the National Bank rate. Each part says whether it is official, from the source, the forwarder's tariff, or an estimate.
3. **The first US sources** (`USAPI`): eBay Browse API and Best Buy API. Official APIs only, within their quotas, only for what the owner chose to look for. No page of any US site is read. (Woot stopped giving out API keys on 2026-11-20, so it is not in 0.11: [usa-sources.md, section 3](research/usa-sources.md#3-official-but-not-in-011).)
4. **The same product in both markets** (`PAIRS`): US offers next to Georgian prices in search and on the product page. Joined only by codes that a shop prints; everything else is proposed in a "Same in the USA?" list where the owner answers.
5. **Buy in the USA, sell in Georgia** (`IMPORT`): ideas, Spend my budget and niches with the landed cost as the buying price, the delivery days in the waiting time, and the same honesty rules as 0.9 and 0.10.
6. **Data health of US sources** (`USHEALTH`): per market and per source: key set, calls used of the quota, offers held and fresh, the age of the dollar rate.

**What it cannot do, and says so.**

- **No US price history.** eBay allows only short copies, and item data shown at most 6 hours old (API License Agreement 8.1(c), 3.1(b)); Best Buy allows caching only "on a temporary basis not to exceed seventy-two (72) hours" and "solely as necessary to provide better response times for displaying such Content" (developer.bestbuy.com/legal). So US offers are a short copy that is deleted, never history (section 6.3), and Best Buy's copy is used **only to display** its offers: no Best Buy offer feeds ideas, the budget or niches (6.3). "Is this a low price for the USA?" stays unanswered. The only legal long history we found is Keepa (paid, Amazon only), left for later.
- **The owner may get no US source at all.** eBay's production Buy APIs are "intended for eBay partners only" and "require an additional license"; Best Buy gives no key to free e-mail addresses such as Gmail (its developer blog, 2016). The landed cost of a US price the owner opened himself works without any source or key (5.1, "Cost of a US price").
- **No sold prices.** As in Georgia, we see asking prices.
- **Customs is per parcel and per declaration.** The app counts what the law says; what a customs officer decides on one parcel can differ. Several rules are forwarders' words, not law, and are marked so.
- **Buying to resell is not "personal use".** The 300 lari limit is for goods not meant for economic activity (Tax Code Art. 199 with Art. 9). Every resale number counts full duty, VAT and fees, also below 300 lari. The free limit is shown only on the line "For your own use".

## 2. What the data and the code carry today

| Fact (measured or read on 2026-12-07) | What it means for 0.11 |
|---|---|
| Sources are rows of `sources` (`src/GeDeals.Core/Entities/Collection.cs:6`) with `Enabled`, `MinSecondsBetweenRequests`, `DailyPageLimit`, `BlockedAt`, `RobotsText`, `TermsUrl`, `RulesAnswer`. No market column; every source is taken as Georgian. The only US source is NHTSA (evidence) | A `market` column, default `GE`. US sources reuse the switch, the pause, the daily limit (as the daily call quota), the stop rules and "Read its rules". `MARKETS` |
| `SiteClient.SendAsync(source, kind, Func<HttpRequestMessage>, …)` (`src/GeDeals.Collectors/Http/SiteClient.cs:75`) is the one door to every site. The request comes from a factory, so headers can be added there. It reads `robots.txt` for `RunKind.Shop` (through `SendAsync(RunKind.Robots)`, line 195), stops a source on 401, 403, 429 or a challenge, **also when robots.txt answers so** (`RefusalReason`, line 290 on), refuses a source that is off or blocked before any request (`CheckUsableAsync`), and writes the path and query of a forbidden address into `BlockedReason` (line 176) | API requests go through the same door with a new `RunKind.Api`. A key must never be in a path or query that can be stored: Best Buy's key is a query parameter, so its address is built after every check and never put in a message. robots.txt of an API host that answers 401 or 403, and the key test made on a source that is still off, need their own rules (section 6.4) |
| `Program.cs:11` loads `.secrets/appsettings.Local.json` once (`optional: false`, no reload). No screen writes a secret. The file is in the OneDrive project folder (system design guide 5.3). `AppHost.IsCopy` (`src/GeDeals.Core/Config/AppHost.cs:25`) knows a copy | A small `KeyStore` that reads and writes only the `Keys` part of that file, atomically, with an injectable path; refused on a copy. `MARKETS` |
| `exchange_rates` holds the National Bank's USD and EUR rates, refreshed every 6 hours (`RateService.cs:15-27`). `/api/status`: `usdRate` 2.5902, valid from 2026-12-05. `RateService.cs:18` reads only when the `nbg` row of `sources` is on | The dollar rate exists. Landed cost names the rate and its day. The `nbg` row and the evidence rows (`geostat`, `nhtsa`) are rows of `sources` too, so the market switch must leave them alone (4.2). `LANDED` |
| `Backup.DumpAsync` runs `pg_dump -Fc` of the whole database for the daily dump and the dump before an update (`src/GeDeals.Api/Worker/Backup.cs:171-177`); the last 14 daily dumps stay, and the first of every month for ever (line 217), with a second copy on another drive (`CopyTo`, line 82) | Short US copies that the licences make us delete would live on for months in the dumps. The dumps leave out the rows of `abroad_offers` (6.3). `USAPI` |
| `ShopRepair.JoinAsync` deletes the product that goes (`src/GeDeals.Core/Shops/ShopRepair.cs:177`) after it moved its lines, flips and "Same product?" answers | Rows that point to a product with `on delete cascade` would go with it: the join must move them (section 10). `MARKETS`, `PAIRS` |
| A shop price in another currency is stored with `asked`/`asked_in` and kept out of every comparison: `ShopItem.Compares` needs `AskedIn == null` (`Entities/Shops.cs:126`), `ShopIngestor.Joins` needs GEL (`ShopIngestor.cs:301`). `shop_prices` keeps every period, and its foreign keys refuse a delete (system design guide 3.1) | US offers do **not** go into `shop_items`/`shop_prices`: the licences demand deletion, which those tables refuse on purpose, and a US item there would be one more thing every Georgian query must filter out. US offers get their own table (`abroad_offers`), like shops got their own tables in 0.7. No Georgian list, verdict or `finds` row changes. `USAPI` |
| `shop-kinds.json` is part of `ShopFacts.Version` (`ShopFacts.cs:66`); a change sorts all goods again (the job `Facts`, 2 min 16 s on the upgrade to 0.10) | Default parcel weights go into a file of their own, `parcel-weights.json`, so they never start a re-sort. `LANDED` |
| `ShopKinds.Judge` takes a price in lari for one piece (`PieceGel`, `ShopIngestor.cs:298`) to keep accessories out of device kinds | US offers are judged with their price turned into lari, so "Case for iPhone 15" at 9 USD is no phone. `USAPI` |
| Current Georgian products with a barcode: 17,801 (13 digits 17,053, 8 digits 748). With a barcode from a US or Canadian prefix (EAN 000-019, 030-039, 060-139): **510**, mostly "other" 135, board games 78, vitamins 52; **no phone**. With a maker-code key (`model_key`): 16,068, of them LEGO sets 1,653 (`lego:76948`). With a device key: 1,040 (phones 935, tablets 80, smart watches 22, consoles 3). Measured, read-only `psql` | Barcodes will rarely meet across markets: a phone or a fridge has another barcode and often another model number in the USA. LEGO set numbers are the same worldwide. Most pairs will come from the owner's answers, not from codes. `PAIRS` |
| Current Georgian shop items of the kinds that matter: construction sets 3,796, phones 3,714, laptops 2,039, TVs 1,482, headphones 1,415, cameras 913, tablets 319, consoles 310, smart watches 302 (measured) | The first kinds for landed weights and import ideas. LEGO and appliances made 310 of the 541 Georgian ideas on 2026-12-07 (business guide 3.1) |
| `ResellIdeas` already caps every reference at "the price of another shop" (`ResellReasons.Limit`, `ResellIdeas.cs:18`: "Nobody pays more to a reseller than a shop asks"). `CostProfile` has `Costs`, `NegotiationPct` (5), `MinProfitGel` (`Entities/Valuation.cs:180`); costs are not set on the real data. `SecondHandPrices` needs 12 ads | Import ideas use the same cap, the same costs and the same second-hand price. Without costs every number says "before costs", as today. `IMPORT` |
| `AppSettings` is jsonb (`Model/JsonTypes.cs:105`); a new setting needs no migration. Live settings have no market or import key (`/api/settings`) | `Markets` and `Import` go there. `MARKETS`, `LANDED` |
| Logging: `System.Net.Http.HttpClient` at Warning (`src/GeDeals.Api/appsettings.json`), so request addresses are not logged today | The API client also gets `RemoveAllLoggers()`, as `TelegramSender` has (`ValuationRegistration.cs:34`), so a later change of log levels cannot log a key |

## 3. Which features, and which were left out

| Idea | Value / effort | In 0.11? | Why |
|---|---|---|---|
| Markets switched on and off, US sources one by one, keys in Settings | high / middle | **Yes, `MARKETS`** | Asked for. Everything else stands on it |
| Landed cost in lari with every part | high / middle | **Yes, `LANDED`** | Asked for ("above 300 lari we need to pay taxes and transportation fees"). A pure function, testable without any key |
| eBay Browse API | high / middle | **Yes, in `USAPI`** | The widest US catalogue, used goods, shipping per item. Needs eBay's approval of the owner's production access (EPN, "an additional license"); off until he says eBay approved it and his key works |
| Best Buy Products and Open Box API | high / small | **Yes, in `USAPI`** | Free key, company e-mail (no key for Gmail or Yahoo addresses); UPC, model number, weight and size (the forwarder fee). Shown only: its licence allows the copy only for display |
| Cost of a US price the owner opened | high / small | **Yes, in `LANDED`** | Needs no source and no key: the answer to "taxes and transportation" even when neither key is in reach |
| Woot API | middle / small | No | Key distribution paused since 2026-11-20 ("Request Developer API Key [ENDED]"); only CJ affiliates get the feed through CJ. The owner cannot get a key |
| US prices next to Georgian ones, matched honestly | high / middle | **Yes, `PAIRS`** | Asked for ("just like we are doing in georgia"). Same rules as "Same product?" of 0.10 |
| Ideas, budget, niches from the USA | high / middle | **Yes, `IMPORT`** | The reason for the whole version: buy there, sell here. From eBay offers only: Best Buy's licence allows its copy only for display (6.3) |
| Data health per market | middle / small | **Yes, `USHEALTH`** | The owner must see whether a key works and how much quota is left |
| Keepa (Amazon price history) | high / middle | No, later | Paid by the owner; its terms on reuse are unread. The key frame of `MARKETS` makes it one more source later |
| Amazon Creators API | middle / middle | No | Needs 10 affiliate sales in 30 days: closed to a private app |
| Walmart, Impact (Target, Home Depot, Lowe's), CJ, Awin (Back Market), Rakuten | middle / large | No | Approval per brand, program terms unread, many forbid price comparison (unverified) |
| Reverb, Discogs, PriceCharting | low to middle | No | Niches the owner does not trade today; PriceCharting is paid and its data must be deleted when the plan ends |
| Reading any US website | — | **Never** | Their terms or `robots.txt` forbid it, or they refused a plain request ([usa-sources.md, section 4](research/usa-sources.md#4-never-read)) |
| A history of US prices | high / small | No | The licences forbid it (section 1): eBay 8.1(b), 8.1(c), 3.1(b); Best Buy at most 72 hours. Asked again when the owner buys Keepa |
| eBay shipping straight to Georgia in ideas | middle / middle | No | eBay International Shipping may collect import charges for some countries; for Georgia unverified. eBay's Buy APIs Requirements also list "Filter for domestic delivery" for search results ([usa-sources.md, 2.1](research/usa-sources.md#21-ebay-browse-api-ebay_us)), so no cost to Georgia is shown until EPN says those rules do not cover this app |
| Cars from the USA | high / large | No | Other rules (excise by engine size and age, Poti, auctions without an official API); researched in [abroad-and-import-costs.md](research/abroad-and-import-costs.md) and parked |
| Other markets (EU, Turkey, China) | middle / middle | Built for, not added | `markets.json` and the `market` column take them later; each needs its own source and forwarder research |

## 4. MARKETS: markets, US sources one by one, and keys

**Story.** "I switch on the USA, pick eBay and Best Buy, paste my keys, and choose what to look for. Georgia goes on as before."

### 4.1 What the owner sees and chooses

**Settings, Markets** (new line in the group "How the app works"):

| Market | Switch | Under it |
|---|---|---|
| Georgia | on (default) | "Shops and second-hand of Georgia. 240 sources on." |
| USA | off (default) | "US prices with the cost to bring them to Tbilisi. Needs at least one source with your key." Links: **US sources** (Sites, filtered), **What to look for in the USA**, **Import costs** |

Switching the USA on opens a short first-time dialog: choose the forwarder (section 5.1), then "Which US sources?" with the two cards of 4.2. Switching Georgia off asks: "Georgian sites will not be read. Their prices turn grey after 7 days, and ideas from the USA need current Georgian prices. The dollar rate is still read. Switch off?" `[Switch off]` `[Keep on]`.

**Settings, Sites**: a filter "Market: Georgia · USA" (from a list; default Georgia, so the page looks as today). A US source card shows:

- name, the market, the access type in words: **"Official API, free key, company e-mail"** or **"Official API, needs approval"**;
- for eBay only, **"eBay's approval"**, chosen from a list: "Not applied" (default), "Applied, waiting", "eBay approved my Buy API production access" (then the day, from a date picker). A working key alone does not show it: eBay gives every production keyset Browse calls by default, approved or not (api_call_limits page);
- the key state: **"Needs your key"**, "Key saved, not tried" (with what is missing, for example "Answer about robots.txt first"), **"Your key works"** (with the day), or "eBay refused your key on 8 Dec: invalid_client";
- calls today of the limit, and the source's own quota ("23 of 400 today; eBay allows 5,000");
- "Read its rules" (the API terms) as for any Georgian site that waits for its rules;
- `[Add your key]`, shown only **after** "Read its rules" is answered "They allow it", and for eBay also after "eBay approved my Buy API production access": the rules and the approval come before anything is sent. It opens the steps below, two or one password fields, and `[Save]`. After Save the app makes **one** test call (counted in the day; section 6.4, "The key test") while the source is still off, and says "Your key works" or the source's own answer. `[Try the key]` makes that one call again, for example after the robots.txt answer.

Steps shown on each card (from `abroad-sources.json`, section 4.5). The order is fixed: approval (eBay), rules, then the key, then the switch.

| eBay (Official API, needs approval) | Best Buy (Official API, free key, company e-mail) |
|---|---|
| 1. Open developer.ebay.com and make a free developer account with your own e-mail. We never make accounts for you. | 1. Open developer.bestbuy.com, choose "Get API key", sign up with an e-mail of a company or of your own domain. Best Buy gives no key to free addresses such as Gmail or Yahoo (its developer blog, 2016); whether an address on your own domain is enough is unverified. |
| 2. In "Application Keysets", create the **Production** keyset. Copy the **App ID** and the **Cert ID**. | 2. Open the mail from Best Buy and activate the key. Copy it. |
| 3. eBay says its production Buy APIs are for partners and "require an additional license": apply through the eBay Partner Network as its page says ("Acceptance of applications is based on the proposed business model"), and wait for the answer. A keyset that answers is not an approval. | 3. Read developer.bestbuy.com/legal (link) and answer "Read its rules". What the app keeps follows it: an offer is kept only to show it, shown 24 hours and deleted within 48 (the licence allows 72, "solely as necessary to provide better response times for displaying"), each says "Data from Best Buy", no games, music or movies, never in ideas, the budget or niches (section 6.3). |
| 4. When eBay approved it, choose "eBay approved my Buy API production access" and its day. | 4. Paste the key here and Save. One test call. |
| 5. Read the API License Agreement and the Buy APIs Requirements (links), answer "Read its rules". | 5. Switch Best Buy on. |
| 6. Paste both here and Save. The app asks eBay once for a token and makes one search. | |
| 7. Switch eBay on. | |

**Settings, Markets, What to look for in the USA** (`abroad_searches`). Nothing in the USA is read unless it is on this list. Three ways onto it, all chosen, no typing needed:

| Way | Default | What becomes a search |
|---|---|---|
| **Products of my Georgian ideas** | on, at most **50** (list: 0, 25, 50, 100) | The products of current Georgian ideas and of My list, Careful first, then the dearest. Each gives one search per source (4.2) |
| **A kind with a brand** | none | Chosen from the kind list and the brands of that kind in Georgia, for example "Construction sets, LEGO" or "Mobile phones, Apple"; condition New or New and used; at most a price |
| **One product** | — | The button **Look in the USA** on a Georgian product page |

Each search line shows its sources, how often it is read, when it was read last, and `[Pause]` `[Remove]`. Words can be typed only as a last way (a field "Other words", for things without a Georgian product).

### 4.2 Rules and numbers

**A market that is off**: its sources are not read, its offers are not shown, its ideas are not made. The filter sits in the three places that already keep only rows with `Enabled` and no `BlockedAt`, so a source of a market that is off is treated like a source that is off: `ReadingPlan.LoadAsync` (`ReadingPlan.cs:35`, used by Focus, Sweep, Check, Rotation, Rates and Evidence in `JobRunner.NextAsync`), `PageReader.UsableSourcesAsync` (`PageReader.cs:129`, used by the collection runs, the catalog, the live check and the evidence) and `SiteClient.CheckUsableAsync` (`SiteClient.cs:249`, the one door: `SourceOffException` before any request). `ShopLanes` and the abroad lane skip them the same way. The LiveCheck and Catalog jobs, which `JobRunner.NextAsync` starts without asking the plan (`JobRunner.cs:146-149`) and which read only Georgian sites, start only while Georgia is on; a live check asked for meanwhile stays queued and says "Georgia is switched off". Nothing is deleted by the switch; US offers go by their own deletion rule (6.3). **Not market sources**: the National Bank rate (`nbg`) and the evidence sources (`geostat`, `nhtsa`) are read whatever the market switches say; they keep their own switch only (`RateService.cs:18` checks the `nbg` row; `JobRunner.cs:189` asks `plan.Usable` for `nhtsa` and `geostat`, so the market filter must not reach those rows). Without that, switching Georgia off would stop the dollar rate, and every landed price would turn stale.

**A US source** is a row in `sources` with `market = 'US'`, made off (`Enabled = false`) and with `RulesAnswer` empty, so it shows "Read its rules" and "Needs your key" at first. It is read only when all hold: the market is on, the source is on, its rules are answered "They allow it", **for eBay the owner chose "eBay approved my Buy API production access" with its day** (setting `Approvals`, per source code; a source whose `abroad-sources.json` entry has `needsApproval: true` needs it), its key is set, it is not stopped. The one exception is the key test of 6.4: one call on a source that is still off, only with its rules answered and, for eBay, the approval chosen. Choosing "Not applied" or "Applied, waiting" again switches eBay off.

| Source | Code | Daily limit (default, list) | Its own quota | Pause | How often a search is read |
|---|---|---|---|---|---|
| eBay Browse | `ebay-us` | **400** (200, 400, 1,000, 2,500, 4,500) | 5,000 calls a day | 3 s | every **6 hours** (what it shows may be at most 6 hours old) |
| Best Buy | `bestbuy` | **300** (100, 300, 1,000, 5,000) | 50,000 a day, 5 a second (developer.bestbuy.com/legal) | 3 s | every 24 hours |

The token request of eBay (`POST /identity/v1/oauth2/token`, once in 2 hours) counts in `source_usage` under its own kind, not in the 400. One search is one call per source per reading (eBay: up to 50 items; Best Buy: up to 100). With the defaults, 50 idea products and 10 kind searches use at most 60 × 4 = 240 eBay calls a day and 60 Best Buy calls. When the limit of a day is used, the rest waits until 00:00 Tbilisi time and the card says so.

**What each source is asked for one search**:

| Search from | eBay | Best Buy |
|---|---|---|
| A Georgian product with a barcode | `gtin=<barcode>` | `products(upc=<12 digits>)` when the barcode is a US-prefix EAN-13 (leading 0 dropped), else by model number or words |
| With a maker code (`model_key`, for example `lego:43240`) | `q=LEGO 43240` | `products(modelNumber=<code>&manufacturer=<brand>)` |
| With a device key ("Apple iPhone 15, 128 GB") | `q=Apple iPhone 15 128GB` | `products(search=…)` |
| A kind with a brand | `q=<brand> <kind word>`, the eBay category of the kind when one is set | `products(search=<brand>&categoryPath.id=…)` |

Filters of every eBay search: `itemLocationCountry:US`, `buyingOptions:{FIXED_PRICE}`, the chosen conditions, `price:[5..]`, currency USD; no `sort` parameter, so eBay's own order comes back (7.3). **Auctions are left out**: a current bid is no price one can buy at. Best Buy: `show=sku,name,type,upc,modelNumber,manufacturer,condition,preowned,regularPrice,salePrice,onSale,priceUpdateDate,shippingWeight,weight,width,height,depth,url,categoryPath.name`, `format=json`, `pageSize=100`. A Best Buy product of `type` game, movie or music is dropped when the answer is read and never stored: the licence gives "no rights to Content specific to Games, CDs, DVDs, or Blu-ray titles" (whether the query itself can leave them out is unverified).

### 4.3 Keys

- **One place**: the part `Keys` of `.secrets/appsettings.Local.json`: `{"Keys": {"ebay-us": {"AppId": "…", "CertId": "…"}, "bestbuy": {"ApiKey": "…"}}}`. Never in the database, a log, an answer of the API, an error text, a failed page or a backup that the app makes (the daily dump has no secrets, and no US offers: 6.3).
- **`KeyStore`** (new, Core, path injectable): `Get(source)`, `State(source)` (set or not), `SetAsync(source, fields)`, `RemoveAsync(source)`. It writes the whole file again **atomically** (a `.tmp` file in the same folder, then a replace with no backup file), keeps every other part of it (the connection string, Telegram), and reads it again on the next `Get`. `Program.cs` keeps loading the file once for the rest of the configuration; keys are read only through `KeyStore`. Its path comes from the service registration: the app registers `KeyStore` on `ProjectPaths.SecretsFile`; **`ApiFactory` registers it on `appsettings.Local.json` in its own temp `_folder`** (in `ConfigureTestServices`, beside `RawStore` and `Backup`), so no test ever writes the real file. This matters because a test host is not a copy: `ApiFactory` sets no `App:Port` (`ApiFactory.cs:53-59`), so `AppHost.IsCopy` is false (`AppHost.cs:25`) and `PUT /keys` is allowed, and `ProjectPaths.SecretsFile` is the working folder's real `.secrets/appsettings.Local.json` (`ProjectPaths.cs:9`, the folder holding `GeDeals.sln`).
- **On a copy** (`AppHost.IsCopy`): `KeyStore.Get` gives nothing and `PUT /keys/…` answers 409 "This is a copy: keys are set only in the real app." A copy uses the same secrets file, so it must never write it.
- **Answers**: `GET /keys` gives per source only `set` (bool), `workedOn` (date, null) and `lastError` (the source's error code, for example `invalid_client`, never the key). The password fields of the card are always empty after Save.
- **Honest risk, said on the card**: "Your key is kept in the file .secrets\appsettings.Local.json in the project folder, which OneDrive copies to the cloud. The keys of these two APIs can read prices only, not buy or pay. You can delete a key at the source at any time." The program copies made by hand at an upgrade (`backups\program-0.x`) also copy this file.

### 4.4 Honest wording

- Card: "Official API, free key, company e-mail. Needs your key. Best Buy gives no key to Gmail or Yahoo addresses." / "Official API, needs approval: eBay says its Buy APIs are for partners and need an additional licence. Apply through the eBay Partner Network first; a key that works is not an approval."
- After a test: "Your key works (8 Dec, 10:41). 1 call used." / "eBay refused your key: invalid_client. Check the App ID and Cert ID." / "Best Buy refused your key (403). Check the key and that you activated it from Best Buy's mail."
- A stopped source: "Stopped on 8 Dec: Best Buy answered 403: the key is not valid or today's calls are used (Best Buy gives one answer for both). It is not read until you press Continue reading."
- robots.txt of an API host closed to programs without a key: "api.bestbuy.com gives its robots.txt only to programs with a key (it answered 403). The app never sends your key for it. May Best Buy's API be read without a robots.txt?" `[Yes, read it]` `[No]`.
- What to look for: "Only what is on this list is read in the USA. It is not the whole US market."

### 4.5 API and database

- `GET /markets` → `MarketDto[](Code, Name, Currency, On, Sources, SourcesOn, KeysSet)`; `PUT /settings` with `Markets: ["GE","US"]`.
- `GET /sources?market=US`; `SourceDto` gains `Market`, `Access` (`freeKeyCompanyEmail`, `approval`), `Approval` (`notApplied`, `waiting`, `approved`, with `ApprovedOn`; null for a source that needs none; set with `PUT /settings` + `Approvals`), `Key` (`KeyStateDto(Set, WorkedOn, LastError)`), `Quota` (the source's own number, text), `HowTo` (the steps).
- `GET /keys`, `PUT /keys/{source}` `{fields: {…}}` → 200 with `KeyStateDto` after the test call (409 on a copy, 409 `approvalFirst` for eBay before "eBay approved my Buy API production access", 409 `rulesFirst` when "Read its rules" is not answered "They allow it", 400 when a field is missing, 404 for a source without keys); `POST /keys/{source}/test` → 200 with `KeyStateDto` (the same one call; 409 `rulesFirst`, 409 `noKey`); `DELETE /keys/{source}` → 204.
- `GET /abroad/searches`, `POST /abroad/searches` `{productId}` or `{kind, brand, conditions, maxUsd}` or `{words}` → 201; `PUT /abroad/searches/{id}` `{paused}`; `DELETE /abroad/searches/{id}`; `POST /abroad/searches/{id}/now` → 202 (reads within the day's calls; 409 `noCalls` with the day it can).
- Data files in Core: `markets.json` (`GE`: Georgia, GEL; `US`: United States, USD, forwarders yes), `abroad-sources.json` (per source: code, market, name, access, `needsApproval`, key fields, quota text, how-to steps, terms URL, how long it may be shown and kept, the default limit).
- Database: `sources.market text not null default 'GE'`; table `abroad_searches` (section 10). Settings (jsonb): `Markets` (default `["GE"]`), `AbroadIdeaProducts` (default 50), `Approvals` (per source code: state and day; default none).

### 4.6 Tests

Every API test runs on `ApiFactory`, whose `KeyStore` is registered on a temp file in its `_folder` (4.3), seeded with `{"ConnectionStrings":{"Default":"x"},"Telegram":{"BotToken":"t"}}`. "The file" below is that temp file.

1. `KeyStore` on a temp file with `{"ConnectionStrings":{"Default":"x"},"Telegram":{"BotToken":"t"}}`: `SetAsync("bestbuy", {ApiKey:"k1"})` → the file has all three parts; `Get("bestbuy")` = "k1"; the file was replaced, not appended (no `.tmp` left). A second `SetAsync` with "k2" → "k2", the other parts unchanged byte for byte in value.
2. On a copy (`App:Port` 5081): `PUT /keys/bestbuy` → 409; the file is unchanged (its hash before = after).
3. `GET /keys` and `GET /sources?market=US` with a key "SECRET-123" set: no answer contains "SECRET-123". A Best Buy test call that fails with a saved 403 answer writes `lastError` and a log line; neither contains "SECRET-123". The same for a forbidden-address stop of a Best Buy request (`BlockedReason` has no `apiKey=`).
4. Market US off: the abroad lane asks 0 requests (fake handler) while `ebay-us` is on with a key, approved, and a search is due. Market on, source off: 0. Rules not answered: 0. eBay with "Not applied" or "Applied, waiting": 0, and the card says "Needs eBay's approval". Key missing: 0, and the card says "Needs your key". All five set: 1 request.
5. Market GE off, on `ApiFactory` with the worker and the shops: with Focus, Sweep and Check due, a queued live check, a catalog due and a rotation due, `JobRunner.NextAsync` starts no Focus, Sweep, Check, LiveCheck, Catalog or Rotation job, `ShopPlan` picks no Georgian site, and the fake handler sees 0 requests to a Georgian listing site or shop; `SiteClient.SendAsync` for `myauto` throws `SourceOffException` before any request; `PageReader.UsableSourcesAsync` has no `GE` row. Rates and Evidence still run: `RateService.RefreshAsync` asks the National Bank (1 request) and the evidence refresh asks NHTSA. On again: the same jobs as before.
6. The key test (`bestbuy` off, rules answered "They allow it", robots.txt read): `PUT /keys/bestbuy` → exactly 1 `Api` request, counted in `source_usage`; the source is still off after it, and the abroad lane still asks 0. Rules not answered: `PUT /keys/bestbuy` → 409 `rulesFirst`, 0 requests, the file unchanged. `ebay-us` with rules answered and "Applied, waiting": `PUT /keys/ebay-us` → 409 `approvalFirst`, 0 requests (no token request either), the file unchanged; with "eBay approved my Buy API production access" on 2026-12-20: 1 token request and 1 `Api` request.
7. A source stopped with `KeyRefused`: `PUT /keys/bestbuy` with a new key clears the stop (`BlockedAt`, `BlockedReason`, `Trouble` empty) and makes the 1 test call. A source stopped with `Refused` or `Forbidden` is not cleared by a new key: the test answers 409 with the stop.
8. Limit: `ebay-us` at 400 calls today → the next search waits; `POST /abroad/searches/{id}/now` → 409 `noCalls` with tomorrow's date.
9. `POST /abroad/searches {productId}` for a product with barcode `0194253401234`: eBay search `gtin=0194253401234`, Best Buy `upc=194253401234`; for `lego:43240`: eBay `q=LEGO 43240`, Best Buy `modelNumber=43240&manufacturer=LEGO`.
10. The real secrets file is never written by a test (`KeysTests`): the SHA-256 of `ProjectPaths.SecretsFile` is taken before `PUT /keys/bestbuy`, `POST /keys/bestbuy/test` and `DELETE /keys/bestbuy` on `ApiFactory`, and is the same after; no `.tmp` file is left in `.secrets`; the factory's `KeyStore` path is not `ProjectPaths.SecretsFile`.

## 5. LANDED: the landed price in lari

**Story.** "A LEGO set costs 49.99 dollars on eBay. What does it cost me in Tbilisi, and which part of that is a guess?"

### 5.1 What the owner sees and chooses

**Settings, Markets, Import costs** (all from lists):

| Choice | List | Default |
|---|---|---|
| Your forwarder | USA2Georgia, Camex, Gflex, Getit, Other (then: its USD per kg, from a list 7.00 to 12.00 in steps of 0.05) | **USA2Georgia** (its warehouse state and fees are published) |
| Its US address is in | Delaware (0%), Oregon (0%), another state (then: its tax rate from a list 0 to 10% in steps of 0.25) | from the forwarder: USA2Georgia and Gflex Delaware; Camex "tax free, state not given" (0%, estimate); Getit not known |
| US shipping when the shop does not say | 0, 4, 7, 10, 15 USD | **7 USD** (the upper end of Camex's "usually 4 to 7 USD") |
| Weight of a kind | per kind, kg from a list (0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.75, 1, 1.2, 1.3, 1.5, 2, 2.5, 3, 4, 4.5, 5, 7.5, 10, 15, 20, 30: every guess of a kind is on it) and a box size from a list of boxes | `parcel-weights.json` (5.2) |
| Insurance | none, 1%, 2%, 3% of the item | none |
| Count taxes for | To resell · For my own use · Both | **Both** on the product page; ideas, budget and niches always **To resell** |

On a US offer the owner can also change the weight of **that** item (list as above); it is kept on the search line (not on the offer, which is deleted).

**Cost of a US price** (no source, no key; built with `MARKETS` and `LANDED`, before `USAPI`). In Settings, Markets, Import costs and on every Georgian product page while the USA is on: "You saw a price in a US shop? See what it costs in Tbilisi." The owner opens the US shop himself, then gives the dollar price (the one number typed: a price cannot be chosen from a list), the US shipping (list as above, default the setting), the kind (from the kind list; on a product page the product's kind), and the weight and box (lists; default the kind's). The answer is the breakdown of 5.3 for both uses, the item part marked "your price, entered now" (not an estimate), and on a product page the Georgian lines stay as they are above it. Nothing is stored and nothing is read: no US site, no link is followed. This answers the owner's "above 300 lari we need to pay taxes and transportation fees" even when he gets neither key (15.1, 6).

### 5.2 Rules and numbers

All rules come from three data files in Core, each line with its source and the day it was read. A rule without an official source carries `official: false` and every part it makes is an estimate.

- `import-rules.json` (Georgia): limit 300.00 GEL, "up to" inclusive; 30 kg; groups 28 to 97; VAT 18% with the parcel exemption until 2028-01-01; VAT base customs value + duty; state fee bands 20 / 100 / 300 GEL above 300 / 3,000 / 10,000 GEL; duty per kind (`hs`, `dutyPct`, `checked`); the summing rule of the forwarders; the Georgian public holidays by year (Labour Code Art. 30(1), matsne 1155567, consolidated 16/09/2026: 1 and 2 January, 7 January and the other days of the list, with the Orthodox Easter days written out per year, for 2026 to 2028); each with the source of [usa-import-costs.md](research/usa-import-costs.md) (C1 to C14).
- `forwarders.json`: per forwarder the warehouse state, USD per kg, minimum kg, volumetric divisor and when it is used, handling fee bands, clearance fee, days, "as of" date and source (F1 to F5).
- `parcel-weights.json`: per kind a weight and a box, our guesses of 2026-12-07, always shown as estimates. Not in `shop-kinds.json`, so a change never sorts the goods again:

| Kind | kg | Box (cm) | Volumetric /6000 | Note |
|---|---|---|---|---|
| phones | 0.5 | 18 × 10 × 7 | 0.21 | |
| tablets | 1.0 | 30 × 22 × 6 | 0.66 | |
| smart-watches | 0.4 | 15 × 10 × 8 | 0.20 | |
| headphones | 0.6 | 22 × 20 × 9 | 0.66 | |
| laptops | 2.5 | 45 × 32 × 9 | 2.16 | |
| game-consoles | 4.5 | 50 × 40 × 15 | 5.00 | |
| cameras | 1.2 | 25 × 20 × 15 | 1.25 | |
| construction-sets | 1.0 | 35 × 25 × 6 | 0.88 | sets differ a lot: change it per item |
| shoes, sneakers | 1.3 | 35 × 24 × 13 | 1.82 | Camex: never by volume |
| jackets | 1.0 | 40 × 30 × 10 | 2.00 | Camex: never by volume |
| tvs | 15 | 135 × 85 × 15 | 28.69 | a "large thing": not in ideas unless the owner allows large things |
| any other kind | none | none | | "Weight not known: choose it" and no idea until it is chosen |

**The function.** `LandedCost.Of(offer, parcel, rules, forwarder, rate, day, use)` in `GeDeals.Valuation` is pure. It returns every part with `amountGel`, `amountUsd` (when in dollars), `source` (`official`, `offer`, `forwarder`, `setting`, `estimate`) and a short reason, plus `customsValueGel`, `exempt` (with the reason), `arrives` (from, to) and the rate with its day. The order and the formulas are those of [usa-import-costs.md, section 2](research/usa-import-costs.md#2-the-landed-price-step-by-step):

1. Item = offer price × rate. Weight and box: the offer's (Best Buy `shippingWeight` in pounds × 0.4536, `width/height/depth` in inches × 2.54), else the owner's choice for this item, else the kind's default.
2. US sales tax = rate of the warehouse state × (item + US shipping).
3. US shipping = the offer's shipping to the warehouse; eBay's `shippingCost` with `X-EBAY-C-ENDUSERCTX` set to the warehouse ZIP (the exact value is checked at the first call); else the setting (estimate). Best Buy: `freeShipping` true is 0, else its `shippingCost` (Products API docs, "Shipping and Delivery", read 2026-12-07); else the setting (estimate). A shipping of 0 is free shipping that the source said, never an estimate.
4. Freight = USD per kg × chargeable kg. Chargeable: Camex max(real, volume) only when the volume weight is over 10 kg and never for clothing and shoes, at least 0.1 kg; USA2Georgia and Gflex max(real, L×W×H/6000) with the divisor marked "not published, estimate"; Getit real weight. Rounded up to 0.1 kg (estimate: no forwarder but Camex publishes a step).
5. Handling = the forwarder's table on the item price in lari (USA2Georgia: below 100 GEL 1, 100 to 200 GEL 2, 200 to 300 GEL 3, then 2%, 4%, 8%, 12%; the band of exactly 100, 200 or 300 is not said, so the lower band is taken and marked).
6. Customs value = 1 + 2 + 3 + 4 + insurance. Each part is rounded to 0.01 GEL first.
7. Exempt only when: use is own use, customs value ≤ 300.00 GEL, weight ≤ 30 kg, the kind is in groups 28 to 97 (every kind of the app but food), and for VAT the latest arrival (the day of the declaration) is before 2028-01-01. Shipping counts toward the 300 GEL (open question 1 of the research: the cautious choice, said on the screen). Food of groups 02 to 21 for own use has its own limit (500 GEL and 30 kg once a day), not counted: its duty, VAT, state fee and clearance are counted and marked as estimates, with a note. A free parcel at 90% of the limit or more says that a heavier parcel, other shipping or the rate of the declaration day may make it taxed.
8. Duty = the kind's rate × customs value. A kind without a checked rate counts **12%**, the highest, and says "rate not checked: 0, 5 or 12%".
9. VAT = 18% × (customs value + duty).
10. State fee = 20, 100 or 300 GEL by band. A parcel up to 300 GEL counted "to resell" gets 20 GEL, marked estimate (no fee was found for it).
11. Forwarder clearance = its fee (USA2Georgia 16 GEL, Camex 10 GEL), when not exempt.
12. Landed = customs value + handling + (duty + VAT + state fee + clearance when not exempt).

**Arrival** (the waiting time of `IMPORT`): US leg = eBay's `maxEstimatedDeliveryDate` when given, else 7 days (estimate); forwarder = its days (USA2Georgia 10 working days, Camex 7 days); clearance when not exempt = 4 working days. Working days count Monday to Friday and skip the Georgian public holidays of `import-rules.json`. Days the Government adds by ordinance (Art. 30(3)) are not known ahead, and a year without a list says "holidays not counted": arrival is always an estimate. USA2Georgia from Monday 7 Dec 2026: 7 days → 14 Dec, 10 working days → 28 Dec, 4 working days → 29, 30, 31 Dec, then 1 Jan (holiday), 2 and 3 Jan (weekend) skipped → 4 Jan 2027: "Arrives about 4 Jan if bought today (estimate)".

**The rate**: the newest National Bank USD rate in `exchange_rates`. Older than 2 days: every landed price says "Rate of 5 Dec, 3 days old". No rate at all: no landed price ("No dollar rate yet").

### 5.3 Honest wording

The breakdown (a panel opened from every landed price):

> **Landed in Tbilisi, to resell: 243.18 ₾** · For your own use: 157.25 ₾
> 3 of 9 parts are estimates.
>
> | | ₾ | From |
> |---|---|---|
> | Item, 49.99 $ | 129.48 | eBay, seen 2 hours ago |
> | US sales tax | 0.00 | Delaware has no sales tax (USA2Georgia's warehouse) |
> | US shipping | 0.00 | eBay |
> | Freight, 1.0 kg × 9.95 $ | 25.77 | USA2Georgia, tariff of 7 Dec · **estimate**: weight of construction sets, change it |
> | Handling | 2.00 | USA2Georgia |
> | Import duty 12% | 18.63 | **estimate**: rate of toys not checked (0, 5 or 12%) |
> | VAT 18% | 31.30 | Tax Code Art. 164-1, 166 |
> | State fee | 20.00 | **estimate**: no fee found for a parcel up to 300 ₾ declared for resale |
> | Clearance | 16.00 | USA2Georgia |
>
> Bought to resell, so duty and VAT are counted even below 300 ₾ (Tax Code Art. 9 and 199). For your own use a parcel up to 300 ₾ and 30 kg pays none; VAT so until 1 Jan 2028. The 300 ₾ count the shipping too (cautious: the law says "value"). Rate of the National Bank: 2.5902 ₾ per $, of 5 Dec; customs uses the rate of the day of the declaration. Not counted: your bank or card converts at its own rate, usually above the National Bank's (and the forwarder may bill its freight at its own rate, unverified); courier inside Georgia. **This is an estimate, not a customs decision.**

Words never used: "tax free" for a resale line, "save", "split" (no text suggests sending parcels apart to stay under 300 ₾; a test checks it). Parcels of one store on one flight: "Customs may add up parcels of the same shop on the same flight (forwarders say so)."

### 5.4 API and data files

- `GET /abroad/offers/{id}/landed?use=resell|own` → `LandedDto(Parts[]{name, gel, usd, from, estimate, why}, CustomsValueGel, Exempt, ExemptWhy, TotalGel, Rate, RateDay, RateDaysOld, Arrives{from,to}, Estimates, Notes[])`.
- `GET /import/rules` → the rules of the three files with source and day ("How we count", linked from every breakdown).
- `POST /import/landed` `{priceUsd, shippingUsd, kind, weightKg?, boxCm?}` → `LandedDto` for both uses (Cost of a US price, 5.1); 400 with the field for a price of 0 or below, a kind not in the list, or a weight not in the list. Writes nothing.
- `PUT /settings` + `Import` (`Forwarder`, `UsState`, `SalesTaxPct`, `UsShippingUsd`, `InsurancePct`, `Weights` per kind, `TaxesFor`). No migration.

### 5.5 Tests (`LandedCostTests`, pure)

Rate 2.5902, day 2026-12-07, USA2Georgia, Delaware, unless said.

1. LEGO 49.99 USD, shipping 0, kind construction-sets (1.0 kg): item 129.48, freight 25.77, customs value 155.25, handling 2.00. Own use: exempt, total **157.25**. To resell: duty 18.63 (12%, estimate), VAT 31.30, state fee 20.00 (estimate), clearance 16.00, total **243.18**; `Parts` marks 3 of 9 as estimates: freight (the weight of the kind), duty (rate not checked), state fee (none found for a parcel up to 300 ₾ to resell). Own use: 1 estimate (freight).
2. The same with a checked duty of 0%: to resell VAT 27.95, total **221.20**.
3. Phone 629.00 USD, 0.5 kg, duty 0% checked: item 1,629.24, freight 12.89 (4.975 USD), customs value 1,642.13, handling 32.58 (2%), VAT 295.58, fee 20, clearance 16, total **2,006.29** for both uses; not exempt ("above 300 ₾").
4. The limit: own use, customs value exactly 300.00 GEL → exempt; 300.01 → duty and VAT and fee 20. Weight 30.0 kg at 200 GEL → exempt; 30.1 kg → not exempt ("over 30 kg").
5. VAT end: own use, 155.25 GEL, day 2027-12-31 → VAT 0; day 2028-01-01 → VAT 27.95 counted, marked estimate, note "The parcel exemption from VAT ends on 1 Jan 2028; what applies after is not settled."
6. Fee bands: customs value 2,999.99 → 20; 3,000.01 → 100; 10,000.01 → 300.
7. Camex, box 40 × 30 × 10 cm, 1.2 kg (volume 2.0 kg, under 10) → 1.2 kg × 8.95. Box 60 × 50 × 40, 8 kg (volume 20 kg) → 20 kg. The same box as shoes → 8 kg. 0.05 kg → 0.1 kg.
8. USA2Georgia, the same 40 × 30 × 10 box at 1.2 kg → 2.0 kg, the part marked "divisor not published, estimate".
9. Handling of USA2Georgia: item 77.68 GEL → 1; 150 → 2; 250 → 3; 1,000 → 20.00.
10. Best Buy weight 2.2 lb, 10 × 8 × 3 in → 1.0 kg real, box 25.4 × 20.3 × 7.6 cm (volume 0.65 kg) → 1.0 kg, weight "from Best Buy", not an estimate.
11. A kind without a weight → no total, `Parts` says "Weight not known: choose it".
12. Rate valid from 2026-12-04 on 2026-12-07 → `RateDaysOld` 3, the note "Rate of 4 Dec, 3 days old". No rate → no landed price.
13. Arrival from Monday 2026-12-07, USA2Georgia, not exempt → 4 Jan 2027 at the latest (1 Jan is a holiday, 2 and 3 Jan a weekend); with an empty holiday list → 1 Jan 2027 and the note "holidays not counted"; Camex (7 days) → 25 Dec 2026.
14. Texts: no landed text or note contains "split", "tax free" (for resale) or "save".
15. Cost of a US price (`ImportRulesTests`, `ApiFactory`): `POST /import/landed {priceUsd: 49.99, shippingUsd: 0, kind: "construction-sets"}` → to resell **243.18**, own use **157.25**, the item part "your price", not an estimate; no row of any table changes and the fake handler sees 0 requests. With no source switched on and no key set: the same answer. `priceUsd: 0` → 400 `priceUsd`.

## 6. USAPI: the first US sources

**Story.** "eBay and Best Buy, through their own APIs, and only for what I chose."

### 6.1 Why these two

Of the 34 US sources of the scan, these are the only official ones whose access does not need sales, a paid plan or an approval per brand. Neither is sure for a private person: Best Buy gives its free key only to a company e-mail (not Gmail or Yahoo, its developer blog of 2016; an address on his own domain unverified), and eBay's production Buy APIs need eBay's approval through EPN ("an additional license", "based on the proposed business model"). So both stay off until the owner has them (15.1, 4 and 6), and "Cost of a US price" (5.1) works without either. Best Buy brings retailer codes and weights; eBay brings the widest choice and used goods. Woot was a third until it stopped giving out keys on 2026-11-20 (only CJ affiliates get its feed now). Everything else needs sales, a paid plan or an approval per brand, or forbids programs ([usa-sources.md](research/usa-sources.md)).

### 6.2 How each is read

A new lane in `ShopLanes` (like the ninth lane for a look, `ShopLanes.cs:112`) runs `AbroadReader.NextAsync`: the search that is most overdue, one source at a time, one request at a time per source, through `SiteClient`.

| | eBay | Best Buy |
|---|---|---|
| Token | `POST https://api.ebay.com/identity/v1/oauth2/token`, Basic auth of App ID and Cert ID, `grant_type=client_credentials`, scope `https://api.ebay.com/oauth/api_scope`; kept **in memory only**, renewed 5 minutes before its 2 hours end | — |
| Request | `GET /buy/browse/v1/item_summary/search` with `Authorization: Bearer`, `X-EBAY-C-MARKETPLACE-ID: EBAY_US`, `X-EBAY-C-ENDUSERCTX` (warehouse ZIP), `limit=50` | `GET /v1/products(...)?format=json&show=…&pageSize=100&apiKey=…` |
| Taken from the answer | `itemId`, `title`, `price`, `condition`/`conditionId`, `epid`, `categories`, `shippingOptions[0].shippingCost`, min/max delivery, `itemEndDate`, `itemWebUrl`, `itemLocation.country`, and the place in eBay's answer (`source_rank`, for eBay's order in 7.3) | `sku`, `name`, `type`, `upc`, `modelNumber`, `manufacturer`, `condition`, `preowned`, `salePrice`, `regularPrice`, `priceUpdateDate`, `shippingWeight`, `width`, `height`, `depth`, `url`, `categoryPath.name`, `freeShipping`, `shippingCost` |
| Never taken | `seller` (username, feedback, user id, legal info), `image`, `shortDescription` | reviews; every product of `type` game, movie or music (4.2) |
| Condition | 1000 New; 1500, 1750 Opened; 2000 to 2500 Refurbished; 2750 Like New, 2990 and 3010 (Pre-owned Excellent and Fair, clothing only) and 3000 to 6000 Used; 7000 "for parts" left out | `condition` and `preowned`; Open Box "excellent", "certified" → Opened |

**Kind** of an offer: `ShopKinds.Judge` with the source code, the source's category (eBay category name, Best Buy category) as the site kind, the title, and the price in lari for one piece (so `deviceFrom` keeps "Case for iPhone 15" at 9 USD out of phones). The owner's choices of `site_kinds` work for US categories too (Settings, Sites, Not sorted, Categories, filtered by market). **Device key** with `ShopModels`, as for Georgian titles. A title with a word of `never` in `shop-models.json` (refurbished, bundle, …) gets no device key.

### 6.3 Short copies, not history

`abroad_offers` holds one row per offer **while it may be shown**. It is the only table of the app whose rows are deleted on purpose, because the licences ask for it (system design guide 3.1, "History is never deleted", stays true for every Georgian table and for every table of the owner).

| Source | Shown while | Deleted |
|---|---|---|
| eBay | read at most **6 hours** ago (8.1(c)), and `itemEndDate` not passed | 24 hours after it was read, or at once when it ended (8.1(b)) |
| Best Buy | read at most 24 hours ago | at most 48 hours after it was read. The licence (developer.bestbuy.com/legal, Prohibited Uses): "store or cache any Content except on a temporary basis not to exceed seventy-two (72) hours" and "solely as necessary to provide better response times for displaying such Content" |

**Best Buy's copy is for display only.** The licence allows the copy only to display Best Buy's content faster. So a stored Best Buy row is used only where a page shows that offer: the "In the USA" block of a product page and of search (with its automatic pair by UPC or model number, worked out when the page asks), and its landed breakdown when the owner opens it. It is **never** used for import ideas (8.1), Spend my budget (8.2), niche sign I (8.3), the "Same in the USA?" proposals (7.2: a Best Buy offer is paired by its codes or not at all, so no Best Buy SKU is kept in `market_pairs`), or the pair counts of Data health (9: for Best Buy only how many rows are held, may be shown and were deleted, which is our own bookkeeping, not its content). The other reading, ideas that ask Best Buy live when the page is opened, costs calls on every visit and is left to the owner's answer (15.1, 7).

An offer that is older than it may be shown is not shown at all: "Older than 6 hours: eBay does not allow us to show it. [Look again now]". No average, middle or lowest of US prices is ever stored; landed numbers are worked out when a page asks. A plan saved from an import idea keeps the owner's own numbers (title, price, costs), never the eBay link or seller.

**Best Buy's duties**, wherever a Best Buy offer is shown (product page, search, its breakdown): the words **"Data from Best Buy"** ("You must clearly and conspicuously attribute the source of all Content as received from Best Buy") and the button **`[Open on Best Buy]`** with the offer's own `url`, never hidden or changed ("You may not modify, obscure or otherwise disable the functioning of links to the Website"). eBay offers carry `[Open on eBay]`.

**Backups never hold US offers.** The daily dump and the dump before an update (`Backup.DumpAsync`, the only place that runs `pg_dump`) get `--exclude-table-data=abroad_offers`: the table's definition is in the dump, its rows are not. Otherwise the licences' deletion (eBay 3.1(b) "All intermediate copies must be deleted when they are no longer required", 8.1(b); Best Buy 72 hours) would be broken by the 14 daily dumps, the monthly dumps kept for ever and the second copy on another drive. An exclude pattern that matches no table is no error for `pg_dump`, so the dump of a database before the migration still works. A restore brings back an empty `abroad_offers`; the next reading fills it.

### 6.4 Changes to the door (`SiteClient`)

- **`RunKind.Api`** (new, stored as text, no migration): counted in `source_usage` like a page; robots.txt of the **API host** is read before the first call of a day and obeyed like a shop's (eBay: `api.ebay.com/robots.txt` answered 404 on 2026-12-07, so no rules).
- **robots.txt of an API host that wants a key.** `api.bestbuy.com/robots.txt` answered **403** (application/json) to a plain request on 2026-12-07. Today `ReadRobotsAsync` asks it through `SendAsync(RunKind.Robots)`, and `SendOnceAsync` → `RefusalReason` stops the source on 401 or 403 (`BlockAsync`, `Refused`): Best Buy would stop before its first call. The rule for a source of `market != 'GE'` with an access type from `abroad-sources.json` (an API source): **no key is ever sent to `/robots.txt`** (no header, no query); a **401 or 403** on its robots.txt is not a refusal: it is stored like the "no robots file" case of 0.10 (trouble `NoRobots`, `RobotsText` empty, nothing read), and the owner answers it once on the card (4.4). Answered "Yes", the API is read with no rules until robots.txt gives a list again (then the answer is forgotten, as today); "No" leaves the source off. A 429 or a challenge on robots.txt stops the source as today. Georgian sites keep today's rule.
- **A key is added in the request factory only, after every check.** The path checked against robots.txt and every text that can be stored (`BlockedReason`, `collection_runs.error`, a log line) is the path **without** the query. Best Buy's address with `apiKey=` exists only inside the factory.
- **The key test.** `SendAsync(…, keyTest: true)` is the only way to send to a source that is off: `CheckUsableAsync` lets it pass when the source is off **and** its `RulesAnswer` is `Read` ("They allow it") **and** a key is set; it allows exactly **one** counted `Api` call (plus robots.txt and, for eBay, the token request) and never switches the source on. A source stopped for any reason other than `KeyRefused` stays stopped: the test answers with the stop. Saving a new key (`PUT /keys/{source}`) first clears a `KeyRefused` stop (`BlockedAt`, `BlockedReason`, `Trouble`), then makes the test. When robots.txt waits for the owner's answer, the test is not made and the card says "Key saved, not tried: answer about robots.txt first"; `[Try the key]` makes it later.
- **Refusals, per source.** eBay: 401 (also `invalid_client` from the token request) → the new trouble `KeyRefused` ("eBay refused your key"); 403 and 429 → `Refused`, `RateLimited` as today. Best Buy answers **403** both for a key that is not valid and for a day's calls that are used ("403: The API key is not valid, or the allocated call limit has been exceeded", its docs), and names no 401. So for Best Buy: a 403 on the **key test**, or on the **first call of a Tbilisi day** (no `Api` call counted before it that day) → `KeyRefused` ("Best Buy refused your key"); any other 403 → `Refused` with the words "Best Buy answered 403: the key is not valid or today's calls are used (Best Buy gives one answer for both)". `KeyRefused` stops the source until the owner saves a key or presses Continue reading. A challenge page from an API is a refusal, as today.
- **No failed page is kept** for `RunKind.Api` (`RawStore.SaveFailedAsync` is never called): an answer can hold seller data. A parse error logs the source, the status and the JSON field that was missing.
- The API `HttpClient` gets `RemoveAllLoggers()`.

### 6.5 API and database

- `GET /abroad/offers?productId=&q=&kind=&page` → `AbroadOfferDto(Id, Source, Title, Condition, PriceUsd, ShippingUsd?, SeenAt, ShownUntil, Url, Kind, LandedResellGel, LandedOwnGel, Estimates, Match?)`; only offers that may be shown.
- Database: `abroad_offers`, `abroad_searches` (section 10).

### 6.6 Tests (`AbroadReaderTests`, `SiteAccessTests`, `StartTests`; fake handler, saved answers, no live call)

Keys are set through the factory's `KeyStore` on its temp file (4.3, 4.6), never in the real secrets file.

1. eBay: a token call with Basic auth of "app:cert" and the scope; then a search with `Bearer`, `X-EBAY-C-MARKETPLACE-ID: EBAY_US`; a saved answer of 3 items (one `conditionId` 1000, one 3000, one 7000) → 2 offers stored (New, Used), none with a seller field (the entity has none: a reflection test over its properties: no `seller`, `user`, `feedback`, `username`). A second search within 2 hours asks no new token.
2. Best Buy: the request URL has `apiKey=K`; after a 403 on the third call of a day the source is `Refused` with "the key is not valid or today's calls are used", and `BlockedReason`, `collection_runs.error` and the log contain no "K". A product with `shippingWeight` 2.2 and 10 × 8 × 3 in → weight 1.0 kg, box 25.4 × 20.3 × 7.6.
3. Best Buy's answer of 4 products, one each of `type` hardgood, game, movie and music → 1 offer stored. Every Best Buy offer in `GET /abroad/offers` and in the product block has the source words "Data from Best Buy" and its `url` unchanged.
4. Key refused, from saved answers: Best Buy 403 on the key test → `KeyRefused`; Best Buy 403 on the first call of a Tbilisi day → `KeyRefused`; eBay token answer 401 `invalid_client` → `KeyRefused`. Each: 0 further requests until a new key is saved.
5. Short copies: an eBay offer read at 10:00 is shown at 15:59 and not at 16:01; at 10:01 the next day the row is gone. A Best Buy offer read at 10:00 is shown until 10:00 next day and gone after 48 hours. An eBay offer with `itemEndDate` passed is gone at the next cleanup.
6. Kind: "Case for iPhone 15 Pro Max" at 9.00 USD → `phone-cases`, no device key; "Apple iPhone 15 128GB Unlocked" at 629 USD → `phones`, device key "Apple iPhone 15, 128 GB".
7. robots.txt of the API host 404 → read; `Disallow: /buy/` → stopped `Forbidden`, the reason without any query.
8. No Georgian table changes: after reading 100 US offers, counts of `shop_items`, `shop_prices`, `shop_products` and `finds` are unchanged.
9. robots.txt of an API host with a key (`SiteAccessTests`): a saved 403 JSON answer for `bestbuy`'s `/robots.txt` → trouble `NoRobots`, `BlockedAt` empty, 0 API requests; the robots request had no `apiKey` and no key header. After the owner's "Yes" → the next search sends 1 API request; `BlockedReason` is empty and no stored text holds "apiKey". The same 403 for a Georgian site → stopped `Refused`, as today. A 429 on that robots.txt → `RateLimited`.
10. Backups (`StartTests`, beside its `DailyAsync` tests): with 3 rows in `abroad_offers`, a daily dump restored into a scratch database has the table `abroad_offers` with 0 rows, and `sources` with all its rows. The dump before an update the same.

## 7. PAIRS: US prices next to Georgian ones

**Story.** "On the page of the LEGO set I see Brickline 179 ₾, Kubiki 298 ₾, and under them: eBay 49.99 $, about 243 ₾ in Tbilisi to resell."

### 7.1 Which offer belongs to which Georgian product

Nothing joins a US offer into a Georgian product. An offer **points** to a product, in one of three ways:

| Way | How | Counts as |
|---|---|---|
| **By code of a shop** (automatic) | Best Buy `upc` (12 digits, a 0 put in front) = the Georgian barcode (13 digits); or Best Buy `manufacturer` + `modelNumber` = the Georgian `model_key` (`lego:43240`) | **Careful** (codes printed by shops, as in 0.10) |
| **Proposed, answered by the owner** (eBay offers only: a Best Buy offer is paired by its codes or not at all, 6.3) | eBay offers found by `gtin=` (eBay's own matching, sellers choose it); LEGO set number in an eBay title; the same device key; title words of the same brand and kind, at least 75% the same, prices at most 1.5 times apart after landed cost | **Normal** after `[Same]` |
| **Never** | Different device keys; a `never` word (refurbished, bundle, case, compatible, custom, minifigure, instructions only, no box); "for parts" | — |

Why so strict: US versions differ under the same name (carrier-locked or eSIM-only phones, 110 V appliances with US plugs, US keyboards). Of the 17,801 current Georgian products with a barcode, 510 have a US or Canadian barcode, and none is a phone (section 2). So **most pairs will need the owner's answer**. Pairs by code come only from Best Buy, whose offers are shown but not used for ideas (6.3), so Careful has no import lines in 0.11. The page says so.

### 7.2 "Same in the USA?"

A fourth tab of Settings, Sites, Not sorted, built like "Same product?" of 0.10: 30 pairs a page, each with the Georgian product (title of each shop, price, age) and the US offer (source, title, condition, price, age), the reason ("Same model by the titles: Apple iPhone 15, 128 GB", "eBay says this barcode", "Same LEGO set number 43240"), and the differences of US versions of that kind (7.4). `[Same]`, `[Not the same]` (never again), `[Skip]` (7 days).

An answer is stored for the **US identity**, not for the offer, which will be deleted: `gtin:0194253401234`, `ebay-epid:…`, or `device:apple|phones|15|memory=128` for a whole model. So a new eBay offer of the same model is paired at once after one `[Same]` on the model; an answer by device key says so: "All US offers with this model will count as the same. Not for refurbished or used ones."

### 7.3 Search and the product page

- **Product page**, a new block **"In the USA"** under "Where", when the USA is on: at most 5 offers that may be shown, in two parts: **Best Buy**, cheapest landed first, and **eBay**, in the order eBay returned them (never sorted by us, 7.3 below). Each offer with source, condition, the dollar price, its age, **landed to resell** and **for own use** in lari, "3 estimates", `[How we count]` and `[Open on eBay]` or `[Open on Best Buy]` with "Data from Best Buy". Above it the match: "By Best Buy's barcode" or "You said it is the same on 8 Dec" or "Proposed: is it the same? [Answer]" with `[Same]` `[Not the same]` `[Skip]` right there (the same answers as "Same in the USA?"). When nothing is known: "Not looked for in the USA yet. [Look in the USA]". When a search exists but no offer may be shown: "Nothing in the USA to show now. eBay offers may be shown for 6 hours; the next look is at 16:00." When the product's own searches found offers that may be shown but none is paired: "2 offers found by your search in the USA; none is paired with this product. [Offers]" (the offers of its searches, as on What to look for in the USA), with "No dollar rate yet" when there is no rate.
- **Search results** (`/finds`), a block "In the USA" after the Georgian lines, when the USA is on: at most 5 offers whose titles have the words, from the chosen searches only, in the same two parts and orders as the product page: "From your searches in the USA, not from all of the USA." Georgian lines, orders, counts and filters do not change.
- The landed price is always beside the dollar price, never alone: "49.99 $ · about 243 ₾ in Tbilisi to resell".
- **eBay offers are never sorted by us.** eBay's Buy APIs Requirements, "Sort browse": "Prohibited: Disabling eBay's sort functionality. Partners and users are not permitted to sort items." The rule sits in the display and checkout requirements, under "Fixed Price Items", so whether it covers this app is unclear (owner's question 15.1, 4). Until eBay or EPN answers: eBay offers are shown in the order of eBay's answer (`source_rank`, no `sort` parameter sent), in a block apart from Best Buy, and the page says "In eBay's order". Best Buy offers may be sorted by landed cost.
- **eBay's other display requirements** (Buy APIs Requirements, read 2026-12-07; [usa-sources.md, 2.1](research/usa-sources.md#21-ebay-browse-api-ebay_us)). They are written for partners that sell eBay items in a guest checkout, and they name where each applies. For search results: fixed-price items only (done: auctions are left out, 4.2), no re-sorting (above), domestic delivery (done: `itemLocationCountry:US`, delivered to the forwarder's US address; no cost to Georgia is shown, section 3). For the **View Item page**, the cart and the checkout: the eBay logo, an eBay image, the seller's user name, returns, payment methods and more. The app has no View Item page, no cart and no checkout: its "In the USA" line is a search result, a title, condition, price, shipping and age, with `[Open on eBay]` to eBay's own item page, where eBay shows the seller, its logo and the rest. So no seller field is taken or stored (6.2). Whether EPN agrees is asked with question 15.1, 4; if EPN says the line counts as a View Item page, eBay leaves the app until the owner decides.

### 7.4 US versions: "against it" lines per kind

A small data file `us-versions.json`: phones "US iPhones since the 14 have no SIM tray (eSIM only); eBay phones may be locked to a US carrier"; TVs, kitchen and home appliances "US plug and 110 to 120 V"; laptops "US keyboard"; game consoles "check the region of games and the power supply" (unverified per model). Shown on pairs, on "In the USA" and on import ideas. These are general notes, said as such.

### 7.5 API, database, tests

- `GET /abroad/same?page` → `AbroadPairDto(Product, Offer, Reason, Model?, Notes[])`; `POST /abroad/same/join {productId, usKey}`, `POST /abroad/same/not`, `POST /abroad/same/skip` → 200; 409 `notAPair` when the pair does not pass 7.1 now; 404 when the product is gone.
- Database: `market_pairs` (section 10).
- Tests (`AbroadPairTests`, with the database):
  1. Best Buy `upc` "194253401234" and a Georgian barcode "0194253401234" → paired, Careful, no question. "4600699506577" (a Georgian barcode) and a Best Buy UPC "600699506577" → not paired (the 13-digit code does not start with 0).
  2. Best Buy `LEGO` / `43240` and Georgian `lego:43240` → Careful. An eBay title "LEGO 43240 Maleficent's Dragon Form NEW SEALED" → proposed, reason "Same LEGO set number 43240". "LEGO 43240 minifigure only" and "Compatible with LEGO 43240" → never.
  3. Device key: eBay "Apple iPhone 15 128GB Unlocked" and the Georgian product "Apple iPhone 15 128 GB" → proposed; `[Same]` → a new eBay offer of the same key read the next day is paired without a question; a refurbished one is not.
  4. `[Not the same]` on `gtin:…` → never proposed again, also for new offers with that GTIN; `[Skip]` → again after 7 days.
  5. A Georgian product of 3 shops with a paired offer: its Georgian lines, verdicts and `finds` row are the same before and after (`finds` compared field by field).
  6. `/finds?q=lego 43240` with the USA off → no "In the USA" block in the answer; on → the block with 1 offer; the Georgian `Lines` and `Total` equal.
  7. Order: 3 eBay offers of one product with `source_rank` 1, 2, 3 and landed 300, 200, 250 ₾ → shown 1, 2, 3 in the eBay part; 2 Best Buy offers at 260 and 240 ₾ → shown 240, 260 in the Best Buy part. No eBay request carries `sort=`.

## 8. IMPORT: buy in the USA, sell in Georgia

**Story.** "I have 2,000 ₾. Is there anything that is cheaper to bring from the USA than to buy here, after all the costs?"

### 8.1 Ideas from the USA

A new path `ImportIdeas`, beside `ResellIdeas`; Georgian ideas do not change. A new tab **"From the USA"** in Buy to resell (only when the USA is on), with the warning on top: *"Differences between a US asking price with estimated costs and Georgian asking prices. Not profit. You must find the buyer."*

An import idea is a US offer that may be shown, paired with a Georgian product (7.1), where the rules below hold. Ideas are lines of **Georgian products**, ranked as Georgian ideas are; the US offer of a line is an **eBay** offer (Best Buy's copy is for display only, 6.3), the **first in eBay's order** that passes the rules, never the cheapest picked by us (7.3, "eBay offers are never sorted by us"). If eBay says that ranking these lines is sorting its items too, eBay leaves ideas, the budget and sign I, and stays on the product page and in search.

| Rule | Value |
|---|---|
| Buying price | **landed to resell** (5.2), never "own use" |
| Sell limit | the **cheapest current new Georgian shop price** of the product (current = seen in the last 7 days; "Check it first" prices never count; a cheaper one to check first makes the product a question, no idea, as in Georgian ideas), as `ResellReasons.Limit`: nobody pays a reseller more than a Georgian shop asks |
| Selling price | Careful: the limit × (1 − `NegotiationPct`, 5%), or the Georgian second-hand price (12 ads or more) when lower. Normal and Open: the limit. A Used, Opened or Refurbished US offer: **only** the Georgian second-hand price; without one, "We cannot say" and no idea |
| Left over | `ResaleMath` as today, with the costs of the profile of its category ("before costs" when not set) |
| Smallest left over | at least the smallest difference of Settings (10 ₾) per piece, and 15% (Careful), 10% (Normal), 5% (Open) of the money |
| Careful | only pairs by a shop's code, and a checked duty rate for the kind (no 12% guess). In 0.11 only Best Buy gives a shop's code, and Best Buy is not used for ideas (6.3): **Careful has no import ideas** until the owner's answer 15.1, 7 allows Best Buy in them, and the tab says so |
| Never | kinds that are never ideas in Georgia (food that does not keep, tobacco, alcohol, medicines, weapons, adults, copies…); "large things" unless allowed; a kind without a weight; offers older than allowed |

Each line: the US offer (source, title, condition, $ price, age), landed to resell with the count of estimates, the Georgian limit (shop, price, age), sell for, left over, ratio, **arrives about** (5.2), **for** ("Brickline, the cheapest Georgian shop, asks 179 ₾ (seen today)"), **against** (always: "Costs carry 3 estimates"; "No Georgian warranty"; the US version notes of 7.4; "The Georgian price is of today; your parcel arrives about 4 Jan"; "Customs may add up parcels of the same shop on the same flight"), and the day it can be judged against our Georgian history ("Usual price of the Georgian shop: from 18 Dec"). Buttons: `[How we count]`, `[Open on eBay]` (the offer's link, opened by the owner), `[Calculate a resale]` (a plan with the item price as buying price and the other parts as named costs), `[Not the same]`.

Worked numbers (US prices made up; 2,000 ₾, no costs set):

| | LEGO 43240 | Phone, model paired by the owner |
|---|---|---|
| US offer | 49.99 $ new, free shipping | 629.00 $ new, free shipping |
| Landed to resell | 243.18 ₾ | 2,006.29 ₾ |
| Georgian limit | 179 ₾ (Brickline; Kubiki's 298.30 ₾ does not count, Brickline is cheaper) | 2,899 ₾ (made up) |
| Sell for (Normal) | 179 ₾ | 2,899 ₾ |
| Left over | −64.18 ₾: **no idea** | 892.71 ₾ (44%): **an idea** (Normal; not Careful: no shop code) |
| At 29.99 $ | landed 173.71 ₾, left over 5.29 ₾ < 10 ₾: **no idea** | |

The LEGO case shows why the cap matters: the gap to Kubiki that makes Georgian LEGO ideas does not exist for an importer, because Brickline sells it for less.

### 8.2 Spend my budget: "Include the USA"

A switch **Include the USA** on the Budget tab, off by default, shown only when the USA is on. When on:

- Import ideas join the pool with their landed cost as the price of one piece; their order and limits are those of `BudgetMix` (most left over per lari, 40% at most in one kind, 50% at most at one shop; all of eBay counts as one shop, since no seller is kept). An eBay line carries the eBay offer chosen as in 8.1 (eBay's order, not the cheapest).
- **Waiting time**: a US line is placed only when it arrives (5.2) at least 7 days before the sell-by day; else "not placed: arrives too late (about 4 Jan)". Money is tied up from today to the sell-by day as for other lines; the line says "arrives about 4 Jan".
- **One parcel per line**: the pieces of one line are one parcel of one shop. Taxes are always counted (to resell), so the line never depends on staying under 300 ₾. The page says: "Each line is one parcel, taxed as goods to resell."
- The coverage line adds: "US offers compared: 140, paired with a Georgian product: 23."

### 8.3 Niches: sign I, "Cheaper to bring from the USA"

A new sign in `NicheFinder`: of the goods of the niche that have a paired US offer, at least 3 and 20% are import ideas (8.1). Strong for Normal and Open; never in Careful (no import idea is Careful in 0.11, 8.1). Only eBay offers count (6.3). The card names the offers, the landed costs and "costs carry estimates". It never makes a niche alone in Careful.

### 8.4 Ages, "too early to say"

- Every US price says its age and how long it may be shown ("seen 2 hours ago · eBay: shown for 6 hours").
- Every Georgian price says its age, as in 0.10.
- "Is this a low price for the USA?": "We cannot say. We keep no history of US prices: eBay and Best Buy allow only short copies."
- "Is the Georgian price its usual price?": "Too early to say: from 18 Dec" (until our own history allows it).

### 8.5 API and tests

- `GET /resell/import?money=&risk=&kinds=&page` → `ImportIdeaDto(Offer, Landed, Product, Limit, LimitShop, LimitSeenAt, SellFor, LeftOver, Ratio, Arrives, For[], Against[], JudgeOn)`; `GET /resell/budget?…&includeUsa=true`; niches carry sign `I`.
- Tests (`ImportIdeaTests`, `BudgetMixTests`, with the database):
  1. The LEGO of 8.1: Georgian 179 (Brickline) and 298.30 (Kubiki), eBay 49.99 $ → no idea; Georgian ideas of the same product unchanged (Brickline against Kubiki stays an idea).
  2. The phone of 8.1 with an owner pair: Normal → idea, left over 892.71, ratio 44%; Careful → not an idea (no shop code). The same product with a Best Buy UPC pair and no eBay offer: no line in any risk (Best Buy is for display only), and the Best Buy offer is still in the product's "In the USA" block.
  3. A Used eBay offer with a Georgian second-hand price of 1,450 ₾ (12 ads) → selling price 1,450 less 5% (Careful); without a second-hand price → no idea, "We cannot say".
  4. A Georgian limit seen 8 days ago → no idea. A "Check it first" Georgian price is never the limit.
  5. Budget with Include the USA, sell-by 30 days from 2026-12-07, USA2Georgia: the phone line arrives about 4 Jan (28 days) → not placed ("arrives too late"); sell-by 60 days → placed. With the switch off → the answer is equal to 0.10's for the same data.
  6. Two pieces of one line: one state fee and one clearance, not two.
  7. Sign I: a niche with 4 paired goods, 3 of them import ideas → sign met (Normal); with 2 → not met.
  8. Texts of the tab: the warning, "Not profit", no "split", no "will sell".
  9. eBay choice: a product paired by the owner with 2 eBay offers that pass, `source_rank` 1 at 2,050 ₾ landed and `source_rank` 2 at 1,990 ₾ → the line uses `source_rank` 1. A Best Buy offer that would pass is never an idea line, a budget line or a good of sign I, and `GET /abroad/same` proposes no Best Buy offer.

## 9. USHEALTH: data health of US sources

**Data today** gets a second line when the USA is on:

> USA: 1 of 2 sources read (Best Buy); eBay needs your key. 1,240 offers held, 980 may be shown now. Calls today: Best Buy 41 of 300. 23 eBay offers paired with a Georgian product. Dollar rate of 5 Dec (2 days old).

**Settings, Sites, Data health**, filtered by market USA: one row per US source: key (needs your key / works since / refused on), rules answered, calls today of the limit and of the source's quota, last success and failure, searches due and overdue, offers held, may be shown, deleted today (by the licence rule), paired (eBay only: Best Buy rows are used only to display them, 6.3). One action each: "Add your key", "Read its rules", "Continue reading", "Switch on", "Nothing to do".

`source_days` gets its row for US sources like any source (`goods` = offers held, `seen2d` = offers that may be shown). No new table.

Tests: a US source with 3 offers that may be shown and 2 that may not → Data health says 5 held, 3 shown; a source without a key → action "Add your key"; a rate valid from 3 days ago → "3 days old" in the line.

## 10. Tables: one migration `Version011Abroad`

After `20261207021700_Version010Same`. Only additions. Read the warning about `dotnet-ef` in TECHNICAL.md, section 11, before making it.

| Table | Change | Feature |
|---|---|---|
| `sources` | `market text not null default 'GE'` | `MARKETS` |
| `abroad_searches`, new | `id serial`, `market text`, `source_code text null` → `sources` (null: all sources of the market), `product_id bigint null` → `shop_products` on delete cascade, `kind_code text null`, `brand text null`, `words text null`, `conditions text[]`, `max_usd numeric(14,2) null`, `made_by text` (`ideas`, `kind`, `product`, `words`), `weight_kg numeric(6,2) null`, `box_cm int[] null`, `paused boolean not null default false`, `read_at jsonb` (per source), `created_at timestamptz`. Index on `product_id` | `MARKETS` |
| `abroad_offers`, new | `id bigserial`, `source_code text` → `sources`, `external_id text`, `market text`, `title text`, `condition text`, `price numeric(14,2)`, `currency text`, `shipping numeric(14,2) null`, `delivery_from date null`, `delivery_to date null`, `ends_at timestamptz null`, `url text`, `site_kind text null`, `kind_code text null`, `device_key text null`, `gtin13 text null`, `maker_key text null`, `us_key text`, `weight_kg numeric(6,2) null`, `box_cm int[] null`, `search_id int null` → `abroad_searches` on delete set null, `source_rank int null` (the place in the source's answer, for eBay's order), `read_at timestamptz`, `show_until timestamptz`, `delete_at timestamptz`. Unique (`source_code`, `external_id`, `search_id`): one copy per line; indexes on `gtin13`, `maker_key`, `device_key`, `delete_at`. **No seller column.** Rows are deleted by `delete_at` (6.3) | `USAPI` |
| `market_pairs`, new | `product_id bigint` → `shop_products` on delete cascade, `us_key text`, `answer text` (`Same`, `NotSame`), `said_at timestamptz`, `skip_until date null`, `reason text`. Key (`product_id`, `us_key`) | `PAIRS` |
| `settings` (jsonb, no migration) | `Markets`, `AbroadIdeaProducts`, `Import` | `MARKETS`, `LANDED` |
| enums as text, no migration | `RunKind.Api`, `SiteTrouble.KeyRefused`, niche sign `I` | `USAPI`, `IMPORT` |

- A join of two Georgian products (`ShopRepair.JoinAsync`) copies `market_pairs` answers of the product that goes, like `shop_not_same` in 0.10, and **moves its `abroad_searches` rows** (`product_id`) to the product that stays, in the same join and before `db.Remove(newer)` (`ShopRepair.cs:177`), so the cascade never deletes the owner's "Look in the USA" search or the weight and box he chose. When the product that stays already has a search for the same source, that one stays, and takes the weight and box of the other when it has none; the other is dropped. Test (`ShopRepairTests`): product B with a search (`bestbuy`, 2.0 kg, box 40 × 30 × 10) joined into A without one → A has the search with 2.0 kg and the box, B's row is gone, the count of `abroad_searches` is 1; A with its own `bestbuy` search without a weight → one search, with 2.0 kg.
- `ShopMigrationTests`: all old tables have the same content after `Up`; `Down` drops what was added and leaves the rest.
- Size: at most a few thousand offers per source at a time (searches × 50 to 100, deleted within 2 days): a few MB. `finds` (356 MB) and `shop_items` (309 MB) do not change.

## 11. Endpoints and DTOs

All below `/api`. Wrong input gives 400 with the field. `web/src/api/types.ts` is written with the DTOs (`ContractTests`).

| Request | Feature |
|---|---|
| `GET /markets`; `PUT /settings` + `Markets`, `AbroadIdeaProducts`; `GET /sources?market=`; `GET /keys`, `PUT /keys/{source}`, `DELETE /keys/{source}`; `GET/POST/PUT/DELETE /abroad/searches`, `POST /abroad/searches/{id}/now` | `MARKETS` |
| `GET /abroad/offers/{id}/landed`, `GET /import/rules`, `PUT /settings` + `Import` | `LANDED` |
| `GET /abroad/offers` | `USAPI` |
| `GET /abroad/same`, `POST /abroad/same/join`, `/not`, `/skip`; `ShopProductDto.Abroad` (the block of 7.3), `FindsDto.Abroad` | `PAIRS` |
| `GET /resell/import`, `GET /resell/budget?includeUsa=`, niche sign `I` | `IMPORT` |
| `GET /data/health` + `Markets[]`, `/status` + `UsdRateDaysOld` | `USHEALTH` |

## 12. The work

Four parts, one after the other. Test first, small steps. At the end of each part: its tests, then a review of the own changes. What was built differently goes into TECHNICAL_SHOPS.md as section 29, and this plan gets a section "What was built differently".

### Part 1: backend without any key

1. `MARKETS`: `markets.json`, `abroad-sources.json`, the migration, `sources.market`, the seeded US sources (off), `KeyStore`, `/keys`, the market switch in `ShopPlan` and the abroad lane (never for `nbg`, `geostat`, `nhtsa`), the move of `abroad_searches` in `ShopRepair.JoinAsync`. Tests of 4.6 and of section 10.
2. `LANDED`: `import-rules.json` (only rules of the research, with source and day; the duty of a kind is `checked` only when its HS heading was found in Art. 197 or in neither list), `forwarders.json`, `parcel-weights.json`, `LandedCost.Of`, Cost of a US price (`POST /import/landed`). Tests of 5.5. If the owner has neither key in reach (15.1, 6), this is where 0.11 can stop and still answer "taxes and transportation": `MARKETS` and `LANDED`, with `USAPI`, `PAIRS`, `IMPORT` and `USHEALTH` built only when a key is in sight.
3. `USAPI`: `RunKind.Api` in `SiteClient` (robots.txt of an API host, the key test, refusals per source), `AbroadReader` and the two readers with saved answers made from the official schemas (made-up offers, no seller), the cleanup of `abroad_offers`, `--exclude-table-data=abroad_offers` in `Backup.DumpAsync`. Tests of 6.6.
4. `PAIRS`, `IMPORT`, `USHEALTH`: the pairs, the blocks, `ImportIdeas`, the budget switch, sign I, health. Tests of 7.5, 8.5, 9.
5. DTOs and `types.ts`.

### Part 2: the official pages, no key

Before the readers are finished: read once more, by hand, the Browse API spec (the `ItemSummary` fields used), the Best Buy docs and developer.bestbuy.com/legal; at most 20 GET requests per site, no key, no account. Write what changed into `research/usa-sources.md`. **No API call with a key is made while building**: the owner makes the first one with his own key after the upgrade (section 13).

### Part 3: web app

1. Settings, Markets (switches, What to look for in the USA, Import costs); Sites with the market filter and the US cards with "Add your key" and the steps.
2. The landed breakdown panel; "In the USA" on the product page and in search; "Same in the USA?".
3. Buy to resell: the tab "From the USA", the budget switch, sign I on niche cards; Data today and Data health for the USA.
4. Texts in `en.ts`, English only. Every choice from a list. Mock data for every state: rules not answered, robots.txt question, no key, key refused, offers older than allowed, no rate, no weight, own use under 300 ₾. By eye: 360, 768 and 1280 px, light and dark, keyboard only.

### Part 4: a look at real data without writing it

As in PLAN_0.10, 12, Part 4: restore the newest daily dump into `ge_deals_copy`, start the working folder on port 5081 (`App__Database=ge_deals_copy`, `Worker__Enabled=false`); its log must name `ge_deals_copy`. Look: the migration, the USA switched on with no key (every card says "Needs your key", nothing is read), "What to look for in the USA" built from the real Georgian ideas (how many searches, how many with a barcode, a maker code, a device key), landed costs of made-up offers for 10 real Georgian ideas. The copy never uses a key. Stop the copy and drop `ge_deals_copy` afterwards.

### Environment for all

- One heavy thing at a time (about 2 GB free memory). If a run is killed for lack of memory, say so; do not retry in a loop.
- Backend, from the project folder: `source /c/Users/giorg/ge-deal-tools/env.sh; export MSBUILDDISABLENODEREUSE=1; dotnet test GeDeals.sln -c Release -m:1 --artifacts-path .artifacts/<name>` (about 25 minutes). While working: one test project with `--filter`. Delete `.artifacts/<name>` afterwards.
- Web, in `web/`: `npx vitest run <files>` while working, then `npm test`, `npm run lint`, `npx tsc -b`, one after the other.
- The app on port 5080: GET only. Never stop, restart or rebuild it, never run `scripts/start.ps1` or `scripts/stop.ps1`, never write to `ge_deals`. Never print what is in `.secrets`. No commit. No new packages. No dev server left running.

## 13. Acceptance: what a person can try

On the copy (Part 4), then, after the owner upgrades, on the real app with his keys:

1. Settings, Markets: Georgia on, USA off. With the USA off, Home, search, product pages, ideas, budget and niches look exactly as in 0.10.
2. USA on: the forwarder dialog; Sites filtered to USA shows eBay ("needs approval", with "eBay's approval: Not applied") and Best Buy ("free key, company e-mail"), each "Needs your key" with its steps. Nothing is read. eBay has no `[Add your key]` until "eBay approved my Buy API production access" is chosen. "Cost of a US price" on a LEGO product page: 49.99 $ gives the breakdown of 5.3 with no source and no key.
3. `[Add your key]` appears only after "Read its rules". If api.bestbuy.com's robots.txt answers 403, the card asks about it before the key test. A wrong Best Buy key: the key test gets 403 and says "Best Buy refused your key"; a right one: "Your key works", 1 call used, and Best Buy is still off until switched on. The secrets file still has the connection string; no screen, log or answer shows the key.
4. A LEGO product page: "Look in the USA"; within the next reading an "In the USA" block (if a US source has it), with dollar price, age, landed to resell and for own use, and the breakdown with its estimates. Best Buy offers say "Data from Best Buy" and have `[Open on Best Buy]`; eBay offers are in eBay's order. The next daily dump has no rows of `abroad_offers`.
5. An eBay offer read more than 6 hours ago is not shown; after 24 hours it is not in `abroad_offers`.
6. Same in the USA?: a pair proposed by model; `[Same]` pairs the model; `[Not the same]` never comes back.
7. Buy to resell, From the USA: lines (or "Nothing passes the rules today", with how many were compared and why they fell out: limit, costs, too few pairs). Every line has "arrives about" and the warning.
8. Budget with Include the USA: a line that arrives too late is not placed and says so.
9. Data today has the USA line; Data health per US source.
10. Nowhere does a page call a resale line "tax free", suggest splitting parcels, or say "profit".

## 14. Not built, and why

| Idea | Reason |
|---|---|
| A history of US prices, "a good price in the USA" | eBay licence 8.1(c), 3.1(b), 8.1(b); Best Buy at most 72 hours (developer.bestbuy.com/legal). Keepa (paid) is the legal route for Amazon, later |
| Keepa (Amazon) | Paid by the owner, terms unread. One more source on the frame of 0.11 when he buys it |
| Amazon, Walmart, Target, Home Depot and other affiliate catalogues | Sales or approval per brand needed; program terms unread |
| Any US website | Forbidden, blocked or no API ([usa-sources.md, 4](research/usa-sources.md#4-never-read)) |
| Sold prices in the USA | Marketplace Insights is closed; PriceCharting is paid and its data must be deleted at the end |
| Auctions | A current bid is no price to buy at |
| eBay shipping straight to Georgia | Import charges of eBay International Shipping for Georgia are unverified, and eBay's requirements list "Filter for domestic delivery" for search results; not shown |
| Courier inside Georgia, the 3 ₾/kg textile fee, the bank's rate | Named in the breakdown, not counted: the first is the owner's choice, the second is known only from news and may not apply to online orders (C13), the third: "Your bank or card converts at its own rate, usually above the National Bank's" (the forwarder may also bill freight at its own rate, unverified) |
| Woot | Key distribution paused since 2026-11-20; only CJ affiliates get its feed (forums.woot.com, "Request Developer API Key [ENDED]") |
| Best Buy games, music, movies | The licence gives "no rights to Content specific to Games, CDs, DVDs, or Blu-ray titles": such products are dropped when read |
| A full HS-to-duty table | Built from Art. 197 for the kinds of ideas only; the others count 12% and say so |
| Cars from the USA | Other law (excise by engine and age), no official auction API; parked |
| Other markets | Built for (`markets.json`, `market`), not added: each needs its own sources and forwarder research |
| Messages for new import ideas (New chances) | After the owner has seen real import ideas; the US data lives hours, so messages would be noisy |

## 15. Risks and open points

### 15.1 Decisions for the owner before building

1. **Approve this plan** (project rule: no code before the product doc is approved; CLAUDE.md still says "Foreign sources are a later phase").
2. **Which forwarder do you use?** The default USA2Georgia is only the one with the most published rules. Camex's US rate is 8.95 or 8.35 USD/kg (two numbers on one page).
3. **Resale is taxed in full** in every resale number (Tax Code Art. 9, 199). "For your own use" is shown only as a second line. Agree?
4. **eBay needs the Partner Network** for production Buy APIs (its requirements page: "intended for eBay partners only"; the call limits page: "Buy APIs require an additional license"; "Acceptance of applications is based on the proposed business model"). Will you apply? Until you choose "eBay approved my Buy API production access" with its day, eBay stays off and has no `[Add your key]`: a keyset that answers is not an approval. When you apply, ask whether the app's "In the USA" line, a search result with a link to eBay's own item page and no seller name, needs the View Item page rules (7.3). Ask eBay or EPN too: the same page says "Partners and users are not permitted to sort items" (under "Fixed Price Items"). Does that cover showing eBay offers next to Georgian prices, and ranking ideas of Georgian products that use an eBay offer as the buying price? Until the answer, eBay offers are shown in eBay's order (7.3), and if the answer is no, eBay leaves ideas, the budget and sign I (8.1).
5. **Keys in OneDrive**: the secrets file is in the OneDrive folder, so keys go to the cloud with it. Keep it so, or move the project folder out of OneDrive first?
6. **Can you get a key at all?** Do you have an e-mail on your own domain or a company domain for Best Buy (it gives no key to Gmail or Yahoo addresses), and will you apply to EPN for eBay? If neither is in reach, 0.11 builds `MARKETS` and `LANDED` with "Cost of a US price" (5.1) first, and the rest waits for a key (12, Part 1).
7. **Best Buy only to display?** Its licence allows the copy "solely as necessary to provide better response times for displaying such Content". The plan's choice: Best Buy offers are shown (product page, search, breakdown) and never feed ideas, the budget or sign I (6.3). The other way, ideas that ask Best Buy live each time the page is opened, uses calls on every visit and is built only if you want it. Or do you want to ask Best Buy (developer support) whether ideas from its cached offers are allowed?

### 15.2 Risks

- **Wrong pairs inflate a gap into a false idea.** US versions differ (eSIM-only, carrier locks, 110 V, keyboards). Only codes of shops pair by themselves; everything else waits for the owner, and Careful takes only shop codes. Very few Georgian products have US barcodes (510, no phones), and the only source with shop codes, Best Buy, is for display only (6.3), so Careful has no import lines in 0.11, and the page says so.
- **Estimates dominate small parcels.** For a 50 $ item, duty, VAT and fees are a third of the landed cost, and three of them are estimates. Every line counts and names its estimates; the unchecked duty counts the highest rate.
- **The law can change**: the VAT exemption of parcels ends on 1 Jan 2028 (already extended once); a new textile fee came on 25 Nov 2026. Every rule carries its day; the rules file is read again each version.
- **Forwarder tariffs change** (USA2Georgia on 20 Mar 2026). Each tariff carries its "as of" day; Data today warns when it is older than 90 days.
- **Shops may refuse forwarders** (Best Buy unclear, Nike and Apple say no). Shown as "may be refused" until the owner confirms.
- **The Georgian price moves while the parcel travels** (about 3 to 4 weeks). Said on every line, with the arrival day.
- **Quotas and stops**: Best Buy answers 403 both for a wrong key and for used calls. A 403 on the key test or on the first call of a day counts as a refused key; any other stops the source with both causes named, until the owner continues. The defaults use a small part of every quota (300 of 50,000 a day).
- **Best Buy's licence** is "in connection with offers to sell or sales of our products and services" and forbids use "on behalf of or for the benefit of any third party (such as other retailers) for the purposes of analyzing ... Best Buy pricing". Our reading: the owner looks at Best Buy offers to buy them himself, for no third party; the app attributes every offer and links to it. If Best Buy reads it otherwise, Best Buy is switched off. Its caching clause allows a copy for at most 72 hours "solely as necessary to provide better response times for displaying such Content": so the copy is used only to show offers, not for ideas, the budget, sign I or proposed pairs (6.3; question 15.1, 7). Using it for those would be a use the clause does not name.
- **The owner may get no key.** Best Buy gives no key to free e-mail addresses, and eBay approves by business model with "no guarantee". Without a key `USAPI`, `PAIRS`, `IMPORT` and `USHEALTH` show nothing; "Cost of a US price" (5.1) still answers the cost question, and the cards say what is missing.
- **A key could leak** through an address in a message, a log or a failed page. Keys live only in the request factory; addresses are stored without their query; no failed page of an API is kept; tests check every text for the key.
- **The licence of eBay** forbids suggesting prices for eBay listings (9.5) and deriving averages (8.1(d)). The app suggests Georgian selling prices only and stores no US averages. If eBay reads it otherwise, eBay is switched off; nothing else depends on it.
- **0.10 is not yet proven on real data** (HANDOFF, "Not proven in 0.10"). 0.11 adds to it; Part 4 looks at both on a copy before the owner upgrades.

## 16. Features

In build order. `LANDED` is pure and needs no key, so it can be checked first after `MARKETS`.

| Key | Feature | Section | Database |
|---|---|---|---|
| `MARKETS` | Markets Georgia and USA switched on and off; US sources one by one with their access type and "Needs your key" with the steps; keys in the secrets file only (`KeyStore`, `/keys`), never on a copy; "What to look for in the USA" from ideas, kinds and products | 4 | `sources.market`, `abroad_searches`; settings `Markets`, `AbroadIdeaProducts` |
| `LANDED` | Cost of a US price the owner opened (no source, no key); landed price in lari with every part: item, US tax, US shipping, forwarder by weight and volume with default weights per kind the owner can change, Georgian duty, VAT and fees by the official 300 ₾ rule, the National Bank rate with its day; each part official, from the source, forwarder or estimate | 5 | settings `Import`; data files `import-rules.json`, `forwarders.json`, `parcel-weights.json` |
| `USAPI` | eBay Browse and Best Buy through their official APIs only, within quotas, for chosen searches; short copies deleted by each licence; no seller data; keys never in a stored text | 6 | `abroad_offers` |
| `PAIRS` | US offers next to Georgian prices on the product page and in search; paired by shop codes, else proposed in "Same in the USA?" for the owner; US version notes | 7 | `market_pairs` |
| `IMPORT` | Ideas "From the USA" with the landed cost as buying price and the cheapest Georgian shop as the limit; "Include the USA" in Spend my budget with the arrival day; niche sign I | 8 | — |
| `USHEALTH` | Data today and Data health per market: keys, calls of the quota, offers held and shown, pairs, dollar rate age | 9 | — |

## 17. Changes after the review of the plan, round 1 (2026-12-07)

Each finding was checked in the code and on the official page before the change.

| Finding | Change |
|---|---|
| Woot stopped giving out API keys on 2026-11-20 | Woot left 0.11 (sections 1, 3, 4, 6, 14); research corrected |
| robots.txt of `api.bestbuy.com` answers 403, which `RefusalReason` treats as a refusal | 6.4: a 401 or 403 on robots.txt of an API host is a "no robots file" question for the owner, never sent with a key; test 6.6.9 |
| The daily dumps would keep US offers for months | 6.3: `--exclude-table-data=abroad_offers` in `Backup.DumpAsync`; test 6.6.10 (pg_dump accepts the pattern before the table exists: checked with the tools' `pg_dump`, schema only) |
| Best Buy answers 403 for a wrong key and for used calls | 6.4: refusals per source; 4.4 texts; tests 4.6.3, 6.6.2, 6.6.4 |
| The key test could not pass `CheckUsableAsync`, and came before the rules | 4.1: rules, then key, then switch; 6.4 "The key test"; tests 4.6.6 and 4.6.7 |
| Best Buy's legal page was readable | 4.1 step 3, 4.2 limits, 6.3 (72 hours, "Data from Best Buy", `[Open on Best Buy]`), games, music and movies dropped; test 6.6.3; risk in 15.2 |
| eBay: "Partners and users are not permitted to sort items" | 7.3: eBay offers in eBay's order, apart from Best Buy; 8.1: an eBay line uses eBay's first passing offer; question 15.1, 4; tests 7.5.7 and 8.5.9 |
| USA2Georgia's 16 GEL stays; 45 and 65 GEL are optional | research F1 corrected; the plan's 16 GEL was right |
| Working days ignored Georgian holidays | 5.2: holidays of Labour Code Art. 30 in `import-rules.json`; arrival 4 Jan 2027; tests 5.5.13 and 8.5.5 |
| The bank's rate was not named | 5.3 and 14: named, not counted |
| A join of products would delete the owner's US searches | Section 10: the join moves `abroad_searches`; test there |
| Switching Georgia off could stop the dollar rate | 4.2: `nbg`, `geostat`, `nhtsa` are not market sources; test 4.6.5 |

## 18. Changes after the review of the plan, round 2 (2026-12-07)

Each finding was checked in the code or on the official page before the change. No code exists for 0.11 yet, so every change is to this plan and its research.

| Finding | Checked | Change |
|---|---|---|
| API tests would write keys into the real secrets file | `ApiFactory.cs:53-59` sets no `App:Port`, so `AppHost.IsCopy` (`AppHost.cs:25`) is false; `Program.cs:11` and `ProjectPaths.cs:9` point to the working folder's `.secrets/appsettings.Local.json` | 4.3: `ApiFactory` registers `KeyStore` on a temp file in its `_folder`; 4.6 preamble and 6.6 say so; test 4.6.10 hashes the real file before and after |
| Georgia off would not stop Georgian second-hand reading | `ReadingPlan.cs:35`, `PageReader.cs:129` and `SiteClient.cs:249` filter only by `Enabled`/`BlockedAt`; `JobRunner.cs:146-149` starts LiveCheck and Catalog without the plan | 4.2: the market filter in those three places (never for `nbg`, `geostat`, `nhtsa`), LiveCheck and Catalog only while Georgia is on; test 4.6.5 covers every job kind |
| A working eBay key is no licence | Buy APIs Requirements: "intended for eBay partners only", "Acceptance of applications is based on the proposed business model"; api_call_limits: "Buy APIs require an additional license", Browse 5,000 a day by default (both read 2026-12-07) | 4.1: "eBay's approval" chosen from a list, before `[Add your key]`; 4.2: one more read condition; 4.5: `approvalFirst`, `Approvals`; tests 4.6.4 and 4.6.6; 7.3 and research 2.1: which display rules apply and why the app's line is no View Item page; eBay's cost to Georgia no longer shown (domestic delivery) |
| Best Buy gives no key to free e-mail addresses | Best Buy Developers blog (Medium), "Announcing a change to Best Buy's API access": new requests from free e-mail services such as Gmail and Yahoo are not accepted, keys go with a company (seen in the search result text; the post and the DZone copy answered 403 to our fetch) | Access "free key, company e-mail" (3, 4.1, 4.4, 4.5, 6.1, research); question 15.1, 6; "Cost of a US price" (5.1, 5.4, test 5.5.15) works with no key; 12 Part 1 can stop after `LANDED` |
| Best Buy's cache is for display only | developer.bestbuy.com/legal, Prohibited Uses: "store or cache any Content except on a temporary basis not to exceed seventy-two (72) hours" "solely as necessary to provide better response times for displaying such Content" (read 2026-12-07) | Quoted in 1, 6.3 and 15.2; 6.3: Best Buy rows only for display, never ideas, budget, sign I or proposed pairs; 8.1 Careful has no import lines; tests 8.5.2 and 8.5.9; question 15.1, 7. Data health keeps counting Best Buy rows held and deleted: our own bookkeeping, not a use of its content |

## 19. What was built differently

Written while each part was built (2026-12-07 and 2026-12-08), and completed on 2026-12-08 after the last fixes. Rows further down can correct rows above them; the last rows say which.

| Plan | Built | Why |
|---|---|---|
| 4.1: idea products "Careful first, then the dearest" | My list first, then the ideas by price, the dearest first (`AbroadIdeas.cs`) | "Careful" is decided per item in the budget (a barcode or maker code on both items, `BudgetService.cs:189`); the ideas list does not carry it. Left for `IMPORT` |
| 4.2: eBay filter `price:[5..]` | `price:[5]` when there is no top price | eBay's Buy API field filters: a lowest price alone is written without the two dots |
| 5.2, 6.2: `X-EBAY-C-ENDUSERCTX` with the chosen forwarder's ZIP | The ZIP of USA2Georgia, the default forwarder (19726, research F1), fixed in `EbayApi.WarehouseZip` | `LANDED` and its forwarder choice were not built yet. They are now, but the ZIP stayed fixed: with another forwarder, eBay's shipping is still the one to Delaware 19726 (HANDOFF, "Not proven in 0.11") |
| 6.2: the abroad lane reads the due searches | Built with `USAPI` (2026-12-07): each turn of the lane first deletes what the licences no longer allow (`IAbroadReader.CleanAsync`), then keeps the lines of the ideas, then reads the line that waits longest | Until `USAPI` the lane only kept the lines of the ideas, so no call was spent on an answer that would be thrown away |
| 4.5: "Read now" on a line of "What to look for in the USA" | Built with `USAPI`: `POST /abroad/searches/{id}/now` → 202; it forgets when the line was read on each source that can read and has calls left today, and wakes the lane. A paused line answers 409 `paused`. The button is on each line while a source can read | |
| 5.4: `GET /abroad/offers/{id}/landed?use=` → `LandedDto` | `GET /abroad/offers/{id}/landed` → `ImportCostDto` (both uses and the setting `TaxesFor`), as `POST /import/landed`; 409 `tooOld` for an offer older than it may be shown or ended, 409 `noRate`, 409 `marketOff`, 404 when it is deleted | One breakdown panel for both ways in (`ImportCostAnswer`) |
| 5.4: `POST /import/landed` → `LandedDto` for both uses | `ImportCostDto(Resell, Own, Show)`; 409 `noRate` without a dollar rate; a shipping not given counts the setting as an estimate | The page shows the use of the setting `TaxesFor`; "no rate, no price" (5.2) needs its own answer |
| 5.2: handling of every forwarder | Only USA2Georgia publishes a table. Camex, Gflex, Getit and Other: none counted, marked estimate. A forwarder without a published clearance fee, days or state: USA2Georgia's 16 ₾, 10 working days, 4 working days of clearance, 0% sales tax, each marked estimate (`forwarders.json`) | Every part names what it guessed |
| 5.2: duty `checked` per kind | Checked: phones 8517, laptops, desktops and tablets 8471 (0%), clothing 61 and 62 (0%), shampoo and hair care 3305, deodorant and shaving 3307 (5%). Every other kind 12%, estimate | Only what research C9 and C11 name |
| 5.2, step 4 | Volume weight only when a box is known. A weight the owner chose without a box, at a forwarder that always charges by volume: "size not known, counted by weight only", estimate | The forwarder may charge more |
| 5.2, step 7: VAT after 2028 for own use | VAT counted as an estimate; duty, state fee and clearance stay 0 | What applies after 1 Jan 2028 is not settled |
| 5.1: the forwarder in the first-time dialog | Built: a list of the forwarders in "Read the USA?" | |
| 5.1: the weight of one US offer, kept on its search line | The landed price uses the weight and box of the search line when it has them (after a weight of the source, before the kind), but no screen sets them yet | Left for `PAIRS` and `IMPORT`, where the owner looks at one offer of a product |
| 15.2: Data today warns about a forwarder tariff older than 90 days | Built with `USHEALTH` (2026-12-08): the line of the USA names the forwarder of the setting Import and the day of its tariff (`forwarders.json`, `asOf`), in warning colour with its age when older than 90 days (`AbroadHealthRules.TariffOld`). "Other" has no day: "your own price per kg" | |
| 10: one migration `Version011Abroad` | Two so far, each only adds: `20261207095106_Version011Markets` (`MARKETS`) and `20261207181056_Version011Offers` (`USAPI`: the table `abroad_offers`, its unique key and five indexes, also one on `search_id`) | Each part was built and tested on its own |
| 6.3: an offer is deleted by `delete_at` | Also: when a line is read again on a source, the offers it found there before and the source does not answer now are deleted at once (`AbroadReader.KeepAsync`); an offer whose `itemEndDate` has passed is not stored at all | What a source no longer offers is no offer; eBay's order of the line stays its order now |
| 6.5: `GET /abroad/offers?productId=&q=&kind=&page` | Also `searchId=`. `AbroadOffersDto(MarketOn, Offers, Total, Page, PageSize, Held, NotShown, RateDay)`; each `AbroadOfferDto` with `SourceName`, `Rank`, `Missing` and `Attribution` ("Data from Best Buy"). `productId` means "found by a line for this product", not "the same product": that is `PAIRS` | The screen shows the offers under each line of "What to look for in the USA" ("Offers"); the blocks "In the USA" of the product page and of search come with `PAIRS` |
| 6.6.2: Best Buy box 25.4 × 20.3 × 7.6 cm | Whole centimetres (`box_cm int[]` of section 10), **rounded up** (`BestBuyApi.Cm`): 10 × 8 × 3 in is 26 × 21 × 8 cm; the weight in kg to 0.01 (2.2 lb is 1.00 kg) | The column of section 10 holds whole numbers; rounded up, the volume weight is never too low. (Corrected on 2026-12-08: this row first said "25 × 20 × 8 cm" and "0.1 kg".) |
| 10: `gtin13` of eBay offers | Only the barcode that eBay was asked for (`gtin=`): the item summary has no `gtin` (research 2.1). `us_key`: `gtin:…`, else `ebay-epid:…` (the summary's `epid`), else `device:…`, else `<source>:<id>` | No field is guessed |
| 9: `source_days` of US sources | Built with `USHEALTH`: `goods` and `all_goods` are the offers held, `seen_2d` those that may be shown by their licence's hours at 06:00 (whatever the market switch says), `pages` the calls of the day before. Tokens (`ApiToken`) no longer count as pages of any source. "Since yesterday" is not worked out for sources abroad | Short copies deleted within hours have no "new since yesterday" |
| 12, Part 2: read the official pages once more | Not done in this step: the research of the same day (`research/usa-sources.md`) was used. No US site and no API was asked | |
| 6.4: eBay "403 and 429 → Refused, RateLimited" | Fix round 1 of `USAPI`: a 429 of a source abroad, on a search, a token request or its robots.txt, stops it as `RateLimited` ("eBay answered HTTP 429: too many calls.", retry shown a day later), never as a refused key. Georgian sites keep `Refused` for a 429 | Section 6.4 and test 9 of 6.6 |
| 4.6: the steps of eBay | One more step: switch "Not persisting eBay data" on under Marketplace Account Deletion of the keyset (developer.ebay.com/marketplace-account-deletion, read 2026-12-07: a new keyset is turned on only after that choice or a subscription). Whether eBay takes 24-hour copies of offers as "not persisting" is unverified | eBay requires the choice of every application |
| 7.5, 11: `ShopProductDto.Abroad` and `FindsDto.Abroad` | Built with `PAIRS` (2026-12-08) as two requests of their own: `GET /abroad/products/{id}` and `GET /abroad/finds?q=` → `AbroadBlockDto(MarketOn, State, Parts, Total, NextLookAt, Readable, Notes, RateDay)`; each part is one source (`InSourceOrder` for eBay), each line an `AbroadLineDto(Offer, Way, Reason, Why, UsKey, SaidAt)`. The web app asks them only while the USA is on | The Georgian answers of `/shops/products/{id}` and `/finds` stay byte for byte as in 0.10 (`AbroadPairTests` compares them, and the `finds` rows), and the block loads on its own |
| 7.3: "at most 5 offers" in two parts | At most 5 offers **of each source**: Best Buy's 5 cheapest landed, then eBay's first 5 in eBay's order. `Total` counts all | 5 in all would leave eBay out whenever Best Buy has 5 |
| 7.1: a `never` word stops a pair | Only when the Georgian titles of the product do not have that word too (`AbroadMatch.Never`): a case found by its barcode is a case. With the product's barcode (or Best Buy's maker code) the words of what the item is (case, cover, bundle, compatible, custom, minifigure, MOC) do not count, the words of its state (refurbished, for parts, no box …) do. "Case" and "cover" do not count when the offer's kind is the product's and has a device price: the reader judged that kind at the offer's price (`ShopKinds.Judge`), so "Aluminum Case with Sport Band" and "with MagSafe Charging Case" are the watch and the earbuds. The list is in `AbroadMatch.NeverWords`, not in `shop-models.json`, whose `never` has "set" and "kit" (every LEGO set) | Words that speak against a pair are about the US title saying something the Georgian one does not |
| 7.1: which offers pair | Only a **new** US offer, and only with a **new** Georgian product: open-box, refurbished and used offers are never paired or proposed in 0.11 | Their price is no price of the same thing |
| 7.1: "prices at most 1.5 times apart after landed cost" | Only for the words rule: the landed price to resell against the cheapest current Georgian price; 1.5 times exactly still counts. The words rule also needs the same size when both titles say one ("Airfryer XL 6.2L" is not "7.3L"), as `ShopSame`. An offer without a landed price (no rate, no weight) is proposed by its codes, set number or model, never by words | The other ways name the thing itself |
| 7.2: the US identity of an answer | Barcode → `gtin:…`; model → `device:…` (all new offers of the model); LEGO set number and words → the offer's own identity (`ebay-epid:…` when that is its `us_key`, else `ebay-us:<itemId>`; never the barcode or model the offer also has, so such a "Same" pairs no other offer and the card shows no whole-model warning). An answer is a row of `market_pairs` (`Answer` Same or NotSame; Skip is NotSame with `SkipUntil`, as `shop_not_same`). "Not the same" beats a "Same" of the whole model. A said line of the product page has `[Not the same]`, to take the answer back | As section 7.2; the table keeps eBay identifiers of the owner's answers, not offers |
| 7.2: the list | Built from the offers that may be shown now, of sources that may be proposed (`pairsByCodes` false in `abroad-sources.json`: eBay), against the products that their line was made for, their barcode, LEGO set number, device model, or brand and kind (at most 500 products of one brand and kind, the newest; the brand in each spelling that `ShopBrands.Same` takes as one). Sorted: barcodes, LEGO set numbers, models, words; then the dearer Georgian product. No cache: it reads only the offers held. Measured in the test database (500 Sony headphones, every eBay offer of that brand and kind, the worst case): 200 offers took 23 s and 800 took 80 s, nearly all in `ShopBrands.Of` of the US title for every pair; with the brand worked out once per offer and products whose price is too far for words skipped before the slower rules, 200 took 7 s and 800 took 4 s (the price spread differed). Still seconds in that worst case: a cache, or the words of each title worked out once, is left for later | Bounded by the short copies, a few thousand at most |
| 10: one migration | A third, only adds: `20261207201825_Version011Pairs` (`market_pairs`, key (`product_id`, `us_key`), index on `us_key`, cascade with the product). A join copies the answers of the product that goes; one of the product that stays wins (`ShopSameTests`) | |
| 7.4: `us-versions.json` | In `src/GeDeals.Core/Abroad`, read by `AbroadCatalog.UsVersionNotes(kind)`: the notes of the kind and of every group above it (appliances cover kitchen and home appliances). Shown on the product block and on each pair; import ideas come with `IMPORT` | |
| 7.5 test 7: "No eBay request carries `sort=`" | Not repeated here: `AbroadReaderTests` checks it for the eBay search | |
| 8.1: the second-hand price of an offer that is not new | It is not lowered once more by the negotiation (`ImportJudge`): it is already the lower quarter of the ads less the negotiation. In 0.11 it never applies anyway: only new offers are paired (7.1) | Lowering it twice would understate the selling price |
| 8.1: `GET /resell/import?money=&risk=&kind=&niche=&page` | Built (`IMPORT`, 2026-12-08) → `ImportIdeasDto(MarketOn, RateDay, Risk, Ideas, Total, Page, PageSize, Compared, Paired, FellOut, CostsSet)`; `FellOut` counts why paired products are no idea (one reason each: the first offer's). `money` caps the landed cost of one piece. No table: built per request from the short copies | The licences allow no history of US offers |
| 8.1: the rules of ideas and the budget | One pure function, `ImportJudge`, shared by the tab, the budget and the niches; the sums are those of `BudgetMix` with the landed cost as the price and the Georgian limit as the reference. A "Careful" pair more than 40% apart falls out as for Georgian ideas (`FarApart`) | The three places never disagree |
| 8.2: "Include the USA" | `NicheChoices.IncludeUsa` (saved with the choices, `includeUsa=` on `/resell/budget`); `BudgetDto.Usa` (`BudgetUsaDto`: the US lines, the late ones with their arrival, `Compared`, `Paired`). The sums and the reasons of `BudgetDto` count the US lines. A product is placed once, as a Georgian or a US line, whichever comes first in the order of `BudgetMix`; a candidate that arrives too late or gets no piece (a limit) leaves the product to its next candidate, and "not placed: arrives too late" is said only of a product that is not placed (fix round 1 of `IMPORT`); a saved US line is a plan with `BoughtWhere` "eBay, USA (landed in Tbilisi)" and the parcel as the buying price, never the link | |
| 6.3, 7.3: the helpers of offers and pairs | Moved from the Api to Valuation (`AbroadShown`, `AbroadPairing`), unchanged, so that the ideas, the budget and the niches use them | Valuation cannot call the Api |
| 8.3: "The card names the offers, the landed costs" | Sign I stores only its counts and products (`NicheSign.Goods`): no offer, title, landed price or middle left over (fix round 1 of `IMPORT`). The page of a niche asks its offers when it is opened (`GET /resell/import?niche=<key>&risk=normal`), at most 5, each with its age and how long it may be shown; none shown: "No US offer of these goods may be shown now" | A niche is a stored row and goes into the backups; 6.3 allows no stored US price and nothing worked out from US prices |
| 8.1: the buttons `[Calculate a resale]` and `[Not the same]` on a line | Not built. A line has `[How we count]` (the idea's own landed cost: one piece, or the parcel of a budget line), `[Open on eBay]` and the link to the Georgian product, whose said line has `[Not the same]` | `ImportIdeaDto` does not carry the US identity that the owner answered (the whole model or one offer), which `[Not the same]` needs; `[Calculate a resale]` needs the flip dialog filled from named landed parts. Left for after 0.11 |
| 9: "deleted today (by the licence rule)" without a new table | Two columns of `sources`, in a fourth migration that only adds: `20261208043205_Version011Health` (`offers_deleted int not null default 0`, `offers_deleted_on date null`). `IAbroadReader.CleanAsync` counts what it deletes per source and Tbilisi day. Offers that a line no longer finds when it is read again (`KeepAsync`) are not counted: they go because the source no longer offers them, not by the licence | Nothing else keeps a count of rows that are gone; still no new table |
| 9, 11: `GET /data/health` + `Markets[]` | `DataHealthDto.Markets`: a `MarketHealthDto` for each market abroad, also one that is off (Georgia is the rest of the answer): its sources (`AbroadSourceHealthDto`), offers held, may be shown, deleted today, paired, the dollar rate's day and age, the forwarder and its tariff's day and age. `StatusDto.UsdRateDaysOld`. Counts are of rows held (an item that two lines find is held twice), as `AbroadOffersDto.Held`; "paired" counts each offer once | |
| 9: one action each: "Add your key", "Read its rules", "Continue reading", "Switch on", "Nothing to do" | `AbroadAction` in the order of 4.1: `MarketOff` (link to Settings), `ReadRules` (the three answers of the cards), `RulesForbid` (nothing to do), `Approval` (link to the card), `Robots` (Yes or No, as on the card), `Resume` (asks first), `AddKey` (link to the card, where the key is typed; also for a refused key, with its day and the source's answer), `SwitchOn`, `Nothing`. Pure rules in `Core/Abroad/AbroadHealthRules.cs` | eBay's approval and the robots.txt question come before the key (4.1); the key is never typed in the table |
| 9: "searches due and overdue" | Due: a line of the source (not paused, its market, all sources or this one) never read there, or read its `ReadEveryHours` ago. Overdue: due for one more whole round (a line never read: one round after it was made). A source without a key shows its lines as due and overdue | The same clock as the abroad lane |
| 9: "paired (eBay only)" | `AbroadPairing.PairedAsync`: offers of sources that may be proposed (`pairsByCodes` false) that may be shown now and that the owner said are the same (`Match` → `Said`), each counted once. Best Buy: null, "Shown only: its licence allows no other use". The filter of offers by the keys of answers moved from `ImportIdeas` into `AbroadPairing.WithKeys`, unchanged, so both count the same offers | |
| 9: the Data health view "filtered by market USA" | Settings, Sites keeps the view when the market changes and the market when the view changes (both dropped the other before); `?market=US&view=health` shows `AbroadHealthTable` instead of the Georgian table. Data today links "Each source of the USA" there | |
| 9: Data today's line | Shown only while the market is on, on Settings, Data and in the Home block: "USA: 1 of 2 sources read (Best Buy); eBay waits for its approval." / "N offers held, N may be shown now. N deleted today: past the hours their licences allow, or their listing ended. Calls today: Best Buy 12 of 300. N eBay offers paired with a Georgian product." / "Dollar rate of 6 Dec (2 days old). Tariff of USA2Georgia of 7 Dec." A missing rate says "No dollar rate yet, so no landed price" in warning colour. Calls and pairs are named only for sources that are read or have calls or pairs | |
| 4.1: `[Add your key]` after "Read its rules" (and, for eBay, the approval) | The key fields show only when all that comes before the key is done, in this order (`AbroadCatalog.KeyWait`): the USA switched on, the rules answered "They allow it", eBay's approval chosen, the robots.txt question answered, and no stop other than a refused key. Until then the card says what comes first ("Its market is switched off in Settings", "Read its rules first", "Needs eBay's approval", "Answer about its robots.txt first", "Stopped. Continue reading first") | One order for the card, the key test and the lane |
| 4.1: the forwarder in the first-time dialog | The dialog "Read the USA?" opens whenever the USA is switched on while no key of the USA is set, not only the very first time | Without a key it still says what the USA needs |
| 4.1: idea products from the ideas list | Fix round after the play and the technical review (2026-12-08): the products come from **all** current Georgian ideas in one answer (`ResellQuery.PageSize`), so "the dearest" are the dearest of all ideas, not of the first page of 20. The lines are kept up to date every 6 hours, and at once when the number in the settings changes (`AbroadIdeas.SyncIfDueAsync`); a line of this way that the owner gave a weight stays | The first build took the first page only |
| 6.4: "Continue reading" for a source stopped by a refused key | The button says "Try the same key again" and asks first: "Usually a new key is the answer. We ask once with the key that is saved; if Best Buy refuses it again, it stops again." (with the source's name) | The same stop rule, plainer words |
| 5.1: Cost of a US price on a product page: "the Georgian lines stay as they are above it" | They do, and the answer also sets the landed price against the cheapest current Georgian shop: "The cheapest Georgian shop, X, asks Y (seen …): landed to resell, the US price is Z more. A difference of asking prices, not profit." | The question the owner asks on a product page is "cheaper than here?" |
| 8.2: a US line that does not fit | Besides "arrives too late", a US idea whose one piece costs more landed than the money says so: "Not placed: one piece costs X landed, more than your Y" | The budget names every reason it does not place money |
| 10: one migration | A fifth, only adds: `20261208080231_Version011Barcode`, an index on `shop_items.barcode` (only rows with a barcode). "Same in the USA?" looks items up by the barcodes of US offers (`AbroadPairEndpoints`), and a barcode of any current item of a product pairs, not only the product's own (`AbroadPairing.SidesAsync`) | Most items have no barcode; without the index the lookup reads the whole table |
| 12, Part 4: a look at real data on a copy | **Not done.** No copy on port 5081 was started and no `ge_deals_copy` was made in this work. The migrations of 0.11 never ran on a copy of `ge_deals` | HANDOFF, "Not proven in 0.11" |
| 12: "What was built differently goes into TECHNICAL_SHOPS.md as section 29" | Not written. This section is the record | |
