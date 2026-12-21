# Hammer Group Enterprise Budgeting & Financial Forecasting ERP — Complete Developer & AI Agent Handoff Guide

**Version:** v1 (2026 Budget & Monthly Close Platform)  
**Repository:** `https://github.com/Aliahmed1202/budget_sheet` (local: `D:\Hammer Group\budget_sheet_v1`)  
**Database Backup:** `D:\Hammer Group\budget_sheet_v1\backups\HammerBudgetDb_20261222_0056.bak` (SQL Server 2019+ compressed full backup, verified with `RESTORE VERIFYONLY`)

---

## 1. Executive Summary & Tech Stack

Hammer Group's Enterprise Budgeting, Forecasting & Monthly Close platform replicates and governs Hammer Group's multi-country financial model (`2026 Budget-BENIN.xlsx` and 10 sibling country workbooks) with strict RBAC, multi-step approval workflows, triple-channel data ingestion, and an immutable SHA-256 hash-chained audit trail.

| Layer | Technology |
|---|---|
| **Backend** | ASP.NET Core 8 Web API (Clean Architecture: `Domain` -> `Application` -> `Infrastructure` -> `Api`), EF Core 8, FluentValidation, Serilog, ClosedXML (Excel), Swagger/OpenAPI |
| **Database** | Microsoft SQL Server 2019+ (`HammerBudgetDb`), `DECIMAL(18,2)` for monetary amounts, `DECIMAL(18,6)` for FX divisors, tax rates, quantities, and ratios |
| **Frontend** | React 19 + TypeScript (strict) + Vite + Tailwind CSS + TanStack Query + React Router v7 + Vitest |
| **Hosting** | Windows Server + IIS (API via ASP.NET Core Module V2; SPA static files with URL Rewrite), no Docker required |

---

## 2. Repository Structure

```text
budget_sheet_v1/
├── backups/
│   └── HammerBudgetDb_20261222_0056.bak       # Full verified SQL Server backup (all 11 countries seeded)
├── backend/
│   ├── src/
│   │   ├── HammerBudget.Domain/               # Entities, Enums, NaturalStringComparer
│   │   ├── HammerBudget.Application/          # FinanceEngine.cs (all core formulas), DTOs, Interfaces
│   │   ├── HammerBudget.Infrastructure/       # AppDbContext, Migrations (7), Services, Excel/Ingestion/Seed
│   │   └── HammerBudget.Api/                  # Controllers, Auth/RBAC handlers, Program.cs
│   └── tests/
│       ├── HammerBudget.UnitTests/            # 19 unit tests (FinanceEngine golden parity, audit, filters)
│       └── HammerBudget.IntegrationTests/     # 9 integration tests (workflows, HR, Monthly Close, security)
├── frontend/
│   ├── src/
│   │   ├── pages/
│   │   │   ├── auth/                          # LoginPage (Dev Quick Login 11x3 + Board/Admin), Profile, Reset
│   │   │   ├── board/                         # HighBoardDashboardPage, BoardApprovalsPage
│   │   │   ├── manager/                       # CountryManagerDashboardPage, ForecastBuilderPage + tabs/modals
│   │   │   ├── finance/                       # MonthlyCloseWorkbenchPage (3-channel actuals + reconciliation)
│   │   │   ├── hr/                            # HrStaffPage (Project-blind G&A/Unassigned staff)
│   │   │   ├── analysis/                      # FinancialAnalysisPage
│   │   │   ├── admin/                         # SystemAdminPage (QB accounts, Tax/FX, Audit)
│   │   │   └── users/                         # UsersPage
│   │   ├── api/                               # Typed API client modules
│   │   ├── types/                             # forecast.ts (natural project sort compareProjectCodeAsc), auth.ts
│   │   └── context/                           # AuthContext.tsx
│   └── tests/                                 # Vitest suites (11 files / 15 tests)
├── docs/
│   ├── assumptions.md
│   ├── architecture.md
│   ├── traceability.md                        # BR-01 to BR-24 traceability matrix
│   └── adr/0001-tech-stack-and-architecture.md
├── deploy/iis/                                # IIS deployment & rollback PowerShell scripts + web.config
├── SYSTEM_SPECIFICATION.md
└── AGENT_BUILD_PROMPT.md
```

---

## 3. Database Schema, Migrations & Seeded Reference Data

### 3.1 EF Core Migrations (All 7 Applied in `HammerBudgetDb`)
1. `20261219100017_InitialCreate`
2. `20261219135909_AddProjectTaxOverrideRequests`
3. `20261219140000_UpdateProjectTaxPrecision18_6`
4. `20261219184732_AddOtherRevenueToAnnualForecast`
5. `20261220143916_AddOtherExpensesToAnnualForecast`
6. `20261220144905_AddOtherExpensesBreakdownToAnnualForecast`
7. `20261220155631_AddOpeningLiabilityLines`

### 3.2 Seeded Countries & 2026 Tax/FX Settings (11 Countries)
| Code | Country | Currency | FX Divisor (to USD) |
|---|---|---|---|
| `DZ` | Algeria | `DZD` | `135` |
| `BJ` | Benin | `XOF` | `605` |
| `BF` | Burkina Faso | `XOF` | `605` |
| `CM` | Cameroon | `XAF` | `605` |
| `TD` | Chad | `XAF` | `605` |
| `CI` | Ivory Coast | `XOF` | `605` |
| `GN` | Guinea | `GNF` | `8600` |
| `NE` | Niger | `XOF` | `605` |
| `SN` | Senegal | `XOF` | `605` |
| `TG` | Togo | `XOF` | `605` |
| `UG` | Uganda | `UGX` | `3700` |

### 3.3 Seeded Users (35 Total — Dev Quick Login)
- **3 roles per country (33 users):**
  - `COUNTRY_MANAGER`: `dev.country_manager.<cc>@hammer.local`
  - `COUNTRY_FINANCE`: `dev.country_finance.<cc>@hammer.local`
  - `COUNTRY_HR`: `dev.country_hr.<cc>@hammer.local`
  *(where `<cc>` is lowercase country code: `dz`, `bj`, `bf`, `cm`, `td`, `ci`, `gn`, `ne`, `sn`, `tg`, `ug`)*
- **Global roles (2 users):**
  - `HIGH_BOARD`: `dev.high_board@hammer.local`
  - `SYSTEM_ADMIN`: `dev.system_admin@hammer.local`

> **Dev Quick Login:** Enabled when `AuthSecurity__EnableDevQuickLogin=true` in `Development` mode (`POST /api/v1/auth/dev-quick-login`). In production (`EnableDevQuickLogin=false`), standard email/password + optional MFA (`TOTP`) + Microsoft Entra ID SSO apply.

---

## 4. Roles, Governance & Approval Workflows

### 4.1 Role Matrix & Country Scoping (`BR-01`)
- `AppDbContext` enforces a global query filter scoping country-bound users to their assigned `CountryCode`.
- **`HIGH_BOARD`:** Cross-country portfolio view, read-only live visibility into in-progress/draft forecasts (`GET /api/v1/forecasts/{countryCode}/{fiscalYear}`), approves/rejects submitted forecasts (`board-review`), approves/rejects Change Requests, approves/rejects Project Tax Override Requests, and reviews Monthly Close / Post-Close Adjustments.
- **`COUNTRY_MANAGER`:** Owns country Annual Forecast (`MANAGER` is default active preparer), can delegate forecast editing to `COUNTRY_FINANCE` (`BR-02`, `BR-03`), reviews Finance-submitted drafts, creates projects/change requests/tax override requests, and manages country users.
- **`COUNTRY_FINANCE`:** Blocked from `ForecastBuilderPage` (`/manager/forecast`) unless `COUNTRY_MANAGER` assigns/delegates the forecast (`GET /api/v1/forecasts/finance-access` / `POST /api/v1/forecasts/{id}/delegate`), or requests access (`POST /api/v1/forecasts/{id}/finance-request`). Owns Monthly Close Workbench (`/finance`) for Actuals entry, QB P&L import, reconciliation, close submission, and post-close adjustments.
- **`COUNTRY_HR`:** Restricted to `/hr/staff`. **Strict Separation of Duties (`BR-07`):** HR DTOs (`HrStaffLineDto`) omit `ProjectId` and project-level data completely. HR enters staff assigned to `G_AND_A` or `UNASSIGNED` (`BR-08`) only.
- **`SYSTEM_ADMIN`:** User lifecycle management (`/users`), Reference Data management (`/admin`: Tax/FX rates, dynamic QB Accounts), and Audit Trail verification (`/api/v1/admin/audit/verify`).

### 4.2 Forecast Lifecycle & Delegation (`BR-02` to `BR-06`)
1. **Draft (`DRAFT`)**: Editable only by the active `AssignedPreparerRole` (`COUNTRY_MANAGER` or delegated `COUNTRY_FINANCE`).
2. **Delegated Flow (`BR-03`)**: If `COUNTRY_FINANCE` is assigned and submits -> status moves to `PENDING_MANAGER_REVIEW`. `COUNTRY_MANAGER` approves (`PENDING_BOARD_APPROVAL`) or returns with mandatory comment (`BR-04`).
3. **Board Review**: `HIGH_BOARD` approves (`APPROVED` / `LOCKED`) or returns (`RETURNED` with mandatory comment `BR-04`).
4. **Post-Lock Immutability & Change Requests (`BR-05`, `BR-06`)**: Once locked/approved, direct edits are blocked. Modifications require a `ChangeRequest` (`POST /api/v1/change-requests`), which upon `HIGH_BOARD` approval creates a `ForecastVersionSnapshot` and increments `Version`.

### 4.3 Project Tax Override Workflow
- Country-level VAT & WHT apply by default.
- If a specific project needs custom VAT or WHT, `COUNTRY_MANAGER` submits a `ProjectTaxOverrideRequest` (`POST /api/v1/project-tax-overrides`), which remains pending until `HIGH_BOARD` or `SYSTEM_ADMIN` approves it (`POST /api/v1/project-tax-overrides/{id}/review`).

### 4.4 Immutable Hash-Chained Audit Trail (`BR-24`)
- Every sensitive mutation writes an `AuditEvent` chained via SHA-256 (`PrevHash` + payload -> `EventHash`).
- `GET /api/v1/admin/audit/verify` recomputes and verifies the entire chain integrity.

---

## 5. Financial Engine & Exact Mathematical Equations

All authoritative calculations live in **`backend/src/HammerBudget.Application/Finance/FinanceEngine.cs`** (mirrored in frontend golden tests against `benin2026-golden.json`). Every month index `m` is `0..11` (Jan..Dec).

### 5.1 Project Sales (`ComputeProjectMetrics`)
Two pricing modes per project:
- **`QTY_DETAIL`:**
  $$\text{Sales}_m = \sum_{s \in \text{SiteTypes}} \left( \text{UnitPrice}_s \times \text{Qty}_{s,m} \right)$$
- **`AVG_PRICE`:**
  $$\text{Sales}_m = \left(\sum_{s \in \text{SiteTypes}} \text{Qty}_{s,m}\right) \times \text{AvgPricePerSite}$$

*(Fractional site quantities and prices are preserved at `DECIMAL(18,6)` per `BR-13`.)*

### 5.2 Project COGS — 5 Buckets & 51 QB Breakdown (`BR-14`, `BR-15`, `BR-17`)
Each project has 5 cost buckets mapped into the **51 QB Accounts** breakdown:

1. **Resources (Staff Plan):**
   For each resource line active in month $m$ ($m \in [\text{StartMonth}-1, \text{EndMonth}-1]$):
   - `2030` (Net Salaries): `NetSalaryLocal`
   - `2031` (Salary Tax): `SalaryTaxLocal`
   - `20321` (Social Insurance - Company): `SocialInsCompanyLocal`
   - `20322` (Social Insurance - Employee): `SocialInsEmployeeLocal`
   - `2010` (Training & Courses): `TrainingCostLocal` (in `TrainingMonth`) + `CoursesCostLocal` (in `CoursesMonth`)
   *(HR `UNASSIGNED` resources are isolated from project COGS & Country P&L per `BR-08`.)*
2. **Subco (`QB 2034`):**
   $$\text{Subco}_m = \begin{cases} \text{Sales}_m \times \text{SubcoPct} & \text{if } \text{SubcoPct} > 0 \\ \text{Activities}_m \times \text{AvgCostLocal} & \text{otherwise} \end{cases}$$
3. **Materials (`QB 2024`):**
   $$\text{Material}_m = \text{Activities}_m \times \text{UnitsPerSite} \times \text{UnitCostLocal}$$
4. **Others (29-Item Rate Card, `BR-17`):**
   $$\text{Other}_m = \text{Qty}_m \times \text{UnitPriceLocal}$$
5. **Misc (36 Blue QB Accounts, `BR-16`):**
   Direct monthly values restricted to `AllowedMiscQbCodes` (36 Blue QB codes; unknown codes fall back to `2041`).

### 5.3 Country G&A (29 Accounts) & 3% Consultancy Expat Rule (`BR-09`)
- **No Double-Counting (`BR-09`):** Country G&A is **never** allocated down to individual projects; it is subtracted once at the Country P&L level.
- **Consultancy Expat Auto-Equation (`Executive & Admin -> Consultancy Expat`):**
  Non-editable, auto-computed every month:
  $$\text{ConsultancyExpat}_m = 0.03 \times \text{TotalCountrySales}_m$$
- G&A also includes `G_AND_A` staff lines from `HrStaffLine` (`2030, 2031, 20321, 20322, 2010`) plus editable Country G&A lines (e.g., `30291 Office rent expenses`, etc.).

### 5.4 Country P&L (`ComputeForecastPnl`)
- **Total Country Sales:** $\sum_{\text{projects}} \text{Sales}_m$
- **Total COGS:** $\sum_{\text{projects}} \text{COGS}_m$
- **Gross Profit (GP):** $\text{TotalSales}_m - \text{TotalCOGS}_m$
- **Other Revenue (Editable):** Entered directly per month (`OtherRevenueSales`, `OtherRevenueCogs`, `OtherRevenueGrossProfit`)
- **Total G&A:** $\sum \text{GaLines}_m + \text{ConsultancyExpat}_m$
- **Total Misc:** $\sum_{\text{projects}} \text{Misc}_m$
- **EBITDA:**
  $$\text{EBITDA}_m = \text{GrossProfit}_m - \text{TotalGa}_m - \text{TotalMisc}_m + \text{OtherRevenueGP}_m$$
- **Other Expenses (3 Breakdown Lines):**
  - `Depreciation Expenses`
  - `77000 Exchange Gain or Loss`
  - `Interest Expense`
- **Net Profit:**
  $$\text{NetProfit}_m = \text{EBITDA}_m - (\text{Depreciation}_m + \text{ExchangeGainLoss}_m + \text{InterestExpense}_m)$$
- **USD Conversion (`BR-20`):** Every monetary metric divides local currency by `FxDivisor` (default `1` if `<= 0`).

### 5.5 Sheet R — Receivables, Billing, VAT, WHT & Cash Inflow (`ComputeProjectBillingAndCashInflow`, `BR-10`, `BR-11`, `BR-12`, `BR-19`)
For each project with `vatRate`, `whtRate`, `TermsMonths` ($T$, derived from `DAYS`/`MONTHS` via `DurationToExactMonths`), `OpeningAR`, `OpeningAccrued`, and `AccruedInvoicingSchedule`:
- **R1 (Invoicing from Sales Milestones):** Weighted milestone invoicing of monthly Sales (milestones must sum to `100%` per `BR-10`).
- **R3 (Invoicing from Opening Accrued):** Scheduled release of `OpeningAccrued` (`BR-12`).
- **R4 (Total Invoicing Excl. VAT):** $\text{R4}_m = \text{R1}_m + \text{R3}_m$
- **R5 (Total AR Incl. VAT):** $\text{AR}_m = \text{R4}_m \times (1 + \text{vatRate})$
- **WHT Payable:** $\text{WHT}_m = \text{R4}_m \times \text{whtRate}$
- **R6 (Forecasted Operation Cash Inflow — Net Collections):**
  - If $T = 0$:
    $$\text{R6}_m = \text{AR}_m - \text{WHT}_m$$
  - If $T = 1$:
    $$\text{R6}_0 = \text{OpeningAR} - \text{WHT}_0, \qquad \text{R6}_m = \text{AR}_{m-1} - \text{WHT}_{m-1} \quad (m \ge 1)$$
  - If $T = 2$ *(Exact Excel `R140` formula)*:
    $$\text{R6}_0 = 0, \quad \text{R6}_1 = \text{OpeningAR} - \text{WHT}_0, \quad \text{R6}_2 = 0, \quad \text{R6}_m = \text{AR}_{m-3} - \text{WHT}_{m-1} \quad (m \ge 3)$$
  - If $T > 2$:
    $$\text{R6}_m = \begin{cases} \text{OpeningAR} - \text{WHT}_0 & \text{if } m = T - 1 \\ \text{AR}_{m-T} - \text{WHT}_{m-T} & \text{if } m \ge T \\ 0 & \text{if } m < T - 1 \end{cases}$$

### 5.6 Sheet P — Payables & Cash Outflow (`ComputeCountryCashFlow`)
- **1-Month Lag QB Accounts (`PayablesOneMonthLagQbCodes`):**
  `2006`, `20092`, `2030`, `2031`, `20321`, `20322`, `2034`, `20371`
  All other QB accounts have 0-month lag (paid in same month $m$).
- **Sheet P Rows (`P1`–`P6`):**
  - `P1`: Opening AP Outflow (`OpeningLiabilityLines` for AP)
  - `P2`: Opening Accrued Outflow (`OpeningLiabilityLines` for Accrued)
  - `P3`: Operation Expenses Forecasted Cost (by QB Account in Excel P order)
  - `P4`: Operation Expenses Lagged Outflow ($\text{lag0}_m + \text{lag1}_{m-1}$)
  - `P5`: Total Operation Cash Outflow $= \text{P1}_m + \text{P2}_m + \text{P4}_m$
  - `P6`: Closing AP Balance $= \text{P6}_{m-1} + \text{P3}_m - \text{P5}_m$

### 5.7 Country Cash Flow Summary
$$\text{OpOutflow}_m = \frac{\text{lag0}_m + \text{lag1}_{m-1} + \text{OpeningLiabOutflow}_m}{\text{fxDivisor}}$$
$$\text{NetOperatingCF}_m = \text{R6}_m - \text{OpOutflow}_m$$
$$\text{NetCF}_m = \text{NetOperatingCF}_m + (\text{FinancingIn}_m - \text{FinancingOut}_m) - \text{InvestingOut}_m$$
$$\text{ClosingCash}_m = \text{OpeningCash}_m + \text{NetCF}_m \qquad (\text{OpeningCash}_m = \text{ClosingCash}_{m-1})$$

---

## 6. Monthly Close — 3-Channel Actuals & Reconciliation (`BR-21`, `BR-22`)

In `MonthlyCloseWorkbenchPage.tsx` (`/finance`) backed by `MonthlyCloseService.cs`:
1. **Channel 1 — Integration / QuickBooks P&L Import (`POST /api/v1/monthly-close/{id}/import-qb-pnl`):**
   - Imports QuickBooks P&L Excel reports (like `HAMMER+BENIN_Profit+and+Loss (2).xlsx`) using Cost Center / Project mapping and dynamic country QB Accounts.
   - Automatically normalizes/matches QB account codes and populates Actuals.
2. **Channel 2 — Country-Specific Excel Template Export (`GET /api/v1/monthly-close/{id}/export-template`) & Upload:**
   - Generates a country-scoped `.xlsx` template containing only the active QB accounts & projects for that country so Finance can fill offline and re-import.
3. **Channel 3 — Manual Entry (`PUT /api/v1/monthly-close/{id}/actuals`):**
   - Empty-ready grid across 3 views: `QB Accounts` (dynamic matrix per country), `Summary Grid`, and `Detailed Lines`.
- **Dynamic Country QB Accounts (`POST /api/v1/admin/reference/qb-accounts`):**
  Because the 51 QB accounts vary by country, Admins can add/configure QB accounts per country/system without code changes.
- **Reconciliation Gate (`BR-21`):** Finance runs `POST /api/v1/monthly-close/{id}/reconcile`; any variance exceptions must be resolved (`exceptions/{exceptionId}/resolve`) before `POST /api/v1/monthly-close/{id}/submit`.
- **Post-Close Adjustments (`BR-22`):** Locked/closed months cannot be edited directly; adjustments require `POST /api/v1/monthly-close/{id}/adjustments` and approval via `POST /api/v1/monthly-close/adjustments/{adjustmentId}/review`.

---

## 7. API Endpoints Reference

| Controller | Base Route | Key Endpoints |
|---|---|---|
| `AuthController` | `/api/v1/auth` | `POST login`, `POST dev-quick-login`, `POST refresh`, `POST logout`, `GET me`, `POST mfa/*`, `POST password/*`, `GET entra/login` |
| `ForecastsController` | `/api/v1/forecasts` | `GET {cc}/{fy}`, `GET finance-access`, `GET assignments`, `PUT {id}/draft`, `POST {id}/projects`, `POST {id}/delegate`, `POST {id}/finance-request`, `POST {id}/finance-request/respond`, `POST {id}/submit`, `POST {id}/manager-review`, `POST {id}/board-review` |
| `ChangeRequestsController` | `/api/v1/change-requests` | `GET`, `POST`, `POST {id}/review`, `GET forecast/{forecastId}/versions` |
| `ProjectTaxOverridesController` | `/api/v1/project-tax-overrides` | `GET`, `POST`, `POST {id}/review` |
| `HrStaffController` | `/api/v1/hr/{cc}/{fy}/staff` | `GET`, `PUT` (project-blind) |
| `MonthlyCloseController` | `/api/v1/monthly-close` | `GET {cc}/{fy}/{m}`, `PUT {id}/actuals`, `POST {id}/import-qb-pnl`, `GET {id}/export-template`, `POST {id}/reconcile`, `POST exceptions/{id}/resolve`, `POST {id}/submit`, `POST {id}/review`, `POST {id}/adjustments`, `POST adjustments/{id}/review` |
| `AnalyticsController` | `/api/v1/analytics` | `GET board/portfolio`, `GET board/approvals`, `GET financial` |
| `ImportsController` | `/api/v1/imports` | `GET templates/{datasetName}`, `POST dry-run`, `POST manual-batch`, `POST {batchId}/commit`, `POST {batchId}/rollback`, `GET batches` |
| `IngestController` | `/api/v1/ingest` | `POST push`, `POST webhook` |
| `IntegrationsController` | `/api/v1/integrations` | `GET connectors`, `POST connectors/{id}/test`, `POST connectors/{id}/sync`, `GET runs` |
| `ReferenceController` | `/api/v1/reference` | `GET countries`, `GET qb-accounts`, `GET rate-card` |
| `AdminReferenceController` | `/api/v1/admin/reference` | `PUT tax-fx/{cc}/{fy}`, `POST qb-accounts` |
| `UsersController` | `/api/v1/users` | `GET`, `GET kpis`, `GET country-matrix`, `GET export.csv`, `POST`, `PUT {id}`, `POST {id}/deactivate`, `POST {id}/reactivate`, `POST {id}/unlock`, `POST {id}/revoke-sessions` |
| `AdminAuditController` | `/api/v1/admin/audit` | `GET verify`, `GET events` |

---

## 8. Frontend Routes (`frontend/src/App.tsx`)

| Route | Allowed Roles | Component |
|---|---|---|
| `/login`, `/forgot-password`, `/reset-password` | Public | `LoginPage`, `ResetPasswordPage` |
| `/profile` | Any authenticated | `ProfilePage` |
| `/board` | `HIGH_BOARD` | `HighBoardDashboardPage` |
| `/board/approvals` | `HIGH_BOARD` | `BoardApprovalsPage` |
| `/manager` | `COUNTRY_MANAGER` | `CountryManagerDashboardPage` |
| `/manager/forecast` | `COUNTRY_MANAGER`, `COUNTRY_FINANCE` (when assigned), `HIGH_BOARD` | `ForecastBuilderPage` |
| `/manager/changes` | `COUNTRY_MANAGER` | `ChangeRequestsPage` |
| `/finance` | `COUNTRY_FINANCE` | `MonthlyCloseWorkbenchPage` |
| `/hr/staff` | `COUNTRY_HR` | `HrStaffPage` |
| `/analysis` | `HIGH_BOARD`, `COUNTRY_MANAGER`, `COUNTRY_FINANCE` | `FinancialAnalysisPage` |
| `/users` | `SYSTEM_ADMIN`, `COUNTRY_MANAGER` | `UsersPage` |
| `/admin` | `SYSTEM_ADMIN` | `SystemAdminPage` |

---

## 9. Local Setup, Build, Test & Database Restore Commands

### 9.1 Restore Database Backup on SQL Server 2019+
```powershell
sqlcmd -S localhost -d master -E -C -I -b -Q "ALTER DATABASE [HammerBudgetDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [HammerBudgetDb] FROM DISK = N'D:\Hammer Group\budget_sheet_v1\backups\HammerBudgetDb_20261222_0056.bak' WITH REPLACE; ALTER DATABASE [HammerBudgetDb] SET MULTI_USER;"
```
*(If restoring onto a new server where `HammerBudgetDb` data/log paths differ, run `RESTORE FILELISTONLY FROM DISK = N'...'` first and add `WITH MOVE 'HammerBudgetDb' TO '...', MOVE 'HammerBudgetDb_log' TO '...'`.)*

### 9.2 Run Backend & Frontend Locally (PowerShell 5.1)
```powershell
# Terminal 1 — Backend API (port 8080)
cd "D:\Hammer Group\budget_sheet_v1\backend"
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__DefaultConnection = "Server=localhost;Database=HammerBudgetDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"
$env:AuthSecurity__RequireHttpsCookie = "false"
$env:AuthSecurity__EnableDevQuickLogin = "true"
dotnet run --project src/HammerBudget.Api --urls http://localhost:8080

# Terminal 2 — Frontend SPA (port 3000)
cd "D:\Hammer Group\budget_sheet_v1\frontend"
npm ci
npm run dev
```

### 9.3 Build & Test Verification Commands
```powershell
# Backend (19 Unit + 9 Integration tests)
cd "D:\Hammer Group\budget_sheet_v1\backend"
dotnet build --configuration Release
dotnet test --configuration Release --no-build

# Frontend (lint, typecheck, 11 test files / 15 tests, production build)
cd "D:\Hammer Group\budget_sheet_v1\frontend"
npm run lint
npm run typecheck
npm run test -- --run
npm run build
```

---

## 10. Important Gotchas & Conventions for Future Developers / Agents
1. **Natural Project Sorting:** Projects must ALWAYS be sorted naturally (`BENIN-1, BENIN-2 ... BENIN-10`, not lexicographical `BENIN-1, BENIN-10, BENIN-2`). Use `NaturalStringComparer` on the backend and `compareProjectCodeAsc` (`frontend/src/types/forecast.ts`) on the frontend.
2. **Number Formatting:** All numbers across the UI use comma thousand-separators (`1,900,000`).
3. **PowerShell 5.1:** On Windows dev machines, chain commands with `;` (not `&&`).
4. **HR Isolation (`BR-07` / `BR-08`):** Never expose `ProjectId` in HR endpoints or UI, and never include `UNASSIGNED` HR lines in Project COGS or Country P&L.
5. **No G&A Double-Counting (`BR-09`):** Never allocate Country G&A into Project COGS.
6. **Clean Zip Packaging:** If zipping the repo to send externally, exclude `backend/**/bin`, `backend/**/obj`, and `frontend/node_modules` (they restore automatically via `dotnet restore` and `npm ci`).
