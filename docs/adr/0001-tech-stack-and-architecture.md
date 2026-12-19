# ADR-0001: Tech Stack, Clean Architecture, IIS Hosting, and Triple-Channel Ingestion

- **Status:** Accepted
- **Date:** 2026-12-19

## Context
Hammer Group requires a production multi-country enterprise budgeting, forecasting, and monthly close platform matching `2026 Budget-BENIN.xlsx` to the franc, supporting 5 strict RBAC roles, SQL Server 2019 persistence, Windows Server + IIS hosting (no Docker), and three data-entry channels (Manual, Excel/CSV, System Integration) across all business datasets.

## Decision
1. **Backend:** ASP.NET Core 8 Web API organized in Clean/Onion layers (`Domain` -> `Application` -> `Infrastructure` -> `Api`) with EF Core 8 and an existing client-provided Microsoft SQL Server 2019 instance.
2. **Hosting (No Docker):** Windows Server + IIS using ASP.NET Core Module V2 (`inprocess`) for the API and IIS static file hosting + URL Rewrite for the React SPA, with dedicated least-privilege IIS App Pool identities.
3. **Precision:** All monetary amounts use `DECIMAL(18,2)`; FX rates, tax rates, percentages, durations, fractional quantities, and unit prices use `DECIMAL(18,6)`.
4. **Frontend:** React 19 + TypeScript (`strict: true`, no `any`) + Vite + Tailwind CSS + TanStack Query + AG-Grid Community + Apache ECharts + SheetJS.
5. **Triple-Channel Ingestion (§3A):** Manual, Excel/CSV, and Integration inputs normalize into a shared `IngestionBatch` pipeline so validation, BR-01..BR-24, RBAC, country scope, and audit logging are enforced identically across all channels.
6. **Security & Audit:** Argon2id password hashing, TOTP MFA, RS256/ES256 JWT in memory + HttpOnly rotating refresh cookies with reuse detection, and an append-only SHA-256 hash-chained `AuditEvents` table.

## Consequences
- Server-side C# finance engine is authoritative; frontend mirrors formulas for instant feedback and validates against shared golden-test JSON fixtures.
- Every dataset entity carries `Source`, `SourceRef`, `ImportedBy`, and `ImportedAtUtc`.
- Integration tests run against a dedicated `_Test` database on the existing SQL Server 2019 instance rather than containers.
