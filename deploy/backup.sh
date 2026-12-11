#!/usr/bin/env sh
# Copies the app's own daily dumps and the receipts off the server, encrypted, to storage you own (docs/guide/server.md, "Backups").
# The dumps themselves are made by the app every day (Paths:Data/backups/daily); this script only copies them away, because a backup on the same server is
# lost with it. Run it daily from cron, after 05:00:
#   30 5 * * * /opt/ge-deals/backup.sh >> /var/log/ge-deals-backup.log 2>&1
# restic: set RESTIC_REPOSITORY (for example b2:<bucket>:ge-deals) and RESTIC_PASSWORD_FILE, and the keys of the storage, in /etc/ge-deals-backup.env.
set -eu
[ -f /etc/ge-deals-backup.env ] && . /etc/ge-deals-backup.env
# With Docker the data folder is the volume of the app; without it, Paths:Data of the service.
data="${GE_DEALS_DATA:-/var/lib/docker/volumes/ge-deals_app-data/_data}"
restic backup --tag ge-deals "$data/backups/daily" "$data/backups/receipts"
# Keep 14 days and the first of each month for a year, as the app does.
restic forget --tag ge-deals --keep-daily 14 --keep-monthly 12 --prune
echo "Copied off the server: $(date -u +%Y-%m-%dT%H:%MZ)"
