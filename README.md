# GE Deal Tracker

Collects listings and price history from Georgian marketplaces and shows what is worth buying, where, and for how much.

The app runs on this PC only, at http://127.0.0.1:5080. Other devices cannot open it.

## Run

In PowerShell, in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1              # start, then open http://127.0.0.1:5080
powershell -ExecutionPolicy Bypass -File scripts\start.ps1 -NoCollect   # start without calling any site (still calculates and saves the daily copy)
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1               # stop the app and its database
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase # stop only the app
```

`start.ps1` starts PostgreSQL if needed, builds the web app and the backend, and starts the app in the background. It needs Node.js 22 and the portable tools in `%USERPROFILE%\ge-deal-tools` (.NET 10 SDK, PostgreSQL 17 on port 5433). After a restart of the PC, run it again.

**Collecting starts by itself** when the app opens, slowly: one request at a time per site, at least 3 seconds apart. It works only while the app is running.

**Stopped sites:** myauto.ge, mymarket.ge, myparts.ge and myhome.ge refused test requests before the first start, so they begin as "Stopped by the site". autopapa.ge (cars) refused the first request of the app and ss.ge limited it, both on 2026-12-03, so they are stopped too. The app calls a stopped site only after you press "Continue reading this site" in Settings, Sites. If a site refuses again, it stops again. At the moment only gancxadebebi.ge is read: some goods, at most 30 pages a day.

## Settings

| What | Where |
|---|---|
| What to watch: product, filters, sites, how often | "Watch this" on a product page, or Settings, Watch list |
| Sites on or off, seconds between requests, pages a day | Settings, Sites |
| Reading the whole market slowly, daily copies, download of the data | Settings, Data |
| Costs, negotiation discount, minimum profit | My purchases, or "Enter costs" on any listing |
| Messages and the rules for them | Settings, Alerts and rules |
| Database connection, Telegram bot | `.secrets/appsettings.Local.json` (not in git, never share it). Restart the app after a change |
| Log levels | `src/GeDeals.Api/appsettings.json` |

Telegram is optional. Add this next to `ConnectionStrings` in the secrets file. Without it, alerts are listed in the app as "not sent":

```json
"Telegram": { "BotToken": "...", "ChatId": "..." }
```

## Files

| Folder | Content |
|---|---|
| `logs/` | One `app-*.log` for each start, the newest ten are kept |
| `data/raw/` | Answers of the sites without personal data |
| `%USERPROFILE%\ge-deal-tools\pgdata` | The database with the price history |
| `%USERPROFILE%\ge-deal-tools\backups\daily` | A copy of the database for each day the app ran: the last 14 and the first of every month |

## Restore a copy

Stop the app, then restore the file into a **new** database in Git Bash. Never restore over `ge_deals`.

```bash
powershell -ExecutionPolicy Bypass -File scripts/stop.ps1 -KeepDatabase
export PATH=/c/Users/giorg/ge-deal-tools/postgres/pgsql/bin:$PATH     # user and password: .secrets/appsettings.Local.json
createdb -h 127.0.0.1 -p 5433 -U <user> ge_deals_restored
pg_restore --no-owner -h 127.0.0.1 -p 5433 -U <user> -d ge_deals_restored <file>.dump
```

To use it, change the database name in the secrets file to `ge_deals_restored` and start the app. Its daily copies then go to a subfolder with that name.

## Develop

```bash
source /c/Users/giorg/ge-deal-tools/env.sh   # Git Bash: the portable .NET SDK
dotnet test GeDeals.sln                      # needs PostgreSQL running, uses its own test databases
cd web && npm test && npm run lint && npm run build
```

- Product document: [docs/PRODUCT.md](docs/PRODUCT.md)
- Technical design and API: [docs/TECHNICAL.md](docs/TECHNICAL.md)
- Site research: [docs/research/](docs/research/)
