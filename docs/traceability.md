# Business Rules Traceability Matrix (BR-01 to BR-24)

| Rule | Description | Target Enforcement Module(s) | Verification / Test Status |
|---|---|---|---|
| BR-01 | Country Scoping | `Users`, `AppDbContext` global query filter, `PermissionAuthorizationHandler` | Unit-tested (`AuditAndCountryFilterTests`) + Integration-tested (M2) |
| BR-02 | Single Active Preparer | `AnnualForecast.AssignedPreparerRole`, Forecast state machine | Planned (Milestone 5) |
| BR-03 | Finance Delegation Two-Step Gate | `AnnualForecast` state transitions | Planned (Milestone 5) |
| BR-04 | Mandatory Return Comments | FluentValidation on return/reject commands | Planned (Milestone 5–7) |
| BR-05 | Post-Lock Immutability | `AnnualForecast.Status == APPROVED_LOCKED` guard | Planned (Milestone 5–6) |
| BR-06 | Change Request Versioning | `ForecastChangeRequest` approval handler + `Version` bump | Planned (Milestone 6) |
| BR-07 | HR Strict Separation of Duties | HR API DTOs & `/hr/staff` UI | Planned (Milestone 6) |
| BR-08 | HR Unassigned Isolation | `ResourceAllocationType.UNASSIGNED` + Finance engine rollup | Planned (Milestone 4, 6) |
| BR-09 | G&A No Double-Counting | Server Finance Engine (`computeForecastPnl`) | Planned (Milestone 4) |
| BR-10 | Strict Milestone 100% Rule | `ForecastMilestone` validator + UI guard | Planned (Milestone 4–5) |
| BR-11 | Flexible Duration Units | `DurationUnit` (`DAYS` / `MONTHS`) converter | Planned (Milestone 4) |
| BR-12 | Dynamic Accrued Invoicing Schedule | Project creation & Tab 5 schedule validator | Planned (Milestone 5) |
| BR-13 | Fractional Site Quantities | `DECIMAL(18,6)` on `ForecastSiteType` & prices | Schema ready (M1); Engine (M4) |
| BR-14 | Linked Subco & Material Parity | Server Finance Engine (`Subco` / `Material` calc) | Planned (Milestone 4) |
| BR-15 | Read-Only COGS Summary & 51 QB Breakdown | Server Finance Engine + Tab 3 UI | Planned (Milestone 4–5) |
| BR-16 | Misc 36-Account QB Enforcement | `QbAccount` (`MISC` category) + `2041` fallback | Catalog seeded (M1); Validation (M4) |
| BR-17 | 29-Item Rate Card Zero-Safe Entry | `OthersRateCardItem` catalog + Tab 3.4 | Catalog seeded (M1); UI (M5) |
| BR-18 | COGS & Gross Profit Parity | Server Finance Engine + golden tests | Planned (Milestone 4) |
| BR-19 | Read-Only AR, WHT & Cash Inflow | Server Finance Engine + Tab 5 UI | Planned (Milestone 4–5) |
| BR-20 | Consolidated USD Conversion | Server Finance Engine (`fxRateToUsd`) | Planned (Milestone 4) |
| BR-21 | Monthly Close Reconciliation Gate | `MonthlyClose` submit validator | Planned (Milestone 7) |
| BR-22 | Post-Close Adjustment Only on Locked Months | `PostCloseAdjustment` command handler | Planned (Milestone 7) |
| BR-23 | Excel Import Append vs Replace | Shared `IngestionPipeline` (`APPEND` / `REPLACE`) | Planned (Milestone 4) |
| BR-24 | Immutable Audit Trail | `AuditEvent`, `AuditService` (SHA-256 hash chain), `AdminAuditController`, `least-privilege-audit.sql` | Unit-tested (`AuditAndCountryFilterTests`) + Integration-tested (`AuthAndSecurityIntegrationTests`) |
