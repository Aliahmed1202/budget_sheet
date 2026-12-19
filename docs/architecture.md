# System Architecture & Database ERD

## 1. Clean / Onion Architecture & IIS Hosting

```mermaid
flowchart TB
  SPA["React 19 SPA (IIS Static + URL Rewrite)"] -->|HTTPS REST / JSON| API["HammerBudget.Api (IIS In-Process / ASP.NET Core 8)"]
  Ext["External Systems (ERP / QB / Webhooks)"] -->|API Key / HMAC| API
  API --> App["HammerBudget.Application (Use Cases, Validators, Finance Engine, Ingestion Pipeline)"]
  Infra["HammerBudget.Infrastructure (EF Core 8, Connectors, Crypto, SMTP, Seeders)"] --> App
  App --> Dom["HammerBudget.Domain (Entities, Enums, Rules, Interfaces)"]
  Infra --> Dom
  Infra --> SQL[("Client SQL Server 2019")]
```

## 2. Entity Relationship Diagram (SQL Server 2019)

```mermaid
erDiagram
  Countries ||--o{ CountryTaxFxRates : has
  Countries ||--o{ Users : scopes
  Countries ||--o{ Projects : owns
  Countries ||--o{ AnnualForecasts : owns
  Countries ||--o{ MonthlyCloses : owns
  Countries ||--o{ IntegrationConnectors : configures

  QbAccounts ||--o{ OthersRateCardItems : classifies
  QbAccounts ||--o{ QbAccountMappings : maps

  Users ||--o{ UserPasswordHistories : tracks
  Users ||--o{ UserRecoveryCodes : holds
  Users ||--o{ UserSessions : owns
  Users ||--o{ UserActionTokens : receives

  AnnualForecasts ||--o{ ForecastVersionSnapshots : snapshots
  AnnualForecasts ||--o{ ForecastProjectLines : contains
  AnnualForecasts ||--o{ ForecastResourceLines : allocates
  AnnualForecasts ||--o{ ForecastGaLines : budgets
  AnnualForecasts ||--o| ForecastCashFlowInputs : models
  AnnualForecasts ||--o{ ForecastChangeRequests : revises

  Projects ||--o{ ForecastProjectLines : plannedIn
  Projects ||--o{ ForecastResourceLines : staffedBy

  ForecastProjectLines ||--o{ ForecastSiteTypes : defines
  ForecastProjectLines ||--o{ ForecastSubcoLines : subcontracts
  ForecastProjectLines ||--o{ ForecastMaterialLines : consumes
  ForecastProjectLines ||--o{ ForecastCogsOtherDetails : rates
  ForecastProjectLines ||--o{ ForecastMiscLines : expenses
  ForecastProjectLines ||--o{ ForecastMilestones : bills

  ForecastChangeRequests ||--o{ ProposedLineChanges : proposes

  MonthlyCloses ||--o{ ActualsRecords : records
  MonthlyCloses ||--o{ ReconciliationExceptions : flags
  MonthlyCloses ||--o{ PostCloseAdjustments : adjusts

  IntegrationConnectors ||--o{ IntegrationSyncRuns : executes
```

## 3. Core Tables & Precision Rules
- **Money columns**: `DECIMAL(18,2)` default convention across all monetary fields.
- **Rates, FX, VAT, WHT, percentages, durations, fractional quantities, unit prices**: `DECIMAL(18,6)`.
- **Optimistic concurrency**: `RowVersion` (`rowversion`) on `Users`, `AnnualForecasts`, `MonthlyCloses`, and `ForecastChangeRequests`.
- **Single active Country Manager**: Filtered unique index `IX_Users_ActiveCountryManager_Unique` on `Users(CountryCode)` where `Role = 'COUNTRY_MANAGER' AND Status <> 'DEACTIVATED' AND CountryCode IS NOT NULL`.
- **Lineage (§3A)**: All business dataset tables implement `IIngestionTracked` (`Source`, `SourceRef`, `ImportedBy`, `ImportedAtUtc`).
- **Immutable Audit Trail (BR-24)**: `AuditEvents` uses `SequenceNumber` (`IDENTITY(1,1)`) with SHA-256 `PrevHash` and `Hash` chain.
