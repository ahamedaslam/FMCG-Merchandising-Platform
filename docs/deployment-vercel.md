# Deploying FieldOps on Vercel (one HTTPS address, free plans)

Vercel (vercel.com) builds the app from GitHub with Docker, using [`Dockerfile.vercel`](../Dockerfile.vercel),
and runs it as a container. The database is PostgreSQL from Neon (neon.tech). Result: one address such
as `https://fieldops-xxxx.vercel.app` for the website and the API. Your PC can be off.

```
Browser ──https──▶ Vercel ──▶ FieldOps container (API + website) ──▶ Neon (PostgreSQL)
                                     product images + sign-in keys ──┘ (kept in the database)
```

(The Render setup in [deployment-render.md](deployment-render.md) still works too. You only need one.)

**What the free plans give you** (Vercel Hobby + Neon Free):

| | |
|---|---|
| Cost | US$0 |
| Sleep | The app stops after 5 minutes without visitors; the next visit starts it again (a few seconds). The Neon database also pauses after 5 idle minutes and wakes on the first query |
| Database | Neon Free: 1 GB of data, 100 compute-hours a month. It is **not** deleted after 30 days (unlike Render's free database) |
| Uploads | Vercel refuses any request over 4.5 MB, so product images are limited to **4 MB** |
| Usage limits | Hobby includes 4 hours of active CPU a month. If a project goes over, Vercel can pause it |
| Who may use it | Hobby is for personal, non-commercial use. For a real company, use Vercel **Pro** |
| Status | Vercel's Container runtime (what runs our .NET app) is still **Beta** |

## 1. Create the database on Neon (5 min)

1. Go to **neon.tech** → **Sign up** → **Continue with GitHub**.
2. Create a project: name `fieldops`, **Postgres 17**, region **AWS Europe Central 1 (Frankfurt)**.
   Frankfurt is close to Saudi Arabia, and Vercel can run the app there too (step 4).
3. On the project dashboard click **Connect**:
   - turn **Connection pooling off** (the app keeps its own pool, and migrations need a direct connection)
   - pick **.NET** in the list and copy the connection string. It looks like
     `Host=ep-….eu-central-1.aws.neon.tech;Database=neondb;Username=neondb_owner;Password=…;SSL Mode=…`
   - if you only see a `postgresql://…` address, build the string from its parts:
     `Host=<host>;Database=<database>;Username=<user>;Password=<password>;SSL Mode=VerifyFull`

   The string contains the database password: keep it in a password manager. Never put it in a file in
   the repository or in a chat.

## 2. Create the tables (from your PC, 2 min)

Vercel never changes the database. You apply the migrations yourself, as everywhere in this project.
PowerShell, from the repository root:

```powershell
$conn = Read-Host "Neon connection string"     # paste it here; this keeps it out of the command history
dotnet ef database update --project src\FieldOps.Api --connection $conn
Remove-Variable conn
```

It ends with `Done.`. It is safe to run again: migrations that are already applied are skipped.

## 3. Create the Vercel project (5 min + about 10–15 min build)

1. Go to **vercel.com** → **Sign Up** → **Hobby** → **Continue with GitHub** (the account that owns FieldOps).
2. **Add New… → Project** → **Import** the **FieldOps** repository. If it isn't listed, choose
   **Adjust GitHub App Permissions** and allow Vercel to read only that repository.
3. Leave **Root Directory** as `./`. Vercel finds `Dockerfile.vercel` and uses its Container preset;
   there are no build commands to fill in.
4. Open **Environment Variables** and add these four:

   | Name | Value |
   |---|---|
   | `PORT` | `8080` (the port the app listens on; without it Vercel sends traffic to port 80 and every page fails) |
   | `ConnectionStrings__Default` | the Neon connection string from step 1 |
   | `Seed__ManagerEmail` | your email: the first manager's sign-in |
   | `Seed__ManagerPassword` | a **new** strong password: 8+ characters, upper case, lower case and a digit |

   (The other settings, such as images and sign-in keys in the database and trusting Vercel's
   HTTPS proxy, are already set in `Dockerfile.vercel`.)
5. **Deploy**. The first build takes about 10–15 minutes: it builds the React app and the .NET app.

## 4. Two settings, then redeploy

1. **Settings → Functions → Function Region**: choose **Frankfurt, Germany (fra1)**, the same region as
   the database. The default, Washington D.C., would make every database query cross the Atlantic.
2. **Settings → Environment Variables**: edit `ConnectionStrings__Default`, `Seed__ManagerEmail` and
   `Seed__ManagerPassword` so they apply to **Production only** (untick Preview and Development).
   Vercel also builds a *preview* of every other branch you push. Without these values, a preview
   can't reach the real database (it fails to start, which is what we want).
3. **Deployments** → the latest one → **⋯ → Redeploy**. Settings only apply to new deployments.

## 5. Open your app

The project page shows the address under **Domains**, e.g. `https://fieldops-xxxx.vercel.app`. Open it and
sign in with the email and password from step 3. The database is **new and empty**: add stores, products
and employees in the app. (The first manager is created when the app starts and finds no manager.)

## 6. One-click demo for a public link (optional)

To share the address (on a CV, for example) so that visitors can look around without an account:

1. Run step 2 again if you set the database up before this feature existed: the demo needs the
   `demo_resets` table (migration `AddDemoResets`).
2. **Settings → Environment Variables** → add `Demo__Enabled` = `true` (Production) → **Redeploy**.

The login page then shows **Try as Manager** and **Try as Field employee**. A visitor gets the same kind
of session as after a normal sign-in, and every rule still applies (an employee still can't open manager
pages or another employee's visits).

Know this before turning it on:
- **The first demo sign-in of each day (Riyadh time) deletes all stores, products, employees and visits**,
  including ones you added yourself, and loads fresh sample data with visits for that day. Manager
  accounts, yours included, are kept. Use it only on a showcase deployment, never with real data.
- Visitors share the sample data until the next reset, so one visitor may see another's changes.
- The two demo accounts can't be edited, deactivated or given a password, so no visitor can lock the
  others out. They have a random password nobody knows; only the buttons sign in to them.
- The first click of the day takes a few seconds longer: the app wakes up and builds the sample data.
- To turn it off, set `Demo__Enabled` to `false` (or delete it) and redeploy. The data stays as it is.

## Updating

Merge (or push) to `main` on GitHub → Vercel builds and deploys automatically.

If the change adds a **database migration**, run step 2 again **before** merging, so the new version
finds its tables when it starts.

## Trying the Vercel image on your PC (optional)

Docker Desktop running, from the repository root. It needs a PostgreSQL database the container can
reach, with the migrations applied (step 2 with that database's connection string):

```powershell
docker build -f Dockerfile.vercel -t fieldops-vercel .
docker run --rm -p 8080:8080 --read-only --tmpfs /tmp `
  -e ConnectionStrings__Default="Host=host.docker.internal;Port=5432;Database=…;Username=…;Password=…" `
  -e Seed__ManagerEmail=you@example.com -e Seed__ManagerPassword="…" fieldops-vercel
```

`--read-only --tmpfs /tmp` imitates Vercel: the disk is read-only except `/tmp`. The sign-in cookie is
marked Secure, so a browser on `http://localhost:8080` works (browsers treat localhost as secure), but
curl must be told what Vercel's HTTPS proxy would say: `curl.exe -H "X-Forwarded-Proto: https" …`.
The log line "Failed to determine the https port for redirect" is expected here.

## Troubleshooting

Logs: project → **Logs** (runtime) or **Deployments → a deployment → Building** (build).

| Symptom | What to check |
|---|---|
| Every page fails (502, "FUNCTION_INVOCATION_FAILED") | **Logs**. Usually `PORT` is not `8080`, or `ConnectionStrings__Default` is missing or wrong. Fix it, then **Redeploy** |
| Log says "pending migration(s); seeding skipped" | Run step 2, then **Redeploy** |
| Can't sign in with the first manager | 8+ characters with upper case, lower case and a digit. The manager is only created when no manager exists yet; the log says "No manager exists and Seed:… are not configured" if the values are missing |
| Database connection or SSL error in the log | Use the connection string exactly as Neon's **.NET** option gives it, with pooling off |
| Image upload refused | Images over 4 MB are refused; the form says so before uploading |
| No demo buttons on the login page | `Demo__Enabled` must be `true`, then **Redeploy** |
| Demo button shows an error; log mentions `demo_resets` | The table is missing: run step 2, then try again |
| First visit after a break is slow | Normal: the app (and the database) were asleep after 5 minutes without visitors |
| Project paused | Hobby usage limits were exceeded: see **Usage**. Upgrade to Pro or wait for the next month |

## Moving to paid plans

When the app is used for real: Vercel **Pro** (allowed for business use, higher limits) and a paid Neon
plan (Launch, pay as you go). Nothing in the code changes.
