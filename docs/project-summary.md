# FieldOps MVP: summary

What was delivered, what it doesn't do yet, and what to build next.

## Completed features

**Manager (desktop or phone)**
- **Sign in / sign out.** Wrong passwords are refused, and the account locks for 15 minutes after
  5 wrong attempts.
- **Stores:** create, edit, search and filter (city, active), activate and deactivate. Stores are
  never deleted. The same store can't be registered twice, ignoring upper/lower case.
- **Products:** create and edit. The SKU is stored in upper case and can't be changed later.
  Search, filter by category or active, activate and deactivate.
  **Import from Excel** (Products → Import from Excel): pick an `.xlsx` file (first sheet, headings
  Sku, Name, Brand, Category; up to 1000 rows, 2 MB). The browser shows a preview with the problems
  in each row; the server checks every row again and saves all of them or none. The page also lists
  the import history (file, rows, who, when). Imported products carry an **Imported** badge in the
  product list; the badge, and "View products" in the history, list just the products from that import.
  **Product images:** add, replace or remove an image in the New/Edit product dialog (JPG, PNG or WebP
  up to 4 MB, which keeps uploads under Vercel's 4.5 MB request limit; shrunk to 600 × 600 WebP). The product list shows a thumbnail. Images are stored in a
  folder or a private S3 bucket (`Storage:Provider`) and served only to signed-in users.
- **Field employees:** register with an initial password, edit, reset the password, activate and
  deactivate. A deactivated employee can't sign in, and any open session ends within about 1 minute.
- **Visits:**
  - Assign one employee, one store, one day and the products to check.
  - Searchable selects scale to large lists.
  - Reschedule or reassign while the visit is still Assigned.
  - Cancel with a reason; a cancelled visit is never deleted.
  - Filter the list by employee, store, dates and state (Pending, In progress, Overdue, Submitted,
    Cancelled). Filters are kept in the URL.
- **Dashboard** (filter by period, employee, store, state):
  - visit counts per state
  - shelf availability (Available / Low / Out of stock)
  - merchandising issues by category
  - most-often out-of-stock products
  - completion rate per employee
  - every figure links to the matching list
- **Reports:**
  - The list of submitted reports, filtered by dates, employee, store, "has out of stock" and
    "has issues".
  - The full report: product checks with notes, issues, observations and timestamps.
  - A print-friendly layout.

**Field employee (phone first)**
- **My visits:** To do (In progress, Overdue, Upcoming) and History.
- **Start a visit** on or after its planned date.
- **Product checks:**
  - One tap marks Available / Low stock / Out of stock, and each tap is saved straight away as a
    draft.
  - A note is required for Low and Out of stock.
- **Merchandising issues** (shelf placement, pricing label, damaged, expired, promotion not done,
  other), optionally about a specific product.
- **Observations** for the whole visit.
- **Submit:** the server checks that every product is checked and the notes are there. After that
  the report is locked.

**Platform**
- ASP.NET Core 10 Web API with feature folders, and a domain project that holds the visit state machine.
- PostgreSQL 17 through EF Core migrations, applied explicitly (never at startup). Database
  constraints back up the business rules.
- Security:
  - an HttpOnly, SameSite=Strict session cookie
  - role policies
  - ownership checks (another employee's visit returns 404)
  - a CSRF header check
  - optimistic concurrency
  - Problem Details errors
  - no secrets in the repository
- React 19 + TypeScript frontend (Mantine UI) that works on phones. The API serves it, so there's one origin.
- **API documentation:**
  - Swagger UI in Development, showing the descriptions written in the code
  - [`api.md`](api.md) and [`openapi.v1.json`](openapi.v1.json)
- **Docker Compose** setup (PostgreSQL + API + a one-off migration job).
- **One-click demo** (`Demo:Enabled`, off by default) for a public showcase link: the login page offers
  **Try as Manager** and **Try as Field employee**, which sign in to shared demo accounts without a
  password. The first demo sign-in of each day replaces all business data with fresh sample data
  (stores, products, three employees, visits for that day, an overdue one, submitted reports with
  issues, cancelled visits), built with the same domain rules as real data. See
  [`deployment-vercel.md`](deployment-vercel.md) §6.
- **Automated tests:**
  - backend: 40 unit tests and 153 integration tests (real HTTP, real PostgreSQL)
  - frontend: 63 component tests
  - browser: 36 Playwright tests (desktop + phone), including the full ABC Supermarket scenario and
    the security checks

  See [`phase6-verification.md`](phase6-verification.md).

### Spec deliverables (requirements §16) → where they are

| # | Deliverable | Where |
|---|---|---|
| 1 | Business requirements and workflow | `requirements.md`, `architecture.md` §1, §5, §6 |
| 2 | Architecture diagram | `architecture.md` §2 |
| 3 | Database ER diagram | `architecture.md` §4 |
| 4 | React + TypeScript frontend | `web/` |
| 5 | ASP.NET Core Web API | `src/FieldOps.Api` |
| 6 | PostgreSQL schema and EF Core migrations | `src/FieldOps.Api/Data/Migrations`, `database/` |
| 7 | Authentication and role-based authorization | `architecture.md` §7; `security.spec.ts`, integration tests |
| 8 | Store and employee management | Stores, Products, Employees screens |
| 9 | Visit assignment and execution | Visits (manager), My visits (employee) |
| 10 | Product inspection and stock status | My visit screen; reports |
| 11 | Dashboard and visit reports | Dashboard, Reports |
| 12 | Automated tests for critical workflows | `tests/`, `web/src/**/*.test.tsx`, `web/e2e/` |
| 13 | Swagger / OpenAPI | `/swagger` in Development; `api.md` |
| 14 | Local setup and run instructions | `README.md` |
| 15 | End-to-end demonstration with persisted data | `web/e2e/abc-scenario.spec.ts`, `phase6-verification.md` |
| 16 | Summary, limitations, future improvements | this file |

## Known limitations

- **Deactivation is not instant.** A deactivated employee's open session keeps working for up to
  about 1 minute (the security stamp is re-checked every minute).
- **One test gap:** the rollback path of employee creation (user + role in one transaction) is not
  covered by a test.
- **Large JS bundle.** It's over 500 kB because there's no code splitting yet, so the first load
  on a slow phone connection takes longer.
- **Tall filters on phones.** The visit-list filters take a lot of space; a collapsible "Filters"
  panel was suggested.
- **The dashboard isn't live.** It refreshes when the page opens or the window regains focus.
- **No HTTPS in the Docker setup.** It serves plain HTTP on `localhost:8080` only. Real use needs an
  HTTPS reverse proxy in front, with `BEHIND_PROXY=true`. Until then, the API logs "Failed to
  determine the https port for redirect" at startup; that's expected.
- **Sign-in keys are not encrypted at rest.** The keys that sign session cookies are stored in the
  `keys` volume, protected only by file permissions (the API logs "No XML encryptor configured").
  For production, encrypt them with a certificate (`ProtectKeysWithCertificate`) or use a key vault.
- **Swagger UI is only available in Development.** In other environments use `docs/api.md`.
- **No self-service password reset by email.** The manager resets passwords. There's also no
  multi-factor sign-in.
- **No exports or shelf photos.** Reports can't be exported (CSV/Excel), and employees can't attach
  shelf photos to a visit.
- **Product images only in the product dialog and list.** The employee's visit screen and the
  manager's visit/report pages don't show them yet. The Excel import can't carry images (add them
  in Edit). Switching `Storage:Provider` doesn't move images already stored (copy them once, e.g.
  `aws s3 sync`; the folder layout matches the bucket keys).
- **Product import only creates products.** It never updates existing ones: a SKU that already
  exists rejects the whole import. Only `.xlsx` is accepted (not `.xls` or CSV). The Excel file is
  read in the browser and never uploaded or stored; only its name goes into the import history.
  Products imported before the import link existed (migration `LinkProductsToImports`) show no badge.
- **Single business time zone** (`Business:TimeZone`, Asia/Riyadh by default) for "today" and
  "overdue".
- **No offline mode.** The employee needs a connection to save each product check.
- **Browser tests leave their data behind.** They write their test data into the database they run
  against (unique names, never deleted).
- **The demo wipes everything except managers.** With `Demo:Enabled=true`, the first demo sign-in of
  each day deletes all stores, products, employees and visits, so the setting is only for a showcase
  deployment. Visitors share the data until the next reset and can see each other's changes; a visitor
  who is signed in across midnight (Riyadh) may find their sample data replaced.
- **Demo visitors can upload files.** Product images (up to 4 MB each) and Excel imports are not
  limited further; the daily reset removes them, but a determined visitor could fill a small free
  database within a day.

## Recommended future improvements

In rough priority order:

1. **HTTPS deployment recipe:** a reverse proxy (e.g. Caddy or nginx) with certificates, in front of
   the API, plus health checks (`/health`) for the container platform.
2. **CI pipeline** (e.g. GitHub Actions) running build, unit, integration (Testcontainers), Vitest and
   Playwright on every pull request.
3. **Phone usability:**
   - a collapsible filters panel
   - code splitting to shrink the first download
4. **Offline-tolerant visit execution:** queue product checks while there's no signal and send
   them later. The ordered mutation `scope` already used for saves is a good starting point.
5. **Shelf photos** attached to product checks and issues (object storage, size limits, virus scan).
6. **Exports:** CSV/Excel of reports and dashboard figures; scheduled summary emails for managers.
7. **Account features:**
   - password reset by email
   - optional multi-factor sign-in
   - an audit log of who changed what
8. **Live dashboard** (SignalR or periodic refresh) and alerts for overdue visits.
9. **Multi-client / multi-region:** per-client product lists and per-store time zones.
10. **Test-data hygiene:** run the e2e suite against a disposable database (e.g. the Docker setup) and
    reset it between runs.
