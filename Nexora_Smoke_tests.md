# Nexora Platform — Application Smoke Test & Verification Checklist

- **Project:** Nexora .NET Microservices Platform
- **Frontend:** Angular 22.3.4 (NgRx 22.0.1; NG-ZORRO 22.2.1)
- **Backend:** .NET 10 microservices
- **API Gateway:** `http://localhost:5000`
- **Frontend URL:** `http://localhost:8088` (`.env.example`; Compose fallback is 8080 when `EDGE_PORT` is unset)
- **Checklist updated:** 2026-12-22

> Purpose: Run this checklist after code changes, builds, container restarts, or before an application release. Mark each item PASS, FAIL, or BLOCKED and record the date, tester, and evidence.

---

## 1. Test execution record

| Field | Value |
|---|---|
| Test run date/time | |
| Tester | |
| Git branch / commit | |
| Environment | Local / Staging / Production |
| Frontend build result | |
| Backend build result | |
| Docker Compose result | |
| Overall result | PASS / FAIL / BLOCKED |

### Result definitions

- **PASS** — Actual result matches the expected result.
- **FAIL** — Actual result does not match the expected result.
- **BLOCKED** — Test could not be performed because a dependency, account, or environment was unavailable.
- Record actual HTTP status, response, screenshot, log excerpt, or other evidence for failures.

---

## 2. Pre-flight checks

| ID | Test | Expected result | Status |
|---|---|---|---|
| PRE-01 | Run `dotnet build` from the solution root | All application projects build successfully | |
| PRE-02 | Run `npm run build` from `nexora-frontend` | Angular 22 production/SSR build completes successfully | |
| PRE-03 | Run `npm audit` in `nexora-frontend` | No dependency audit findings | |
| PRE-04 | Run `npm audit --omit=dev` | No production dependency audit findings | |
| PRE-05 | Run `docker compose config -q` | Compose configuration validates successfully | |
| PRE-06 | Run `docker compose ps` | Required containers are running and healthy | |
| PRE-07 | Open `http://localhost:8088/` | Frontend loads through the Docker edge (`8080` if `EDGE_PORT` is unset) | |
| PRE-08 | Open `http://localhost:5000` or the configured gateway health endpoint | Gateway is reachable | |

**Commands**

```powershell
# Backend — solution root
dotnet build

# Frontend — run from the repository root
Push-Location .\nexora-frontend
npm ci
npm run build
npm audit
npm audit --omit=dev
Pop-Location

# Solution root
docker compose config -q
docker compose ps
```

---

### Automated PowerShell smoke test

Run these commands from the repository root:

```powershell
# Infrastructure, frontend, gateway, and unauthenticated API checks.
# Prompts for the ADMIN password unless -SkipLogin is supplied.
.\Nexora_Smoke_tests.ps1

# Also verify that a normal USER is denied ADMIN API routes.
.\Nexora_Smoke_tests.ps1 -UserEmail "user@example.com"

# Run checks that do not require credentials.
.\Nexora_Smoke_tests.ps1 -SkipLogin

# Skip optional infrastructure/frontend checks when unavailable.
.\Nexora_Smoke_tests.ps1 -SkipDocker -SkipFrontend
```

Optional parameters: `-BaseUrl`, `-FrontendUrl`, `-AdminEmail`, `-UserEmail`, `-SkipDocker`, `-SkipFrontend`, and `-SkipLogin`. A timestamped report is written to `test-results/`.

The script does not create, update, or delete business records. When login checks are enabled, it sends a login `POST`, which may create or refresh authentication-session state. Passwords and access tokens are not written to the report.

---

## 3. Authentication smoke tests

Use test accounts created for the environment. Do not store passwords, access tokens, refresh tokens, or OTP values in this document.

| ID | Test | Expected result | Status |
|---|---|---|---|
| AUTH-01 | Register a new user with valid data | HTTP 201; account registration accepted | |
| AUTH-02 | Verify registration using the valid OTP | HTTP 200; account becomes verified | |
| AUTH-03 | Login with valid credentials | HTTP 200; access token and user information returned | |
| AUTH-04 | Login with an incorrect password | Request rejected; no authenticated session created | |
| AUTH-05 | Load the authenticated account | HTTP 200; current user and role returned | |
| AUTH-06 | Refresh a valid session | HTTP 200; session/token refreshed | |
| AUTH-07 | Logout | HTTP 200; session invalidated | |
| AUTH-08 | Attempt refresh after logout | HTTP 400 expected; logged-out refresh session rejected | |
| AUTH-09 | Request password reset and complete valid OTP flow | Reset flow succeeds | |
| AUTH-10 | Change password and login with the new password | New password works | |
| AUTH-11 | Attempt login using the old password after change | Login rejected | |
| AUTH-12 | Update account email and login using the updated email | Update succeeds; updated email can authenticate | |
| AUTH-13 | Access protected endpoint without a token | HTTP 401 or 403 | |
| AUTH-14 | Access protected endpoint with an invalid/expired token | Request rejected; no protected data returned | |

Known auth routes include:

- `POST /api/v1/auth/login`
- `GET /api/v1/auth/account`

Use the current API contract for registration, OTP, refresh, logout, password reset, and email-update routes; do not assume route names from this checklist.

---

## 4. Frontend navigation and authorization

Run these tests in a browser at `http://localhost:8088/` through the Docker edge (`8080` if `EDGE_PORT` is unset).

### 4.1 Logged-out visitor

| ID | Test | Expected result | Status |
|---|---|---|---|
| UI-01 | Open the home page `/` | Public product page loads | |
| UI-02 | Open `/admin/products` directly while logged out | Redirect to `/auth/login` | |
| UI-03 | Open `/admin/overview` directly while logged out | Redirect to `/auth/login` | |
| UI-04 | Open `/orders` while logged out | Redirect to `/auth/login` | |
| UI-05 | Open `/profile` while logged out | Redirect to `/auth/login` | |
| UI-06 | Open `/products/:id` for an existing product | Public product detail page loads | |

### 4.2 Authenticated USER

| ID | Test | Expected result | Status |
|---|---|---|---|
| USER-01 | Login using a normal USER account | Login succeeds | |
| USER-02 | Open the home page | Public navigation and products are visible | |
| USER-03 | Inspect the header | Admin-only navigation links are not shown | |
| USER-04 | Open `/orders` | User can access their orders page | |
| USER-05 | Open `/profile` | User can access their profile | |
| USER-06 | Enter `/admin/products` directly | Admin guard redirects the USER to `/` | |
| USER-07 | Enter `/admin/overview` directly | Admin guard redirects the USER to `/` | |
| USER-08 | Try other admin routes directly | Admin guard denies access | |
| USER-09 | Logout and revisit a protected route | Redirect to login | |

### 4.3 Authenticated ADMIN

| ID | Test | Expected result | Status |
|---|---|---|---|
| ADMIN-01 | Login using the ADMIN account | Login succeeds | |
| ADMIN-02 | Inspect the home-page header | Admin navigation links are visible | |
| ADMIN-03 | Click **Admin Overview** | `/admin/overview` opens | |
| ADMIN-04 | Click **Customers** | `/admin/customers` opens | |
| ADMIN-05 | Click **Products** | `/admin/products` opens without manually editing the URL | |
| ADMIN-06 | Click **Reports** | `/admin/reports` opens | |
| ADMIN-07 | Click **Payments** | `/admin/payments` opens | |
| ADMIN-08 | Open `/orders` | Admin order-management view opens | |
| ADMIN-09 | Open `/profile` | Profile page opens | |
| ADMIN-10 | Refresh a protected admin route directly | Admin remains authenticated and route loads | |
| ADMIN-11 | Logout and revisit an admin route | Redirect to login | |

Admin-only route list:

- `/admin/overview`
- `/admin/customers`
- `/admin/products`
- `/admin/reports`
- `/admin/payments`

---

## 5. ProductService smoke tests

| ID | Test | Expected result | Status |
|---|---|---|---|
| PROD-01 | Load public product listing | Products are returned | |
| PROD-02 | Load product details | Correct product details are returned | |
| PROD-03 | Filter/search products | Results match the selected filters/search | |
| PROD-04 | Test pagination with page size 1 | Correct page and total metadata returned | |
| PROD-05 | Submit invalid zero pagination values | HTTP 400 | |
| PROD-06 | Create a product as ADMIN | Product is created successfully | |
| PROD-07 | Update a product as ADMIN | Changes persist | |
| PROD-08 | Discontinue a product as ADMIN | Status changes to Discontinued | |
| PROD-09 | Delete a product as ADMIN | Product is soft-deleted according to the API contract | |
| PROD-10 | Request deleted products without ADMIN authorization | Access denied; non-admin receives HTTP 403 where applicable | |
| PROD-11 | Upload a supported image (JPG/PNG/WebP/GIF) | Upload succeeds and returns media URL | |
| PROD-12 | Upload an unsupported file type | Request rejected | |
| PROD-13 | Open a returned MinIO image URL | HTTP 200 and correct image content type | |
| PROD-14 | Attempt product-management API calls without authentication | HTTP 401 or 403 | |

Known media endpoints:

- `POST /api/v1/media/upload`
- `POST /api/v1/media/upload-multiple`

Known product status values:

- `Active = 0`
- `Discontinued = 1`
- `OutOfStock = 2`

---

## 6. CustomerService smoke tests

| ID | Test | Expected result | Status |
|---|---|---|---|
| CUST-01 | List customers as ADMIN | Customer list and paging data returned | |
| CUST-02 | Load customer details | Correct customer returned | |
| CUST-03 | Search customers | Matching results returned | |
| CUST-04 | Filter and sort customers | Results follow requested filter and sort | |
| CUST-05 | Create a customer as ADMIN | Customer created | |
| CUST-06 | Update a customer as ADMIN | Changes persist | |
| CUST-07 | Soft-delete a customer as ADMIN | Customer is soft-deleted | |
| CUST-08 | Request deleted customers with authorized ADMIN access | Deleted records are included when requested | |
| CUST-09 | Call protected customer APIs without authentication | HTTP 401 or 403 | |
| CUST-10 | Verify customer status values | `Active = 0`, `Blocked = 1` | |

Use disposable test records. Do not modify known verification records unless intentionally testing them.

---

## 7. OrderService smoke tests

| ID | Test | Expected result | Status |
|---|---|---|---|
| ORD-01 | Create an order with valid product/customer data | Order is created and persisted | |
| ORD-02 | Create an order with an invalid product | Request rejected | |
| ORD-03 | Create an order with insufficient stock | Request rejected; stock is not oversold | |
| ORD-04 | Load order list | Correct orders returned for the current user/admin | |
| ORD-05 | Load order details | Correct order and line items returned | |
| ORD-06 | Perform a permitted order status transition | Status changes and persists | |
| ORD-07 | Attempt an invalid status transition | Request rejected | |
| ORD-08 | Cancel an eligible order | Cancellation persists and related stock behavior is correct | |
| ORD-09 | Verify repeated event handling | Duplicate event does not apply duplicate business effects | |
| ORD-10 | Verify user/admin order views | USER sees their orders; ADMIN sees management view | |

---

## 8. PaymentService smoke tests

| ID | Test | Expected result | Status |
|---|---|---|---|
| PAY-01 | Load payment-management page as ADMIN | Page loads | |
| PAY-02 | Load payment information for an order | Correct payment information returned | |
| PAY-03 | Complete the supported Cash on Delivery flow | Payment/order state is correct | |
| PAY-04 | Perform an eligible refund | Refund operation succeeds and persists | |
| PAY-05 | Attempt unauthorized payment-management operation | Request denied | |
| PAY-06 | Access payment admin page as USER | Access denied by frontend/backend authorization | |

---

## 9. ReportService and messaging smoke tests

| ID | Test | Expected result | Status |
|---|---|---|---|
| REP-01 | Open `/admin/reports` as ADMIN | Reports page loads | |
| REP-02 | Load report dashboard | Revenue, order, low-stock, and top-selling metrics returned | |
| REP-03 | Load revenue report | Daily/monthly/yearly data and paging returned | |
| REP-04 | Load stock snapshots | Product stock snapshot data returned | |
| REP-05 | Load low-stock snapshots | Only qualifying low-stock products returned | |
| REP-06 | Load top-selling snapshots | Results ordered by sales metric | |
| REP-07 | Update product stock through ProductService | Stock snapshot event is published | |
| REP-08 | Verify ReportService consumes stock event | Snapshot is inserted/updated in report database | |
| REP-09 | Change order status to a sale/cancellation state | Corresponding stock/sales snapshot is updated | |
| REP-10 | Inspect RabbitMQ queues/consumers | Expected consumers are connected; no unexplained backlog | |
| REP-11 | Inspect ReportService logs after event processing | No consumer exceptions or repeated processing failures | |

Known report endpoints:

- `GET /api/v1/reports`
- `GET /api/v1/reports/dashboard`
- `GET /api/v1/reports/revenue`
- `GET /api/v1/reports/stock-snapshots`
- `GET /api/v1/reports/stock-snapshots/low-stock?pageSize=20`
- `GET /api/v1/reports/stock-snapshots/top-selling?pageSize=10`

---

## 10. Infrastructure dependency checks

| ID | Dependency | Expected result | Status |
|---|---|---|---|
| INF-01 | PostgreSQL | Container healthy; application databases reachable | |
| INF-02 | RabbitMQ | Container healthy; application connections and consumers available | |
| INF-03 | Redis | Container healthy; cache/session operations work | |
| INF-04 | MinIO | Container healthy; bucket and object operations work | |
| INF-05 | Mailpit | SMTP service available; test emails/OTPs can be inspected | |
| INF-06 | API Gateway | Routes requests to the intended services | |
| INF-07 | AuthService | Authentication endpoints respond | |
| INF-08 | NotificationService | Message consumers process notification events | |
| INF-09 | AggregatorService | Admin overview aggregation responds | |

Useful commands:

```powershell
docker compose ps
docker compose logs --tail=100 apigateway authservice
docker compose logs --tail=100 productservice reportservice
docker compose logs --tail=100 rabbitmq redis postgres
```

Service names may differ if the Compose configuration changes. Check `docker compose ps` before using a service name.

---

## 11. Cross-cutting security checks

| ID | Test | Expected result | Status |
|---|---|---|---|
| SEC-01 | Call protected API without a token | HTTP 401 or 403 | |
| SEC-02 | Call admin API using a normal USER token | HTTP 403 or equivalent authorization denial | |
| SEC-03 | Call admin API using an ADMIN token | Authorized operation succeeds | |
| SEC-04 | Inspect browser storage and application logs | No passwords, OTPs, or secrets are logged | |
| SEC-05 | Verify refresh token cookie | HttpOnly and configured SameSite policy are present | |
| SEC-06 | Logout then reuse old refresh session | Refresh rejected | |
| SEC-07 | Verify API response errors | No stack traces or internal secrets exposed to clients | |
| SEC-08 | Verify deleted/soft-deleted data access | Only authorized roles can request restricted records | |

Frontend guards improve navigation and user experience; backend authorization remains the security boundary. Always verify authorization at the API as well as in the browser.

---

## 12. Final release decision

| Gate | Result |
|---|---|
| Backend build | PASS / FAIL / BLOCKED |
| Frontend build | PASS / FAIL / BLOCKED |
| Dependency audit | PASS / FAIL / BLOCKED |
| Compose validation | PASS / FAIL / BLOCKED |
| Containers healthy | PASS / FAIL / BLOCKED |
| Authentication tests | PASS / FAIL / BLOCKED |
| USER/ADMIN authorization tests | PASS / FAIL / BLOCKED |
| Product tests | PASS / FAIL / BLOCKED |
| Customer tests | PASS / FAIL / BLOCKED |
| Order tests | PASS / FAIL / BLOCKED |
| Payment tests | PASS / FAIL / BLOCKED |
| Report/messaging tests | PASS / FAIL / BLOCKED |
| Cross-cutting security tests | PASS / FAIL / BLOCKED |

### Outstanding defects / blocked tests

| Test ID | Issue | Severity | Owner | Resolution / evidence |
|---|---|---|---|---|
| | | | | |

### Sign-off

- [ ] All critical tests passed.
- [ ] Failed tests have been resolved or formally accepted.
- [ ] Blocked tests are documented.
- [ ] Evidence/logs are retained.
- [ ] Release decision approved.

**Final decision:** GO / NO-GO

---

## 13. Verification history (previously reported results)

These are historical results reported during development, not a substitute for rerunning the checklist against the current build. At the time of those reports, the frontend used Angular 18.2.1, NgRx 18.1.1, and NG-ZORRO 18.2.1; the current stack is listed at the top of this document.

- .NET solution build: passed.
- Angular 18.2 production build: passed; 13 static routes prerendered (historical result; rerun against the current commit).
- Angular warning `NG8107` in the order-management template: fixed by replacing `order.items?.length || 0` with `order.items.length`; subsequent build completed without that warning.
- `npm audit --audit-level=high`: reported zero vulnerabilities.
- `npm audit --omit=dev --audit-level=high`: reported zero vulnerabilities.
- `docker compose config -q`: passed.
- Docker Compose containers: reported healthy at the last readiness check.
- Auth flows: registration, OTP verification, login, account, refresh, logout, password reset, password change, and email update were reported verified.
- Product, customer, order, and payment features: reported verified during development.
- ReportService stock snapshot event flow: end-to-end event publication and consumption reported verified.
- Angular admin route guard: added to the five admin routes; production build passed.
- Admin Products header link: added under the ADMIN-only navigation section; production build passed.
- USER-versus-ADMIN browser authorization smoke tests: still require explicit final execution and recording in this checklist.
