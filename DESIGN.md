---
name: GE Deal Tracker
description: A personal price tracker and resale tool for one person in Georgia. Every price shows where and when it was seen.
colors:
  canvas: "light-dark(#f5f5f7, #000000)"
  surface: "light-dark(#ffffff, #1c1c1e)"
  well: "light-dark(#f2f2f4, #2c2c2e)"
  raised: "light-dark(#ffffff, #48484a)"
  float: "light-dark(#ffffff, #2c2c2e)"
  press: "light-dark(rgb(0 0 0 / 0.08), rgb(255 255 255 / 0.16))"
  press-more: "light-dark(rgb(0 0 0 / 0.14), rgb(255 255 255 / 0.24))"
  ink: "light-dark(#1d1d1f, #f5f5f7)"
  muted: "light-dark(#66666b, #a1a1a6)"
  line: "light-dark(#dededf, #3a3a3c)"
  edge: "light-dark(#86868b, #7c7c82)"
  accent: "#0071e3"
  accent-press: "#0062c4"
  link: "light-dark(#0066cc, #4da3ff)"
  series: "light-dark(#0071e3, #2997ff)"
  series2: "light-dark(#c2570c, #e07a2f)"
  series3: "light-dark(#0f8a5f, #1fa574)"
  series4: "light-dark(#8a3ffc, #a974ff)"
  series5: "light-dark(#b5306f, #e0609a)"
  down: "light-dark(#0071e3, #2997ff)"
  up: "light-dark(#c2570c, #e07a2f)"
  flat: "light-dark(#c7c7cc, #48484a)"
  heat1: "light-dark(#84b9f3, #1757ac)"
  heat2: "light-dark(#519ced, #2370cd)"
  heat3: "light-dark(#257de0, #338ced)"
  heat4: "light-dark(#1b64be, #6aabf1)"
  heat5: "light-dark(#0e3d7e, #b6d5f8)"
  on-heat1: "light-dark(#1d1d1f, #f5f5f7)"
  on-heat2: "light-dark(#1d1d1f, #f5f5f7)"
  on-heat3: "light-dark(#1d1d1f, #1c1c1e)"
  on-heat4: "light-dark(#ffffff, #1c1c1e)"
  on-heat5: "light-dark(#ffffff, #1c1c1e)"
  good: "light-dark(#1b7a3a, #3ddc68)"
  warn: "light-dark(#8f5400, #ffb84d)"
  bad: "light-dark(#c3232b, #ff7a73)"
typography:
  figure:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "2.5rem"
    fontWeight: 600
    lineHeight: 1
  title:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "1.75rem"
    fontWeight: 600
    lineHeight: 1.25
  title-lg:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "2.125rem"
    fontWeight: 600
    lineHeight: 1.25
  stat:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "1.5rem"
    fontWeight: 600
    lineHeight: 1.25
  section:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "1.25rem"
    fontWeight: 600
    lineHeight: 1.3
  card-title:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "1.125rem"
    fontWeight: 600
    lineHeight: 1.35
  body:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "15px"
    fontWeight: 400
    lineHeight: 1.5
  small:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.45
  caption:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "13px"
    fontWeight: 500
    lineHeight: 1.35
  tab:
    fontFamily: "-apple-system, BlinkMacSystemFont, Inter, Segoe UI, sans-serif"
    fontSize: "11px"
    fontWeight: 500
    lineHeight: 1.2
rounded:
  field: "8px"
  tab: "10px"
  box: "12px"
  card: "16px"
  pill: "9999px"
spacing:
  hair: "4px"
  tight: "8px"
  row: "12px"
  card: "20px"
  card-wide: "24px"
  section: "32px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "#ffffff"
    rounded: "{rounded.pill}"
    padding: "6px 16px"
    height: "36px"
  button-primary-hover:
    backgroundColor: "{colors.accent-press}"
  button-secondary:
    backgroundColor: "{colors.press}"
    textColor: "{colors.ink}"
    rounded: "{rounded.pill}"
    padding: "6px 16px"
    height: "36px"
  button-secondary-hover:
    backgroundColor: "{colors.press-more}"
  button-plain:
    textColor: "{colors.link}"
    padding: "6px 8px"
    height: "36px"
  field:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.field}"
    padding: "6px 12px"
    height: "40px"
  card:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.card}"
    padding: "20px"
  tab-bar:
    backgroundColor: "{colors.line}"
    rounded: "{rounded.box}"
    padding: "2px"
  tab-current:
    backgroundColor: "{colors.raised}"
    textColor: "{colors.ink}"
    rounded: "{rounded.tab}"
    padding: "6px 12px"
    fontWeight: 600
  notice:
    backgroundColor: "{colors.well}"
    textColor: "{colors.muted}"
    rounded: "{rounded.box}"
    padding: "12px 16px"
  stat-tile:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    typography: "{typography.stat}"
    rounded: "{rounded.card}"
    padding: "16px 20px"
---

# Design System: GE Deal Tracker

Version 0.12, written on 2026-12-08. It describes the look of the web app in `web/` as it is in 0.11 and adds what 0.12 needs (named type sizes, radius names, chart colours, the dashboard parts). Values come from `web/src/index.css`, `web/src/components/ui.tsx` and `web/src/components/forms.tsx`; new values are marked **(new in 0.12)**. The frontmatter is normative; when code and this file disagree, fix the code or change this file in the same piece of work.

## Overview

**Creative North Star: "The honest price tag"**

A price on a shelf tag says what, how much, and since when. This app is the same tag, kept for every day it was seen. The owner is one person in Georgia who buys now to sell later, checks it daily on a laptop and sometimes on a phone, and is not a designer. He wants to see at a glance what moved, what he holds, and whether he can trust the numbers. So the design is quiet, familiar and dense enough to compare, and it spends its one bold gesture on the number and its age: a large price, a signed change, and next to it, always, where and when it was seen.

The look is the Apple-like system the owner agreed to (CLAUDE.md, "Apple-like UI"): grey canvas, white cards, one blue accent, the system font. 0.12 is a **refinement, not a redesign**. It keeps the incumbent identity, words and colours, and adds structure: a type scale with names, a radius scale, rules for tabs and tiles, and a chart language for the dashboards. The surface is in **Operate** mode: the owner is in a task, so familiar patterns win over expression, and density is allowed where he compares.

Why these choices, for this subject and not by default:
- **System font, no web font.** The app runs only on this PC and must work with no network; titles of goods are often Georgian, and the system stack falls back to the system's Georgian font (which one Windows picks was not checked: unverified). A web font would add weight for no gain in a tool.
- **Blue accent, never green for "cheap".** Cheap is good for buying and bad for what he holds. Colour says direction (down, up), words say good or bad.
- **Grey canvas with white cards.** The canvas is where the app speaks; a card is one thing he can act on. This keeps six dashboards and forty pages calm.

**Key Characteristics:**
- Every price carries its age; a price older than 7 days turns grey and counts for nothing.
- One number leads each view; everything else supports it.
- Direction is shown by an arrow, a sign and words, never by colour alone.
- Charts show only what was seen: gaps stay gaps, and "too early to say" names its day.
- Plain English, sentence case, short words; choices from lists before typing.

## Colors

A restrained neutral system with one blue accent, five validated series hues for charts, a diverging pair for price direction, one blue ramp for amounts, and three reserved status colours.

All colour tokens live in `@theme` in `web/src/index.css` as `light-dark()` pairs; the theme is chosen by `color-scheme` and `data-theme` on `<html>` (`web/public/theme.js`, before first paint). Every new colour goes there too, never as a hex in a component.

### Primary
- **Accent blue** (`accent`): primary buttons, the current menu entry, switches that are on, the one chosen thing on a screen. Pressed: `accent-press`. Never decoration, never a large block.
- **Link blue** (`link`): links and plain buttons. A lighter blue in dark mode so it reads on `#1c1c1e`.

### Neutral
- **Canvas** (`canvas`): the page behind everything; pure black in dark mode.
- **Surface** (`surface`): cards, lists, dialogs, chart backgrounds.
- **Well** (`well`): notices, chips, a quiet inset inside a card.
- **Raised** (`raised`): the chosen segment of a segmented control or tab bar.
- **Float** (`float`): lists that open over the page (combobox, More menu).
- **Press / press-more** (`press`, `press-more`): ground of secondary buttons and its pressed state.
- **Ink** (`ink`): text. **Muted** (`muted`): secondary text, ages, hints, axis labels. Muted on canvas is 5.24:1 in light mode.
- **Line** (`line`): hairlines between rows, gridlines in charts. **Edge** (`edge`): field borders, the off switch, chart axes, and the grey of context lines in an emphasis chart.

### Chart colours
- **Series 1 to 5** (`series` … `series5`): one per shop or thing in one chart, always in this order. Validated (dataviz `validate_palette.js`, adjacent pairs): light on `#ffffff` worst CVD ΔE 9.9, dark on `#1c1c1e` worst 8.4: all pass.
- **Down and up** (`down`, `up`) **(new in 0.12)**: the diverging pair for price direction: down is blue, up is orange. Validated as a pair on the app's own surfaces: light CVD ΔE 29.3, normal-vision 33.9; dark CVD 28.0, normal 32.9; both above 3:1. They are the same hues as series 1 and 2 on purpose (validated), but they are separate tokens so that a direction chart never borrows a shop's colour by accident.
- **Flat** (`flat`) **(new in 0.12)**: the neutral middle: "no change", or the rest of a split bar. Grey, never a hue. It is below 3:1 on the surface (1.68:1 light, 1.86:1 dark), so **a flat mark always carries a direct label or its table row** and never carries meaning alone. A mark that must be seen without a label uses `edge` (3.62:1 light, 4.10:1 dark).
- **Heat 1 to 5** (`heat1` … `heat5`) **(new in 0.12)**: one blue ramp for amounts (data health by site and day, share seen). Light runs light to dark, dark mode flips the anchor (low is dark, near the surface). Steps are from the dataviz reference blue ramp and pass the ordinal check: monotone lightness, every step ≥ 0.06 apart, light end 2.06:1 on `#ffffff` and 2.43:1 on `#1c1c1e`, hue spread 7° and 6°.
  - **On a heat cell** (an icon, for example the mark of failed runs): never plain `ink`, which vanishes at the far end of the ramp (`ink` on `heat5` is 1.59:1 in light mode, 1.39:1 in dark). The on-cell colour goes by step (`on-heat1` … `on-heat5`). Light mode: `ink` on `heat1` to `heat3` (8.19, 5.87, 4.08:1), white `#ffffff` on `heat4` and `heat5` (5.81, 10.57:1). Dark mode: `ink` on `heat1` and `heat2` (6.44, 4.52:1), `#1c1c1e` on `heat3` to `heat5` (4.95, 7.06, 11.23:1). Each is at least 3:1 for an icon (WCAG 1.4.11; computed, not rendered). The icon never carries the meaning alone: its words ("2 failed runs") are in the tooltip, the accessible name and the table.

### Status
- **Good** (`good`), **Warn** (`warn`), **Bad** (`bad`): state only (a verdict, a site with errors, a date passed). Always with an icon and words (`Tag`, `Notice`). The good/bad pair fails the colour-blind check (deutan ΔE 5.1 light, 4.8 dark), so it can never carry meaning alone.

### Named Rules
**The Direction Is Not a Verdict Rule.** A price that went down wears `down` (blue) and a ▼; up wears `up` (orange) and a ▲. Never `good` or `bad`: a drop is good to buy and bad for what is held.

**The Fixed Order Rule.** Series colours follow the thing, not its rank. A shop keeps its colour when a filter hides another shop: the colour comes from a stable key (the shop code, in order of first appearance in the data of that chart), never from the index of the visible line.

**The Text Wears Ink Rule.** Values, labels and legends are `ink` or `muted`. A coloured mark (line key, dot, swatch) sits beside the text; text is never set in a series or direction colour.

## Typography

**Body font:** the system UI font (`-apple-system, BlinkMacSystemFont, 'Inter', 'Segoe UI', sans-serif`); on this Windows PC that is Segoe UI.

**Character:** one family for everything, as the platform draws it: plain, legible, native. Hierarchy comes from size and weight (400, 500, 600), never from a second family.

### Hierarchy
Named sizes **(new in 0.12)** are `@theme` tokens (`--text-<name>` with its `--text-<name>--line-height`), so components write `text-body`, never `text-[15px]`.

- **Figure** (600, 40px / 2.5rem, line-height 1): the one number a view leads with: the cheapest price on a product page, the headline of a dashboard. Exactly one per view. Proportional figures.
- **Title** (600, 28px / 1.75rem; **title-lg** 34px / 2.125rem from 640px up, line-height 1.25): the page `h1`, one per page, unique in the app except one shared `h1` per tab bar ("Buy to resell", "Dashboards"). The document title is always unique: the `h1`, or the tab's name for a page of a tab bar (`Page`'s `docTitle`).
- **Stat** (600, 24px / 1.5rem): the value of a stat tile. Proportional figures.
- **Section** (600, 20px / 1.25rem): `h2` of a section.
- **Card title** (600, 18px / 1.125rem): the title of an empty state or a card.
- **Body** (400, 15px, line-height 1.5): all running text. Prose at most 65 to 70 characters wide (`max-w-[65ch]`).
- **Small** (400 or 500, 14px): rows, hints, buttons, ages, table cells.
- **Caption** (500, 13px): group labels in lists, small tiles, chart axis ticks.
- **Tab** (500, 11px; 10px below 400px wide): labels of the bottom bar on a phone only.

### Named Rules
**The Tabular Column Rule.** Numbers that line up in a column (tables, axis ticks, price lists) use `tabular-nums`. A large number standing alone (figure, stat) keeps proportional figures.

**The No Caps Rule.** No all-caps labels, no letter-spaced eyebrows. Sentence case everywhere.

## Layout

- **Frame.** At 1024px and up (`lg`): a 15rem sidebar (menu, a one-line data state, the theme switch) and a content column of at most 72rem (`max-w-6xl`) with 48px side padding. Below 1024px: a sticky header (app name, search icon, New finds, Settings gear **(new in 0.12)**) and a bottom bar of 5 entries; content padding 16px, 32px from 640px.
- **Rhythm.** Page header to content 28px (`mb-7`); between sections 32px (`space-y-8`); section title to its content 12px (`mb-3`); card padding 20px, 24px from 640px; rows 16 to 20px across, 14px down. Gaps 8, 12 or 16px. All on the 4px grid of Tailwind.
- **Dashboards (new in 0.12).** Title and one lead line; the tab bar; one filter row (left aligned, wraps on a phone); a KPI row of 2 to 4 stat tiles (4 columns at 1280, 2 at 390); then one main chart card, full width; then its table twin and lists. A view never has more than one chart per row at 390px.
- **Phone (390px).** One column. Wide tables use the `stack` mode of `Table` (each row a block) or scroll sideways with a visible shadow at the cut edge; never a cut without a cue. Primary actions, chips and menu entries are at least 44px tall; inline links at least 24px tall or with 24px of space around.
- **Long pages.** Lists show their first rows (5 on Home, 20 on a page) and a "Show more" or a pager; nothing draws hundreds of rows at once.

## Elevation & Depth

Two levels and no more: flat canvas, and cards that lift off it with a soft shadow. In dark mode shadows do not show on black, so a 1px white ring at 10% marks the edge instead. Things that open over the page (dialog, combobox list, More menu) use `float` and the dialog backdrop (black at 40% with a 4px blur).

### Shadow Vocabulary
- **Card** (`box-shadow: 0 0 0 1px light-dark(transparent, rgb(255 255 255 / 0.1)), 0 1px 2px light-dark(rgb(0 0 0 / 0.05), transparent), 0 10px 30px -12px light-dark(rgb(0 0 0 / 0.1), transparent)`; token `--shadow-card`): every card, row list, empty state, stat tile and chart card.
- **Chosen segment** (Tailwind `shadow-sm`): the current item of a segmented control or tab bar.

### Named Rules
**The One Lift Rule.** A card never sits on a card. Inside a card, group with a hairline (`line`) or a well, not with another shadow.

## Shapes

Soft, consistent corners by role, so shape tells what a thing is:

- **Pill** (9999px): buttons, chips, the New finds button, switches. A pill is something you press.
- **Field** (8px, `rounded-lg`): text fields, selects, menu entries in the sidebar.
- **Tab** (10px, `--radius-tab` **(new in 0.12)**, replaces `rounded-[10px]`): the chosen item inside a segmented control or tab bar.
- **Box** (12px, `rounded-xl`): the outer shape of a segmented control or tab bar, notices.
- **Card** (16px, `rounded-2xl`): cards, row lists, empty states, stat tiles, chart cards.
- **Chart marks**: bars at most 24px thick with 4px rounded data ends and a square base; lines 2px with round joins; dots at least 8px with a 2px ring in the surface colour.

## Components

Shared parts live in `web/src/components/ui.tsx` (structure, states; `TabBar`, `StatTile`, `TooEarly`, `FilterRow`), `forms.tsx` (fields), `domain.tsx` (Table, Pager, Meta; `Age`, `Change`), `ChartCard.tsx` (chart card, legend, table twin) and `icons.tsx` (hand-drawn icons, 24px grid, 1.5px stroke; no icon package). Series colours come from `seriesColour` in `web/src/lib/colours.ts`. A screen uses these; a new look is a new shared part, not a one-off.

### Buttons
- **Shape:** pill (9999px), at least 36px tall on wide screens and 44px on phones for the main action of a view, 14px medium text, icon 16px with 6px gap.
- **Primary:** `accent` with white text; hover `accent-press`. At most one per view or dialog.
- **Secondary:** `press` ground, `ink` text; hover `press-more`.
- **Plain:** `link` text, underline on hover. **Danger:** `bad` text, for remove and undo only.
- **Focus:** 3px `series` outline, 2px offset (global `:focus-visible`). **Disabled:** 50% opacity, not-allowed cursor. **Busy:** `aria-busy`, disabled, words stay ("Saving…").

### Tabs and the More menu (new rules in 0.12)
- One component for every tab bar (`TabBar`, made from `ResellTabs`): a `nav` with an `aria-label`, links with `aria-current="page"`, the outer shape `box` on `line` at 70%, the current tab `raised` with `shadow-sm` and **weight 600** (the others 500): in dark mode the fill alone is 1.24:1 against the bar, so the weight carries the difference too.
- **Up to 6 tabs all show** (wrapping on a phone). With 7 or more, the first 4 show and the rest go under **More**, a button that opens a list (`float`); a More of one link is never made. When the current page is under More, the button reads "More: Costs" so the owner sees where he is. Dashboards: 6 tabs, no More. Buy to resell: 8 tabs, 4 and More.
- One `h1` for the whole tab bar (for example "Buy to resell"); a tab's own name is the `h2` of its content and the document title (`Page`'s `docTitle`), so the document title stays unique.
- On a phone the tabs wrap to a second line; they never scroll sideways without a cue.

### Segmented control and chips
- **Segmented** (`forms.tsx`): radio inputs in a `box` shape; the chosen one `raised`. For 2 to 5 short choices (periods "7 days, 30 days, 90 days, All").
- **Chip:** pill, `well` ground, 14px; at least 44px tall on a phone. A chosen chip shows a check icon as well as its fill.

### Cards / containers
- **Card:** `surface`, `card` corners, card shadow, 20px padding (24px from 640px). **Row list:** the same card with rows divided by `line` hairlines.
- **Notice:** `well`, `box` corners, an icon and muted words; for "before costs", "too early to say", warnings.
- **Empty state:** a card with a title (card-title size), one or two lines that say what to do next, and at most two buttons. It never looks like an error: no red, no warning icon.
- **Error state:** `role="alert"`, the plain cause, and "Try again".

### Stat tile (new in 0.12)
A small card that answers one question with one number. Anatomy, top to bottom:
1. **Label** (small, `muted`, sentence case, no colon): "Price changes found since yesterday". A label never claims a timing the app cannot know: sites are read every 3 to 6 days, so a change is "found" since yesterday, not "made".
2. **Value** (stat size, `ink`, proportional figures): "38".
3. **Change** (optional, small, `ink`): a ▼ or ▲, a signed number with a real minus sign, and its base: "▼ 12 ₾ (−8%) since 1 Dec". The arrow glyph may sit on a `down`/`up` swatch; the text stays `ink`.
4. **Age** (caption, `muted`, clock icon): "as of today 06:00" or "seen 2 days ago".
The whole tile is one link when it opens a dashboard; its accessible name reads label, value and change. KPI rows hold 2 to 4 tiles. No sparkline unless it has at least 7 real points.

### Age stamp (signature component, new name in 0.12)
The tag of the North Star. A clock icon and "seen today at 01:12", "seen 5 days ago" or "seen on 8 Dec", in `muted`. After 7 days the whole price turns `muted` with "old price, counts for nothing". Every price on every screen and in every chart tooltip carries one; a price without an age is a bug.

### "Too early to say" marker (new name in 0.12)
A `Notice` with the clock icon: "Too early to say: from 18 Dec." It always names the day. In a chart it is a labelled empty band over the days that cannot be judged, never a guessed line.

### Inputs / fields
- **Style:** `surface` ground, 1px `edge` border, `field` corners, at least 40px tall, 15px text; label above in small medium.
- **Focus:** the global 3px outline. **Error:** `aria-invalid`, border `bad`, the message under the field in `bad` with words that say how to fix it. **Disabled:** 50% opacity.
- **Choose before typing.** A field that can be a list is a select, segmented control or combobox. A combobox accepts a typed value when the owner may know more than the list (a model of a phone), and then says what that changes ("Not in our listings: the answer is weaker").
- **Dates:** the native date field, with the written date next to it ("8 Dec 2026") so the browser's order never misleads.

### Navigation
- **Wide (≥1024px):** a sidebar of entries with icon and 15px medium label, field corners; current `accent` with white text, hover `line` at 60%. Settings sits at the bottom of the sidebar, above a one-line data state and the theme switch. The line says only what is new, so it does not warn every day about the same things: "Data: no new problems" or "Data: 5 new problems" (sites whose trouble began yesterday or today; new sites that wait for their rules are "to decide", never problems; definitions in PLAN_0.12.md, 5.1). It is a link to Data health.
- **Phone (<1024px):** a bottom bar of exactly 5 entries (icon 24px over an 11px label, current `link`), `surface` at 85% with blur; Settings is a gear in the header.

### US shops (new in 0.14)
No chart of its own. **Settings, US shops** (under Markets): a row list with the switch "Read US shops", the limits in numbers, the name the app uses and the never-read line; a dialog says the limits and the risk before it goes on; the types of shop fold in a `details`, and so do **Add hosts** (a real file input under a secondary button, the file's name and size beside it, the checkbox "Keep only Shopify addresses", one primary **Add hosts**, the answer as a `Notice`: how many wait, then what was left out and why) and **Kinds of goods left out** (the kind picker). The check of the owner's files is one line: "Checked 105 of 326 · 76 kept · about 2 days left (estimate)"; it never shows a bar or ring. **Data health, USA** starts with the US shops block, before the eBay and Best Buy part: a summary line, the lane as a `Notice`, a KPI row of 4 stat tiles (requests today "of 6,000 allowed", this hour "of 250 allowed", data read today, US prices kept with the age of the newest), the line "Your host files: …", then a table of 20 a page with filters (state, type, address); the type sits under the host as a caption so the table fits 1280 with the sidebar. A refused shop shows its reason and no button. The shop's answer is shown under its state only where the state does not already say it.
**Product page, "US shops"** (under "In the USA"): a `Section` titled "US shops · from N shops", at most 5 lines in one well, the cheapest landed first. A line is the 0.11 offer line with three changes: the price may say "from 49.99 $ (other versions cost more)" and "was 59.99 $"; under it "At <shop>" with the age stamp of the price and the weight ("Weight 0.68 kg, from the shop" or "No weight from the shop: the weight of its kind (estimate)"); the link is **Open in <shop>**. How it is paired sits above the title (a proposal has **Same**, **Not the same**, **Skip**). The part ends with "Asking prices, not sales. US shops give no barcode: pairs rest on your answers. LEGO numbers, maker codes and models are only proposals." The same line serves search ("In US shops", never a pair), "Same in the USA?" (a list of its own above the eBay one, with **Show more**), From the USA ("The cheapest of N US shops; the oldest of their prices was seen …") and USA vs Georgia, whose source is a segmented control "US shops / eBay / Best Buy (display only)", US shops first.

### Chart card (new rules in 0.12)
A card with: a title that says what is drawn ("Price over time, cheapest new price per shop"), one muted line that says what it is not ("Asking prices we saw, not sales. A gap means nobody looked."), the plot, a legend when there are 2 or more series, and "Show as table" (`details`) under it. Charts are drawn with Recharts and loaded lazily (`LazyChart.tsx`). The card itself is `ChartCard.tsx`, kept apart from `charts.tsx` so that a page of the first load can use it without loading Recharts.

## Charts

The rules every chart of the app follows (from the dataviz method, set for this subject).

- **Form first.** Price over time per shop: step line (`stepAfter`), because a price holds until it changes. Biggest changes: ranked horizontal bars on one zero baseline, drops left in `down`, rises right in `up`. Index of a kind: one line with a hairline at 100, the chosen kind in `series`, others in `edge` (emphasis), or small multiples on a shared scale. A split of money: one tall segmented bar of 2 parts whose values add up to the whole it stands for; what is not part of that whole (plans) is a line of its own, and when the parts cannot fit the whole (more tied up than the budget choice) there is no bar, only the words. Freshness by site and day: a heatmap in the heat ramp. One number: a stat tile, not a chart.
- **One y-axis, always.** Two measures of different scale get two charts, or both are indexed to 100.
- **Gaps are never joined.** A day nobody looked is a break in the line (`connectNulls={false}`); a period whose longest gap between looks is over 7 days draws only its look days. A price seen on one day is a dot.
- **No invented points.** No smoothing, no interpolation, no trend line, no forecast. Lowest and highest come from real prices, each with its day.
- **Thin days are gaps.** An index point needs enough goods (for kinds: 20 products in 3 shops); below that the week is empty and labelled "Too few prices to say".
- **Every chart has its table** with the same numbers, and every value of a tooltip is also in the table.
- **Hover and keyboard.** A crosshair and one tooltip with every series at that day on line charts; each bar or cell is its own target on bar charts and heatmaps, at least 24px. The same details on keyboard focus.
- **Labels.** A legend for 2 or more series; direct labels at line ends for at most 4 lines; never a number on every point. At most 5 lines; the rest are named under the chart ("3 more shops are in the table").
- **Ages in the chart.** The tooltip shows the price and "seen on 6 Dec"; the line of a shop ends at its last look, never at today.
- **Motion.** Chart animation is off. While new data loads the old chart stays at 60% opacity: no skeleton, no jump.
- **Validated colours only.** Run the dataviz validator for any new chart colour in light and dark on the app's own surfaces (`#ffffff`, `#1c1c1e`) before it ships.

## Wording

- English, plain short words, sentence case, active voice. One idea, one word:
  - **Track** follows a shop price or kind (with an optional condition inside: "Tell me when it is a good price / at or below … / at each new lowest / never").
  - **Track new offers** follows a second-hand product: its own dialog, with how often sites are looked at.
  - **Follow** a niche: a one-tap switch for at most one message a day when a sign changes.
  - **Tell me** is about messages only.
  - **Save search** keeps a search; its dialog holds "Tell me when" too, but only for a search a tracked line can hold (one kind, with brand, shop, size or for whom); otherwise it says so.
  - **Difference** between two asking prices; **left over** if it sells at a given price; never "profit" for a difference, never "save".
- Honest lines that stay wherever they apply: "Asking prices, not sales." "Too early to say: from 18 Dec." "This is your number, not a forecast." "Before costs." "Facts, not advice."
- Numbers: "2,000 ₾" (space before ₾), signed changes with a real minus sign (−12 ₾, −8%), whole percents (one decimal only under 1%). Dates "8 Dec" this year, "8 Dec 2026" otherwise; times in Tbilisi time.
- Every document title is unique in the app; every `h1` too, except the one shared `h1` of a tab bar.
- Buttons say what happens ("Save search", not "Submit"); the toast repeats the verb ("Search saved").
- Empty states say what to do next; errors say what went wrong and how to fix it, without apology.
- Never show a seller's name, phone or message, and never a path with the Windows user name.

## Do's and Don'ts

### Do:
- **Do** take every colour, size and radius from the tokens above (`bg-surface`, `text-body`, `rounded-tab`), never an arbitrary value.
- **Do** put the age next to every price, and name the day in every "too early to say".
- **Do** lead each dashboard view with one KPI row of 2 to 4 stat tiles, then one chart, then its table.
- **Do** keep a shop's chart colour stable across filters (The Fixed Order Rule).
- **Do** show direction with ▼/▲, a signed number and words, and `down`/`up` only on marks.
- **Do** show up to 6 tabs, use More only from 7 tabs (4 visible plus More), and one `h1` per tab bar.
- **Do** make targets at least 24px, and 44px for main actions, chips and menu entries on a phone.
- **Do** check every screen in light and dark, at 1280 and 390px wide, with the keyboard only, and with reduced motion.

### Don't:
- **Don't** use `good` or `bad` (green or red) for price direction, or any colour alone for meaning.
- **Don't** join a line across days nobody looked, smooth it, or draw a US price as a line over time (US prices are short copies, never history).
- **Don't** use two y-axes, a pie or a donut.
- **Don't** add a second font, an icon package, a chart library or an animation library.
- **Don't** put a card on a card, or use a modal where a section can open in place.
- **Don't** use all caps, letter-spaced labels, or a colon after a stat label.
- **Don't** call a difference a profit, or a guess a fact.
