# Deploying FieldOps on Render (one HTTPS address, free plan)

Render (render.com) builds the app from GitHub and runs it for you. Everything is described in
[`render.yaml`](../render.yaml), so setting it up is a few clicks. Result: one address such as
`https://fieldops-xxxx.onrender.com` for the website and the API. Your PC can be off.

```
Browser ──https──▶ Render ──▶ fieldops (web service: API + website) ──▶ fieldops-db (PostgreSQL)
                                                     product images + sign-in keys ──┘ (in the database)
```

**`render.yaml` uses Render's free plans.** Good for demos and trying the app with a few people:

| | Free plan |
|---|---|
| Cost | US$0 |
| Sleep | After ~15 minutes without visitors the app sleeps; the next visit wakes it (about a minute) |
| Database | Free PostgreSQL. **Render deletes free databases after about 30 days** unless upgraded: don't keep real data here |
| Images, sign-ins | Kept in the database, so they survive sleeps and redeploys |

## 1. Create the Render account (5 min)

1. Go to **render.com** → **Get Started** → **Sign up with GitHub** (the account that owns FieldOps).
2. Allow Render to access the **FieldOps** repository when GitHub asks ("Only select repositories"
   → FieldOps). It only needs read access to build the app.

## 2. Create everything from the Blueprint (5 min + ~15 min build)

1. Dashboard → **New** → **Blueprint** (not "Web Service": that would create the app without its
   database and settings).
2. Pick the **FieldOps** repository, branch **main**. Give the Blueprint a name (e.g. `fieldops`).
   Render reads `render.yaml` and lists `fieldops` (web service) and `fieldops-db` (database).
3. It asks for the two values marked `sync: false`:
   - **Seed__ManagerEmail**: your email, the first manager's sign-in.
   - **Seed__ManagerPassword**: a **new** strong password (8+ characters, upper case, lower case,
     a digit). Not one that was ever written in a chat or a file. Keep it in a password manager.
4. **Apply**. Render creates the database, then builds the app; the first build takes about
   10–20 minutes. Watch it under **fieldops → Logs**.

Each start of the app first applies the database migrations (`/app/render-migrate.sh`, from
`render-start.sh`; already-applied ones are skipped). If they fail, the app doesn't start and the log
shows the psql error.

## 3. Open your app

On the **fieldops** service page, the address is at the top, e.g. `https://fieldops-xxxx.onrender.com`.
Open it (the first visit after a sleep takes about a minute) and sign in with the email and password
from step 2. The database is **new and empty**: add stores, products and employees in the app.

## Updating

Push (or merge) to `main` on GitHub → Render deploys automatically (`autoDeploy: true`).

## Upgrading to paid plans (always on, database kept)

When the app is used for real, in the Render dashboard (card required, roughly US$7 + US$6–7/month):
1. **fieldops-db → Settings → change the plan** to a paid one (keeps the data; do this before the
   30 days are over).
2. **fieldops → Settings → Instance type** → a paid one (no more sleeping).

Images and sign-in keys can stay in the database. (With a paid web service you could instead add a
disk, or use S3: see `Storage__Provider` in the README configuration table.)

## Troubleshooting

| Symptom | What to check |
|---|---|
| Blueprint says a plan or field is invalid | Copy the exact message. Render renames plans now and then; choose **Free** in the form for both, region **Frankfurt** for both |
| "You can only have one free database" | Render allows one free PostgreSQL per workspace: delete an old free database first |
| First visit shows a Render loading page for a while | Normal after a sleep: wait about a minute |
| Deploy fails, log shows a psql error | The migration failed; the log line says why. The previous version keeps running |
| Deploy fails with "health check" | Logs of the new version: usually a missing setting (e.g. `Seed__ManagerPassword`) |
| Can't sign in with the seed manager | 8+ characters with upper case, lower case and a digit; the manager is only created when no manager exists yet |
