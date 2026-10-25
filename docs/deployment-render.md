# Deploying FieldOps on Render (one HTTPS address, no server to manage)

Render (render.com) builds the app from GitHub and runs it for you. Everything is described in
[`render.yaml`](../render.yaml), so setting it up is a few clicks. Result: one address such as
`https://fieldops-xxxx.onrender.com` for the website and the API. Your PC can be off.

```
Browser ──https──▶ Render ──▶ fieldops (web service: API + website) ──▶ fieldops-db (PostgreSQL)
                                   └──▶ disk /var/data (product images, sign-in keys)
```

**Cost** (check render.com/pricing; roughly, at the time of writing): web service *Starter* about
US$7/month, PostgreSQL *Basic 256 MB* about US$6–7/month, 1 GB disk about US$0.25/month.
A card is needed. The free plans don't fit: a free web service has no disk (images and sign-ins
would be lost on every restart) and a free database expires.

## 1. Create the Render account (5 min)

1. Go to **render.com** → **Get Started** → **Sign up with GitHub** (use the account that owns
   the FieldOps repository).
2. Allow Render to access the **FieldOps** repository when GitHub asks ("Only select repositories"
   → FieldOps). It only needs read access to build the app.
3. **Account settings → Billing**: add a card.

## 2. Create everything from the Blueprint (5 min + ~15 min build)

1. Dashboard → **New** → **Blueprint**.
2. Pick the **FieldOps** repository, branch **main**. Render reads `render.yaml` and lists:
   `fieldops` (web service), `fieldops-db` (database), and the disk.
3. It asks for the two values marked `sync: false`:
   - **Seed__ManagerEmail**: your email, the first manager's sign-in.
   - **Seed__ManagerPassword**: a **new** strong password (8+ characters, upper case, lower case,
     a digit). Not one that was ever written in a chat or a file. Keep it in a password manager.
4. **Apply** (or **Create**). Render creates the database, then builds the app. The first build takes
   about 10–20 minutes. Watch it under the **fieldops** service → **Events / Logs**.

What happens on each deploy: build → **pre-deploy** runs the database migrations
(`/app/render-migrate.sh`) → the new version starts → the old one stops. If the migrations fail, the
new version doesn't start and the old one keeps running.

## 3. Open your app

On the **fieldops** service page, the address is at the top, e.g. `https://fieldops-xxxx.onrender.com`.
Open it and sign in with the email and password from step 2. The database is **new and empty**:
add stores, products and employees in the app.

## Updating

Push (or merge) to `main` on GitHub → Render deploys automatically (`autoDeploy: true`). Migrations run
by themselves in the pre-deploy step. Sign-ins and images are kept (they're on the disk).

## Backups

- **Database:** paid Render PostgreSQL plans keep automatic backups; see the database's **Recovery** tab
  (point-in-time recovery). You can also download an export there.
- **Images:** they're on the service's disk; Render takes daily disk snapshots (service → **Disks**).

## Product images in S3 instead (optional, later)

Add these on the **fieldops** service → **Environment**, then save (Render redeploys):
`Storage__Provider` = `S3`, `Storage__S3__BucketName`, `Storage__S3__Region`,
`Storage__S3__AccessKeyId`, `Storage__S3__SecretAccessKey` (Cloudflare R2 also needs
`Storage__S3__ServiceUrl`). The API refuses to start if one is missing, and the log says which.

## Troubleshooting

| Symptom | What to check |
|---|---|
| Blueprint says a plan or field is invalid | Render's plans change now and then: pick the closest plan in the form (web: a paid plan with disk support; database: the smallest paid plan), keep region **Frankfurt** for both |
| Deploy fails in **pre-deploy** | The log shows the psql error; the previous version is still running |
| Deploy fails with "health check" | Logs of the new version: usually a missing setting (e.g. `Seed__ManagerPassword`) |
| Can't sign in with the seed manager | The password must have upper case, lower case and a digit, 8+ characters; the manager is only created when no manager exists yet |
| Images disappear after a deploy | The disk isn't attached: service → **Disks** must show `/var/data` |
