# MASTER BUILD PROMPT — Hammer Group Enterprise Budgeting, Forecasting & Financial Performance System (v1 Production)

> Attach `SYSTEM_SPECIFICATION.md` to this prompt. It is the **single source of truth** for business rules (BR-01…BR-24), formulas (§5), the 51-account QB breakdown, the 29-item rate card, screens (§7–8), and workflows (§4). Where this prompt and the spec conflict, **this prompt wins** for architecture, security and user management. The spec wins for finance logic.

---

## 0. ROLE & MISSION
You are a principal full-stack engineer, security engineer and QA lead. Build the **complete v1 production system** described in `SYSTEM_SPECIFICATION.md`.

- This is **NOT a demo**. There is no LocalStorage persistence, no demo role switcher, and no "Reset demo data" button. Everything uses real persisted data, real authentication and real authorization.
- The spec's `IDemoBackendService` / `DemoContext` become a real **ASP.NET Core REST API + EF Core + SQL Server 2019**. The React app talks only to that API.
- Do not stop at scaffolding. Deliver working, tested, documented, deployable software. Work in milestones (§14) and report after each one.

## 1. TECH STACK (fixed)
| Layer | Choice |
|---|---|
| Frontend | React 19 + TypeScript (strict) + Vite, React Router v7, Tailwind CSS, Lucide, AG-Grid Community, Apache ECharts, SheetJS (`xlsx`) for import/export, TanStack Query, React Hook Form + Zod |
| Backend | ASP.NET Core Web API (.NET 8 LTS), EF Core 8, FluentValidation, MediatR or equivalent clean layering, Serilog, Swagger/OpenAPI |
| Database | Microsoft SQL Server 2019, EF Core migrations, `DECIMAL(18,2)` for money (`DECIMAL(18,6)` for FX, rates, fractional qty and unit prices) |
| Auth | Local accounts + Microsoft Entra ID (OIDC) SSO, JWT access tokens + rotating refresh tokens |
| Infra | **No Docker.** Windows Server + **IIS** (API via the ASP.NET Core Module, hosted in-process; SPA static files served by IIS with URL Rewrite) + SQL Server 2019 (**already installed and provided by the client; do NOT install or provision it**; connect via connection string, create the database and schema through EF Core migrations); GitHub Actions CI/CD (self-hosted Windows runner or Web Deploy/zip deploy), health checks |
| Tests | xUnit + FluentAssertions + a dedicated database on the existing SQL Server 2019 instance (separate `_Test` database, recreated per run) for the backend, Vitest + Testing Library for the frontend, Playwright for E2E |

**Architecture:** Clean/Onion layering: `Domain` → `Application` → `Infrastructure` → `Api`. Monorepo layout: `/backend`, `/frontend`, `/docs`, `/deploy`, `/.github/workflows`.

## 2. DOMAIN & DATA
1. Implement every entity implied by the spec: Country, FiscalYear, FxRate/VAT/WHT per country-year, Project, SiteType, SalesPlan lines, Resource (staff) lines, Subco, Material, Others (29-item rate card), Misc (36 Blue QB accounts), Country G&A lines, Milestones/Payment Terms, Accrued Invoicing Schedule, Cash Flow inputs, Forecast (+ version history), ForecastChangeRequest + ProposedLineChange, MonthlyClose, ActualsRecord, ReconciliationException, PostCloseAdjustment, QB Account Mapping, Integration config, Notification, **AuditEvent**, and the identity and user-management entities in §4.
2. **Seed data (directly in the database):**
   - Reference data: the 11 countries (FX/VAT/WHT per spec §2.1), the 51 QB accounts, the 29-item rate card, default templates.
   - **The real Benin 2026 dataset is seeded directly into SQL Server** (14 projects, 215 staff, 28 G&A lines, site types and quantities, Subco/Material/Others/Misc lines, payment terms, 1st–4th milestones, opening AR and accrued balances, accrued invoicing schedules), extracted from `2026 Budget-BENIN.xlsx` / `src/data/beninData.ts`. Use an idempotent EF Core seeder or migration so Benin is available on first run, and write an audit entry for the seeding. Never hard-code it in the UI.
   - The other 10 countries start as clean blank drafts.
   - The initial System Admin bootstrap (§4.9).
3. Use optimistic concurrency (`rowversion`) on Forecast, MonthlyClose and ChangeRequest. Use soft-delete (`IsDeleted`) where history matters. Index all foreign keys, `CountryCode`, `FiscalYear`, `Status`, and audit `(Timestamp, ActorId)`.
4. Money and quantities must be exact-decimal end to end. Never use JS floating point for authoritative totals.

## 3. FINANCE ENGINE (must match the spec to the franc)
- The **authoritative calculation engine lives on the server** (C#, pure and deterministic): Sales (both modes), Resources rollup (`UNASSIGNED` ignored, `GA` → Country G&A), Subco, Material, Others, Misc, Total COGS & Misc, Gross Profit, Country P&L, USD consolidation (÷ `fxRatesToUsd[year]`), milestone invoicing with day/month lag splitting, AR, WHT, Cash Inflow (§5.5 incl. the `T ≥ 1` / `OpenAR` cases), Cash Flow (§5.6), and Actual vs Forecast variance.
- The frontend may mirror the formulas for instant feedback, but **server results are authoritative**. Ship **shared golden-test fixtures** (JSON) that both implementations must pass.
- Golden tests: reproduce the Benin Excel totals exactly (Sales, COGS buckets, 51 QB account totals, G&A, Net Profit, AR, WHT, Cash In). Add property tests: G&A is counted exactly once (BR-09); 51-account total = Total Direct COGS & Misc (BR-16/18); milestones sum to 100% (BR-10); USD conversion preserves margins (BR-20).
- Enforce **all BR-01…BR-24 server-side** (the UI is convenience only). Each rule needs at least one unit test and one API-level negative test.

## 3A. TRIPLE DATA-ENTRY CHANNELS (TOP PRIORITY — applies to ALL data)
**Every business dataset must be fillable through all three channels: (1) Manual entry, (2) Excel/CSV import, (3) System integration.** This is a core architectural requirement, not a per-screen feature.

**Datasets in scope:** Projects, Site Types & Sales quantities/prices, HR Staff & Salaries, Resources (staff plan), Subco, Material, Others (29-item rate card), Misc (36 QB accounts), Country G&A lines, Milestones/Payment Terms, Opening AR/Accrued balances & Accrued Invoicing Schedule, Cash Flow inputs, Monthly Actuals (ERP/QB), FX/VAT/WHT rates, QB account mappings, and Users (user import via Excel and Entra sync).

**Design: one shared Ingestion Pipeline for all channels.** Manual, Excel and integration inputs all produce the same `IngestionBatch` of normalized rows. They then run through the **same** validation, business rules (BR-01…BR-24), permission/country-scope checks, workflow-state guards (e.g. locked forecast / locked month rejects direct writes), calculation and audit. No channel may bypass any rule that another channel enforces.

1. **Manual entry:** inline grid editing and add/edit modals (per spec §7–8) with live validation. Each save goes through the pipeline as a batch of one or more rows.
2. **Excel/CSV import (`.xlsx`/`.xls`/`.csv`):**
   - Downloadable exact templates per dataset, with a versioned schema, header validation, data-validation dropdowns and an instructions sheet.
   - **APPEND vs REPLACE** modes (BR-23). REPLACE requires an explicit confirmation and is limited to editable states.
   - Flow: upload → parse (hardened, §5) → **dry-run preview** (valid / warning / error counts and a row-level error report downloadable as Excel) → user confirms → commit **atomically in one transaction** (all-or-nothing, or an explicit "import valid rows only" option) → audit entry.
   - Idempotent: the file hash is stored and a duplicate upload is warned about. Natural keys (e.g. Employee ID, Project ID + Site Type, QB account) drive upsert vs insert.
3. **Integration (system-to-system):**
   - A **connector framework** with `IDataConnector<TDataset>` abstractions, a connector registry, per-country connector configuration, encrypted credentials, health/test-connection, and field-mapping profiles (source field → target field, with transforms).
   - **Inbound mechanisms:** (a) scheduled pull (cron, retry with back-off, dead-letter), (b) on-demand "Sync now", (c) a secured **public ingestion REST API** and signed **webhook** endpoint (API-key/OAuth2 client-credentials, HMAC signature, replay protection, rate limits) so external systems can push data for any dataset in §3A, using the same JSON contract as the pipeline.
   - **v1 adapters:** QuickBooks and ERP actuals via `IQuickBooksClient` / `IErpClient` (stub/simulated adapter now, real adapter swappable later with no consumer change), plus Entra ID user sync, plus a generic **REST/SFTP-CSV connector** that can map any external feed to any dataset through configuration.
   - **Sync run log:** every run records source, dataset, started/ended, rows read/created/updated/rejected, errors, triggered-by, with retry/re-run. Failed rows are shown in an exceptions queue (reuse the Reconciliation Exceptions UI).
   - **Source of truth & conflicts:** each dataset field has a configurable precedence (`MANUAL` > `EXCEL` > `INTEGRATION` or per-dataset overrides). Conflicts are never silently overwritten: they go to a review queue with accept/reject. Every row stores `Source` (`MANUAL`/`EXCEL`/`INTEGRATION`), `SourceRef` (file name/hash or connector run id), `ImportedBy` and `ImportedAt`, and this is visible in the UI (source badge per row or batch) and in the audit trail.

**UI requirements:** a consistent **"Data Entry" toolbar** on every dataset screen with three actions: `+ Add / Edit`, `Import Excel (template / append / replace)`, `Sync from Integration`. Add a central **Data Sources / Imports** page: batch history, status, row counts, error reports, rollback of the last batch (while the period is open), and integration run history. Use the same components everywhere, with no one-off implementations.

**Security for all channels:** same RBAC and country scope as manual entry (e.g. `COUNTRY_HR` may import only staff and always as `UNASSIGNED`; `COUNTRY_FINANCE` may sync actuals; only `SYSTEM_ADMIN` configures connectors and credentials); size, row and rate limits; formula-injection neutralization; secrets encrypted; integration API clients have scoped permissions and are revocable; everything audited.

**Acceptance for this section:** for each dataset above there is an automated test proving the same input via Manual, Excel and Integration yields **identical stored data, identical calculated outputs and identical audit semantics**, and that each channel is rejected by the same rule violations (milestone ≠ 100%, locked state, wrong country, invalid QB account, etc.).

## 4. AUTHENTICATION, USERS & ROLES

### 4.1 Roles
`HIGH_BOARD`, `COUNTRY_MANAGER`, `COUNTRY_FINANCE`, `COUNTRY_HR`, `SYSTEM_ADMIN` with the exact capability matrix in spec §3.2 and route access in §3.1. Roles are not switchable in the UI. A user's role comes from the server and the token.

### 4.2 User model
- A user has **exactly one role**.
- `COUNTRY_MANAGER`, `COUNTRY_FINANCE` and `COUNTRY_HR` have **exactly one assigned country** (BR-01).
- `HIGH_BOARD` and `SYSTEM_ADMIN` are global (no country).
- **Each country has at most ONE active Country Manager** (enforced by a filtered unique index plus an application check).
- Fields: Id (GUID), FullName, Email (unique, normalized), Role, CountryCode (nullable), Status (`INVITED`/`ACTIVE`/`LOCKED`/`DEACTIVATED`), AuthProvider (`LOCAL`/`ENTRA`), EntraObjectId, PasswordHash, MfaEnabled, MfaSecret (encrypted), FailedLoginCount, LockoutEnd, MustChangePassword, LastLoginAt, CreatedBy, CreatedAt, UpdatedAt, rowversion.
- **No hard delete.** Users are only deactivated (history and audit integrity). Deactivating a user revokes all their refresh tokens and sessions immediately.

### 4.3 Who can manage which users (delegated user administration)
| Actor | May create / edit / deactivate / reactivate / reset password / unlock | Scope limits |
|---|---|---|
| `SYSTEM_ADMIN` | Any user, any role, any country | Cannot deactivate or demote themselves. The system must always keep ≥ 1 active admin (enforced server-side). |
| `COUNTRY_MANAGER` | **Only `COUNTRY_FINANCE` and `COUNTRY_HR` users in their OWN country** | Cannot create or edit Managers, High Board or Admins. Cannot change role to anything else or move a user to another country. Cannot see users from other countries. |
| All other roles | None (no access to the page; the API returns 403) | — |

Enforce this in **server-side authorization policies and in the query filters**, not only in the UI. Include a negative test for every forbidden combination (horizontal: other country; vertical: higher role).

### 4.4 Authentication
- **Local login:** email + password. Hash with **Argon2id** (or PBKDF2-HMAC-SHA512 ≥ 600k iterations if Argon2 is unavailable). Per-user salt, with an optional server-side pepper from the secret store.
- **Password policy:** min 12 chars, no common/breached passwords (embedded top-10k list or the HIBP k-anonymity API behind a feature flag), no reuse of the last 5, forced change on first login and after an admin reset.
- **Entra ID SSO (OIDC, auth-code + PKCE):** match the user by verified email / `oid` to a **pre-provisioned** user record. **No auto-provisioning**: an unknown Entra identity gets a generic "not authorized" response. Role and country come from our database, never from the IdP.
- **MFA:** TOTP (RFC 6238) with recovery codes (stored hashed). **Mandatory for `HIGH_BOARD` and `SYSTEM_ADMIN`**, optional or admin-enforceable for others. Entra users rely on Entra MFA.
- **Tokens:** short-lived JWT access token (≤ 15 min, signed RS256/ES256, `iss`/`aud`/`exp` validated, clock skew ≤ 1 min). Refresh token is opaque, random, stored **hashed**, rotated on every use with **reuse detection** (reuse revokes the whole token family). Deliver the refresh token in an `HttpOnly; Secure; SameSite=Strict` cookie. Keep the access token **in memory only** (never in LocalStorage/SessionStorage).
- **Lockout:** 5 failed attempts → 15-minute lock with exponential back-off. Rate-limit login, refresh, password reset and MFA endpoints per IP **and** per account. Use constant-time comparisons. Return identical error messages and timing for "unknown user" and "wrong password" (no user enumeration).
- **Invite/reset flow:** admin or manager creates the user → a single-use, time-limited (24 h), hashed token is emailed (SMTP abstraction with a dev-only mail catcher) → the user sets a password and MFA. Admin-triggered resets work the same way. No plaintext passwords are ever shown, logged or emailed.
- Session: idle timeout 30 min (configurable), absolute lifetime 12 h, "sign out everywhere", and a visible list of active sessions in the user profile.

### 4.5 Authorization
- Policy-based authorization with a central **permission map** (role → permissions). Add an **object-level country scope filter** that applies globally (EF global query filter keyed on the current user's country) so no query can leak another country's data.
- The `/analysis` and dashboard endpoints are scoped by role: High Board sees all (USD or local), others see their own country.
- All spec workflow transitions (forecast state machine §4.1, delegation §4.2, HR handoff §4.3, change requests, monthly close, post-close adjustments) are enforced server-side with explicit **allowed-transition tables**. Illegal transitions return `409/422` with a problem-details body and are tested.

### 4.6 Frontend route access
Replace demo role switching with the real session. Route guards follow §3.1. Add **`/users`** for `SYSTEM_ADMIN` and `COUNTRY_MANAGER` (and keep the "Users & RBAC" tab in `/admin` as a link/embed of the same module).

### 4.7 USER MANAGEMENT PAGE (new, required) — `/users`
Build a full, accessible, responsive page:
1. **User table** (server-side paging, sorting, filtering, search): Name, Email, Role, Country, Status, Auth provider, MFA enabled, Last login, Created. Filters: role, country, status, provider. Export to CSV (audit-logged).
   - Admin sees all users. A Country Manager sees only **Finance and HR users of their country**, with the role and country filters locked.
2. **KPI strip:** total, active, invited, locked, deactivated. Admin also sees users per role and per country, and countries missing a Country Manager.
3. **Create / Invite user modal:** Full name, email (unique check), role (a manager sees only Finance/HR, and an admin sees all 5), country (required for Manager/Finance/HR; a manager's own country is auto-set and read-only), auth provider (Local / Entra), "Require MFA" toggle. The form shows a clear error when creating a second Country Manager for a country.
4. **Edit user:** name, role/country (admin only, with a confirmation dialog explaining the impact), MFA enforcement. The email is immutable after activation.
5. **Row actions** (permission-aware, each with a confirmation dialog and a mandatory reason for deactivate/role-change): Resend invite, Force password reset, Unlock, Reset MFA, Revoke all sessions, Deactivate / Reactivate. The last active admin and one's own account are protected.
6. **User detail drawer:** profile, status timeline, active sessions, and the **per-user audit history** (BR-24).
7. **Country Managers panel (admin):** a matrix of 11 countries × (Manager / Finance / HR counts) with quick "assign manager" actions.
8. **Self-service profile** (all users): change password, set up/reset own MFA, view and revoke sessions.
9. Every mutation writes an `AuditEvent` (actor, role, country, target user, before/after diff with secrets excluded, IP, user agent, correlation id). Show success/error toasts and inline validation, with loading, empty and error states.
10. UX: keyboard accessible, ARIA labelled, WCAG 2.1 AA, and no layout shift.

### 4.8 Notifications
Notify the Country Manager when HR/Finance users are created or deactivated in their country; notify Admins on lockouts, role changes and repeated failed logins.

### 4.9 Bootstrap
The first admin is created by a **one-time CLI/seed command** using environment-provided credentials. The bootstrap account is forced to change its password and enrol MFA at first login. The bootstrap path is disabled once an admin exists. **No default or hard-coded credentials anywhere in the repo.**

## 5. SECURITY STANDARDS (mandatory — treat as acceptance criteria)
Align with **OWASP ASVS Level 2**, the **OWASP Top 10 (2021)**, **OWASP API Security Top 10 (2023)**, and CIS-style hardening.

**Application**
- Validate all input server-side (FluentValidation + model binding limits). Use allow-lists. Reject unknown fields. Cap request size and pagination size.
- Use parameterized queries only (EF Core). **No string-concatenated SQL.**
- Prevent mass-assignment by using explicit DTOs and never binding entities directly.
- Prevent **IDOR/BOLA** and **BFLA**: every resource fetch checks country and role scope. Use non-guessable GUID IDs.
- CSRF: the SameSite=Strict refresh cookie plus a custom header or anti-forgery token on cookie-authenticated endpoints. CORS allow-list of exact origins only (never `*` with credentials).
- Security headers on the SPA and API: CSP (no `unsafe-inline`/`unsafe-eval`, nonces/hashes), HSTS (preload), `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `Permissions-Policy`, `frame-ancestors 'none'`, COOP/CORP. Remove the `Server` header.
- XSS: no `dangerouslySetInnerHTML`. Escape all output. Sanitize anything rendered from imports.
- **File import hardening (Excel/CSV):** extension + MIME + magic-byte validation, size limit (e.g. 10 MB), row/column caps, parse in a sandboxed, time-boxed context, **neutralize CSV/Excel formula injection** (`=`, `+`, `-`, `@`, tab, CR prefixes) on export and import, reject macros/`.xlsm`/external links, and consider an optional AV scan hook.
- Rate limiting and request throttling on all endpoints (stricter on auth). Add idempotency keys on state-changing workflow transitions.
- Errors: RFC 7807 problem details with **no stack traces, SQL or internals** in responses. Return correlation IDs.
- SSRF protection for integration connectors (allow-listed hosts only; block private/link-local ranges).

**Data & secrets**
- TLS 1.2+ everywhere. DB connections encrypted. Enable SQL Server TDE and column-level encryption (Always Encrypted or app-level AES-GCM) for MFA secrets and integration credentials.
- **No secrets in the repo, images or logs.** Use environment variables / user-secrets for dev and a secret manager (Azure Key Vault, or Windows DPAPI-protected configuration / machine-level environment variables restricted by ACL) for prod. Rotate-able signing keys with `kid`.
- Least-privilege DB accounts (the app account has no DDL rights, and migrations run with a separate account). Backups documented and encrypted.
- PII minimization. Mask emails, tokens and secrets in logs.

**Audit & monitoring**
- **Immutable audit trail (BR-24):** append-only table. The app DB user has INSERT/SELECT only, with no UPDATE/DELETE. Add a hash chain (`PrevHash`/`Hash`) for tamper evidence and an integrity-verify endpoint for admins. Record authentication events (login success/failure, lockout, MFA, token reuse, password change/reset), authorization failures, user-management actions, config changes, and every workflow transition.
- Structured logging (Serilog → JSON), correlation IDs, health endpoints (`/health/live`, `/health/ready`), and basic metrics (OpenTelemetry-ready).

**Supply chain & pipeline**
- Pin dependency versions with lockfiles. Run `dotnet list package --vulnerable` and `npm audit` in CI and **fail on high/critical**. Add Dependabot. Run SAST (CodeQL), secret scanning (gitleaks) and filesystem/dependency scanning (Trivy fs) in CI. Generate an SBOM. Run the IIS application pool under a dedicated least-privilege identity (no admin rights, write access only to the log and upload folders), and disable unused IIS modules and the directory browsing.

## 6. CODE QUALITY STANDARDS
- **TypeScript:** `strict: true`, no `any` (lint-enforced), ESLint (typescript-eslint, react-hooks, jsx-a11y) + Prettier, zero warnings in CI.
- **C#:** nullable enabled, warnings-as-errors, analyzers (Roslynator/SonarAnalyzer), `.editorconfig`, async everywhere with `CancellationToken`, no business logic in controllers, SOLID, dependency injection, and no static mutable state.
- Single-responsibility files (no 2,000-line pages). Split the Forecast Builder into tab components, hooks and services. Extract shared domain types into a generated or shared contract (OpenAPI → generated TS client).
- Conventional commits, small PRs, trunk-based branching, and a PR template with a security/test checklist. Architecture Decision Records in `/docs/adr`.
- Performance: virtualized grids for large tables, memoized derived data, API pagination, database indexes verified with query plans for the main endpoints, and p95 < 300 ms for standard reads on seeded data. Provide an explicit bundle-size budget with route-based code splitting.
- Accessibility: WCAG 2.1 AA, with axe checks in the Playwright suite. Responsive from 1280 px desktop down to tablet. Support RTL-ready layout tokens (the user base may add Arabic later).
- Internationalization-ready (i18n keys, no hard-coded user-facing strings in logic). Number/currency formatting per currency (XOF/XAF have 0 decimals, per the spec's formatters).

## 7. TESTING REQUIREMENTS (quality gates)
- **Backend unit tests** ≥ 85% line coverage on Domain + Application (finance engine and workflow rules at ~100%).
- **Integration tests** (real SQL Server test database, no mocks): all endpoints, authorization matrix (role × endpoint × country scope), concurrency conflicts, migrations apply cleanly from empty, and the Benin seed is idempotent.
- **Security tests:** automated authz matrix (every endpoint × every role × own/other country → expected 200/403/404), lockout, refresh-token reuse, user-enumeration timing/message parity, JWT tampering (alg=none, wrong aud/iss, expired), CSRF, CORS, rate limits, upload attacks (oversized, wrong magic bytes, formula injection), and an OWASP ZAP baseline scan in CI.
- **Frontend tests:** component and hook tests for the forecast builder tabs, the milestone 100% guard, import dialogs and the User Management page (including manager-scoped views).
- **E2E (Playwright)** covering all 7 journeys in spec §4.6 plus: admin creates a Manager; Manager creates Finance + HR users for their own country and is blocked from creating a second Manager, other-country users, or admins; deactivated user is kicked out immediately; MFA enrolment; Entra SSO login (mocked IdP); session expiry.
- CI must block merge unless: build, lint, type-check, all tests, coverage thresholds, and security scans pass.

## 8. API DESIGN
- RESTful, versioned (`/api/v1`), OpenAPI documented, consistent problem-details errors, pagination (`page`, `pageSize` ≤ 100) and filtering. ETag/`If-Match` on updatable aggregates. Idempotent workflow endpoints.
- Required groups: `auth`, `users`, `countries`, `forecasts` (+ tabs/lines, submit/return/approve/lock, delegate), `change-requests`, `hr/staff` (+ import), `projects`, `imports/templates`, `monthly-closes`, `actuals`, `reconciliations`, `post-close-adjustments`, `analysis`, `dashboard`, `notifications`, `admin` (QB mappings, Tax/FX, integrations, audit), `health`.
- **ERP/QuickBooks (v1 decision):** implement the connector framework from §3A with `IActualsSource`, `IQuickBooksClient`, `IErpClient` and a configurable stub/simulated adapter, plus the working **Fallback CSV** path. Wire real adapters behind the same interfaces later without changing consumers. Add `imports` (template download, dry-run, commit, rollback), `integrations` (connectors, mapping profiles, runs, sync-now) and `ingest` (public push API + webhooks) endpoint groups. Document the contract in `/docs/integrations.md`.

## 9. UI SCOPE
Implement **every screen in spec §7–§8** (global shell, High Board dashboard + approvals with 5/3/4-tab review modals, Country Manager dashboard, 7-tab Forecast Builder + 4 modals, Change Requests with the diff engine, Finance monthly-close workbench, HR Staff page, Financial Analysis page, System Admin page) **plus the User Management page (§4.7), Login, MFA, Forgot/Reset/Invite password and Profile/Sessions pages.** Remove the role switcher and demo reset. Keep the country selector only where the role legitimately spans countries (High Board / Admin filters). Keep the fiscal-year selector. All data is loaded from the API with proper loading/error/empty states, optimistic-locking conflict dialogs, and unsaved-changes guards.

## 10. DEVOPS DELIVERABLES
- **IIS deployment (no Docker):** a `web.config` for the SPA (static files, URL Rewrite fallback to `index.html`, security headers incl. CSP/HSTS, hidden `Server` header, request-size limits, compression, caching) and a `web.config` for the API (ASP.NET Core Module V2, in-process hosting, stdout logging off in prod). Provide PowerShell scripts: `install-prerequisites.ps1` (IIS features, .NET Hosting Bundle, URL Rewrite), `create-sites.ps1` (sites, app pools, HTTPS binding, permissions), `deploy.ps1` (backup, stop pool, publish, run migrations with the separate migration account, start pool, smoke test) and `rollback.ps1`. Dev setup: run the API with `dotnet run`, the frontend with `npm run dev`, SQL Server (the existing SQL Server 2019 instance, with a separate dev database) and a dev-only mail catcher process (e.g. smtp4dev).
- GitHub Actions: `ci.yml` (build/test/scan), `release.yml` (build the API publish artifact and the SPA `dist` zip, run migrations as a separate gated step, deploy to IIS with the scripts above, smoke test), and an environment-gated deploy.
- `.env.example` (no real values), a migration/rollback guide, and backup/restore runbook.

## 11. DOCUMENTATION DELIVERABLES
`README.md` (setup in under 10 minutes), `/docs/architecture.md` (diagrams), `/docs/security.md` (threat model STRIDE, controls mapped to ASVS), `/docs/rbac-matrix.md` (generated from the permission map), `/docs/user-management.md`, `/docs/finance-engine.md` (formulas ↔ code ↔ tests), `/docs/runbook.md`, `/docs/data-import.md` (Benin seed, Excel templates and import procedures), `/docs/data-channels.md` (manual / Excel / integration parity, precedence rules), and `CHANGELOG.md`.

## 12. WORKING RULES FOR THE AGENT
1. **Plan first:** produce a short implementation plan and the database schema (ERD), then proceed milestone by milestone. Do not wait for approval unless blocked by a genuine ambiguity. Record assumptions in `/docs/assumptions.md`.
2. Never fake data, never hard-code credentials, never disable a security control "temporarily", never skip failing tests, and never weaken a rule to make a test pass.
3. If the spec is ambiguous or contradictory, choose the safest, spec-faithful interpretation, document it, and continue.
4. Run the build, linter and tests after every milestone and fix all failures before moving on. Show the evidence (command output summaries).
5. Keep the spec's naming (`BR-xx`, tab names, statuses) in code and test names for traceability. Maintain a `/docs/traceability.md` mapping BR-01…BR-24 → code → tests.

## 13. DEFINITION OF DONE (v1 acceptance checklist)
- [ ] **Every dataset in §3A can be filled via Manual entry, Excel import (template, dry-run, append/replace) and Integration (pull/push), through one shared pipeline, with cross-channel parity tests green.**
- [ ] All 5 roles log in with real accounts (local and Entra), with MFA enforced for High Board/Admin.
- [ ] User Management works exactly per §4.3 and §4.7, including the one-Manager-per-country rule and Manager-scoped Finance/HR administration, with negative tests proving the boundaries.
- [ ] All 7 spec journeys work end to end on persisted SQL Server data with no demo/LocalStorage code left.
- [ ] Benin 2026 is seeded directly in the database on first run and matches the Excel totals exactly (golden tests green).
- [ ] BR-01…BR-24 enforced server-side and traceable to tests.
- [ ] Immutable, hash-chained audit trail with integrity verification.
- [ ] CI green: lint, types, tests, coverage thresholds, CodeQL, gitleaks, Trivy fs, dependency audit, and ZAP baseline with no high/critical findings.
- [ ] The deployment scripts install and run the full stack on a clean Windows Server (IIS + SQL Server 2019) with HTTPS and the health checks passing, and rollback works.
- [ ] All documentation in §11 delivered.

## 14. MILESTONES
1. Repo, tooling, CI skeleton, IIS deployment scripts, ERD and schema/migrations, reference seed.
2. Identity: local auth, Entra SSO, MFA, tokens, lockout, audit foundation, authorization framework + tests.
3. **User Management** (API + `/users` page + profile/sessions) with full negative-authorization tests.
4. Finance engine (server) + golden tests + Benin database seed + **shared Ingestion Pipeline (§3A) with the Excel template/dry-run engine and connector framework.**
5. Forecast Builder API + UI (7 tabs, imports/templates, delegation, state machine).
6. HR Staff, Change Requests, versioning.
7. Monthly Close, reconciliation, post-close adjustments, connector interfaces + CSV fallback.
8. High Board dashboard and approvals, Financial Analysis, Admin page (QB mappings, Tax/FX, integrations, audit viewer).
9. Hardening pass: security tests, ZAP, performance, accessibility, E2E, docs, release.

At the end of each milestone, output: what was built, tests run and results, open risks, and the next milestone.

**Begin now with Milestone 1. First reply with the implementation plan, the assumptions list and the ERD.**
