# Hammer Group Enterprise Budgeting, Forecasting & Financial Performance System (v1)

Production multi-country, multi-currency financial planning, forecasting, monthly close, and governance platform built to match Hammer Group's budgeting model (`2026 Budget-BENIN.xlsx`) with strict RBAC, triple-channel data ingestion (Manual, Excel, Integration), and immutable hash-chained audit logging.

## Architecture Overview
- **Backend:** ASP.NET Core 8 Web API (`Domain` -> `Application` -> `Infrastructure` -> `Api`), EF Core 8, FluentValidation, Serilog, Swagger/OpenAPI.
- **Database:** Existing Microsoft SQL Server 2019 instance (`DECIMAL(18,2)` money, `DECIMAL(18,6)` FX/rates/quantities), schema managed via EF Core migrations.
- **Frontend:** React 19 + TypeScript (strict) + Vite + Tailwind CSS + TanStack Query + React Router v7.
- **Hosting (No Docker):** Windows Server + **IIS** (API hosted in-process via ASP.NET Core Module V2; SPA static files served by IIS with URL Rewrite + security headers), GitHub Actions CI/CD.

## Quick Start (< 10 minutes)

### Prerequisites
- [.NET 8 Runtime / .NET 8+ SDK](https://dotnet.microsoft.com/)
- [Node.js 22+ & npm](https://nodejs.org/)
- Access to an existing **Microsoft SQL Server 2019** instance
- Optional dev mail catcher: `smtp4dev` (`dotnet tool install -g Rnwood.Smtp4dev`)

### 1. Configure Environment
```powershell
Copy-Item .env.example .env
# Set ConnectionStrings__DefaultConnection to your dev database on SQL Server 2019
```

### 2. Run Locally (Dev)
```powershell
# Backend API (runs EF Core migrations & reference seed in Development when Database__AutoMigrateAndSeed=true)
cd backend
dotnet run --project src/HammerBudget.Api

# Frontend SPA (in a second terminal)
cd frontend
npm ci
npm run dev
```
- Frontend (Vite): `http://localhost:3000`
- API Health: `http://localhost:8080/health/live` (or check launchSettings port)
- Dev Mail Catcher (`smtp4dev`): `http://localhost:5000` (SMTP `localhost:2525`)

### 3. Build & Test
```powershell
# Backend build & unit tests
cd backend
dotnet build --configuration Release
dotnet test tests/HammerBudget.UnitTests --configuration Release

# Frontend lint, typecheck, test & build
cd frontend
npm run lint
npm run typecheck
npm run test -- --run
npm run build
```

### 4. IIS Deployment
See `deploy/iis/scripts/` (`install-prerequisites.ps1`, `create-sites.ps1`, `deploy.ps1`, `rollback.ps1`) and `deploy/iis/web.api.config` / `deploy/iis/web.spa.config`.

## Documentation
- [Assumptions](docs/assumptions.md)
- [Architecture & ERD](docs/architecture.md)
- [Business Rules Traceability (BR-01 to BR-24)](docs/traceability.md)
- [ADR-0001: Tech Stack & Architecture](docs/adr/0001-tech-stack-and-architecture.md)
