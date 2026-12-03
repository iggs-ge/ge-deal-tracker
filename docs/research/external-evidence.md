# External evidence: official sources (2026-12-03)

Country is Georgia, not the US state. At most 4 requests per source, no forms, logins or captchas, stop after a refusal. No record with a person's name was requested. "(unverified)" = not seen directly.

## What the app reads by itself

| Source | Result |
|---|---|
| **US vehicle data (NHTSA vPIC)** | **Built.** `GET https://vpic.nhtsa.dot.gov/api/vehicles/DecodeVinValues/{first 11 characters}*?format=json`. No robots.txt (404) |

How it is used:

- Only the first 11 characters of a VIN are sent. The rest is the serial number of one car and stays in the app.
- Only for cars that matter: bought, entered by the customer, with a deal, or with the advice "buy" or "check first". Each key is asked once and the answer stays in `external_facts`. At most 20 a day.
- Stored: make, model, year, engine, body. The customer can compare them with what the seller says.
- `ErrorCode` 6 ("incomplete VIN") always comes, because we send a part. 0 and 14 are also fine. With any other code, for example 2 (the site changed a character), nothing is taken from the answer, because it can be another car.
- It knows cars built for the US market. For others the answer is empty, and the app must say "nothing found", not "there is a problem".

## Not built, with the reason

| Source | Result | Next step |
|---|---|---|
| US recalls (`api.nhtsa.gov`) | The request for robots.txt answered **403** ("Missing Authentication Token"). By the stop rule nothing more was sent. The gateway may answer every unknown path this way (unverified) | The user decides whether one real request may be tried. Until then the app says "not checked" |
| Price index for homes (Geostat) | [The page](https://www.geostat.ge/en/modules/categories/698/residential-property-price-index) is open and robots.txt allows everything. It links four XLSX files (change on the quarter, on the year, against 2020, and prices by district). Their addresses change with each release. The requests were used up by a redirect from `geostat.ge` to `www.geostat.ge`, so **the files were not opened and no reader was written** | Open both files from `www.geostat.ge`, write down the layout, then a reader needs about 3 requests a week |
| Statistics database (`pc-axis.geostat.ge`) | No robots.txt; content not looked at | Could replace the XLSX files (unverified) |
| State auctions (`eauction.ge`) | Active site with categories for cars, machines and property. The list page had no lots in its HTML; they probably come by script (unverified). Number of lots unknown | Link only |

Georgia Today reported for Q3 2026 +1.5% on the quarter and +5.9% on the year. This is a newspaper text and is not stored.

## Links for the checklist (a person opens them)

| What | Link | Seen |
|---|---|---|
| Property register (owner, mortgage, seizure) | https://napr.gov.ge | Opens (National Agency of Public Registry) |
| Map of land plots | https://maps.gov.ge | **An "Access Denied" page for a plain request.** Whether it opens in a normal browser is unverified. Nothing more was sent |
| Geoportal | https://nsdi.gov.ge | Opens, redirects to `/ka` |
| Tbilisi map of the municipality | https://maps.tbilisi.gov.ge | Redirects to `ms.gov.ge/msmap`; content not looked at |
| Customs and taxes | https://www.rs.ge | Opens (Revenue Service) |
| Technical inspection | https://pti.ge | Opens. The site itself says it runs in test mode |
| Traffic fines and police | https://police.ge | **"Access Denied"** for a plain request. Not verified in a browser |
| Videos of fines | https://videos.police.ge | The certificate could not be checked by the reader, nothing was read |
| US VIN decoder | https://vpic.nhtsa.dot.gov/decoder/ | Opens |

None of these is read by the app. Register extracts contain names, so the app never requests or stores them; the customer only ticks the step.

OpenStreetMap was not checked.
