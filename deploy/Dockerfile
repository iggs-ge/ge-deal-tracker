# GE Deal Tracker in server mode (docs/guide/server.md). Build from the project folder:
#   docker compose -f deploy/compose.yaml build
# Not built or run in version 0.13: the base distribution of the tags, the PostgreSQL apt line and APP_UID are unverified until the image is built.

# 1. The web app
FROM node:22 AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
# The names of the shops that nobody reads stand in one file of the extension.
COPY extension/shop-rules.json /src/extension/shop-rules.json
RUN npx vite build --outDir /out/wwwroot --emptyOutDir

# 2. The program
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Only what the program needs: never .secrets, data or logs (see also Dockerfile.dockerignore).
COPY global.json Directory.Build.props nuget.config ./
COPY src/ src/
# GeDeals.Core embeds the shop rules of the extension.
COPY extension/shop-rules.json extension/shop-rules.json
RUN dotnet publish src/GeDeals.Api -c Release -o /out/app

# 3. The run image: the full aspnet tag (the small tags without a package manager cannot install pg_dump), because the app makes its own daily pg_dump and weekly pg_restore check, and needs the PostgreSQL 17 client tools.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
# postgresql-client-17 from the PostgreSQL apt repository: the distribution's own client may be another major version than the postgres:17 database.
RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates curl \
 && install -d /usr/share/postgresql-common/pgdg \
 && curl -fsSL -o /usr/share/postgresql-common/pgdg/apt.postgresql.org.asc https://www.postgresql.org/media/keys/ACCC4CF8.asc \
 && . /etc/os-release \
 && echo "deb [signed-by=/usr/share/postgresql-common/pgdg/apt.postgresql.org.asc] https://apt.postgresql.org/pub/repos/apt ${VERSION_CODENAME}-pgdg main" > /etc/apt/sources.list.d/pgdg.list \
 && apt-get update \
 && apt-get install -y --no-install-recommends postgresql-client-17 \
 && apt-get purge -y curl && apt-get autoremove -y && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out/app ./
COPY --from=web /out/wwwroot ./wwwroot
# The data folder (secrets.json, receipts, raw data, backups, login keys) is a volume, owned by the app's own user, never root.
RUN mkdir -p /data && chown "$APP_UID" /data && chmod 700 /data
USER $APP_UID
ENV App__Mode=Server \
    App__Urls=http://0.0.0.0:8080 \
    Paths__Data=/data \
    Paths__PgBin=/usr/lib/postgresql/17/bin \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "GeDeals.Api.dll"]
