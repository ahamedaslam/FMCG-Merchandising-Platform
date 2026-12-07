# FieldOps API reference

Generated from the API's own OpenAPI document. The raw document is in
[`openapi.v1.json`](openapi.v1.json). To browse and try the API interactively, run the API in
Development and open **Swagger UI** at http://localhost:5180/swagger. Sign in with
`POST /api/auth/login` first; Swagger UI then sends the session cookie and the CSRF header
automatically.

## Rules that apply to every endpoint

- **Base URL:** the same origin as the app. In development that's `http://localhost:5180`
  (or `:5173` through the Vite proxy); with Docker it's `http://localhost:8080`.
- **Sign-in:** `POST /api/auth/login` sets an HttpOnly cookie named `fieldops.auth`. The cookie
  lasts 8 hours and is renewed while you use the app. There are no tokens to handle.
- **Roles:**
  - `/api/my/visits/*` is for field employees only. An employee only ever sees their own visits,
    and anyone else's visit returns **404**.
  - Every other `/api/*` endpoint except `/api/auth/*` is for managers only.
  - A wrong role gets **403**; not signed in gets **401**.
- **CSRF header:** every `POST`/`PUT`/`DELETE` to `/api` must send `X-FieldOps-Client: <any value>`.
  Without it the API answers **400** "Missing required header.".
- **Errors** are [Problem Details](https://www.rfc-editor.org/rfc/rfc7807) (`application/problem+json`)
  with `title`, `detail`, `status` and `traceId`:
  - validation errors (**400**) list the problem fields under `errors`
  - business-rule errors list their reasons under `details`
  - **409** means a business-rule conflict (e.g. the visit is no longer in a state that allows
    the change) or that someone else changed the same visit first
- **Enums** travel as names (`"OutOfStock"`), never numbers.
- **Lists** are paged: `page` (from 1) and `pageSize` (default 20, max 100) go in, and
  `{ items, page, pageSize, totalCount, totalPages }` comes back.
- **Dates:** `plannedDate`, `from` and `to` are calendar dates (`2026-10-12`). "Today" and "overdue"
  are calculated on the server in the business time zone (`Business:TimeZone`, default Asia/Riyadh).
- **401/403** responses are left out of the lists below because every protected endpoint can return them.

## Visit states

The status column is stored in the database: `Assigned`, `InProgress`, `Submitted`, `Cancelled`.
The **state** shown in the app and used in filters is calculated from it:
`Pending`, `InProgress`, `Overdue` (planned date before today and not yet submitted or cancelled),
`Submitted`, `Cancelled`.

## Visits

### `GET /api/visits`

Lists visits, newest planned date first, with filters.

Query: `EmployeeId` (string (uuid)), `StoreId` (integer), `From` (string (date)), `To` (string (date)), `State` (`Pending` / `InProgress` / `Overdue` / `Submitted` / `Cancelled`), `NeedsReassignment` (boolean), `Page` (integer), `PageSize` (integer)

Responses:
- **200** OK
- **400** Bad Request

### `POST /api/visits`

Assigns a visit: one employee, one store, one day, with the products to check.

Body: `CreateVisitRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `storeId` | integer | yes |  |
| `employeeId` | string (uuid) | yes |  |
| `plannedDate` | string (date) | yes | A business day in Saudi time, e.g. "2026-10-12". Today or later |
| `instructions` | string |  | max 2000 characters |
| `productIds` | integer[] | yes | Products the employee must check. At least one; duplicates are ignored |

Responses:
- **201** Assigned. Status is Assigned and every product check is empty.
- **400** Invalid fields, past date, inactive or unknown store/employee/product.
- **409** This employee already has a visit to this store on that day.

### `GET /api/visits/{id}`

The full visit, including product checks and issues.

Responses:
- **200** OK
- **404** Not Found

### `POST /api/visits/{id}/reschedule`

Moves an Assigned visit to another day (today or later).

Body: `RescheduleVisitRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `plannedDate` | string (date) | yes |  |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** The visit is no longer Assigned, or the new day would create a duplicate.

### `POST /api/visits/{id}/reassign`

Gives an Assigned visit to another active employee.

Body: `ReassignVisitRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `employeeId` | string (uuid) | yes |  |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** The visit is no longer Assigned, or the new employee already has this visit.

### `POST /api/visits/{id}/cancel`

Cancels an Assigned or In Progress visit. A reason is required; the visit is kept.

Body: `CancelVisitRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `reason` | string | yes | max 500 characters |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** The visit is already Submitted or Cancelled.

## Stores

### `GET /api/stores`

Lists stores with search, filters and paging, ordered by name.

Query: `Search` (string), `City` (string), `IsActive` (boolean), `Page` (integer), `PageSize` (integer)

Responses:
- **200** OK
- **400** Bad Request

### `POST /api/stores`

Creates an active store.

Body: `SaveStoreRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `name` | string | yes | max 150 characters |
| `address` | string | yes | max 300 characters |
| `city` | string | yes | max 100 characters |
| `contactName` | string |  | max 100 characters |
| `contactPhone` | string |  | Digits with optional leading + and spaces/dashes, e.g. +966 50 123 4567; max 30 characters |

Responses:
- **201** Created. The Location header points at the new store.
- **400** Missing or invalid fields.
- **409** The same store (name, city and address, ignoring case) already exists.

### `GET /api/stores/{id}`

Gets one store.

Responses:
- **200** OK
- **404** Not Found

### `PUT /api/stores/{id}`

Replaces a store's editable details. Active status is changed with activate/deactivate.

Body: `SaveStoreRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `name` | string | yes | max 150 characters |
| `address` | string | yes | max 300 characters |
| `city` | string | yes | max 100 characters |
| `contactName` | string |  | max 100 characters |
| `contactPhone` | string |  | Digits with optional leading + and spaces/dashes, e.g. +966 50 123 4567; max 30 characters |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** Conflict

### `POST /api/stores/{id}/activate`

Makes the store available for new visits again.

Responses:
- **200** OK
- **404** Not Found

### `POST /api/stores/{id}/deactivate`

Stops new visits being assigned to the store. Existing visits and history are kept;
the response says how many open visits still need a decision.

Responses:
- **200** OK
- **404** Not Found

## Reports

### `GET /api/reports`

Submitted visit reports, most recently submitted first, with per-report finding counts.

Query: `From` (string (date)), `To` (string (date)), `EmployeeId` (string (uuid)), `StoreId` (integer), `HasOutOfStock` (boolean), `HasIssues` (boolean), `Page` (integer), `PageSize` (integer)

Responses:
- **200** OK
- **400** Bad Request

### `GET /api/reports/{visitId}`

One report: store, employee, planned date, actual start and submission times, every product
result, issues and the employee's observations.

Responses:
- **200** OK
- **404** Not Found

## Products

### `GET /api/products`

Lists products with search, filters and paging, ordered by name.

Query: `Search` (string), `Category` (string), `IsActive` (boolean), `ImportId` (integer), `Page` (integer), `PageSize` (integer)

`ImportId` (an `id` from `GET /api/products/imports`) lists only the products created by that import.

Every product (`ProductDto`) carries `importId` and `importFileName`: the import that created it and
that import's file name. Both are null for a product created on its own with `POST /api/products`.
It also carries `imageUrl`: the product image (see "Product images" below), or null.

Responses:
- **200** OK
- **400** Bad Request (for example `ImportId` below 1)

### `POST /api/products`

Creates an active product. The SKU is normalised to upper case.

Body: `CreateProductRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `sku` | string | yes | Letters, digits, dot, dash, underscore. Stored in upper case. Cannot be changed later; max 50 characters |
| `name` | string | yes | max 150 characters |
| `brand` | string |  | max 100 characters |
| `category` | string |  | max 100 characters |

Responses:
- **201** Created.
- **400** Missing or invalid fields.
- **409** The SKU already exists (ignoring case).

### `POST /api/products/import`

Creates many active products at once (all or nothing). Max 1000 rows.

The server checks every row and saves all of them in one transaction, or saves nothing and returns
every problem together. Each row follows the same rules as `POST /api/products`.

Body: `ImportProductsRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `rows` | array of `CreateProductRequest` | yes | 1 to 1000 rows. Each row has `sku`, `name`, `brand`, `category` (same rules as a single create) |
| `fileName` | string |  | The Excel file the rows came from (max 255 characters). Saved in the import history |

Result: `ImportProductsResult` with `created` (the number of products saved) and `importId` (the id of its import-history record).

Example request and response:

```json
{ "fileName": "products.xlsx", "rows": [
  { "sku": "juice-1l", "name": "Orange Juice 1L", "brand": "Sunvale", "category": "Beverages" },
  { "sku": "water-500", "name": "Mineral Water 500ml" } ] }
```

```json
{ "created": 2, "importId": 7 }
```

Responses:
- **200** All rows were created.
- **400** One or more rows are invalid, duplicated in the file, or the SKU already exists. Nothing was saved.

Error keys in a **400** are `Rows[i].Field`, where `i` is the **0-based** index into `rows`
(the first row is `Rows[0]`). Examples:
- `Rows[1].Name`: the name is missing
- `Rows[2].Sku`: invalid characters, appears more than once in the file (the message says which
  row it first appeared at), or a product with that SKU already exists

A successful import also writes one line of import history, in the same transaction as the products,
and each created product is linked to it (`importId`).
Who imported and when come from the server (the signed-in manager and the server clock), never from
the request. A failed import saves nothing, so it leaves no history line.

### `GET /api/products/imports`

Lists past product imports (file name, who, when, how many rows), newest first.

Query: `Page` (integer), `PageSize` (integer)

Each item (`ProductImportDto`): `id`, `fileName` (null if none was sent), `rowCount`, `importedAt`,
`importedById`, `importedByName`.

Responses:
- **200** OK
- **400** Bad Request

### `GET /api/products/imports/{id}`

Gets one import-history record (`ProductImportDto`, as above).

Responses:
- **200** OK
- **404** No import with that id.

### Product images

Managers upload and remove images; **every signed-in user** (employees too) can view them.
Files are stored by `Storage:Provider` (a local folder or a private S3 bucket) and always served by the API.

#### `PUT /api/products/{id}/image` (manager)

Sets or replaces the image. Body: `multipart/form-data` with the file in field **`file`**: a JPG, PNG
or WebP up to 4 MB. The server checks the real file content (not the name), turns phone photos upright,
shrinks it to fit 600 × 600 (never enlarges) and stores it as WebP. Returns the product with its new `imageUrl`.

Responses:
- **200** The product.
- **400** No file, over 4 MB, or not a JPG/PNG/WebP image (error key `file`). Nothing is stored.
- **403** Not a manager. **404** Unknown product.

#### `DELETE /api/products/{id}/image` (manager)

Removes the image (fine if there is none). Returns the product with `imageUrl: null`.

#### `GET /api/products/{id}/image`

The image (`image/webp`). Use the product's `imageUrl`: it ends in `?v=<version>` and a new image gets a
new version, so that URL is cached for a year (`immutable`). Without the current version the image is
still returned but must be revalidated (`no-cache`).

Responses:
- **200** The image. **401** Not signed in. **404** Unknown product, or it has no image.

### `GET /api/products/{id}`

Gets one product.

Responses:
- **200** OK
- **404** Not Found

### `PUT /api/products/{id}`

Updates name, brand and category. The SKU cannot be changed.

Body: `UpdateProductRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `name` | string | yes | max 150 characters |
| `brand` | string |  | max 100 characters |
| `category` | string |  | max 100 characters |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found

### `POST /api/products/{id}/activate`

Allows the product on new visits again.

Responses:
- **200** OK
- **404** Not Found

### `POST /api/products/{id}/deactivate`

Stops the product being added to new visits. Existing visits keep it.

Responses:
- **200** OK
- **404** Not Found

## MyVisits

### `GET /api/my/visits`

My visits, newest planned date first. Use state=Pending for to-do, state=Submitted for history.

Query: `From` (string (date)), `To` (string (date)), `State` (`Pending` / `InProgress` / `Overdue` / `Submitted` / `Cancelled`), `Page` (integer), `PageSize` (integer)

Responses:
- **200** OK
- **400** Bad Request

### `GET /api/my/visits/{id}`

One of my visits: store details, instructions, products to check, my results so far.

Responses:
- **200** OK
- **404** Not Found

### `POST /api/my/visits/{id}/start`

Starts the visit (Assigned → In Progress). Allowed on or after the planned date.

Responses:
- **200** OK
- **400** Before the planned date.
- **404** Not Found
- **409** Not Assigned (already started, submitted or cancelled).

### `PUT /api/my/visits/{id}/checks/{productId}`

Saves (or changes) the result for one product. Saved immediately as a draft.

Body: `RecordCheckRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `stockStatus` | `Available` / `LowStock` / `OutOfStock` | yes |  |
| `note` | string |  | Required before submit when LowStock or OutOfStock; max 1000 characters |

Responses:
- **200** OK
- **400** Invalid status, or the product is not part of this visit.
- **404** Not Found
- **409** The visit is not In Progress.

### `POST /api/my/visits/{id}/issues`

Adds a merchandising issue (shelf placement, pricing, damaged, expired, promotion, other).

Body: `AddIssueRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `category` | `ShelfPlacement` / `PricingLabel` / `DamagedProduct` / `ExpiredProduct` / `PromotionNotExecuted` / `Other` | yes |  |
| `productId` | integer |  | Optional: the product on this visit the issue is about |
| `description` | string | yes | max 1000 characters |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** Conflict

### `DELETE /api/my/visits/{id}/issues/{issueId}`

Removes an issue added by mistake. Only while In Progress.

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** Conflict

### `PUT /api/my/visits/{id}/notes`

Saves my general observations for the visit.

Body: `SaveNotesRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `notes` | string |  | General observations for the whole visit. Empty clears them; max 4000 characters |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** Conflict

### `POST /api/my/visits/{id}/submit`

Submits the report. After this it is locked and cannot be changed or resubmitted.

Responses:
- **200** OK
- **400** Products without a status, or Low/Out of Stock without a note; "details" lists each one.
- **404** Not Found
- **409** Not In Progress (e.g. already submitted), or changed concurrently.

## Employees

### `GET /api/employees`

Lists field employees (never managers), ordered by name.

Query: `Search` (string), `IsActive` (boolean), `Page` (integer), `PageSize` (integer)

Responses:
- **200** OK
- **400** Bad Request

### `POST /api/employees`

Registers a field employee with an initial password. They can log in immediately.

Body: `CreateEmployeeRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `fullName` | string | yes | max 150 characters |
| `email` | string | yes | Used as the login name; max 256 characters |
| `phoneNumber` | string |  | max 30 characters |
| `password` | string | yes | Initial password chosen by the manager. Policy: 8+ characters with upper, lower and a digit; max 128 characters |

Responses:
- **201** Created.
- **400** Invalid fields, or the password doesn't meet the policy.
- **409** An account with this email already exists.

### `GET /api/employees/{id}`

One employee with open and submitted visit counts.

Responses:
- **200** OK
- **404** Not Found

### `PUT /api/employees/{id}`

Updates name, email (also the login name) and phone.

Body: `UpdateEmployeeRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `fullName` | string | yes | max 150 characters |
| `email` | string | yes | max 256 characters |
| `phoneNumber` | string |  | max 30 characters |

Responses:
- **200** OK
- **400** Bad Request
- **404** Not Found
- **409** Conflict

### `POST /api/employees/{id}/activate`

Allows the employee to log in and receive new visits again.

Responses:
- **200** OK
- **404** Not Found

### `POST /api/employees/{id}/deactivate`

Blocks login, ends open sessions, and reports open visits that need reassignment.

Responses:
- **200** OK
- **404** Not Found

### `POST /api/employees/{id}/reset-password`

Sets a new password chosen by the manager and clears any lockout.

Body: `ResetPasswordRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `newPassword` | string | yes | max 128 characters |

Responses:
- **204** Password changed.
- **400** The password doesn't meet the policy.
- **404** Not Found

## Dashboard

### `GET /api/dashboard`

Execution and shelf metrics, computed in the database. Filters apply to the planned date.
Pending + InProgress + Overdue + Submitted always equals Total; Cancelled is reported separately.
Stock and issue counts come from submitted reports only.

Query: `From` (string (date)), `To` (string (date)), `EmployeeId` (string (uuid)), `StoreId` (integer), `State` (`Pending` / `InProgress` / `Overdue` / `Submitted` / `Cancelled`)

Responses:
- **200** OK
- **400** Bad Request

## Auth

### `POST /api/auth/login`

Signs in with email and password and sets the session cookie.

Body: `LoginRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `email` | string | yes | max 256 characters |
| `password` | string | yes | max 128 characters |

Responses:
- **200** Signed in. Returns the current user.
- **400** Email or password missing or malformed.

### `POST /api/auth/logout`

Ends the session. Safe to call when already signed out.

Responses:
- **204** Signed out.

### `GET /api/auth/me`

Returns the signed-in user. The frontend calls this on load to restore the session.

Responses:
- **200** The current user.
- **401** Not signed in, or the session is no longer valid.

## Demo

Only meaningful when the server has `Demo:Enabled=true` (a public showcase; off by default). While it is
on, `PUT /api/employees/{id}`, `POST .../deactivate` and `POST .../reset-password` answer **409** for the
shared demo employee account.

### `GET /api/demo` (anonymous)

Tells the login page whether to show the demo buttons.

Responses:
- **200** `{ "enabled": true | false }`

### `POST /api/demo/sign-in` (anonymous, CSRF header required)

Signs in to the shared demo manager or demo field employee account, without a password, and sets the
same session cookie as a login. The first demo sign-in of each day (Riyadh time) first replaces all
business data (stores, products, employees, visits) with fresh sample data; manager accounts are kept.

Body: `DemoSignInRequest`

| Field | Type | Required | Notes |
|---|---|---|---|
| `role` | `Manager` \| `Employee` | yes | which demo account |

Responses:
- **200** Signed in. Returns the current user, like a normal login.
- **400** Role missing or not `Manager` / `Employee`.
- **404** The demo is not enabled on this server.
