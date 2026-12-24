#!/usr/bin/env bash
# Usage: ./deploy.sh <image version>     Backs up, updates, checks, and goes back to the old version when the check fails.
set -euo pipefail
cd "$(dirname "$0")"
new=${1:?"which version? use the commit SHA of a green build"}
[ -f .env ] || { echo "Copy .env.example to .env first."; exit 1; }
mkdir -p backups secrets
old=$(sed -n 's/^VERSION=//p' .env)
set_version() { sed -i "s/^VERSION=.*/VERSION=$1/" .env; }

if [ -n "$(docker compose ps -q db 2>/dev/null || true)" ]; then
  file="backups/before-$new-$(date -u +%Y%m%d-%H%M%S).dump"
  docker compose exec -T db pg_dump -U runetrap -Fc runetrap > "$file"
  [ -s "$file" ] || { echo "The backup is empty. Nothing was changed."; exit 1; }
  echo "Backup: $file"
fi

set_version "$new"
docker compose pull api
docker compose up -d
port=$(sed -n 's/^API_PORT=//p' .env)
for _ in $(seq 1 30); do
  if curl -fsS "http://127.0.0.1:${port:-18190}/health"; then echo; echo "Version $new is running."; exit 0; fi
  sleep 2
done
echo "Version $new does not answer."
docker compose logs --tail 40 api
if [ -n "$old" ]; then set_version "$old"; docker compose up -d api; echo "Went back to $old. The database was not restored; see README.md if a migration must be undone."; fi
exit 1
