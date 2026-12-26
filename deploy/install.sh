#!/usr/bin/env bash
# Installs or updates the game server on this machine, with HTTPS.   Usage: ./install.sh [your.domain]
# Without a domain it takes <address>.sslip.io, a free name that always points to this machine.
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v docker >/dev/null || ! docker compose version >/dev/null 2>&1; then
  echo "Docker with Compose is missing. On Ubuntu or Debian:"
  echo "  sudo apt-get update && sudo apt-get install -y docker.io docker-compose-v2"
  exit 1
fi
dc() { docker compose -f easy.yml "$@"; }

if [ ! -f .env ]; then
  echo "== First start: making passwords"
  domain=${1:-}
  if [ -z "$domain" ]; then
    ip=$(curl -4 -fsS --max-time 10 https://api.ipify.org)
    domain="$(echo "$ip" | tr . -).sslip.io"
  fi
  umask 077
  {
    echo "DOMAIN=$domain"
    echo "DB_PASSWORD=$(openssl rand -hex 24)"
    echo "ADMIN_USER=admin"
    echo "ADMIN_PASSWORD=$(openssl rand -hex 12)"
  } > .env
  fresh=yes
elif [ -n "${1:-}" ]; then
  sed -i "s/^DOMAIN=.*/DOMAIN=$1/" .env
fi
domain=$(sed -n 's/^DOMAIN=//p' .env)
mkdir -p backups secrets

# Another website on this machine must not be disturbed.
used() { (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null; }
if [ -z "$(dc ps -q web 2>/dev/null || true)" ] && { used 80 || used 443; }; then
  echo "Port 80 or 443 is already used by another program on this machine, so nothing was started."
  echo "Use the way with your own web server instead: see README.md, 'Behind an existing web server'."
  exit 1
fi

if [ -n "$(dc ps -q db 2>/dev/null || true)" ]; then
  file="backups/before-$(date -u +%Y%m%d-%H%M%S).dump"
  dc exec -T db pg_dump -U runetrap -Fc runetrap > "$file"
  if [ ! -s "$file" ]; then echo "The backup is empty. Nothing was changed."; exit 1; fi
  echo "== Backup: $file"
fi

echo "== Compiling the server (a few minutes the first time)"
dc build api
echo "== Starting"
dc up -d
for _ in $(seq 1 60); do
  if curl -fsS --max-time 5 "https://$domain/health" 2>/dev/null; then
    echo
    echo "The server runs. Enter this address in the game (Settings > Account > Server):"
    echo
    echo "    https://$domain"
    echo
    if [ -n "${fresh:-}" ]; then
      echo "Dashboard: https://$domain/admin   user: admin   password: $(sed -n 's/^ADMIN_PASSWORD=//p' .env)"
      echo "The password is also in deploy/.env. Afterwards you may take both ADMIN_ lines out of that file."
    fi
    exit 0
  fi
  sleep 3
done
echo "https://$domain does not answer yet. Does the name point to this machine, and are the ports 80 and 443 open? The last messages:"
dc logs --tail 30 api web
exit 1
