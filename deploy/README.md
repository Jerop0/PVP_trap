# Running the server

The server machine only runs ready images. GitHub Actions compiles and tests them.

## First time
1. Copy the `deploy` folder to the machine (and `server/relay.js` if `docker-compose.yml` still starts it), keeping the folder structure.
2. `cp .env.example .env`, set `DB_PASSWORD` (for example `openssl rand -hex 24`), `ADMIN_USER` and `ADMIN_PASSWORD`.
3. If the image is private, run `docker login ghcr.io` with a token that may read packages.
4. `./deploy.sh <commit sha of a green build>`
5. Add the site from `nginx.example.conf` to your reverse proxy and get a certificate.
6. In GitHub, set the repository variable `RUNETRAP_API_URL` to `https://your-domain` and build the app again.
7. Open `https://your-domain/admin`, sign in, then remove `ADMIN_USER` and `ADMIN_PASSWORD` from `.env`.

Database changes run when the api starts, in order, each in its own transaction.

## Backups
- `backups/` gets one dump per day (kept 14 days) and one before every update. Copy them to another machine as well.
- Restore into an empty database, then switch over:
  ```
  docker compose stop api
  docker compose exec db createdb -U runetrap restored
  docker compose exec -T db pg_restore -U runetrap -d restored < backups/<file>.dump
  docker compose exec db psql -U runetrap -d postgres -c 'alter database runetrap rename to broken' -c 'alter database restored rename to runetrap'
  docker compose start api
  ```

## Going back
`./deploy.sh <older sha>` starts an older image. Most migrations only add things, so an older api normally works with a newer database.
`002_battles.sql` is an exception: it renames columns for version 0.3. To go back to 0.2 after it, restore the `before-...` backup.
