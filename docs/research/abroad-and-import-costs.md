# Abroad sources & landed cost — research (2026-12-02)

Parked for a later phase. Customs/tax numbers are mostly from brokers and guides. **Verify against rs.ge / matsne.gov.ge before coding them.**

## Foreign data sources
- **eBay Browse API**: OAuth client-credentials app token (~2h). 5,000 calls/day default; increase via "Application Growth Check". `filter=deliveryCountry:GE` limits to items that ship to Georgia; the `X-EBAY-C-ENDUSERCTX: contextualLocation=country=GE` header affects shipping estimates (reliability unverified). Sold prices need the Marketplace Insights API (Limited Release, effectively unavailable).
  - https://developer.ebay.com/develop/api/buy/api_call_limits
  - https://www.developer.ebay.com/api-docs/buy/ref-buy-browse-filters.html
- **Amazon**: PA-API 5 reportedly replaced by the Creators API (May 2026, unverified); needs an approved Associates account with qualifying sales.
- **AliExpress**: official affiliate API (portals.aliexpress.com). **Temu**: no public API.
- **Copart / IAAI**: no official public API; paid third-party feeds exist (licensing unverified). BidFax / stat.vin show past auction results by VIN.
- **mobile.de**: Search API restricted to dealer contracts. **AutoScout24**: no public search API (unverified).
- **Georgia car imports 2025**: ~$3.87B, ~212k vehicles, about 2/3 re-exported. Main origins: USA, Japan, Germany.

## Parcels into Georgia
| Forwarder | US | China | Turkey |
|---|---|---|---|
| USA2Georgia | $9.95/kg (from 20 Mar 2026) | $12 air / $5.5 land | $4 |
| Camex | $8.35–8.95 | $11.25 air / $4.95 land | $2.2 |
| Onex | 27 GEL | 35 GEL | — |

Sources: https://camex.ge/?module=tariffs&lang=en, https://bebgur.com/content/articles/georgia-post-parcels/

Customs: duty-free ≤ 300 GEL and ≤ 30 kg per parcel (whether there's also a monthly limit is disputed); above that 18% VAT + 0/5/12% duty + 20 GEL processing (≤ 3,000 GEL). VAT base (full value vs excess) unverified. Goods for resale don't qualify for the personal allowance.

## Cars (US → Poti)
- Shipping, shared container: ~$1,100–2,500 (from ~$750 advertised; ~$3,300 solo).
- **Excise since 2 Apr 2026 (Law N1477):** ≤ 6 yrs 1.5 GEL/cm³; > 6 yrs 4.5 GEL/cm³; RHD ×3; LHD hybrid ≤ 6 yrs 0.6 GEL/cm³; LHD EV 0; RHD EV ~3,000 GEL flat; > 30 yrs 1.0 GEL/cm³. Age = declaration year − model year. The planned ban on cars older than 6 years was repealed on 12 Mar 2026.
  - https://kreston.ge/en/finansuri-blogi/blogi/2026-wlis-martisa-da-aprilis-cvlilebebi/
- Import duty and VAT: **sources conflict, unverified** (eBroker: HS 8703 VAT-exempt under Tax Code Art. 173; others apply 18%).
- Customs clearance 150 GEL; total fixed fees ~270–480 GEL.

## Exchange rates
`https://nbg.gov.ge/gw/api/ct/monetarypolicy/currencies/en/json/` returns `[{date, currencies:[{code, quantity, rate, diff, date, validFromDate}]}]`. Divide `rate` by `quantity`. The `?currencies=` filter returned `[]`; use the unfiltered call. Undocumented; BOG/TBC have documented wrappers.
