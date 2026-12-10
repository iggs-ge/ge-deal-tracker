# UI audit of 0.11: the "before" for 0.12

> Written on 2026-12-08. This is the baseline that version 0.12 ("easier and more intuitive, with dashboards") is measured against.
> **Method: degraded, single context.** The design checks of the skills "impeccable" (critique and audit) and "web-design-guidelines" were done by one reviewer. The impeccable launcher and its detector are not installed in the skill folder, and no second reviewer could be started, so there is no automatic detector scan. Instead an in-page check ran on every screenshot: contrast of each text against its background, controls without a label, buttons and links without a name, targets smaller than 24 px, horizontal overflow, words and page height.
> **Data:** the web mock (`npx vite --mode mock`, port 5176), with made-up data. Real numbers come from one GET to the running app (`/api/status`, port 5080): about 272,000 shop prices, 970 second-hand ads, 5 days of history, 6 second-hand sites stopped. The running app was not touched.

## 1. What was looked at

- **41 screens**, each in dark and light, at 1280 and 390 px wide, with reduced motion on: 164 full-page screenshots. Pages taller than 9,000 px (Settings, Sites) were shot as the first screen only.
- First screens on a phone, the empty, early and error states of the mock, and screenshots of each task below.
- Code: `web/src/App.tsx` (routes and menu), `index.css` (tokens), `ShopHistory.tsx` (the price chart), the i18n file (about 2,900 strings), and a grep for the anti-patterns of the Web Interface Guidelines.

**Screenshots** are in `%USERPROFILE%\ge-deal-tools\ui012\audit-before\` (not in OneDrive). Names:

| Name | What |
|---|---|
| `<screen>-<dark|light>-<1280|390>.png` | Full page of one screen. Screens: home, shops, search-iphone, kind-milk, offers, new-year, product, add-price, second-hand, sh-product-phones, categories, category-phones, listings, listing, check, market, market-group, my-list, new-finds, flips, resell-ideas, resell-budget, resell-usa, resell-when, niches, niche, brief, save-page, settings, settings-want, settings-watch, settings-watch-edit, settings-alerts, settings-sites, settings-sites-add, settings-unsorted, settings-markets (What to look for in the USA), settings-import, settings-money, settings-data, unknown |
| `first-<screen>-<theme>-<width>.png` | The first screen only, as seen before any scroll |
| `first-empty-*`, `first-early-*`, `first-error-*` | The mock scenarios "empty", "early" and "error" |
| `task<N>-*.png` | The end of each task in section 4 |
| `facts.json` | The in-page measures of all 164 screenshots |

## 2. Scores

### 2.1 Design review (Nielsen, 0 to 4)

| # | Heuristic | Score | Key issue (finding that earns the next point) |
|---|---|---|---|
| 1 | Visibility of system status | 3 | Every price shows its age, Update now says what it does. But nothing shows how prices moved: no change at a glance (F1, F4) |
| 2 | Match with the real world | 2 | Plain words, but many app words to learn: kind, niche, careful, left over, not sorted, title and site disagree; product names like "Laptops, Ekrani" (F7, F6) |
| 3 | User control and freedom | 3 | Undo after sales and plans, Cancel in every dialog |
| 4 | Consistency and standards | 2 | Five words for "keep an eye on it"; two pages called "Prices"; the title changes inside one tab bar (F6) |
| 5 | Error prevention | 3 | Confirmations on deletes, "Check it first" before a doubtful difference |
| 6 | Recognition rather than recall | 2 | Money tools hidden under Shops, data health hidden behind a select, the search words are not carried into Check a price (F2, F3, F8) |
| 7 | Flexibility and efficiency | 2 | Filters live in the address, which is good; but no overview, no shortcuts, the budget answer sits under a 10-field form on a phone (F1, F9) |
| 8 | Aesthetic and minimalist design | 2 | Home 1,231 words; Sites 2,536 words and 10,260 px; seven equal buttons on a product (F5, F10, F4) |
| 9 | Help users recover from errors | 3 | Errors say what to do ("Try again"); but Check a price refuses a model it has not seen (F3) |
| 10 | Help and documentation | 3 | Short help lines next to almost every field; sometimes too much (F11) |
| | **Total** | **25/40** | **Acceptable**: the honest base is solid, finding and seeing changes is weak |

**Cognitive load:** 5 of 8 checks fail (single focus, chunking, minimal choices, working memory, progressive disclosure). Decision points with more than 4 equal options: the menu of Buy to resell (7 tabs), the product page buttons (7), the budget form (10 fields), the tell-me-when dialog (4 conditions plus 3 selects).

### 2.2 Technical audit (0 to 4)

| # | Dimension | Score | Key finding |
|---|---|---|---|
| 1 | Accessibility | 3 | No text below 4.5:1 on any of the 164 shots; every control has a label; skip link, a global focus ring, focus moves to the new page. Small targets on phones (F14) |
| 2 | Performance | 3 | Charts are loaded lazily. The main script of the last build is about 947 KB (`web/dist`, date of that build not checked): all pages in one chunk (F17) |
| 3 | Theming | 4 | All colours are `light-dark()` tokens in `index.css`; five chart colours checked for colour blindness; `color-scheme` and `theme-color` set |
| 4 | Responsive | 3 | No sideways scroll at 390 px on any screen; the phone has a bottom menu. Long pages (Sites 18,055 px on a phone), the health table scrolls sideways even at 1280 |
| 5 | Implementation integrity | 3 | One coherent Apple-like system, used the same everywhere. Grep: no `transition-all`, no `autoFocus`, no clickable `div`, 28 uses of tabular numbers, `…` used, one `outline-none` on an input inside a wrapper that shows the focus |
| | **Total** | **16/20** | **Good** |

**Design specificity:** the look is a clean, neutral Apple-like system (system font, grey cards, one blue). It fits a personal tool and is consistent, but it could belong to any app: nothing on screen is about prices moving. The product's real asset, the price history, appears as one chart at the middle of a product page and as small lines on My list. 0.12 should make movement the visual centre.

## 3. Findings

Levels: **blocks** = a task cannot be done; **hurts** = it can be done, with real difficulty; **nice** = polish.

| ID | Level | Screen | Problem | Evidence | Fix for 0.12 |
|---|---|---|---|---|---|
| F1 | blocks | Whole app | There is no overview of price changes: no "what moved since yesterday", no biggest drops and rises, no index per kind. Tasks 1 and 4 fail. Money brief and New finds cover only my list, my purchases and new chances. | `task1-brief-light-1280.png`, `task1-newfinds-light-1280.png`, `resell-when-light-1280.png` (the only "kind over time" screen is Geostat by month over 16 years) | A **Dashboards** entry in the main menu with the six dashboards the owner asked for; "Market movers" with a period (1, 7, 30 days) and a kind |
| F2 | hurts | Shops, Buy to resell | The money part of the app (budget, ideas, niches, from the USA, my purchases, costs) is a grey button on Shops, then a bar of 7 tabs. My purchases lives at `/flips`, outside `/resell`. Second-hand has its own "My purchases" button. | `shops-dark-1280.png` (button at top right), `resell-budget-light-1280.png` | Own menu entry ("Resell" or "Money"); "My money" dashboard as its first screen; at most 4 tabs, the rest in a "More" list; old addresses lead to the new place |
| F3 | blocks | Second-hand, Check a price | A used iPhone 13 cannot be checked: the Model field accepts only models seen in listings ("Choose one from the list"; the mock knows only iPhone 14 Pro). The words "iPhone 13" typed in the search are not carried into the form; the user types them again. | `task2-search-light-1280.png`, `task2-check-light-1280.png`, `task2-answer-light-1280.png` | Allow a free model with "we know no listing of this model, so the answer is weaker"; fill Brand and Model from the search words; also look in shops for used ones of the same model |
| F4 | hurts | Product page | The price history is the third block, below Where and In the USA (about 1.5 screens at 1280). The chart shows all days since the first price, with no choice of period, no change in ₾ or %, no lowest and highest, and the age of each shop's price only in the table. Seven actions of equal weight above it. | `product-light-1280.png`, `task3-chart-light-1280.png`, `first-product-light-390.png` | Put "Price over time" right under the price: period 7, 30, 90 days, all; per shop the change in ₾ and %, lowest, highest, last seen; one main action (Track), the rest in "More" |
| F5 | hurts | Home | 1,231 words, 4,651 px at 1280 and 7,044 px at 390. Six lists of the same row shape; no number at a glance. In the real app the Money brief and Data today blocks are off at first (guide, section 4.1), so the first screen shows only the search and My list. | `home-dark-1280.png`, `first-home-light-390.png` | Home starts with 3 to 4 stat tiles (prices moved today, my list cheaper, money tied up and result, data fresh) that open the dashboards; lists after that, shorter |
| F6 | hurts | Many | One idea, many words: Track, Track this price, Watch this (second-hand), Tell me when, Tell me when it is cheap, Save this search, Follow (niches). Two different pages are both titled "Prices" (search results and the second-hand market). The title changes inside one tab bar: "Buy to resell", "Spend my budget", "My plans and purchases", "When to buy". | `search-iphone-dark-1280.png`, `market-dark-1280.png`, `resell-budget-light-1280.png`, `task7-purchases-dark-1280.png` | One verb for following a price ("Track"), one for a message ("Tell me"); unique page titles; the tab bar keeps one title |
| F7 | hurts | Search suggestions, product names | Shop products are named "Kind, Brand" ("Laptops, Ekrani"), so two different products carry one name: the suggestions show "Laptops, Ekrani 699 ₾" and "Laptops, Ekrani 88,353 ₾". The model is only in the Georgian "Title on the site". | `task6-look-light-1280.png` (product 77), suggestions in task 6 | Name = brand + model + size when known ("Ekrani Book 15, 16/512"); kind as a small label |
| F8 | hurts | Settings, Data and Sites | "Is my data fresh?" lives under Settings. Data today is a paragraph of numbers; the health of each site is behind "Show: Data health" on Sites; that table has 9 columns and scrolls sideways at 1280. Freshness is never drawn. | `settings-data-light-1280.png`, `task8-health-dark-1280.png` | "Data health" dashboard: fresh share per source and market as bars, sources with errors first, one action each; Settings keeps the switches |
| F9 | hurts | Spend my budget (phone) | Ten fields (money, sell by, kinds, pieces, share per kind, share per shop, sell on, risk, large things, USA) come before the answer; on a phone the answer starts about four screens down. | `first-budget-light-390.png`, `resell-budget-light-1280.png` | Answer first with the choices as a one-line summary ("2,000 ₾ · 60 days · Careful · Change"); the form opens on demand |
| F10 | hurts | Settings, Sites | 10,260 px at 1280 and 18,055 px at 390, 2,536 words, 103 links below 24 px. Each site is a card of rules, links and three buttons. | `settings-sites-dark-1280.png`, `first-sites-light-390.png` | Group by "Needs you", "Errors", "All good" with counts; collapse the good ones; filter first |
| F11 | hurts | Settings, Markets, USA | Switching the USA on opens a dialog of seven paragraphs before the button. Each US source card is about 15 lines. | `task10-switch-light-1280.png`, `task10-key-light-1280.png` | Three short lines and "More about keys"; the long text on the sources page |
| F12 | nice | Search results | Saving a search and being told about it are two separate acts with two dialogs; a saved search sends nothing. | `task9-save-light-1280.png`, `task9-tell-light-1280.png` | One "Save and tell me" dialog with the condition inside |
| F13 | nice | Sidebar | Every page shows technical facts in the sidebar (listings collected, prices in shops, the list of sites not read, the dollar rate). In the real app the "Not being read" list names six sites. | `settings-dark-1280.png` | Replace with one "Data: fresh / needs you" line that opens Data health |
| F14 | nice | Phone | Inline links are 20 px tall in rows (See all, Open at the shop); the chips of Categories are 23 px ("Cars 29×23"). Most pass by spacing; the chips do not. | `facts.json` (`small` per screen), `categories-light-390.png` | At least 24 px, 44 px for chips and main actions on a phone |
| F15 | nice | Data, Add purchase | Date fields follow the browser's US order ("11/08/2026") while the app writes "8 Dec 2026" everywhere else. | `settings-data-light-1280.png` | Day pickers or a written date next to the field |
| F16 | nice | Save a page | The page shows the full extension folder from the server; in the real app that path holds the Windows user name, which then appears in any screenshot. | `web/src/pages/SavePage.tsx:22`; real `/api/status` returns the full path | Show "the folder `extension` of the project" and a Copy button |
| F17 | nice | Build | The main script of the last build is about 947 KB; only the two chart components are split off. Six dashboards will add chart code. | `web/dist/assets/index-*.js` | Load the dashboards and the money pages as their own chunks; no new chart package (Recharts is there) |
| F18 | nice | Cost of a US price | The weight select cuts its text ("Our guess for the kind: 2.5 kg, 45 × 32 × 9 cm (estimate)"). | `task6-cost-light-1280.png` | Show the guess under the field, keep the select short |
| F19 | hurts | Shops search, empty result | For "iphone 13" the block "Who sells such things" (12 sellers, four "This link does not work" buttons) stands above "Nothing found"; on a phone the empty result is below the fold. | `search-iphone-dark-1280.png` | Result first ("No shop price for this"), then "Look in second-hand", then the sellers, folded |
| F20 | nice | Shops, Offers now | Two links side by side: "See all" and "All prices". | `shops-dark-1280.png` | One link |

**States.** Empty (`first-empty-home-light-1280.png`): clear, with "Track something" and kinds. Early (`first-early-product-light-1280.png`): "It was already reduced when we began on 8 December" and "Too early to say" are shown. Error: about 2 s of empty grey cards, then "This could not be loaded. The database does not answer. Try again" (`first-error-home-light-1280.png` is taken during those 2 s, `first-error-home-12s-light-1280.png` after them).

**Speed felt.** In the mock each screen was ready (network quiet) in 1.2 to 2.9 s, in dev mode; that says little about the built app. The real Data health and search are not timed here.

## 4. Tasks as the owner

Counted from Home at 1280 px: each click, chosen option and typed field is one step; scrolling and reading are not counted. Done = the question is answered on screen.

| # | Task | Path in 0.11 | Steps | Done | Stuck at |
|---|---|---|---|---|---|
| 1 | What changed in prices since yesterday | Home, scroll to the Money brief block, "Open the brief" (or the bell, New finds) | 1 | No | No market-wide list of price changes exists. The brief tells only about my list, my purchases, new chances and niches; in the real app its Home block is off at first |
| 2 | Find a used iPhone 13 and say if the price is good | Second-hand, type "iPhone 13" in its search, "We know no listing like this", Check a price, Brand (type and choose), Model (typed), Condition, price, Check a price | 10 | No | Model must be chosen from models seen in listings; "iPhone 13" is refused. The search words are not carried over. Real data: only gancxadebebi.ge is read |
| 3 | How has the price of one product changed this month across shops | Home search, type, choose the product, scroll past Where and In the USA to Price history, "Show as table" for the numbers | 3 | Partly | No month choice (all days since the first price), no change in ₾ or %, no lowest or highest; the numbers must be read off the chart or its table |
| 4 | Which kinds got cheaper this week | Shops, Buy to resell, When to buy (Geostat months over 16 years); or Second-hand, Prices (second-hand groups, 30 days) | 3 | No | No index per kind over time; nothing about this week |
| 5 | I have 2,000 lari: what should I buy | Shops, Buy to resell, Budget (2,000 ₾ is the default) | 3 | Yes | Found only through a grey button on Shops. On a phone the answer is below a form of 10 fields |
| 6 | Is it cheaper to bring this laptop from the USA | Home search, choose the laptop; "In the USA" says "Not looked for"; Look in the USA answers "read within the calls of the day". Then Cost of a US price, type a US price found in another tab, Count: landed 2,620 ₾ part by part against 1,799 ₾ here | 5 | Yes, with a price found by hand | No answer at once from US sources: it waits for the next read (and for keys and eBay's approval). Two products share the name "Laptops, Ekrani" |
| 7 | How much money do I have in goods and what did I earn | Shops, Buy to resell, My purchases: "Result +1,729 ₾", "Money in unsold items 19,063 ₾" | 3 | Yes | Hard to find (under Shops). No chart over time; the budget is not set against what is held |
| 8 | Is my data fresh, and which site is broken | Settings, Data ("43% seen in the last 2 days", "1 has an error"), the link "1 has an error" opens Data health filtered | 3 | Yes | Under Settings; freshness is a sentence; the health table scrolls sideways at 1280 |
| 9 | Save a search and get told when the price drops | Shops search, type "tv", Save this search, Save; Tell me when it is cheap, Track it ("at each new lowest price" is preselected) | 5 | Yes | Two acts in two dialogs; the saved search itself tells nothing. Telegram not connected, so messages stay in the app |
| 10 | Switch on the USA market and add a key | Settings, the USA switch, "Switch the USA on" in a dialog of 7 paragraphs, Sources of the USA and their keys, Best Buy "They allow it", type the key, Save and try the key ("Your key worked just now") | 7 | Yes | Long texts; nothing is read until "What to look for in the USA" has lines |
| | **Total** | | **43** | **5 yes, 1 partly, 4 no** | |

Task screenshots: `task1-*`, `task2-*`, `task3-chart-*`, `task6-*`, `task7-purchases-*`, `task8-health-*`, `task9-*`, `task10-*` in the screenshot folder.

## 5. What works and must stay

- **Honesty is built in.** Every price shows its age ("seen today at 06:10"); "Too early to say" with the day; the chart draws a gap where nobody looked and a dot for a price seen once; every chart has "Show as table"; the landed cost lists all 9 parts with "official", "forwarder", "estimate" or "yours".
- **My list cards** are already a small dashboard: price, change in ₾ and % since the first price, a step line, lowest and highest with their days (`first-mylist-dark-390.png`). Dashboard 1 should grow from this pattern.
- **The base is accessible.** No text under 4.5:1 in dark or light on 41 screens; all controls labelled; skip link; global focus ring; focus moves to the new page; no sideways scroll at 390 px; the price chart is reachable by keyboard (Recharts accessibility layer, `role="application"`); a global reduced-motion rule; colours are tokens for both themes.
- **Errors and empty states** say what to do next.

## 6. Baseline numbers for 0.12

| Measure | 0.11 |
|---|---|
| Main menu entries | 5 (Home, Shops, Second-hand, My list, Settings); no dashboard; Buy to resell not in the menu |
| Tasks done of 10 | 5 (plus 1 partly) |
| Steps for the 10 tasks | 43 |
| Home | 1,231 words; 4,651 px at 1280, 7,044 px at 390 |
| Product page: price history starts at | about 1,200 px from the top at 1280 |
| Sites page | 2,536 words; 10,260 px at 1280, 18,055 px at 390 |
| Buy to resell tabs | 7 |
| Text under 4.5:1 | 0 of all screens |
| Controls without a label | 0 |
| Sideways scroll at 390 px | 0 screens |
| Charts in the app | Product price history, second-hand price lines, When to buy bars, My list step lines, Compare |
| Main script of the last build | about 947 KB |

0.12 is better when: the 10 tasks need fewer steps and at least 9 are done; tasks 1, 3 and 4 are answered on a dashboard in at most 2 steps from Home; Home and the product page show change at a glance; and none of the measures of accessibility above gets worse.
