# Business Rules Traceability Matrix (BR-01 to BR-24)

| Rule | Description | Target Enforcement Module(s) | Verification / Test Status |
|---|---|---|---|
| BR-01 | Country Scoping | `Users`, `AppDbContext` global query filter, `PermissionAuthorizationHandler` | Unit-tested (`AuditAndCountryFilterTests`) + Integration-tested (M2) |
| BR-02 | Single Active Preparer | `AnnualForecast.AssignedPreparerRole`, `ForecastService` | Integration-tested (`ForecastWorkflowIntegrationTests`) |
| BR-03 | Finance Delegation Two-Step Gate | `ForecastService.SubmitForecastAsync` & `ManagerReviewAsync` | Integration-tested (`ForecastWorkflowIntegrationTests`) |
| BR-04 | Mandatory Return Comments | `ForecastService.ManagerReviewAsync` & `BoardReviewAsync` | Integration-tested (`ForecastWorkflowIntegrationTests`) |
| BR-05 | Post-Lock Immutability | `ForecastService.ValidateEditableByCurrentUser`, `IngestionPipeline` | Integration-tested (`ForecastWorkflowIntegrationTests`, `IngestionPipelineParityTests`) |
| BR-06 | Change Request Versioning | `ChangeRequestService` + `ForecastVersionSnapshot` & `Version` bump | Implemented & Integration-tested (`HrAndChangeRequestsIntegrationTests`) |
| BR-07 | HR Strict Separation of Duties | `HrStaffService` / `HrStaffLineDto` (omits `ProjectId`) & `HrStaffPage.tsx` | Implemented & Integration-tested (`HrAndChangeRequestsIntegrationTests`) |
| BR-08 | HR Unassigned Isolation | `ResourceAllocationType.UNASSIGNED`, `FinanceEngine.ComputeResourcesRollup`, `IngestionPipeline` | Unit-tested (`FinanceEngineGoldenTests`, `IngestionPipelineParityTests`) |
| BR-09 | G&A No Double-Counting | `FinanceEngine.ComputeForecastPnl` & `ComputeProjectMetrics` | Unit-tested (`FinanceEngineGoldenTests`) |
| BR-10 | Strict Milestone 100% Rule | `FinanceEngine.ValidateMilestonesSumTo100`, `IngestionPipeline` | Unit-tested (`FinanceEngineGoldenTests`, `IngestionPipelineParityTests`) |
| BR-11 | Flexible Duration Units | `FinanceEngine.DurationToExactMonths` (`DAYS`/`MONTHS`) | Unit-tested (`FinanceEngineGoldenTests`) |
| BR-12 | Dynamic Accrued Invoicing Schedule | `AddProjectModal` (`OpeningAccrued > 0` reveals schedule) & `ForecastService.AddProjectAsync` | UI-tested (`ForecastBuilderPage.test.tsx`) |
| BR-13 | Fractional Site Quantities | `DECIMAL(18,6)` on `ForecastSiteType` & prices, `FinanceEngine` | Golden-tested (`FinanceEngineGoldenTests`) |
| BR-14 | Linked Subco & Material Parity | `FinanceEngine.ComputeSubcoLineMonthlyCost` / `ComputeMaterialLineMonthlyCost` | Golden-tested (`FinanceEngineGoldenTests`) |
| BR-15 | Read-Only COGS Summary & 51 QB Breakdown | `FinanceEngine.ComputeProjectMetrics` (`Qb51Breakdown`) | Golden-tested (`FinanceEngineGoldenTests`) |
| BR-16 | Misc 36-Account QB Enforcement | `AllowedMiscQbCodes` + `2041` fallback in `FinanceEngine` & `IngestionPipeline` | Unit-tested (`FinanceEngineGoldenTests`) |
| BR-17 | 29-Item Rate Card Zero-Safe Entry | `OthersRateCardItem` catalog + `FinanceEngine` | Catalog seeded (M1); Engine tested (M4) |
| BR-18 | COGS & Gross Profit Parity | `FinanceEngine` + shared `benin2026-golden.json` | Golden-tested (C# + TS) |
| BR-19 | Read-Only AR, WHT & Cash Inflow | `FinanceEngine.ComputeProjectBillingAndCashInflow` | Golden-tested (`FinanceEngineGoldenTests`) |
| BR-20 | Consolidated USD Conversion | `FinanceEngine.ComputeForecastPnl` (`fxDivisor`) | Golden-tested (C# + TS) |
| BR-21 | Monthly Close Reconciliation Gate | `MonthlyCloseService.SubmitCloseAsync` & `MonthlyCloseWorkbenchPage.tsx` | Implemented & Integration-tested (`MonthlyCloseIntegrationTests`) |
| BR-22 | Post-Close Adjustment Only on Locked Months | `MonthlyCloseService.CreatePostCloseAdjustmentAsync` | Implemented & Integration-tested (`MonthlyCloseIntegrationTests`) |
| BR-23 | Excel Import Append vs Replace | `IngestionPipeline` + `ExcelTemplateService` (`APPEND` / `REPLACE`) | Unit & Integration-tested (M4) |
| BR-24 | Immutable Audit Trail | `AuditEvent`, `AuditService` (SHA-256 hash chain), `AdminAuditController`, `least-privilege-audit.sql` | Unit-tested (`AuditAndCountryFilterTests`) + Integration-tested (`AuthAndSecurityIntegrationTests`) |
