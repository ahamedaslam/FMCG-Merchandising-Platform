# FieldOps — The Complete Beginner's Guide

**What this is:** one document that explains FieldOps from the login screen to every menu, API, database
table, business rule and future improvement — business meaning first, then how the software does it.

**How it was made (2026-10-10):** every file path, method, route, table and column below was checked
against the code on branch `docs/complete-guide` (same code as `main`, commit `9e99f1b`). Screenshots
are real captures of the running application (the Docker copy, with a small fictional demo data set —
see [§13](#13-screenshot-checklist)). Test results are quoted from the last recorded run (end of Phase 7,
2026-10-10); no test suite was re-run for this guide. Anything that could not be verified is marked
**⚠ Unverified**. Recommendations are always labelled as such and kept apart from what exists.

Related documents (this guide links to them rather than repeating them):
[architecture.md](architecture.md) · [api.md](api.md) · [project-summary.md](project-summary.md) ·
[phase6-verification.md](phase6-verification.md) · [git-workflow.md](git-workflow.md) ·
[requirements.md](requirements.md) · [README](../README.md)

---

## Table of contents

1. [Business overview](#1-business-overview)
2. [Technology and architecture](#2-technology-and-architecture)
3. [Login and authentication](#3-login-and-authentication)
4. [The Dashboard](#4-the-dashboard)
5. [Menu by menu](#5-menu-by-menu) — Visits · Reports · Stores · Products · Employees · My visits (employee) · Sign out · Not found
6. [How data travels from the screen to the database](#6-how-data-travels-from-the-screen-to-the-database)
7. [Database: tables and relationships](#7-database-tables-and-relationships)
8. [Visit lifecycle and business rules](#8-visit-lifecycle-and-business-rules)
9. [The ABC Supermarket scenario, step by step](#9-the-abc-supermarket-scenario-step-by-step)
10. [UI → API → database master table](#10-ui--api--database-master-table)
11. [Error handling and security](#11-error-handling-and-security)
12. [Implementation status](#12-implementation-status)
13. [Screenshot checklist](#13-screenshot-checklist)
14. [Current limitations](#14-current-limitations)
15. [Future roadmap (suggestions only)](#15-future-roadmap-suggestions-only)
16. [Glossary](#16-glossary)
17. [Open questions](#17-open-questions)

---

## 1. Business overview

### What is FieldOps?

Brands and distributors pay to have their products on supermarket shelves. They need to know, store by
store, whether the products are **actually there**, priced correctly and displayed as agreed. Companies
send **field employees** (merchandisers) to visit stores and check. FieldOps is the system that organises
those visits and collects what the employees find.

### Why does the business need it?

Without a system, visits are planned in spreadsheets, results come back as photos and chat messages, and
nobody can answer "how many stores ran out of chips this week?". FieldOps gives:

- **One plan:** who visits which store, on which day, checking which products.
- **One way to report:** every product gets one of three answers — *Available*, *Low stock*, *Out of
  stock* — and problems must be explained with a note.
- **Trustworthy history:** a submitted report can never be changed, and nothing is deleted.
- **A live picture for the manager:** a dashboard and reports built from the saved data.

### Who uses it?

| Role | Who in real life | Device | What they do in FieldOps |
|---|---|---|---|
| **Manager** (`Manager` role) | Operations manager / supervisor | Desktop (works on phone too) | Maintains stores, products and employees; assigns visits; reads the dashboard and reports |
| **Field employee** (`Employee` role) | Merchandiser visiting stores | Phone | Sees their own visits, starts a visit in the store, checks each product, reports issues, submits |

These are the only two roles (`src/FieldOps.Api/Common/Roles.cs`). The first manager is created at
startup from configuration; every employee account is created by a manager and given the `Employee` role.

### The workflow in one picture

```mermaid
flowchart TD
  A[Manager signs in] --> B[Maintains stores, products, employees]
  B --> C[Assigns a visit:<br/>store + employee + day + products]
  C --> D[Employee signs in on phone<br/>sees the visit under 'Upcoming']
  D --> E{Planned day reached?}
  E -- no --> D
  E -- yes --> F[Employee starts the visit]
  F --> G[Checks each product:<br/>Available / Low stock / Out of stock]
  G --> H{Low or Out of stock?}
  H -- yes --> I[Writes a note explaining it]
  H -- no --> J
  I --> J[Optional: issues + observations]
  J --> K[Submits]
  K --> L{Server checks:<br/>all products checked?<br/>notes present?}
  L -- no --> G
  L -- yes --> M[Visit locked as Submitted]
  M --> N[Manager sees it on the Dashboard<br/>and opens the Report]
  C -. manager can still .-> O[Reschedule / Reassign / Cancel<br/>while not started]
```

---

## 2. Technology and architecture

**Business meaning:** one web application that works in any browser, on a phone or a computer, backed by
one server and one database.

| Layer | Technology (pinned versions) | In simple words |
|---|---|---|
| Frontend | React 19, TypeScript, Vite 8, React Router 8, TanStack Query 5, React Hook Form + Zod 4, Mantine 9 | The screens. React draws them, React Router decides which screen a URL shows, TanStack Query fetches and caches server data, React Hook Form + Zod check form input, Mantine provides the UI components |
| Backend | .NET 10, ASP.NET Core Web API | The server: receives requests, applies business rules, talks to the database |
| Data access | Entity Framework Core 10.0.12 + Npgsql 10.0.3, EFCore.NamingConventions | Translates C# objects to SQL; table/column names are `snake_case` |
| Database | PostgreSQL 17 | Stores everything permanently |
| Sign-in | ASP.NET Core Identity, cookie authentication | Passwords, roles, the session cookie |
| API docs | OpenAPI document + Swagger UI (Swashbuckle) | Machine-readable list of endpoints; interactive page in Development |
| Tests | xUnit, Vitest + React Testing Library, Playwright | Automatic checks (see [§12](#12-implementation-status)) |

**Architecture: a modular monolith.** Everything runs as one program, but the code is split by feature:
each folder in `src/FieldOps.Api/Features/` (Auth, Stores, Products, Employees, Visits, MyVisits,
Dashboard, Reports) holds its own controller (receives HTTP requests), service (business logic + database
work) and DTOs (the shapes of request/response data). Services use `AppDbContext` (EF Core) **directly** —
there is deliberately no "repository" layer. Rules about a visit's own state live in the domain project
`src/FieldOps.Domain/Entities/Visit.cs`, which has no database code and can be unit-tested alone.

**One origin:** the API also serves the built React app from `src/FieldOps.Api/wwwroot`, so the browser
only ever talks to one address. That is what makes the strict cookie settings in §3 possible.

Diagrams of the system, the folder structure and the security model are in
[architecture.md](architecture.md) (§2, §3, §7) and are not repeated here.

---

## 3. Login and authentication

### Business meaning

Only known people may use FieldOps, and each must only see what their job needs: a manager manages, an
employee works on **their own** visits. Who you are is decided by the server from your sign-in — never by
anything the browser claims.

### What the user sees

![Login page](screenshots/01-login.png)

*`/login` — email, password (with a show/hide eye), **Sign in**.*

![Wrong password](screenshots/01b-login-error.png)

*Wrong password: the server's message "Invalid email or password." appears above the form.*

### Step by step: what happens

1. **The app opens.** Any address first goes through `RequireAuth` (`web/src/features/auth/guards.tsx`).
   It calls `useCurrentUser()` (`web/src/features/auth/api.ts`), which asks **`GET /api/auth/me`**
   "who am I?". While waiting, the screen says "Checking your session…".
2. **Not signed in** → the API answers **401**; `RequireAuth` redirects to `/login` and remembers where
   you were going.
3. **The login page** (`web/src/features/auth/LoginPage.tsx`) is a React Hook Form + Zod form. Zod only
   checks the obvious for convenience: an email is entered and looks valid ("Enter a valid email
   address."), a password is entered.
4. **Sign in** sends **`POST /api/auth/login`** with `{ email, password }` through the shared client
   `api()` in `web/src/api/client.ts`. Because it is a POST, the client adds the header
   `X-FieldOps-Client: web` (CSRF protection, see below).
5. **On the server**, `AuthController.Login` (`src/FieldOps.Api/Features/Auth/AuthController.cs`):
   - finds the user by email with Identity's `UserManager.FindByEmailAsync` → reads table
     **`asp_net_users`** (`normalized_email`);
   - if no such user **or** `is_active = false` → **401 "Invalid email or password."** (the same answer as
     a wrong password, so nobody can probe which emails exist — BR-13);
   - otherwise `SignInManager.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: true)`
     compares the password with the stored `password_hash` and updates `access_failed_count` /
     `lockout_end`;
   - **5 wrong passwords** lock the account for **15 minutes** (configured in
     `Common/ServiceCollectionExtensions.cs`) → **401 "Account temporarily locked."**;
   - on success it returns the user `{ id, email, fullName, role }` — the role comes from
     **`asp_net_user_roles`** joined to **`asp_net_roles`**.
6. **The cookie.** Identity sets a cookie named **`fieldops.auth`** in the response. It contains an
   encrypted ticket with the user id, role and security stamp — **no token is ever put in a response body**.
7. **Every later request** from the browser automatically carries that cookie (`credentials: 'same-origin'`
   in `client.ts`). JavaScript cannot read it.
8. **Who is calling?** `CurrentUser` (`src/FieldOps.Api/Common/CurrentUser.cs`) reads the user id from the
   cookie's claims (`ClaimTypes.NameIdentifier`). Services use `currentUser.Id`; no endpoint accepts a
   user id for "me" from the request (BR-14).
9. **The landing page** depends on the role (`homePathFor` in `auth/api.ts`): Manager → `/dashboard`,
   Employee → `/my/visits`.

### Login → database mapping

| What | Where |
|---|---|
| Endpoint | `POST /api/auth/login` → `AuthController.Login` |
| Credentials | `asp_net_users` (`normalized_email`, `password_hash`, `is_active`, `security_stamp`, `access_failed_count`, `lockout_end`, `lockout_enabled`) |
| Role | `asp_net_user_roles` → `asp_net_roles.name` (`Manager` / `Employee`) |
| Employee "record" | **The same row.** There is no separate employees table: an employee *is* an `asp_net_users` row with the `Employee` role, plus FieldOps' own columns `full_name`, `is_active`, `created_at`, `updated_at` (`src/FieldOps.Api/Data/ApplicationUser.cs`) |

### Login sequence

```mermaid
sequenceDiagram
  actor U as User
  participant B as Browser (React)
  participant API as AuthController.Login
  participant ID as ASP.NET Identity
  participant DB as PostgreSQL

  U->>B: types email + password, clicks Sign in
  B->>API: POST /api/auth/login {email, password}<br/>X-FieldOps-Client: web
  API->>ID: FindByEmailAsync(email)
  ID->>DB: SELECT … FROM asp_net_users WHERE normalized_email = …
  DB-->>ID: user row (or none)
  alt unknown or inactive
    API-->>B: 401 "Invalid email or password."
  else known and active
    API->>ID: PasswordSignInAsync(lockoutOnFailure: true)
    ID->>DB: check password_hash, update access_failed_count / lockout_end
    alt locked out (5 failures)
      API-->>B: 401 "Account temporarily locked."
    else wrong password
      API-->>B: 401 "Invalid email or password."
    else success
      ID->>DB: read roles (asp_net_user_roles, asp_net_roles)
      API-->>B: 200 {id, email, fullName, role}<br/>Set-Cookie: fieldops.auth (HttpOnly, SameSite=Strict)
      B->>B: go to /dashboard (Manager) or /my/visits (Employee)
    end
  end
```

### Security settings (all verified in `Common/ServiceCollectionExtensions.cs` and `Program.cs`)

| Setting | Value | In simple words |
|---|---|---|
| `HttpOnly` | true | JavaScript can't read the cookie, so a malicious script can't steal it |
| `SameSite` | `Strict` | The browser never sends the cookie with requests started by another website (CSRF layer 1) |
| `Secure` | Always in Production/Staging; same as the request in Development | Over the internet the cookie only travels on HTTPS |
| Expiry | 8 hours, **sliding** | One work shift; using the app renews it |
| Security stamp re-check | every 1 minute | Deactivating an employee or resetting their password ends open sessions within about a minute |
| Fallback policy | "must be signed in" | Every endpoint is private unless marked `[AllowAnonymous]` (only login and logout are) |
| `ManagerOnly` / `EmployeeOnly` policies | role checks | Manager APIs vs `/api/my/*` |
| CSRF header | `X-FieldOps-Client` required on POST/PUT/DELETE to `/api` | A form on another website can't add custom headers (CSRF layer 2) — `Common/CsrfHeaderMiddleware.cs` |

### What happens when…

| Situation | Behaviour |
|---|---|
| Login fails | 401 Problem Details; the login page shows its `title` in a red alert |
| An API call returns 401 later (session expired, user deactivated) | `client.ts` calls the registered `onUnauthorized` handler for any non-`/api/auth/` path → the app returns to the login page |
| Wrong role opens a page (e.g. employee types `/employees`) | `RequireRole` redirects to their own home page; the API would answer **403** anyway |
| Sign out | `useLogout` → **`POST /api/auth/logout`** → `SignInManager.SignOutAsync()` removes the cookie; the app clears all cached data (`queryClient.clear()`) → login page ([screenshot](screenshots/15-signed-out.png)). Login also clears the cache first, so one person never sees the previous person's data |
| Cookie expires (8 h without use) | The next API call gets 401 → back to login |
| `GET /api/auth/me` for a user deactivated meanwhile | The server signs them out and answers 401 "Session is no longer valid." |

---

## 4. The Dashboard

### Business meaning

The manager's morning question: *"How is the field work going, and what did the stores look like?"* The
dashboard answers it in numbers, and every number links to the list behind it.

### Screenshot

![Dashboard](screenshots/02-dashboard.png)

*`/dashboard`, demo data, no filters. The figures (4 total, 2 pending, 1 in progress, 0 overdue,
1 submitted, 1 cancelled) are **from the demo data set only**, not real results.*

![Dashboard annotated](screenshots/02-dashboard-annotated.png)

| # | Area | # | Area |
|---|---|---|---|
| 1 | Navigation sidebar | 7 | State filter |
| 2 | Current user and role | 8 | Visit summary cards |
| 3 | Date shortcuts | 9 | Shelf availability |
| 4 | Date range (From / To) | 10 | Merchandising issues |
| 5 | Employee filter | 11 | "See reports" link |
| 6 | Store filter | | |

> Your own dashboard screenshot was not received with the request, so this guide uses a fresh capture.
> If you add yours as `docs/screenshots/dashboard-supplied.png` it can be referenced here; figures shown
> in any screenshot are examples, never current database values.

### Where the numbers come from (common to every section)

- **Component:** `DashboardPage` (`web/src/features/dashboard/DashboardPage.tsx`).
- **Data:** one call, `useDashboard` → **`GET /api/dashboard`** with the filters as query parameters
  (`from`, `to`, `employeeId`, `storeId`, `state`).
- **Backend:** `DashboardController.Get` → `DashboardService.GetAsync`
  (`src/FieldOps.Api/Features/Dashboard/DashboardService.cs`). All counting is done **by PostgreSQL**
  (`COUNT … GROUP BY`), never by loading rows into memory.
- **Filters** (`DashboardService.Filter`) all apply to the **visit**: `planned_date` between From and To,
  `employee_id`, `store_id`, and the derived state (via `WhereState`). The filters live in the page URL,
  so a filtered dashboard can be bookmarked or shared.
- **"Today"** is the server's date in the business time zone (Asia/Riyadh, `Common/BusinessClock.cs`); the
  page shows it under the title ("Today is Sat 10 Oct 2026 (Riyadh)").

### Section by section

**① Navigation sidebar** — links to the six manager screens (`web/src/app/navigation.ts`), plus Sign out.
Employees see only "My visits". On phones it hides behind the ☰ button.

**② Current user and role** — name, email and a role badge, from `GET /api/auth/me`
(`asp_net_users`, `asp_net_roles`). Shown in the header by `AppLayout` (`web/src/app/AppLayout.tsx`).

**③ Date shortcuts / ④ Date range**
- *What you see:* All dates, Today, This week, This month; From and To date boxes.
- *Meaning:* limit every figure to visits **planned** in that period.
- *How:* the shortcuts are computed from the **server's** today (returned in the dashboard response), not
  the phone's clock, so a manager abroad still sees Riyadh's "today". They fill `from`/`to`.
- *Database:* `visits.planned_date`. *Edge case:* From after To is refused with **400**
  (test `DashboardTests.Invalid_filters_are_400`).

**⑤ Employee / ⑥ Store filters** — searchable selects (`RemoteSelect`, `web/src/components/RemoteSelect.tsx`)
that ask the server as you type. Filter `visits.employee_id` / `visits.store_id`.

**⑦ State filter** — Pending, In progress, Overdue, Submitted, Cancelled. Uses the same `WhereState` rule as
the visit list (see [§8](#8-visit-lifecycle-and-business-rules)).

**⑧ Visit summary cards**

| Card | Calculation in `DashboardService.GetAsync` (table `visits`) |
|---|---|
| Pending | `status = 'Assigned'` and `planned_date >= today` |
| In progress | `status = 'InProgress'` and `planned_date >= today` |
| Overdue | `status IN ('Assigned','InProgress')` and `planned_date < today` |
| Submitted | `status = 'Submitted'` |
| Cancelled | `status = 'Cancelled'` |
| **Total visits** | Pending + In progress + Overdue + Submitted — **cancelled visits are not in the total** |
| "25% submitted" | Submitted ÷ Total |

- These are **derived states** computed from the stored `status` + `planned_date` + today; nothing called
  "Pending" or "Overdue" is stored.
- *Click:* each card is a link to the Visits list with the same filters plus that state.
- *Verified by:* `DashboardTests.Every_number_matches_the_metric_definitions` and
  `Dashboard_counts_equal_the_visit_list_counts_for_every_state`.

**⑨ Shelf availability**
- *What you see:* "3 product checks in submitted reports", a coloured bar, Available / Low stock / Out of
  stock with counts and percentages.
- *Meaning:* across the **submitted** visits in the filter, how often products were found on the shelf.
- *Calculation:* rows of **`visit_product_checks`** whose visit (`visit_id` → `visits.id`) is in the
  filtered set **and** `Submitted`, grouped by `stock_status`. Drafts of visits still in progress are
  **not** counted — only finished reports.
- *Click:* the Out of stock figure opens Reports filtered with `hasOutOfStock=true`.

**⑩ Merchandising issues**
- *What you see:* total issues and one bar per category (e.g. "Shelf placement 1").
- *Calculation:* rows of **`visit_issues`** of submitted visits in the filter, grouped by `category`.

**⑪ "See reports"** — link to Reports filtered `hasIssues=true`. **Only shown when there is at least one
issue** (`data.issueCount > 0` in `DashboardPage.tsx`).

**Below the fold (not in the original list, but on the screen):**
- **Most often out of stock** — top 5 products by number of `OutOfStock` checks in submitted reports
  (`visit_product_checks` joined to `products` for SKU and name).
- **Completion by employee** — per employee: **Submitted ÷ visits due by today** (non-cancelled visits with
  `planned_date <= today`), and an Overdue count. Lowest completion first, so the person who needs
  attention is at the top. Employee names come from `asp_net_users.full_name`.

![Dashboard filtered by store and month](screenshots/02b-dashboard-filtered.png)

*Filtered to ABC Supermarket and "This month": the URL holds `?storeId=…&from=…&to=…`.*

**Limitations:** the dashboard refreshes when opened or when the window regains focus, not live; there is
no export.

---

## 5. Menu by menu

Each menu follows the same order: business purpose → screenshot → how the user works → frontend →
backend → database → example → limitations.

### 5.1 Visits (manager)

**A. Business purpose.** A *visit* is one planned trip: **one employee, one store, one day**, with the list
of products to check. This menu is the planning board: assign, follow, and fix plans before work starts.

**B. Screenshots.**

![Visits list](screenshots/03-visits-list.png)

*`/visits` — filters (employee, store, dates, state) live in the URL; the table shows date, store,
employee, derived state badge and progress ("0 of 3 checked").*

![Assign visit form](screenshots/04-visit-assignment.png)

*`/visits/new` — Store and Field employee (searchable), Planned date ("Today or later"), Products to check
(multi-select, searchable by name or SKU), Instructions.*

![Visit detail — pending](screenshots/04b-visit-detail-pending.png)

*`/visits/:id` for a visit not yet started: Store, Assignment, Execution panels, instructions, product
checks, and the actions **Reschedule**, **Reassign**, **Cancel visit**.*

![Reschedule dialog](screenshots/04c-visit-reschedule-dialog.png)
![Cancel dialog](screenshots/04d-visit-cancel-dialog.png)
![Cancelled visit](screenshots/04e-visit-cancelled.png)
![Submitted visit, manager view](screenshots/04f-visit-detail-submitted.png)

*Reschedule asks for a new date; Cancel requires a reason; a cancelled visit stays visible with who,
when and why; a submitted visit shows results and no actions.*

**C. Frontend.**
- Pages: `VisitsPage`, `AssignVisitPage`, `VisitDetailPage`; dialogs in `VisitActions.tsx`; panels in
  `VisitSections.tsx` (all `web/src/features/visits/`).
- Hooks (`visits/api.ts`): `useVisits`, `useVisit`, `useCreateVisit`, `useRescheduleVisit`,
  `useReassignVisit`, `useCancelVisit`. After any change the caches for visits, employees, dashboard and
  reports are refreshed, so all screens agree.
- Route guard: `RequireRole role="Manager"`.
- States: loading spinner, error alert with "Try again", empty state, and the server's message on the
  form (e.g. a duplicate visit).

**D. Backend.**

| Action | Endpoint | Controller → service |
|---|---|---|
| List | `GET /api/visits` | `VisitsController.List` → `VisitQueries.ListAsync` |
| Detail | `GET /api/visits/{id}` | `VisitsController.Get` → `VisitQueries.GetDetailsAsync` |
| Assign | `POST /api/visits` | `VisitsController.Create` → `VisitAssignmentService.CreateAsync` |
| Reschedule | `POST /api/visits/{id}/reschedule` | → `VisitAssignmentService.RescheduleAsync` |
| Reassign | `POST /api/visits/{id}/reassign` | → `VisitAssignmentService.ReassignAsync` |
| Cancel | `POST /api/visits/{id}/cancel` | → `VisitAssignmentService.CancelAsync` |

All require `ManagerOnly`. Rules applied in `CreateAsync`: store exists and is active, employee exists, is an
Employee and active, every product exists and is active (BR-1); no other non-cancelled visit for the same
employee + store + day (BR-3, **409**); then `Visit.Create` checks at least one product (BR-4) and the date
is not in the past (BR-2). Reschedule/reassign only while `Assigned` (BR-5, otherwise **409**); cancel
needs a reason and works from Assigned or InProgress (BR-11).

**E. Database.** Writes **`visits`** (one row) and **`visit_product_checks`** (one empty row per product:
`stock_status` and `checked_at` NULL) — saved by **one `SaveChanges`, i.e. one transaction**. Reads join
`stores`, `asp_net_users` (employee name), `products`, `visit_issues`. Cancel updates `status`,
`cancelled_at`, `cancellation_reason`, `cancelled_by_id`; nothing is ever deleted.

**F. Example — assigning a visit.**
1. Manager opens Visits → **Assign visit**.
2. Types "Noor" in Store, picks *Al Noor Hypermarket*; picks *Ahmed Al-Harbi*; leaves today's date; picks
   two products; writes instructions.
3. The form (React Hook Form + Zod) checks the required fields are filled — for convenience only.
4. `useCreateVisit` sends `POST /api/visits {storeId, employeeId, plannedDate, productIds, instructions}`.
5. `VisitAssignmentService.CreateAsync` checks BR-1 and BR-3 against the database.
6. `Visit.Create` checks BR-2 and BR-4 and builds the visit with status `Assigned`.
7. EF Core inserts the `visits` row and two `visit_product_checks` rows in one transaction.
8. The API returns **201** with the full visit.
9. The app opens `/visits/{id}` showing *Pending* and "0 of 2 checked".

**G. Limitations.** No bulk assignment; no notification to the employee (they see it next time they open
"My visits"); filters are tall on phones.

### 5.2 Reports (manager)

**A. Business purpose.** A **report** is a **submitted visit** — the employee's final, locked findings.
This menu is the history: find past reports and read them in full.

**B. Screenshots.**

![Reports list](screenshots/09-reports.png)

*`/reports` — filters: dates, employee, store, "Has out of stock", "Has issues". Each row shows store,
employee, dates and finding badges (e.g. "1 out of stock", "1 issue").*

![Report detail](screenshots/09b-report-detail.png)

*`/reports/:id` — summary sentence ("3 products checked: 1 out of stock, 0 low stock, 1 issue."), product
checks with notes, issues, employee observations, timestamps, **Print** button.*

**C. Frontend.** `ReportsPage`, `ReportDetailPage` (`web/src/features/reports/`); hooks `useReports`,
`useReport`. Print uses the browser's `window.print()` with a print stylesheet (`web/src/app/print.css`)
that hides navigation.

**D. Backend.** `GET /api/reports` → `ReportsController.List` → `ReportService.ListAsync`;
`GET /api/reports/{visitId}` → `ReportsController.Get` → `ReportService.GetAsync`. `ManagerOnly`.

**E. Database & calculations.** The list reads **only `visits` with `status = 'Submitted'`**, newest
`submitted_at` first, joined to `stores` and `asp_net_users`; per report it counts `visit_product_checks`
(total, `LowStock`, `OutOfStock`) and `visit_issues`. *Has out of stock* = at least one check with
`OutOfStock`; *Has issues* = at least one issue. The detail refuses non-submitted visits with **404**
"Only submitted visits have reports."

**Single report vs aggregate.** The report detail is one visit; the **dashboard** is the aggregate view
over many reports (§4). Both read the same tables, and both count only submitted visits for findings.

**G. Limitations.** No CSV/Excel export (only printing); no photos.

### 5.3 Stores (manager)

**A. Business purpose.** The list of supermarket branches the company services. A store is **master data**:
it changes rarely and many visits point to it.

**B. Screenshots.**

![Stores](screenshots/10-stores.png)
![Store form](screenshots/10b-store-form.png)

*Search box, City and Status filters; per row an actions menu (Edit, Activate/Deactivate). The dialog asks
for Store name, Address, City (required), Contact name and Contact phone (optional).*

**C. Frontend.** `StoresPage`, `StoreForm` (`web/src/features/stores/`); hooks `useStores`,
`useCreateStore`, `useUpdateStore`, `useActivateStore`, `useDeactivateStore`. Deactivation asks for
confirmation first.

**D. Backend.** `StoresController` → `StoreService`: `List`/`ListAsync` (`GET /api/stores`, search by
name/address/city, filters city and active, paging), `Get`, `Create` (`POST`), `Update` (`PUT /{id}`),
`Activate`, `Deactivate`. Validation: name (≤150), address (≤300), city (≤100) required; phone must look
like a phone number. The same name + city + address in **any letter case** is refused with **409** naming
the existing store (`EnsureNotDuplicateAsync`; the database index `ux_stores_name_city_address` guards
against races).

**E. Database.** Table **`stores`**. Deactivate sets `is_active = false` and returns the number of open
visits (Assigned/InProgress) at that store so the manager can deal with them; the store and its history
stay (BR-12). New visits can't use an inactive store (BR-1). Visits keep `store_id` with
`ON DELETE RESTRICT`, so a store with visits could not be deleted even by accident.

**G. Limitations.** No store map or GPS coordinates; no store groups/chains.

### 5.4 Products (manager)

**A. Business purpose.** The **product master**: every item that can be checked on a shelf.

**Product vs product check:** a *product* (table `products`) is the item — "Potato Chips 150g, SKU
CHIPS-150". A *product check* (table `visit_product_checks`) is **the result of looking for that product
during one specific visit** — "at ABC Supermarket on 10 Oct: Out of stock, note: shelf empty".

**B. Screenshots.**

![Products](screenshots/11-products.png)
![Product form](screenshots/11b-product-form.png)

**C. Frontend.** `ProductsPage`, `ProductForm` (`web/src/features/products/`); hooks `useProducts`,
`useCreateProduct`, `useUpdateProduct`, `useActivateProduct`, `useDeactivateProduct`.

**D. Backend.** `ProductsController` → `ProductService` (`List`, `Get`, `Create`, `Update`, `Activate`,
`Deactivate`). SKU: letters, digits, dot, dash, underscore; **stored in upper case**; unique in any letter
case (**409** "A product with SKU … already exists."); **cannot be changed after creation** (the edit form
shows it read-only and the server ignores it). Name required; brand and category optional.

**E. Database.** Table **`products`** (`sku` unique index `ux_products_sku`). Deactivation only stops the
product being added to **new** visits; existing checks keep pointing to it.

**Stock statuses** (`StockStatus` enum, stored as text in `visit_product_checks.stock_status`):
`Available`, `LowStock`, `OutOfStock`. **Why a note for Low/Out of stock?** "Out of stock" alone doesn't
tell the manager what to do; the note captures the cause and next step ("none in the storeroom, last
delivery 5 days ago"). The rule is BR-9, enforced at submit.

### 5.5 Employees (manager)

**A. Business purpose.** The field team: create their logins, keep details current, block people who
leave, and see their workload.

**B. Screenshots.**

![Employees](screenshots/12-employees.png)
![Register employee — password rule](screenshots/12b-employee-register.png)
![Employee detail](screenshots/12c-employee-detail.png)

*Register asks Full name, Email (the login name), optional phone, Initial password. The password rule
(8+ characters, upper case, lower case, digit) is shown before anything is sent. The detail page shows
contact data, open and submitted visit counts, and an **Assign visit** shortcut.*

**C. Frontend.** `EmployeesPage`, `EmployeeDetailPage`, `EmployeeForms`, `useEmployeeActions`
(`web/src/features/employees/`); hooks `useEmployees`, `useEmployee`, `useCreateEmployee`,
`useUpdateEmployee`, `useActivateEmployee`, `useDeactivateEmployee`, `useResetPassword`.

**D. Backend.** `EmployeesController` → `EmployeeService` (`List`, `Get`, `Create`, `Update`, `Activate`,
`Deactivate`, `ResetPassword`), all `ManagerOnly`.
- **Create** makes the Identity user **and** gives the `Employee` role **in one database transaction** — an
  account without a role would be able to sign in but see nothing.
- **Duplicate email** in any letter case → **409**; weak password → **400** on the Password field.
- **Deactivate** sets `is_active = false` and rotates the `security_stamp` → can't sign in (BR-13) and an
  open session ends within ~1 minute; returns the number of open visits to reassign.
- **Reset password** sets a new password, clears any lockout, and ends old sessions.

**E. Database.** **There is no separate employee table.** An employee is a row in **`asp_net_users`** with
a row in **`asp_net_user_roles`** pointing to the `Employee` role. Visits point to it with
`visits.employee_id`. The detail page's counts are `COUNT`s over `visits` (open = Assigned/InProgress,
submitted). "Performance" reporting is the dashboard's *Completion by employee* (§4).

**Ownership** (BR-6, BR-14): employee endpoints filter every query by `employee_id = currentUser.Id`
(from the cookie). Another employee's visit therefore returns **404**, exactly like a visit that doesn't
exist — tests `MyVisitTests.Another_employee_gets_404_on_every_action_and_nothing_changes` and
`The_404_for_someone_elses_visit_is_identical_to_a_nonexistent_one`, and the browser test
`security.spec.ts`.

### 5.6 My visits (field employee, phone)

**A. Business purpose.** The employee's work list and the screen they use **inside the store**.

**B. Screenshots.**

![My visits](screenshots/05-employee-visits.png)

*`/my/visits` "To do" groups: In progress, Overdue, Upcoming (only groups that have visits are shown);
"History" tab for submitted/cancelled.*

![Not yet startable](screenshots/06-visit-not-yet-startable.png)

*A visit planned for tomorrow: the Start button is disabled with "You can start this visit on …" — a hint;
the server enforces BR-7 anyway.*

![In progress](screenshots/06b-visit-in-progress.png)

*Started visit: one card per product with three big buttons; a ✓ appears when the choice is saved.*

![Submit refused](screenshots/07-product-checks-validation.png)

*Submit with one product unchecked and one Out of stock without a note: the **server** refuses and lists
each problem. (The Submit bar is pinned to the bottom of the phone screen; in this full-page capture it
appears in the middle.)*

![Add issue](screenshots/07b-add-issue-dialog.png)
![Submitted (locked)](screenshots/08-visit-submitted.png)
![History](screenshots/08b-employee-history.png)

**C. Frontend.** `MyVisitsPage`, `MyVisitPage`, `ProductCheckCard`, `IssuesEditor`, `rules.ts`
(`web/src/features/myVisits/`). Hooks (`myVisits/api.ts`): `useMyVisits`, `useMyVisit`, `useStartVisit`,
`useRecordCheck`, `useAddIssue`, `useRemoveIssue`, `useSaveNotes`, `useSubmitVisit`. **All changes to one
visit share one mutation "scope"**, so quick taps are sent one after another in tap order. Each tap saves
immediately (draft); the observations box saves when you leave it. **No employee id is ever sent** — the
server takes it from the session.

**D. Backend.** `MyVisitsController` (`EmployeeOnly`) → `MyVisitService`: `List`, `Get`, `Start`,
`RecordCheck`, `AddIssue`, `RemoveIssue`, `SaveNotes`, `Submit`. Each change: load **own** visit
(`Id == id && EmployeeId == currentUser.Id`, else 404) → call one method on `Visit` (which enforces the
state machine) → `SaveChanges` → return the fresh visit.

**E. Database.** Start: `visits.status` → `InProgress`, `started_at`. Check: `visit_product_checks`
(`stock_status`, `note`, `checked_at`) **and** touches `visits.updated_at` (see concurrency, §11). Issue:
insert/delete `visit_issues`. Notes: `visits.employee_notes`. Submit: `visits.status` → `Submitted`,
`submitted_at`.

### 5.7 Sign out

Bottom of the sidebar. `useLogout` → `POST /api/auth/logout` → `SignInManager.SignOutAsync()` deletes the
cookie; the app clears its cache and shows the login page. Visiting a private page afterwards goes back to
login (browser test `auth.spec.ts`).

### 5.8 Not found

![Not found](screenshots/14-not-found.png)

Any unknown address inside the app shows `NotFoundPage` (`web/src/app/pages.tsx`). Unknown **`/api/...`**
addresses get a 404 Problem Details instead, never the app page (`Program.cs`).

---

## 6. How data travels from the screen to the database

Every screen follows the same path:

```mermaid
flowchart LR
  P[React page<br/>e.g. AssignVisitPage] --> H[Hook<br/>useCreateVisit]
  H --> C["api() in client.ts<br/>+ cookie + CSRF header"]
  C --> M[Middleware<br/>auth · CSRF · errors]
  M --> K[Controller<br/>VisitsController.Create]
  K --> S[Service<br/>VisitAssignmentService.CreateAsync]
  S --> D[Domain<br/>Visit.Create rules]
  S --> E[AppDbContext<br/>EF Core]
  E --> DB[(PostgreSQL)]
  DB --> E --> S --> K --> C --> H --> P
```

- **Reads** (lists, details, dashboard) are cached by TanStack Query; after a change the related caches are
  refreshed automatically.
- **Writes** return the updated object, which replaces the cached copy, so the screen shows exactly what
  the server saved.
- **Errors** come back as Problem Details and are turned into an `ApiError` (`client.ts`); screens show
  `title`, `detail` and the itemised `details` list.

---

## 7. Database: tables and relationships

### Words first

- **Table** — like a spreadsheet sheet; each **row** is one thing (one store, one visit).
- **Primary key (PK)** — the column that identifies a row (`id`).
- **Foreign key (FK)** — a column that points to another table's row (`visits.store_id` → `stores.id`).
  PostgreSQL refuses a pointer to nothing.
- **Index / unique index** — a lookup structure; *unique* means no two rows may share the value.
- **CHECK constraint** — a rule the database enforces on every row.
- **Transaction** — several changes saved all-or-nothing.

Names below are the real PostgreSQL identifiers (snake_case). Source: migration
`src/FieldOps.Api/Data/Migrations/20261009124619_InitialCreate.cs` (SQL form:
`database/initial-create.sql`), configurations in `src/FieldOps.Api/Data/Configurations/`.

### Table inventory (13 tables)

| Table | Business purpose | Primary key | Important foreign keys | Kind | Related menus |
|---|---|---|---|---|---|
| `asp_net_users` | Every login: managers and field employees | `id` (uuid) | — | Authentication + master | Login, Employees, Visits, Dashboard |
| `asp_net_roles` | The two roles, `Manager` and `Employee` | `id` | — | Authentication | (all, via role checks) |
| `asp_net_user_roles` | Which user has which role | (`user_id`, `role_id`) | → users, → roles | Authentication | Login, Employees |
| `asp_net_user_claims`, `asp_net_role_claims`, `asp_net_user_logins`, `asp_net_user_tokens` | Standard Identity tables (extra claims, external logins, tokens) | `id` / composite | → users / roles | Authentication | Not used by FieldOps screens (**⚠ Unverified** whether any row is ever written; the password-reset token is generated in memory by Identity) |
| `stores` | Supermarket branches | `id` (int) | — | Master data | Stores, Visits, Dashboard, Reports |
| `products` | Product master | `id` (int) | — | Master data | Products, Visits, My visits, Dashboard |
| `visits` | One planned trip: employee + store + day | `id` (int) | `store_id`, `employee_id`, `created_by_id`, `cancelled_by_id` | Transactional | Visits, My visits, Reports, Dashboard |
| `visit_product_checks` | The product list of a visit **and** its results | `id` (int) | `visit_id`, `product_id` | Transactional | My visits, Visits, Reports, Dashboard |
| `visit_issues` | Merchandising problems found on a visit | `id` (int) | `visit_id`, `product_id` (optional) | Transactional | My visits, Reports, Dashboard |
| `__EFMigrationsHistory` | Which migrations have been applied | `migration_id` | — | Technical | — |

There is **no separate audit table**; `created_at`/`updated_at`, `created_by_id`, `cancelled_by_id` and the
lifecycle timestamps act as a simple audit trail.

### Each table in detail

**`asp_net_users`** — one row = one person who can sign in. Identity columns (`user_name`, `email`,
`normalized_email`, `password_hash`, `security_stamp`, `lockout_end`, `access_failed_count`, …) plus
FieldOps' `full_name` (≤150, not blank), `is_active`, `created_at`, `updated_at`. Read by login, the
header, employee screens, every visit display. Written by employee create/update/activate/deactivate/reset
and by login (failure counters).

**`stores`** — one row = one branch. `name` (≤150), `address` (≤300), `city` (≤100) required and not blank
(CHECK constraints), `contact_name`, `contact_phone` optional, `is_active`, timestamps. Unique
`ux_stores_name_city_address` on `lower(name), lower(city), lower(address)`; index on `city`.

**`products`** — one row = one item. `sku` (≤50, unique `ux_products_sku`, upper case), `name` (≤150),
`brand`, `category`, `is_active`, timestamps.

**`visits`** — one row = one visit.
- `store_id` → `stores`, `employee_id` → `asp_net_users`, `created_by_id` → the manager,
  `cancelled_by_id` → who cancelled (all `ON DELETE RESTRICT`).
- `planned_date` (a date, not a time), `instructions` (≤2000), `status` (text: `Assigned`, `InProgress`,
  `Submitted`, `Cancelled`), `employee_notes` (≤4000), `started_at`, `submitted_at`, `cancelled_at`,
  `cancellation_reason` (≤500), timestamps, and PostgreSQL's hidden `xmin` used as a row version.
- CHECK `ck_visits_status_timestamps`: each status has exactly one valid combination of timestamps
  (e.g. *Submitted* must have `started_at` and `submitted_at`, no cancellation).
- **BR-3 in the database:** partial unique index `ux_visits_employee_store_date_active` on
  (`employee_id`, `store_id`, `planned_date`) **where `status <> 'Cancelled'`**.

**`visit_product_checks`** — one row = one product **on one visit**. Created empty when the visit is
assigned (that is how the visit "knows" its product list); filled by the employee. `stock_status` (NULL
until checked), `note` (≤1000), `checked_at`. Unique (`visit_id`, `product_id`). CHECK: `stock_status` and
`checked_at` are both set or both NULL. Deleted only together with its visit (`ON DELETE CASCADE` — and
visits are never deleted).

**`visit_issues`** — one row = one problem. `category` (`ShelfPlacement`, `PricingLabel`,
`DamagedProduct`, `ExpiredProduct`, `PromotionNotExecuted`, `Other`), optional `product_id`,
`description` (≤1000, not blank), `created_at`.

### ER diagram

![ER diagram](screenshots/13-database-erd.png)

```mermaid
erDiagram
  asp_net_users ||--o{ asp_net_user_roles : "has"
  asp_net_roles ||--o{ asp_net_user_roles : "grants"
  asp_net_users ||--o{ visits : "employee_id"
  asp_net_users ||--o{ visits : "created_by_id"
  asp_net_users |o--o{ visits : "cancelled_by_id"
  stores ||--o{ visits : "store_id"
  visits ||--|{ visit_product_checks : "visit_id"
  products ||--o{ visit_product_checks : "product_id"
  visits ||--o{ visit_issues : "visit_id"
  products |o--o{ visit_issues : "product_id (optional)"

  asp_net_users {
    uuid id PK
    varchar email "login, unique (normalized)"
    varchar full_name
    boolean is_active
    text password_hash
    text security_stamp
  }
  asp_net_roles {
    uuid id PK
    varchar name "Manager | Employee"
  }
  asp_net_user_roles {
    uuid user_id PK,FK
    uuid role_id PK,FK
  }
  stores {
    int id PK
    varchar name "unique with city+address (any case)"
    varchar address
    varchar city
    boolean is_active
  }
  products {
    int id PK
    varchar sku "unique, upper case"
    varchar name
    boolean is_active
  }
  visits {
    int id PK
    int store_id FK
    uuid employee_id FK
    date planned_date
    varchar status
    timestamptz started_at
    timestamptz submitted_at
    timestamptz cancelled_at
    uuid created_by_id FK
    uuid cancelled_by_id FK
  }
  visit_product_checks {
    int id PK
    int visit_id FK "unique with product_id"
    int product_id FK
    varchar stock_status "NULL until checked"
    varchar note
  }
  visit_issues {
    int id PK
    int visit_id FK
    int product_id FK "optional"
    varchar category
    varchar description
  }
```

**In plain English:** a user (with a role) can be assigned many visits; a store has many visits; a visit has
one or more product checks (one per product) and zero or more issues; a product appears in many checks.
Users ↔ roles is many-to-many through `asp_net_user_roles`; everything else is one-to-many.

### Example records (fictional demo data)

| Table | Row |
|---|---|
| `stores` | `id 1`, ABC Supermarket, King Fahd Rd, Al Olaya, Riyadh, active |
| `products` | `id 1` WATER-500 · `id 2` JUICE-1L · `id 3` CHIPS-150 |
| `asp_net_users` | Ahmed Al-Harbi, ahmed@fieldops.local, active (role `Employee` via `asp_net_user_roles`) |
| `visits` | `id 1`, `store_id 1`, `employee_id` = Ahmed, `planned_date 2026-10-10`, `status 'Submitted'`, `started_at`/`submitted_at` set, `employee_notes` "Store supervisor will place an urgent order…" |
| `visit_product_checks` | (visit 1, product 1, `Available`) · (visit 1, product 2, `Available`) · (visit 1, product 3, `OutOfStock`, note "Shelf empty; none in the storeroom…") |
| `visit_issues` | (visit 1, `ShelfPlacement`, product 3, "Empty chips shelf space given to a competitor brand.") |

Because visit 1 is `Submitted`, it appears in `GET /api/reports`, and its three checks and one issue are
counted on the dashboard.

### Dashboard query mapping

| Metric | Tables / columns | Filters | Classification | Aggregation | Response field | Component |
|---|---|---|---|---|---|---|
| Pending … Cancelled, Total | `visits.status`, `planned_date` | from, to, employeeId, storeId, state | **Derived** from stored status + date + today | `COUNT` per bucket, one query | `visits.{pending,inProgress,overdue,submitted,cancelled,total}` | `MetricCard` in `DashboardPage` |
| Shelf availability | `visit_product_checks.stock_status` (+ `visits.status = 'Submitted'`) | same visit filters | stored stock status | `COUNT … GROUP BY stock_status` | `stock.{available,lowStock,outOfStock}` | Shelf availability card |
| Merchandising issues | `visit_issues.category` (submitted visits) | same | stored category | `COUNT … GROUP BY category` | `issueCount`, `issuesByCategory` | Merchandising issues card |
| Most often out of stock | `visit_product_checks` ⨝ `products` | same | `OutOfStock` | top 5 by count | `topOutOfStockProducts` | table |
| Completion by employee | `visits` ⨝ `asp_net_users.full_name` | same (non-cancelled) | due = `planned_date <= today` | Submitted ÷ due per employee | `employeeCompletion` (`dueVisits`, `submitted`, `overdue`, `completionRate`) | table |

---

## 8. Visit lifecycle and business rules

### Stored status vs derived state

The database stores **what happened** (`visits.status`): `Assigned`, `InProgress`, `Submitted`,
`Cancelled`. What people need to see also depends on **today's date**, which changes every night without
any database change. So the **state** is calculated when reading:

| Stored `status` | `planned_date` vs today (Riyadh) | Shown state |
|---|---|---|
| Assigned | today or later | **Pending** |
| Assigned | before today | **Overdue** |
| InProgress | today or later | **In progress** |
| InProgress | before today | **Overdue** |
| Submitted | any | **Submitted** |
| Cancelled | any | **Cancelled** |

The C# rule is `VisitStates.Classify` (`src/FieldOps.Domain/VisitState.cs`); the SQL used for filters and
counts is `WhereState` (`src/FieldOps.Api/Features/Visits/VisitQueries.cs`). Unit tests pin them together
(`VisitStateTests.Every_status_and_date_combination_maps_to_exactly_one_state`;
`DashboardTests.Dashboard_counts_equal_the_visit_list_counts_for_every_state`). That is why a visit stored
as *Assigned* can show as *Pending* today and *Overdue* tomorrow. An overdue visit can still be started
and completed (`MyVisitTests.An_overdue_visit_can_still_be_started_and_completed`), and rescheduling it
brings it back to Pending.

```mermaid
stateDiagram-v2
  direction LR
  state "STORED: Assigned" as Assigned {
    [*] --> Pending
    Pending --> Overdue: planned date passes
    Overdue --> Pending: rescheduled to today or later
  }
  state "STORED: InProgress" as InProgress {
    [*] --> InProgressShown
    InProgressShown --> OverdueIP: planned date passes
    state "In progress" as InProgressShown
    state "Overdue" as OverdueIP
  }
  [*] --> Assigned: manager assigns
  Assigned --> InProgress: employee starts (on/after planned date)
  InProgress --> Submitted: all checked + notes
  Assigned --> Cancelled: manager, with reason
  InProgress --> Cancelled: manager, with reason
  Submitted --> [*]: locked forever
  Cancelled --> [*]: kept for history
```

*Outer boxes are stored statuses; names inside Assigned/InProgress are derived display states.*

### The 14 business rules

"400" = Business rule violated (or validation), "409" = conflict. Tests named are real test methods.

| Rule | Business meaning & example | Frontend (convenience) | Server enforcement | Database | Tests |
|---|---|---|---|---|---|
| **BR-1** active only | Can't send Ahmed to a closed store | Selects list active items | `VisitAssignmentService.EnsureStore/Employee/ProductsAssignableAsync` → 400 | — | `VisitAssignmentTests.Inactive_or_unknown_store_is_rejected`, `…employee…`, `…products…` |
| **BR-2** not in the past | Can't plan a visit for yesterday | Date field "Today or later" | `Visit.Create` / `Reschedule` → 400 | — | `Past_date_is_rejected_today_is_allowed`, `Reschedule_into_the_past_is_400` |
| **BR-3** one visit per employee+store+day | No double booking | Shows the server's 409 | `EnsureNoDuplicateAsync` → 409 | partial unique index `ux_visits_employee_store_date_active` | `Same_employee_store_and_day_is_409_until_the_first_is_cancelled` |
| **BR-4** ≥ 1 product | A visit must have something to check | Products required | `Visit.Create` → 400 | — | `Create_requires_at_least_one_product` |
| **BR-5** reschedule/reassign only while Assigned | Once started, the plan is fixed | Buttons hidden after start | `Visit.Reschedule/Reassign` → 409 | — | `Reschedule_or_reassign_after_the_employee_started_is_409` |
| **BR-6** only the assigned employee executes | Sara can't fill in Ahmed's visit | No id in calls | queries filter `EmployeeId == currentUser.Id` → 404 | — | `Another_employee_gets_404_on_every_action_and_nothing_changes` |
| **BR-7** start from Assigned, not before the date | Can't start tomorrow's visit today | Start disabled with a hint | `Visit.Start` → 400 (early) / 409 (wrong status) | — | `Cannot_start_before_the_planned_date`, `Starting_twice_or_starting_a_cancelled_visit_is_409` |
| **BR-8** draft saves while InProgress | Each tap is saved; closing the phone loses nothing | Saves per tap | `Visit.RecordCheck` (InProgress only, else 409) | — | `Drafts_are_saved_immediately_and_survive_a_new_session`, `Recording_before_start_is_409` |
| **BR-9** Low/Out of stock need a note | "Out of stock" must be explained | Shows "N notes missing" | `Visit.Submit` lists each missing note → 400 | — | `Submit_requires_a_note_for_stock_problems` |
| **BR-10** all checked, then locked | No half reports; no edits after | Shows unchecked count | `Visit.Submit`; every later change → 409 | status/timestamp CHECK | `Submit_with_unchecked_products_is_400_…`, `A_submitted_report_is_locked_against_every_change`, `Two_simultaneous_submits_produce_exactly_one_success` |
| **BR-11** cancel with reason, never delete | History stays complete | Reason required | `Visit.Cancel` → 400/409; no delete endpoint exists | `ON DELETE RESTRICT` | `Cancel_records_reason_time_and_who_and_keeps_the_visit`, `Cancel_needs_a_reason_and_is_409_once_Submitted_or_Cancelled` |
| **BR-12** deactivate, never delete | Old reports keep their store/product names | Deactivate with confirmation | no delete endpoints; `Deactivate` methods | FK `RESTRICT` | `StoreTests.Deactivate_keeps_the_store_and_reports_open_visits`, `ProductTests.Deactivate_and_activate_round_trip` |
| **BR-13** deactivated employee can't sign in | Leavers lose access at once | — | `AuthController.Login` checks `is_active`; stamp rotated | — | `AuthTests.Inactive_employee_cannot_log_in`, `Deactivated_employee_loses_an_open_session` |
| **BR-14** identity from the session only | Nobody can act "as" someone else | Never sends user ids for "me" | `CurrentUser` from cookie claims | — | `MyVisitTests.List_rejects_an_employeeId_parameter_by_simply_ignoring_it` |

---

## 9. The ABC Supermarket scenario, step by step

The primary acceptance test from the requirements, traced through the code. (It is also automated end to
end: integration test `AbcSupermarketScenarioTests.The_complete_ABC_Supermarket_workflow` and browser test
`web/e2e/abc-scenario.spec.ts`.)

| # | User action | Frontend | API request | Backend logic | Database change | Visible result |
|---|---|---|---|---|---|---|
| 1 | Manager signs in | `LoginPage`, `useLogin` | `POST /api/auth/login` | `AuthController.Login` | reads users/roles; resets failure count | Dashboard |
| 2 | Creates ABC Supermarket | `StoresPage` → `StoreForm`, `useCreateStore` | `POST /api/stores` | `StoreService.CreateAsync` + duplicate check | insert `stores` | Store in list |
| 3 | Registers Ahmed | `EmployeesPage`, `useCreateEmployee` | `POST /api/employees` | `EmployeeService.CreateAsync` (one transaction) | insert `asp_net_users` + `asp_net_user_roles` | Ahmed in list |
| 4–5 | Assigns Ahmed for today with 3 products | `AssignVisitPage`, `useCreateVisit` | `POST /api/visits` | `VisitAssignmentService.CreateAsync` (BR-1,2,3,4) | insert `visits` (Assigned) + 3 `visit_product_checks` | Visit page: Pending, 0 of 3 |
| 6 | (validation) | — | — | as above; failures → 400/409 | none on failure | Error shown on form |
| 7 | Ahmed signs in on phone | `LoginPage` → `MyVisitsPage`, `useMyVisits` | `GET /api/my/visits?state=…` | `MyVisitService.ListAsync` (own visits only) | read | Visit under Upcoming |
| 8 | Starts | `MyVisitPage`, `useStartVisit` | `POST /api/my/visits/{id}/start` | `Visit.Start` (BR-7) | `status` InProgress, `started_at` | Product cards appear |
| 9–11 | Two Available, one Out of stock | `ProductCheckCard`, `useRecordCheck` | `PUT /api/my/visits/{id}/checks/{productId}` ×3 | `Visit.RecordCheck` (BR-8) | update 3 check rows; touch `visits.updated_at` | ✓ per card, "1 note missing" |
| 12–13 | Writes the note (draft) | note field, `useRecordCheck` | `PUT …/checks/{chipsId}` with note | same | `note` saved | "3 of 3 checked" |
| 14 | Observations | `NotesEditor`, `useSaveNotes` | `PUT …/notes` | `Visit.SetEmployeeNotes` | `employee_notes` | "Saved" |
| 15–16 | Submits | `SubmitBar`, `useSubmitVisit` | `POST …/submit` | `Visit.Submit` (BR-9, BR-10) | — or 400 with list | — |
| 17–18 | (stored, locked) | — | — | one `SaveChanges` | `status` Submitted, `submitted_at` | "Report submitted" banner |
| 19 | Manager opens Dashboard | `DashboardPage`, `useDashboard` | `GET /api/dashboard` | `DashboardService.GetAsync` | read | Submitted 1, Out of stock 1 |
| 20 | Opens the report | `ReportsPage` → `ReportDetailPage` | `GET /api/reports`, `GET /api/reports/{id}` | `ReportService` | read | Full report with the chips note |

### Visit assignment sequence

```mermaid
sequenceDiagram
  actor M as Manager
  participant UI as AssignVisitPage
  participant API as VisitsController.Create
  participant S as VisitAssignmentService
  participant V as Visit (domain)
  participant DB as PostgreSQL

  M->>UI: picks store, employee, date, products
  UI->>API: POST /api/visits (cookie + X-FieldOps-Client)
  API->>S: CreateAsync(request)
  S->>DB: store active? employee active Employee? products active?
  S->>DB: another non-cancelled visit same employee+store+day?
  alt rule broken
    S-->>UI: 400 Business rule violated / 409 Conflict
  else ok
    S->>V: Visit.Create(...) — BR-2, BR-4
    S->>DB: INSERT visits + visit_product_checks (one transaction)
    S-->>UI: 201 VisitDetails
    UI->>UI: open /visits/{id}
  end
```

### Product check and submission sequence

```mermaid
sequenceDiagram
  actor E as Employee (phone)
  participant UI as MyVisitPage
  participant API as MyVisitsController
  participant S as MyVisitService
  participant V as Visit (domain)
  participant DB as PostgreSQL

  E->>UI: taps "Out of stock" on Potato Chips
  UI->>API: PUT /api/my/visits/{id}/checks/{productId} {stockStatus, note}
  API->>S: RecordCheckAsync
  S->>DB: load visit WHERE id AND employee_id = me (else 404)
  S->>V: RecordCheck — InProgress? product on visit?
  S->>DB: UPDATE visit_product_checks + visits.updated_at (xmin check)
  S-->>UI: 200 visit (✓ shown)
  E->>UI: writes note, taps Submit
  UI->>API: POST /api/my/visits/{id}/submit
  API->>S: SubmitAsync
  S->>V: Submit — every product checked? notes for Low/Out?
  alt problems
    S-->>UI: 400 "The visit cannot be submitted yet." + details[]
  else complete
    S->>DB: UPDATE visits SET status='Submitted', submitted_at
    S-->>UI: 200 — "Report submitted", visit locked
  end
```

---

## 10. UI → API → database master table

| Menu | User action | React file (hook) | API endpoint | Backend service / method | Database table(s) |
|---|---|---|---|---|---|
| — | Login | `auth/LoginPage.tsx` (`useLogin`) | `POST /api/auth/login` | `AuthController.Login` (Identity) | `asp_net_users`, `asp_net_user_roles`, `asp_net_roles` |
| — | Restore session | `auth/guards.tsx` (`useCurrentUser`) | `GET /api/auth/me` | `AuthController.Me` | `asp_net_users`, roles |
| — | Sign out | `app/AppLayout.tsx` (`useLogout`) | `POST /api/auth/logout` | `AuthController.Logout` | — (cookie removed) |
| Dashboard | Load / date / employee / store / state filters | `dashboard/DashboardPage.tsx` (`useDashboard`) | `GET /api/dashboard?from&to&employeeId&storeId&state` | `DashboardService.GetAsync` + `Filter` | `visits`, `visit_product_checks`, `visit_issues`, `products`, `asp_net_users` |
| Stores | List / search | `stores/StoresPage.tsx` (`useStores`) | `GET /api/stores` | `StoreService.ListAsync` | `stores` |
| Stores | Create / update | `stores/StoreForm.tsx` (`useCreateStore`, `useUpdateStore`) | `POST /api/stores`, `PUT /api/stores/{id}` | `StoreService.CreateAsync`, `UpdateAsync` | `stores` |
| Stores | Activate / deactivate | `StoresPage.tsx` (`useActivateStore`, `useDeactivateStore`) | `POST /api/stores/{id}/activate`, `/deactivate` | `StoreService.ActivateAsync`, `DeactivateAsync` | `stores` (+ count `visits`) |
| Products | List / create / update / (de)activate | `products/ProductsPage.tsx`, `ProductForm.tsx` | `/api/products…` | `ProductService.*Async` | `products` |
| Employees | List / detail | `employees/EmployeesPage.tsx`, `EmployeeDetailPage.tsx` (`useEmployees`, `useEmployee`) | `GET /api/employees`, `GET /api/employees/{id}` | `EmployeeService.ListAsync`, `GetAsync` | `asp_net_users`, `asp_net_user_roles`, `visits` (counts) |
| Employees | Create | `employees/EmployeeForms.tsx` (`useCreateEmployee`) | `POST /api/employees` | `EmployeeService.CreateAsync` | `asp_net_users`, `asp_net_user_roles` |
| Employees | Update | `EmployeeForms.tsx` (`useUpdateEmployee`) | `PUT /api/employees/{id}` | `EmployeeService.UpdateAsync` | `asp_net_users` |
| Employees | Activate / deactivate / reset password | `useEmployeeActions.tsx` (`useActivateEmployee`, `useDeactivateEmployee`, `useResetPassword`) | `POST /api/employees/{id}/activate`, `/deactivate`, `/reset-password` | `EmployeeService.ActivateAsync`, `DeactivateAsync`, `ResetPasswordAsync` | `asp_net_users` (+ count `visits`) |
| Visits | List / detail | `visits/VisitsPage.tsx`, `VisitDetailPage.tsx` (`useVisits`, `useVisit`) | `GET /api/visits`, `GET /api/visits/{id}` | `VisitQueries.ListAsync`, `GetDetailsAsync` | `visits`, `stores`, `asp_net_users`, `visit_product_checks`, `products`, `visit_issues` |
| Visits | Create | `visits/AssignVisitPage.tsx` (`useCreateVisit`) | `POST /api/visits` | `VisitAssignmentService.CreateAsync` | `visits`, `visit_product_checks` (insert); `stores`, `asp_net_users`, `products` (read) |
| Visits | Reschedule / reassign / cancel | `visits/VisitActions.tsx` (`useRescheduleVisit`, `useReassignVisit`, `useCancelVisit`) | `POST /api/visits/{id}/reschedule`, `/reassign`, `/cancel` | `VisitAssignmentService.RescheduleAsync`, `ReassignAsync`, `CancelAsync` | `visits` |
| My visits | List | `myVisits/MyVisitsPage.tsx` (`useMyVisits`) | `GET /api/my/visits` | `MyVisitService.ListAsync` → `VisitQueries` (owner = me) | `visits`, `stores` |
| My visits | Start | `myVisits/MyVisitPage.tsx` (`useStartVisit`) | `POST /api/my/visits/{id}/start` | `MyVisitService.StartAsync` → `Visit.Start` | `visits` |
| My visits | Save product check | `myVisits/ProductCheckCard.tsx` (`useRecordCheck`) | `PUT /api/my/visits/{id}/checks/{productId}` | `MyVisitService.RecordCheckAsync` → `Visit.RecordCheck` | `visit_product_checks`, `visits` |
| My visits | Add / remove issue | `myVisits/IssuesEditor.tsx` (`useAddIssue`, `useRemoveIssue`) | `POST …/issues`, `DELETE …/issues/{issueId}` | `AddIssueAsync`, `RemoveIssueAsync` | `visit_issues`, `visits` |
| My visits | Observations | `MyVisitPage.tsx` `NotesEditor` (`useSaveNotes`) | `PUT …/notes` | `SaveNotesAsync` → `Visit.SetEmployeeNotes` | `visits` |
| My visits | Submit | `MyVisitPage.tsx` `SubmitBar` (`useSubmitVisit`) | `POST …/submit` | `SubmitAsync` → `Visit.Submit` | `visits` |
| Reports | List / detail | `reports/ReportsPage.tsx`, `ReportDetailPage.tsx` (`useReports`, `useReport`) | `GET /api/reports`, `GET /api/reports/{visitId}` | `ReportService.ListAsync`, `GetAsync` | `visits`, `stores`, `asp_net_users`, `visit_product_checks`, `visit_issues` |

(React files are under `web/src/features/`; controllers and services under `src/FieldOps.Api/Features/`.)

---

## 11. Error handling and security

### Problem Details (RFC 7807)

Every error from the API has the same JSON shape, e.g.:

```json
{ "type": "…", "title": "Business rule violated.", "status": 400,
  "detail": "The visit cannot be submitted yet.",
  "details": ["Hand Soap 125g: a note is required for OutOfStock.", "Basmati Rice 5kg: stock status not recorded."],
  "traceId": "00-…" }
```

`title` is the headline, `detail` the explanation, `errors` (validation) lists bad fields, `details`
(business rules) lists each problem, `traceId` lets support find the log line. Stack traces and SQL never
reach the browser (`Common/GlobalExceptionHandler.cs`).

### Status codes as actually implemented

| Code | Title (server) | When |
|---|---|---|
| **400** | One or more validation errors occurred. | Missing/malformed fields, bad enum value (`"SoldOut"`, `42`), weak password, From > To |
| **400** | **Business rule violated.** | Past date, inactive store/employee/product, no products, start too early, product not on the visit, **submit with unchecked products or missing notes**, cancel without reason |
| **400** | Missing required header. | Unsafe `/api` request without `X-FieldOps-Client` (CSRF) |
| **401** | Invalid email or password. / Account temporarily locked. / (empty) | Bad login; not signed in |
| **403** | Forbidden | Wrong role (employee → manager API, manager → `/api/my/*`) |
| **404** | Not found. | Unknown id; **another employee's visit**; report for a non-submitted visit |
| **409** | Invalid visit status. | Action not allowed in the current status (start twice, edit after submit, reschedule after start, cancel a submitted visit) |
| **409** | Conflict. | Duplicate visit (BR-3), duplicate store, SKU or email |
| **409** | Concurrent update. | Someone changed the same visit in between (xmin) |
| **409 / 400** | Duplicate record / Related record conflict / Invalid data | A database constraint caught something the service checks missed (races) |
| **500** | An unexpected error occurred. | Anything else (logged with full details on the server) |

> Note: business-rule violations are **400**, not 409. 409 is reserved for "the current state or another
> record conflicts with this change".

### The situations from the requirements

| Situation | Behaviour |
|---|---|
| Invalid login | 401, same message for unknown email and wrong password; lockout after 5 |
| Unauthenticated request | 401 Problem Details; the app returns to login |
| Wrong role | 403 |
| Another employee's visit | 404, identical to a non-existent visit; nothing changes |
| Invalid fields | 400 with `errors` per field |
| Invalid status transition | 409 Invalid visit status |
| Past planned date | 400 Business rule violated |
| Inactive store / employee / product | 400 Business rule violated (with the item named) |
| Duplicate employee/store/day | 409 Conflict ("Visit N already assigns this employee…") |
| Missing product checks / notes | 400 with `details` listing each product |
| Submitting twice | second call 409 (already Submitted); two simultaneous submits → exactly one succeeds (test `Two_simultaneous_submits_produce_exactly_one_success`) |
| Concurrent changes | 409 Concurrent update — "Reload it and try again." |
| Database errors | constraint violations → 409/400 with a safe message; others → 500 |
| CSRF failure | 400 Missing required header |

### Optimistic concurrency (`xmin`) and `Touch()`

PostgreSQL gives every row a hidden version number, `xmin`, which changes on every update. FieldOps maps it
as the visit's row version (`Visit.Version`, `IsRowVersion()` in `VisitConfiguration.cs`). When EF Core
saves a visit it says "update this row **only if** `xmin` is still the value I read". If someone else saved
in between, zero rows match and the API answers **409 Concurrent update**.

A product check or issue lives in another table, so changing it would not change the visit's `xmin`. That
is why every child change calls `Touch()` on the visit (sets `updated_at`), forcing the visit row to update
too. Result: a late draft save racing with *Submit* from another tab fails with 409 instead of quietly
altering a submitted report.

### Why a submitted visit is immutable

A report is evidence: the manager, the brand and possibly the store act on it. If it could change after
submission, nobody could trust the dashboard or past reports. Every change method on `Visit` first checks
the status (`EnsureStatus`), so after `Submitted` they all fail with 409, and there is no delete endpoint.

---

## 12. Implementation status

Last recorded verification: **end of Phase 7, 2026-10-10** (CLAUDE.md "Last verified state";
[phase6-verification.md](phase6-verification.md)). **Not re-run for this guide.**

| Suite | Last recorded result |
|---|---|
| Backend unit tests | 40 passed |
| Backend integration tests (real PostgreSQL) | 153 passed |
| Frontend component tests (Vitest) | 63 passed |
| Browser tests (Playwright, desktop + phone) | 31 passed, 5 skipped (API-only checks run once) — against the dev server, the API-served build and Docker |

| Feature | Status |
|---|---|
| Sign-in, roles, session, CSRF, lockout | Implemented and verified |
| Stores, products, employees (CRUD + (de)activate, reset password) | Implemented and verified |
| Visit assignment, reschedule, reassign, cancel | Implemented and verified |
| Employee visit execution (start, checks, notes, issues, observations, submit) | Implemented and verified |
| Dashboard metrics and filters | Implemented and verified |
| Reports list, detail, print | Implemented and verified (print layout: visually checked only) |
| Export (CSV/Excel), photos, GPS, notifications, offline | Missing (future) |
| Employee-creation rollback path | Implemented, **not covered by a test** (known limitation) |
| Instant session end on deactivation | Known limitation (~1 minute) |

---

## 13. Screenshot checklist

All captured on 2026-10-10 from the Docker copy (`http://localhost:8080`) with fictional demo data
(3 stores, 5 products, Ahmed and Sara, 5 visits). Desktop 1280×860; employee screens as a Pixel 7.
Full inventory with routes, APIs and tables: [screenshots/README.md](screenshots/README.md).

| # | Screen | File | Captured |
|---|---|---|---|
| 1 | Login | `01-login.png` | ✅ |
| 1b | Login error | `01b-login-error.png` | ✅ |
| 2 | Manager landing = Dashboard | `02-dashboard.png` | ✅ |
| 3 | Dashboard annotated | `02-dashboard-annotated.png` | ✅ |
| 4–5 | Dashboard with date + store filter | `02b-dashboard-filtered.png` | ✅ |
| 6 | Visits list | `03-visits-list.png` | ✅ |
| 7 | Visit assignment form | `04-visit-assignment.png` | ✅ |
| 8 | Visit details (pending / submitted) | `04b-…`, `04f-…` | ✅ |
| 9 | Reschedule dialog | `04c-visit-reschedule-dialog.png` | ✅ (reassign dialog: ⏳ not captured) |
| 10 | Cancellation dialog / cancelled visit | `04d-…`, `04e-…` | ✅ |
| 11 | Employee assigned visits | `05-employee-visits.png` | ✅ |
| 12 | Visit not yet startable / in progress | `06-…`, `06b-…` | ✅ |
| 13–14 | Product checks + Out-of-stock validation | `07-product-checks-validation.png` | ✅ |
| 15 | Draft-save result (✓ on saved card) | visible in `06b-…` and `07-…` | ✅ |
| 16–17 | Submitted visit (employee) | `08-visit-submitted.png` | ✅ |
| 18 | Reports list | `09-reports.png` | ✅ |
| 19 | Individual report | `09b-report-detail.png` | ✅ |
| 20–21 | Stores list + form | `10-…`, `10b-…` | ✅ |
| 22–23 | Products list + form | `11-…`, `11b-…` | ✅ |
| 24–25 | Employees list, register (with validation), detail | `12-…`, `12b-…`, `12c-…` | ✅ |
| 26 | Error / empty states | `01b-…`, `07-…`, `12b-…`, `14-not-found.png` | ✅ (an empty list state: ⏳) |
| 27 | Sign-out result | `15-signed-out.png` | ✅ |
| 28 | Database ER diagram | `13-database-erd.png` | ✅ (rendered from the Mermaid diagram in §7) |
| — | **Overdue** visit | — | ⏳ **Pending:** cannot exist in fresh data (BR-2 forbids past dates); capture after a planned day has passed without submission |

---

## 14. Current limitations

From [project-summary.md](project-summary.md) (authoritative list), in short:

- Deactivated employee's open session works for up to ~1 minute.
- Employee-creation rollback path not covered by a test.
- JS bundle > 500 kB (no code splitting) → slower first load on phones.
- Visit-list filters are tall on phones.
- Dashboard not live (refreshes on open/focus).
- Docker setup is plain HTTP on localhost; real use needs an HTTPS reverse proxy.
- Session-cookie keys not encrypted at rest in Docker.
- Swagger UI only in Development.
- No self-service password reset, no MFA, no exports, no photos, no offline mode.
- One business time zone (Asia/Riyadh) for all stores.
- Browser tests leave their test data in the database they run against.

---

## 15. Future roadmap (suggestions only)

> Everything in this section is a **candidate to evaluate**, not something that exists and not a
> commitment. Primary source: "Recommended future improvements" in [project-summary.md](project-summary.md).

### Priority 1 — Reliability and security

| Improvement | Business problem | How it could work | Menus / APIs / data that might change | Considerations |
|---|---|---|---|---|
| HTTPS deployment recipe + health checks | Can't safely put the app on a network yet | Caddy/nginx in front, `BEHIND_PROXY=true`, a `/health` endpoint | Program.cs, docker-compose | Certificates, the proxy as sole entry point |
| Encrypt cookie keys at rest | Key files readable by anyone with disk access | `ProtectKeysWithCertificate` or a key vault | Program.cs config | Certificate management |
| CI pipeline | Regressions found late | GitHub Actions: build, unit, integration (Testcontainers), Vitest, Playwright on each PR | `.github/workflows` | Run time, secrets for e2e |
| Test for employee-creation rollback | Unproven failure path | Integration test forcing the role step to fail | tests only | — |
| Faster deactivation | ~1 min window | Shorter stamp interval or a per-request active check | Auth config | Extra DB reads |

### Priority 2 — Operational improvements

| Improvement | Business problem | How it could work | Might change | Considerations |
|---|---|---|---|---|
| Assignment notifications | Employees learn of visits only when they open the app | Email/push when assigned or rescheduled | new notification service; employee contact data | Delivery provider, opt-out |
| Photo evidence | "Out of stock" relies on trust | Attach photos to checks/issues | new `visit_photos` table (example), object storage, upload API | Size limits, privacy, virus scan |
| GPS visit verification | Can't prove the employee was in the store | Record location at start/submit; compare with store coordinates | `stores` (lat/long), `visits` (start location) | Consent, accuracy indoors |
| Exports | Data needed in Excel / for clients | CSV/Excel of reports and dashboard | `/api/reports/export` (example) | Large files, paging |
| Audit history | Who changed what, when | Append-only change log | new audit table | Storage growth |
| Bulk assignment | Planning many visits is slow | Assign a route/week at once | Visits screen, new bulk endpoint | BR-3 per row, partial failures |

### Priority 3 — Advanced capabilities

| Improvement | Business problem | Notes |
|---|---|---|
| Offline-first field use | Basements and big stores lose signal | Queue checks on the phone and sync later; builds on the existing ordered mutation scope; conflict rules needed |
| Scheduling / route optimisation | Inefficient travel | Needs store coordinates (GPS item first) |
| Advanced analytics | Trends over time, per brand/category | Read-only reporting views or a warehouse |
| ERP / inventory integration | Stock-outs not linked to orders | Push out-of-stock findings to ordering systems |
| AI-assisted image checks | Manual photo review doesn't scale | Depends on photo evidence; accuracy and cost |

---

## 16. Glossary

| Term | Meaning |
|---|---|
| **API** | The server's list of addresses (endpoints) the app calls, e.g. `POST /api/visits` |
| **Endpoint** | One API address + HTTP method |
| **Controller** | C# class that receives requests for one feature |
| **Service** | C# class with the business logic and database work for one feature |
| **DTO** | The shape of data sent/received (Data Transfer Object) |
| **Domain** | Business objects and rules without database code (`FieldOps.Domain`) |
| **EF Core** | Library that turns C# objects into SQL and back |
| **Migration** | A versioned script that creates/changes database tables |
| **Master data** | Slow-changing reference data: stores, products, employees |
| **Transactional data** | Day-to-day records: visits, checks, issues |
| **Visit status** | What is stored: Assigned, InProgress, Submitted, Cancelled |
| **Visit state** | What is shown, calculated with today's date: Pending, In progress, Overdue, Submitted, Cancelled |
| **Product check** | The result for one product on one visit |
| **Merchandising issue** | A shelf problem found on a visit (placement, price label, damage, expiry, promotion, other) |
| **Report** | A submitted visit |
| **Cookie** | Small piece of data the browser stores and sends back automatically; here it carries the session |
| **HttpOnly / SameSite** | Cookie protections against script theft / other websites |
| **CSRF** | An attack where another website makes your browser send a request; blocked by SameSite + a custom header |
| **Problem Details** | The standard JSON shape for API errors (RFC 7807) |
| **Optimistic concurrency** | Save only if nobody else changed the row meanwhile; otherwise 409 |
| **xmin** | PostgreSQL's hidden row version used for that check |
| **TanStack Query** | Frontend library that fetches, caches and refreshes server data |
| **Riyadh "today"** | The business date used for all date rules (`Business:TimeZone`) |

---

## 17. Open questions

These could not be settled from the code alone and are worth confirming with the business owner:

1. **Overdue but in progress:** an employee who started yesterday's visit and didn't submit sees it as
   *Overdue* and can still finish it. Is that the desired policy, or should old visits be closed
   automatically?
2. **Stores in other time zones:** all date rules use Asia/Riyadh. Will stores outside Saudi Arabia be
   added?
3. **Reassigning after start:** BR-5 forbids it. If an employee falls ill mid-visit, the only option is to
   cancel and create a new visit — acceptable?
4. **Identity side tables** (`asp_net_user_claims`, `asp_net_user_logins`, `asp_net_user_tokens`,
   `asp_net_role_claims`): no FieldOps feature uses them. **⚠ Unverified** whether any row is ever written;
   they can stay (Identity requires them).
5. **Your original dashboard screenshot** (89 total visits etc.) was not received; if it came from another
   database, its figures cannot be reconciled with this guide's demo data.
