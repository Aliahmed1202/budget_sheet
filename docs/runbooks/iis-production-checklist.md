# IIS & SQL Server 2019 Production Deployment Checklist

## 1. Prerequisites (Windows Server)
- Run `deploy/iis/scripts/install-prerequisites.ps1` as Administrator (installs IIS URL Rewrite, ARR, and .NET 8 Hosting Bundle).
- Confirm Microsoft SQL Server 2019 is reachable and `HammerBudgetDb` exists.
- Run `deploy/iis/scripts/create-sites.ps1` to configure IIS sites/app pools with `deploy/iis/web.spa.config` and `deploy/iis/web.api.config`.

## 2. Configuration & Secrets (Environment / IIS App Pool / `appsettings.Production.json`)
- `ConnectionStrings__DefaultConnection`: SQL Server 2019 connection string (Windows Integrated Security or least-privilege SQL login; apply `deploy/sql/least-privilege-audit.sql`).
- `Jwt__SigningPrivateKeyPem`: Dedicated production RS256 private key PEM.
- `AuthSecurity__PasswordPepper` & `Encryption__MasterKeyBase64`: 256-bit production secrets.
- `AuthSecurity__RequireHttpsCookie`: `true` (enforces `Secure` + `HttpOnly` + `SameSite=Strict`).
- `Database__AutoMigrateAndSeed`: `false` in production after initial migration.

## 3. Initial Database Setup & Admin Bootstrap
1. Apply EF Core migrations (`dotnet ef database update` or idempotent SQL script).
2. Bootstrap the first System Administrator using the CLI:
   `dotnet HammerBudget.Api.dll --bootstrap-admin --email admin@hammer.group --name "System Admin" --password "<strong-password>"`
3. Sign in at `/login`, complete mandatory password rotation & TOTP MFA enrollment, and invite Country Managers / Finance / HR / High Board users from `/users`.

## 4. Deploy & Rollback
- Deploy new release: `deploy/iis/scripts/deploy.ps1`
- Roll back if needed: `deploy/iis/scripts/rollback.ps1`
- Verify post-deploy:
  - `GET /health/live` -> `200 OK`
  - `GET /api/v1/reference/countries` -> `200 OK` (11 countries)
  - Sign in as `SYSTEM_ADMIN` -> `/admin` -> **Verify Hash Chain** (`IsValid: true`).
