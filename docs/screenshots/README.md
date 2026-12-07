# Screenshot inventory

Real captures of the running application, taken 2026-10-10 from the **Docker copy**
(`http://localhost:8080`, see README §9) after creating a small **fictional** demo data set through the
app's own API: stores ABC Supermarket, Al Noor Hypermarket, City Fresh Market; 5 products; employees
Ahmed Al-Harbi and Sara Al-Zahrani; 5 visits (1 submitted, 1 in progress, 2 pending, 1 cancelled).
Numbers visible in screenshots are demo values, not real results. Desktop: 1280×860. Employee screens:
Pixel 7 emulation. The annotated dashboard adds numbered labels as a screenshot-only overlay; the
application itself was not modified.

| File | Route | What it shows | API | Tables | Status |
|---|---|---|---|---|---|
| `01-login.png` | `/login` | Sign-in form | — | — | ✅ |
| `01b-login-error.png` | `/login` | Server message for a wrong password | `POST /api/auth/login` (401) | `asp_net_users` | ✅ |
| `02-dashboard.png` | `/dashboard` | Manager landing page, all sections | `GET /api/dashboard` | `visits`, `visit_product_checks`, `visit_issues`, `products`, `asp_net_users` | ✅ |
| `02-dashboard-annotated.png` | `/dashboard` | Same, with numbered areas 1–11 (legend in the guide §4) | same | same | ✅ |
| `02b-dashboard-filtered.png` | `/dashboard?storeId=…&from=…&to=…` | Store filter + "This month" | same | same | ✅ |
| `03-visits-list.png` | `/visits` | Visit list with derived states | `GET /api/visits` | `visits`, `stores`, `asp_net_users` | ✅ |
| `04-visit-assignment.png` | `/visits/new` | Filled assignment form (not submitted) | `POST /api/visits` | `visits`, `visit_product_checks` | ✅ |
| `04b-visit-detail-pending.png` | `/visits/:id` | Pending visit with Reschedule / Reassign / Cancel | `GET /api/visits/{id}` | `visits`, `visit_product_checks`, `products` | ✅ |
| `04c-visit-reschedule-dialog.png` | `/visits/:id` | Reschedule dialog (not confirmed) | `POST /api/visits/{id}/reschedule` | `visits` | ✅ |
| `04d-visit-cancel-dialog.png` | `/visits/:id` | Cancel dialog with reason (not confirmed) | `POST /api/visits/{id}/cancel` | `visits` | ✅ |
| `04e-visit-cancelled.png` | `/visits/:id` | Cancelled visit: who, when, why | `GET /api/visits/{id}` | `visits` | ✅ |
| `04f-visit-detail-submitted.png` | `/visits/:id` | Submitted visit, manager view, no actions | `GET /api/visits/{id}` | `visits`, `visit_product_checks`, `visit_issues` | ✅ |
| `05-employee-visits.png` | `/my/visits` | Employee "To do" groups (phone) | `GET /api/my/visits` | `visits`, `stores` | ✅ |
| `06-visit-not-yet-startable.png` | `/my/visits/:id` | Tomorrow's visit: Start disabled with hint (BR-7) | `GET /api/my/visits/{id}` | `visits` | ✅ |
| `06b-visit-in-progress.png` | `/my/visits/:id` | Started visit, one saved check (✓) | `PUT /api/my/visits/{id}/checks/{productId}` | `visit_product_checks`, `visits` | ✅ |
| `07-product-checks-validation.png` | `/my/visits/:id` | Submit refused: unchecked product + missing note | `POST /api/my/visits/{id}/submit` (400) | `visits`, `visit_product_checks` | ✅ |
| `07b-add-issue-dialog.png` | `/my/visits/:id` | Add issue dialog | `POST /api/my/visits/{id}/issues` | `visit_issues` | ✅ |
| `08-visit-submitted.png` | `/my/visits/:id` | Locked submitted report (phone) | `GET /api/my/visits/{id}` | `visits`, `visit_product_checks`, `visit_issues` | ✅ |
| `08b-employee-history.png` | `/my/visits?tab=history` | Employee history | `GET /api/my/visits` | `visits` | ✅ |
| `09-reports.png` | `/reports` | Reports list with finding badges | `GET /api/reports` | `visits`, `visit_product_checks`, `visit_issues` | ✅ |
| `09b-report-detail.png` | `/reports/:id` | Full report with Print | `GET /api/reports/{visitId}` | same | ✅ |
| `10-stores.png` | `/stores` | Stores list | `GET /api/stores` | `stores` | ✅ |
| `10b-store-form.png` | `/stores` | New store dialog (not saved) | `POST /api/stores` | `stores` | ✅ |
| `11-products.png` | `/products` | Products list | `GET /api/products` | `products` | ✅ |
| `11b-product-form.png` | `/products` | New product dialog (not saved) | `POST /api/products` | `products` | ✅ |
| `12-employees.png` | `/employees` | Employees list | `GET /api/employees` | `asp_net_users`, `asp_net_user_roles` | ✅ |
| `12b-employee-register.png` | `/employees` | Register dialog showing the password rule (nothing sent) | `POST /api/employees` | `asp_net_users`, `asp_net_user_roles` | ✅ |
| `12c-employee-detail.png` | `/employees/:id` | Employee detail with visit counts | `GET /api/employees/{id}` | `asp_net_users`, `visits` | ✅ |
| `13-database-erd.png` | — | ER diagram rendered from the Mermaid source in the guide §7 | — | all | ✅ |
| `14-not-found.png` | `/anything-unknown` | Not-found page | — | — | ✅ |
| `15-signed-out.png` | `/login` | Result of Sign out | `POST /api/auth/logout` | — | ✅ |
| — | `/visits/:id` | Reassign dialog | `POST /api/visits/{id}/reassign` | `visits` | ⏳ Pending — open a pending visit, click **Reassign** |
| — | `/visits?state=Overdue` | An **Overdue** visit | `GET /api/visits` | `visits` | ⏳ Pending — needs a visit whose planned day has passed unsubmitted (BR-2 forbids creating one in the past) |
| — | any list | Empty-list state | — | — | ⏳ Pending — filter a list to no results |
| `dashboard-supplied.png` | `/dashboard` | The user's own dashboard screenshot | — | — | ⏳ Not received |

**How to recapture:** start the Docker copy, then create demo data and capture with a Playwright script
(the scripts used are not part of the repository; any screen can also be captured manually with the
browser's screenshot tool at 1280-px width, or with DevTools' device toolbar set to Pixel 7 for employee
screens). Never capture from a database with real personal data.
