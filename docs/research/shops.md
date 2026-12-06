# Shops: what can be read and how (2026-12-04)

New goods with a shop price: groceries, fashion, electronics, home, New Year. Second-hand sites are in [new-sources.md](new-sources.md). What the app does with the shops: [PRODUCT_SHOPS.md](../PRODUCT_SHOPS.md), and how it reads them: [TECHNICAL_SHOPS.md](../TECHNICAL_SHOPS.md). The other 604 sites that were looked at later: [market.md](market.md).

**How it was done.** robots.txt first, then the terms, then a few pages. Plain GET as `PersonalPriceReader/1.0`, no cookies, no login, at least 5 seconds apart, stop after the first refusal. At most 8 requests to a site, and for some up to 3 more in a second check on the same day. Cut samples without pictures, descriptions and tokens are in `%USERPROFILE%\ge-deal-tools\samples-shops\<site>\`. "Not seen" means not checked, not "there is none". This is careful reading of terms, no legal advice.

## Result in short

- **35 sites were looked at in the first round. 16 can be read by a program, 10 of them are built first.**
- **Second round, the same day, for version 0.8: [five more sites](#second-round-for-version-08).** Geostat (average prices of 101 goods since 2020, price changes of about 300 goods since 2011), breezy.ge (used phones with grades) and babyhouse.ge (LEGO, toys) are built and were [read by the app](#second-reading-by-the-app). **alta.ge is built too, but it refused: it is delivered stopped. Do not ask it again.**
- **Groceries:** ekalata.gov.ge (16 chains in one request), 2nabiji.ge, europroduct.ge, online.zgapari.ge.
- **Fashion:** dressup.ge (best, about 21,000 reduced products) and topsport.ge (sports brands, few of its discounts can be reached).
- **Electronics:** pricechek.ge (discounts that it measured itself, many shops).
- **New Year, home, tools, gifts:** domino.com.ge, gorgia.ge, biblusi.ge.
- About 240 requests a day to the ten sites together, at most 40 to one.
- **A crossed-out price is only what the shop says.** Nearly all goods of some shops are always "reduced". Only our own price history, the same product in other shops, or pricechek can show a good price.

## How the terms were judged

One rule for all sites, so that similar words give the same answer:

| The terms say | Decision |
|---|---|
| No programs, no copying of data, or no copying of any part of the content | Forbidden, also for the extension |
| Only for personal, not commercial use | **Not read by a program**, because this app also helps to buy for resale. A person may look at single pages for their own shopping |
| Pictures, texts, logos and design are protected | Can be read. The app stores facts only: name, price, brand, size, barcode |
| Nothing about this, or no terms found | Can be read slowly |

The second line changed three records of the first round: jysk.ge, lcwaikiki.ge and voulez-vous.ge. They can be read technically, but not for this app. Two more were changed in the second check: amboli.ge (its terms, read again, cover "any material") and icrshop.ge (terms not readable, little value).

## All sites

Order: built first, later, not read.

| Site | Goods | Verdict | Reason |
|---|---|---|---|
| ekalata.gov.ge | Basic food and household, 16 chains | **Build 1** | 734 products in one request, with the last day of each offer. Official portal |
| dressup.ge | Fashion, toys, home, cosmetics | **Build 2** | 40 reduced products a page, filter by category, sizes in stock |
| 2nabiji.ge | Full supermarket | **Build 3** | Price, offer, end date, barcode and stock in one JSON |
| europroduct.ge | Groceries, many imported | **Build 4** | 21 a page, up to 1,050 offers |
| online.zgapari.ge | Groceries, household | **Build 4** | The same reader as europroduct.ge, barcode in every title |
| domino.com.ge | Building, tools, home, New Year | **Build 5** | 128 reduced products a page, largest discount first |
| gorgia.ge | Building, home, furniture, New Year | **Build 5** | The same shop software as Domino. 4 requests read all sale goods |
| pricechek.ge | Electronics, appliances | **Build 6** | One request gives 163 discounts with the price that was really asked before |
| topsport.ge | Sports shoes and clothes | **Build 7** | About 90 category pages, first 18 products of each |
| biblusi.ge | Books, toys, gifts, New Year | **Build 8** | 1,585 offers on 67 pages |
| zoommer.ge | Phones, electronics | Can be read, later | 48 offers, or the first 28 of a category. Partly in pricechek |
| alta.ge | Electronics, appliances | **Refused** (was "Build 12") | 403 with a challenge page at the first list that the app asked for, on 4 December 2026, 20:18. Its pages answered by hand before. Do not ask again |
| kontakt.ge | Appliances, electronics | Can be read, later | 20 a page with real pages, but the "old price" may be the instalment price. Partly in pricechek |
| sgp.ge (SOCAR) | Petrol, diesel, gas | Can be read, later | One request gives 365 days of prices. Needs no product search |
| agrohub.ge | Supermarket | Can be read, later | Only single product pages, lists need a token |
| eauction.ge | Auctions: cars, parts, other | Can be read, later | Starting prices, no market prices |
| icrshop.ge | Shoes, clothes | Not useful | The terms could not be read, no lists, no old price: one request for one price |
| velo.ge | Bicycles | Not useful | Looks like a demo shop: 9 bicycles, always exactly 10 in stock |
| jysk.ge | Furniture, home, New Year | Only by hand | Terms: personal use only, commercial use is forbidden |
| lcwaikiki.ge | Clothes | Only by hand | Terms: personal purposes only, no commercial use of any content, the database included |
| voulez-vous.ge | Perfume, cosmetics | Only by hand | Terms: copying only for an order or for own shopping, buying for resale is forbidden |
| amboli.ge | Tyres, batteries, oil | Only by hand | Terms: "any material" of the website may not be used without written consent |
| extra.ge | Marketplace | Only by hand | Terms: no reproduction of the content, also in part |
| goodwill.ge | Hypermarket | Only by hand | Lists need a token. Offers of this chain are in ekalata |
| kiabi.ge | Clothes | Forbidden | Terms: no copying or storing without consent |
| petfood.ge | Pet food | Forbidden | Terms: no copying or processing of any part |
| psp.ge | Pharmacy | Forbidden | Terms: no copying or storing of data |
| gpc.ge | Pharmacy | Forbidden | Terms: no robots, no extraction |
| bigdeal.ge | Offers of supermarkets | Forbidden | Terms: no bots, no systematic retrieval. Only link to it |
| wissol.ge | Fuel | Forbidden | Terms: no use of the information for any purpose |
| carrefour.ge | Hypermarket | Forbidden | robots.txt: `Disallow: /`. Its offers are in ekalata, sent by the chain itself |
| superstore.ge | Toys, home | Refused | 403 block page at the sixth request. Do not ask again |
| shop.aversi.ge | Pharmacy | Refused | 403 challenge at the first page |
| gulf.ge | Fuel | Refused | 403 challenge at the first page |
| referenceprice.moh.gov.ge | Highest prices of medicines | Refused | Marked as challenged already at robots.txt |

veli.store forbids programs in its terms (`new-sources.md`) and was not asked again. **No pharmacy and no pet shop can be read.**

**After the second round still empty:** tyres, medicines, pet food. Cosmetics can be read at kocos.ge.

**What stayed empty after the first round:** clothes of LC Waikiki and Kiabi, tyres, medicines, pet food, perfume except at dressup.ge (category `7767-sunamo`, not opened). For these the customer can type a price.

## Rules for every reader

- Name `PersonalPriceReader/1.0`, GET only, 5 seconds or more between two requests to a site, one at a time. No redirects are followed. 401, 403, 429 or a challenge stop the source.
- Start limits: the pages a day in each section below. Raise them only after several days without a refusal.
- **No product found on a page that normally has products = an error, not "sold out".** The form of the page has changed.
- **A product that is missing in a list is not sold out.** We often read only a part.
- **A barcode that starts with 2 is a number of the shop** (bread 2200000227508, vegetables 2102285000008 at 2nabiji.ge). Compare between shops only barcodes with 8, 12 or 13 digits, a correct check digit and another first digit.
- **`x 24`, `*20`, `6*750` in a name is the box of the supplier.** The price is for one piece. Do not divide by this number.
- An old price counts only when it is higher than the price.
- Never store pictures, descriptions, reviews, names of sellers or tokens of the page.
- Some addresses have Georgian letters and some slugs have the Cyrillic letter `с`. Take them from the page and encode them.

## Build 1: ekalata.gov.ge

- **Allowed:** robots.txt `Allow: /`, `Content-Signal: search=yes, ai-train=no, use=reference`. About 30 AI crawlers are shut out by name. No terms found, the privacy policy has no ban in the parts that were read. Keep the facts with a link, never send the pages to an AI service.
- **Read:** `https://ekalata.gov.ge/ka`, one request, about 920 KB. 1 a day, 2 at most.
- **Data:** join the texts of all `self.__next_f.push([1,"..."])`. The line with `allProducts` is `<id>:["$","$L..",null,{...}]`; the object is the fourth element: `stores`, `categories` (Georgian and English names), `dealCounts`, `totalDeals`, `allProducts`. The length of `allProducts` must be `totalDeals` (734 today).
- **Product:** `id`, `store_slug`, `category_slug`, `name_ka`, `name_en`, `brand_ka`, `brand_en`, `price_new`, `price_old` (text, `"3.99"`), `valid_from` (can be null), `valid_date` (last day), `quantity` and `unit` (g, ml, kg, l, pcs).
- **An offer** only when `price_old` is higher than `price_new`: 510 of 734. The other 224 are normal prices and useful too.
- Use `price_new`, `price_old`, `valid_from`, `valid_date`, never `base_*`. `additional_schedules` has later periods, they are not needed.
- Do not trust `price_per_unit`: tea with 20 bags has unit g and costs "147.50 a kilo". Compute it from the size, and only for sizes that make sense.
- No barcode, no stock, no branch, no page for a product. Link: `https://ekalata.gov.ge/ka/stores/<store_slug>`.
- Sample: `home-ka.html` has 9 products but the original `totalDeals`. A test must change that number.
- Not proven: that the `id` stays the same when a new offer starts.

## Build 2: dressup.ge

- **Allowed:** robots.txt (read again in the second check) forbids `order=`, `n=`, `tag=`, `search_query=`, `id_currency=`, search, cart, account, `/modules/`. Category pages, `?page=N` and the filters are open. The terms say nothing about programs or copying.
- **Best way: reduced goods of one category**, a filter that the site itself links:
  `https://dressup.ge/ka/22-ქურთუკი-პალტო?ფასდაკლებული=1`, next `...?ფასდაკლებული=1&page=2`. Seen: women's coats, 40 of 40 cards with an old price, 9 pages.
- All reduced goods: `https://dressup.ge/ka/prices-drop?page=N`, 534 pages of 40. Too many for a day. One kind of customer: `prices-drop?სქესი=ქალი,უნისექსი` (linked, not opened).
- All goods of a category: `https://dressup.ge/ka/7-qalis-tansacmeli?page=N`.
- New Year: `https://dressup.ge/ka/30328-ახალი-წელი`, 27 pages of 40. **All 40 of page 1 were new goods without a discount.** Use it for normal prices, and add the reduced filter for offers.
- Categories of the menu: `7-qalis-tansacmeli` women's clothes, `10-kalis-fexsacmeli` women's shoes, `54-qalis-chanta` bags, `8-კაცის-ტანსაცმელი` men's clothes, `1518-ქურთუკი-პალტო` men's coats, `11-kacis-fexsacmeli` men's shoes, `9-bavshvis-tansacmeli` children's clothes, `12-bavshvis-fexsacmeli` children's shoes, `1403-სათამაშოები` toys, `6265-sakhli` home, `7767-sunamo` perfume.
- **Card:** `<article class="product-miniature ...">` inside `#js-product-list`. The same class is on a wishlist link, so cut by `<article>`. Id `data-id-product`, name and link `.product-title a`, price `.product-price` attribute `content`, old price `.regular-price` (`159,95 ₾`), brand `.product-brand`, code of the maker `.product-reference`, kind `.product-category-name`, sizes `.iqitsizeguide-avaiable-sizes span` (class `unavailable-size` = not in stock).
- The same model is listed once for each colour, with the same name. The id differs.
- Next page: `a[rel=next]`. It carries `&amp;`.
- **A page is 4.3 MB of HTML, about 290 KB when compressed.** Ask for compression, allow 10 MB. The cards start near byte 2.9 million.
- Limit: 30 pages a day = 1,200 cards, in rotation.
- No end of an offer, no barcode, no stock number.
- Samples: `category-coats-reduced.html`, `prices-drop.html`, `category-page2.html`, `product.html`.
- Not proven: page 2 of a filtered list (linked only), the filter in every category, weeks of daily reading behind Cloudflare.

## Build 3: 2nabiji.ge

- **Allowed:** robots.txt allows `/ge/` and `/en/`, forbids `/ru/`, search, profile and checkout. No terms were found.
- **Read:** `https://2nabiji.ge/ge/category/<nameSlug>`, `<script id="__NEXT_DATA__">`, `props.pageProps.products`. 210 to 400 KB a page. Use `/ge/`, the English titles are partly empty.
- **One page has at most 24 products and there is no next page.** So read the lowest categories. Five were seen and none reached 24: milk 16, vegetables 15, cola 15, black bread 13, white bread 9. Exactly 24 means "probably cut": note it.
- **191 lowest categories.** Every page has the whole tree in `pageProps.categories`. The same category stands there several times, alone and inside its parent, and `children` is often empty. Collect all rows, join them by `_id`, and find the lowest ones by `parent`. Leave out tobacco: `thambaqos-natsarmi-102`, `hithsi`, `thuthuni`.
- Daily: `skhva-rdzis-natsarmi` milk, `thethri` white bread, `shavi` black bread, `kverсkhi` eggs (Cyrillic с), `karaqi-52` butter, `kola` cola, `bostneuli` vegetables, `matsoni-50`, `arazhani-49` sour cream. The others in rotation. 40 pages a day = everything in 5 days.
- **Product:** `_id`, `title`, `barCode`, `nameSlug`, `categoryId`, `stock.price` = normal price. `discount` is null or has `price`, `dateTo`, `isOnlineOnly`, `offerGroup.title.en`. Then `discount.price` is the price and `stock.price` the old one. `dateTo` `2026-12-08T20:00:00Z` is midnight in Tbilisi, so the last day is 8 December.
- **`loyaltyDiscount` is for members who pay with points. It is never the price.**
- Goods by weight: the title says `1კგ` and the price is for 1 kg. `countStep` (0.2, 0.5, 1) is only the step of the order. A mushroom pack has `500გრ` in its title, and its price is for the pack.
- Size: from the title (`930მლ`, `2,0ლ`, `370გრ`). `productNetWeight` mixes units (900 ml stands as 0.9, 1 l as 1000 or 1040).
- Stock: `totalStock` above 0. It can be negative or 0, then it is sold out but still listed.
- Brand: in quotes in the title.
- Link: `https://2nabiji.ge/ge/product/<nameSlug>`.
- Samples: `ge-category-milk.html`, `ge-category-veg.html`, `ge-category-kola.html`, `en-category-shavi.html` (whole tree).

## Build 4: europroduct.ge and online.zgapari.ge, one reader

| | europroduct.ge | online.zgapari.ge |
|---|---|---|
| robots.txt | Nothing forbidden | 404, no rules |
| Terms | Read: orders and returns only | None found |
| Products a page | 21 | 12 |
| Offers | `/products?Promo=1`, then `/products/page-2?Promo=1` to 50 | `/products?Promo=1`, then `/products/page-2/?Promo=1` to 7 |
| Category | `/products?pcat_idIn=139`, `/products/page-2?pcat_idIn=139` | `/products?pcat_idIn=145,146,...` with all children, `/products/page-2/?pcat_idIn=...` |
| Slash after the page number | **No**, else 301 | **Yes** |
| Barcode | In the name of the picture file, if it is a valid code | The last number of the title. Remove it from the shown name |
| Pages a day | 30 (the offers take two days) | 20 (7 for the offers) |

- **Card:** `.js-product-item`, name and link `.product-name a`, price in `.product-price`: one `span`, or `span.new` and `span.old`. `8,29 ₾` with a comma. Id = last part of `/products/product/<10 signs>`.
- Last page = the highest number in the page list at the bottom. At europroduct.ge the category links at the side also contain `page-N`. A short category has no page list.
- europroduct.ge categories: 135 bread (21 on page 1, mostly imported special bread, the local loaf is 1.40), 132 eggs and dairy, 139 drinks (29 pages), 152 meat and fish, 151 fruit and vegetables (only 7 products, packed), 126 groceries, 143 snacks, 147 coffee and tea, 145 sweets, 130 frozen, 148 pet food, 140 household, 146 cleaning, 150 and 291 and 302 lactose free, gluten free, vegan.
- online.zgapari.ge categories: soft drinks `145,146,147,148,149,150,151,152,153,154,373,375` (13 pages), dairy `232,331,338,339,332,344,345,346,348,349,333,350,352,334,335` (8 or more pages, page 1 seen), eggs `236`, washing `157,171,172,173,175`. No bread category was seen.
- Picture file names can have a prefix (`<32 signs>_4860108990797.jpg`) or no code at all (`8.jpg`).
- No end of an offer, no stock number, no branch. The size is only in the name.
- About 1,000 offers at the same time at europroduct.ge: "reduced" is often the normal state there.
- The company of europroduct.ge says that it is in reorganisation. The source can end.
- Samples: `europroduct.ge/products-promo.html`, `products-page-2-pcat-139.html`, `product-00558A8A0E.html`, `online.zgapari.ge/products-promo.html`, `products-page-2-soft-drinks.html`.

## Build 5: domino.com.ge and gorgia.ge, the same shop software (CS-Cart)

Both: a card begins at `<div class="ut2-gl__item`. The id is in `product_data[ID]`, name and link in `a.product-title`, price in `#sec_discounted_price_ID`, old price in `#sec_list_price_ID`.

**www.domino.com.ge**
- **Allowed:** robots.txt is open except `/app/`, `/js/`, `/var/`, `/store_closed.html`. `Content-Signal: search=yes, ai-train=no, use=reference`, AI crawlers are shut out by name. The terms have no ban.
- **Discounts:** `https://www.domino.com.ge/index.php?dispatch=products.on_sale&items_per_page=128&page=N`. Largest discount first. 128 a page (2.4 MB), more than 1,150 products. Page 2 was read.
- **New Year:** `https://www.domino.com.ge/products/ახალი-წელი-2026-ka/`, then `/page-2/`, 48 a page, 9 or more pages.
- More fields in `span#cp_ga_product_data_ID`: `data-cpga-pcode` (number of the shop), `-prodname`, `-brand`, `-cm` (category), `-price` (`44.00000000`), `-href`. Stock: `.gp_amount_product`.
- **Unit** in `.domino_unit`: `/ც` piece, `/მ2` square metre, `/ნაკრ` set. Laminate for 44.00 is the price of one m².
- Numbers: `1649,00`, comma for decimals, no sign for thousands.
- Limit: 20 pages a day: 10 of the discounts, 10 of New Year.

**gorgia.ge**
- **Allowed:** robots.txt forbids `/en/`, cart, account and some `?dispatch=`. `sort`, `page` and `items_per_page` are left open on purpose. The terms have no ban. Use only `/ka/`.
- **All sale goods:** `https://gorgia.ge/ka/sales/`, then `?page=2` to `4`, 24 a page. Page 1 and 2 were read: 24 of 24 with an old price, about half of them New Year goods.
- **All festive goods:** `https://gorgia.ge/ka/sayofacxovrebo/sadgesaswaulo-nivtebi/`, then `/page-2/` to 10. Page 1 was read: 24 of 24 with an old price.
- Take the next address from `<link rel="next">`.
- **Tetri stand in `<sup>`:** `9<sup>.90</sup>` is 9.90. Remove the tags without a space.
- Stock: `მარაგშია` in stock, `მარაგი იწურება` running out. `მხოლოდ ფილიალში` = only in a branch.
- **The unit was not in any card of the three lists that were read, only on product pages.** Floors and tiles are sold by m². So do not read floor categories until this is seen.
- `priceValidUntil` on a product page is always about 30 days ahead. It is not the end of the offer.
- Limit: 20 pages a day (4 + 10, and some other categories).

Samples: `www.domino.com.ge/on-sale-128-page-2.html`, `category-new-year.html`, `gorgia.ge/sales.html`, `category-festive.html`, `category-new-year-trees.html`.

## Build 6: pricechek.ge

- **Allowed:** robots.txt `Allow: /`, AI crawlers and some data resellers are shut out by name. The terms do not forbid programs. They forbid disturbing the service and getting around its protection.
- **Read once a day:** `https://pricechek.ge/en/c/discounts`. 163 cards, from 18 shops. There is no second page.
- **Card:** `a.card[href]`, shop `.store-name`, name `.card-title`, price `.price` (`2,399 ₾`, the comma is for thousands), earlier price `.card-was` (`was 829 ₾`), percent `.badge-drop`, `.card-sub` (`in 3 stores`), kind = the section heading. "Biggest discounts" repeats products of other sections: join by address.
- **The earlier price was really asked**, by the words of the site. It is the only source where this is so.
- Category for normal prices: `https://pricechek.ge/en/c/laptops`, `?page=2`, 48 a page. `.sp-card`, `.sp-card-title`, `.price` = the lowest price of all shops.
- Product, only for watched ones: JSON-LD `Product`, `offers.offers[]` with price, shop and address in the shop.
- Not an offer of pricechek: show "at Alta, seen on pricechek.ge". If alta.ge, zoommer.ge or kontakt.ge are added later, count the same address in the shop once.
- Limit: 20 pages a day (1 for the discounts, the rest categories).
- Not proven: how often it is renewed, that its matching of models is right. Its history is short (27 days for the product seen). It is a beta.
- Samples: `discounts.html`, `category-laptops-1.html`, `product.html`.

## Build 7: topsport.ge

- **Allowed:** robots.txt forbids every address with a question mark, so **no second page, no filter**. Category pages, product pages and the sitemap are open. The terms protect logos, texts and design, not prices.
- **Read:** `https://topsport.ge/ka/products/<slug>`, the first 18 products. 90 slugs are links on `https://topsport.ge/`: `mamakatsis-sportuli-fekhsatsmeli`, `qalis-sportuli-fekhsatsmeli`, `bavshvis-sportuli-fekhsatsmeli`, `mamakatsis-qurtuki`, `qalis-qurtuki`, `qalis-tbili-qurtuki`, `chanta`, `proteini`, `burti`, `sale` and more.
- **Card:** `div[wire:key="prd-ID"]`, price `.product-price span`, old price `span.old-price`, name and link `h2 a`, percent `span.hot`, code of the maker in the script text (`item_id:'FB2185-101'`). This code is the best key between shops. A space for thousands: `4 399,00 ₾`.
- The home page has 76 cards in another form. Read only its links.
- **Honest value:** categories show the newest goods first, at full price (0 of 18 and 0 of 18 reduced). `sale` gives 18 of about 5,300. So this source gives normal prices of Nike, Adidas, Reebok and others, and sees a discount when a price falls. It does not show the whole sale.
- Possible later: `https://topsport.ge/sitemap_ka.xml`, 48 lists of 200 products, one request for each product. On a product page the old price is in the HTML, not in the JSON-LD.
- Limit: 30 pages a day = all categories in 3 days.
- Samples: `category.html`, `sale.html`, `product.html`.

## Build 8: biblusi.ge

- **Allowed:** no robots.txt (404). The terms are about orders. The page `/license` was opened in the second check: it says only "in development". The privacy policy is no link, so there is none to read. Never call `apiv1.biblusi.ge`.
- **Offers:** `https://biblusi.ge/discounts?page=N`, 24 a page, 67 pages, newest goods first.
- Books: `https://biblusi.ge/products?category=291&page=N`, 25 a page, 328 pages. Not needed at first.
- **Start with the cards:** link `a[href^="/products/"]`, name `acronym[title]`, price `.text-primary.font-weight-700`, old price `.__discount-text` (`1499.95`, a point). That is enough for price and discount.
- End of the offer and stock are only in `window.__NUXT__=(function(a,b,...){...})(...)`. This is JavaScript: repeated values are parameters. A reader must put them back without running the script. Do this in a second step, and leave the end empty until then.
- The short address `/products/28300` answers 301 to the one with the name. For a person it works.
- Limit: 25 pages a day = all offers in 3 days, pages 1 to 5 every day.
- Samples: `discounts-page-1.html`, `products-category-291-page-1.html`, `product-28300.html`.

## First reading by the app

On 4 December 2026, from 03:28 to 03:35 in Tbilisi. A copy of the app with its own database, all old sources switched off, the real readers of `TECHNICAL_SHOPS.md`. At most 6 requests to a site: robots.txt and up to 5 pages. GET only, as `PersonalPriceReader/1.0`.

**All ten sites answered. Nobody refused, so all ten are delivered switched on.** 52 requests together, 10 of them for robots.txt. The shortest time between two requests to one site was 5.4 seconds.

| Site | robots.txt | Pages | Prices stored | With an old price | What was read |
|---|---|---|---|---|---|
| ekalata.gov.ge | 200 | 1 | 734 | 510 | everything, 16 chains |
| 2nabiji.ge | 200 | 5 | 49 | 9 | milk, white and dark bread, eggs, butter |
| dressup.ge | 200 | 5 | 200 | 200 | women's coats, pages 1 to 5 of 9 |
| topsport.ge | 200 | 5 | 72 | 18 | jackets for men and women, sale, shoes for men. "Warm jackets for women" was empty |
| www.domino.com.ge | 200 | 5 | 240 | 240 | New Year, pages 1 to 5 |
| gorgia.ge | 200 | 5 | 120 | 120 | New Year, pages 1 to 5 |
| biblusi.ge | 404, no rules | 5 | 120 | 120 | offers, pages 1 to 5 |
| pricechek.ge | 200 | 1 | 145 | 145 | the page of discounts |
| online.zgapari.ge | 404, no rules | 5 | 60 | 60 | offers, pages 1 to 5 of 7 |
| europroduct.ge | 200 | 5 | 105 | 105 | offers, pages 1 to 5 of 50 |

**Compared with the raw answers.** The lab copy kept the same answers that the readers got. A second program, which shares no code with them, looked at all 1,845 stored prices:
- ekalata and 2 Nabiji: title, price and old price are equal in the data inside the page. At ekalata also the last day of each offer, at 2 Nabiji also "in stock". 783 of 783.
- The other eight: the page was shown in a browser without a network and without scripts. The price and the old price stand in the visible card with the address of the product. 1,062 of 1,062.
- Five products of each site, from the beginning to the end of the reading, were also read by eye, with everything else that the card shows. All were right.
- All sizes and codes of Dressup (200) and all codes and brands of Topsport (72) were compared by the program too.

Nothing personal is in the new tables: no address of a picture, no phone number, no "seller", no description.

**What it showed**
- Topsport had an empty category, and the reader took it for a changed page. Fixed with a test, and the kept answer is read right now. No new request was sent for it.
- Eight products of Europroduct had one digit more in the name of their picture, the number of the picture. Fixed with a test: now 101 of the 105 products have a barcode.
- Some goods had no kind: nutcrackers, shining stars, trench coats, raincoats, New Year lights that Domino has under "lighting". Fixed with tests. The numbers in the table are from before this.
- Storing the 734 prices of ekalata for the first time took about a minute, while tests ran on the same PC. The others took 7 to 55 seconds with their pauses.
- One page of Dressup has 4 MB, so 30 pages are about 120 MB a day.

**Not shown by it:** the home page of Topsport, a watched product of pricechek, the sale of Domino and Gorgia, the categories of Europroduct and Zgapari, the filter of Dressup outside women's coats. These were read from samples or not at all. A second day was not read.

## Second reading by the app

On 4 December 2026, from 20:17 to 20:20 in Tbilisi. Again a copy of the app with its own database and all existing sources switched off before the first start. GET only, as `PersonalPriceReader/1.0`, at least 5.2 seconds between two requests to one site. The copy kept the raw answers.

| Site | robots.txt | Pages | Result |
|---|---|---|---|
| babyhouse.ge | 200 | 5 | 94 prices, 81 with an old price. New Year (12 goods, one page), all 3 pages of toys, page 1 of 63 of LEGO |
| breezy.ge | 200 | 4 | 20 prices: iPhone 15, 15 Plus, 15 Pro, 15 Pro Max, each memory and grade once |
| www.geostat.ge | not asked again | 2 | The page and the file with the price changes: 382 names, 2011 to November 2026 |
| prices-api.geostat.ge | it has none | 2 | The newest month, and the averages of November 2026: 98 of 101 goods have a price |
| **alta.ge** | 200 | 1 | **Refused: HTTP 403, "Just a moment...", a challenge page, at `/promotions/1`.** The app stopped the site by itself. Nothing more was sent, and nothing was stored |

Before that, on the same day and by hand: robots.txt and the terms of Breezy and its list of Apple laptops, robots.txt and the terms of Geostat, robots.txt and the home page of Alta, robots.txt and the toys of Babyhouse. After it two older months of Geostat (January and April 2020). All answered 200. So no site got more than 6 pages.

**alta.ge is delivered stopped, with this reason.** The reader is built and tested with the samples. Only a person can let it go on (Settings, Sites), and we advise against it. If the shop allows it in writing, nothing has to be built.

**Compared with the raw answers.** Other programs than the readers took the values from the kept answers:
- Breezy: all 20 prices, with model, memory, grade and address, are the lowest of that model and grade in the list. 20 of 20.
- Babyhouse: 5 goods from 4 pages (board game, remote car, soft toy that is sold out, New Year lights, LEGO 31140): title, price, old price and stock. 5 of 5.
- Geostat, changes: rice, buckwheat, semolina, wheat bread and macaroni in January 2011, January 2019 and March 2024 against the cells of the file. The stored numbers are the ones of the file. The season that the app makes from the whole file is the one of the plan: men's winter shoes lowest in August, highest in November, 19.9%. 36 names of kinds have at least 10 years.
- Geostat, averages: egg 5.6158 for 10, and the number of goods. The months of 2020 have the same 101 names and units as today.

**What it showed**
- A copy of the real database could not start: the shop "Alta" of pricechek.ge was linked to its new site before that site was stored. Fixed with a test. It would have stopped the upgrade.
- 23 of 24 LEGO sets had no brand, because "lego" is also a word for toys. Fixed with a test, LEGO is a known brand now. No new request was sent for it.
- Nothing personal is stored: no picture, no phone number, no field of the traders at Breezy.

**Not shown by it:** pages of single products at Dressup, Topsport, Gorgia, Domino, Europroduct and pricechek.ge (the ten shops had been read on that day, so they were not asked). These are tested with one cut answer each. Pages 2 to 63 of LEGO, laptops, tablets and watches of Breezy in the app, the other 80 months of Geostat, and a second day.

## Second round, for version 0.8

On 4 December 2026, from 16:29 to 16:39. The same rules, at most 8 requests to a site, at least 6 seconds apart, one at a time. Samples are in the same folder. "Build 9" to "Build 12" are advice: nothing of this was built when it was written.

**The most important find is Geostat.** Our own shop history began on 4 December. Geostat gives years of it on day one, for kinds of goods, not for one product in one shop.

| Site | Goods | Verdict | Requests | Reason |
|---|---|---|---|---|
| prices-api.geostat.ge | 101 foods, drinks, cigarettes and fuels | **Build 9** | 7 | Average price in GEL for every month since January 2020. Open, documented JSON |
| www.geostat.ge, detail indices | About 305 goods and services, also coats, TVs, toys, tyres | **Build 9** | 8 | One XLSX file with the price change of every month since 2011: the season of a kind |
| breezy.ge | Used and refurbished phones, laptops, tablets, watches | **Build 10** | 8 | What a shop with warranty asks for a used phone, by grade. The app has no used phones |
| babyhouse.ge | LEGO, toys, New Year lights | **Build 11** | 6 | 63 pages of LEGO with the set number in every title that was read |
| alta.ge | Electronics, appliances | **Build 12**, then **Refused** | 7 | Exact model codes and the number in stock. It refused the app later that day, see [below](#second-reading-by-the-app) |
| ee.ge (Elite) | Electronics, appliances, furniture, outlet | Can be read, later | 8 | The same data format as alta.ge. Its terms were not found |
| kocos.ge | Korean cosmetics | Can be read, later | 4 | Price and old price. The only cosmetics shop that can be read |
| pcshop.ge | Computers, outlet | Can be read, later | 5 | 4 pages of outlet goods with both prices |
| itworks.ge | Computer parts, some used | Can be read, later | 5 | "(Used)", "(Outlet)", "(Tray)" stand in the title. No old price |
| ultra.ge | Computers, parts | Can be read, later | 5 | 240 reduced goods on 10 pages |
| kiwo.ge | Toys | Can be read, later | 5 | 37 pages of reduced toys, weak titles without brand and number |
| ashleyhome.ge, embawood.ge | Furniture | Can be read, later | 4 and 4 | Both prices on the home page. Own models, so nothing to compare with |
| zoomart.ge | Pet food | Only by hand | 6 | Terms 11: "all material (text, photo, design)" may not be used without written consent. Near to the words of amboli.ge, so the careful reading counts. Ask the shop: it would fill the gap |
| labebe.ge | Children | Forbidden | 3 | Terms: no collecting by automated means without written consent |
| megatechnica.ge | Appliances | Forbidden | 5 | Terms: no automatic system or program, no copying |
| pharmadepot.ge | Pharmacy, cosmetics | Forbidden | 4 | Terms 1.7, 4.3.7, 6.2: personal use only, no robot, no crawler |
| laptops.ge | Laptops, new and refurbished | Refused | 3 | 429 at the first list. Do not ask again |
| wishlist.ge | Toys | Refused | 2 | 403 challenge at the home page |
| tegetamotors.ge | Tyres, car goods | Refused | 1 | 403 challenge at robots.txt |
| data.humdata.org (WFP prices) | Food prices | Not useful | 1 | Empty answer 202 to robots.txt, probably a check for robots. Not asked again. Geostat is better |
| prices.openfoodfacts.org | Prices from receipts | Not useful | 2 | Open data, but only 3 prices in GEL in all years |
| world.openfoodfacts.org | Facts of foods by barcode | Forbidden | 1 | robots.txt: `Disallow: /api`. The project documents this address for apps, so ask them before using it |
| pc-axis.geostat.ge | Prices that farmers get | Not useful | 7 | 16 tables, renewed in June. No shop prices |
| tyres.ge | Tyres | Not useful | 3 | An empty demo shop that shows iPhone texts |
| xstoys.ge | Toys | Not useful | 1 | Leads to a category of biblusi.ge, which is built |
| ispace.ge | Apple | Not useful | 8 | Sells new Apple goods that other sources have. Terms allow facts. The price in a card was not proven |
| bikes.ge | Bicycles, also for rent | Not useful | 3 | Prices for one hour of rent and for sale stand in the same form. No terms found |
| metromart.ge | Appliances, e-bikes | Not useful | 4 | Its outlet page is empty, robots.txt forbids every address with a question mark |

**Opened a little and left:** burtebi.ge (a few balls), roniko.ge (glasses), isurve.ge (a Shopify shop, only robots.txt), sportline.ge (news), tools.ge and makro.ge (no shop), lilomall.ge (a site of a market without prices), crosty.ge (moved), fpma.fao.org (redirect, not followed), zara.com (only robots.txt, terms not read), nikorasupermarket.ge, spar.ge, orinabiji.ge, zooshop.ge, intersport.ge, impex.ge, agroshop.ge (only robots.txt or its error page). 15 other names that we tried did not answer.

**Searched without result:** wholesale with prices on the web, second-hand clothes, garden, a second place with local ads, shoes. The search gives mostly delivery services.

**From the first round, looked at again:** zoommer.ge (4 requests), kontakt.ge (3) and sgp.ge (2) answer as written below. robots.txt of agrohub.ge and www.eauction.ge still answers 404. Nothing speaks for building them now. The terms of zoommer.ge were again not found.

## Build 9: Geostat, years of prices on day one

**Allowed.** The terms of use of the data ([page](https://www.geostat.ge/en/page/monacemta-gamoyenebis-pirobebi), linked in the portal) were read completely: download, use, change and share for any purpose, also commercial. Name Geostat as the source. robots.txt of www.geostat.ge forbids nothing. The two hosts of the portal have none: they answer every unknown address with the start page.

**A. Average prices: `https://prices-api.geostat.ge/api/`.** No key. The portal itself describes the addresses (`https://prices.geostat.ge`, "API").

| Address | Answer |
|---|---|
| `latest-period` | `{"year":2026,"month":11,"years":[2020,...,2026]}`. Ask this once a day in the first half of a month |
| `avg-prices?year=2026&month=11` | 101 goods: `product_id`, `product_name_en`, `product_name_ka`, `unit_of_measure_en`, `category_en`, `price`, `change_yoy` |
| `product-history/747` | `label`, `year`, `month`, `price`, 83 months from January 2020 |
| `price-index` | One answer of 2.3 MB, 71 months from January 2021, `index_value`. Not needed |

- The examples in their own description have other field names (`avg_price`, `name_en`). The names above are from real answers.
- First reading: `avg-prices` for the 83 months, at 5 seconds apart about 7 minutes. Then one request a month. Two requests were enough to see that old and new months have the same form.
- **`price` can be null:** peach, plum and watermelon have none in November.
- Units: 1 kilogram, 1 litre, 0.5 litre, 1.5 litre, 0.75 litre, 0.4, 0.25, 0.1 and 0.05 kilogram, 10 piece, 1 piece, 1 pack, 1 bundle, 1 m³. Convert to the unit of the kind. Pack and bundle cannot be compared.
- Examples, November 2026: milk 5.00 a litre, wheat bread 3.12 a kilo, 10 eggs 5.62, cola 3.70 for 1.5 litre, sugar 3.07, petrol 4.16, diesel 4.94.
- **What it is good for:** "Tomatoes cost 2.32 in July and 5.26 in November", "milk at 4.20 is below the average of the country". **It is an average of shops and markets in six cities, so a shop below it is not yet a good price.** Never mix it with prices of a shop, and never let it decide a verdict alone.

**B. Price change of about 305 goods and services: one XLSX file.** `https://www.geostat.ge/en/modules/categories/26/cpi-inflation` links it under the heading "Consumer Price Detail Indices Compared to the Previous Month", now `https://www.geostat.ge/media/84614/Consumer-Price-Detail-Indices-%28Previous-month%3D100%29.xlsx` (504 KB). The number in the address changes, so read the page first, as `PriceIndex.cs` does for homes.

- One sheet a year, 2011 to 2026, named by the year. Row 3 is the heading, then `N`, `COICOP Code`, `Items`, and 12 months in the columns D to O. 100 = no change to the month before.
- **The heading of the newest month can be missing:** in 2026 the cell N3 is empty, but the column has November. Take the month from the column. November agrees with the portal in all four goods that we compared (tomato, petrol, tangerine, egg).
- Names change a little between the years (spaces, kind of apostrophe, "Cake" and "Cookies"). 205 names are in all 16 years after cleaning, 382 in at least one. All 16 sheets have the same form.
- No prices in GEL. In months without the product the number is estimated: for clothes in the wrong season too.
- **It shows the season, for goods that the first part does not have.** The middle change to the month before, 2011 to 2026, in percent, counted from this file:

| | Jan | Feb | Mar | Sep | Oct | Nov | Dec |
|---|---|---|---|---|---|---|---|
| Men's warm jacket | -2.9 | -4.1 | -4.5 | +0.6 | +11.4 | +0.7 | -1.2 |
| Women's winter coat | -2.4 | -4.1 | -3.5 | -0.5 | +12.5 | +0.6 | -1.1 |
| Women's winter shoes | -5.1 | -7.0 | -2.4 | -0.8 | +21.8 | +1.1 | -2.8 |
| TV set | -0.5 | +0.2 | +0.1 | -0.5 | -0.1 | +0.2 | -1.4 |
| Tangerine | +14.0 | +20.9 | +13.2 | +12.4 | -30.8 | -33.4 | -7.0 |

So winter clothes fell from January to March, stayed low in summer and went up in October. TVs and fridges have hardly any season. This describes past years. It is no forecast and no promise for one product.

Samples: `prices-api.geostat.ge/*.json` (cut), `www.geostat.ge/consumer-price-detail-indices-2025-2026.xlsx` (the real file, the sheets of the other years are empty, names of authors removed), `www.geostat.ge/cpi-page-links.html`.

## Build 10: breezy.ge

- **Allowed:** robots.txt forbids `/search`, `/checkout`, `/cabinet` and **every address with a question mark**. Some crawlers are shut out by name. "User Agreement", "Subscription Terms", "Returns" and `/en/policy` were read: orders and personal data, no ban on programs, copying or resale. robots.txt shuts out several crawlers by name, also some of AI companies. The reader of this app is not one of them.
- **Read:** `https://breezy.ge/en/smartphone/vendor=apple/series=iphone-15`. Such a page is one model, 370 KB. About 38 of them are linked on `https://breezy.ge/en`: iPhone 12 Pro to 17, Galaxy S22 to S26, Xiaomi, Honor, Google, and `/en/laptop/vendor=...`, `/en/tablet/vendor=apple`, `/en/smartwatch/vendor=apple`. A list has 24 a page, and page 2 has a question mark, so only page 1 can be read. What has a price stands first: of 55 Apple laptops the first 9 had one, then "Price forming" until the end of the page. The list of a maker has the same phones as its series, so only lists without common goods are read: 36 of them.
- **Card:** `div.product_list_item` with `data-code`. Price, `.price_block_val`, has the attribute `data-mindbox-product` with JSON: `name_en` ("Apple iPhone 15 128 GB Pink"), `state` (`used`), `grades` (`{"A":{"price":1549,"old_price":2149,"quantity":1},"B":...}`), `min_price`, `quantity`, `price_date`, `link`. The shown price is `min_price`.
- Grades in their words: A+ like new, A very good, B good (parts may be replaced), C fair, with visible traces. The data also has a grade "Q". Its meaning was not found, it is shown as it is (unverified).
- New devices stand in the same lists (`state` = `new`, no grades). They are left out.
- "Not available" and "Price forming" cards have no price. 7 of 14 had one. An outlet page without products is normal: `/en/def` was empty.
- **The old price is the price of a new phone or the average of the market, by their own words.** It is not an earlier price.
- **Never read or store the fields `w_price`, `w1_price` and so on, nor `unique` and `warehouses_data`.** They look like prices for traders and numbers of single phones, and the page does not show them to a visitor. They are removed from the sample.
- The links in the cards have `/en/en/` twice. Use `link` from the JSON.
- **Value:** a used iPhone 15 128 GB costs 1,319 to 1,549 here, with warranty. A private seller normally gets less, so this is a ceiling for the resale price and not the resale price. Compare used with used only, never with new goods in the shops.
- **As built:** one thing is a model with its memory and a grade, at the price of its cheapest colour. Limit: 15 pages a day = everything in 3 days.
- Sample: `category-iphone-15.html`.

## Build 11: babyhouse.ge

- **Allowed:** robots.txt: `Allow: /`, forbidden are `/search` (so the page of all offers too), cart, account and orders. `?page=N` is open. The page with the terms has no ban on programs or copying. It forbids disturbing the site.
- **Read:** `https://babyhouse.ge/categories/lego?page=N`, 24 a page, 63 pages. Page 1 and 2 were read. New Year: `https://babyhouse.ge/categories/saaxalwlo`, 12 goods, one page. Toys: `/categories/satamashoebi`, 3 pages. There are only these three categories.
- **Card:** `<article data-product-availability="in-stock">`, name and link `h3 a`, price `[data-product-current-price]` (`29.99`, a point), old price `del[data-product-old-price]`.
- **The LEGO number is the last word of the title** (`LEGO Technic ყვითელი მოტოციკლი 42225`): the best key between shops and for a resale. 24 of 24 on page 1.
- 19 of 24 LEGO sets on page 1 and 12 of 12 New Year goods had an old price. So "reduced" is the normal state and proves nothing.
- Titles have HTML codes (`&amp;`, `&#039;`). The owner is a small trader, so the site can change or end.
- Limit: 25 pages a day = all LEGO in 3 days.
- Samples: `category-lego.html`, `category-new-year.html`.

## Build 12: alta.ge

- **Refused on 4 December 2026, see [the second reading](#second-reading-by-the-app). What follows is what was seen before that.**
- robots.txt forbids `/search`, cart, account, compare. The terms of use (`/topic/terms-conditions-of-using-website`) were read completely: accounts, orders and personal data, nothing about programs, copying or personal use.
- **Read:** a category, for example `https://alta.ge/televizorebi-da-audio-sistemebi/televizori-c88s`. `__NEXT_DATA__`, `props.pageProps.initialListingData.products`. 16 products of 142 (`productsCount`), and no second page. The home page has 535 links to lists, 284 of them different. Take the small lists, they are cut less.
- Offers: `https://alta.ge/promotions/1`, `initialSaleData.items`, 16.
- **Product:** `id`, `name` (`TCL 55C6K`, so the exact model), `price`, `previousPrice` (null or higher), `storageQuantity`, `disableBuyButton`, `categoryName`, `brandName`, `route`. Link: `https://alta.ge/` + `route`. `barCode` is a number of the shop.
- **An empty list is normal here:** `/outlet/televizori-autleti-c302s` answered 200 with `"products":[]` and `"productsCount":0`. An error is only a missing `initialListingData`, or no products while `productsCount` is above 0.
- pricechek.ge also shows alta.ge. Count the same address in the shop once.
- **The same reader reads ee.ge** (`https://ee.ge/televizori-c73t`, 16 of 220, and `https://ee.ge/promotions/autleti-s118`, 16 of 42), and with other key names zoommer.ge. Among the 16 TVs of each, no model was the same: alta.ge shows other models first. Matches come only with the small lists.
- Limit: 30 pages a day.
- Samples: `category-tv-c88s.html`, `category-empty-outlet-tv-c302s.html`, the older `category-c16s.html` and `promotions-1.html`, and `ee.ge/*.html`.

## Later: can be read, not built first

- **ee.ge:** see Build 12. robots.txt asks for 5 seconds between requests and forbids `/search/`, cart and account. Outlet goods have `-RMA` in `barCode`, "აუთლეტი" in `categoryName`. The footer names "terms of purchase", but its links are not in the HTML.
- **kocos.ge:** `https://kocos.ge/sale`, then `?page=2`. Terms: texts, photos, logos and design are protected, no word about programs. Card `div.group.relative`: name `p.line-clamp-2`, brand in the line below, price `.text-red-600` (the second one, the first is the percent), old price `.line-through`. Page 1 only was read.
- **pcshop.ge:** `https://pcshop.ge/deals/outlet/`, `/deals/outlet/page/2/` to 4. robots.txt forbids every question mark, the page numbers have none. Card `li.product`, name `h2`, price `ins`, old price `del`, `1,999.00` with a comma for thousands. The reason ("without box", "replaced motherboard") is only in the description, which is not stored.
- **itworks.ge:** `https://itworks.ge/list/processors`, 12 cards, `li[data-product-id]`, `a.product-name[title]`, `.product-price`. robots.txt forbids nothing, the page of the rules has no text in its HTML. A product with "(Used)" in the title must never be compared with new goods: 2 of 12 were used.
- **ultra.ge:** `https://ultra.ge/special`, next `https://ultra.ge/index.php?route=product/special&page=2` to 10. 24 a page, `.product-title a`, `.price-new` (`2.99ლ`), `.price-old`. robots.txt forbids sorting and filters. The terms have no ban.
- **kiwo.ge:** `https://kiwo.ge/sale/page/2/`, the same shop software as pcshop.ge. Titles like "ფაზლი", without brand and number, so nothing can be matched.
- **zoommer.ge:** `https://zoommer.ge/promotions/sulstsrafi-shetavazebebi-597`, `__NEXT_DATA__`, `props.pageProps.initialPromotion.items` (48). Take the address from the links `/promotions/` on the home page, it changes with the campaign. Category `https://zoommer.ge/mobiluri-telefonebi-c855`, `initialFilteredProducts.products` (28). `?page=2` gives the same products. Offer = `previousPrice` above `price`. `isInStock` in lists is wrong. `barCode` is a number of the shop. robots.txt forbids `?orderby=`, `?viewmode=`, `?pagesize=`.
- **alta.ge:** refused, see [Build 12](#build-12-altage). `https://alta.ge/promotions/1`, `initialSaleData.items` (16). Category, for example `/mobiluri-telefonebi-da-aqsesuarebi/mobiluri-telefonebi-c16s`, `initialListingData.products` (16). Page 2 gives the same. The same fields as zoommer.ge, so one reader could do both. `finishDate` is only hours ahead: do not show it. Do not read `/search` and the API.
- **kontakt.ge:** `https://kontakt.ge/kviris-shetavazebebi`, the offers of the week, was opened in the second check: 12 cards, all with two prices, no end date in the HTML. Categories by name with `?p=N`, 20 a page. Card `.prodItem.product-item`, `data-sku`, price `b`, other price `i`. On one product the higher price was the price in instalments, so do not show it as an old price. `------ ₾` = sold out. robots.txt forbids sorting.
- **sgp.ge:** `https://sgp.ge/en/price-archive`, one request a day. In the joined `self.__next_f` texts: `ArchivePrice.Results[]` with `DateOfChange` and `Prices[]` (`ProductId` 3 = A98, 2 = A95, 7 = A93, 4 and 5 diesel, 10 LPG, 9 CNG). 0 = not sold.
- **agrohub.ge:** `https://agrohub.ge/product/<any>-p<id>`, `__NEXT_DATA__`, `initialProductData` and its 10 `similarProducts`. Good for a basket that the customer makes from links. Lists need a token: do not build them. No reduced product was seen.
- **www.eauction.ge:** `https://www.eauction.ge/Home/Search/<base64 of [{"key":"CategoryID","value":"33"}]>/<page>`, 20 lots a page. `#CurrentPrice` (`7500,00`) is for the whole lot. Show it as "Auction, starts at", never as a market price. Never read the texts of a lot, they can name people.

## Order of work

1. ekalata, dressup, 2nabiji: they give the most in the first week.
2. europroduct with zgapari, domino with gorgia: one reader for two shops each.
3. pricechek, topsport, biblusi.
4. If time is left: zoommer with alta.
5. Version 0.8: Geostat, breezy, babyhouse and alta are built, alta refused. ee.ge has the same data as alta and perhaps the same protection.

## Not checked

- No site was read for more than one day. How they react to daily reading is unknown. dressup, gorgia, domino, ekalata and pricechek have Cloudflare in front or use its text.
- Whether prices in the shops are the same as online, except that 2nabiji.ge says so.
- Whether old prices were ever asked, except at pricechek.
- The terms of 2nabiji.ge, online.zgapari.ge and ekalata.gov.ge: none were found. Look again when a link appears.
- **Second round:** page 2 to 63 of LEGO and most model pages of breezy.ge were not opened. It is unknown how fast Geostat corrects old months.
- The rule about personal use is our careful reading. Written consent of a shop would change it. Only the user can ask.
