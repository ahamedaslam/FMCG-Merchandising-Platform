# FieldOps — instructions for Claude Code

Field Execution & Merchandising Management System (MVP). A manager assigns store visits to field
employees; an employee executes the visit on a phone (checks products, reports issues, submits);
the manager reviews dashboard and reports. Full requirements: `docs/requirements.md` (the original
spec — read it before changing scope). The developer is learning: explain changes in simple English.

## Working rules (from the spec — always apply)
- Work in phases; **do not start the next phase until the user approves the current one.**
- **Never claim code or tests work unless you actually ran them.** Report exact commands and results.
- Business rules are enforced **on the server**. The UI only mirrors them for convenience.
- No hardcoded secrets, passwords or connection strings. Secrets come from user-secrets / env vars.
- Never run destructive test operations against real data. Integration tests create and drop their own DB.
- Prefer small, verified steps: change → typecheck/lint → tests → (UI) look at it.

## Phase status
1 Analysis ✅ · 2 Architecture ✅ · 3 Database ✅ · 4 Backend ✅ · 5 Frontend ✅ · 6 End-to-end integration ✅
(approved 2026-10-10; results: `docs/phase6-verification.md`) · **7 Docs & deployment — done, awaiting user approval**
After Phase 7 the MVP is complete. New work = a new, user-requested change; start from `docs/project-summary.md`
("Recommended future improvements") and follow `docs/git-workflow.md` (branch per change, all checks green).

## Stack (versions pinned; don't upgrade casually)
- Backend: .NET 10, ASP.NET Core Web API, EF Core 10.0.12 + Npgsql 10.0.3, EFCore.NamingConventions
  (snake_case), ASP.NET Identity with **cookie** auth, Swashbuckle UI. Versions: `Directory.Packages.props`
  (central package management, lock files, warnings as errors).
- DB: PostgreSQL 17. Migrations in `src/FieldOps.Api/Data/Migrations`, applied **explicitly** (never at startup).
- Frontend (`web/`): React 19, TypeScript ~6, Vite 8, React Router 8, TanStack Query 5, React Hook Form + Zod 4,
  Mantine 9 (UI library). Node ≥ 22.22 (use Node 24 LTS). Lint: oxlint.
- Tests: xUnit (unit + integration with WebApplicationFactory), Vitest + Testing Library, Playwright.

## Layout
```
src/FieldOps.Domain/        Entities + rules with no DB access. Visit aggregate = the state machine.
src/FieldOps.Api/
  Common/                   CurrentUser, BusinessClock (Asia/Riyadh "today"), CSRF middleware,
                            GlobalExceptionHandler (Problem Details), paging
  Data/                     AppDbContext, entity configurations, DataSeeder, Migrations
  Features/<Feature>/       Controller + Service + DTOs per feature: Auth, Stores, Products, Employees,
                            Visits (manager), MyVisits (employee), Dashboard, Reports
tests/FieldOps.UnitTests/         Domain rules (state machine, validation)
tests/FieldOps.IntegrationTests/  Real HTTP against real PostgreSQL (Testcontainers or local server)
web/src/api/                fetch client (CSRF header, Problem Details → ApiError, 401 handling)
web/src/features/<feature>/ pages + api hooks + tests per feature
web/src/components/         shared UI (list filters in URL, RemoteSelect, badges, states)
web/e2e/                    Playwright specs + support.ts helpers
database/                   Reference SQL (schema, scenario walk-through)
```

## Architecture decisions (keep them)
- Modular monolith, feature folders, **no repository pattern**: services use `AppDbContext` directly.
- `VisitStatus` is stored (Assigned, InProgress, Submitted, Cancelled). `VisitState` (Pending, InProgress,
  Overdue, Submitted, Cancelled) is **derived, never stored**: `VisitStates.Classify` in C#, mirrored in SQL by
  `WhereState`. Overdue = not submitted/cancelled and planned date < today (Riyadh).
- Optimistic concurrency with PostgreSQL `xmin`; child changes call `Touch()` on the visit.
- Errors are RFC 7807 Problem Details everywhere (400 validation, 403, 404, 409 conflict/business rule).
- Auth: Identity cookie, HttpOnly, SameSite=Strict, 8h sliding. Fallback policy = authenticated;
  `ManagerOnly` / `EmployeeOnly` policies. Unsafe `/api` requests must send header `X-FieldOps-Client` (CSRF).
- **Ownership:** employee endpoints (`/api/my/visits`) filter by `currentUser.Id` from the cookie, never from
  the request; another employee's visit returns **404**. Tests prove this.
- The API serves the built SPA from `wwwroot` (`npm run build` writes there) → one origin, no CORS needed.
- Frontend: TanStack Query is the only server-state store; list filters live in URL search params;
  mutations on one employee visit share `scope` so taps save in order.
- Deployment settings, both off unless configured: `DataProtection:KeysPath` (cookie keys survive container
  redeploys) and `ForwardedHeaders:Enabled` (only behind an HTTPS proxy that is the sole entry point).
- Hosting: **Vercel** Container runtime (Beta) from `Dockerfile.vercel` (chiseled-extra image, port 8080, images +
  sign-in keys in the DB, Neon PostgreSQL; guide `docs/deployment-vercel.md`). Vercel refuses requests > 4.5 MB,
  hence the 4 MB image limit. `render.yaml` + `./Dockerfile` (last stage = Render) remain as an alternative.
- One-click demo (`Demo:Enabled`, default off; `Features/Demo`): anonymous `POST /api/demo/sign-in` signs in to
  shared demo accounts (fixed emails, random unknown passwords; `EmployeeService` refuses to edit/deactivate/
  reset the demo employee → 409). The first demo sign-in of a Riyadh day inserts a `demo_resets` row (PK = day,
  so concurrent sign-ins reset once) and, in the same transaction, deletes ALL business data except managers and
  the demo employee, then seeds samples through the domain methods. Tests: `DemoApiFactory` (own DB/collection).
- Enums are strings on the wire. The string-enum converter is registered for BOTH controllers (`AddJsonOptions`)
  and `ConfigureHttpJsonOptions` (what the OpenAPI generator reads); keep them in step.
- XML doc comments (`///`) on controllers/DTOs are published in OpenAPI → Swagger. `docs/api.md` is generated
  from `/openapi/v1.json`; regenerate it when endpoints change.

## Business rules (BR-n are referenced in code comments)
BR-1 assign only active stores/employees/products · BR-2 planned date not in the past · BR-3 one non-cancelled
visit per employee+store+day (partial unique index) · BR-4 at least one product · BR-5 reschedule/reassign
only while Assigned · BR-6 only the assigned employee executes · BR-7 start from Assigned, not before the
planned date · BR-8 draft-save product checks while InProgress · BR-9 Low/Out of stock need a note ·
BR-10 submit requires every product checked, then the visit is locked forever · BR-11 cancel from
Assigned/InProgress with a reason, never delete · BR-12 deactivate master data, never delete ·
BR-13 deactivated employee can't sign in · BR-14 identity comes from the session only.

## Commands (PowerShell, from the repo root)
```powershell
# Database (secrets via: right-click FieldOps.Api → Manage User Secrets, or dotnet user-secrets set ...)
#   "ConnectionStrings:Default" = "Host=localhost;Port=5432;Database=fieldops_dev;Username=postgres;Password=..."
#   "Seed:ManagerPassword"      = first manager's password (manager@fieldops.local)
dotnet ef database update --project src\FieldOps.Api
dotnet ef migrations add <Name> --project src\FieldOps.Api --output-dir Data\Migrations

dotnet build
dotnet run --project src\FieldOps.Api --launch-profile http     # API + Swagger on http://localhost:5180
dotnet test tests\FieldOps.UnitTests
$env:FIELDOPS_TEST_ADMIN_CONNECTION = "Host=localhost;Port=5432;Username=postgres;Password=...;Database=postgres"
dotnet test tests\FieldOps.IntegrationTests                     # or with Docker running, no env var needed

cd web
npm install
npm run dev          # http://localhost:5173, proxies /api → :5180
npm run typecheck; npm run lint; npm test
npx playwright install chromium                                  # once
$env:E2E_MANAGER_PASSWORD = "<seed manager password>"; npm run e2e   # needs the API running
$env:E2E_BASE_URL = "http://localhost:5180"; npm run e2e            # against the production build (after npm run build)
npm run build        # production build into src/FieldOps.Api/wwwroot
cd ..

# Docker (secrets in .env, git-ignored; template .env.example). App on http://localhost:8080
docker compose --profile tools build      # plain "build" skips the migrate image (it's in the tools profile)
docker compose up -d db
docker compose run --rm migrate           # explicit migration step (idempotent SQL generated at build time)
docker compose up -d api
```
E2E tests create stores/employees/visits with unique names in the database the API points at — use a
development database, never real data.

## Last verified state (end of Phase 7, 2026-10-10, on the developer's Windows PC)
40 unit + 153 integration tests (backend), 63 Vitest tests, tsc (incl. e2e/) and oxlint clean, build 0 warnings.
Playwright 31 passed + 5 skipped (API-only checks run on desktop only) against: the Vite dev server (Phase 6),
the production build served by the API (:5180), and the Docker Compose setup (:8080, fresh database).
Docker: migrate is idempotent (ran 3×); a session cookie survives `up -d --force-recreate api` (keys volume).
Checking cookies by hand: use curl.exe — Windows PowerShell 5.1 silently drops a manual Cookie header.
This PC is slow: Playwright runs 1 worker (`E2E_WORKERS` to change), 90 s test / 10 s expect timeouts;
Vitest 20 s test timeout and 5 s Testing Library wait. Don't lower these without re-running here.

## Documentation (Phase 7)
README.md (setup, config table, migrations, run, tests, Docker) · docs/architecture.md (diagrams, ERD,
lifecycle, security) · docs/api.md + openapi.v1.json · docs/git-workflow.md · docs/project-summary.md
(features, **known limitations**, future improvements) · docs/phase6-verification.md.
Keep README's config table and project-summary's limitations current when behaviour changes.
