# Georgian sites — technical recon (2026-12-02)

Method: robots.txt fetched directly; one listing/home page per site parsed for embedded JSON; JS bundles grepped for API hosts. Only `api2.myauto.ge` was called directly. "(unverified)" = not seen directly.

## TNET group (shared login; all behind Cloudflare)

### myauto.ge — cars
- Client-rendered SPA. Open JSON: `https://api2.myauto.ge/ka/products?Page=N` (30/page, ~133,641 listings / 4,455 pages). Missing id → 404.
- Fields: `car_id`, `status_id`, `price`, `price_usd`, `price_value` (GEL), `currency_id`, `predicted_price`, `pred_min_price`, `pred_max_price`, `order_date`, `views`, `daily_views`, `user_id`, `dealer_user_id`, `user_type`, `location_id`, `map_lat/long`, `condition_type_id`, `customs_passed`, `paid_add`, `prom_color`, `stickers`, `vin`, `client_phone` (**personal data, do not store**).
- Default sort = `order_date` desc (that's the bump date, not the posting date). `SortOrder` param exists, values unverified.
- No robots.txt (URL returns the homepage).

### mymarket.ge — general classifieds + shops
- Next.js SSR, `__NEXT_DATA__` query `["products","ka",{Page,Limit:28}]`. ~163,869 listings.
- API host `https://api.mymarket.ge/api` (Laravel; GET → method not allowed, likely POST).
- Fields: `product_id`, `price`, `old_price`, `discount`, `currency_id`, `order_date`, `views`, `wishlist_count`, `user_id`, `shop_id`, `shop_type_id`, `loc_id`, `cond_type_id`, `vip`, `color`, `sell_online`, `auction`.
- robots.txt blocks only account/cart paths; listings allowed; sitemap present.

### myhome.ge — real estate
- Next.js SSR, 24/page embedded. API `https://api-statements.tnet.ge/v1/statements` → 401 without the site's `X-Website-Key: myhome` header (not tested).
- Fields: `id`, `uuid`, price object (GEL/USD/EUR), `price_negotiable`, `last_updated`, `viewed`, `user_type`, `user_statements_count`, `city`, `district`, `urban`, `lat/lng`, `is_vip`, `is_vip_plus`, `is_super_vip`, `is_promoted`.
- robots.txt: allows `/udzravi-qoneba*`; disallows `/makler/*`, `/product?*`; `Content-Signal: ai-train=no, search=yes, ai-input=yes`.

### myparts.ge — auto parts
- Next.js App Router SSR; data in `self.__next_f` (`product_id`, `order_date`, multi-currency `price`). API `https://api.myparts.ge/api` and `/v2` (not probed).
- robots.txt disallows only code dirs; has `/llms.txt`.

## ss.ge
- ASP.NET backend + Next.js SSR; real estate on `home.ss.ge` (16/page in `__NEXT_DATA__`). APIs seen in JS: `api-gateway.ss.ge`, `classification-api.ss.ge` (paths unverified).
- Fields: `applicationId`, `priceGeo`, `priceUsd`, unit prices, `currencyType`, `createDate` (**first posted**), `orderDate` (bumped), `vipStatus`, `isMovedUp`, `isHighlighted`, `isUrgent`, street address, `status`, `userId`.
- robots.txt disallows `/en/` and `/ru/` for jobs/sales/auto/services/finance and `/user/*`; Georgian paths allowed.

## Retail (reference "new" prices, later phase)
- **alta.ge** (`api.alta.ge`), **ee.ge** (`ee-api.ee.ge`, `Crawl-delay: 5`), **zoommer.ge**: same Next.js data shape; fields `id`, `price`, `previousPrice`, `hasDiscount`, `discountPercent`, `storageQuantity`, `barCode`, `brandName`, `categoryId`.
- **extra.ge**: Angular SSR, no Cloudflare; robots blocks sort/filter/price params, so use the sitemap.
- **veli.store**: Next.js; robots blocks `?q=`, price filters.
- **autopapa.ge**: Rails SSR; `Crawl-delay: 1`, `ai-train=no`.

## Cross-cutting
- Cloudflare everywhere except extra.ge; ~30 curl requests with a browser UA all got 200, no captcha.
- No site exposes price history; edits overwrite. Bumping changes `order_date`. Removed listings 404 (myauto). Terms of Service text not retrievable (rendered client-side). **Review them before commercial use.**

---

## Refused later the same day (2026-12-02, about 21:27 Tbilisi time)

`api2.myauto.ge`, `api.mymarket.ge`, `api.myparts.ge` and `www.myhome.ge` answered plain requests with **403 and a Cloudflare challenge page**. ss.ge and NBG answered normally. We stopped calling the four and did not try to get around it. The levels in the table below are from before this. Whether the refusal is temporary is not known.

The same evening the app read 13 result pages of ss.ge (flats for sale in Vake, 3 to 4.5 s apart) and the NBG rates without a refusal. The four sites above were not called again.

## Confirmed connector details (2026-12-02, second pass)

Method: plain anonymous HTTP requests (browser User-Agent, **no cookies, no login, no tokens**), plus reading the sites' public JS bundles. This is how a server-side HttpClient would call them. No captcha or Cloudflare challenge in this small number of requests; sustained load is untested. Where this section differs from the notes above, this section is newer.

| Site | Result | Level |
|---|---|---|
| myauto.ge | Open JSON API | 1 |
| mymarket.ge | Open JSON API | 1 |
| myparts.ge | Open JSON API | 1 |
| ss.ge | API client attaches a bearer token; page JSON works | 2 |
| myhome.ge | API returned 401 without login; page JSON works | 2 |

### myauto.ge
- **List:** `GET https://api2.myauto.ge/ka/products?Page=N`. 30/page; totals in `data.meta` (`total`, `per_page`, `current_page`, `last_page`), items in `data.items`.
- **Filters tested:** `Mans=41` (make id), `ProdYearFrom`, `ProdYearTo`, `PriceFrom`, `PriceTo`, `CurrencyID=1` (results matched a USD range).
- **Filters seen in JS, not tested:** `Cats`, `FuelTypes`, `GearTypes`, `DriveTypes`, `Locs`, `EngineVolumeFrom/To`, `MileageFrom/To`, `Customs`, `ForRent`, `TypeID`, `UserTypes`, `Period`, `Keyword`. How a **model** is encoded inside `Mans` is (unverified).
- **`SortOrder`:** 1 date desc, 2 date asc, 3 price desc, 4 price asc, 5 mileage desc, 6 mileage asc (labels from JS; 1, 3 and 4 tested).
- **Detail:** `GET https://api2.myauto.ge/ka/products/{car_id}` → `data.info`, `count_info`, `video`, `dailyViews`.
- **Count only:** `/ka/products/count?...` (seen in JS, not tested).
- Unfiltered results contain very low prices (e.g. 130 GEL for a 2024 car), probably rentals (unverified). Exclude them before computing market prices; `for_rent` is in the response (meaning of its values unverified).
- **Do not store:** `client_name`, `client_phone`, `license_number`. Free-text `car_desc` can contain phone numbers.

### mymarket.ge
- **List:** `POST https://api.mymarket.ge/api/ka/products`, header `Content-Type: application/json`, body `{"Page":1,"Limit":28,"SortID":1,"CatID":69}` (`CatID` optional). Items in `data.Prs`; `data.totalCount` (163,917) and `data.pagination` (`currentPage`, `nextPage`, `totalPages`, `limit`, `offset`).
- **`SortID`:** 1 date desc (newest first), 5 date asc, 3 price asc, 4 price desc, 6 views asc, 2 views desc, 7 discount desc (labels from JS; 1 and 3 tested).
- **Other endpoints (seen in JS, not tested):** `GET /ka/products/{id}/new` (detail), `/ka/categories`, `/ka/category/attrs?CatID=`, `/ka/catbrands?cat_id=`, `/ka/products/models?CatID=&BrandID=`.
- **Extra fields useful for grouping:** `brand_id`, `brand_title`, `model_id`, `model_title`, `category_tree`, `quantity`, `rating`.
- Prices of 0 and 1 occur; treat them as "no price".
- **Do not store:** `user`, `username`. Free-text `descr` can contain phone numbers.

### myparts.ge
- **List:** `GET https://api.myparts.ge/api/ka/search/results/?per_page=20&page=2&path=nawilebi/manqana`. `path` is the category path from the site URL; the one request without it returned 422. Items in `data`; `pagination` (`current_page`, `total_pages`, `total_count`, `per_page`). Car parts: 134,902.
- **Fields:** `product_id`, `pr_type_id`, `cond_type_id`, `order_date`, `v_type_id`, `vip`, `color`, `title`, `description`, `city`, `address`, `price` (`currency.GEL`, `currency.USD`, `discount`, `old_price`), `price_status`, `specifications`, `manufacturers`.
- **Sort values in JS:** `date_desc` (default), `date_asc`, `price_desc`, `price_asc`. The query parameter name is (unverified).
- **Detail:** `/ka/products/detail/{id}` (seen in JS; which base URL it uses is unverified).
- Free-text `description` can contain phone numbers.

### ss.ge (home.ss.ge)
- **`https://ss.ge/ka` redirects to `home.ss.ge/ka/udzravi-qoneba`, and the links checked on that page were all real estate.** robots.txt still names `/auto`, `/sales`, `/jobs`, so other sections may exist, but none was found. Treat ss.ge as a **real-estate source** until shown otherwise.
- **API:** `POST /v1/RealEstate/LegendSearch` and `/v1/RealEstate/LegendSearchCount` in the JS client, which adds an OAuth bearer token. Not called: we do not use authorization.
- **Page JSON (tested):** `GET https://home.ss.ge/ka/udzravi-qoneba/l/{type}/{deal}?page=N` or `?order=1` → `__NEXT_DATA__` → `props.pageProps.applicationList.realStateItemModel` (16/page); total in `initialTotalApplicationCount` (missing in one of the responses). `page` and `order` were tested separately, not together.
- **`order`:** 1 = `orderDate` newest first, 2 = oldest first (inferred from the returned order). With `order=1` non-VIP listings are mixed in by date; on the default page 2 the listings checked were all VIP.
- **Filters tested later:** `cityIdList`, `subdistrictIds`, `rooms`, and `order=1` together with `page`. The type part of the path can be left out. A page can carry `pageProps.rateLimited = true`.
- **Totals:** all 399,733; flats (`bina`) 292,261, of which for sale (`bina/iyideba`) ~119,300; commercial (`komerciuli`) 40,538; houses (`kerdzo-saxli`) 36,795; land (`mitsis-nakveti`) 22,350; cottages (`agaraki`) 1,849.
- `orderDate` mixes `+04:00` and `Z` suffixes on what looks like the same local clock. Normalize with care.
- **Do not store:** `userId`, `userInfo`. Free-text `description` can contain phone numbers.

### myhome.ge
- **API:** `GET https://api-statements.tnet.ge/v1/statements`; the site's JS sends `X-Website-Key: myhome`, `locale`, and `Global-Authorization` (empty when logged out). Tested once with `X-Website-Key` and `locale` only: **401**. Not pursued further, since we do not use authorization.
- **Page JSON (tested):** `GET https://www.myhome.ge/udzravi-qoneba/?page=N` → `__NEXT_DATA__` → the `["statements","list",…]` query → `data.data` (24/page). No total count found in the page JSON.
- **Sort (from JS):** `order_by=date|price|create_date|update_date` with `sequence=asc|desc`. The page accepted `order_by=create_date&sequence=desc`, but super-VIP listings still came first, so the effect is not confirmed.
- **Do not store:** `user_id`, `user_title`. Free-text `comment` can contain phone numbers.

### Consequence for "newest first, stop at known listings"
On mymarket and myhome, VIP listings come first even when sorted by date, and bumped old listings reappear at the top. A connector must not stop at the first known listing: skip the VIP block, then stop after a run of ordinary listings whose date and price are unchanged.

### Caution when browsing these sites
myauto.ge loads Google One Tap (`auth.tnet.ge/one-tap.js`), and during this research a click on mymarket.ge led to a Google sign-in. Use a browser profile with no Google session for any future inspection.
