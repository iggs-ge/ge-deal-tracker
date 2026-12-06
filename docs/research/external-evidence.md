# External evidence: official sources (2026-12-03)

Country is Georgia, not the US state. At most 4 requests per source (Geostat later 7 more), no forms, logins or captchas, stop after a refusal. No record with a person's name was requested. "(unverified)" = not seen directly.

## What the app reads by itself

| Source | Result |
|---|---|
| **Price index for homes (Geostat)** | **Built.** Details below |
| **US vehicle data (NHTSA vPIC)** | **Built.** `GET https://vpic.nhtsa.dot.gov/api/vehicles/DecodeVinValues/{first 11 characters}*?format=json`. No robots.txt (404) |

How the US vehicle data is used:

- Only the first 11 characters of a VIN are sent. The rest is the serial number of one car and stays in the app.
- Only for cars that matter: bought, entered by the customer, with a deal, or with the advice "buy" or "check first". Each key is asked once and the answer stays in `external_facts`. At most 20 a day.
- Stored: make, model, year, engine, body. The customer can compare them with what the seller says.
- `ErrorCode` 6 ("incomplete VIN") always comes, because we send a part. 0 and 14 are also fine. With any other code, for example 2 (the site changed a character), nothing is taken from the answer, because it can be another car.
- It knows cars built for the US market. For others the answer is empty, and the app must say "nothing found", not "there is a problem".

### Geostat, residential property price index

Seen on 2026-12-03 with 7 plain requests to `www.geostat.ge`, none refused:

- [The page](https://www.geostat.ge/en/modules/categories/698/residential-property-price-index) links four XLSX files, each under its own heading. The links go to `geostat.ge/media/{number}/{name}.xlsx`, and the same path on `www.geostat.ge` gives the file directly. The number changes with a release, the page stays.
- Files "previous quarter = 100" and "same quarter of previous year = 100": one sheet, title in A1, years in row 3 (only above their first quarter), quarters I to IV in row 4, then the rows Total, Flats, Detached houses. Newest: third quarter of 2026. Total: 105.8583 on the year (+5.86%) and 101.5009 on the quarter (+1.5%). A newspaper (Georgia Today) had the same two numbers.
- The [technical manual](https://www.geostat.ge/media/80169/RPPI_Methodology_ENG.html) (2021) says: Tbilisi only, **new dwellings only**, flats and houses, every quarter, and published figures are final.
- The files were dated 23 October 2026, about three weeks after the end of the quarter.
- The app takes the row Total of the first two files. The prices by district are not used.
- **Only one release was seen.** If the headings or the layout change, the reader reports an error and stores nothing.

## Not built, with the reason

| Source | Result | Next step |
|---|---|---|
| US recalls (`api.nhtsa.gov`) | The request for robots.txt answered **403** ("Missing Authentication Token"). By the stop rule nothing more was sent. The gateway may answer every unknown path this way (unverified) | The user decides whether one real request may be tried. Until then the app says "not checked" |
| Statistics database (`pc-axis.geostat.ge`) | No robots.txt; content not looked at | Not needed, the XLSX files are enough |
| State auctions (`eauction.ge`) | Active site with categories for cars, machines and property. The list page had no lots in its HTML; they probably come by script (unverified). Number of lots unknown | Link only |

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
