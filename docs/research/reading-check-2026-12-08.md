# Reading check, 2026-12-08

A read-only look at why Data today showed only 44.5% of goods seen in the last 2 days (98% on 2026-12-07). Nothing was changed. Fixes are planned for 0.13.

## Summary

Reading has not slowed down and nothing is stuck. The 44.5% is mostly a measuring problem: almost all ~272k goods were first read in one burst on the night of 12-05/06, and large sites are meant to be read again only every 6 days (`ShopRow.EveryDays`, `ShopSites.cs:161`; `ShopPlan.LongestRound = 6`, `ShopPlan.cs:58`). The 98% on 12-07 was written at the 0.10 start, while that burst was still under 48 hours old. The failing sites have failed since their first run on 12-05 (0.9); only denim.ge (site changed) and dressup (HTTP 403) are new.

- `seenIn2DaysPct`: `DataEndpoints.cs:28-31`, window `SourceEndpoints.SeenRecently` (`SourceEndpoints.cs:244`); also feeds `source_days.seen_2d` (`SourceDays.cs:51,58`).
- Rounds: 62 sites (~135k goods) every 6 days, 70 sites (~50k) every 3 days, 68 sites (~19k) daily. Next read day by goods: 12-09 102k, 12-11 98k, 12-12 22k, 12-13 20k, 12-14 18k.
- Shop pages read per day: 12-05 3,959, 12-06 2,065, 12-07 1,394, 12-08 2,107. Enabled sites may read 9,388 pages a day.
- Some round estimates exceed 6 days (yarmarka 34, bookland 50, acoustic 134, ee.ge 1909): they count lists whose page count is unknown.

**Fix:** measure freshness against each site's own round (seen within its round length plus one day), or use 7 days ("a price is current for 7 days", `ShopPlan.cs:57-58`); change the labels with it.

## Failing sites, by goods affected

| # | Site | Goods | Cause | Whose | Smallest fix |
|---|---|---|---|---|---|
| 1 | dressup | 4,648 stored, going stale | HTTP 403 since 12-08 00:18 | Site refused | Leave stopped; the owner decides |
| 2 | zoommer.ge | ~209 pages listed, 28 goods stored | Category pattern `"/?([a-z0-9-]+-c\d+)"` needs a quote before the name; the home page now links with full addresses | Our row | Pattern like `"(?:https://zoommer\.ge)?/?([a-z0-9-]+-c\d+)"` (`shop-sites.json:45`), with a fixture |
| 3 | gtlpalace.ge | 4,446 (census), 0 stored | Next.js page now holds each product as a separate `"product":{"id":…}` object, no array | Site changed | `JsonGoods.Longest` (`ShopSystemConnector.cs:73-84`) also collects objects after `"product":`, new fixture |
| 4 | itworks.ge | 300 pages listed, 0 stored | Home-page cards `li.ajax-block-product` have no `data-product-id` | Our row | Id from the link: `a.product-name@href =~ /(\d+)$` (links like `/view/computers/7508`) |
| 5 | liloshop.ge | part of 11.5k | Kids and fashion lists never completed (kids page has cards but fails; fashion page has none) | Unclear | Look at the kept pages |
| 6 | handcraft.ge | 153, 0 stored | robots.txt answers `charset=utf8`; `ReadAsStringAsync` (`SiteClient.cs:322`) most likely throws `InvalidOperationException`, not caught by `SendOnceAsync` or `ReadRobotsAsync` (`SiteClient.cs:245`); `PageReader.cs:41` logs only the message | **Our bug** | Read bytes, decode as UTF-8 when the charset is unknown; log the exception |
| 7 | usmobi.ge | 16 of 107 | Laptop and tablet pages have no `div.cat-card` | Our row | Own card selector for those lists, or drop them |
| 8 | denim.ge | 63 | Shop switched prices from USD to GEL; our guard stopped it | Site changed | Remove `"price": null`, `"old": null` and `"gel"` from the row (`shop-sites.json:159`) |
| 9 | ebuy.ge | 25 | robots.txt (Cloudflare rules plus the whole home page) is 116,605 bytes, over our 102,400 limit (`LongestRobots`, `SiteClient.cs:68,236`) | Site, mostly | RFC 9309 §2.5 asks parsers to accept at least 500 KiB: raise the limit |
| 10 | gamatech, bellemaison, megamart, shop.glimtrex | 0 lost | Empty categories (`"items":[],"total":0`, cs-cart `.ty-no-items`) throw "The page has no cards" (`ShopSystemConnector.cs:218`) | Our code too strict | Accept an explicit empty list |

Not looked into: partsclub.ge (robots.txt 503), organika.ge (timeout), asbshop.ge (one list), biblusi (page 18). goodbuild, jaokeni and gorgia are stopped by challenge pages, by design.

## Nothing stuck

No unfinished runs and no open "Update now". 19 lists stop at about 95% of the day's pages because 1/20 is kept for "Update now" until 20:00 (`DailyPages.Reserved`). Failing sites retry hourly, at most 3 failed runs a day (`ShopPlan.cs:60,67`). Sites that refused us stay stopped until the owner resumes them.
