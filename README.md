# FieldOps: Field Execution & Merchandising Management (MVP)

A manager assigns store visits to field employees. On the day, the employee opens the visit on their
phone, checks every product on the shelf (Available / Low stock / Out of stock), reports issues and
submits. The manager follows everything on a dashboard and reads the submitted reports.

**Stack:**
- ASP.NET Core 10 Web API, EF Core 10, PostgreSQL 17
- React 19 + TypeScript (Vite, Mantine, TanStack Query)
- Tests: xUnit, Vitest, Playwright

| Read next | |
|---|---|
| [docs/fieldops-complete-guide.md](docs/fieldops-complete-guide.md) ([PDF](docs/FieldOps-Complete-Guide.pdf)) | **Start here:** beginner's guide to the whole app with screenshots — every menu, API, table and rule |
| [docs/architecture.md](docs/architecture.md) | Architecture, folder structure, ER diagram, visit lifecycle, security model |
| [docs/api.md](docs/api.md) | API reference (also Swagger UI at `/swagger` in Development) |
| [docs/project-summary.md](docs/project-summary.md) | Features, known limitations, future improvements |
| [docs/git-workflow.md](docs/git-workflow.md) | Branches, commits, pull requests |
| [docs/phase6-verification.md](docs/phase6-verification.md) | End-to-end test results |
| [docs/requirements.md](docs/requirements.md) | Original specification |

All commands below are **PowerShell, run from the repository root**, unless they say `cd web`.

---

## 1. Prerequisites

| Tool | Version | Check |
|---|---|---|
| .NET SDK | 10.0.100 or later 10.0.x (`global.json` allows newer feature bands) | `dotnet --list-sdks` |
| EF Core CLI | 10.0.12 | `dotnet tool update --global dotnet-ef --version 10.0.12`, then `dotnet ef --version` |
| PostgreSQL | 17 | `psql --version` |
| Node.js | 22.22 or later (24 LTS recommended) | `node --version` |
| Docker Desktop | optional: integration tests without a local database, or the Docker setup (§9) | `docker version` |

## 2. PostgreSQL setup

Install PostgreSQL 17 (Windows installer from postgresql.org; keep port 5432). Then create a database
and a login for the app. In **psql** or pgAdmin, connected as `postgres`:

```sql
CREATE ROLE fieldops LOGIN PASSWORD 'choose-a-strong-password';
CREATE DATABASE fieldops_dev OWNER fieldops;
```

The app never creates or changes tables at startup. The schema comes from EF Core migrations (§4).

## 3. Configuration

Settings come from `appsettings.json` < `appsettings.{Environment}.json` < **user-secrets** (Development) <
**environment variables**. Secrets are never stored in the repository.

In development, store the secrets with user-secrets (saved under `%APPDATA%\Microsoft\UserSecrets`,
outside the repo):

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=fieldops_dev;Username=fieldops;Password=YOUR_DB_PASSWORD" --project src\FieldOps.Api
dotnet user-secrets set "Seed:ManagerPassword" "YOUR_MANAGER_PASSWORD" --project src\FieldOps.Api
```

(In Visual Studio: right-click **FieldOps.Api → Manage User Secrets**.)

| Setting | Env var form | Default | Purpose |
|---|---|---|---|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` | — (required) | PostgreSQL connection string |
| `Seed:ManagerEmail` | `Seed__ManagerEmail` | `manager@fieldops.local` in Development | First manager account, created at startup **only if no manager exists** |
| `Seed:ManagerPassword` | `Seed__ManagerPassword` | — | Its password: 8+ characters, with an upper-case letter, a lower-case letter and a digit |
| `Seed:ManagerName` | `Seed__ManagerName` | `Operations Manager` | Its display name |
| `Business:TimeZone` | `Business__TimeZone` | `Asia/Riyadh` | Decides "today" (start allowed, overdue, planned date not in the past) |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins__0` … | empty | Only needed if the frontend is served from another origin |
| `DataProtection:KeysPath` | `DataProtection__KeysPath` | user profile | Folder for the keys that encrypt the session cookie; set it in containers so sign-ins survive a redeploy |
| `DataProtection:StoreInDatabase` | `DataProtection__StoreInDatabase` | `false` | `true` keeps those keys in the database instead (hosts with no permanent disk, e.g. Vercel, Render free) |
| `ForwardedHeaders:Enabled` | `ForwardedHeaders__Enabled` | `false` | `true` only behind an HTTPS reverse proxy that is the sole way to reach the API |
| `Demo:Enabled` | `Demo__Enabled` | `false` | `true` adds **Try as Manager / Try as Field employee** buttons to the login page (shared demo accounts, no password). **The first demo sign-in of each day deletes all stores, products, employees and visits** and loads fresh sample data; manager accounts are kept. Only for a public showcase, never with real data |
| `Storage:Provider` | `Storage__Provider` | `Local` | Where product images go: `Local` (a folder), `S3` (a private bucket) or `Database` (a table; for hosts with no permanent disk). The API always serves them. Checked at startup |
| `Storage:LocalPath` | `Storage__LocalPath` | `App_Data/files` under the API folder | The folder for `Local`; `/files` (a volume) in Docker. Back it up with the database |
| `Storage:S3:BucketName` | `Storage__S3__BucketName` | — | Bucket for `S3` (keep it private) |
| `Storage:S3:Region` | `Storage__S3__Region` | — | AWS region, e.g. `me-south-1` |
| `Storage:S3:ServiceUrl` | `Storage__S3__ServiceUrl` | empty | Only for S3-compatible services (Cloudflare R2, MinIO); empty for AWS |
| `Storage:S3:AccessKeyId` / `SecretAccessKey` | `Storage__S3__AccessKeyId` / `Storage__S3__SecretAccessKey` | empty | **Secret**: user-secrets or env vars only. Empty = default AWS credentials (e.g. an IAM role) |
| `ASPNETCORE_ENVIRONMENT` | — | `Production` (`Development` via launch profiles) | Development turns on Swagger UI and sample products. Production/Staging turn on HTTPS redirection, HSTS and Secure cookies. |

The frontend dev server reads one variable: `FIELDOPS_API_URL` (default `http://localhost:5180`), which
says where to proxy `/api`.

## 4. Database migrations (EF Core)

```powershell
dotnet ef database update --project src\FieldOps.Api                 # create / upgrade the schema
dotnet ef migrations list --project src\FieldOps.Api                  # what exists, what's applied

# After changing an entity or configuration:
dotnet ef migrations add <Name> --project src\FieldOps.Api --output-dir Data\Migrations

# SQL for a DBA or a server without the .NET SDK (safe to run twice):
dotnet ef migrations script --idempotent --project src\FieldOps.Api --output database\initial-create.sql
```

If the API starts while migrations are pending, it logs a warning and skips seeding. Run
`dotnet ef database update`, then restart the API.

## 5. Run the backend

```powershell
dotnet restore
dotnet build
dotnet run --project src\FieldOps.Api --launch-profile http      # http://localhost:5180
```

- **Swagger UI:** http://localhost:5180/swagger. Call `POST /api/auth/login` with the manager's email
  and the seed password; after that the cookie and the CSRF header are sent automatically.
- **HTTPS profile:** `--launch-profile https` serves https://localhost:7180 as well. Trust the dev
  certificate once with `dotnet dev-certs https --trust`.
- **Sample products:** in Development the API seeds five sample products (water, juice, chips, soap,
  rice). Stores, employees and visits are created by you; that's the ABC Supermarket scenario.

## 6. Run the frontend

**Development** (hot reload). The API must be running on port 5180:

```powershell
cd web
npm install          # first time, and after package.json changes
npm run dev          # http://localhost:5173 (Vite proxies /api to the API)
```

Sign in as `manager@fieldops.local` with the seed password. To try the employee side, register an
employee and sign in as them in a private window.

**Production build.** The API serves the built app from one origin:

```powershell
cd web
npm run build        # type-checks, then writes the app to src\FieldOps.Api\wwwroot
cd ..
dotnet run --project src\FieldOps.Api --launch-profile http      # app + API on http://localhost:5180
```

## 7. Tests

```powershell
# Backend unit tests (no database)
dotnet test tests\FieldOps.UnitTests

# Backend integration tests: real HTTP + real PostgreSQL. Each run creates its own database and drops it.
#   Option A: Docker running → a throwaway postgres:17 container
dotnet test tests\FieldOps.IntegrationTests
#   Option B: local PostgreSQL. Use a login that may CREATE DATABASE (e.g. postgres), connected to "postgres".
$env:FIELDOPS_TEST_ADMIN_CONNECTION = "Host=localhost;Port=5432;Username=postgres;Password=YOUR_PASSWORD;Database=postgres"
dotnet test tests\FieldOps.IntegrationTests

# Frontend
cd web
npm run typecheck    # app, config and e2e specs
npm run lint         # oxlint
npm test             # Vitest + React Testing Library
```

**Browser tests (Playwright).** These drive a real browser against the real API and database, on a
desktop screen and a Pixel 7 phone:

```powershell
cd web
npx playwright install chromium                       # first time only
$env:E2E_MANAGER_PASSWORD = "<the Seed:ManagerPassword>"
npm run e2e                                           # API on :5180 must be running; Vite starts by itself

# Against the production build served by the API instead of Vite:
npm run build
$env:E2E_BASE_URL = "http://localhost:5180"; npm run e2e
```

| Variable | Purpose |
|---|---|
| `E2E_MANAGER_EMAIL` / `E2E_MANAGER_PASSWORD` | The seeded manager (email defaults to `manager@fieldops.local`) |
| `E2E_BASE_URL` | Test an already-running server (e.g. `http://localhost:5180`, or `:8080` for Docker) |
| `E2E_WORKERS` | Parallel browsers (default 1; raise it on a powerful machine) |
| `PLAYWRIGHT_CHROMIUM_PATH` | Use an already-installed Chromium |

> The browser tests **create data** (stores, employees, visits with random names) in whatever database
> the API uses. Use a development or Docker database, never real data. `e2e/demo.spec.ts` runs only when
> the server has `Demo:Enabled=true`, and then its first demo sign-in of the day wipes the business data.

## 8. API documentation

- **Swagger UI:** `/swagger`, in Development only.
- **Reference:** [docs/api.md](docs/api.md) covers the rules that apply to every endpoint (sign-in,
  roles, CSRF header, error format, paging), then each endpoint with its fields and status codes.
- **Raw OpenAPI document:** [docs/openapi.v1.json](docs/openapi.v1.json). To regenerate it, run the API
  in Development and save http://localhost:5180/openapi/v1.json.

## 9. Docker (optional)

Runs PostgreSQL and the API (serving the built app) in containers. You don't need .NET, Node or
PostgreSQL installed, only Docker Desktop.

```powershell
copy .env.example .env          # then set POSTGRES_PASSWORD and SEED_MANAGER_PASSWORD in .env
docker compose --profile tools build   # both images; first time and after code changes (a few minutes)
docker compose up -d db
docker compose run --rm migrate # apply migrations (explicit step, like dotnet ef database update)
docker compose up -d api        # http://localhost:8080
```

Sign in as `manager@fieldops.local` (or `SEED_MANAGER_EMAIL`) with `SEED_MANAGER_PASSWORD`.

| Command | What it does |
|---|---|
| `docker compose logs -f api` | Follow the API's logs (JSON) |
| `docker compose ps` | What's running |
| `docker compose down` | Stop and remove the containers; **data and sign-in keys are kept** (volumes) |
| `docker compose down -v` | Also **delete the database** and keys |
| After pulling new code | `docker compose --profile tools build`, `docker compose run --rm migrate`, `docker compose up -d api` |
| Run the browser tests against it | in `web`: `$env:E2E_BASE_URL="http://localhost:8080"; $env:E2E_MANAGER_PASSWORD="<from .env>"; npm run e2e` |

What the containers do:
- **db:** PostgreSQL 17. It isn't published to your computer, so it won't clash with a local PostgreSQL on 5432.
- **migrate:** applies an idempotent SQL script generated from the migrations when the image is built.
- **api:** runs as a non-root user in the Production environment. Sign-in keys are kept in the `keys` volume.

Port 8080 is bound to this computer only, and the containers serve plain HTTP. **To put it on a
network, place an HTTPS reverse proxy in front of the API and set `BEHIND_PROXY=true` in `.env`.**

**Putting FieldOps online:** [docs/deployment-vercel.md](docs/deployment-vercel.md) (Vercel + Neon, free
plans), [docs/deployment-render.md](docs/deployment-render.md) (Render) or
[docs/deployment.md](docs/deployment.md) (your own server with automatic HTTPS). For a public portfolio
link that visitors can try without an account, see "One-click demo" in the Vercel guide.

## 10. Project status

The MVP was built in seven phases: analysis, architecture, database, backend, frontend, end-to-end
verification, and documentation & deployment preparation. For what works, what doesn't yet and what
to build next, see [docs/project-summary.md](docs/project-summary.md).

## Package versions

NuGet versions are pinned in `Directory.Packages.props`, and transitive versions are locked in each
project's `packages.lock.json`. npm versions are locked in `web/package-lock.json`.

| Package | Version |
|---|---|
| Npgsql.EntityFrameworkCore.PostgreSQL (Npgsql 10.0.3) | 10.0.3 |
| Microsoft.EntityFrameworkCore (.Design, .Relational) | 10.0.12 |
| EFCore.NamingConventions | 10.0.1 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.12 |
| Microsoft.AspNetCore.OpenApi | 10.0.12 |
| Swashbuckle.AspNetCore.SwaggerUI | 10.3.0 |
| xunit / xunit.runner.visualstudio | 2.9.3 / 3.1.5 |
| Microsoft.NET.Test.Sdk | 18.10.1 |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.12 |
| Microsoft.Extensions.TimeProvider.Testing | 10.10.0 |
| Testcontainers.PostgreSql | 4.16.0 |
