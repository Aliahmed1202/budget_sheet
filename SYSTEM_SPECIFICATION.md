# Hammer Group — Enterprise Budgeting, Forecasting & Financial Performance System
## Full System Specification: Rules, Actors, Workflows, Equations, Functions & Demo Guide

---

## 1. System Overview & Technical Architecture

### 1.1 Purpose
The **Hammer Group Enterprise Budgeting, Forecasting & Financial Performance Platform** is a multi-country, multi-currency financial planning and governance application built to mirror Hammer Group's exact Excel budgeting model (`2026 Budget-BENIN.xlsx`) while enforcing strict role-based controls, QuickBooks account mapping, live formula parity, audit logging, and executive consolidation in USD.

### 1.2 Tech Stack
| Layer | Technology |
|---|---|
| Frontend Framework | **React 19 + TypeScript** + Vite |
| Data Grids | AG-Grid Community (`ag-grid-react`) + Custom Sticky-Column Financial Tables |
| Charts & Analytics | Apache ECharts (`echarts`) |
| Styling | Tailwind CSS + Lucide React Icons |
| Excel Import / Export | SheetJS (`xlsx`) — `.xlsx`, `.xls`, `.csv` parsing & template generation |
| Routing | React Router v7 (`BrowserRouter`) |
| Production Backend (Target) | **ASP.NET Core Web API (.NET Core)** + Entity Framework Core + JWT / RBAC Authorization |
| Production Database (Target) | **Microsoft SQL Server 2019** (`DECIMAL(18,2)` monetary columns, indexed audit & version tables) |
| Demo State & Persistence | React Context (`DemoContext.tsx`) + LocalStorage (`STORAGE_KEY = 'hammer_group_budget_benin_v5'`) via `IDemoBackendService` (designed for 1-to-1 replacement with ASP.NET Core REST API + EF Core + SQL Server 2019) |

### 1.3 Key Source Files
| Path | Responsibility |
|---|---|
| `src/types/domain.ts` | All TypeScript interfaces, enums, roles, country codes, forecast/close/change-request schemas |
| `src/lib/finance.ts` | Core financial calculation engine (Sales, Resources, Subco, Material, Others, Misc, P&L, Milestones, Invoicing, Cash Flow, Actuals) |
| `src/lib/excelImport.ts` | Excel (`.xlsx`/`.xls`/`.csv`) parsers and template generators for all 5 COGS sheets |
| `src/lib/utils.ts` | Currency/percent formatters, `safeDivide`, `sumArray`, `ROLE_LABELS`, CSV export |
| `src/data/beninData.ts` | Real Benin 2026 Budget dataset extracted from `2026 Budget-BENIN.xlsx` (14 projects, 215 staff, 28 G&A lines) |
| `src/data/seed.ts` | 11 African countries config (FX, VAT, WHT), default templates, clean initialization for non-Benin countries |
| `src/services/demoService.ts` | Persistence adapter (`IDemoBackendService`), audit entry factory, notification factory, change request applier |
| `src/context/DemoContext.tsx` | Global state store, RBAC guards, workflow transitions, toast & audit management |
| `src/components/layout/AppShell.tsx` | Sidebar navigation, top role switcher, country selector, notifications bell, reset demo button |
| `src/pages/board/HighBoardDashboardPage.tsx` | Executive USD consolidated portfolio dashboard |
| `src/pages/board/HighBoardApprovalsPage.tsx` | Detailed approval modals (Annual Forecasts, Change Requests, Monthly Closes) |
| `src/pages/manager/CountryManagerDashboardPage.tsx` | Country Manager KPI dashboard & workflow entry point |
| `src/pages/manager/ForecastBuilderPage.tsx` | Full 7-tab Annual Forecast Builder (Projects, Sales, COGS/51 QB, Gross Profit, Milestones/AR/WHT/Cash In, G&A, Cash Flow) |
| `src/pages/manager/ChangeRequestsPage.tsx` | Inline forecast-style Change Request editor with automatic diff generation |
| `src/pages/finance/CountryFinancePage.tsx` | Monthly Actuals Close workbench, ERP/QB sync, CSV fallback, reconciliation, Annual Plan delegation |
| `src/pages/hr/HrStaffPage.tsx` | Dedicated Country HR Staff & Salaries master roster (without project assignment) |
| `src/pages/analysis/FinancialAnalysisPage.tsx` | Multi-dimensional Actual vs Forecast & P&L / Cash Flow analytics |
| `src/pages/admin/SystemAdminPage.tsx` | Users & RBAC matrix, ERP/QB integrations, QB account mappings, Tax/FX settings, Audit log |

---

## 2. Operating Countries, Currencies & Seed Data

### 2.1 The 11 Operating Countries
| Code | Country | Currency | FX Rate (Local / 1 USD) | VAT Rate | WHT Rate | Seed Status |
|---|---|---|---|---|---|---|
| `DZ` | Algeria | `DZD` | 135.0 | 19% | 3% | Clean Blank Draft |
| `CI` | Ivory Coast | `XOF` | 605.0 | 18% | 3% | Clean Blank Draft |
| `BJ` | **Benin** *(Default)* | `XOF` | 605.0 | **18%** | **3%** | **Real 2026 Excel Data Loaded** |
| `BF` | Burkina Faso | `XOF` | 605.0 | 18% | 3% | Clean Blank Draft |
| `CM` | Cameroon | `XAF` | 605.0 | 19.25% | 3% | Clean Blank Draft |
| `SN` | Senegal | `XOF` | 605.0 | 18% | 3% | Clean Blank Draft |
| `TG` | Togo | `XOF` | 605.0 | 18% | 3% | Clean Blank Draft |
| `GN` | Guinea | `GNF` | 8,600.0 | 18% | 3% | Clean Blank Draft |
| `TD` | Chad | `XAF` | 605.0 | 18% | 3% | Clean Blank Draft |
| `UG` | Uganda | `UGX` | 3,700.0 | 18% | 6% | Clean Blank Draft |
| `NE` | Niger | `XOF` | 605.0 | 19% | 3% | Clean Blank Draft |

### 2.2 Loaded Benin Dataset (`src/data/beninData.ts`)
- **14 Projects** (`BENIN-2` through `BENIN-18`, plus `BENIN-8`; `BENIN-1` was removed per request): Huawei NPO, Huawei Greenfield new site build, Huawei Managed services SBIN, Fiber Maintenance, FTTH Huawei, HU-OSP, Ericsson Rented resources, Ericsson TE Frame, MTN Civil TK site, MTN TE Frame, Benin Control Tower Maintenance, BIOLYNX TELECOM, Other income, HUAWEI Outsourcing.
- **215 Staff Rows** (`BENIN_RESOURCE_LINES`): assigned to Projects or Country `G&A`.
- **28 Country G&A Lines** (`BENIN_GA_LINES`): Executive & Admin, Finance, HR, Office, Audit, Medical Insurance, etc.
- **Exact Excel Parity**: Fractional site quantities (`2.5`, `5.7`, `1.5`), exact unit prices, Subco rules, Material rules, 29-item Others rate cards, Misc lines, Payment Terms, 1st–4th Milestones, Opening Accrued Revenues Balance, Opening AR Balance, and Row 120 Accrued Invoicing Schedules.

---

## 3. Actors, Roles & RBAC Permission Matrix

### 3.1 The 5 System Actors (`DemoRole`)
| Role Key | Display Name | Scope | Default Route | Allowed Routes |
|---|---|---|---|---|
| `HIGH_BOARD` | **High Board** (Global Approver) | Global (All 11 Countries, USD & Local) | `/board` | `/board`, `/board/approvals`, `/analysis` |
| `COUNTRY_MANAGER` | **Country Manager** (Forecast Owner) | Assigned Country | `/manager` | `/manager`, `/manager/forecast`, `/manager/changes`, `/analysis` |
| `COUNTRY_FINANCE` | **Country Finance** (Actuals & Close) | Assigned Country | `/finance` | `/finance`, `/manager/forecast`, `/analysis` |
| `COUNTRY_HR` | **Country HR** (Staff & Salaries) | Assigned Country | `/hr/staff` | `/hr/staff` |
| `SYSTEM_ADMIN` | **System Administrator** | Global Configuration | `/admin` | `/admin` |

### 3.2 Capability Matrix
| Capability | High Board | Country Manager | Country Finance | Country HR | System Admin |
|---|:---:|:---:|:---:|:---:|:---:|
| Global multi-country USD portfolio access | Yes | No | No | No | Yes |
| Create & edit draft Annual Forecast | No | Yes *(when owner)* | Yes *(when delegated)* | No | No |
| Enter & manage Staff Data & Salaries (without Project assignment) | No | Yes | Yes *(when delegated)* | **Yes** | No |
| Assign HR staff to Projects or Country G&A | No | Yes | Yes *(when delegated)* | **No** | No |
| Delegate Annual Plan preparation to Country Finance | No | Yes | Can Request | No | No |
| Approve Finance-prepared Annual Plan before High Board | No | Yes | No | No | No |
| Submit Post-Lock Forecast Change Requests | No | Yes | No | No | No |
| Approve / Return Annual Forecasts, Change Requests & Monthly Closes | **Yes** | No | No | No | No |
| Sync ERP/QuickBooks Actuals, Upload Fallback CSV & Close Month | No | No | **Yes** | No | No |
| Manage Users, QB Account Mappings, Tax/FX & Integrations | No | No | No | No | **Yes** |

---

## 4. Business Rules & Governance Workflows

### 4.1 Annual Forecast Status State Machine (`ForecastStatus`)
```
                  ┌──────────────────────────────────────────────┐
                  │         (Country Manager prepares)           │
                  ▼                                              │
  ┌───────────┐       Submit to High Board        ┌───────────┐  │  Approve & Lock   ┌─────────────────┐
  │   DRAFT   │ ────────────────────────────────► │ SUBMITTED │ ─┼─────────────────► │ APPROVED_LOCKED │
  └───────────┘                                   └───────────┘  │                   └─────────────────┘
     ▲     │                                            │        │
     │     │ (Delegated to Country Finance)             │ Return │
     │     ▼                                            ▼        │
     │  Finance submits to Manager               ┌──────────┐    │
     │     │                                     │ RETURNED │ ───┘ (Re-opens draft editing)
     │     ▼                                     └──────────┘
     │  ┌──────────────────────────┐
     └──│ PENDING_MANAGER_APPROVAL │ ──► Country Manager Approves ──► SUBMITTED (Waiting High Board)
        └──────────────────────────┘
           └──► Country Manager Returns ──► DRAFT (Assigned back to Country Finance with comments)
```

### 4.2 Country Finance Delegation Rules
1. **Manager-Initiated**: Country Manager clicks **Assign to Country Finance** in Forecast Builder or Dashboard → `assignedPreparerRole` becomes `'COUNTRY_FINANCE'`.
2. **Finance-Initiated**: Country Finance clicks **Request to Fill Annual Plan** with an optional note → `financeDelegationRequest.status = 'PENDING'` → Country Manager can **Approve & Assign** or **Decline**.
3. **Editing Lock**: While assigned to `COUNTRY_FINANCE`, only `COUNTRY_FINANCE` can edit the draft (Country Manager sees Read-Only until Finance submits).
4. **Two-Step Approval**: When Finance finishes, clicking **Submit to Country Manager** sets status to `PENDING_MANAGER_APPROVAL`. Country Manager reviews and either **Approves & Forwards to High Board** (`SUBMITTED`) or **Returns to Finance** (`DRAFT` with review comments).

### 4.3 Country HR Staff & Salaries Handoff Rules
1. **Strict Separation of Duties**: `COUNTRY_HR` can enter, edit, delete, and Excel-import all employee profiles and compensation (ID, Name, Position, Start/End Month, Net Salary, Tax, Social Insurance Employee/Company, Training, Courses) on `/hr/staff`, **without any Project / G&A assignment control**.
2. **Automatic `UNASSIGNED` Tagging**:
   - New or Excel-imported HR rows are forced to `projectId = 'UNASSIGNED'`.
   - Already-assigned staff retain their existing `projectId` when HR updates their salary or dates.
3. **Financial Isolation**: `computeResourcesRollup` strictly ignores `projectId === 'UNASSIGNED'` so unallocated HR staff never inflate any project's COGS or Country G&A.
4. **Manager / Finance Allocation**: In **Forecast Builder → Tab 3 (`COGS & Other OpEx`) → `1. Resources — Staff Plan`**, an **`Unassigned from HR (N)`** filter tab surfaces all pending employees so Country Manager or Country Finance can assign each one to a Project or `G&A (Country)`.

### 4.4 Core Accounting & Validation Rules
1. **No Double-Counting of Country G&A**:
   - Country G&A is **never** included in Project COGS or Project Gross Profit.
   - Country G&A is deducted **exactly once** at the Country Net Profit level.
   - Staff assigned to `projectId === 'GA'` roll up into Country G&A (not Project COGS).
2. **Strict Milestone 100% Rule**:
   - Each project defines 1 to 4 billing milestones (`1st`, `2nd`, `3rd`, `4th`), each with a `%` and `Duration` (`Days` or `Months`).
   - Hard cap prevents a single project's milestone sum from exceeding `100%`.
   - **Save Draft** and **Submit** buttons are **disabled** if *any* project's milestone sum ≠ `100%`, with a red validation banner listing the offending projects.
3. **Post-Lock Immutability & Change Requests**:
   - Once `APPROVED_LOCKED`, the Annual Forecast is immutable.
   - Changes require a **Forecast Change Request** (`/manager/changes`), edited inline just like the Forecast Builder; diffs are computed automatically and submitted to High Board.
   - Approving a Change Request applies the deltas to the locked forecast and increments `version` (`v1 → v2`).
4. **Monthly Actuals Close & Post-Close Adjustments**:
   - Country Finance syncs ERP/QuickBooks actuals (or uploads a Fallback CSV), resolves reconciliation exceptions, and submits the month (`SUBMITTED`) to High Board.
   - Once High Board locks a month (`APPROVED_LOCKED`), no direct edits are allowed — corrections must be submitted as a **Post-Close Adjustment** for High Board review (`APPROVED_NEXT_PERIOD` or `REJECTED`).

### 4.5 Complete Business Rules Catalog (`BR-01` – `BR-24`)

| Rule ID | Domain | Rule & Enforcement |
|---|---|---|
| `BR-01` | **Country Scoping** | `COUNTRY_MANAGER`, `COUNTRY_FINANCE`, and `COUNTRY_HR` can only view and modify data for their single `assignedCountry`. Only `HIGH_BOARD` and `SYSTEM_ADMIN` have multi-country visibility. |
| `BR-02` | **Single Active Preparer** | During `DRAFT` or `RETURNED`, only the active `assignedPreparerRole` (`COUNTRY_MANAGER` or `COUNTRY_FINANCE`) can edit the forecast; the other role sees Read-Only until ownership changes. |
| `BR-03` | **Finance Delegation Two-Step Gate** | A forecast prepared by `COUNTRY_FINANCE` **cannot** go straight to `HIGH_BOARD`. It must first transition to `PENDING_MANAGER_APPROVAL` and be approved by `COUNTRY_MANAGER` before reaching `SUBMITTED`. |
| `BR-04` | **Mandatory Return Comments** | Whenever `COUNTRY_MANAGER` returns Finance's plan or `HIGH_BOARD` returns a Forecast, Change Request, or Monthly Close, a non-empty review comment is mandatory and displayed to the preparer. |
| `BR-05` | **Post-Lock Immutability** | Once `status === 'APPROVED_LOCKED'`, direct editing of Annual Forecast cells is disabled for all roles. Modifications require a formal `ForecastChangeRequest`. |
| `BR-06` | **Change Request Versioning** | Approving a `ForecastChangeRequest` atomically applies all `ProposedLineChange` deltas to the locked forecast and increments `version` (`v1 → v2 → v3`) while preserving audit history. |
| `BR-07` | **HR Strict Separation of Duties** | `COUNTRY_HR` can add, edit, delete, and Excel-import staff profiles and compensation, but **never** sees or edits Project / G&A assignments. |
| `BR-08` | **HR Unassigned Isolation** | New or Excel-imported HR staff rows are forced to `projectId = 'UNASSIGNED'`. Existing assigned staff keep their `projectId` intact when HR edits salaries or active months. `UNASSIGNED` rows contribute `0` to Project COGS and Country G&A until allocated. |
| `BR-09` | **G&A No Double-Counting** | Country G&A lines (and staff with `projectId === 'GA'`) are **strictly excluded** from Project COGS and Project Gross Profit, and deducted **exactly once** at Country Net Profit. |
| `BR-10` | **Strict Milestone 100% Rule** | Every project's 1st–4th billing milestones must sum to **exactly `100%`**. Inputs hard-cap at remaining `%`, and **Save Draft** / **Submit** are blocked if any project ≠ `100%`. |
| `BR-11` | **Flexible Duration Units** | Project Payment Terms and each Milestone's Duration independently support `DAYS` or `MONTHS` (`DAYS / 30` fractional month lag for invoicing preview). |
| `BR-12` | **Dynamic Accrued Invoicing Schedule** | When creating a project with `Opening Accrued Revenues Balance > 0`, the 12-month Accrued Invoicing Schedule (`Jan`–`Dec`) is revealed immediately (with `Split Jan–Jun` / `Split 12 Mos` helpers) and tracks `100% Scheduled` vs `Unscheduled` / `Over`. |
| `BR-13` | **Fractional Site Quantities** | Site Type monthly quantities support decimals (e.g., `2.5`, `5.7`, `1.5`) and high-precision unit prices so Sales, Subco, and Material match Excel to the franc. |
| `BR-14` | **Linked Subco & Material Parity** | `Subco` (`SiteQty × Subco% × AvgCost`) and `Material` (`SiteQty × Units/Site × UnitCost`) link dynamically to Tab 2 Site Type codes (`A`, `B`, `C`…); editing Tab 2 quantities auto-recalculates Tab 3 COGS and Tab 4 Gross Profit. |
| `BR-15` | **Read-Only COGS Summary & 51 QB Breakdown** | The top COGS Summary (5 Buckets) and 51-account QB Breakdown are **100% read-only / auto-calculated** from the 5 input sub-tabs; direct cell overrides are disabled to prevent formula drift. |
| `BR-16` | **Misc 36-Account QB Enforcement** | `5. Misc` restricts QB Account selection to the 36 official Blue QuickBooks accounts (unmatched imported rows safely roll into `2041 Other Expenses`) so the 51-account total always equals `TOTAL DIRECT COGS & MISC`. |
| `BR-17` | **29-Item Rate Card Zero-Safe Entry** | All 29 `Others` items are always visible; unused items may remain `0` (`USE` unchecked) without error, and `ALL 12M` fills all 12 months in one input. |
| `BR-18` | **COGS & Gross Profit Parity** | Project `TOTAL DIRECT COGS & MISC` = `Resources + Subco + Materials + Other Direct + Misc`, and `Gross Profit = Sales − TOTAL DIRECT COGS & MISC` identically across Tab 3 and Tab 4. |
| `BR-19` | **Read-Only AR, WHT & Cash Inflow** | Accounts Receivable (`Invoicing × (1 + VAT)`), WHT Payable (`Invoicing × WHT`), and Cash Inflow Forecast (shifted by `Payment Terms` + `Opening AR`) are **100% formula-driven and read-only**. |
| `BR-20` | **Consolidated USD Conversion** | High Board USD views divide all local currency figures by `country.fxRatesToUsd[fiscalYear]` (preserving exact percentages/margins). |
| `BR-21` | **Monthly Close Reconciliation Gate** | Country Finance must sync ERP/QB (or upload Fallback CSV) and address reconciliation exceptions before submitting a Monthly Close to High Board. |
| `BR-22` | **Post-Close Adjustment Only on Locked Months** | Once a Monthly Close is `APPROVED_LOCKED`, corrections can only be submitted as `PostCloseAdjustment` records (`APPROVED_NEXT_PERIOD` / `REJECTED`), never overwriting closed actuals. |
| `BR-23` | **Excel Import Append vs Replace** | All 5 COGS sub-tabs (plus HR Staff) support downloading exact `.xlsx` templates and importing `.xlsx`/`.xls`/`.csv` in either `APPEND` (preserve existing rows) or `REPLACE` mode. |
| `BR-24` | **Immutable Audit Trail** | Every save, delegation, HR update, submission, approval, return, change request, sync, reconciliation, and admin config change appends an immutable `AuditEvent` with timestamp, actor, role, country, and details. |

---

### 4.6 End-to-End User Journeys (All 5 Actors)

#### Journey 1 — Country HR (`COUNTRY_HR`): Staff & Salaries Master Entry
1. Switch role to **Country HR** and select Assigned Country (e.g., Benin) → lands on `/hr/staff`.
2. Review KPI strip (Total Headcount, Pending Project Assignment, Assigned, Total Annual Payroll).
3. Click **+ Add Staff** (or download Excel Template and use **Import Excel (Append / Replace)**).
4. Enter Employee ID, Full Name, Position, Start/End Month, Net Salary, Salary Tax, Social Ins (Emp & Co), Training, and Courses. *(No Project/G&A column is visible.)*
5. Click **Save Staff & Salaries** → new rows are saved with `projectId = 'UNASSIGNED'` (`Pending Assignment` badge), an audit entry is logged, and a notification is sent to Country Manager.

#### Journey 2 — Country Manager (`COUNTRY_MANAGER`): Direct Annual Forecast Preparation
1. Switch role to **Country Manager** → review Country Overview (`/manager`) → open **Annual Forecast Builder** (`/manager/forecast`).
2. **Tab 1 (`Projects List`)**: Review read-only master list of all projects, QB cost centers, Opening Accrued Revenues, and Opening AR balances. Click **+ Add Project** if adding a new project (if Opening Accrued > 0, fill the dynamic 12-month Accrued Invoicing Schedule right inside the modal).
3. **Tab 2 (`Sales & Site Types`)**: Select a project, choose `Qty × Site Type Price` (or `Avg Price`), enter monthly quantities/prices (supports decimals), and verify live **Monthly Sales Before VAT** & **With VAT**.
4. **Tab 3 (`COGS & Other OpEx`)**:
   - In `1. Resources`, click **`Unassigned from HR (N)`** to allocate HR-entered staff to a Project or `G&A (Country)`.
   - Enter or Excel-import `2. Subco`, `3. Material`, `4. Others` (29-item rate card), and `5. Misc` (36 Blue QB accounts).
   - Toggle the top summary between **`Summary (5 Buckets)`** and **`QB Breakdown (51 Accounts)`** (`Active Only` or `All 51`) to verify exact GL alignment.
5. **Tab 4 (`Gross Profit`)**: Inspect the selected project's 12-month Gross Profit & GM % and compare all projects in the **All Projects Gross Profit Summary** table.
6. **Tab 5 (`Milestones & Accrued Invoicing`)**: Set each project's Payment Terms (`Days`/`Months`) and 1st–4th Milestones (`Total = 100%`), adjust the **Accrued Revenues Invoicing Schedule**, and verify the auto-calculated **Accounts Receivable (Incl. VAT)**, **WHT Payable**, and **Cash Inflow Forecast**.
7. **Tab 6 (`Country G&A`) & Tab 7 (`Cash Flow Inputs`)**: Review/edit Country G&A (counted once) and Investing/Financing cash flow assumptions.
8. Click **Save Draft** → **Submit to High Board** (`DRAFT → SUBMITTED`).

#### Journey 3 — Country Manager ↔ Country Finance (`COUNTRY_FINANCE`): Delegated Annual Plan & Two-Step Approval
1. **Option A (Finance Requests)**: Country Finance opens `/manager/forecast` (Read-Only) → enters a note and clicks **Request to Fill Annual Plan** → Country Manager sees the indigo banner and clicks **Approve & Assign to Finance**.
2. **Option B (Manager Assigns Directly)**: Country Manager clicks **Assign to Country Finance** in Forecast Builder or Dashboard.
3. Country Finance now has full edit rights across Tabs 1–7 (Country Manager becomes Read-Only). Finance completes the plan and clicks **Submit to Country Manager** (`PENDING_MANAGER_APPROVAL`).
4. Country Manager reviews the submitted plan and either:
   - Clicks **Return to Finance** (with comments) → status returns to `DRAFT` (Finance re-edits), OR
   - Clicks **Approve & Forward to High Board** → status becomes `SUBMITTED` (Waiting High Board).

#### Journey 4 — High Board (`HIGH_BOARD`): Consolidated Review, Return & Lock
1. Switch role to **High Board** → inspect consolidated USD portfolio on `/board` → open **Approvals Queue** (`/board/approvals`).
2. Click **Review** on a pending Annual Forecast → switch between **Local Currency** and **Consolidated USD** across all **5 detailed modal tabs** (`Monthly P&L`, `By Project` with expandable drill-down, `Payment Terms & Milestones`, `Country G&A`, `Billing & Cash Flow`).
3. Either enter mandatory comments and click **Return to Country Manager** (`RETURNED`), or click **Approve & Lock** (`APPROVED_LOCKED`).

#### Journey 5 — Country Manager ↔ High Board: Post-Lock Forecast Change Request
1. After a forecast is `APPROVED_LOCKED`, Country Manager navigates to **Change Requests** (`/manager/changes`).
2. Edits project Sales, COGS, or Country G&A inline; the system automatically calculates cell-level diffs and P&L impact.
3. Enters business justification and clicks **Submit Change Request** (`PENDING`).
4. High Board opens the **3-tab Change Request Review Modal** (`Proposed Diffs`, `Revised Monthly P&L Impact`, `Audit & Justification`) and clicks **Approve** (applies deltas to the locked forecast and bumps `v1 → v2`) or **Return**.

#### Journey 6 — Country Finance ↔ High Board: Monthly Actuals Close & Post-Close Adjustments
1. Country Finance opens **Monthly Close Workbench** (`/finance`), selects a month (`Jan`–`Dec`), clicks **Simulate ERP Sync** and **Simulate QuickBooks Sync** (or uploads a **Fallback CSV**).
2. Reviews **Reconciliation Exceptions**, enters resolution notes, and clicks **Resolve**.
3. Clicks **Submit Month to High Board** (`SUBMITTED`).
4. High Board opens the **4-tab Monthly Close Review Modal** (`Actual vs Forecast Variance`, `Project Actuals`, `Reconciliations`, `Post-Close Adjustments`) and clicks **Approve & Lock** (`APPROVED_LOCKED`).
5. If a late correction is needed on a locked month, Country Finance submits a **Post-Close Adjustment**, which High Board approves for the next period (`APPROVED_NEXT_PERIOD`) or rejects (`REJECTED`).

#### Journey 7 — System Administrator (`SYSTEM_ADMIN`): Governance, Config & Audit
1. Switch role to **System Administrator** (`/admin`).
2. Manage users & roles (`Users & RBAC`, including `Country HR`), test ERP/QB connections (`Integrations`), maintain GL-to-metric rules (`Account Mappings`), update FX/VAT/WHT rates across all 11 countries (`Tax & FX`), and inspect the full immutable `Audit Trail`.

---

## 5. Complete Financial Equations & Formulas (`src/lib/finance.ts`)

All monthly arrays have length `12` where index `m ∈ {0, 1, ..., 11}` corresponds to `Jan`–`Dec`.

### 5.1 Sales Revenue (Tab 2: `Sales & Site Types`)
- **Mode 1 — `ACTIVITY_DETAIL` (Site Types × Unit Price)**:
  $$\text{Activities}_{p,m} = \sum_{a \in \text{SiteTypes}_p} \text{Qty}_{a,m}$$
  $$\text{Sales}_{p,m} = \sum_{a \in \text{SiteTypes}_p} \left(\text{Qty}_{a,m} \times \text{UnitPrice}_a\right)$$
  $$\text{AvgPrice}_{p,m} = \frac{\text{Sales}_{p,m}}{\text{Activities}_{p,m}} \quad (\text{null if } \text{Activities}_{p,m} = 0)$$
- **Mode 2 — `AVG_PRICE` (Total Site Types × Avg Price)**:
  $$\text{Sales}_{p,m} = \text{ActivityCountOverride}_{p,m} \times \text{AvgPrice}_p$$
- **Sales Including VAT**:
  $$\text{SalesInclVAT}_{p,m} = \text{Sales}_{p,m} \times (1 + \text{VATRate}_{\text{country}, \text{year}})$$

### 5.2 Direct COGS & Miscellaneous (Tab 3: `COGS & Other OpEx`)

1. **Resources (Staff Plan)** — `computeResourceLineMonthlyCost(r)`:
   For each employee `r` with active range `startMonth ≤ m ≤ endMonth`:
   $$\text{BaseMonthly}_r = \text{NetSalary}_r + \text{SalaryTax}_r + \text{SocInsEmp}_r + \text{SocInsCo}_r$$
   $$\text{StaffCost}_{r,m} = \mathbf{1}_{[\text{start}_r \le m \le \text{end}_r]} \cdot \text{BaseMonthly}_r + \mathbf{1}_{[\text{trainMo}_r = m]} \cdot \text{Training}_r + \mathbf{1}_{[\text{courseMo}_r = m]} \cdot \text{Courses}_r$$
   Rollup (`computeResourcesRollup`):
   - If `r.projectId === 'UNASSIGNED'` or empty → **ignored** (`0` impact).
   - If `r.projectId === 'GA'` → added to `gaMonthly[m]`.
   - Otherwise → added to `byProject[r.projectId][m]`.

2. **Subcontractors (`Subco`)** — `computeSubcoLineMonthlyCost(line, subco)`:
   Linked to matching Site Type `typeCode` from Tab 2:
   $$\text{SubcoCost}_{s,m} = \text{round}\!\left(\text{SiteQty}_{s,m} \times \text{SubcoPct}_s \times \text{AvgCost}_s\right)$$
   where $0 \le \text{SubcoPct}_s \le 1$.

3. **Materials (`Material`)** — `computeMaterialLineMonthlyCost(line, mat)`:
   Linked to matching Site Type `typeCode` from Tab 2:
   $$\text{MaterialCost}_{k,m} = \text{round}\!\left(\text{SiteQty}_{k,m} \times \text{UnitsPerSite}_k \times \text{UnitCost}_k\right)$$

4. **Other Direct (`Others` — 29-Item Unit-Rate Card)**:
   $$\text{CogsOther}_{p,m} = \sum_{d \in \text{Details}_p} \left(\text{MonthlyQty}_{d,m} \times \text{UnitRate}_d\right)$$

5. **Miscellaneous Expenses (`Misc` — 36 Blue QB Accounts)**:
   $$\text{Misc}_{p,m} = \sum_{i \in \text{MiscLines}_p} \text{MonthlyAmount}_{i,m}$$

6. **Project Total Direct COGS & Misc** (matches COGS tab & Excel Sheet `1` Row 35):
   $$\text{TotalCogsAndMisc}_{p,m} = \text{Resources}_{p,m} + \text{Subco}_{p,m} + \text{Materials}_{p,m} + \text{Others}_{p,m} + \text{Misc}_{p,m}$$

### 5.3 Project Gross Profit (Tab 4: `Gross Profit (Per Project)`)
$$\text{GrossProfit}_{p,m} = \text{Sales}_{p,m} - \text{TotalCogsAndMisc}_{p,m}$$
$$\text{GM\%}_{p,m} = \frac{\text{GrossProfit}_{p,m}}{\text{Sales}_{p,m}} \times 100$$
*(Country G&A is strictly excluded from Project Gross Profit.)*

### 5.4 Country P&L & Consolidated USD (`computeForecastPnl`)
Given divisor $D = 1$ for Local Currency or $D = \text{fxRatesToUsd}[\text{year}]$ for Consolidated USD:
$$\text{CountrySales}_m = \frac{1}{D}\sum_{p} \text{Sales}_{p,m}$$
$$\text{CountryTotalCOGS}_m = \frac{1}{D}\sum_{p} \left(\text{Resources}_{p,m} + \text{Subco}_{p,m} + \text{Materials}_{p,m} + \text{Others}_{p,m}\right)$$
$$\text{CountryMisc}_m = \frac{1}{D}\sum_{p} \text{Misc}_{p,m}$$
$$\text{CountryGA}_m = \frac{1}{D}\sum_{g \in \text{gaLines}} \text{GA}_{g,m}$$
$$\text{NetProfit (Pre-Fin \& Tax)}_m = \text{CountrySales}_m - \text{CountryTotalCOGS}_m - \text{CountryMisc}_m - \text{CountryGA}_m$$
$$\text{NetProfitMargin\%} = \frac{\sum_m \text{NetProfit}_m}{\sum_m \text{CountrySales}_m} \times 100$$

### 5.5 Billing Milestones, Accrued Invoicing, AR, WHT & Cash Inflow (Tab 5)

1. **Duration Conversion (`durationToExactMonths`)**:
   $$\text{LagMonths} = \begin{cases} \frac{\text{value}}{30} & \text{if unit = DAYS} \\ \text{value} & \text{if unit = MONTHS} \end{cases}$$

2. **Milestone Sales Invoicing (`computeProjectMonthlyInvoicing`)**:
   For each milestone $k \in \{1..4\}$ with $\text{billingPct}_k > 0$ and $\text{lag}_k = \text{durationToExactMonths}$:
   - Exact month offset: $t = m + \text{lag}_k$, split proportionally between $\lfloor t \rfloor$ (weight $1 - (t - \lfloor t \rfloor)$) and $\lceil t \rceil$ (weight $t - \lfloor t \rfloor$).
   - Amounts landing in months $0..11$ enter `monthlyInvoicingLocal[target]`.
   - Amounts landing in month $\ge 12$ enter `deferredBeyondYearLocal` (next-year carry-over).

3. **Combined Total Invoicing Before VAT** (Excel Sheet `1` Row 124):
   $$\text{TotalInvoicingBeforeVAT}_{p,m} = \text{SalesInvoicing}_{p,m} + \text{AccruedInvoicing}_{p,m}$$

4. **Forecasted Accounts Receivable (Incl. VAT)** (Excel Sheet `1` Row 132):
   $$\text{AR}_{p,m} = \text{TotalInvoicingBeforeVAT}_{p,m} \times (1 + \text{VATRate})$$

5. **Forecasted WHT Payable / AR Deductions** (Excel Sheet `1` Row 136):
   $$\text{WHT}_{p,m} = \frac{\text{AR}_{p,m}}{1 + \text{VATRate}} \times \text{WHTRate} = \text{TotalInvoicingBeforeVAT}_{p,m} \times \text{WHTRate}$$

6. **Project Cash Inflow Forecast** (Excel Sheet `1` Row 140):
   Let $T = \text{round}(\text{PaymentTermsMonths}) \ge 0$ and $\text{OpenAR}_p = \text{openingAccountsReceivableLocal}_p$:
   $$\text{CashIn}_{p,m} = \begin{cases} \text{AR}_{p,m} - \text{WHT}_{p,m} & \text{if } T = 0 \\ \text{OpenAR}_p - \text{WHT}_{p,0} & \text{if } T \ge 1 \text{ and } m = T - 1 \\ \text{AR}_{p, m - T} - \text{WHT}_{p, m - T} & \text{if } T \ge 1 \text{ and } m \ge T \\ 0 & \text{otherwise} \end{cases}$$

### 5.6 Country Monthly Cash Flow (`computeBillingAndCashFlow`)
- $\text{OperatingOutflow}_m = \text{COGS}_m + \text{Misc}_m + \text{GA}_m$
- $\text{OperatingCashFlow}_m = \text{TotalCashIn}_m - \text{OperatingOutflow}_m$
- $\text{NetCashFlow}_m = \text{OperatingCashFlow}_m - \text{InvestingOutflow}_m + \text{FinanceInflow}_m - \text{FinanceOutflow}_m$
- $\text{ClosingCash}_m = \text{OpeningCash}_m + \text{NetCashFlow}_m$ (with $\text{OpeningCash}_m = \text{ClosingCash}_{m-1}$ for $m \ge 1$)

---

## 6. 51-Account QuickBooks COGS Breakdown & 29-Item Rate Card

### 6.1 Color-Coded 51 QuickBooks Accounts (Tab 3 → `QB Breakdown (51 Accounts)`)
| Color / Source | Count | QuickBooks Accounts |
|---|---:|---|
| **Green — `Resources`** | 5 | `2010 Courses and training expenses`, `2030 Salaries Expenses`, `2031 Salaries Tax expenses`, `20321 Company share expenses`, `20322 Employee share expenses` |
| **Orange — `Subco`** | 1 | `2034 Subcontracting expenses` |
| **Gray — `Material`** | 1 | `2024 Material expenses` |
| **Yellow — `Others`** | 8 | `20011 Hotels`, `20012 Flat rent`, `2003 Allowances`, `2006 Car Rent Expenses`, `20081 Mobile charge`, `2017 Fuel Expenses`, `2025 Medical Expenses`, `20371 Site Delivery expenses` |
| **Blue — `Misc`** | 36 | `2004 Bank charges`, `2005 Bonus`, `2007 Commissions`, `20082 Fixed telephone`, `20083 Internet and server expenses`, `20091 Consultancy Local`, `20092 Consultancy Expat`, `2011 Customs clearance expenses`, `2012 Daily Labor Expense`, `2013 Declaration expenses`, `2016 Flight Ticket & Visa Expenses`, `2018 Hospitality Expenses`, `20201 Computer maintenance`, `20202 Software`, `2021 Kitchen supplies expenses`, `2022 Legalities Expenses`, `20231 Car maintenance & repair`, `20232 Equipment maintenance expenses`, `20233 Furniture maintenance & repair`, `2026 Overtime Expenses`, `2027 Parking Expenses`, `2028 Posting & Stamps Expenses`, `20292 Warehouse rent expenses`, `20293 Equipment rent expenses`, `20323 Colleague Box`, `2033 Stationary Expenses`, `2036 Tips expenses`, `20372 Taxi's`, `20373 Transit Traffic expenses`, `20374 Other transportation`, `2038 Electricity consumption& water`, `2039 Cleaning expenses`, `2040 Customer deduction`, `2041 Other Expenses`, `2043 CSI Expenses`, `2044 Penalties` |

### 6.2 The 29-Item Unit-Rate Card (`Others` Sub-Tab)
| Category | Item Types | QB Account | Unit |
|---|---|---|---|
| **Car Rent** (3) | Type A (Car lease), Type B (4X2 Car), Type C (4X4 Car) | `2006 Car Rent Expenses` | Car/Month |
| **Travel Allowance** (3) | Type A (Team Leader), Type B (Technician), Type C (Driver) | `2003 Allowances` | Amount/Day |
| **Hotel** (5) | Type A, B, C, D, E | `20011 Hotels` | Amount/Night |
| **Mobile** (3) | Type A (TYPE 1), Type B (TYPE 2), Type C (TYPE 3) | `20081 Mobile charge` | Amount/Month |
| **Fuel** (3) | Type A (Teams Car), Type B (Truck), Type C (Car rent & machine) | `2017 Fuel Expenses` | Amount/Month |
| **Site Delivery** (4) | Type A (Inside Abidjan), Type B (Outside Abidjan TE), Type C (Tower transport), Type D (Telecom transport) | `20371 Site Delivery expenses` | Amount/Site |
| **Medical** (3) | Type A (TYPE 1), Type B (TYPE 2), Type C | `2025 Medical Expenses` | Amount/Month |
| **Flat Rent** (5) | Type A, B, C, D, E | `20012 Flat rent` | Amount/Month |

---

## 7. Forecast Builder UI Structure (7 Tabs)

1. **`1. Projects List (N)`** *(Default, Read-Only)*: Excel-matched master view (`COUNTRY`, `CUSTOMER`, `PROJECT ID`, `PROJECT`, `QB COST CENTER`, `Accrued Revenues balance`, `Accounts Receivable Balance`) + `TOTAL` footer row.
2. **`2. Sales & Site Types`**: Editable AG-Grid (`Qty × Site Type Price` or `Site Types × Avg Price`), `+ Add Site Type`, live **Monthly Sales Summary (Before VAT)**, and **Monthly Sales Summary (Including VAT)**.
3. **`3. COGS & Other OpEx`**:
   - Top Read-Only Card with 2-mode toggle: **`Summary (5 Buckets)`** AG-Grid (with pinned `TOTAL DIRECT COGS & MISC` row) OR **`QB Breakdown (51 Accounts)`** color-coded table with `Active Only` filter.
   - Bottom 5 Excel-aligned input sub-tabs (each with inline editing + Excel Import Append/Replace + Excel Template Download):
     1. `1. Resources — Staff Plan` (with `Project Only`, `Unassigned from HR (N)`, `All Country + G&A` filters)
     2. `2. Subco — Subcontracting` (linked to Tab 2 Site Types)
     3. `3. Material — Materials Plan` (linked to Tab 2 Site Types)
     4. `4. Others — 29-Item Rate Card` (category filters, `USE` toggle, `ALL 12M` quick-fill)
     5. `5. Misc — Misc Expenses` (36 Blue QB Account dropdown, `ALL 12M` quick-fill)
4. **`4. Gross Profit (Per Project)`**:
   - 4 KPI cards (`Annual Sales`, `Total Direct COGS & Misc`, `Gross Profit`, `GM %`).
   - Full 12-month detailed Project Gross Profit P&L (Sales by Site Type, 5 COGS & Misc lines, `TOTAL DIRECT COGS & MISC`, `GROSS PROFIT`, `GM %`).
   - Clickable **All Projects Gross Profit Summary** table with `TOTAL ALL PROJECTS` footer.
5. **`5. Milestones & Accrued Invoicing`**:
   - Per-project **Payment Terms** (`Days`/`Months`) & **1st–4th Milestones** (`%` + `Duration` in `Days`/`Months`) with strict **100%** guard.
   - Derived **Monthly Sales Invoicing Forecast**.
   - Editable **Accrued Revenues Invoicing Schedule** (`Jan`–`Dec`, `Split Jan–Jun`, `Split 12 Mos`, `Clear`) + **Total Invoicing Before VAT**.
   - Executive **Forecasted Accounts Receivable (Incl. VAT), WHT Payable & Cash Inflow Forecast** (3 KPI cards + unified aligned 12-month formula table).
   - **Project Readiness & Open Assumptions**.
6. **`6. Country G&A (N)`**: Editable AG-Grid of Country G&A lines with pinned `TOTAL COUNTRY G&A` row and `+ Add G&A Line` modal.
7. **`7. Cash Flow Inputs`**: Opening cash balance, investing/financing monthly inputs, and derived 12-month Cash Flow statement.

*Note on **Add New Project** Modal*: Entering `Opening Accrued Revenues Balance > 0` dynamically reveals the 12-month Accrued Invoicing Schedule (`Split Jan–Jun` / `Split 12 Mos` / manual `Jan`–`Dec`) directly inside the creation modal.

---

## 8. Complete Screen-by-Screen Mockup Coverage (All 9 Pages + Global Shell)

Every screen, tab, modal, chart, and interactive control in the live React mockup is documented below:

### 8.1 Global Application Shell (`src/components/layout/AppShell.tsx`)
- **Left Sidebar Navigation**: Role-aware navigation with live badge counters (High Board pending approvals count, Country Manager action-needed badge, Country Finance open exceptions + delegated plan badge, Country HR unassigned staff badge).
- **Top Control Bar**:
  - **Demo Role Switcher**: Instantly switches between `High Board`, `Country Manager`, `Country Finance`, `Country HR`, and `System Administrator` and redirects to each role's default route.
  - **Assigned Country Selector** *(shown for Country Manager, Country Finance, Country HR)*: Switches across all 11 African countries (`DZ`, `CI`, `BJ`, `BF`, `CM`, `SN`, `TG`, `GN`, `TD`, `UG`, `NE`).
  - **Fiscal Year Selector**: Switches active fiscal year (`2026` / `2027`).
  - **Notifications Bell Drawer**: Unread counter, timestamped workflow alerts (submissions, approvals, returns, HR staff updates, Finance delegation requests), and **Mark All Read**.
  - **Reset Demo Data Button**: Confirmation modal to restore clean initial seed state.
  - **Toast Notification Stack**: Auto-dismissing success/info/warning feedback toasts on every action.

### 8.2 High Board — Executive Portfolio Dashboard (`src/pages/board/HighBoardDashboardPage.tsx`, `/board`)
- **KPI Strip (Consolidated USD)**: Group Forecast Sales, Group Total COGS (`% of Sales`), Group Gross Profit (`GM %`), Group Country G&A (counted once), and Group Net Profit Pre-Fin/Tax (`Net Margin %`).
- **Portfolio Filters**: Country filter (`All 11 Countries` or single country) and Currency display toggle (`USD` vs `Local`).
- **Interactive ECharts Visualizations**: Monthly Sales vs COGS vs Net Profit bar/line chart and Country-by-Country Revenue & Margin comparison.
- **Country Portfolio Table**: Lists all 11 countries with Forecast Status badge, Project count, Sales, COGS, G&A, Net Profit, Margin %, and quick links to Approvals Queue.

### 8.3 High Board — Detailed Approvals Queue (`src/pages/board/HighBoardApprovalsPage.tsx`, `/board/approvals`)
- **3 Approval Queues with Pending Counters**:
  1. **Annual Forecasts Queue** (`SUBMITTED` / `APPROVED_LOCKED` / `RETURNED`)
  2. **Forecast Change Requests Queue** (`PENDING` / `APPROVED` / `RETURNED`)
  3. **Monthly Closes & Post-Close Adjustments Queue** (`SUBMITTED` / `APPROVED_LOCKED` / `RETURNED`)
- **Detailed Review Modals (with Local / Consolidated USD toggle & required Return comments)**:
  1. **Annual Forecast Review Modal (5 Detailed Tabs)**:
     - `1. Monthly P&L (Jan–Dec)`: Full 12-month Sales, COGS breakdown, Gross Profit, Country G&A, Net Profit & margins.
     - `2. By Project (N)`: Per-project Sales, Resources, Subco, Materials, Other Direct, Total COGS, Gross Profit, GM %, Readiness, plus **expandable row drill-down** into each project's monthly site types & COGS.
     - `3. Payment Terms & Milestones`: Per-project payment terms, 1st–4th milestones (`%` + `Days`/`Months`), 100% validation status, and monthly invoicing preview.
     - `4. Country G&A (N)`: Every G&A line item (`Jan`–`Dec` + FY Total + `% of Sales`).
     - `5. Billing & Cash Flow`: 12-month Invoicing, Cash Collection, Operating Outflows, Investing/Financing, Net Cash Flow, and Closing Cash.
     - Plus **Version & Audit History** and **Approve & Lock** / **Return to Country Manager** actions.
  2. **Forecast Change Request Review Modal (3 Detailed Tabs)**:
     - `1. Proposed Diffs`: Side-by-side `Current Locked Value` vs `Proposed New Value` vs `Delta` per project/metric/month.
     - `2. Revised Monthly P&L Impact`: Before vs After country P&L impact (`Sales`, `COGS`, `Net Profit`, `Margin %`).
     - `3. Audit & Justification`: Manager's business reason, submission timestamp, and Approve (applies deltas & increments version) / Return actions.
  3. **Monthly Close & Post-Close Review Modal (4 Detailed Tabs)**:
     - `1. Actual vs Forecast Variance`: Monthly & YTD variance (`Actual`, `Forecast`, `Variance`, `Variance %`) across Sales, COGS buckets, G&A, and Net Profit.
     - `2. Project Actuals Breakdown`: Per-project actual revenue, costs, and gross margin.
     - `3. ERP / QuickBooks Reconciliations`: All source sync records, fallback CSV uploads, and resolved/open reconciliation exceptions with finance notes.
     - `4. Post-Close Adjustments`: Pending/reviewed adjustments on locked periods (`Approve for Next Period` / `Reject`).

### 8.4 Country Manager — Country Overview Dashboard (`src/pages/manager/CountryManagerDashboardPage.tsx`, `/manager`)
- **Action Banners**: Pending Country Finance delegation requests (Approve/Decline) and `PENDING_MANAGER_APPROVAL` banner when Finance submits the Annual Plan for Manager review.
- **Country KPI Cards**: Annual Sales, Total COGS, Country G&A, Net Profit, Active Projects count, and Forecast Version/Status.
- **Monthly P&L Chart (ECharts)** & **Project Portfolio Table** with quick navigation into Forecast Builder, Change Requests, and Financial Analysis.

### 8.5 Country Manager & Delegated Finance — Annual Forecast Builder (`src/pages/manager/ForecastBuilderPage.tsx`, `/manager/forecast`)
- **Full 7-Tab Interface** (detailed in Section 7 above) + **4 Modals**:
  - **Add New Project Modal**: Code, Name, Customer, Sector, QB Cost Center, Payment Terms (`Days`/`Months`), Opening AR Balance, Opening Accrued Revenues Balance, and **dynamic 12-month Accrued Invoicing Schedule** (auto-revealed whenever Opening Accrued Balance > 0).
  - **Add Site Type Modal**: Type Code (`A`–`Z`), Description, Unit Price, Default Monthly Qty.
  - **Add Country G&A Line Modal**: Department, Category, QB Account, Monthly Amount.
  - **Submit Confirmation Dialog**: Context-aware (Finance → Country Manager; Country Manager → High Board).
- **Delegation & Two-Step Approval Banners**: Manager can assign to Finance; Finance can request access; Manager can review Finance's submission (`Approve & Forward to High Board` or `Return to Finance` with comments).

### 8.6 Country Manager — Forecast Change Requests (`src/pages/manager/ChangeRequestsPage.tsx`, `/manager/changes`)
- **Inline Forecast-Style Editor**: Only enabled when the Annual Forecast is `APPROVED_LOCKED`. Allows editing Project Site Types, COGS, or Country G&A inline on a working copy of the locked forecast.
- **Automatic Diff Engine**: Automatically computes every changed cell (`projectId`, `metric`, `monthIndex`, `oldValue`, `newValue`, `delta`) and shows a live summary of proposed P&L impact before submission.
- **Change Request History Table**: Tracks `PENDING`, `APPROVED`, and `RETURNED` requests with High Board review comments.

### 8.7 Country Finance — Monthly Close Workbench (`src/pages/finance/CountryFinancePage.tsx`, `/finance`)
- **Annual Plan Delegation Banner**: Shows current preparation status (`Request to Fill Annual Plan`, `Assigned to You — Open Annual Plan Builder`, or `Awaiting Manager Approval`).
- **Month Selector (`Jan`–`Dec`) & Close Status Badge** (`OPEN`, `SUBMITTED`, `RETURNED`, `APPROVED_LOCKED`).
- **Source Data Sync & Fallback**:
  - **Simulate ERP Sync** & **Simulate QuickBooks Sync** buttons with last-synced timestamps.
  - **Upload Fallback CSV** parser to import actuals manually when an integration is offline.
- **Reconciliation Exceptions Panel**: Highlights `WARNING` / `ERROR` mismatches between ERP and QuickBooks with inline **Resolve** action & resolution note.
- **Monthly Actuals Summary & Submit**: Displays reconciled Actual vs Forecast P&L and **Submit Month to High Board** button.
- **Post-Close Adjustment Form**: When a month is `APPROVED_LOCKED`, allows submitting a documented adjustment request for High Board approval into the next open period.

### 8.8 Country HR — Staff & Salaries Master Plan (`src/pages/hr/HrStaffPage.tsx`, `/hr/staff`)
- **KPI Strip**: Total Headcount, Pending Project Assignment (`UNASSIGNED`), Assigned to Project/G&A, Total Annual Payroll & Base Monthly Net.
- **Filters & Search**: `All Staff` / `Pending Assignment` / `Assigned` tabs + real-time search by Employee ID, Name, or Position.
- **Manual + Excel Entry**: `+ Add Staff`, inline editing of all compensation fields (`Net Salary`, `Salary Tax`, `Soc Ins Emp`, `Soc Ins Co`, `Training + Month`, `Courses + Month`, `Start/End Month`), `Excel Template` download, and `Import Excel (Append / Replace)`.
- **Strict HR Isolation**: No Project/G&A selector is shown; all new/imported staff are forced to `UNASSIGNED` (`Pending Assignment` badge) until allocated by Country Manager or Finance in Forecast Builder.

### 8.9 Financial Analysis & Variance Center (`src/pages/analysis/FinancialAnalysisPage.tsx`, `/analysis`)
- **Multi-Role Scoped Analytics**: High Board views global USD or any country; Country Manager & Finance view their assigned country.
- **Filters**: Country, Project, Sector (`TE`, `CW`, `MS-TE`, `OSP`, `CAR LEASE`, `OUTSOURCING`, `CCTV`), Currency (`Local` / `USD`).
- **Interactive Views & ECharts**:
  - Monthly P&L (Forecast vs Actuals & Variance)
  - Project Profitability & Margin Ranking
  - Cash Flow Waterfall & Closing Cash Trajectory
  - **Export to CSV** (`exportToCsv`) for offline reporting.

### 8.10 System Administrator — Config, RBAC & Health (`src/pages/admin/SystemAdminPage.tsx`, `/admin`)
- **5 Admin Tabs**:
  1. **Users & RBAC (`USERS`)**: Demo user directory, **Add User Modal** (supports all 5 roles including `Country HR` with country assignment), role/status toggles, and live **Permission Matrix** across all 5 roles.
  2. **Integrations (`INTEGRATIONS`)**: Per-country ERP & QuickBooks connection health (`HEALTHY` / `WARNING` / `OFFLINE`), last sync time, and **Test Connection** action.
  3. **Account Mappings (`MAPPINGS`)**: Maps ERP/QuickBooks GL accounts to system financial metrics (`SALES`, `COGS_RESOURCES`, `COGS_SUBCO`, `COGS_MATERIALS`, `COGS_OTHER`, `GA`, `OTHER_OPEX`).
  4. **Tax & FX Config (`TAX_FX`)**: Inline editor for each of the 11 countries' `FX Rate to USD`, `VAT %`, and `WHT %` by fiscal year.
  5. **Audit Trail (`AUDIT`)**: Filterable, chronological immutable log of every system action (`Actor`, `Role`, `Country`, `Entity`, `Action`, `Details`, `Timestamp`).

---

## 9. Exported Functions, Methods & Context Actions Reference

### 9.1 Financial Engine (`src/lib/finance.ts`)
| Function | Signature / Purpose |
|---|---|
| `computeResourceLineMonthlyCost(r)` | Returns 12-month cost array for a single `ResourcePlanLine` (active window + training + courses) |
| `computeResourcesRollup(forecast)` | Aggregates `resourceLines` into `{ byProject, gaMonthly }`, skipping `'UNASSIGNED'` staff |
| `computeSubcoLineMonthlyCost(line, subco)` | Computes `{ monthlySiteQty, monthlyCostLocal, fySiteQty, fyCostLocal }` linked to Site Types |
| `computeMaterialLineMonthlyCost(line, mat)` | Computes `{ monthlySiteQty, monthlyCostLocal, fySiteQty, fyCostLocal }` linked to Site Types |
| `computeProjectForecastMetrics(line, resourceMonthlyOverride?)` | Computes full 12-month `MonthlyProjectMetrics` (Sales, Activities, 4 COGS buckets, Gross Profit, Misc) |
| `computeForecastPnl(forecast, fxDivisor?, filterProjectIds?)` | Computes full Country/Portfolio `ForecastPnlSummary` in Local or Consolidated USD (G&A counted once) |
| `computeActualsForPackage(pkg, fxDivisor?)` | Aggregates ERP/QB/CSV actuals for a monthly close package |
| `durationToExactMonths(value, unit)` | Converts `DAYS` (`/ 30`) or `MONTHS` into exact fractional months |
| `computeProjectMonthlyInvoicing(line)` | Computes per-milestone and total 12-month sales invoicing + deferred next-year amount |
| `computeBillingAndCashFlow(forecast, country, projects, fxDivisor?)` | Computes full 12-month Country `MonthlyCashFlowRow[]` (Operating, Investing, Financing, Closing Cash) |

### 9.2 Excel Import & Templates (`src/lib/excelImport.ts`)
| Function | Purpose |
|---|---|
| `parseResourcesExcelFile` / `downloadResourcesTemplateXlsx` | Parse & generate Excel template for Staff & Payroll (`Resources`) |
| `parseSubcoExcelFile` / `downloadSubcoTemplateXlsx` | Parse & generate Excel template for Subcontracting (`Subco`) |
| `parseMaterialExcelFile` / `downloadMaterialTemplateXlsx` | Parse & generate Excel template for Materials (`Material`) |
| `parseOthersExcelFile` / `downloadOthersTemplateXlsx` | Parse & generate Excel template for 29-Item Unit-Rate Card (`Others`) |
| `parseMiscExcelFile` / `downloadMiscTemplateXlsx` | Parse & generate Excel template for Miscellaneous Expenses (`Misc`) |

### 9.3 Persistence & Service Layer (`src/services/demoService.ts`)
| Function / Interface | Purpose |
|---|---|
| `IDemoBackendService` | Contract (`loadState`, `saveState`, `resetState`) designed for direct replacement with ASP.NET Core REST API + EF Core + SQL Server 2019 |
| `localDemoStorageService` | Browser `localStorage` implementation (`hammer_group_budget_benin_v5`) |
| `createAuditEntry(...)` | Immutable audit event factory |
| `createNotification(...)` | Role/country notification factory |
| `applyApprovedChangeRequest(forecast, cr)` | Applies approved `ProposedLineChange[]` deltas and increments forecast `version` |

### 9.4 Context Actions (`src/context/DemoContext.tsx`)
- **Session**: `setRole`, `setAssignedCountry`, `setSelectedCountryFilter`, `setFiscalYear`, `markAllNotificationsRead`, `resetDemoData`
- **Annual Forecast**: `saveForecastDraft`, `addProjectToForecast`, `submitForecast`, `requestFinanceForecastAccess`, `respondFinanceForecastRequest`, `assignForecastPreparer`, `financeSubmitForecastToManager`, `managerReviewFinanceForecast`
- **Country HR**: `saveHrResourceLines`
- **Change Requests**: `createChangeRequest`, `approveChangeRequest`, `returnChangeRequest`
- **High Board Approvals**: `approveForecast`, `returnForecast`, `approveMonthlyClose`, `returnMonthlyClose`, `reviewPostCloseAdjustment`
- **Country Finance Close**: `simulateSourceSync`, `resolveReconciliationItem`, `uploadFallbackCsv`, `submitMonthlyClose`, `submitPostCloseAdjustment`
- **System Admin**: `updateUserRoleOrAccess`, `addDemoUser`, `updateAccountMapping`, `updateCountryTaxAndFx`, `updateReportingConfig`, `testIntegrationConnection`

---

## 10. Production Backend & Database Blueprint (ASP.NET Core + SQL Server 2019)

### 10.1 Recommended Backend Architecture (.NET Core)
- **API Layer**: ASP.NET Core Web API (REST/JSON) with JWT Bearer Authentication and Policy-Based RBAC (`HighBoard`, `CountryManager`, `CountryFinance`, `CountryHr`, `SystemAdmin`) + country-scope claim validation (`CountryCode`).
- **Application / Domain Layer**: Clean Architecture services mirroring `src/lib/finance.ts` server-side so all financial totals, 100% milestone validation, G&A single-count enforcement, and workflow state transitions are re-validated on the server.
- **Data Access Layer**: Entity Framework Core (EF Core) targeting **Microsoft SQL Server 2019**, using `DECIMAL(18,2)` for all monetary amounts, `DECIMAL(10,4)` for quantities/FX/rates, and `ROWVERSION` optimistic concurrency tokens on forecasts and monthly closes.

### 10.2 Core SQL Server 2019 Tables
| Table | Key Columns & Purpose |
|---|---|
| `Countries` | `CountryCode (PK)`, `Name`, `CurrencyCode`, `IsActive` |
| `CountryTaxFxRates` | `Id (PK)`, `CountryCode (FK)`, `FiscalYear`, `FxRateToUsd`, `VatRate`, `WhtRate` |
| `Users` | `UserId (PK)`, `FullName`, `Email`, `Role`, `AssignedCountryCode (FK, nullable)`, `IsActive` |
| `Projects` | `ProjectId (PK)`, `Code`, `CountryCode (FK)`, `Customer`, `Name`, `Sector`, `QbCostCenter`, `PaymentTermsValue`, `PaymentTermsUnit`, `OpeningAccruedRevenue`, `OpeningAccountsReceivable`, `Status` |
| `AnnualForecasts` | `ForecastId (PK)`, `CountryCode (FK)`, `FiscalYear`, `Version`, `Status`, `AssignedPreparerRole`, `ReviewComments`, `SubmittedAt`, `ApprovedAt`, `RowVersion` |
| `ForecastProjectLines` | `LineId (PK)`, `ForecastId (FK)`, `ProjectId (FK)`, `SalesInputMode`, `AvgPriceLocal`, `PaymentTermsValue`, `PaymentTermsUnit`, `AccruedInvoicingJson` |
| `ForecastSiteTypes` | `ActivityId (PK)`, `LineId (FK)`, `TypeCode`, `Description`, `UnitPriceLocal`, `M01..M12` (`DECIMAL(18,4)`) |
| `ForecastResources` | `ResourceId (PK)`, `ForecastId (FK)`, `ProjectId (nullable / 'GA' / 'UNASSIGNED')`, `EmployeeId`, `Name`, `Position`, `StartMonth`, `EndMonth`, `NetSalary`, `SalaryTax`, `SocInsEmp`, `SocInsCo`, `TrainingAmt`, `TrainingMonth`, `CoursesAmt`, `CoursesMonth` |
| `ForecastSubcoLines` | `SubcoId (PK)`, `LineId (FK)`, `SiteTypeCode`, `SubcoPct`, `AvgCostLocal` |
| `ForecastMaterialLines` | `MaterialId (PK)`, `LineId (FK)`, `SiteTypeCode`, `ItemDescription`, `UnitsPerSite`, `UnitCostLocal` |
| `ForecastCogsOtherDetails` | `DetailId (PK)`, `LineId (FK)`, `Category`, `ItemType`, `Description`, `QbAccount`, `Unit`, `UnitRateLocal`, `M01..M12` |
| `ForecastMiscLines` | `MiscId (PK)`, `LineId (FK)`, `Description`, `QbAccount`, `M01..M12` |
| `ForecastMilestones` | `MilestoneId (PK)`, `LineId (FK)`, `SlotOrder (1..4)`, `BillingPct`, `DurationValue`, `DurationUnit` |
| `ForecastGaLines` | `GaId (PK)`, `ForecastId (FK)`, `Department`, `Category`, `QbAccount`, `M01..M12` |
| `ForecastCashFlowInputs` | `CashFlowId (PK)`, `ForecastId (FK)`, `OpeningCashLocal`, `FinanceInflowM01..M12`, `FinanceOutflowM01..M12`, `InvestingOutflowM01..M12` |
| `ForecastChangeRequests` | `CrId (PK)`, `ForecastId (FK)`, `Status`, `Reason`, `ProposedChangesJson`, `SubmittedBy`, `ReviewedBy`, `ReviewComments` |
| `MonthlyCloses` | `CloseId (PK)`, `CountryCode (FK)`, `FiscalYear`, `MonthIndex`, `Status`, `ActualLinesJson`, `ReconciliationsJson`, `PostCloseAdjustmentsJson` |
| `AuditEvents` | `AuditId (PK)`, `TimestampUtc`, `ActorName`, `Role`, `CountryCode`, `EntityType`, `Action`, `Details` |

### 10.3 Core ASP.NET Core REST Endpoints
- `GET/PUT /api/forecasts/{countryCode}/{fiscalYear}` — load & save draft forecast (Country Manager or delegated Finance)
- `POST /api/forecasts/{id}/projects` — add new project + optional opening accrued invoicing schedule
- `POST /api/forecasts/{id}/delegate` & `POST /api/forecasts/{id}/finance-request` — Finance delegation workflow
- `POST /api/forecasts/{id}/submit` & `POST /api/forecasts/{id}/review` — Manager & High Board two-step approvals
- `GET/PUT /api/hr/{countryCode}/{fiscalYear}/staff` — Country HR staff & salaries CRUD (enforces `UNASSIGNED` on new/imported rows, preserves existing assignments)
- `POST /api/change-requests` & `POST /api/change-requests/{id}/review` — post-lock forecast revisions
- `GET/POST /api/closes/{countryCode}/{fiscalYear}/{month}` — ERP/QB sync, CSV fallback upload, reconciliation, submit & High Board lock
- `GET/PUT /api/admin/*` — Users, QB Account Mappings, Country Tax/FX rates, Integration health & Audit log

---

## 11. Full Demo Walkthrough Guide

1. **Explore Benin Real Data (Country Manager)**:
   - Switch role to **Country Manager**, keep Assigned Country = **Benin**, open **Annual Forecast Builder**.
   - Inspect **Tab 1 (`1. Projects List`)** (14 projects, read-only Accrued & AR balances).
   - Inspect **Tab 2 (`2. Sales & Site Types`)** — edit a Site Type quantity and watch Monthly Sales (Before & With VAT) update live.
   - Inspect **Tab 3 (`3. COGS & Other OpEx`)** — toggle between **`Summary (5 Buckets)`** and **`QB Breakdown (51 Accounts)`** (try `Active Only`), and explore all 5 sub-tabs (`Resources`, `Subco`, `Material`, `Others`, `Misc`).
   - Inspect **Tab 4 (`4. Gross Profit`)** — inspect monthly margins per project and click any row in the All Projects Summary table.
   - Inspect **Tab 5 (`5. Milestones & Accrued Invoicing`)** — verify 100% milestone validation, edit Accrued Invoicing, and watch **Accounts Receivable (Incl. VAT)**, **WHT Payable**, and **Cash Inflow Forecast** recalculate live.
2. **Test Country HR Workflow**:
   - Switch role to **Country HR (Staff & Salaries)** (`/hr/staff`).
   - Click **+ Add Staff** (enter Name, Position, Net Salary) and click **Save Staff & Salaries**. Note HR sees no project assignment column and marks the row `Pending Assignment`.
   - Switch back to **Country Manager** → **Forecast Builder → Tab 3 → `1. Resources`** → click **`Unassigned from HR (1)`** → assign the employee to any Project or `G&A (Country)` and watch COGS/G&A update live.
3. **Test Country Finance Delegation & Two-Step Approval**:
   - Switch to **Country Finance** → open **Annual Plan Builder** → click **Request to Fill Annual Plan**.
   - Switch to **Country Manager** → approve delegation → switch back to **Country Finance**, edit draft, and click **Submit to Country Manager**.
   - Switch to **Country Manager** → click **Approve & Forward to High Board**.
4. **Test High Board Consolidated Review & Lock**:
   - Switch to **High Board** → open **Approvals Queue** (`/board/approvals`) → open the detailed modal (5 tabs, Local & USD toggle) → click **Approve & Lock**.
5. **Test Post-Lock Change Request**:
   - Switch to **Country Manager** → open **Change Requests** (`/manager/changes`) → edit values inline → submit → approve in **High Board** and verify forecast version increments (`v1 → v2`).
6. **Test Monthly Close & System Admin**:
   - Switch to **Country Finance** (`/finance`) to sync ERP/QB actuals, upload fallback CSV, resolve exceptions, and submit close.
   - Switch to **System Administrator** (`/admin`) to inspect Users & RBAC Matrix, QB Mappings, Tax/FX, Integrations, and full Audit Trail.
