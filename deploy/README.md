# Running the server

Online matches, rankings and accounts need this server. Everybody who wants to play together uses the same one.

## The easy way: one command
You need a Linux machine with a public address, 1 GB of memory (the whole server uses about 150 MB, compiling it 450 MB), Docker with Compose, and open ports 80 and 443.

The smallest machine is enough to start: 80 test players in four 10v10 matches needed 36% of one processor core. A player needs about 40 MB of data per hour.

```
git clone https://github.com/Jerop0/PVP_trap.git
cd PVP_trap/deploy
./install.sh
```

As long as the shooter is not merged into `main`, clone its branch: `git clone -b claude/zen-noether-hcqlp5 https://github.com/Jerop0/PVP_trap.git`.

The script makes the passwords, compiles the server, starts it with a database and a certificate, checks it and prints
- the address for the game, for example `https://203-0-113-7.sslip.io`. Type it in the game under **Settings > Account > Server**.
- the address and password of the dashboard.

If the script says that the address does not answer, look at its last lines: closed ports are the usual reason. The free name can also reach the limit of its certificate authority; then use your own domain.

With your own domain: point it to the machine first, then `./install.sh play.example.com`.
Update: `git pull && ./install.sh`. It makes a backup first and keeps passwords and data.
To build the address into the app, set the GitHub repository variable `RUNETRAP_API_URL` to it and run **Build Android** again.

The script stops without changing anything when another website already uses the ports.

## Behind an existing web server
Use the image that GitHub Actions has built and tested (workflow **Rules and backend**).
1. Copy the `deploy` folder to the machine.
2. `cp .env.example .env`, set `DB_PASSWORD` (for example `openssl rand -hex 24`), `ADMIN_USER` and `ADMIN_PASSWORD` (12 or more letters).
3. If the image is private, run `docker login ghcr.io` with a token that may read packages.
4. `./deploy.sh <commit sha of a green build>`
5. Add the site from `nginx.example.conf` to your web server and get a certificate.

Database changes run when the server starts, in order, each in its own transaction.

## Settings in `.env`
| Name | Meaning |
|---|---|
| `SEARCH_SECONDS` | How long the search waits for a full match (12). After that half of the players are enough, after twice as long two. |
| `GOOGLE_WEB_CLIENT_ID`, `GOOGLE_PLAY_PACKAGE` | Google sign-in and purchases, see `docs/GOOGLE_SETUP.md`. Empty = off. |

After the first sign-in at `/admin` take `ADMIN_USER` and `ADMIN_PASSWORD` out of `.env`.

## Backups
- `backups/` gets one dump per day and one before every update. Copy them to another machine as well.
- Restore into an empty database, then switch over (easy way: add `-f easy.yml` after `docker compose`):
  ```
  docker compose stop api
  docker compose exec db createdb -U runetrap restored
  docker compose exec -T db pg_restore -U runetrap -d restored < backups/<file>.dump
  docker compose exec db psql -U runetrap -d postgres -c 'alter database runetrap rename to broken' -c 'alter database restored rename to runetrap'
  docker compose start api
  ```

## Going back
`./deploy.sh <older sha>` starts an older image. Most migrations only add things, so an older server normally works with a newer database.
`002_shooter.sql` is an exception: it removes the tables of the old fantasy game. To go back to version 0.2 after it, restore the `before-...` backup.
