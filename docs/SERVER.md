# Server mode (0.13): in short

> Written on 2026-12-11 for version 0.13. **Nothing was rented, bought, built or deployed.** Docker is not on this PC, so no image was built and `docker compose config` was never run. The files of `deploy/` were only read as text by tests.

This page is the short version. The step-by-step guide, with every command, the costs, the risks and the checklist, is **[guide/server.md](guide/server.md)**. It stays at that path because the Settings page of the app, the files in `deploy/` and a test point to it.

## What it is

The app runs on your PC at `http://127.0.0.1:5080`, with no login. **That stays the default and does not change.** Version 0.13 adds a **server mode** for later, only if you want to open the app from your phone or another place. You rent the server yourself; the project never does.

| | On your PC (default) | Server mode |
|---|---|---|
| Switched on by | nothing: it is the default | `App__Mode=Server` |
| Listens on | `127.0.0.1:5080` only | `App__Urls` (default `http://127.0.0.1:8080`), behind Caddy |
| Host names answered | `127.0.0.1` and `localhost` | also your `App__PublicHost`, and changes only from `https://<host>` |
| Login | none | one owner, a cookie for 30 days, 5 tries a minute |
| HTTPS | none (the app is only on the PC) | Caddy with Let's Encrypt; the app sends HSTS |
| Files | the project folder and `%USERPROFILE%\ge-deal-tools` | everything under `Paths__Data` |
| Reading the sites | on | off at first (`Worker__Enabled=false`): one reader at a time |
| "Save this page" (extension) | works | does not work: the extension talks only to `127.0.0.1:5080` |

## The guard: why it cannot switch on by mistake

Server mode starts only when **all** of these hold. Otherwise the app stops at once with a message that names what is missing, never a value (`ServerMode.Refusal`, `src/GeDeals.Core/Config/ServerMode.cs`):

1. `App__Mode=Server`;
2. an owner login in the secrets file (made with `--set-owner <user>`, a password of 12 characters or more, typed twice, stored only as a PBKDF2 hash);
3. `App__PublicHost`, a host name such as `deals.example.ge`;
4. `Paths__Data`, the data folder;
5. **no project folder**: if `GeDeals.sln` is above the program, as on this PC, it refuses.

Point 5 means server mode can never start from the working folder. A copy on port 5081 stays a copy, and the rule "`ge_deals` only on port 5080" stays for every start that is not a server-mode start that passed these checks.

## The package (`deploy/`)

| File | What it does |
|---|---|
| `Dockerfile` | Builds the web app and the program; runs on `mcr.microsoft.com/dotnet/aspnet:10.0` (not a "chiseled" tag, which has no `pg_dump`) with `postgresql-client-17`, as a user that is not root |
| `compose.yaml` | Three containers: the app, `postgres:17` with its own volume, and `caddy:2`. Only Caddy publishes ports 80 and 443 |
| `Caddyfile` | HTTPS for `{$DOMAIN}`, passed on to the app |
| `ge-deals.service` | A systemd unit for a server without Docker |
| `publish.sh` | The program and the web app in one folder, for that case |
| `backup.sh` | Copies the app's daily dumps and the receipts off the server, encrypted, with `restic` |

## What you would do yourself

Rent a server with at least 2 GB of memory, buy a domain, SSH with keys only, a firewall with ports 22, 80 and 443, install Docker, make the database password and the secrets file, run `--set-owner`, start, restore the newest daily dump, copy the receipts, then **stop reading at home** (`scripts\start.ps1 -NoCollect`) and **remove Telegram on the PC**, and test a restore once a month. Every step with its commands: [guide/server.md](guide/server.md). The costs seen on 10 Dec 2026: about 10 to 25 € a month plus a domain.

## What was checked

- `ServerModeTests` (part of the .NET suite run on 2026-12-11; numbers in [HANDOFF, What was checked in 0.13](HANDOFF.md#what-was-checked-in-013)): without `App__Mode` the app binds only `127.0.0.1:5080`, refuses other host names and other origins, and `/api/login` is 404; each missing item of the guard refuses the start and names it; with the project folder present it refuses; a server-mode host on a test database signs in, refuses a wrong password, says "Too many tries" on the sixth try in a minute, and its cookie is HttpOnly, Secure and SameSite=Strict; `--set-owner` writes a hash to a temporary secrets file and never the password; `X-Forwarded-Proto` is believed from loopback and not from another address; a new password signs every browser out; the `Dockerfile` and `compose.yaml` carry the PostgreSQL 17 tools and no chiseled tag; the build stage copies every file a program embeds.
- The sign-in page in the web mock (`/__mock/server`), light and dark, 1280 and 390 px.

## Not proven

- No image was built and nothing was started with these files. The base distribution of the `aspnet:10.0` tag, the PostgreSQL apt repository line, the `APP_UID` user and the place `/usr/lib/postgresql/17/bin` are what the official documentation says (unverified until the first build).
- Let's Encrypt through Caddy was never tried.
- How the sites treat a server's address is unknown.
- The login keys of the cookie (`Paths__Data/keys`) are not encrypted at rest.
