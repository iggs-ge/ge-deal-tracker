# Running GE Deal Tracker on a server (later, if you want)

> Written on 2026-12-11 for version 0.13 (docs/PLAN_0.13.md, section 11). **Nothing here has been rented, bought, built or deployed.** The files in `deploy/` were written and read by tests as text; no image was built and nothing was started with them. Lines marked "(unverified)" are what the official documentation says and must be checked the first time you do it.

## In short

The app runs on your PC at `http://127.0.0.1:5080`, with no login, and it stays that way. Version 0.13 adds a **server mode** that is off by default. You switch it on only on a server you rent yourself; then the app asks for a user name and password, works behind HTTPS, and keeps all its files in one data folder.

Server mode starts only when **all** of these hold, and otherwise the app stops at once with a message that says what is missing (never a value):

- `App__Mode=Server`
- an owner login in the secrets file (you make it with `--set-owner`, below)
- `App__PublicHost`, your host name, for example `deals.example.ge`
- `Paths__Data`, the data folder
- no project folder: if `GeDeals.sln` is above the program (as on your PC), server mode refuses. So it can never be switched on by mistake on this PC, and a copy on port 5081 stays a copy.

## What stays local, and why

| Thing | Where | Why |
|---|---|---|
| The app you use today | Your PC, port 5080 | Unchanged. Server mode is only for a server. |
| "Save this page" (the Chrome extension) | Your PC only | The extension talks only to `127.0.0.1:5080` and proves itself by its fixed id. A server would need a new review. |
| Reading the sites | One place at a time | Two readers (home and server) would read every site twice. The server starts with reading off (`Worker__Enabled=false`). |

## What you do yourself, step by step

1. **Rent a server** with at least **2 GB of memory** (PostgreSQL and .NET together; 1 GB is too tight). Ubuntu 24.04 is assumed below.
2. **Buy a domain** and point an **A record** (for example `deals.example.ge`) to the server's address.
3. **SSH with keys only.** Put your public key on the server, then set `PasswordAuthentication no` in `/etc/ssh/sshd_config` and restart ssh.
4. **Firewall:** `sudo ufw allow 22,80,443/tcp && sudo ufw enable`. Nothing else is open: the app and the database are reachable only inside the server.
5. **Install Docker** with its compose plugin, from Docker's own instructions for Ubuntu (unverified until you do it).
6. **Copy the project** to the server (for example `git clone` of your own repository, or `scp`). Never copy `.secrets/`; the server gets its own secrets file in step 7.
7. **Passwords and secrets.** In `deploy/` make `db_password.txt` with one long random line (`openssl rand -base64 30 > deploy/db_password.txt; chmod 600 deploy/db_password.txt`). Make a file `secrets.json` (keep it only until it is copied):

   ```json
   { "ConnectionStrings": { "Default": "Host=db;Port=5432;Database=ge_deals;Username=ge_deals;Password=<the line of db_password.txt>" } }
   ```

   If the server should send Telegram messages or use the US keys, copy the part `"Keys"` of your PC's secrets file into it as well. Then put it into the data folder of the app and delete the file:

   ```bash
   cd deploy
   export DOMAIN=deals.example.ge
   docker compose build
   docker compose run --rm -T --entrypoint sh app -c 'umask 077; cat > /data/secrets.json' < secrets.json && shred -u secrets.json
   ```

8. **The owner login.** The password is read twice from the keyboard, never shown, and only a PBKDF2 hash is written (part `"Owner"` of `/data/secrets.json`):

   ```bash
   docker compose run --rm -it app --set-owner giorgi
   ```

   Run it again to change the password; every browser is then signed out after the app is started again (`docker compose restart app`).
9. **Start:** `docker compose up -d`. Caddy gets the HTTPS certificate from Let's Encrypt by itself (unverified until the first start). Open `https://deals.example.ge` and sign in.
10. **Move the data.** On the PC, take the newest daily dump from `%USERPROFILE%\ge-deal-tools\backups\daily`. Copy it to the server and restore it into the empty database, **before** the first real use:

    ```bash
    docker compose stop app
    docker compose exec -T db pg_restore --no-owner --no-privileges -U ge_deals -d ge_deals --clean --if-exists < ge_deals-2027-01-15.dump
    docker compose start app
    ```

    Receipts are files, not rows: copy the folder `%USERPROFILE%\ge-deal-tools\receipts` to the server, then into the volume while the app runs. `docker cp` makes the files root's, and the app runs as its own user, so hand them to that user right after, or adding a receipt fails:

    ```bash
    docker compose cp receipts app:/data/
    docker compose exec -u 0 app sh -c 'chown -R "$APP_UID" /data/receipts'
    ```
11. **Stop reading at home first, then switch it on at the server:** on the PC, from now on start the app only with `scripts\start.ps1 -NoCollect` (every time; a plain start reads again), then on the server set `Worker__Enabled: "true"` in `compose.yaml` and `docker compose up -d`. Only one place reads the sites. A server's address may be treated differently by the sites than your home address: watch Data health the first days.

    `-NoCollect` stops only the reading. The PC app still runs its other daily jobs (the morning brief, hold or sell, the sites line) and still sends phone messages. So, on the same day:

    - On the PC, open Settings → Messages on your phone → **Remove Telegram**. The token now lives on the server; with it on both, every message would come twice, and the PC, which no longer reads, would tell you that sites stopped.
    - From now on the server is the one place for your ideas, purchases and books: type new purchases, sales and costs only there. The PC's database stays as it was on the day of the move and is not kept in step.
12. **Once a month, test a restore** of an off-server copy into a scratch database (step 10 with another database name), and look at a few prices.

### Without Docker

`deploy/publish.sh <folder>` makes the program and the web app in one folder. Install the .NET 10 runtime (ASP.NET Core) and PostgreSQL 17 from their official packages, copy the folder to `/opt/ge-deals`, make a user `ge-deals` that owns `/var/lib/ge-deals` (mode 700), and use `deploy/ge-deals.service` as the systemd unit (it follows the Microsoft guide for hosting on Linux: `Restart=always`, `RestartSec=10`, `KillSignal=SIGTERM`, its own user). Put Caddy in front with the same `Caddyfile`, with `reverse_proxy 127.0.0.1:8080`. Run `--set-owner` as that user with the same environment: `sudo -u ge-deals env App__Mode=Server Paths__Data=/var/lib/ge-deals dotnet /opt/ge-deals/GeDeals.Api.dll --set-owner giorgi`.

## The PostgreSQL 17 client tools, and why

The app makes its own daily `pg_dump` and its own weekly `pg_restore` check, as on your PC. So the program needs `pg_dump` and `pg_restore` of the **same major version as the database (17)**. The image installs `postgresql-client-17` from the PostgreSQL apt repository (apt.postgresql.org), because the distribution's own client can be another version; `Paths__PgBin` is `/usr/lib/postgresql/17/bin`, the place of that package on Debian and Ubuntu (unverified until the image is built). Without Docker, install the same package on the server. The image uses the full `aspnet:10.0` tag: the small "chiseled" tags have no package manager and no `pg_dump`.

## Where the files are on the server

Everything is under `Paths__Data` (`/data` in the container, the volume `app-data`):

| Path | What |
|---|---|
| `secrets.json` (mode 600) | Connection string, owner login, keys and Telegram token |
| `keys/` (mode 700) | The keys that sign the login cookie, so a restart keeps you signed in. **They are not encrypted at rest**: anyone who can read the data folder can make a cookie. |
| `backups/daily/` | The app's own daily dumps (14 days and the first of each month) |
| `backups/receipts/` | The copies of the receipts |
| `receipts/`, `raw/`, `failed-pages/` | Receipts, raw pages, pages that could not be read |

Logs go to the container's log (`docker compose logs app`) or to the journal (`journalctl -u ge-deals`).

## Backups off the server

A backup on the same server is lost with it. `deploy/backup.sh` copies the daily dumps and the receipts, **encrypted**, to storage you own, with `restic` (or use `rclone` the same way). Run it daily from cron after 05:00. The app's dumps are about 45 MB a day today.

## What the login does

- One owner. Every `/api` address needs the login, except `POST /api/login`. The page itself opens and shows the sign-in.
- The cookie is `__Host-ge-deals`: HTTPS only, not readable by scripts, sent only by this site (SameSite=Strict), kept 30 days and renewed while you use it.
- 5 tries a minute from one address; then "Too many tries. Wait a minute."
- Only your host name is answered; a change is accepted only from `https://<your host>`.
- HSTS is sent (browsers then use only HTTPS for your host).
- X-Forwarded-For and X-Forwarded-Proto are believed only from the server itself or from Caddy's network (`App__TrustedProxy`).

## Costs (seen on 10 Dec 2026, without VAT)

| What | About |
|---|---|
| Hetzner CPX12 (2 GB) | 10 € a month; CPX22 about 17 €; US locations about twice |
| DigitalOcean 2 GB | 12 $ a month |
| Off-server storage | from about 3 € a month, or almost free for 45 MB dumps on Backblaze B2 |
| In all | about 10 to 25 € a month, plus a domain |

Prices change: check the providers' pages on the day you rent.

## Risks

- **A login bug, a missing host check or a cookie mistake would expose everything**: purchases, receipts, keys and the Telegram token. Use a long password, keep the server updated (`unattended-upgrades`), and keep SSH on keys only.
- The login keys and the secrets file are plain files on the server: whoever gets root there gets them.
- A server's address may be treated differently by the sites than your home address.
- Two readers (home and server) double the load on the sites: stop one first.
- Backups on the same server are lost with it: `backup.sh` is not optional.

## Checklist

- [ ] `docker compose exec app /usr/lib/postgresql/17/bin/pg_dump --version` says 17.
- [ ] `https://<your host>` shows the sign-in page; `http://` goes to `https://`.
- [ ] A wrong password is refused; the sixth try in a minute says "Too many tries. Wait a minute."
- [ ] After a restart (`docker compose restart app`) you are still signed in.
- [ ] Add a test receipt on the server, open it, then delete it (the receipts folder belongs to the app's user).
- [ ] Only ports 22, 80 and 443 are open (`sudo ufw status`); `curl http://<server address>:8080` from outside does not answer.
- [ ] The day after the start, the first daily dump is in `/data/backups/daily` and Data health shows it.
- [ ] The first weekly restore check says ok.
- [ ] `backup.sh` copied that dump off the server, and `restic snapshots` lists it.
- [ ] Reading is on in only one place.
- [ ] Telegram is removed on the PC (Settings → Messages on your phone), so each message comes once, from the server.
