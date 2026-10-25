# Deploying FieldOps to one server (single HTTPS address)

This puts the whole app (website + API + database + product images) on **one small Linux server**
behind **one address**, e.g. `https://fieldops-demo.duckdns.org`. It uses the Docker setup from the
README plus **Caddy**, which gets and renews a free HTTPS certificate by itself.

```
Browser ──https──▶ Caddy (ports 80/443) ──▶ api (website + /api) ──▶ db (PostgreSQL)
                                              └──▶ files volume (product images)
```

Nothing but Caddy is reachable from the internet: the API listens on the server itself only, the
database has no published port.

**What you need:** an AWS account (for Lightsail; any provider with an Ubuntu server works the same),
a free DuckDNS account, and about an hour the first time.

> Commands in grey boxes run **on the server** (in its terminal), unless marked "on your PC".

---

## 1. Create the server (AWS Lightsail)

1. Open **Lightsail** in the AWS console → **Create instance**.
2. Region: the one closest to your users that Lightsail offers.
3. Platform **Linux/Unix** → blueprint **OS Only → Ubuntu 24.04 LTS**.
4. Plan: **2 GB RAM** (building the app needs it; 512 MB/1 GB plans run out of memory).
   Check the price on the page (roughly US$10–12/month at the time of writing).
5. Name it `fieldops` → **Create instance**.
6. **Networking** tab of the instance:
   - **Create static IP** and attach it to `fieldops` (otherwise the address changes on reboot).
     Write the IP down, e.g. `3.29.10.42`.
   - Firewall (IPv4): keep **SSH 22** and **HTTP 80**, **add HTTPS 443**. Nothing else.

## 2. Get the free address (DuckDNS)

1. Go to **duckdns.org**, sign in (GitHub/Google).
2. Add a sub domain, e.g. `fieldops-demo` → you get `fieldops-demo.duckdns.org`.
3. In **current ip**, enter the **static IP** from step 1 → **update ip**.
4. Check it (on your PC): `nslookup fieldops-demo.duckdns.org` must show that IP. It can take a
   few minutes. **Don't continue until it does** — Caddy needs it to get the certificate.

## 3. Install Docker (once)

In Lightsail, click **Connect using SSH** (a terminal opens in the browser), then:

```bash
sudo apt-get update && sudo apt-get -y upgrade
curl -fsSL https://get.docker.com | sudo sh        # Docker's official installer
sudo usermod -aG docker ubuntu                     # use docker without sudo
# Extra 2 GB of swap: the first build is memory-hungry.
sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
exit
```

Reconnect (so the docker group applies) and check: `docker --version` and `docker compose version`.

## 4. Get the code (private repository → read-only deploy key)

```bash
ssh-keygen -t ed25519 -C "fieldops-server" -f ~/.ssh/fieldops_deploy -N ""
cat ~/.ssh/fieldops_deploy.pub
```

Copy the line it prints. On GitHub: repository **Settings → Deploy keys → Add deploy key**, paste it,
title `fieldops-server`, **leave "Allow write access" unticked** → Add key. Then:

```bash
cat >> ~/.ssh/config <<'EOF'
Host github.com
  IdentityFile ~/.ssh/fieldops_deploy
EOF
git clone git@github.com:ahamedaslam/FieldOps.git fieldops
cd fieldops
```

(Answer `yes` when asked to trust github.com.)

## 5. Settings and passwords (`.env`)

```bash
cp .env.example .env
openssl rand -hex 24      # run twice: one value for each password below
nano .env
```

Set (Ctrl+O, Enter, Ctrl+X to save and exit nano):

```ini
POSTGRES_PASSWORD=<first random value>
SEED_MANAGER_EMAIL=<your email, the first manager's sign-in>
SEED_MANAGER_PASSWORD=<a password you'll remember: 8+ chars, upper, lower, digit>
BEHIND_PROXY=true
COMPOSE_FILE=docker-compose.yml:docker-compose.https.yml
SITE_ADDRESS=fieldops-demo.duckdns.org
```

`.env` stays on the server only (git ignores it). Keep a copy of the passwords in a password manager.

## 6. Build and start

```bash
docker compose --profile tools build   # first time ~10–20 min on a small server
docker compose up -d db
docker compose run --rm migrate        # creates the tables (safe to run again)
docker compose up -d api caddy
docker compose logs -f caddy           # watch for "certificate obtained successfully", then Ctrl+C
```

Open **https://fieldops-demo.duckdns.org** and sign in with `SEED_MANAGER_EMAIL` / `SEED_MANAGER_PASSWORD`.
This is a **fresh, empty database**: add stores, products and employees from the app.

If Caddy reports an error about the Caddyfile or the certificate, see **Troubleshooting** below.

## 7. Updating to a new version

After changes are merged into `main` on GitHub:

```bash
cd ~/fieldops
git pull
docker compose --profile tools build
docker compose run --rm migrate        # applies new migrations, if any
docker compose up -d api               # restarts the API with the new version (a few seconds)
```

Sign-ins survive the restart (the keys are in the `keys` volume); images are in the `files` volume.

## 8. Backups (do this on day one)

Database + images, every night at 02:00 server time, keeping 14 days:

```bash
mkdir -p ~/backups
crontab -e     # choose nano, add these two lines at the end, save
0 2 * * * cd ~/fieldops && docker compose exec -T db pg_dump -U fieldops -Fc fieldops > ~/backups/db-$(date +\%F).dump && docker run --rm -v fieldops_files:/files -v ~/backups:/b alpine tar czf /b/files-$(date +\%F).tgz -C /files .
30 2 * * * find ~/backups -type f -mtime +14 -delete
```

The backups are on the same server: also take a **Lightsail snapshot** regularly (instance →
Snapshots → enable automatic snapshots), or copy `~/backups` elsewhere. To restore the database:
`docker compose exec -T db pg_restore -U fieldops -d fieldops --clean < ~/backups/db-YYYY-MM-DD.dump`.

## 9. Moving product images to S3 later (optional)

Set these in `.env` (the secret key is a secret: `.env` only), then `docker compose up -d api`:

```ini
STORAGE_PROVIDER=S3
S3_BUCKET_NAME=<private bucket>
S3_REGION=<region, e.g. me-south-1>
S3_ACCESS_KEY_ID=<key id of an IAM user allowed to use only that bucket>
S3_SECRET_ACCESS_KEY=<its secret>
```

The API checks these at startup and refuses to start if one is missing (`docker compose logs api`
says which). Images already in the `files` volume must be copied to the bucket once
(`aws s3 sync`); the folder layout matches the bucket keys.

## Useful commands

| Command | What it does |
|---|---|
| `docker compose ps` | What's running |
| `docker compose logs -f api` | Follow the API's logs |
| `docker compose restart api` | Restart the API |
| `docker compose down` | Stop everything; **data, images, keys and the certificate are kept** |
| `docker compose down -v` | ⚠ Also **deletes the database, images and keys**. Never on a live server |

## Troubleshooting

| Symptom | Likely cause |
|---|---|
| Browser can't connect at all | Port 443 not opened in the Lightsail firewall, or Caddy not running (`docker compose ps`) |
| Caddy log: "challenge failed" / no certificate | DuckDNS doesn't point at the static IP yet, or port 80 is closed. Fix, then `docker compose restart caddy` |
| Caddy log mentions the Caddyfile | Copy the log line and ask for help: this guide's `deploy/Caddyfile` had not run on a real server when it was written |
| Sign-in works but you're signed out after every update | The `keys` volume was deleted (`down -v`) |
| Build stops with "killed" / out of memory | The swap in step 3 is missing, or the plan has under 2 GB RAM |
| Page shows an error after an update | A migration wasn't applied: `docker compose run --rm migrate` |
