# Phase 6 — End-to-end verification

This document shows how each Phase 6 item from `docs/requirements.md` is proven. Each item is
linked to the automated tests that check it, along with the results from running them.

- **Date run:** 2026-10-10, on the developer's Windows 11 PC (8 logical CPUs).
- **Software:** Node 24.21, .NET SDK 10.0.401, PostgreSQL 17 (local service).
- **Database:** the browser tests (Playwright) ran against the development database
  `fieldops_dev`. They create their own stores, employees and visits with unique names.
  Integration tests create a temporary `fieldops_test_xxxx` database and drop it afterwards.

## Results

| Suite | Command (see CLAUDE.md for setup) | Result |
|---|---|---|
| Backend unit tests | `dotnet test tests\FieldOps.UnitTests` | **40 passed**, 0 failed |
| Backend integration tests (real HTTP + real PostgreSQL) | `dotnet test tests\FieldOps.IntegrationTests` with `FIELDOPS_TEST_ADMIN_CONNECTION` | **150 passed**, 0 failed |
| Frontend typecheck (app + e2e specs) | `npm run typecheck` | clean |
| Frontend lint | `npm run lint` | clean |
| Frontend component tests | `npm test` | **63 passed** (10 files) |
| Browser tests, Vite dev server (:5173 → API :5180) | `npm run e2e` | **31 passed**, 5 skipped, 0 failed |
| Browser tests, **production build served by the API** (:5180) | `npm run build`, then `$env:E2E_BASE_URL="http://localhost:5180"; npm run e2e` | **31 passed**, 5 skipped, 0 failed |

Each browser test runs twice: once on a desktop screen and once on a phone (Pixel 7). The
5 "skipped" tests are API-only security checks. Screen size makes no difference to them, so
they run on desktop only.

## The ABC Supermarket scenario (requirements §8)

`web/e2e/abc-scenario.spec.ts` goes through **all 14 steps using only the UI**. The manager and Ahmed
each have their own browser session, and both are signed in at the same time.

| Step | What the test does and checks |
|---|---|
| 1 | Manager signs in → lands on the Dashboard. |
| 2 | Creates the store "ABC Supermarket …" in the Stores dialog. |
| — | Creates the three products (water, juice, chips) in the Products dialog. |
| 3 | Registers the employee "Ahmed …" in the Employees dialog. |
| 4 | Assigns the visit (store, Ahmed, 3 products, instructions) → visit page shows *Pending*, "0 of 3 checked". |
| 5 | Ahmed signs in in his own session and sees the visit under *Upcoming*. |
| 6 | Opens it, reads the instructions, taps *Start visit* → *In progress*. The manager reloads the visit page and also sees *In progress*. |
| 7–8 | Marks two products *Available* and one *Out of stock*. The page shows "1 note missing". |
| — | Tries to submit without the note → the server refuses with "a note is required". |
| 9 | Writes the out-of-stock note and the visit observations. He reloads the page, and both are still there (draft saving). |
| 10 | Submits → "Report submitted"; the Submit button disappears. |
| 11 | Reloads → the report is locked and shows exactly what he entered. The visit also appears in his *History*. |
| 12 | Manager's Dashboard, filtered to the store: Submitted 1, 3 product checks, chips listed as most often out of stock, Ahmed at 100% completion. |
| 13 | "Out of stock: 1" opens Reports (one row) → report detail: the summary sentence, the chips note, Ahmed's observations, no edit buttons. The manager's visit page shows *Submitted* and has no reschedule, reassign or cancel buttons. |
| 14 | The report is in the unfiltered Reports list and still shows correctly after a reload. |

## Phase 6 checklist → proof

| Item | Proven by |
|---|---|
| **Authentication** | `auth.spec.ts`: sign in/out (the session really ends), wrong password message, cookie is HttpOnly and SameSite=Strict and hidden from JavaScript. `security.spec.ts`: without signing in, the API returns **401** on 6 endpoints and the app redirects to the login page. The ABC scenario signs in two users at once. |
| **Authorization** | `security.spec.ts`: an employee gets **403** from 8 manager reads and 3 manager writes, and nothing changes (the visit stays Assigned, the store stays active). The manager gets **403** from the employee API. Another employee's visit: the UI shows "Visit N was not found.", and all 6 employee endpoints return **404**, the same answer as for a visit that doesn't exist. The data is unchanged afterwards. The assigned employee *can* open and start that same visit, which shows the 404 is about ownership. `auth.spec.ts`: an employee can't open manager pages. |
| **Data persistence** | ABC scenario: pages are reloaded after start, after draft saves, after submit, and on the report. `my-visit.spec.ts`: the manager's API reads back exactly what Ahmed saved. `security.spec.ts`: rejected requests leave the stored visit identical. |
| **Visit status transitions** | ABC scenario: Pending → In progress → Submitted, seen from both sessions. `visits.spec.ts`: reschedule, reassign, cancel (with reason). `security.spec.ts`: after submission, every employee change (start, check, notes, issue, resubmit) and manager change (reschedule, reassign, cancel) returns **409**, and the visit is unchanged. |
| **Product-check validation** | `security.spec.ts`: invalid stock status (`"SoldOut"`, `""`, `null`, `42`) → **400**; a product that is not in the visit → **400**; nothing saved. Submitting with one product unchecked and an out-of-stock without a note → **400** listing both problems, and the visit stays In progress. ABC scenario: the UI shows the server's "a note is required". |
| **Report generation** | ABC scenario steps 13–14 and `dashboard-reports.spec.ts`: the reports list is filtered by out-of-stock, the report detail shows the checks, notes, issues and observations, and a visit that isn't submitted has no report. |
| **Dashboard calculations** | ABC scenario step 12 and `dashboard-reports.spec.ts`: state counts, shelf availability totals, the most-often-out-of-stock list, completion %, and the link from the dashboard to reports with the same filters. Integration tests check the calculations on the server. |
| **Error handling** | `security.spec.ts`: a request missing the `X-FieldOps-Client` header → **400** "Missing required header." and nothing is created. The same request with the header works. Login and logout are protected the same way. The UI shows the server's messages: duplicate visit (409) in `visits.spec.ts`, duplicate store (409) in `master-data.spec.ts`, wrong password, a missing note, and "Visit N was not found.". |
| **Frontend/backend integration** | Every browser test uses the real React app against the real API and PostgreSQL, with no mocked data. The whole suite also passes against the **production build served by the API** (one origin, as it will be deployed). |

## Issues found during Phase 6 and what was done

No application bugs were found. Every failure came from the test setup on this PC:

1. **Component tests failed at random (7 of 63)** when all files ran at once. Each one passed on its
   own. The waits were too short for this PC: Testing Library waited 1 s and Vitest allowed
   5 s per test. These are now 5 s and 20 s (`src/test/setup.ts`, `vite.config.ts`). Two full runs
   both passed 63/63.
2. **Playwright's Chromium was not installed** on this PC: installed with `npx playwright install chromium`.
3. **Browser tests timed out** while every step was actually succeeding. Running several browsers
   in parallel, plus the dev server and a Debug API, overloaded the PC. The changes:
   - The time limits are now 90 s per test and 10 s per check.
   - Tests run one at a time. A bigger machine can run more at once with `E2E_WORKERS`.
4. **On phones, the product drop-down covered the "Assign visit" button.** Mantine's multi-select
   keeps its list open after a pick. A person would tap outside to close it, but the test helper
   never did. The shared `pick` helper (`e2e/support.ts`) now closes a list that stays open.
5. **A product test clicked the wrong row.** Earlier runs left products with the same name, and
   the test clicked before the search had filtered the list. It now waits for "Showing 1–1 of 1".
6. **The e2e files were never type-checked.** `tsconfig.e2e.json` now makes `npm run typecheck`
   cover `playwright.config.ts` and `e2e/`.

New option: `E2E_BASE_URL` (in `playwright.config.ts`) runs the browser tests against any running
server, such as the API serving the production build, without starting Vite.

## Still open (for Phase 7 docs)

These are unchanged from CLAUDE.md "Known limitations":
- A deactivated employee's session can work for up to about 1 minute.
- The rollback path of employee creation is not covered by a test.
- The JS bundle is over 500 kB (the build warns about this).
- Visit filters are tall on phones.
- The dashboard is not live.

Also, the e2e tests leave their test data in `fieldops_dev`. This is harmless, but it grows with
every run.
