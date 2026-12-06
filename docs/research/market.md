# The market of Georgia: which shops can be read (2026-12-04)

The census behind [PLAN_MARKET.md](../PLAN_MARKET.md). The sites that were read before are in [shops.md](shops.md) and [new-sources.md](new-sources.md). Which shops the app has a row for stands in `src/GeDeals.Core/Shops/shop-sites.json`: 252 of the 286 that can be read. Why the other 34 have none stands [below](#can-be-read-but-no-row-34).

**How it was checked.** The hosts came from web searches, known lists and links of other sites. For each host robots.txt was read first, then the terms where a link was found, then one to four pages. Plain GET as `PersonalPriceReader/1.0`, no cookies, no login, 5 seconds or more between two requests, stop after the first refusal. 440 of the 604 hosts got 6 requests or fewer, 164 got more, mostly 7 or 8 (highest 12): do not ask these again without need. Cut samples without pictures and descriptions are in `%USERPROFILE%/ge-deal-tools/samples-shops/<host>/`, and the complete record of each host is in `%USERPROFILE%/ge-deal-tools/whole-market/sites.json`.

**One rule for all.** What robots.txt or the terms forbid is not read by a program. "For personal use only" counts as forbidden too, because this app helps to resell. 401, 403, 429, a captcha or a challenge page is a refusal. "Can be read" means that no ban was found. It is no permission and no legal advice.

## The numbers

| Verdict | Hosts | Meaning |
|---|---|---|
| can be read | 286 | A program may read it slowly. At 25 of them a person must read one more page of the rules first |
| only by hand | 44 | Terms not read yet, terms for personal use, or prices only by a script: a person opens it |
| forbidden | 103 | robots.txt or the terms forbid it |
| refuses | 24 | 401, 403, 429 or a challenge page. Not asked again |
| not useful | 75 | No goods, no prices, abandoned, or copies of brands |
| closed | 72 | Does not answer, is for sale, or moved |
| **Together** | **604** | |

**Readable shops by system.** "Goods" and "requests" add up only the shops where a number is known.

| System | Shops | Goods (sum) | Requests for a full round (sum) | Without a number of requests |
|---|---|---|---|---|
| WooCommerce | 115 | 112,984 | 2,253 | 1 |
| Own system, HTML | 70 | 189,391 | 8,222 | 2 |
| Own system, data in the page (Next.js) | 32 | 55,592 | 2,691 | 2 |
| CS-Cart | 30 | 414,669 | 18,820 | 8 |
| Shopify | 12 | 10,169 | 52 | - |
| OpenCart | 7 | 17,840 | 574 | - |
| Wix | 4 | 3,407 | 4 | - |
| nopCommerce | 3 | 2,551 | 172 | 2 |
| Joomla | 2 | 2,018 | 15 | 1 |
| 1C-Bitrix | 2 | 2,040 | 231 | 1 |
| WordPress without WooCommerce | 2 | 863 | 72 | - |
| Magento | 1 | 3,470 | 175 | - |
| LiteCart | 1 | 3,140 | 220 | - |
| Tilda | 1 | 166 | 167 | - |
| Shopware | 1 | 0 | 30 | - |
| Flexbe | 1 | 331 | 1 | - |
| DataLife Engine | 1 | 342 | 40 | - |
| InSales | 1 | 209 | 3 | - |

All together about 33,700 requests. Without imart.ge, primeshop.ge and goodbuild.ge it is about 16,100. Shops are read side by side, each with 5 seconds or more between two requests. So the largest shop sets the time, not the number of shops.

## What it does not say

- **Completeness.** No host of the list is left unchecked, but the list is not all of Georgia: gde.ge says that it knows 28,701 live .ge sites. The hosts came from web searches and known lists. Shops that sell only on Facebook, Instagram or TikTok, in markets or by phone are not in it.
- **Only one day.** Nobody knows how these shops react to daily reading.
- **Numbers of goods** include sold-out ones where the shop keeps them, and most come from a header, a page or a sitemap. Only a few catalogues were read to the end.
- **Terms** that are only shown by a script, or have no link, were not seen.
- Whether the prices on the web and in the shop are the same.

## What a person has to decide

The sites under "rules" start switched off until somebody has read the page. The same 25 stand in PLAN_MARKET.md, 3.4.

**A page or a sentence of the rules is still open at 25 shops that count as "can be read".** No ban was found in what was read. They stay switched off until a person has read the page (PLAN_MARKET.md, 3.4), because one rule must hold for all. Pages about delivery, payment and returns are not counted.
- imart.ge (150,000): the page about personal data
- primeshop.ge (150,400): the privacy page
- moedani.online (48,411): the privacy page (the first check names it and does not say that it was read)
- autospot.ge (3,609): https://autospot.ge/geo/privacy-policy (its rules and its offer were searched)
- legkostore.ge (1,756): https://legkostore.ge/terms, the rest of it
- ulu.ge (5,968): https://ulu.ge/privacy-policy
- kontakt.ge (3,470): https://kontakt.ge/terms-conditions, the sentence about copyright is not quoted. "Any material" would be a ban
- aromati.ge (1,104): https://aromati.ge/confidentiality/
- storex.ge (757): https://storex.ge/terms-of-use, the second half
- myline.ge (500): https://myline.ge/index.php?route=information/information&information_id=5, 3.2.6 and 6.1 to 6.3. They protect "other material" too, with a fine of 1,000 GEL. Is its use forbidden?
- iapi.ge (4,500): https://iapi.ge/info/privacy
- goliati.ge (372): https://goliati.ge/ka/info/7
- elitlight.ge (47): https://elitlight.ge/privacy, the last two thirds
- newlight.ge: the terms were read nearly whole, the last part is open
- The privacy page, linked on the site: vlad.ge (2,352), gmart.ge (2,204), size.ge (1,023), gravida.ge (1,014), kenari.ge (640), myshoes.ge (443), axl.ge (264), agro-trade.ge (217), pinskdrev.ge (450), baristo.ge (87), liva.ge (27).

**One or two requests, or one look by a person, decide.** The terms were not read yet:
- elis.ge (47,251 goods, the largest of them): https://elis.ge/terms/
- ltb.ge (4,218 goods, parts for furniture): https://ltb.ge/ge/company/terms-and-conditions
- citadeli.com (building): https://citadeli.com/ka/rules
- musichouse.ge: https://musichouse.ge/terms-and-conditions
- art-house.ge (lamps): https://art-house.ge/predmet_dogovora
- underdog-wrath.ge: https://underdog-wrath.ge/samomkhmareblo-shethankhmeba
- citrus.ge: https://citrus.ge/page/terms-and-conditions
- waimespices.ge: https://www.waimespices.ge/ka/text/12
- primelabs.ge: https://primelabs.ge/terms
- Others where only a part is missing: vozar.ge, photomaiko.ge, wss.ge, yamaha.ge, biomarket.ge, moneymuseum.nbg.gov.ge.

## Can be read (286)

Requests are for one full round.

| Host | System | Goods | Requests | What it sells |
|---|---|---|---|---|
| time.ge | 1C-Bitrix | 2040 | about 231, only a part | watches (Casio, Skagen and others), jewellery (Pandora, TOUS), accessories, gifts |
| simal.ge | 1C-Bitrix | not known | not counted | Furniture: sofas, beds, mattresses, toppers, wardrobes, kitchens, chests, tables, chairs, ... |
| primeshop.ge | CS-Cart | 150400 | about 7,500 | General shop: home appliances, phones, computers, TV, climate, garden, tools, furniture, ... |
| imart.ge | CS-Cart | 150000 | 6300 to 8400 | nearly everything: electronics, home and furniture, building and repair, garden, car ... |
| goodbuild.ge | CS-Cart | 41000 | about 1,700 | building and repair goods: power and hand tools, spare parts, building materials and ... |
| liloshop.ge | CS-Cart | 11500 | 93 | Nearly everything for the home: kitchen and bed textiles, kitchenware, tools, garden, ... |
| gigant.ge | CS-Cart | 10465 | 100 to 150 | Home appliances large and small (Bork, Gastroback and others), commercial kitchen and ... |
| netis.ge | CS-Cart | 9237 | 73 | Security and network goods: cameras, recorders, fire alarm, access control, switches, ... |
| jaokeni.ge | CS-Cart | 9000 | 25 to 40 | Wallpaper, tiles, bathroom goods and taps (Roca and others), paint, laminate, suspended ... |
| myredberry.ge | CS-Cart | 5690 | 180 | jewellery: gold, diamond and silver rings, earrings, pendants, bracelets, necklaces; some ... |
| acoustic.ge | CS-Cart | 5000 | 50 to 70 | Musical instruments and sound: guitars, drums, keyboards, wind, microphones, PA, DJ, ... |
| thermocenter.ge | CS-Cart | 4000 | about 350 | Boilers, radiators, towel dryers, air conditioners, underfloor heating, pipes and ... |
| megamart.ge | CS-Cart | 2500 | 30 to 35 | Furniture, kitchen and home appliances, phones, tools, plumbing, seasonal goods (New Year ... |
| mandarina.ge | CS-Cart | 2440 | 28 | Jewellery: silver and steel rings, earrings, necklaces, bracelets, chains, hair clips, ... |
| gmart.ge | CS-Cart | 2204 | 12 | Mixed: kitchen and household devices, robot vacuums, tools, generators, pumps, safes, ... |
| geovoice.ge | CS-Cart | 2000 | 25 | Musical instruments, synthesizers, digital pianos, DJ and studio gear, microphones, ... |
| technoshop.ge | CS-Cart | 1981 | 21 | Household appliances large and small (Beko and others), kitchen goods, heating and ... |
| ager.ge | CS-Cart | 1900 | not counted | General shop: power tools, welding, compressors, building machines, garden technique, ... |
| beon.ge | CS-Cart | 1800 | 100 | Computers, laptops, parts, monitors, printers and toner, phones, TV, audio, cameras, ... |
| provider.ge | CS-Cart | 1494 | 12 | household chemicals, paper and hygiene goods, disposable tableware, cleaning tools, ... |
| terracom.ge | CS-Cart | 1000 | 6 | Laptops, computers and parts, monitors, printers and cartridges, phones and accessories, ... |
| grandel.ge | CS-Cart | 320 | 16 or more | TVs, fridges, washing machines, built-in ovens and hobs, heating boilers, air ... |
| 4pets.ge | CS-Cart | 258 | 3 | Food, litter, care, vitamins, toys and accessories for dogs and cats |
| dazoge.ge | CS-Cart | 257 | not counted | Cookware and dishes, small and large home appliances, sewing machines, personal care, TV, ... |
| comfo.ge | CS-Cart | 218 | 3 | Tables and chairs, shelves, cabinets, beds, mattresses, office chairs, garden furniture, ... |
| altex.ge | CS-Cart | 5 | 3 | now: pool cleaning robots, window cleaning robots, ENSO TRAIL winches |
| lussoni.ge | CS-Cart | not known | not counted | Taps, toilets, baths, showers, bathroom furniture, tiles, floors, doors |
| myo.ge | CS-Cart | not known | not counted | Printers, scanners, toner and ink, telephones, projectors, stationery, paper, school goods |
| newlight.ge | CS-Cart | not known | not counted | Lighting (chandeliers, bulbs, solar lamps), furniture (wardrobes, tables, chairs, sofas, ... |
| nido.ge | CS-Cart | not known | not counted | toys, children's goods, books, vinyl records, turntables and speakers, watches and ... |
| bluetabla.ge | CS-Cart | not known | not counted | tablecloths with Georgian patterns, tableware, home textile, scarves, bags, watches, ... |
| vestashop.ge | CS-Cart | not known | not counted | stationery, paper, office and school goods, drawing goods, cleaning goods, office machines |
| shopmania.ge | DataLife Engine | 342 | 30 to 40 | household appliances (Franko and others), TVs, air conditioners, cameras, lasers, small ... |
| pet-me.ge | Flexbe | 331 | 1 | cat and dog food (Acana and others), litter, medicines against worms, other pet goods; ... |
| flowerlab.ge | InSales | 209 | 3 | Flowers, bouquets, flower boxes, gift baskets, soft toys, balloons, funeral flowers |
| outdoors.ge | Joomla | 1018 | 15 | Hiking, camping and climbing: backpacks, shoes, clothes, tents, sleeping bags, thermoses ... |
| avtoxma.ge | Joomla | 1000 | not counted | Car radios and Android screens, speakers, subwoofers, amplifiers, dash cameras, rear ... |
| iptech.ge | LiteCart | 3140 | 160 to 220 | Security cameras, recorders, intercoms, access control, fire alarm, smart home, network ... |
| kontakt.ge | Magento | 3470 | 175 or more | Phones, computers, TVs, large and small appliances, air conditioning, toys, hobby, ... |
| bookland.ge | nopCommerce | 2061 | 172 | Books (Georgian, children's, school, foreign), also stationery, puzzles and board games |
| snowcompany.ge | nopCommerce | 490 | not counted | Household and professional cleaning goods, dispensers, paper, gloves, carpets, office ... |
| fishmarket.ge | nopCommerce | not known | not counted | Fresh, frozen and smoked fish, sea food, caviar, Asian foods, sauces, drinks, deli |
| olma.ge | OpenCart | 11587 | 117 and four more sections | Books (Russian, foreign languages, school), stationery, art supplies, puzzles and board ... |
| mydepo.ge | OpenCart | 2450 | 110 | Cameras, recorders, alarms, access control, network equipment, fibre optics, cabinets, ... |
| ultra.ge | OpenCart | 2365 | 100 to 200 | Computers, parts, laptops, monitors, TVs, printers and cartridges, drones, cameras, ... |
| indolavka.ge | OpenCart | 700 | 55 to 65 | Indian goods: incense, ayurveda, oil perfumes (Al-Rehab), essential oils, cosmetics, ... |
| myline.ge | OpenCart | 500 | 20 to 30 | Phones (iPhone, Pixel, Samsung), tablets, laptops, watches, accessories, TVs, home ... |
| cosmetics.ge | OpenCart | 206 | 20 | Professional hair care and hair colour: L'Oreal Professionnel, Kerastase, Matrix, ... |
| royalgeorgia.ge | OpenCart | 32 | 32 | Orthopedic mattresses, toppers, pillows, baby mattresses made in Georgia |
| protools.ge | Own system, data in the page (Next.js) | 10165 | 424 | Professional tools and accessories: Milwaukee 3,438, DeWalt 2,208, Stanley 2,080, Bosch ... |
| adashop.ge | Own system, data in the page (Next.js) | 10116 | 422 | Computers, laptops, parts, monitors, office technology, phones, tablets, TVs, network, ... |
| satevzao.ge | Own system, data in the page (Next.js) | 7003 | 292 | fishing rods, reels, lines, lures, hooks, nets, clothes, glasses, electronics, boats from ... |
| enex.ge | Own system, data in the page (Next.js) | 6720 | 280 | Electrical goods, cable, sockets, cameras, network, UPS, solar, tools, but also washing ... |
| gtlpalace.ge | Own system, data in the page (Next.js) | 4446 | 186 | Mainly building and repair goods: plumbing, tools (INGCO and others), paints, tiles, ... |
| alldigital.ge | Own system, data in the page (Next.js) | 4200 | 145 | security cameras and recorders, alarms, access control, network devices, cable, UPS and ... |
| happyday.ge | Own system, data in the page (Next.js) | 3137 | 95 | toys, toy cars, construction sets, pools (BESTWAY, INTEX), swimming, camping, gifts, ... |
| legkostore.ge | Own system, data in the page (Next.js) | 1756 | 150 | Private ads in Russian, new and used: phones, computers, home technology, cameras, ... |
| ispace.ge | Own system, data in the page (Next.js) | 1212 | 60 to 80 | New Apple goods and accessories, speakers, headphones, smart devices, accessories of ... |
| dikastore.ge | Own system, data in the page (Next.js) | 1175 | not counted | Women's clothes, bags, belts, scarves of the brand DiKa, also an outlet section |
| interiorismo.ge | Own system, data in the page (Next.js) | 1053 | 1 | furniture, lamps, mirrors, outdoor furniture, accessories, Christmas trees |
| craftbox.ge | Own system, data in the page (Next.js) | 1027 | 11 | personalised gifts made to order: books, T-shirts, hoodies, posters, puzzles, lamps, ... |
| storex.ge | Own system, data in the page (Next.js) | 757 | 22 | Shoes and bags with the names Nike, Dr. Martens, Converse, Golden Goose, Balenciaga; bags ... |
| royalmedical.ge | Own system, data in the page (Next.js) | 461 | 12 | Wheelchairs, crutches, walking sticks, oxygen devices, blood pressure monitors, inhalers, ... |
| bazariara.ge | Own system, data in the page (Next.js) | 357 | 1 | New Year decorations (179 of 357), hiking and grill goods, natural cosmetics, groceries, ... |
| lilatflowers.ge | Own system, data in the page (Next.js) | 349 | 15 | bouquets, roses, tulips, peonies, flowers in boxes, vases, balloons, teddy bears, cards, ... |
| iatagani.ge | Own system, data in the page (Next.js) | 267 | 23 | optics, knives, hunting clothes, cleaning goods, parts; hunting guns, pistols, air guns, ... |
| yourcarparts.ge | Own system, data in the page (Next.js) | 214 | 3 | new car parts, mostly for Ford and Lincoln |
| gabuildgroup.ge | Own system, data in the page (Next.js) | 188 | 21 | Interior doors, metal entrance doors (USELOCK and others), fire-resistant doors |
| samosell.ge | Own system, data in the page (Next.js) | 184 | 1, then new ones one by one | New and second-hand clothes, shoes, bags, accessories. Belongs to Second-hand, not to ... |
| technoboom.ge | Own system, data in the page (Next.js) | 178 | 1, only offers | Large and small home appliances, TV and audio, heating and cooling, built-in appliances, ... |
| momitane.ge | Own system, data in the page (Next.js) | 178 | 2 | mixed small goods: phone holders and cables, gadgets, security cameras, kitchen sets, ... |
| geohub.ge | Own system, data in the page (Next.js) | 121 | 1 | local food of small makers: sweets, jelly, honey, nut butter, wine, vinegar, spices, ... |
| baristo.ge | Own system, data in the page (Next.js) | 87 | 3 | coffee and snack vending machines, cafe espresso machines (Rheavendors, WMF, Schaerer, ... |
| gamatech.ge | Own system, data in the page (Next.js) | 64 | 11 to 15 | Mostly used phones, computers, TVs, monitors, appliances, photo, audio, watches, ... |
| badagi.ge | Own system, data in the page (Next.js) | 60 | 1 | Churchkhela, tklapi (fruit leather), gift sets of Georgian sweets |
| geekprime.ge | Own system, data in the page (Next.js) | 57 | 1 | LEGO, board games, PlayStation 5 games, merchandise; shop in Batumi |
| royalhoney.ge | Own system, data in the page (Next.js) | 50 | 1 | Honey, honey with nuts, jam, gozinaki, churchkhela, honey distillate of one maker |
| matrasebi.ge | Own system, data in the page (Next.js) | 10 | 1 | Mattresses (latex, orthopedic, anatomic, spring), one armchair |
| ee.ge | Own system, data in the page (Next.js) | not known | 272 or more | TVs, appliances, phones, computers, furniture, baby, pets, outlet (Elite Electronics) |
| zoommer.ge | Own system, data in the page (Next.js) | not known | about 209, only a part | Phones, tablets, laptops, TVs, gaming, scooters, smart home, robots for home and garden, ... |
| gn.ge | Own system, data in the page (Next.js) | not known | not counted | professional kitchen equipment: ovens, fridges, mixers, dishwashers, ice cream machines, ... |
| moedani.online | Own system, HTML | 48411 | about 485 | Classified ads of all goods: home and garden, car parts, tyres, electronics, clothes, ... |
| yarmarka.ge | Own system, HTML | 46170 | 925 | Second-hand and new goods of every kind in Russian: clothes, electronics, phones, shoes, ... |
| asbshop.ge | Own system, HTML | 7063 | 174 | Building and electrical goods: paint, varnish, glue, hand and power tools (INGCO), ... |
| pc.ge | Own system, HTML | 7034 | 300 | laptops, monitors, PC components, phones, tablets, TVs, consoles, network goods, security ... |
| mira.ge | Own system, HTML | 6587 | 549 | Electrical goods, circuit breakers (ABB, EATON and others), cables, cabinets, lighting, ... |
| ulu.ge | Own system, HTML | 5968 | 520 | Offers of chains: nikora, orinabiji, spar, agrohub, goodwill, europroduct, libre, ... |
| iapi.ge | Own system, HTML | 4500 | 207 or more, only a part | electronics, large and small appliances, phones, computers, gaming, tools, personal care, ... |
| topautoparts.ge | Own system, HTML | 4301 | 359 | New car body parts and lamps: bumpers, bonnets, wings, headlamps for 12 makes |
| gadget.ge | Own system, HTML | 4073 | 170 | Phones, cases and chargers, cameras, drones, microphones, power stations, computer ... |
| giftoy.ge | Own system, HTML | 3729 | 311 | Toys, children's books, school and office goods, party goods, gifts, cheap cosmetics and ... |
| autospot.ge | Own system, HTML | 3609 | 151, tyres and wheels | Tyres, wheels and sets, new and used; also cars, motorcycles, trucks, cars for parts |
| partsclub.ge | Own system, HTML | 3303 | 207 | Marketplace of car parts, new and used: brakes, sensors, radiators, body parts, for all ... |
| caliber.ge | Own system, HTML | 3125 | 157 | optics, knives, safes, hunting clothes, cleaning goods, radios, accessories; hunting ... |
| eauction.ge | Own system, HTML | 3000 | 61 | Auctions: cars, parts, tyres and rims, electronics, furniture, clothes, building ... |
| globusi.ge | Own system, HTML | 2681 | 149 | Stationery, paper, office machines, school goods, art supplies, toner, computer ... |
| bukinistebi.ge | Own system, HTML | 2600 | at most 129 | Second-hand, old and collectible books, also new ones, souvenirs, some auctions. Good for ... |
| office1.ge | Own system, HTML | 2499 | about 209 | Office chairs, desks, cabinets, safes, garden furniture, paper, stationery, school goods, ... |
| newparts.ge | Own system, HTML | 2464 | 2 | new car body parts, lights, radiators, filters; car accessories; used parts |
| vlad.ge | Own system, HTML | 2352 | 118 | Supermarket: dairy, groceries, sweets, drinks, alcohol, tobacco, meat, fish, frozen and ... |
| myautohome.ge | Own system, HTML | 2178 | 182 | used cars of a dealer (Tbilisi, Batumi, Zugdidi and others), prices in USD |
| kochagebi.ge | Own system, HTML | 1624 | 37 | Supplies for firms, also sold by the piece: paper, cleaning agents, washing powder, bin ... |
| officeport.ge | Own system, HTML | 1600 | 75 to 100 | Office chairs, door mats, UGREEN cables and chargers, speakers, headsets, mice, projector ... |
| absecurity.ge | Own system, HTML | 1503 | 2 | Cameras, recorders, intercoms, locks, alarms, fire safety, smart home, switches, routers, ... |
| ibooks.ge | Own system, HTML | 1390 | 87 | Electronic books in Georgian (pdf, epub, mobi), files only |
| bellemaison.ge | Own system, HTML | 1300 | about 12 | Expensive furniture, lamps, tiles, bathroom, home accessories, vases, parquet, doors |
| xtreme.ge | Own system, HTML | 1280 | 32 or more | Ski, snowboard, climbing and camping goods, ice skates, helmets, goggles, winter clothes, ... |
| dewalt.ge | Own system, HTML | 1154 | 60 | DeWalt tools, and also other brands: welding machines, water pumps, compressors, hand ... |
| worldchampion.ge | Own system, HTML | 1030 | 18 | fitness machines (SHUA), football, boxing, swimming, tennis, table tennis, rollers, sport ... |
| holst.ge | Own system, HTML | 1000 | 28 for the lamps | LED bulbs and lamps, switches, sockets, cables, hand and power tools (Tolsen and others), ... |
| collectors.ge | Own system, HTML | 911 | 19 | Collectible and toy model cars 1:6 to 1:87, RC cars, motorcycles: Bburago, Maisto, ... |
| supta.ge | Own system, HTML | 908 | about 246 | Supplies for businesses and homes: cleaning goods, paper, disposable tableware, medical ... |
| hiker.ge | Own system, HTML | 780 | 9 | tents, sleeping bags, backpacks, camping furniture, knives, fishing rods, reels and ... |
| giordano.ge | Own system, HTML | 700 | about 800 | Clothes, shoes, bags, hats, umbrellas, accessories for men, women and children; Giordano ... |
| kenari.ge | Own system, HTML | 640 | 65 | optics: sunglasses, frames, contact lenses |
| rsg.ge | Own system, HTML | 574 | about 5, one category | stationery, school and office goods, cleaning goods, sport goods, computer accessories |
| valorem.ge | Own system, HTML | 560 | 47 | Baths, shower cabins, jacuzzis, toilets, basins, taps, bathroom accessories (SSWW, Gedy, ... |
| myvelo.ge | Own system, HTML | 508 | 43 | Bicycles, bicycle parts, tyres, tools, helmets, bags, clothes, sport goods (RDX gloves) |
| ecat.ge | Own system, HTML | 500 | under 50 | phones, PC parts, headsets, hair care, robot vacuum cleaners, supplements |
| diamanteshop.ge | Own system, HTML | 486 | 2 | Appliances: air fryers, kettles, toasters, vacuum cleaners, blenders, irons, coffee ... |
| myjumanji.ge | Own system, HTML | 479 | 1 | Pet goods: dry and wet food, snacks, accessories, toys, litter, anti-parasite, hygiene, ... |
| pinskdrev.ge | Own system, HTML | 450 | 32 and more, soft furniture | Belarusian furniture: sofas, armchairs, beds, wardrobes, living rooms, dining sets, ... |
| berghoffshop.ge | Own system, HTML | 437 | 19 | Cookware, knives, dishes, cutlery, kitchen tools, barbecue, coffee and tea goods of ... |
| bodybuilding.ge | Own system, HTML | 390 | 1, and 25 more for supplements | sports nutrition, weights, treadmills, fitness goods |
| wella.ge | Own system, HTML | 379 | 392 | Professional hair dye, hair care, styling and nail polish: Wella, Londa, OPI, Sebastian, ... |
| goliati.ge | Own system, HTML | 372 | 12 | sports nutrition, vitamins, shakers, belts, gloves, bags |
| buyauto.ge | Own system, HTML | 360 | 36 | second-hand cars (belongs to Second-hand, not to Shops); tyres almost none |
| battleground.ge | Own system, HTML | 300 | 26 and more, clothes only | Tactical clothes, shoes, accessories (5.11 and others); also weapons, which are left out |
| kocos.ge | Own system, HTML | 271 | 10 | Korean cosmetics: face, body, hair, make-up, sun care, sets |
| avejishop.ge | Own system, HTML | 250 | 10 | Furniture: kitchens, TV stands, wardrobes, beds, mattresses, sofas, tables, office and ... |
| elitesport.ge | Own system, HTML | 240 | 12 and more | sports and casual clothes and shoes, women and men (shop in Batumi) |
| intellcom.ge | Own system, HTML | 194 | 10 for the power part | UPS, batteries, solar panels, inverters, circuit breakers, cameras, alarms, routers and ... |
| tsignieri.ge | Own system, HTML | 190 | only 1 page proven | Books in Georgian: translations, popular science, poetry, bilingual |
| handcraft.ge | Own system, HTML | 153 | 2 | handmade wooden goods: gift boxes, decor, chess sets, cutting boards, tables, shelves, ... |
| shop.ajumma.ge | Own system, HTML | 129 | 6 | Korean and other Asian food: noodles, sauces, snacks, tteokbokki, seaweed, drinks |
| usmobi.ge | Own system, HTML | 107 | 3 | used phones brought from the USA: 50 Apple, 38 Samsung, 2 Google, 1 Kyocera; 6 used ... |
| mobilecorner.ge | Own system, HTML | 105 | 15 to 25 | New and USED phones (iPhone, Samsung, Pixel), tablets, MacBook and HP laptops, AirPods, ... |
| skhivistore.ge | Own system, HTML | 99 | about 4, phones only | phones, tablets, laptops, monitors, TVs, car audio, network equipment, cables, accessories |
| pos.ge | Own system, HTML | 95 | 1 | POS terminals, receipt and barcode printers, scanners, scales, CCTV cameras, cash ... |
| gsn.ge | Own system, HTML | 54 | 3 | cash registers, POS terminals and systems, receipt and label printers, money detectors, ... |
| hotsale.ge | Own system, HTML | 47 | 2, only this part | Mostly vouchers for hotels, restaurants, beauty and fun. Goods only: air conditioners ... |
| elitlight.ge | Own system, HTML | 47 | 1 | Artificial New Year trees only, NOT lamps. Shop in Lilo Mall, orders by message. |
| mhouse.ge | Own system, HTML | 42 | 1 | Furniture: tables, chairs, sofas |
| littentree.ge | Own system, HTML | 31 | 1 | own furniture: bedrooms, sofas, kitchens |
| ebuy.ge | Own system, HTML | 25 | 1 | Cheap smart gadgets, security cameras, speakers, smart watches, small home goods, all ... |
| gredmoto.ge | Own system, HTML | 25 | 1 | quad bikes, helmets, treadmills, exercise bikes |
| kabi.ge | Own system, HTML | 15 | 2 | Furniture to order in Batumi and Poti: beds with prices; kitchens and wardrobes only by ... |
| rompetrol.ge | Own system, HTML | 10 | 1 | Fuel: petrol super, premium, regular, two kinds of diesel; normal and self-service price |
| lit.ge | Own system, HTML | not known | 255 | Electronic and audio books in Georgian. Nothing that can be resold, so last in the queue; ... |
| itworks.ge | Own system, HTML | not known | 150 to 300 | PC parts, gaming PCs, laptops, consoles, monitors, peripherals, cables, power banks, ... |
| tbilisi-lighting.ge | Own system, HTML | not known | not counted, a part | Lamps, chandeliers, spots, street and garden lights, sensors |
| mikiri.ge | Shopify | 3000 | 12 to 16 | Manga, comics, Pokemon and other trading cards, figures and Funko, art books |
| adrenaline.ge | Shopify | 2137 | 9 | ski and snowboard gear, outdoor and street clothes, shoes, bags, goggles, boots (K2, ... |
| merlons.ge | Shopify | 1450 | 6 to 8 | Sanitary ware 701, furniture 295, lighting 293, tiles 159, accessories 151, mixers 140, ... |
| velinova.ge | Shopify | 1222 | 5 | Home: furniture (tables, dressers, office, garden), lamps and chandeliers, mirrors, ... |
| vitra.com.ge | Shopify | 750 | 4 | VitrA bathroom: toilets, basins, mixers, showers, baths, bathroom cabinets, flush ... |
| rcheuli.ge | Shopify | 500 | 3 or more | Mainly a BOOK shop, plus book shelves, TV stands, coffee tables, lamps, mirrors, clocks, ... |
| mywatch.ge | Shopify | 497 | 2 | Watches: Casio (322), Daniel Klein (50), Skmei (38), Curren and Bigotti (19 each), Anne ... |
| lavoso.ge | Shopify | 184 | 1 | gifts, souvenirs, vases and decoration |
| thetoyshop.ge | Shopify | 184 | 1 | toys by age, board games, educational toys in Georgian, construction sets |
| ezdesk.ge | Shopify | 97 | 1 | Ergonomic office furniture: standing desks and chairs (FlexiSpot, SIHOO, LiberNovo), ... |
| mefarde.ge | Shopify | 75 | 1 | Curtain fabrics by the metre, curtains, blinds, cornices, decorative pillows |
| gourmesso.ge | Shopify | 73 | 1 | Coffee and tea capsules for Nespresso machines, some capsule machines (De'Longhi, Krups), ... |
| shop.glimtrex.ge | Shopware | not known | 20 to 30 | Parquet, laminate, parquet chemistry, sandpaper, floor machines, doors, wood glue and ... |
| timecenter.ge | Tilda | 166 | 167, then only changes | Used and vintage luxury watches, mostly single pieces (Rolex, Omega, Cartier, Audemars ... |
| georidersshop.ge | Wix | 1709 | 1 | new bicycles (Kellys, KTM, Santa Cruz), parts, tyres, helmets, clothes, accessories |
| esox.ge | Wix | 1168 | 1 | fishing rods, reels, lines, baits, hunting accessories, torches, camping |
| petsup.ge | Wix | 444 | 1 | Clothes, beds, carriers, bowls, harnesses, toys, food and care for dogs and cats |
| hikers.ge | Wix | 86 | 1 | Tents, backpacks, sleeping bags and mats, headlamps, trekking poles, camping kitchen, ... |
| chita.ge | WooCommerce | 14357 | 144 | Toys of all kinds: construction sets, dolls, transformers, wooden toys, also stationery |
| megasmart.ge | WooCommerce | 6000 | about 400 | TVs, air conditioners, fridges, built-in and kitchen appliances, computers, phones, ... |
| biblionas.ge | WooCommerce | 5219 | 53 | Russian books, also in English, board games, construction sets, toys, stationery, book ... |
| klg.ge | WooCommerce | 4686 | 47 | Computers, laptops, monitors, graphics cards, SSDs, UPS, batteries, printers, cartridges, ... |
| innotech.ge | WooCommerce | 4343 | 44 | Security cameras, recorders, alarms, fire alarms, access control, locks, intercoms, ... |
| pcshop.ge | WooCommerce | 4122 | 207 | Laptops, desktops, servers, PC parts, monitors, networks, e-book readers, electronics, ... |
| sunline.ge | WooCommerce | 3440 | 35 | large and small home appliances, robot vacuums (Dreame), kitchenware (Ardesto), power ... |
| miniso.ge | WooCommerce | 3065 | 31 | MINISO-brand home goods, toys, gifts, stationery, bags, cosmetics, small electronics |
| contempo.ge | WooCommerce | 3046 | 77 | furniture, lamps, decor, carpets, outdoor furniture; mainly Kave Home, so the code can be ... |
| kiwo.ge | WooCommerce | 2891 | 29 | Toys, balls, puzzles, plush and musical toys, pools, baby goods, stationery |
| win-win.ge | WooCommerce | 2777 | 28 | Everything for beauty salons: hairdresser and barber chairs, wash units, manicure and ... |
| kalandi.ge | WooCommerce | 2700 | 27 | Shop in Kutaisi: bathroom and plumbing, sinks, tiles, wall and floor decor, paints, ... |
| arttime.ge | WooCommerce | 2080 | 87 | watches (Tissot, Longines, Rado, Seiko, Swatch, TAG Heuer, Victorinox, Garmin and more), ... |
| sulakauri.ge | WooCommerce | 1873 | 19 | Books of the publisher Sulakauri, school books, children's books, some stationery |
| sportmaster.ge | WooCommerce | 1713 | 18 | sport and fitness, hiking and camping, sleeping bags, hammocks, boats, ski and thermo ... |
| paradisi.ge | WooCommerce | 1619 | 17 | clothes, shoes, bags, sport accessories: New Balance, EA7 Emporio Armani, Peak, ... |
| brickline.ge | WooCommerce | 1514 | 16 | LEGO sets |
| mstore.ge | WooCommerce | 1495 | 47 | Robot vacuums, smart home, kitchen devices, air conditioners, self care, TVs and ... |
| flashmarket.ge | WooCommerce | 1484 | 15 | Fridges, freezers, washing machines, cookers, heaters, air conditioners, TVs, ... |
| petstop.ge | WooCommerce | 1394 | 140 | Pet food and accessories for dogs, cats, rodents, fish: food, cages, beds, toys, care, ... |
| oge.ge | WooCommerce | 1369 | 14 | Outdoor and sport: snowboards, skis, hiking, camping, clothes, boots, backpacks, SUP ... |
| pronet.ge | WooCommerce | 1315 | 14 | Cameras and recorders, network equipment, servers and disks, cables, fire and burglar ... |
| mireli.ge | WooCommerce | 1267 | 13 | musical instruments: pianos, synthesizers, guitars, drums, strings, orchestra, ... |
| bedishop.ge | WooCommerce | 1255 | 13 | Computer parts, cables and adapters, accessories, UPS and batteries, memory, drives, ... |
| organika.ge | WooCommerce | 1201 | 13 | Organic and gluten free food, oils, tea, sweets, superfoods, vitamins, natural cosmetics |
| ciel.ge | WooCommerce | 1186 | 12 | Perfume, home scents, creams, make-up. One category is replicas ('რეპლიკა სუნამოები', 13 ... |
| kubiki.ge | WooCommerce | 1108 | 12 | LEGO sets and LEGO goods (this is a LEGO shop, not New Year gifts) |
| aromati.ge | WooCommerce | 1104 | 12 | original perfume by the millilitre (2, 3, 5, 10, 14 ml seen) |
| size.ge | WooCommerce | 1023 | 11 | Sneakers and clothes for men and women under the names New Balance, Golden Goose, Adidas, ... |
| gravida.ge | WooCommerce | 1014 | 11 | baby clothes, newborn goods, bathing, shoes, accessories, nursing bras and goods for ... |
| mytent.ge | WooCommerce | 998 | 10 | Tents, backpacks, air beds, tactical shoes, fishing and camping goods |
| coffeehub.ge | WooCommerce | 969 | 10 | Coffee beans, capsules, ground coffee, coffee machines (De'Longhi and others, model ... |
| gamers.ge | WooCommerce | 921 | 93 | Graphics cards, motherboards, memory, power supplies, mice, headsets, monitors, gaming ... |
| pavon.ge | WooCommerce | 911 | 92 | Brand clothes, shoes and bags: Trussardi, Furla, Hogan, Just Cavalli, Elena Miro, ... |
| gsshop.ge | WooCommerce | 876 | 9 | Computer parts, graphics cards, coolers, ready computers, laptops, monitors, consoles, ... |
| globaltherm.ge | WooCommerce | 855 | 9 | Heating boilers, radiators, water heaters, air conditioners, installation parts (Ariston, ... |
| allbikes.ge | WooCommerce | 832 | 9 | Bicycles (mountain, children's, balance, women's), scooters, roller skates, bicycle ... |
| geo-mart.ge | WooCommerce | 804 | 9 | Small kitchen and home appliances, heaters, shop equipment (scales, cash registers, ... |
| corners.ge | WooCommerce | 787 | 8 | Board games, card games, Magic, Pokemon, Yu-Gi-Oh, D&D, puzzles, brain teasers, playing ... |
| apollo.ge | WooCommerce | 730 | 8 | Washing machines, TVs, fridges, dishwashers, air conditioners, gas and electric heaters, ... |
| scootscoot.ge | WooCommerce | 693 | 2 | New scooters and motorcycles (Vespa, Honda, Yamaha, Aprilia, Hero, Royal Enfield), ... |
| ravachuqo.ge | WooCommerce | 680 | 7 | Gifts, many handmade: desk gifts, lamps, bracelets, holiday and personalised things |
| velvet.ge | WooCommerce | 678 | 7 | Korean, Japanese and British cosmetics, hair care, food supplements, gifts and toys, ... |
| carp.ge | WooCommerce | 652 | 7 | Fishing goods: rods, reels, lines, feeders, bait, chairs, clothes and boots, carp and ... |
| gardenshop.ge | WooCommerce | 637 | 7 | Garden machines, watering, hand tools, chainsaws, pressure washers, snow machines; ... |
| home-gallery.ge | WooCommerce | 622 | 7 | Tableware, decor, gifts, candles, vases, speakers; brands like Rosenthal, ... |
| betterskin.ge | WooCommerce | 612 | 7 | Korean and American skin care, hair and body care, acne treatment, sun care, Rhode, Good ... |
| apgparts.ge | WooCommerce | 604 | 7 | body parts for Toyota, Hyundai, Mazda: bumpers, lamps, radiators, bonnets, wings, ... |
| skinimo.ge | WooCommerce | 594 | 50 | Korean cosmetics: skin, hair and body care, sun care, baby care, make-up |
| webmart.ge | WooCommerce | 579 | 6 | Phones and tablets (Samsung, Xiaomi, Honor), washing machines, fridges, TVs, air ... |
| exposhop.ge | WooCommerce | 570 | 6 | furniture and doors: sofa beds, beds, mattresses, entrance doors, door handles, smart ... |
| shop69.ge | WooCommerce | 566 | 6 | Adult goods, lingerie, party and bachelorette goods, gag gifts |
| retailer.ge | WooCommerce | 566 | 6 | shop equipment: shelving, racks, baskets, trolleys, checkout tables, stands and fittings ... |
| needshop.ge | WooCommerce | 565 | not counted | Sport and fitness (treadmills, weights, cardio), camping and fishing, garden furniture ... |
| shop.kitchenandliving.ge | WooCommerce | 540 | 6 | design home goods: Alessi, Georg Jensen, AOT, Gustaf Westman, Transparent, vases, kitchen ... |
| kidlykids.ge | WooCommerce | 539 | 6 | Children's goods: clothes, shoes, rompers, accessories, textile, toys, bags for mothers |
| lovelyroses.ge | WooCommerce | 518 | 6 | bouquets, flowers in boxes and baskets, wreaths, potted plants, gift baskets, sweets |
| hera.ge | WooCommerce | 473 | 48 | Perfume, Korean cosmetics, hair care, gifts, New Year decoration, jewellery, toys |
| dreamride.ge | WooCommerce | 473 | 5 | Motorcycle gear: helmets, jackets, gloves, boots, bags, intercoms, phone holders; parts: ... |
| jinomusic.ge | WooCommerce | 460 | 5 | guitars, strings, pedals, keyboards, drums, orchestral, wind and folk instruments, ... |
| otogeorgia.ge | WooCommerce | 453 | 5 | Car batteries (Varta, Exide, Expert, Energizer, Fiamm, Monbat, Akbat, Polo, Autopower), ... |
| myshoes.ge | WooCommerce | 443 | 5 | Leather footwear, mostly women's, some men's; accessories |
| mailo.ge | WooCommerce | 430 | 5 | Food, litter, medicine and accessories for cats and dogs (Calibra, Monge, Pro Plan, ... |
| kuppersberg.ge | WooCommerce | 410 | 5 | Built-in kitchen appliances, hoods, ovens, hobs, fridges, sinks and taps: Kuppersberg, ... |
| vethub.ge | WooCommerce | 383 | 4 | Food, treats, toys, hygiene and veterinary medicines for dogs, cats, rodents, birds, ... |
| veloplus.ge | WooCommerce | 366 | 4 | Bicycles (Cube), tyres, tubes, chains, helmets, shoes, oils, accessories |
| leadercompany.ge | WooCommerce | 356 | 4 | Packaging and gifts: gift and cake boxes, paper bags, zip bags, glass jars and bottles, ... |
| uniqueshop.ge | WooCommerce | 355 | 4 | Cheap small goods for kitchen, bathroom, home, travel, car, children, gifts |
| kamerebi.ge | WooCommerce | 333 | 4 | security cameras (Hikvision, Dahua, HiLook, HiWatch, Ezviz), recorders, sets. Not photo ... |
| comode.ge | WooCommerce | 326 | 4 | women's clothes (dresses, coats, shirts), jewellery, bags and accessories of the own ... |
| qebuli-climate.ge | WooCommerce | 312 | 32 | Boilers, radiators, gas heaters, air conditioners, pipes and fittings, water supply |
| gstore.ge | WooCommerce | 302 | 4 | Laptops, MacBooks, iPhones and other smartphones, tablets, monitors, chargers, ... |
| rik.ge | WooCommerce | 297 | 3 | Thule, Case Logic, Lampa: backpacks, suitcases, sports, laptop and camera bags, dog cages ... |
| zaraba.ge | WooCommerce | 272 | 3 | Kitchen sinks, taps, bathroom furniture, mirrors, toilets, siphons, water filters, ... |
| morebeauty.ge | WooCommerce | 270 | 3 | French perfume, professional hair care, hair appliances, IPL devices, skin and body care, ... |
| ketogen.ge | WooCommerce | 267 | 3 | vitamins, food supplements, sports nutrition, sweeteners, keto and diabetic food |
| iemima.ge | WooCommerce | 264 | 3 | perfume, some cosmetics and body care (Balea, Siberian Herbs) |
| amtile.ge | WooCommerce | 256 | 8 | Floor and wall tiles, stair tiles |
| bastion.ge | WooCommerce | 253 | 3 | Generators (PRAMAC, GENERAC, KIPOR, TMGpower), voltage stabilisers, inverters, solar ... |
| bigchoice.ge | WooCommerce | 245 | 3 | Security cameras and recorders (Hikvision, Hilook, Dahua, NST), fire extinguishers and ... |
| rusagro.ge | WooCommerce | 243 | 3 | fertilisers, plant protection, seeds, AdBlue, farm goods (names in Russian) |
| nilu.ge | WooCommerce | 227 | 3 | Equipment for beauty salons: cosmetology devices, chairs, lamps, sterilizers, massage, ... |
| velfrance.ge | WooCommerce | 222 | 3 | Perfume for women and men, niche perfume (Dior, Chanel, YSL, Creed, Xerjoff ...) |
| safesept.ge | WooCommerce | 221 | 3 | Disinfectants, cleaning agents, soap, paper, bin bags, mops, dispensers, masks, gloves, ... |
| chillout.ge | WooCommerce | 218 | 3 | Sofas, armchairs, beds, soft furniture, garden furniture, rattan sets, umbrellas, sun ... |
| monadire.com.ge | WooCommerce | 217 | 3 | Hunting and fishing shop in Samtredia: clothes, bags, belts, fishing gear, boats; a large ... |
| agro-trade.ge | WooCommerce | 217 | 3 | walking tractors and cultivators, mowers, mills, earth drills, milking machines, chain ... |
| pmcgroup.ge | WooCommerce | 204 | 3 | security goods: cameras, recorders, smart locks, door closers, switches, routers, cables, ... |
| romclassic.ge | WooCommerce | 200 | 2 | Italian, Romanian and other furniture: bedrooms, dining, sofas, mirrors, lamps |
| cosmo.com.ge | WooCommerce | 184 | 2 | Hand-made leather bags, wallets, scarves, silver, gift sets |
| woodshop.ge | WooCommerce | 149 | 2 | furniture of one maker: chests of drawers, wardrobes, kitchen cupboards, make-up tables, ... |
| dekor.ge | WooCommerce | 147 | 2 | Furniture: TV walls, TV stands, wardrobes, shelves, coffee tables, computer desks |
| n1fish.ge | WooCommerce | 142 | 2 | Spinning fishing goods: rods, silicone lures, wobblers, hooks, braided line, ... |
| eleshop.ge | WooCommerce | 134 | 2 | smart locks, epoxy resin, pigments and flakes, floor tools, rental of generators and ... |
| perfumepoint.ge | WooCommerce | 130 | 2 | Original perfume poured out by the millilitre (decants), niche and luxury; only 4 sealed ... |
| axaliaveji.ge | WooCommerce | 127 | 2 | Tables, chairs, dining sets, sofas, corner sofas, armchairs, an outlet category |
| maxi.ge | WooCommerce | 124 | 9 | Pet goods: Kudo, Belcando, Menforsan food, hygiene, collars, health |
| gundatoys.ge | WooCommerce | 114 | 2 | Toys, dolls, high chairs, tricycles, strollers, trampolines, large toys |
| surneli.ge | WooCommerce | 112 | 2 | Original perfume by the millilitre (2, 3, 5, 10 ml) and full bottles: Versace, Dior, ... |
| mylaptop.ge | WooCommerce | 109 | 2 | Laptops from the USA, MOSTLY SECOND HAND: condition 'მეორადი' 64, 'ახალივით' (as new) 21, ... |
| dermalogica.ge | WooCommerce | 105 | 2 | Skin care of one brand |
| zodi.ge | WooCommerce | 97 | 10 | Doors: metal, fire-resistant, MDF, veneer; laminate floors (EUROHOME, KRONO, INTELLEKT, ... |
| ktwbatumiwine.ge | WooCommerce | 92 | 1 | Georgian wine, sparkling wine, chacha, brandy (Old Kakheti, Chateau Manavi, ... |
| fanshop.ge | WooCommerce | 86 | 1 | Official fan shop of the Georgian football federation: shirts of the national team, ... |
| shs.ge | WooCommerce | 75 | 1 | Smart home: Aqara, Sonoff, Dahua cameras and recorders, smart locks, sensors, switches, ... |
| wineroom.ge | WooCommerce | 73 | 1 | Georgian wine, sparkling wine, chacha, brandy, fruit vodka, gift sets |
| oinbuzz.ge | WooCommerce | 69 | 1 | Funny and creative gifts, cups, games, 3D stadium models, lamps, children |
| silver925.ge | WooCommerce | 68 | 1 | Silver jewellery, some with gold parts, watches |
| camellia.ge | WooCommerce | 67 | 1 | Bouquets, roses, tulips, orchids, funeral wreaths, some sweets |
| denim.ge | WooCommerce | 64 | 1 | Jeans, jackets, tracksuits, dresses, T-shirts, shoes, winter coats, swimwear of a local ... |
| sportcity.ge | WooCommerce | 64 | 1 | treadmills, exercise bikes, quad bikes, electric scooters, helmets, boxing gloves |
| comfortzone.ge | WooCommerce | 48 | 1 | Sneakers and shoes (Nike, Adidas, New Balance, Vans, Puma, Ugg, Birkenstock, Onitsuka ... |
| coffeemoko.ge | WooCommerce | 28 | 1 | coffee beans, ground coffee, espresso machines and grinders (Eureka, Elektra), accessories |
| liva.ge | WooCommerce | 27 | 1 | Furniture: tables, TV walls, bedroom, hall, dressers, shelves, wardrobes |
| ezosaveji.ge | WooCommerce | 23 | 1 | Wooden yard furniture: gazebos, swings, tables, benches, sun beds, hammocks, grills |
| sakcable.ge | WordPress without WooCommerce | 599 | 50 | Cables and wires of the maker, corrugated pipes, clamps, terminals, sockets, extension ... |
| axl.ge | WordPress without WooCommerce | 264 | 22 | small ads, mostly Akhalkalaki, also Tsalka, Akhaltsikhe, Ninotsminda, Batumi: used cars, ... |

## Can be read, but no row (34)

Seen on 2026-12-05 in the records and samples, no site was asked again. A row needs a sample that proves the title, the price and the way through the whole catalogue. One more look at the site can change some of these. home-gallery.ge has its row as homegallery.ge, where it sends to.

| Host | Why |
|---|---|
| avtoxma.ge, rsg.ge | No valid https |
| buyauto.ge | The sample has no card around link and price. Cars belong to Second-hand |
| caliber.ge, iatagani.ge | Guns and cartridges stand in the same list, and the record does not name categories without them |
| dikastore.ge | Neither the list of categories nor the way through one is proven |
| diamanteshop.ge | The address of its data has a version that changes. An old address could give old prices |
| eauction.ge | No sample. The price is a bid for a whole lot |
| ecat.ge | Compares shops and shows only the lowest offer, without the seller. The sample has no element around title and price |
| fishmarket.ge, snowcompany.ge | Only one category is known, and links to others cannot be told from links to goods |
| gabuildgroup.ge | The data are a script and no JSON, and the sample has no cards |
| giordano.ge, wella.ge, royalgeorgia.ge, timecenter.ge | One page for each product |
| hotsale.ge | Only the first goods. "Show more" is a POST |
| iapi.ge | 40 goods of each category, the rest only by POST. Its rules were not read completely either |
| kabi.ge | The sample is not the page |
| lit.ge | The sample is the home page and not the list. E-books |
| mefarde.ge | Shopify, made to measure: the real price cannot be told from old variants |
| myautohome.ge | Sold cars stay in its list. Cars belong to Second-hand |
| office1.ge | The address of the next pages was not opened |
| officeport.ge | The next pages and the addresses of the categories are not proven |
| royalhoney.ge | Its goods stand one by one in the page. It would need code for one small shop |
| sakcable.ge | The next pages were not opened, and no unit is said: a metre or a roll |
| samosell.ge | No title and no price in the sample |
| simal.ge | robots.txt forbids the second pages, and sections cannot be told from goods |
| supta.ge | No way past the first 24 goods of a category |
| tbilisi-lighting.ge | The next pages only by POST |
| technoboom.ge | Only offers, and they come from another host |
| time.ge | robots.txt forbids the second pages, and the data are no JSON |
| tsignieri.ge | Only the home page was seen |
| ulu.ge | It repeats ekalata, and the only goods seen are of Carrefour, which may not be used. Its rules were not read completely either |

## Only by hand (44)

| Host | What it sells | Why |
|---|---|---|
| agrohub.ge | Supermarket: food, drinks, household | Terms (/topic/Terms-and-Conditions-2), part 7: copyright of the company by the law on copyright; no word ... |
| agrosphere.ge | seeds, fertilizers, plant protection, farm machinery, garden and ... | robots.txt forbids nothing. |
| art-house.ge | lamps and chandeliers (Maytoni and others), furniture, switches and ... | the agreement of the site has a link in the footer of the home page, art-house.ge/predmet_dogovora ... |
| artista.ge | painting and drawing materials: paints, brushes, canvases, sets | The site links no terms of use, only shipping, refund and privacy policies (these were not read). |
| avendi.ge | classified ads: clothes, shoes and other goods (from the task, not ... | robots.txt could not be read: the address redirects to /ka, there is no such file for us. |
| biomarket.ge | natural food: dried fruit, nuts, grains, nut butters, oils, honey, ... | The privacy policy has no ban and no separate terms were found. |
| citadeli.com | Building materials, insulation, drywall, paints, tiles, laminate, ... | The terms are linked as citadeli.com/rules but were NOT read: every address without /ka/ answers with two ... |
| citrus.ge | General shop: office and garden furniture, home goods, air ... | Terms exist (citrus.ge/page/terms-and-conditions), but the HTML is an empty shell and two guessed data ... |
| coffeestore.ge | Coffee (beans, ground, capsules, instant), tea, cups, coffee ... | VERDICT CHANGED after reading the terms again (coffeestore.ge/saitis-cesebi-da-pirobeb/), 7.1: 'ALL material ... |
| comforter.ge | Furniture and home accessories, higher price | No terms link on the pages read (about, partners, FAQ, contact). |
| elis.ge | a very broad shop: home appliances, small kitchen appliances, ... | NOT YET TO BE READ BY THE APP, only because the terms were not read: the 6 requests were used up. |
| gezmotors.ge | Engine and other oils (Liqui Moly, Meguin, S-Oil), filters, brake ... | Terms gezmotors.ge/rules, part 'Copyright' (numbered 7.1): the copyright on any material of the website, ... |
| giftconcept.ge | Premium gift boxes for women, men, babies and companies (Hugo Boss, ... | Terms of service: no ban on programs or copying. robots.txt for * allows products and collections and does ... |
| itechnics.ge | Apple, phones, audio, record players, cameras, photo accessories, ... | The terms itechnics.ge/vebgverdis-tsesebi-da-pirobebi/ were NOT read. |
| karchershop.ge | Karcher: pressure washers, vacuum cleaners, steam cleaners, window ... | Terms 'წესები და პირობები' (karchershop.ge/pages/privacypolicy) checked: orders, returns, guarantee, no ban ... |
| kasa.ge | cash registers (Datecs) | robots.txt is 404, so nothing is forbidden. |
| kompas.ge | Mixed goods of other shops: food, cosmetics, pharmacy, clothes, ... | The site itself has no ban, BUT its prices come from other shops: the two sources seen are shop.aversi.ge ... |
| lessenceparfums.ge | Niche and designer perfume, home diffusers (Kilian, Toskovat, ... | No terms in the HTML; the sitemap shows only /delivery-policy and /refund-policy. |
| ltb.ge | parts and materials for furniture: hinges, drawer runners, handles, ... | Its meta text says it holds the rules for using the website (user agreement, cookies, privacy), but the text ... |
| minigt.ge | Diecast model cars: Mini GT, Auto World, Hot Wheels, Matchbox, Bburago | Terms (/terms.html) were read: only the logo, design and texts are protected, no ban on programs or on prices. |
| musichouse.ge | Musical instruments (guitars, keyboards, drums, wind, strings), ... | There IS a terms page, musichouse.ge/terms-and-conditions, and it was NOT read yet. |
| nbg.gov.ge | Collector coins of gold, silver and copper-nickel of the National ... | the page links a second set of terms (terms-and-conditions, the order agreement) that nobody has read yet, so ... |
| okaidi.ge | children's clothes and shoes (Okaidi, Obaibi) | The terms are shown only by the script of the page and were not read. |
| pasigo.ge | Compared prices of phones, laptops, TVs, headphones, gaming, home ... | The terms (/terms) and the page for stores (/bot) were NOT read. |
| pczone.ge | Assembled gaming PCs by processor, with a configurator; small shop | Terms /terms-and-conditions/ part 08: 'texts, design, logo, the look of the helper and OTHER MATERIAL on the ... |
| petschoice.ge | Pet food and pet goods: dog, cat, birds, rodents, pharmacy, ... | Terms /ka/page/tsesebi-da-pirobebi: 'any kind of material used on the website is the exclusive property of ... |
| pharmadeals.ge | Medicines, vitamins, baby goods, skin and body care from 8 sellers | most of its prices (122,306 of about 140,800 offers by its own numbers) come from psp.ge, gpc.ge and ... |
| photomaiko.ge | Photo film: Kodak, Ilford, Fujifilm, Kentmere, Fomapan, Instax. The ... | The terms pages /pages/privacypolicy and /pages/personaldata exist but robots.txt forbids them, so a program ... |
| primelabs.ge | Sports nutrition: creatine, protein, amino acids, gainers, vitamins, ... | Terms exist at primelabs.ge/terms, but the page was asked again and gives only the heading: the text is ... |
| primestore.ge | Phones, tablets, laptops, photo, TVs, audio, smart watches, drones, ... | Terms primestore.ge/terms-and-conditions.html point 6: 'the whole content of the site (text, logo, design, ... |
| pumageorgia.ge | PUMA clothes, shoes and accessories for women, men and children | The terms (/ge/page/terms-and-conditions) were NOT read. |
| rovers.ge | Shoes and accessories with the names of brands (Nike, Adidas, Guess, ... | So the terms are NOT read, and by the rule of caution it stays by hand until a person has read them. |
| rpm.ge | engine oils (Castrol, Shell, Mobil, Eneos, Totachi, Millers), car ... | The terms rpm.ge/rules/ are NOT read. |
| sbmstore.ge | Sport goods: Joma, Kappa, Kempa; shoes, clothes, balls, rackets, ... | The terms (/terms-conditions/) point 2: the user will respect copyright and will not use 'the materials on ... |
| sgparts.ge | car parts by make and model, dealer of TONGSHI cooling parts | No terms page: the only public routes are /, /About, /Partners, /Shop. |
| shop.ge | classified ads: sport goods, coins, collectibles, parts, services ... | Terms exist at shop.ge/en/terms-of-use.html but could not be read: the answer was an empty page. |
| telex.ge | Books: children's, fiction, science, business; puzzles and comics. ... | User agreement telex.ge/სამომხმარებლო-შეთანხმება/ point 6: 'all material placed on the site (texts, logo, ... |
| underdog-wrath.ge | Sport nutrition: protein, creatine, amino acids, gainers, ... | The first record said 'no terms found', but the home page links a user agreement ... |
| vitamini.ge | Sports nutrition, vitamins and minerals, cosmetics, healthy food, ... | robots.txt: nothing is forbidden. |
| vozar.ge | Car parts and motor oils (Shell, Mobil, ZIC, Elf, Idemitsu, Liqui ... | Nothing forbids it so far. robots.txt allows / for * and forbids /car-catalogs, /offers with a question mark ... |
| waimespices.ge | spices and seasonings in 50-100 g packs | Terms exist at waimespices.ge/ka/text/12 but were NOT read: redirects used up the 6 requests. |
| wss.ge | fitness machines, sport goods (from the task, not seen) | robots.txt (wss.ge/robots.txt): 'User-agent: * Disallow:' = nothing is forbidden. |
| x-brand.ge | Brand clothes and shoes for women, men, children and babies, bags ... | No terms in the menu or footer (only 'about us' and 'contact'). |
| yamaha.ge | Yamaha pianos, guitars, drums, wind and string instruments, ... | robots.txt: nothing forbidden. |

## Forbidden (103)

| Host | What it sells | Why |
|---|---|---|
| 220.ge | Electrical goods: switches and sockets, circuit breakers, lighting, ... | the terms 220.ge/rules say that the user respects copyright and will not copy and distribute the information ... |
| a-ve.ge | furniture: beds, mattresses, sofas, TV and coffee tables | the terms (page 'წესები და პირობები'), point 5 on content: any visual and TEXT material of the site may not ... |
| actionpro.ge | action cameras (judged by name, not seen) | robots.txt names some search engines and Facebook, and for User-agent * says Disallow: /. |
| adelyo.ge | Home decor, vases, modern dishes, ceiling lights, gifts | Terms /ka/shedzenis-pirobebi: material on the site (texts, pictures, graphics and other) is protected, and ... |
| akumulatori.ge | car batteries, chargers, jump starters, testers (Varta, Noco, Topdon) | Terms akumulatori.ge/terms : section before 15 forbids copying the site's content for a commercial purpose ... |
| alcorium-store.ge | Alcoholic drinks: whisky, cognac, brandy, vodka and others | the terms /terms-and-conditions/, part on copyright: material is 'for non-commercial use', and 'it is ... |
| alcozon.ge | Wine, whisky, spirits, beer, cocktail sets, gift boxes | robots.txt allows product pages, but the terms of service (/policies/terms-of-service) allow 'personal, ... |
| allmarket.ge | Phones, tablets, computers, audio, TV mounts, printers, cartridges, ... | the terms allmarket.ge/ka/rules oblige the user to keep copyright and 'not to copy and distribute the ... |
| argento.ge | Rings, jewellery (from the task, not seen) | robots.txt: 'User-agent: * Disallow: /'; only Google, Bing, Yahoo and Facebook are allowed. |
| athome.ge | Computers, monitors, parts, peripherals | robots.txt would allow reading, but the terms /terms-and-conditions/ say that the user 'will not copy and ... |
| automenu.ge | car care and detailing products: waxes, ceramic, shampoo. It IS a ... | the terms of use (link 'გამოყენების პირობები' in the footer), point 3: all logos, trade marks, pictures, text ... |
| bautech.ge | Building materials: Knauf boards, profiles, plasters, primers, glues, ... | robots.txt has no ban for category and product pages, but the terms bautech.ge/conditions-of-use do have one ... |
| beautybar.ge | Korean cosmetics, hair care, make-up | robots.txt allows products and collections, but the terms beautybar.ge/policies/terms-of-service section 13 ... |
| bgstore.ge | Children's clothes (from the task, not seen) | For all others: 'User-agent: * Disallow: /'. |
| bikeland.ge | motorcycle helmets and gear | robots.txt: 'User-agent: * Disallow: /'. |
| biotus.ge | Vitamins, supplements, sports nutrition, children's goods; a shop of ... | Terms biotus.ge/terms-use-site: the materials may be viewed and loaded 'только для личного некоммерческого ... |
| blisssneakers.ge | sneakers with names of designer brands; Prada-class names for about ... | the terms of the shop, blisssneakers.ge/policies/terms-of-service, say: 'You agree not to reproduce, ... |
| booksale.ge | books | robots.txt: User-agent * Disallow: / . |
| boschtools.ge | Bosch Professional, Expert and Home & Garden tools, accessories, ... | Terms /terms, copyright: ALL information on the site, design and logo belong to the seller and copying it for ... |
| campshare.ge | tents, sleeping bags, backpacks, hiking clothes and shoes (Salomon, ... | robots.txt allows the shop pages, but the terms campshare.ge/support/termsAndConditions say that the user ... |
| capsules.ge | coffee capsules (Nespresso type), coffee, coffee machines | Terms capsules.ge/policies/terms-of-service forbid it: 'You agree not to reproduce, duplicate, copy, sell, ... |
| carpeteria.ge | Own hand-made rugs, pillows, mirrors, poufs, workshops, custom orders | Terms carpeteria.ge/terms-and-conditions: the content of the online store, 'including but not limited to ... |
| cashback.ge | no goods: loyalty programme of Liberty Bank, percent of cashback and ... | Terms (cashback.ge/ka/website-terms) 5.1: publishing, reproducing, passing on or STORING the content, in ... |
| ch.ge | Household chemistry, washing powder, cosmetics, hygiene (the chain ... | Terms /terms-and-conditions: 5.1.7 use of the platform only for personal, not commercial purposes; 5.1.13 no ... |
| coffeemall.ge | Coffee capsules (Nespresso, Dolce Gusto and others), coffee, ... | But coffeemall.ge/policies/terms-of-service forbids 'to spam, phish, pharm, pretext, spider, crawl, or ... |
| coptertech.ge | DJI drones, Insta360 and DJI cameras, stabilisers, microphones | robots.txt would allow the store data, but the terms coptertech.ge/terms/ forbid to copy, process, compile or ... |
| ebg.ge | Goods from eBay ordered to Georgia, all kinds (the title says ... | The terms (/terms) were not asked, robots.txt is enough. |
| ekolari.ge | Household goods, partly wholesale: washing powder and cleaning ... | Terms (ekolari.ge/წესები-და-პირობები/, point 2 Copyright): 'use, digital alteration, compilation, copying, ... |
| elgromotors.ge | tyres (Sailun, Wanli, Roadcruza, Maxxis), car goods | Terms elgromotors.ge/terms-and-conditions/ : publishing, reproducing, transmitting or STORING the information ... |
| enex.market | industrial tools, measuring tools, lifting gear from Russian sellers | Terms (enex.market/data-protection/terms-of-use/, edition of 20.01.2026), point 9.2: the content may be used ... |
| fon.ge | unknown | robots.txt: 'User-agent: * Disallow: /'. |
| gaming-laptops.ge | gaming laptops (ASUS, Alienware, Lenovo, Acer, MSI, HP Omen), ... | Terms gaming-laptops.ge/terms-and-conditions/ section 11: the whole content of the website is the property of ... |
| gcomp.ge | monitors, computers and parts, network devices, gaming chairs, ... | Terms gcomp.ge/terms-and-conditions-an-rules-and-conditions point 3.1.5: the user will not copy or distribute ... |
| georgita.ge | food and household goods: supermarket of European products | robots.txt allows everything, but the terms georgita.ge/terms forbid it: 4.2.5 any engine, software, tool, ... |
| gezone.ge | Marketplace: clothes, toys, beauty, furniture, appliances, ... | the terms /help-center/terms-of-use.html give a licence only for personal and non-commercial use and say it ... |
| goparts.ge | car parts, with shops in Rustavi, Eliava and Dighomi | Terms goparts.ge/page/terms-and-conditions : the user will not copy or distribute the information of the ... |
| grandmall.com.ge | No online shop: the site of the shopping centre Grand Mall in Batumi ... | the terms (grandmall.com.ge/terms) strictly forbid data mining, data harvesting, extracting data or anything ... |
| grandmall.ge | Wide range: electrical goods, bicycles, paints and car paints, bed ... | the page 'Confidentiality policy' (grandmall.ge/კონფიდენციალურობის-პოლიტიკა.html), which also holds the rules ... |
| gsport.ge | bicycles and sport goods (from the task, not seen) | robots.txt names some search engines and Facebook, and for User-agent * says Disallow: /. |
| happyllama.ge | Veterinary medicines, pet food, shampoos, vitamins (a person may open ... | robots.txt would allow /collection/ pages, but the user agreement (/page/agreement, part 3) forbids visitors ... |
| healthystore.ge | Organic sweets, granola, oat flakes, gluten-free food | Terms healthystore.ge/wesebi-da-pirobebi/ say, as a duty of the user: 'არ განახორციელებს ვებგვერდზე არსებული ... |
| homespace.ge | Sofas, armchairs, dining, coffee and TV tables, pictures, kitchens to ... | Terms homespace.ge/terms read again in full, point 8: ALL content placed on the site (logo, text, photos, ... |
| hubs.ge | Football boots, sport clothes and shoes, running, padel and tennis, ... | Terms hubs.ge/terms-and-conditions, part on intellectual property: material may be viewed, copied or saved ... |
| ingco.ge | INGCO power tools, hand tools, garden tools, pumps, watering, ... | the terms ingco.ge/ka/tsesebi-da-pirobebi, point 3.1.10, say that the user will not copy or distribute any ... |
| iplus.com.ge | Apple phones, laptops, tablets and accessories, also an outlet ... | the terms iplus.com.ge/ka/wesebi-ka/, article 9: 9.1 the content on the platform is property of iPlus LLC, ... |
| iway.ge | Building materials: thermal and water insulation, glues, putty, ... | the terms iway.ge/terms-and-conditions/ forbid it: every form of access, also looking at information on ... |
| jdeprofessional.ge | professional coffee machines, coffee for business | The terms (jdeprofessional.ge/en/user-terms/) forbid it: users may read the site and make copies 'for their ... |
| jewelry.ge | Gold, silver and diamond jewelry (the same shop as zarapkhana.ge) | The terms jewelry.ge/ge/for-customers/policies have the same words as zarapkhana.ge: only personal, ... |
| jibe.ge | Groceries from farmers, food and household goods (by the description ... | Terms (/legal/user-terms, part on intellectual property): 'unauthorised use, processing and publication of ... |
| kalo.ge | farm goods, machinery, home, children, tools, leisure, New Year goods | robots.txt allows it (only cart, checkout, account, add-to-cart are shut), but the terms ... |
| krivi.ge | Adidas Combat gear and clothes: judo, karate, BJJ, boxing, MMA | robots.txt would allow the lists, but the terms of service (krivi.ge/policies/terms-of-service, part 12 ... |
| leilani.ge | unknown, the home page was not asked | robots.txt: 'User-agent: * Disallow: /'. |
| localsonly.ge | hand-printed clothes of a Tbilisi brand: hoodies, mesh tops, tights, ... | robots.txt allows the shop, but localsonly.ge/terms, section 13, says: "Don't misuse the website: no attempts ... |
| loof.ge | baby and children's clothes: sets, bodysuits, T-shirts, dresses, ... | robots.txt would allow it, but loof.ge/terms-of-use/ says the user will not use a device or program whose aim ... |
| lumino.ge | Art supplies, modelling and sculpture, stationery, packing materials | robots.txt would allow the lists, but the terms lumino.ge/policies/terms-of-service forbid it twice: under ... |
| lutecia.ge | Perfume, skin care, make-up, hair and body, home scent | Terms /en/page/terms/, point 2.17.2: users 'will not use any software of some "smart" kinds in relation to ... |
| marilisi.ge | Gold and silver jewelry, accessories, Christmas ornaments, silver for ... | The terms marilisi.ge/policies/terms-of-service say: Customers may use the Content solely for personal, ... |
| matrasi.ge | Mattresses | Terms matrasi.ge/ge-4/, point 3.1.10: the user will not copy and distribute any part of WWW.MATRASI.GE in any ... |
| medt.ge | Blood pressure monitors, glucose meters, inhalers, oxygen devices, ... | The terms medt.ge/წესები-და-პირობები/ say that the user will not copy or distribute the information of the ... |
| mego.ge | Online hypermarket in Kutaisi: food, drinks, hygiene, household ... | robots.txt: 'Only the API is blocked', 'Disallow: /RestMego/'. |
| midea.ge | Not seen. Midea goods are also sold by grandel.ge, apollo.ge and ... | midea.ge/robots.txt leads to midea.ge/robots.txt, which says: User-agent: * Disallow: /. |
| monge.ge | Monge dog and cat food | robots.txt would allow it, but the rules monge.ge/rules/ say that the user will not use a device or program ... |
| monity.ge | General shop: large and small appliances, climate, TV, vacuum ... | the terms monity.ge/page39/ , point 5: all visual and text material on the site belongs to monity, and one ... |
| mulberry.ge | Mulberry silk: pillowcases, sleep masks, scrunchies, sets | the terms mulberry.ge/terms/ forbid copying and spreading the information on the website in whole or in part, ... |
| musicroom.ge | musical instruments, DJ and studio gear, microphones | Terms musicroom.ge/cesebi-da-pirobebi/ : 'do not use an automatic system or program in relation to our web ... |
| mykonkia.ge | Household chemicals and hygiene goods | Terms mykonkia.ge/terms-conditions/: the user 'will not copy and spread the information on the website, in ... |
| namtskhvrebimachabelze.ge | Cakes and pastry, one confectioner in Tbilisi | The terms (page 'წესები და პირობები'), point 2.12.2: the user 'არ გამოიყენებს რაიმე პროგრამულ უზრუნველყოფას, ... |
| naturel.ge | Home appliances, kitchen appliances, electronics | the terms naturel.ge/wesebi-da-pirobebi/ say that the user has no right to change, publish, pass to third ... |
| nawilebi.ge | adverts of new and used car parts, tyres, rims, cars for parts | the terms nawilebi.ge/ka/terms-conditions forbid strictly, without written permission, unsanctioned use or ... |
| nova.ge | Building and renovation materials, tiles, roofing, tanks, heating, ... | The terms nova.ge/ka/tsesebi-da-pirobebi forbid it: point 3.1.10, the user will not copy and spread any part ... |
| officell.ge | Office goods: furniture, packing, safes, lamps, tools, ladders, ... | Terms officell.ge/tsesebi-da-pirobebi-aarticle-70.html point 3: use, digital change, compilation, copying, ... |
| palitral.ge | books (publisher Palitra L), series, subscriptions | the terms (palitral.ge/terms) apply automatically on visiting the site, and the user declares: 'დაიცავს ... |
| piccolatoys.ge | Toys: Lego, Hasbro, Huffy, dolls, ride-on cars | robots.txt would allow the data, but the terms (/rules_conditions/) point 1.2 say that ALL information on the ... |
| pitstop.ge | car parts, oils, filters | the terms pitstop.ge/terms/ , point 12: 'ვებგვერდზე განთავსებული ყველა მასალა წარმოადგენს კომპანიის ... |
| pitstopmoto.ge | New motorcycles and scooters, e-bikes, helmets, jackets, parts, ... | The terms pitstopmoto.ge/ka/page/terms-policy, point 2.17.2: users and merchants will not use any software of ... |
| powertools.ge | Power tools and accessories: Milwaukee, DeWalt, Makita, Total, JBM, ... | Terms /terms, point 10: all information, design and logo on the site belong to the seller, 'copying it for ... |
| pp.ge | Car parts by make, model and generation, with a filter for the ... | robots.txt forbids nothing. |
| prosystem.ge | security cameras, recorders, alarms, access control, door phones, ... | robots.txt allows everything, but the user agreement prosystem.ge/samomkhmareblo-shethankhmeba point 4.4.1 ... |
| puzz.ge | board games, puzzles, LEGO and other building sets | Terms puzz.ge/wesebi-da-pirobebi forbid any reproduction, publication or distribution of the content of the ... |
| saburavebi.ge | adverts of new and used tyres | the terms saburavebi.ge/terms-and-conditions, point 5.2, forbid the user access to the platform by automatic ... |
| senses.ge | Soft furniture, sofas | senses.ge/robots.txt: only Googlebot, Bingbot, Yandex and Applebot may read; for all others 'User-agent: * ... |
| shop.gymnasia.ge | Martial arts and sport: judo, karate, BJJ, boxing, MMA, taekwondo, ... | the terms shop.gymnasia.ge/pages/terms-of-service forbid it: section 2, not to reproduce, duplicate, copy or ... |
| shop.mplus.ge | unknown | robots.txt: 'User-agent: * Disallow: /'. |
| shop.neotech.ge | cameras and video surveillance (Hikvision, EZVIZ), Ajax alarms, fire ... | the terms shop.neotech.ge/page32/ say the user undertakes not to use software of some "smart" kinds in ... |
| shopmart.ge | Household technology, smartphones, TVs, air conditioners, hair and ... | Terms shopmart.ge/terms-conditions/ point 2.17.2: users will not use any software of some "smart" kinds in ... |
| skinum.ge | Korean cosmetics, skin care | The terms skinum.ge/terms-and-conditions/ point 2.9: the user will not copy or distribute information of the ... |
| skyline.ge | Building materials (1050), plumbing (2231), paints (1106), garden and ... | the terms skyline.ge/terms , point 8: the CONTENT of the website, design, logo and other materials are ... |
| sleepgallery.ge | Beds, mattresses, pillows, bed linen, blankets, towels, robes, sofas | Terms /terms-and-conditions-2/: any reproduction, publishing or distribution of the content of the site, in ... |
| snackit.ge | Hand-made fruit snacks, fruit leather, chips, chocolate, gift sets | Terms (/terms): every form of access, also looking at product information, 'must serve exclusively the ... |
| tortuga.ge | Board games, wooden and metal construction models (Ugears, Metal ... | robots.txt would allow the lists, but tortuga.ge/policies/terms-of-service (not linked on the home page, ... |
| tpet.ge | dog and cat food, pet goods (from the search title) | robots.txt: only Google, Bing, Slurp and Facebook are let in; |
| tuttocapsule.ge | coffee capsules (Nespresso, Dolce Gusto and others), beans, pods, ... | robots.txt allows product pages, but the linked terms tuttocapsule.ge/policies/terms-of-service forbid using ... |
| ubooks.ge | English books, art albums, children's books, notebooks and drawing ... | the terms (/terms-and-conditions/), point 6.1, say that ALL material on the site, 'among it logo, text, ... |
| unicorn.ge | whisky, gin, vodka, tequila, rum, cognac, wine, soft drinks, coffee; ... | robots.txt would allow it, but the terms unicorn.ge/en/terms-conditions/ (text in Georgian) say the user will ... |
| vitaminhouse.ge | Vitamins and supplements (by its name) | robots.txt 200: named search engines and Facebook robots may read, for all others 'User-agent: * Disallow: /'. |
| vitaminonline.gezone.ge | Vitamins, sports food, supplements, cereal bars (a person may open it ... | robots.txt allows everything, but the Gezone terms of use (/help-center/terms-of-use.html) give a licence for ... |
| winedelivery.ge | Georgian and world wine, sparkling, chacha, brandy, cider, tequila, ... | Terms winedelivery.ge/terms-conditions: the content may not be distributed, reused, downloaded, copied or ... |
| wineland.ge | Georgian wine, chacha, brandy, sparkling wine, accessories | robots.txt leaves /products open, but the terms wineland.ge/terms were read in full again. |
| wish.ge | Ring lights, earphones, speakers, chargers, cables, phone holders, ... | robots.txt 200 would allow it, but the user agreement (wish.ge/conditions-of-use/) says in 2.1.5 that the ... |
| wolt.com | Delivery from restaurants, groceries (SPAR, Carrefour, Europroduct, ... | robots.txt allows everything, but the user terms for Georgia explore.wolt.com/en/geo/terms forbid it in point ... |
| xg.ge | Xiaomi phones, tablets, power banks, scooters, robot vacuums, air ... | Terms page (xg.ge/წესები-და-პირობები/): the user will respect copyright and will not copy or distribute the ... |
| zarapkhana.ge | Gold, silver and diamond jewelry, chains, rings, crosses, collections | The terms zarapkhana.ge/ge/for-customers/policies say that any information on the site is offered only for ... |
| zoostandart.ge | Food and goods for dogs, cats, birds, rodents | Terms /rules/: the user will not use a device or program whose purpose is to obtain information from the ... |

## Refuses (24)

| Host | What it sells | Why |
|---|---|---|
| armorer.ge | hunting guns, ammunition, optics, fishing gear | robots.txt itself answered 403 from Cloudflare. |
| autoshop.ge | unknown, car goods from the name | robots.txt could not be read: https fails (TLS unrecognized name), http answers 503 with ... |
| bara.ge | Not known | robots.txt itself answered 403 Access Denied. |
| belux.ge | Furniture, Tbilisi and Batumi (from the search result) | robots.txt itself answered 429 with a page of 21 KB, stopped at once. |
| casio.ge | Watches and straps: Casio, G-Shock, Edifice, Daniel Klein, Anne ... | 429 (too many requests). robots.txt and the terms would allow reading |
| fl-shop.ge | unknown | robots.txt itself answers 503 with a page in Russian: "Your browser could not pass the ... |
| gamezone.ge | gaming goods, consoles, games (from the task, not seen) | The home page answered 503 "Checking your browser", which wants a script and a cookie |
| glovoapp.com | Delivery from restaurants, groceries and shops in Tbilisi, Batumi, ... | The host of the terms answered 403 with a challenge page, so the terms could not be read |
| icrhome.ge | Furniture, decoration, kitchen, textile, outdoor and office furniture | The text of the terms is only in the JSON service: /rest_info_page/policy?lang=geo ... |
| isurve.ge | Furniture, large and small appliances, tools, car accessories and ... | 429 at the sixth request, although they were 6 seconds apart. No ban in robots.txt and ... |
| massimodutti.com | clothes, shoes and accessories of one brand, Georgian section /ge | robots.txt of www.massimodutti.com allows most pages (forbidden: itxSeo, test stores, ... |
| mastershop.ge | Mobile phones, electronics (as told, not seen) | robots.txt itself answers 403 with a Cloudflare challenge page ('Just a moment'). |
| pandorageorgia.ge | Pandora jewellery (from the task, not seen) | 403 with a challenge page already at robots.txt. |
| parnasi.ge | books (from the title in the earlier search) | robots.txt itself answered 403 with a Cloudflare challenge page ('Just a moment...'). |
| pchall.ge | Computers, parts (judged by name, not seen) | robots.txt itself answers 403 with a Cloudflare challenge page ('Just a moment'). |
| salamander.ge | Shoes and bags: Salamander, Caprice, Tamaris, Lagerfeld, Mexx, ... | 429 at the sixth request. robots.txt and the terms would allow reading |
| shop.topline.ge | car care products (from the search result only) | robots.txt itself answers 403. |
| shoppy.ge | Air conditioners (as told, not seen) | https has an expired certificate (2 tries). shoppy.ge/robots.txt: 404, no robots.txt. ... |
| superi.ge | Phones, tablets, TVs, photo, air conditioners and heaters, ... | 403 at the fourth request, the sitemap. robots.txt allows categories |
| tegetashop.ge | Tyres, batteries, oil, car parts (Tegeta Motors; from the list of the ... | That is a subdomain of tegetamotors.ge, which is marked as refused (403 challenge at ... |
| tmarket.ge | electronics (from the task, not seen) | robots.txt itself answered 403 with a Cloudflare challenge page ('Just a moment...'). |
| triskele.ge | Knitting yarn, needles, hooks, accessories, patterns and magazines | 429 at the sixth request, an ordinary product page. robots.txt would allow reading |
| ubuy.ge | Mixed goods ordered from abroad | robots.txt itself answered 403 with a Cloudflare challenge (cf-mitigated: challenge). |
| wildberries.ge | marketplace, all kinds | robots.txt could not be read: wildberries.ge/robots.txt answers status 498 with an ... |

## Not useful (75)

| Host | What it sells | Why |
|---|---|---|
| 10xhome.ge | House projects, gates, iron doors to order, articles about flooring | The site sells house projects and building services; prices stand only in articles. |
| agg.ge | Gun stocks, ammunition, gun parts, bags and cleaning goods | Reading is allowed, but the goods are guns, ammunition and gun parts, which this program ... |
| agroholding.ge | vegetables, fruit, honey, churchkhela, cheese and other farm ... | No prices. agroholding.ge/ka/products shows about 420 products on one page, but the ... |
| agroman.ge | Groceries: fruit and vegetables, dairy, meat, sweets, honey, nuts, ... | Nothing changed in the shop since 2026-06-25 by its sitemap. Look at the sitemap once a ... |
| amazoni.ge | hunting and fishing gear, clothes, knives, weapons and cartridges, ... | Dead prices: judged by the dates in picture addresses. |
| argo-batumi.ge | cable car and entertainment centre in Batumi; ... | Nothing to read: cable car and entertainment centre |
| athlet.ge | Sports nutrition | the shop shows no sign of life: footer 2017, the newest entry in its blog is of 7 May ... |
| batumimall.ge | none; shopping centre in Batumi, list of its shops | Nothing to read: only a list of the shops in the building (batumimall.ge/ka/shops, one ... |
| bazieri.ge | Hunting news and forum, no goods | The board of ads bazieri.ge/board/ has 0 ads in all five groups (for sale, wanted, lost, ... |
| belarusianhouse.ge | Belarusian food: milk products, frozen dumplings and others | The open data still answers: belarusianhouse.ge/wp-json/wc/store/v1/products?per_page=100 ... |
| bestystore.ge | furniture, mostly made to order: kitchens, wardrobes, sofas, ... | it can be read technically, but it gives no comparable prices. |
| bigmarket.ge | Phones, TVs, sofas, toys, clothes, car care: looks like filling data ... | That it is demo stock is a judgement, not stated by the site: 119 of the 121 products ... |
| bornagro.ge | fertilizers, plant protection, seeds, garden tools, mowers, walking ... | A catalogue without prices: the home page, two lists (water soluble fertilizers, garden ... |
| chiho.ge | Dishes of one restaurant in Tbilisi: rolls, sushi, poke, wok. No shop ... | Dishes of one restaurant, no goods |
| citymarket.ge | Classified ads: mostly services and buyers of scrap, few goods | Not useful because of invented or missing prices, not because it is small. |
| cortex.ge | Leather and canvas sneakers made in Tbilisi, own brand, sewn after ... | The catalogue is abandoned: the newest change of any product was on 2021-04-03 |
| craftarea.ge | advertising agency: printing, signs, branded gifts, wooden and wine ... | Nothing to read: services, not goods with prices. |
| eastpoint.ge | None of its own | No prices on the home page. |
| ebazaar.ge | farm products, eggs, dairy, wine | Dead shop. products-api.ebazaar.ge/api/products still answers (meta: total 187, ... |
| el-ss.ge | Electrical installation goods: sockets and switches, circuit ... | Reading is allowed, but every price seen is 0.00 GEL: all 40 distinct products on the ... |
| erc-distribution.ge | Distributor of electronics, computers, gaming, toys, decorative ... | Nothing to read: the home page (1.5 MB) shows categories and brands, but no price, no ... |
| evedeco.ge | Large Christmas trees, New Year lights and decorations, made to order | There is NO price in the list or on the product page that was read, only size, colour, ... |
| fast-shop.ge | Perfume (also testers), watches, sunglasses, wallets, belts | technically open, but the watches are almost surely copies ('Patek Philippe Nautilus' 645 ... |
| firewok.ge | restaurant meals (noodles) | Nothing for us: a chain of Asian fast food restaurants in Tbilisi with delivery, no goods ... |
| fourseas.ge | none | Nothing to read: fourseas.ge/ shows a logo and 'UNDER CONSTRUCTION'. |
| gadget.com.ge | Phone accessories, chargers, cables, headphones, watches, gaming, car ... | The list would be gadget.com.ge?page=1..117, but the page says that prices are shown only ... |
| galleria.ge | none; Galleria Tbilisi shopping centre | No goods and no prices: lists of shops (galleria.ge/magaziebi?subcategories=1..10), food, ... |
| ganivade.ge | Goods on instalments: phones, TVs, home appliances, speakers, ... | Dead prices: the product sitemap ganivade.ge/wp-sitemap-posts-product-1.xml (1173 ... |
| gdcc.ge | distributor of L'Oreal Paris, Maybelline, Johnson & Johnson, Reckitt, ... | No prices and no shop: the brand and category pages show only pictures and group names. |
| gde.ge | none; catalogue of Georgian domains, not car parts | It is 'Georgia Domain Explorer': a database of Georgian .ge sites (says 68,058 domains ... |
| georgia24.ge | None (travel guide and list of places) | No goods and no prices on the home page or in its categories. |
| gmauto.ge | car service, no real goods | gmauto.ge/wp-json/wc/store/v1/products?per_page=100 gives 21 products, but they are the ... |
| gpih.ge | none; insurance | Nothing to read: GPI Holding, an insurance company. |
| homeis.ge | Articles only, with banners of shops such as homer.ge | No goods and no prices: a magazine on design, architecture and renovation. |
| interier.ge | Service: furniture made to order (kitchens, wardrobes, beds, tables), ... | Nothing to read: the catalogue is a set of articles about furniture made to order. |
| ita.com.ge | importer of car parts, oils and batteries (Mobil, Bosch, Febi, Dayco, ... | The site shows only partner brands and news; the link 'online shop' goes to the company's ... |
| keremont.ge | Building and repair materials, fixings (Tech-Krep), electrical goods | the prices look dead: on the newest-first list the newest 2 pictures are from January ... |
| kgroup.ge | Metal doors, gates, stairs, railings, fences made to order: a ... | kgroup.ge/wp-json/wc/store/v1/products?per_page=100&orderby=price&order=desc works (1949 ... |
| ktch.ge | Churchkhela, grape sweets, gift boxes | 6 to 7 products of one maker, a site of 2023, no stock and no brand field, one price 0, ... |
| kunti.ge | Sports nutrition (protein, creatine, amino acids, vitamins, fat ... | Not worth it: the shop looks abandoned. |
| livo.ge | Property adverts only, no goods | Not to be read: only property adverts (sale and rent of flats, houses, land), no goods. |
| luni.ge | Costume and silver jewellery, few bags and watches | But nothing shows that the shop is alive: the home page still says 'our online shop ... |
| magniti.ge | None (company site of a retail and food holding) | Nothing to read: a site about the company with news, structure and contacts, no goods and ... |
| maleo.ge | Parcel forwarding from China, USA, Turkey, Europe | No goods of its own: a service that carries parcels from shops abroad. |
| medical-house.ge | Medical furniture, devices, surgical instruments, orthopedic goods, ... | medical-house.ge/wp-json/wc/store/v1/products?per_page=100 answers with all 69 products ... |
| megahand.ge | Used and outlet clothes in shops, not online | The home page shows about ten example pieces with a discount (for example 47 GEL, was ... |
| metrix.ge | Services: repair of flats, interior design, furniture to order, ... | Nothing to read: the sitemap has 86 blog and 33 craftsman addresses and no products; ... |
| myadvert.ge | NOT classifieds: a print shop in Batumi. T-shirts, hoodies, mugs, ... | it is a print shop that makes goods to order, and its prices are not for one comparable ... |
| nazilbe.ge | Supermarkets in Batumi and Kobuleti, open 24 hours | No goods and no prices on the site. |
| ozon.ge | None | Nothing to read: a page about the ozone layer with Home, About, Gallery and Contact. |
| parthouse.ge | Car parts, sold in the shop and by phone | Nothing worth reading. parthouse.ge/catalog lists 4 makes (BMW, Toyota, Ford, Chevrolet), ... |
| premix.ge | none yet | The home page says only 'coming soon'. |
| repharma.ge | medicines, vitamins, cosmetics, aesthetic medicine (fillers), medical ... | NOTHING IS ON SALE NOW: the shop's own list 'only in stock', repharma.ge/catalog?stock=1, ... |
| rkiniskari.ge | Metal doors and gates made to order, articles about prices | The Store API answers, but all 23 products are English demo goods of the theme in USD ... |
| run.ge | Sneakers and shoes with the names Nike, adidas, New Balance, On, ... | technically open, but the goods are very probably not original, and their prices would ... |
| sachukari.ge | gift ideas from other shops: souvenirs, jewellery, ceramics, leather, ... | Technically easy, but it is a gift guide and not a shop: every card links to another ... |
| saguleti.ge | Georgian farm food: cheese, matsoni, butter, sausage, churchkhela, ... | 23 of 24 products are out of stock, so there is nothing to compare or buy. |
| sharm.ge | None on sale. Sharm Trading distributes brands (Unilever, Henkel, ... | Nothing to read: no shop, no prices. |
| shenimarket.ge | 8 food supplements and one body cream; the other 10 entries are ... | reading is allowed, but there is nothing to read. |
| skymax.ge | equipment for hotels (locks, minibars, safes, kettles) as a ... | skymax.ge/wp-json/wc/store/v1/products?per_page=100 answers with 1 product, price 0. |
| stepx.ge | REPLICAS of branded sneakers and some clothes (Y3, Golden Goose, ... | The shop itself says that it sells high quality replicas of brands, and the app leaves ... |
| sujoktherapy.ge | No goods: site of a medical practice with courses | Nothing to read: the home page and its menu are about Su Jok therapy, treatment and ... |
| swoop.ge | vouchers and tickets for services, no goods found | No goods: all menu categories are services (cinema, theatre, hotels, entertainment, food, ... |
| technospace.ge | laptop screens, batteries, chargers, parts, security cameras | Opened again now: the page begins with a Russian advert text for an online casino and a ... |
| tegeta.ge | No goods on this host. The shop of the group sells tyres, oils, ... | Nothing to read: the site shows the holding, its companies, branches and investors. |
| tgl.ge | Company page: Nike, Adidas, Puma, Under Armour, Reebok, Asics, ... | The home page only forwards to ... |
| topshop.ge | Computer accessories, peripherals, cables, batteries, discs, phone ... | the shop is dead: the same address with &stock_status[]=instock returned 0 products ... |
| vazna.ge | hunting and collectors' guns, pistols, knives, one optic sight | Reading is not forbidden (robots.txt forbids only /wp-admin/, no terms link found), but ... |
| vertisoli.ge | Blinds made to measure: roller, zebra, vertical, horizontal, roman, ... | the price is for 1 SQUARE METRE of a blind made to measure (the shop's own filter says ... |
| watches.ge | Swiss watches: Tissot, Wenger, Calvin Klein, Swatch, Doxa | That the prices are dead is a judgement, not proof: the Tissot numbers are of an old form ... |
| westore.ge | none, a service for online sellers | The site offers storage, packing and delivery for other shops; ... |
| willmart.ge | Supermarket chain in Batumi; on the site only own cakes, bread, ... | Not worth a reader: all 30 are dishes, bread and cakes of the own kitchen, all 30 have ... |
| zeniti.ge | Perfume with the names of well-known and niche brands | All 200 products read are 'on sale' at about half price and all in stock, and the prices ... |
| zentra.ge | none (software and web projects) | Nothing to read: no goods and no prices. |
| zere.ge | Articles about foreign online shops; skin and hair care is sold at ... | The home page and /shophere/ ("collection", 8 pages) show no prices. |

## Closed (72)

| Host | What it sells | Why |
|---|---|---|
| 3dsalespot.ge | Not seen | No robots.txt could be asked: the name does not exist in DNS (ENOTFOUND), also with www. |
| akstore.ge | vapes, tobacco, cigars, hookah accessories, drinks (from the task, ... | robots.txt is the standard Shopify file. The home page redirects to /password ('Opening ... |
| amazonshop.ge | Was expected: home appliances, garden furniture | Could not be read, the host does not exist in DNS (ENOTFOUND), also with www. |
| anna.ge | none | robots.txt 404. |
| artshop.ge | none | https has a certificate for another name. http shows only "the domain artshop.ge is ... |
| auctioni.ge | none now (was a shop and art auction) | robots.txt does not exist (404). No terms. |
| autocare.ge | not seen | Not read: the server does not answer. |
| baba.ge | household goods (from the title in the earlier search) | robots.txt and the home page both answer 402 'Payment required, DEPLOYMENT_DISABLED': the ... |
| babymall.ge | none | robots.txt 404 over http; https has a certificate of another name. |
| batumi.megahand.ge | unknown (guess in the task: second-hand clothes) | robots.txt could not be read: the security certificate of the site has expired, and ... |
| besport.ge | unknown | No robots.txt: the name does not exist in DNS. |
| bloomflora.ge | unknown, flowers from the name | not reached |
| buymart.ge | General shop: office furniture, home goods (earlier) | robots.txt and home page both lead to 'Account Suspended' of the hosting company. |
| carpologyshop.ge | Fishing goods, see carp.ge | https://carpologyshop.ge/robots.txt answers 301 to https://carp.ge/robots.txt. Not ... |
| chantashop.ge | women's bags, also replicas (from the task, not seen) | Not readable: robots.txt gave no answer. |
| cielparfum.ge | Perfume and cosmetics, from the name | robots.txt could not be read: error 523 (the server behind Cloudflare is not reachable), ... |
| disks.ge | none | none |
| elitmobi.ge | Not seen (said to be used iPhones and Samsung phones) | robots.txt forbids only /admin and /account, sitemap https://elitmobi.ge/sitemap.xml. ... |
| elk.ge | Home appliances (by the list given) | robots.txt could not be read: 522 (the server of the shop does not answer Cloudflare), ... |
| fasebi.ge | Unknown, perhaps a price comparison by name | No answer: the name could not be resolved, twice (EAI_AGAIN, a DNS fault). |
| gardenashop.b2c.ge | unknown (by its name Gardena garden tools) | No robots.txt could be read. |
| geofit.ge | unknown | none, the host does not exist |
| georgiacom.ge | not seen (the list says pet and fish food) | robots.txt could not be read: no connection. |
| glassesgallery.ge | Sunglasses, glasses (from the search result) | robots.txt not readable: error 525 twice, some minutes apart (the connection between ... |
| goat.ge | unknown, the shop has not opened (GOAT Store) | robots.txt allows reading, but every visitor is sent to /password: 'coming soon', the ... |
| goshop.ge | Not seen | No robots.txt could be asked: the name does not exist in DNS (ENOTFOUND), also with www. |
| hardware.ge | unknown | robots.txt not reachable, so nothing else was asked |
| healtystore.ge | none | The name does not exist in DNS, with and without www (ENOTFOUND), 2026-12-04. |
| homemade.ge | Furniture (as told, not seen) | Not readable: the name does not resolve. |
| icarparts.ge | Car parts, judged by name only | No answer: the name does not exist in DNS (ENOTFOUND), with and without www. |
| imart.geopay.ge | Not seen (furniture according to the search result) | robots.txt gives imart.ge as the real host (Host and Sitemap lines). |
| instrumentebi.ge | Hand and power tools (by the list given) | robots.txt could not be read. |
| kutaisi.megahand.ge | second-hand clothes, wholesale, Kutaisi (from the search title only) | robots.txt could not be read: http leads to https, and the https certificate has expired. ... |
| lamoda.ge | none | Not readable, the name has no address in DNS (with and without www) on 2026-12-04. |
| magistyle.ge | unknown | https has a certificate for another name. robots.txt over http allows everything and ... |
| marketi.ge | none | https: the certificate is of another name. http://marketi.ge/robots.txt = 404, the home ... |
| marketplace.ge | none | Not readable, the name has no address in DNS (with and without www) on 2026-12-04. |
| mastrershop.ge | Not seen | No robots.txt could be asked: the name does not exist in DNS (ENOTFOUND), also with www. |
| mistore.ge | None of its own any more | No robots.txt (404). |
| moffice.ge | none seen | robots.txt holds only strange folders with their own sitemaps (what-can-bwqmw, ... |
| moli.ge | Not known | robots.txt not reached: answer 521, 'Web server is down'. |
| motosystems.ge | Tyres, motorcycle and car goods (from the task, not seen) | robots.txt could not be read: https://motosystems.ge/robots.txt redirects to itself ... |
| musikis-saxli.ge | Musical instruments, studio, DJ, sound and light equipment, cables, ... | robots.txt and a category page both answer 302 to https://musichouse.ge/ now. Earlier the ... |
| myway.ge | unknown | robots.txt could not be read. |
| nuovo.ge | unknown | robots.txt: all allowed, three sitemaps named. |
| odo.ge | Perfume according to the list; not seen | robots.txt itself answers 503 with a 'Website under maintenance' page, so nothing more ... |
| outlet.ge | None | No robots.txt (404 over http). The https certificate belongs to another name. |
| penti.ge | underwear, socks, pajamas, swimwear (from the task, not seen) | Not readable: the name does not resolve. |
| presta.ge | furniture from the maker (from the search result only) | not reached |
| pricer.ge | none | not reached |
| saburavi.ge | Tyres, judged by name only | robots.txt not reached: the connection timed out, with and without www. |
| sectori.ge | none of its own any more | Every address redirects (301) to https://thermocenter.ge, already robots.txt. |
| shop24.ge | none | robots.txt: 404, so no rules. |
| shopmarket.ge | none | robots.txt 404 over http; https has a certificate of another name. |
| sold.ge | none now | The https certificate belongs to another name. Over http robots.txt gives 404. |
| sparonline.ge | No goods. SPAR groceries is only a guess from the name | robots.txt 404. No terms. |
| sporthouse.ge | unknown | No robots.txt: the name does not exist in DNS. |
| sporti.ge | none | http robots.txt is 404. https has a certificate of another name. |
| sportmarket.ge | none | No robots.txt to read: https has a certificate of another name, and http sends every ... |
| sunrisefood.ge | none | https answers with a self-signed certificate; over http robots.txt gives 404. |
| teknika.ge | not seen | Not read: no address found for the name. |
| theordinary.ge | The Ordinary skincare (from the search title) | could not be read |
| tires.ge | None | https has a certificate for another name; over http robots.txt answers 404. |
| toyz.ge | toys by its name, nothing seen | robots.txt (Cloudflare's own): * allowed, Content-Signal search=yes, ai-train=no, ... |
| tvsgeorgia.ge | TVS motorcycles, scooters, helmets | robots.txt could not be read: error 500. |
| unishop.ge | none now | robots.txt: forbidden are /Login, /*/sort/*, /*/range/*, /*/sub/*, /*/var/*, /*/search/*, ... |
| vega.ge | home and kitchen goods or furniture (guess from the name) | robots.txt does not exist: every address goes (301) to a page on Instagram, ... |
| vendoo.ge | None | Even robots.txt answers 301 to https://www.mymarket.ge, which is on the list of sites ... |
| vitra.ge | none | https fails (TLS error). http://vitra.ge/robots.txt is of a parking service: * Disallow: ... |
| western.ge | air guns, gas pistols, hunting shotguns and their cartridges (each ... | robots.txt: only wc-logs, uploads, add-to-cart and /wp-admin/ are forbidden. No terms ... |
| zhome.ge | none | The name does not exist in DNS, with and without www (ENOTFOUND), 2026-12-04. |
| zoovitamin.ge | Pet food and vitamins according to the list; not seen | robots.txt answers from Cloudflare: * allowed except /admins/ /cgi-bin/ /css/ /fonts/ ... |
