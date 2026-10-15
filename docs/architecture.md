# FieldOps architecture

How the system is built and why. The diagrams use [Mermaid](https://mermaid.js.org/), which GitHub and
VS Code (with a Mermaid preview extension) draw as pictures.

## 1. The business in one paragraph

A **manager** assigns store **visits** to **field employees**. Each visit is for one employee, one store
and one day, and comes with a list of **products** to check. On the day, the employee opens the visit on
their phone, **starts** it, marks every product *Available*, *Low stock* or *Out of stock* (with a note
for the last two), records any merchandising **issues** and general observations, and **submits**. A
submitted report is locked for good. The manager watches progress on the **dashboard** and reads the
submitted **reports**.

## 2. System overview

```mermaid
flowchart LR
  subgraph Browser["Browser (phone or desktop)"]
    SPA["React 19 + TypeScript app<br/>Mantine UI · TanStack Query<br/>React Router · React Hook Form + Zod"]
  end

  subgraph API["ASP.NET Core 10 Web API (one process)"]
    direction TB
    MW["Middleware<br/>exception → Problem Details · auth cookie<br/>CSRF header check · static files"]
    CTRL["Controllers per feature<br/>Auth · Stores · Products · Employees<br/>Visits · MyVisits · Dashboard · Reports"]
    SVC["Feature services<br/>(business rules, queries)"]
    DOM["FieldOps.Domain<br/>Visit state machine, rules"]
    EF["EF Core 10 + Npgsql<br/>AppDbContext"]
    MW --> CTRL --> SVC --> DOM
    SVC --> EF
  end

  DB[("PostgreSQL 17")]

  SPA -- "HTTPS, same origin<br/>JSON + HttpOnly cookie<br/>X-FieldOps-Client header" --> MW
  API -- "serves the built app<br/>from wwwroot" --> SPA
  EF --> DB
```

Key decisions (and why):

| Decision | Why |
|---|---|
| **Modular monolith, feature folders** (`Features/<Feature>/` = controller + service + DTOs) | One deployable unit is simple to run and debug; folders keep features apart. |
| **No repository layer**: services use `AppDbContext` directly | EF Core already *is* a repository + unit of work; another layer would only add code. |
| **Domain project with no database code** | The visit state machine and rules can be unit-tested without a database. |
| **One origin**: the API serves the built React app | The session cookie can be `SameSite=Strict` and no CORS is needed. In development, Vite proxies `/api` to the API to get the same effect. |
| **Cookie auth (ASP.NET Identity)**, not JWT | HttpOnly cookie can't be stolen by JavaScript; sign-out and deactivation take effect on the server. |
| **Business rules on the server** | The UI mirrors them for convenience only; the API is the authority (BR-1 … BR-14). |
| **Errors as Problem Details (RFC 7807)** | One error shape everywhere; the UI shows the server's message. |
| **TanStack Query is the only server-state store** | No hand-written cache; lists refresh after changes. List filters live in the URL so they survive reloads and can be shared. |

## 3. Folder structure

```
FieldOps/
├─ CLAUDE.md                     Working notes for Claude Code (phases, rules, commands)
├─ README.md                     Setup, run, test, Docker
├─ FieldOps.slnx                 Solution (Domain, Api, UnitTests, IntegrationTests)
├─ global.json                   .NET SDK version (10.0.100, newer feature bands allowed)
├─ Directory.Build.props         Shared settings: net10.0, nullable, warnings as errors, lock files
├─ Directory.Packages.props      Every NuGet version in one place (central package management)
├─ Dockerfile / docker-compose.yml / .env.example / .dockerignore
├─ database/
│  ├─ initial-create.sql         Idempotent SQL generated from the EF migrations
│  ├─ schema-reference.sql       Hand-written reference schema (for reading/reviewing)
│  └─ scenario-test.sql          The ABC scenario as SQL, to test constraints directly
├─ docs/
│  ├─ requirements.md            The original specification
│  ├─ architecture.md            This file
│  ├─ api.md / openapi.v1.json   API reference (generated from the API's OpenAPI document)
│  ├─ git-workflow.md            How to work with branches, commits and pull requests
│  ├─ phase6-verification.md     End-to-end verification results
│  └─ project-summary.md         Features, known limitations, future improvements
├─ src/
│  ├─ FieldOps.Domain/Entities/  Store, Product, ProductImport, Visit (+ checks, issues), enums, rules
│  └─ FieldOps.Api/
│     ├─ Program.cs              Composition root: services, middleware pipeline, seeding
│     ├─ Common/                 CurrentUser, BusinessClock (Riyadh "today"), CSRF middleware,
│     │                          GlobalExceptionHandler, paging, roles/policies
│     ├─ Data/                   AppDbContext, entity configurations, DataSeeder, Migrations/
│     ├─ Features/               Auth, Stores, Products, Employees, Visits, MyVisits, Dashboard, Reports
│     └─ wwwroot/                Built React app (output of `npm run build`; not in git)
├─ tests/
│  ├─ FieldOps.UnitTests/        Domain rules and state machine (no database)
│  └─ FieldOps.IntegrationTests/ Real HTTP against a real, throwaway PostgreSQL database
└─ web/                          React + TypeScript frontend
   ├─ src/api/                   fetch client: CSRF header, Problem Details → ApiError, 401 handling
   ├─ src/app/                   providers, routes, layout, navigation
   ├─ src/components/            shared UI: list filters in the URL, RemoteSelect, badges, states
   ├─ src/features/<feature>/    pages + API hooks + Vitest tests per feature
   ├─ src/test/                  Vitest setup and helpers
   └─ e2e/                       Playwright browser tests (+ support.ts helpers)
```

## 4. Database (entity relationship diagram)

Tables are snake_case (EFCore.NamingConventions). Identity's own tables (claims, logins, tokens) are
left out of the picture.

```mermaid
erDiagram
  ASP_NET_USERS ||--o{ ASP_NET_USER_ROLES : has
  ASP_NET_ROLES ||--o{ ASP_NET_USER_ROLES : grants
  ASP_NET_USERS ||--o{ VISITS : "is assigned (employee_id)"
  ASP_NET_USERS ||--o{ VISITS : "created (created_by_id)"
  ASP_NET_USERS |o--o{ VISITS : "cancelled (cancelled_by_id)"
  ASP_NET_USERS ||--o{ PRODUCT_IMPORTS : "imported (imported_by_id)"
  PRODUCT_IMPORTS |o--o{ PRODUCTS : "created (import_id)"
  STORES ||--o{ VISITS : "is visited in"
  VISITS ||--|{ VISIT_PRODUCT_CHECKS : "must check"
  PRODUCTS ||--o{ VISIT_PRODUCT_CHECKS : "is checked in"
  VISITS ||--o{ VISIT_ISSUES : reports
  PRODUCTS |o--o{ VISIT_ISSUES : "may concern"

  ASP_NET_USERS {
    uuid id PK
    varchar full_name
    varchar email "login name, unique"
    boolean is_active "BR-13: inactive can't sign in"
    text security_stamp "changes on deactivation"
  }
  ASP_NET_ROLES {
    uuid id PK
    varchar name "Manager or Employee"
  }
  ASP_NET_USER_ROLES {
    uuid user_id PK, FK
    uuid role_id PK, FK
  }
  STORES {
    int id PK
    varchar name "unique with city + address, case-insensitive"
    varchar address
    varchar city
    varchar contact_name
    varchar contact_phone
    boolean is_active "BR-12: deactivate, never delete"
  }
  PRODUCTS {
    int id PK
    varchar sku "unique, upper case, fixed"
    varchar name
    varchar brand
    varchar category
    boolean is_active
    int import_id FK "null = created on its own"
  }
  PRODUCT_IMPORTS {
    int id PK
    varchar file_name "optional"
    int row_count
    uuid imported_by_id FK
    timestamptz imported_at
  }
  VISITS {
    int id PK
    int store_id FK
    uuid employee_id FK
    date planned_date "BR-2: not in the past"
    varchar status "Assigned, InProgress, Submitted, Cancelled"
    varchar instructions
    varchar employee_notes "observations"
    timestamptz started_at
    timestamptz submitted_at
    timestamptz cancelled_at
    varchar cancellation_reason
    uuid cancelled_by_id FK
    uuid created_by_id FK
    xid xmin "optimistic concurrency"
  }
  VISIT_PRODUCT_CHECKS {
    int id PK
    int visit_id FK "unique with product_id"
    int product_id FK
    varchar stock_status "null until checked"
    varchar note "required for Low/Out of stock at submit"
    timestamptz checked_at
  }
  VISIT_ISSUES {
    int id PK
    int visit_id FK
    int product_id FK "optional"
    varchar category "ShelfPlacement, PricingLabel, ..."
    varchar description
  }
```

Rules the database enforces as well:
- **BR-3:** a partial unique index allows one non-cancelled visit per employee + store + day.
- A CHECK constraint ties each status to its timestamps. For example, *Submitted* must have
  `started_at` and `submitted_at` and no cancellation.
- Another CHECK keeps a stock status and its `checked_at` together.
- Foreign keys use `RESTRICT` (nothing referenced can be deleted). Checks and issues are deleted
  together with their visit.

## 5. Visit lifecycle

The **status** is stored. The **state** shown to people is calculated from it and is never stored:
*Overdue* means "not submitted or cancelled, and the planned date is before today (Riyadh time)".

```mermaid
stateDiagram-v2
  [*] --> Assigned: manager assigns (BR-1..4)
  Assigned --> Assigned: reschedule / reassign (BR-5)
  Assigned --> InProgress: employee starts, on or after the planned date (BR-6, BR-7)
  InProgress --> InProgress: save product checks, issues, observations (draft, BR-8)
  InProgress --> Submitted: every product checked, notes for Low/Out of stock (BR-9, BR-10)
  Assigned --> Cancelled: manager cancels with a reason (BR-11)
  InProgress --> Cancelled: manager cancels with a reason (BR-11)
  Submitted --> [*]: locked forever, appears in reports
  Cancelled --> [*]: kept for history, never deleted
```

| Stored status | Derived state |
|---|---|
| Assigned, planned date today or later | **Pending** |
| Assigned or InProgress, planned date before today | **Overdue** |
| InProgress, planned date today or later | **In progress** |
| Submitted | **Submitted** |
| Cancelled | **Cancelled** |

The C# rule is `VisitStates.Classify`; the SQL used for filtering mirrors it in `WhereState`.

## 6. The ABC Supermarket scenario, end to end

```mermaid
sequenceDiagram
  actor M as Manager (desktop)
  actor A as Ahmed (phone)
  participant UI as React app
  participant API as FieldOps API
  participant DB as PostgreSQL

  M->>UI: sign in, create store "ABC Supermarket", register Ahmed
  UI->>API: POST /api/stores, POST /api/employees
  API->>DB: insert store, user + Employee role
  M->>UI: assign visit (store, Ahmed, today, 3 products)
  UI->>API: POST /api/visits
  API->>DB: visit (Assigned) + 3 empty product checks
  A->>UI: sign in → My visits → open → Start visit
  UI->>API: GET /api/my/visits, POST /api/my/visits/{id}/start
  API->>DB: status InProgress, started_at (only Ahmed's own visit, BR-6/BR-14)
  A->>UI: water + juice Available, chips Out of stock + note, observations
  UI->>API: PUT .../checks/{productId} (×3), PUT .../notes
  A->>UI: Submit
  UI->>API: POST /api/my/visits/{id}/submit
  API->>API: all checked? notes present? (BR-9, BR-10)
  API->>DB: status Submitted, submitted_at (locked)
  M->>UI: Dashboard → Out of stock: 1 → report
  UI->>API: GET /api/dashboard, GET /api/reports, GET /api/reports/{id}
  API->>DB: counts and the saved report
```

## 7. Security model

| Concern | How it's handled |
|---|---|
| Who you are | ASP.NET Identity. Passwords are hashed by Identity. After 5 wrong passwords the account is locked for 15 minutes. |
| Session | Cookie `fieldops.auth`: HttpOnly, `SameSite=Strict`, Secure in Production, 8 h sliding. |
| What you may do | The default policy is "must be signed in". `ManagerOnly` covers the management APIs and `EmployeeOnly` covers `/api/my/*`. |
| Whose data | Employee endpoints filter by the signed-in user's id from the cookie, never from the request. Another employee's visit returns **404** (BR-14). |
| CSRF | `SameSite=Strict`, plus every unsafe `/api` request must send the `X-FieldOps-Client` header. |
| Deactivation | Changing the security stamp ends open sessions within about 1 minute (BR-13). |
| Concurrency | PostgreSQL `xmin` row version. Two people changing the same visit → the second gets **409**. |
| Secrets | Never in the repository: user-secrets in development, environment variables / `.env` in Docker. |
