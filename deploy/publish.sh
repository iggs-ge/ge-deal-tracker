#!/usr/bin/env sh
# The program and the web app into one folder, for a server without containers (docs/guide/server.md, "Without Docker").
#   sh deploy/publish.sh /tmp/ge-deals
set -eu
out="${1:?Give the folder to publish into, such as /tmp/ge-deals}"
cd "$(dirname "$0")/.."
dotnet publish src/GeDeals.Api -c Release -o "$out"
(cd web && npm ci && npx vite build --outDir "$out/wwwroot" --emptyOutDir)
echo "Published into $out. Copy it to /opt/ge-deals on the server."
